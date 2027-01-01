# HỒ SƠ BÀN GIAO TOÀN BỘ SẢN PHẨM — MBHMS v1.0 (`v1.0-release`)

> **Tên dự án:** Mini Boarding House Management System (**MBHMS v1.0**)  
> **Quy mô vận hành:** 3 dãy trọ / 64 phòng (Làng Đại học Thủ Đức, TP.HCM)  
> **Mốc phát hành chính thức:** **`v1.0-release`** (Hoàn tất 7/7 Giai đoạn · Ngày 70/70)  
> **Ngày lập hồ sơ bàn giao:** `2027-01-28` (Ngày 70)  
> **Kho mã nguồn GitHub:** https://github.com/vothang4105/Boarding-House-Management  
> **Public Cloud Demo:** Frontend https://boarding-house-management-xi.vercel.app · Backend API https://mbhms-api.onrender.com

---

## 1. Bảng Kiểm Đếm Trọn Bộ 16/16 Deliverables (Theo `SRS.md` Mục 7)

### 1.1. Sản phẩm Phân tích Nghiệp vụ & Thiết kế — BA Deliverables (`8/8` Hoàn tất)

| STT | Hạng mục Deliverables (SRS Mục 7.1) | Tài liệu / Đường dẫn Chính thức trong Kho | Quy mô & Kiểm chứng | Trạng thái |
| :-: | :--- | :--- | :--- | :---: |
| **1** | Tài liệu SRS hoàn chỉnh (`CR-01` SePay) | [MBHMS_SRS_v1.0.md](../MBHMS_SRS_v1.0.md) · [CR-01](../CR-01_Change_Payment_Gateway_To_SePay.md) | 10 chương, 48 FR, 14 BR, 13 NFR, 7 Notes | ✅ Đạt |
| **2** | Use Case Diagram + Đặc tả &ge; 10 Use Cases | [use-case-overview.svg](../diagrams/use-case-overview.svg) · [UC 01–05](../use-cases/01_rooms_and_contracts.md) · [UC 06–10](../use-cases/02_billing_tickets_auth.md) | 1 biểu đồ tổng quan + 10 đặc tả chi tiết | ✅ Đạt |
| **3** | 5 Sơ đồ Quy trình BPMN 2.0 | [01 Nhận khách](../diagrams/bpmn_01_onboarding.svg) · [02 Chốt tiền](../diagrams/bpmn_02_monthly_billing.svg) · [03 Sự cố](../diagrams/bpmn_03_ticket_handling.svg) · [04 Gia hạn](../diagrams/bpmn_04_contract_renewal.svg) · [05 Chấm dứt](../diagrams/bpmn_05_contract_termination.svg) | Đủ 5 quy trình chuẩn BPMN 2.0 (`.bpmn` + `.svg`) | ✅ Đạt |
| **4** | Sơ đồ ERD & Data Dictionary | [erd.svg](../diagrams/erd.svg) · [03_data_dictionary.md](../03_data_dictionary.md) · [supabase_schema_v1.0.sql](../database/supabase_schema_v1.0.sql) | 16 bảng chuẩn hóa, 184 cột, Soft Delete | ✅ Đạt |
| **5** | Wireframe Low-Fi cho các Vai trò | [design/README.md](../design/README.md) *(Owner/Manager: 6 SVG · Tenant/Guest: 5 SVG)* | 11 màn hình Wireframe (`1440px` & `360px`) | ✅ Đạt |
| **6** | Mockup Hi-Fi &ge; 10 màn hình chính | [design/README.md](../design/README.md) · [DESIGN.md](../../DESIGN.md) · [PRODUCT.md](../../PRODUCT.md) | **13 màn hình Hi-Fi PNG 2x** chuẩn Trust Teal | ✅ Đạt |
| **7** | 3 Sequence Diagrams trọng tâm | [01 Auth RBAC](../diagrams/seq_01_auth_rbac.svg) · [02 Sinh hóa đơn](../diagrams/seq_02_auto_billing.svg) · [03 SePay VietQR](../diagrams/seq_03_sepay_payment.svg) | Đủ 3 luồng cốt lõi đồng bộ `CR-01` | ✅ Đạt |
| **8** | Ma trận Truy vết Yêu cầu (RTM) | [RTM.md](../requirements/RTM.md) · [IMPLEMENTATION_NOTES.md](../requirements/IMPLEMENTATION_NOTES.md) | Truy vết hai chiều `48/48` FRs (`100%`) | ✅ Đạt |

### 1.2. Sản phẩm Kỹ thuật & Triển khai — Developer Deliverables (`5/5` Hoàn tất)

