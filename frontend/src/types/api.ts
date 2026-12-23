import type { AuthUser } from "./domain";

export interface ApiResponse<T = unknown> {
  success: boolean;
  message: string;
  data: T | null;
  errors: Record<string, string[]> | unknown | null;
  timestamp: string;
}

export interface PagedResponse<T> {
  items: T[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export interface HealthCheckData {
  status: string;
  database?: string;
  service: string;
  version: string;
  timeZone: string;
  serverTime: string;
}

export interface LoginRequest {
  email: string;
  password: string;
  rememberMe: boolean;
}

export interface LoginResponse {
  accessToken: string;
  tokenType: string;
  expiresIn: number;
  user: AuthUser;
}

export interface ActivateAccountRequest {
  activationToken: string;
  newPassword: string;
  confirmPassword: string;
}

export interface ActivateAccountResponse {
  email: string;
  activatedAt: string;
}

export interface ForgotPasswordRequest {
  email: string;
}

export interface ResetPasswordRequest {
  email: string;
  resetToken: string;
  newPassword: string;
  confirmPassword: string;
}

export interface ResetPasswordResponse {
  resetAt: string;
}

export interface BuildingSummary {
  id: string;
  name: string;
  address: string;
  totalRooms: number;
  managerId: string;
  managerName: string;
}

export interface ManagerAccount {
  id: string;
  fullName: string;
  email: string;
  phoneNumber: string;
  role: string;
  isActive: boolean;
  assignedBuildings: BuildingSummary[];
}

export interface ManagerListResponse {
  managers: ManagerAccount[];
  availableBuildings: BuildingSummary[];
}

export interface CreateManagerRequest {
  fullName: string;
  email: string;
  phoneNumber: string;
  initialPassword: string;
  buildingIds: string[];
}

export interface UpdateManagerRequest {
  fullName: string;
  phoneNumber: string;
  isActive: boolean;
  buildingIds: string[];
}

export interface UpdateManagerBuildingsRequest {
  buildingIds: string[];
}

export interface ProvisionTenantAccountRequest {
  tenantId: string;
  email: string;
}

export interface ProvisionTenantAccountResponse {
  userId: string;
  tenantId: string;
  email: string;
  activationEmailSent: boolean;
}

export interface UserProfile {
  id: string;
  email: string;
  fullName: string;
  phoneNumber: string;
  role: string;
  updatedAt: string;
}

export interface UpdateProfileRequest {
  fullName: string;
  phoneNumber: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

export type RoomTypeCode = "SINGLE" | "DOUBLE" | "FAMILY";
export type RoomStatusCode = "EMPTY" | "OCCUPIED" | "DEPOSITED" | "MAINTENANCE";

export interface BuildingItem {
  id: string;
  name: string;
  address: string;
  totalRooms: number;
  activeRoomsCount: number;
  occupiedRoomsCount: number;
  emptyRoomsCount: number;
  depositedRoomsCount: number;
  maintenanceRoomsCount: number;
  managerId: string;
  managerName: string;
  createdAt: string;
  updatedAt: string;
}

export interface CreateBuildingRequest {
  name: string;
  address: string;
  totalRooms: number;
  managerId?: string | null;
}

export interface UpdateBuildingRequest {
  name: string;
  address: string;
  totalRooms: number;
  managerId?: string | null;
}

export interface RoomImageItem {
  id: string;
  imageUrl: string;
  isPrimary: boolean;
  displayOrder: number;
}

export interface RoomActiveContractSummary {
  contractId: string;
  contractCode: string;
  representativeName: string;
  currentOccupants: number;
  startDate: string;
  endDate: string;
}

export interface RoomItem {
  id: string;
  buildingId: string;
  buildingName: string;
  roomNumber: string;
  roomType: RoomTypeCode;
  roomTypeLabel: string;
  areaSquareMeters: number;
  basePrice: number;
  maxOccupants: number;
  status: RoomStatusCode;
  statusLabel: string;
  imagesCount: number;
  activeRepresentativeName: string | null;
  updatedAt: string;
}

export interface RoomDetailItem {
  id: string;
  buildingId: string;
  buildingName: string;
  roomNumber: string;
  roomType: RoomTypeCode;
  roomTypeLabel: string;
  areaSquareMeters: number;
  basePrice: number;
  maxOccupants: number;
  status: RoomStatusCode;
  statusLabel: string;
  images: RoomImageItem[];
  activeContract: RoomActiveContractSummary | null;
  createdAt: string;
  updatedAt: string;
}

export interface CreateRoomRequest {
  buildingId: string;
  floor?: number;
  roomNumber?: string;
  roomType: RoomTypeCode;
  areaSquareMeters: number;
  basePrice: number;
  maxOccupants: number;
  status: RoomStatusCode;
}

export interface NextRoomCodeResponse {
  buildingId: string;
  buildingPrefix: string;
  floor: number;
  nextRoomNumber: string;
}

export interface UpdateRoomRequest {
  buildingId: string;
  roomNumber: string;
  roomType: RoomTypeCode;
  areaSquareMeters: number;
  basePrice: number;
  maxOccupants: number;
  status: RoomStatusCode;
}

export interface RoomQueryParams {
  buildingId?: string;
  roomType?: RoomTypeCode | "";
  status?: RoomStatusCode | "";
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface RoomGridSummary {
  totalRooms: number;
  emptyCount: number;
  occupiedCount: number;
  depositedCount: number;
  maintenanceCount: number;
}

export interface RoomGridCell {
  id: string;
  roomNumber: string;
  roomType: RoomTypeCode;
  roomTypeLabel: string;
  areaSquareMeters: number;
  basePrice: number;
  status: RoomStatusCode;
  statusLabel: string;
  currentOccupants: number;
  maxOccupants: number;
  representativeName: string | null;
  contractEndDate: string | null;
  primaryImageUrl: string | null;
  imagesCount: number;
}

export interface RoomGridBuildingGroup {
  buildingId: string;
  buildingName: string;
  managerName: string;
  roomsCount: number;
  rooms: RoomGridCell[];
}

export interface RoomGridResponse {
  summary: RoomGridSummary;
  buildings: RoomGridBuildingGroup[];
}

export interface RoomGridQueryParams {
  buildingId?: string;
  status?: RoomStatusCode | "";
  search?: string;
}

// ==========================================
// Module 2: Hồ sơ Khách thuê & Ảnh CCCD (FR-07, BR-13, NFR-06)
// ==========================================

export interface TenantContractSummary {
  contractId: string;
  contractCode: string;
  roomId: string;
  roomNumber: string;
  buildingId: string;
  buildingName: string;
  status: string;
  statusLabel: string;
  startDate: string;
  endDate: string;
  isRepresentative: boolean;
}

export interface TenantListItem {
  id: string;
  fullName: string;
  identityNumber: string;
  phoneNumber: string;
  email: string | null;
  dateOfBirth: string | null;
  permanentAddress: string | null;
  hasIdCardFront: boolean;
  hasIdCardBack: boolean;
  hasUserAccount: boolean;
  isUserActive: boolean;
  userId: string | null;
  activeRoomNumber: string | null;
  activeBuildingName: string | null;
  activeContractCode: string | null;
  createdAt: string;
}

export interface TenantDetail extends TenantListItem {
  updatedAt: string;
  contracts: TenantContractSummary[];
}

export interface TenantListQueryParams {
  search?: string;
  buildingId?: string;
  hasUserAccount?: boolean | null;
  page?: number;
  pageSize?: number;
}

export interface CreateTenantRequest {
  fullName: string;
  identityNumber: string;
  phoneNumber: string;
  email?: string | null;
  dateOfBirth?: string | null;
  permanentAddress?: string | null;
}

export type UpdateTenantRequest = CreateTenantRequest;

export interface TenantIdCardStatus {
  tenantId: string;
  hasIdCardFront: boolean;
  hasIdCardBack: boolean;
}

export interface TenantIdCardSignedUrlResponse {
  tenantId: string;
  frontSignedUrl: string | null;
  backSignedUrl: string | null;
  expiresInSeconds: number;
}

export interface TenantConflictErrorData {
  ruleCode?: string;
  existingTenantId?: string;
  existingTenantName?: string;
}

// ==========================================
// Module 2: Hợp đồng Thuê phòng (FR-08..FR-14, BR-06, BR-10, BR-12)
// ==========================================

export type ContractStatusCode = "DRAFT" | "ACTIVE" | "EXPIRED" | "TERMINATED";

export interface ContractRoomSummary {
  id: string;
  roomNumber: string;
  buildingId: string;
  buildingName: string;
  roomType: RoomTypeCode;
  roomTypeLabel: string;
  maxOccupants: number;
  roomStatus: RoomStatusCode;
}

export interface ContractTenantSummary {
  id: string;
  fullName: string;
  phoneNumber: string;
  identityNumber: string;
  email: string | null;
}

export interface ContractMemberItem {
  id: string;
  tenantId: string | null;
  fullName: string;
  identityNumber: string | null;
  phoneNumber: string | null;
  relationship: string | null;
  joinedAt: string;
}

export interface ContractListItem {
  id: string;
  contractCode: string;
  status: ContractStatusCode;
  statusLabel: string;
  roomId: string;
  roomNumber: string;
  buildingId: string;
  buildingName: string;
  representativeTenantId: string;
  representativeName: string;
  representativePhone: string;
  currentOccupants: number;
  maxOccupants: number;
  startDate: string;
  endDate: string;
  monthlyRent: number;
  depositAmount: number;
  vehicleCount: number;
  hasSignedPdf: boolean;
  createdAt: string;
}

export interface ContractDetail {
  id: string;
  contractCode: string;
  status: ContractStatusCode;
  statusLabel: string;
  room: ContractRoomSummary;
  representativeTenant: ContractTenantSummary;
  currentOccupants: number;
  maxOccupants: number;
  startDate: string;
  endDate: string;
  actualEndDate: string | null;
  monthlyRent: number;
  depositAmount: number;
  vehicleCount: number;
  hasSignedPdf: boolean;
  previousContractId: string | null;
  previousContractCode: string | null;
  renewedContractId: string | null;
  renewedContractCode: string | null;
  terminationReason: string | null;
  refundedDepositAmount: number | null;
  members: ContractMemberItem[];
  createdAt: string;
  updatedAt: string;
}

export interface ContractListQueryParams {
  buildingId?: string;
  roomId?: string;
  status?: ContractStatusCode | "";
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface CreateContractMemberInput {
  tenantId?: string | null;
  fullName: string;
  identityNumber?: string | null;
  phoneNumber?: string | null;
  relationship?: string | null;
  joinedAt?: string | null;
}

export interface CreateContractRequest {
  roomId: string;
  representativeTenantId: string;
  startDate: string;
  endDate: string;
  monthlyRent: number;
  depositAmount: number;
  vehicleCount: number;
  activateImmediately: boolean;
  members: CreateContractMemberInput[];
}

export interface ContractPdfStatus {
  contractId: string;
  contractCode: string;
  hasSignedPdf: boolean;
}

export interface ContractPdfSignedUrlResponse {
  contractId: string;
  contractCode: string;
  signedPdfUrl: string;
  expiresInSeconds: number;
}

export interface RenewContractRequest {
  newStartDate: string;
  newEndDate: string;
  newMonthlyRent: number;
  newDepositAmount: number;
  vehicleCount: number;
  copyMembers: boolean;
}

export interface TerminateContractRequest {
  noticeDate: string;
  actualEndDate: string;
  terminationReason: string;
  nextRoomStatus: "EMPTY" | "MAINTENANCE";
}

export interface TerminateContractResponse {
  contractId: string;
  contractCode: string;
  status: ContractStatusCode;
  noticeDays: number;
  depositAmount: number;
  penaltyApplied: boolean;
  penaltyRate: number;
  forfeitedAmount: number;
  refundedDepositAmount: number;
  actualEndDate: string;
  roomNewStatus: RoomStatusCode;
}

export interface ExpiringContractSummary {
  contractId: string;
  contractCode: string;
  roomId: string;
  roomNumber: string;
  buildingId: string;
  buildingName: string;
  representativeName: string;
  representativePhone: string;
  endDate: string;
  daysRemaining: number;
  monthlyRent: number;
}

export interface ContractExpiryReminderRunResult {
  scannedContracts: number;
  notificationsCreated: number;
  emailsSent: number;
  skippedDuplicates: number;
  processedAt: string;
  expiringContracts: ExpiringContractSummary[];
}

// ==========================================
// Module 3: Chỉ số Điện & Ảnh Công tơ (FR-15..FR-20, BR-01, NOTE-06)
// ==========================================

export interface ElectricityReadingCurrent {
  id: string;
  newIndex: number;
  usageKwh: number;
  estimatedAmount: number;
  isAbnormal: boolean;
  abnormalPercentage: number | null;
  abnormalWarningMessage: string | null;
  hasMeterPhoto: boolean;
  clientSyncId: string;
  recordedAt: string;
}

export interface ElectricityRoomReadingRow {
  roomId: string;
  roomNumber: string;
  roomStatus: RoomStatusCode;
  roomStatusLabel: string;
  representativeName: string | null;
  oldIndex: number;
  hasPreviousReading: boolean;
  avgUsageLast3MonthsKwh: number | null;
  isLockedByInvoice: boolean;
  lockedInvoiceStatus: string | null;
  currentReading: ElectricityReadingCurrent | null;
}

export interface ElectricityBuildingSheet {
  buildingId: string;
  buildingName: string;
  billingMonth: string;
  unitPricePerKwh: number;
  totalRooms: number;
  recordedRoomsCount: number;
  abnormalRoomsCount: number;
  totalUsageKwh: number;
  totalEstimatedAmount: number;
  rooms: ElectricityRoomReadingRow[];
}

export interface UpsertElectricityReadingRequest {
  roomId: string;
  billingMonth: string;
  newIndex: number;
  oldIndexOverride?: number | null;
  clientSyncId?: string | null;
  recordedAt?: string | null;
}

export interface UpsertElectricityReadingResponse {
  id: string;
  roomId: string;
  roomNumber: string;
  billingMonth: string;
  oldIndex: number;
  newIndex: number;
  usageKwh: number;
  estimatedAmount: number;
  isAbnormal: boolean;
  abnormalPercentage: number | null;
  abnormalWarningMessage: string | null;
  hasMeterPhoto: boolean;
  clientSyncId: string;
  recordedAt: string;
}

export interface MeterPhotoSignedUrlResponse {
  readingId: string;
  roomNumber: string;
  billingMonth: string;
  signedPhotoUrl: string;
  expiresInSeconds: number;
}

export interface SyncElectricityReadingItem {
  clientSyncId: string;
  roomId: string;
  billingMonth: string;
  newIndex: number;
  oldIndexOverride?: number | null;
  recordedAt?: string | null;
}

export interface SyncElectricityReadingsBatchRequest {
  readings: SyncElectricityReadingItem[];
}

export interface SyncBatchFailedItem {
  clientSyncId: string;
  roomId: string;
  roomNumber: string | null;
  billingMonth: string;
  errorCode: string;
  errorMessage: string;
}

export interface SyncBatchAbnormalAlert {
  roomId: string;
  roomNumber: string;
  billingMonth: string;
  usageKwh: number;
  avgLast3MonthsKwh: number;
  abnormalPercentage: number;
}

export interface SyncElectricityReadingsBatchResponse {
  totalReceived: number;
  syncedCount: number;
  syncedIds: string[];
  alreadySyncedIds: string[];
  failedItems: SyncBatchFailedItem[];
  abnormalAlerts: SyncBatchAbnormalAlert[];
}

export interface UtilityPrices {
  electricityUnitPrice: number;
  waterUnitPricePerPerson: number;
  internetUnitPricePerPerson: number;
  wasteUnitPricePerRoom: number;
  parkingUnitPricePerVehicle: number;
  isCustomized: boolean;
  updatedAt: string | null;
}

export interface UpdateUtilityPricesRequest {
  electricityUnitPrice: number;
  waterUnitPricePerPerson: number;
  internetUnitPricePerPerson: number;
  wasteUnitPricePerRoom: number;
  parkingUnitPricePerVehicle: number;
}

export interface RoomElectricityHistoryItem {
  readingId: string;
  billingMonth: string;
  oldIndex: number;
  newIndex: number;
  usageKwh: number;
  unitPricePerKwh: number;
  amount: number;
  isAbnormal: boolean;
  hasMeterPhoto: boolean;
  recordedAt: string;
}

export interface RoomElectricityHistory {
  roomId: string;
  roomNumber: string;
  buildingName: string;
  requestedMonths: number;
  currentElectricityUnitPrice: number;
  averageMonthlyKwh: number;
  maxMonthlyKwh: number;
  totalKwh: number;
  totalAmount: number;
  abnormalMonthsCount: number;
  items: RoomElectricityHistoryItem[];
}

export interface RoomUtilityPreview {
  roomId: string;
  roomNumber: string;
  buildingName: string;
  billingMonth: string;
  hasActiveContract: boolean;
  contractCode: string | null;
  representativeName: string | null;
  hasElectricityReading: boolean;
  electricityOldIndex: number;
  electricityNewIndex: number;
  roomPrice: number;
  electricityUsageKwh: number;
  electricityUnitPrice: number;
  electricityAmount: number;
  occupantsCount: number;
  waterUnitPricePerPerson: number;
  waterAmount: number;
  internetUnitPricePerPerson: number;
  internetAmount: number;
  wasteUnitPricePerRoom: number;
  wasteAmount: number;
  vehicleCount: number;
  parkingUnitPricePerVehicle: number;
  parkingAmount: number;
  totalUtilitiesAmount: number;
  totalMonthlyEstimate: number;
}

export type InvoiceStatusCode = "DRAFT" | "SENT" | "PAID" | "OVERDUE" | "CANCELLED";
export type PaymentMethodCode = "SEPAY_VIETQR" | "CASH";

export interface GenerateMonthlyInvoicesRequest {
  billingMonth: string;
  buildingId?: string | null;
  allowPartial?: boolean;
}

export interface MissingElectricityRoom {
  roomId: string;
  roomNumber: string;
  buildingName: string;
}

export interface GenerateMonthlyInvoicesResult {
  billingMonth: string;
  generatedCount: number;
  skippedExistingCount: number;
  missingElectricityReadingRooms: MissingElectricityRoom[];
  executionTimeMs: number;
}

export interface InvoiceListQueryParams {
  billingMonth?: string;
  buildingId?: string;
  status?: InvoiceStatusCode | "";
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface InvoiceKpiSummary {
  totalInvoices: number;
  draftCount: number;
  sentCount: number;
  paidCount: number;
  overdueCount: number;
  totalExpectedAmount: number;
  totalPaidAmount: number;
  totalUnpaidAmount: number;
}

export interface InvoiceSummary {
  id: string;
  invoiceCode: string;
  contractId: string;
  billingMonth: string;
  status: InvoiceStatusCode;
  dueDate: string;
  overdueDays: number;
  roomId: string;
  roomNumber: string;
  buildingId: string;
  buildingName: string;
  representativeTenantName: string;
  representativeTenantPhone: string;
  roomPriceSnapshot: number;
  totalUtilitiesAmount: number;
  extraFeesAmount: number;
  totalAmount: number;
  paymentMethod: PaymentMethodCode | null;
  paidAt: string | null;
  createdAt: string;
}

export interface InvoiceListResult {
  invoices: PagedResponse<InvoiceSummary>;
  summary: InvoiceKpiSummary;
}

export interface InvoiceRoomBrief {
  id: string;
  roomNumber: string;
  buildingId: string;
  buildingName: string;
}

export interface InvoiceTenantBrief {
  id: string;
  fullName: string;
  phoneNumber: string;
}

export interface InvoiceLineItems {
  roomPriceSnapshot: number;
  electricityOldIndex: number | null;
  electricityNewIndex: number | null;
  electricityUsageKwh: number;
  electricityPriceSnapshot: number;
  electricityAmount: number;
  waterOccupantsCount: number;
  waterPriceSnapshot: number;
  waterAmount: number;
  internetOccupantsCount: number;
  internetPriceSnapshot: number;
  internetAmount: number;
  wastePriceSnapshot: number;
  wasteAmount: number;
  vehicleCountSnapshot: number;
  parkingPriceSnapshot: number;
  parkingAmount: number;
  extraFeesAmount: number;
}

export interface InvoiceExtraFeeItem {
  id: string;
  feeName: string;
  amount: number;
  description: string | null;
  createdAt: string;
}

export interface InvoicePaymentTransactionItem {
  id: string;
  externalTransactionId: string;
  amount: number;
  paymentMethod: PaymentMethodCode;
  transactionDate: string;
  createdAt: string;
}

export interface InvoiceDetail {
  id: string;
  invoiceCode: string;
  contractId: string;
  billingMonth: string;
  status: InvoiceStatusCode;
  dueDate: string;
  overdueDays: number;
  room: InvoiceRoomBrief;
  representativeTenant: InvoiceTenantBrief;
  lineItems: InvoiceLineItems;
  extraFees: InvoiceExtraFeeItem[];
  paymentTransactions: InvoicePaymentTransactionItem[];
  totalAmount: number;
  paymentMethod: PaymentMethodCode | null;
  paidAt: string | null;
  createdAt: string;
}

export interface UpsertInvoiceExtraFeeRequest {
  feeName: string;
  amount: number;
  description?: string | null;
}

export interface InvoiceExtraFeesMutationResponse {
  invoiceId: string;
  invoiceCode: string;
  extraFeesAmount: number;
  totalAmount: number;
  extraFees: InvoiceExtraFeeItem[];
}

export interface SendInvoiceResponse {
  invoiceId: string;
  invoiceCode: string;
  status: InvoiceStatusCode;
  notificationCreated: boolean;
  emailSent: boolean;
  recipientEmail: string | null;
  emailWarning: string | null;
}

export interface SendInvoicesBatchRequest {
  billingMonth: string;
  buildingId?: string | null;
}

export interface SendInvoicesBatchResponse {
  billingMonth: string;
  sentCount: number;
  notificationsCreated: number;
  emailsSent: number;
  emailsFailedOrSkipped: number;
  sentInvoiceCodes: string[];
}

export interface InvoiceQrPayment {
  invoiceId: string;
  invoiceCode: string;
  status: InvoiceStatusCode;
  totalAmount: number;
  bankCode: string;
  bankName: string;
  accountNumber: string;
  accountHolder: string;
  transferContent: string;
  qrImageUrl: string;
  paidAt: string | null;
}

export interface MarkCashPaidRequest {
  note?: string | null;
}

export interface MarkCashPaidResponse {
  invoiceId: string;
  invoiceCode: string;
  status: InvoiceStatusCode;
  paymentMethod: PaymentMethodCode;
  totalAmount: number;
  paidAt: string;
  transactionId: string;
  externalTransactionId: string;
  notificationCreated: boolean;
  emailSent: boolean;
  emailWarning: string | null;
}

export interface OverdueInvoiceSummary {
  id: string;
  invoiceCode: string;
  billingMonth: string;
  roomId: string;
  roomNumber: string;
  buildingId: string;
  buildingName: string;
  representativeTenantName: string;
  representativeTenantPhone: string;
  dueDate: string;
  overdueDays: number;
  totalAmount: number;
}

export interface ProcessOverdueInvoicesResult {
  scannedCount: number;
  transitionedToOverdueCount: number;
  overdue3DayRemindersSentCount: number;
  notificationsCreated: number;
  emailsSent: number;
  emailsFailedOrSkipped: number;
  processedAt: string;
  transitionedInvoiceCodes: string[];
  remindedInvoiceCodes: string[];
}

export type TicketSeverityCode = "LOW" | "MEDIUM" | "HIGH" | "URGENT";
export type TicketStatusCode = "NEW" | "IN_PROGRESS" | "RESOLVED" | "CLOSED";

export interface TicketListQueryParams {
  buildingId?: string;
  status?: TicketStatusCode | "";
  severity?: TicketSeverityCode | "";
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface TicketImageItem {
  index: number;
  signedUrl: string;
  expiresInSeconds: number;
}

export interface TicketCommentItem {
  id: string;
  userId: string;
  authorName: string;
  authorRole: string;
  content: string;
  createdAt: string;
}

export interface TicketSummary {
  id: string;
  ticketCode: string;
  roomId: string;
  roomNumber: string;
  buildingId: string;
  buildingName: string;
  tenantId: string;
  tenantName: string;
  tenantPhone: string;
  title: string;
  severity: TicketSeverityCode;
  severityLabel: string;
  status: TicketStatusCode;
  statusLabel: string;
  imageCount: number;
  commentCount: number;
  rating: number | null;
  createdAt: string;
  updatedAt: string;
  resolvedAt: string | null;
}

export interface TicketDetail {
  id: string;
  ticketCode: string;
  roomId: string;
  roomNumber: string;
  buildingId: string;
  buildingName: string;
  tenantId: string;
  tenantName: string;
  tenantPhone: string;
  title: string;
  description: string;
  severity: TicketSeverityCode;
  severityLabel: string;
  status: TicketStatusCode;
  statusLabel: string;
  images: TicketImageItem[];
  rating: number | null;
  ratingComment: string | null;
  resolvedAt: string | null;
  createdAt: string;
  updatedAt: string;
  comments: TicketCommentItem[];
}

export interface CreateTicketPayload {
  title: string;
  description: string;
  severity: TicketSeverityCode;
  images?: File[];
}

export interface UpdateTicketStatusRequest {
  status: TicketStatusCode;
}

export interface CreateTicketCommentRequest {
  content: string;
}

export interface RateTicketRequest {
  rating: number;
  ratingComment?: string | null;
}

export type NotificationTypeCode = "INVOICE" | "TICKET" | "CONTRACT" | "SYSTEM";

export interface NotificationListQueryParams {
  unreadOnly?: boolean;
  type?: NotificationTypeCode | "";
  page?: number;
  pageSize?: number;
}

export interface NotificationItem {
  id: string;
  title: string;
  content: string;
  type: NotificationTypeCode;
  typeLabel: string;
  isRead: boolean;
  targetUrl: string;
  createdAt: string;
}

export interface NotificationInboxResponse {
  unreadCount: number;
  page: PagedResponse<NotificationItem>;
}

export interface MarkNotificationsReadResponse {
  unreadCount: number;
  markedCount: number;
}

export interface BroadcastBuildingNotificationRequest {
  buildingId: string;
  title: string;
  content: string;
  sendEmail: boolean;
}

export interface BroadcastNotificationResult {
  buildingId: string;
  buildingName: string;
  title: string;
  recipientCount: number;
  inAppSentCount: number;
  emailSentCount: number;
  emailFailedCount: number;
  sentAt: string;
}

export interface DashboardSummaryQueryParams {
  buildingId?: string;
  billingMonth?: string;
}

export interface DashboardKpis {
  totalRooms: number;
  occupiedRooms: number;
  emptyRooms: number;
  depositedRooms: number;
  maintenanceRooms: number;
  occupancyRatePercent: number;
  monthlyCollectedRevenue: number;
  monthlyExpectedRevenue: number;
  collectionRatePercent: number;
  overdueInvoicesCount: number;
  overdueTotalAmount: number;
  openTicketsCount: number;
  urgentTicketsCount: number;
}

export interface DashboardBuildingBreakdown {
  buildingId: string;
  buildingName: string;
  totalRooms: number;
  occupiedRooms: number;
  emptyRooms: number;
  occupancyRatePercent: number;
  monthlyCollectedRevenue: number;
  overdueInvoicesCount: number;
  openTicketsCount: number;
}

export interface DashboardSummary {
  billingMonth: string;
  buildingId: string | null;
  kpis: DashboardKpis;
  expiringContractsIn30DaysCount: number;
  pendingViewingRequestsCount: number;
  buildings: DashboardBuildingBreakdown[];
  generatedAt: string;
  queryExecutionMs: number;
}

export interface RevenueReportQueryParams {
  months?: number;
  buildingId?: string;
}

export interface RevenueMonthPoint {
  billingMonth: string;
  monthLabel: string;
  paidAmount: number;
  pendingAmount: number;
  overdueAmount: number;
  expectedAmount: number;
  paidCount: number;
  unpaidCount: number;
}

export interface RevenueBestMonth {
  billingMonth: string;
  monthLabel: string;
  paidAmount: number;
}

export interface RevenueReport {
  currency: string;
  months: number;
  buildingId: string | null;
  buildingName: string | null;
  totalCollected12Months: number;
  totalExpected12Months: number;
  totalOverdue12Months: number;
  averageMonthlyRevenue: number;
  bestMonth: RevenueBestMonth | null;
  series: RevenueMonthPoint[];
}

export interface OverdueDebtItem {
  invoiceId: string;
  invoiceCode: string;
  billingMonth: string;
  buildingId: string;
  buildingName: string;
  roomNumber: string;
  tenantName: string;
  tenantPhone: string;
  dueDate: string;
  overdueDays: number;
  totalAmount: number;
}

export interface OverdueDebtsReport {
  buildingId: string | null;
  buildingName: string | null;
  totalOverdueCount: number;
  totalOverdueAmount: number;
  averageOverdueDays: number;
  maxOverdueDays: number;
  items: OverdueDebtItem[];
}

export interface BuildingOccupancyItem {
  buildingId: string;
  buildingName: string;
  totalRooms: number;
  occupiedRooms: number;
  emptyRooms: number;
  depositedRooms: number;
  maintenanceRooms: number;
  occupancyRatePercent: number;
}

export interface MonthlyOccupancyPoint {
  billingMonth: string;
  monthLabel: string;
  totalRooms: number;
  occupiedRooms: number;
  occupancyRatePercent: number;
}

export interface OccupancyReport {
  months: number;
  buildingId: string | null;
  buildingName: string | null;
  totalRooms: number;
  occupiedRooms: number;
  emptyRooms: number;
  currentOccupancyRatePercent: number;
  buildings: BuildingOccupancyItem[];
  monthlySeries: MonthlyOccupancyPoint[];
}

export type ExportReportType = "revenue" | "overdue-debts" | "occupancy";
