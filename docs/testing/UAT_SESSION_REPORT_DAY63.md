# BÁO CÁO PHIÊN UAT GIẢ LẬP VAI CHỊ LAN TRÊN CLOUD PUBLIC URL (NGÀY 63)

> **Dự án:** Mini Boarding House Management System (MBHMS v1.0)  
> **Giai đoạn:** Giai đoạn 6 — Ngày 63 (`2027-01-21`, nhánh `test/phase6-integration-uat`)  
> **Môi trường kiểm thử thực tế (Live Cloud Free Tier):**
> - **Frontend (Vercel — Next.js 16 Turbopack):** `https://boarding-house-management-xi.vercel.app` *(Commit `639dbcb`)*
> - **Backend (Render — .NET 10 Docker, Singapore):** `https://mbhms-api.onrender.com` *(Commit `2c6dd4a`)*
> - **Database & Storage (Supabase — Singapore `ap-southeast-1`):** `mbhms-db` (`64` phòng / `3` dãy trọ, 2 Storage Buckets `room-images` & `private-documents`)
> - **Cổng thanh toán VietQR:** SePay VietQR (`VCB` · `1037854755` · `VO LE HUU THANG`)

---

## 1. Tóm Tắt Kết Quả Phiên UAT

| Chỉ số Nghiệm thu UAT | Kết quả Thực tế trên Cloud | Ngưỡng Đạt | Trạng thái |
| :--- | :--- | :--- | :---: |
| **Kịch bản UAT tự động 4 vai trò (`uat-cloud-walkthrough.ps1`)** | **`13 / 13` PASS (`100%`)** | `100%` PASS | ✅ **PASS** |
| **Duyệt trực quan 4 vai trò (Desktop `1280×800` & Mobile `390×844`)** | Hoàn tất `5/5` chặng (`Guest`, `Owner`, `Manager`, `Tenant`, `Mobile`) | `0` Blocker/Critical | ✅ **PASS** |
| **Tốc độ phản hồi Dashboard 64 phòng (`NFR-01`)** | **`539 ms`** (Health Check `396 ms`) | `< 3.000 ms` | ✅ **PASS** |
| **Bảo mật cô lập chéo dãy `BR-14` & `OwnerOnly` (`AC-03`)** | **`7 / 7` API trả `403 Forbidden`** + `Tenant` IDOR trả **`403`** | `0` rò rỉ dữ liệu | ✅ **PASS** |
| **Lỗi Console / HTTP 5xx / CORS / Mobile tràn ngang (`390×844`)** | **`0` Console errors · `0` HTTP 5xx · `0` CORS · `0px` tràn ngang** | `0` lỗi nghiêm trọng | ✅ **PASS** |
| **Lỗi tồn đọng theo mức độ (`Severity`)** | **`0` Blocker (`S1`), `0` Critical (`S2`), `1` Major (`S3`), `5` Minor (`S4`)** | `0` `S1`/`S2` | ✅ **PASS** *(Chuyển `6` mục tinh chỉnh sang Ngày 64)* |

---

## 2. Kết Quả Kiểm Chứng Tự Động 4 Vai Trò Trên Cloud (`scripts/uat-cloud-walkthrough.ps1`)

Thực thi trực tiếp chống lại `https://mbhms-api.onrender.com` và `https://boarding-house-management-xi.vercel.app` (không phá hủy dữ liệu mẫu):

