# MBHMS Design System & UI Specifications (DESIGN.md)

> **Dự án:** Mini Boarding House Management System (MBHMS)  
> **Phiên bản:** 2.0 (Chính thức áp dụng chuẩn **UI/UX Pro Max — Minimalism & Swiss Style • Trust Teal `#0F766E`**)  
> **Nguyên tắc cốt lõi:** App Shell chuẩn xác (`Dark Pine Sidebar` + `Filterable Grid` + `Detail Inspector`), Mobile-First ($360\text{px} - 375\text{px}$), Tác vụ nhanh $\le 3$ chạm, 100% Tiếng Việt có dấu chuẩn mực, Ngoại tuyến linh hoạt (`Dexie.js`).

---

## 1. Triết lý Thiết kế (Design Principles — UI/UX Pro Max + Swiss Style)

1. **Minimalism & Swiss Operational Clarity:**
   - Ưu tiên tốc độ quét thông tin cho Chủ trọ/Quản lý bằng cấu trúc **App Shell (`Sidebar #0B2524` + `Canvas #F4F7F6` + `Card #FFFFFF` viền `1px #D9E4E2`)** và **Inspector Detail Panel** không rời ngữ cảnh.
   - Bỏ hiệu ứng đổ bóng nặng, bỏ emoji thay biểu tượng (100% Lucide SVG nét đồng nhất `1.8px`), không dựa vào màu sắc đơn thuần (`color-not-only`: kết hợp vạch màu trái `3.5px` + chấm tròn/icon + nhãn chữ).
2. **Mobile-First & One-Hand Reachability ($360\text{px} - 375\text{px}$):**
   - Thiết kế ưu tiên tuyệt đối cho màn hình điện thoại từ chiều rộng nhỏ nhất $360\text{px}$ (`NFR-08`).
   - Mọi nút bấm, link điều hướng và vùng chạm phải đạt kích thước tối thiểu **$44 \times 44\text{px}$** (`NFR-07`), khoảng cách tối thiểu `8px` giữa các nút chạm.
   - Các tác vụ thường nhật của Quản lý (ghi số điện nước) và Khách thuê (quét SePay VietQR trả tiền trong 1–2 chạm, báo sự cố) hoàn tất tối đa trong **3 lần chạm**.
3. **Bản địa hóa 100% Tiếng Việt Chuẩn mực (`NFR-12`):**
   - Không pha tạp tiếng Anh nửa vời ở các nút bấm hoặc thông báo lỗi.
   - Định dạng tiền tệ bắt buộc có dấu chấm phân cách, dùng `font-variant-numeric: tabular-nums` và ký hiệu `₫` (ví dụ: `2.500.000₫`).
   - Thời gian hiển thị định dạng `dd/MM/yyyy` hoặc `HH:mm dd/MM/yyyy` khóa cứng múi giờ Việt Nam `Asia/Ho_Chi_Minh` (`NFR-13`).

---

## 2. Hệ Thống Typography (Typography System)

- **Font chữ chính:** **`Be Vietnam Pro`** (Google Fonts)
  - Lý do lựa chọn: Được thiết kế riêng tối ưu cho các dấu thanh tiếng Việt (sắc, huyền, hỏi, ngã, nặng, mũ, móc), không gây lỗi thụt lề hay vỡ khoảng cách dòng khi hiển thị tiếng Việt trên thiết bị di động.
- **Thang kích thước chữ (Type Scale):**

| Cấp độ | Class Tailwind | Kích thước / Line Height | Trọng số (Weight) | Ứng dụng |
| :--- | :--- | :--- | :--- | :--- |
| **Display / H1** | `text-2xl sm:text-3xl` | $24\text{px} - 30\text{px} / 1.25$ | Bold (`font-bold`) | Tiêu đề chính trang web, chỉ số lớn |
| **Section / H2** | `text-xl sm:text-2xl` | $20\text{px} - 24\text{px} / 1.3$ | SemiBold (`font-semibold`) | Tiêu đề khối / Section Header |
| **Card / H3** | `text-base sm:text-lg` | $16\text{px} - 18\text{px} / 1.4$ | SemiBold (`font-semibold`) | Tiêu đề thẻ phòng, tên khối dữ liệu |
| **Body (Base)** | `text-sm` | $14\text{px} / 1.5$ | Regular (`font-normal`) | Văn bản nội dung, mô tả, trường nhập liệu |
| **Subtext / Meta** | `text-xs` | $12\text{px} / 1.4$ | Regular / Medium | Nhãn thời gian, diện tích phòng, đơn vị đo |
| **Micro / Caption** | `text-[10px] - text-[11px]` | $10\text{px} - 11\text{px} / 1.3$ | Medium / SemiBold | Nhãn BottomNav, badge đếm nhỏ, disclaimer |

