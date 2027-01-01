# Kịch Bản Thuyết Trình Bảo Vệ Dự Án (10–12 Phút) & Ngân Hàng 15 Câu Hỏi Phản Biện Hội Đồng

> **Dự án:** Mini Boarding House Management System (**MBHMS v1.0**)  
> **Bộ Slide đi kèm:** [MBHMS_DEFENSE_SLIDES.html](MBHMS_DEFENSE_SLIDES.html) *(14 Slides 16:9 · Phím tắt `←`/`→`, `F` toàn màn hình, `N` bật Ghi chú thuyết trình, `Ctrl+P` xuất PDF)*  
> **Video Demo bản chốt:** `2 phút 28 giây` (Full HD 1080p, quy trình 6 bước liên mạch)  
> **Mốc phát hành:** `v1.0-release` (Giai đoạn 7 — Đóng gói & Bàn giao)

---

## 1. Phân Bổ Thời Lượng Trình Bày (Chuẩn 11 Phút 30 Giây + 2p28s Video Demo)

| Slide | Tiêu đề trọng tâm | Thời gian | Thời lượng | Điểm nhấn cần nhấn mạnh |
| :---: | :--- | :---: | :---: | :--- |
| **01** | Trang bìa — MBHMS v1.0 | `00:00 – 00:40` | 40s | Giới thiệu quy mô 3 dãy / 64 phòng, Tech Stack & 3 con số đinh (`48/48` FR, `407/407` Tests, `86/86` API) |
| **02** | Bài toán thực tế & 4 điểm nghẽn | `00:40 – 01:30` | 50s | Sổ giấy/Zalo quá tải > 50 phòng; mất sóng khi ghi điện; dò sao kê chậm; thiếu cô lập quyền quản lý dãy |
| **03** | Giải pháp & 4 Vai trò (Actors) | `01:30 – 02:15` | 45s | Owner, Manager (`BR-14`), Tenant (`<= 3` chạm Mobile), Guest; hoàn thiện `48/48` FR & `7/7` Notes |
| **04** | Hồ sơ Phân tích BA (Deliverables) | `02:15 – 03:00` | 45s | Làm BA bài bản trước khi code: `SRS v1.0`, `CR-01`, `16` bảng/`184` cột, `10` UC, `5` BPMN, `3` Seq, `13` Hi-Fi, `RTM 48/48` |
| **05** | Kiến trúc 3 tầng & Tech Stack | `03:00 – 03:50` | 50s | Clean Architecture 4 lớp `.NET 10`, Next.js 16 + Dexie.js, Supabase, SePay VietQR, Resend |
| **06** | CSDL 16 bảng & Bảo mật 2 tầng (`BR-14`) | `03:50 – 04:40` | 50s | `Global Query Filters` + Service `403`, BCrypt `>= 11`, JWT `HttpOnly`, Lockout `423`, Signed URL, AuditLog |
| **07** | Điểm nhấn 1: Sơ đồ phòng & Hợp đồng | `04:40 – 05:35` | 55s | Menu 4 nhóm, `Phòng trọ [Sơ đồ | Danh sách]`, CCCD duy nhất, PDF nhúng trực tiếp, phạt cọc 50% `< 30` ngày |
| **08** | Điểm nhấn 2: Ghi điện Offline-First | `05:35 – 06:25` | 50s | Mất mạng vẫn chốt điện (`Dexie.js`), tự đồng bộ `sync-batch` Idempotent (`ClientSyncId`), cảnh báo `> 200%` |
| **09** | Điểm nhấn 3: Hóa đơn & SePay VietQR | `06:25 – 07:30` | 65s | Cronjob ngày 28 (`< 30s`), `17` cột Snapshot, QR động NAPAS247, Webhook `FixedTimeEquals` tự gạch nợ `PAID` |
| **10** | Điểm nhấn 4: Tickets, Thông báo & Excel | `07:30 – 08:20` | 50s | Ticket 3 ảnh + đánh giá 1–5 sao, 3 kênh thông báo (In-app/Banner/Email), Recharts 12 tháng & Xuất `.xlsx` |
| **11** | Kiểm thử tự động, Hiệu năng & UAT | `08:20 – 09:15` | 55s | `407/407` xUnit, `104/104` TC, `13/13` Live UAT, `539ms` warm / `1.76s` cold (`< 3s`), `0` Blocker/Critical |
| **12** | Cloud Live & Chuyển tiếp Demo | `09:15 – 10:00` | 45s | Render + Vercel + Supabase Live URL, 4 tài khoản Seed Data, sẵn sàng phát Video `2m 28s` hoặc thao tác trực tiếp |
| **13** | Lộ trình 70 ngày & Hướng phát triển v2.0 | `10:00 – 10:50` | 50s | Daily Plan-Driven Solo Dev, bài học `CR-01` & Regression Tests; v2.0: Mobile App/Zalo ZNS, AI OCR, Multi-Tenant |
| **14** | Cảm ơn & Hỏi đáp (Q&A) | `10:50 – 11:30` | 40s | Tổng hợp đầu mối bàn giao (GitHub, Cloud, OpenAPI/Postman, Video) và mời Hội đồng đặt câu hỏi |

