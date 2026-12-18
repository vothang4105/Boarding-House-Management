# MBHMS — Hồ Sơ Trạng Thái Dự Án (PROJECT_STATE.md)

> **Dự án:** Mini Boarding House Management System (MBHMS) — Quy mô 3 dãy / 64 phòng (Làng Đại học Thủ Đức, TP.HCM)  
> **Trạng thái hiện tại:** ✅ **HOÀN TẤT GIAI ĐOẠN 3 — SPRINT 1 (`v0.3-phase3` | `141/141` Tests PASS — SẴN SÀNG SPRINT 2 / NGÀY 36)**  
> **Cập nhật lần cuối:** 2026-12-24 (Nghiệm thu cuối Giai đoạn 3 — Ngày 35)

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
| **Giai đoạn 3 — Sprint 1 (Ngày 26–35)** | **`v0.3-phase3`** | **100% Module 8 (Auth/Users), Module 1 (Dãy/Phòng/Grid/5 ảnh), Module 2 (Khách thuê CCCD 12 số, Hợp đồng, PDF Inline, Gia hạn nối tiếp, Chấm dứt phạt cọc 50%, Background Job nhắc 30 ngày & Nhắc trực tiếp trên màn hình)** — `19/19` FRs Sprint 1 | ✅ APPROVED |

---

## 2. Kết Quả Kiểm Duyệt Kỹ Thuật Cuối Giai Đoạn 3 — Sprint 1 (Ngày 35)

| Trục Nghiệm Thu (`AGENTS.md` Quy tắc #6) | Tiêu Chí Bắt Buộc | Kết Quả Xác Minh Thực Tế |
| :--- | :--- | :--- |
| **Build Quality — Backend (.NET 10)** | `dotnet build backend/MBHMS.sln` đạt `0 Warning(s), 0 Error(s)` | ✅ **PASS** (`0 Warning(s), 0 Error(s)`) |
| **Build Quality — Frontend (Next.js 16)** | `npm --prefix frontend run build` sạch `0 Errors`, build đủ toàn bộ routes Sprint 1 | ✅ **PASS** (`19/19` static pages, `0 Errors`) |
| **Test Quality — Unit & E2E Integration (xUnit)** | 100% PASS toàn bộ test của Giai đoạn 1–3, bao gồm 5 kịch bản E2E xuyên luồng `Sprint1EndToEndLifecycleTests` | ✅ **PASS (`141/141 Passed, 0 Failed, 0 Skipped`)** |
| **Security & RBAC Audit (`BR-14`, `NFR-04..06`)** | `BCrypt WorkFactor = 11`, JWT + Remember Me (`NOTE-01`), Lockout 5 lần / 15 phút (`NOTE-02`), Idle Timeout (`NOTE-03`), Signed URL `900s`, 0 credentials thật lộ | ✅ **PASS (`0` real secret leaks)** |
| **Clean UI Copy & Inline PDF Audit** | Tuân thủ `.agent/rules/clean-ui-copy.md` & `NOTE-06`: 0 chữ giải thích thừa trong ngoặc, 0 mã nội bộ trên UI, PDF Hợp đồng nhúng trực tiếp `<iframe>` | ✅ **PASS (`0` vi phạm trên toàn Frontend)** |
| **Documentation & RTM Sync** | `19/19` FRs Sprint 1 (`FR-01`–`FR-14`, `FR-44`–`FR-48`), `10/10` Daily Plans (`DAY-026`–`DAY-035`), `IMPLEMENTATION_NOTES.md`, `DEVELOPMENT_LOG.md`, `verify-scope.ps1` | ✅ **PASS (`100%` đồng bộ)** |

---

## 3. Hiện Trạng 6 Lưu Ý Triển Khai (`IMPLEMENTATION_NOTES.md`)

- **`NOTE-01` (Remember Me):** ✅ Hoàn tất (Ngày 26) — Cookie `HttpOnly` 14 ngày / Session Cookie.
- **`NOTE-02` (Khóa tạm thời & Rate Limit):** ✅ Hoàn tất (Ngày 26) — Sai 5 lần $\rightarrow$ `423 Locked` 15 phút + IP Rate Limit `429`.
- **`NOTE-03` (Idle Session Timeout):** ✅ Hoàn tất (Ngày 26–27) — Hộp thoại cảnh báo đếm ngược 60s & tự đăng xuất.
- **`NOTE-04` (BCrypt Password Hashing):** ✅ Hoàn tất (Ngày 26–27) — `WorkFactor = 11` trên toàn luồng Auth/Users.
- **`NOTE-05` (On-Screen Reminders):** 🔄 Hoàn tất giai đoạn 1 (Ngày 34) — `ExpiringContractsBanner` trên `/contracts`, `/dashboard`, `/my-contracts`, `/portal` (mở rộng Hóa đơn/Ticket ở Sprint 2–3).
- **`NOTE-06` (Inline File Viewer):** 🔄 Hoàn tất giai đoạn 1 (Ngày 29, 30, 32) — `FilePreviewModal` ảnh phòng/CCCD Signed URL & nhúng trực tiếp PDF Hợp đồng `<iframe>` (mở rộng ảnh công tơ, PDF Hóa đơn, ảnh Ticket ở Sprint 2–3).

---

## 4. Lộ Trình Bước Sang Giai Đoạn 4 — Sprint 2 (Ngày 36 – Ngày 45)

Toàn bộ nền tảng xác thực, phân quyền `BR-14`, danh mục Nhà/Phòng và vòng đời Hợp đồng đã ổn định và được bảo vệ bằng `141` test tự động. Dự án sẵn sàng bước sang **Giai đoạn 4 — Sprint 2: Điện Nước Offline-First, Hóa Đơn Tự Động & Thanh Toán SePay VietQR/Webhook**:
1. **Ngày 36–37:** Nhập chỉ số điện hàng tháng, cảnh báo vượt `200%` TB 3 tháng (`FR-15`–`FR-17`) và **Offline-First Sync bằng `Dexie.js` (`IndexedDB`) + Idempotent `ClientSyncId`** (`FR-18`, `NFR-09`).
2. **Ngày 38–41:** Tính nước/Internet/rác/xe (`BR-01`–`BR-05`, `FR-19`–`FR-20`), Cronjob sinh hóa đơn hàng loạt ngày 28 `< 30s` (`FR-21`–`FR-22`, `BR-07`, `NFR-02`), phụ thu (`FR-23`) và phát hành qua Email/In-app (`FR-24`).
3. **Ngày 42–45:** SePay VietQR động NAPAS247 (`FR-25`, `CR-01`), SePay Webhook đối soát tự động (`FR-26`), Cronjob Quá hạn sau ngày 05 (`FR-27`–`FR-28`, `BR-08`), xuất & xem trực tiếp **PDF Hóa đơn** (`FR-29`, `NOTE-06`) và chốt mốc `v0.4-phase4`.
