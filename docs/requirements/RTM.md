# REQUIREMENT TRACEABILITY MATRIX (RTM)
# Ma Trận Truy Vết Yêu Cầu - Hệ Thống Quản Lý Nhà Trọ Mini (MBHMS)

> **Dự án:** Mini Boarding House Management System (MBHMS)  
> **Tài liệu nguồn:** `docs/MBHMS_SRS_v1.0.md` (Official Baseline), `docs/03_data_dictionary.md`, `docs/planning/MASTER_PLAN.md`  
> **Người lập:** Solo Developer / BA  
> **Phiên bản:** 1.5 (Chốt Giai đoạn 5 — Sprint 3 `v0.5-phase5`: 48/48 FRs 100% MVP Complete)  
> **Ngày cập nhật:** 13/01/2027  

---

## 1. Mục Đích & Nguyên Tắc Truy Vết (Traceability Goals)

Tài liệu này đóng vai trò là chiếc cầu nối kỹ thuật hai chiều (Bidirectional Traceability) giữa:
1. **Yêu cầu nghiệp vụ của khách hàng** (SRS v1.0).
2. **Kiến trúc hệ thống & Thiết kế Cơ sở dữ liệu** (Entities, Clean Architecture).
3. **Kế hoạch triển khai mã nguồn theo Sprint** (Lộ trình 16 tuần / 80 ngày).
4. **Tiêu chí nghiệm thu & Kiểm thử** (Test Cases, Quality Gate).

---

## 2. Ma Trận Truy Vết Yêu Cầu Chức Năng (FR-01 đến FR-48)

*Quy ước mức ưu tiên MoSCoW:* **[M]** = Must-have (Bắt buộc cho MVP) | **[S]** = Should-have (Làm sau khi xong M)

### 2.1. Module 1: Quản lý Nhà & Phòng (Room & Building Management)
| Mã FR | Tên Yêu Cầu | MoSCoW | Actor | Thực Thể (Entities) | Quy Tắc BR | Triển Khai (Sprint / Ngày) | Phương Pháp Kiểm Chứng |
| :---: | :--- | :---: | :---: | :--- | :---: | :---: | :--- |
| **FR-01** | Tạo/sửa/xóa Dãy trọ | **[M]** | Owner | `Buildings` (`ManagerId`) | BR-14 | ✅ Sprint 1 / Ngày 28 | API CRUD Test + UI Form Test (`BuildingAndRoomTests`) |
| **FR-02** | Tạo/sửa/xóa Phòng trọ | **[M]** | Owner, Manager | `Rooms`, `Buildings` | BR-10, BR-14 | ✅ Sprint 1 / Ngày 28 | API CRUD Test + Role Scope Check (`BuildingAndRoomTests`) |
| **FR-03** | Hỗ trợ 3 loại phòng: Đơn (1), Đôi (2), Gia đình (3-4) | **[M]** | Owner | `Rooms` (`RoomType`, `MaxOccupants`) | BR-06, BR-10 | ✅ Sprint 1 / Ngày 28 | Unit test logic kiểm tra sức chứa phòng (`BuildingAndRoomTests`) |
| **FR-04** | 4 trạng thái phòng: Trống, Đang thuê, Đặt cọc, Bảo trì | **[M]** | Owner, Manager | `Rooms` (`Status`) | BR-10 | ✅ Sprint 1 / Ngày 28 | State transition validation test (`BuildingAndRoomTests`) |
| **FR-05** | Sơ đồ phòng dạng Grid màu theo trạng thái | **[M]** | Owner, Manager | `Rooms`, `Buildings` | BR-14, NFR-01 | ✅ Sprint 1 / Ngày 29 | UI component render test + Grid API test (`RoomGridAndImagesTests`) |
| **FR-06** | Upload tối đa 5 ảnh/phòng ($\le$ 5MB/ảnh) | **[S]** | Owner, Manager | `RoomImages`, Bucket `public-rooms` | - | ✅ Sprint 1 / Ngày 29 | Upload/delete/primary + chặn > 5 ảnh & > 5MB (`RoomGridAndImagesTests`) |

---

### 2.2. Module 2: Khách Thuê & Hợp Đồng (Tenant & Contract Management)
| Mã FR | Tên Yêu Cầu | MoSCoW | Actor | Thực Thể (Entities) | Quy Tắc BR | Triển Khai (Sprint / Ngày) | Phương Pháp Kiểm Chứng |
| :---: | :--- | :---: | :---: | :--- | :---: | :---: | :--- |
| **FR-07** | Tạo hồ sơ khách thuê (CCCD, SĐT, ảnh CCCD) | **[M]** | Owner, Manager | `Tenants`, `Users` | BR-13, NFR-06 | ✅ Sprint 1 / Ngày 30 | Check ràng buộc unique CCCD 12 số + Signed URL 15 phút (`TenantManagementTests`) |
| **FR-08** | Tạo hợp đồng thuê phòng | **[M]** | Owner, Manager | `Contracts`, `ContractMembers`, `Rooms` | BR-05, BR-06, BR-10, BR-12 | ✅ Sprint 1 / Ngày 31 | Test chặn tạo HĐ vượt sức chứa `1/2/4`, phòng không trống & `BR-14` (`ContractCreationTests`) |
| **FR-09** | Upload file hợp đồng PDF đã ký ($\le$ 10MB) | **[M]** | Owner, Manager | `Contracts` (`SignedPdfKey`), `private-documents` | NFR-06 | ✅ Sprint 1 / Ngày 32 | Test upload PDF `<= 10MB` vào `private-documents`, Signed URL `900s` & `AuditLog` (`ContractPdfAndTenantReadTests`) |
| **FR-10** | Gia hạn hợp đồng (nối tiếp, giữ lịch sử) | **[M]** | Owner, Manager | `Contracts` (`PreviousContractId`) | BR-14, NFR-11 | ✅ Sprint 1 / Ngày 33 | Test sinh HĐ mới `ACTIVE` trỏ `PreviousContractId`, sao chép thành viên, đóng HĐ cũ `EXPIRED`, chặn gia hạn lặp `409` (`ContractRenewAndTerminateTests`) |
| **FR-11** | Chấm dứt HĐ trước hạn & xử lý phạt cọc | **[M]** | Owner, Manager | `Contracts`, `Rooms` | BR-11, BR-14, NFR-11 | ✅ Sprint 1 / Ngày 33 | Unit test tính hoàn cọc 100% (`>= 30` ngày) vs khấu trừ 50% (`< 30` ngày), đổi phòng `EMPTY`/`MAINTENANCE` & `AuditLogs` (`ContractRenewAndTerminateTests`) |
| **FR-12** | Tự động đổi trạng thái phòng sang "Đang thuê" | **[M]** | Hệ thống | `Room` (Status) | BR-10 | ✅ Sprint 1 / Ngày 31 | Database transaction test khi tạo/kích hoạt HĐ & tự ghi `AuditLogs` (`ContractCreationTests`) |
| **FR-13** | Tự động nhắc trước 30 ngày khi HĐ sắp hết hạn | **[M]** | Hệ thống | `Contracts`, `Notifications` | BR-14, NFR-13 | ✅ Sprint 1 / Ngày 34 | Background Job hàng ngày lúc `08:00 UTC+7` + Idempotency + Nhắc trực tiếp trên màn hình `NOTE-05` (`ContractExpiryReminderTests`) |
| **FR-14** | Khách thuê xem hợp đồng của mình (chỉ đọc) | **[M]** | Tenant | `Contract`, `Tenant` | BR-14, NFR-05 | ✅ Sprint 1 / Ngày 32 | Role authorization check: Tenant chỉ đọc HĐ & PDF của mình, chặn `403` HĐ người khác & ghi (`ContractPdfAndTenantReadTests`) |

---

### 2.3. Module 3: Chỉ Số Điện & Nước (Utility Management)
| Mã FR | Tên Yêu Cầu | MoSCoW | Actor | Thực Thể (Entities) | Quy Tắc BR | Triển Khai (Sprint / Ngày) | Phương Pháp Kiểm Chứng |
| :---: | :--- | :---: | :---: | :--- | :---: | :---: | :--- |
| **FR-15** | Nhập chỉ số điện từng phòng theo tháng | **[M]** | Manager | `ElectricityReadings` | BR-01 | ✅ Sprint 2 / Ngày 36 | Form & Service validation: tự kế thừa `OldIndex`, chặn `NewIndex < OldIndex`, khóa khi HĐ đã phát hành (`ElectricityReadingTests`) |
| **FR-16** | Tự tính số kWh tiêu thụ = số mới - số cũ | **[M]** | Hệ thống | `ElectricityReadings` (`UsageKwh`) | BR-01 | ✅ Sprint 2 / Ngày 36 | Unit test tính `UsageKwh` & thành tiền `3.500đ/kWh` (`ElectricityReadingTests`) |
| **FR-17** | Cảnh báo điện tăng bất thường (> 200% TB 3 tháng) | **[S]** | Hệ thống | `ElectricityReadings` (`IsAbnormal`) | - | ✅ Sprint 2 / Ngày 36 | Test biên `200%` (bình thường) vs `201%` (cảnh báo) so với TB tối đa 3 kỳ trước (`ElectricityReadingTests`) |
| **FR-18** | Hỗ trợ nhập số điện Offline & tự động Auto-Sync | **[M]** | Manager | Dexie.js (`IndexedDB`) -> `ClientSyncId` | NFR-09 | ✅ Sprint 2 / Ngày 37 | API `POST /api/electricity-readings/sync-batch` Idempotent (`ClientSyncId`, `AlreadySyncedIds`, `FailedItems`, `AbnormalAlerts`) + Cache bảng điện & Auto-Sync `online` (`ElectricitySyncBatchTests`) |
| **FR-19** | Nước tính khoán theo đầu người trong HĐ | **[M]** | Hệ thống | `UtilityPriceSettings`, `Invoices`, `ContractMembers` | BR-02 | ✅ Sprint 2 / Ngày 38 | `UtilityFeeCalculator` + `GET/PUT /api/utility-prices` (Chủ nhà tùy chỉnh đơn giá) & `utility-preview` (`UtilityCalculationAndHistoryTests`) |
| **FR-20** | Xem lịch sử chỉ số điện 12 tháng gần nhất | **[S]** | Owner, Manager, Tenant | `ElectricityReadings` | BR-14 | ✅ Sprint 2 / Ngày 38 | `GET /api/rooms/{id}/electricity-history?months=12` (cắt 12 kỳ, khóa `BR-14`/`NFR-05`) + biểu đồ Recharts `RoomElectricityHistoryPanel` (`UtilityCalculationAndHistoryTests`) |

---

### 2.4. Module 4: Hóa Đơn & Thanh Toán (Billing & Payments)
| Mã FR | Tên Yêu Cầu | MoSCoW | Actor | Thực Thể (Entities) | Quy Tắc BR | Triển Khai (Sprint / Ngày) | Phương Pháp Kiểm Chứng |
| :---: | :--- | :---: | :---: | :--- | :---: | :---: | :--- |
| **FR-21** | Cronjob tự động sinh hóa đơn ngày 28 hàng tháng | **[M]** | Hệ thống | `Invoices`, `Contracts`, `ElectricityReadings` | BR-07, NFR-02 | ✅ Sprint 2 / Ngày 39 | `MonthlyInvoiceGenerationBackgroundService` (`00:00` ngày 28 UTC+7) + `POST /api/invoices/generate-monthly` + Benchmark 64 phòng `< 30s` (`InvoiceGenerationTests`) |
| **FR-22** | Cấu trúc hóa đơn đầy đủ các khoản mục | **[M]** | Hệ thống | `Invoices` (17 cột Snapshot) | BR-01 -> BR-05 | ✅ Sprint 2 / Ngày 39 | Unit test kiểm chứng 17 cột Snapshot bất biến theo `IUtilityPriceService`, `GET /api/invoices` & `/invoices` (`InvoiceGenerationTests`) |
| **FR-23** | Thêm/sửa khoản phụ thu trước khi phát hành | **[M]** | Owner, Manager | `Invoices` (`ExtraFeesAmount`), `InvoiceExtraFees` | NFR-11 | ✅ Sprint 2 / Ngày 40 | `POST/PUT/DELETE /api/invoices/{id}/extra-fees` (hỗ trợ phụ thu & giảm trừ trên `DRAFT`, chặn `TotalAmount < 0` & hóa đơn đã chốt, tự ghi `AuditLogs` `UPDATE`) + UI inline trên `/invoices` (`InvoiceExtraFeesTests`) |
| **FR-24** | Gửi hóa đơn qua Email (Resend) + In-app | **[M]** | Hệ thống | `Notifications`, Resend API | - | ✅ Sprint 2 / Ngày 41 | `POST /api/invoices/{id}/send` & `send-batch` (`DRAFT -> SENT`, `NotificationType.Invoice`, Email HTML 7 khoản mục chịu lỗi độc lập, `AuditLogs` `UPDATE`) + `/my-invoices` & `/portal` (`InvoicePublishingTests`) |
| **FR-25** | Khách thuê đóng tiền qua mã QR VietQR (SePay) hoặc đánh dấu "đã đóng tiền mặt" | **[M]** | Tenant, Manager | `Invoices` (`InvoiceCode`, `PaymentMethod`), `PaymentTransactions` | CR-01 | ✅ Sprint 2 / Ngày 42 | `GET /api/invoices/{id}/qr` (SePay VietQR động), `POST /api/invoices/{id}/mark-cash-paid` (`PaymentTransactions`, `Notifications`, Email biên lai, `AuditLogs`) & `InvoiceQrPaymentModal` $\le 3$ chạm (`InvoicePaymentTests`) |
| **FR-26** | Đối soát thanh toán tự động qua SePay Webhook (xác thực API Key/HMAC & bóc tách mã hóa đơn) | **[M]** | Hệ thống | `Invoices`, `PaymentTransactions` (`SEPAY_VIETQR`) | CR-01 | ✅ Sprint 2 / Ngày 43 | `POST /api/webhooks/sepay` (`[AllowAnonymous]` + `CryptographicOperations.FixedTimeEquals` `Apikey` auth `401`, Regex `HD\d{6}[A-Z0-9]+`, Idempotent `ExternalTransactionId`, 4 nhánh đối soát + cảnh báo `OWNER` + `AuditLogs` `PerformedByUserId = null` + `Notifications` & Email biên lai) (`SePayWebhookTests`) |
| **FR-27** | Hóa đơn có 4 trạng thái (Nháp, Đã gửi, Đã trả, Quá hạn) | **[M]** | Hệ thống | `Invoices` (`Status`: `DRAFT/SENT/PAID/OVERDUE`) | - | ✅ Sprint 2 / Ngày 44 | State machine validation test bảo toàn `DRAFT`/`PAID`/`CANCELLED`, chỉ chuyển `SENT -> OVERDUE` (`InvoiceOverdueTests`) |
| **FR-28** | Tự động chuyển Quá hạn sau ngày 5 tháng tiếp theo | **[M]** | Hệ thống | `Invoices` (`DueDate`), `Notifications` | BR-08, BR-09 | ✅ Sprint 2 / Ngày 44 | `InvoiceOverdueBackgroundService` (`00:05 UTC+7`) + `InvoiceOverdueService` (biên `23:59` ngày `05` vs `00:05` ngày `06`, không cộng lãi phạt `BR-09`, `AuditLogs` `PerformedByUserId = null`, nhắc nợ mốc `>= 3` ngày Idempotent `FR-37`) (`InvoiceOverdueTests`) |
| **FR-29** | In / Xuất hóa đơn ra file PDF chuẩn định dạng VNĐ | **[S]** | Owner, Manager, Tenant | `Invoices`, `QuestPDF` Renderer | NFR-12 | ✅ Sprint 2 / Ngày 45 | `GET /api/invoices/{id}/pdf` (`QuestPDF` A4 tiếng Việt VNĐ, `Content-Disposition: inline`, khóa `BR-14`/`FR-14` ẩn `DRAFT`) + `InvoicePdfInlinePanel` (`<iframe>` nhúng trực tiếp theo `NOTE-06`) (`InvoicePdfTests`, `Sprint2EndToEndLifecycleTests`) |

