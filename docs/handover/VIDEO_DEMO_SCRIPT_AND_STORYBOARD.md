# Kịch Bản & Storyboard Video Demo Sản Phẩm MBHMS (<= 5 Phút)

> **Dự án:** Mini Boarding House Management System (MBHMS v1.0 — 3 Dãy / 64 Phòng)  
> **Thời lượng mục tiêu:** **`04:45`** *(an toàn dưới ngưỡng tối đa `05:00`, chừa `15s` đệm chuyển cảnh)*  
> **Môi trường quay khuyến nghị:** Cloud Live (`https://boarding-house-management-xi.vercel.app`) hoặc Local (`http://localhost:3000` sau khi nạp `--seed-demo`)  
> **Nhịp đọc lời bình:** ~`140–150` từ/phút, giọng tự nhiên, rõ ràng, không cần đọc thuộc từng chữ.

---

## 1. Bảng Tổng Quan Phân Bổ Thời Lượng (6 Phân Cảnh Vàng)

| Cảnh | Mốc thời gian | Thời lượng | Vai trò & Màn hình | Điểm nhấn giá trị cần bật lên |
| :---: | :---: | :---: | :--- | :--- |
| **01** | `00:00 – 00:35` | `35s` | **Guest** · `/rooms` | Bài toán 3 dãy / 64 phòng -> Lọc phòng trống & đặt lịch xem phòng (`<= 3` chạm) |
| **02** | `00:35 – 01:30` | `55s` | **Owner** · `/dashboard`, `/room-grid`, `/buildings` | Dashboard 4 KPI `< 3s`, Sidebar 4 cụm, `Phòng trọ` hợp nhất `[Sơ đồ \| Danh sách]`, ảnh & CRUD tại chỗ |
| **03** | `01:30 – 02:20` | `50s` | **Manager Dãy A** · `/electricity` | Cô lập dữ liệu `BR-14` (chỉ thấy Dãy A `22` phòng) + **Ghi điện Offline-First** (`Dexie.js` tự đồng bộ) |
| **04** | `02:20 – 03:20` | `60s` | **Owner -> Tenant (Mobile `390×844`)** · `/invoices`, `/portal`, `/my-invoices` | Hóa đơn 7 khoản mục, **PDF nhúng trực tiếp**, **SePay VietQR** động NAPAS247 & đối soát Webhook |
| **05** | `03:20 – 04:05` | `45s` | **Tenant -> Owner** · `/my-tickets`, `/tickets`, `/reports` | Báo sự cố kèm ảnh -> Xử lý 4 trạng thái -> Biểu đồ 12 tháng Recharts & **Xuất Excel `.xlsx`** |
| **06** | `04:05 – 04:45` | `40s` | **Swagger / Postman / GitHub README** | Kiến trúc `.NET 10 + Next.js 16 + Supabase`, `407/407` Tests, `104/104` UAT, `86/86` API & Kết thúc |
| **TỔNG** | **`00:00 – 04:45`** | **`4 phút 45 giây`** | **4 Vai trò (Desktop + Mobile)** | **Phủ đủ 100% tính năng nổi bật MVP** |

---

## 2. Storyboard & Lời Bình Chi Tiết Từng Cảnh (Voiceover Script)

### Cảnh 1 (`00:00 – 00:35` · 35 giây) — Mở đầu & Cổng Khách vãng lai
- **Màn hình / URL:** `https://boarding-house-management-xi.vercel.app/rooms` (Desktop `1920×1080`, trình duyệt ẩn danh / chưa đăng nhập).
- **Thao tác trên màn hình:**
  1. (`00:00`) Mở thẳng `/rooms` đang hiện các thẻ phòng trống (`Phòng A108`, `Phòng B201`, `Phòng C204`).
  2. (`00:15`) Chọn bộ lọc **Loại phòng -> Phòng đôi** rồi quay lại **Tất cả loại phòng**; di chuột vào nút **"Liên hệ đặt lịch xem phòng"**.
