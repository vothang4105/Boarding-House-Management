# MBHMS — Hồ Sơ Trạng Thái Dự Án (PROJECT_STATE.md)

> **Dự án:** Mini Boarding House Management System (MBHMS) — Quy mô 3 dãy / 64 phòng (Làng Đại học Thủ Đức, TP.HCM)  
> **Trạng thái hiện tại:** ✅ **HOÀN TẤT GIAI ĐOẠN 5 — SPRINT 3 (`v0.5-phase5` | `48/48` FRs 100% MVP COMPLETE | `370/370` Tests PASS — SẴN SÀNG GIAI ĐOẠN 6 / E2E & UAT NGÀY 56)**  
> **Cập nhật lần cuối:** 2027-01-13 (Đóng băng Tính năng & Nghiệm thu Cuối Giai đoạn 5 — Ngày 55)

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
| **Giai đoạn 4 — Sprint 2 (Ngày 36–45)** | `v0.4-phase4` | **100% Module 3 (Điện hàng tháng, Cảnh báo >200%, Offline-First Dexie.js + Sync Idempotent `ClientSyncId`, Đơn giá tùy chỉnh `NOTE-07`, Biểu đồ Recharts 12 tháng) & 100% Module 4 (Cronjob sinh hóa đơn ngày 28 64 phòng <30s, 17 cột Snapshot, Phụ thu/Giảm trừ nháp, Phát hành Email/In-app, SePay VietQR động & Thu tiền mặt, SePay Webhook `Apikey` hằng thời gian, Cronjob Quá hạn sau 23:59 ngày 05 + Nhắc nợ 3 ngày, Xuất & Xem trực tiếp PDF Hóa đơn `QuestPDF`)** — `15/15` FRs Sprint 2 (`34/48` FRs) | ✅ APPROVED |
| **Giai đoạn 5 — Sprint 3 (Ngày 46–55)** | **`v0.5-phase5`** | **100% Module 5 (Tickets 3 ảnh Signed URL, 4 trạng thái + quy tắc chờ 3 ngày đóng, bình luận 2 chiều, đánh giá 1–5 sao), 100% Module 6 (Chuông In-app `NotificationBell`, `OnScreenRemindersBanner`, 4 mẫu Email HTML Trust Teal, Owner Broadcast toàn dãy), 100% Module 7 (Dashboard 4 KPI thật `< 3s`, Báo cáo Doanh thu 12 tháng Recharts, Công nợ quá hạn `BR-14`, Tỷ lệ lấp đầy, Xuất OpenXML Excel `.xlsx`), Backup tự động 30 ngày & UTC+7 (`NFR-10`, `NFR-13`), Responsive `360px+` & Mobile Drawer theo vai trò (`NFR-07`, `NFR-08`), Tự động sinh mã phòng (`{Dãy}{Tầng}{01..}`)** — `14/14` FRs Sprint 3 (**`48/48` FRs MVP 100%**) | ✅ APPROVED |

---

## 2. Kết Quả Kiểm Duyệt Kỹ Thuật Cuối Giai Đoạn 5 — Sprint 3 (Ngày 55)