---

## 2. Quy Trình Phối Hợp Trình Chiếu Slide + Video/Live Demo

1. **Trước giờ bảo vệ 15 phút:**
   - Mở PowerShell chạy `powershell -ExecutionPolicy Bypass -File scripts/demo-rehearsal-prep.ps1` để đánh thức Render API và xác minh cả 4 vai trò + hóa đơn `HD202612A102` sẵn sàng.
   - Mở sẵn `docs/handover/MBHMS_DEFENSE_SLIDES.html` bằng Chrome/Edge ở chế độ Toàn màn hình (`F`). Nếu dùng 2 màn hình hoặc tập luyện một mình, nhấn `N` để xem Ghi chú Thuyết trình.
   - Mở sẵn tệp Video Demo bản chốt (`2m 28s`) ở cửa sổ media player thứ hai để chuyển sang ngay tại Slide 12 (hoặc sau Slide 14 tùy thời lượng Hội đồng cho phép).
2. **Nếu cần xuất PDF gửi Hội đồng trước giờ bảo vệ:**
   - Mở `MBHMS_DEFENSE_SLIDES.html` trên Chrome/Edge → bấm nút **Xuất PDF** (hoặc `Ctrl + P`) → chọn Destination: *Save as PDF*, bật *Background graphics*, Margins: *None* → lưu thành 14 trang 16:9 sắc nét.

---

## 3. Ngân Hàng 15 Câu Hỏi Phản Biện Hội Đồng & Gợi Ý Trả Lời (Q&A Defense Bank)

### Nhóm A — Phân tích Nghiệp vụ & Thiết kế Sản phẩm (BA)

#### Câu 1: Vì sao bạn đổi cổng thanh toán từ VNPay sang SePay VietQR (`CR-01`) ngay từ Giai đoạn 1?
- **Trả lời ngắn gọn:** VNPay yêu cầu giấy phép hộ kinh doanh/doanh nghiệp và phí giao dịch cổng thẻ, không phù hợp thực tế chủ nhà trọ cá nhân và quy trình chuyển khoản ngân hàng phổ biến của sinh viên. Với **SePay VietQR**, chủ trọ chỉ cần dùng tài khoản ngân hàng cá nhân sẵn có (như Vietcombank), khách quét mã QR chuẩn NAPAS247 từ bất kỳ app ngân hàng nào với `0đ` phí, còn hệ thống vẫn nhận Webhook tự động gạch nợ tức thì. Thay đổi này đã được lập phiếu `CR-01`, cập nhật đồng bộ vào `SRS v1.0`, `Sequence Diagram` và `RTM`.

