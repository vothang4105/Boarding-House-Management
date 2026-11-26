# MBHMS - ĐẶC TẢ USE CASE: CỤM NHÀ, PHÒNG, KHÁCH THUÊ & HỢP ĐỒNG (UC-01 ĐẾN UC-05)

> **Dự án:** Mini Boarding House Management System (MBHMS)  
> **Tài liệu nguồn:** `docs/requirements/SRS.md`, `docs/diagrams/erd.dbml` (CP-01 Approved), `docs/planning/daily-plans/DAY-012.md`  
> **Quy chuẩn đặc tả:** Chuẩn UML 2.5 & Thiết kế kiểm thử phần mềm (Testing-Oriented Use Case Specification)  
> **Ngày lập:** 2026-11-22  

---

## MỤC LỤC
- [UC-01: Quản lý Dãy trọ, Phòng & Sơ đồ phòng Grid](#uc-01--quản-lý-dãy-trọ-phòng--sơ-đồ-phòng-grid)
- [UC-02: Đăng ký & Xử lý Đơn xem phòng trống](#uc-02--đăng-ký--xử-lý-đơn-xem-phòng-trống)
- [UC-03: Tạo Hồ sơ Khách thuê & Ký Hợp đồng Mới](#uc-03--tạo-hồ-sơ-khách-thuê--ký-hợp-đồng-mới)
- [UC-04: Gia hạn Hợp đồng & Nhắc Hết hạn Tự động](#uc-04--gia-hạn-hợp-đồng--nhắc-hết-hạn-tự-động)
- [UC-05: Chấm dứt Hợp đồng Trước hạn & Xử lý Hoàn/Phạt Cọc](#uc-05--chấm-dứt-hợp-đồng-trước-hạn--xử-lý-hoànphạt-cọc)

---

## UC-01: Quản lý Dãy trọ, Phòng & Sơ đồ phòng Grid

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-01`
- **Tên Use Case:** Quản lý Dãy trọ, Phòng & Sơ đồ phòng Grid
- **Mức độ ưu tiên:** Must-have (`FR-01`, `FR-02`, `FR-03`, `FR-04`, `FR-05`), Should-have (`FR-06`)
- **Tác nhân chính (Primary Actor):**
  - **Owner (Chủ trọ):** Toàn quyền thêm, sửa, xóa Dãy trọ (Building) và cấu hình phòng trọ toàn hệ thống.
- **Tác nhân phụ (Secondary Actor):**
  - **Manager (Quản lý dãy):** Xem danh sách, cập nhật thông tin phòng, đổi trạng thái và tải ảnh phòng **chỉ trong phạm vi các dãy được gán phụ trách** (`Buildings.ManagerId == CurrentUserId`).
- **Điều kiện tiên quyết (Preconditions):**
  - Actor đã đăng nhập thành công vào hệ thống và sở hữu JWT Token hợp lệ với Role `OWNER` hoặc `MANAGER`.

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `Buildings`, `Rooms`, `RoomImages`, `Users`.
- **Ràng buộc khóa chính / khóa ngoại:**
  - `Rooms.BuildingId -> Buildings.Id`
  - `Buildings.ManagerId -> Users.Id` (Mỏ neo phân quyền `BR-14`)
  - `RoomImages.RoomId -> Rooms.Id`
- **Vòng đời trạng thái phòng (`Rooms.Status`):**
  - `EMPTY` (Phòng trống, sẵn sàng cho thuê)
  - `OCCUPIED` (Đang thuê - có hợp đồng hiệu lực)
  - `DEPOSITED` (Đã đặt cọc giữ chỗ)
  - `MAINTENANCE` (Đang bảo trì / sửa chữa hư hỏng)

### 3. Luồng sự kiện chính (Main Success Flow)
1. **Truy cập Sơ đồ:** Actor chọn menu "Quản lý Phòng" $\rightarrow$ Hệ thống điều hướng đến màn hình **Sơ đồ phòng dạng Grid** (`FR-05`).
2. **Tải dữ liệu:** Hệ thống truy vấn danh sách Dãy trọ và 64 Phòng trọ theo phạm vi quyền của Actor, hiển thị dạng ô lưới màu trực quan:
   - Xanh lá: `EMPTY` | Xanh dương: `OCCUPIED` | Vàng cam: `DEPOSITED` | Đỏ/Xám: `MAINTENANCE`.
   - Thời gian phản hồi trang $< 3$ giây cho toàn bộ 64 phòng (`NFR-01`) nhờ Composite Index `idx_rooms_building_status`.
3. **Xem chi tiết:** Actor nhấp vào một phòng $\rightarrow$ Hệ thống mở Drawer/Modal hiển thị: Số phòng, Dãy, Loại phòng (`SINGLE` 1 người, `DOUBLE` 2 người, `FAMILY` 4 người theo `BR-06`), Diện tích ($m^2$), Giá thuê cơ bản (VNĐ/tháng), Danh sách tối đa 5 ảnh phòng.
4. **Cập nhật thông tin:** Actor chỉnh sửa giá thuê hoặc tải lên ảnh phòng mới ($\le 5\text{MB}$/ảnh) $\rightarrow$ Nhấn "Lưu thay đổi".
5. **Lưu trữ ảnh:** Hệ thống tải ảnh trực tiếp lên Supabase Storage bucket `public-rooms`, lưu object key vào bảng `RoomImages`, cập nhật `Rooms.UpdatedAt` và phản hồi thông báo thành công.

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [ALT-01.1] Chủ trọ tạo mới Dãy trọ (Owner Only - FR-01)
- Owner nhấn "Thêm Dãy trọ" $\rightarrow$ Nhập Tên dãy (Dãy A, B, C), Địa chỉ, và chọn Quản lý phụ trách từ danh sách Users có `Role = MANAGER`.
- Hệ thống lưu bản ghi `Buildings` mới với `ManagerId` được gán (`BR-14`).

#### [EXC-01.1] Quản lý dãy truy cập trái phép dãy khác (Violation BR-14, NFR-05)
- **Điều kiện kích hoạt:** Manager thuộc Dãy A cố tình gọi API lấy danh sách hoặc cập nhật phòng thuộc Dãy B (`GET /api/buildings/{blockB_id}/rooms` hoặc `PUT /api/rooms/{roomB_id}`).
- **Xử lý hệ thống:** EF Core Global Query Filter hoặc Permission Middleware phát hiện `Buildings.ManagerId != CurrentUserId` $\rightarrow$ Chặn đứng yêu cầu, ghi log cảnh báo bảo mật và trả về mã lỗi **`403 Forbidden`** kèm thông điệp: `"Bạn không có quyền quản lý dãy trọ này"`.

#### [EXC-01.2] Tải ảnh phòng vượt quá số lượng hoặc dung lượng cho phép (FR-06)
- **Điều kiện kích hoạt:** Actor tải lên ảnh thứ 6 cho một phòng hoặc file có kích thước $> 5\text{MB}$.
- **Xử lý hệ thống:** 
  - Client-side: Hiển thị cảnh báo lỗi và ngăn submit.
  - Server-side: Trả về **`400 Bad Request`** kèm mã lỗi `ROOM_IMAGE_LIMIT_EXCEEDED` hoặc `FILE_SIZE_EXCEEDED`.

#### [TEST-01] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **Component Test:** Render đúng màu sắc 4 trạng thái phòng trên Viewport Mobile $360\text{px}$ và Desktop.
- **Integration Test:** Kiểm tra ràng buộc Cascade Delete khi xóa `RoomImage` và chặn xóa `Building` khi còn phòng.
- **Security Test:** Gửi request mang Token của Manager A thao tác trên Room ID của Manager B $\rightarrow$ Bắt buộc nhận `403 Forbidden`.

---

## UC-02: Đăng ký & Xử lý Đơn xem phòng trống

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-02`
- **Tên Use Case:** Đăng ký & Xử lý Đơn xem phòng trống
- **Mức độ ưu tiên:** Should-have (Khách vãng lai & Tối ưu chuyển đổi thuê phòng)
- **Tác nhân chính (Primary Actor):**
  - **Guest (Khách vãng lai):** Sinh viên, người tìm trọ xem thông tin phòng trống và đặt lịch hẹn trực tuyến.
- **Tác nhân phụ (Secondary Actor):**
  - **Manager / Owner:** Tiếp nhận, xác nhận lịch hẹn, dẫn khách xem phòng và đóng đơn.
- **Điều kiện tiên quyết (Preconditions):**
  - Khách vãng lai có kết nối Internet; Phòng được chọn đang ở trạng thái `EMPTY`.

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `ViewingRequests`, `Rooms`, `Buildings`.
- **Ràng buộc khóa ngoại:** `ViewingRequests.RoomId -> Rooms.Id`.
- **Vòng đời 4 trạng thái đơn xem phòng (`ViewingRequests.Status`):**
  - `PENDING`: Đơn mới tạo từ Guest, chờ Ban quản lý xác nhận.
  - `CONFIRMED`: Quản lý đã liên hệ hẹn giờ xem phòng thành công.
  - `COMPLETED`: Khách đã đến xem phòng thực tế.
  - `CANCELLED`: Lịch hẹn bị hủy (bắt buộc lưu `CancelReason`).

### 3. Luồng sự kiện chính (Main Success Flow)
1. **Khách duyệt phòng:** Guest truy cập trang công khai `portal/rooms` trên điện thoại di động $\rightarrow$ Lọc danh sách phòng trống (`Status == EMPTY`).
2. **Điền biểu mẫu hẹn:** Guest chọn phòng mong muốn và nhấn "Đăng ký xem phòng" $\rightarrow$ Điền thông tin: Họ tên, Số điện thoại liên hệ, Email (tùy chọn), Khung giờ mong muốn đến xem (`PreferredTime`).
3. **Thao tác nhanh $\le 3$ chạm (`NFR-07`):** Guest nhấn "Gửi yêu cầu" $\rightarrow$ Hệ thống ghi bản ghi `ViewingRequests` với trạng thái `PENDING`.
4. **Tiếp nhận & Xác nhận:** Quản lý phụ trách dãy nhận thông báo $\rightarrow$ Gọi điện xác nhận với khách và bấm "Xác nhận lịch hẹn" trên hệ thống $\rightarrow$ Đơn chuyển sang `CONFIRMED`.
5. **Dẫn xem & Hoàn tất:** Đến giờ hẹn, Quản lý dẫn khách xem thực tế phòng $\rightarrow$ Bấm "Hoàn thành" $\rightarrow$ Đơn chuyển sang `COMPLETED`.

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [ALT-02.1] Hủy lịch hẹn xem phòng (`<<extend>>` UC02_Cancel)
- **Kịch bản 1 (Khách báo hủy):** Khách gọi báo bận không đến được $\rightarrow$ Quản lý mở đơn, chọn "Hủy lịch hẹn", chọn lý do từ danh sách hoặc nhập văn bản: *"Khách bận việc đột xuất"* $\rightarrow$ Lưu vào cột `CancelReason`, đơn chuyển sang `CANCELLED`.
- **Kịch bản 2 (Quản lý hủy vì phòng đã được cọc trước giờ hẹn):** Một khách khác đã đến ký hợp đồng hoặc đặt cọc giữ chỗ phòng này $\rightarrow$ Hệ thống tự động chuyển đơn sang `CANCELLED` với `CancelReason = "Phòng đã có khách đặt cọc giữ chỗ trước"`, đồng thời gửi email thông báo xin lỗi cho Guest.

#### [EXC-02.1] Số điện thoại khách không hợp lệ
- **Điều kiện kích hoạt:** Guest nhập SĐT không đủ 10 chữ số hoặc chứa ký tự đặc biệt.
- **Xử lý hệ thống:** Client validate Regex `^0[0-9]{9}$`, hiển thị thông báo: `"Vui lòng nhập số điện thoại Việt Nam hợp lệ gồm 10 chữ số"`.

#### [TEST-02] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **Usability Test:** Kiểm tra luồng đặt hẹn của Guest trên màn hình di động $360\text{px}$ đảm bảo không cần đăng nhập tài khoản và hoàn tất trong tối đa 3 lần chạm.
- **State Transition Test:** Kiểm tra không cho phép chuyển đơn từ `CANCELLED` ngược lại `COMPLETED`.

---

## UC-03: Tạo Hồ sơ Khách thuê & Ký Hợp đồng Mới

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-03`
- **Tên Use Case:** Tạo Hồ sơ Khách thuê & Ký Hợp đồng Mới
- **Mức độ ưu tiên:** Must-have (`FR-07`, `FR-08`, `FR-09`, `FR-12`)
- **Tác nhân chính (Primary Actor):**
  - **Owner / Manager:** Người soạn thảo hồ sơ và lập hợp đồng thuê phòng.
- **Tác nhân phụ (Secondary Actor):**
  - **Tenant (Khách thuê đại diện):** Cung cấp CCCD, ký hợp đồng giấy/số.
  - **System:** Tự động kích hoạt đổi trạng thái phòng sang `OCCUPIED`.
- **Điều kiện tiên quyết (Preconditions):**
  - Phòng được chọn phải đang ở trạng thái `EMPTY` hoặc `DEPOSITED` (`BR-10`).
  - Quản lý thực hiện phải là người phụ trách dãy chứa phòng đó (`BR-14`).

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `Tenants`, `Contracts`, `ContractMembers`, `Rooms`, `Users`.
- **Ràng buộc toàn vẹn & Khóa:**
  - `Tenants.IdentityNumber` (CCCD 12 số, khóa `UNIQUE` theo `BR-13`)
  - `Contracts.ContractCode` (Mã hợp đồng duy nhất, ví dụ: "HD-A101-202611")
  - `Contracts.RepresentativeTenantId -> Tenants.Id` (Đúng 1 người đại diện theo `BR-12`)
  - `Contracts.RoomId -> Rooms.Id`
- **Vòng đời trạng thái hợp đồng (`Contracts.Status`):**
  - `DRAFT` $\rightarrow$ `ACTIVE` $\rightarrow$ `EXPIRED` / `TERMINATED`.

### 3. Luồng sự kiện chính (Main Success Flow)
1. **Khởi tạo hợp đồng:** Quản lý chọn phòng trống trên Sơ đồ Grid $\rightarrow$ Nhấn "Lập hợp đồng thuê mới".
2. **Nhập thông tin người đại diện (`FR-07`):**
   - Quản lý nhập Họ tên, SĐT, Email, Ngày sinh, Số CCCD (12 số).
   - Tải lên ảnh 2 mặt CCCD $\rightarrow$ Hệ thống upload vào Supabase Private Storage `private-documents` và lưu object key vào `IdentityCardFrontKey`, `IdentityCardBackKey` (`NFR-06`).
3. **Khai báo thành viên lưu trú (`ContractMembers`):**
   - Quản lý nhập danh sách người ở cùng phòng (Họ tên, CCCD, Quan hệ).
   - Hệ thống kiểm tra điều kiện sức chứa: `Tổng số người = 1 (Đại diện) + Count(Thành viên) <= Room.MaxOccupants` (`BR-06`, `BR-10`).
4. **Thiết lập điều khoản hợp đồng (`FR-08`):**
   - Ngày bắt đầu thuê (`StartDate`), Ngày hết hạn (`EndDate`).
   - Giá thuê hàng tháng (`MonthlyRent` - mặc định lấy theo `Room.BasePrice`).
   - Tiền đặt cọc (`DepositAmount` - mặc định 1 tháng tiền phòng theo `BR-09`, có thể chỉnh sửa).
   - Khai báo số lượng xe máy gửi tại bãi (`VehicleCount` theo `BR-05`).
5. **Đính kèm tài liệu PDF hợp đồng đã ký (`FR-09`):**
   - Quản lý tải lên tệp PDF scan hợp đồng có chữ ký ($\le 10\text{MB}$) $\rightarrow$ Lưu vào Private Storage qua key `SignedPdfKey` (`NFR-06`).
6. **Kích hoạt hợp đồng (`<<include>>` Inc_Occupied - FR-12):**
   - Quản lý bấm "Kích hoạt hợp đồng".
   - Hệ thống thực thi Database Transaction:
     - Lưu bản ghi `Tenants`, `Contracts` (`Status = ACTIVE`), `ContractMembers`.
     - Tự động cập nhật `Rooms.Status = OCCUPIED` (`FR-12`).

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [EXC-03.1] Trùng lặp số CCCD trên hệ thống (Violation BR-13)
- **Điều kiện kích hoạt:** Quản lý nhập CCCD đã tồn tại trong bảng `Tenants`.
- **Xử lý hệ thống:** Hệ thống bắt lỗi `UniqueConstraintException`, không tạo hồ sơ mới mà hiển thị cảnh báo: *"Số CCCD này đã tồn tại trong hồ sơ của khách hàng [Họ tên]. Bạn có muốn tái sử dụng thông tin khách hàng này để lập hợp đồng mới?"*. Nếu chọn có, tự động điền thông tin cũ vào hợp đồng.

#### [EXC-03.2] Vượt quá sức chứa tối đa của phòng (Violation BR-06, BR-10)
- **Điều kiện kích hoạt:** Phòng Đơn (`SINGLE`, max 1 người) nhưng khai báo thêm 1 thành viên ở cùng (tổng 2 người).
- **Xử lý hệ thống:** Hệ thống chặn nút lưu, báo lỗi đỏ: *"Phòng Đơn chỉ cho phép tối đa 1 người ở. Vui lòng chọn loại phòng Đôi hoặc phòng Gia đình để tiếp tục"*.

#### [EXC-03.3] File scan PDF hợp đồng vượt quá 10MB (Violation NFR-06)
- **Điều kiện kích hoạt:** Quản lý tải file PDF hợp đồng có dung lượng $> 10\text{MB}$.
- **Xử lý hệ thống:** Client & Server chặn upload, hiển thị thông báo lỗi: *"Dung lượng file scan hợp đồng không được vượt quá 10MB theo quy định bảo mật"*.

#### [TEST-03] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **Database Transaction Test:** Kiểm thử giả lập lỗi mạng khi lưu hợp đồng; đảm bảo rollback 100%, không để xảy ra tình trạng hợp đồng chưa tạo nhưng phòng đã đổi sang `OCCUPIED`.
- **Security Storage Test:** Kiểm tra URL ảnh CCCD và file PDF không thể mở công khai bằng trình duyệt (phải có chữ ký token hợp lệ từ Backend qua Signed URL).

---

## UC-04: Gia hạn Hợp đồng & Nhắc Hết hạn Tự động

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-04`
- **Tên Use Case:** Gia hạn Hợp đồng & Nhắc Hết hạn Tự động
- **Mức độ ưu tiên:** Must-have (`FR-10`, `FR-13`, `FR-14`)
- **Tác nhân chính (Primary Actor):**
  - **System Scheduler (Tác nhân ngầm):** Quét ngày hết hạn hàng ngày.
  - **Owner / Manager:** Thỏa thuận và tạo hợp đồng gia hạn.
- **Tác nhân phụ (Secondary Actor):**
  - **Tenant:** Nhận thông báo nhắc hết hạn và xem hợp đồng (chỉ đọc).
- **Điều kiện tiên quyết (Preconditions):**
  - Hợp đồng hiện tại đang ở trạng thái `ACTIVE`.

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `Contracts`, `Notifications`, `Users`.
- **Ràng buộc liên kết chuỗi hợp đồng:**
  - `Contracts.PreviousContractId -> Contracts.Id` (Lưu vết chuỗi hợp đồng cha - con theo `FR-10`).

### 3. Luồng sự kiện chính (Main Success Flow)
1. **Hệ thống quét tự động (`<<include>>` Inc_Remind - FR-13):**
   - Đúng 06:00:00 hàng ngày, Background Worker chạy tác vụ kiểm tra: `EndDate - CurrentDate == 30 ngày`.
   - Hệ thống tự động tạo bản ghi `Notifications` (in-app) và gửi email qua Resend thông báo cho cả Quản lý và Khách thuê đại diện: *"Hợp đồng phòng [A101] sẽ hết hạn vào ngày [EndDate]. Vui lòng liên hệ quản lý để tiến hành gia hạn"*.
2. **Thỏa thuận gia hạn:** Quản lý trao đổi với khách thuê về kỳ hạn tiếp theo (6 tháng hoặc 12 tháng) và giá thuê mới nếu có điều chỉnh.
3. **Thực hiện gia hạn (`FR-10`):**
   - Quản lý mở chi tiết hợp đồng cũ $\rightarrow$ Nhấn nút "Gia hạn hợp đồng".
   - Hệ thống sao chép toàn bộ thông tin phòng, người đại diện, thành viên và tiền cọc sang form hợp đồng mới.
   - Quản lý cập nhật: Ngày bắt đầu mới ($= \text{EndDate cũ} + 1$), Ngày kết thúc mới, Giá thuê mới (nếu có).
4. **Liên kết chuỗi lịch sử:**
   - Hệ thống tạo hợp đồng mới với `PreviousContractId = Id của hợp đồng cũ`.
   - Hợp đồng cũ chuyển sang `EXPIRED` khi đến hạn; Hợp đồng mới chuyển sang `ACTIVE`.
5. **Khách tra cứu (`FR-14`):** Khách thuê đăng nhập hệ thống, truy cập màn hình "Hợp đồng của tôi", xem toàn bộ lịch sử các kỳ hợp đồng dạng chỉ đọc (Read-only).

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [ALT-04.1] Khách không có nhu cầu gia hạn tiếp
- Quản lý chọn "Khách không gia hạn" $\rightarrow$ Hệ thống ghi nhận trạng thái chờ thanh lý, hiển thị phòng trên danh sách sắp trống để chuẩn bị nhận đơn xem phòng từ khách mới.

#### [EXC-04.1] Khách thuê cố tình can thiệp chỉnh sửa hợp đồng (Violation NFR-05)
- Khách thuê gọi các API `PUT /api/contracts/{id}` hoặc `POST /api/contracts` $\rightarrow$ Backend kiểm tra Role không phải `OWNER`/`MANAGER` $\rightarrow$ Trả về **`403 Forbidden`**.

#### [TEST-04] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **Job Execution Test:** Chạy thử Cronjob quét hợp đồng hết hạn với dữ liệu mock có mốc 30 ngày, 29 ngày, 31 ngày $\rightarrow$ Chỉ gửi đúng bản ghi 30 ngày.
- **Traceability Test:** Truy vấn đệ quy theo `PreviousContractId` kiểm tra toàn vẹn chuỗi lịch sử thuê 3 năm liên tiếp của 1 khách hàng.

---

## UC-05: Chấm dứt Hợp đồng Trước hạn & Xử lý Hoàn/Phạt Cọc

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-05`
- **Tên Use Case:** Chấm dứt Hợp đồng Trước hạn & Xử lý Hoàn/Phạt Cọc
- **Mức độ ưu tiên:** Must-have (`FR-11`, `BR-11`, `NFR-11`)
- **Tác nhân chính (Primary Actor):**
  - **Owner / Manager:** Tiếp nhận và thực hiện thủ tục trả phòng, quyết toán tiền cọc.
- **Tác nhân phụ (Secondary Actor):**
  - **Tenant:** Người đề nghị chấm dứt hợp đồng.
- **Điều kiện tiên quyết (Preconditions):**
  - Hợp đồng đang ở trạng thái `ACTIVE`.
  - Toàn bộ hóa đơn tiền phòng/điện nước đến ngày hiện tại đã được thanh toán (`Status == PAID`).

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `Contracts`, `Rooms`, `AuditLogs`.
- **Trường dữ liệu quyết toán cọc:**
  - `Contracts.ActualEndDate` (Ngày trả phòng thực tế)
  - `Contracts.TerminationReason` (Lý do trả phòng)
  - `Contracts.RefundedDepositAmount` (Số tiền cọc thực tế hoàn trả sau khi trừ phạt)
- **Trạng thái đích:** `Contracts.Status = TERMINATED`, `Rooms.Status = EMPTY`.

### 3. Luồng sự kiện chính (Main Success Flow)
1. **Tiếp nhận yêu cầu:** Quản lý mở chi tiết hợp đồng $\rightarrow$ Nhấn nút "Chấm dứt hợp đồng trước hạn".
2. **Nhập thông tin thanh lý:** Quản lý nhập:
   - Ngày thông báo trả phòng (`NoticeDate`).
   - Ngày trả phòng thực tế (`ActualEndDate`).
   - Lý do chấm dứt hợp đồng (`TerminationReason` - ví dụ: Khách tốt nghiệp ra trường, chuyển công tác).
3. **Tự động tính tiền cọc (`<<include>>` Inc_Deposit - BR-11):**
   - Hệ thống tính khoảng cách thời gian: $\Delta_{\text{days}} = \text{ActualEndDate} - \text{NoticeDate}$.
   - **Trường hợp báo trước $\ge 30$ ngày:**
     - Hoàn cọc 100%: $\text{RefundedDepositAmount} = \text{DepositAmount}$. Tiền phạt vi phạm = 0đ.
   - **Trường hợp báo trước $< 30$ ngày:**
     - Phạt 50% tiền cọc vi phạm hợp đồng: $\text{RefundedDepositAmount} = \text{DepositAmount} \times 50\%$. Tiền phạt = $50\%$ tiền cọc.
4. **Xác nhận & Quyết toán:** Quản lý và Khách xác nhận số tiền cọc hoàn trả thực tế $\rightarrow$ Nhấn "Xác nhận chấm dứt hợp đồng".
5. **Cập nhật hệ thống:**
   - Cập nhật `Contracts`: `Status = TERMINATED`, lưu `RefundedDepositAmount`, `TerminationReason`.
   - Cập nhật `Rooms`: `Status = EMPTY` (đưa phòng trở lại danh sách phòng trống phục vụ khách mới).
6. **Ghi vết tự động (`<<include>>` Inc_Audit - NFR-11):**
   - Hệ thống tự động kích hoạt `SaveChangesInterceptor`, ghi một bản ghi vào bảng `AuditLogs` lưu toàn bộ JSON dữ liệu cũ (`OldValues`) và dữ liệu mới (`NewValues`) của hợp đồng.

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [EXC-05.1] Hợp đồng còn hóa đơn nợ chưa thanh toán
- **Điều kiện kích hoạt:** Phòng vẫn còn hóa đơn tiền điện/nước hoặc tiền phòng ở trạng thái `SENT` hoặc `OVERDUE`.
- **Xử lý hệ thống:** Hệ thống chặn thủ tục chấm dứt hợp đồng, hiển thị danh sách các hóa đơn nợ: *"Hợp đồng còn hóa đơn [Mã HĐ] chưa thanh toán. Vui lòng thanh toán hoặc cấn trừ tiền cọc trước khi hoàn tất thanh lý"*.

#### [TEST-05] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **Unit Test Thuật toán BR-11:**
  - Test case 1: Cọc 2.500.000đ, báo trước 30 ngày $\rightarrow$ Hoàn cọc chính xác 2.500.000đ.
  - Test case 2: Cọc 2.500.000đ, báo trước 15 ngày $\rightarrow$ Hoàn cọc chính xác 1.250.000đ.
  - Test case 3: Cọc 3.000.000đ, báo trước đúng 0 ngày $\rightarrow$ Hoàn cọc chính xác 1.500.000đ.
- **Audit Log Verification:** Truy vấn bảng `AuditLogs` sau khi chấm dứt HĐ, xác nhận `EntityName == "Contract"`, `Action == "UPDATE"` và trường `NewValues` chứa `Status: TERMINATED`.
