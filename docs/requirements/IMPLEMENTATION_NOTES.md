# Ghi Chú Yêu Cầu Bổ Sung Theo Giai Đoạn Triển Khai (IMPLEMENTATION_NOTES.md)

> **Dự án:** Mini Boarding House Management System (MBHMS)  
> **Mục đích:** Lưu giữ tập trung các yêu cầu bảo mật & trải nghiệm người dùng bổ sung do Tech Lead / User đề xuất để **bắt buộc đối chiếu và hiện thực hóa đúng tại từng Giai đoạn / Sprint tương ứng**.  
> **Ngày ghi nhận:** 2026-12-10

---

## Bảng Tổng Hợp 7 Lưu Ý & Mốc Thực Hiện

| Mã | Yêu Cầu Cốt Lõi | Giai Đoạn / Ngày Áp Dụng | Trạng Thái |
| :--- | :--- | :--- | :---: |
| **`NOTE-01`** | **Đăng nhập có Ghi nhớ tài khoản (`Remember Me`)** | Giai đoạn 3 (Sprint 1) — **Ngày 26** | ✅ Đã triển khai (Ngày 26) |
| **`NOTE-02`** | **Xử lý đăng nhập thất bại nhiều lần (Khóa tạm thời / Rate Limit)** | Giai đoạn 3 (Sprint 1) — **Ngày 26** | ✅ Đã triển khai (Ngày 26) |
| **`NOTE-03`** | **Tự động đăng xuất khi không thao tác (`Idle Session Timeout`)** | Giai đoạn 3 (Sprint 1) — **Ngày 26–27** | ✅ Đã triển khai (Ngày 26–27) |
| **`NOTE-04`** | **Mã hóa mật khẩu an toàn (`BCrypt` / `Argon2id`)** | Giai đoạn 3 (Sprint 1) — **Ngày 26–27** | ✅ Đã triển khai (Ngày 26–27) |
| **`NOTE-05`** | **Hiển thị trực tiếp các nhắc nhở trên màn hình (`On-Screen Reminders`)** | Giai đoạn 5 (Sprint 3) — **Ngày 48–50** *(và tích hợp sớm Sprint 1–2)* | ✅ Hoàn tất 100% (`v0.5-phase5`): nhắc HĐ sắp hết hạn `ExpiringContractsBanner` (34), nhắc đồng bộ điện ngoại tuyến `/electricity`, `/dashboard` (37), nhắc hóa đơn chưa thanh toán `/portal` (41), nhắc công nợ quá hạn `OverdueInvoicesBanner` `/dashboard`, `/invoices` (44), chuông Header `NotificationBell` & `OnScreenRemindersBanner` sự cố/thông báo dãy `/dashboard`, `/portal` (48–50) |
| **`NOTE-06`** | **Xem trực tiếp tệp tin ngay trên màn hình (`Inline File Viewer`)** | Giai đoạn 3 (**Ngày 29, 30, 32**), Giai đoạn 4 (**Ngày 36, 38, 45**) & Giai đoạn 5 (**Ngày 46–47**) | ✅ Hoàn tất 100% (`v0.5-phase5`): ảnh phòng (29), CCCD Signed URL (30), PDF Hợp đồng inline `<iframe>` (32), ảnh công tơ điện Signed URL (36, 38), PDF Hóa đơn inline `InvoicePdfInlinePanel` `<iframe>` (45) & ảnh sự cố Ticket Signed URL qua `FilePreviewModal` trên `/my-tickets` và `/tickets` (46–47) |
| **`NOTE-07`** | **Chủ nhà chủ động tùy chỉnh Đơn giá Dịch vụ (`Điện, Nước, Internet, Rác, Giữ xe`)** | Giai đoạn 4 (Sprint 2) — **Ngày 38** *(và áp dụng vào Cronjob Hóa đơn Ngày 39)* | ✅ Đã triển khai (Ngày 38) |

---

## Chi Tiết Kỹ Thuật & Tiêu Chí Nghiệm Thu Từng Mục

### 1. `NOTE-01` — Đăng nhập có Ghi nhớ tài khoản (`Remember Me`)
- **Mốc áp dụng:** Giai đoạn 3 (Sprint 1) — **Ngày 26** (Auth JWT & Màn hình Đăng nhập).
- **Quy cách triển khai:**
  - **Frontend (`/login`):** Bổ sung ô tích chọn **"Ghi nhớ tài khoản"** (`rememberMe: boolean`).
  - **Backend (`POST /api/auth/login`):**
    - Nếu `rememberMe = true`: Cấp Refresh Token / Cookie `HttpOnly; Secure; SameSite=Lax` có thời hạn kéo dài (ví dụ: `7` – `30` ngày) và lưu email đăng nhập gần nhất trên trình duyệt (tuyệt đối **không** lưu mật khẩu dạng plain-text trong `localStorage`).
    - Nếu `rememberMe = false`: Dùng Session Cookie (hết hạn khi đóng trình duyệt) với thời lượng phiên ngắn mặc định.

