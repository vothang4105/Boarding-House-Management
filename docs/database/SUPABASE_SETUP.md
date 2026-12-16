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

## Kiểm Tra Sao Lưu Tự Động (`NFR-10`)
- Kiểm tra tại **Project Settings $\rightarrow$ Database $\rightarrow$ Backups** (Supabase tự động quản lý bản sao lưu định kỳ; khi lên Production cấu hình lịch sao lưu hàng ngày / giữ tối thiểu 30 ngày hoặc kết hợp script `pg_dump` định kỳ ở Ngày 63).
