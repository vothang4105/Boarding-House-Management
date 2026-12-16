# MBHMS — ĐẶC TẢ RESTFUL API CONTRACT & JSON PAYLOADS
# (RESTful API Specification: ASP.NET Core .NET 10 & Next.js 16)

> **Dự án:** Mini Boarding House Management System (`MBHMS`)  
> **Quy mô nghiệp vụ:** 3 dãy trọ (`Dãy A`, `Dãy B`, `Dãy C`) · 64 phòng · Khu Làng Đại học Thủ Đức, TP.HCM  
> **Kiến trúc tích hợp:** `Next.js 16 (Axios / TanStack Query / Dexie.js)` $\leftrightarrow$ `ASP.NET Core Web API (.NET 10)` $\leftrightarrow$ `PostgreSQL 16 & Supabase Storage`  
> **Phiên bản tài liệu:** `1.0` (Chuẩn bị chốt Điểm rà soát 2 của `CP-04`, đồng bộ `CR-01` SePay VietQR & Webhook)  
> **Ngày phát hành:** `2026-12-04`  
> **Căn cứ thiết kế:** [MBHMS_SRS_v1.0.md](./MBHMS_SRS_v1.0.md) · [03_data_dictionary.md](./03_data_dictionary.md) · [11 Màn hình Mockup Hi-Fi](./design/README.md) · [CR-01 SePay](./CR-01_Change_Payment_Gateway_To_SePay.md)

---

## MỤC LỤC