- **Chữ nổi gợi ý (Lower-third / Callout):** `MBHMS v1.0 · Quản lý Nhà trọ Mini (3 Dãy · 64 Phòng)` | `Tìm phòng trống công khai · <= 3 chạm`.
- **Lời bình (Voiceover):**
  > *"Xin chào thầy cô và các bạn. Đây là **MBHMS — Hệ thống Quản lý Nhà trọ Mini**, được thiết kế giải quyết bài toán vận hành thực tế cho mô hình 3 dãy, 64 phòng tại khu vực Làng Đại học Thủ Đức.*  
  > *Ngay cả khi chưa đăng nhập, khách tìm phòng có thể tra cứu trực tiếp danh sách phòng đang trống, lọc nhanh theo loại phòng Đơn, Đôi, Gia đình hoặc mức giá minh bạch, và gửi yêu cầu đặt lịch xem phòng chỉ trong tối đa 3 chạm."*

---

### Cảnh 2 (`00:35 – 01:30` · 55 giây) — Dashboard Chủ trọ, Sidebar 4 Cụm & Màn hình `Phòng trọ` Hợp nhất
- **Màn hình / URL:** Cửa sổ đã đăng nhập sẵn **Owner** (`lan.owner@mbhms.vn` — Nguyễn Thị Lan) tại `/dashboard` -> `/room-grid` -> `/buildings`.
- **Thao tác trên màn hình:**
  1. (`00:35`) Chuyển sang tab `/dashboard`: chỉ chuột vào 4 thẻ KPI (`Tỷ lệ lấp đầy`, `Doanh thu kỳ`, `Hóa đơn quá hạn`, `Sự cố đang mở`) và biểu đồ 12 tháng; chỉ vào thanh điều hướng bên trái 4 cụm (`TỔNG QUAN`, `QUẢN LÝ`, `VẬN HÀNH`, `HỆ THỐNG`).
  2. (`00:50`) Bấm mở nhóm **`Nhà & Phòng`** -> chọn **`Phòng trọ`** (`/room-grid`): lưới thẻ 4 màu trạng thái (`Trống`, `Đang thuê`, `Đặt cọc`, `Bảo trì`) + Panel chi tiết bên phải hiện giá thuê và thư viện ảnh phòng.
  3. (`01:05`) Bấm nút **`Sửa phòng`** ngay trong Panel chi tiết (hiện hộp thoại chỉnh sửa giá định dạng dấu `.` ngay tại chỗ) -> đóng hộp thoại -> bấm chuyển sang tab **`Danh sách`** (hiện bảng phân trang) -> bấm nhanh vào **`Dãy trọ`** (`/buildings`) cho thấy 3 dãy A/B/C và nút gửi thông báo toàn dãy.
- **Chữ nổi gợi ý:** `4 KPI thời gian thực < 3s` | `Phòng trọ hợp nhất: Sơ đồ 4 màu + Danh sách CRUD`.
- **Lời bình (Voiceover):**
  > *"Ở góc nhìn Chủ trọ — chị Nguyễn Thị Lan — Bảng điều khiển tổng hợp tức thì 4 chỉ số sống còn trên toàn bộ 64 phòng như tỷ lệ lấp đầy, doanh thu thực thu, hóa đơn quá hạn và sự cố đang mở chỉ dưới 3 giây.*  
  > *Thanh điều hướng được gom gọn thành 4 cụm trực quan. Trong mục **Phòng trọ**, chủ nhà có thể xem sơ đồ 4 màu trạng thái kèm quản lý tối đa 5 ảnh phòng, sửa giá hoặc đổi trạng thái ngay tại chỗ, và chuyển tức thì sang dạng **Danh sách** mà không cần nhảy qua lại nhiều màn hình. Bên cạnh đó, mục **Dãy trọ** hỗ trợ phân công quản lý phụ trách và gửi thông báo đồng loạt tới cư dân từng dãy."*

