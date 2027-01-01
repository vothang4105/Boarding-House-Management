# MBHMS — Hồ Sơ Trạng Thái Dự Án (PROJECT_STATE.md)

> **Dự án:** Mini Boarding House Management System (MBHMS) — Quy mô 3 dãy / 64 phòng (Làng Đại học Thủ Đức, TP.HCM)  
> **Trạng thái hiện tại:** ✅ **HOÀN TẤT 7/7 GIAI ĐOẠN — PHÁT HÀNH BÀN GIAO CHÍNH THỨC `v1.0-release` (70/70 Ngày · `48/48` FRs · `16/16` Deliverables · `8/8` AC · `407/407` xUnit PASS · `5/5` Cloud Live PASS — Sẵn sàng bước vào Buffer Ngày 71–80)**  
> **Public Demo URLs:** Frontend `https://boarding-house-management-xi.vercel.app` · Backend `https://mbhms-api.onrender.com`  
> **Cập nhật lần cuối:** 2027-01-28 (Hoàn tất Ngày 70 — Tổng duyệt 4 trụ cột & Ban hành Hồ sơ Bàn giao Toàn bộ Sản phẩm `v1.0-release` trên nhánh `release/phase7-packaging-handover`)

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
| **Giai đoạn 5 — Sprint 3 (Ngày 46–55)** | `v0.5-phase5` | **100% Module 5 (Tickets 3 ảnh Signed URL, 4 trạng thái + quy tắc chờ 3 ngày đóng, bình luận 2 chiều, đánh giá 1–5 sao), 100% Module 6 (Chuông In-app `NotificationBell`, `OnScreenRemindersBanner`, 4 mẫu Email HTML Trust Teal, Owner Broadcast toàn dãy), 100% Module 7 (Dashboard 4 KPI thật `< 3s`, Báo cáo Doanh thu 12 tháng Recharts, Công nợ quá hạn `BR-14`, Tỷ lệ lấp đầy, Xuất OpenXML Excel `.xlsx`), Backup tự động 30 ngày & UTC+7 (`NFR-10`, `NFR-13`), Responsive `360px+` & Mobile Drawer theo vai trò (`NFR-07`, `NFR-08`), Tự động sinh mã phòng (`{Dãy}{Tầng}{01..}`)** — `14/14` FRs Sprint 3 (**`48/48` FRs MVP 100%**) | ✅ APPROVED |
| **Giai đoạn 6 — Integration, Cloud & UAT (Ngày 56–65)** | **`v0.6-phase6`** | **104 Kịch bản Kiểm thử (`TEST_PLAN_AND_CASES.md v2.0`), 5 kịch bản E2E toàn hệ thống (`FullSystemEndToEndTests`), 14 kiểm thử Bảo mật `BR-14` & Offline (`CrossBuildingSecurityAndOfflineAuditTests`), 6 Benchmark 64 phòng/768 HĐ (`ScalePerformanceBenchmarkTests`) + Brotli/Gzip, Bộ Seed Data Idempotent 64 phòng / 3 dãy (`DemoSeedDataTests`), Deploy thực tế lên Render (`https://mbhms-api.onrender.com`) + Vercel (`https://boarding-house-management-xi.vercel.app`) + Supabase (`mbhms-db`), Phiên UAT 4 vai trò (`13/13` Live Cloud UAT PASS), Tinh chỉnh `UAT-01..06` & Biên bản Nghiệm thu MVP (`MVP_ACCEPTANCE_REPORT_PHASE6.md`)** — **`8/8` AC PASS · `407/407` xUnit PASS** | ✅ APPROVED |
| **Giai đoạn 7 — Đóng gói & Bàn giao (Ngày 66–70)** | **`v1.0-release`** | **`README.md` chuẩn Portfolio + 8 Ảnh Cloud (`docs/screenshots/`), Nâng cấp UX Sidebar 4 cụm & `Phòng trọ` hợp nhất (`ADHOC-UX-01`), Vá Swagger upload & xuất `mbhms.openapi.json` (`3.0.4`, `86` ops) + `MBHMS.postman_collection.json` (`86/86`), Kịch bản + `demo-rehearsal-prep.ps1` + Video Demo bản chốt (`2m 28s` Full HD), Bộ 14 Slide 16:9 (`MBHMS_DEFENSE_SLIDES.html`) + 15 Q&A (`DEFENSE_PRESENTATION_OUTLINE_AND_QA.md`), Hồ sơ Bàn giao (`FINAL_HANDOVER_PACKAGE_v1.0.md` — `16/16` Deliverables) & Tổng duyệt 4 trụ cột Ngày 70 (`0/0` Build · `407/407` xUnit · `25/25` Next.js · `5/5` Cloud Live)** | ✅ READY TO TAG |

---

## 2. Kết Quả Kiểm Duyệt Kỹ Thuật Cuối Giai Đoạn 6 — Nghiệm Thu MVP (Ngày 65)