---

### 2.5. Module 5: Sự Cố & Bảo Trì (Ticket & Issue Management)
| Mã FR | Tên Yêu Cầu | MoSCoW | Actor | Thực Thể (Entities) | Quy Tắc BR | Triển Khai (Sprint / Ngày) | Phương Pháp Kiểm Chứng |
| :---: | :--- | :---: | :---: | :--- | :---: | :---: | :--- |
| **FR-30** | Khách tạo ticket sự cố kèm tối đa 3 ảnh | **[M]** | Tenant | `Tickets` (`ImageKey1..3`) | BR-14 | ✅ Sprint 3 / Ngày 46 | `POST/GET /api/tickets` & `GET /api/tickets/{id}` (khóa `TenantOnly`, tự gắn HĐ `ACTIVE`, chặn `> 3` ảnh & `> 5MB`, Signed URL `900s` `NOTE-06`, thông báo Manager/Owner, cô lập `BR-14`) + `/my-tickets` (`TicketCreationAndListingTests`) |
| **FR-31** | 4 trạng thái ticket: Mới, Đang xử lý, Đã xử lý, Đã đóng | **[M]** | Hệ thống | `Tickets` (`Status`) | - | ✅ Sprint 3 / Ngày 47 | `PATCH /api/tickets/{id}/status` State Machine (`NEW -> IN_PROGRESS -> RESOLVED -> CLOSED`, `ALT-09.1` `RESOLVED -> IN_PROGRESS`, Tenant xác nhận đóng `RESOLVED -> CLOSED`, tự ghi `ResolvedAt`, bắn In-app + Email chịu lỗi độc lập) (`TicketWorkflowAndRatingTests`) |
| **FR-32** | Xem danh sách ticket, lọc theo dãy/trạng thái | **[M]** | Owner, Manager | `Ticket`, `Building` | BR-14 | ✅ Sprint 3 / Ngày 47 | `GET /api/tickets` (lọc `buildingId`/`status`/`severity`/`search`, khóa dãy `BR-14` `403`) + trang quản trị `/tickets` (`TicketCreationAndListingTests`, `TicketWorkflowAndRatingTests`) |
| **FR-33** | Bình luận và cập nhật tiến độ xử lý ticket | **[M]** | Owner, Manager | `TicketComment` | - | ✅ Sprint 3 / Ngày 47 | `POST /api/tickets/{id}/comments` hai chiều (`OWNER`/`MANAGER` `BR-14`/`TENANT` chính chủ, khóa khi `CLOSED`, bắn thông báo In-app đối phương) + UI luồng trao đổi trên `/tickets` & `/my-tickets` (`TicketWorkflowAndRatingTests`) |
| **FR-34** | Đánh giá 1-5 sao sau khi ticket đóng | **[S]** | Tenant | `Ticket` (Rating, RatingComment) | - | ✅ Sprint 3 / Ngày 47 | `POST /api/tickets/{id}/rating` (`TenantOnly`, khóa cứng `CLOSED`, `1..5` sao, chặn đánh giá lặp) + UI chấm sao `/my-tickets` & hiển thị `/tickets` (`TicketWorkflowAndRatingTests`) |
| **FR-35** | Thông báo tự động khi ticket được cập nhật | **[M]** | Hệ thống | `Notification`, Resend API | - | ✅ Sprint 3 / Ngày 48 | Event-driven tạo/cập nhật trạng thái/bình luận/đánh giá Ticket tự sinh `NotificationType.Ticket` + Email chịu lỗi độc lập và hiển thị tức thì trên `NotificationBell` & `OnScreenRemindersBanner` (`TicketWorkflowAndRatingTests`, `NotificationInboxTests`) |

---

### 2.6. Module 6: Thông Báo & Nhắc Nhở (Notifications)
| Mã FR | Tên Yêu Cầu | MoSCoW | Actor | Thực Thể (Entities) | Quy Tắc BR | Triển Khai (Sprint / Ngày) | Phương Pháp Kiểm Chứng |
| :---: | :--- | :---: | :---: | :--- | :---: | :---: | :--- |
| **FR-36** | Hộp thông báo In-app (chuông + badge chưa đọc) | **[M]** | Tất cả | `Notification` | - | ✅ Sprint 3 / Ngày 48 | `GET /api/notifications`, `PATCH .../read`, `PATCH .../read-all` trên Index `IX_Notifications_UserId_IsRead` (cô lập `CurrentUserId` `403`, ánh xạ `TargetUrl` theo vai trò) + `NotificationBell` Header & `OnScreenRemindersBanner` (`NotificationInboxTests`) |
| **FR-37** | Email tự động: Hóa đơn, Quá hạn 3 ngày, HĐ sắp hết, Ticket | **[M]** | Hệ thống | Resend Service | - | ✅ Sprint 3 / Ngày 49 | Chuẩn hóa đủ 4 mẫu HTML Trust Teal trên `EmailTemplateBuilder` (Hóa đơn, Quá hạn 3 ngày, HĐ sắp hết 30 ngày, `BuildTicketUpdatedEmail` trong `TicketService`) chống XSS & chịu lỗi Resend độc lập (`BroadcastAndEmailTemplatesTests`) |
| **FR-38** | Owner gửi thông báo chung đến toàn bộ khách 1 dãy | **[S]** | Owner | `Notification`, `Building` | BR-14 | ✅ Sprint 3 / Ngày 49 | `POST /api/notifications/broadcast` (`OwnerOnly`, `403` Manager/Tenant), gửi In-app `SYSTEM` + `BuildBuildingBroadcastEmail` đúng khách HĐ `ACTIVE` của dãy, UI gửi tại `/buildings` & thẻ nhắc trên `/portal` (`BroadcastAndEmailTemplatesTests`) |

---

### 2.7. Module 7: Báo Cáo & Dashboard (Analytics)
| Mã FR | Tên Yêu Cầu | MoSCoW | Actor | Thực Thể (Entities) | Quy Tắc BR | Triển Khai (Sprint / Ngày) | Phương Pháp Kiểm Chứng |
| :---: | :--- | :---: | :---: | :--- | :---: | :---: | :--- |
| **FR-39** | Dashboard chính 4 chỉ số (Lấp đầy, Doanh thu, Quá hạn, Ticket) | **[M]** | Owner | `Invoice`, `Room`, `Ticket` | NFR-01 | ✅ Sprint 3 / Ngày 50 | `GET /api/dashboard/summary` (`OwnerOnly`, `403` Manager/Tenant) + `/dashboard` dữ liệu thật (`WF-OW-03`) + Performance test 64 phòng / 3 dãy `< 3s` (`DashboardSummaryTests`) |
| **FR-40** | Báo cáo doanh thu theo tháng (12 tháng gần nhất) | **[M]** | Owner | `Invoice` | - | ✅ Sprint 3 / Ngày 51 | `GET /api/reports/revenue` (`OwnerOnly`, chuỗi 12 tháng liên tục zero-fill + tổng lũy kế) + `RevenueBarChart` Recharts trên `/reports` & `/dashboard` (`RevenueReportTests`) |
| **FR-41** | Báo cáo công nợ: Liệt kê hóa đơn quá hạn kèm số ngày trễ | **[M]** | Owner, Manager | `Invoice` | BR-14 | ✅ Sprint 3 / Ngày 52 | `GET /api/reports/overdue-debts` (`OwnerOrManager`, khóa scope `BR-14`, sắp xếp `OverdueDays DESC`) + tab Công nợ `/reports` (`OverdueOccupancyAndExcelTests`) |
| **FR-42** | Báo cáo tỷ lệ lấp đầy theo từng dãy & theo tháng | **[S]** | Owner | `Room`, `Contract` | - | ✅ Sprint 3 / Ngày 52 | `GET /api/reports/occupancy` (`OwnerOnly`, hiện trạng theo dãy + chuỗi xu hướng tháng) + `OccupancyTrendChart` trên `/reports` (`OverdueOccupancyAndExcelTests`) |
| **FR-43** | Xuất báo cáo tài chính / công nợ ra Excel (`.xlsx`) | **[S]** | Owner | `SimpleXlsxWorkbookBuilder` (OpenXML `.xlsx`) | - | ✅ Sprint 3 / Ngày 52 | `GET /api/reports/export-excel` (`OwnerOnly`, xuất chuẩn OpenXML `.xlsx` cho 3 báo cáo `revenue`/`overdue-debts`/`occupancy`, kiểm chứng `ZipArchive` + XML trong `OverdueOccupancyAndExcelTests`) |

---

### 2.8. Module 8: Quản Trị Người Dùng & Bảo Mật (Auth & RBAC)
| Mã FR | Tên Yêu Cầu | MoSCoW | Actor | Thực Thể (Entities) | Quy Tắc BR | Triển Khai (Sprint / Ngày) | Phương Pháp Kiểm Chứng |
| :---: | :--- | :---: | :---: | :--- | :---: | :---: | :--- |
| **FR-44** | Đăng ký tài khoản Khách thuê, gửi link kích hoạt qua email | **[M]** | Owner, Manager | `User`, `Tenant` | - | ✅ Sprint 1 / Ngày 27 | Token activation flow test (`UserManagementTests`) |
| **FR-45** | Đăng nhập bằng Email + Mật khẩu | **[M]** | Tất cả | `User` | NFR-04 | ✅ Sprint 1 / Ngày 26 | Test mã hóa Bcrypt (cost $\ge$ 11) + JWT token generation (`AuthServiceTests`) |
| **FR-46** | Quên mật khẩu & Reset qua Email | **[M]** | Tất cả | `User`, `PasswordResetToken` | - | ✅ Sprint 1 / Ngày 27 | Security test: One-time token hết hạn sau 15 phút (`UserManagementTests`) |
| **FR-47** | Owner tạo tài khoản Manager, phân quyền theo Dãy trọ | **[M]** | Owner | `User`, `Building` (ManagerId) | BR-14 | ✅ Sprint 1 / Ngày 27 | Test gán quyền dãy trọ & chặn `403 Forbidden` (`UserManagementTests`) |
| **FR-48** | Đổi mật khẩu & Cập nhật thông tin cá nhân | **[M]** | Tất cả | `User` | NFR-04 | ✅ Sprint 1 / Ngày 27 | User profile update & password change test (`UserManagementTests`) |

---

### 2.9. Ma Trận Ánh Xạ 48 Yêu Cầu Chức Năng sang 10 Use Cases Chính (FR to Use Case Mapping)

| Nhóm Phân Hệ | Dải Yêu Cầu FR | Mã Use Case Chính | Tên Use Case & Tài Liệu Đặc Tả |
| :--- | :--- | :---: | :--- |
| **Nhà & Phòng** | FR-01, FR-02, FR-03, FR-04, FR-05, FR-06 | **UC-01** | Quản lý Dãy trọ, Phòng & Sơ đồ phòng Grid (`01_rooms_and_contracts.md`) |
| **Khách vãng lai** | Đăng ký xem phòng trống (Guest) | **UC-02** | Đăng ký & Xử lý Đơn xem phòng (`01_rooms_and_contracts.md`) |
| **Khách thuê & HĐ** | FR-07, FR-08, FR-09, FR-12 | **UC-03** | Tạo Hồ sơ Khách thuê & Ký Hợp đồng Mới (`01_rooms_and_contracts.md`) |
| **Khách thuê & HĐ** | FR-10, FR-13, FR-14 | **UC-04** | Gia hạn Hợp đồng & Nhắc Hết hạn Tự động (`01_rooms_and_contracts.md`) |
| **Khách thuê & HĐ** | FR-11 | **UC-05** | Chấm dứt Hợp đồng Trước hạn & Xử lý Hoàn/Phạt Cọc (`01_rooms_and_contracts.md`) |
| **Chỉ số Điện Nước**| FR-15, FR-16, FR-17, FR-18, FR-20 | **UC-06** | Nhập Chỉ số Điện Offline & Tự động Đồng bộ (`02_billing_tickets_auth.md`) |
| **Hóa đơn Dịch vụ** | FR-19, FR-21, FR-22, FR-23, FR-24, FR-27, FR-28, FR-29 | **UC-07** | Tự động Sinh Hóa đơn Hàng tháng & Quản lý Phụ thu (`02_billing_tickets_auth.md`) |
| **Thanh toán SePay**| FR-25, FR-26 (CR-01) | **UC-08** | Thanh toán Hóa đơn qua SePay VietQR / Tiền mặt & Đối soát (`02_billing_tickets_auth.md`) |
| **Sự cố & Bảo trì** | FR-30, FR-31, FR-32, FR-33, FR-34, FR-35 | **UC-09** | Báo cáo & Xử lý Sự cố / Bảo trì (`02_billing_tickets_auth.md`) |
| **Quản trị & Báo cáo**| FR-36, FR-37, FR-38, FR-39, FR-40, FR-41, FR-42, FR-43, FR-44, FR-45, FR-46, FR-47, FR-48 | **UC-10** | Quản trị Tài khoản, Phân quyền BR-14 & Xem Dashboard/Báo cáo (`02_billing_tickets_auth.md`) |

