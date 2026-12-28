"use client";

import * as React from "react";
import { useRouter } from "next/navigation";
import { toast } from "sonner";
import {
  authApi,
  registerUnauthorizedHandler,
  setAccessToken,
} from "@/lib/api-client";
import type { LoginRequest, LoginResponse } from "@/types/api";
import type { AuthUser } from "@/types/domain";
import { IdleTimeoutDialog } from "@/components/auth/IdleTimeoutDialog";

const DEFAULT_IDLE_MINUTES = 15;
const WARNING_WINDOW_SECONDS = 60;

function getIdleTimeoutMs(): number {
  const raw = process.env.NEXT_PUBLIC_IDLE_TIMEOUT_MINUTES;
  const parsed = raw ? Number.parseInt(raw, 10) : DEFAULT_IDLE_MINUTES;
  const safeMinutes = Number.isFinite(parsed) && parsed >= 2 ? parsed : DEFAULT_IDLE_MINUTES;
  return safeMinutes * 60 * 1000;
}

const JUST_LOGGED_OUT_KEY = "mbhms_just_logged_out";
const REMEMBERED_EMAIL_KEY = "mbhms_remembered_email";

interface AuthContextValue {
  user: AuthUser | null;
  accessToken: string | null;
  isAuthenticated: boolean;
  isLoading: boolean;
  isLoggingOut: boolean;
  login: (payload: LoginRequest) => Promise<LoginResponse>;
  logout: (reason?: "manual" | "idle_timeout" | "session_expired") => Promise<void>;
  refreshSession: () => Promise<AuthUser | null>;
  updateLocalUser: (patch: Partial<Pick<AuthUser, "fullName" | "phoneNumber">>) => void;
}