#### Câu 2: Hệ thống lưu 17 cột Snapshot trên bảng Hóa đơn có bị dư thừa dữ liệu (vi phạm chuẩn hóa 3NF) không?
- **Trả lời ngắn gọn:** Đây là **phi chuẩn hóa có chủ đích (Intentional Denormalization)** bắt buộc trong hệ thống tài chính. Vì chủ trọ có thể thay đổi giá phòng hoặc tùy chỉnh đơn giá điện/nước (`NOTE-07`) vào tháng sau; nếu hóa đơn cũ JOIN trực tiếp vào bảng đơn giá hiện hành thì lịch sử công nợ và chứng từ PDF sẽ bị sai lệch. Lưu 17 cột Snapshot đảm bảo tính bất biến kế toán của từng kỳ hóa đơn.

#### Câu 3: Tại sao sau khi UAT bạn lại gộp 3 mục Sơ đồ phòng, Quản lý phòng, Dãy trọ và rút gọn Sidebar về 4 nhóm?
- **Trả lời ngắn gọn:** Qua trải nghiệm đóng vai chủ trọ ở phiên UAT, việc có 9 mục phẳng trên menu khiến chủ trọ phải chuyển qua lại giữa màn hình Sơ đồ và Danh sách phòng để xem trạng thái rồi sang trang khác mới sửa được giá/thêm phòng. Việc nhóm Sidebar thành 4 cụm logic (`Tổng quan · Quản lý · Vận hành · Hệ thống`) và hợp nhất thành 1 màn hình **`Phòng trọ`** có nút chuyển đổi `[Sơ đồ | Danh sách]` ngay tại chỗ giúp giảm thao tác thừa mà không làm thay đổi UX Mobile của Khách thuê.

---

### Nhóm B — Kiến trúc, Bảo mật & Phân quyền (`BR-14`)

#### Câu 4: Làm thế nào đảm bảo Quản lý Dãy A không thể xem hoặc sửa dữ liệu Dãy B ngay cả khi họ cố tình gửi trực tiếp API (IDOR)?
- **Trả lời ngắn gọn:** Hệ thống áp dụng cơ chế **Bảo vệ 2 tầng (Defense in Depth)**:
  1. **Tầng Infrastructure (`EF Core Global Query Filters`):** Tự động chèn điều kiện lọc theo danh sách `BuildingId` trong bảng `BuildingManagers` của người dùng hiện tại vào mọi truy vấn đọc trên `Buildings`, `Rooms`, `Contracts`, `Invoices`, `ElectricityReadings`, `Tickets`.
  2. **Tầng Application Service:** Trước khi thực thi lệnh ghi/cập nhật/xem chi tiết theo ID, Service đối chiếu quyền dãy tường minh và trả ngay **`HTTP 403 Forbidden`** (đã kiểm chứng `10/10` test trong `CrossBuildingSecurityAndOfflineAuditTests` và `7/7` truy cập chéo dãy trả `403` trên Cloud thực tế).

#### Câu 5: Tại sao bạn lưu JWT trong `HttpOnly Cookie` thay vì `localStorage`? Có xử lý CSRF và CORS khi Frontend ở Vercel còn Backend ở Render không?
- **Trả lời ngắn gọn:** Lưu JWT trong `HttpOnly`, `Secure` Cookie giúp ngăn mã độc JavaScript (XSS) đọc trộm token như khi để trong `localStorage`. Khi triển khai chéo tên miền (`vercel.app` ↔ `onrender.com`), hệ thống khóa cứng danh sách `AllowedOrigins` ở CORS kèm `AllowCredentials()` (không dùng wildcard `*`), thiết lập thuộc tính Cookie phù hợp cross-site HTTPS (`SameSite=None; Secure`) và hỗ trợ đồng thời cơ chế Bearer Header cho Swagger/Postman.

