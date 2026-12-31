"use client";

import * as React from "react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import axios from "axios";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { toast } from "sonner";
import {
  AlertCircle,
  Clock,
  Eye,
  EyeOff,
  Loader2,
  Lock,
  Mail,
  Search,
  ShieldCheck,
} from "lucide-react";
import { Input } from "@/components/ui/input";
import { Button } from "@/components/ui/button";
import { useAuth } from "@/providers/AuthProvider";
import type { ApiResponse } from "@/types/api";

const REMEMBERED_EMAIL_KEY = "mbhms_remembered_email";
const JUST_LOGGED_OUT_KEY = "mbhms_just_logged_out";

const loginSchema = z.object({
  email: z
    .string()
    .trim()
    .min(1, "Vui lòng nhập địa chỉ email.")
    .email("Địa chỉ email không đúng định dạng."),
  password: z.string().min(1, "Vui lòng nhập mật khẩu."),
  rememberMe: z.boolean(),
});

type LoginFormValues = z.infer<typeof loginSchema>;

function LoginPageContent() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const { login, user, isAuthenticated, isLoading } = useAuth();

  const [showPassword, setShowPassword] = React.useState(false);
  const [passwordUnlocked, setPasswordUnlocked] = React.useState(false);
  const [serverError, setServerError] = React.useState<string | null>(null);
  const emailInputElRef = React.useRef<HTMLInputElement | null>(null);
  const passwordInputElRef = React.useRef<HTMLInputElement | null>(null);

  const reason = searchParams.get("reason");
  const isIdleTimeout = reason === "idle_timeout";
  const isLoggedOut = reason === "logged_out";

  const {
    register,
    handleSubmit,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: {
      email: "",
      password: "",
      rememberMe: false,
    },
  });

  const emailField = register("email");
  const passwordField = register("password");

  // NOTE-01: Khôi phục email đã ghi nhớ (tuyệt đối không lưu/điền sẵn mật khẩu sau khi đăng xuất)
  React.useEffect(() => {
    if (typeof window === "undefined") return;
    setValue("password", "");
    if (passwordInputElRef.current) {
      passwordInputElRef.current.value = "";
    }

    const justLoggedOutFlag = window.sessionStorage.getItem(JUST_LOGGED_OUT_KEY) === "1";
    if (isLoggedOut || justLoggedOutFlag) {
      window.sessionStorage.removeItem(JUST_LOGGED_OUT_KEY);
      setValue("email", "");
      setValue("rememberMe", false);
      if (emailInputElRef.current) {
        emailInputElRef.current.value = "";
      }
      return;
    }

    const savedEmail = window.localStorage.getItem(REMEMBERED_EMAIL_KEY);
    if (savedEmail) {
      setValue("email", savedEmail);
      setValue("rememberMe", true);
    }
  }, [isLoggedOut, setValue]);

  // Nếu người dùng đã có phiên hợp lệ -> tự động chuyển hướng vào không gian làm việc
  React.useEffect(() => {
    if (isLoading || !isAuthenticated || !user) return;
    router.replace(user.role === "TENANT" ? "/portal" : "/dashboard");
  }, [isAuthenticated, isLoading, router, user]);

  const onSubmit = async (values: LoginFormValues) => {
    setServerError(null);

    try {
      const session = await login({
        email: values.email.trim(),
        password: values.password,
        rememberMe: values.rememberMe,
      });

      if (typeof window !== "undefined") {
        if (values.rememberMe) {
          window.localStorage.setItem(REMEMBERED_EMAIL_KEY, values.email.trim());
        } else {
          window.localStorage.removeItem(REMEMBERED_EMAIL_KEY);
        }
      }

      toast.success(`Chào mừng ${session.user.fullName} quay trở lại!`);
      router.replace(session.user.role === "TENANT" ? "/portal" : "/dashboard");
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        const message =
          error.response?.data?.message ||
          "Không thể kết nối tới máy chủ. Vui lòng thử lại sau.";
        setServerError(message);
      } else if (error instanceof Error) {
        setServerError(error.message);
      } else {
        setServerError("Email hoặc mật khẩu không chính xác. Vui lòng kiểm tra lại.");
      }
    }
  };

  return (
    <div className="min-h-screen w-full grid grid-cols-1 lg:grid-cols-12 bg-background overflow-x-hidden">
      {/* Cột trái Desktop: Brand Panel Dark Pine (#0B2524) khớp 01_login.png */}
      <section
        aria-label="Giới thiệu hệ thống MBHMS"
        className="hidden lg:flex lg:col-span-5 xl:col-span-5 relative flex-col justify-between p-10 xl:p-12 text-teal-50 overflow-hidden"
        style={{
          backgroundColor: "var(--sidebar)",
          backgroundImage:
            "linear-gradient(to right, rgba(20, 184, 166, 0.08) 1px, transparent 1px), linear-gradient(to bottom, rgba(20, 184, 166, 0.08) 1px, transparent 1px)",
          backgroundSize: "36px 36px",
        }}
      >
        <div className="relative z-10 flex items-center gap-3.5">
          <div className="flex h-11 w-11 items-center justify-center rounded-xl bg-primary text-primary-foreground font-bold text-base shadow-sm">
            MB
          </div>
          <div>
            <div className="text-base font-bold tracking-tight text-white">
              Nhà Trọ Chị Lan
            </div>
            <div className="text-xs text-teal-200/80">
              Hệ thống Quản lý Nhà trọ Mini
            </div>
          </div>
        </div>

        <div className="relative z-10 my-auto space-y-6 max-w-md">
          <div className="inline-flex items-center gap-2 rounded-full border border-teal-500/30 bg-teal-950/60 px-3.5 py-1.5 text-xs font-medium text-teal-200">
            <ShieldCheck className="h-3.5 w-3.5 text-teal-400" />
            Nền tảng vận hành 3 dãy / 64 phòng
          </div>

          <h1 className="text-3xl xl:text-4xl font-bold leading-tight tracking-tight text-white text-balance">
            Quản lý phòng trọ minh bạch, chốt điện ngoại tuyến &amp; đối soát SePay tức thì.
          </h1>

          <p className="text-sm leading-relaxed text-teal-100/80">
            Một cổng đăng nhập duy nhất tự động phân quyền giao diện cho Chủ sở hữu,
            Quản lý từng dãy trọ và Khách thuê phòng.
          </p>
        </div>

        <div className="relative z-10 grid grid-cols-3 gap-3 pt-4">
          <div className="rounded-xl border border-teal-500/20 bg-white/[0.04] p-4">
            <div className="text-lg font-bold text-teal-300 tabular-nums">3 dãy</div>
            <div className="mt-1 text-xs leading-snug text-teal-100/75">
              64 phòng chuẩn hóa
            </div>
          </div>
          <div className="rounded-xl border border-teal-500/20 bg-white/[0.04] p-4">
            <div className="text-lg font-bold text-teal-300 tabular-nums">&le; 3 chạm</div>
            <div className="mt-1 text-xs leading-snug text-teal-100/75">
              Gọn nhẹ trên di động
            </div>
          </div>
          <div className="rounded-xl border border-teal-500/20 bg-white/[0.04] p-4">
            <div className="text-lg font-bold text-teal-300">SePay</div>
            <div className="mt-1 text-xs leading-snug text-teal-100/75">
              VietQR tự động
            </div>
          </div>
        </div>
      </section>

      {/* Cột phải: Thẻ Form Đăng nhập tối giản kiểu Swiss */}
      <main className="lg:col-span-7 xl:col-span-7 flex flex-col items-center justify-center px-4 py-8 sm:px-8">
        <div className="w-full max-w-[440px] space-y-6">
          {/* Brand Header riêng cho Mobile (< 1024px) */}
          <div className="flex items-center gap-3 lg:hidden">
            <div className="flex h-11 w-11 items-center justify-center rounded-xl bg-primary text-primary-foreground font-bold text-base shadow-sm">
              MB
            </div>
            <div>
              <div className="text-base font-bold tracking-tight text-foreground">
                Nhà Trọ Chị Lan
              </div>
              <div className="text-xs text-muted-foreground">
                Đăng nhập tài khoản quản lý &amp; cư dân
              </div>
            </div>
          </div>

          <div className="rounded-2xl border border-border bg-card p-6 sm:p-8 shadow-sm space-y-6">
            <h2 className="text-2xl font-bold tracking-tight text-foreground">
              Đăng nhập
            </h2>

            {/* Banner thông báo hết phiên do không thao tác (NOTE-03) */}
            {isIdleTimeout && !serverError && (
              <div
                role="status"
                className="flex items-start gap-2.5 rounded-xl border border-amber-200 bg-amber-50 px-3.5 py-3 text-xs leading-relaxed text-amber-800"
              >
                <Clock className="h-4 w-4 shrink-0 mt-0.5 text-amber-600" />
                <span>
                  Phiên làm việc đã hết hạn do không thao tác. Vui lòng đăng nhập lại.
                </span>
              </div>
            )}

            <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" autoComplete="off" noValidate>
              {/* Email */}
              <div className="space-y-1.5">
                <label
                  htmlFor="login-email"
                  className="block text-sm font-medium text-foreground"
                >
                  Địa chỉ Email
                </label>
                <div className="relative">
                  <Mail className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                  <Input
                    id="login-email"
                    type="email"
                    autoComplete={isLoggedOut ? "off" : "username"}
                    placeholder="lan.owner@mbhms.vn"
                    aria-invalid={Boolean(errors.email)}
                    className="pl-10 h-11 text-sm"
                    {...emailField}
                    ref={(el) => {
                      emailField.ref(el);
                      emailInputElRef.current = el;
                    }}
                  />
                </div>
                {errors.email && (
                  <p className="text-xs font-medium text-destructive">
                    {errors.email.message}
                  </p>
                )}
              </div>

              {/* Mật khẩu */}
              <div className="space-y-1.5">
                <div className="flex items-center justify-between gap-2">
                  <label
                    htmlFor="login-password"
                    className="block text-sm font-medium text-foreground"
                  >
                    Mật khẩu
                  </label>
                  <Link
                    href="/forgot-password"
                    className="text-xs font-medium text-primary hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring rounded"
                  >
                    Quên mật khẩu?
                  </Link>
                </div>
                <div className="relative">
                  <Lock className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                  <Input
                    id="login-password"
                    type={showPassword ? "text" : "password"}
                    autoComplete="new-password"
                    readOnly={!passwordUnlocked}
                    onFocus={() => setPasswordUnlocked(true)}
                    onPointerDown={() => setPasswordUnlocked(true)}
                    onTouchStart={() => setPasswordUnlocked(true)}
                    placeholder="••••••••"
                    aria-invalid={Boolean(errors.password || serverError)}
                    className={`pl-10 pr-20 h-11 text-sm ${
                      serverError
                        ? "border-destructive bg-red-50/40 focus-visible:ring-destructive"
                        : ""
                    }`}
                    {...passwordField}
                    ref={(el) => {
                      passwordField.ref(el);
                      passwordInputElRef.current = el;
                    }}
                  />
                  <button
                    type="button"
                    onClick={() => setShowPassword((prev) => !prev)}
                    aria-label={showPassword ? "Ẩn mật khẩu" : "Hiện mật khẩu"}
                    className="absolute right-2 top-1/2 -translate-y-1/2 inline-flex items-center gap-1 rounded-md px-2.5 py-1.5 text-xs font-medium text-muted-foreground hover:text-foreground hover:bg-muted/70 transition-colors"
                  >
                    {showPassword ? (
                      <>
                        <EyeOff className="h-3.5 w-3.5" />
                        <span>Ẩn</span>
                      </>
                    ) : (
                      <>
                        <Eye className="h-3.5 w-3.5" />
                        <span>Hiện</span>
                      </>
                    )}
                  </button>
                </div>
                {errors.password && (
                  <p className="text-xs font-medium text-destructive">
                    {errors.password.message}
                  </p>
                )}
              </div>

              {/* NOTE-01: Ghi nhớ tài khoản */}
              <div className="flex items-center justify-between pt-0.5">
                <label
                  htmlFor="login-remember"
                  className="inline-flex items-center gap-2.5 cursor-pointer select-none min-h-[36px]"
                >
                  <input
                    id="login-remember"
                    type="checkbox"
                    className="h-4 w-4 rounded border-input accent-primary cursor-pointer"
                    {...register("rememberMe")}
                  />
                  <span className="text-sm text-foreground">
                    Ghi nhớ tài khoản
                  </span>
                </label>
              </div>

              {/* Thông báo lỗi từ máy chủ (401 / 423 Lockout / 429 Rate Limit) */}
              {serverError && (
                <div
                  role="alert"
                  className="flex items-start gap-2 rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-xs font-medium leading-relaxed text-red-700"
                >
                  <AlertCircle className="h-4 w-4 shrink-0 mt-0.5 text-red-600" />
                  <span>{serverError}</span>
                </div>
              )}

              <Button
                type="submit"
                disabled={isSubmitting}
                className="w-full min-h-[46px] text-sm font-semibold gap-2"
              >
                {isSubmitting ? (
                  <>
                    <Loader2 className="h-4 w-4 animate-spin" />
                    Đang đăng nhập...
                  </>
                ) : (
                  "Đăng nhập vào MBHMS"
                )}
              </Button>
            </form>

            {/* Divider & Guest CTA */}
            <div className="relative flex items-center justify-center">
              <div className="w-full border-t border-border" />
              <span className="bg-card px-3 text-xs text-muted-foreground whitespace-nowrap">
                Khách tìm phòng trọ?
              </span>
              <div className="w-full border-t border-border" />
            </div>

            <Link href="/rooms" className="block">
              <Button
                type="button"
                variant="outline"
                className="w-full min-h-[44px] gap-2 border-teal-200 bg-teal-50/40 text-primary hover:bg-teal-50 hover:text-primary"
              >
                <Search className="h-4 w-4" />
                Xem danh sách phòng trống
              </Button>
            </Link>
          </div>
        </div>
      </main>
    </div>
  );
}

export default function LoginPage() {
  return (
    <React.Suspense
      fallback={
        <div className="min-h-screen flex items-center justify-center bg-background">
          <Loader2 className="h-6 w-6 animate-spin text-primary" />
        </div>
      }
    >
      <LoginPageContent />
    </React.Suspense>
  );
}