### 2. `NOTE-02` — Xử lý đăng nhập nhiều lần thất bại (`Account Lockout & Rate Limiting`)
- **Mốc áp dụng:** Giai đoạn 3 (Sprint 1) — **Ngày 26** (Auth API & Middleware).
- **Quy cách triển khai:**
  - Theo dõi số lần nhập sai mật khẩu liên tiếp theo tài khoản (`FailedLoginAttempts`, `LockoutEndAt` trên bảng `Users` hoặc Distributed/Memory Cache kết hợp Rate Limiter theo IP của ASP.NET Core).
  - **Ngưỡng mặc định đề xuất:** Sai liên tiếp **5 lần** $\rightarrow$ tạm khóa đăng nhập trong **15 phút**, trả về HTTP `429 Too Many Requests` / `423 Locked` kèm thông báo tiếng Việt rõ ràng số phút còn lại (ví dụ: *"Tài khoản tạm khóa 15 phút do đăng nhập sai quá 5 lần"*).
  - Khi đăng nhập đúng trước ngưỡng khóa $\rightarrow$ tự động đặt lại bộ đếm `FailedLoginAttempts = 0`.
  - Ghi nhận sự kiện khóa tài khoản vào `AuditLogs` (hoặc log bảo mật).

### 3. `NOTE-03` — Đăng nhập nhưng không thao tác trong khoảng thời gian quy định $\rightarrow$ Tự động đăng xuất (`Idle Session Timeout`)
- **Mốc áp dụng:** Giai đoạn 3 (Sprint 1) — **Ngày 26–27** (Frontend Auth Provider & Backend Token Validation).
- **Quy cách triển khai:**
  - Cấu hình thời gian không hoạt động mặc định (ví dụ: **15–30 phút** không có tương tác chuột, bàn phím, chạm màn hình hoặc gọi API; có thể tinh chỉnh qua biến môi trường `NEXT_PUBLIC_IDLE_TIMEOUT_MINUTES`).
  - Khi còn **60 giây** trước lúc hết phiên: hiển thị hộp thoại cảnh báo đếm ngược cho phép người dùng bấm **"Tiếp tục làm việc"** hoặc **"Đăng xuất ngay"**.
  - Khi hết thời gian: tự động gọi `POST /api/auth/logout` thu hồi Refresh Token, xóa trạng thái người dùng ở client, chuyển hướng về `/login?reason=idle_timeout` và hiển thị thông báo: *"Phiên làm việc đã hết hạn do không thao tác. Vui lòng đăng nhập lại."*

### 4. `NOTE-04` — Mã hóa mật khẩu (`Password Hashing` — củng cố `NFR-04`)
- **Mốc áp dụng:** Giai đoạn 3 (Sprint 1) — **Ngày 26–27** (Auth Service, Tạo tài khoản Manager/Tenant, Đổi/Đặt lại mật khẩu & Seed Data).
- **Quy cách triển khai:**
  - Mọi mật khẩu trước khi lưu vào `Users.PasswordHash` bắt buộc băm một chiều bằng **`BCrypt` (`WorkFactor >= 11`)** hoặc **`Argon2id`** (có salt ngẫu nhiên riêng cho từng mật khẩu).
  - Tuyệt đối không dùng MD5, SHA-1, SHA-256 thô hay lưu plain-text; không bao giờ log mật khẩu ở Serilog/console hoặc trả `PasswordHash` trong bất kỳ DTO/API Response nào.
  - Bắt buộc có Unit Tests kiểm chứng hash khác chuỗi gốc, 2 lần hash cùng mật khẩu ra 2 chuỗi khác nhau (khác salt) và `Verify()` hoạt động chính xác.