---

### 2.10. Ma Trận Ánh Xạ Sequence Diagrams sang Kiến Trúc Kỹ Thuật (Sequence Diagram Mapping)

| Mã Sơ Đồ | Tên Quy Trình Tuần Tự | Phân Hệ Phụ Trách | Yêu Cầu FR Bao Phủ | Ràng Buộc BR & NFR | Tệp Mã Nguồn PlantUML & Bản Vẽ Vector |
| :---: | :--- | :--- | :--- | :--- | :--- |
| **SEQ-01** | Đăng nhập, Xác thực JWT & Phân quyền Manager Scope | Module 8: Auth & RBAC | FR-44, FR-45, FR-47, FR-48 | BR-14, NFR-04 (Bcrypt $\ge$ 10), NFR-05 (403 Forbidden), NFR-12 | `docs/diagrams/seq_01_auth_rbac.puml`<br>`docs/diagrams/seq_01_auth_rbac.svg` |
| **SEQ-02** | Sinh Hóa đơn Tự động ngày 28 & Phát hành Hàng tháng | Module 4: Hóa đơn & Phụ thu | FR-21, FR-22, FR-23, FR-24, FR-27, FR-28 | BR-01..05 (Snapshot giá), BR-07 (00:00 ngày 28), BR-08 (Hạn ngày 05), NFR-02 (< 30s) | `docs/diagrams/seq_02_auto_billing.puml`<br>`docs/diagrams/seq_02_auto_billing.svg` |
| **SEQ-03** | Thanh toán SePay VietQR & Webhook Đối soát Tự động | Module 4: Thanh toán Trực tuyến | FR-25, FR-26, FR-27, CR-01 | CR-01 (NAPAS247 VietQR), NFR-11 (Ghi vết AuditLogs), Chống trùng `ExternalTransactionId` | `docs/diagrams/seq_03_sepay_payment.puml`<br>`docs/diagrams/seq_03_sepay_payment.svg` |

---

### 2.11. Ma Trận Ánh Xạ Sơ Đồ Quy Trình BPMN 2.0 (BPMN Mapping)

| Mã BPMN | Tên Quy Trình Nghiệp Vụ | Swimlanes (Tác Nhân) | Yêu Cầu FR Bao Phủ | Ràng Buộc BR & NFR | Tệp Nguồn `.bpmn` & Bản Vẽ Vector `.svg` |
| :---: | :--- | :--- | :--- | :--- | :--- |
| **BPMN-01** | Quy trình Tiếp nhận Khách thuê Mới & Ký Hợp đồng | Guest, Manager/Owner, Hệ thống MBHMS, Tenant | FR-04, FR-07, FR-08, FR-09, FR-12, FR-14, FR-36, FR-44, FR-45 | BR-05, BR-06, BR-10, BR-12, BR-13, BR-14, NFR-06, NFR-07, NFR-12 | `docs/diagrams/bpmn_01_onboarding.bpmn`<br>`docs/diagrams/bpmn_01_onboarding.svg` |
| **BPMN-02** | Quy trình Chốt Chỉ số Điện Offline, Sinh Hóa đơn & Thanh toán SePay | Manager/Owner, Hệ thống MBHMS, Tenant, Cổng SePay | FR-15..FR-19, FR-21..FR-29, FR-36, FR-37, CR-01 | BR-01..05, BR-07, BR-08, BR-09, BR-14, CR-01, NFR-02, NFR-09, NFR-11, NFR-12, NFR-13 | `docs/diagrams/bpmn_02_monthly_billing.bpmn`<br>`docs/diagrams/bpmn_02_monthly_billing.svg` |
| **BPMN-03** | Quy trình Báo cáo & Xử lý Sự cố / Bảo trì | Tenant, Hệ thống MBHMS, Manager/Owner | FR-30, FR-31, FR-32, FR-33, FR-34, FR-35, FR-36, FR-37 | BR-14, NFR-07, NFR-08 | `docs/diagrams/bpmn_03_ticket_handling.bpmn`<br>`docs/diagrams/bpmn_03_ticket_handling.svg` |
| **BPMN-04** | Quy trình Nhắc Hết hạn & Gia hạn Hợp đồng Thuê phòng | Hệ thống MBHMS, Manager/Owner, Tenant | FR-09, FR-10, FR-13, FR-14, FR-36, FR-37 | BR-14, NFR-06, NFR-13 | `docs/diagrams/bpmn_04_contract_renewal.bpmn`<br>`docs/diagrams/bpmn_04_contract_renewal.svg` |
| **BPMN-05** | Quy trình Chấm dứt Hợp đồng & Hoàn / Phạt Tiền Cọc | Tenant, Manager/Owner, Hệ thống MBHMS | FR-04, FR-11, FR-36 | BR-11, BR-14, NFR-11, NFR-13 | `docs/diagrams/bpmn_05_contract_termination.bpmn`<br>`docs/diagrams/bpmn_05_contract_termination.svg` |

---

### 2.12. Ma Trận Truy Vết Wireframes & Giao Diện UI/UX (CP-03)

| Mã Màn Hình | Cụm Màn Hình / Luồng | Vai Trò | Breakpoint | Yêu Cầu FR / UC Bao Phủ | Ràng Buộc BR & NFR | Trạng Thái & Tệp Thiết Kế |
| :---: | :--- | :---: | :---: | :--- | :--- | :--- |
| **WF-OM-01** | Đăng nhập, Quên mật khẩu & Hồ sơ | Owner, Manager | `1440px` + `360px` | FR-45, FR-46, FR-48 | NFR-04, NFR-08, NFR-12 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/01_owner_auth_shell_dashboard.svg` |
| **WF-OM-02** | App Shell, Chuông Thông báo & Bộ chuyển Dãy | Owner (Full) / Manager (Khóa dãy) | `1440px` + `360px` | FR-36, UC-10 | BR-14, NFR-07 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/01_owner_auth_shell_dashboard.svg` |
| **WF-OW-03** | Dashboard Tổng quan 4 KPI & Việc cần xử lý | Owner Only | `1440px` + `360px` | FR-39 | NFR-01, NFR-12 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/01_owner_auth_shell_dashboard.svg` |
| **WF-OW-04** | Báo cáo Doanh thu 12T, Lấp đầy & Công nợ (`.xlsx`) | Owner Only | `1440px` + `360px` | FR-40, FR-41, FR-42, FR-43 | NFR-08, NFR-12 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/02_owner_reports_buildings_rbac.svg` |
| **WF-OW-05** | Quản trị Dãy trọ, Tạo Manager & Thông báo chung | Owner Only | `1440px` + `360px` | FR-01, FR-47, FR-38 | BR-14 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/02_owner_reports_buildings_rbac.svg` |
| **WF-OP-06** | Sơ đồ phòng Grid 4 trạng thái & Đơn xem phòng | Manager, Owner | `360px` + `1440px` | FR-02–FR-06, UC-01, UC-02 | BR-10, BR-14, NFR-07, NFR-08 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/03_ops_room_grid_and_viewing.svg` |
| **WF-OP-07** | Hồ sơ Khách (CCCD), Tạo HĐ, Gia hạn & Chấm dứt HĐ | Manager, Owner | `360px` | FR-07–FR-12, UC-03–UC-05 | BR-05, BR-06, BR-10–BR-13, NFR-06 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/04_ops_tenants_and_contracts.svg` |
| **WF-OP-08** | Nhập Chỉ số Điện Offline-first & Cảnh báo `> 200%` | Manager, Owner | `360px` | FR-15–FR-18, FR-20, UC-06 | BR-01, BR-14, NFR-07, NFR-09 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/05_ops_electricity_offline_first.svg` |
| **WF-OP-09** | Hóa đơn (Nháp/Phụ thu/Tiền mặt/SePay/PDF) & Công nợ dãy | Manager, Owner | `360px` | FR-23–FR-25, FR-27, FR-29, FR-41 | BR-07, BR-08, BR-14, CR-01, NFR-12 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/06_ops_invoices_sepay_and_tickets.svg` |
| **WF-OP-10** | Quản lý Sự cố / Ticket, 4 Trạng thái & Bình luận | Manager, Owner | `360px` | FR-31–FR-33, UC-09 | BR-14, NFR-07, NFR-08 | ✅ **Low-fi Done (Ngày 16)**<br>`docs/design/wireframes_owner_manager/06_ops_invoices_sepay_and_tickets.svg` |
| **WF-TN-01** | Kích hoạt TK, Đăng nhập, Quên MK & Hồ sơ cá nhân | Tenant | `360px` | FR-44, FR-45, FR-46, FR-48 | NFR-04, NFR-08 | ✅ **Low-fi SVG Done (Ngày 17)**<br>`docs/design/wireframes_tenant_guest/01_tenant_auth_home_notifications.svg` |
| **WF-TN-02** | Trang chủ Tenant (Thẻ hóa đơn hiện tại) & Thông báo | Tenant | `360px` | FR-36 | NFR-07, NFR-08, NFR-12 | ✅ **Low-fi SVG Done (Ngày 17)**<br>`docs/design/wireframes_tenant_guest/01_tenant_auth_home_notifications.svg` |
| **WF-TN-03** | Hóa đơn (3 trạng thái), Chi tiết PDF & SePay VietQR | Tenant | `360px` | FR-25, FR-27, FR-29 | BR-01–05, BR-08, CR-01, NFR-07, NFR-12 | ✅ **Low-fi SVG Done (Ngày 17)**<br>`docs/design/wireframes_tenant_guest/02_tenant_invoices_sepay_vietqr.svg` |
| **WF-TN-04** | Hợp đồng (Chỉ đọc + PDF) & Lịch sử Điện 12 tháng | Tenant | `360px` | FR-14, FR-20 | NFR-06, NFR-08 | ✅ **Low-fi SVG Done (Ngày 17)**<br>`docs/design/wireframes_tenant_guest/03_tenant_contract_electricity_history.svg` |
| **WF-TN-05** | Ticket sự cố (3 ảnh), Bình luận & Đánh giá 1–5 sao | Tenant | `360px` | FR-30, FR-31, FR-34, FR-35 | NFR-07, NFR-08 | ✅ **Low-fi SVG Done (Ngày 17)**<br>`docs/design/wireframes_tenant_guest/04_tenant_tickets_and_rating.svg` |
| **WF-GS-01** | Danh sách Phòng trống Công khai & Bộ lọc | Guest | `360px` | FR-03, FR-04, UC-02 | BR-10, NFR-08, NFR-12 | ✅ **Low-fi SVG Done (Ngày 17)**<br>`docs/design/wireframes_tenant_guest/05_guest_public_portal_and_booking.svg` |
| **WF-GS-02** | Chi tiết Phòng trống (5 ảnh, Giá dịch vụ, Sticky CTA) | Guest | `360px` | FR-06, UC-02 | BR-01–05, NFR-07, NFR-12 | ✅ **Low-fi SVG Done (Ngày 17)**<br>`docs/design/wireframes_tenant_guest/05_guest_public_portal_and_booking.svg` |
| **WF-GS-03** | Form Đăng ký xem phòng & Trạng thái (Thành công / `AF-02`) | Guest | `360px` | UC-02 (`AF-02`) | NFR-07, NFR-13 | ✅ **Low-fi SVG Done (Ngày 17)**<br>`docs/design/wireframes_tenant_guest/05_guest_public_portal_and_booking.svg` |
| **Hi-fi CP-03** | 11 màn hình Hi-Fi `shadcn/ui` PNG 2x & Token Handoff | Tất cả | `1440px` + `360px` | Toàn hệ thống (FR-01–FR-48) | DESIGN.md, CR-01, BR-14, NFR-07, NFR-08, NFR-12 | ✅ **Hi-Fi 2x PNG Done (Ngày 18)**<br>`docs/design/mockups_hifi/01_login.png` – `11_guest_room_detail.png` |

---

### 2.13. Ma Trận Truy Vết Từ Điển Dữ Liệu 16 Bảng (`docs/03_data_dictionary.md` – Chuẩn bị CP-04)

| Cụm Nghiệp Vụ | Danh Sách Bảng Vật Lý (`PostgreSQL 16` $\leftrightarrow$ `C# .NET 10`) | Mục Trong `docs/03_data_dictionary.md` | Yêu Cầu FR / UC Ánh Xạ | Quy Tắc BR, NFR & Index Trọng Yếu |
| :--- | :--- | :---: | :--- | :--- |
| **Cụm 1: Người dùng, Nhà & Phòng** *(5 bảng)* | `Users`, `Buildings`, `Rooms`, `RoomImages`, `ViewingRequests` | Mục `3.1` – `3.5` | FR-01–FR-06, FR-44–FR-48, UC-01, UC-02, UC-10 | `BR-10` (`MaxOccupants IN (1,2,4)`), `BR-14` (`Buildings.ManagerId`), `NFR-01` (`idx_rooms_building_status`), `NFR-04` (`Bcrypt >= 10`), Bucket `public-rooms` |
| **Cụm 2: Khách thuê & Hợp đồng** *(3 bảng)* | `Tenants`, `Contracts`, `ContractMembers` | Mục `4.1` – `4.3` | FR-07–FR-14, UC-03–UC-05 | `BR-05`, `BR-06`, `BR-10`–`BR-13` (`IdentityNumber UNIQUE` 12 số), `NFR-06` (`private-documents` + Signed URL), `NFR-11` |
| **Cụm 3: Chỉ số Điện Offline-First** *(1 bảng)* | `ElectricityReadings` | Mục `5.1` | FR-15–FR-18, FR-20, UC-06 | `BR-01` (`NewIndex >= OldIndex`), `FR-17` (`IsAbnormal > 200%`), `NFR-09` (`ClientSyncId UNIQUE` từ `Dexie.js`), `idx_readings_room_month` |
| **Cụm 4: Hóa đơn & Đối soát SePay** *(3 bảng)* | `Invoices`, `InvoiceExtraFees`, `PaymentTransactions` | Mục `6.1` – `6.3` | FR-19, FR-21–FR-29, FR-39–FR-43, UC-07, UC-08 | `BR-01`–`BR-05` (17 cột Snapshot), `BR-07`–`BR-09`, `CR-01` (`InvoiceCode` VietQR + `ExternalTransactionId UNIQUE`), `NFR-02` (`idx_invoices_month_status`), `NFR-12` (`numeric(12,0)`) |
| **Cụm 5: Sự cố, Thông báo & Audit Log** *(4 bảng)* | `Tickets`, `TicketComments`, `Notifications`, `AuditLogs` | Mục `7.1` – `7.4` | FR-30–FR-38, UC-09, UC-10 | `FR-34` (`Rating 1..5` khi `CLOSED`), `FR-36` (`idx_notifications_user_read`), `NFR-11` (`OldValues`/`NewValues jsonb` qua `SaveChangesInterceptor`), `NFR-13` (`Asia/Ho_Chi_Minh`) |