| # | Vai trò | Hạng mục Kiểm chứng | Trạng thái | Bằng chứng Đo lường Thực tế |
| :---: | :---: | :--- | :---: | :--- |
| 1 | **GUEST** | Health Check & Múi giờ Việt Nam (`NFR-13`) | ✅ PASS | `HTTP 200` · `Healthy` · `DB=Connected` · `Asia/Ho_Chi_Minh (UTC+7)` · `396ms` |
| 2 | **GUEST** | Trang công khai Frontend (`/`, `/rooms`, `/login`) | ✅ PASS | `/=200`, `/rooms=200`, `/login=200` |
| 3 | **GUEST** | CORS Preflight (`Vercel` $\leftrightarrow$ `Render`) | ✅ PASS | `Access-Control-Allow-Origin=https://boarding-house-management-xi.vercel.app`, `Credentials=true` |
| 4 | **GUEST** | Bảo vệ SePay Webhook (`CR-01`) | ✅ PASS | Chặn đúng `HTTP 401 Unauthorized` khi thiếu `Apikey` |
| 5 | **OWNER** | Đăng nhập chị Lan & Cross-Site HTTPS Cookie | ✅ PASS | `Role=OWNER`, cấp JWT + Cookie `HttpOnly; Secure; SameSite=None` |
| 6 | **OWNER** | Dashboard 64 phòng / 3 dãy (`FR-39`, `NFR-01`) | ✅ PASS | `Rooms=64`, `Buildings=3`, `Occupied=9`, **`539ms < 3.000ms`** |
| 7 | **OWNER** | Toàn bộ thực thể lõi & Đơn giá dịch vụ (`NOTE-07`) | ✅ PASS | `Buildings=3`, `Rooms=64`, `Tenants=10`, `Contracts=11`, `UtilityPrices > 0` |
| 8 | **OWNER** | Hóa đơn & Xuất PDF chuẩn A4 (`FR-29`) | ✅ PASS | `Invoices=60`, PDF hợp lệ `57.848 bytes` (header `%PDF-`) |
| 9 | **OWNER** | Sự cố, Thông báo, Doanh thu 12T & 3 tệp Excel `.xlsx` (`FR-40`–`43`) | ✅ PASS | `Tickets=4`, `RevSeries=12`, 3 tệp Excel hợp lệ `PK` (`revenue=3047B`, `overdue-debts=3047B`, `occupancy=3047B`) |
| 10 | **MANAGER** | Cô lập phạm vi `BR-14` anh Bảo (chỉ Dãy A) | ✅ PASS | Trả đúng **`1` Dãy** và **`22` Phòng** thuộc Dãy A |
| 11 | **MANAGER** | Ma trận chặn chéo dãy `BR-14` & `OwnerOnly` (`AC-03`) | ✅ PASS | `RoomsB=403`, `InvB=403`, `TktB=403`, `DebtB=403`, `Dash=403`, `Rev=403`, `Xlsx=403` |
| 12 | **TENANT** | Hợp đồng, Hóa đơn (ẩn `DRAFT`), SePay VietQR & PDF | ✅ PASS | `NoDraft=True`, `QR=VCB 1037854755 VO LE HUU THANG`, PDF hợp lệ `60.096 bytes` (`%PDF-`) |
| 13 | **TENANT** | Chống truy cập chéo tài khoản IDOR (`NFR-05`) | ✅ PASS | `HTTP 403 Forbidden` khi gọi ID hóa đơn của khách thuê khác |

---

## 3. Nhật Ký Duyệt Thực Tế Hành Trình Người Dùng Cuối (Desktop `1280×800` & Mobile `390×844`)

### 3.1. Chặng 1 — Khách vãng lai (`GUEST`) trên `/` và `/rooms`
- Trang chủ `/` và `/rooms` tải sạch (`HTTP 200`), màu chủ đề Trust Teal đồng nhất, giá phòng có dấu `.` ngăn cách (`2.500.000₫`, `2.800.000₫`), không lộ mã nội bộ (`FR-*`/`BR-*`/`NOTE-*`).
- Ghi nhận tinh chỉnh nhẹ **`UAT-03`**: đồng bộ trạng thái thẻ phòng mẫu giữa `/` và `/rooms` và bổ sung bộ lọc trực quan trên `/rooms`.