const AuthContext = React.createContext<AuthContextValue | undefined>(undefined);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const [user, setUser] = React.useState<AuthUser | null>(null);
  const [accessToken, setTokenState] = React.useState<string | null>(null);
  const [isLoading, setIsLoading] = React.useState(true);
  const [isLoggingOut, setIsLoggingOut] = React.useState(false);

  // NOTE-03: Trạng thái cảnh báo đếm ngược Idle Session Timeout
  const [showIdleWarning, setShowIdleWarning] = React.useState(false);
  const [warningSecondsLeft, setWarningSecondsLeft] = React.useState(WARNING_WINDOW_SECONDS);

  const lastActivityRef = React.useRef<number>(0);
  const warningOpenRef = React.useRef<boolean>(false);
  const loggingOutRef = React.useRef<boolean>(false);

  const clearClientSession = React.useCallback(() => {
    setAccessToken(null);
    setTokenState(null);
    setUser(null);
    setShowIdleWarning(false);
    warningOpenRef.current = false;
  }, []);

  const logout = React.useCallback(
    async (reason: "manual" | "idle_timeout" | "session_expired" = "manual") => {
      if (loggingOutRef.current) return;
      loggingOutRef.current = true;
      setIsLoggingOut(true);

      if (typeof window !== "undefined" && reason === "manual") {
        window.sessionStorage.setItem(JUST_LOGGED_OUT_KEY, "1");
        window.localStorage.removeItem(REMEMBERED_EMAIL_KEY);
      }

      try {
        await authApi.logout();
      } catch {
        // Luôn dọn trạng thái phiên phía client kể cả khi mạng chập chờn
      } finally {
        clearClientSession();
        loggingOutRef.current = false;

        if (reason === "idle_timeout") {
          router.replace("/login?reason=idle_timeout");
        } else if (reason === "session_expired") {
          toast.warning("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.");
          router.replace("/login");
        } else {
          toast.success("Bạn đã đăng xuất khỏi hệ thống.");
          router.replace("/login?reason=logged_out");
        }

        if (typeof window !== "undefined") {
          window.setTimeout(() => setIsLoggingOut(false), 400);
        } else {
          setIsLoggingOut(false);
        }
      }
    },
    [clearClientSession, router]
  );

  const refreshSession = React.useCallback(async (): Promise<AuthUser | null> => {
    try {
      const response = await authApi.refresh();
      if (response.success && response.data) {
        setAccessToken(response.data.accessToken);
        setTokenState(response.data.accessToken);
        setUser(response.data.user);
        lastActivityRef.current = Date.now();
        return response.data.user;
      }
      clearClientSession();
      return null;
    } catch {
      clearClientSession();
      return null;
    }
  }, [clearClientSession]);

  // Khôi phục phiên qua HttpOnly Refresh Cookie khi tải lại trang
  React.useEffect(() => {
    let active = true;
    setIsLoading(true);
    refreshSession().finally(() => {
      if (active) {
        setIsLoading(false);
      }
    });
    return () => {
      active = false;
    };
  }, [refreshSession]);

  // Kết nối handler khi silent refresh thất bại ở apiClient
  React.useEffect(() => {
    registerUnauthorizedHandler(() => {
      void logout("session_expired");
    });
    return () => registerUnauthorizedHandler(null);
  }, [logout]);

  // NOTE-03: Theo dõi thao tác người dùng và tự động đăng xuất khi không hoạt động
  React.useEffect(() => {
    if (!user) {
      setShowIdleWarning(false);
      warningOpenRef.current = false;
      return;
    }

    const idleTimeoutMs = getIdleTimeoutMs();
    const warningStartMs = idleTimeoutMs - WARNING_WINDOW_SECONDS * 1000;
    lastActivityRef.current = Date.now();

    const recordActivity = () => {
      // Khi hộp thoại cảnh báo 60 giây đang mở, yêu cầu người dùng chủ động bấm "Tiếp tục làm việc"
      if (warningOpenRef.current) return;
      lastActivityRef.current = Date.now();
    };

    const activityEvents: Array<keyof WindowEventMap> = [
      "mousemove",
      "keydown",
      "mousedown",
      "touchstart",
      "scroll",
    ];

    activityEvents.forEach((eventName) => {
      window.addEventListener(eventName, recordActivity, { passive: true });
    });

    const intervalId = window.setInterval(() => {
      const elapsedMs = Date.now() - lastActivityRef.current;

      if (elapsedMs >= idleTimeoutMs) {
        window.clearInterval(intervalId);
        void logout("idle_timeout");
        return;
      }

      if (elapsedMs >= warningStartMs) {
        const remainingSeconds = Math.max(1, Math.ceil((idleTimeoutMs - elapsedMs) / 1000));
        warningOpenRef.current = true;
        setShowIdleWarning(true);
        setWarningSecondsLeft(remainingSeconds);
      }
    }, 1000);

    return () => {
      window.clearInterval(intervalId);
      activityEvents.forEach((eventName) => {
        window.removeEventListener(eventName, recordActivity);
      });
    };
  }, [user, logout]);

  const handleContinueSession = React.useCallback(() => {
    lastActivityRef.current = Date.now();
    warningOpenRef.current = false;
    setShowIdleWarning(false);
    setWarningSecondsLeft(WARNING_WINDOW_SECONDS);
  }, []);

  const login = React.useCallback(async (payload: LoginRequest): Promise<LoginResponse> => {
    const response = await authApi.login(payload);
    if (!response.success || !response.data) {
      throw new Error(response.message || "Đăng nhập không thành công.");
    }

    setAccessToken(response.data.accessToken);
    setTokenState(response.data.accessToken);
    setUser(response.data.user);
    setIsLoggingOut(false);
    if (typeof window !== "undefined") {
      window.sessionStorage.removeItem(JUST_LOGGED_OUT_KEY);
    }
    lastActivityRef.current = Date.now();
    warningOpenRef.current = false;
    setShowIdleWarning(false);

    return response.data;
  }, []);

  const updateLocalUser = React.useCallback(
    (patch: Partial<Pick<AuthUser, "fullName" | "phoneNumber">>) => {
      setUser((prev) => (prev ? { ...prev, ...patch } : prev));
    },
    []
  );

  const value = React.useMemo<AuthContextValue>(
    () => ({
      user,
      accessToken,
      isAuthenticated: Boolean(user && accessToken),
      isLoading,
      isLoggingOut,
      login,
      logout,
      refreshSession,
      updateLocalUser,
    }),
    [user, accessToken, isLoading, isLoggingOut, login, logout, refreshSession, updateLocalUser]
  );

  return (
    <AuthContext.Provider value={value}>
      {children}
      <IdleTimeoutDialog
        open={showIdleWarning}
        secondsRemaining={warningSecondsLeft}
        onContinue={handleContinueSession}
        onLogoutNow={() => void logout("manual")}
      />
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const context = React.useContext(AuthContext);
  if (!context) {
    throw new Error("useAuth phải được sử dụng bên trong AuthProvider.");
  }
  return context;
}
