# MBHMS - ĐẶC TẢ USE CASE: CỤM TÀI CHÍNH, VẬN HÀNH & PHÂN QUYỀN (UC-06 ĐẾN UC-10)

> **Dự án:** Mini Boarding House Management System (MBHMS)  
> **Tài liệu nguồn:** `docs/requirements/SRS.md`, `docs/diagrams/erd.dbml` (CP-01 Approved), `docs/CR-01_Change_Payment_Gateway_To_SePay.md`  
> **Quy chuẩn đặc tả:** Chuẩn UML 2.5 & Thiết kế kiểm thử phần mềm (Testing-Oriented Use Case Specification)  
> **Ngày lập:** 2026-11-22  

---

## MỤC LỤC
- [UC-06: Nhập Chỉ số Điện Offline & Tự động Đồng bộ](#uc-06--nhập-chỉ-số-điện-offline--tự-động-đồng-bộ)
- [UC-07: Tự động Sinh Hóa đơn Hàng tháng & Quản lý Phụ thu](#uc-07--tự-động-sinh-hóa-đơn-hàng-tháng--quản-lý-phụ-thu)
- [UC-08: Thanh toán Hóa đơn qua SePay VietQR / Tiền mặt & Đối soát](#uc-08--thanh-toán-hóa-đơn-qua-sepay-vietqr--tiền-mặt--đối-soát)
- [UC-09: Báo cáo & Xử lý Sự cố / Bảo trì (Tickets)](#uc-09--báo-cáo--xử-lý-sự-cố--bảo-trì-tickets)
- [UC-10: Quản trị Tài khoản, Phân quyền BR-14 & Xem Dashboard/Báo cáo](#uc-10--quản-trị-tài-khoản-phân-quyền-br-14--xem-dashboardbáo-cáo)

---

## UC-06: Nhập Chỉ số Điện Offline & Tự động Đồng bộ

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-06`
- **Tên Use Case:** Nhập Chỉ số Điện Offline & Tự động Đồng bộ
- **Mức độ ưu tiên:** Must-have (`FR-15`, `FR-16`, `FR-18`), Should-have (`FR-17`, `FR-20`)
- **Tác nhân chính (Primary Actor):**
  - **Manager (Quản lý dãy):** Đi thực địa từng phòng, đọc và ghi chỉ số công tơ trên thiết bị di động.
- **Tác nhân phụ (Secondary Actor):**
  - **System:** Tự động tính số kWh tiêu thụ, cảnh báo vượt ngưỡng và thực hiện đồng bộ ngầm khi có mạng.
- **Điều kiện tiên quyết (Preconditions):**
  - Quản lý đã đăng nhập; đã tải sẵn danh sách phòng của dãy về bộ nhớ cục bộ (Local Storage/Dexie.js).
  - Phòng đang trong kỳ chốt điện (thường từ ngày 25 đến ngày 27 hàng tháng).

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `ElectricityReadings`, `Rooms`, `Users`.
- **Ràng buộc toàn vẹn & Khóa:**
  - `(ElectricityReadings.RoomId, ElectricityReadings.BillingMonth)` là cặp khóa `UNIQUE` (mỗi phòng chỉ có đúng 1 bản ghi điện/tháng).
  - `ElectricityReadings.ClientSyncId` (UUID) là khóa `UNIQUE` chống ghi trùng lặp khi Sync dữ liệu ngoại tuyến (`FR-18`, `NFR-09`).
  - `ElectricityReadings.RecordedByUserId -> Users.Id` (Ghi nhận người đo phục vụ truy vết).
- **Trạng thái lưu trữ:** `PENDING_SYNC` (trong IndexedDB) $\rightarrow$ `SYNCED` (trên PostgreSQL).

### 3. Luồng sự kiện chính (Main Success Flow - Trực tuyến)
1. **Mở danh sách đo điện:** Quản lý mở ứng dụng trên điện thoại di động $\rightarrow$ Chọn Dãy phụ trách $\rightarrow$ Hệ thống hiển thị danh sách phòng kèm `OldIndex` (chỉ số cũ của tháng trước).
2. **Nhập chỉ số mới (`FR-15`):** Quản lý đi đến trước công tơ phòng A101 $\rightarrow$ Nhập số điện mới (`NewIndex`) $\rightarrow$ (Tùy chọn) Chụp ảnh công tơ đính kèm (`MeterPhotoKey`).
3. **Tự động tính toán (`<<include>>` Inc_Kwh - FR-16, BR-01):**
   - Hệ thống tự động tính: $\text{UsageKwh} = \text{NewIndex} - \text{OldIndex}$.
   - Ràng buộc: $\text{NewIndex} \ge \text{OldIndex}$.
4. **Lưu dữ liệu:** Quản lý bấm "Lưu chỉ số" $\rightarrow$ Ứng dụng gửi HTTP POST lên Backend $\rightarrow$ Bản ghi được lưu vào PostgreSQL $\rightarrow$ Ứng dụng đánh dấu tick xanh "Đã ghi số điện" cho phòng A101.

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [ALT-06.1] Chế độ Ngoại tuyến khi mất sóng Internet (`<<extend>>` Ext_Offline - FR-18, NFR-09)
- **Điều kiện kích hoạt:** Quản lý đi vào khu vực hành lang kín, tầng hầm hoặc nhà trọ mất kết nối Wi-Fi/4G (`navigator.onLine === false` hoặc request timeout).
- **Luồng xử lý ngoại tuyến:**
  1. Ứng dụng tự động sinh một mã định danh ngẫu nhiên `ClientSyncId` dạng UUID v4.
  2. Ghi bản ghi vào IndexedDB cục bộ (thư viện **Dexie.js**): `{ ClientSyncId, RoomId, BillingMonth, OldIndex, NewIndex, UsageKwh, RecordedAt, SyncStatus: 'PENDING_SYNC' }`.
  3. Giao diện hiển thị biểu tượng "Đám mây có dấu chấm than cam: Đã lưu tạm trên máy (Chờ mạng)".
  4. Quản lý tiếp tục đi ghi số điện các phòng tiếp theo hoàn toàn mượt mà mà không bị gián đoạn.
  5. Khi thiết bị có kết nối Internet trở lại (`window.addEventListener('online')`), Background Service của Frontend tự động gửi mảng bản ghi chờ lên API `POST /api/electricity-readings/sync`.
  6. Backend duyệt từng bản ghi: Nhờ khóa `UNIQUE(ClientSyncId)`, nếu bản ghi đã tồn tại thì bỏ qua (Idempotent), nếu chưa có thì Insert vào DB và trả về kết quả thành công $\rightarrow$ Giao diện đổi sang tick xanh đã đồng bộ.

#### [ALT-06.2] Cảnh báo tiêu thụ điện tăng đột biến (`<<extend>>` Ext_Abnormal - FR-17)
- **Điều kiện kích hoạt:** $\text{UsageKwh} > 2 \times \text{Trung bình cộng UsageKwh 3 tháng gần nhất}$.
- **Xử lý hệ thống:** Ứng dụng bật hộp thoại cảnh báo viền vàng/đỏ: *"Cảnh báo: Lượng điện tiêu thụ tháng này ([UsageKwh] kWh) tăng vọt hơn 200% so với trung bình 3 tháng trước ([TB] kWh). Bạn có chắc chắn chỉ số nhập đúng không?"*.
  - Nếu Quản lý kiểm tra thấy sai $\rightarrow$ Nhập lại chỉ số.
  - Nếu Quản lý kiểm tra đồng hồ quay đúng $\rightarrow$ Bấm "Xác nhận đúng", hệ thống đánh dấu `IsAbnormal = true` để lưu vết phục vụ giải trình với khách thuê sau này.

#### [EXC-06.1] Chỉ số mới nhỏ hơn chỉ số cũ (Violation BR-01)
- **Điều kiện kích hoạt:** Quản lý gõ nhầm $\text{NewIndex} < \text{OldIndex}$ (ví dụ chỉ số cũ 1500, gõ nhầm 1400).
- **Xử lý hệ thống:** Báo lỗi ngay lập tức tại ô nhập: *"Chỉ số mới không thể nhỏ hơn chỉ số cũ (1500 kWh). Vui lòng kiểm tra lại!"*. Chặn không cho bấm nút Lưu.

#### [TEST-06] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **Offline Simulation Test:** Bật chế độ Network Offline trong Chrome DevTools $\rightarrow$ Nhập 5 phòng $\rightarrow$ Kiểm tra dữ liệu nằm trong Dexie.js $\rightarrow$ Bật lại Online $\rightarrow$ Xác nhận 5 bản ghi tự động đẩy lên PostgreSQL trong vòng 2 giây.
- **Idempotency Test:** Gửi trùng lặp 1 payload sync 2 lần liên tiếp $\rightarrow$ Kết quả lần 2 trả về 200 OK nhưng không sinh bản ghi thừa trong cơ sở dữ liệu.

---

## UC-07: Tự động Sinh Hóa đơn Hàng tháng & Quản lý Phụ thu

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-07`
- **Tên Use Case:** Tự động Sinh Hóa đơn Hàng tháng & Quản lý Phụ thu
- **Mức độ ưu tiên:** Must-have (`FR-21`, `FR-22`, `FR-24`, `FR-27`, `FR-28`), Should-have (`FR-23`, `FR-29`)
- **Tác nhân chính (Primary Actor):**
  - **System Scheduler (Cronjob tự động):** Kích hoạt sinh hóa đơn định kỳ ngày 28.
- **Tác nhân phụ (Secondary Actor):**
  - **Owner / Manager:** Xem xét hóa đơn nháp, thêm các khoản phụ thu/giảm trừ phát sinh.
  - **Tenant:** Nhận thông báo hóa đơn.
- **Điều kiện tiên quyết (Preconditions):**
  - Đến thời điểm 00:00:00 ngày 28 hàng tháng; Toàn bộ 64 phòng đã có chỉ số điện của tháng đó.

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `Invoices`, `InvoiceExtraFees`, `Contracts`, `ElectricityReadings`, `AuditLogs`.
- **Ràng buộc khóa chính / khóa ngoại:**
  - `Invoices.ContractId -> Contracts.Id`
  - `Invoices.RoomId -> Rooms.Id`
  - `InvoiceExtraFees.InvoiceId -> Invoices.Id`
  - `Invoices.InvoiceCode` là khóa `UNIQUE` (Mã hóa đơn dùng làm nội dung chuyển khoản VietQR, ví dụ: "HD202611A101").
- **Vòng đời 5 trạng thái hóa đơn (`Invoices.Status`):**
  - `DRAFT`: Hóa đơn nháp mới sinh ngày 28, đang chờ quản lý rà soát phụ thu.
  - `SENT`: Đã phát hành chính thức, gửi email và in-app cho khách thuê.
  - `PAID`: Đã thanh toán đầy đủ (qua SePay VietQR hoặc tiền mặt).
  - `OVERDUE`: Quá hạn sau ngày 05 tháng tiếp theo (`BR-08`).
  - `CANCELLED`: Hóa đơn bị hủy do sai lệch hoặc giải tỏa hợp đồng.

### 3. Luồng sự kiện chính (Main Success Flow)
1. **Cronjob kích hoạt (`FR-21`, `BR-07`):** Đúng 00:00:00 ngày 28 hàng tháng, máy chủ kích hoạt Background Worker sinh hóa đơn.
2. **Quét dữ liệu & Tính toán:** Worker quét tất cả hợp đồng `Status == ACTIVE` của 64 phòng và lấy chỉ số điện tương ứng trong `ElectricityReadings`.
3. **Lưu Snapshot giá dịch vụ (`<<include>>` Inc_Snapshot - BR-01 đến BR-05):**
   - Tiền phòng: `RoomPriceSnapshot = Contract.MonthlyRent`.
   - Tiền điện: `ElectricityAmount = ElectricityUsageKwh * 3.500đ` (`BR-01`).
   - Tiền nước: `WaterAmount = Contract.NumberOfOccupants * 100.000đ` (`BR-02`).
   - Tiền Internet: `InternetAmount = Contract.NumberOfOccupants * 50.000đ` (`BR-03`).
   - Tiền rác: `WasteAmount = 20.000đ` cố định theo phòng (`BR-04`).
   - Tiền giữ xe: `ParkingAmount = Contract.VehicleCount * 100.000đ` (`BR-05`).
   - Tổng tiền: $\text{TotalAmount} = \text{Tiền phòng} + \text{Điện} + \text{Nước} + \text{Net} + \text{Rác} + \text{Xe} + \text{Phụ phí}$.
4. **Bulk Insert tối ưu hiệu năng (`NFR-02`):** Hệ thống chèn 64 bản ghi hóa đơn trong thời gian $< 30$ giây nhờ Composite Index `idx_invoices_month_status`. Trạng thái ban đầu: `DRAFT`.
5. **Rà soát & Phát hành (`FR-24`):** Quản lý kiểm tra danh sách hóa đơn nháp, bấm "Phát hành hóa đơn hàng loạt" $\rightarrow$ Trạng thái chuyển sang `SENT` $\rightarrow$ Tự động gửi Email qua Resend kèm file chi tiết và bắn thông báo In-app cho khách thuê.
6. **Hạn nộp tiền (`BR-08`):** Cột `DueDate` được ấn định là ngày 05 của tháng tiếp theo.

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [ALT-07.1] Thêm/sửa khoản phụ thu trên Hóa đơn Nháp (`<<extend>>` Ext_Fee - FR-23)
- **Điều kiện kích hoạt:** Hóa đơn đang ở trạng thái `DRAFT` và phát sinh chi phí đền bù hư hỏng cơ sở vật chất (ví dụ làm vỡ gương, hỏng khóa) hoặc giảm trừ khuyến mãi.
- **Luồng xử lý:** Quản lý mở hóa đơn $\rightarrow$ Nhấn "Thêm phụ thu/giảm trừ" $\rightarrow$ Nhập Tên khoản phí, Số tiền (+/-) và Mô tả $\rightarrow$ Lưu vào bảng `InvoiceExtraFees` $\rightarrow$ Hệ thống tự động cập nhật lại `ExtraFeesAmount` và tính lại `TotalAmount` của hóa đơn.

#### [ALT-07.2] Tự động chuyển Quá hạn sau ngày 05 (`<<include>>` Inc_Overdue - FR-28, BR-08)
- Vào lúc 00:00:01 ngày 06 tháng tiếp theo, Background Worker quét tất cả hóa đơn có `Status == SENT` và `CurrentDate > DueDate`.
- Hệ thống tự động chuyển `Status = OVERDUE`, bắn thông báo nhắc nợ in-app và gửi email nhắc thanh toán (`FR-37`).
- **Lưu ý nghiệp vụ (`BR-09`):** Hệ thống không tự động cộng dồn tiền phạt lãi chậm nộp trong phiên bản 1.0.

#### [ALT-07.3] Ghi vết Audit Log khi sửa/xóa hóa đơn (`<<include>>` Inc_Audit - NFR-11)
- Bất kỳ thao tác chỉnh sửa phụ phí hoặc hủy hóa đơn nào cũng được ghi vết tự động vào bảng `AuditLogs` (lưu JSON snapshot cũ/mới, người thực hiện, thời điểm).

#### [TEST-07] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **Benchmark Performance Test:** Đo thời gian thực thi của tác vụ sinh 64 hóa đơn trên môi trường test database $\rightarrow$ Đạt mục tiêu $< 30$ giây (`NFR-02`).
- **Calculation Accuracy Test:** Kiểm tra công thức cộng tiền 6 khoản dịch vụ đạt độ chính xác số học 100% đến từng đơn vị VNĐ.

---

## UC-08: Thanh toán Hóa đơn qua SePay VietQR / Tiền mặt & Đối soát

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-08`
- **Tên Use Case:** Thanh toán Hóa đơn qua SePay VietQR / Tiền mặt & Đối soát
- **Mức độ ưu tiên:** Must-have (`FR-25`, `FR-26`, theo `CR-01`)
- **Tác nhân chính (Primary Actor):**
  - **Tenant (Khách thuê):** Người thanh toán hóa đơn.
- **Tác nhân phụ (Secondary Actor):**
  - **SePay Gateway (`<<system>>`):** Cổng thanh toán quét biến động số dư ngân hàng và bắn Webhook.
  - **Manager:** Xác nhận khi khách nộp tiền mặt trực tiếp.
- **Điều kiện tiên quyết (Preconditions):**
  - Hóa đơn ở trạng thái `SENT` hoặc `OVERDUE`.

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `Invoices`, `PaymentTransactions`, `Notifications`.
- **Ràng buộc khóa chính / Khóa đối soát:**
  - `PaymentTransactions.ExternalTransactionId`: Khóa `UNIQUE` lưu Transaction ID từ SePay / Ngân hàng (chống lặp Webhook theo `CR-01`).
  - `PaymentTransactions.InvoiceId -> Invoices.Id`.
- **Trạng thái đích:** `Invoices.Status = PAID`, `Invoices.PaidAt = now()`.

### 3. Luồng sự kiện chính (Main Flow - Thanh toán qua SePay VietQR)
1. **Khách mở hóa đơn:** Khách thuê đăng nhập mobile web $\rightarrow$ Mở mục "Hóa đơn của tôi" $\rightarrow$ Nhấn "Thanh toán ngay".
2. **Sinh mã VietQR động:** Hệ thống hiển thị mã **VietQR động chuẩn NAPAS247** được tích hợp qua SePay API:
   - Ngân hàng thụ hưởng & Số tài khoản của Chủ trọ.
   - Số tiền chính xác: `TotalAmount` (VNĐ).
   - Nội dung chuyển khoản cố định bắt buộc: `InvoiceCode` (ví dụ: `HD202611A101`).
3. **Chuyển khoản:** Khách thuê dùng ứng dụng ngân hàng bất kỳ (Vietcombank, MB, Techcombank...) quét mã QR $\rightarrow$ Hệ thống ngân hàng tự động điền đúng số tiền và nội dung $\rightarrow$ Khách bấm xác nhận chuyển khoản thành công.
4. **Nhận Webhook từ SePay (`CR-01`):**
   - Trong vòng 1 đến 3 giây, SePay ghi nhận biến động số dư và gửi HTTP POST Webhook đến Backend API: `POST /api/webhooks/sepay`.
   - Payload chứa: `transaction_id`, `amount_in`, `transaction_date`, `transaction_content`.
5. **Xác thực bảo mật & Đối soát tự động (`<<include>>` Inc_Reconcile):**
   - Backend xác thực Secret API Key trong Authorization Header của SePay.
   - Bóc tách nội dung `transaction_content` để tìm mã hóa đơn `InvoiceCode`.
   - Tìm kiếm hóa đơn tương ứng trong bảng `Invoices`.
   - Kiểm tra `amount_in == Invoices.TotalAmount`.
6. **Cập nhật giao dịch:**
   - Ghi bản ghi vào `PaymentTransactions`: Lưu `ExternalTransactionId`, `Amount`, `PaymentMethod = SEPAY_VIETQR`, và lưu toàn bộ JSON webhook vào `GatewayResponsePayload`.
   - Cập nhật `Invoices`: `Status = PAID`, `PaidAt = TransactionDate`, `PaymentMethod = SEPAY_VIETQR`.
7. **Thông báo hoàn tất:** Hệ thống bắn thông báo tức thì (Real-time In-app Notification) cho cả Khách thuê và Quản lý: *"Hóa đơn [Mã HĐ] đã được thanh toán thành công qua VietQR"*.

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [ALT-08.1] Thanh toán bằng Tiền mặt trực tiếp (`<<extend>>` UC08_Cash - FR-25)
- **Điều kiện kích hoạt:** Khách thuê không dùng tài khoản ngân hàng, mang tiền mặt trực tiếp nộp cho Quản lý dãy.
- **Luồng xử lý:** Quản lý đếm tiền $\rightarrow$ Mở hóa đơn của khách trên hệ thống $\rightarrow$ Nhấn nút "Xác nhận thu tiền mặt" $\rightarrow$ Nhập ghi chú (nếu có) $\rightarrow$ Hệ thống ghi bản ghi `PaymentTransactions` với `PaymentMethod = CASH`, cập nhật hóa đơn sang `PAID` và ghi nhận Quản lý thực hiện.

#### [EXC-08.1] SePay gửi Webhook trùng lặp (Duplicate Webhook Defense)
- **Điều kiện kích hoạt:** Do độ trễ mạng, SePay gọi lại Webhook cho cùng 1 giao dịch ngân hàng lần thứ 2.
- **Xử lý hệ thống:** Backend kiểm tra bảng `PaymentTransactions`: Khóa `UNIQUE(ExternalTransactionId)` phát hiện giao dịch đã được xử lý $\rightarrow$ Lập tức bỏ qua logic cộng tiền và trả về HTTP **`200 OK`** cho SePay để dừng việc gửi lại, ngăn chặn tuyệt đối lỗi cộng tiền 2 lần.

#### [EXC-08.2] Khách chuyển sai số tiền hoặc sai cú pháp nội dung
- **Điều kiện kích hoạt:** Khách sửa tay nội dung chuyển khoản khiến hệ thống không tìm thấy `InvoiceCode`, hoặc chuyển thiếu tiền.
- **Xử lý hệ thống:** Backend ghi nhận giao dịch vào bảng chờ đối soát với trạng thái `PENDING_REVIEW`, gửi email cảnh báo cho Owner kèm thông tin giao dịch để đối soát thủ công bằng tay.

#### [TEST-08] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **Webhook Security Test:** Gửi mock request đến Webhook endpoint với Secret Key sai $\rightarrow$ Bắt buộc trả về `401 Unauthorized`.
- **E2E Payment Test:** Giả lập luồng từ sinh mã VietQR $\rightarrow$ gọi Webhook $\rightarrow$ hóa đơn chuyển `PAID` trong $< 2$ giây.

---

## UC-09: Báo cáo & Xử lý Sự cố / Bảo trì (Tickets)

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-09`
- **Tên Use Case:** Báo cáo & Xử lý Sự cố / Bảo trì (Tickets)
- **Mức độ ưu tiên:** Must-have (`FR-30`, `FR-31`, `FR-32`, `FR-33`, `FR-35`), Should-have (`FR-34`)
- **Tác nhân chính (Primary Actor):**
  - **Tenant:** Người tạo ticket báo cáo hư hỏng đồ đạc, phòng ốc.
- **Tác nhân phụ (Secondary Actor):**
  - **Manager / Owner:** Tiếp nhận, chỉ đạo sửa chữa và cập nhật tiến độ.
- **Điều kiện tiên quyết (Preconditions):**
  - Khách thuê đang ở trạng thái thuê phòng thực tế.

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `Tickets`, `TicketComments`, `Rooms`, `Tenants`, `Notifications`.
- **Vòng đời 4 trạng thái sự cố (`Tickets.Status` theo `FR-31`):**
  - `NEW`: Mới tạo, chờ ban quản lý tiếp nhận.
  - `IN_PROGRESS`: Quản lý/Thợ đang trong quá trình kiểm tra, sửa chữa.
  - `RESOLVED`: Đã sửa xong thiết bị, chờ khách thuê nghiệm thu.
  - `CLOSED`: Khách thuê hoặc Quản lý đã đóng ticket hoàn tất.

### 3. Luồng sự kiện chính (Main Success Flow)
1. **Tạo ticket (`FR-30`):** Khách thuê vào ứng dụng $\rightarrow$ Chọn "Báo cáo sự cố" $\rightarrow$ Nhập Tiêu đề (vd: "Hỏng vòi sen nhà tắm"), Mô tả chi tiết, Mức độ nghiêm trọng (`LOW`, `MEDIUM`, `HIGH`, `URGENT`) $\rightarrow$ Đính kèm tối đa 3 ảnh chụp hiện trường hư hỏng $\rightarrow$ Nhấn "Gửi yêu cầu".
2. **Tiếp nhận & Chuyển trạng thái:** Hệ thống lưu ticket với mã duy nhất `TicketCode` (vd: `TK-202611-001`), trạng thái `NEW`. Bắn thông báo In-app cho Quản lý phụ trách dãy.
3. **Xử lý sự cố (`FR-33`):** Quản lý mở ticket $\rightarrow$ Chuyển trạng thái sang `IN_PROGRESS` $\rightarrow$ Nhập bình luận thông báo: *"Đã hẹn thợ sửa ống nước đến vào 14:00 chiều nay"*.
4. **Nghiệm thu (`RESOLVED`):** Sau khi thợ sửa xong, Quản lý đổi trạng thái sang `RESOLVED`. Hệ thống tự động gửi thông báo cho Khách thuê.
5. **Đóng ticket & Đánh giá (`<<extend>>` Ext_Rating - FR-34):** Khách thuê kiểm tra vòi sen hoạt động tốt $\rightarrow$ Nhấn "Xác nhận & Đóng yêu cầu" $\rightarrow$ Ticket chuyển sang `CLOSED` $\rightarrow$ Khách chọn đánh giá từ 1 đến 5 sao (`Rating`) kèm nhận xét chất lượng phục vụ.

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [ALT-09.1] Khách khiếu nại sau khi sửa
- Khách kiểm tra thấy thiết bị vẫn chưa khắc phục được $\rightarrow$ Khách bình luận phản ánh vào ticket $\rightarrow$ Quản lý chuyển trạng thái ngược lại `IN_PROGRESS` để tiếp tục xử lý.

#### [EXC-09.1] Quản lý dãy khác can thiệp ticket (Violation BR-14)
- Manager Dãy B mở danh sách ticket của Dãy A $\rightarrow$ Hệ thống lọc dữ liệu qua `Buildings.ManagerId`, chỉ trả về danh sách ticket của Dãy B. Nếu gọi trực tiếp API theo ID ticket của dãy khác $\rightarrow$ Bị chặn `403 Forbidden`.

#### [TEST-09] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **State Transition Test:** Kiểm thử đủ các bước chuyển đổi: `NEW -> IN_PROGRESS -> RESOLVED -> CLOSED`.
- **Photo Limit Test:** Kiểm thử upload 1 ảnh, 3 ảnh (PASS) và 4 ảnh (Báo lỗi validation).

---

## UC-10: Quản trị Tài khoản, Phân quyền BR-14 & Xem Dashboard/Báo cáo

### 1. Thông tin chung & Tác nhân (Actors & Preconditions)
- **Mã Use Case:** `UC-10`
- **Tên Use Case:** Quản trị Tài khoản, Phân quyền BR-14 & Xem Dashboard/Báo cáo
- **Mức độ ưu tiên:** Must-have (`FR-36`, `FR-39`, `FR-40`, `FR-44`, `FR-45`, `FR-47`), Should-have (`FR-41`, `FR-43`, `FR-46`, `FR-48`)
- **Tác nhân chính (Primary Actor):**
  - **Owner (Chủ trọ):** Toàn quyền xem báo cáo tài chính tổng hợp và quản trị tài khoản Manager.
- **Tác nhân phụ (Secondary Actor):**
  - **Manager / Tenant / Guest:** Đăng nhập và thao tác trong giới hạn quyền hạn được quy định.
- **Điều kiện tiên quyết (Preconditions):**
  - Người dùng có tài khoản đã được kích hoạt trong hệ thống.

### 2. Đối tượng tác động & Bảng dữ liệu (Target Tables & States)
- **Thực thể ERD CP-01:** `Users`, `Buildings`, `Invoices`, `Rooms`, `Tickets`, `Notifications`.
- **Ràng buộc bảo mật & Hiệu năng:**
  - Mật khẩu lưu trữ dạng `PasswordHash` bằng thuật toán **Bcrypt work factor $\ge 10$** (`NFR-04`).
  - Toàn bộ API kiểm tra xác thực qua **JWT Token** (`NFR-05`).
  - Dashboard chính tải xong trong thời gian $< 3$ giây cho 64 phòng (`NFR-01`).

### 3. Luồng sự kiện chính (Main Success Flow)
1. **Đăng nhập (`FR-45`, `NFR-04`):**
   - Người dùng nhập Email và Mật khẩu trên trang `login`.
   - Hệ thống xác thực hash Bcrypt $\rightarrow$ Sinh JWT Token chứa Claim: `UserId`, `Email`, `Role` (`OWNER`, `MANAGER`, `TENANT`).
2. **Điều hướng phân quyền theo Role (`BR-14`):**
   - **Nếu là Owner:** Điều hướng về Dashboard tổng quan hệ thống.
   - **Nếu là Manager:** Điều hướng về Dashboard phạm vi dãy được gán.
   - **Nếu là Tenant:** Điều hướng về Portal cá nhân (Hóa đơn & Hợp đồng).
3. **Xem Dashboard thời gian thực (`FR-39`, `NFR-01`):**
   - Owner theo dõi tức thì 4 chỉ số KPI quan trọng:
     1. Tỷ lệ lấp đầy phòng (%)
     2. Doanh thu tháng hiện tại (VNĐ)
     3. Số hóa đơn quá hạn nợ tiền
     4. Số ticket sự cố đang mở
   - Toàn bộ số liệu tổng hợp được tính toán và trả về trong thời gian $< 3$ giây (`NFR-01`).
4. **Báo cáo Doanh thu & Công nợ (`FR-40`, `FR-41`):**
   - Owner xem biểu đồ cột trực quan doanh thu 12 tháng gần nhất (sử dụng thư viện Recharts).
   - Xem danh sách chi tiết công nợ quá hạn sắp xếp theo số ngày trễ giảm dần.
5. **Xuất báo cáo tài chính ra Excel (`FR-43`):**
   - Owner nhấn "Xuất Excel" $\rightarrow$ Hệ thống xuất tệp `.xlsx` chuẩn định dạng VNĐ và tải về máy.

### 4. Luồng phụ & Xử lý ngoại lệ (Alternative & Exception Flows)

#### [ALT-10.1] Owner tạo tài khoản Manager & Phân quyền dãy (FR-47, BR-14)
- Owner vào menu "Quản lý Nhân sự" $\rightarrow$ Nhập thông tin Quản lý mới (Email, Họ tên, SĐT) $\rightarrow$ Chọn Dãy phụ trách (Dãy A, B hoặc C) $\rightarrow$ Hệ thống tạo User và gán `Buildings.ManagerId = NewUserId`.

#### [ALT-10.2] Kích hoạt tài khoản & Quên mật khẩu (FR-44, FR-46)
- Khách thuê mới nhận email kích hoạt $\rightarrow$ Nhấp link chứa `ActivationToken` $\rightarrow$ Đặt mật khẩu lần đầu $\rightarrow$ Kích hoạt tài khoản.
- Quên mật khẩu $\rightarrow$ Nhập email $\rightarrow$ Hệ thống gửi link chứa token one-time có thời hạn 15 phút để đổi mật khẩu mới.

#### [EXC-10.1] Manager gọi API xem báo cáo doanh thu tổng (Violation BR-14, NFR-05)
- Manager gửi request tới `GET /api/reports/revenue-summary`.
- Backend kiểm tra Policy: Chỉ cho phép Role `OWNER`.
- Trả về ngay lập tức mã lỗi **`403 Forbidden`** kèm thông báo: `"Chỉ Chủ trọ mới có quyền xem báo cáo tài chính tổng thể"`.

#### [TEST-10] Ghi chú kịch bản kiểm thử (Test Design Notes)
- **Role-Based Authorization Test (Matrix Test):** Kiểm thử ma trận truy cập: Thử gọi từng endpoint API với Token của Guest, Tenant, Manager, Owner và xác nhận mã HTTP phản hồi đúng chuẩn (`200 OK`, `401 Unauthorized`, `403 Forbidden`).
- **Benchmark Dashboard Load Test:** Đo thời gian gọi API `GET /api/dashboard/stats` với dữ liệu 64 phòng và 12 tháng hóa đơn $\rightarrow$ Thời gian phản hồi phải $\le 1.5\text{s}$ (vượt chuẩn NFR-01 $< 3\text{s}$).