### 3.2. Chặng 2 — Chủ trọ Chị Lan (`OWNER`: `lan.owner@mbhms.vn`)
- **`/dashboard`:** Hiển thị 4 thẻ KPI thực tế (`14.1%` / `9/64 đang thuê`, `15.301.500₫` doanh thu kỳ, `0` hóa đơn quá hạn kỳ lọc, `1` phiếu sự cố mở), khối **Việc cần xử lý ngay (`NOTE-05`)**, biểu đồ doanh thu 12 tháng Recharts và bảng chi tiết 3 dãy (`Dãy A` 22, `Dãy B` 22, `Dãy C` 20).
- **`/room-grid` & `/contracts`:** Mở chi tiết hợp đồng `ACTIVE` (`HD-B101-202701`) và hộp thoại **Gia hạn hợp đồng** — xác minh 2 ô `Giá thuê tháng` (`2.500.000`) & `Tiền đặt cọc` (`1.000.000`) đã dùng `type="text"` có dấu `.` ngăn cách, không còn lỗi HTML5 `step=50000`.
- **`/electricity`:** Mở hộp thoại **Đơn giá dịch vụ** — xác minh cả 5 ô đơn giá (`3.500`, `100.000`, `50.000`, `20.000`, `100.000`) đều định dạng dấu `.` rõ ràng.
- **`/invoices`:** Mở chi tiết hóa đơn `HD202612A101` — bản PDF hóa đơn A4 nhúng trực tiếp qua `<iframe>` hiển thị sắc nét.
- **`/tickets` & `/reports`:** Danh sách 4 phiếu sự cố và cả 3 tab báo cáo (`Doanh thu`, `Công nợ quá hạn`, `Tỷ lệ lấp đầy`) hoạt động mượt, `0` lỗi Console.

### 3.3. Chặng 3 — Quản lý Anh Bảo (`MANAGER`: `bao.manager@mbhms.vn`)
- Thanh điều hướng tự động ẩn mục `Quản lý tài khoản` dành riêng cho Chủ nhà (`Báo cáo & Thống kê` giữ lại để quản lý xem công nợ dãy mình theo `FR-41`, trong khi API Doanh thu/Lấp đầy/Excel chặn cứng `403`).
- `/room-grid` và `/buildings` chỉ hiển thị **Dãy A (`22` phòng)**, hoàn toàn không thấy dữ liệu Dãy B hoặc Dãy C (`BR-14`).

### 3.4. Chặng 4 — Khách thuê Chị Ngọc Anh (`TENANT`: `anh.a102@sv.vn`)
- `/portal` truy cập mọi chức năng chính trong **$\le 2$ chạm (`NFR-07`)**.
- `/my-contracts` và `/my-tickets` hiển thị đầy đủ dữ liệu chính chủ.
- `/my-invoices`: mở **Thanh toán VietQR** trên hóa đơn `SENT` (`HD202612A102`) $\rightarrow$ hiển thị chính xác `Ngân hàng TMCP Ngoại thương Việt Nam (Vietcombank)` (`VCB`), `1037854755`, `VO LE HUU THANG`, `3.802.500₫` và ảnh QR động `qr.sepay.vn` (`256×256px`).

### 3.5. Chặng 5 — Kiểm thử Trực quan Trên Di động (`390×844` + Thử nghiệm Điện thoại thật của Chủ sản phẩm)
- Kiểm tra `scrollWidth <= innerWidth` trên `/portal` (`375.2px <= 390px`), `/my-invoices` (`375.2px <= 390px`) và `/login` (`390px <= 390px`): **`0px` tràn ngang**.
- Thanh `BottomNav` (4 mục `Cư dân`, `Hóa đơn`, `Hợp đồng`, `Sự cố`) cố định gọn gàng ở cạnh dưới (`height = 64.8px`, đạt chuẩn vùng chạm `>= 44px`).
- **Xác minh thực địa 5 lỗi Cloud/Mobile đã vá sau Ngày 62 (`ed47a18` & `639dbcb`):**
  - `DEF-004` (Tailwind CSS v4 trên Vercel): ✅ **VERIFIED** (`81 KB` CSS biên dịch sạch bằng Turbopack).
  - `DEF-005` (Lỗi `step=50000` khi Gia hạn hợp đồng & Phụ thu): ✅ **VERIFIED** (đã gia hạn thử thành công trên Cloud, tổng hợp đồng tăng `10 -> 11`).
  - `DEF-006` (Định dạng tiền tệ dấu `.` trong toàn bộ ô nhập & hiển thị): ✅ **VERIFIED**.
  - `DEF-007` (Xem Hợp đồng PDF & Hóa đơn PDF trên điện thoại qua `PdfInlineViewer`): ✅ **VERIFIED** bởi người dùng trên điện thoại thật.
  - `DEF-008` (Chặn tự điền mật khẩu sau khi đăng xuất trên điện thoại): ✅ **VERIFIED** bởi người dùng trên điện thoại thật; ghi nhận thêm `UAT-01` xử lý race condition redirect giữa `ProtectedRoute` và `AuthProvider` để giữ ổn định `?reason=logged_out` trên mọi trình duyệt (Ngày 64).

