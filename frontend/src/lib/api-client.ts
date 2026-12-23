import axios, { type AxiosInstance, type InternalAxiosRequestConfig } from "axios";
import type {
  ActivateAccountRequest,
  ActivateAccountResponse,
  ApiResponse,
  BroadcastBuildingNotificationRequest,
  BroadcastNotificationResult,
  BuildingItem,
  ChangePasswordRequest,
  ContractDetail,
  ContractExpiryReminderRunResult,
  ContractListItem,
  ContractListQueryParams,
  ContractPdfSignedUrlResponse,
  ContractPdfStatus,
  CreateBuildingRequest,
  CreateContractRequest,
  CreateManagerRequest,
  CreateRoomRequest,
  CreateTenantRequest,
  DashboardSummary,
  DashboardSummaryQueryParams,
  ElectricityBuildingSheet,
  ExpiringContractSummary,
  ExportReportType,
  ForgotPasswordRequest,
  GenerateMonthlyInvoicesRequest,
  GenerateMonthlyInvoicesResult,
  HealthCheckData,
  InvoiceDetail,
  InvoiceExtraFeesMutationResponse,
  InvoiceListQueryParams,
  InvoiceListResult,
  InvoiceQrPayment,
  LoginRequest,
  LoginResponse,
  ManagerAccount,
  ManagerListResponse,
  MarkCashPaidRequest,
  MarkCashPaidResponse,
  MeterPhotoSignedUrlResponse,
  NextRoomCodeResponse,
  OccupancyReport,
  OverdueDebtsReport,
  OverdueInvoiceSummary,
  PagedResponse,
  ProcessOverdueInvoicesResult,
  ProvisionTenantAccountRequest,
  ProvisionTenantAccountResponse,
  RenewContractRequest,
  ResetPasswordRequest,
  ResetPasswordResponse,
  RevenueReport,
  RevenueReportQueryParams,
  RoomDetailItem,
  RoomElectricityHistory,
  RoomGridQueryParams,
  RoomGridResponse,
  RoomImageItem,
  RoomItem,
  RoomQueryParams,
  RoomStatusCode,
  RoomUtilityPreview,
  SendInvoiceResponse,
  SendInvoicesBatchRequest,
  SendInvoicesBatchResponse,
  SyncElectricityReadingsBatchRequest,
  SyncElectricityReadingsBatchResponse,
  TenantDetail,
  TenantIdCardSignedUrlResponse,
  TenantIdCardStatus,
  TenantListItem,
  TenantListQueryParams,
  TerminateContractRequest,
  TerminateContractResponse,
  UpdateBuildingRequest,
  UpdateManagerBuildingsRequest,
  UpdateManagerRequest,
  UpdateProfileRequest,
  CreateTicketCommentRequest,
  CreateTicketPayload,
  MarkNotificationsReadResponse,
  NotificationInboxResponse,
  NotificationListQueryParams,
  RateTicketRequest,
  TicketCommentItem,
  TicketDetail,
  TicketListQueryParams,
  TicketSummary,
  UpdateRoomRequest,
  UpdateTenantRequest,
  UpdateTicketStatusRequest,
  UpdateUtilityPricesRequest,
  UpsertElectricityReadingRequest,
  UpsertElectricityReadingResponse,
  UpsertInvoiceExtraFeeRequest,
  UserProfile,
  UtilityPrices,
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

export const buildingsApi = {
  async list(): Promise<ApiResponse<BuildingItem[]>> {
    const response = await apiClient.get<ApiResponse<BuildingItem[]>>("/buildings");
    return response.data;
  },

  async getById(id: string): Promise<ApiResponse<BuildingItem>> {
    const response = await apiClient.get<ApiResponse<BuildingItem>>(`/buildings/${id}`);
    return response.data;
  },

  async create(payload: CreateBuildingRequest): Promise<ApiResponse<BuildingItem>> {
    const response = await apiClient.post<ApiResponse<BuildingItem>>("/buildings", payload);
    return response.data;
  },

  async update(id: string, payload: UpdateBuildingRequest): Promise<ApiResponse<BuildingItem>> {
    const response = await apiClient.put<ApiResponse<BuildingItem>>(`/buildings/${id}`, payload);
    return response.data;
  },

  async remove(id: string): Promise<ApiResponse<null>> {
    const response = await apiClient.delete<ApiResponse<null>>(`/buildings/${id}`);
    return response.data;
  },
};

export const roomsApi = {
  async list(params: RoomQueryParams = {}): Promise<ApiResponse<PagedResponse<RoomItem>>> {
    const cleanParams: Record<string, string | number> = {};
    if (params.buildingId) cleanParams.buildingId = params.buildingId;
    if (params.roomType) cleanParams.roomType = params.roomType;
    if (params.status) cleanParams.status = params.status;
    if (params.search?.trim()) cleanParams.search = params.search.trim();
    if (params.page) cleanParams.page = params.page;
    if (params.pageSize) cleanParams.pageSize = params.pageSize;

    const response = await apiClient.get<ApiResponse<PagedResponse<RoomItem>>>("/rooms", {
      params: cleanParams,
    });
    return response.data;
  },

  async getById(id: string): Promise<ApiResponse<RoomDetailItem>> {
    const response = await apiClient.get<ApiResponse<RoomDetailItem>>(`/rooms/${id}`);
    return response.data;
  },

  async getNextCode(buildingId: string, floor = 1): Promise<ApiResponse<NextRoomCodeResponse>> {
    const response = await apiClient.get<ApiResponse<NextRoomCodeResponse>>("/rooms/next-code", {
      params: { buildingId, floor },
    });
    return response.data;
  },

  async create(payload: CreateRoomRequest): Promise<ApiResponse<RoomDetailItem>> {
    const response = await apiClient.post<ApiResponse<RoomDetailItem>>("/rooms", payload);
    return response.data;
  },

  async update(id: string, payload: UpdateRoomRequest): Promise<ApiResponse<RoomDetailItem>> {
    const response = await apiClient.put<ApiResponse<RoomDetailItem>>(`/rooms/${id}`, payload);
    return response.data;
  },

  async updateStatus(id: string, status: RoomStatusCode): Promise<ApiResponse<RoomDetailItem>> {
    const response = await apiClient.patch<ApiResponse<RoomDetailItem>>(`/rooms/${id}/status`, {
      status,
    });
    return response.data;
  },

  async remove(id: string): Promise<ApiResponse<null>> {
    const response = await apiClient.delete<ApiResponse<null>>(`/rooms/${id}`);
    return response.data;
  },

  async getGrid(params: RoomGridQueryParams = {}): Promise<ApiResponse<RoomGridResponse>> {
    const cleanParams: Record<string, string> = {};
    if (params.buildingId) cleanParams.buildingId = params.buildingId;
    if (params.status) cleanParams.status = params.status;
    if (params.search?.trim()) cleanParams.search = params.search.trim();

    const response = await apiClient.get<ApiResponse<RoomGridResponse>>("/rooms/grid", {
      params: cleanParams,
    });
    return response.data;
  },

  async uploadImages(
    roomId: string,
    files: File[],
    primaryIndex?: number
  ): Promise<ApiResponse<RoomImageItem[]>> {
    const formData = new FormData();
    files.forEach((file) => formData.append("files", file));
    if (typeof primaryIndex === "number") {
      formData.append("primaryIndex", String(primaryIndex));
    }

    const response = await apiClient.post<ApiResponse<RoomImageItem[]>>(
      `/rooms/${roomId}/images`,
      formData,
      {
        headers: { "Content-Type": "multipart/form-data" },
        timeout: 30000,
      }
    );
    return response.data;
  },

  async setPrimaryImage(roomId: string, imageId: string): Promise<ApiResponse<RoomImageItem[]>> {
    const response = await apiClient.patch<ApiResponse<RoomImageItem[]>>(
      `/rooms/${roomId}/images/${imageId}/primary`,
      {}
    );
    return response.data;
  },

  async deleteImage(roomId: string, imageId: string): Promise<ApiResponse<RoomImageItem[]>> {
    const response = await apiClient.delete<ApiResponse<RoomImageItem[]>>(
      `/rooms/${roomId}/images/${imageId}`
    );
    return response.data;
  },
};

export const tenantsApi = {
  async list(params?: TenantListQueryParams): Promise<ApiResponse<PagedResponse<TenantListItem>>> {
    const cleanParams: Record<string, string | number | boolean> = {};
    if (params?.search?.trim()) cleanParams.search = params.search.trim();
    if (params?.buildingId) cleanParams.buildingId = params.buildingId;
    if (typeof params?.hasUserAccount === "boolean") {
      cleanParams.hasUserAccount = params.hasUserAccount;
    }
    if (params?.page) cleanParams.page = params.page;
    if (params?.pageSize) cleanParams.pageSize = params.pageSize;

    const response = await apiClient.get<ApiResponse<PagedResponse<TenantListItem>>>("/tenants", {
      params: cleanParams,
    });
    return response.data;
  },

  async getById(id: string): Promise<ApiResponse<TenantDetail>> {
    const response = await apiClient.get<ApiResponse<TenantDetail>>(`/tenants/${id}`);
    return response.data;
  },

  async create(payload: CreateTenantRequest): Promise<ApiResponse<TenantDetail>> {
    const response = await apiClient.post<ApiResponse<TenantDetail>>("/tenants", payload);
    return response.data;
  },

  async update(id: string, payload: UpdateTenantRequest): Promise<ApiResponse<TenantDetail>> {
    const response = await apiClient.put<ApiResponse<TenantDetail>>(`/tenants/${id}`, payload);
    return response.data;
  },

  async uploadIdCard(
    tenantId: string,
    frontImage?: File | null,
    backImage?: File | null
  ): Promise<ApiResponse<TenantIdCardStatus>> {
    const formData = new FormData();
    if (frontImage) formData.append("frontImage", frontImage);
    if (backImage) formData.append("backImage", backImage);

    const response = await apiClient.post<ApiResponse<TenantIdCardStatus>>(
      `/tenants/${tenantId}/id-card`,
      formData,
      {
        headers: { "Content-Type": "multipart/form-data" },
        timeout: 30000,
      }
    );
    return response.data;
  },

  async getIdCardUrls(tenantId: string): Promise<ApiResponse<TenantIdCardSignedUrlResponse>> {
    const response = await apiClient.get<ApiResponse<TenantIdCardSignedUrlResponse>>(
      `/tenants/${tenantId}/id-card-url`
    );
    return response.data;
  },
};

export const contractsApi = {
  async list(params?: ContractListQueryParams): Promise<ApiResponse<PagedResponse<ContractListItem>>> {
    const cleanParams: Record<string, string | number> = {};
    if (params?.buildingId) cleanParams.buildingId = params.buildingId;
    if (params?.roomId) cleanParams.roomId = params.roomId;
    if (params?.status) cleanParams.status = params.status;
    if (params?.search?.trim()) cleanParams.search = params.search.trim();
    if (params?.page) cleanParams.page = params.page;
    if (params?.pageSize) cleanParams.pageSize = params.pageSize;

    const response = await apiClient.get<ApiResponse<PagedResponse<ContractListItem>>>("/contracts", {
      params: cleanParams,
    });
    return response.data;
  },

  async getById(id: string): Promise<ApiResponse<ContractDetail>> {
    const response = await apiClient.get<ApiResponse<ContractDetail>>(`/contracts/${id}`);
    return response.data;
  },

  async create(payload: CreateContractRequest): Promise<ApiResponse<ContractDetail>> {
    const response = await apiClient.post<ApiResponse<ContractDetail>>("/contracts", payload);
    return response.data;
  },

  async activate(id: string): Promise<ApiResponse<ContractDetail>> {
    const response = await apiClient.post<ApiResponse<ContractDetail>>(`/contracts/${id}/activate`, {});
    return response.data;
  },

  async uploadPdf(contractId: string, file: File): Promise<ApiResponse<ContractPdfStatus>> {
    const formData = new FormData();
    formData.append("file", file);

    const response = await apiClient.post<ApiResponse<ContractPdfStatus>>(
      `/contracts/${contractId}/upload-pdf`,
      formData,
      {
        headers: { "Content-Type": "multipart/form-data" },
        timeout: 30000,
      }
    );
    return response.data;
  },

  async getPdfUrl(contractId: string): Promise<ApiResponse<ContractPdfSignedUrlResponse>> {
    const response = await apiClient.get<ApiResponse<ContractPdfSignedUrlResponse>>(
      `/contracts/${contractId}/pdf-url`
    );
    return response.data;
  },

  async renew(
    contractId: string,
    payload: RenewContractRequest
  ): Promise<ApiResponse<ContractDetail>> {
    const response = await apiClient.post<ApiResponse<ContractDetail>>(
      `/contracts/${contractId}/renew`,
      payload
    );
    return response.data;
  },

  async terminate(
    contractId: string,
    payload: TerminateContractRequest
  ): Promise<ApiResponse<TerminateContractResponse>> {
    const response = await apiClient.post<ApiResponse<TerminateContractResponse>>(
      `/contracts/${contractId}/terminate`,
      payload
    );
    return response.data;
  },

  async getExpiringSoon(withinDays = 30): Promise<ApiResponse<ExpiringContractSummary[]>> {
    const response = await apiClient.get<ApiResponse<ExpiringContractSummary[]>>(
      "/contracts/expiring-soon",
      {
        params: { withinDays },
      }
    );
    return response.data;
  },

  async runExpiryReminders(): Promise<ApiResponse<ContractExpiryReminderRunResult>> {
    const response = await apiClient.post<ApiResponse<ContractExpiryReminderRunResult>>(
      "/contracts/run-expiry-reminders",
      {}
    );
    return response.data;
  },
};

export const electricityApi = {
  async getSheet(params?: {
    buildingId?: string;
    billingMonth?: string;
  }): Promise<ApiResponse<ElectricityBuildingSheet>> {
    const cleanParams: Record<string, string> = {};
    if (params?.buildingId) cleanParams.buildingId = params.buildingId;
    if (params?.billingMonth) cleanParams.billingMonth = params.billingMonth;

    const response = await apiClient.get<ApiResponse<ElectricityBuildingSheet>>(
      "/electricity-readings",
      { params: cleanParams }
    );
    return response.data;
  },

  async upsert(
    payload: UpsertElectricityReadingRequest
  ): Promise<ApiResponse<UpsertElectricityReadingResponse>> {
    const response = await apiClient.post<ApiResponse<UpsertElectricityReadingResponse>>(
      "/electricity-readings",
      payload
    );
    return response.data;
  },

  async upsertWithPhoto(
    payload: UpsertElectricityReadingRequest,
    meterPhoto: File
  ): Promise<ApiResponse<UpsertElectricityReadingResponse>> {
    const formData = new FormData();
    formData.append("roomId", payload.roomId);
    formData.append("billingMonth", payload.billingMonth);
    formData.append("newIndex", String(payload.newIndex));
    if (typeof payload.oldIndexOverride === "number") {
      formData.append("oldIndexOverride", String(payload.oldIndexOverride));
    }
    if (payload.clientSyncId) {
      formData.append("clientSyncId", payload.clientSyncId);
    }
    if (payload.recordedAt) {
      formData.append("recordedAt", payload.recordedAt);
    }
    formData.append("meterPhoto", meterPhoto);

    const response = await apiClient.post<ApiResponse<UpsertElectricityReadingResponse>>(
      "/electricity-readings/with-photo",
      formData,
      {
        headers: { "Content-Type": "multipart/form-data" },
        timeout: 30000,
      }
    );
    return response.data;
  },

  async getPhotoUrl(readingId: string): Promise<ApiResponse<MeterPhotoSignedUrlResponse>> {
    const response = await apiClient.get<ApiResponse<MeterPhotoSignedUrlResponse>>(
      `/electricity-readings/${readingId}/photo-url`
    );
    return response.data;
  },

  async syncBatch(
    payload: SyncElectricityReadingsBatchRequest
  ): Promise<ApiResponse<SyncElectricityReadingsBatchResponse>> {
    const response = await apiClient.post<ApiResponse<SyncElectricityReadingsBatchResponse>>(
      "/electricity-readings/sync-batch",
      payload
    );
    return response.data;
  },

  async getRoomHistory(
    roomId: string,
    months = 12
  ): Promise<ApiResponse<RoomElectricityHistory>> {
    const response = await apiClient.get<ApiResponse<RoomElectricityHistory>>(
      `/rooms/${roomId}/electricity-history`,
      { params: { months } }
    );
    return response.data;
  },

  async getRoomUtilityPreview(
    roomId: string,
    billingMonth?: string
  ): Promise<ApiResponse<RoomUtilityPreview>> {
    const response = await apiClient.get<ApiResponse<RoomUtilityPreview>>(
      `/electricity-readings/rooms/${roomId}/utility-preview`,
      { params: billingMonth ? { billingMonth } : undefined }
    );
    return response.data;
  },
};

export const utilityPricesApi = {
  async get(): Promise<ApiResponse<UtilityPrices>> {
    const response = await apiClient.get<ApiResponse<UtilityPrices>>("/utility-prices");
    return response.data;
  },

  async update(payload: UpdateUtilityPricesRequest): Promise<ApiResponse<UtilityPrices>> {
    const response = await apiClient.put<ApiResponse<UtilityPrices>>("/utility-prices", payload);
    return response.data;
  },
};

export const invoicesApi = {
  async list(params?: InvoiceListQueryParams): Promise<ApiResponse<InvoiceListResult>> {
    const cleanParams: Record<string, string | number> = {};
    if (params?.billingMonth) cleanParams.billingMonth = params.billingMonth;
    if (params?.buildingId) cleanParams.buildingId = params.buildingId;
    if (params?.status) cleanParams.status = params.status;
    if (params?.search?.trim()) cleanParams.search = params.search.trim();
    if (params?.page) cleanParams.page = params.page;
    if (params?.pageSize) cleanParams.pageSize = params.pageSize;

    const response = await apiClient.get<ApiResponse<InvoiceListResult>>("/invoices", {
      params: cleanParams,
    });
    return response.data;
  },

  async getById(id: string): Promise<ApiResponse<InvoiceDetail>> {
    const response = await apiClient.get<ApiResponse<InvoiceDetail>>(`/invoices/${id}`);
    return response.data;
  },

  async generateMonthly(
    payload: GenerateMonthlyInvoicesRequest
  ): Promise<ApiResponse<GenerateMonthlyInvoicesResult>> {
    const response = await apiClient.post<ApiResponse<GenerateMonthlyInvoicesResult>>(
      "/invoices/generate-monthly",
      payload
    );
    return response.data;
  },

  async addExtraFee(
    invoiceId: string,
    payload: UpsertInvoiceExtraFeeRequest
  ): Promise<ApiResponse<InvoiceExtraFeesMutationResponse>> {
    const response = await apiClient.post<ApiResponse<InvoiceExtraFeesMutationResponse>>(
      `/invoices/${invoiceId}/extra-fees`,
      payload
    );
    return response.data;
  },

  async updateExtraFee(
    invoiceId: string,
    feeId: string,
    payload: UpsertInvoiceExtraFeeRequest
  ): Promise<ApiResponse<InvoiceExtraFeesMutationResponse>> {
    const response = await apiClient.put<ApiResponse<InvoiceExtraFeesMutationResponse>>(
      `/invoices/${invoiceId}/extra-fees/${feeId}`,
      payload
    );
    return response.data;
  },

  async deleteExtraFee(
    invoiceId: string,
    feeId: string
  ): Promise<ApiResponse<InvoiceExtraFeesMutationResponse>> {
    const response = await apiClient.delete<ApiResponse<InvoiceExtraFeesMutationResponse>>(
      `/invoices/${invoiceId}/extra-fees/${feeId}`
    );
    return response.data;
  },

  async send(invoiceId: string): Promise<ApiResponse<SendInvoiceResponse>> {
    const response = await apiClient.post<ApiResponse<SendInvoiceResponse>>(
      `/invoices/${invoiceId}/send`,
      {}
    );
    return response.data;
  },

  async sendBatch(
    payload: SendInvoicesBatchRequest
  ): Promise<ApiResponse<SendInvoicesBatchResponse>> {
    const response = await apiClient.post<ApiResponse<SendInvoicesBatchResponse>>(
      "/invoices/send-batch",
      payload
    );
    return response.data;
  },

  async getQr(invoiceId: string): Promise<ApiResponse<InvoiceQrPayment>> {
    const response = await apiClient.get<ApiResponse<InvoiceQrPayment>>(
      `/invoices/${invoiceId}/qr`
    );
    return response.data;
  },

  async markCashPaid(
    invoiceId: string,
    payload?: MarkCashPaidRequest
  ): Promise<ApiResponse<MarkCashPaidResponse>> {
    const response = await apiClient.post<ApiResponse<MarkCashPaidResponse>>(
      `/invoices/${invoiceId}/mark-cash-paid`,
      payload ?? {}
    );
    return response.data;
  },

  async getOverdue(buildingId?: string): Promise<ApiResponse<OverdueInvoiceSummary[]>> {
    const cleanParams: Record<string, string> = {};
    if (buildingId) cleanParams.buildingId = buildingId;

    const response = await apiClient.get<ApiResponse<OverdueInvoiceSummary[]>>(
      "/invoices/overdue",
      { params: cleanParams }
    );
    return response.data;
  },

  async runOverdueCheck(): Promise<ApiResponse<ProcessOverdueInvoicesResult>> {
    const response = await apiClient.post<ApiResponse<ProcessOverdueInvoicesResult>>(
      "/invoices/run-overdue-check",
      {}
    );
    return response.data;
  },

  async getPdfBlob(invoiceId: string): Promise<Blob> {
    const response = await apiClient.get<Blob>(`/invoices/${invoiceId}/pdf`, {
      responseType: "blob",
      timeout: 30000,
    });
    return response.data;
  },
};

export const ticketsApi = {
  async list(
    params?: TicketListQueryParams
  ): Promise<ApiResponse<PagedResponse<TicketSummary>>> {
    const cleanParams: Record<string, string | number> = {};
    if (params?.buildingId) cleanParams.buildingId = params.buildingId;
    if (params?.status) cleanParams.status = params.status;
    if (params?.severity) cleanParams.severity = params.severity;
    if (params?.search?.trim()) cleanParams.search = params.search.trim();
    if (params?.page) cleanParams.page = params.page;
    if (params?.pageSize) cleanParams.pageSize = params.pageSize;

    const response = await apiClient.get<ApiResponse<PagedResponse<TicketSummary>>>(
      "/tickets",
      { params: cleanParams }
    );
    return response.data;
  },

  async getById(ticketId: string): Promise<ApiResponse<TicketDetail>> {
    const response = await apiClient.get<ApiResponse<TicketDetail>>(`/tickets/${ticketId}`);
    return response.data;
  },

  async create(payload: CreateTicketPayload): Promise<ApiResponse<TicketDetail>> {
    const formData = new FormData();
    formData.append("title", payload.title.trim());
    formData.append("description", payload.description.trim());
    formData.append("severity", payload.severity);

    if (payload.images && payload.images.length > 0) {
      for (const file of payload.images) {
        formData.append("images", file);
      }
    }

    const response = await apiClient.post<ApiResponse<TicketDetail>>("/tickets", formData, {
      headers: {
        "Content-Type": "multipart/form-data",
      },
      timeout: 30000,
    });
    return response.data;
  },

  async updateStatus(
    ticketId: string,
    payload: UpdateTicketStatusRequest
  ): Promise<ApiResponse<TicketDetail>> {
    const response = await apiClient.patch<ApiResponse<TicketDetail>>(
      `/tickets/${ticketId}/status`,
      payload
    );
    return response.data;
  },

  async addComment(
    ticketId: string,
    payload: CreateTicketCommentRequest
  ): Promise<ApiResponse<TicketCommentItem>> {
    const response = await apiClient.post<ApiResponse<TicketCommentItem>>(
      `/tickets/${ticketId}/comments`,
      payload
    );
    return response.data;
  },

  async rate(
    ticketId: string,
    payload: RateTicketRequest
  ): Promise<ApiResponse<TicketDetail>> {
    const response = await apiClient.post<ApiResponse<TicketDetail>>(
      `/tickets/${ticketId}/rating`,
      payload
    );
    return response.data;
  },
};

export const notificationsApi = {
  async list(
    params?: NotificationListQueryParams
  ): Promise<ApiResponse<NotificationInboxResponse>> {
    const cleanParams: Record<string, string | number | boolean> = {};
    if (params?.unreadOnly !== undefined) cleanParams.unreadOnly = params.unreadOnly;
    if (params?.type) cleanParams.type = params.type;
    if (params?.page) cleanParams.page = params.page;
    if (params?.pageSize) cleanParams.pageSize = params.pageSize;

    const response = await apiClient.get<ApiResponse<NotificationInboxResponse>>(
      "/notifications",
      { params: cleanParams }
    );
    return response.data;
  },

  async markAsRead(
    notificationId: string
  ): Promise<ApiResponse<MarkNotificationsReadResponse>> {
    const response = await apiClient.patch<ApiResponse<MarkNotificationsReadResponse>>(
      `/notifications/${notificationId}/read`,
      {}
    );
    return response.data;
  },

  async markAllAsRead(): Promise<ApiResponse<MarkNotificationsReadResponse>> {
    const response = await apiClient.patch<ApiResponse<MarkNotificationsReadResponse>>(
      "/notifications/read-all",
      {}
    );
    return response.data;
  },

  async broadcast(
    payload: BroadcastBuildingNotificationRequest
  ): Promise<ApiResponse<BroadcastNotificationResult>> {
    const response = await apiClient.post<ApiResponse<BroadcastNotificationResult>>(
      "/notifications/broadcast",
      payload
    );
    return response.data;
  },
};

export const dashboardApi = {
  async getSummary(
    params?: DashboardSummaryQueryParams
  ): Promise<ApiResponse<DashboardSummary>> {
    const cleanParams: Record<string, string> = {};
    if (params?.buildingId) cleanParams.buildingId = params.buildingId;
    if (params?.billingMonth) cleanParams.billingMonth = params.billingMonth;

    const response = await apiClient.get<ApiResponse<DashboardSummary>>(
      "/dashboard/summary",
      { params: cleanParams }
    );
    return response.data;
  },
};

export const reportsApi = {
  async getRevenue(
    params?: RevenueReportQueryParams
  ): Promise<ApiResponse<RevenueReport>> {
    const cleanParams: Record<string, string | number> = {};
    if (params?.months) cleanParams.months = params.months;
    if (params?.buildingId) cleanParams.buildingId = params.buildingId;

    const response = await apiClient.get<ApiResponse<RevenueReport>>(
      "/reports/revenue",
      { params: cleanParams }
    );
    return response.data;
  },

  async getOverdueDebts(
    buildingId?: string
  ): Promise<ApiResponse<OverdueDebtsReport>> {
    const cleanParams: Record<string, string> = {};
    if (buildingId) cleanParams.buildingId = buildingId;

    const response = await apiClient.get<ApiResponse<OverdueDebtsReport>>(
      "/reports/overdue-debts",
      { params: cleanParams }
    );
    return response.data;
  },

  async getOccupancy(
    params?: RevenueReportQueryParams
  ): Promise<ApiResponse<OccupancyReport>> {
    const cleanParams: Record<string, string | number> = {};
    if (params?.months) cleanParams.months = params.months;
    if (params?.buildingId) cleanParams.buildingId = params.buildingId;

    const response = await apiClient.get<ApiResponse<OccupancyReport>>(
      "/reports/occupancy",
      { params: cleanParams }
    );
    return response.data;
  },

  async downloadExcel(params: {
    reportType: ExportReportType;
    months?: number;
    buildingId?: string;
  }): Promise<{ fileName: string; blob: Blob }> {
    const cleanParams: Record<string, string | number> = {
      reportType: params.reportType,
    };
    if (params.months) cleanParams.months = params.months;
    if (params.buildingId) cleanParams.buildingId = params.buildingId;

    const response = await apiClient.get<Blob>("/reports/export-excel", {
      params: cleanParams,
      responseType: "blob",
    });

    const disposition = String(response.headers["content-disposition"] ?? "");
    const match = disposition.match(/filename\*?=(?:UTF-8'')?["']?([^"';]+)["']?/i);
    const fileName = match?.[1]
      ? decodeURIComponent(match[1])
      : `MBHMS_BaoCao_${params.reportType}.xlsx`;

    return { fileName, blob: response.data };
  },
};

/**
 * Chuẩn hóa đường dẫn ảnh/tệp: giữ nguyên URL đầy đủ (Supabase/Signed URL) hoặc ghép origin Backend khi dùng dev fallback cục bộ.
 */
export function resolveMediaUrl(rawUrl?: string | null): string {
  if (!rawUrl) return "";
  if (rawUrl.startsWith("http://") || rawUrl.startsWith("https://") || rawUrl.startsWith("blob:") || rawUrl.startsWith("data:")) {
    return rawUrl;
  }
  const apiOrigin = API_BASE_URL.replace(/\/api\/?$/, "");
  const normalizedPath = rawUrl.startsWith("/") ? rawUrl : `/${rawUrl}`;
  return `${apiOrigin}${normalizedPath}`;
}

/**
 * Gọi API kiểm tra trạng thái sức khỏe của Backend .NET 10 (NFR-13)
 */
export async function getHealthStatus(): Promise<ApiResponse<HealthCheckData>> {
  const response = await apiClient.get<ApiResponse<HealthCheckData>>("/health");
  return response.data;
}