1. [Quy ước Kỹ thuật Chuẩn hóa Toàn Hệ thống](#1-quy-ước-kỹ-thuật-chuẩn-hóa-toàn-hệ-thống)
2. [Nhóm 1: Xác thực & Quản trị Người dùng (`/api/auth`, `/api/users`)](#2-nhóm-1-xác-thực--quản-trị-người-dùng-apiauth-apiusers)
3. [Nhóm 2: Cổng Công khai cho Khách vãng lai — Guest (`/api/public`)](#3-nhóm-2-cổng-công-khai-cho-khách-vãng-lai--guest-apipublic)
4. [Nhóm 3: Dãy trọ, Phòng, Sơ đồ Grid & Đơn xem phòng (`/api/buildings`, `/api/rooms`, `/api/viewing-requests`)](#4-nhóm-3-dãy-trọ-phòng-sơ-đồ-grid--đơn-xem-phòng-apibuildings-apirooms-apiviewing-requests)
5. [Nhóm 4: Hồ sơ Khách thuê & Hợp đồng Thuê phòng (`/api/tenants`, `/api/contracts`)](#5-nhóm-4-hồ-sơ-khách-thuê--hợp-đồng-thuê-phòng-apitenants-apicontracts)
6. [Nhóm 5: Chỉ số Điện & Đồng bộ Offline-First (`/api/electricity-readings`)](#6-nhóm-5-chỉ-số-điện--đồng-bộ-offline-first-apielectricity-readings)
7. [Nhóm 6: Hóa đơn & Đối soát Thanh toán SePay (`/api/invoices`, `/api/webhooks/sepay`)](#7-nhóm-6-hóa-đơn--đối-soát-thanh-toán-sepay-apiinvoices-apiwebhookssepay)
8. [Nhóm 7: Sự cố Bảo trì & Hệ thống Thông báo (`/api/tickets`, `/api/notifications`)](#8-nhóm-7-sự-cố-bảo-trì--hệ-thống-thông-báo-apitickets-apinotifications)
9. [Nhóm 8: Dashboard Tổng quan & Báo cáo Tài chính (`/api/dashboard`, `/api/reports`)](#9-nhóm-8-dashboard-tổng-quan--báo-cáo-tài-chính-apidashboard-apireports)
10. [Ma trận Kiểm duyệt Chéo (`11 Mockup Hi-Fi` $\leftrightarrow$ `API` $\leftrightarrow$ `DB`) & Ghi chú Hạ tầng](#10-ma-trận-kiểm-duyệt-chéo-11-mockup-hi-fi--api--db--ghi-chú-hạ-tầng)

---

## 1. Quy ước Kỹ thuật Chuẩn hóa Toàn Hệ thống

### 1.1. Base URL, Định dạng Dữ liệu & 3 Cơ chế Xác thực
- **Base URL thống nhất:** `/api/...` (khớp `NEXT_PUBLIC_API_URL = http://localhost:5143/api` trong `frontend/src/lib/api-client.ts` và `[Route("api/[controller]")]` trong `BaseApiController.cs`).
- **Quy ước JSON:** Toàn bộ khóa thuộc tính JSON dùng chuẩn **`camelCase`**; tiền tệ VNĐ truyền dạng số nguyên đồng (`2500000`, kiểu C# `decimal` ánh xạ `numeric(12,0)` – `NFR-12`); ngày lịch dùng chuỗi `YYYY-MM-DD` (`DateOnly`); mốc thời điểm dùng chuẩn **ISO-8601 có bù múi giờ Việt Nam `+07:00`** (`Asia/Ho_Chi_Minh` – `NFR-13`, vd: `"2026-11-28T08:30:00+07:00"`).
- **3 vùng xác thực rõ ràng (`NFR-05`, `CR-01`):**
  1. **Internal Protected APIs (`/api/*`):** Bắt buộc đính kèm Header `Authorization: Bearer <jwt_access_token>`. Payload giải mã của JWT chứa:
     ```json
     {
       "sub": "01936a10-1111-7000-8000-000000000001",
       "email": "quanly.daya@mbhms.vn",
       "role": "MANAGER",
       "building_ids": ["01936a20-aaaa-7000-8000-000000000001"],
       "exp": 1796390400
     }
     ```
  2. **Public Guest APIs (`/api/public/*` & `/api/health`):** Đánh dấu `[AllowAnonymous]`, không yêu cầu JWT, áp dụng Rate Limiting chống spam form đặt lịch xem phòng (`UC-02`).
  3. **SePay Webhook API (`POST /api/webhooks/sepay`):** Đánh dấu `[AllowAnonymous]` đối với JWT nhưng bắt buộc xác thực Header **`Authorization: Apikey <SEPAY_WEBHOOK_SECRET>`** theo đặc tả `CR-01` (`FR-26`).

### 1.2. Khung Phản hồi Chuẩn (`Standard Response Envelope`)
Mọi REST API (trừ endpoint tải tệp nhị phân PDF/Excel và phản hồi tối giản cho SePay Webhook) đều trả về cấu trúc `ApiResponse<T>` đã khai báo tại `MBHMS.Application/Common/Models/ApiResponse.cs` và `frontend/src/types/api.ts`:

```json
// Mẫu phản hồi Thành công (200 OK / 201 Created)
{
  "success": true,
  "message": "Thao tác thành công.",
  "data": { "...": "..." },
  "errors": null,
  "timestamp": "2026-12-04T09:00:00+07:00"
}

// Mẫu phản hồi Lỗi Validate / Vi phạm Quy tắc Nghiệp vụ (400 / 403 / 404 / 409)
{
  "success": false,
  "message": "Số lượng người lưu trú vượt quá sức chứa tối đa của Phòng Đôi (tối đa 2 người).",
  "data": null,
  "errors": {
    "ruleCode": "BR-10",
    "members": ["Tổng số người (3) vượt giới hạn maxOccupants (2)."]
  },
  "timestamp": "2026-12-04T09:01:15+07:00"
}
```
> *Lưu ý trình bày gọn gàng:* Trong các mục đặc tả từ Mục `2` đến Mục `9`, phần **Response JSON** hiển thị trực tiếp cấu trúc bên trong trường **`data`** của `ApiResponse<T>` (trừ khi cần minh họa toàn bộ khung).

### 1.3. Chuẩn Phân trang, Bộ lọc & Bảng Mã Trạng thái HTTP
- **Query Params chuẩn cho API danh sách:** `?page=1&pageSize=20&buildingId=<uuid>&status=<ENUM>&search=<keyword>` (`page` mặc định `1`, `pageSize` mặc định `20`, tối đa `100`).
- **Cấu trúc `data` khi phân trang (khớp 100% `PagedResponse<T>`):**
  ```json
  {
    "items": [ ... ],
    "pageNumber": 1,
    "pageSize": 20,
    "totalCount": 64,
    "totalPages": 4,
    "hasPreviousPage": false,
    "hasNextPage": true
  }
  ```
- **Bảng Mã Trạng thái HTTP Chuẩn (`GlobalExceptionHandler`):**

| Mã HTTP | Tình huống Áp dụng trong MBHMS | Ngoại lệ Tầng Domain/Application Tương ứng |
| :---: | :--- | :--- |
| `200 OK` | Truy vấn, cập nhật, xóa mềm hoặc thực thi hành động thành công. | — |
| `201 Created` | Tạo mới bản ghi thành công (`POST` tạo phòng, hợp đồng, ticket, đơn xem phòng). | — |
| `400 Bad Request` | Dữ liệu đầu vào rỗng/sai định dạng hoặc vi phạm quy tắc nghiệp vụ (`newIndex < oldIndex` `BR-01`, vượt sức chứa `BR-10`, sửa hóa đơn đã gửi `FR-23`). | `ValidationException` / `BusinessRuleException` |
| `401 Unauthorized` | Chưa đăng nhập, JWT hết hạn/sai chữ ký, sai mật khẩu đăng nhập hoặc sai `Apikey` của SePay Webhook. | `UnauthorizedAccessException` |
| `403 Forbidden` | Sai vai trò (`Role`) hoặc **`Manager` cố tình truy cập/thao tác dữ liệu thuộc dãy không được phân công (`BR-14`, `NFR-05`)**, hoặc `Tenant` xem hợp đồng/hóa đơn phòng khác. | `ForbiddenAccessException` |
| `404 Not Found` | Không tìm thấy bản ghi theo `id` (hoặc bản ghi đã bị xóa mềm `IsDeleted = true` / bị lọc ẩn bởi Global Query Filter). | `NotFoundException` |
| `409 Conflict` | Xung đột trạng thái/khóa duy nhất: **trùng số CCCD 12 số (`BR-13`)**, **phòng vừa hết trống khi Guest đặt lịch (`UC-02 AF-02`)**, phòng đang có hợp đồng `ACTIVE` khác, hoặc trùng kỳ chốt điện `(RoomId, BillingMonth)`. | `ConflictException` |
| `500 Internal Server Error` | Lỗi hệ thống hoặc đứt kết nối dịch vụ ngoài chưa lường trước (thông báo tiếng Việt an toàn, không lộ StackTrace). | `Exception` |

---

## 2. Nhóm 1: Xác thực & Quản trị Người dùng (`/api/auth`, `/api/users`)

### 2.1. `POST /api/auth/login` — Đăng nhập Hệ thống (`FR-45`, `NFR-04`, `NFR-12`)
- **Allowed Roles & Scope:** `Public` (Áp dụng cho `OWNER`, `MANAGER`, `TENANT` — màn hình `01_login.png`).
- **Request JSON:**
  ```json
  {
    "email": "lan.owner@mbhms.vn",
    "password": "Password@123"
  }
  ```
- **Response `data` (`200 OK`):**
  ```json
  {
    "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
    "tokenType": "Bearer",
    "expiresIn": 86400,
    "user": {
      "id": "01936a10-0000-7000-8000-000000000001",
      "email": "lan.owner@mbhms.vn",
      "fullName": "Nguyễn Thị Lan",
      "phoneNumber": "0909123456",
      "role": "OWNER",
      "buildingIds": [
        "01936a20-aaaa-7000-8000-000000000001",
        "01936a20-bbbb-7000-8000-000000000002",
        "01936a20-cccc-7000-8000-000000000003"
      ],
      "tenantId": null
    }
  }
  ```
- **Error Cases:**
  - `400 Bad Request`: Email sai định dạng hoặc bỏ trống mật khẩu.
  - `401 Unauthorized`: `"Email hoặc mật khẩu không đúng."` hoặc `"Tài khoản chưa được kích hoạt hoặc đang tạm khóa."` (`IsActive = false`).

### 2.2. `POST /api/auth/activate` — Kích hoạt Tài khoản Khách thuê Lần đầu (`FR-44`)
- **Allowed Roles & Scope:** `Public` (Khách thuê mở từ link kích hoạt trong Email).
- **Request JSON:**
  ```json
  {
    "activationToken": "act_9f8e7d6c5b4a3210",
    "newPassword": "SinhVien@2026",
    "confirmPassword": "SinhVien@2026"
  }
  ```
- **Response `data` (`200 OK`):** `{ "email": "minh.nguyen@sv.vnuhcm.edu.vn", "activatedAt": "2026-12-04T09:10:00+07:00" }` (đặt mật khẩu `BCrypt cost = 11`, bật `IsActive = true`, xóa `ActivationToken = null`).
- **Error Cases:** `400 Bad Request` (mật khẩu `< 8` ký tự / xác nhận không khớp, hoặc token kích hoạt không hợp lệ / đã sử dụng).

### 2.3. `POST /api/auth/forgot-password` & `POST /api/auth/reset-password` — Quên & Đặt lại Mật khẩu (`FR-46`)
- **Allowed Roles & Scope:** `Public`.
- **Request JSON:**
  - `forgot-password`: `{ "email": "minh.nguyen@sv.vnuhcm.edu.vn" }`
  - `reset-password`: `{ "email": "minh.nguyen@sv.vnuhcm.edu.vn", "resetToken": "rst_123456abcdef", "newPassword": "NewPassword@2026" }`
- **Response `data` (`200 OK`):**
  - `forgot-password`: `null` kèm `message: "Nếu email tồn tại trong hệ thống, liên kết đặt lại mật khẩu (hiệu lực 15 phút) đã được gửi."` (chống dò quét email).
  - `reset-password`: `{ "resetAt": "2026-12-04T09:15:00+07:00" }` (xóa `ResetPasswordToken = null`).
- **Error Cases:** `400 Bad Request` (`resetToken` sai hoặc đã quá hạn `15` phút).

### 2.4. `GET /api/users/me`, `PUT /api/users/me` & `PUT /api/users/me/password` — Hồ sơ & Đổi Mật khẩu Cá nhân (`FR-48`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER`, `TENANT` (chỉ thao tác trên chính `CurrentUserId` từ JWT).
- **Request JSON:**
  - `PUT /api/users/me`: `{ "fullName": "Nguyễn Văn Minh", "phoneNumber": "0987654321" }`
  - `PUT /api/users/me/password`: `{ "currentPassword": "OldPassword@123", "newPassword": "NewPassword@2026" }`
- **Response `data` (`200 OK`):** Thông tin hồ sơ cá nhân đã cập nhật (`id`, `email`, `fullName`, `phoneNumber`, `role`, `updatedAt`).
- **Error Cases:** `400 Bad Request` (mật khẩu hiện tại không chính xác hoặc SĐT không hợp lệ); `401 Unauthorized`.

### 2.5. `GET / POST / PUT /api/users/managers` — Quản lý Tài khoản Manager & Phân Dãy (`FR-47`, `BR-14`)
- **Endpoints:** `GET /api/users/managers`, `POST /api/users/managers`, `PUT /api/users/managers/{id}`
- **Allowed Roles & Scope:** Chỉ **`OWNER`** (`MANAGER` / `TENANT` gọi sẽ bị chặn `403 Forbidden`).
- **Request JSON (`POST /api/users/managers`):**
  ```json
  {
    "fullName": "Trần Quốc Bảo",
    "email": "bao.manager@mbhms.vn",
    "phoneNumber": "0912345678",
    "initialPassword": "Manager@2026",
    "buildingIds": ["01936a20-aaaa-7000-8000-000000000001"]
  }
  ```
- **Response `data` (`201 Created`):**
  ```json
  {
    "id": "01936a10-2222-7000-8000-000000000002",
    "fullName": "Trần Quốc Bảo",
    "email": "bao.manager@mbhms.vn",
    "phoneNumber": "0912345678",
    "role": "MANAGER",
    "isActive": true,
    "assignedBuildings": [
      { "id": "01936a20-aaaa-7000-8000-000000000001", "name": "Dãy A - Khu ĐHQG" }
    ]
  }
  ```
- **Error Cases:** `403 Forbidden` (không phải `OWNER`); `409 Conflict` (`Email` đã tồn tại); `404 Not Found` (`buildingId` không tồn tại).

### 2.6. `POST /api/users/tenants` — Cấp Tài khoản & Gửi Email Kích hoạt cho Khách thuê (`FR-44`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`:** `MANAGER` chỉ được cấp tài khoản cho `Tenant` đang đứng tên hoặc thuộc hợp đồng tại dãy mình phụ trách).
- **Request JSON:**
  ```json
  {
    "tenantId": "01936a40-1111-7000-8000-000000000010",
    "email": "minh.nguyen@sv.vnuhcm.edu.vn"
  }
  ```
- **Response `data` (`201 Created`):** `{ "userId": "01936a10-3333-7000-8000-000000000010", "tenantId": "01936a40-1111-7000-8000-000000000010", "email": "minh.nguyen@sv.vnuhcm.edu.vn", "activationEmailSent": true }`.
- **Error Cases:** `403 Forbidden` (khách thuê thuộc dãy khác); `409 Conflict` (hồ sơ khách đã gắn `UserId` hoặc email trùng).

---

## 3. Nhóm 2: Cổng Công khai cho Khách vãng lai — Guest (`/api/public`)

### 3.1. `GET /api/public/rooms` — Danh sách Phòng trống Công khai (`FR-03`, `FR-04`, `UC-02`)
- **Allowed Roles & Scope:** `Public` (`[AllowAnonymous]`, **chỉ trả về các phòng có `Status = 'EMPTY'` và `IsDeleted = false`** — màn hình `10_guest_room_list.png`).
- **Query Params:** `?buildingId=<uuid>&roomType=SINGLE|DOUBLE|FAMILY&minPrice=1500000&maxPrice=4000000&page=1&pageSize=20`
- **Response `data` (`200 OK` – `PagedResponse<PublicRoomCardDto>`):**
  ```json
  {
    "items": [
      {
        "id": "01936a30-a105-7000-8000-000000000105",
        "roomNumber": "A105",
        "buildingId": "01936a20-aaaa-7000-8000-000000000001",
        "buildingName": "Dãy A - Khu ĐHQG",
        "buildingAddress": "Số 12 Đường số 6, Khu phố 6, P. Linh Trung, TP. Thủ Đức",
        "roomType": "DOUBLE",
        "roomTypeLabel": "Phòng Đôi",
        "areaSquareMeters": 22.5,
        "maxOccupants": 2,
        "basePrice": 2500000,
        "primaryImageUrl": "https://xyz.supabase.co/storage/v1/object/public/public-rooms/a105-cover.jpg"
      }
    ],
    "pageNumber": 1,
    "pageSize": 20,
    "totalCount": 3,
    "totalPages": 1,
    "hasPreviousPage": false,
    "hasNextPage": false
  }
  ```
- **Error Cases:** `400 Bad Request` (`minPrice > maxPrice` hoặc `roomType` không hợp lệ).

### 3.2. `GET /api/public/rooms/{id}` — Chi tiết Phòng trống & Bảng Đơn giá Dịch vụ (`FR-06`, `BR-01..05`, `UC-02`)
- **Allowed Roles & Scope:** `Public` (chỉ mở chi tiết nếu phòng đang `EMPTY` — màn hình `11_guest_room_detail.png`).
- **Response `data` (`200 OK`):**
  ```json
  {
    "id": "01936a30-a105-7000-8000-000000000105",
    "roomNumber": "A105",
    "buildingName": "Dãy A - Khu ĐHQG",
    "buildingAddress": "Số 12 Đường số 6, Khu phố 6, P. Linh Trung, TP. Thủ Đức",
    "roomType": "DOUBLE",
    "areaSquareMeters": 22.5,
    "maxOccupants": 2,
    "basePrice": 2500000,
    "defaultDepositAmount": 2500000,
    "images": [
      { "id": "...", "imageUrl": "https://.../a105-1.jpg", "isPrimary": true, "displayOrder": 0 },
      { "id": "...", "imageUrl": "https://.../a105-2.jpg", "isPrimary": false, "displayOrder": 1 }
    ],
    "serviceRates": {
      "electricityPerKwh": 3500,
      "waterPerPerson": 100000,
      "internetPerPerson": 50000,
      "wastePerRoom": 20000,
      "parkingPerVehicle": 100000
    }
  }
  ```
- **Error Cases:** `404 Not Found` (phòng không tồn tại hoặc đã chuyển sang `OCCUPIED` / `DEPOSITED` / `MAINTENANCE`).

### 3.3. `POST /api/public/viewing-requests` — Đăng ký Lịch hẹn Xem phòng (`UC-02`)
- **Allowed Roles & Scope:** `Public` (`[AllowAnonymous]`).
- **Request JSON:**
  ```json
  {
    "roomId": "01936a30-a105-7000-8000-000000000105",
    "guestName": "Lê Hoàng Nam",
    "guestPhoneNumber": "0938112233",
    "guestEmail": "nam.le@gmail.com",
    "preferredTime": "2026-12-05T15:30:00+07:00",
    "note": "Em đi 2 bạn sinh viên Bách Khoa, muốn xem thêm bãi giữ xe."
  }
  ```
- **Response `data` (`201 Created`):**
  ```json
  {
    "id": "01936a35-0001-7000-8000-000000000001",
    "roomNumber": "A105",
    "status": "PENDING",
    "preferredTime": "2026-12-05T15:30:00+07:00"
  }
  ```
- **Error Cases:**
  - `400 Bad Request`: SĐT sai chuẩn Việt Nam hoặc `preferredTime` nằm trong quá khứ.
  - `409 Conflict` (`AF-02`): `"Rất tiếc, phòng A105 vừa được khách khác đặt cọc giữ chỗ. Vui lòng chọn phòng trống khác."` (khi `Rooms.Status != 'EMPTY'`).

---

## 4. Nhóm 3: Dãy trọ, Phòng, Sơ đồ Grid & Đơn xem phòng (`/api/buildings`, `/api/rooms`, `/api/viewing-requests`)

### 4.1. `GET / POST / PUT / DELETE /api/buildings` — Quản trị Dãy trọ (`FR-01`, `BR-14`)
- **Endpoints:** `GET /api/buildings`, `POST /api/buildings`, `PUT /api/buildings/{id}`, `DELETE /api/buildings/{id}`
- **Allowed Roles & Scope:**
  - `GET`: `OWNER` (thấy cả 3 dãy), `MANAGER` (Global Query Filter chỉ trả về các dãy có `ManagerId == CurrentUserId` – `BR-14`).
  - `POST`, `PUT`, `DELETE`: Chỉ **`OWNER`**.
- **Request JSON (`POST` / `PUT`):**
  ```json
  {
    "name": "Dãy A - Khu ĐHQG",
    "address": "Số 12 Đường số 6, Khu phố 6, P. Linh Trung, TP. Thủ Đức",
    "totalRooms": 24,
    "managerId": "01936a10-2222-7000-8000-000000000002"
  }
  ```
- **Response `data` (`200 OK` / `201 Created`):** `{ "id": "...", "name": "Dãy A - Khu ĐHQG", "address": "...", "totalRooms": 24, "activeRoomsCount": 24, "occupiedRoomsCount": 22, "managerId": "...", "managerName": "Trần Quốc Bảo" }`.
- **Error Cases:** `400 Bad Request` (cố gắng `DELETE` dãy đang có phòng `OCCUPIED` hoặc hợp đồng `ACTIVE`); `403 Forbidden` (không phải `OWNER`).

### 4.2. `GET / POST / PUT / DELETE /api/rooms` — Quản lý Danh mục Phòng trọ (`FR-02`, `FR-03`, `FR-04`, `BR-10`)
- **Endpoints:** `GET /api/rooms`, `GET /api/rooms/{id}`, `POST /api/rooms`, `PUT /api/rooms/{id}`, `DELETE /api/rooms/{id}`
- **Allowed Roles & Scope:** `OWNER` (toàn bộ 3 dãy), `MANAGER` (**Scope `BR-14`:** chỉ thao tác trên phòng có `BuildingId` thuộc dãy được phân công).
- **Request JSON (`POST` / `PUT`):**
  ```json
  {
    "buildingId": "01936a20-aaaa-7000-8000-000000000001",
    "roomNumber": "A102",
    "roomType": "DOUBLE",
    "areaSquareMeters": 22.0,
    "basePrice": 2500000,
    "maxOccupants": 2,
    "status": "EMPTY"
  }
  ```
- **Response `data` (`200 OK` / `201 Created`):** Thông tin chi tiết phòng kèm `images[]` và tóm tắt hợp đồng `ACTIVE` hiện tại (nếu `status == 'OCCUPIED'`).
- **Error Cases:**
  - `400 Bad Request` (`BR-10`): `roomType` không khớp `maxOccupants` (`SINGLE -> 1`, `DOUBLE -> 2`, `FAMILY -> 4`), hoặc `DELETE` phòng đang `OCCUPIED`.
  - `403 Forbidden` (`BR-14`): `MANAGER` truyền `buildingId` của dãy khác.
  - `409 Conflict`: Mã phòng `roomNumber` đã tồn tại trong cùng `buildingId`.

### 4.3. `GET /api/rooms/grid` — Sơ đồ Phòng dạng Grid 4 Màu Trạng thái (`FR-04`, `FR-05`, `NFR-01`)
- **Allowed Roles & Scope:** `OWNER` (lọc 1 dãy hoặc tất cả 3 dãy = 64 ô), `MANAGER` (**Scope `BR-14`:** khóa cứng trong dãy được phân công — màn hình `03_room_grid.png`).
- **Query Params:** `?buildingId=<uuid_optional>&status=EMPTY|OCCUPIED|DEPOSITED|MAINTENANCE`
- **Response `data` (`200 OK` — DTO tinh gọn tối ưu tải `< 3 giây` trên Index `idx_rooms_building_status`):**
  ```json
  {
    "summary": {
      "totalRooms": 64,
      "emptyCount": 3,
      "occupiedCount": 57,
      "depositedCount": 2,
      "maintenanceCount": 2
    },
    "buildings": [
      {
        "buildingId": "01936a20-aaaa-7000-8000-000000000001",
        "buildingName": "Dãy A - Khu ĐHQG",
        "rooms": [
          {
            "id": "01936a30-a102-7000-8000-000000000102",
            "roomNumber": "A102",
            "roomType": "DOUBLE",
            "basePrice": 2500000,
            "status": "OCCUPIED",
            "currentOccupants": 2,
            "maxOccupants": 2,
            "representativeName": "Nguyễn Văn Minh",
            "contractEndDate": "2027-08-31"
          }
        ]
      }
    ]
  }
  ```
- **Error Cases:** `403 Forbidden` (`MANAGER` yêu cầu `buildingId` ngoài dãy phụ trách).

### 4.4. `POST /api/rooms/{id}/images` & `DELETE /api/rooms/{id}/images/{imageId}` — Upload Ảnh Phòng (`FR-06`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`**).
- **Request (`POST`):** `Content-Type: multipart/form-data` gồm `files` (`JPG/PNG`, mỗi tệp $\le 5\text{MB}$) và `primaryIndex` (tùy chọn).
- **Response `data` (`201 Created`):** Mảng danh sách `RoomImages` hiện có của phòng (`id`, `imageUrl` trên bucket `public-rooms`, `isPrimary`, `displayOrder`).
- **Error Cases:** `400 Bad Request` (tệp không phải `JPG/PNG`, dung lượng `> 5MB`, hoặc tổng số ảnh của phòng vượt quá **tối đa `5` ảnh** theo `FR-06`); `403 Forbidden`; `404 Not Found`.

### 4.5. `GET /api/viewing-requests` & `PATCH /api/viewing-requests/{id}/status` — Xử lý Đơn Xem phòng (`UC-02`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`:** tự động lọc qua `ViewingRequest.Room.BuildingId`).
- **Request JSON (`PATCH /api/viewing-requests/{id}/status`):**
  ```json
  {
    "status": "CONFIRMED",
    "cancelReason": null
  }
  ```
- **Response `data` (`200 OK`):** Bản ghi `ViewingRequest` đã cập nhật (`PENDING -> CONFIRMED / COMPLETED / CANCELLED`), kèm gửi email thông báo nếu khách có để lại `guestEmail`.
- **Error Cases:** `400 Bad Request` (chuyển `CANCELLED` nhưng không nhập `cancelReason`, hoặc chuyển ngược từ `COMPLETED`); `403 Forbidden`; `404 Not Found`.

---

## 5. Nhóm 4: Hồ sơ Khách thuê & Hợp đồng Thuê phòng (`/api/tenants`, `/api/contracts`)

### 5.1. `GET / POST / PUT /api/tenants` — Quản lý Hồ sơ Khách thuê & Ràng buộc CCCD Duy nhất (`FR-07`, `BR-13`)
- **Endpoints:** `GET /api/tenants?search=...&page=1&pageSize=20`, `GET /api/tenants/{id}`, `POST /api/tenants`, `PUT /api/tenants/{id}`
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`:** tra cứu khách thuê thuộc dãy mình hoặc kiểm tra CCCD khi tạo hợp đồng mới).
- **Request JSON (`POST` / `PUT`):**
  ```json
  {
    "fullName": "Nguyễn Văn Minh",
    "identityNumber": "079204001234",
    "phoneNumber": "0987654321",
    "email": "minh.nguyen@sv.vnuhcm.edu.vn",
    "dateOfBirth": "2004-05-18",
    "permanentAddress": "Phường Đông Hòa, TP. Dĩ An, Bình Dương"
  }
  ```
- **Response `data` (`201 Created`):** `{ "id": "01936a40-1111-7000-8000-000000000010", "fullName": "Nguyễn Văn Minh", "identityNumber": "079204001234", "hasIdCardFront": false, "hasIdCardBack": false, "hasUserAccount": false }`.
- **Error Cases:**
  - `400 Bad Request`: `identityNumber` không đúng chuẩn 12 chữ số (`BR-13`).
  - `409 Conflict` (`BR-13`): `"Số CCCD 079204001234 đã tồn tại trong hệ thống (Hồ sơ: Nguyễn Văn Minh)."` — trả kèm `existingTenantId` để Manager chọn tái sử dụng hồ sơ cũ thay vì tạo trùng.

### 5.2. `POST /api/tenants/{id}/id-card` & `GET /api/tenants/{id}/id-card-url` — Ảnh CCCD Private Signed URL (`FR-07`, `NFR-06`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`**).
- **Request (`POST`):** `multipart/form-data` gồm `frontImage` (`JPG/PNG <= 5MB`) và `backImage` (`JPG/PNG <= 5MB`) lưu vào Supabase Private Bucket `private-documents`.
- **Response `data` (`GET /api/tenants/{id}/id-card-url` – `200 OK`):**
  ```json
  {
    "tenantId": "01936a40-1111-7000-8000-000000000010",
    "frontSignedUrl": "https://xyz.supabase.co/storage/v1/object/sign/private-documents/cccd/...?token=...",
    "backSignedUrl": "https://xyz.supabase.co/storage/v1/object/sign/private-documents/cccd/...?token=...",
    "expiresInSeconds": 900
  }
  ```
- **Error Cases:** `403 Forbidden` (`MANAGER` yêu cầu ảnh CCCD của khách không thuộc dãy mình); `404 Not Found` (chưa tải ảnh CCCD).

### 5.3. `GET /api/contracts`, `GET /api/contracts/{id}` & `POST /api/contracts` — Lập & Xem Hợp đồng (`FR-08`, `FR-12`, `FR-14`, `BR-05..12`)
- **Allowed Roles & Scope:**
  - `GET`: `OWNER` (cả 3 dãy), `MANAGER` (**Scope `BR-14`:** chỉ hợp đồng thuộc dãy phụ trách), `TENANT` (**chỉ đọc** các hợp đồng có `RepresentativeTenantId == CurrentTenantId` theo `FR-14`).
  - `POST`: `OWNER`, `MANAGER` (**Scope `BR-14`**, kích hoạt ghi nhận `AuditLogs` `INSERT` theo `NFR-11`).
- **Request JSON (`POST /api/contracts`):**
  ```json
  {
    "roomId": "01936a30-a102-7000-8000-000000000102",
    "representativeTenantId": "01936a40-1111-7000-8000-000000000010",
    "startDate": "2026-09-01",
    "endDate": "2027-08-31",
    "monthlyRent": 2500000,
    "depositAmount": 2500000,
    "vehicleCount": 2,
    "activateImmediately": true,
    "members": [
      {
        "tenantId": null,
        "fullName": "Phạm Quốc Huy",
        "identityNumber": "079204009876",
        "phoneNumber": "0977112233",
        "relationship": "Bạn học",
        "joinedAt": "2026-09-01"
      }
    ]
  }
  ```
- **Response `data` (`201 Created` / `GET {id}` — khớp màn hình `04_contract_detail_terminate.png`):**
  ```json
  {
    "id": "01936a50-a102-7000-8000-000000000001",
    "contractCode": "HD-A102-202609",
    "status": "ACTIVE",
    "room": {
      "id": "01936a30-a102-7000-8000-000000000102",
      "roomNumber": "A102",
      "buildingName": "Dãy A - Khu ĐHQG",
      "roomType": "DOUBLE",
      "maxOccupants": 2,
      "roomStatusAfterSync": "OCCUPIED"
    },
    "representativeTenant": {
      "id": "01936a40-1111-7000-8000-000000000010",
      "fullName": "Nguyễn Văn Minh",
      "phoneNumber": "0987654321",
      "identityNumber": "079204001234"
    },
    "currentOccupants": 2,
    "maxOccupants": 2,
    "startDate": "2026-09-01",
    "endDate": "2027-08-31",
    "actualEndDate": null,
    "monthlyRent": 2500000,
    "depositAmount": 2500000,
    "vehicleCount": 2,
    "hasSignedPdf": true,
    "previousContractId": null,
    "members": [
      {
        "id": "01936a55-0001-7000-8000-000000000001",
        "fullName": "Phạm Quốc Huy",
        "identityNumber": "079204009876",
        "phoneNumber": "0977112233",
        "relationship": "Bạn học",
        "joinedAt": "2026-09-01"
      }
    ]
  }
  ```
- **Error Cases:**
  - `400 Bad Request`: Thiếu `representativeTenantId` (`BR-12`), `endDate <= startDate`, hoặc **`1 + members.length > room.maxOccupants` (`BR-10`)**.
  - `403 Forbidden`: `MANAGER` tạo hợp đồng trên dãy khác hoặc `TENANT` truy cập hợp đồng phòng khác.
  - `409 Conflict`: Phòng đang có hợp đồng `ACTIVE` chưa kết thúc hoặc đang ở trạng thái `MAINTENANCE`.

### 5.4. `POST /api/contracts/{id}/upload-pdf` & `GET /api/contracts/{id}/pdf-url` — File PDF Hợp đồng Signed URL (`FR-09`, `FR-14`, `NFR-06`)
- **Allowed Roles & Scope:**
  - `POST upload-pdf`: `OWNER`, `MANAGER` (**Scope `BR-14`**) — nhận `multipart/form-data` trường `file` (`application/pdf`, dung lượng **$\le 10\text{MB}$**), lưu vào `private-documents` & ghi `AuditLogs`.
  - `GET pdf-url`: `OWNER`, `MANAGER` (**Scope `BR-14`**) và **`TENANT` chính chủ** (`RepresentativeTenantId == CurrentTenantId`).
- **Response `data` (`GET pdf-url` – `200 OK`):**
  ```json
  {
    "contractId": "01936a50-a102-7000-8000-000000000001",
    "contractCode": "HD-A102-202609",
    "signedPdfUrl": "https://xyz.supabase.co/storage/v1/object/sign/private-documents/contracts/HD-A102-202609.pdf?token=...",
    "expiresInSeconds": 900
  }
  ```
- **Error Cases:** `400 Bad Request` (tệp không phải `.pdf` hoặc `> 10MB`); `403 Forbidden`; `404 Not Found` (hợp đồng chưa tải bản scan PDF).

### 5.5. `POST /api/contracts/{id}/renew` — Gia hạn Hợp đồng Nối tiếp (`FR-10`, `NFR-11`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`**).
- **Request JSON:**
  ```json
  {
    "newStartDate": "2027-09-01",
    "newEndDate": "2028-08-31",
    "newMonthlyRent": 2600000,
    "newDepositAmount": 2600000,
    "vehicleCount": 2
  }
  ```
- **Response `data` (`201 Created`):** Hợp đồng mới với `previousContractId` trỏ về `{id}` kỳ trước, chuyển hợp đồng cũ sang `EXPIRED` khi tới hạn và ghi nhận `AuditLogs` cho cả 2 bản ghi.
- **Error Cases:** `400 Bad Request` (hợp đồng gốc đã `TERMINATED` hoặc `newStartDate <= oldContract.endDate`); `403 Forbidden`.

### 5.6. `POST /api/contracts/{id}/terminate` — Chấm dứt Hợp đồng Trước hạn & Quyết toán Cọc (`FR-11`, `BR-11`, `NFR-11`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`** — màn hình Modal `04_contract_detail_terminate.png`).
- **Request JSON:**
  ```json
  {
    "noticeDate": "2026-12-04",
    "actualEndDate": "2026-12-20",
    "terminationReason": "Sinh viên tốt nghiệp sớm chuyển về quê công tác.",
    "nextRoomStatus": "EMPTY"
  }
  ```
- **Response `data` (`200 OK`):**
  ```json
  {
    "contractId": "01936a50-a102-7000-8000-000000000001",
    "status": "TERMINATED",
    "noticeDays": 16,
    "depositAmount": 2500000,
    "penaltyApplied": true,
    "penaltyRate": 0.5,
    "forfeitedAmount": 1250000,
    "refundedDepositAmount": 1250000,
    "actualEndDate": "2026-12-20",
    "roomNewStatus": "EMPTY"
  }
  ```
- **Error Cases:** `400 Bad Request` (hợp đồng không ở trạng thái `ACTIVE`, thiếu `terminationReason`, hoặc `actualEndDate < noticeDate`); `403 Forbidden`.

---

## 6. Nhóm 5: Chỉ số Điện & Đồng bộ Offline-First (`/api/electricity-readings`)

### 6.1. `GET /api/electricity-readings` — Danh sách Phòng & Chỉ số Kỳ trước Phục vụ Ghi điện (`FR-15`, `FR-17`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`:** chỉ trả danh sách phòng của dãy được phân công — nạp sẵn vào `Dexie.js` cho màn hình `05_electricity_offline.png`).
- **Query Params:** `?buildingId=<uuid>&billingMonth=2026-11`
- **Response `data` (`200 OK`):**
  ```json
  {
    "buildingId": "01936a20-aaaa-7000-8000-000000000001",
    "buildingName": "Dãy A - Khu ĐHQG",
    "billingMonth": "2026-11",
    "unitPricePerKwh": 3500,
    "rooms": [
      {
        "roomId": "01936a30-a102-7000-8000-000000000102",
        "roomNumber": "A102",
        "representativeName": "Nguyễn Văn Minh",
        "oldIndex": 1420,
        "avgUsageLast3MonthsKwh": 85,
        "currentReading": {
          "id": "01936a60-0001-7000-8000-000000000102",
          "newIndex": 1610,
          "usageKwh": 190,
          "estimatedAmount": 665000,
          "isAbnormal": true,
          "abnormalPercentage": 223.5,
          "hasMeterPhoto": true,
          "clientSyncId": "f47ac10b-58cc-4372-a567-0e02b2c3d479",
          "recordedAt": "2026-11-27T16:20:00+07:00"
        }
      }
    ]
  }
  ```
- **Error Cases:** `400 Bad Request` (`billingMonth` sai định dạng `YYYY-MM`); `403 Forbidden` (`BR-14`).

### 6.2. `POST /api/electricity-readings` — Ghi / Cập nhật Lẻ Chỉ số Điện Khi Online (`FR-15`, `FR-16`, `FR-17`, `BR-01`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`**).
- **Request (`application/json` hoặc `multipart/form-data` khi kèm ảnh công tơ `meterPhoto`):**
  ```json
  {
    "roomId": "01936a30-a102-7000-8000-000000000102",
    "billingMonth": "2026-11",
    "newIndex": 1610,
    "clientSyncId": "f47ac10b-58cc-4372-a567-0e02b2c3d479",
    "recordedAt": "2026-11-27T16:20:00+07:00"
  }
  ```
- **Response `data` (`201 Created` / `200 OK`):**
  ```json
  {
    "id": "01936a60-0001-7000-8000-000000000102",
    "roomId": "01936a30-a102-7000-8000-000000000102",
    "roomNumber": "A102",
    "billingMonth": "2026-11",
    "oldIndex": 1420,
    "newIndex": 1610,
    "usageKwh": 190,
    "estimatedAmount": 665000,
    "isAbnormal": true,
    "abnormalWarningMessage": "Cảnh báo: Sản lượng 190 kWh vượt 223.5% trung bình 3 tháng gần nhất (85 kWh).",
    "clientSyncId": "f47ac10b-58cc-4372-a567-0e02b2c3d479"
  }
  ```
- **Error Cases:** `400 Bad Request` (`newIndex < oldIndex` vi phạm `BR-01`, hoặc hóa đơn kỳ `billingMonth` của phòng đã phát hành `SENT`/`PAID`); `403 Forbidden`.

### 6.3. `POST /api/electricity-readings/sync-batch` — Đồng bộ Lô Ngoại tuyến từ `Dexie.js` (`FR-17`, `FR-18`, `NFR-09`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`:** kiểm tra quyền dãy cho toàn bộ phần tử trong lô).
- **Cơ chế Idempotency (`NFR-09`):** Dựa trên khóa `clientSyncId` (`UNIQUE` trên `ElectricityReadings`): nếu `clientSyncId` đã tồn tại trên Server, Backend không ghi trùng mà xếp vào `alreadySyncedIds` và trả `200 OK` để trình duyệt xóa an toàn khỏi hàng đợi `Dexie.js`.
- **Request JSON:**
  ```json
  {
    "readings": [
      {
        "clientSyncId": "f47ac10b-58cc-4372-a567-0e02b2c3d479",
        "roomId": "01936a30-a102-7000-8000-000000000102",
        "billingMonth": "2026-11",
        "newIndex": 1610,
        "recordedAt": "2026-11-27T16:20:00+07:00"
      },
      {
        "clientSyncId": "a12bc34d-99ee-4111-b222-112233445566",
        "roomId": "01936a30-a103-7000-8000-000000000103",
        "billingMonth": "2026-11",
        "newIndex": 980,
        "recordedAt": "2026-11-27T16:22:10+07:00"
      }
    ]
  }
  ```
- **Response `data` (`200 OK`):**
  ```json
  {
    "totalReceived": 2,
    "syncedCount": 2,
    "syncedIds": [
      "f47ac10b-58cc-4372-a567-0e02b2c3d479",
      "a12bc34d-99ee-4111-b222-112233445566"
    ],
    "alreadySyncedIds": [],
    "failedItems": [],
    "abnormalAlerts": [
      {
        "roomId": "01936a30-a102-7000-8000-000000000102",
        "roomNumber": "A102",
        "usageKwh": 190,
        "avgLast3MonthsKwh": 85
      }
    ]
  }
  ```
- **Error Cases:** `400 Bad Request` (mảng rỗng hoặc vượt quá `100` bản ghi/lần); `403 Forbidden` (chứa `roomId` ngoài dãy phụ trách của `MANAGER`).

### 6.4. `GET /api/rooms/{id}/electricity-history` — Lịch sử Tiêu thụ Điện 12 Tháng (`FR-20`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`**) và **`TENANT`** đang thuê phòng `{id}`.
- **Query Params:** `?months=12`
- **Response `data` (`200 OK`):** Mảng tối đa 12 kỳ gần nhất sắp xếp tăng dần theo `billingMonth` (`billingMonth`, `oldIndex`, `newIndex`, `usageKwh`, `amount`, `isAbnormal`, `recordedAt`) phục vụ biểu đồ đối chiếu minh bạch cho khách thuê.
- **Error Cases:** `403 Forbidden` (`TENANT` xem phòng khác hoặc `MANAGER` xem dãy khác); `404 Not Found`.

---

## 7. Nhóm 6: Hóa đơn & Đối soát Thanh toán SePay (`/api/invoices`, `/api/webhooks/sepay`)

### 7.1. `GET /api/invoices` & `GET /api/invoices/{id}` — Danh sách & Chi tiết Hóa đơn 7 Khoản mục (`FR-22`, `FR-27`, `BR-01..05`)
- **Allowed Roles & Scope:**
  - `OWNER`: Toàn bộ 3 dãy (thấy đủ `DRAFT`, `SENT`, `PAID`, `OVERDUE`, `CANCELLED`).
  - `MANAGER`: **Scope `BR-14`** (chỉ dãy mình phụ trách).
  - `TENANT`: Chỉ hóa đơn thuộc hợp đồng của chính mình và **ẩn tuyệt đối trạng thái `DRAFT`** (`Status IN ('SENT','PAID','OVERDUE')`).
- **Query Params (`GET /api/invoices`):** `?billingMonth=2026-11&buildingId=<uuid>&status=OVERDUE&page=1&pageSize=20`
- **Response `data` (`GET /api/invoices/{id}` – `200 OK` — khớp màn hình `06_invoice_detail_debt.png`):**
  ```json
  {
    "id": "01936a70-a102-7000-8000-000000000102",
    "invoiceCode": "HD202611A102",
    "billingMonth": "2026-11",
    "status": "SENT",
    "dueDate": "2026-12-05",
    "overdueDays": 0,
    "room": { "id": "...", "roomNumber": "A102", "buildingName": "Dãy A - Khu ĐHQG" },
    "representativeTenant": { "id": "...", "fullName": "Nguyễn Văn Minh", "phoneNumber": "0987654321" },
    "lineItems": {
      "roomPriceSnapshot": 2500000,
      "electricityOldIndex": 1420,
      "electricityNewIndex": 1500,
      "electricityUsageKwh": 80,
      "electricityPriceSnapshot": 3500,
      "electricityAmount": 280000,
      "waterOccupantsCount": 2,
      "waterPriceSnapshot": 100000,
      "waterAmount": 200000,
      "internetOccupantsCount": 2,
      "internetPriceSnapshot": 50000,
      "internetAmount": 100000,
      "wastePriceSnapshot": 20000,
      "wasteAmount": 20000,
      "vehicleCountSnapshot": 2,
      "parkingPriceSnapshot": 100000,
      "parkingAmount": 200000,
      "extraFeesAmount": 50000
    },
    "extraFees": [
      {
        "id": "01936a75-0001-7000-8000-000000000001",
        "feeName": "Làm thêm 01 thẻ từ ra vào cổng",
        "amount": 50000,
        "description": "Cấp ngày 15/11/2026 theo yêu cầu phòng A102"
      }
    ],
    "totalAmount": 3350000,
    "paymentMethod": null,
    "paidAt": null
  }
  ```
- **Error Cases:** `403 Forbidden`; `404 Not Found` (bao gồm trường hợp `TENANT` truy cập `id` của hóa đơn đang ở trạng thái `DRAFT`).

### 7.2. `POST /api/invoices/generate-monthly` — Tự động Sinh Hóa đơn Hàng loạt (`FR-19`, `FR-21`, `BR-07`, `NFR-02`)
- **Allowed Roles & Scope:** Chỉ **`OWNER`** (dùng chung Application Service với Background Cronjob kích hoạt tự động lúc `00:00` ngày `28` hàng tháng theo `BR-07`).
- **Request JSON:** `{ "billingMonth": "2026-11", "buildingId": null }` (`buildingId = null` sẽ chạy cho cả 3 dãy / tối đa 64 phòng trong `< 30 giây` – `NFR-02`).
- **Response `data` (`200 OK`):**
  ```json
  {
    "billingMonth": "2026-11",
    "generatedCount": 57,
    "skippedExistingCount": 0,
    "missingElectricityReadingRooms": [],
    "executionTimeMs": 420
  }
  ```
- **Error Cases:** `400 Bad Request` (còn phòng đang thuê chưa chốt chỉ số điện kỳ `billingMonth` – trả danh sách mã phòng thiếu chỉ số để nhắc Manager nhập bổ sung); `403 Forbidden`.

### 7.3. `POST / PUT / DELETE /api/invoices/{id}/extra-fees` — Quản lý Phụ thu / Giảm trừ Nháp (`FR-23`, `NFR-11`)
- **Endpoints:** `POST /api/invoices/{id}/extra-fees`, `PUT /api/invoices/{id}/extra-fees/{feeId}`, `DELETE /api/invoices/{id}/extra-fees/{feeId}`
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`**; chỉ cho phép khi `Invoices.Status == 'DRAFT'`, tự động tính lại `ExtraFeesAmount`, `TotalAmount` và ghi nhận `AuditLogs`).
- **Request JSON (`POST` / `PUT`):**
  ```json
  {
    "feeName": "Làm thêm 01 thẻ từ ra vào cổng",
    "amount": 50000,
    "description": "Cấp ngày 15/11/2026"
  }
  ```
- **Response `data` (`200 OK` / `201 Created`):** Danh sách `extraFees` mới nhất kèm `extraFeesAmount` và `totalAmount` sau khi cập nhật.
- **Error Cases:** `400 Bad Request` (`amount == 0`, kết quả `totalAmount < 0`, hoặc hóa đơn đã chuyển sang `SENT` / `PAID` / `OVERDUE` vi phạm `FR-23`); `403 Forbidden`.

### 7.4. `POST /api/invoices/{id}/send` & `POST /api/invoices/send-batch` — Phát hành Hóa đơn (`FR-24`, `FR-37`)
- **Allowed Roles & Scope:** `OWNER`, `MANAGER` (**Scope `BR-14`**).
- **Request JSON (`send-batch`):** `{ "billingMonth": "2026-11", "buildingId": "01936a20-aaaa-7000-8000-000000000001" }`
- **Response `data` (`200 OK`):** Chuyển `Status: DRAFT -> SENT`, tạo bản ghi `Notifications` (`Type = 'INVOICE'`) và đẩy hàng đợi gửi Email qua `Resend` (`{ "sentCount": 22 }`).
- **Error Cases:** `400 Bad Request` (hóa đơn không ở trạng thái `DRAFT`); `403 Forbidden`.

### 7.5. `GET /api/invoices/{id}/qr` — Sinh Mã Thanh toán Động SePay VietQR (`FR-25`, `CR-01`, `NFR-07`)
- **Allowed Roles & Scope:** `TENANT` chính chủ, `MANAGER` đúng dãy, `OWNER` (phục vụ màn hình `08_tenant_sepay_vietqr.png` hoàn tất trong $\le 3$ chạm).
- **Response `data` (`200 OK`):**
  ```json
  {
    "invoiceId": "01936a70-a102-7000-8000-000000000102",
    "invoiceCode": "HD202611A102",
    "status": "SENT",
    "totalAmount": 3350000,
    "bankCode": "MBBank",
    "bankName": "Ngân hàng TMCP Quân Đội (MB Bank)",
    "accountNumber": "0909123456888",
    "accountHolder": "NGUYEN THI LAN",
    "transferContent": "HD202611A102",
    "qrImageUrl": "https://qr.sepay.vn/img?acc=0909123456888&bank=MBBank&amount=3350000&des=HD202611A102&template=compact",
    "paidAt": null
  }
  ```
- **Error Cases:** `400 Bad Request` (hóa đơn đang ở `DRAFT` hoặc `CANCELLED`); `403 Forbidden`; `404 Not Found`.

### 7.6. `POST /api/invoices/{id}/mark-cash-paid` & `GET /api/invoices/{id}/pdf` — Thu Tiền mặt & Xuất PDF (`FR-25`, `FR-29`, `NFR-11`)
- **Allowed Roles & Scope:**
  - `POST mark-cash-paid`: `OWNER`, `MANAGER` (**Scope `BR-14`**) — nhận `{ "note": "Thu tiền mặt trực tiếp tại phòng A102" }`, tạo `PaymentTransactions` (`PaymentMethod = 'CASH'`), chuyển `Invoices.Status = 'PAID'`, ghi `PaidAt` & `AuditLogs`, gửi biên lai In-app/Email.
  - `GET pdf`: `OWNER`, `MANAGER` (**Scope `BR-14`**), `TENANT` chính chủ — trả luồng nhị phân `Content-Type: application/pdf` (`Content-Disposition: inline; filename="HoaDon_HD202611A102.pdf"`).
- **Error Cases:** `400 Bad Request` (hóa đơn đã `PAID` từ trước); `403 Forbidden`; `404 Not Found`.

### 7.7. `POST /api/webhooks/sepay` — Endpoint Đối soát Tự động SePay Webhook (`FR-26`, `CR-01`)
- **Allowed Roles & Bảo mật:** Không dùng JWT; bắt buộc kiểm tra Header **`Authorization: Apikey <SEPAY_WEBHOOK_SECRET>`** bằng phép so sánh hằng thời gian (`CryptographicOperations.FixedTimeEquals`).
- **Request JSON (Chuẩn Payload thực tế từ SePay Gateway):**
  ```json
  {
    "id": 9274815,
    "gateway": "MBBank",
    "transactionDate": "2026-12-02 20:15:30",
    "accountNumber": "0909123456888",
    "code": "HD202611A102",
    "content": "NGUYEN VAN MINH chuyen khoan HD202611A102",
    "transferType": "in",
    "transferAmount": 3350000,
    "accumulated": 128500000,
    "subAccount": null,
    "referenceCode": "FT263368912345",
    "description": ""
  }
  ```
- **Quy trình Xử lý Bất biến (`Idempotent Reconciliation`):**
  1. Nếu thiếu hoặc sai `Apikey` $\rightarrow$ trả `401 Unauthorized`.
  2. Bỏ qua nếu `transferType != "in"` (trả `200 OK` `{ "success": true, "ignored": true }`).
  3. Kiểm tra `ExternalTransactionId = id.ToString()` trong `PaymentTransactions`: nếu đã tồn tại $\rightarrow$ trả ngay `200 OK` `{ "success": true, "duplicate": true }` (không cộng tiền lặp khi SePay retry).
  4. Dùng Regex `HD\d{6}[A-Z0-9]+` trích xuất `InvoiceCode` từ `code` hoặc `content`. Nếu tìm thấy hóa đơn (`SENT` hoặc `OVERDUE`) và `transferAmount >= invoice.TotalAmount`: lưu `PaymentTransactions` (kèm nguyên bản `GatewayResponsePayload` dạng `jsonb`), đổi `Invoices.Status = 'PAID'`, `PaymentMethod = 'SEPAY_VIETQR'`, `PaidAt`, ghi `AuditLogs` (`PerformedByUserId = null`) và bắn thông báo + Email xác nhận tức thì cho Tenant & Owner.
- **Response JSON (`200 OK` — theo đúng hợp đồng phản hồi của SePay):**
  ```json
  {
    "success": true
  }
  ```
- **Error Cases:** `401 Unauthorized` (sai `Apikey`); các trường hợp không khớp mã hóa đơn hoặc chuyển thiếu tiền vẫn lưu log đối soát và trả `200 OK` để SePay không retry vô hạn, đồng thời bắn cảnh báo cho `OWNER`.

---

## 8. Nhóm 7: Sự cố Bảo trì & Hệ thống Thông báo (`/api/tickets`, `/api/notifications`)

### 8.1. `GET /api/tickets`, `GET /api/tickets/{id}` & `POST /api/tickets` — Báo cáo & Tra cứu Sự cố (`FR-30`, `FR-32`)
- **Allowed Roles & Scope:**
  - `GET`: `OWNER` (3 dãy), `MANAGER` (**Scope `BR-14`**), `TENANT` (chỉ ticket do mình gửi). Hỗ trợ lọc `?buildingId=...&status=NEW&severity=HIGH&page=1&pageSize=20`.
  - `POST`: `TENANT` (tự động lấy `RoomId` từ hợp đồng `ACTIVE` hiện tại của khách thuê — màn hình `09_tenant_ticket_rating.png`).
- **Request (`POST /api/tickets` – `multipart/form-data`):**
  - `title` (`string`, bắt buộc): `"Rò rỉ nước dưới bồn rửa mặt"`
  - `severity` (`LOW | MEDIUM | HIGH | URGENT`): `"HIGH"`
  - `description` (`string`, bắt buộc): `"Nước chảy rỉ liên tục dưới ống xả, em có ở phòng sau 17h30."`
  - `images` (`File[]`, tùy chọn, **tối đa `3` ảnh** `JPG/PNG <= 5MB/ảnh` lưu vào `ImageKey1..3`).
- **Response `data` (`201 Created` / `GET {id}`):** Thông tin ticket (`id`, `ticketCode`: `"TK-202612-004"`, `roomNumber`, `buildingName`, `title`, `description`, `severity`, `status`: `"NEW"`, `imageSignedUrls[]`, `rating`, `ratingComment`, `comments[]`, `createdAt`, `resolvedAt`).
- **Error Cases:** `400 Bad Request` (đính kèm `> 3` ảnh hoặc khách thuê chưa có hợp đồng `ACTIVE`); `403 Forbidden`.

### 8.2. `PATCH /api/tickets/{id}/status`, `POST /api/tickets/{id}/comments` & `POST /api/tickets/{id}/rating` — Xử lý, Bình luận & Chấm Sao (`FR-31`, `FR-33`, `FR-34`, `FR-35`)
- **Endpoints & Allowed Roles:**
  1. `PATCH /api/tickets/{id}/status`: `OWNER`, `MANAGER` (**Scope `BR-14`**) — Request `{ "status": "IN_PROGRESS" | "RESOLVED" | "CLOSED" }` $\rightarrow$ cập nhật trạng thái, gán `ResolvedAt` và bắn thông báo + Email cho `TENANT` (`FR-35`).
  2. `POST /api/tickets/{id}/comments`: `OWNER`, `MANAGER` (**Scope `BR-14`**), `TENANT` chính chủ — Request `{ "content": "Anh quản lý đã hẹn thợ điện nước 18h00 ghé xử lý nhé." }` $\rightarrow$ trả `201 Created` bản ghi `TicketComment` và thông báo đối phương.
  3. `POST /api/tickets/{id}/rating`: Chỉ **`TENANT` chính chủ** và **bắt buộc `Tickets.Status == 'CLOSED'`** (`FR-34`) — Request:
     ```json
     {
       "rating": 5,
       "ratingComment": "Anh quản lý hỗ trợ sửa rất nhanh và sạch sẽ!"
     }
     ```
- **Response `data` (`200 OK` / `201 Created`):** Trạng thái ticket / bình luận / điểm đánh giá vừa lưu.
- **Error Cases:** `400 Bad Request` (`rating` ngoài khoảng `1..5`, chấm điểm khi ticket chưa `CLOSED`, hoặc đánh giá lặp lần 2); `403 Forbidden`.

### 8.3. `GET /api/notifications`, `PATCH .../read`, `PATCH .../read-all` & `POST .../broadcast` — Thông báo In-App & Thông báo Chung Dãy (`FR-36`, `FR-38`)
- **Endpoints & Allowed Roles:**
  1. `GET /api/notifications?unreadOnly=false&page=1&pageSize=20`: `OWNER`, `MANAGER`, `TENANT` (chỉ lấy `Notifications.UserId == CurrentUserId` trên Index `idx_notifications_user_read` — màn hình `07_tenant_home.png`).
     - **Response `data` (`200 OK`):**
       ```json
       {
         "unreadCount": 2,
         "page": {
           "items": [
             {
               "id": "01936a90-0001-7000-8000-000000000001",
               "title": "Hóa đơn tháng 11/2026 phòng A102",
               "content": "Hóa đơn HD202611A102 (3.350.000₫) đã phát hành. Hạn thanh toán: 05/12/2026.",
               "type": "INVOICE",
               "isRead": false,
               "createdAt": "2026-11-28T07:00:05+07:00"
             }
           ],
           "pageNumber": 1,
           "pageSize": 20,
           "totalCount": 5,
           "totalPages": 1,
           "hasPreviousPage": false,
           "hasNextPage": false
         }
       }
       ```
  2. `PATCH /api/notifications/{id}/read` & `PATCH /api/notifications/read-all`: `OWNER`, `MANAGER`, `TENANT` — đánh dấu đã đọc và trả về `{ "unreadCount": 0 }`.
  3. `POST /api/notifications/broadcast`: Chỉ **`OWNER`** (`FR-38`) — Request `{ "buildingId": "01936a20-aaaa-7000-8000-000000000001", "title": "Lịch vệ sinh bể nước định kỳ Dãy A", "content": "...", "sendEmail": true }` $\rightarrow$ Bulk Insert `Notifications` + gửi Email tới toàn bộ khách đang thuê tại dãy được chọn (`{ "recipientCount": 22 }`).
- **Error Cases:** `403 Forbidden` (không phải `OWNER` khi gọi `broadcast`); `404 Not Found`.

---

## 9. Nhóm 8: Dashboard Tổng quan & Báo cáo Tài chính (`/api/dashboard`, `/api/reports`)

### 9.1. `GET /api/dashboard/summary` — Tổng quan 4 Thẻ KPI & Việc Cần Xử lý Ngay (`FR-39`, `NFR-01`)
- **Allowed Roles & Scope:** Chỉ **`OWNER`** (`MANAGER` gọi trả `403 Forbidden` — phục vụ màn hình `02_owner_dashboard.png` trong **1 HTTP Request duy nhất `< 3 giây`**).
- **Query Params:** `?buildingId=<uuid_optional>&billingMonth=2026-11`
- **Response `data` (`200 OK`):**
  ```json
  {
    "billingMonth": "2026-11",
    "kpis": {
      "totalRooms": 64,
      "occupiedRooms": 61,
      "occupancyRatePercent": 95.3,
      "monthlyCollectedRevenue": 148500000,
      "monthlyExpectedRevenue": 156200000,
      "overdueInvoicesCount": 3,
      "overdueTotalAmount": 8950000,
      "openTicketsCount": 4,
      "urgentTicketsCount": 1
    },
    "expiringContractsIn30DaysCount": 2,
    "pendingViewingRequestsCount": 3
  }
  ```
- **Error Cases:** `403 Forbidden` (vai trò khác `OWNER`).

### 9.2. `GET /api/reports/revenue` & `GET /api/reports/occupancy` — Biểu đồ Doanh thu 12 Tháng & Tỷ lệ Lấp đầy (`FR-40`, `FR-42`)
- **Allowed Roles & Scope:** Chỉ **`OWNER`**.
- **Query Params:**
  - `GET /api/reports/revenue?months=12&buildingId=<uuid_optional>`
  - `GET /api/reports/occupancy?months=12`
- **Response `data` (`GET /api/reports/revenue` – `200 OK` cho `Recharts` BarChart):**
  ```json
  {
    "currency": "VND",
    "totalCollected12Months": 1715000000,
    "series": [
      { "billingMonth": "2025-12", "paidAmount": 139000000, "overdueAmount": 0, "paidCount": 58 },
      { "billingMonth": "2026-11", "paidAmount": 148500000, "overdueAmount": 7700000, "paidCount": 59 }
    ]
  }
  ```
- **Error Cases:** `403 Forbidden`.

### 9.3. `GET /api/reports/overdue-debts` — Báo cáo Công nợ Hóa đơn Quá hạn (`FR-41`, `BR-08`, `BR-09`, `BR-14`)
- **Allowed Roles & Scope:** `OWNER` (lọc cả 3 dãy hoặc từng dãy), `MANAGER` (**Scope `BR-14`:** khóa cứng chỉ trả các hóa đơn `OVERDUE` thuộc dãy mình phụ trách — màn hình `06_invoice_detail_debt.png`).
- **Response `data` (`200 OK` — sắp xếp theo `overdueDays` giảm dần):**
  ```json
  {
    "totalOverdueCount": 2,
    "totalOverdueAmount": 6150000,
    "items": [
      {
        "invoiceId": "01936a70-a108-7000-8000-000000000108",
        "invoiceCode": "HD202610A108",
        "billingMonth": "2026-10",
        "buildingName": "Dãy A - Khu ĐHQG",
        "roomNumber": "A108",
        "tenantName": "Đỗ Minh Tuấn",
        "tenantPhone": "0908776655",
        "dueDate": "2026-11-05",
        "overdueDays": 29,
        "totalAmount": 3100000
      }
    ]
  }
  ```
- **Error Cases:** `403 Forbidden` (`TENANT` hoặc `MANAGER` truyền `buildingId` dãy khác).

### 9.4. `GET /api/reports/export-excel` — Kết xuất Báo cáo Tài chính & Công nợ ra `.xlsx` (`FR-43`)
- **Allowed Roles & Scope:** Chỉ **`OWNER`**.
- **Query Params:** `?reportType=revenue|overdue-debts|occupancy&fromMonth=2026-01&toMonth=2026-11&buildingId=<uuid_optional>`
- **Response (`200 OK`):** Binary File Stream `Content-Type: application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`, `Content-Disposition: attachment; filename="MBHMS_BaoCao_202611.xlsx"`.
- **Error Cases:** `400 Bad Request` (`reportType` không hợp lệ hoặc `fromMonth > toMonth`); `403 Forbidden`.

---

## 10. Ma trận Kiểm duyệt Chéo (`11 Mockup Hi-Fi` ↔ `API` ↔ `DB`) & Ghi chú Hạ tầng

### 10.1. Bảng Đối chiếu Đảm bảo `0` Thiếu Trường Dữ liệu cho 11 Màn hình Hi-Fi (`CP-03`)

| STT | Màn hình Mockup Hi-Fi (`CP-03`) | Danh sách RESTful API Endpoints Cung cấp Dữ liệu | Bảng Vật lý Đọc/Ghi (`03_data_dictionary.md`) |
| :---: | :--- | :--- | :--- |
| `01` | `01_login.png` | `POST /api/auth/login`, `POST /api/auth/forgot-password`, `POST /api/auth/reset-password` | `Users`, `Buildings` |
| `02` | `02_owner_dashboard.png` | `GET /api/dashboard/summary`, `GET /api/reports/revenue`, `GET /api/notifications` | `Rooms`, `Invoices`, `Tickets`, `Contracts`, `Notifications` |
| `03` | `03_room_grid.png` | `GET /api/buildings`, `GET /api/rooms/grid`, `PATCH /api/viewing-requests/{id}/status` | `Buildings`, `Rooms`, `Contracts`, `ViewingRequests` |
| `04` | `04_contract_detail_terminate.png` | `GET /api/contracts/{id}`, `GET /api/contracts/{id}/pdf-url`, `POST /api/contracts/{id}/terminate` | `Contracts`, `ContractMembers`, `Tenants`, `Rooms`, `AuditLogs` |
| `05` | `05_electricity_offline.png` | `GET /api/electricity-readings`, `POST /api/electricity-readings/sync-batch` | `ElectricityReadings`, `Rooms` (+ `Dexie.js` IndexedDB) |
| `06` | `06_invoice_detail_debt.png` | `GET /api/invoices/{id}`, `POST /api/invoices/{id}/extra-fees`, `POST /api/invoices/{id}/mark-cash-paid`, `GET /api/reports/overdue-debts` | `Invoices`, `InvoiceExtraFees`, `PaymentTransactions`, `AuditLogs` |
| `07` | `07_tenant_home.png` | `GET /api/invoices` (kỳ hiện tại), `GET /api/notifications`, `GET /api/contracts` | `Invoices`, `Notifications`, `Contracts` |
| `08` | `08_tenant_sepay_vietqr.png` | `GET /api/invoices/{id}/qr`, `POST /api/webhooks/sepay` (ngầm từ SePay) | `Invoices`, `PaymentTransactions`, `Notifications`, `AuditLogs` |
| `09` | `09_tenant_ticket_rating.png` | `POST /api/tickets`, `GET /api/tickets/{id}`, `POST /api/tickets/{id}/comments`, `POST /api/tickets/{id}/rating` | `Tickets`, `TicketComments`, `Notifications` |
| `10` | `10_guest_room_list.png` | `GET /api/public/rooms` | `Rooms`, `Buildings`, `RoomImages` |
| `11` | `11_guest_room_detail.png` | `GET /api/public/rooms/{id}`, `POST /api/public/viewing-requests` | `Rooms`, `RoomImages`, `ViewingRequests` |

### 10.2. Ghi chú Kỹ thuật Đồng bộ cho Giai đoạn Code Hạ tầng (Ngày 22 – Ngày 25 & Sprint 1)
1. **Ngày 22 (`EF Core Entities`):** Toàn bộ tên thuộc tính JSON `camelCase` trong tài liệu này ánh xạ 1:1 từ tên cột `PascalCase` của 16 bảng trong [03_data_dictionary.md](./03_data_dictionary.md).
2. **Ngày 23 (`EF Core Global Query Filters` – `BR-14`):** Các endpoint có nhãn **`Scope BR-14`** sẽ được bảo vệ kép: Middleware/Service kiểm tra `buildingId` đầu vào trả `403 Forbidden`, đồng thời `AppDbContext` lọc cứng theo `Buildings.ManagerId == CurrentUserId`.
3. **Ngày 24 (`SaveChangesInterceptor` – `NFR-11`):** Mọi lệnh `POST / PUT / DELETE` trên `/api/contracts/*` và `/api/invoices/*` (kể cả `mark-cash-paid` và `webhooks/sepay`) tự động chụp `OldValues`/`NewValues` vào `AuditLogs`.
4. **Chuẩn bị Sprint 1 (`GlobalExceptionHandler.cs` & `ApiResponse.cs`):** Bổ sung nhánh bắt `ConflictException -> StatusCodes.Status409Conflict` vào `GlobalExceptionHandler.cs` và đồng bộ `ApiResponse.Timestamp` lấy giờ từ `IDateTimeProvider` (`+07:00` `Asia/Ho_Chi_Minh`).

### 10.3. Ma trận Bao phủ Đầy đủ `FR-01` đến `FR-48` & `UC-02` sang RESTful API / Background Worker

| Mã Yêu Cầu | RESTful API Endpoint / Tác Vụ Hệ Thống Đáp Ứng | Allowed Roles & Scope |
| :---: | :--- | :--- |
| **FR-01** | `GET / POST / PUT / DELETE /api/buildings` | `OWNER` (`GET` mở cho `MANAGER` theo `BR-14`) |
| **FR-02, FR-03, FR-04** | `GET / POST / PUT / DELETE /api/rooms` | `OWNER`, `MANAGER` *(Scope `BR-14`)* |
| **FR-05** | `GET /api/rooms/grid` | `OWNER`, `MANAGER` *(Scope `BR-14`)* |
| **FR-06** | `POST / DELETE /api/rooms/{id}/images`, `GET /api/public/rooms/{id}` | `OWNER`, `MANAGER` *(Scope `BR-14`)*, `PUBLIC` (`GET`) |
| **UC-02** | `GET /api/public/rooms`, `POST /api/public/viewing-requests`, `PATCH /api/viewing-requests/{id}/status` | `PUBLIC` (đặt lịch), `OWNER`/`MANAGER` *(duyệt lịch `BR-14`)* |
| **FR-07** | `GET / POST / PUT /api/tenants`, `POST /api/tenants/{id}/id-card`, `GET /api/tenants/{id}/id-card-url` | `OWNER`, `MANAGER` *(Scope `BR-14`, Signed URL `NFR-06`)* |
| **FR-08, FR-12** | `POST /api/contracts` *(tự chuyển `Rooms.Status = 'OCCUPIED'`)* | `OWNER`, `MANAGER` *(Scope `BR-14`)* |
| **FR-09, FR-14** | `GET /api/contracts/{id}`, `POST /api/contracts/{id}/upload-pdf`, `GET /api/contracts/{id}/pdf-url` | `OWNER`, `MANAGER` *(Scope `BR-14`)*, `TENANT` *(chỉ đọc HĐ mình)* |
| **FR-10** | `POST /api/contracts/{id}/renew` | `OWNER`, `MANAGER` *(Scope `BR-14`)* |
| **FR-11** | `POST /api/contracts/{id}/terminate` | `OWNER`, `MANAGER` *(Scope `BR-14`)* |
| **FR-13** | Background Job hàng ngày quét `Contracts.EndDate - 30d` $\rightarrow$ hiển thị qua `GET /api/notifications` & `GET /api/dashboard/summary` | Hệ thống (`OWNER`, `MANAGER`, `TENANT` nhận tin) |
| **FR-15, FR-16, FR-17** | `GET / POST /api/electricity-readings` *(tự tính `usageKwh` & cảnh báo `isAbnormal > 200%`)* | `OWNER`, `MANAGER` *(Scope `BR-14`)* |
| **FR-18** | `POST /api/electricity-readings/sync-batch` *(Idempotent qua `clientSyncId`)* | `OWNER`, `MANAGER` *(Scope `BR-14`, `NFR-09`)* |
| **FR-19, FR-21, FR-22** | `POST /api/invoices/generate-monthly` + Cronjob `00:00` ngày `28` + `GET /api/invoices/{id}` | `OWNER` / Hệ thống (`GET` mở cho `MANAGER`, `TENANT`) |
| **FR-20** | `GET /api/rooms/{id}/electricity-history` | `OWNER`, `MANAGER` *(Scope `BR-14`)*, `TENANT` *(phòng mình)* |
| **FR-23** | `POST / PUT / DELETE /api/invoices/{id}/extra-fees` *(chỉ khi `DRAFT`)* | `OWNER`, `MANAGER` *(Scope `BR-14`)* |
| **FR-24** | `POST /api/invoices/{id}/send`, `POST /api/invoices/send-batch` | `OWNER`, `MANAGER` *(Scope `BR-14`)* |
| **FR-25** | `GET /api/invoices/{id}/qr` *(SePay VietQR)* & `POST /api/invoices/{id}/mark-cash-paid` | `TENANT` (quét QR), `OWNER`/`MANAGER` (xác nhận tiền mặt) |
| **FR-26** | `POST /api/webhooks/sepay` *(Header `Authorization: Apikey`, chống trùng `ExternalTransactionId`)* | `SEPAY_WEBHOOK` (`CR-01`) |
| **FR-27, FR-28** | `GET /api/invoices` + Background Job sau `23:59` ngày `05` tự chuyển `OVERDUE` | Hệ thống, `OWNER`, `MANAGER`, `TENANT` |
| **FR-29** | `GET /api/invoices/{id}/pdf` | `OWNER`, `MANAGER` *(Scope `BR-14`)*, `TENANT` *(HĐ mình)* |
| **FR-30, FR-31, FR-32** | `POST /api/tickets`, `GET /api/tickets`, `PATCH /api/tickets/{id}/status` | `TENANT` (tạo), `OWNER`/`MANAGER` *(lọc & đổi trạng thái `BR-14`)* |
| **FR-33, FR-35** | `POST /api/tickets/{id}/comments` + bắn thông báo tự động qua `Notifications` & `Resend` | `OWNER`, `MANAGER` *(Scope `BR-14`)*, `TENANT` *(ticket mình)* |
| **FR-34** | `POST /api/tickets/{id}/rating` *(1–5 sao khi `CLOSED`)* | `TENANT` *(chính chủ)* |
| **FR-36, FR-37** | `GET /api/notifications`, `PATCH /api/notifications/{id}/read`, `PATCH /api/notifications/read-all` + Email Worker | `OWNER`, `MANAGER`, `TENANT` |
| **FR-38** | `POST /api/notifications/broadcast` | `OWNER` |
| **FR-39** | `GET /api/dashboard/summary` | `OWNER` |
| **FR-40, FR-42, FR-43** | `GET /api/reports/revenue`, `GET /api/reports/occupancy`, `GET /api/reports/export-excel` | `OWNER` |
| **FR-41** | `GET /api/reports/overdue-debts` | `OWNER`, `MANAGER` *(Scope `BR-14`)* |
| **FR-44** | `POST /api/users/tenants`, `POST /api/auth/activate` | `OWNER`/`MANAGER` *(cấp TK)*, `PUBLIC` *(kích hoạt)* |
| **FR-45, FR-46** | `POST /api/auth/login`, `POST /api/auth/forgot-password`, `POST /api/auth/reset-password` | `PUBLIC` |
| **FR-47** | `GET / POST / PUT /api/users/managers` | `OWNER` |
| **FR-48** | `GET / PUT /api/users/me`, `PUT /api/users/me/password` | `OWNER`, `MANAGER`, `TENANT` |