#### Câu 6: Hệ thống phòng chống tấn công dò mật khẩu (Brute-force) và lộ file CCCD/Hợp đồng như thế nào?
- **Trả lời ngắn gọn:**
  - **Mật khẩu:** Băm bằng `BCrypt` (`WorkFactor = 11`); nhập sai 5 lần liên tiếp tự khóa tài khoản 15 phút (`HTTP 423 Locked`), kết hợp IP Rate Limit (`HTTP 429`) và tự động đăng xuất khi không thao tác (`Idle Timeout` có đếm ngược 60s).
  - **Tài liệu nhạy cảm:** Ảnh CCCD 2 mặt và file PDF Hợp đồng được lưu tại bucket **Private** (`private-documents`) trên Supabase Storage; mỗi lần xem hệ thống mới kiểm tra quyền sở hữu/dãy rồi cấp **Signed URL có thời hạn ngắn**, tuyệt đối không lộ link công khai.

#### Câu 7: Nếu một giao dịch xóa dữ liệu xảy ra, hệ thống có mất dấu vết tài chính hay không?
- **Trả lời ngắn gọn:** Không. Các bảng nghiệp vụ chính áp dụng **Soft Delete** (`IsDeleted`) thay vì xóa cứng, đồng thời `AuditLogSaveChangesInterceptor` trong EF Core tự động ghi nhận bảng `AuditLogs` (ai thực hiện, thời điểm UTC+7, giá trị trước/sau) cho mọi thay đổi trên Hợp đồng và Hóa đơn mà lập trình viên không thể quên gọi tay.

---

### Nhóm C — Kỹ thuật Offline-First & Tích hợp SePay Webhook

#### Câu 8: Khi Quản lý ghi điện ngoại tuyến (`Offline-First`) rồi mạng chập chờn khiến request đồng bộ gửi lên 2 lần, hệ thống xử lý chống trùng lặp thế nào?
- **Trả lời ngắn gọn:** Mỗi bản ghi lưu tạm trong IndexedDB (`Dexie.js`) được gắn một mã định danh duy nhất sinh phía client là **`ClientSyncId`** (GUID). Khi đồng bộ lên `POST /api/electricity-readings/sync-batch`, Backend kiểm tra `ClientSyncId` (cùng cặp khóa duy nhất `RoomId + Month + Year`): nếu `ClientSyncId` đã tồn tại thì bỏ qua tạo mới và trả về kết quả thành công theo nguyên lý **Idempotent**. Cơ chế này đã được chứng minh bằng bộ test `ElectricitySyncBatchTests` và `CrossBuildingSecurityAndOfflineAuditTests`.

#### Câu 9: Xử lý ra sao nếu trong lúc Quản lý Dãy A ghi offline, ở nhà Chủ trọ cũng đã nhập chỉ số điện cho cùng phòng đó?
- **Trả lời ngắn gọn:** Backend kiểm tra tính hợp lệ của chuỗi chỉ số (`NewIndex >= OldIndex`) và bản ghi trùng kỳ `(RoomId, Month, Year)`. Nếu phòng đó đã được chốt từ một `ClientSyncId` khác, API báo xung đột/cập nhật có kiểm soát cho từng phần tử trong batch response (partial-success report) để giao diện hiển thị rõ bản ghi nào đã đồng bộ thành công, bản ghi nào cần rà soát lại, không làm hỏng cả lô 22 phòng.

#### Câu 10: Làm sao đảm bảo kẻ xấu không giả mạo Webhook gửi tới `/api/payments/sepay/webhook` để tự đánh dấu hóa đơn `PAID`?
- **Trả lời ngắn gọn:** Endpoint Webhook bắt buộc kiểm tra header `Authorization: Apikey <Secret>` bằng thuật toán so sánh hằng thời gian **`CryptographicOperations.FixedTimeEquals`** (chống Timing Attack); mọi request thiếu hoặc sai khóa lập tức bị từ chối **`HTTP 401 Unauthorized`** (đã kiểm thử trực tiếp trên Render Cloud). Đồng thời Webhook kiểm tra mã hóa đơn tồn tại, trạng thái chưa `PAID`, khớp số tiền chuyển khoản thực nhận và ghi nhận giao dịch thanh toán có mã tham chiếu chống xử lý trùng 2 lần.

