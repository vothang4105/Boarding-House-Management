# MBHMS — Hồ Sơ Trạng Thái Dự Án (PROJECT_STATE.md)

> **Dự án:** Mini Boarding House Management System (MBHMS) — Quy mô 3 dãy / 64 phòng (Làng Đại học Thủ Đức, TP.HCM)  
> **Trạng thái hiện tại:** ✅ **HOÀN TẤT GIAI ĐOẠN 2 (CP-04 GATE 2 APPROVED — SẴN SÀNG 100% CHO SPRINT 1 / NGÀY 26)**  
> **Cập nhật lần cuối:** 2026-12-18 (Đã đôn lịch liên tục sang Ngày 26–70 + 10 ngày Buffer 71–80)

---

## 1. Bảng Mốc Phát Hành & Git Tags Đã Phê Duyệt

| Mốc Kiểm Soát | Git Tag | Phạm Vi Hoàn Thành | Trạng Thái |
| :--- | :--- | :--- | :---: |
| **Giai đoạn 1 (Ngày 1–10)** | `v0.1.0-foundation` | Hạ tầng Monorepo (.NET 10 + Next.js 16), Docker Compose, GitHub Actions CI, Vision & Scope, CR-01 | ✅ APPROVED |
| **Checkpoint 1 (Ngày 11)** | `cp-01-erd-approved` | Sơ đồ ERD chuẩn hóa 16 bảng (`erd.dbml` / `erd.svg`), khóa chính/ngoại, Soft Delete | ✅ APPROVED |
| **Checkpoint 2 (Ngày 12–15)** | `cp-02-flows-approved` | Use Case Overview + 10 đặc tả Use Cases, 3 Sequence Diagrams, 5 BPMN 2.0 | ✅ APPROVED |
| **Checkpoint 3 (Ngày 16–18 + Refresh v2.0)** | `cp-03-ui-ux-approved` | Low-fi Wireframes (`1440px` / `360px`), **13 màn hình Hi-Fi PNG 2x** chuẩn `ui-ux-pro-max` (Swiss Trust Teal `#0F766E`), `DESIGN.md` v2.0 & `globals.css` | ✅ APPROVED |
| **Checkpoint 4 – Gate 1 (Ngày 19–20)** | `cp-04-ba-docs-approved` | `docs/03_data_dictionary.md` (16 bảng / 184 cột), `docs/MBHMS_SRS_v1.0.md` (10 chương, 100% SePay `CR-01`), `RTM.md` (`40 Must / 8 Should`) | ✅ APPROVED |
| **Checkpoint 4 – Gate 2 (Ngày 21–25)** | **`cp-04-analysis-baseline`** / **`v0.2-phase2`** | `docs/04_api_contract.md` (8 nhóm API), 16 EF Core Entities + 16 Configurations + Migration `AddFullDomainSchema`, Global Query Filters (`BR-14`), `AuditLogSaveChangesInterceptor` (`NFR-11`), gói SQL Supabase Cloud (`supabase_schema_v1.0.sql` + 2 Buckets) | ✅ APPROVED |

---

## 2. Kết Quả Kiểm Duyệt Kỹ Thuật Cuối Giai Đoạn 2 (CP-04 Gate 2)

| Trục Nghiệm Thu | Tiêu Chí Bắt Buộc | Kết Quả Xác Minh Thực Tế |
| :--- | :--- | :--- |
| **Hồ sơ BA & Thiết kế** | Đủ SRS v1.0, Data Dictionary 16 bảng, API Contract 8 nhóm, CR-01, RTM, ERD, 10 UC, 3 Sequence, 5 BPMN, 13 Hi-Fi PNG 2x, `PRODUCT.md`, `DESIGN.md` | ✅ **100% Đầy đủ** (`Missing core files: 0`) |
| **Đối chiếu 3 lớp (`UI ↔ API ↔ DB`)** | Không thiếu trường JSON, 0 tham chiếu cấu hình `VNPay` sót, 100% đồng bộ SePay VietQR (`CR-01`) | ✅ **PASS** (`Active VNPay hits: 0`, `6/6` mẫu API đặc thù khớp) |
| **Backend Build Quality (.NET 10)** | `dotnet build backend/MBHMS.sln` đạt `0 Warning(s), 0 Error(s)` | ✅ **PASS** (`0 Warning(s), 0 Error(s)`) |
| **Unit Tests Quality (xUnit)** | 100% PASS gồm `BusinessRulesConstantsTests`, `DateTimeProviderTests`, `AppDbContextTests`, `DomainSchemaModelTests`, `GlobalQueryFilterTests` (`BR-14`), `AuditLogInterceptorTests` (`NFR-11`) | ✅ **PASS (`36/36 Passed, 0 Failed`)** |
| **Frontend Build Quality (Next.js 16)** | `npm --prefix frontend run build` sạch `0 Errors` với `Be Vietnam Pro` & Tailwind v4 | ✅ **PASS** |
| **Hạ tầng Supabase Cloud** | Xuất script SQL Idempotent `16` bảng (`19` cột `numeric(12,0)`, `3` cột `jsonb`, `3` Composite Indexes) & tài liệu thiết lập 2 Storage Buckets (`room-images`, `private-documents`) | ✅ **Sẵn sàng** ([supabase_schema_v1.0.sql](./database/supabase_schema_v1.0.sql), [SUPABASE_SETUP.md](./database/SUPABASE_SETUP.md)) |
| **Bảo mật & Scope Audit** | Không lộ mật khẩu / API key thật trong Git; `verify-scope.ps1` PASS | ✅ **PASS (`0` real secret leaks)** |

