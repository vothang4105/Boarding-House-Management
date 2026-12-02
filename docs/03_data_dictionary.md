# MBHMS — TÀI LIỆU TỪ ĐIỂN DỮ LIỆU CHI TIẾT
# (Detailed Data Dictionary: PostgreSQL 16 & .NET 10 EF Core Mapping)

> **Dự án:** Mini Boarding House Management System (MBHMS)  
> **Khách hàng:** Chị Nguyễn Thị Lan — Chủ nhà trọ cá nhân tại Làng Đại học Thủ Đức, TP.HCM  
> **Quy mô:** 3 dãy trọ (`Dãy A`, `Dãy B`, `Dãy C`) · 64 phòng · Đối tượng chính: Sinh viên  
> **Phiên bản tài liệu:** 1.0 (Chuẩn bị chốt Baseline `CP-04`, đồng bộ `CR-01` SePay VietQR & Webhook)  
> **Ngày phát hành:** 2026-12-03  
> **Căn cứ thiết kế:** `docs/diagrams/erd.dbml` (`CP-01`), Luồng nghiệp vụ Use Case/Sequence/BPMN (`CP-02`), 11 Màn hình Mockup Hi-Fi & `DESIGN.md` (`CP-03`), `docs/requirements/SRS.md`

---

## MỤC LỤC

