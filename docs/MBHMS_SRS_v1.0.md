# ĐẶC TẢ YÊU CẦU PHẦN MỀM — HỆ THỐNG QUẢN LÝ NHÀ TRỌ MINI (MBHMS)
# (Software Requirements Specification — Official Baseline v1.0)

> **Dự án:** Mini Boarding House Management System (`MBHMS`)  
> **Khách hàng:** Chị Nguyễn Thị Lan — Chủ nhà trọ cá nhân  
> **Lĩnh vực & Quy mô:** Cho thuê nhà trọ sinh viên · **3 dãy (`Dãy A`, `Dãy B`, `Dãy C`) · 64 phòng** · Khu Làng Đại học Thủ Đức, TP.HCM  
> **Mô hình thực hiện:** `1 Solo Developer` (kiêm nhiệm Business Analyst, UI/UX, Backend, Frontend & DevOps — Lộ trình 16 tuần / 80 ngày)  
> **Phiên bản Baseline:** `v1.0` (Đã hợp nhất phiếu thay đổi [CR-01](./CR-01_Change_Payment_Gateway_To_SePay.md) — Thanh toán SePay VietQR & Webhook)  
> **Ngày đóng băng tài liệu BA (`CP-04 Gate 1`):** `03/12/2026`  
> **Tài liệu liên kết trực tiếp:** [Tầm nhìn & RBAC](./02_vision_and_scope.md) · [Data Dictionary 16 bảng](./03_data_dictionary.md) · [Ma trận RTM](./requirements/RTM.md) · [Hệ thống Thiết kế](../DESIGN.md) · [Lộ trình 80 ngày](./planning/MASTER_PLAN.md)

---

## MỤC LỤC