---

### Cảnh 3 (`01:30 – 02:20` · 50 giây) — Phân quyền Theo Dãy (`BR-14`) & Ghi Chỉ số Điện Offline-First
- **Màn hình / URL:** Cửa sổ đã đăng nhập sẵn **Manager Dãy A** (`bao.manager@mbhms.vn` — Trần Quốc Bảo) tại `/electricity` (mở sẵn DevTools -> Network tab ở góc nhỏ hoặc dùng thanh trạng thái `Trực tuyến / Ngoại tuyến` trên Header).
- **Thao tác trên màn hình:**
  1. (`01:30`) Chuyển sang cửa sổ Manager Dãy A: chỉ vào dropdown **Dãy trọ** chỉ hiện duy nhất **Dãy A (22 phòng)** — không hề thấy Dãy B/C và Sidebar tự ẩn mục `Hệ thống` (`BR-14`).
  2. (`01:45`) Chỉ vào phòng **A102** đang có badge cảnh báo **`Tăng bất thường > 200%`** so với trung bình 3 tháng.
  3. (`01:55`) Chuyển DevTools Network sang **`Offline`**: Header lập tức chuyển badge cam **`Ngoại tuyến`**. Nhập chỉ số điện mới cho 1 phòng (VD: `A101`) -> bấm Lưu -> hiện thông báo đã lưu cục bộ chờ đồng bộ (IndexedDB / `Dexie.js`).
  4. (`02:10`) Bật lại **`No throttling (Online)`**: Header chuyển xanh **`Trực tuyến`** và hệ thống tự động đồng bộ hàng loạt (`sync-batch` Idempotent) lên máy chủ!
- **Chữ nổi gợi ý:** `Cô lập dữ liệu BR-14: Quản lý Dãy A chỉ thấy 22 phòng Dãy A` | `Offline-First (Dexie.js): Ghi điện không cần mạng -> Tự đồng bộ`.
- **Lời bình (Voiceover):**
  > *"Một điểm nhấn quan trọng về bảo mật là cơ chế cô lập dữ liệu theo dãy **BR-14** bằng EF Core Global Query Filters. Khi đăng nhập tài khoản Quản lý Dãy A, anh Bảo chỉ thấy đúng 22 phòng thuộc Dãy A và mọi truy vấn trái dãy đều bị Backend chặn `403 Forbidden`.*  
  > *Khi đi chốt công tơ ở khu vực hành lang sóng yếu, hệ thống hỗ trợ **Offline-First**. Thử ngắt kết nối mạng: quản lý vẫn nhập chỉ số điện bình thường, hệ thống tự tính số kWh, cảnh báo nếu điện tăng đột biến trên 200% và lưu an toàn vào IndexedDB cục bộ. Ngay khi có mạng trở lại, dữ liệu tự động đồng bộ lên máy chủ chống trùng lặp qua `ClientSyncId`."*

---

### Cảnh 4 (`02:20 – 03:20` · 60 giây) — Hóa đơn, PDF Nhúng Trực tiếp & Thanh toán SePay VietQR (Mobile `390×844`)
- **Màn hình / URL:**
  - Nửa đầu (`20s`): Cửa sổ Owner `/invoices` -> mở chi tiết 1 hóa đơn (thấy 7 khoản mục + **PDF Hóa đơn A4 nhúng trực tiếp** trên màn hình).
  - Nửa sau (`40s`): Cửa sổ **Tenant** (`anh.a102@sv.vn` — Trần Thị Ngọc Anh) bật chế độ **Mobile `390×844`** tại `/portal` -> `/my-invoices`.