1. [Quy ước chung, Phân tầng Kế thừa & Ánh xạ Kiểu dữ liệu](#1-quy-ước-chung-phân-tầng-kế-thừa--ánh-xạ-kiểu-dữ-liệu)
2. [Bảng tổng hợp Danh mục Enum toàn hệ thống](#2-bảng-tổng-hợp-danh-mục-enum-toàn-hệ-thống)
3. [Cụm 1: Quản trị Người dùng, Nhà & Phòng (5 bảng)](#3-cụm-1-quản-trị-người-dùng-nhà--phòng-5-bảng)
4. [Cụm 2: Khách thuê & Hợp đồng (3 bảng)](#4-cụm-2-khách-thuê--hợp-đồng-3-bảng)
5. [Cụm 3: Chỉ số Điện Offline-First (1 bảng)](#5-cụm-3-chỉ-số-điện-offline-first-1-bảng)
6. [Cụm 4: Hóa đơn & Đối soát Thanh toán SePay (3 bảng)](#6-cụm-4-hóa-đơn--đối-soát-thanh-toán-sepay-3-bảng)
7. [Cụm 5: Sự cố, Thông báo & Nhật ký Kiểm toán (4 bảng)](#7-cụm-5-sự-cố-thông-báo--nhật-ký-kiểm-toán-4-bảng)
8. [Ma trận Trường tính toán động & Suy dẫn trên Giao diện (`CP-03`)](#8-ma-trận-trường-tính-toán-động--suy-dẫn-trên-giao-diện-cp-03)
9. [Tổng hợp Chiến lược Index, Khóa ngoại (`ON DELETE`) & Lưu trữ Tệp](#9-tổng-hợp-chiến-lược-index-khóa-ngoại-on-delete--lưu-trữ-tệp)
10. [Phụ lục Đồng bộ Mã nguồn chuẩn bị Ngày 22 (`EF Core Entities`)](#10-phụ-lục-đồng-bộ-mã-nguồn-chuẩn-bị-ngày-22-ef-core-entities)

---

## 1. Quy ước chung, Phân tầng Kế thừa & Ánh xạ Kiểu dữ liệu

### 1.1. Cấu trúc chuẩn 5 cột của bảng đặc tả
Mỗi bảng vật lý trong cơ sở dữ liệu PostgreSQL (trên hạ tầng **Supabase**) được đặc tả thống nhất qua 5 cột:
- **Tên cột:** Khớp chính xác 100% với tên cột đã nghiệm thu trong `docs/diagrams/erd.dbml` (`CP-01`), sử dụng chuẩn đặt tên `PascalCase` đồng nhất giữa C# Entity và EF Core Migration.
- **Kiểu PostgreSQL:** Kiểu dữ liệu vật lý thực tế khi sinh DDL trên PostgreSQL 16+.
- **Kiểu C# (.NET 10):** Kiểu dữ liệu thuộc tính (`Property`) trên tầng `MBHMS.Domain.Entities` (sử dụng Nullable Reference Types bật mặc định).
- **Ràng buộc:** Khóa chính (`PK`), Khóa ngoại (`FK`), Duy nhất (`UNIQUE`), Bắt buộc (`NOT NULL` / `NULL`), Giá trị mặc định (`DEFAULT`) và Ràng buộc kiểm tra miền giá trị (`CHECK`).
- **Mô tả & Quy tắc nghiệp vụ:** Giải thích ý nghĩa nghiệp vụ, truy vết trực tiếp tới các mã yêu cầu `FR-01..48`, `BR-01..14`, `NFR-01..13` và `CR-01`.

### 1.2. Phân tầng Kế thừa Thực thể (`BaseEntity` & `AuditableEntity`)
Để tránh lặp lại dư thừa các cột hạ tầng và chuẩn hóa cơ chế kiểm toán / xóa mềm trong Clean Architecture (`MBHMS.Domain/Common/`):

| Nhóm Kế Thừa | Bảng Áp Dụng (Tổng 16 bảng) | Nhóm Cột Hạ Tầng Chuẩn Hóa trên `erd.dbml` | Cơ Chế Vận Hành ở Tầng EF Core (.NET 10) |
| :--- | :--- | :--- | :--- |
| **Nhóm A: Thực thể Nghiệp vụ Chính**<br>(`AuditableEntity : BaseEntity, ISoftDeletable`) | `Users`, `Buildings`, `Rooms`, `Tenants`, `Contracts`, `Invoices` *(6 bảng)* | • `Id` (`uuid`, `PK`, `DEFAULT gen_random_uuid()`)<br>• `IsDeleted` (`boolean`, `NOT NULL`, `DEFAULT false`)<br>• `DeletedAt` (`timestamptz`, `NULL`)<br>• `CreatedAt` (`timestamptz`, `NOT NULL`, `DEFAULT now()`)<br>• `UpdatedAt` (`timestamptz`, `NOT NULL`, `DEFAULT now()`) | • Tự động gán `CreatedAt`/`UpdatedAt` qua `AuditableEntitySaveChangesInterceptor`.<br>• Khi xóa bản ghi: chuyển `IsDeleted = true`, ghi `DeletedAt` (Soft Delete), kết hợp Global Query Filter `e => !e.IsDeleted`.<br>• *Ghi chú mở rộng C#:* Lớp `AuditableEntity.cs` hỗ trợ thêm `CreatedBy`, `UpdatedBy`, `DeletedBy` (`uuid NULL`) phục vụ truy vết nội bộ khi cấu hình Migration ở Ngày 22. |
| **Nhóm B: Thực thể Luồng Trạng thái Có Cập nhật**<br>(`BaseEntity` + `CreatedAt`, `UpdatedAt`) | `ViewingRequests`, `Tickets` *(2 bảng)* | • `Id` (`uuid`, `PK`, `DEFAULT gen_random_uuid()`)<br>• `CreatedAt` (`timestamptz`, `NOT NULL`, `DEFAULT now()`)<br>• `UpdatedAt` (`timestamptz`, `NOT NULL`, `DEFAULT now()`) | • Có vòng đời chuyển trạng thái nhiều bước (`PENDING -> CONFIRMED...`, `NEW -> CLOSED`), không áp dụng xóa mềm; lịch sử lưu vĩnh viễn theo phòng/khách thuê. |
| **Nhóm C: Thực thể Phụ thuộc, Đối soát & Bất biến**<br>(`BaseEntity` – Append/Cascade) | `RoomImages`, `ContractMembers`, `ElectricityReadings`, `InvoiceExtraFees`, `PaymentTransactions`, `TicketComments`, `Notifications`, `AuditLogs` *(8 bảng)* | • `Id` (`uuid`, `PK`, `DEFAULT gen_random_uuid()`)<br>• `CreatedAt` hoặc `Timestamp` (`timestamptz`, `NOT NULL`, `DEFAULT now()`) | • Bảng con đi theo vòng đời bảng cha (`ON DELETE CASCADE`) hoặc bảng sự kiện/chứng từ bất biến (`PaymentTransactions`, `ElectricityReadings`, `AuditLogs`). |

> **Quy ước trình bày gọn gàng:** Ở các Mục `3` đến `7`, mọi bảng vẫn liệt kê **đầy đủ 100% danh sách cột theo đúng thứ tự của `erd.dbml`** (để đảm bảo tra cứu 1:1 không sót cột khi viết Fluent API ở Ngày 22), trong đó nhóm cột hạ tầng cuối bảng tham chiếu ngắn gọn về quy ước **Nhóm A / B / C** ở trên.

### 1.3. Chuẩn hóa Kiểu dữ liệu Đặc thù (`PostgreSQL 16` $\leftrightarrow$ `C# .NET 10`)

| Đặc Thù Nghiệp Vụ | Kiểu Vật Lý PostgreSQL | Kiểu C# (.NET 10) | Cấu Hình Fluent API (EF Core) | Lý Do Kỹ Thuật & Ràng Buộc NFR |
| :--- | :--- | :--- | :--- | :--- |
| **Định danh & Khóa đồng bộ** | `uuid` | `Guid` | `.HasDefaultValueSql("gen_random_uuid()")` | Chống lộ số thứ tự tuần tự trên URL công khai; hỗ trợ sinh UUID phía client (`Dexie.js`) khi mất mạng (`NFR-09`). |
| **Tiền tệ Việt Nam Đồng (`VNĐ`)** | `numeric(12,0)` | `decimal` | `.HasPrecision(12, 0)` | Tiền VNĐ không dùng số lẻ thập phân (`NFR-12`), lưu tối đa tới `999.999.999.999₫` không sai số dấu phẩy động. *(Tinh chỉnh vật lý từ ký hiệu `decimal(12,2)` logic trong `erd.dbml`)*. |
| **Diện tích phòng ($\text{m}^2$)** | `numeric(5,2)` | `decimal` | `.HasPrecision(5, 2)` | Biểu diễn chính xác diện tích lẻ như `18.50`, `25.00` $\text{m}^2$ (tối đa `999.99`). |
| **Thời điểm sự kiện** | `timestamptz` | `DateTimeOffset` | `.HasColumnType("timestamptz")` | Lưu chuẩn kèm múi giờ, khóa cứng hiển thị và tính mốc Cronjob theo `Asia/Ho_Chi_Minh` (`UTC+7` – `NFR-13`). |
| **Ngày lịch thuần túy** | `date` | `DateOnly` | `.HasColumnType("date")` | Tránh lệch ngày do đổi múi giờ cho `DateOfBirth`, `StartDate`, `EndDate`, `ActualEndDate`, `JoinedAt`, `DueDate`. |
| **Dữ liệu bán cấu trúc (Webhook / Audit)** | `jsonb` | `string?` | `.HasColumnType("jsonb")` | Tối ưu lưu trữ nhị phân có thể đánh chỉ mục GIN và truy vấn trực tiếp trường JSON cho `GatewayResponsePayload`, `OldValues`, `NewValues` (`CR-01`, `NFR-11`). |
| **Chuỗi trạng thái (Enum)** | `varchar(20..50)` | `Enum` (C#) | `.HasConversion<string>().HasMaxLength(N)` | Dữ liệu trong DB tự mô tả rõ nghĩa (`PAID`, `OCCUPIED`), an toàn khi đọc báo cáo SQL trực tiếp trên Supabase. |

---

## 2. Bảng tổng hợp Danh mục Enum toàn hệ thống

Bảng dưới đây khóa chặt ánh xạ 3 chiều giữa **Tên Enum C# (`MBHMS.Domain.Enums`)**, **Giá trị chuỗi lưu trong PostgreSQL (`erd.dbml`)**, và **Nhãn hiển thị Tiếng Việt + Token màu (`DESIGN.md` / `CP-03`)**:

| Tên Enum C# | Áp Dụng Tại Cột | Giá Trị Lưu DB (`varchar`) | Nhãn Hiển Thị Tiếng Việt (`NFR-12`) | Mã Màu UI (`DESIGN.md` Mục 7) & Quy Tắc Nghiệp Vụ |
| :--- | :--- | :--- | :--- | :--- |
| **`UserRole`** | `Users.Role` | `OWNER`<br>`MANAGER`<br>`TENANT` | Chủ trọ<br>Quản lý dãy<br>Khách thuê | • `OWNER`: Toàn quyền 3 dãy & Dashboard tài chính.<br>• `MANAGER`: Cô lập theo `Buildings.ManagerId` (`BR-14`).<br>• `TENANT`: Chỉ xem phòng, hợp đồng, hóa đơn & ticket của mình.<br>• *Lưu ý:* `Guest` (Khách vãng lai) truy cập Public Portal không cần tài khoản nên không có giá trị trong `Users.Role`. |
| **`RoomType`** | `Rooms.RoomType` | `SINGLE`<br>`DOUBLE`<br>`FAMILY` | Phòng Đơn<br>Phòng Đôi<br>Phòng Gia đình | • `SINGLE`: Sức chứa tối đa `1` người (`FR-03`, `BR-10`).<br>• `DOUBLE`: Sức chứa tối đa `2` người.<br>• `FAMILY`: Sức chứa tối đa `4` người (3–4 người). |
| **`RoomStatus`** | `Rooms.Status` | `EMPTY`<br>`OCCUPIED`<br>`DEPOSITED`<br>`MAINTENANCE` | Trống<br>Đang thuê<br>Đặt cọc giữ chỗ<br>Bảo trì | • `EMPTY`: Emerald (`#ECFDF5` / `#047857`) – Hiển thị công khai cho Guest (`FR-04`).<br>• `OCCUPIED`: Blue (`#EFF6FF` / `#1D4ED8`) – Tự động bật khi kích hoạt HĐ (`FR-12`).<br>• `DEPOSITED`: Amber (`#FFFBEB` / `#B45309`).<br>• `MAINTENANCE`: Rose (`#FEF2F2` / `#B91C1C`). |
| **`ViewingRequestStatus`** | `ViewingRequests.Status` | `PENDING`<br>`CONFIRMED`<br>`COMPLETED`<br>`CANCELLED` | Chờ xác nhận<br>Đã xác nhận lịch<br>Đã xem phòng<br>Đã hủy | • Mặc định `PENDING` khi Guest gửi form đặt lịch (`UC-02`).<br>• Khi chuyển `CANCELLED`, khuyến nghị nhập `CancelReason` để phản hồi khách. |
| **`ContractStatus`** | `Contracts.Status` | `DRAFT`<br>`ACTIVE`<br>`EXPIRED`<br>`TERMINATED` | Bản nháp<br>Đang hiệu lực<br>Đã hết hạn<br>Chấm dứt trước hạn | • Mỗi phòng chỉ có tối đa `1` hợp đồng `ACTIVE` tại một thời điểm.<br>• Khi chuyển `TERMINATED`, bắt buộc ghi nhận `ActualEndDate`, `TerminationReason` và `RefundedDepositAmount` (`FR-11`, `BR-11`). |
| **`InvoiceStatus`** | `Invoices.Status` | `DRAFT`<br>`SENT`<br>`PAID`<br>`OVERDUE`<br>`CANCELLED` | Nháp<br>Đã gửi (Chờ thanh toán)<br>Đã thanh toán<br>Quá hạn<br>Đã hủy | • `DRAFT`: Slate (`#F1F5F9`/`#475569`) – Ẩn với Tenant, cho phép sửa phụ thu (`FR-23`).<br>• `SENT`: Amber (`#FFFBEB`/`#B45309`) – Đã phát hành email/in-app (`FR-24`).<br>• `PAID`: Emerald (`#ECFDF5`/`#047857`) – Khóa chỉnh sửa.<br>• `OVERDUE`: Red (`#FEF2F2`/`#DC2626`) – Tự chuyển sau `23:59` ngày `05` (`BR-08`).<br>• `CANCELLED`: Hủy hóa đơn sinh nhầm (ghi nhận `AuditLogs`). |
| **`PaymentMethod`** | `Invoices.PaymentMethod`<br>`PaymentTransactions.PaymentMethod` | `SEPAY_VIETQR`<br>`CASH` | Chuyển khoản VietQR (SePay)<br>Tiền mặt | • `SEPAY_VIETQR`: Đối soát tự động qua SePay Webhook (`FR-25`, `FR-26`, `CR-01`).<br>• `CASH`: Owner/Manager xác nhận thu tiền mặt trực tiếp (`FR-25`). |
| **`TicketSeverity`** | `Tickets.Severity` | `LOW`<br>`MEDIUM`<br>`HIGH`<br>`URGENT` | Thấp<br>Trung bình<br>Cao<br>Khẩn cấp | • Mặc định `MEDIUM` khi Tenant tạo báo cáo sự cố (`FR-30`).<br>• Dùng sắp xếp ưu tiên xử lý trên màn hình vận hành của Manager/Owner (`FR-32`). |
| **`TicketStatus`** | `Tickets.Status` | `NEW`<br>`IN_PROGRESS`<br>`RESOLVED`<br>`CLOSED` | Mới<br>Đang xử lý<br>Đã xử lý<br>Đã đóng | • Luồng 4 trạng thái chuẩn (`FR-31`).<br>• Chỉ khi đạt trạng thái `CLOSED`, Tenant mới được mở khóa gửi đánh giá `1–5` sao (`FR-34`). |
| **`NotificationType`** | `Notifications.Type` | `INVOICE`<br>`TICKET`<br>`CONTRACT`<br>`SYSTEM` | Hóa đơn<br>Sự cố bảo trì<br>Hợp đồng<br>Thông báo chung | • Phân loại biểu tượng trong hộp chuông thông báo In-app (`FR-36`) và thông báo chung theo dãy của Owner (`FR-38`). |
| **`AuditAction`** | `AuditLogs.Action` | `INSERT`<br>`UPDATE`<br>`DELETE` | Tạo mới<br>Cập nhật<br>Xóa (Soft/Hard) | • Ghi nhận tự động qua EF Core `SaveChangesInterceptor` đối với `Contract` và `Invoice` (`NFR-11`). |

---

## 3. Cụm 1: Quản trị Người dùng, Nhà & Phòng (5 bảng)

### 3.1. Bảng `Users` — Tài khoản Người dùng Hệ thống
- **Mô tả:** Lưu trữ thông tin định danh đăng nhập, mật khẩu băm `Bcrypt`, vai trò phân quyền (`RBAC`) và token kích hoạt / khôi phục mật khẩu cho 3 vai trò nội bộ (`OWNER`, `MANAGER`, `TENANT`).
- **Phân nhóm kế thừa:** Nhóm A (`AuditableEntity` – Hỗ trợ Soft Delete).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính định danh tài khoản người dùng. |
| `Email` | `varchar(255)` | `string` | `NOT NULL`, `UNIQUE` | Địa chỉ email dùng làm tên đăng nhập duy nhất và nhận thông báo tự động (`FR-37`, `FR-45`). Lưu chuẩn chữ thường (`lowercase`). |
| `PasswordHash` | `varchar(255)` | `string` | `NOT NULL` | Chuỗi băm mật khẩu thuật toán `Bcrypt` với `work factor >= 10` (mặc định `11` theo `NFR-04`); tuyệt đối không lưu mật khẩu dạng rõ. |
| `FullName` | `varchar(150)` | `string` | `NOT NULL` | Họ và tên đầy đủ tiếng Việt có dấu (`FR-48`, `NFR-12`). |
| `PhoneNumber` | `varchar(20)` | `string` | `NOT NULL` | Số điện thoại liên hệ định dạng Việt Nam (`10–11` chữ số, vd: `0901234567`). |
| `Role` | `varchar(20)` | `UserRole` | `NOT NULL`, `CHECK (Role IN ('OWNER','MANAGER','TENANT'))` | Vai trò phân quyền gốc gắn vào JWT Claim `role` (`NFR-05`). |
| `ActivationToken` | `varchar(255)` | `string?` | `NULL` | Token dùng một lần gửi qua email khi Owner/Manager tạo tài khoản cho Tenant đặt mật khẩu lần đầu (`FR-44`); xóa về `NULL` sau khi kích hoạt. |
| `ResetPasswordToken` | `varchar(255)` | `string?` | `NULL` | Token khôi phục mật khẩu qua email có thời hạn hiệu lực ngắn (`15` phút – `FR-46`); xóa về `NULL` ngay sau khi đổi mật khẩu. |
| `IsActive` | `boolean` | `bool` | `NOT NULL`, `DEFAULT true` | Trạng thái cho phép đăng nhập (`false` khi chờ Tenant kích hoạt lần đầu hoặc bị khóa tạm thời). |
| `IsDeleted` | `boolean` | `bool` | `NOT NULL`, `DEFAULT false` | Cờ xóa mềm (Nhóm A – `ISoftDeletable`). |
| `DeletedAt` | `timestamptz` | `DateTimeOffset?` | `NULL` | Thời điểm thực hiện xóa mềm (`Asia/Ho_Chi_Minh`). |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm tạo tài khoản (`NFR-13`). |
| `UpdatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm cập nhật hồ sơ/mật khẩu gần nhất (`FR-48`). |

---

### 3.2. Bảng `Buildings` — Dãy Nhà trọ
- **Mô tả:** Quản lý 3 dãy nhà trọ vật lý (`Dãy A`, `Dãy B`, `Dãy C`) tại Làng Đại học Thủ Đức và chỉ định Quản lý trực tiếp phụ trách từng dãy.
- **Phân nhóm kế thừa:** Nhóm A (`AuditableEntity` – Hỗ trợ Soft Delete).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính định danh dãy trọ (`FR-01`). |
| `Name` | `varchar(100)` | `string` | `NOT NULL` | Tên hiển thị dãy trọ (vd: `Dãy A - Khu ĐHQG`, `Dãy B`, `Dãy C`). |
| `Address` | `varchar(255)` | `string` | `NOT NULL` | Địa chỉ chi tiết của dãy trọ phục vụ hiển thị công khai và in trên hợp đồng/hóa đơn. |
| `TotalRooms` | `integer` | `int` | `NOT NULL`, `DEFAULT 0`, `CHECK (TotalRooms >= 0)` | Tổng số phòng vật lý thiết kế của dãy (tổng 3 dãy = `64` phòng). |
| `ManagerId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Users.Id (ON DELETE RESTRICT)` | Người quản lý phụ trách dãy (`FR-47`). **Đây là khóa gốc bắt buộc** để áp dụng **EF Core Global Query Filter** cô lập dữ liệu theo `BR-14` (nếu dãy do chủ trọ tự quản trực tiếp, gán `Id` của `OWNER`). |
| `IsDeleted` | `boolean` | `bool` | `NOT NULL`, `DEFAULT false` | Cờ xóa mềm (chỉ cho phép xóa khi dãy không còn phòng `OCCUPIED` hoặc hợp đồng `ACTIVE`). |
| `DeletedAt` | `timestamptz` | `DateTimeOffset?` | `NULL` | Thời điểm xóa mềm dãy trọ. |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm khởi tạo dãy trọ. |
| `UpdatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm cập nhật thông tin dãy gần nhất. |

---

### 3.3. Bảng `Rooms` — Phòng trọ
- **Mô tả:** Quản lý danh sách 64 phòng cho thuê, diện tích, đơn giá thuê cơ bản, loại sức chứa và trạng thái vận hành trực quan trên Sơ đồ phòng dạng Grid (`03_room_grid.png`).
- **Phân nhóm kế thừa:** Nhóm A (`AuditableEntity` – Hỗ trợ Soft Delete).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính định danh phòng trọ (`FR-02`). |
| `BuildingId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Buildings.Id (ON DELETE CASCADE)`, `UK(BuildingId, RoomNumber)` | Dãy trọ chứa phòng này; dùng lọc trực tiếp theo quyền `Manager` (`BR-14`). |
| `RoomNumber` | `varchar(20)` | `string` | `NOT NULL`, `UK(BuildingId, RoomNumber)` | Mã/số phòng ngắn gọn dễ nhận biết (vd: `A101`, `B204`, `C302`), duy nhất trong phạm vi một dãy. |
| `AreaSquareMeters` | `numeric(5,2)` | `decimal` | `NOT NULL`, `CHECK (AreaSquareMeters > 0)` | Diện tích sử dụng tính bằng $\text{m}^2$ (vd: `18.00`, `24.50`, `32.00`), hiển thị trên thẻ phòng Guest Portal (`10_guest_room_list.png`). |
| `BasePrice` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (BasePrice >= 0)` | Giá thuê phòng niêm yết hàng tháng (VNĐ nguyên đồng, vd: `2500000` hiển thị `2.500.000₫` – `NFR-12`); làm mặc định cho `Contracts.MonthlyRent` và `Contracts.DepositAmount` (`BR-06`). |
| `RoomType` | `varchar(20)` | `RoomType` | `NOT NULL`, `CHECK (RoomType IN ('SINGLE','DOUBLE','FAMILY'))` | Phân loại 3 nhóm phòng chuẩn (`FR-03`). |
| `MaxOccupants` | `integer` | `int` | `NOT NULL`, `CHECK (MaxOccupants IN (1, 2, 4))` | Sức chứa tối đa tương ứng loại phòng: Đơn = `1`, Đôi = `2`, Gia đình = `4` (`BR-10`). Hệ thống chặn tạo/thêm thành viên hợp đồng vượt con số này. |
| `Status` | `varchar(20)` | `RoomStatus` | `NOT NULL`, `DEFAULT 'EMPTY'`, `CHECK (Status IN ('EMPTY','OCCUPIED','DEPOSITED','MAINTENANCE'))` | 4 trạng thái màu trên Sơ đồ Grid (`FR-04`, `FR-05`). Tự động chuyển sang `OCCUPIED` khi tạo hợp đồng hiệu lực (`FR-12`). |
| `IsDeleted` | `boolean` | `bool` | `NOT NULL`, `DEFAULT false` | Cờ xóa mềm phòng trọ. |
| `DeletedAt` | `timestamptz` | `DateTimeOffset?` | `NULL` | Thời điểm xóa mềm phòng trọ. |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm tạo phòng. |
| `UpdatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm cập nhật trạng thái/giá phòng gần nhất. |

---

### 3.4. Bảng `RoomImages` — Thư viện Ảnh Phòng trọ
- **Mô tả:** Lưu khóa đối tượng ảnh chụp thực tế của từng phòng trên Supabase Public Bucket phục vụ trang tra cứu phòng trống công khai cho khách vãng lai (`11_guest_room_detail.png`).
- **Phân nhóm kế thừa:** Nhóm C (`BaseEntity` – Xóa theo phòng cha).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính định danh bản ghi ảnh phòng. |
| `RoomId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Rooms.Id (ON DELETE CASCADE)` | Phòng trọ sở hữu bức ảnh này. Tầng Application chặn upload vượt quá **tối đa `5` ảnh/phòng** (`FR-06`). |
| `ImageKey` | `varchar(500)` | `string` | `NOT NULL` | Đường dẫn/Object Key lưu trong bucket công khai `public-rooms` trên Supabase Storage (chỉ nhận `JPG/PNG`, dung lượng $\le 5\text{MB}$/ảnh – `FR-06`). |
| `IsPrimary` | `boolean` | `bool` | `NOT NULL`, `DEFAULT false` | Đánh dấu ảnh bìa đại diện hiển thị ngoài danh sách phòng trống (`10_guest_room_list.png`); mỗi phòng tối đa 1 ảnh `IsPrimary = true`. |
| `DisplayOrder` | `integer` | `int` | `NOT NULL`, `DEFAULT 0`, `CHECK (DisplayOrder BETWEEN 0 AND 4)` | Thứ tự sắp xếp trên thanh trượt Carousel chi tiết phòng (`0..4`). |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm tải ảnh lên hệ thống. |

---

### 3.5. Bảng `ViewingRequests` — Đơn Đăng ký Xem phòng (Guest)
- **Mô tả:** Tiếp nhận yêu cầu đặt lịch hẹn xem phòng trống từ Khách vãng lai (`Guest`) không cần đăng nhập (`UC-02`, màn hình `11_guest_room_detail.png`) để Manager/Owner liên hệ xác nhận.
- **Phân nhóm kế thừa:** Nhóm B (`BaseEntity` + `CreatedAt`, `UpdatedAt`).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính định danh đơn đăng ký xem phòng. |
| `RoomId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Rooms.Id (ON DELETE CASCADE)` | Phòng đang ở trạng thái `EMPTY` mà khách muốn đặt lịch tới xem (`UC-02`; nếu phòng vừa chuyển trạng thái khác trước lúc bấm gửi, trả thông báo ngoại lệ `AF-02`). |
| `GuestName` | `varchar(150)` | `string` | `NOT NULL` | Họ và tên khách vãng lai nhập tại ô riêng trên Bottom Sheet đặt lịch. |
| `GuestPhoneNumber` | `varchar(20)` | `string` | `NOT NULL` | Số điện thoại liên hệ của khách vãng lai (kiểm tra định dạng SĐT Việt Nam hợp lệ và chống spam cùng SĐT + cùng phòng trong khung giờ gần). |
| `GuestEmail` | `varchar(255)` | `string?` | `NULL` | Email tùy chọn nếu khách muốn nhận xác nhận lịch hẹn qua thư điện tử. |
| `PreferredTime` | `timestamptz` | `DateTimeOffset` | `NOT NULL` | Ngày & khung giờ khách hẹn tới xem phòng (gộp từ 2 ô chọn `Ngày xem` + `Giờ xem` trên UI `11_guest_room_detail.png` theo múi giờ `Asia/Ho_Chi_Minh` – `NFR-13`). |
| `Status` | `varchar(20)` | `ViewingRequestStatus` | `NOT NULL`, `DEFAULT 'PENDING'`, `CHECK (Status IN ('PENDING','CONFIRMED','COMPLETED','CANCELLED'))` | Trạng thái xử lý lịch hẹn của Manager/Owner. |
| `CancelReason` | `text` | `string?` | `NULL` | Lý do hủy lịch hẹn (ví dụ: phòng đã nhận cọc trước hoặc khách báo bận). |
| `Note` | `text` | `string?` | `NULL` | Ghi chú thêm từ khách vãng lai (vd: *"Em đi 2 người, muốn xem thêm chỗ để xe"*). |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm khách bấm gửi yêu cầu đặt lịch. |
| `UpdatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm Manager/Owner cập nhật trạng thái đơn gần nhất. |

---

## 4. Cụm 2: Khách thuê & Hợp đồng (3 bảng)

### 4.1. Bảng `Tenants` — Hồ sơ Định danh Khách thuê
- **Mô tả:** Lưu trữ thông tin căn cước pháp lý của khách thuê trọ, tách biệt với bảng tài khoản `Users` để hỗ trợ tạo hồ sơ ký hợp đồng trước rồi mới kích hoạt tài khoản đăng nhập sau (`FR-07`, `FR-44`), đồng thời đảm bảo mỗi công dân chỉ có duy nhất một hồ sơ gốc (`BR-13`).
- **Phân nhóm kế thừa:** Nhóm A (`AuditableEntity` – Hỗ trợ Soft Delete).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính định danh hồ sơ khách thuê. |
| `UserId` | `uuid` | `Guid?` | `NULL`, `FK -> Users.Id (ON DELETE SET NULL)` | Liên kết 1–1 sang tài khoản đăng nhập `Users` khi khách đã được cấp/kích hoạt tài khoản (`FR-44`). |
| `FullName` | `varchar(150)` | `string` | `NOT NULL` | Họ và tên khai sinh khớp trên thẻ Căn cước công dân (`FR-07`). |
| `PhoneNumber` | `varchar(20)` | `string` | `NOT NULL` | Số điện thoại chính của khách thuê. |
| `Email` | `varchar(255)` | `string?` | `NULL` | Địa chỉ email nhận link kích hoạt tài khoản, hợp đồng và hóa đơn hàng tháng (`FR-24`, `FR-44`). |
| `DateOfBirth` | `date` | `DateOnly?` | `NULL` | Ngày tháng năm sinh của khách thuê (`FR-07`). |
| `IdentityNumber` | `varchar(20)` | `string` | `NOT NULL`, `UNIQUE`, `CHECK (length(IdentityNumber) = 12)` | Số Căn cước công dân **12 chữ số duy nhất trên toàn hệ thống** (`BR-13`). Hệ thống kiểm tra trùng lặp trước khi lưu để tái sử dụng lịch sử khách cũ thuê lại. |
| `IdentityCardFrontKey` | `varchar(500)` | `string?` | `NULL` | Object Key ảnh chụp CCCD mặt trước lưu trong **Private Bucket `private-documents`** trên Supabase; **tuyệt đối không mở public URL**, chỉ cấp **Signed URL ngắn hạn (TTL `15` phút)** khi Owner/Manager được phân quyền xem (`FR-07`, `NFR-06`). |
| `IdentityCardBackKey` | `varchar(500)` | `string?` | `NULL` | Object Key ảnh chụp CCCD mặt sau lưu trong **Private Bucket `private-documents`**, bắt buộc truy cập qua **Signed URL** có chữ ký (`FR-07`, `NFR-06`). |
| `PermanentAddress` | `varchar(255)` | `string?` | `NULL` | Địa chỉ thường trú ghi trên CCCD phục vụ khai báo tạm trú và in hợp đồng. |
| `IsDeleted` | `boolean` | `bool` | `NOT NULL`, `DEFAULT false` | Cờ xóa mềm hồ sơ khách thuê (chỉ cho phép khi không đứng tên hợp đồng `ACTIVE`). |
| `DeletedAt` | `timestamptz` | `DateTimeOffset?` | `NULL` | Thời điểm xóa mềm hồ sơ. |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm lập hồ sơ khách thuê. |
| `UpdatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm cập nhật hồ sơ gần nhất. |

---

### 4.2. Bảng `Contracts` — Hợp đồng Thuê phòng
- **Mô tả:** Trung tâm pháp lý và tài chính gắn Phòng trọ với Người đại diện thuê, quy định giá thuê, tiền cọc, số lượng xe máy, tệp PDF hợp đồng đã ký, chuỗi gia hạn nối tiếp và kết quả thanh lý / hoàn phạt cọc trước hạn (`04_contract_detail_terminate.png`). Mọi thao tác cập nhật/xóa đều bị giám sát bởi `AuditLogs` (`NFR-11`).
- **Phân nhóm kế thừa:** Nhóm A (`AuditableEntity` – Hỗ trợ Soft Delete + Audit Log).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính định danh hợp đồng thuê (`FR-08`). |
| `ContractCode` | `varchar(50)` | `string` | `NOT NULL`, `UNIQUE` | Mã hợp đồng nghiệp vụ dễ tra cứu (quy ước: `HD-{RoomNumber}-{YYYYMM}`, vd: `HD-A102-202611`). |
| `RoomId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Rooms.Id (ON DELETE RESTRICT)` | Phòng cho thuê. Khi hợp đồng chuyển sang `ACTIVE`, hệ thống tự động đổi `Rooms.Status = 'OCCUPIED'` trong cùng DB Transaction (`FR-12`). |
| `RepresentativeTenantId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Tenants.Id (ON DELETE RESTRICT)` | **Đúng 1 khách thuê đại diện pháp lý** chịu trách nhiệm nhận hóa đơn và thanh toán cho cả phòng (`BR-12`). |
| `PreviousContractId` | `uuid` | `Guid?` | `NULL`, `FK -> Contracts.Id (ON DELETE SET NULL)` | Tự tham chiếu (`Self-FK`) trỏ về hợp đồng kỳ trước khi thực hiện **Gia hạn hợp đồng**, giúp bảo toàn nguyên vẹn lịch sử thuê qua các kỳ (`FR-10`). |
| `StartDate` | `date` | `DateOnly` | `NOT NULL` | Ngày bắt đầu hiệu lực hợp đồng. |
| `EndDate` | `date` | `DateOnly` | `NOT NULL`, `CHECK (EndDate > StartDate)` | Ngày hết hạn theo thỏa thuận. Background Job quét hàng ngày nhắc trước `30` ngày khi `EndDate - CurrentDate = 30` (`FR-13`). |
| `ActualEndDate` | `date` | `DateOnly?` | `NULL` | Ngày bàn giao trả phòng thực tế khi chấm dứt hợp đồng trước hạn (`FR-11`, `BR-11`). |
| `MonthlyRent` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (MonthlyRent > 0)` | Tiền thuê phòng cố định hàng tháng chốt trong hợp đồng (VNĐ nguyên đồng), làm nguồn cho `Invoices.RoomPriceSnapshot`. |
| `DepositAmount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (DepositAmount >= 0)` | Tiền đặt cọc thu đầu kỳ; UI tự điền mặc định bằng `1` tháng `Rooms.BasePrice` và cho phép chỉnh tay khi lập hợp đồng (`BR-06`). |
| `VehicleCount` | `integer` | `int` | `NOT NULL`, `DEFAULT 0`, `CHECK (VehicleCount >= 0)` | Số lượng xe máy đăng ký gửi bãi của cả phòng, dùng nhân đơn giá `100.000₫/xe/tháng` khi sinh hóa đơn (`BR-05`). |
| `SignedPdfKey` | `varchar(500)` | `string?` | `NULL` | Object Key bản scan hợp đồng PDF đã ký ($\le 10\text{MB}$) lưu trong **Private Bucket `private-documents`**; chỉ truy cập được qua **Signed URL có thời hạn** cho đúng Owner/Manager dãy đó hoặc chính Tenant đại diện (`FR-09`, `FR-14`, `NFR-06`). |
| `Status` | `varchar(20)` | `ContractStatus` | `NOT NULL`, `DEFAULT 'DRAFT'`, `CHECK (Status IN ('DRAFT','ACTIVE','EXPIRED','TERMINATED'))` | Trạng thái vòng đời hợp đồng. |
| `TerminationReason` | `text` | `string?` | `NULL` | Lý do chấm dứt hợp đồng trước hạn nhập từ Modal thanh lý (`FR-11`). |
| `RefundedDepositAmount` | `numeric(12,0)` | `decimal?` | `NULL`, `CHECK (RefundedDepositAmount >= 0)` | Số tiền cọc thực tế hoàn lại cho khách khi chấm dứt trước hạn theo `BR-11`: báo trước $\ge 30$ ngày hoàn `100%` `DepositAmount`; báo trước $< 30$ ngày trừ phạt `50%` (hoàn `0.5 * DepositAmount`). |
| `IsDeleted` | `boolean` | `bool` | `NOT NULL`, `DEFAULT false` | Cờ xóa mềm (ghi kèm bản ghi vào `AuditLogs` theo `NFR-11`). |
| `DeletedAt` | `timestamptz` | `DateTimeOffset?` | `NULL` | Thời điểm xóa mềm hợp đồng. |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm tạo hợp đồng. |
| `UpdatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm chỉnh sửa/gia hạn/thanh lý gần nhất. |

---

### 4.3. Bảng `ContractMembers` — Danh sách Thành viên Ở cùng Hợp đồng
- **Mô tả:** Lưu danh sách người ở ghép cùng người đại diện trong một hợp đồng nhằm kiểm soát chặt giới hạn sức chứa (`1 / 2 / 4` theo `BR-10`) và tính đúng tiền Nước (`100.000₫/người` – `BR-02`) cùng tiền Internet (`50.000₫/người` – `BR-03`).
- **Phân nhóm kế thừa:** Nhóm C (`BaseEntity` – Xóa theo hợp đồng cha).
- **Giải thích thiết kế Khóa:** Trên `erd.dbml` (`CP-01`), bảng dùng khóa chính đơn `Id (uuid)` kết hợp `TenantId (nullable)` thay vì khóa kép cứng `(ContractId, TenantId)` để hỗ trợ linh hoạt trường hợp sinh viên ở ghép khai báo thông tin cư trú (Họ tên, CCCD, SĐT) nhưng chưa cần tạo hồ sơ/tài khoản độc lập; đồng thời áp dụng Partial Unique Index `UNIQUE (ContractId, TenantId) WHERE TenantId IS NOT NULL` và `UNIQUE (ContractId, IdentityNumber) WHERE IdentityNumber IS NOT NULL` để chống thêm trùng người vào cùng một hợp đồng.

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính bản ghi thành viên ở cùng. |
| `ContractId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Contracts.Id (ON DELETE CASCADE)` | Hợp đồng thuê mà thành viên này lưu trú. Tổng `1 (Representative) + COUNT(ContractMembers)` bắt buộc $\le$ `Rooms.MaxOccupants` (`BR-10`). |
| `TenantId` | `uuid` | `Guid?` | `NULL`, `FK -> Tenants.Id (ON DELETE SET NULL)` | Liên kết tới hồ sơ `Tenants` nếu thành viên ở cùng đã có hồ sơ định danh trên hệ thống. |
| `FullName` | `varchar(150)` | `string` | `NOT NULL` | Họ và tên thành viên ở cùng (hiển thị trên chi tiết hợp đồng của cả Manager và Tenant – `FR-08`, `FR-14`). |
| `IdentityNumber` | `varchar(20)` | `string?` | `NULL` | Số CCCD 12 số của thành viên ở cùng phục vụ quản lý nhân khẩu. |
| `PhoneNumber` | `varchar(20)` | `string?` | `NULL` | Số điện thoại liên lạc khẩn cấp của thành viên ở cùng. |
| `Relationship` | `varchar(50)` | `string?` | `NULL` | Quan hệ với người đại diện (vd: `Bạn học`, `Anh chị em ruột`, `Đồng nghiệp`). |
| `JoinedAt` | `date` | `DateOnly` | `NOT NULL`, `DEFAULT CURRENT_DATE` | Ngày bắt đầu vào ở ghép; dùng xác định tổng nhân khẩu thực tế của kỳ chốt hóa đơn ngày `28` (`BR-02`, `BR-03`). |

---

## 5. Cụm 3: Chỉ số Điện Offline-First (1 bảng)

### 5.1. Bảng `ElectricityReadings` — Bản ghi Chỉ số Điện Hàng tháng (Offline-First)
- **Mô tả:** Lưu trữ chỉ số công tơ điện định kỳ từng phòng theo tháng, hỗ trợ cơ chế **Offline-First** trên điện thoại của Manager (`05_electricity_offline.png`): khi đi dọc hành lang mất sóng Wi-Fi/4G, dữ liệu được lưu tạm vào `IndexedDB` (`Dexie.js`) kèm `ClientSyncId` rồi tự động đồng bộ chống trùng lặp (`Idempotent Sync`) ngay khi có mạng trở lại (`FR-15` – `FR-18`, `FR-20`, `NFR-09`).
- **Phân nhóm kế thừa:** Nhóm C (`BaseEntity` – Bản ghi đối soát chỉ số).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính bản ghi chỉ số điện trên Server. |
| `RoomId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Rooms.Id (ON DELETE RESTRICT)`, `UK(RoomId, BillingMonth)` | Phòng được ghi chỉ số điện; lọc phân quyền theo dãy qua `Rooms.BuildingId` (`BR-14`). |
| `BillingMonth` | `varchar(7)` | `string` | `NOT NULL`, `UK(RoomId, BillingMonth)`, `CHECK (BillingMonth ~ '^[0-9]{4}-(0[1-9]\|1[0-2])$')` | Kỳ chốt điện định dạng `YYYY-MM` (vd: `2026-11`). Ràng buộc `UNIQUE(RoomId, BillingMonth)` đảm bảo mỗi phòng chỉ có đúng `1` bản ghi chốt điện mỗi tháng. |
| `OldIndex` | `integer` | `int` | `NOT NULL`, `CHECK (OldIndex >= 0)` | Chỉ số công tơ kỳ trước (tự động lấy từ `NewIndex` của tháng liền kề trước đó, hoặc nhập lần đầu khi phòng mới vận hành). |
| `NewIndex` | `integer` | `int` | `NOT NULL`, `CHECK (NewIndex >= OldIndex)` | Chỉ số công tơ kỳ hiện tại do Manager/Owner nhập (`BR-01`: bắt buộc `NewIndex >= OldIndex`). |
| `UsageKwh` | `integer` | `int` | `NOT NULL`, `CHECK (UsageKwh = NewIndex - OldIndex)` | Số điện năng tiêu thụ trong kỳ tính bằng $\text{kWh}$ (`UsageKwh = NewIndex - OldIndex` – `FR-16`), phục vụ biểu đồ lịch sử 12 tháng cho Tenant (`FR-20`). |
| `MeterPhotoKey` | `varchar(500)` | `string?` | `NULL` | Object Key ảnh chụp mặt đồng hồ công tơ thực tế tùy chọn (`FR-15`) lưu trên Supabase Storage phục vụ đối chiếu minh bạch khi khách thắc mắc. |
| `IsAbnormal` | `boolean` | `bool` | `NOT NULL`, `DEFAULT false` | Cờ cảnh báo tiêu thụ tăng đột biến khi `UsageKwh > 2.0 * AvgUsageLast3Months` (vượt `> 200%` trung bình 3 tháng gần nhất – `FR-17`), hiển thị huy hiệu cảnh báo đỏ/cam trên màn hình `05_electricity_offline.png`. |
| `ClientSyncId` | `uuid` | `Guid` | `NOT NULL`, `UNIQUE` | UUID sinh sẵn từ trình duyệt di động (`Dexie.js` `crypto.randomUUID()`) tại thời điểm bấm lưu Offline. Nếu mạng chập chờn khiến request gửi lặp 2 lần, ràng buộc `UNIQUE(ClientSyncId)` giúp Backend xử lý **Idempotent Upsert** không sinh bản ghi trùng (`FR-18`, `NFR-09`). |
| `RecordedByUserId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Users.Id (ON DELETE RESTRICT)` | Tài khoản Manager hoặc Owner trực tiếp ghi nhận chỉ số. |
| `RecordedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL` | Thời điểm thực tế bấm ghi tại hiện trường trên thiết bị di động (giữ nguyên mốc giờ thực lúc đứng trước cửa phòng ngay cả khi vài tiếng sau mới sync lên Server – `NFR-13`). |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm bản ghi được đồng bộ và lưu thành công vào PostgreSQL trên Server. |

---

## 6. Cụm 4: Hóa đơn & Đối soát Thanh toán SePay (3 bảng)

### 6.1. Bảng `Invoices` — Hóa đơn Tiền trọ & Dịch vụ Hàng tháng
- **Mô tả:** Chứng từ tài chính cốt lõi được Cronjob tự động phát hành lúc `00:00` ngày `28` hàng tháng cho toàn bộ phòng đang thuê trong $< 30$ giây (`FR-21`, `BR-07`, `NFR-02`). Áp dụng mẫu thiết kế **Price & Quantity Snapshot** cho cả 7 khoản mục (`FR-22`, `BR-01` – `BR-05`) để đảm bảo lịch sử hóa đơn các tháng cũ bất biến tuyệt đối dù sau này chủ trọ có điều chỉnh bảng giá hoặc số người/xe trong hợp đồng thay đổi. Mọi sửa đổi hoặc hủy đều ghi vào `AuditLogs` (`NFR-11`).
- **Phân nhóm kế thừa:** Nhóm A (`AuditableEntity` – Hỗ trợ Soft Delete + Audit Log).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính định danh hóa đơn. |
| `InvoiceCode` | `varchar(50)` | `string` | `NOT NULL`, `UNIQUE` | Mã hóa đơn duy nhất toàn hệ thống (chỉ gồm chữ cái in hoa và số không dấu cách, quy ước `HD{YYYYMM}{RoomNumber}`, vd: `HD202611A102`). **Đóng vai trò mã nội dung chuyển khoản bắt buộc** trên mã QR VietQR động để SePay Webhook tự động bóc tách và khớp lệnh (`FR-25`, `FR-26`, `CR-01`). |
| `ContractId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Contracts.Id (ON DELETE RESTRICT)` | Hợp đồng đang hiệu lực làm căn cứ phát hành hóa đơn. |
| `RoomId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Rooms.Id (ON DELETE RESTRICT)` | Phòng trọ phát sinh hóa đơn (hỗ trợ truy vấn nhanh theo phòng & lọc Global Query Filter theo `Rooms.BuildingId` – `BR-14`). |
| `BillingMonth` | `varchar(7)` | `string` | `NOT NULL`, `CHECK (BillingMonth ~ '^[0-9]{4}-(0[1-9]\|1[0-2])$')` | Kỳ thanh toán định dạng `YYYY-MM` (vd: `2026-11`). |
| `RoomPriceSnapshot` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (RoomPriceSnapshot >= 0)` | **[Khoản 1]** Snapshot tiền thuê phòng cố định tại thời điểm chốt từ `Contracts.MonthlyRent`. |
| `ElectricityUsageKwh` | `integer` | `int` | `NOT NULL`, `CHECK (ElectricityUsageKwh >= 0)` | **[Khoản 2]** Số $\text{kWh}$ điện tiêu thụ lấy từ `ElectricityReadings.UsageKwh` cùng kỳ. |
| `ElectricityPriceSnapshot` | `numeric(12,0)` | `decimal` | `NOT NULL`, `DEFAULT 3500` | **[Khoản 2]** Snapshot đơn giá điện cố định `3.500₫/kWh` (`BR-01`). |
| `ElectricityAmount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (ElectricityAmount >= 0)` | **[Khoản 2]** Thành tiền điện = `ElectricityUsageKwh * ElectricityPriceSnapshot`. |
| `WaterOccupantsCount` | `integer` | `int` | `NOT NULL`, `CHECK (WaterOccupantsCount >= 1)` | **[Khoản 3]** Tổng số nhân khẩu lưu trú thực tế tại kỳ chốt (`1 + ContractMembers` – `FR-19`). |
| `WaterPriceSnapshot` | `numeric(12,0)` | `decimal` | `NOT NULL`, `DEFAULT 100000` | **[Khoản 3]** Snapshot đơn giá nước khoán `100.000₫/người/tháng` (`BR-02`). |
| `WaterAmount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (WaterAmount >= 0)` | **[Khoản 3]** Thành tiền nước = `WaterOccupantsCount * WaterPriceSnapshot`. |
| `InternetOccupantsCount` | `integer` | `int` | `NOT NULL`, `CHECK (InternetOccupantsCount >= 1)` | **[Khoản 4]** Số người tính phí dịch vụ Internet của phòng trong kỳ. |
| `InternetPriceSnapshot` | `numeric(12,0)` | `decimal` | `NOT NULL`, `DEFAULT 50000` | **[Khoản 4]** Snapshot đơn giá Internet cố định `50.000₫/người/tháng` (`BR-03`). |
| `InternetAmount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (InternetAmount >= 0)` | **[Khoản 4]** Thành tiền Internet = `InternetOccupantsCount * InternetPriceSnapshot`. |
| `WastePriceSnapshot` | `numeric(12,0)` | `decimal` | `NOT NULL`, `DEFAULT 20000` | **[Khoản 5]** Snapshot đơn giá thu gom rác cố định `20.000₫/phòng/tháng` (`BR-04`). |
| `WasteAmount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (WasteAmount >= 0)` | **[Khoản 5]** Thành tiền rác = `WastePriceSnapshot` (`20.000₫`). |
| `VehicleCountSnapshot` | `integer` | `int` | `NOT NULL`, `DEFAULT 0`, `CHECK (VehicleCountSnapshot >= 0)` | **[Khoản 6]** Snapshot số xe máy đăng ký giữ bãi từ `Contracts.VehicleCount` (`BR-05`). |
| `ParkingPriceSnapshot` | `numeric(12,0)` | `decimal` | `NOT NULL`, `DEFAULT 100000` | **[Khoản 6]** Snapshot đơn giá giữ xe máy `100.000₫/xe/tháng` (`BR-05`). |
| `ParkingAmount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (ParkingAmount >= 0)` | **[Khoản 6]** Thành tiền giữ xe = `VehicleCountSnapshot * ParkingPriceSnapshot`. |
| `ExtraFeesAmount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `DEFAULT 0` | **[Khoản 7]** Tổng đại số các khoản phụ thu (dương) hoặc giảm trừ/khuyến mãi (âm) từ bảng `InvoiceExtraFees` (`FR-23`). |
| `TotalAmount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (TotalAmount >= 0)` | **Tổng số tiền phải thanh toán (VNĐ)** = Tổng cộng 7 khoản mục trên (`FR-22`, hiển thị chuẩn `2.500.000₫` theo `NFR-12` và in ra PDF theo `FR-29`). |
| `Status` | `varchar(20)` | `InvoiceStatus` | `NOT NULL`, `DEFAULT 'DRAFT'`, `CHECK (Status IN ('DRAFT','SENT','PAID','OVERDUE','CANCELLED'))` | Trạng thái vòng đời hóa đơn (`FR-27`). Hóa đơn `DRAFT` chỉ hiển thị cho Owner/Manager để rà soát phụ thu trước khi bấm gửi cho Tenant (`FR-23`, `FR-24`). |
| `DueDate` | `date` | `DateOnly` | `NOT NULL` | Hạn chót thanh toán mặc định là ngày `05` của tháng kế tiếp (`BR-08`). Sau `23:59` ngày này nếu chưa `PAID`, Background Job tự chuyển `Status = 'OVERDUE'` (`FR-28`, không cộng lãi phạt tự động trong `v1.0` theo `BR-09`). |
| `PaymentMethod` | `varchar(20)` | `PaymentMethod?` | `NULL`, `CHECK (PaymentMethod IN ('SEPAY_VIETQR','CASH'))` | Phương thức tất toán thực tế khi hóa đơn chuyển sang `PAID` (`FR-25`, `CR-01`). |
| `PaidAt` | `timestamptz` | `DateTimeOffset?` | `NULL` | Thời điểm hoàn tất thanh toán (ghi tự động từ SePay Webhook hoặc lúc Manager bấm xác nhận thu tiền mặt). |
| `IsDeleted` | `boolean` | `bool` | `NOT NULL`, `DEFAULT false` | Cờ xóa mềm (kèm ghi nhận `AuditLogs` theo `NFR-11`). |
| `DeletedAt` | `timestamptz` | `DateTimeOffset?` | `NULL` | Thời điểm xóa mềm hóa đơn. |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm sinh hóa đơn. |
| `UpdatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm cập nhật phụ thu / trạng thái gần nhất. |

---

### 6.2. Bảng `InvoiceExtraFees` — Chi tiết Các khoản Phụ thu / Giảm trừ Hóa đơn
- **Mô tả:** Lưu từng dòng phụ phí phát sinh lẻ hoặc khoản khấu trừ (như thay bóng đèn, làm lại thẻ từ, hỗ trợ giảm giá phòng) được Owner/Manager thêm hoặc sửa trên màn hình `06_invoice_detail_debt.png` khi hóa đơn đang ở trạng thái `DRAFT` (`FR-23`).
- **Phân nhóm kế thừa:** Nhóm C (`BaseEntity` – Xóa theo hóa đơn cha).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính dòng phụ thu/giảm trừ. |
| `InvoiceId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Invoices.Id (ON DELETE CASCADE)` | Hóa đơn sở hữu khoản mục này. Domain Rule chặn thêm/sửa/xóa khi `Invoices.Status != 'DRAFT'` (`FR-23`). |
| `FeeName` | `varchar(150)` | `string` | `NOT NULL` | Tên khoản mục hiển thị trên bảng kê hóa đơn & bản in PDF (vd: `Làm thêm thẻ cổng từ`, `Khấu trừ sửa vòi nước`). |
| `Amount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (Amount <> 0)` | Số tiền VNĐ nguyên đồng: giá trị `> 0` là phụ thu cộng thêm, giá trị `< 0` là giảm trừ; mỗi khi thay đổi sẽ tính lại `Invoices.ExtraFeesAmount` và `Invoices.TotalAmount`. |
| `Description` | `text` | `string?` | `NULL` | Ghi chú diễn giải chi tiết cho khách thuê nắm rõ lý do phát sinh. |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm thêm khoản mục phụ thu. |

---

### 6.3. Bảng `PaymentTransactions` — Lịch sử Giao dịch Thanh toán & Đối soát SePay Webhook
- **Mô tả:** Lưu vết bất biến toàn bộ giao dịch thu tiền thành công qua **SePay VietQR Webhook** (`08_tenant_sepay_vietqr.png`) hoặc thu tiền mặt trực tiếp, đảm bảo **Idempotency tuyệt đối** không cộng tiền hai lần khi cổng Webhook gửi lại thông báo (`FR-25`, `FR-26`, `CR-01`).
- **Phân nhóm kế thừa:** Nhóm C (`BaseEntity` – Nhật ký giao dịch tài chính bất biến).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính bản ghi giao dịch thanh toán. |
| `InvoiceId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Invoices.Id (ON DELETE CASCADE)` | Hóa đơn được đối soát từ mã `InvoiceCode` xuất hiện trong nội dung chuyển khoản ngân hàng. |
| `ExternalTransactionId` | `varchar(100)` | `string` | `NOT NULL`, `UNIQUE` | Mã tham chiếu duy nhất của giao dịch: với SePay là `id` / `referenceCode` từ SePay Webhook (`CR-01`); với thu tiền mặt là mã biên nhận sinh tự động `CASH-{InvoiceCode}-{Timestamp}`. Ràng buộc `UNIQUE` chặn triệt để lỗi ghi trùng khi SePay retry webhook (`FR-26`). |
| `Amount` | `numeric(12,0)` | `decimal` | `NOT NULL`, `CHECK (Amount > 0)` | Số tiền thực nhận (VNĐ). Đối với SePay Webhook (`transferType = "in"`), hệ thống kiểm tra `Amount >= Invoices.TotalAmount` trước khi tự động chuyển `Invoices.Status = 'PAID'`. |
| `PaymentMethod` | `varchar(20)` | `PaymentMethod` | `NOT NULL`, `CHECK (PaymentMethod IN ('SEPAY_VIETQR','CASH'))` | Kênh thanh toán ghi nhận giao dịch (`FR-25`, `CR-01`). |
| `TransactionDate` | `timestamptz` | `DateTimeOffset` | `NOT NULL` | Thời gian phát sinh biến động số dư tại ngân hàng (theo trường `transactionDate` của SePay hoặc thời điểm thu tiền mặt, múi giờ `Asia/Ho_Chi_Minh`). |
| `GatewayResponsePayload` | `jsonb` | `string?` | `NULL` | Nguyên bản JSON Payload do SePay Webhook gửi sang (đã xác thực Header `Authorization: Apikey <SEPAY_WEBHOOK_KEY>`) để phục vụ tra soát tài chính khi cần (`FR-26`, `CR-01`). |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm hệ thống lưu giao dịch đối soát vào DB. |

---

## 7. Cụm 5: Sự cố, Thông báo & Nhật ký Kiểm toán (4 bảng)

### 7.1. Bảng `Tickets` — Phiếu Báo cáo Sự cố & Bảo trì
- **Mô tả:** Quản lý toàn bộ vòng đời yêu cầu sửa chữa cơ sở vật chất do Khách thuê gửi từ điện thoại kèm tối đa 3 ảnh minh chứng (`FR-30` – `FR-35`, màn hình `09_tenant_ticket_rating.png`).
- **Phân nhóm kế thừa:** Nhóm B (`BaseEntity` + `CreatedAt`, `UpdatedAt`).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính định danh phiếu sự cố. |
| `TicketCode` | `varchar(50)` | `string` | `NOT NULL`, `UNIQUE` | Mã sự cố hiển thị thân thiện trên giao diện (quy ước `TK-{YYYYMM}-{Seq}`, vd: `TK-202611-008`). |
| `RoomId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Rooms.Id (ON DELETE RESTRICT)` | Phòng phát sinh sự cố; dùng lọc danh sách sự cố theo dãy phụ trách của Manager (`FR-32`, `BR-14`). |
| `TenantId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Tenants.Id (ON DELETE RESTRICT)` | Khách thuê gửi báo cáo sự cố (nhận thông báo tự động mỗi khi trạng thái hoặc bình luận cập nhật – `FR-35`). |
| `Title` | `varchar(200)` | `string` | `NOT NULL` | Tiêu đề tóm tắt sự cố nhập tại ô riêng trên form (vd: `Rò nước bồn rửa mặt`, `Đèn ban công không sáng` – `FR-30`). |
| `Description` | `text` | `string` | `NOT NULL` | Mô tả chi tiết tình trạng hư hỏng và khung giờ khách có mặt ở phòng để thợ ghé sửa. |
| `Severity` | `varchar(20)` | `TicketSeverity` | `NOT NULL`, `DEFAULT 'MEDIUM'`, `CHECK (Severity IN ('LOW','MEDIUM','HIGH','URGENT'))` | Mức độ khẩn cấp của sự cố (`FR-30`, `FR-32`). |
| `Status` | `varchar(20)` | `TicketStatus` | `NOT NULL`, `DEFAULT 'NEW'`, `CHECK (Status IN ('NEW','IN_PROGRESS','RESOLVED','CLOSED'))` | 4 trạng thái xử lý chuẩn (`FR-31`). |
| `ImageKey1` | `varchar(500)` | `string?` | `NULL` | Object Key ảnh minh chứng thứ 1 tải lên Supabase Storage (`JPG/PNG`, giới hạn tối đa `3` ảnh trên mỗi ticket – `FR-30`). |
| `ImageKey2` | `varchar(500)` | `string?` | `NULL` | Object Key ảnh minh chứng thứ 2 (`FR-30`). |
| `ImageKey3` | `varchar(500)` | `string?` | `NULL` | Object Key ảnh minh chứng thứ 3 (`FR-30`). |
| `Rating` | `smallint` | `short?` | `NULL`, `CHECK (Rating BETWEEN 1 AND 5)` | Điểm đánh giá mức độ hài lòng từ `1` đến `5` sao do Tenant chấm; **chỉ mở khóa cho phép ghi khi `Status = 'CLOSED'`** (`FR-34`). |
| `RatingComment` | `text` | `string?` | `NULL` | Nhận xét phản hồi kèm đánh giá sao của khách thuê (`09_tenant_ticket_rating.png`). |
| `ResolvedAt` | `timestamptz` | `DateTimeOffset?` | `NULL` | Thời điểm kỹ thuật/Manager chuyển trạng thái sang `RESOLVED` hoặc `CLOSED` (phục vụ đo thời gian phản hồi). |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm khách thuê gửi báo cáo sự cố. |
| `UpdatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm cập nhật trạng thái/đánh giá gần nhất. |

---

### 7.2. Bảng `TicketComments` — Chuỗi Phản hồi & Trao đổi trong Ticket
- **Mô tả:** Lưu luồng trao đổi hai chiều giữa Owner/Manager và Tenant bên trong màn hình chi tiết sự cố (`FR-33`, `FR-35`).
- **Phân nhóm kế thừa:** Nhóm C (`BaseEntity` – Xóa theo ticket cha).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính bình luận phản hồi. |
| `TicketId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Tickets.Id (ON DELETE CASCADE)` | Ticket sự cố chứa bình luận này. |
| `UserId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Users.Id (ON DELETE CASCADE)` | Người gửi bình luận (`OWNER`, `MANAGER` của dãy đó hoặc `TENANT` tạo ticket). Khi Manager/Owner bình luận, hệ thống bắn thông báo cho Tenant (`FR-35`). |
| `Content` | `text` | `string` | `NOT NULL` | Nội dung tin nhắn phản hồi tiến độ sửa chữa. |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm đăng bình luận (`Asia/Ho_Chi_Minh`). |

---

### 7.3. Bảng `Notifications` — Hộp Thông báo In-App
- **Mô tả:** Cung cấp hộp chuông thông báo thời gian thực kèm huy hiệu đếm số tin chưa đọc trên Header của cả 3 vai trò `Owner`, `Manager`, `Tenant` (`FR-36`, `FR-38`, hiển thị trên `02_owner_dashboard.png` và `07_tenant_home.png`).
- **Phân nhóm kế thừa:** Nhóm C (`BaseEntity`).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính bản ghi thông báo. |
| `UserId` | `uuid` | `Guid` | `NOT NULL`, `FK -> Users.Id (ON DELETE CASCADE)` | Người dùng nhận thông báo (khi Owner gửi thông báo chung cho 1 dãy theo `FR-38`, Backend thực hiện Bulk Insert cho danh sách `UserId` của các Tenant đang thuê tại dãy đó). |
| `Title` | `varchar(200)` | `string` | `NOT NULL` | Tiêu đề ngắn gọn hiển thị trong danh sách thả xuống của chuông thông báo (vd: `Hóa đơn tháng 11/2026 đã phát hành`). |
| `Content` | `text` | `string` | `NOT NULL` | Nội dung thông báo chi tiết (chứa sẵn mã `InvoiceCode` / `TicketCode` / `ContractCode` để Frontend điều hướng nhanh về đúng màn hình đích). |
| `Type` | `varchar(50)` | `NotificationType` | `NOT NULL`, `CHECK (Type IN ('INVOICE','TICKET','CONTRACT','SYSTEM'))` | Nhóm phân loại thông báo để gắn icon và đường dẫn điều hướng tương ứng trên UI (`FR-36`). |
| `IsRead` | `boolean` | `bool` | `NOT NULL`, `DEFAULT false` | Trạng thái đã đọc (`false` = tính vào con số badge đỏ trên biểu tượng chuông). |
| `CreatedAt` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm phát thông báo (`NFR-13`). |

---

### 7.4. Bảng `AuditLogs` — Nhật ký Kiểm toán Dữ liệu Tài chính & Pháp lý
- **Mô tả:** Bảng nhật ký bất biến (`Append-Only`) được ghi tự động ở tầng hạ tầng qua **EF Core `SaveChangesInterceptor`** (triển khai tại Ngày 24) đối với mọi thao tác thêm/sửa/xóa trên thực thể `Contract` và `Invoice`, đảm bảo tính minh bạch chống gian lận số liệu (`NFR-11`).
- **Phân nhóm kế thừa:** Nhóm C (`BaseEntity` – Nhật ký kiểm toán bất biến).

| Tên cột | Kiểu PostgreSQL | Kiểu C# (.NET 10) | Ràng buộc | Mô tả & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | `Guid` | `PK`, `NOT NULL`, `DEFAULT gen_random_uuid()` | Khóa chính bản ghi kiểm toán. |
| `EntityName` | `varchar(100)` | `string` | `NOT NULL` | Tên thực thể nghiệp vụ bị tác động (trọng tâm bắt buộc: `'Contract'`, `'Invoice'` theo `NFR-11`). |
| `EntityId` | `uuid` | `Guid` | `NOT NULL` | Khóa chính `Id` của bản ghi Hợp đồng hoặc Hóa đơn bị thao tác. |
| `Action` | `varchar(20)` | `AuditAction` | `NOT NULL`, `CHECK (Action IN ('INSERT','UPDATE','DELETE'))` | Hành động thay đổi dữ liệu (với xóa mềm `IsDeleted: false -> true`, Interceptor phân loại rõ là `'DELETE'` để dễ tra cứu kiểm toán). |
| `OldValues` | `jsonb` | `string?` | `NULL` | Snapshot JSON chứa giá trị các cột trước khi sửa/xóa (`NULL` khi `Action = 'INSERT'`). |
| `NewValues` | `jsonb` | `string?` | `NULL` | Snapshot JSON chứa giá trị các cột mới sau khi tạo/sửa. |
| `PerformedByUserId` | `uuid` | `Guid?` | `NULL`, `FK -> Users.Id (ON DELETE SET NULL)` | Tài khoản thực hiện thao tác trích xuất từ `ICurrentUserService` (`NULL` nếu thao tác do Background Cronjob hoặc SePay Webhook tự động kích hoạt). |
| `Timestamp` | `timestamptz` | `DateTimeOffset` | `NOT NULL`, `DEFAULT now()` | Thời điểm chính xác ghi nhận sự kiện kiểm toán (`Asia/Ho_Chi_Minh` – `NFR-13`). |

---

## 8. Ma trận Trường tính toán động & Suy dẫn trên Giao diện (`CP-03`)

Để đảm bảo không dư thừa cột vật lý gây lệch dữ liệu (`Data Anomaly`) nhưng vẫn đáp ứng **100% thông tin hiển thị trên 11 màn hình Mockup Hi-Fi (`docs/design/mockups_hifi/01..11.png`)**, các chỉ số động dưới đây được tính toán trực tiếp ở tầng Application DTO / SQL Query hoặc Client State:

| Màn hình Mockup Hi-Fi (`CP-03`) | Thông Tin Hiển Thị Trên Giao Diện | Nguồn Cột Vật Lý Trong DB | Công Thức Tính Toán / Cơ Chế Suy Dẫn Chuẩn |
| :--- | :--- | :--- | :--- |
| **`02_owner_dashboard.png`** | **Tỷ lệ lấp đầy (%)** & số phòng đang thuê (`FR-39`, `FR-42`) | `Rooms.Status`, `Rooms.IsDeleted` | $\text{OccupancyRate} = \frac{\text{COUNT}(\text{Status} = \text{'OCCUPIED'})}{\text{COUNT}(\text{Rooms active})} \times 100\%$ |
| **`02_owner_dashboard.png`** | **Doanh thu tháng & Biểu đồ cột 12 tháng** (`FR-39`, `FR-40`) | `Invoices.TotalAmount`, `Invoices.Status`, `Invoices.BillingMonth` | `SUM(TotalAmount) WHERE Status = 'PAID' GROUP BY BillingMonth` (12 kỳ gần nhất). |
| **`04_contract_detail_terminate.png`** | **Bộ đếm sức chứa phòng** (vd: `2/2 người`, `3/4 người` – `BR-10`) | `Contracts.RepresentativeTenantId`, `ContractMembers.Id`, `Rooms.MaxOccupants` | `CurrentOccupants = 1 + COUNT(ContractMembers)` đối chiếu trực tiếp với `Rooms.MaxOccupants`. |
| **`04_contract_detail_terminate.png`** | **Số tiền phạt / hoàn cọc dự kiến** khi chọn ngày trả phòng (`BR-11`) | `Contracts.DepositAmount`, `ActualEndDate`, `CurrentDate` | Nếu `(ActualEndDate - NoticeDate).Days >= 30` $\Rightarrow$ hoàn `100%` `DepositAmount`; nếu `< 30` $\Rightarrow$ hoàn `50%` `DepositAmount`. |
| **`05_electricity_offline.png`** | **Banner `Đang Offline — Đã lưu tạm` / `Đã đồng bộ`** & **% vượt TB 3 tháng** | `IndexedDB (Dexie.js)` + `ElectricityReadings.ClientSyncId`, `UsageKwh`, `IsAbnormal` | • Trạng thái chờ sync quản lý tại hàng đợi cục bộ `Dexie.js` (`syncStatus: 'PENDING' \| 'SYNCED'`).<br>• `% So với TB 3T` = `ROUND(UsageKwh / AvgLast3Months * 100)`; bật `IsAbnormal = true` khi `> 200%` (`FR-17`). |
| **`06_invoice_detail_debt.png`** | **Số ngày trễ hạn công nợ** (vd: `Trễ 12 ngày` – `FR-41`) | `Invoices.DueDate`, `Invoices.Status` | Khi `Status = 'OVERDUE'`: `OverdueDays = (CurrentDate_ICT - DueDate).Days` (sắp xếp giảm dần trên báo cáo công nợ). |
| **`07_tenant_home.png`** | **Badge số thông báo chưa đọc** trên icon chuông (`FR-36`) | `Notifications.UserId`, `Notifications.IsRead` | `SELECT COUNT(*) FROM Notifications WHERE UserId = @uid AND IsRead = false` (chạy trên Composite Index `idx_notifications_user_read`). |
| **`08_tenant_sepay_vietqr.png`** | **Ảnh mã QR động SePay VietQR** (`FR-25`, `CR-01`) | `Invoices.TotalAmount`, `Invoices.InvoiceCode` + Cấu hình tài khoản ngân hàng chủ trọ | Sinh URL động chuẩn VietQR SePay: `https://qr.sepay.vn/img?acc={BANK_ACC}&bank={BANK_CODE}&amount={TotalAmount}&des={InvoiceCode}` (không cần lưu ảnh QR tĩnh vào DB). |

---

## 9. Tổng hợp Chiến lược Index, Khóa ngoại (`ON DELETE`) & Lưu trữ Tệp

### 9.1. Bảng Chiến lược Index Tối ưu Hiệu năng (`NFR-01`, `NFR-02`)

| Tên Index Chuẩn | Bảng & Cột Đánh Chỉ Mục | Loại Index | Mục Đích Tối Ưu Truy Vấn & Đáp Ứng NFR |
| :--- | :--- | :---: | :--- |
| `UX_Users_Email` | `Users (Email)` | `UNIQUE B-Tree` | Tra cứu đăng nhập `POST /api/auth/login` tức thời $O(\log N)$ (`FR-45`). |
| `IX_Buildings_ManagerId` | `Buildings (ManagerId)` | `B-Tree` | Nạp danh sách `building_ids` cho JWT Claim & Global Query Filter của Manager (`BR-14`). |
| `UX_Rooms_BuildingId_RoomNumber` | `Rooms (BuildingId, RoomNumber)` | `UNIQUE B-Tree` | Chống trùng mã phòng trong cùng một dãy trọ (`FR-02`). |
| **`idx_rooms_building_status`**<br>*(EF: `IX_Rooms_BuildingId_Status`)* | `Rooms (BuildingId, Status)` | **Composite B-Tree** | **Trọng yếu `NFR-01`:** Tải Sơ đồ phòng Grid 4 màu & tính tỷ lệ lấp đầy Dashboard 64 phòng trong **$< 3$ giây**. |
| `IX_ViewingRequests_Room_Status_Time` | `ViewingRequests (RoomId, Status, PreferredTime)` | `B-Tree` | Quản lý lịch hẹn xem phòng theo khung giờ và lọc đơn `PENDING` (`UC-02`). |
| `UX_Tenants_IdentityNumber` | `Tenants (IdentityNumber)` | `UNIQUE B-Tree` | Cưỡng chế quy tắc mỗi số CCCD 12 số chỉ có duy nhất 1 hồ sơ khách thuê (`BR-13`). |
| `UX_Contracts_ContractCode` | `Contracts (ContractCode)` | `UNIQUE B-Tree` | Tra cứu nhanh hợp đồng theo mã nghiệp vụ. |
| `IX_Contracts_StartDate_EndDate_Status` | `Contracts (Status, EndDate)` | `Composite B-Tree` | Tối ưu Background Job hàng ngày quét hợp đồng `ACTIVE` sắp hết hạn trước `30` ngày (`FR-13`). |
| **`idx_readings_room_month`**<br>*(EF: `UX_ElectricityReadings_RoomId_BillingMonth`)* | `ElectricityReadings (RoomId, BillingMonth)` | **`UNIQUE` Composite** | Chống ghi đè 2 chỉ số điện trong cùng 1 kỳ và truy xuất lịch sử điện 12 tháng tức thì (`FR-20`). |
| `UX_ElectricityReadings_ClientSyncId` | `ElectricityReadings (ClientSyncId)` | `UNIQUE B-Tree` | **Trọng yếu `NFR-09`:** Đảm bảo tính Idempotent khi đồng bộ hàng loạt chỉ số điện Offline từ `Dexie.js`. |
| `UX_Invoices_InvoiceCode` | `Invoices (InvoiceCode)` | `UNIQUE B-Tree` | Khớp lệnh đối soát tức thì khi nhận SePay Webhook chứa `InvoiceCode` trong nội dung chuyển khoản (`FR-26`, `CR-01`). |
| **`idx_invoices_month_status`**<br>*(EF: `IX_Invoices_BillingMonth_Status`)* | `Invoices (BillingMonth, Status)` | **Composite B-Tree** | **Trọng yếu `NFR-02`:** Kiểm tra & sinh hàng loạt 64 hóa đơn ngày 28 trong **$< 30$ giây**, đồng thời phục vụ biểu đồ doanh thu 12 tháng (`FR-40`) và báo cáo công nợ `OVERDUE` (`FR-41`). |
| `UX_PaymentTransactions_ExternalTransactionId` | `PaymentTransactions (ExternalTransactionId)` | `UNIQUE B-Tree` | **Trọng yếu `CR-01`:** Chống cộng tiền lặp khi SePay gửi lại Webhook do nghẽn mạng (`FR-26`). |
| `IX_Tickets_RoomId_Status_Severity` | `Tickets (RoomId, Status, Severity)` | `Composite B-Tree` | Lọc danh sách sự cố đang mở trên Dashboard (`FR-39`) và trang vận hành theo dãy/mức độ (`FR-32`). |
| **`idx_notifications_user_read`**<br>*(EF: `IX_Notifications_UserId_IsRead`)* | `Notifications (UserId, IsRead)` | **Composite B-Tree** | **Trọng yếu `FR-36`:** Đếm nhanh badge thông báo chưa đọc trên Header mọi màn hình mà không cần quét toàn bảng. |
| `IX_AuditLogs_EntityName_EntityId_Timestamp` | `AuditLogs (EntityName, EntityId, Timestamp DESC)` | `Composite B-Tree` | Truy vết lịch sử chỉnh sửa của từng Hợp đồng hoặc Hóa đơn theo dòng thời gian (`NFR-11`). |

### 9.2. Chính sách Toàn vẹn Tham chiếu (`ON DELETE`) & Phân vùng Lưu trữ Supabase Storage (`NFR-06`)

1. **Quy tắc `ON DELETE` trên Foreign Keys (khớp 100% `erd.dbml`):**
   - **`RESTRICT` (Bảo vệ chứng từ & tài sản gốc):** Áp dụng cho `Buildings.ManagerId`, `Contracts.RoomId`, `Contracts.RepresentativeTenantId`, `ElectricityReadings.RoomId`, `ElectricityReadings.RecordedByUserId`, `Invoices.ContractId`, `Invoices.RoomId`, `Tickets.RoomId`, `Tickets.TenantId` — ngăn xóa nhầm người dùng, phòng hoặc hợp đồng đã phát sinh dữ liệu tài chính/vận hành.
   - **`CASCADE` (Dọn dẹp dữ liệu con phụ thuộc trực tiếp):** Áp dụng cho `Rooms.BuildingId`, `RoomImages.RoomId`, `ViewingRequests.RoomId`, `ContractMembers.ContractId`, `InvoiceExtraFees.InvoiceId`, `PaymentTransactions.InvoiceId`, `TicketComments.TicketId`, `TicketComments.UserId`, `Notifications.UserId`.
   - **`SET NULL` (Giữ lịch sử khi gỡ liên kết tùy chọn):** Áp dụng cho `Tenants.UserId`, `Contracts.PreviousContractId`, `ContractMembers.TenantId`, `AuditLogs.PerformedByUserId`.
2. **Phân tách Bucket Lưu trữ Đám mây trên Supabase Storage (`NFR-06`):**
   - **Bucket `public-rooms` (Public Read):** Chỉ lưu `RoomImages.ImageKey` ($\le 5$ ảnh/phòng, `JPG/PNG` $\le 5\text{MB}$/ảnh – `FR-06`) để Guest tải nhanh ảnh phòng trống.
   - **Bucket `private-documents` (Private – Signed URL Only):** Lưu `Tenants.IdentityCardFrontKey`, `Tenants.IdentityCardBackKey` (`FR-07`), `Contracts.SignedPdfKey` (`PDF` $\le 10\text{MB}$ – `FR-09`), `ElectricityReadings.MeterPhotoKey` (`FR-15`) và `Tickets.ImageKey1..3` (`FR-30`). Mọi truy cập tải/xem đều phải đi qua API Backend kiểm tra phân quyền (`RBAC` + `BR-14`) trước khi cấp **Signed URL có thời hạn ngắn (TTL `15` phút)**.

---

## 10. Phụ lục Đồng bộ Mã nguồn chuẩn bị Ngày 22 (`EF Core Entities`)

Qua bước đối chiếu chéo giữa tài liệu Data Dictionary này (chuẩn hóa từ `SRS.md`, `erd.dbml` `CP-01` và Mockup `CP-03`) với khung mã nguồn nháp khởi tạo từ **Ngày 7** trong `backend/src/MBHMS.Domain/`, dưới đây là danh sách các điểm cần đồng bộ chính thức khi thực hiện **Ngày 22 (Viết Database Entities & Fluent API)**:

1. **Cập nhật hằng số đơn giá trong `MBHMS.Domain/Constants/BusinessRulesConstants.cs` cho khớp `SRS.md` (`BR-03`, `BR-04`, `BR-05`):**
   - `BR-03` Internet: Đổi từ `100000m` (/phòng nháp) sang **`50000m`** (`InternetUnitPricePerPerson = 50_000m` – `50.000₫/người/tháng`).
   - `BR-04` Rác: Đổi từ `50000m` sang **`20000m`** (`WasteUnitPricePerRoom = 20_000m` – `20.000₫/phòng/tháng`).
   - `BR-05` Giữ xe máy: Đổi từ `120000m` sang **`100000m`** (`ParkingUnitPricePerVehicle = 100_000m` – `100.000₫/xe/tháng`).
2. **Đồng bộ tên thành viên Enum trong `MBHMS.Domain/Enums/` theo đúng giá trị lưu DB của Mục `2`:**
   - `UserRole`: Chỉ giữ `Owner`, `Manager`, `Tenant` (bỏ `Guest` khỏi Enum lưu bảng `Users`).
   - `RoomStatus`: Chuẩn hóa thành `Empty`, `Occupied`, `Deposited`, `Maintenance` (ánh xạ chuỗi `EMPTY`, `OCCUPIED`, `DEPOSITED`, `MAINTENANCE`).
   - `InvoiceStatus`: Bổ sung đầy đủ 5 trạng thái `Draft`, `Sent`, `Paid`, `Overdue`, `Cancelled`.
   - `TicketStatus`: Chuẩn hóa thành `New`, `InProgress`, `Resolved`, `Closed` và thêm `ViewingRequestStatus`, `ContractStatus`, `AuditAction`.
3. **Tinh chỉnh `Building.cs`:** Chuyển `ManagerId` thành `Guid` bắt buộc (`NOT NULL`) khớp `Buildings.ManagerId` trên `erd.dbml` và loại bỏ cột nháp `Description` không nằm trong `CP-01` (hoặc ánh xạ chặt theo Fluent API Ngày 22).