| Trục Nghiệm Thu (`AGENTS.md` Quy tắc #6) | Tiêu Chí Bắt Buộc | Kết Quả Xác Minh Thực Tế |
| :--- | :--- | :--- |
| **Build Quality — Backend (.NET 10)** | `dotnet build backend/MBHMS.sln --no-restore -m:1` đạt `0 Warning(s), 0 Error(s)` | ✅ **PASS (`0 Warning(s), 0 Error(s)`)** |
| **Build Quality — Frontend (Next.js 16 Turbopack)** | `tsc --noEmit` & `npm --prefix frontend run build` sạch `0 Errors`, Tailwind CSS v4 biên dịch đủ | ✅ **PASS (`0` TS errors · `25/25` static pages · `81.8 KB` CSS)** |
| **Test Quality — Unit, Security, Scale & Seed (xUnit)** | 100% PASS toàn bộ kiểm thử tự động Giai đoạn 1–6 (`41` tệp) | ✅ **PASS (`407/407 Passed, 0 Failed, 0 Skipped`, `28s`)** |
| **Live Cloud UAT — 4 Vai trò (Render + Vercel + Supabase)** | `scripts/uat-cloud-walkthrough.ps1` đạt `100%` trên Public URL thật | ✅ **PASS (`13/13` PASS — Dashboard `< 3s`, `BR-14` `7/7` `403`, VietQR `VCB`, PDF & 3 Excel `.xlsx`)** |
| **Security & Clean UI Audit** | `0` credentials thật lộ, `0` `dark:*`, `0` mã nội bộ UI, `verify-scope.ps1` PASS | ✅ **PASS (`0` secret leaks · `0` `dark:*` · `[SCOPE AUDIT PASSED]`)** |
| **Acceptance & Documentation Sync** | `8/8` AC (`AC-01`–`AC-08`), `104/104` TC, `MVP_ACCEPTANCE_REPORT_PHASE6.md`, `RTM.md`, `DEVELOPMENT_LOG.md` | ✅ **PASS (`100%` đồng bộ)** |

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

## 4. Lộ Trình Giai Đoạn 7 — Đóng gói & Bàn giao Sản phẩm (Ngày 66 – Ngày 70)

Sản phẩm **MBHMS v1.0** đã hoàn tất **Nghiệm thu MVP Giai đoạn 6 (`v0.6-phase6`)** (đã merge vào `main` và gắn tag `v0.6-phase6`) và đang tiến hành **Giai đoạn 7 (Ngày 66 – Ngày 70)** trên nhánh `release/phase7-packaging-handover`:
1. **Ngày 66 & `ADHOC-UX-01`:** ✅ Hoàn thiện `README.md` chuẩn GitHub Portfolio kèm 8 ảnh chụp thực tế (`docs/screenshots/`) + tinh chỉnh Sidebar 4 cụm & hợp nhất màn hình `Phòng trọ` (`6/6` Live Browser Test PASS).
2. **Ngày 67:** ✅ Sửa lỗi Swashbuckle HTTP 500 trên 5 Controller upload (`[FromForm]` wrapper, `0/0` build, `407/407` xUnit PASS), xuất `mbhms.openapi.json` (`3.0.4`, `71` paths / `86` ops / `179` schemas) & tạo bộ `MBHMS.postman_collection.json` (`10` thư mục / `86/86` khớp 1–1) + 2 Environments (Local & Cloud).
3. **Ngày 68:** ✅ Biên soạn kịch bản Storyboard `04:45` (`<= 5` phút, 6 phân cảnh vàng kèm lời bình Voiceover), Checklist tiền kỳ/hậu kỳ OBS/CapCut và script 1-click `scripts/demo-rehearsal-prep.ps1` (`5/5` PASS trực tiếp trên Render + Vercel, xác minh sẵn sàng `HD202612A102` SePay VietQR).
4. **Ngày 69:** ✅ Thiết kế bộ **14 Slide thuyết trình bảo vệ dự án chuẩn 16:9** (`docs/handover/MBHMS_DEFENSE_SLIDES.html` chuẩn Swiss Trust Teal `#0F766E`, phím điều hướng, Ghi chú thuyết trình `N`, xuất PDF `@media print`, kiểm định trực quan `0` lỗi ảnh/Console) và **Kịch bản thuyết trình 11 phút 30 giây + Ngân hàng 15 câu hỏi phản biện** (`docs/handover/DEFENSE_PRESENTATION_OUTLINE_AND_QA.md`).
5. **Ngày 70:** ✅ Tổng duyệt mới 4 trụ cột chất lượng (`dotnet build` `0/0`, `407/407` xUnit PASS, `tsc` `0` lỗi, `next build` `25/25`, Live Cloud `5/5` PASS), ban hành `docs/handover/FINAL_HANDOVER_PACKAGE_v1.0.md` (`16/16` Deliverables), đồng bộ `README.md`, `SRS.md`, `RTM.md v2.0` & `DEVELOPMENT_LOG.md` — sẵn sàng merge vào `main` và gắn tag **`v1.0-release`**, sau đó bước vào Buffer Ngày 71–80.