| STT | Hạng mục Deliverables (SRS Mục 7.2) | Tài liệu / Đường dẫn Chính thức | Quy mô & Kiểm chứng | Trạng thái |
| :-: | :--- | :--- | :--- | :---: |
| **9** | Mã nguồn GitHub (Backend + Frontend) | [backend/](../../backend/MBHMS.sln) · [frontend/](../../frontend/package.json) · [AGENTS.md](../../AGENTS.md) | `.NET 10` Clean Arch + `Next.js 16` · Conventional Commits | ✅ Đạt |
| **10** | Hệ thống chạy trên Cloud Public URL | [CLOUD_DEPLOYMENT_GUIDE.md](../deployment/CLOUD_DEPLOYMENT_GUIDE.md) · [render.yaml](../../render.yaml) | Vercel + Render (Singapore) + Supabase (`5/5` Live PASS) | ✅ Đạt |
| **11** | Tài liệu API Swagger & Postman Collection | [mbhms.openapi.json](../../mbhms.openapi.json) · [MBHMS.postman_collection.json](../../MBHMS.postman_collection.json) · [Local Env](../../MBHMS.local.postman_environment.json) · [Cloud Env](../../MBHMS.cloud.postman_environment.json) | OpenAPI `3.0.4` (`71` paths / `86` ops / `179` schemas) khớp `86/86` | ✅ Đạt |
| **12** | Hướng dẫn cài đặt Local (`README.md`) | [README.md](../../README.md) · [.env.example](../../.env.example) · [docker-compose.yml](../../docker-compose.yml) | Portfolio README kèm 8 ảnh Cloud & Troubleshooting | ✅ Đạt |
| **13** | Dữ liệu Seed 64 phòng / 3 dãy | [DEMO_SEED_CREDENTIALS.md](../database/DEMO_SEED_CREDENTIALS.md) | Idempotent: `1` Owner, `2` Managers, `10` Tenants, `64` phòng | ✅ Đạt |

### 1.3. Sản phẩm Thuyết trình, Demo & Kiểm thử — Shared Deliverables (`3/3` Hoàn tất)

| STT | Hạng mục Deliverables (SRS Mục 7.3) | Tài liệu / Đường dẫn Chính thức | Quy mô & Kiểm chứng | Trạng thái |
| :-: | :--- | :--- | :--- | :---: |
| **14** | Bộ Slide Thuyết trình Bảo vệ Dự án | [MBHMS_DEFENSE_SLIDES.html](./MBHMS_DEFENSE_SLIDES.html) · [DEFENSE_PRESENTATION_OUTLINE_AND_QA.md](./DEFENSE_PRESENTATION_OUTLINE_AND_QA.md) | **14 Slides 16:9** offline + Ghi chú `N` + Xuất PDF `Ctrl+P` + **15 Q&A** | ✅ Đạt |
| **15** | Video Demo Sản phẩm (&le; 5 phút) | [VIDEO_DEMO_SCRIPT_AND_STORYBOARD.md](./VIDEO_DEMO_SCRIPT_AND_STORYBOARD.md) · [DEMO_RECORDING_CHECKLIST.md](./DEMO_RECORDING_CHECKLIST.md) · [demo-rehearsal-prep.ps1](../../scripts/demo-rehearsal-prep.ps1) | Video bản chốt **`2 phút 28 giây`** Full HD `1080p` (`18.04 MB`, `1.25x`, có phụ đề `.srt`, lưu ngoài Git) | ✅ Đạt |
| **16** | Test Plan & Biên bản Nghiệm thu UAT | [TEST_PLAN_AND_CASES.md](../testing/TEST_PLAN_AND_CASES.md) · [UAT_SESSION_REPORT_DAY63.md](../testing/UAT_SESSION_REPORT_DAY63.md) · [MVP_ACCEPTANCE_REPORT_PHASE6.md](../testing/MVP_ACCEPTANCE_REPORT_PHASE6.md) | **`104/104` TC**, **`407/407` xUnit**, **`13/13` Live UAT**, **`8/8` AC PASS** | ✅ Đạt |

---

## 2. Kết Quả Tổng Duyệt 4 Trụ Cột Chất Lượng Cuối Giai Đoạn 7 (Thực Thi Mới Ngày 70)

Toàn bộ lệnh kiểm định dưới đây được thực thi trực tiếp vào **Ngày 70 (`2027-01-28`)** trên nhánh `release/phase7-packaging-handover` sau khi đã gộp cả bản nâng cấp UX Sidebar 4 cụm (`ADHOC-UX-01`) và bản vá Swagger upload (`DAY-067`):