1. [Tổng quan dự án](#1-tổng-quan-dự-án)
2. [Stakeholders, Vai trò Người dùng & Ma trận Phân quyền](#2-stakeholders-vai-trò-người-dùng--ma-trận-phân-quyền)
3. [Yêu cầu Chức năng (FR-01 đến FR-48 & Luồng Guest UC-02)](#3-yêu-cầu-chức-năng-fr-01-đến-fr-48--luồng-guest-uc-02)
4. [Quy tắc Nghiệp vụ Cố định (BR-01 đến BR-14)](#4-quy-tắc-nghiệp-vụ-cố-định-br-01-đến-br-14)
5. [Yêu cầu Phi chức năng (NFR-01 đến NFR-13)](#5-yêu-cầu-phi-chức-năng-nfr-01-đến-nfr-13)
6. [Ràng buộc Dự án & Kiến trúc Hệ thống](#6-ràng-buộc-dự-án--kiến-trúc-hệ-thống)
7. [Danh mục Sản phẩm Bàn giao (Deliverables) & Hồ sơ Thiết kế](#7-danh-mục-sản-phẩm-bàn-giao-deliverables--hồ-sơ-thiết-kế)
8. [Lộ trình Thực hiện 7 Giai đoạn (16 Tuần / 80 Ngày)](#8-lộ-trình-thực-hiện-7-giai-đoạn-16-tuần--80-ngày)
9. [Tiêu chí Nghiệm thu Sản phẩm MVP (Acceptance Criteria)](#9-tiêu-chí-nghiệm-thu-sản-phẩm-mvp-acceptance-criteria)
10. [Bảng Thuật ngữ (Glossary) & Nhật ký Phiên bản (Change Log)](#10-bảng-thuật-ngữ-glossary--nhật-ký-phiên-bản-change-log)

---

## 1. Tổng quan dự án

### 1.1. Bối cảnh vận hành thực tế
Chị Nguyễn Thị Lan hiện đang sở hữu và vận hành **3 dãy nhà trọ** (`Dãy A`, `Dãy B`, `Dãy C`) với tổng quy mô **64 phòng** cho thuê sinh viên tại khu vực **Làng Đại học Thủ Đức, TP.HCM**. Trước khi có hệ thống MBHMS, toàn bộ hoạt động quản lý được thực hiện thủ công rời rạc qua sổ tay ghi điện, bảng tính Excel tính tiền và tin nhắn Zalo cá nhân, dẫn tới 4 điểm nghẽn lớn:
1. **Tốn thời gian chốt sổ cuối tháng:** Phải mất tới `2 ngày` mỗi tháng để đi ghi điện 64 phòng, nhập lại vào Excel, cộng tay các khoản dịch vụ và nhắn tin từng phòng.
2. **Rủi ro sai số & tranh chấp:** Ghi nhầm chỉ số công tơ hoặc lệch nhân khẩu tính nước/internet dễ gây khiếu nại từ sinh viên và thất thoát doanh thu.
3. **Bỏ sót gia hạn hợp đồng & sự cố:** Không có cơ chế nhắc tự động trước hạn 30 ngày khiến phòng bị trống đột ngột; tin nhắn báo hỏng thiết bị trôi lẫn trong hội thoại cá nhân.
4. **Thiếu bức tranh tài chính tập trung:** Chủ trọ không có số liệu tức thời về tỷ lệ lấp đầy, doanh thu thực thu theo tháng hay danh sách công nợ quá hạn của từng dãy.

*(Chi tiết phân tích bài toán chuyển đổi số xem tại [02_vision_and_scope.md](./02_vision_and_scope.md)).*

### 1.2. Mục tiêu kinh doanh đo lường được (`BG-01` – `BG-05`)

| Mã | Mục tiêu kinh doanh | Chỉ số đo lường (KPI) | Hiện trạng thủ công | Mục tiêu đạt được với MBHMS |
| :---: | :--- | :--- | :---: | :---: |
| **BG-01** | Rút ngắn thời gian chốt tiền và phát hành hóa đơn cuối tháng | Thời gian hoàn tất cho toàn bộ 64 phòng | `2 ngày` | **`< 2 giờ`** (Cronjob sinh tự động `< 30s` + rà soát phụ thu) |
| **BG-02** | Giảm tỷ lệ phòng trống do quên gia hạn / thiếu chuẩn bị | Tỷ lệ phòng trống tại bất kỳ thời điểm nào | Không đo lường | **`< 5%`** ($\le 3/64$ phòng nhờ nhắc trước `30` ngày) |
| **BG-03** | Triệt tiêu tranh chấp do tính sai tiền điện, nước, dịch vụ | Số vụ khiếu nại sai số tính tiền mỗi tháng | `2–3 vụ/tháng` | **`0 vụ/tháng`** (Snapshot đơn giá & công thức tự động) |
| **BG-04** | Minh bạch hóa báo cáo doanh thu và công nợ cho chủ trọ | Báo cáo doanh thu tháng & lũy kế 12 tháng | Không có | **Real-time Dashboard** tải trong `< 3 giây` + Xuất `.xlsx` |
| **BG-05** | Số hóa an toàn toàn bộ hồ sơ định danh & hợp đồng thuê | Tỷ lệ hợp đồng và CCCD lưu trữ số hóa | `0%` (giấy tờ rời) | **`100%`** lưu trên Cloud Private Storage + Signed URL |

### 1.3. Ranh giới phạm vi dự án (`In-Scope` & `Out-of-Scope`)

| Trong phạm vi triển khai (`In-Scope`) | Ngoài phạm vi phiên bản `v1.0` (`Out-of-Scope`) |
| :--- | :--- |
| • **Web Application Responsive** tối ưu từ màn hình di động `360px` đến máy tính `1440px` (`NFR-08`).<br>• Phục vụ **3 nhóm tài khoản nội bộ** (`Owner`, `Manager`, `Tenant`) và **1 cổng công khai** (`Guest`).<br>• Quản lý trọn vòng đời: Dãy trọ, Phòng & Sơ đồ Grid 4 màu, Đơn xem phòng, Hồ sơ CCCD, Hợp đồng PDF, Chỉ số điện **Offline-First (`Dexie.js`)**, Hóa đơn tự động, Sự cố bảo trì & Đánh giá sao, Báo cáo doanh thu/công nợ.<br>• **Thanh toán trực tuyến qua SePay VietQR động & đối soát tự động tức thì qua SePay Webhook** kết hợp thu tiền mặt *(đã cập nhật theo [CR-01](./CR-01_Change_Payment_Gateway_To_SePay.md))*.<br>• Hệ thống thông báo đa kênh: **Hộp chuông In-app** + **Email tự động (`Resend` / `Mailtrap`)**. | • Ứng dụng di động gốc (Native iOS / Android App trên App Store / Google Play).<br>• Tích hợp phần cứng IoT đồng hồ điện/nước thông minh đọc từ xa hoặc camera an ninh.<br>• Tích hợp tin nhắn SMS thương hiệu, Zalo OA / ZNS hoặc Web Push Notification.<br>• Đa ngôn ngữ (phiên bản `v1.0` chỉ hỗ trợ chuẩn Tiếng Việt và tiền tệ `VNĐ`).<br>• Chia sẻ danh sách đen (Blacklist) liên nhà trọ, quản lý bán hàng tạp hóa hoặc bảng lương nhân sự.<br>• Tính lãi phạt chậm nộp hóa đơn tự động theo ngày (`BR-09`). |

---

## 2. Stakeholders, Vai trò Người dùng & Ma trận Phân quyền

### 2.1. Đặc tả 4 Nhóm Người dùng (`User Roles`)

| Vai trò (`Role`) | Giá trị DB (`Users.Role`) | Số lượng dự kiến | Thiết bị thao tác chính | Trách nhiệm & Quyền hạn cốt lõi |
| :--- | :---: | :---: | :---: | :--- |
| **Chủ trọ (`Owner`)** | `OWNER` | `1` | Điện thoại (`360px`) + Laptop (`1440px`) | Toàn quyền trên cả 3 dãy trọ (`64` phòng); quản lý danh mục dãy, bổ nhiệm & phân dãy cho Manager (`FR-47`), xem Dashboard 4 KPI & biểu đồ doanh thu 12 tháng (`FR-39`, `FR-40`), xuất báo cáo Excel (`FR-43`), gửi thông báo chung theo dãy (`FR-38`). |
| **Quản lý (`Manager`)** | `MANAGER` | `1–3` | Điện thoại (`360px`) | Vận hành trực tiếp **duy nhất dãy trọ được phân công** (`BR-14`): cập nhật phòng, duyệt lịch xem phòng, lập hồ sơ khách & hợp đồng, đi ghi chỉ số điện **Offline**, thêm phụ thu nháp, xác nhận thu tiền mặt, xử lý ticket sự cố và theo dõi công nợ quá hạn trong dãy của mình. **Không xem được doanh thu tổng hay dữ liệu dãy khác.** |
| **Khách thuê (`Tenant`)** | `TENANT` | `~64–100` | Điện thoại (`360px`) | Tra cứu hợp đồng chỉ đọc & tải bản PDF đã ký (`FR-14`), xem lịch sử điện 12 tháng của phòng (`FR-20`), nhận hóa đơn hàng tháng, quét mã **SePay VietQR** để thanh toán tự động (`FR-25`), gửi ticket báo hỏng kèm tối đa 3 ảnh & chấm `1–5` sao sau khi đóng (`FR-30`, `FR-34`). |
| **Khách vãng lai (`Guest`)** | *(Không tạo User)* | Không giới hạn | Điện thoại (`360px`) | Truy cập cổng thông tin công khai không cần đăng nhập: lọc danh sách phòng đang `EMPTY`, xem ảnh thực tế, bảng giá dịch vụ niêm yết và gửi form đặt lịch hẹn xem phòng (`UC-02`). |

### 2.2. Kiến trúc Phân quyền & Cô lập Dữ liệu theo Dãy (`BR-14` & `NFR-05`)
Để ngăn chặn tuyệt đối rủi ro leo thang đặc quyền hoặc sửa tham số URL (`IDOR`), hệ thống áp dụng cơ chế bảo vệ **2 lớp độc lập**:
1. **Lớp API Controller & Policy (`MBHMS.WebApi`):** Mọi endpoint nội bộ bắt buộc xác thực chữ ký `JWT Bearer` (`[Authorize(Roles = "...")]`), trích xuất `UserId`, `Role` và danh sách `building_ids` được phép quản lý thông qua `ICurrentUserService`. Nếu `Manager` truyền `BuildingId` ngoài phạm vi phụ trách, hệ thống trả về ngay `HTTP 403 Forbidden`.
2. **Lớp Truy cập Dữ liệu (`MBHMS.Infrastructure` – EF Core Global Query Filters):** Dựa trên khóa gốc `Buildings.ManagerId` (xem [03_data_dictionary.md](./03_data_dictionary.md) Mục `3.2`), `AppDbContext` tự động gắn mệnh đề lọc toàn cục lên `Rooms`, `ViewingRequests`, `Contracts`, `ElectricityReadings`, `Invoices` và `Tickets` khi vai trò hiện tại là `MANAGER`.

### 2.3. Tóm tắt Ma trận Phân quyền theo Phân hệ (`RBAC Summary`)
*(Ký hiệu: `C` = Tạo, `R` = Xem, `U` = Sửa, `D` = Xóa mềm, `X` = Thực thi nghiệp vụ, `scope` = Giới hạn trong dãy được giao / phòng của chính mình. Bảng chi tiết từng FR xem tại [02_vision_and_scope.md](./02_vision_and_scope.md#5-ma-trận-phân-quyền-rbac)).*

| Phân hệ nghiệp vụ | `Owner` | `Manager` *(BR-14 Scope)* | `Tenant` *(Own Room/Contract)* | `Guest` *(Public)* |
| :--- | :---: | :---: | :---: | :---: |
| **1. Dãy trọ (`Buildings`)** | `CRUD` | — | — | — |
| **2. Phòng trọ, Ảnh & Sơ đồ Grid (`Rooms`)** | `CRUD` | `CRU` + Ảnh `CRD` *(scope)* | — | `R` *(chỉ phòng `EMPTY`)* |
| **3. Đơn đăng ký xem phòng (`ViewingRequests`)** | `RU` | `RU` *(scope)* | — | `C` *(đặt lịch)* |
| **4. Khách thuê & Hợp đồng (`Tenants`, `Contracts`)** | `CRUD` + `X` | `CRU` + `X` *(scope)* | `R` *(chỉ đọc HĐ & PDF của mình)* | — |
| **5. Chỉ số điện Offline-First (`ElectricityReadings`)** | `CRU` | `CRU` *(scope, Offline Sync)* | `R` *(lịch sử 12 tháng phòng mình)* | — |
| **6. Hóa đơn & Phụ thu (`Invoices`, `InvoiceExtraFees`)** | `CRUD` + `X` | `CRU` *(phụ thu nháp, scope)* | `R` *(chỉ HĐ đã phát hành + Xuất PDF)* | — |
| **7. Thanh toán SePay VietQR / Tiền mặt** | `U` *(Cash)* | `U` *(Cash, scope)* | `X` *(quét QR SePay VietQR)* | — |
| **8. Sự cố bảo trì & Đánh giá (`Tickets`)** | `RU` + Comment | `RU` + Comment *(scope)* | `CR` + Đánh giá `1–5` sao khi `CLOSED` | — |
| **9. Thông báo In-app & Thông báo chung dãy** | `RU` + `CX` *(gửi dãy)* | `RU` *(scope)* | `RU` *(hộp chuông cá nhân)* | — |
| **10. Dashboard Tổng quan & Báo cáo Doanh thu/Excel** | `R` + `X` *(Full)* | `R` *(chỉ Công nợ quá hạn dãy)* | — | — |
| **11. Quản trị Tài khoản & Phân quyền Manager** | `CRUD` *(Manager, Tenant)* | `C` *(tạo TK kích hoạt cho Tenant dãy)* | `RU` *(hồ sơ & đổi mật khẩu cá nhân)* | — |

---

## 3. Yêu cầu Chức năng (`FR-01` đến `FR-48` & Luồng Guest `UC-02`)

*Quy ước mức ưu tiên **MoSCoW**:* **`M` (Must-have)** = Bắt buộc hoàn thành trong MVP (`40` yêu cầu) · **`S` (Should-have)** = Quan trọng, triển khai ngay sau nhóm lõi (`8` yêu cầu) · **`C` (Could-have)** = Mở rộng tùy chọn (`0` yêu cầu).

### 3.1. Module 1: Quản lý Nhà & Phòng (`FR-01` – `FR-06`)
> **Tài liệu thiết kế liên kết:** Đặc tả `UC-01` tại [01_rooms_and_contracts.md](./use-cases/01_rooms_and_contracts.md) · Sơ đồ phân quyền [seq_01_auth_rbac.svg](./diagrams/seq_01_auth_rbac.svg) · Bảng DB `Buildings`, `Rooms`, `RoomImages` tại [03_data_dictionary.md](./03_data_dictionary.md#3-cụm-1-quản-trị-người-dùng-nhà--phòng-5-bảng) · Mockup [03_room_grid.png](./design/mockups_hifi/03_room_grid.png), [10_guest_room_list.png](./design/mockups_hifi/10_guest_room_list.png).

| Mã FR | Mô tả Yêu cầu Chức năng | Actor | Ưu tiên | Bảng Dữ liệu & Ràng buộc Áp dụng |
| :---: | :--- | :--- | :---: | :--- |
| **FR-01** | Tạo, sửa, xóa mềm **Dãy trọ** (tên dãy, địa chỉ, tổng số phòng, người quản lý phụ trách). | Owner | **M** | `Buildings` (`ManagerId` bắt buộc – `BR-14`) |
| **FR-02** | Tạo, sửa, xóa mềm **Phòng trọ** (số phòng, loại phòng, diện tích $\text{m}^2$, giá gốc, sức chứa, trạng thái). | Owner, Manager | **M** | `Rooms` (`UNIQUE(BuildingId, RoomNumber)`, `BR-10`, `BR-14`) |
| **FR-03** | Hỗ trợ chuẩn **3 loại phòng**: Phòng Đơn (`1` người), Phòng Đôi (`2` người), Phòng Gia đình (`3–4` người). | Owner | **M** | `Rooms.RoomType` (`SINGLE`, `DOUBLE`, `FAMILY`), `MaxOccupants` (`BR-10`) |
| **FR-04** | Quản lý **4 trạng thái phòng**: `Trống` (`EMPTY`), `Đang thuê` (`OCCUPIED`), `Đặt cọc giữ chỗ` (`DEPOSITED`), `Bảo trì` (`MAINTENANCE`). | Owner, Manager | **M** | `Rooms.Status` + 4 Color Styles chuẩn [DESIGN.md](../DESIGN.md) |
| **FR-05** | Hiển thị **Sơ đồ phòng dạng Grid** trực quan theo từng dãy, mỗi ô phòng đổi màu theo trạng thái vận hành. | Owner, Manager | **M** | Index `idx_rooms_building_status` tải `< 3s` (`NFR-01`, `BR-14`) |
| **FR-06** | Tải lên và sắp xếp tối đa **5 ảnh/phòng** (định dạng `JPG/PNG`, dung lượng $\le 5\text{MB}$/ảnh). | Owner, Manager | **S** | `RoomImages` (Supabase Bucket `public-rooms`) |

### 3.2. Module 2: Khách thuê & Hợp đồng (`FR-07` – `FR-14`)
> **Tài liệu thiết kế liên kết:** Đặc tả `UC-03`, `UC-04`, `UC-05` tại [01_rooms_and_contracts.md](./use-cases/01_rooms_and_contracts.md) · Quy trình BPMN [bpmn_01_onboarding.svg](./diagrams/bpmn_01_onboarding.svg), [bpmn_04_contract_renewal.svg](./diagrams/bpmn_04_contract_renewal.svg), [bpmn_05_contract_termination.svg](./diagrams/bpmn_05_contract_termination.svg) · Bảng DB `Tenants`, `Contracts`, `ContractMembers` tại [03_data_dictionary.md](./03_data_dictionary.md#4-cụm-2-khách-thuê--hợp-đồng-3-bảng) · Mockup [04_contract_detail_terminate.png](./design/mockups_hifi/04_contract_detail_terminate.png).

| Mã FR | Mô tả Yêu cầu Chức năng | Actor | Ưu tiên | Bảng Dữ liệu & Ràng buộc Áp dụng |
| :---: | :--- | :--- | :---: | :--- |
| **FR-07** | Tạo và cập nhật **Hồ sơ khách thuê**: họ tên, số CCCD, SĐT, email, ngày sinh, địa chỉ thường trú, ảnh CCCD 2 mặt. | Owner, Manager | **M** | `Tenants` (`IdentityNumber` 12 số `UNIQUE` – `BR-13`, Signed URL `NFR-06`) |
| **FR-08** | Tạo **Hợp đồng thuê phòng**: chọn phòng, 1 người đại diện, danh sách người ở cùng, số xe máy, ngày bắt đầu – kết thúc, giá thuê, tiền cọc. | Owner, Manager | **M** | `Contracts`, `ContractMembers` (`BR-05`, `BR-06`, `BR-10`, `BR-12`, `NFR-11`) |
| **FR-09** | Tải lên bản scan **Hợp đồng đã ký** định dạng `PDF` (dung lượng $\le 10\text{MB}$). | Owner, Manager | **M** | `Contracts.SignedPdfKey` (Bucket `private-documents` + Signed URL `NFR-06`) |
| **FR-10** | **Gia hạn hợp đồng**: khởi tạo hợp đồng kỳ mới nối tiếp và liên kết giữ nguyên lịch sử kỳ trước. | Owner, Manager | **M** | `Contracts.PreviousContractId` (`Self-FK`), `AuditLogs` (`NFR-11`) |
| **FR-11** | **Chấm dứt hợp đồng trước hạn**: ghi nhận lý do, ngày trả phòng thực tế và tự động tính toán tiền hoàn/trừ cọc. | Owner, Manager | **M** | `Contracts` (`ActualEndDate`, `TerminationReason`, `RefundedDepositAmount` – `BR-11`) |
| **FR-12** | Khi kích hoạt hợp đồng mới $\rightarrow$ hệ thống **tự động chuyển trạng thái phòng sang `Đang thuê` (`OCCUPIED`)**. | Hệ thống | **M** | Atomic Transaction cập nhật `Contracts.Status` + `Rooms.Status` |
| **FR-13** | Chạy tác vụ ngầm hàng ngày **tự động nhắc trước `30` ngày** đối với các hợp đồng sắp hết hạn. | Hệ thống | **M** | Background Job quét `Contracts.EndDate` $\rightarrow$ `Notifications` + Email (`FR-37`) |
| **FR-14** | Khách thuê tra cứu thông tin chi tiết và tải bản PDF **hợp đồng của chính mình** ở chế độ chỉ đọc. | Tenant | **M** | `Contracts` + kiểm tra quyền sở hữu `RepresentativeTenantId` (`NFR-05`, `NFR-06`) |

### 3.3. Module 3: Chỉ số Điện & Nước (`FR-15` – `FR-20`)
> **Tài liệu thiết kế liên kết:** Đặc tả `UC-06` tại [02_billing_tickets_auth.md](./use-cases/02_billing_tickets_auth.md) · Quy trình BPMN [bpmn_02_monthly_billing.svg](./diagrams/bpmn_02_monthly_billing.svg) · Bảng DB `ElectricityReadings` tại [03_data_dictionary.md](./03_data_dictionary.md#5-cụm-3-chỉ-số-điện-offline-first-1-bảng) · Mockup [05_electricity_offline.png](./design/mockups_hifi/05_electricity_offline.png).

| Mã FR | Mô tả Yêu cầu Chức năng | Actor | Ưu tiên | Bảng Dữ liệu & Ràng buộc Áp dụng |
| :---: | :--- | :--- | :---: | :--- |
| **FR-15** | Nhập **chỉ số công tơ điện** từng phòng theo kỳ tháng (`YYYY-MM`), kèm ảnh chụp đồng hồ tùy chọn. | Manager, Owner | **M** | `ElectricityReadings` (`UNIQUE(RoomId, BillingMonth)`, `NewIndex >= OldIndex` – `BR-01`) |
| **FR-16** | Tự động tính toán **sản lượng điện tiêu thụ (`kWh`)** = `Chỉ số mới − Chỉ số cũ`. | Hệ thống | **M** | `ElectricityReadings.UsageKwh` $\times$ `3.500₫/kWh` (`BR-01`) |
| **FR-17** | Phát hiện và gắn **cảnh báo bất thường** nếu sản lượng `kWh` vượt **`> 200%`** mức trung bình 3 tháng liền trước. | Hệ thống | **S** | `ElectricityReadings.IsAbnormal = true` hiển thị huy hiệu cảnh báo trên UI |
| **FR-18** | Hỗ trợ ghi chỉ số điện **ngoại tuyến (`Offline-First`)** trên điện thoại và tự động đồng bộ lên máy chủ khi có mạng trở lại. | Manager | **M** | `Dexie.js` (`IndexedDB`) + `ElectricityReadings.ClientSyncId` `UNIQUE` (`NFR-09`) |
| **FR-19** | Tiền **nước sinh hoạt tính khoán theo đầu người** đăng ký trong hợp đồng (không lắp đồng hồ nước lẻ). | Hệ thống | **M** | `Invoices.WaterOccupantsCount` $\times$ `100.000₫/người` (`BR-02`) |
| **FR-20** | Tra cứu biểu đồ / danh sách **lịch sử chỉ số điện 12 tháng gần nhất** theo từng phòng. | Owner, Manager, Tenant | **S** | Truy vấn trên Index `idx_readings_room_month` (`BR-14`) |

### 3.4. Module 4: Hóa đơn & Thanh toán SePay (`FR-21` – `FR-29`)
> **Tài liệu thiết kế liên kết:** Đặc tả `UC-07`, `UC-08` tại [02_billing_tickets_auth.md](./use-cases/02_billing_tickets_auth.md) · Sơ đồ tuần tự [seq_02_auto_billing.svg](./diagrams/seq_02_auto_billing.svg), [seq_03_sepay_payment.svg](./diagrams/seq_03_sepay_payment.svg) · Phiếu thay đổi [CR-01](./CR-01_Change_Payment_Gateway_To_SePay.md) · Bảng DB `Invoices`, `InvoiceExtraFees`, `PaymentTransactions` tại [03_data_dictionary.md](./03_data_dictionary.md#6-cụm-4-hóa-đơn--đối-soát-thanh-toán-sepay-3-bảng) · Mockup [06_invoice_detail_debt.png](./design/mockups_hifi/06_invoice_detail_debt.png), [08_tenant_sepay_vietqr.png](./design/mockups_hifi/08_tenant_sepay_vietqr.png).

| Mã FR | Mô tả Yêu cầu Chức năng | Actor | Ưu tiên | Bảng Dữ liệu & Ràng buộc Áp dụng |
| :---: | :--- | :--- | :---: | :--- |
| **FR-21** | Đúng `00:00` **ngày `28` hàng tháng**, hệ thống tự động sinh hóa đơn cho toàn bộ phòng đang có hợp đồng hiệu lực. | Hệ thống | **M** | Cronjob xử lý lô 64 phòng `< 30s` trên `idx_invoices_month_status` (`BR-07`, `NFR-02`) |
| **FR-22** | Bảng kê hóa đơn chuẩn gồm **7 khoản mục**: tiền phòng, điện, nước, internet, rác, giữ xe và phụ thu/giảm trừ. | Hệ thống | **M** | `Invoices` lưu **17 cột Snapshot** đơn giá & số lượng (`BR-01` – `BR-05`) |
| **FR-23** | Cho phép thêm, sửa hoặc xóa các dòng **phụ thu / khấu trừ** khi hóa đơn còn ở trạng thái `Nháp` (`DRAFT`). | Owner, Manager | **M** | `InvoiceExtraFees` + tính lại `Invoices.TotalAmount` + ghi `AuditLogs` (`NFR-11`) |
| **FR-24** | Phát hành và gửi thông báo hóa đơn đến khách thuê đồng thời qua **Email** và **Hộp chuông In-app**. | Hệ thống, Owner, Manager | **M** | Đổi `DRAFT -> SENT`, bắn `Notifications` + gửi Email qua `Resend` |
| **FR-25** | *(Cập nhật theo `CR-01`)* Khách thuê thanh toán bằng cách quét **mã QR động SePay VietQR** (`https://qr.sepay.vn/img` nhúng sẵn số tiền & `InvoiceCode`), hoặc Manager/Owner xác nhận **"Đã đóng tiền mặt"**. | Tenant, Manager, Owner | **M** | `Invoices.InvoiceCode` `UNIQUE`, `PaymentMethod` (`SEPAY_VIETQR` / `CASH`), `NFR-07` |
| **FR-26** | *(Cập nhật theo `CR-01`)* **Đối soát thanh toán tự động qua SePay Webhook** (`POST /api/webhooks/sepay`): xác thực `Authorization: Apikey`, chống trùng qua `ExternalTransactionId`, bóc tách `InvoiceCode`, kiểm tra đủ tiền và tự chuyển sang `PAID`. | Hệ thống | **M** | `PaymentTransactions` (`ExternalTransactionId UNIQUE`, `GatewayResponsePayload jsonb`) |
| **FR-27** | Quản lý vòng đời hóa đơn qua **4 trạng thái nghiệp vụ chính**: `Nháp` (`DRAFT`), `Đã gửi` (`SENT`), `Đã thanh toán` (`PAID`), `Quá hạn` (`OVERDUE`) *(kèm trạng thái kỹ thuật `CANCELLED` khi hủy nháp sai)*. | Hệ thống | **M** | `Invoices.Status` + 4 Color Styles chuẩn [DESIGN.md](../DESIGN.md) (ẩn `DRAFT` với Tenant) |
| **FR-28** | Tự động chuyển trạng thái hóa đơn chưa thanh toán sang **`Quá hạn` (`OVERDUE`)** sau `23:59` ngày `05` tháng kế tiếp. | Hệ thống | **M** | Background Job quét `Invoices.DueDate` (`BR-08`, `BR-09`) |
| **FR-29** | Xem bản in và **xuất hóa đơn ra tệp `PDF`** trình bày chuẩn tiếng Việt và định dạng tiền tệ `VNĐ`. | Owner, Manager, Tenant | **S** | Định dạng `2.500.000₫` (`NFR-12`) |

### 3.5. Module 5: Sự cố & Bảo trì (`FR-30` – `FR-35`)
> **Tài liệu thiết kế liên kết:** Đặc tả `UC-09` tại [02_billing_tickets_auth.md](./use-cases/02_billing_tickets_auth.md) · Quy trình BPMN [bpmn_03_ticket_handling.svg](./diagrams/bpmn_03_ticket_handling.svg) · Bảng DB `Tickets`, `TicketComments` tại [03_data_dictionary.md](./03_data_dictionary.md#7-cụm-5-sự-cố-thông-báo--nhật-ký-kiểm-toán-4-bảng) · Mockup [09_tenant_ticket_rating.png](./design/mockups_hifi/09_tenant_ticket_rating.png).

| Mã FR | Mô tả Yêu cầu Chức năng | Actor | Ưu tiên | Bảng Dữ liệu & Ràng buộc Áp dụng |
| :---: | :--- | :--- | :---: | :--- |
| **FR-30** | Khách thuê tạo **Ticket báo sự cố**: nhập riêng tiêu đề, mức độ khẩn cấp, mô tả chi tiết và đính kèm tối đa `3` ảnh. | Tenant | **M** | `Tickets` (`Severity`, `ImageKey1..3`), hoàn tất $\le 3$ chạm (`NFR-07`) |
| **FR-31** | Quản lý tiến độ xử lý qua **4 trạng thái**: `Mới` (`NEW`), `Đang xử lý` (`IN_PROGRESS`), `Đã xử lý` (`RESOLVED`), `Đã đóng` (`CLOSED`). | Hệ thống, Owner, Manager | **M** | `Tickets.Status`, ghi nhận `ResolvedAt` |
| **FR-32** | Xem danh sách sự cố và lọc nhanh theo **dãy trọ, trạng thái, mức độ ưu tiên**. | Owner, Manager | **M** | Index `IX_Tickets_RoomId_Status_Severity`, lọc dãy theo `BR-14` |
| **FR-33** | Gửi **bình luận trao đổi** hai chiều và cập nhật trạng thái xử lý ngay trong chi tiết ticket. | Owner, Manager, Tenant | **M** | `TicketComments` (`TicketId`, `UserId`, `Content`) |
| **FR-34** | Khách thuê chấm **đánh giá chất lượng `1–5` sao** (kèm nhận xét) sau khi ticket chuyển sang `Đã đóng` (`CLOSED`). | Tenant | **S** | `Tickets.Rating` (`CHECK 1..5`), `RatingComment` |
| **FR-35** | Tự động gửi thông báo (In-app + Email) cho khách thuê mỗi khi ticket có phản hồi mới hoặc đổi trạng thái. | Hệ thống | **M** | `Notifications` (`Type = 'TICKET'`) + Email `Resend` |

### 3.6. Module 6: Thông báo & Nhắc nhở (`FR-36` – `FR-38`)
> **Tài liệu thiết kế liên kết:** Đặc tả `UC-10` tại [02_billing_tickets_auth.md](./use-cases/02_billing_tickets_auth.md) · Bảng DB `Notifications` tại [03_data_dictionary.md](./03_data_dictionary.md#73-bảng-notifications--hộp-thông-báo-in-app) · Mockup [07_tenant_home.png](./design/mockups_hifi/07_tenant_home.png).

| Mã FR | Mô tả Yêu cầu Chức năng | Actor | Ưu tiên | Bảng Dữ liệu & Ràng buộc Áp dụng |
| :---: | :--- | :--- | :---: | :--- |
| **FR-36** | **Hộp thông báo In-app** trên thanh Header cho mọi vai trò đăng nhập (biểu tượng chuông kèm badge đếm tin chưa đọc). | Tất cả | **M** | `Notifications` + Composite Index `idx_notifications_user_read` |
| **FR-37** | **Email tự động** cho 4 sự kiện: phát hành hóa đơn mới, nhắc quá hạn sau 3 ngày, hợp đồng sắp hết hạn (trước 30 ngày), cập nhật ticket. | Hệ thống | **M** | Dịch vụ `IEmailService` (`Resend` / `Mailtrap`) chạy bất đồng bộ |
| **FR-38** | Chủ trọ soạn và phát **thông báo chung** đến toàn bộ khách đang thuê thuộc một dãy trọ được chọn. | Owner | **S** | Bulk Insert `Notifications` (`Type = 'SYSTEM'`) + Email theo dãy |

### 3.7. Module 7: Báo cáo & Dashboard (`FR-39` – `FR-43`)
> **Tài liệu thiết kế liên kết:** Đặc tả `UC-10` tại [02_billing_tickets_auth.md](./use-cases/02_billing_tickets_auth.md) · Công thức suy dẫn Mục `8` tại [03_data_dictionary.md](./03_data_dictionary.md#8-ma-trận-trường-tính-toán-động--suy-dẫn-trên-giao-diện-cp-03) · Mockup [02_owner_dashboard.png](./design/mockups_hifi/02_owner_dashboard.png), [06_invoice_detail_debt.png](./design/mockups_hifi/06_invoice_detail_debt.png).

| Mã FR | Mô tả Yêu cầu Chức năng | Actor | Ưu tiên | Bảng Dữ liệu & Ràng buộc Áp dụng |
| :---: | :--- | :--- | :---: | :--- |
| **FR-39** | **Dashboard tổng quan của Owner** hiển thị 4 thẻ KPI: Tỷ lệ lấp đầy, Doanh thu tháng, Số hóa đơn quá hạn, Số ticket đang mở. | Owner | **M** | Tổng hợp từ `Rooms`, `Invoices`, `Tickets`; tải xong `< 3s` (`NFR-01`) |
| **FR-40** | Báo cáo **doanh thu thực thu theo tháng** trong 12 tháng gần nhất thể hiện bằng biểu đồ cột trực quan. | Owner | **M** | `SUM(TotalAmount) WHERE Status = 'PAID'` + biểu đồ `Recharts` |
| **FR-41** | Báo cáo **công nợ quá hạn**: liệt kê các hóa đơn `OVERDUE` kèm tính tự động **số ngày trễ hạn**. | Owner, Manager | **M** | `OverdueDays = CurrentDate - DueDate`; Manager lọc theo dãy (`BR-14`) |
| **FR-42** | Báo cáo **tỷ lệ lấp đầy phòng** chi tiết theo từng dãy trọ và xu hướng theo tháng. | Owner | **S** | Truy vấn thống kê trên `Rooms` & `Contracts` |
| **FR-43** | Kết xuất báo cáo tài chính doanh thu và danh sách công nợ ra tệp bảng tính **Excel (`.xlsx`)**. | Owner | **S** | Thư viện xuất Excel chuẩn định dạng số VNĐ (`NFR-12`) |

### 3.8. Module 8: Quản trị Người dùng & Bảo mật (`FR-44` – `FR-48`)
> **Tài liệu thiết kế liên kết:** Đặc tả `UC-10` tại [02_billing_tickets_auth.md](./use-cases/02_billing_tickets_auth.md) · Sơ đồ tuần tự [seq_01_auth_rbac.svg](./diagrams/seq_01_auth_rbac.svg) · Bảng DB `Users` tại [03_data_dictionary.md](./03_data_dictionary.md#31-bảng-users--tài-khoản-người-dùng-hệ-thống) · Mockup [01_login.png](./design/mockups_hifi/01_login.png).

| Mã FR | Mô tả Yêu cầu Chức năng | Actor | Ưu tiên | Bảng Dữ liệu & Ràng buộc Áp dụng |
| :---: | :--- | :--- | :---: | :--- |
| **FR-44** | Khởi tạo tài khoản đăng nhập cho Khách thuê từ hồ sơ hợp đồng và gửi **link kích hoạt đặt mật khẩu lần đầu** qua email. | Owner, Manager | **M** | `Users.ActivationToken`, liên kết `Tenants.UserId` |
| **FR-45** | **Đăng nhập hệ thống** bằng `Email` + `Mật khẩu`, cấp phát `JWT Access Token` & điều hướng đúng không gian vai trò. | Tất cả | **M** | `Users.PasswordHash` (`BCrypt cost >= 10` – `NFR-04`), lỗi tiếng Việt (`NFR-12`) |
| **FR-46** | **Quên mật khẩu** và đặt lại mật khẩu mới thông qua liên kết xác thực dùng một lần gửi qua email. | Tất cả | **M** | `Users.ResetPasswordToken` (hiệu lực ngắn hạn `15` phút) |
| **FR-47** | Chủ trọ tạo tài khoản `Manager` và **gán quyền phụ trách theo từng dãy trọ** cụ thể. | Owner | **M** | `Users` (`Role = 'MANAGER'`) + `Buildings.ManagerId` (`BR-14`) |
| **FR-48** | Người dùng tự **đổi mật khẩu** hiện tại và cập nhật thông tin liên hệ cá nhân. | Tất cả | **M** | `Users` (`PasswordHash`, `FullName`, `PhoneNumber`, `UpdatedAt`) |

### 3.9. Quy trình Công khai cho Khách vãng lai (`Guest Portal` — Ánh xạ `UC-02`)
Để kết nối xuyên suốt từ nhu cầu xem danh sách phòng trống công khai của vai trò `Guest` (Mục `2.1`) đến quy trình đón khách ký hợp đồng mới ([bpmn_01_onboarding.svg](./diagrams/bpmn_01_onboarding.svg)), hệ thống chuẩn hóa luồng đặt lịch xem phòng (`UC-02` tại [01_rooms_and_contracts.md](./use-cases/01_rooms_and_contracts.md), Mockup [10_guest_room_list.png](./design/mockups_hifi/10_guest_room_list.png) & [11_guest_room_detail.png](./design/mockups_hifi/11_guest_room_detail.png)):
- **Tra cứu công khai không cần đăng nhập:** Chỉ hiển thị các phòng có `Rooms.Status = 'EMPTY'` kèm bộ lọc theo Dãy trọ, Loại phòng (`Đơn / Đôi / Gia đình`), Khoảng giá, tối đa `5` ảnh thực tế và bảng niêm yết công khai 5 đơn giá dịch vụ cố định (`BR-01` – `BR-05`).
- **Đặt lịch & Quản lý 4 trạng thái `ViewingRequests`:** Guest điền các trường độc lập (`GuestName`, `GuestPhoneNumber`, `GuestEmail` tùy chọn, `PreferredTime`, `Note`) trong $\le 3$ chạm (`NFR-07`). Đơn tạo mới mang trạng thái `PENDING`, chuyển qua `CONFIRMED` $\rightarrow$ `COMPLETED` (hoặc `CANCELLED` kèm `CancelReason`); nếu phòng vừa được đặt cọc trước thời điểm gửi form, hệ thống trả thông báo ngoại lệ thân thiện (`AF-02`).

---

## 4. Quy tắc Nghiệp vụ Cố định (`BR-01` đến `BR-14`)

Toàn bộ 14 quy tắc nghiệp vụ dưới đây là bất biến trong phạm vi `v1.0` và được cưỡng chế đồng thời ở tầng Domain Validation (`.NET 10`) lẫn ràng buộc cơ sở dữ liệu PostgreSQL:

| Mã BR | Tên Quy tắc | Nội dung & Công thức Chuẩn | Cơ chế Cưỡng chế Kỹ thuật (`DB / Backend`) |
| :---: | :--- | :--- | :--- |
| **BR-01** | **Đơn giá điện** | Cố định **`3.500₫/kWh`** áp dụng đồng nhất cho mọi phòng (không tính bậc thang lũy tiến); bắt buộc `NewIndex >= OldIndex`. | `CHECK (NewIndex >= OldIndex)` trên `ElectricityReadings`; lưu snapshot vào `Invoices.ElectricityPriceSnapshot`. |
| **BR-02** | **Đơn giá nước** | Khoán cố định **`100.000₫/người/tháng`** tính theo tổng nhân khẩu thực tế trong hợp đồng (`1 + COUNT(ContractMembers)`). | Tự động tính `WaterOccupantsCount * 100.000₫` khi sinh hóa đơn (`FR-19`, `FR-22`). |
| **BR-03** | **Đơn giá Internet** | Cố định **`50.000₫/người/tháng`** tính theo số người lưu trú trong hợp đồng. | Lưu snapshot `InternetOccupantsCount` & `InternetPriceSnapshot = 50000` trên `Invoices`. |
| **BR-04** | **Phí thu gom rác** | Cố định **`20.000₫/phòng/tháng`** cho mỗi phòng đang có hợp đồng hiệu lực. | Lưu snapshot `WastePriceSnapshot = 20000` & `WasteAmount = 20000` trên `Invoices`. |
| **BR-05** | **Phí giữ xe máy** | Cố định **`100.000₫/xe máy/tháng`**, căn cứ theo số lượng xe khai báo tại `Contracts.VehicleCount`. | Lưu snapshot `VehicleCountSnapshot * 100.000₫` vào `Invoices.ParkingAmount`. |
| **BR-06** | **Tiền đặt cọc** | Mặc định bằng **`1` tháng tiền phòng cơ bản** (`Rooms.BasePrice`), cho phép Owner/Manager chỉnh tay khi tạo hợp đồng. | Tự động điền trên UI tạo hợp đồng; lưu vào `Contracts.DepositAmount`. |
| **BR-07** | **Chu kỳ hóa đơn** | Tự động chốt và sinh hóa đơn vào **`00:00` ngày `28` hàng tháng** cho kỳ sử dụng của tháng đó. | Background Cronjob (`0 0 28 * *` theo múi giờ `Asia/Ho_Chi_Minh` – `NFR-13`). |
| **BR-08** | **Hạn thanh toán** | Hạn chót vào **`23:59` ngày `05` của tháng kế tiếp**; quá thời điểm này nếu chưa `PAID` sẽ tự động chuyển sang **`OVERDUE`**. | Cột `Invoices.DueDate` + Background Job quét quá hạn đầu ngày `06` (`FR-28`). |
| **BR-09** | **Phạt trễ hạn** | **Không tự động cộng lãi phạt** vào tổng tiền trong phiên bản `v1.0` (chỉ gắn trạng thái `OVERDUE` và đếm số ngày trễ). | Giữ nguyên `TotalAmount`; tính động `OverdueDays` phục vụ báo cáo công nợ (`FR-41`). |
| **BR-10** | **Giới hạn sức chứa** | Phòng Đơn tối đa **`1` người** · Phòng Đôi tối đa **`2` người** · Phòng Gia đình tối đa **`4` người**. | `CHECK (MaxOccupants IN (1,2,4))` trên `Rooms` + Domain Guard chặn vượt sức chứa khi lưu `ContractMembers`. |
| **BR-11** | **Chấm dứt trước hạn** | Báo trước **$\ge 30$ ngày** $\rightarrow$ hoàn đủ **`100%`** tiền cọc. Báo trước **$< 30$ ngày** $\rightarrow$ phạt trừ **`50%`** tiền cọc (hoàn `50%`). | Hàm `Contract.Terminate()` tự tính `RefundedDepositAmount` dựa trên khoảng cách ngày báo tới `ActualEndDate`. |
| **BR-12** | **Người đại diện** | Mỗi hợp đồng có **đúng `1` khách thuê đứng tên đại diện** chịu trách nhiệm pháp lý và thanh toán toàn bộ hóa đơn phòng. | Cột bắt buộc `Contracts.RepresentativeTenantId NOT NULL` (`FK -> Tenants.Id`). |
| **BR-13** | **CCCD duy nhất** | Mỗi công dân chỉ tồn tại **duy nhất `1` hồ sơ khách thuê** trong toàn hệ thống xác định qua số CCCD 12 chữ số. | Unique Index `UX_Tenants_IdentityNumber` + `CHECK (length(IdentityNumber) = 12)`. |
| **BR-14** | **Manager Scope** | Tài khoản `Manager` **chỉ nhìn thấy và thao tác được trên dữ liệu thuộc dãy trọ mình được phân công**. | Khóa `Buildings.ManagerId` + **EF Core Global Query Filters** + API Scope Authorization (`NFR-05`). |

---

## 5. Yêu cầu Phi chức năng (`NFR-01` đến `NFR-13`)

Mỗi yêu cầu phi chức năng dưới đây đều đã được ánh xạ sang giải pháp kỹ thuật cụ thể trong kiến trúc `.NET 10 + Next.js 16 + PostgreSQL 16 (Supabase)`:

| Mã NFR | Phân loại | Tiêu chí Đo lường Nghiệm thu | Giải pháp Kỹ thuật & Kiến trúc Đã Chốt |
| :---: | :--- | :--- | :--- |
| **NFR-01** | **Hiệu năng** | Dashboard chính tải hoàn tất trong **`< 3 giây`** với quy mô 64 phòng. | Đánh Composite Index `idx_rooms_building_status` và `idx_invoices_month_status`, kết hợp truy vấn gộp `AsNoTracking()` và cache phía client bằng `TanStack Query`. |
| **NFR-02** | **Hiệu năng** | Tác vụ tự động sinh hóa đơn hàng loạt cho 64 phòng hoàn thành trong **`< 30 giây`**. | Nạp trước (`Batch Query`) hợp đồng `ACTIVE` + chỉ số điện trong 1 lượt đọc và thực hiện `AddRangeAsync` trong 1 lượt ghi trên PostgreSQL. |
| **NFR-03** | **Độ khả dụng** | Thời gian hoạt động liên tục **`Uptime >= 99%`** (không tính lịch bảo trì báo trước). | Triển khai Cloud Managed trên **Vercel** (Frontend), **Render/Railway** (Docker `.NET 10`) kèm `/api/health` và **Supabase** (PostgreSQL). |
| **NFR-04** | **Bảo mật** | Mật khẩu bắt buộc băm bằng **`BCrypt` với `work factor >= 10`**, không lưu plain text dưới mọi hình thức. | Tầng `MBHMS.Infrastructure` cài đặt `BcryptPasswordHasher` với `work factor = 11` mặc định. |
| **NFR-05** | **Bảo mật** | Phân quyền chặt theo vai trò; **100% API endpoint** phải kiểm tra quyền và phạm vi dữ liệu. | Kết hợp `JWT Bearer` `[Authorize(Roles = "...")]`, kiểm tra Scope ở Application Layer và **EF Core Global Query Filters** (`BR-14`). |
| **NFR-06** | **Bảo mật tệp** | Ảnh CCCD và file PDF hợp đồng lưu tại vùng riêng tư, **chỉ truy cập qua URL có chữ ký số (`Signed URL`)**. | Tách riêng Supabase Private Bucket `private-documents`; API kiểm tra quyền sở hữu/dãy trước khi sinh **Signed URL có TTL `15` phút**. |
| **NFR-07** | **Trải nghiệm UX** | Mọi tác vụ vận hành chính trên di động hoàn tất trong **$\le 3$ lần chạm**. | Thiết kế `Bottom Navigation Bar` 4 tab cố định (vùng chạm $\ge 44\times 44\text{px}$), nút hành động nổi trực tiếp tại thẻ đầu trang (đã kiểm chứng trên Prototype `CP-03`). |
| **NFR-08** | **Tương thích** | Hoạt động mượt trên **Chrome, Safari, Edge** (2 năm gần nhất); giao diện **Responsive chuẩn từ `360px`**. | Thiết kế Mobile-First bằng Tailwind CSS 4 & `shadcn/ui`, không vỡ khung ngang hay tràn chữ tiếng Việt ở cả `360px` và `1440px`. |
| **NFR-09** | **Ngoại tuyến** | Màn hình nhập chỉ số điện **hoạt động bình thường khi mất mạng** và tự đồng bộ khi có kết nối lại. | Lưu hàng đợi cục bộ trên trình duyệt bằng **`Dexie.js` (`IndexedDB`)**, lắng nghe sự kiện `online` để đẩy Batch Sync kèm `ClientSyncId` chống ghi trùng. |
| **NFR-10** | **Sao lưu** | Cơ sở dữ liệu được **sao lưu tự động hàng ngày**, lưu trữ bản sao trong **`30` ngày**. | Kích hoạt cơ chế Automated Daily Backups trên hạ tầng PostgreSQL quản trị của Supabase kèm kịch bản `pg_dump` định kỳ. |
| **NFR-11** | **Kiểm toán** | Ghi nhật ký đầy đủ **mọi thao tác sửa hoặc xóa đối với Hợp đồng và Hóa đơn**. | Cài đặt EF Core `SaveChangesInterceptor` tự động chụp `OldValues` và `NewValues` dạng `jsonb` vào bảng bất biến `AuditLogs`. |
| **NFR-12** | **Bản địa hóa** | Giao diện **100% Tiếng Việt** tự nhiên; tiền tệ định dạng chuẩn `VNĐ` (vd: **`2.500.000₫`**). | Khóa font chữ **`Be Vietnam Pro`**, kiểu DB `numeric(12,0)` nguyên đồng và hàm định dạng `Intl.NumberFormat('vi-VN')`. |
| **NFR-13** | **Thời gian** | Toàn hệ thống cố định theo múi giờ **`Asia/Ho_Chi_Minh` (`UTC+7`)**. | Cấu hình đồng bộ `IDateTimeProvider` (`.NET 10`), biến môi trường `TZ=Asia/Ho_Chi_Minh` trên Docker container và múi giờ phiên PostgreSQL. |

---

## 6. Ràng buộc Dự án & Kiến trúc Hệ thống

### 6.1. Bảng Ràng buộc Thực tế của Dự án

| Hạng mục | Quy định Ràng buộc & Lựa chọn Thực thi |
| :--- | :--- |
| **Thời gian thực hiện** | **16 tuần (`80` ngày làm việc)** chia thành 7 giai đoạn tuần tự kèm 4 cổng kiểm soát chất lượng (`CP-01` – `CP-04`). |
| **Mô hình nhân sự** | **`1 Solo Developer`** đảm nhiệm xuyên suốt toàn bộ vai trò Business Analyst, UI/UX Designer, Backend/Frontend Developer, QA & DevOps theo phương pháp *Daily Plan-Driven Development*. |
| **Kiến trúc Backend** | **C# ASP.NET Core Web API (`.NET 10`)** tổ chức theo **Clean Architecture** 4 tầng (`MBHMS.Domain`, `MBHMS.Application`, `MBHMS.Infrastructure`, `MBHMS.WebApi`) + **EF Core 10** + **xUnit**. |
| **Kiến trúc Frontend** | **Next.js 16 (App Router)** + **React 19** + **TypeScript** + **Tailwind CSS 4** + **shadcn/ui** + **TanStack Query** + **Dexie.js** + **Recharts**. |
| **CSDL & Lưu trữ tệp** | **PostgreSQL 16** (Docker Compose ở môi trường Local; **Supabase Database & Storage** ở môi trường Cloud). |
| **Cổng thanh toán (`CR-01`)** | **SePay** (sinh mã QR chuyển khoản động chuẩn NAPAS247 `VietQR` trực tiếp về tài khoản chủ trọ + đối soát tự động tức thì qua **SePay Webhook**; hỗ trợ SePay Test Mode miễn phí khi kiểm thử). |
| **Dịch vụ Email** | **Resend** (môi trường Production) kết hợp **Mailtrap** (hộp thư kiểm thử an toàn khi phát triển). |
| **Hạ tầng Triển khai** | Gói **Free Tier**: Frontend trên **Vercel**, Backend Docker trên **Render / Railway**, CI tự động qua **GitHub Actions**. |
| **Quản lý Mã nguồn** | Kho mã nguồn **Public trên GitHub**, nhánh chuẩn `main` / `develop` / nhánh tính năng, lịch sử commit tuân thủ **Conventional Commits** và nhật ký phát triển Append-Only. |

---

## 7. Danh mục Sản phẩm Bàn giao (Deliverables) & Hồ sơ Thiết kế

### 7.1. Hồ sơ Phân tích Nghiệp vụ & Thiết kế (Business Analyst — Hoàn tất 100% tại `CP-04 Gate 1`)
- [x] **Tài liệu SRS v1.0 hoàn chỉnh:** Chính là tệp [MBHMS_SRS_v1.0.md](./MBHMS_SRS_v1.0.md) này, kết hợp cùng [01_scope_and_entities.md](./01_scope_and_entities.md), [02_vision_and_scope.md](./02_vision_and_scope.md) và phiếu thay đổi [CR-01](./CR-01_Change_Payment_Gateway_To_SePay.md).
- [x] **Sơ đồ Tổng quan Use Case & Đặc tả 10 Use Cases cốt lõi (`CP-02`):** [01_rooms_and_contracts.md](./use-cases/01_rooms_and_contracts.md) (`UC-01` – `UC-05`) và [02_billing_tickets_auth.md](./use-cases/02_billing_tickets_auth.md) (`UC-06` – `UC-10`).
- [x] **Bộ 5 Sơ đồ Quy trình Nghiệp vụ BPMN 2.0 (`CP-02`):** Nhận khách mới, Chốt tiền cuối tháng, Xử lý sự cố, Gia hạn hợp đồng và Chấm dứt hợp đồng.
- [x] **Sơ đồ Thực thể Liên kết ERD (`CP-01`) & Data Dictionary 16 bảng:** Mã nguồn [erd.dbml](./diagrams/erd.dbml), sơ đồ [erd.svg](./diagrams/erd.svg) và tài liệu chi tiết [03_data_dictionary.md](./03_data_dictionary.md).
- [x] **Bộ 3 Sơ đồ Tuần tự Sequence Diagrams (`CP-02`):** Đăng nhập & Phân quyền `BR-14`, Tự động sinh hóa đơn ngày 28, và Thanh toán SePay VietQR & Webhook.
- [x] **Low-fi Wireframes cho 4 nhóm người dùng (`CP-03`):** `11` bảng vẽ SVG tại [wireframes_owner_manager](./design/wireframes_owner_manager) (`6` bảng) và [wireframes_tenant_guest](./design/wireframes_tenant_guest) (`5` bảng) kèm bản thiết kế trực tuyến trên Figma.
- [x] **Bộ 11 Màn hình Mockup Hi-Fi (`PNG 2x`) & Hệ thống Design Tokens (`CP-03`):** Lưu trữ tại [mockups_hifi](./design/mockups_hifi), chỉ mục [design/README.md](./design/README.md), [PRODUCT.md](../PRODUCT.md) và [DESIGN.md](../DESIGN.md).
- [x] **Ma trận Truy vết Yêu cầu hai chiều (`RTM`):** [requirements/RTM.md](./requirements/RTM.md).

### 7.2. Sản phẩm Kỹ thuật & Phát triển Phần mềm (Developer — Giai đoạn 1, 2–6)
- [x] Khung Monorepo `.NET 10 Clean Architecture` + `Next.js 16` + `Docker Compose` + `GitHub Actions CI` *(Hoàn thành Giai đoạn 1 – `v0.1.0-foundation`, xem [README.md](../README.md))*.
- [ ] Bộ đặc tả RESTful API Contract & Swagger / Postman Collection *(Ngày 21 & Ngày 77)*.
- [ ] Đầy đủ mã nguồn nghiệp vụ Backend + Frontend qua 3 Sprint *(Ngày 22–25 & Ngày 36–65)*.
- [ ] Hệ thống hoạt động trên môi trường Cloud Public URL kèm bộ dữ liệu mẫu (`1` Owner, `2` Manager, `10` Tenant, `64` phòng, `3` dãy trọ — *Ngày 71–72*).

### 7.3. Sản phẩm Nghiệm thu & Bàn giao Cuối kỳ (Giai đoạn 6–7)
- [ ] Kịch bản kiểm thử tích hợp (Test Plan) & Biên bản nghiệm thu người dùng (UAT — *Ngày 66–75*).
- [ ] Video Demo sản phẩm ($\le 5$ phút) & Slide thuyết trình bảo vệ dự án *(Ngày 78–80)*.

---

### 7.4. Trực quan hóa Kiến trúc Nghiệp vụ & Dữ liệu (Nhúng trực tiếp trên GitHub)

#### A. Sơ đồ Tổng quan Use Case (`10 Use Cases` & `4 Actors`)
![Sơ đồ Tổng quan Use Case MBHMS](./diagrams/use-case-overview.svg)

#### B. Sơ đồ Cơ sở Dữ liệu Quan hệ ERD (`16 Bảng` thuộc `5 Cụm Logic` — `CP-01`)
> Tra cứu đặc tả từng cột, kiểu `PostgreSQL 16` $\leftrightarrow$ `C# .NET 10` và 16 Index tại **[03_data_dictionary.md](./03_data_dictionary.md)**.

![Sơ đồ Cơ sở Dữ liệu ERD MBHMS](./diagrams/erd.svg)

#### C. Bộ 3 Sơ đồ Tuần tự (`Sequence Diagrams` — `CP-02`)
1. **Luồng Đăng nhập JWT & Kiểm soát Phân quyền Dãy `BR-14`** ([seq_01_auth_rbac.puml](./diagrams/seq_01_auth_rbac.puml)):
   ![Sequence 01 - Auth & RBAC](./diagrams/seq_01_auth_rbac.svg)
2. **Luồng Cronjob Ngày 28 Tự động Sinh 64 Hóa đơn `< 30 giây`** ([seq_02_auto_billing.puml](./diagrams/seq_02_auto_billing.puml)):
   ![Sequence 02 - Auto Billing](./diagrams/seq_02_auto_billing.svg)
3. **Luồng Thanh toán SePay VietQR Động & Đối soát Tự động qua Webhook (`CR-01`)** ([seq_03_sepay_payment.puml](./diagrams/seq_03_sepay_payment.puml)):
   ![Sequence 03 - SePay VietQR & Webhook](./diagrams/seq_03_sepay_payment.svg)

#### D. Bộ 5 Sơ đồ Quy trình Nghiệp vụ Chuẩn `BPMN 2.0` (`CP-02`)

| Mã Quy trình | Tên Quy trình Nghiệp vụ | Tệp Nguồn `.bpmn` | Sơ đồ Vector Trực quan (`.svg`) |
| :---: | :--- | :---: | :---: |
| **BPMN-01** | Đón khách xem phòng, lập hồ sơ & ký hợp đồng mới | [bpmn_01_onboarding.bpmn](./diagrams/bpmn_01_onboarding.bpmn) | [Xem sơ đồ BPMN-01](./diagrams/bpmn_01_onboarding.svg) |
| **BPMN-02** | Ghi điện Offline, chốt sổ ngày 28 & thu tiền hàng tháng | [bpmn_02_monthly_billing.bpmn](./diagrams/bpmn_02_monthly_billing.bpmn) | [Xem sơ đồ BPMN-02](./diagrams/bpmn_02_monthly_billing.svg) |
| **BPMN-03** | Tiếp nhận, xử lý sự cố bảo trì & đánh giá `1–5` sao | [bpmn_03_ticket_handling.bpmn](./diagrams/bpmn_03_ticket_handling.bpmn) | [Xem sơ đồ BPMN-03](./diagrams/bpmn_03_ticket_handling.svg) |
| **BPMN-04** | Tự động nhắc trước 30 ngày & gia hạn hợp đồng nối tiếp | [bpmn_04_contract_renewal.bpmn](./diagrams/bpmn_04_contract_renewal.bpmn) | [Xem sơ đồ BPMN-04](./diagrams/bpmn_04_contract_renewal.svg) |
| **BPMN-05** | Chấm dứt hợp đồng trước hạn & quyết toán cọc `100% / 50%` | [bpmn_05_contract_termination.bpmn](./diagrams/bpmn_05_contract_termination.bpmn) | [Xem sơ đồ BPMN-05](./diagrams/bpmn_05_contract_termination.svg) |

#### E. Danh mục 11 Màn hình Mockup Hi-Fi (`PNG 2x` — `CP-03`)
> Toàn bộ thông số màu sắc, lưới responsive `360px`/`1440px` và liên kết Figma trực tuyến được quản lý tại **[design/README.md](./design/README.md)** và **[DESIGN.md](../DESIGN.md)**.

| STT | Tệp Mockup Hi-Fi (`PNG 2x`) | Vai trò | Khung hình | Yêu cầu & Quy tắc Trọng tâm |
| :---: | :--- | :---: | :---: | :--- |
| `01` | [01_login.png](./design/mockups_hifi/01_login.png) | Tất cả | `1440px` & `360px` | Đăng nhập chung, quên mật khẩu, thông báo lỗi tiếng Việt (`FR-45`, `FR-46`, `NFR-12`) |
| `02` | [02_owner_dashboard.png](./design/mockups_hifi/02_owner_dashboard.png) | Owner | `1440px` | 4 thẻ KPI tổng quan & biểu đồ cột doanh thu 12 tháng (`FR-39`, `FR-40`, `NFR-01`) |
| `03` | [03_room_grid.png](./design/mockups_hifi/03_room_grid.png) | Owner, Manager | `1440px` & `360px` | Sơ đồ phòng Grid 4 màu trạng thái & cô lập dãy Manager (`FR-04`, `FR-05`, `BR-14`) |
| `04` | [04_contract_detail_terminate.png](./design/mockups_hifi/04_contract_detail_terminate.png) | Owner, Manager | `1440px` / `360px` | Chi tiết hợp đồng, sức chứa `1/2/4` & Modal tính cọc `30` ngày (`FR-09`, `FR-11`, `BR-10`–`BR-12`) |
| `05` | [05_electricity_offline.png](./design/mockups_hifi/05_electricity_offline.png) | Manager, Owner | `360px` | Nhập chỉ số điện Offline-First & huy hiệu cảnh báo vượt `> 200%` (`FR-16`–`FR-18`, `NFR-09`) |
| `06` | [06_invoice_detail_debt.png](./design/mockups_hifi/06_invoice_detail_debt.png) | Manager, Owner | `360px` | Bảng kê 7 khoản mục, sửa phụ thu nháp, thu tiền mặt & số ngày trễ (`FR-22`, `FR-23`, `FR-25`, `FR-41`) |
| `07` | [07_tenant_home.png](./design/mockups_hifi/07_tenant_home.png) | Tenant | `360px` | Trang chủ khách thuê, chuông thông báo, thẻ hóa đơn tháng & BottomNav (`FR-36`, `NFR-07`) |
| `08` | [08_tenant_sepay_vietqr.png](./design/mockups_hifi/08_tenant_sepay_vietqr.png) | Tenant | `360px` | Mã QR động SePay VietQR, sao chép nội dung `InvoiceCode` & chờ Webhook (`FR-25`, `FR-26`, `CR-01`) |
| `09` | [09_tenant_ticket_rating.png](./design/mockups_hifi/09_tenant_ticket_rating.png) | Tenant | `360px` | Form tạo ticket tối đa 3 ảnh & chấm điểm `1–5` sao sau khi đóng (`FR-30`, `FR-31`, `FR-34`) |
| `10` | [10_guest_room_list.png](./design/mockups_hifi/10_guest_room_list.png) | Guest | `360px` | Cổng tra cứu và lọc nhanh danh sách phòng trống công khai (`FR-03`, `FR-04`, `UC-02`) |
| `11` | [11_guest_room_detail.png](./design/mockups_hifi/11_guest_room_detail.png) | Guest | `360px` | Carousel 5 ảnh phòng, bảng giá dịch vụ cố định & Bottom Sheet đặt lịch xem phòng (`FR-06`, `UC-02`) |

---

## 8. Lộ trình Thực hiện 7 Giai đoạn (`16 Tuần / 80 Ngày`)

Lộ trình chi tiết theo từng ngày làm việc cho mô hình `Solo Developer` được quản lý tại **[planning/MASTER_PLAN.md](./planning/MASTER_PLAN.md)**:

| Giai đoạn | Thời lượng | Ngày làm việc | Trọng tâm Thực thi & Mốc Kiểm soát (`Checkpoints / Tags`) |
| :--- | :---: | :---: | :--- |
| **Giai đoạn 1: Khởi động & Hạ tầng** | Tuần 1 – 2 | Ngày `01` – `10` | Khởi tạo Monorepo `.NET 10` + `Next.js 16`, Docker PostgreSQL 16, CI GitHub Actions, chốt `CR-01` SePay (`v0.1.0-foundation`). |
| **Giai đoạn 2: Phân tích BA & Kiến trúc** | Tuần 3 – 5 *(gộp thiết kế Tuần 6–7)* | Ngày `11` – `25` | Hoàn tất `ERD` (`cp-01`), `UC/Seq/BPMN` (`cp-02-flows-approved`), `Wireframes & 11 Mockup Hi-Fi` (`cp-03-ui-ux-approved`), `Data Dictionary & SRS v1.0` (`cp-04-ba-docs-approved`), tiếp nối API Contract & EF Core Entities/Filters/Audit (Ngày `21`–`25`). |
| **Giai đoạn 3: Sprint 1 — Core & Hợp đồng** | Tuần 8 – 9 | Ngày `36` – `45` | Phát triển xác thực JWT/BCrypt, phân quyền Manager `BR-14`, Dãy trọ, Phòng & Sơ đồ Grid, Hồ sơ CCCD và trọn vòng đời Hợp đồng PDF. |
| **Giai đoạn 4: Sprint 2 — Điện Nước & SePay** | Tuần 10 – 11 | Ngày `46` – `55` | Phát triển nhập điện Offline-First (`Dexie.js`), Cronjob sinh 64 hóa đơn ngày 28, phụ thu nháp, tích hợp **SePay VietQR động & Webhook đối soát tự động**, xuất PDF. |
| **Giai đoạn 5: Sprint 3 — Sự cố & Báo cáo** | Tuần 12 – 13 | Ngày `56` – `65` | Phát triển Ticket sự cố & đánh giá `1–5` sao, Hộp chuông In-app + Email `Resend`, Dashboard 4 KPI `< 3s`, Biểu đồ doanh thu 12 tháng & Xuất Excel `.xlsx`. |
| **Giai đoạn 6: Tích hợp, E2E & UAT** | Tuần 14 – 15 | Ngày `66` – `75` | Kiểm thử E2E xuyên suốt, kiểm thử thâm nhập phân quyền chéo `BR-14` & mất mạng Offline, tạo Seed Data 64 phòng, Deploy Cloud và chạy UAT giả lập. |
| **Giai đoạn 7: Đóng gói & Bàn giao** | Tuần 16 | Ngày `76` – `80` | Hoàn thiện tài liệu API Swagger/Postman, README tổng kết, quay Video Demo $\le 5$ phút, Slide bảo vệ và bàn giao sản phẩm cuối cùng. |

---

## 9. Tiêu chí Nghiệm thu Sản phẩm MVP (`Acceptance Criteria`)

Hệ thống **MBHMS v1.0** được chính thức công nhận **đạt chuẩn bàn giao MVP** khi vượt qua đầy đủ **8 tiêu chí nghiệm thu bắt buộc** sau:
- [ ] **AC-01 (Độ phủ Must-have):** `100%` các yêu cầu chức năng mức **`M` (`40/40` yêu cầu)** được hiện thực hóa đầy đủ và vượt qua bộ kiểm thử tự động / tích hợp.
- [ ] **AC-02 (Luồng khép kín End-to-End với SePay `CR-01`):** Vận hành trơn tru kịch bản xuyên suốt: `Owner` đăng nhập $\rightarrow$ tạo `1` dãy trọ $\rightarrow$ tạo `1` phòng $\rightarrow$ lập `1` hợp đồng hiệu lực $\rightarrow$ `Manager` nhập chỉ số điện $\rightarrow$ hệ thống phát hành hóa đơn $\rightarrow$ **`Tenant` quét mã VietQR thanh toán và hệ thống tự động gạch nợ sang trạng thái `Đã thanh toán` (`PAID`) thành công qua SePay Webhook**.
- [ ] **AC-03 (Cô lập dữ liệu theo dãy `BR-14`):** Tài khoản `Manager` phụ trách Dãy A hoàn toàn không nhìn thấy và không thể gọi API truy xuất hoặc chỉnh sửa dữ liệu của Dãy B hay Dãy C (`HTTP 403` / lọc rỗng ở tầng DB).
- [ ] **AC-04 (Vòng đời Sự cố & Thông báo):** `Tenant` gửi được ticket sự cố kèm ảnh từ điện thoại và nhận được thông báo In-app + Email tự động khi `Manager`/`Owner` phản hồi hoặc cập nhật trạng thái.
- [ ] **AC-05 (Dashboard Thời gian thực):** Màn hình Dashboard của `Owner` hiển thị chính xác cả 4 chỉ số ở `FR-39` từ dữ liệu thực tế với tốc độ tải hoàn tất `< 3 giây` (`NFR-01`).
- [ ] **AC-06 (Độ tin cậy Offline-First):** Màn hình nhập chỉ số điện trên di động lưu được dữ liệu khi ngắt kết nối Internet và tự động đồng bộ chính xác lên máy chủ, không nhân bản bản ghi khi bật mạng trở lại (`NFR-09`).
- [ ] **AC-07 (Chất lượng Phần mềm):** Hệ thống vận hành ổn định trên môi trường Cloud Public URL với **`0` lỗi mức `Blocker` hoặc `Critical`**.
- [ ] **AC-08 (Hoàn chỉnh Hồ sơ Bàn giao):** Đầy đủ toàn bộ tài liệu BA, kiến trúc, mã nguồn, hướng dẫn cài đặt và bộ kiểm thử nêu tại Mục `7`.

---

## 10. Bảng Thuật ngữ (`Glossary`) & Nhật ký Phiên bản (`Change Log`)

### 10.1. Bảng Thuật ngữ Chuẩn của Hệ thống (`Glossary`)

| Thuật ngữ | Định nghĩa Nghiệp vụ & Kỹ thuật trong MBHMS |
| :--- | :--- |
| **Dãy trọ (`Building`)** | Một khu/khối nhà trọ vật lý xác định (`Dãy A`, `Dãy B`, `Dãy C`), gồm nhiều phòng cho thuê và được gán cho 1 người quản lý phụ trách (`Buildings.ManagerId`). |
| **Hợp đồng (`Contract`)** | Thỏa thuận thuê phòng có thời hạn giữa Chủ trọ và 1 Khách đại diện, quy định giá thuê cố định, tiền đặt cọc, số xe máy và danh sách thành viên ở cùng. |
| **Khách đại diện (`Representative Tenant`)** | Cá nhân duy nhất đứng tên pháp lý trên hợp đồng (`BR-12`), nhận hóa đơn hàng tháng và chịu trách nhiệm thanh toán cho toàn bộ phòng. |
| **Tỷ lệ lấp đầy (`Occupancy Rate`)** | Chỉ số hiệu suất khai thác phòng, tính bằng công thức: `(Số phòng có trạng thái OCCUPIED / Tổng số phòng đang hoạt động) × 100%`. |
| **Chu kỳ hóa đơn (`Billing Cycle`)** | Kỳ tính cước dịch vụ kéo dài từ ngày `28` tháng trước đến hết ngày `27` tháng hiện tại; hóa đơn được tự động sinh vào `00:00` ngày `28` (`BR-07`). |
| **Quá hạn (`Overdue`)** | Trạng thái của hóa đơn chưa được thanh toán sau `23:59` ngày `05` của tháng kế tiếp (`BR-08`), dùng để tính số ngày trễ hạn trên báo cáo công nợ. |
| **SePay VietQR & Webhook** | Giải pháp thanh toán theo `CR-01`: hiển thị mã QR chuyển khoản chuẩn NAPAS247 nhúng sẵn số tiền & `InvoiceCode` và tự động đối soát biến động số dư qua HTTP Webhook. |
| **`ClientSyncId`** | Định danh `UUID` sinh tại trình duyệt di động (`Dexie.js`) cho mỗi lần ghi số điện Offline nhằm đảm bảo tính bất biến chống ghi trùng (`Idempotency`) khi đồng bộ lên Server. |
| **`Signed URL`** | Đường dẫn tải tệp tạm thời có chữ ký mật mã và thời hạn hiệu lực ngắn (`TTL 15 phút`) cấp từ Supabase Private Storage để bảo vệ ảnh CCCD và bản PDF hợp đồng (`NFR-06`). |
| **MBHMS** | *Mini Boarding House Management System* — Tên định danh chính thức của hệ thống phần mềm. |
| **MVP** | *Minimum Viable Product* — Phiên bản sản phẩm khả dụng tối thiểu đáp ứng trọn vẹn nhu cầu vận hành thực tế cốt lõi của chủ nhà trọ. |
| **MoSCoW** | Phương pháp phân loại mức độ ưu tiên yêu cầu phần mềm: *Must-have (`M`) / Should-have (`S`) / Could-have (`C`) / Won't-have (`W`)*. |

### 10.2. Nhật ký Phiên bản Tài liệu (`Document Change Log`)

| Phiên bản | Ngày ban hành | Tác giả / Vai trò | Nội dung Cập nhật & Căn cứ Thay đổi |
| :---: | :---: | :--- | :--- |
| **`0.9` (Input)** | `08/06/2026` | Khách hàng & Nhóm Dự án | Bản đặc tả yêu cầu đầu vào gốc cho bài toán quản lý 3 dãy / 64 phòng của chị Nguyễn Thị Lan (`48 FR`, `14 BR`, `13 NFR`). |
| **`0.95` (`CR-01`)** | `15/11/2026` | Solo Developer (BA / Tech Lead) | Phê duyệt phiếu thay đổi [CR-01](./CR-01_Change_Payment_Gateway_To_SePay.md): chuyển cơ chế thanh toán trực tuyến sang **SePay VietQR động & Webhook đối soát tự động** để tiền về thẳng tài khoản cá nhân chủ trọ, miễn phí chiết khấu giao dịch. |
| **`1.0` (Official Baseline)** | `03/12/2026` | Solo Developer (BA / Tech Lead) | Hợp nhất toàn diện kết quả phân tích Giai đoạn 2 (`CP-01` ERD 16 bảng, `CP-02` 10 Use Cases / 3 Sequence / 5 BPMN, `CP-03` Wireframes & 11 Mockup Hi-Fi, [03_data_dictionary.md](./03_data_dictionary.md)) và đóng băng Baseline tài liệu BA tại **`CP-04 Gate 1` (`cp-04-ba-docs-approved`)**. |

---
*MBHMS · Software Requirements Specification Baseline v1.0 · Đóng băng tại Checkpoint 4 (Gate 1) · 03/12/2026*