---

## 3. Bảng Mã Màu & Tokens (Color Tokens)

### 3.1. Màu Thương Hiệu & Nền Tảng (Base Tokens — Trust Teal & Swiss Neutrals)
- **Primary (Chủ đạo):** `#0F766E` / `hsl(175.3 77.4% 26.1%)` – Trust Teal (xanh ngọc bích đậm), bản sắc PropTech/FinTech tin cậy, tương phản cao (`5.4:1` trên chữ trắng).
- **Secondary Accent:** `#14B8A6` (`teal-500`) & **Ocean Info Accent:** `#0369A1` (`sky-700`, dùng cho thông tin thanh toán SePay VietQR & phòng Đang thuê).
- **Sidebar (Desktop Rail):** `#0B2524` – Dark Swiss Pine tách bạch hoàn toàn thanh điều hướng khỏi vùng làm việc.
- **Background (Canvas sáng):** `#F4F7F6` / `hsl(160 14.3% 96.5%)` kết hợp bề mặt thẻ `#FFFFFF` (`--card`).
- **Foreground (Chữ chính sáng):** `#0D2422` / `hsl(174.8 46.9% 9.6%)` – Deep Pine-Ink đảm bảo độ tương phản WCAG AAA (&gt; 13:1 trên nền thẻ trắng).
- **Muted / Subtext:** Nền phụ `#EBF1F0`, chữ phụ `#4C6563` (&gt; 5.8:1 WCAG AA).
- **Border / Divider:** `#D9E4E2` (viền cấu trúc 1px sắc nét), `#99F6E4` (viền highlight trạng thái đang chọn).

### 3.2. Màu Trạng Thái Phòng Trọ (`FR-04`)
Phân định trực quan 4 trạng thái phòng trọ giúp chủ trọ và quản lý nhận diện nhanh trong 1 giây:

| Trạng thái | Badge Variant | Màu nền (Light) | Màu chữ / Viền | Ý nghĩa nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| **Trống** | `success` | `#ECFDF5` (`emerald-50`) | `#047857` (`emerald-700`) | Phòng sẵn sàng cho khách mới thuê |
| **Đang thuê** | `info` | `#EFF6FF` (`blue-50`) | `#1D4ED8` (`blue-700`) | Phòng có khách đang cư trú hợp lệ |
| **Đặt cọc** | `warning` | `#FFFBEB` (`amber-50`) | `#B45309` (`amber-700`) | Khách đã đặt cọc giữ chỗ (`BR-01`) |
| **Đang sửa** | `destructive` | `#FEF2F2` (`rose-50`) | `#B91C1C` (`rose-700`) | Đang bảo trì / sửa chữa sự cố (`FR-33`) |

### 3.3. Màu Trạng Thái Hóa Đơn (`FR-27`)

| Trạng thái | Badge Variant | Màu nền (Light) | Màu chữ / Viền | Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| **Nháp (`DRAFT`)** | `secondary` | `#F1F5F9` (`slate-100`) | `#475569` (`slate-600`) | Hóa đơn mới sinh ngày 28 chờ rà soát phụ thu (`FR-23`) |
| **Đã gửi (`SENT`)** | `warning` | `#FFFBEB` (`amber-50`) | `#B45309` (`amber-700`) | Hóa đơn đã phát hành qua Email & In-app chờ thanh toán (`FR-24`) |
| **Đã thanh toán (`PAID`)** | `success` | `#ECFDF5` (`emerald-50`) | `#047857` (`emerald-700`) | Đã nhận tiền mặt hoặc đối soát SePay Webhook (`CR-01`) |
| **Quá hạn (`OVERDUE`)** | `destructive` | `#FEF2F2` (`rose-50`) | `#DC2626` (`red-600`) | Quá 23:59 ngày 05 tháng sau chưa thanh toán (`BR-08`) |
| **Đã hủy (`CANCELLED`)** | `outline` | `#FFFFFF` (`white`) | `#64748B` (`slate-500`) | Hóa đơn bị hủy khi điều chỉnh sai sót *(phụ)* |

---

## 4. Khung Bố Cục Thích Ứng (Responsive Shell Standard)

