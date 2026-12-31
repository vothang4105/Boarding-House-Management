# Hướng Dẫn Triển Khai Cloud Free Tier (Supabase + Render/Railway + Vercel) — MBHMS v1.0

> **Mục tiêu (`MASTER_PLAN.md` Ngày 62):** Đưa trọn bộ hệ thống **MBHMS** lên hạ tầng Cloud công khai (Public HTTPS URL) hoàn toàn trên gói **Free Tier**, bảo đảm tương thích Cross-Origin Cookie (`Vercel` $\leftrightarrow$ `Render/Railway`), múi giờ Việt Nam `Asia/Ho_Chi_Minh (UTC+7)` (`NFR-13`) và dữ liệu mẫu **64 phòng / 3 dãy** sẵn sàng cho phiên UAT Ngày 63.

---

## 1. Kiến Trúc Triển Khai Cloud

```text
[Trình duyệt Desktop / Mobile]
        │  HTTPS (Next.js 16 App Router)
        ▼
┌──────────────────────────────┐
│ Vercel (Frontend)            │  https://<project>.vercel.app
└──────────────┬───────────────┘
               │  HTTPS + JWT Bearer + HttpOnly Cookie (SameSite=None; Secure)
               ▼
┌──────────────────────────────┐
│ Render / Railway (Backend)   │  https://<service>.onrender.com (Docker .NET 10)
│ ForwardedHeaders + Brotli    │  Dynamic PORT + /api/health
└──────┬───────────────┬───────┘
       │               ├────────► Resend API (Email Hóa đơn, Kích hoạt, Quên MK)
       │               └────────► SePay VietQR & Webhook (/api/webhooks/sepay)
       ▼
┌──────────────────────────────┐
│ Supabase Cloud (Singapore)   │  PostgreSQL 16 (Session Pooler IPv4 :5432)
│                              │  Storage Buckets: public-rooms & private-documents
└──────────────────────────────┘
```

---

## 2. Bước 1 — Chuẩn Bị Supabase Cloud (Database & 2 Storage Buckets)

