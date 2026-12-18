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
  roomNumber: string;
  roomType: RoomTypeCode;
  areaSquareMeters: number;
  basePrice: number;
  maxOccupants: number;
  status: RoomStatusCode;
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