| Trục Nghiệm Thu (`AGENTS.md` Quy tắc #6) | Tiêu Chí Bắt Buộc | Kết Quả Xác Minh Thực Tế |
| :--- | :--- | :--- |
| **Build Quality — Backend (.NET 10)** | `dotnet build backend/MBHMS.sln --no-restore -m:1` đạt `0 Warning(s), 0 Error(s)` | ✅ **PASS (`0 Warning(s), 0 Error(s)`)** |
| **Build Quality — Frontend (Next.js 16)** | `npm --prefix frontend run build` sạch `0 Errors`, build đủ toàn bộ routes Sprint 1–3 | ✅ **PASS (`25/25` static pages, `0 Errors`)** |
| **Test Quality — Unit & E2E Integration (xUnit)** | 100% PASS toàn bộ test của Giai đoạn 1–5, bao gồm 5 kịch bản E2E `Sprint3EndToEndLifecycleTests` | ✅ **PASS (`370/370 Passed, 0 Failed, 0 Skipped`)** |
| **Security & RBAC Audit (`BR-14`, `NFR-04..06`, `CR-01`)** | Cô lập dãy `Manager` `403`, khóa `OwnerOnly` & `TenantOnly`, `Apikey` hằng thời gian, Signed URL `900s`, `0` credentials thật lộ | ✅ **PASS (`0` real secret leaks)** |
| **Clean UI Copy, Theme & Responsive Audit (`NFR-07`, `NFR-08`)** | Tuân thủ `.agent/rules/clean-ui-copy.md` & Trust Teal Mẫu 3: `0` `dark:*`, `0` `/admin/dashboard`, `0` mã nội bộ trên UI, `360px+` Mobile Drawer & role-aware `BottomNav`, PDF nhúng trực tiếp `<iframe>` | ✅ **PASS (`0` vi phạm trên giao diện)** |
| **Documentation & RTM Sync** | `48/48` FRs (`40` Must + `8` Should), `14/14` BRs, `13/13` NFRs, `7/7` NOTEs, `10/10` Daily Plans Sprint 3 (`DAY-046`–`DAY-055`), `DEVELOPMENT_LOG.md`, `verify-scope.ps1` | ✅ **PASS (`100%` đồng bộ)** |

---

## 3. Hiện Trạng 7 Lưu Ý Triển Khai (`IMPLEMENTATION_NOTES.md` — `7/7` Hoàn tất 100%)

- **`NOTE-01` (Remember Me):** ✅ Hoàn tất (Ngày 26) — Cookie `HttpOnly` 14 ngày / Session Cookie.
- **`NOTE-02` (Khóa tạm thời & Rate Limit):** ✅ Hoàn tất (Ngày 26) — Sai 5 lần $\rightarrow$ `423 Locked` 15 phút + IP Rate Limit `429`.
- **`NOTE-03` (Idle Session Timeout):** ✅ Hoàn tất (Ngày 26–27) — Hộp thoại cảnh báo đếm ngược 60s & tự đăng xuất.
- **`NOTE-04` (BCrypt Password Hashing):** ✅ Hoàn tất (Ngày 26–27) — `WorkFactor = 11` trên toàn luồng Auth/Users.
- **`NOTE-05` (On-Screen Reminders):** ✅ Hoàn tất 100% (Ngày 34, 37, 41, 44, 48–50) — `ExpiringContractsBanner`, nhắc đồng bộ điện ngoại tuyến, nhắc hóa đơn chưa thanh toán `/portal`, `OverdueInvoicesBanner`, `NotificationBell` Header & `OnScreenRemindersBanner` sự cố/thông báo toàn dãy.
- **`NOTE-06` (Inline File Viewer):** ✅ Hoàn tất 100% (Ngày 29, 30, 32, 36, 38, 45–47) — `FilePreviewModal` ảnh phòng/CCCD/công tơ điện/ảnh sự cố Ticket Signed URL, nhúng trực tiếp PDF Hợp đồng & PDF Hóa đơn `InvoicePdfInlinePanel` (`<iframe>`).
- **`NOTE-07` (Chủ nhà tùy chỉnh Đơn giá Dịch vụ):** ✅ Hoàn tất (Ngày 38–39) — Bảng `UtilityPriceSettings`, API `OwnerOnly`, tự động áp vào máy tính dịch vụ & Cronjob hóa đơn mà vẫn bảo toàn 17 cột Snapshot lịch sử.

---

## 4. Lộ Trình Bước Sang Giai Đoạn 6 — Tích hợp, Kiểm thử E2E & UAT (Ngày 56 – Ngày 65)

Hệ thống đã **Đóng băng tính năng (Feature Freeze)** với **100% yêu cầu MVP (`48/48` FRs)** hoàn chỉnh và được bảo vệ bởi **`370` kiểm thử tự động**. Dự án sẵn sàng bước sang **Giai đoạn 6: Tích hợp toàn diện, E2E Testing, Bảo mật `BR-14` & UAT**:
1. **Ngày 56–57:** Xây dựng kịch bản kiểm thử toàn diện theo Acceptance Criteria và chạy kiểm thử E2E toàn chuỗi (Tạo phòng $\rightarrow$ Hợp đồng $\rightarrow$ Nhập điện $\rightarrow$ Hóa đơn $\rightarrow$ Thanh toán SePay VietQR $\rightarrow$ Ticket & Dashboard).
2. **Ngày 58–60:** Kiểm thử bảo mật phân quyền chéo `BR-14`, kiểm thử Offline-First & tương thích trình duyệt (Chrome, Safari, Edge), xử lý sạch 100% lỗi Blocker/Critical.
3. **Ngày 61–65:** Chuẩn bị bộ dữ liệu Seed quy mô thực tế (1 Owner, 2 Manager, 10 Tenant, 64 phòng, 3 dãy), chạy UAT cùng khách hàng, đo hiệu năng thực tế (`< 3s` Dashboard, `< 30s` sinh 64 hóa đơn) và nghiệm thu Giai đoạn 6 (`v0.6-phase6`).
