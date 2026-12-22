# MBHMS — Hồ Sơ Trạng Thái Dự Án (PROJECT_STATE.md)

> **Dự án:** Mini Boarding House Management System (MBHMS) — Quy mô 3 dãy / 64 phòng (Làng Đại học Thủ Đức, TP.HCM)  
> **Trạng thái hiện tại:** ✅ **HOÀN TẤT GIAI ĐOẠN 4 — SPRINT 2 (`v0.4-phase4` | `262/262` Tests PASS — SẴN SÀNG SPRINT 3 / NGÀY 46)**  
> **Cập nhật lần cuối:** 2027-01-03 (Nghiệm thu cuối Giai đoạn 4 — Ngày 45)

---

## 1. Bảng Mốc Phát Hành & Git Tags Đã Phê Duyệt

| Mốc Kiểm Soát | Git Tag | Phạm Vi Hoàn Thành | Trạng Thái |
| :--- | :--- | :--- | :---: |
| **Giai đoạn 1 (Ngày 1–10)** | `v0.1.0-foundation` | Hạ tầng Monorepo (.NET 10 + Next.js 16), Docker Compose, GitHub Actions CI, Vision & Scope, CR-01 | ✅ APPROVED |
| **Checkpoint 1 (Ngày 11)** | `cp-01-erd-approved` | Sơ đồ ERD chuẩn hóa 16 bảng (`erd.dbml` / `erd.svg`), khóa chính/ngoại, Soft Delete | ✅ APPROVED |
| **Checkpoint 2 (Ngày 12–15)** | `cp-02-flows-approved` | Use Case Overview + 10 đặc tả Use Cases, 3 Sequence Diagrams, 5 BPMN 2.0 | ✅ APPROVED |
| **Checkpoint 3 (Ngày 16–18 + Refresh v2.0)** | `cp-03-ui-ux-approved` | Low-fi Wireframes (`1440px` / `360px`), **13 màn hình Hi-Fi PNG 2x** chuẩn `ui-ux-pro-max` (Swiss Trust Teal `#0F766E`), `DESIGN.md` v2.0 & `globals.css` | ✅ APPROVED |
| **Checkpoint 4 – Gate 1 (Ngày 19–20)** | `cp-04-ba-docs-approved` | `docs/03_data_dictionary.md` (16 bảng / 184 cột), `docs/MBHMS_SRS_v1.0.md` (10 chương, 100% SePay `CR-01`), `RTM.md` (`40 Must / 8 Should`) | ✅ APPROVED |
| **Checkpoint 4 – Gate 2 (Ngày 21–25)** | `cp-04-analysis-baseline` / `v0.2-phase2` | `docs/04_api_contract.md` (8 nhóm API), 16 EF Core Entities + 16 Configurations + Migration `AddFullDomainSchema`, Global Query Filters (`BR-14`), `AuditLogSaveChangesInterceptor` (`NFR-11`), gói SQL Supabase Cloud | ✅ APPROVED |
| **Giai đoạn 3 — Sprint 1 (Ngày 26–35)** | `v0.3-phase3` | **100% Module 8 (Auth/Users), Module 1 (Dãy/Phòng/Grid/5 ảnh), Module 2 (Khách thuê CCCD 12 số, Hợp đồng, PDF Inline, Gia hạn nối tiếp, Chấm dứt phạt cọc 50%, Background Job nhắc 30 ngày & Nhắc trực tiếp trên màn hình)** — `19/19` FRs Sprint 1 | ✅ APPROVED |
| **Giai đoạn 4 — Sprint 2 (Ngày 36–45)** | **`v0.4-phase4`** | **100% Module 3 (Điện hàng tháng, Cảnh báo >200%, Offline-First Dexie.js + Sync Idempotent `ClientSyncId`, Đơn giá tùy chỉnh `NOTE-07`, Biểu đồ Recharts 12 tháng) & 100% Module 4 (Cronjob sinh hóa đơn ngày 28 64 phòng <30s, 17 cột Snapshot, Phụ thu/Giảm trừ nháp, Phát hành Email/In-app, SePay VietQR động & Thu tiền mặt, SePay Webhook `Apikey` hằng thời gian, Cronjob Quá hạn sau 23:59 ngày 05 + Nhắc nợ 3 ngày, Xuất & Xem trực tiếp PDF Hóa đơn `QuestPDF`)** — `15/15` FRs Sprint 2 (`34/48` FRs toàn hệ thống) | ✅ APPROVED |

---

## 2. Kết Quả Kiểm Duyệt Kỹ Thuật Cuối Giai Đoạn 4 — Sprint 2 (Ngày 45)

