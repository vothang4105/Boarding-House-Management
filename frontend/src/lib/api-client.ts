import axios, { type AxiosInstance, type InternalAxiosRequestConfig } from "axios";
import type {
  ActivateAccountRequest,
  ActivateAccountResponse,
  ApiResponse,
  ChangePasswordRequest,
  CreateManagerRequest,
  ForgotPasswordRequest,
  HealthCheckData,
  LoginRequest,
  LoginResponse,
  ManagerAccount,
  ManagerListResponse,
  ProvisionTenantAccountRequest,
  ProvisionTenantAccountResponse,
  ResetPasswordRequest,
  ResetPasswordResponse,
  UpdateManagerBuildingsRequest,
  UpdateManagerRequest,
  UpdateProfileRequest,
  UserProfile,
} from "@/types/api";
import type { AuthUser } from "@/types/domain";

const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_URL || "http://localhost:5143/api";

let inMemoryAccessToken: string | null = null;
let refreshPromise: Promise<LoginResponse | null> | null = null;
let onUnauthorizedCallback: (() => void) | null = null;

export function setAccessToken(token: string | null): void {
  inMemoryAccessToken = token;
}

export function getAccessToken(): string | null {
  return inMemoryAccessToken;
}

export function registerUnauthorizedHandler(handler: (() => void) | null): void {
  onUnauthorizedCallback = handler;
}

interface RetryableRequestConfig extends InternalAxiosRequestConfig {
  _retry?: boolean;
}

export const apiClient: AxiosInstance = axios.create({
  baseURL: API_BASE_URL,
  timeout: 15000,
  withCredentials: true,
  headers: {
    "Content-Type": "application/json",
  },
});

// Request Interceptor: Gắn Access Token vào header Authorization (NFR-05)
apiClient.interceptors.request.use(
  (config) => {
    if (inMemoryAccessToken && config.headers) {
      config.headers.Authorization = `Bearer ${inMemoryAccessToken}`;
    }
    return config;
  },
  (error) => Promise.reject(error)
);

async function performSilentRefresh(): Promise<LoginResponse | null> {
  if (!refreshPromise) {
    refreshPromise = axios
      .post<ApiResponse<LoginResponse>>(
        `${API_BASE_URL}/auth/refresh`,
        {},
        {
          withCredentials: true,
          headers: { "Content-Type": "application/json" },
          timeout: 10000,
        }
      )
      .then((res) => {
        const session = res.data?.data ?? null;
        if (session?.accessToken) {
          setAccessToken(session.accessToken);
          return session;
        }
        setAccessToken(null);
        return null;
      })
      .catch(() => {
        setAccessToken(null);
        return null;
      })
      .finally(() => {
        refreshPromise = null;
      });
  }

  return refreshPromise;
}

// Response Interceptor: Tự động làm mới Access Token 1 lần khi gặp 401
apiClient.interceptors.response.use(
  (response) => response,
  async (error) => {
    const originalRequest = error.config as RetryableRequestConfig | undefined;
    const status = error.response?.status;
    const requestUrl = originalRequest?.url ?? "";

    const isAuthEndpoint =
      requestUrl.includes("/auth/login") ||
      requestUrl.includes("/auth/refresh") ||
      requestUrl.includes("/auth/logout") ||
      requestUrl.includes("/auth/activate") ||
      requestUrl.includes("/auth/forgot-password") ||
      requestUrl.includes("/auth/reset-password");

    if (status === 401 && originalRequest && !originalRequest._retry && !isAuthEndpoint) {
      originalRequest._retry = true;
      const refreshed = await performSilentRefresh();
      if (refreshed?.accessToken) {
        originalRequest.headers.Authorization = `Bearer ${refreshed.accessToken}`;
        return apiClient(originalRequest);
      }
      onUnauthorizedCallback?.();
    }

    return Promise.reject(error);
  }
);

export const authApi = {
  async login(payload: LoginRequest): Promise<ApiResponse<LoginResponse>> {
    const response = await apiClient.post<ApiResponse<LoginResponse>>("/auth/login", payload);
    return response.data;
  },

  async refresh(): Promise<ApiResponse<LoginResponse>> {
    const response = await apiClient.post<ApiResponse<LoginResponse>>("/auth/refresh", {});
    return response.data;
  },

  async logout(): Promise<ApiResponse<null>> {
    const response = await apiClient.post<ApiResponse<null>>("/auth/logout", {});
    return response.data;
  },

  async getMe(): Promise<ApiResponse<AuthUser>> {
    const response = await apiClient.get<ApiResponse<AuthUser>>("/auth/me");
    return response.data;
  },

  async activate(payload: ActivateAccountRequest): Promise<ApiResponse<ActivateAccountResponse>> {
    const response = await apiClient.post<ApiResponse<ActivateAccountResponse>>("/auth/activate", payload);
    return response.data;
  },

  async forgotPassword(payload: ForgotPasswordRequest): Promise<ApiResponse<null>> {
    const response = await apiClient.post<ApiResponse<null>>("/auth/forgot-password", payload);
    return response.data;
  },

  async resetPassword(payload: ResetPasswordRequest): Promise<ApiResponse<ResetPasswordResponse>> {
    const response = await apiClient.post<ApiResponse<ResetPasswordResponse>>("/auth/reset-password", payload);
    return response.data;
  },
};

export const usersApi = {
  async getManagers(): Promise<ApiResponse<ManagerListResponse>> {
    const response = await apiClient.get<ApiResponse<ManagerListResponse>>("/users/managers");
    return response.data;
  },

  async createManager(payload: CreateManagerRequest): Promise<ApiResponse<ManagerAccount>> {
    const response = await apiClient.post<ApiResponse<ManagerAccount>>("/users/managers", payload);
    return response.data;
  },

  async updateManager(id: string, payload: UpdateManagerRequest): Promise<ApiResponse<ManagerAccount>> {
    const response = await apiClient.put<ApiResponse<ManagerAccount>>(`/users/managers/${id}`, payload);
    return response.data;
  },

  async updateManagerBuildings(
    id: string,
    payload: UpdateManagerBuildingsRequest
  ): Promise<ApiResponse<ManagerAccount>> {
    const response = await apiClient.patch<ApiResponse<ManagerAccount>>(
      `/users/managers/${id}/buildings`,
      payload
    );
    return response.data;
  },

  async provisionTenantAccount(
    payload: ProvisionTenantAccountRequest
  ): Promise<ApiResponse<ProvisionTenantAccountResponse>> {
    const response = await apiClient.post<ApiResponse<ProvisionTenantAccountResponse>>(
      "/users/tenants",
      payload
    );
    return response.data;
  },

  async getProfile(): Promise<ApiResponse<UserProfile>> {
    const response = await apiClient.get<ApiResponse<UserProfile>>("/users/me");
    return response.data;
  },

  async updateProfile(payload: UpdateProfileRequest): Promise<ApiResponse<UserProfile>> {
    const response = await apiClient.put<ApiResponse<UserProfile>>("/users/me", payload);
    return response.data;
  },

  async changePassword(payload: ChangePasswordRequest): Promise<ApiResponse<null>> {
    const response = await apiClient.put<ApiResponse<null>>("/users/me/password", payload);
    return response.data;
  },
};

/**
 * Gọi API kiểm tra trạng thái sức khỏe của Backend .NET 10 (NFR-13)
 */
export async function getHealthStatus(): Promise<ApiResponse<HealthCheckData>> {
  const response = await apiClient.get<ApiResponse<HealthCheckData>>("/health");
  return response.data;
}