### 4.1. Màn hình Di động (Mobile View: $360\text{px} - 767\text{px}$)
- **Header:** Chiều cao cố định $56\text{px} - 64\text{px}$ (`h-14` / `h-16`), hiển thị logo mini, huy hiệu kết nối mạng (Trực tuyến / Offline) và chuông thông báo.
- **Content Area:** Cuộn dọc trơn tru, `padding: 16px` (`p-4`), `padding-bottom: 96px` (`pb-24`) để chống bị che bởi thanh điều hướng dưới.
- **BottomNav:** Cố định đáy màn hình (`fixed bottom-0`), chiều cao $64\text{px}$ (`h-16`), nền mờ thủy tinh (`backdrop-blur-md`), chia đều 4 mục điều hướng chính:
  1. *Tổng quan* (`/`)
  2. *Phòng trọ* (`/rooms`)
  3. *Hóa đơn* (`/admin/dashboard`)
  4. *Cư dân* (`/portal`)
  - Mỗi mục có diện tích tối thiểu **$44 \times 44\text{px}$** cho ngón cái bấm nhanh.

### 4.2. Màn hình Máy tính & Tablet (Desktop View: $\ge 768\text{px}$)
- **Sidebar:** Cố định bên trái (`fixed inset-y-0 w-64`), phân chia khu vực Brand, Menu quản trị nghiệp vụ và Card thông tin tài khoản người dùng kèm nút Đăng xuất.
- **Main Area:** Đẩy lề trái `pl-64`, chiều rộng tối đa giới hạn `max-w-7xl`, lề nội dung `p-6 md:p-8`.

---

## 5. Quy Chuẩn Thành Phần Giao Diện (Component Guidelines)

1. **Buttons (`Button`):**
   - Nút hành động chính (`variant="default"`): Nền Primary `#2563EB`, bo góc tròn `rounded-md` ($6\text{px}$) hoặc `rounded-lg` ($8\text{px}$). Chiều cao tối thiểu $44\text{px}$ trên di động (`min-h-[44px]`).
   - Nút hủy/phụ (`variant="outline"` hoặc `variant="ghost"`): Viền mảnh, phản hồi hover nhẹ nhàng.
2. **Cards (`Card`):**
   - Bo góc mềm mại `rounded-xl` ($12\text{px}$), viền mảnh `border-border`, đổ bóng nhẹ `shadow-sm`.
   - Padding nội dung $16\text{px} - 20\text{px}$ tránh lãng phí diện tích hiển thị trên màn hình nhỏ.
3. **Form Inputs (`Input`):**
   - Chiều cao $44\text{px}$ (`h-11`) trên mobile để ngón tay chạm chính xác, $40\text{px}$ (`md:h-10`) trên desktop.
   - Viền `border-input`, trạng thái `focus-visible` có vòng sáng `ring-2 ring-primary`.
4. **Offline Database Indicator (Dexie.js):**
   - Khi mất kết nối mạng, hiển thị ngay Badge màu cam hổ phách có hiệu ứng nhấp nháy (`animate-pulse`) để người dùng an tâm nhập số điện không sợ mất dữ liệu.
   - Khi có lại mạng, hiển thị số bản ghi chờ đồng bộ và nút bấm đồng bộ hóa tức thì.

---

## 6. Tiêu Chí Nghiệm Thu Giao Diện (DoD Visual Quality)

- [x] Không phát sinh thanh cuộn ngang khi xem ở chiều rộng $360\text{px}$.
- [x] Mọi vùng bấm tương tác $\ge 44 \times 44\text{px}$.
- [x] Màu sắc chữ đạt chuẩn tương phản WCAG AA (&gt; 4.5:1).
- [x] Font chữ tiếng Việt hiển thị rõ nét, không lỗi khoảng cách dấu.
- [x] Định dạng tiền tệ thống nhất `formatVND` xuất ra `2.500.000₫`.
- [x] Tương thích mượt mà cả chế độ Trực tuyến lẫn Ngoại tuyến (IndexedDB).

---

## 7. Bảng Ánh Xạ Design Tokens & Figma Color Styles (CP-03 Handoff Thay Thế MCP)

> Khóa đồng bộ 100% giữa Figma Hi-Fi Mockups (`docs/design/mockups_hifi/`), `DESIGN.md` và mã nguồn `frontend/src/app/globals.css` để triển khai **Sprint 1–3** không cần Figma MCP.

### 7.1. Core Theme & Radius Tokens (`globals.css` + `shadcn/ui` — v2.0 Pro Max)