| Trục Nghiệm Thu (`AGENTS.md` Quy tắc #6) | Tiêu Chí Bắt Buộc | Kết Quả Xác Minh Thực Tế |
| :--- | :--- | :--- |
| **Build Quality — Backend (.NET 10)** | `dotnet build backend/MBHMS.sln` đạt `0 Warning(s), 0 Error(s)` | ✅ **PASS** (`0 Warning(s), 0 Error(s)` — đã nâng cấp `Microsoft.Bcl.Cryptography 11.0.1` vá triệt để `NU1903`) |
| **Build Quality — Frontend (Next.js 16)** | `npm --prefix frontend run build` sạch `0 Errors`, build đủ toàn bộ routes Sprint 1–2 | ✅ **PASS** (`22/22` static pages, `0 Errors`) |
| **Test Quality — Unit & E2E Integration (xUnit)** | 100% PASS toàn bộ test của Giai đoạn 1–4, bao gồm `InvoicePdfTests` & 4 kịch bản E2E `Sprint2EndToEndLifecycleTests` | ✅ **PASS (`262/262 Passed, 0 Failed, 0 Skipped`)** |
| **Security & RBAC Audit (`BR-14`, `NFR-04..06`, `CR-01`)** | `Apikey` hằng thời gian (`CryptographicOperations.FixedTimeEquals`), khóa chéo dãy `Manager` `403`, ẩn `DRAFT` với `Tenant`, `0` credentials thật lộ | ✅ **PASS (`0` real secret leaks)** |
| **Clean UI Copy & Inline PDF Audit** | Tuân thủ `.agent/rules/clean-ui-copy.md` & `NOTE-06`: 0 chữ giải thích thừa trong ngoặc, 0 mã nội bộ trên UI, PDF Hợp đồng & PDF Hóa đơn nhúng trực tiếp `<iframe>` | ✅ **PASS (`0` vi phạm trên giao diện)** |
| **Documentation & RTM Sync** | `15/15` FRs Sprint 2 (`FR-15`–`FR-29`), `10/10` Daily Plans (`DAY-036`–`DAY-045`), `IMPLEMENTATION_NOTES.md`, `DEVELOPMENT_LOG.md`, `verify-scope.ps1` | ✅ **PASS (`100%` đồng bộ)** |

---

## 3. Hiện Trạng 7 Lưu Ý Triển Khai (`IMPLEMENTATION_NOTES.md`)

- **`NOTE-01` (Remember Me):** ✅ Hoàn tất (Ngày 26) — Cookie `HttpOnly` 14 ngày / Session Cookie.
- **`NOTE-02` (Khóa tạm thời & Rate Limit):** ✅ Hoàn tất (Ngày 26) — Sai 5 lần $\rightarrow$ `423 Locked` 15 phút + IP Rate Limit `429`.
- **`NOTE-03` (Idle Session Timeout):** ✅ Hoàn tất (Ngày 26–27) — Hộp thoại cảnh báo đếm ngược 60s & tự đăng xuất.
- **`NOTE-04` (BCrypt Password Hashing):** ✅ Hoàn tất (Ngày 26–27) — `WorkFactor = 11` trên toàn luồng Auth/Users.
- **`NOTE-05` (On-Screen Reminders):** 🔄 Hoàn tất Sprint 1–2 (Ngày 34, 37, 41, 44) — `ExpiringContractsBanner`, nhắc đồng bộ điện ngoại tuyến, banner hóa đơn chưa thanh toán trên `/portal` & `OverdueInvoicesBanner` trên `/dashboard`, `/invoices` (mở rộng Ticket & Hộp thông báo chuông ở Sprint 3).
- **`NOTE-06` (Inline File Viewer):** 🔄 Hoàn tất Sprint 1–2 (Ngày 29, 30, 32, 36, 38, 45) — `FilePreviewModal` ảnh phòng/CCCD/công tơ điện Signed URL, nhúng trực tiếp PDF Hợp đồng & **PDF Hóa đơn `InvoicePdfInlinePanel` (`<iframe>`)** (mở rộng ảnh Ticket ở Sprint 3).
- **`NOTE-07` (Chủ nhà tùy chỉnh Đơn giá Dịch vụ):** ✅ Hoàn tất (Ngày 38–39) — Bảng `UtilityPriceSettings`, API `OwnerOnly`, tự động áp vào máy tính dịch vụ & Cronjob hóa đơn mà vẫn bảo toàn 17 cột Snapshot lịch sử.

---

## 4. Lộ Trình Bước Sang Giai Đoạn 5 — Sprint 3 (Ngày 46 – Ngày 55)

Toàn bộ phân hệ Auth/Nhà/Phòng/Hợp đồng (Sprint 1) và Điện Nước Offline/Hóa đơn/SePay VietQR/Webhook/Quá hạn/PDF (Sprint 2) đã ổn định và được bảo vệ bởi `262` kiểm thử tự động. Dự án sẵn sàng bước sang **Giai đoạn 5 — Sprint 3: Sự cố (Tickets), Thông báo In-app/Email & Dashboard Báo cáo**:
1. **Ngày 46–47:** Báo cáo sự cố kèm tối đa 3 ảnh & xem ảnh trực tiếp (`FR-30`, `NOTE-06`), quản lý 4 trạng thái Ticket, bình luận trao đổi và đánh giá `1–5` sao (`FR-31`–`FR-34`).
2. **Ngày 48–49:** Hộp thông báo In-app (chuông + badge chưa đọc `FR-35`, `FR-36`, `NOTE-05`), Email tự động đa kịch bản (`FR-37`) và Owner gửi thông báo chung cả dãy (`FR-38`).
3. **Ngày 50–55:** Dashboard 4 KPI thật `< 3s` (`FR-39`, `NFR-01`), Báo cáo doanh thu 12 tháng Recharts (`FR-40`), Công nợ & Tỷ lệ lấp đầy (`FR-41`, `FR-42`), Xuất báo cáo Excel `.xlsx` (`FR-43`), Backup/Timezone Audit (`NFR-10`, `NFR-13`), Responsive `360px` toàn hệ thống (`NFR-08`) và chốt mốc **`v0.5-phase5`**.