- **Thao tác trên màn hình:**
  1. (`02:20`) Trên `/invoices` (Owner): chỉ vào danh sách hóa đơn định kỳ (4 trạng thái `Nháp / Đã gửi / Đã thanh toán / Quá hạn`) và khung **PDF Hóa đơn A4** hiển thị ngay trên trang không cần tải về.
  2. (`02:40`) Chuyển sang cửa sổ **Cổng Cư dân Mobile `390×844`** (`/portal`): hiện lời chào Trần Thị Ngọc Anh (Phòng A102), banner nhắc hóa đơn `HD202612A102` (`3.802.500₫`) và thanh `BottomNav` 4 mục ở đáy màn hình.
  3. (`02:55`) Bấm ngay nút **"Thanh toán VietQR"** (1–2 chạm!): Modal **SePay VietQR** bật lên với mã QR động chuẩn NAPAS247 (đã điền sẵn ngân hàng, số tài khoản, số tiền chính xác và nội dung `HD202612A102`) cùng nút sao chép nhanh và nút kiểm tra trạng thái.
  4. (`03:10`) *(Tùy chọn)* Nhắc ngắn gọn cơ chế SePay Webhook tự động gạch nợ sang `Đã thanh toán` tức thời ngay khi ngân hàng báo có.
- **Chữ nổi gợi ý:** `Sinh 64 hóa đơn < 30s + PDF nhúng trực tiếp` | `Mobile-First 390px · Thanh toán SePay VietQR <= 3 chạm`.
- **Lời bình (Voiceover):**
  > *"Vào ngày 28 hàng tháng, Background Job tự động sinh hóa đơn hàng loạt cho toàn bộ 64 phòng dưới 30 giây, lưu cứng đơn giá lịch sử và xuất sẵn bản PDF A4 nhúng xem trực tiếp ngay trên màn hình.*  
  > *Chuyển sang giao diện di động `390px` dành cho Khách thuê: cư dân thấy ngay thông báo hóa đơn cần thanh toán ở trang chủ. Chỉ cần 1 chạm vào **Thanh toán VietQR**, hệ thống sinh mã QR động chuẩn NAPAS247 tích hợp sẵn số tiền và mã hóa đơn `HD202612A102`. Ngay khi khách chuyển khoản, **SePay Webhook** xác thực API Key và tự động gạch nợ hóa đơn sang trạng thái Đã thanh toán 24/7."*

---

### Cảnh 5 (`03:20 – 04:05` · 45 giây) — Ticket Sự cố & Báo cáo Doanh thu / Xuất Excel `.xlsx`
- **Màn hình / URL:** Tenant `/my-tickets` -> Owner `/tickets` -> Owner `/reports`.
- **Thao tác trên màn hình:**
  1. (`03:20`) Trên cửa sổ Tenant Mobile: bấm tab **`Sự cố`** (`/my-tickets`), chỉ nhanh danh sách phiếu sự cố kèm ảnh hiện trường và nút tạo phiếu mới.
  2. (`03:32`) Chuyển sang cửa sổ Owner `/tickets`: mở 1 phiếu sự cố cho thấy vòng đời 4 trạng thái (`Mới -> Đang xử lý -> Đã xong -> Đã đóng`) và khung bình luận 2 chiều.
  3. (`03:45`) Mở **`Báo cáo`** (`/reports`): cho thấy biểu đồ cột **Doanh thu 12 tháng** (Recharts), chuyển nhanh qua tab **`Công nợ quá hạn`** và **`Tỷ lệ lấp đầy`**, cuối cùng bấm nút **`Xuất Excel`** tải trực tiếp tệp `.xlsx` về máy.
- **Chữ nổi gợi ý:** `Ticket sự cố 4 trạng thái + Đánh giá 1–5 sao` | `Báo cáo 12 tháng Recharts & Xuất Excel .xlsx`.
- **Lời bình (Voiceover):**
  > *"Khi phòng có hư hỏng, khách thuê gửi phiếu báo sự cố kèm tối đa 3 ảnh ngay trên điện thoại. Quản lý và chủ nhà theo dõi tiến độ theo 4 trạng thái, trao đổi trực tiếp qua bình luận và nhận đánh giá 1 đến 5 sao sau khi đóng phiếu.*  
  > *Cuối tháng, chủ trọ theo dõi toàn cảnh dòng tiền tại mục **Báo cáo & Thống kê** với biểu đồ doanh thu 12 tháng, danh sách công nợ quá hạn kèm số ngày trễ, tỷ lệ lấp đầy từng dãy và xuất nhanh ra tệp **Excel `.xlsx`** chỉ bằng một cú bấm."*