| Trụ cột Nghiệm thu (`AGENTS.md` #6) | Lệnh / Cơ chế Kiểm chứng | Kết quả Thực tế (Ngày 70) | Đánh giá |
| :--- | :--- | :--- | :---: |
| **1. Backend Build (.NET 10)** | `dotnet build backend/MBHMS.sln --no-restore -m:1` | **`Build succeeded. 0 Warning(s), 0 Error(s)`** (`66.9s`) | ✅ **PASS** |
| **1. Frontend Build (Next.js 16)** | `tsc --noEmit` & `npm --prefix frontend run build` | **`0` TS errors · `Compiled successfully in 14.8s` · `25/25` static pages** | ✅ **PASS** |
| **2. Automated Tests (xUnit)** | `dotnet test backend/tests/MBHMS.UnitTests/MBHMS.UnitTests.csproj --no-build` | **`407/407 Passed, 0 Failed, 0 Skipped`** (`43s`) | ✅ **PASS** |
| **2. Live Cloud Rehearsal** | `scripts/demo-rehearsal-prep.ps1` chống Render + Vercel | **`5/5` PASS** (Health `Healthy 44.2s`, `/rooms` `200`, `3` dãy/`64` phòng, `BR-14` `1` dãy, `HD202612A102` VietQR) | ✅ **PASS** |
| **3. Security & Links Audit** | Static Secret Scan + Relative Link Validator + `verify-scope.ps1` | **`0` secret leaks · `0` broken links · `[SCOPE AUDIT PASSED]`** | ✅ **PASS** |
| **4. Deliverables & RTM Sync** | Đối soát `SRS.md` (`16/16` Deliverables, `8/8` AC) & `RTM.md v2.0` | **100% đồng bộ giữa mã nguồn, kiểm thử và hồ sơ bàn giao** | ✅ **PASS** |

---

## 3. Thông Tin Truy Cập Demo & Tài Khoản Kiểm Thử (4 Vai Trò)

- **Web App (Vercel):** https://boarding-house-management-xi.vercel.app
- **Backend REST API & Swagger (Render):** https://mbhms-api.onrender.com/swagger
- **Health Check:** https://mbhms-api.onrender.com/api/health
- **Kịch bản kiểm tra 1 lệnh trước buổi bảo vệ:** `powershell -ExecutionPolicy Bypass -File scripts/demo-rehearsal-prep.ps1`

| Vai trò | Email đăng nhập | Mật khẩu Demo | Phạm vi xác minh chính |
| :---: | :--- | :---: | :--- |
| **OWNER** | `lan.owner@mbhms.vn` | `Owner@2026!` | Toàn bộ `3` dãy / `64` phòng, Dashboard 4 KPI, Báo cáo 12 tháng & Xuất Excel `.xlsx` |
| **MANAGER** | `bao.manager@mbhms.vn` | `Demo@2026!` | Chỉ **Dãy A (`22` phòng)** — chặn `403` Dãy B/C (`BR-14`), Ghi điện Offline-First |
| **TENANT** | `anh.a102@sv.vn` | `Demo@2026!` | Mobile Portal `390×844`, thanh toán **SePay VietQR** (`HD202612A102`), PDF Hợp đồng & Ticket |
| **GUEST** | *(Không cần đăng nhập)* | — | Tra cứu, lọc phòng trống tại `/rooms` & gửi đặt lịch xem phòng |

---

## 4. Hướng Dẫn Sau Khi Gắn Tag Phát Hành `v1.0-release`

### 4.1. Đồng bộ nhánh triển khai Cloud (Render & Vercel) sang `main`
Hiện tại Render và Vercel đang theo dõi nhánh triển khai Giai đoạn 6 (`test/phase6-integration-uat`). Ngay sau khi merge `release/phase7-packaging-handover -> develop -> main` và gắn tag **`v1.0-release`**, thực hiện 2 thao tác nhanh dưới đây để Public URL tự động cập nhật **giao diện Sidebar 4 nhóm mới + màn hình `Phòng trọ` hợp nhất (`ADHOC-UX-01`)** và **Swagger OpenAPI 3.0.4 (`DAY-067`)**:
1. **Trên Vercel Dashboard:** Mở Project `boarding-house-management` → *Settings* → *Git* → đổi **Production Branch** thành `main` → bấm **Redeploy** mới nhất.
2. **Trên Render Dashboard:** Mở Web Service `mbhms-api` → *Settings* → *Build & Deploy* → đổi **Branch** thành `main` → bấm **Manual Deploy (Deploy latest commit)**.

### 4.2. Gắn đường dẫn Video Demo bản chốt (`2m 28s` Full HD)
Tệp video bản chốt **`MBHMS_v1.0_Demo_Video_FINAL.mp4`** (`18.04 MB`, `1920×1080 @ 30fps`, kèm phụ đề `MBHMS_v1.0_Demo_Video_FINAL.srt`) được lưu trữ riêng bên ngoài Git để tránh phình dung lượng kho mã nguồn. Khi tải lên **YouTube (Unlisted)** hoặc **Google Drive (Anyone with the link)**, điền URL trực tiếp vào vị trí dưới đây và đầu `README.md`:
- **Link Video Demo (YouTube Unlisted / Google Drive):** `https://...` *(cập nhật sau khi tải lên kênh lưu trữ cá nhân)*

---

## 5. Xác Nhận Kết Thúc Giai Đoạn 7 & Chuyển Sang Tuần Dự Phòng (Buffer Ngày 71–80)

Toàn bộ lộ trình phát triển chính thức **70/70 ngày (Giai đoạn 1 → Giai đoạn 7)** của sản phẩm **MBHMS v1.0** đã hoàn tất 100%, vượt qua đầy đủ 4 trụ cột nghiệm thu và sẵn sàng phát hành mốc **`v1.0-release`** trên nhánh `main`. Quỹ thời gian dự phòng **10 ngày (Ngày 71–80)** được giữ nguyên cho kiểm thử hồi quy bổ sung, đánh bóng UI bằng `impeccable` và tổng duyệt trực tiếp trước Hội đồng bảo vệ.