---

## 3. Kho Tài Liệu & Mã Nguồn Nền Tảng Sẵn Sàng Cho Sprint 1

- **Tài liệu Yêu cầu & Đặc tả:** [MBHMS_SRS_v1.0.md](./MBHMS_SRS_v1.0.md) · [03_data_dictionary.md](./03_data_dictionary.md) · [04_api_contract.md](./04_api_contract.md) · [RTM.md](./requirements/RTM.md) · [IMPLEMENTATION_NOTES.md](./requirements/IMPLEMENTATION_NOTES.md)
- **Thiết kế Giao diện v2.0 (`ui-ux-pro-max`):** [DESIGN.md](../DESIGN.md) · [docs/design/README.md](./design/README.md) · `docs/design/mockups_hifi/01..13.png` · `frontend/src/app/globals.css`
- **Tầng Dữ liệu EF Core:**
  - `backend/src/MBHMS.Domain/`: 16 Entities sạch (0 external dependencies), 12 Enums, `BusinessRulesConstants` (`BR-01` → `BR-14`).
  - `backend/src/MBHMS.Infrastructure/`: 16 Fluent API Configurations, Migration `20261205075708_AddFullDomainSchema`, `AppDbContext` Global Query Filters (`L0..L4` DAG), `AuditableEntitySaveChangesInterceptor`, `AuditLogSaveChangesInterceptor` (Append-Only Guard).
  - `backend/src/MBHMS.WebApi/`: `CurrentUserService` đọc JWT Claims (`UserId`, `Email`, `Role`, `AssignedBuildingIds`).

---

## 4. Lộ Trình Bước Sang Giai Đoạn 3 — Sprint 1 (Ngày 26 – Ngày 35)

> Theo cập nhật đôn lịch tại [MASTER_PLAN.md](./planning/MASTER_PLAN.md), dự án chuyển liên tục sang **Giai đoạn 3 (Sprint 1: Core Authentication, Dãy trọ, Phòng & Hợp đồng — Ngày 26–35)**, rút gọn toàn bộ quá trình phát triển và bàn giao trong **70 ngày** và dành trọn **10 ngày đệm cuối (Ngày 71–80 / Tuần 15–16)** để kiểm thử, xử lý bug phát sinh và audit UI bằng `impeccable`.

**Lưu ý bắt buộc khi khởi động Sprint 1 (Ngày 26):**
1. Đảm bảo đã chạy [supabase_schema_v1.0.sql](./database/supabase_schema_v1.0.sql) trên Supabase SQL Editor (hoặc PostgreSQL local) và nạp `.NET User Secrets` theo [SUPABASE_SETUP.md](./database/SUPABASE_SETUP.md).
2. Đối chiếu đầy đủ **6 ghi chú bảo mật & trải nghiệm** tại [IMPLEMENTATION_NOTES.md](./requirements/IMPLEMENTATION_NOTES.md) ngay từ Ngày 26–32:
   - `NOTE-01`: Đăng nhập có **Ghi nhớ tài khoản** (`Remember Me`).
   - `NOTE-02`: Khóa tạm thời / Rate Limit khi **đăng nhập sai nhiều lần** (5 lần sai $\rightarrow$ khóa 15 phút).
   - `NOTE-03`: **Tự động đăng xuất khi không thao tác** (`Idle Session Timeout` + cảnh báo đếm ngược 60s).
   - `NOTE-04`: **Mã hóa mật khẩu** bằng `BCrypt` (`WorkFactor >= 11`) / `Argon2id`.
   - `NOTE-05`: Hiển thị trực tiếp các **nhắc nhở trên màn hình** (song song chuông thông báo).
   - `NOTE-06`: **Xem file PDF & ảnh trực tiếp trên màn hình** (`FilePreviewModal` + Signed URL 15 phút).