1. Tạo Project trên [Supabase](https://supabase.com) tại khu vực **Singapore (`ap-southeast-1`)**.
2. Khởi tạo đủ **16 bảng** theo một trong hai cách:
   * **Cách nhanh:** Mở **SQL Editor**, dán và chạy [supabase_schema_v1.0.sql](file:///d:/TaDuss/Boarding-House-Management/docs/database/supabase_schema_v1.0.sql) (chi tiết tại [SUPABASE_SETUP.md](file:///d:/TaDuss/Boarding-House-Management/docs/database/SUPABASE_SETUP.md)).
   * **Cách tự động:** Bật `Database__AutoMigrate=true` ở Bước 2 để Backend tự chạy EF Core Migration khi khởi động.
3. Trong mục **Storage $\rightarrow$ New bucket**, tạo đủ **2 bucket**:
   * `public-rooms` (**Public = ON**) — lưu ảnh phòng công khai (`FR-06`).
   * `private-documents` (**Public = OFF**) — lưu ảnh CCCD, Hợp đồng PDF, ảnh công tơ, ảnh sự cố (`NFR-06`, truy cập qua Signed URL 15 phút).
4. Trong mục **Connect $\rightarrow$ Connection String**, lấy chuỗi **Session pooler** (cổng `5432`, tương thích IPv4) theo định dạng Npgsql:
   ```text
   Host=<SESSION_POOLER_HOST>;Port=5432;Database=postgres;Username=postgres.<PROJECT_REF>;Password=<DB_PASSWORD>;SSL Mode=Require;Trust Server Certificate=true
   ```

---

## 3. Bước 2 — Deploy Backend (.NET 10 Docker) lên Render hoặc Railway

### Cách A: Triển khai bằng Render Blueprint (`render.yaml` — Khuyên dùng)
1. Truy cập [Render Dashboard](https://dashboard.render.com) $\rightarrow$ **New + $\rightarrow$ Blueprint** $\rightarrow$ chọn repository GitHub của dự án.
2. Render tự đọc tệp [render.yaml](file:///d:/TaDuss/Boarding-House-Management/render.yaml) (`rootDir: backend`, `dockerfilePath: ./Dockerfile`, `healthCheckPath: /api/health`, `region: singapore`).
3. Điền các biến môi trường đánh dấu `sync: false` theo **Bảng 5** bên dưới và bấm **Apply**.

### Cách B: Triển khai trên Railway
1. Truy cập [Railway](https://railway.app) $\rightarrow$ **New Project $\rightarrow$ Deploy from GitHub repo**.
2. Đặt **Root Directory** = `backend` (Railway tự nhận `backend/Dockerfile` và cấp biến `PORT` động — `Program.cs` đã hỗ trợ tự động lắng nghe trên `PORT`).
3. Vào tab **Variables**, nạp danh sách biến môi trường theo **Bảng 5** và vào **Settings $\rightarrow$ Networking $\rightarrow$ Generate Domain** để lấy Public HTTPS URL.

> **Nạp bộ dữ liệu mẫu 64 phòng lần đầu (`DAY-061`):** Đặt `Seed__EnableDemoData=true` ở lần deploy đầu tiên để tự động khởi tạo `1 Owner`, `2 Managers`, `10 Tenants`, `3 Dãy`, `64 Phòng` (xem danh sách tài khoản tại [DEMO_SEED_CREDENTIALS.md](file:///d:/TaDuss/Boarding-House-Management/docs/database/DEMO_SEED_CREDENTIALS.md)). Sau khi xác minh xong có thể đổi về `false`.

---

## 4. Bước 3 — Deploy Frontend (Next.js 16) lên Vercel

1. Truy cập [Vercel](https://vercel.com) $\rightarrow$ **Add New $\rightarrow$ Project** $\rightarrow$ chọn repository GitHub.
2. Cấu hình Build:
   * **Framework Preset:** `Next.js`
   * **Root Directory:** `frontend`
3. Thêm **Environment Variables** (mẫu tại [frontend/.env.example](file:///d:/TaDuss/Boarding-House-Management/frontend/.env.example)):
   * `NEXT_PUBLIC_API_URL` = `https://<backend-public-domain>/api` *(nhớ có đuôi `/api`)*
   * `NEXT_PUBLIC_IDLE_TIMEOUT_MINUTES` = `30`
4. Bấm **Deploy**. Sau khi nhận được domain `https://<ten-app>.vercel.app`, quay lại Render/Railway cập nhật 2 biến:
   * `Cors__AllowedOrigins__0` = `https://<ten-app>.vercel.app`
   * `App__FrontendUrl` = `https://<ten-app>.vercel.app`

---

## 5. Bảng Biến Môi Trường Chuẩn (Backend Cloud Dashboard)

> **Quy tắc bảo mật:** Không bao giờ đưa giá trị thật vào Git. Chỉ dán vào mục **Environment Variables** trên Render/Railway.

| Biến môi trường | Bắt buộc | Giá trị mẫu / Ghi chú |
| :--- | :---: | :--- |
| `ASPNETCORE_ENVIRONMENT` | Có | `Production` |
| `TZ` | Có | `Asia/Ho_Chi_Minh` (`NFR-13`) |
| `Database__AutoMigrate` | Tùy chọn | `true` (tự chạy EF Core migrations nếu DB chưa có bảng) |
| `Seed__EnableDemoData` | Tùy chọn | `true` lần đầu nạp 64 phòng, sau đó `false` |
| `Swagger__Enabled` | Tùy chọn | `true` nếu muốn mở `/swagger` trên bản Demo |
| `Auth__CrossSiteCookie` | Có | `true` (bảo đảm `SameSite=None; Secure` cho Refresh Cookie) |
| `ConnectionStrings__DefaultConnection` | Có | Chuỗi PostgreSQL Session Pooler (cổng `5432`, `SSL Mode=Require`) |
| `Jwt__Secret` | Có | Chuỗi bí mật ngẫu nhiên $\ge 32$ ký tự |
| `Cors__AllowedOrigins__0` | Có | `https://<ten-app>.vercel.app` |
| `App__FrontendUrl` | Có | `https://<ten-app>.vercel.app` (dùng trong link email kích hoạt / quên MK) |
| `Supabase__Url` | Khuyên dùng | `https://<project-ref>.supabase.co` |
| `Supabase__ServiceRoleKey` | Khuyên dùng | Service Role Key của Supabase Storage |
| `Supabase__Storage__PublicRoomsBucket` | Khuyên dùng | `public-rooms` |
| `Supabase__Storage__PrivateDocumentsBucket` | Khuyên dùng | `private-documents` |
| `SePay__WebhookSecret` | Tùy chọn | API Key cấu hình trên SePay Webhook (`Authorization: Apikey <secret>`) |
| `SePay__AccountNumber` | Khuyên dùng | Số tài khoản nhận tiền VietQR |
| `SePay__AccountHolder` | Khuyên dùng | Tên chủ tài khoản (IN HOA KHÔNG DẤU) |
| `SePay__BankCode` | Khuyên dùng | Mã ngân hàng (vd: `MBBank`, `VCB`, `ACB`, `TCB`) |
| `Email__Resend__ApiKey` | Tùy chọn | Resend API Key (`re_...`); nếu để trống hệ thống chỉ ghi log, không lỗi |
| `Email__FromEmail` | Tùy chọn | `onboarding@resend.dev` (hoặc email tên miền đã xác thực) |

---

## 6. Bước 4 — Kiểm Tra Tự Động Toàn Bộ Public URL

Sau khi hoàn tất deploy Backend & Frontend, chạy script kiểm chứng tự động [smoke-test-cloud.ps1](file:///d:/TaDuss/Boarding-House-Management/scripts/smoke-test-cloud.ps1):

```powershell
powershell -ExecutionPolicy Bypass -File scripts/smoke-test-cloud.ps1 `
  -BackendUrl "https://<backend-domain>" `
  -FrontendUrl "https://<frontend-domain>.vercel.app" `
  -OwnerEmail "lan.owner@mbhms.vn" `
  -OwnerPassword "<owner_password>"
```

### Bảng Ghi Nhận Kết Quả Kiểm Nghiệm Public URL *(Đã xác minh thực tế Ngày 62–63)*

- **Public Frontend URL (Vercel):** `https://boarding-house-management-xi.vercel.app`
- **Public Backend URL (Render):** `https://mbhms-api.onrender.com`
- **Supabase Cloud (`ap-southeast-1`):** `mbhms-db` (`room-images` Public + `private-documents` Private)

| Hạng mục | URL / Endpoint | Kết quả kỳ vọng | Trạng thái |
| :--- | :--- | :--- | :---: |
| Backend Health | `GET https://mbhms-api.onrender.com/api/health` | `200 OK`, `Healthy`, `Connected`, `Asia/Ho_Chi_Minh (UTC+7)` (`396ms`) | `[x] PASS` |
| Swagger Docs | `GET https://mbhms-api.onrender.com/swagger` | Hiển thị OpenAPI v1 kèm nút `Authorize` Bearer | `[x] PASS` |
| CORS Preflight | `OPTIONS /api/auth/login` | `Access-Control-Allow-Origin` khớp Vercel + `Allow-Credentials: true` | `[x] PASS` |
| Auth + Cookie | `POST /api/auth/login` | `200 OK`, JWT hợp lệ + Cookie `HttpOnly; Secure; SameSite=None` | `[x] PASS` |
| Dashboard 64 phòng | `GET /api/dashboard/summary` | `200 OK`, `totalRooms = 64`, `3` dãy (`539ms < 3000ms`) | `[x] PASS` |
| SePay Webhook Guard | `POST /api/webhooks/sepay` | Chặn `401 Unauthorized` khi không có API Key | `[x] PASS` |
| Frontend Routes | `/`, `/rooms`, `/login`, `/dashboard`, `/portal` | `200 OK`, Tailwind v4 chuẩn Trust Teal, `0` Console/5xx errors trên Desktop & Mobile `390×844` | `[x] PASS` |