---

### Cảnh 6 (`04:05 – 04:45` · 40 giây) — Kiến trúc Cloud, Kiểm thử Tự động & Lời kết
- **Màn hình / URL:** Tab GitHub `README.md` (kéo nhẹ qua sơ đồ Mermaid Kiến trúc 3 tầng) + Swagger UI (`https://mbhms-api.onrender.com/swagger`) hoặc terminal kết quả `407/407` Tests.
- **Thao tác trên màn hình:**
  1. (`04:05`) Hiển thị sơ đồ kiến trúc 3 tầng trên `README.md` (`Next.js 16 trên Vercel` <-> `ASP.NET Core .NET 10 trên Render` <-> `PostgreSQL 16 & Storage trên Supabase`).
  2. (`04:20`) Chuyển nhanh sang Swagger UI (`/swagger`) cho thấy trọn bộ **86 REST API endpoints** đã đi kèm Postman Collection sẵn sàng kiểm thử.
  3. (`04:32`) Chốt khung hình logo / thông tin dự án + Public Demo URL.
- **Chữ nổi gợi ý:** `.NET 10 · Next.js 16 · Supabase · Render · Vercel` | `407/407 xUnit PASS · 104/104 UAT PASS · 86/86 API`.
- **Lời bình (Voiceover):**
  > *"Về mặt kỹ thuật, MBHMS được xây dựng theo **Clean Architecture trên .NET 10** kết hợp **Next.js 16**, triển khai thực tế trên cụm Cloud gồm **Vercel, Render và Supabase**, kèm GitHub Actions CI và sao lưu cơ sở dữ liệu hàng ngày.*  
  > *Hệ thống đã hoàn thiện 100% 48 yêu cầu chức năng MVP, vượt qua **407 bài kiểm thử tự động xUnit**, **104 kịch bản UAT** và cung cấp đầy đủ đặc tả **OpenAPI 3.0 cùng 86 endpoint Postman Collection** tại thư mục gốc repository.*  
  > *Cảm ơn thầy cô và các bạn đã theo dõi phần trình bày Demo sản phẩm MBHMS!"*

---

## 3. Phương Án Dự Phòng Khi Quay (Fallback Plan)

| Tình huống phát sinh lúc quay | Cách xử lý tức thời |
| :--- | :--- |
| **Render Free Tier bị ngủ (cold start 30–50s)** | Luôn chạy `scripts/demo-rehearsal-prep.ps1` trước khi bấm Record `1–2` phút để đánh thức sẵn toàn bộ API. |
| **Mạng Internet chập chờn khi quay Cảnh 3–4** | Có thể quay hoàn toàn trên môi trường Local (`http://localhost:3000` + `http://localhost:5143` đã nạp `--seed-demo`), giao diện và tính năng giống 100% Cloud Live. |
| **Không cần chuyển khoản ngân hàng thật khi quay Cảnh 4** | Chỉ cần hiện rõ modal SePay VietQR động (`HD202612A102` + `3.802.500₫`), hoặc bắn 1 request thử nghiệm `POST /api/webhooks/sepay` từ Postman ở màn hình phụ rồi bấm `"Kiểm tra trạng thái"` để thấy hóa đơn tự đổi sang `Đã thanh toán`. |
| **Quay xong dài quá `05:00`** | Cắt bớt khoảng chờ load trang (`dead air`) trong CapCut / OBS và tăng nhẹ tốc độ đoạn cuộn danh sách lên `1.15x` để khóa cứng tổng thời lượng ở **`04:30 – 04:50`**. |