---

### 2.14. Ma Trận Truy Vết RESTful API Contract (`docs/04_api_contract.md` – Chuẩn bị CP-04 Gate 2)

| Nhóm Tài Nguyên API | Gốc Định Tuyến & Endpoints Tiêu Biểu | Phân Quyền & Scope (`BR-14` / `NFR-05`) | Yêu Cầu FR / UC Bao Phủ | Cơ Chế Kỹ Thuật Trọng Tâm |
| :--- | :--- | :--- | :--- | :--- |
| **1. Auth & Users** | `POST /api/auth/login`, `/activate`, `/forgot-password`, `/reset-password`; `GET/PUT /api/users/me`; `POST /api/users/managers`, `/tenants` | `PUBLIC` (Auth), `OWNER` (Managers), `OWNER/MANAGER` (Tenants `BR-14`) | FR-44 – FR-48, UC-10 | `BCrypt cost >= 10` (`NFR-04`), JWT Claims `role` + `building_ids` |
| **2. Public Guest Portal** | `GET /api/public/rooms`, `GET /api/public/rooms/{id}`, `POST /api/public/viewing-requests` | `PUBLIC` (`[AllowAnonymous]`) | FR-03, FR-04, FR-06, UC-02 | Chỉ lộ phòng `EMPTY`; trả `409 Conflict` tiếng Việt nếu vừa hết phòng (`AF-02`) |
| **3. Nhà, Phòng & Lịch xem** | `CRUD /api/buildings`, `CRUD /api/rooms`, `GET /api/rooms/grid`, `POST /api/rooms/{id}/images`, `PATCH /api/viewing-requests/{id}/status` | `OWNER` (`buildings`), `OWNER/MANAGER` *(Scope `BR-14`)* | FR-01 – FR-06, UC-01, UC-02 | DTO Grid tinh gọn tải `< 3s` (`NFR-01`), chặn `> 5` ảnh hoặc `> 5MB` |
| **4. Khách thuê & Hợp đồng** | `CRUD /api/tenants`, `GET /api/tenants/{id}/id-card-url`, `GET/POST /api/contracts`, `POST .../upload-pdf`, `GET .../pdf-url`, `POST .../renew`, `POST .../terminate` | `OWNER/MANAGER` *(Scope `BR-14`)*, `TENANT` *(chỉ đọc HĐ mình)* | FR-07 – FR-14, UC-03 – UC-05 | `409` trùng CCCD (`BR-13`), **Signed URL TTL 15 phút** (`NFR-06`), tính cọc `100%/50%` (`BR-11`), `AuditLogs` (`NFR-11`) |
| **5. Điện Offline-First** | `GET/POST /api/electricity-readings`, `POST /api/electricity-readings/sync-batch`, `GET /api/rooms/{id}/electricity-history` | `OWNER/MANAGER` *(Scope `BR-14`)*, `TENANT` *(lịch sử 12T)* | FR-15 – FR-20, UC-06 | Idempotent Batch Sync qua `clientSyncId` từ `Dexie.js` (`NFR-09`), cảnh báo `isAbnormal > 200%` |
| **6. Hóa đơn & SePay** | `GET /api/invoices`, `POST .../generate-monthly`, `CRUD .../extra-fees`, `POST .../send`, `GET .../qr`, `POST .../mark-cash-paid`, `GET .../pdf`, **`POST /api/webhooks/sepay`** | `OWNER/MANAGER` *(Scope `BR-14`)*, `TENANT` *(ẩn `DRAFT`)*, `Apikey` *(Webhook)* | FR-19, FR-21 – FR-29, UC-07, UC-08, `CR-01` | VietQR động SePay + Webhook chống trùng `ExternalTransactionId`, `AuditLogs` (`NFR-11`) |
| **7. Ticket & Thông báo** | `GET/POST /api/tickets`, `PATCH .../status`, `POST .../comments`, `POST .../rating`; `GET /api/notifications`, `PATCH .../read`, `POST .../broadcast` | `TENANT` (tạo & chấm sao khi `CLOSED`), `OWNER/MANAGER` *(Scope `BR-14`)*, `OWNER` (`broadcast`) | FR-30 – FR-38, UC-09, UC-10 | Tối đa 3 ảnh sự cố, `unreadCount` trên Index `idx_notifications_user_read` |
| **8. Dashboard & Báo cáo** | `GET /api/dashboard/summary`, `GET /api/reports/revenue`, `/occupancy`, `/overdue-debts`, `/export-excel` | Chỉ `OWNER` *(riêng `overdue-debts` mở cho `MANAGER` theo dãy `BR-14`)* | FR-39 – FR-43, UC-10 | Gom 4 KPI trong 1 request `< 3s` (`NFR-01`), xuất stream `.xlsx` chuẩn VNĐ |

---

## 3. Ma Trận Truy Vết Quy Tắc Nghiệp Vụ (BR-01 đến BR-14)

| Mã BR | Tên Quy Tắc Nghiệp Vụ | Nội Dung Ràng Buộc Kỹ Thuật | Áp Dụng Cho FR | Cơ Chế Thực Thi Trong Hệ Thống |
| :---: | :--- | :--- | :---: | :--- |
| **BR-01** | Đơn giá điện | Cố định 3.500đ/kWh, không lũy tiến; Số mới $\ge$ Số cũ | FR-15, FR-16, FR-22 | Check constraint trong DB + Domain Validation Entity |
| **BR-02** | Đơn giá nước | 100.000đ/người/tháng, tính theo số người trong HĐ | FR-19, FR-22 | Service tính tiền tự động nhân `Contract.Members.Count` |
| **BR-03** | Đơn giá Internet | Cố định 50.000đ/người/tháng | FR-22 | Cấu hình tham số hệ thống trong `AppSettings` |
| **BR-04** | Đơn giá rác | Cố định 20.000đ/phòng/tháng | FR-22 | Cấu hình tham số hệ thống trong `AppSettings` |
| **BR-05** | Phí giữ xe máy | 100.000đ/xe/tháng, khai báo khi lập hợp đồng | FR-22 | Lưu trường `VehicleCount` trong bảng `Contracts` |
| **BR-06** | Tiền đặt cọc | Mặc định = 1 tháng tiền phòng cơ bản (`BasePrice`) | FR-08 | Giá trị mặc định khi tạo form HĐ, cho phép sửa tay |
| **BR-07** | Chu kỳ hóa đơn | Tự động sinh lúc 00:00 ngày 28 hàng tháng | FR-21 | Hangfire / Quartz.NET Cronjob: `0 0 28 * *` |
| **BR-08** | Hạn đóng tiền | Hạn 23:59 ngày 5 tháng sau, sau đó chuyển OVERDUE | FR-27, FR-28 | Cronjob quét trạng thái: `if (Now > DueDate) OVERDUE` |
| **BR-09** | Phạt trễ hạn | Không tính lãi phạt trong v1.0, chỉ ghi nhận trạng thái | FR-28, FR-41 | Không cộng dồn lãi suất, phục vụ lọc báo cáo công nợ |
| **BR-10** | Giới hạn sức chứa | Đơn: 1 người \| Đôi: 2 người \| Gia đình: tối đa 4 người | FR-02, FR-03, FR-08 | FluentValidation chặn thêm người vượt quá `Rooms.MaxOccupants` |
| **BR-11** | Chấm dứt trước hạn | Báo $\ge$ 30 ngày: trả đủ 100% cọc; Báo < 30 ngày: phạt 50% cọc | FR-11 | Business Logic trong `ContractService.TerminateContract()` (`RefundedDepositAmount`) |
| **BR-12** | Người đại diện | Mỗi HĐ có đúng 1 Tenant đứng tên chịu trách nhiệm pháp lý | FR-08, FR-14 | Bảng `Contracts` có 1 trường `RepresentativeTenantId` (`NOT NULL`) |
| **BR-13** | CCCD duy nhất | Mỗi khách thuê chỉ có 1 hồ sơ duy nhất trên hệ thống | FR-07 | Ràng buộc `UNIQUE` trên cột `IdentityNumber` (12 số) trong bảng `Tenants` |
| **BR-14** | Manager Scope | Manager chỉ thấy và thao tác dữ liệu dãy được phân công | FR-01, 02, 05, 32, 41, 47 | **EF Core Global Query Filter** qua `Buildings.ManagerId` chặn rò rỉ mức Data Layer |

---

## 4. Ma Trận Truy Vết Yêu Cầu Phi Chức Năng (NFR-01 đến NFR-13)

| Mã NFR | Loại Yêu Cầu | Tiêu Chí Đo Lường | Tầng Kiến Trúc Phụ Trách | Giải Pháp Kỹ Thuật | Phương Pháp Kiểm Chứng |
| :---: | :--- | :--- | :--- | :--- | :--- |
| **NFR-01** | Hiệu năng | Dashboard tải xong $< 3$ giây với 64 phòng | Backend API + Frontend | Index tối ưu trong PostgreSQL, DTO tinh gọn | Đo qua Chrome DevTools Network Tab & BenchmarkDotNet |
| **NFR-02** | Hiệu năng | Sinh hóa đơn 64 phòng $< 30$ giây | Backend Background Worker | Xử lý Bulk Insert / Batching qua EF Core | Đo thời gian chạy thực tế của Cronjob ngày 28 |
| **NFR-03** | Khả dụng | Uptime $\ge$ 99% | DevOps & Hosting | Triển khai trên nền tảng Cloud ổn định (Supabase, Vercel/Render) | UptimeRobot giám sát 24/7 |
| **NFR-04** | Bảo mật | Mật khẩu hash Bcrypt cost $\ge$ 10 | Backend Domain | Sử dụng thư viện `BCrypt.Net-Next` với work factor = 11 | Unit test kiểm tra độ dài và định dạng salt/hash |
| **NFR-05** | Bảo mật | Phân quyền theo role, kiểm tra scope mọi API | Web API Controllers | ASP.NET Core `[Authorize(Roles = "...")]` + Policy Check | Automation Integration Test kiểm tra mã HTTP 403 Forbidden |
| **NFR-06** | Bảo mật | Ảnh CCCD/Hợp đồng lưu riêng, truy cập qua Signed URL | Cloud Storage (Supabase) | Bucket `private`, sinh URL tạm có hạn (TTL 15 phút) | Test truy cập trực tiếp bị chặn, chỉ mở được qua Signed URL |
| **NFR-07** | Trải nghiệm (UX) | Tác vụ chính $\le$ 3 lần chạm trên mobile | Frontend UI/UX | ✅ `BottomNav` theo vai trò (`OWNER`/`MANAGER`/`TENANT`/`Guest`) + Mobile Navigation Drawer trên `Header` dùng chung menu `Sidebar` (Ngày 54) | Kiểm toán điều hướng $\le 2$ chạm & `min-h-[44px]` toàn 22 màn hình |
| **NFR-08** | Tương thích | Responsive từ 360px; Chrome/Safari/Edge 2 năm | Frontend Styling | ✅ Tailwind CSS responsive + `DialogContent` tự cuộn dọc (`100dvh`) + `AppShell`/`globals.css` `overflow-x: clip` + `0` fixed-width `> 350px` (Ngày 54) | Kiểm toán tĩnh 22 màn hình & `next build` 25/25 routes `0 Errors` |
| **NFR-09** | Ngoại tuyến (Offline)| Ghi chỉ số điện offline, tự sync khi có mạng | Frontend Mobile Client | Sử dụng **Dexie.js (IndexedDB)** và Service Worker / Online Listener | Giả lập Network Offline trong DevTools và kiểm tra Auto-Sync |
| **NFR-10** | Sao lưu (Backup) | Tự động backup DB hàng ngày, lưu 30 ngày | Database Infrastructure | ✅ Workflow `.github/workflows/db-backup.yml` (`02:00 UTC+7`, `retention-days: 30`, `pg_dump` + gzip + SHA-256) + `scripts/backup-db.ps1` + Supabase Managed Backups (Ngày 53) | Kiểm chứng tự động cấu hình 30 ngày & Dry-Run (`TimezoneAndBackupPolicyTests`, `SUPABASE_SETUP.md`) |
| **NFR-11** | Nhật ký (Audit) | Lưu log mọi thao tác sửa/xóa hợp đồng & hóa đơn | Backend Infrastructure | Cấu hình **EF Core SaveChangesInterceptor** ghi bảng `AuditLogs` | Thực hiện update HĐ/Hóa đơn và kiểm tra bản ghi trong DB |
| **NFR-12** | Ngôn ngữ & Tiền tệ | UI tiếng Việt; định dạng tiền tệ VNĐ (vd: 2.500.000đ) | Frontend UI | Format chuẩn `Intl.NumberFormat('vi-VN', { currency: 'VND' })` | Kiểm tra hiển thị tiền tệ trên toàn bộ các trang |
| **NFR-13** | Múi giờ | Cố định múi giờ `Asia/Ho_Chi_Minh` (UTC+7) | Toàn hệ thống | ✅ `DateTimeProvider`, `VietnamDateTimeOffsetConverter` (`AppDbContext`), `TZ=Asia/Ho_Chi_Minh` (`Dockerfile`, `docker-compose.yml`, `db-backup.yml`), `formatters.ts` (Ngày 53) | Kiểm chứng `UTC+7` converter, 3 Cronjobs & 0 `DateTime.Now` trần (`TimezoneAndBackupPolicyTests`) |

---

## 5. Thống Kê Bao Phủ Yêu Cầu (Coverage Summary)