---

## 4. Danh Sách Tinh Chỉnh Nhỏ Giao Diện & Trải Nghiệm Chuyển Sang Ngày 64 (`UAT-01`..`UAT-06`)

Toàn bộ các ghi nhận dưới đây **không có lỗi Blocker (`S1`) hay Critical (`S2`)**, được tổng hợp để tinh chỉnh dứt điểm trong **Ngày 64**:

| Mã | Mức độ | Màn hình / Khu vực | Mô tả Quan sát trong Phiên UAT | Hướng Tinh chỉnh (Ngày 64) |
| :---: | :---: | :--- | :--- | :--- |
| **`UAT-01`** | `S3 — Major` | `AuthProvider` + `ProtectedRoute` + `/login` | Khi bấm **Đăng xuất**, `ProtectedRoute` chuyển hướng `/login` song song làm mất query `?reason=logged_out`, khiến trình duyệt desktop/Chrome tự khôi phục email & password đã lưu. | Đồng bộ cơ chế cờ `logged_out` trong `AuthProvider`/`ProtectedRoute` và xóa sạch trạng thái biểu mẫu khi đăng xuất thủ công. |
| **`UAT-02`** | `S4 — Minor` | `/my-invoices` (`1280×800`) | Thẻ KPI bị cắt dấu `...` trên số tiền lớn (`3.802....`), badge `Chờ thanh toán` xuống 3 dòng và cột nút hành động tràn nhẹ trong bảng. | Tối ưu font size `tabular-nums`, thêm `whitespace-nowrap` cho badge & tinh chỉnh chiều rộng cột bảng. |
| **`UAT-03`** | `S4 — Minor` | `/` & `/rooms` | Trang công khai `/` và `/rooms` hiển thị trạng thái `P.102` chưa đồng nhất (`Đang thuê` vs `Sẵn sàng thuê`) và `/rooms` chưa có bộ lọc nhanh. | Đồng nhất dữ liệu hiển thị và bổ sung thanh lọc loại phòng/mức giá gọn gàng trên `/rooms`. |
| **`UAT-04`** | `S4 — Minor` | `/dashboard` (`1280×800`) & `Sidebar` | Ô chọn tháng `<input type="month">` hiển thị tiếng Anh (`December 2026`) trên trình duyệt locale en-US; thanh Sidebar cao gần chạm `800px` làm nút `Đăng xuất` hơi sát mép dưới. | Chuyển bộ chọn tháng sang dropdown tiếng Việt (`Tháng 12/2026`) và thu gọn padding dọc Sidebar để `Đăng xuất` luôn hiển thị trọn vẹn ở `800px`. |
| **`UAT-05`** | `S4 — Minor` | `/contracts` (Dialog Gia hạn) | Hai nút chọn nhanh `6 tháng` / `12 tháng` bị xuống 2 dòng làm 2 ô ngày hơi lệch chiều cao. | Thêm `whitespace-nowrap` và căn chỉnh hàng label/input thẳng hàng. |
| **`UAT-06`** | `S4 — Minor` | `InvoiceQrPaymentModal` & `/portal` Mobile | Nhãn `Ngân hàng` trong modal VietQR bị ngắt 2 dòng và badge `Chờ thanh toán` trên `/portal` mobile xuống 2 dòng. | Thêm `whitespace-nowrap shrink-0` cho nhãn & badge, tối ưu khoảng cách dọc modal để vừa gọn trong `800px`. |