| Token Name | Figma Style / Variable | Hex / Value | CSS Variable (`globals.css`) | Class Tailwind Tương Ứng |
| :--- | :--- | :--- | :--- | :--- |
| **Primary** | `Brand / Trust Teal` | `#0F766E` | `--primary: hsl(175.3 77.4% 26.1%)` | `bg-primary text-primary-foreground` |
| **Accent / Ocean** | `Brand / Ocean Info` | `#0369A1` | `--accent-ocean: hsl(201 96.3% 32.2%)` | `text-sky-700 bg-sky-50` |
| **Sidebar** | `Surface / Dark Pine` | `#0B2524` | `--sidebar: hsl(177.7 54.2% 9.4%)` | `bg-[var(--sidebar)] text-teal-50` |
| **Background** | `Surface / Swiss Canvas` | `#F4F7F6` | `--background: hsl(160 14.3% 96.5%)` | `bg-background` |
| **Card Surface** | `Surface / Elevated Card` | `#FFFFFF` | `--card: hsl(0 0% 100%)` | `bg-card text-card-foreground` |
| **Foreground** | `Text / Pine Ink` | `#0D2422` | `--foreground: hsl(174.8 46.9% 9.6%)` | `text-foreground` |
| **Muted Surface** | `Surface / Muted` | `#EBF1F0` | `--muted: hsl(170 16.7% 93.3%)` | `bg-muted text-muted-foreground` |
| **Border / Input** | `Border / Swiss 1px` | `#D9E4E2` | `--border: hsl(169.1 17.5% 87.3%)` | `border-border`, `border-input` |
| **Destructive** | `Semantic / Danger` | `#DC2626` | `--destructive: hsl(0 72.2% 50.6%)` | `bg-destructive text-destructive-foreground` |
| **Font Family** | `Typography / Primary` | `Be Vietnam Pro` | `--font-sans` (`next/font/google`) | `font-sans antialiased tabular-nums` |
| **Card Radius** | `Radius / Card` | `14px` / `12px` | `rounded-xl` (`calc(var(--radius) + 4px)`) | `rounded-xl border shadow-sm` |
| **Button / Input Radius** | `Radius / Control` | `10px` / `8px` | `--radius: 0.5rem` (`8px`) | `rounded-lg` / `rounded-md` |

### 7.2. 8 Local Color Styles (4 Trạng Thái Phòng + 4 Trạng Thái Hóa Đơn)

| Nhóm | Color Style (Figma) | Nền (Background) | Chữ & Viền (Text / Border) | CSS Token (`globals.css`) | Class Badge (`shadcn/ui`) |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Phòng `FR-04`** | `Room / Empty (Trống)` | `#ECFDF5` | `#047857` / `#A7F3D0` | `--status-available` | `variant="success"` (`bg-emerald-50 text-emerald-700 border-emerald-200`) |
| **Phòng `FR-04`** | `Room / Occupied (Đang thuê)` | `#EFF6FF` | `#1D4ED8` / `#BFDBFE` | `--status-occupied` | `variant="info"` (`bg-blue-50 text-blue-700 border-blue-200`) |
| **Phòng `FR-04`** | `Room / Deposited (Đặt cọc)` | `#FFFBEB` | `#B45309` / `#FDE68A` | `--status-reserved` | `variant="warning"` (`bg-amber-50 text-amber-700 border-amber-200`) |
| **Phòng `FR-04`** | `Room / Maintenance (Bảo trì)` | `#FEF2F2` | `#B91C1C` / `#FECACA` | `--status-maintenance` | `bg-rose-50 text-rose-700 border-rose-200` |
| **Hóa đơn `FR-27`** | `Invoice / Draft (Nháp)` | `#F1F5F9` | `#475569` / `#CBD5E1` | `--status-invoice-draft` | `variant="secondary"` (`bg-slate-100 text-slate-600 border-slate-200`) |
| **Hóa đơn `FR-27`** | `Invoice / Sent (Đã gửi)` | `#FFFBEB` | `#B45309` / `#FDE68A` | `--status-invoice-sent` | `variant="warning"` (`bg-amber-50 text-amber-700 border-amber-200`) |
| **Hóa đơn `FR-27`** | `Invoice / Paid (Đã trả)` | `#ECFDF5` | `#047857` / `#A7F3D0` | `--status-invoice-paid` | `variant="success"` (`bg-emerald-50 text-emerald-700 border-emerald-200`) |
| **Hóa đơn `FR-27`** | `Invoice / Overdue (Quá hạn)` | `#FEF2F2` | `#DC2626` / `#FECACA` | `--status-invoice-overdue` | `bg-red-50 text-red-600 border-red-200` |