- **Tổng số Yêu cầu Chức năng:** 48/48 (100% bao phủ)
  - *Must-have (Bắt buộc cho MVP):* 40 yêu cầu (chiếm 83.33%) — `100%` đã ánh xạ đầy đủ tới Use Case, BPMN/Sequence, Bảng DB (`03_data_dictionary.md`) & Mockup Hi-Fi (`CP-03`)
  - *Should-have (Mở rộng trong Sprint 1–3):* 8 yêu cầu (chiếm 16.67%)
- **Tổng số Quy tắc Nghiệp vụ:** 14/14 (100% bao phủ)
- **Tổng số Yêu cầu Phi chức năng:** 13/13 (100% bao phủ)
- **Tình trạng:** ✅ **ĐÃ ĐÓNG BĂNG TÍNH NĂNG (FEATURE FREEZE — PHASE 5 / SPRINT 3 CLOSED | `v0.5-phase5`)**: Hoàn tất **48/48 FRs (`40/40` Must-have + `8/8` Should-have)**, **14/14 BRs**, **13/13 NFRs**, **7/7 `NOTE-01..07`** với **`370/370` xUnit Tests PASS** và **`25/25` trang Next.js** biên dịch sạch `0 Errors`. Sẵn sàng bước sang Giai đoạn 6 (E2E & UAT Ngày 56–65).

---

## 6. Mốc Kiểm Soát Checkpoint 1: Mô Hình Dữ Liệu ERD (CP-01 Approved)

- **Trạng thái:** ✅ **ĐÃ NGHIỆM THU (APPROVED - 2026-11-21)**
- **Tài liệu bàn giao:**
  - `docs/diagrams/erd.dbml`: Mã nguồn DBML 16 bảng thuộc 5 cụm logic.
  - `docs/diagrams/erd.svg`: Sơ đồ vector trực quan phong cách draw.io.
- **Quyết định kiến trúc chuẩn hóa (Pre-ERD Gate):**
  - Chốt phân quyền dãy qua `Buildings.ManagerId` (BR-14) loại bỏ bảng trung gian dư thừa.
  - Chốt bảng `ViewingRequests` cho vai trò Guest (Khách vãng lai).
  - Snapshot trực tiếp đơn giá và số lượng dịch vụ trên `Invoices` (BR-01 đến BR-05).
  - Áp dụng `Soft Delete` (`IsDeleted`) đồng bộ kết hợp bảng `AuditLogs` (NFR-11).
  - Composite Indexes: `Rooms(BuildingId, Status)`, `Invoices(BillingMonth, Status)`, `Notifications(UserId, IsRead)`.

---

## 7. Mốc Kiểm Soát Checkpoint 2: Cụm Luồng Nghiệp Vụ & Tương Tác Hệ Thống (CP-02 Approved)

- **Trạng thái:** ✅ **ĐÃ NGHIỆM THU (APPROVED - 2026-11-27)** | **Nhánh:** `docs/cp2-usecases-flows` $\rightarrow$ hợp nhất `develop` (Git Tag: **`cp-02-flows-approved`**)
- **Tài liệu bàn giao hoàn chỉnh (Ngày 12 – Ngày 15):**
  - **Use Case Diagram & Đặc tả:** `docs/diagrams/use-case-overview.puml/.svg` và 10 Use Cases (`docs/use-cases/01_rooms_and_contracts.md`, `02_billing_tickets_auth.md`).
  - **3 Sequence Diagrams (PlantUML + SVG):** `seq_01_auth_rbac`, `seq_02_auto_billing`, `seq_03_sepay_payment`.
  - **5 BPMN 2.0 Diagrams (`.bpmn` + `.svg`):** `bpmn_01_onboarding`, `bpmn_02_monthly_billing`, `bpmn_03_ticket_handling`, `bpmn_04_contract_renewal`, `bpmn_05_contract_termination`.
- **Kết quả kiểm duyệt CP-02:**
  - 100% tên bảng, cột và enum trạng thái khớp hoàn toàn với `docs/diagrams/erd.dbml` (CP-01), không phát sinh bảng/cột bị thiếu.
  - 100% đồng nhất sang **SePay VietQR & Webhook (`CR-01`)** (0 từ khóa `VNPay` trong toàn bộ hồ sơ thiết kế).
  - Bao phủ trọn vẹn các ngoại lệ trọng yếu: sức chứa 1/2/4 (`BR-10`), phạt cọc 50% trước 30 ngày (`BR-11`), đổi `Rooms -> OCCUPIED` (`FR-12`), sinh hóa đơn ngày 28 `< 30s` (`BR-07`, `NFR-02`), quá hạn sau ngày 05 (`BR-08`), và nhập điện Offline `Dexie.js` (`ClientSyncId`, `NFR-09`).

---

## 8. Mốc Kiểm Soát Checkpoint 3: Giao Diện Low-fi & 11 Mockup Hi-Fi (CP-03 Approved)

- **Trạng thái:** ✅ **ĐÃ NGHIỆM THU (APPROVED - 2026-11-27)** | **Nhánh:** `docs/cp3-ui-ux` $\rightarrow$ hợp nhất `develop` (Git Tag: **`cp-03-ui-ux-approved`**)
- **Tài liệu bàn giao hoàn chỉnh (Ngày 16 – Ngày 18):**
  - **Low-fi Wireframes (11 bảng SVG + Figma Live):** `docs/design/wireframes_owner_manager/` (`6` bảng Owner/Manager) và `docs/design/wireframes_tenant_guest/` (`5` bảng Tenant/Guest).
  - **11 Hi-Fi Mockups PNG 2x (`docs/design/mockups_hifi/`):** `01_login.png` đến `11_guest_room_detail.png` (chuẩn `Be Vietnam Pro`, `1440px` & `360px`, bộ Handoff thay thế Figma MCP).
  - **Design System Tokens:** Khóa đầy đủ 8 Color Styles (`4 trạng thái phòng`, `4 trạng thái hóa đơn`) & bảng ánh xạ Tailwind/`shadcn/ui` trong `DESIGN.md` (Mục `7`) và `frontend/src/app/globals.css`.
- **Kết quả kiểm duyệt CP-03:**
  - `100%` màn hình mobile vừa vặn `360px`, không tràn ngang (`NFR-08`), thao tác chính $\le 3$ chạm (`NFR-07`).
  - `100%` tiếng Việt chuẩn mực (0 mã kỹ thuật trên UI, tách riêng từng ô nhập liệu), tiền tệ `2.500.000₫` (`NFR-12`), đồng nhất **SePay VietQR (`CR-01`)**.

---

## 9. Mốc Kiểm Soát Checkpoint 4 (Điểm Rà Soát 1): Baseline SRS v1.0 & Data Dictionary (CP-04 Gate 1 Approved)

- **Trạng thái:** ✅ **ĐÃ NGHIỆM THU ĐIỂM RÀ SOÁT 1 (APPROVED - 2026-12-04)** | **Nhánh:** `docs/cp4-srs-datadict` $\rightarrow$ hợp nhất `develop` (Git Tag: **`cp-04-ba-docs-approved`**)
- **Tài liệu trung tâm đã hoàn thành & đối chiếu chéo 3 chiều (Ngày 19 – Ngày 20):**
  - **`docs/MBHMS_SRS_v1.0.md`:** Tài liệu SRS Baseline v1.0 hoàn chỉnh 10 chương, nhúng trực tiếp các sơ đồ `.svg` (`ERD`, `Use Case`, `3 Sequence`, `5 BPMN 2.0`), liên kết `11` màn hình Mockup Hi-Fi (`CP-03`) và đồng bộ 100% sang **SePay VietQR & Webhook (`CR-01`)**.
  - **`docs/03_data_dictionary.md`:** Đặc tả toàn diện **16 bảng / 184 cột** khớp 100% với `docs/diagrams/erd.dbml` (`CP-01`), ánh xạ song song `PostgreSQL 16` $\leftrightarrow$ `C# .NET 10 (EF Core)`, 11 Enum, công thức trường UI động, 16 Index và phụ lục chuẩn bị cho Ngày 22.
  - **`docs/requirements/RTM.md`:** Đồng bộ 100% tên bảng/cột/trạng thái và mức ưu tiên MoSCoW (`40 Must-have / 8 Should-have`), không để sót bất kỳ dòng yêu cầu Must-have nào.

---

## 10. Tiến Độ Chuẩn Bị Checkpoint 4 (Điểm Rà Soát 2): Thiết Kế API Contract & Hạ Tầng EF Core (Ngày 21 – Ngày 25)

- **Trạng thái hiện tại:** ✅ **ĐÃ NGHIỆM THU TOÀN DIỆN (CP-04 GATE 2 APPROVED — PHASE 2 CLOSED | Tag: `cp-04-analysis-baseline` / `v0.2-phase2`)**
- **Hạng mục đã hoàn thành:**
  - **[Ngày 21] `docs/04_api_contract.md`:** Đặc tả toàn bộ 8 nhóm RESTful API Endpoints khớp 100% `ApiResponse<T>` / `PagedResponse<T>`, bao phủ `48/48 FR` + `UC-02`, đối chiếu đủ màn hình Mockup Hi-Fi (`CP-03`) và khóa chặt `BR-14`, Signed URL (`NFR-06`), Offline Batch Sync `clientSyncId` (`NFR-09`) cùng `POST /api/webhooks/sepay` (`CR-01`).
  - **[Ngày 22] `MBHMS.Domain` & `MBHMS.Infrastructure` (16 Entities + 16 Fluent API Configurations + Migration `AddFullDomainSchema`):** Hiện thực hóa trọn bộ Enums, `BusinessRulesConstants` chuẩn hóa, 16 Entities sạch (0 external dependencies), 16 lớp `IEntityTypeConfiguration<T>` (`PascalCase`, `numeric(12,0)`, `timestamptz`, `jsonb`, FK `DeleteBehavior`, khóa `UNIQUE`, 3 Composite Indexes `IX_Rooms_BuildingId_Status`, `IX_Invoices_BillingMonth_Status`, `IX_Notifications_UserId_IsRead`), biên dịch `0 Warnings / 0 Errors` và đạt `24/24` xUnit Tests PASS.
  - **[Ngày 23] `ICurrentUserService` / `CurrentUserService` & EF Core Global Query Filters (`AppDbContext`):** Triển khai `CurrentUserService` đọc JWT Claims (`UserId`, `Email`, `Role`, `AssignedBuildingIds`, `IsOwner`/`IsManager`/`IsTenant`), cấu hình hợp nhất đồ thị không chu trình `L0..L4` `ApplyGlobalQueryFilters` cho toàn bộ 16 bảng trong `AppDbContext` cưỡng chế cô lập dãy `Manager` (`BR-14`), cô lập dữ liệu cá nhân `Tenant` + ẩn hóa đơn `DRAFT` (`FR-14`, `FR-20`, `FR-27`, `NFR-05`), xóa mềm `!IsDeleted`, quy định 4 luồng `.IgnoreQueryFilters()` (`BR-13`, `UC-02`, `CR-01`, Cronjobs), đạt `0` cảnh báo `EF Core 10622`, `0 Warnings / 0 Errors` khi build và `29/29` xUnit Tests PASS (`GlobalQueryFilterTests`).
  - **[Ngày 24] `AuditLogSaveChangesInterceptor` (Tự động ghi `AuditLogs` bất biến – `NFR-11`):** Hiện thực hóa interceptor nối chuỗi sau `AuditableEntitySaveChangesInterceptor` trên `AppDbContext`, tự động ghi nhận nguyên tử `INSERT` / `UPDATE` (diff-only bỏ qua no-op) / `DELETE` (bao gồm Soft Delete `IsDeleted: false -> true`) cho `Contract` & `Invoice`, tuần tự hóa tiếng Việt có dấu + Enum chuỗi vào `jsonb`, hỗ trợ `PerformedByUserId = null` cho Cronjob/SePay Webhook, kèm `Append-Only Guard` cấm sửa/xóa bản ghi kiểm toán; đạt `0 Warnings / 0 Errors` và `36/36` xUnit Tests PASS (`AuditLogInterceptorTests`).
  - **[Ngày 25] Tổng duyệt Giai đoạn 2 & Chốt `CP-04 Gate 2` (`cp-04-analysis-baseline`):** Hoàn tất đối chiếu chéo 3 lớp (`UI ↔ API ↔ DB`, `0` từ khóa cấu hình `VNPay` sót, `0` credentials thật lộ), xuất script SQL Idempotent `docs/database/supabase_schema_v1.0.sql` (`16` bảng, `19` cột `numeric(12,0)`, `3` cột `jsonb`, `3` Composite Indexes) kèm hướng dẫn 3 bước & 2 Storage Buckets (`docs/database/SUPABASE_SETUP.md`), kiểm chứng sạch toàn Monorepo (Backend `0/0`, `36/36` Tests PASS, Frontend `npm run build` `0 Errors`), tạo `docs/PROJECT_STATE.md`, đồng bộ `README.md` và khép lại Giai đoạn 2 sẵn sàng 100% cho Sprint 1 (Ngày 26).

---

## 11. Tiến Độ Triển Khai Giai Đoạn 3 — Sprint 1 (Ngày 26 – Ngày 35)

