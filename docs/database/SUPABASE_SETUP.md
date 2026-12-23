# Hướng Dẫn Thiết Lập Supabase Cloud (PostgreSQL 16 & Storage) — MBHMS

> **Mục đích:** Đẩy trọn bộ schema **16 bảng** từ EF Core Migration `AddFullDomainSchema` lên **Supabase Cloud** (`NFR-10`), khởi tạo **2 Storage Buckets** (`FR-06`, `NFR-06`) và cấu hình an toàn **`.NET User Secrets`** trên máy phát triển mà không lưu credentials thật vào Git.  
> **Script DDL đi kèm:** [supabase_schema_v1.0.sql](file:///d:/TaDuss/Boarding-House-Management/docs/database/supabase_schema_v1.0.sql) *(Idempotent — an toàn khi chạy lặp lại, tương thích bảng `__EFMigrationsHistory` của EF Core)*.

---

## Bước 1: Khởi tạo 16 Bảng trên Supabase PostgreSQL 16

Chọn **1 trong 2 cách** dưới đây (khuyên dùng **Cách 1** nếu muốn triển khai nhanh trong 30 giây):

### Cách 1: Chạy trực tiếp trên Supabase SQL Editor *(Nhanh nhất)*
1. Đăng nhập **Supabase Dashboard** $\rightarrow$ mở Project MBHMS $\rightarrow$ menu trái chọn **SQL Editor** $\rightarrow$ bấm **New query**.
2. Mở tệp [supabase_schema_v1.0.sql](file:///d:/TaDuss/Boarding-House-Management/docs/database/supabase_schema_v1.0.sql), sao chép toàn bộ nội dung dán vào trình soạn thảo SQL và bấm **Run** (`Ctrl + Enter`).
3. Chạy nhanh câu lệnh xác minh ngay trong SQL Editor để kiểm tra đủ **16 bảng nghiệp vụ** và **3 Composite Indexes hiệu năng**:
   ```sql
   SELECT table_name
   FROM information_schema.tables
   WHERE table_schema = 'public'
     AND table_name <> '__EFMigrationsHistory'
   ORDER BY table_name;

   SELECT indexname, tablename
   FROM pg_indexes
   WHERE schemaname = 'public'
     AND indexname IN (
       'IX_Rooms_BuildingId_Status',
       'IX_Invoices_BillingMonth_Status',
       'IX_Notifications_UserId_IsRead'
     );
   ```
   - Kết quả kỳ vọng: **`16` bảng `PascalCase`** (`AuditLogs`, `Buildings`, `ContractMembers`, `Contracts`, `ElectricityReadings`, `InvoiceExtraFees`, `Invoices`, `Notifications`, `PaymentTransactions`, `RoomImages`, `Rooms`, `Tenants`, `TicketComments`, `Tickets`, `Users`, `ViewingRequests`) và **`3/3` Composite Indexes**.

### Cách 2: Chạy qua EF Core CLI *(sau khi hoàn tất Bước 3)*
```powershell
dotnet ef database update `
  --project backend/src/MBHMS.Infrastructure `
  --startup-project backend/src/MBHMS.WebApi
```

---

## Bước 2: Tạo 2 Storage Buckets trên Supabase Storage

Vào menu trái **Storage** $\rightarrow$ **New bucket** để khởi tạo sẵn 2 bucket phục vụ Sprint 1–3:

| Tên Bucket | Quyền Truy Cập | Giới Hạn Tệp & MIME Cho Phép | Phạm Vi Nghiệp Vụ |
| :--- | :---: | :--- | :--- |
| **`room-images`** | **Public = ON** | `≤ 5 MB` • `image/jpeg, image/png, image/webp` | Ảnh phòng trọ hiển thị công khai trên Cổng Guest (`FR-06`, tối đa 5 ảnh/phòng) |
| **`private-documents`** | **Public = OFF** *(Private)* | `≤ 10 MB` • `application/pdf, image/jpeg, image/png, image/webp` | Ảnh CCCD 2 mặt (`FR-07`), PDF hợp đồng (`FR-09`), ảnh đồng hồ điện (`FR-15`), ảnh sự cố (`FR-30`) — chỉ cấp qua **Signed URL 15 phút (`NFR-06`)** |

---

## Bước 3: Nạp Cấu Hình Bảo Mật vào `.NET User Secrets` (Local Dev)

> **Lưu ý mạng IPv4 tại Việt Nam:** Trong bảng **Connect $\rightarrow$ Connection String** của Supabase, chọn mục **Session pooler** (cổng `5432`) để tương thích IPv4 và hỗ trợ đầy đủ EF Core Migrations. **Tuyệt đối không ghi mật khẩu thật vào `appsettings.json` hoặc commit lên Git.**

Mở PowerShell tại thư mục gốc dự án và thay các giá trị `<...>` bằng khóa thật trên máy cá nhân:

```powershell
# 1. Khởi tạo User Secrets (chạy 1 lần duy nhất)
dotnet user-secrets init --project backend/src/MBHMS.WebApi

# 2. Chuỗi kết nối PostgreSQL Supabase (Session Pooler IPv4)
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=<SESSION_POOLER_HOST>;Port=5432;Database=postgres;Username=postgres.<PROJECT_REF>;Password=<DB_PASSWORD>;SSL Mode=Require;Trust Server Certificate=true" --project backend/src/MBHMS.WebApi

# 3. Supabase URL, Keys và 2 Buckets
dotnet user-secrets set "Supabase:Url" "https://<PROJECT_REF>.supabase.co" --project backend/src/MBHMS.WebApi
dotnet user-secrets set "Supabase:AnonKey" "<SUPABASE_PUBLISHABLE_OR_ANON_KEY>" --project backend/src/MBHMS.WebApi
dotnet user-secrets set "Supabase:ServiceRoleKey" "<SUPABASE_SECRET_OR_SERVICE_ROLE_KEY>" --project backend/src/MBHMS.WebApi
dotnet user-secrets set "Supabase:Storage:PublicRoomsBucket" "room-images" --project backend/src/MBHMS.WebApi
dotnet user-secrets set "Supabase:Storage:PrivateDocumentsBucket" "private-documents" --project backend/src/MBHMS.WebApi

# 4. Email Dev Sandbox (Mailtrap — dùng cho Sprint 1 Ngày 37)
dotnet user-secrets set "Email:Provider" "Mailtrap" --project backend/src/MBHMS.WebApi
dotnet user-secrets set "Email:Mailtrap:Host" "sandbox.smtp.mailtrap.io" --project backend/src/MBHMS.WebApi
dotnet user-secrets set "Email:Mailtrap:Port" "2525" --project backend/src/MBHMS.WebApi
dotnet user-secrets set "Email:Mailtrap:Username" "<MAILTRAP_USERNAME>" --project backend/src/MBHMS.WebApi
dotnet user-secrets set "Email:Mailtrap:Password" "<MAILTRAP_PASSWORD>" --project backend/src/MBHMS.WebApi
```

---

## Bước 4: Sao Lưu Tự Động Hằng Ngày (Giữ 30 Ngày) & Quy Trình Khôi Phục (`NFR-10`, `NFR-13`)

Hệ thống áp dụng cơ chế sao lưu 2 lớp đảm bảo dữ liệu được sao lưu hằng ngày và lưu giữ tối thiểu **30 ngày** theo đúng múi giờ Việt Nam (`Asia/Ho_Chi_Minh`, `UTC+7`):

### 4.1. Lớp 1 — Tự động hóa trên Cloud qua GitHub Actions ([db-backup.yml](file:///d:/TaDuss/Boarding-House-Management/.github/workflows/db-backup.yml))
- **Lịch chạy tự động:** Hằng ngày lúc **`02:00` sáng giờ Việt Nam (`UTC+7`)** (`cron: "0 19 * * *"`), đồng thời hỗ trợ bấm chạy thủ công qua nút **Run workflow** (`workflow_dispatch`).
- **Quy trình an toàn:**
  1. Vào GitHub Repository $\rightarrow$ **Settings $\rightarrow$ Secrets and variables $\rightarrow$ Actions $\rightarrow$ New repository secret**.
  2. Tạo secret tên **`SUPABASE_DB_URL`** với giá trị là chuỗi kết nối PostgreSQL dạng URI của Supabase Session Pooler:
     `postgresql://postgres.<PROJECT_REF>:<DB_PASSWORD>@<SESSION_POOLER_HOST>:5432/postgres?sslmode=require`
  3. Workflow tự chạy `pg_dump --no-owner --no-acl`, nén `gzip -9`, kiểm tra toàn vẹn `gzip -t`, tạo tệp checksum `.sha256` và lưu trữ Artifact với **`retention-days: 30`**.
- **Kết hợp Supabase Managed Backups:** Trên Supabase Dashboard vào **Project Settings $\rightarrow$ Database $\rightarrow$ Backups** để bật/kiểm tra bản sao lưu định kỳ của nền tảng khi vận hành Production.

### 4.2. Lớp 2 — Script Sao Lưu & Dọn Bản Cũ 30 Ngày Cục Bộ ([backup-db.ps1](file:///d:/TaDuss/Boarding-House-Management/scripts/backup-db.ps1))
```powershell
# Kiểm tra cấu hình không ghi tệp (Dry-run)
powershell -ExecutionPolicy Bypass -File scripts/backup-db.ps1 -DryRun

# Sao lưu từ Docker PostgreSQL cục bộ (tự giữ 30 ngày gần nhất)
powershell -ExecutionPolicy Bypass -File scripts/backup-db.ps1 -OutputDir backups -RetentionDays 30

# Sao lưu trực tiếp từ Supabase (truyền qua biến môi trường, không lưu vào Git)
$env:MBHMS_BACKUP_DB_URL = "postgresql://postgres.<PROJECT_REF>:<DB_PASSWORD>@<HOST>:5432/postgres?sslmode=require"
powershell -ExecutionPolicy Bypass -File scripts/backup-db.ps1 -OutputDir backups -RetentionDays 30
```

### 4.3. Quy Trình Khôi Phục Khẩn Cấp (`Restore`)
1. Tải tệp `mbhms_backup_<YYYYMMDD_HHMMSS>_ICT.sql.gz` và `.sha256` từ GitHub Actions Artifacts (hoặc thư mục `backups/` cục bộ).
2. Xác minh mã băm toàn vẹn `SHA-256` trước khi khôi phục:
   ```powershell
   Get-FileHash backups/mbhms_backup_20270111_020000_ICT.sql.gz -Algorithm SHA256
   ```
3. Giải nén và nạp vào cơ sở dữ liệu đích bằng `psql`:
   ```bash
   gunzip -c mbhms_backup_20270111_020000_ICT.sql.gz | psql "$TARGET_DB_URL"
   ```
4. Kiểm chứng lại qua endpoint `GET /api/health` (`status: "Healthy"`, `timeZone: "Asia/Ho_Chi_Minh (UTC+7)"`) và đối chiếu số lượng bản ghi các bảng lõi (`Buildings`, `Rooms`, `Contracts`, `Invoices`).