### 5. `NOTE-05` — Các nhắc nhở được hiển thị trực tiếp trên màn hình (`On-Screen Reminders`)
- **Mốc áp dụng:** Giai đoạn 5 (Sprint 3) — **Ngày 48–50** (Thông báo In-app & Dashboard), đồng thời áp dụng từ sớm khi dựng giao diện Sprint 1–2.
- **Quy cách triển khai:**
  - Bên cạnh biểu tượng chuông thông báo ở Header, hệ thống phải **hiển thị trực tiếp các nhắc nhở quan trọng ngay trên màn hình làm việc** (dạng Reminder Banner đầu trang / Thẻ "Việc cần xử lý ngay" / Toast thông báo nổi):
    - **Chủ trọ & Quản lý:** Nhắc hóa đơn quá hạn sau ngày 05, hợp đồng sắp hết hạn trong 30 ngày, sự cố mức Khẩn cấp mới gửi, đơn hẹn xem phòng chờ duyệt, và bản ghi chỉ số điện Offline chờ đồng bộ.
    - **Khách thuê:** Nhắc hóa đơn tháng mới phát hành / sắp đến hạn 05 hàng tháng / quá hạn, nhắc hợp đồng sắp hết hạn, phản hồi mới từ Quản lý cho sự cố đã báo.
  - Cho phép bấm trực tiếp vào từng nhắc nhở để đi thẳng tới màn hình xử lý tương ứng ($\le 2$ chạm).

### 6. `NOTE-06` — Xem trực tiếp tệp tin ngay trên màn hình (`Inline File Viewer Modal`)
- **Mốc áp dụng:**
  - **Giai đoạn 3 (Sprint 1):** Ngày 29 (Xem ảnh phòng), Ngày 30 (Xem ảnh CCCD 2 mặt), Ngày 32 (Xem trực tiếp **PDF Hợp đồng** ngay trên trình duyệt).
  - **Giai đoạn 4 (Sprint 2):** Ngày 36 (Xem ảnh công tơ điện), Ngày 45 (Xem trực tiếp **PDF Hóa đơn** trước khi in/tải).
  - **Giai đoạn 5 (Sprint 3):** Ngày 46–47 (Xem ảnh sự cố đính kèm trong Ticket).
- **Quy cách triển khai:**
  - **PDF (Hợp đồng PDF, Hóa đơn PDF):** Hiển thị **nhúng trực tiếp ngay trên màn hình hiện tại** (`<iframe>` tự động nạp khi mở trang/chi tiết hợp đồng, không ép người dùng phải bấm thêm nút mở modal hay tự tải file về máy), đi kèm thanh công cụ gọn phía trên gồm **"Toàn màn hình"**, **"Tải xuống"** và **"Mở tab mới"**.
  - **Thư viện ảnh (Ảnh phòng, Ảnh CCCD, Ảnh công tơ, Ảnh sự cố):** Hỗ trợ xem độ phân giải cao kèm zoom/xoay/chuyển ảnh trái-phải qua component dùng chung **`FilePreviewModal`**; với tệp nhạy cảm (CCCD, Hợp đồng PDF) luôn sử dụng **Signed URL thời hạn ngắn (15 phút)** từ Supabase Storage (`NFR-06`).

### 7. `NOTE-07` — Chủ nhà chủ động tùy chỉnh Đơn giá Dịch vụ (`UtilityPriceSettings`)
- **Mốc áp dụng:** Giai đoạn 4 (Sprint 2) — **Ngày 38** (và tái sử dụng trực tiếp trong Cronjob sinh hóa đơn Ngày 39).
- **Quy cách triển khai:**
  - **Cơ sở dữ liệu:** Lưu 5 đơn giá hiện hành trong bảng `UtilityPriceSettings` (`numeric(12,0)`): Điện (`VNĐ/kWh`), Nước (`VNĐ/người`), Internet (`VNĐ/người`), Thu gom rác (`VNĐ/phòng`) và Giữ xe máy (`VNĐ/xe`); mặc định khởi tạo theo `BusinessRulesConstants` (`3.500`, `100.000`, `50.000`, `20.000`, `100.000`) khi chưa tùy chỉnh.
  - **Phân quyền:** `GET /api/utility-prices` mở cho mọi vai trò đã đăng nhập để minh bạch đơn giá; `PUT /api/utility-prices` khóa cứng `[Authorize(Policy = "OwnerOnly")]` + kiểm tra `IsOwner` ở Service (`403 Forbidden` với `Manager` & `Tenant`). Trên Frontend `/electricity`, nút **Đơn giá dịch vụ** chỉ hiển thị với tài khoản `OWNER`.
  - **Bảo toàn dữ liệu lịch sử (`FR-22`):** Khi Chủ nhà điều chỉnh đơn giá mới, đơn giá mới tự động áp dụng cho các kỳ chốt điện và hóa đơn phát sinh về sau; toàn bộ hóa đơn lịch sử đã phát hành giữ nguyên 17 cột Snapshot bất biến.
