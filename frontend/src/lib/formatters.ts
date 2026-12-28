import { RoomStatus, InvoiceStatus } from "@/types/domain";

/**
 * Định dạng số nguyên có dấu "." ngăn cách hàng nghìn theo chuẩn Việt Nam (không phụ thuộc locale trình duyệt)
 * Ví dụ: 2500000 -> "2.500.000"
 */
export function formatNumberDot(value: number): string {
  if (value === null || value === undefined || !Number.isFinite(value)) {
    return "0";
  }
  const isNegative = value < 0;
  const digits = String(Math.round(Math.abs(value)));
  const formatted = digits.replace(/\B(?=(\d{3})+(?!\d))/g, ".");
  return isNegative ? `-${formatted}` : formatted;
}

/**
 * NFR-12: Định dạng tiền VNĐ có dấu "." ngăn cách 3 chữ số và ký hiệu ₫ chuẩn Việt Nam
 * Ví dụ: 2500000 -> "2.500.000₫"
 */
export function formatVND(amount: number): string {
  if (amount === null || amount === undefined || !Number.isFinite(amount)) {
    return "0₫";
  }
  return `${formatNumberDot(amount)}₫`;
}

/**
 * Định dạng giá trị đang nhập trong ô tiền tệ với dấu "." ngăn cách mỗi 3 chữ số
 * Ví dụ: "2500000" -> "2.500.000"
 */
export function formatVNDInput(value: string | number | null | undefined): string {
  if (value === null || value === undefined) return "";
  const raw =
    typeof value === "number"
      ? Number.isFinite(value)
        ? String(Math.round(Math.abs(value)))
        : ""
      : String(value);
  const digits = raw.replace(/\D/g, "");
  if (!digits) return "";
  const normalized = digits.replace(/^0+(?=\d)/, "");
  return normalized.replace(/\B(?=(\d{3})+(?!\d))/g, ".");
}

/**
 * Chuyển chuỗi tiền có dấu "." ngăn cách thành số nguyên VNĐ
 * Ví dụ: "2.500.000" -> 2500000
 */
export function parseVNDInput(value: string | number | null | undefined): number {
  if (value === null || value === undefined) return Number.NaN;
  if (typeof value === "number") return value;
  const digits = value.replace(/\D/g, "");
  if (!digits) return Number.NaN;
  return Number(digits);
}

/**
 * NFR-13: Định dạng ngày theo chuẩn Việt Nam dd/MM/yyyy
 * Cố định múi giờ Asia/Ho_Chi_Minh
 */
export function formatDateVN(date: string | Date): string {
  if (!date) return "";
  const d = typeof date === "string" ? new Date(date) : date;
  if (isNaN(d.getTime())) return "";

  return new Intl.DateTimeFormat("vi-VN", {
    timeZone: "Asia/Ho_Chi_Minh",
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
  }).format(d);
}

/**
 * NFR-13: Định dạng ngày giờ HH:mm dd/MM/yyyy theo múi giờ Việt Nam
 */
export function formatDateTimeVN(date: string | Date): string {
  if (!date) return "";
  const d = typeof date === "string" ? new Date(date) : date;
  if (isNaN(d.getTime())) return "";

  return new Intl.DateTimeFormat("vi-VN", {
    timeZone: "Asia/Ho_Chi_Minh",
    hour: "2-digit",
    minute: "2-digit",
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour12: false,
  }).format(d);
}

/**
 * FR-04: Nhãn trạng thái phòng bằng tiếng Việt
 */
export function getRoomStatusLabel(status: RoomStatus): string {
  switch (status) {
    case RoomStatus.Available:
      return "Phòng trống";
    case RoomStatus.Rented:
      return "Đang thuê";
    case RoomStatus.Reserved:
      return "Đã đặt cọc";
    case RoomStatus.Maintenance:
      return "Đang sửa chữa";
    default:
      return "Không xác định";
  }
}

/**
 * Màu sắc trạng thái phòng theo chuẩn thiết kế PRODUCT.md / DESIGN.md
 */
export function getRoomStatusBadgeClass(status: RoomStatus): string {
  switch (status) {
    case RoomStatus.Available:
      return "bg-emerald-50 text-emerald-700 border-emerald-200";
    case RoomStatus.Rented:
      return "bg-blue-50 text-blue-700 border-blue-200";
    case RoomStatus.Reserved:
      return "bg-amber-50 text-amber-700 border-amber-200";
    case RoomStatus.Maintenance:
      return "bg-rose-50 text-rose-700 border-rose-200";
    default:
      return "bg-slate-100 text-slate-700 border-slate-200";
  }
}

/**
 * FR-27: Nhãn trạng thái hóa đơn bằng tiếng Việt
 */
export function getInvoiceStatusLabel(status: InvoiceStatus): string {
  switch (status) {
    case InvoiceStatus.Pending:
      return "Chờ thanh toán";
    case InvoiceStatus.Paid:
      return "Đã thanh toán";
    case InvoiceStatus.Overdue:
      return "Quá hạn";
    case InvoiceStatus.Cancelled:
      return "Đã hủy";
    default:
      return "Không xác định";
  }
}

/**
 * Trả về badge variant chuẩn cho shadcn/ui Badge
 */
export function getRoomStatusBadgeVariant(
  status: RoomStatus
): "default" | "secondary" | "destructive" | "outline" | "success" | "info" | "warning" {
  switch (status) {
    case RoomStatus.Available:
      return "success";
    case RoomStatus.Rented:
      return "info";
    case RoomStatus.Reserved:
      return "warning";
    case RoomStatus.Maintenance:
      return "destructive";
    default:
      return "default";
  }
}