- **Trạng thái hiện tại:** ✅ **ĐÃ NGHIỆM THU TOÀN DIỆN (PHASE 3 / SPRINT 1 CLOSED — `19/19` FRs Hoàn tất | Tag dự kiến: `v0.3-phase3`)**
- **Hạng mục đã hoàn thành:**
  - **[Ngày 26] Core Auth & Security Foundation (`FR-45`, `NFR-04`, `NFR-05`, `BR-14`, `NOTE-01..04`):** Mở rộng `User` thêm 6 cột bảo mật + Migration `20261217172610_AddUserAuthSecurityColumns`, triển khai `BcryptPasswordHasher` (`WorkFactor = 11`), `JwtTokenService` (HS256 kèm claims `sub`, `email`, `role`, `building_ids`), `AuthService` & `AuthController` (`/api/auth/login`, `/refresh`, `/logout`, `/me`) tích hợp Remember Me (`HttpOnly` cookie `14` ngày / Session Cookie), khóa `15` phút sau `5` lần sai (`423 Locked`) + Rate Limiting theo IP (`429`), 3 Authorization Policies (`OwnerOnly`, `OwnerOrManager`, `TenantOnly`), `DbInitializer` seed Owner, Frontend `AuthProvider` + `IdleTimeoutDialog` (đếm ngược `60` giây) + `RoleGuard` + màn hình `/login` chuẩn `01_login.png` Trust Teal; kiểm chứng `0 Warning(s), 0 Error(s)`, `46/46` xUnit Tests PASS (`+10` `AuthServiceTests`), Frontend build `8/8` static pages PASS.
  - **[Ngày 27] Quản lý Tài khoản, Phân quyền Manager theo Dãy (`BR-14`) & Resend Email (`FR-44`, `FR-46`, `FR-47`, `FR-48`, `NOTE-03..04`):** Triển khai `EmailService` (Resend REST API đọc từ `.NET User Secrets`) + `EmailTemplateBuilder` (2 mẫu HTML tiếng Việt), `UserService` & `UsersController` (`GET/POST/PUT /api/users/managers`, `PATCH /api/users/managers/{id}/buildings`, `POST /api/users/tenants`, `GET/PUT /api/users/me`, `PUT /api/users/me/password`), mở rộng `AuthController` (`/api/auth/activate`, `/forgot-password`, `/reset-password`), dựng 5 màn hình Frontend (`/activate`, `/forgot-password`, `/reset-password`, `/managers` Owner-only, `/profile` chung 3 vai trò); kiểm chứng `0 Warning(s), 0 Error(s)`, `57/57` xUnit Tests PASS (`+11` `UserManagementTests`), Frontend build `13/13` static pages PASS.
  - **[Ngày 28] Quản lý Dãy trọ & Phòng trọ (`FR-01`–`FR-04`, `BR-06`, `BR-10`, `BR-14`):** Triển khai `BuildingService`/`BuildingsController` (`/api/buildings`, `OwnerOnly` cho ghi/xóa, Global Query Filter `BR-14` cho `Manager`, chặn xóa dãy có phòng `OCCUPIED`) và `RoomService`/`RoomsController` (`/api/rooms`, 3 loại phòng `1/2/4` `BR-10`, state transition 4 trạng thái `EMPTY/OCCUPIED/DEPOSITED/MAINTENANCE`, trùng `RoomNumber` `409`, chặn Manager chéo dãy `403`), dựng 2 màn hình Frontend (`/buildings` khớp `12_owner_reports_buildings.png` & `/manage-rooms`); kiểm chứng `0 Warning(s), 0 Error(s)`, `69/69` xUnit Tests PASS (`+12` `BuildingAndRoomTests`), Frontend build `15/15` static pages PASS.
  - **[Ngày 29] Sơ đồ Phòng dạng Grid 4 màu, Upload tối đa 5 Ảnh phòng (Supabase Storage) & `FilePreviewModal` (`FR-05`, `FR-06`, `NFR-01`, `NFR-06`, `NOTE-06`):** Triển khai `SupabaseStorageService` (`IStorageService`: public upload, private upload, Signed URL 15 phút & local dev fallback), bổ sung `GET /api/rooms/grid` và bộ API thư viện ảnh (`POST /api/rooms/{id}/images`, `PATCH primary`, `DELETE` — chặn `> 5` ảnh, `> 5MB`, sai định dạng & chéo dãy `403`), xây dựng component dùng chung `FilePreviewModal` (`NOTE-06` xem trực tiếp Ảnh + PDF inline) và màn hình `/room-grid` khớp `03_room_grid.png` (Split-pane Grid + Inspector / Mobile Drawer `360px`); kiểm chứng `0 Warning(s), 0 Error(s)`, `79/79` xUnit Tests PASS (`+10` `RoomGridAndImagesTests`), Frontend build `16/16` static pages PASS.
  - **[Ngày 30] Hồ sơ Khách thuê, Ràng buộc CCCD 12 số Duy nhất (`BR-13`) & Ảnh CCCD Signed URL (`FR-07`, `NFR-06`, `NOTE-06`):** Mở rộng `ConflictException` & `GlobalExceptionHandler` đính kèm `existingTenantId`/`existingTenantName` khi trùng CCCD (`409`), triển khai `TenantService` & `TenantsController` (`GET/POST/PUT /api/tenants`, `POST /api/tenants/{id}/id-card` vào private bucket `private-documents`, `GET /api/tenants/{id}/id-card-url` trả Signed URL `900s` — chặn Manager chéo dãy `403`), dựng màn hình Frontend `/tenants` (tìm kiếm/lọc/phân trang, bắt lỗi `409` mở lại hồ sơ sẵn có, tải ảnh CCCD 2 mặt, xem trực tiếp qua `FilePreviewModal` & cấp tài khoản `FR-44`); kiểm chứng `0 Warning(s), 0 Error(s)`, `92/92` xUnit Tests PASS (`+13` test cases trong `TenantManagementTests`), Frontend build `17/17` static pages PASS.
  - **[Ngày 31] Lập Hợp đồng Thuê phòng, Ràng buộc Sức chứa Phòng (`BR-10`) & Tự động chuyển Trạng thái Phòng `OCCUPIED` (`FR-08`, `FR-12`, `BR-06`, `BR-12`, `NFR-11`):** Triển khai `ContractService` & `ContractsController` (`GET /api/contracts`, `GET /api/contracts/{id}`, `POST /api/contracts`, `POST /api/contracts/{id}/activate`) kiểm tra phòng khả dụng (`EMPTY`/`DEPOSITED`), đại diện đứng tên (`BR-12`), giới hạn sức chứa `1/2/4` (`BR-10`), sinh mã hợp đồng duy nhất `HD-{Room}-{YYYYMM}`, đồng bộ nguyên tử `Room.Status = OCCUPIED` (`FR-12`) kèm tự động ghi `AuditLogs` bất biến (`NFR-11`) & cô lập Manager theo dãy (`BR-14`); dựng màn hình Frontend `/contracts` (lọc/phân trang, KPI, Dialog lập hợp đồng tự điền giá thuê + cọc 1 tháng, thêm thành viên có bộ đếm sức chứa, chi tiết & kích hoạt bản nháp); kiểm chứng `0 Warning(s), 0 Error(s)`, `103/103` xUnit Tests PASS (`+11` `ContractCreationTests`), Frontend build `18/18` static pages PASS.
  - **[Ngày 32] Upload PDF Hợp đồng (`<= 10MB`) Private Storage & Cổng Khách thuê Xem Hợp đồng Chỉ đọc + Xem PDF Trực tiếp (`FR-09`, `FR-14`, `NFR-05`, `NFR-06`, `NOTE-06`):** Mở rộng `ContractService` & `ContractsController` (`POST /api/contracts/{id}/upload-pdf` vào `private-documents` kèm `AuditLog UPDATE`, `GET /api/contracts/{id}/pdf-url` cấp Signed URL `900s`, mở quyền đọc chỉ xem cho `Tenant` chính chủ và chặn `403` chéo tài khoản/ghi), tích hợp upload & xem trực tiếp PDF bằng `FilePreviewModal` trên `/contracts`, dựng `/my-contracts` chỉ đọc & nâng cấp `/portal` dùng dữ liệu hợp đồng thật; kiểm chứng `0 Warning(s), 0 Error(s)`, `113/113` xUnit Tests PASS (`+10` `ContractPdfAndTenantReadTests`), Frontend build `19/19` static pages PASS.
  - **[Ngày 33] Gia hạn Hợp đồng Nối tiếp (`FR-10`) & Chấm dứt Hợp đồng Trước hạn Quyết toán Phạt Cọc 50% (`FR-11`, `BR-11`, `BR-14`, `NFR-11`):** Mở rộng `ContractDtos`, `IContractService`, `ContractValidators`, `ContractService` & `ContractsController` (`POST /api/contracts/{id}/renew` liên kết `PreviousContractId`, sao chép thành viên, chuyển HĐ cũ sang `EXPIRED`, chặn gia hạn lặp `409` / chồng lấn ngày `400`; `POST /api/contracts/{id}/terminate` áp công thức `BR-11`: báo trước `>= 30` ngày hoàn `100%` cọc, `< 30` ngày khấu trừ `50%` cọc, đồng bộ nguyên tử `Room.Status` sang `EMPTY`/`MAINTENANCE` & tự ghi `AuditLogs` `NFR-11`, chặn `403` Manager chéo dãy / Tenant), nâng cấp `/contracts` với Dialog Gia hạn, Dialog Chấm dứt có bảng quyết toán cọc tự động theo thời gian thực và điều hướng chuỗi lịch sử hợp đồng tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `125/125` xUnit Tests PASS (`+12` `ContractRenewAndTerminateTests`), Frontend build `19/19` static pages PASS.
  - **[Ngày 34] Background Job Tự động Nhắc Hợp đồng Sắp Hết Hạn trước 30 Ngày & Nhắc Nhở Trực Tiếp Trên Màn Hình (`FR-13`, `NOTE-05`, `BR-14`, `NFR-13`):** Triển khai `IContractExpiryReminderService` / `ContractExpiryReminderService`, mẫu Email HTML `EmailTemplateBuilder.BuildContractExpiringReminderEmail`, Hosted Worker `ContractExpiryReminderBackgroundService` chạy hàng ngày lúc `08:00` (`Asia/Ho_Chi_Minh` UTC+7) chống gửi trùng Idempotency trong cửa sổ `30` ngày & chịu lỗi Email độc lập với lưu `Notifications` In-app, bổ sung `GET /api/contracts/expiring-soon` (lọc `BR-14`/`FR-14`) và `POST /api/contracts/run-expiry-reminders` (`OwnerOnly`), dựng component `ExpiringContractsBanner` hiển thị nhắc nhở trực tiếp trên `/contracts`, `/dashboard`, `/my-contracts` và `/portal` (tuân thủ `.agent/rules/clean-ui-copy.md`); kiểm chứng `0 Warning(s), 0 Error(s)`, `136/136` xUnit Tests PASS (`+11` `ContractExpiryReminderTests`), Frontend build `19/19` static pages PASS.
  - **[Ngày 35] Kiểm thử Tích hợp Xuyên Luồng Sprint 1 & Tổng duyệt Cuối Giai đoạn 3 (`v0.3-phase3`):** Viết bộ kiểm thử E2E `Sprint1EndToEndLifecycleTests.cs` (`+5` kịch bản tích hợp 7 dịch vụ Sprint 1 + Global Query Filters + Interceptors), chạy kiểm duyệt 4 trụ cột (`AGENTS.md` Quy tắc #6): Backend `0 Warning(s), 0 Error(s)`, `141/141` xUnit Tests PASS, Frontend `19/19` static pages `0 Errors`, `0` secret leaks, `0` mã nội bộ trên UI (`.agent/rules/clean-ui-copy.md`), đồng bộ `PROJECT_STATE.md`, `README.md`, `RTM.md` (`19/19` Sprint 1 FRs hoàn tất 100%) và sẵn sàng Release `v0.3-phase3` lên `main`.

---

## 12. Tiến Độ Triển Khai Giai Đoạn 4 — Sprint 2 (Ngày 36 – Ngày 45)

- **Trạng thái hiện tại:** ✅ **ĐÃ NGHIỆM THU TOÀN DIỆN (PHASE 4 / SPRINT 2 CLOSED — `15/15` FRs Hoàn tất | Tag dự kiến: `v0.4-phase4`)**
- **Hạng mục đã hoàn thành:**
  - **[Ngày 36] Nhập Chỉ số Điện Hàng tháng, Tính kWh Tự động, Cảnh báo Bất thường > 200% TB 3 Tháng & Ảnh Công tơ (`FR-15`, `FR-16`, `FR-17`, `BR-01`, `NOTE-06`):** Triển khai `IElectricityReadingService` / `ElectricityReadingService` & `ElectricityReadingsController` (`GET /api/electricity-readings`, `POST /api/electricity-readings`, `POST /api/electricity-readings/with-photo`, `GET /api/electricity-readings/{id}/photo-url` Signed URL `900s`), cưỡng chế `NewIndex >= OldIndex` (`BR-01`), tự kế thừa `OldIndex` từ kỳ trước, tự tính kWh & `3.500đ/kWh`, cảnh báo nghiêm ngặt `> 200%` TB tối đa 3 kỳ trước (`FR-17`), khóa sửa khi hóa đơn kỳ đó đã phát hành (`SENT`/`PAID`/`OVERDUE`), cô lập Manager theo dãy `BR-14`; dựng màn hình `/electricity` (Desktop + Mobile `360px`, tính tức thì, cảnh báo bất thường trực quan, xem ảnh công tơ bằng `FilePreviewModal`) tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `153/153` xUnit Tests PASS (`+12` `ElectricityReadingTests`), Frontend build `20/20` static pages PASS.
  - **[Ngày 37] Ghi Chỉ số Điện Ngoại tuyến Offline-First & Đồng bộ Lô Tự động Idempotent qua `ClientSyncId` (`FR-18`, `NFR-09`, `BR-14`, `NOTE-05`):** Mở rộng `ElectricityReadingService` & `ElectricityReadingsController` thêm `POST /api/electricity-readings/sync-batch` (tối đa `100` bản ghi/lần, kiểm tra `BR-14` toàn lô chặn `403`, chống trùng Idempotent qua `ClientSyncId` $\rightarrow$ `AlreadySyncedIds`, cô lập lỗi từng dòng vào `FailedItems`, gom cảnh báo bất thường `AbnormalAlerts`, tự kế thừa `OldIndex` cho nhiều tháng nối tiếp trong lô); nâng cấp `frontend/src/lib/offline-db.ts` (Dexie v2 lưu cache bảng điện & hàng đợi kèm `clientSyncId`/`photoBlob`), tích hợp Auto-Sync khi có mạng trở lại trên `/electricity` và banner nhắc chờ đồng bộ trên `/dashboard` tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `163/163` xUnit Tests PASS (`+10` `ElectricitySyncBatchTests`), Frontend build `20/20` static pages PASS.
  - **[Ngày 38] Đơn giá Dịch vụ Chủ nhà Tùy chỉnh (`NOTE-07`), Tính phí Tự động (`FR-19`, `BR-01`–`BR-05`) & Biểu đồ Lịch sử Điện 12 Tháng Recharts (`FR-20`, `BR-14`):** Bổ sung thực thể `UtilityPriceSetting` (`UtilityPriceSettings`, `numeric(12,0)`, Migration `AddUtilityPriceSettings`), `IUtilityPriceService`/`UtilityPriceService` & `UtilityPricesController` (`GET/PUT /api/utility-prices`, khóa cứng `OwnerOnly` cho ghi), xây dựng `UtilityFeeCalculator` tính chuẩn Điện/Nước/Internet/Rác/Giữ xe từ đơn giá động, mở rộng `ElectricityReadingService` & `ElectricityReadingsController` thêm `GET /api/rooms/{id}/electricity-history?months=12` và `GET /api/electricity-readings/rooms/{roomId}/utility-preview`; dựng Dialog **Đơn giá dịch vụ** (ẩn với Manager) trên `/electricity`, component dùng chung `RoomElectricityHistoryPanel` (`Recharts` 12 tháng + bảng chi phí dự kiến + xem ảnh công tơ) tích hợp trên `/electricity` và `/my-contracts` tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `176/176` xUnit Tests PASS (`+13` `UtilityCalculationAndHistoryTests`), Frontend build `20/20` static pages PASS; hoàn tất 100% Module 3 (`FR-15`–`FR-20`).
  - **[Ngày 39] Cronjob Tự động Sinh Hóa đơn Hàng loạt Ngày 28, Snapshot 17 Cột Bất biến & Màn hình Quản lý Hóa đơn (`FR-21`, `FR-22`, `BR-07`, `BR-08`, `NFR-02`, `NFR-11`):** Triển khai `IInvoiceService`/`InvoiceService`, `InvoicesController` (`GET /api/invoices`, `GET /api/invoices/{id}`, `POST /api/invoices/generate-monthly` `OwnerOnly`) và `MonthlyInvoiceGenerationBackgroundService` (`00:00` ngày `28` `UTC+7` chia chunk `Task.Delay` an toàn); truy vấn theo lô không N+1 kết hợp `IUtilityPriceService` (`NOTE-07`) & `UtilityFeeCalculator` lưu cứng 17 cột Snapshot bất biến (`HD{YYYYMM}{Room}`, `Status = DRAFT`, `DueDate` ngày `05` tháng sau), Idempotent chống trùng, chặn `400` phòng thiếu số điện khi chạy tay & bỏ qua có báo cáo khi Cronjob chạy, tự động ghi `AuditLogs` `INSERT`; nối Sidebar & dựng trang `/invoices` (`4` KPI, bộ lọc, Dialog **Tạo hóa đơn tháng** cho `OWNER` & Dialog **Chi tiết hóa đơn 7 khoản mục**) tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `190/190` xUnit Tests PASS (`+14` `InvoiceGenerationTests` gồm Benchmark **64 phòng `< 30 giây`**), Frontend build `21/21` static pages PASS.
  - **[Ngày 40] Quản lý Phụ thu / Giảm trừ trên Hóa đơn Nháp `DRAFT`, Tự động Tính lại Tổng tiền & Ghi vết `AuditLogs` (`FR-23`, `BR-14`, `NFR-11`):** Mở rộng `InvoiceService` & `InvoicesController` thêm `POST / PUT / DELETE /api/invoices/{id}/extra-fees` (hỗ trợ cả phụ thu dương và giảm trừ âm, chặn `Amount == 0`, chặn `TotalAmount < 0`, khóa cứng chỉ cho sửa ở trạng thái `DRAFT`, khóa `BR-14` cho `Manager` và chặn `403` `Tenant`, tự động tính lại `ExtraFeesAmount`/`TotalAmount` & ghi `AuditLogs` `UPDATE`); tích hợp quản lý **Phụ thu & Giảm trừ** trực tiếp trong Dialog Chi tiết Hóa đơn Nháp trên `/invoices` (và khóa chỉ đọc với hóa đơn đã phát hành) tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `204/204` xUnit Tests PASS (`+14` `InvoiceExtraFeesTests`), Frontend build `21/21` static pages PASS.
  - **[Ngày 41] Phát hành Hóa đơn (`DRAFT -> SENT`) Đơn lẻ & Hàng loạt, Gửi Email HTML Resend + Thông báo In-app & Cổng Hóa đơn Khách thuê (`FR-24`, `FR-37`, `BR-14`, `NFR-11`, `NOTE-05`):** Bổ sung `EmailTemplateBuilder.BuildInvoicePublishedEmail` (Email HTML tiếng Việt 7 khoản mục VNĐ), triển khai `POST /api/invoices/{id}/send` & `POST /api/invoices/send-batch` chuyển nguyên tử `DRAFT -> SENT`, tạo `Notifications` (`NotificationType.Invoice`), ghi `AuditLogs` `UPDATE` và gửi Email qua Resend chịu lỗi độc lập (khóa chặt `BR-14` kể cả batch bỏ trống `buildingId`); thêm nút **Phát hành** / **Phát hành cả kỳ** trên `/invoices`, nối Sidebar & dựng trang `/my-invoices` chỉ đọc cho Khách thuê, kích hoạt **Banner nhắc hóa đơn chưa thanh toán** (`NOTE-05`) và thẻ hóa đơn thật trên `/portal` tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `216/216` xUnit Tests PASS (`+12` `InvoicePublishingTests`), Frontend build `22/22` static pages PASS.
  - **[Ngày 42] Thanh toán SePay VietQR Động (`GET /qr`), Xác nhận Thu Tiền mặt (`mark-cash-paid`) & Biên lai Thanh toán (`FR-25`, `CR-01`, `BR-14`, `NFR-07`, `NFR-11`):** Bổ sung `EmailTemplateBuilder.BuildPaymentReceiptEmail`, triển khai `GET /api/invoices/{id}/qr` (sinh URL mã QR động SePay `acc`, `bank`, `amount`, `des = InvoiceCode`, `template`, chặn `DRAFT`/`CANCELLED` & khóa phạm vi 3 vai trò) và `POST /api/invoices/{id}/mark-cash-paid` (chuyển nguyên tử `SENT`/`OVERDUE -> PAID`, lưu `PaymentTransactions` `CASH`, tạo `Notifications`, ghi `AuditLogs` `UPDATE` và gửi Email biên lai chịu lỗi độc lập); xây dựng `InvoiceQrPaymentModal` (sao chép 1 chạm STK/nội dung + tự kiểm tra trạng thái mỗi `6s`) tích hợp trên `/invoices`, `/my-invoices` và `/portal` ($\le 3$ chạm `NFR-07`) kèm Dialog **Xác nhận thu tiền mặt** trên `/invoices` tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `228/228` xUnit Tests PASS (`+12` `InvoicePaymentTests`), Frontend build `22/22` static pages PASS.
  - **[Ngày 43] Webhook Đối soát Thanh toán Tự động SePay (`POST /api/webhooks/sepay`), Xác thực `Apikey` Hằng thời gian & Lịch sử Giao dịch (`FR-26`, `CR-01`, `NFR-11`):** Triển khai `ISePayWebhookService`/`SePayWebhookService` & `WebhooksController` (`[AllowAnonymous]`, `POST /api/webhooks/sepay` xác thực Header `Authorization: Apikey <secret>` bằng `CryptographicOperations.FixedTimeEquals` trả `401` khi sai/thiếu/placeholder); hiện thực hóa trọn bộ 4 nhánh đối soát Idempotent (bỏ qua `transferType != "in"`, chống trùng tuyệt đối qua `ExternalTransactionId`, Regex `HD\d{6}[A-Z0-9]+` ưu tiên `code` $\rightarrow$ `content` $\rightarrow$ `description`, cảnh báo `OWNER` khi thiếu tiền/không khớp mã/chuyển lặp, chuyển nguyên tử `SENT`/`OVERDUE -> PAID` `SEPAY_VIETQR` + `PaymentTransactions` `jsonb` + `AuditLogs` `PerformedByUserId = null` + `Notifications` Tenant & Owner + Email biên lai chịu lỗi độc lập); mở rộng `GET /api/invoices/{id}` trả `PaymentTransactions` và hiển thị khối **Lịch sử giao dịch** trong Dialog Chi tiết Hóa đơn trên `/invoices` & `/my-invoices` tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `240/240` xUnit Tests PASS (`+12` `SePayWebhookTests`), Frontend build `22/22` static pages PASS.
  - **[Ngày 44] Cronjob Tự động Chuyển Quá hạn Hóa đơn (`OVERDUE`) sau 23:59 Ngày 05, Nhắc Nợ 3 Ngày & Banner Công nợ Trực tiếp (`FR-27`, `FR-28`, `FR-37`, `BR-08`, `BR-09`, `NOTE-05`, `NFR-11`, `NFR-13`):** Triển khai `IInvoiceOverdueService`/`InvoiceOverdueService`, `InvoiceOverdueBackgroundService` (`00:05 UTC+7` hàng ngày), mẫu Email HTML `EmailTemplateBuilder.BuildInvoiceOverdueReminderEmail` và 2 endpoint `GET /api/invoices/overdue` + `POST /api/invoices/run-overdue-check` (`OwnerOnly`); chuyển nguyên tử `SENT -> OVERDUE` ngay khi `DueDate < today (UTC+7)`, bảo toàn tuyệt đối `DRAFT`/`PAID`/`CANCELLED` & không cộng lãi phạt (`TotalAmount` bất biến `BR-09`), ghi `AuditLogs` (`PerformedByUserId = null`), gửi thông báo In-app + Email chịu lỗi độc lập lần đầu và mốc quá hạn `>= 3` ngày Idempotent (`FR-37`); dựng `OverdueInvoicesBanner` (`NOTE-05`) tích hợp trực tiếp trên `/dashboard` & `/invoices` (hỗ trợ `?status=OVERDUE` + nút **Quét quá hạn** cho Chủ nhà) tuân thủ `.agent/rules/clean-ui-copy.md`; kiểm chứng `0 Warning(s), 0 Error(s)`, `252/252` xUnit Tests PASS (`+12` `InvoiceOverdueTests`), Frontend build `22/22` static pages PASS.
  - **[Ngày 45] Xuất & Xem Trực tiếp Hóa đơn PDF chuẩn A4 VNĐ (`FR-29`, `NOTE-06`, `NFR-12`), Kiểm thử E2E Sprint 2 & Tổng duyệt Cuối Giai đoạn 4 (`v0.4-phase4`):** Tích hợp `QuestPDF` (Community License) triển khai `IInvoicePdfService`/`InvoicePdfService` và endpoint `GET /api/invoices/{id}/pdf` (`Content-Disposition: inline`, kế thừa toàn bộ phân quyền `OWNER`/`MANAGER` `BR-14`/`TENANT` ẩn `DRAFT`); dựng `InvoicePdfInlinePanel` tự động nhúng hiển thị PDF trực tiếp bằng `<iframe>` (kèm Toàn màn hình `FilePreviewModal`, Mở tab mới, Tải xuống) trong Dialog Chi tiết Hóa đơn trên `/invoices` & `/my-invoices` tuân thủ `.agent/rules/clean-ui-copy.md`; viết `InvoicePdfTests` (`+6` tests) và `Sprint2EndToEndLifecycleTests` (`+4` kịch bản toàn luồng Sprint 2); chạy tổng duyệt 4 trụ cột (`AGENTS.md` Quy tắc #6): `0` lỗi biên dịch C#/TS, `262/262` xUnit Tests PASS, Frontend `22/22` static pages `0 Errors`, `0` secret leaks, `0` vi phạm UI copy, đồng bộ `PROJECT_STATE.md`, `README.md`, `RTM.md` (`15/15` Sprint 2 FRs hoàn tất 100%) và sẵn sàng Release `v0.4-phase4` lên `main`.


---

## 13. Tiến Độ Triển Khai Giai Đoạn 5 — Sprint 3 (Ngày 46 – Ngày 55)

- **Trạng thái hiện tại:** ✅ **ĐÃ NGHIỆM THU TOÀN DIỆN (PHASE 5 / SPRINT 3 CLOSED — `14/14` FRs Sprint 3 & `48/48` FRs Toàn Hệ Thống 100% Hoàn tất | Tag: `v0.5-phase5`)**
- **Hạng mục đã hoàn thành:**
  - **[Ngày 46] Tạo & Xem Danh sách Ticket Sự cố Kèm Tối đa 3 Ảnh (`FR-30`, `NOTE-06`, `BR-14`):** Triển khai `ITicketService`/`TicketService` & `TicketsController` (`POST/GET /api/tickets`, `GET /api/tickets/{id}`, khóa `TenantOnly`, tự gắn HĐ `ACTIVE`, chặn `> 3` ảnh & `> 5MB`, Signed URL `900s`, bắn thông báo tới Manager/Owner) + giao diện `/my-tickets` kèm xem ảnh trực tiếp (`FilePreviewModal`).
  - **[Ngày 47] Luồng 4 Trạng thái Ticket, Bình luận 2 Chiều & Đánh giá 1–5 Sao (`FR-31`–`FR-34`, `BR-14`):** Mở rộng `TicketService` & `TicketsController` (`PATCH /api/tickets/{id}/status`, `POST /api/tickets/{id}/comments`, `POST /api/tickets/{id}/rating`) với State Machine 4 trạng thái (`NEW -> IN_PROGRESS -> RESOLVED -> CLOSED`, `ALT-09.1` mở lại, quy tắc chờ 3 ngày khi nhân viên đóng sớm & khách xác nhận đóng ngay), màn hình quản trị `/tickets` và giao diện chấm sao `/my-tickets`.
  - **[Ngày 48] Hộp Thông báo In-app, Chuông Đếm Chưa đọc & Nhắc nhở Trực tiếp Trên Màn hình (`FR-35`, `FR-36`, `NOTE-05`):** Triển khai `INotificationService`/`NotificationService` & `NotificationsController` (`GET /api/notifications`, `PATCH .../read`, `PATCH .../read-all` trên Index `IX_Notifications_UserId_IsRead`, ánh xạ `TargetUrl` theo vai trò), dựng `NotificationBell` trên Header và `OnScreenRemindersBanner` trên `/dashboard` & `/portal` (tự động cập nhật thông báo sự cố khi chuyển `IN_PROGRESS`), kèm gói tinh chỉnh UAT Trust Teal Mẫu 3 (`0` lớp `dark:*`), Tooltip biểu tượng và lọc khách tiếng Việt không dấu.
  - **[Ngày 49] Chuẩn hóa 4 Mẫu Email Tự động & Owner Gửi Thông báo Toàn Dãy (`FR-37`, `FR-38`, `BR-14`):** Chuẩn hóa đủ 4 mẫu HTML Trust Teal trên `EmailTemplateBuilder` (Hóa đơn, Quá hạn 3 ngày, HĐ sắp hết 30 ngày, `BuildTicketUpdatedEmail` & `BuildBuildingBroadcastEmail` chống XSS), bổ sung `POST /api/notifications/broadcast` (`OwnerOnly`), hộp thoại gửi thông báo toàn dãy trên `/buildings` và banner thông báo `SYSTEM` trên `/portal`.
  - **[Ngày 50] Dashboard 4 Chỉ số KPI Thật `< 3s` (`FR-39`, `NFR-01`):** Triển khai `IDashboardService`/`DashboardService` & `DashboardController` (`GET /api/dashboard/summary` `OwnerOnly`), thay thế toàn bộ số liệu giả trên `/dashboard` bằng 4 KPI thật & bảng chi tiết từng dãy, kiểm chứng benchmark 64 phòng / 3 dãy `< 3s`.
  - **[Ngày 51] Báo cáo Doanh thu 12 Tháng Recharts (`FR-40`):** Triển khai `IReportService`/`ReportService` & `ReportsController` (`GET /api/reports/revenue` `OwnerOnly`, chuỗi 12 tháng liên tục zero-fill), dựng `RevenueBarChart` Recharts tích hợp trên `/reports` và `/dashboard`.
  - **[Ngày 52] Báo cáo Công nợ Quá hạn, Tỷ lệ Lấp đầy & Xuất Excel `.xlsx` (`FR-41`, `FR-42`, `FR-43`, `BR-14`):** Mở rộng `ReportService` & `ReportsController` thêm `GET /api/reports/overdue-debts` (`OwnerOrManager` khóa dãy `BR-14`, `OverdueDays DESC`), `GET /api/reports/occupancy` (`OwnerOnly`), `GET /api/reports/export-excel` (`OwnerOnly` qua `SimpleXlsxWorkbookBuilder` thuần .NET 10 OpenXML `.xlsx` không phụ thuộc thư viện ngoài), nâng cấp `/reports` thành trung tâm 3 tab + nút Xuất Excel (chốt **48/48 FRs MVP 100%**).
  - **[Ngày 53] Sao lưu DB Tự động 30 Ngày & Khóa Cứng Múi giờ `Asia/Ho_Chi_Minh` (`NFR-10`, `NFR-13`):** Thiết lập `.github/workflows/db-backup.yml` (`02:00 UTC+7`, `pg_dump` + gzip + SHA-256, `retention-days: 30`), `scripts/backup-db.ps1`, chuẩn hóa `SUPABASE_SETUP.md` và bộ kiểm thử `TimezoneAndBackupPolicyTests`.
  - **[Ngày 54] Kiểm toán Toàn diện Frontend Responsive `360px+`, Điều hướng Di động Theo Vai trò & UAT Tự động Sinh Mã Phòng (`NFR-07`, `NFR-08`):** Đồng bộ nguồn menu duy nhất từ `Sidebar.tsx`, nâng cấp `BottomNav.tsx` theo 3 vai trò (xóa link hỏng `/admin/dashboard`), bổ sung Mobile Navigation Drawer (`Sheet`) trên `Header.tsx`, gia cố cuộn dọc `Dialog.tsx` + `overflow-x: clip` trên `AppShell`/`globals.css`; bổ sung tính năng UAT tự động sinh mã phòng theo quy tắc `{Ký tự dãy}{Số tầng}{01..}` (`GET /api/rooms/next-code`).
  - **[Ngày 55] Đóng băng Tính năng (Feature Freeze), Kiểm thử E2E Sprint 3 & Tổng duyệt Cuối Giai đoạn 5 (`v0.5-phase5`):** Hoàn thiện bộ 5 kịch bản tích hợp xuyên luồng `Sprint3EndToEndLifecycleTests.cs`, kiểm duyệt 4 trụ cột (`AGENTS.md` Quy tắc #6): Backend `0 Warning(s), 0 Error(s)`, **`370/370` xUnit Tests PASS**, Frontend **`25/25` static pages `0 Errors`**, `0` real secret leaks, `0` `dark:*`, `0` mã nội bộ trên UI, đồng bộ toàn bộ tài liệu nghiệm thu và chốt mốc Release **`v0.5-phase5`** lên `main`.

---

## 14. Tiến Độ Giai Đoạn 6 — Tích hợp, Kiểm thử E2E, Bảo mật `BR-14` & UAT (Ngày 56 – Ngày 65)

- **Trạng thái hiện tại:** 🟡 **ĐANG TRIỂN KHAI (NHÁNH `test/phase6-integration-uat` — HOÀN TẤT NGÀY 56–63 | Live Cloud UAT 4 Vai trò PASS | `407/407` xUnit + `13/13` Cloud UAT PASS)**
- **Hạng mục đã hoàn thành:**
  - **[Ngày 56] Kế hoạch & Bộ Kịch bản Kiểm thử Toàn diện bám sát Acceptance Criteria (`AC-01`–`AC-08`):** Khởi tạo nhánh `test/phase6-integration-uat` tách từ `develop` (`v0.5-phase5`), ban hành tài liệu **`docs/testing/TEST_PLAN_AND_CASES.md`** (5 chương, **`104` Test Cases** chia 10 nhóm `TC-AUTH-*` đến `TC-NFR-*` bao phủ **100%** `48/48` FRs, `14/14` BRs, `13/13` NFRs, `7/7` `NOTE-01..07`, `8/8` `AC-01..08` và `CR-01`), lập bảng kiểm kê `36` tệp / `370` kiểm thử tự động xUnit Baseline và khung Defect Tracking + Execution Sign-off sẵn sàng cho Ngày 57–65.
  - **[Ngày 57] Kiểm thử End-to-End (E2E) Xuyên Chuỗi Toàn Hệ thống (`TC-E2E-01`..`TC-E2E-05`, `AC-02`, `AC-04`, `AC-05`, `AC-06`):** Xây dựng và thực thi bộ kiểm thử xuyên 3 Sprint **`FullSystemEndToEndTests.cs`** kết nối đồng bộ toàn bộ 17 dịch vụ + Global Query Filters + AuditLog Interceptor, xác minh đạt **100% PASS** chuỗi Golden Path SePay VietQR & Webhook (`AC-02`), vòng đời Hợp đồng/Quá hạn/Thu tiền mặt/Phạt cọc 50%, Ticket 3 ảnh + Broadcast (`AC-04`), Tùy chỉnh đơn giá + Snapshot bất biến + Dashboard 4 KPI `< 3s` + 3 Báo cáo Excel `.xlsx` (`AC-05`), và Offline-First Điện Idempotent $\rightarrow$ Sinh Hóa đơn & PDF A4 (`AC-06`); kiểm chứng Backend `0 Warning(s), 0 Error(s)`, **`375/375` xUnit Tests PASS**, Frontend `25/25` static pages `0 Errors`, **`0` lỗi Blocker/Critical**.
  - **[Ngày 58] Kiểm thử Bảo mật Phân quyền Chéo Dãy `BR-14` (`TC-SEC-01`..`TC-SEC-10`, `AC-03`) & Offline-First Chuyên sâu (`TC-ELEC-04`..`TC-ELEC-07`, `AC-06`):** Xây dựng bộ **`CrossBuildingSecurityAndOfflineAuditTests.cs`** (`14` test cases) xác minh **10/10** vector bảo mật (`Manager` chéo dãy bị chặn `403`/lọc rỗng trên 6 nhóm tài nguyên, lô Offline trộn lẫn Dãy A+B chặn `403` nguyên tử, Reflection kiểm chứng 16 action `OwnerOnly` & 2 action `TenantOnly` trên WebApi Controllers, chống IDOR chéo `Tenant` & ẩn `DRAFT`, Private Bucket Signed URL `900s`, SePay `Apikey` hằng thời gian, chống XSS `HtmlEncode` & `0` bí mật thật lộ) cùng 4 kịch bản biên Offline Sync (`multi-month`, `partial failure`, vượt `100` bản ghi, khóa kỳ đã phát hành) và kiểm toán Frontend `Dexie.js`; đạt **`389/389` xUnit Tests PASS**, `tsc --noEmit` & `next build` `25/25` routes `0 Errors`, ghi nhận `DEF-001` (`S4 — Minor`, 0 rò rỉ dữ liệu) để đồng nhất ở Ngày 60.
  - **[Ngày 59] Kiểm thử Tương thích Đa trình duyệt (Chrome/Safari/Edge), Responsive `360px` & Tối ưu Tốc độ Tải trang Quy mô 64 Phòng (`NFR-01`, `NFR-02`, `NFR-07`, `NFR-08`, `NFR-12`, `NFR-13`):** Bật nén phản hồi HTTP **Brotli + Gzip** (`AddResponseCompression`/`UseResponseCompression`) trong `Program.cs`, cấu hình `compress: true` + `poweredByHeader: false` + `experimental.optimizePackageImports` (`lucide-react`, `recharts`) trong `next.config.ts`, tối ưu tương thích iOS Safari & Accessibility trên `layout.tsx` (`viewportFit: "cover"`, gỡ khóa pinch-zoom, bỏ font weight `"300"` thừa) và `globals.css` (`-webkit-text-size-adjust: 100%`, `min-height: 100dvh`); bổ sung bộ **`ScalePerformanceBenchmarkTests.cs`** (`6` tests trên quy mô thật 3 dãy / 64 phòng / 768 hóa đơn 12 tháng: Dashboard `< 3s`, Room Grid `828ms < 3s`, sinh 64 hóa đơn `695ms < 30s`, 3 Báo cáo + 3 tệp `.xlsx` `< 3s`); đạt **`395/395` xUnit Tests PASS**, `0` lỗi Safari date / `0` `dark:*` / `0` mã nội bộ UI / `25/25` Next.js static pages PASS.
  - **[Ngày 60] Xử lý Triệt để Toàn bộ Lỗi Tồn đọng (`DEF-001`..`DEF-003`) & Zero-Blocker Regression Gate:** Đồng nhất trả tường minh `403 ForbiddenAccessException` trên `InvoiceService.GetInvoicesAsync` khi `Manager` lọc `buildingId` ngoài dãy (`DEF-001` + Regression `TC_SEC_05`), khắc phục 100% lỗi React 19 `react-hooks/refs`, `react-hooks/purity`, `preserve-manual-memoization` & `exhaustive-deps` trên `my-tickets`, `tickets`, `reports` (`DEF-002`) và dọn sạch biến/import thừa tại `buildings`, `managers`, `ProfileSettingsView` (`DEF-003`); xác minh Backend `0/0`, **`395/395` xUnit Tests PASS**, ESLint 6 tệp vừa sửa `0` errors / `0` warnings, `tsc --noEmit` & `next build` `25/25` routes `0 Errors`, chốt **`0` Blocker, `0` Critical, `0` Open Defects**.
  - **[Ngày 61] Bộ Dữ liệu Mẫu Quy mô Thực tế (`Seed Data` SRS Mục 7.2 — `1 Owner`, `2 Managers`, `10 Tenants`, `3 Dãy`, `64 Phòng`):** Triển khai `DbInitializer.SeedDemoDatasetAsync` (100% Idempotent, `BCrypt WorkFactor = 11`, kích hoạt qua `--seed-demo` hoặc `Seed:EnableDemoData=true` trong `Program.cs`) khởi tạo đầy đủ 64 phòng (3 loại phòng & 4 trạng thái), 10 hợp đồng `ACTIVE` (2 HĐ sắp hết hạn), 60 chỉ số điện (1 cảnh báo `> 200%`), 60 hóa đơn (đủ `DRAFT`/`SENT`/`PAID`/`OVERDUE` + `PaymentTransactions`), 4 Tickets đủ 4 trạng thái (+ đánh giá 5 sao) & 6 thông báo In-app; ban hành `docs/database/DEMO_SEED_CREDENTIALS.md` và bộ kiểm thử `DemoSeedDataTests.cs` (`6/6` PASS $\rightarrow$ **`401/401` xUnit Tests PASS**).
  - **[Ngày 62] Chuẩn hóa Hạ tầng Deploy Cloud Free Tier (`Render/Railway` + `Vercel` + `Supabase`) & Kiểm chứng Public URL (`NFR-03`, `NFR-08`, `NFR-13`, `AC-07`):** Hoàn thiện `Program.cs` (đọc cổng động `PORT`, bật `ForwardedHeaders` cho Reverse Proxy, `Database:AutoMigrate` opt-in, `Swagger:Enabled` toggle), `AuthController.cs` (tự động cấp `SameSite=None; Secure; HttpOnly` Refresh Cookie trên HTTPS cross-site `Vercel` $\leftrightarrow$ `Render/Railway` và giữ `SameSite=Lax` cho HTTP local) và `backend/Dockerfile`; phát hành `render.yaml`, `frontend/.env.example`, đồng bộ `.env.example`, script kiểm chứng Public URL tự động `scripts/smoke-test-cloud.ps1`, tài liệu `docs/deployment/CLOUD_DEPLOYMENT_GUIDE.md` và `CloudDeploymentReadinessTests.cs` (`6/6` PASS $\rightarrow$ **`407/407` xUnit Tests PASS**, `25/25` Next.js build PASS, `0` rò rỉ bí mật). Đã triển khai thực tế lên **Render (`https://mbhms-api.onrender.com`)**, **Vercel (`https://boarding-house-management-xi.vercel.app`)** và **Supabase (`mbhms-db`)**, vượt qua `6/6` Live Smoke-Test và vá nóng 5 lỗi thực địa (`DEF-004`..`DEF-008` — commits `ed47a18`, `639dbcb`).
  - **[Ngày 63] Phiên UAT Giả lập Vai Chị Lan trên Cloud Public URL (`4` Vai trò `Guest`/`Owner`/`Manager`/`Tenant` & Desktop/Mobile):** Xây dựng và thực thi `scripts/uat-cloud-walkthrough.ps1` đạt **`13/13` PASS** trực tiếp trên Cloud thật (Dashboard `64` phòng `539ms < 3s`, `BR-14` & `OwnerOnly` chặn `7/7` API `403`, Tenant IDOR `403`, SePay VietQR `VCB 1037854755`, PDF `%PDF-` & 3 tệp Excel `.xlsx` hợp lệ); hoàn tất duyệt trực quan 5 chặng trên trình duyệt thật (Desktop `1280×800` & Mobile `390×844` — `0` Console errors, `0` HTTP 5xx, `0px` tràn ngang); ban hành **`docs/testing/UAT_SESSION_REPORT_DAY63.md`**, cập nhật `TEST_PLAN_AND_CASES.md` (`v1.7`, `103/104` TC PASS, `0` Blocker/Critical) và tổng hợp `6` mục tinh chỉnh nhỏ (`UAT-01`..`UAT-06`) chuyển sang Ngày 64.