#### Câu 11: Tại sao hệ thống cần có cảnh báo tiêu thụ điện `> 200%` trung bình 3 tháng? Nếu phòng mới thuê tháng đầu chưa có 3 tháng lịch sử thì sao?
- **Trả lời ngắn gọn:** Mục tiêu là chặn lỗi gõ thừa 1 chữ số (ví dụ `125` thành `1250`) hoặc rò rỉ điện sớm trước khi in hóa đơn gây tranh cãi với sinh viên. Với phòng chưa đủ 3 tháng lịch sử, hệ thống tính trung bình trên số tháng thực có (nếu tháng đầu tiên chưa có dữ liệu kỳ trước thì không bật cảnh báo giả).

---

### Nhóm D — Hiệu năng, Triển khai Cloud & Khả năng Mở rộng

#### Câu 12: Cronjob sinh hóa đơn ngày 28 chạy như thế nào và có đáp ứng tải nếu mở rộng từ 64 phòng lên 1.000 phòng không?
- **Trả lời ngắn gọn:** Cronjob chạy nền qua `IHostedService` với khóa múi giờ `Asia/Ho_Chi_Minh` (`NFR-13`), truy vấn gom theo lô (batch query) thay vì N+1 query và tạo hóa đơn trong transaction. Trên benchmark 64 phòng / 768 hợp đồng (`ScalePerformanceBenchmarkTests`), thời gian xử lý đạt chuẩn dưới ngưỡng `30 giây` (`NFR-02`). Khi mở rộng lên 1.000+ phòng, chỉ cần tách xử lý theo chunk 100 phòng kết hợp hàng đợi nền (như Hangfire / Quartz / Worker Service độc lập) và bật phân trang theo dãy mà không phải đổi mô hình Domain.

#### Câu 13: Bạn kiểm chứng chỉ tiêu tốc độ Dashboard `< 3 giây` (`NFR-01`) trên môi trường thực tế như thế nào?
- **Trả lời ngắn gọn:** Ngoài bộ `ScalePerformanceBenchmarkTests` chạy trên dữ liệu 64 phòng / 768 hợp đồng, em đã đo trực tiếp trên Render Cloud kết nối Supabase (`scripts/uat-cloud-walkthrough.ps1`): `GET /api/dashboard/summary` phản hồi **`539 ms`** ở trạng thái ấm và **`1.760 ms`** ngay sau cold start — cả hai đều dưới mức mục tiêu `3.000 ms`, nhờ tối ưu truy vấn tổng hợp (aggregate SQL) và bật nén `Brotli/Gzip`.

#### Câu 14: Triển khai trên Render Free-Tier có nhược điểm gì và bạn đã xử lý ra sao cho buổi demo?
- **Trả lời ngắn gọn:** Gói miễn phí của Render tự động ngủ (spin-down) sau 15 phút không có truy cập, khiến request đầu tiên mất khoảng 20–30 giây khởi động lại container. Trong sản phẩm thật, nâng cấp gói Always-On sẽ triệt tiêu hoàn toàn hiện tượng này; còn để bảo vệ đồ án mượt mà, em đã xây dựng sẵn `GET /api/health` nhẹ và script `scripts/demo-rehearsal-prep.ps1` đánh thức hệ thống trước khi trình diễn.

#### Câu 15: Là 1 Solo Developer làm cả BA lẫn Dev trong 70 ngày, làm sao bạn kiểm soát tiến độ và tránh vỡ phạm vi (Scope Creep)?
- **Trả lời ngắn gọn:** Em áp dụng phương pháp **Daily Plan-Driven Development**: chia 70 ngày thành 7 giai đoạn rõ mốc phát hành (`v0.1` → `v1.0-release`), mỗi ngày khóa cứng danh sách `Target Files` trong `DAY-XXX.md` và dùng script `scripts/verify-scope.ps1` kiểm toán phạm vi tự động, đồng bộ liên tục với `RTM.md` và `DEVELOPMENT_LOG.md`. Nhờ đó toàn bộ `48/48` FRs và `407/407` kiểm thử tự động hoàn thành đúng lịch mà vẫn chừa nguyên 10 ngày Buffer (Ngày 71–80) cho tinh chỉnh trước bảo vệ.
