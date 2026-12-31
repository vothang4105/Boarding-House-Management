# Mini Boarding House Management System (MBHMS)

[![MBHMS Monorepo CI](https://github.com/vothang4105/Boarding-House-Management/actions/workflows/ci.yml/badge.svg)](https://github.com/vothang4105/Boarding-House-Management/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![Next.js](https://img.shields.io/badge/Next.js-16-black?logo=next.js)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-336791?logo=postgresql)
![Tailwind CSS](https://img.shields.io/badge/Tailwind_CSS-4.0-38B2AC?logo=tailwind-css)
![Milestone](https://img.shields.io/badge/Milestone-v0.6--phase6_(Cloud_UAT_%26_MVP_Accepted)-0F766E)
![Phase](https://img.shields.io/badge/Phase_6_UAT-Completed_(8%2F8_AC_%7C_407%2F407_Tests_PASS)-success)

> **Live Public Demo (Cloud Free Tier):**
> - **Web App (Vercel):** https://boarding-house-management-xi.vercel.app
> - **Backend API & Swagger (Render):** https://mbhms-api.onrender.com/swagger · Health: https://mbhms-api.onrender.com/api/health
> - **Tài khoản Demo (64 phòng / 3 dãy):** Xem [docs/database/DEMO_SEED_CREDENTIALS.md](./docs/database/DEMO_SEED_CREDENTIALS.md)

Hệ thống Quản lý Nhà trọ Mini (MBHMS) được thiết kế và phát triển nhằm tối ưu hóa toàn bộ quy trình vận hành, quản lý doanh thu, nhân sự và tương tác với khách thuê cho mô hình nhà trọ quy mô vừa và nhỏ. Dự án được cấu hình thực tế dựa trên yêu cầu cụ thể của khách hàng (quy mô 3 dãy - 64 phòng tại Làng Đại học Thủ Đức, TP.HCM).

---

## 1. Giới thiệu sơ lược (Project Overview)

MBHMS giải quyết triệt để các hạn chế của phương pháp quản lý nhà trọ thủ công truyền thống (sổ sách, Excel rời rạc) dễ dẫn đến sai sót số liệu điện nước, thất thoát tài chính và tốn thời gian. 

Hệ thống cung cấp giải pháp tập trung trên nền tảng Cloud, đồng thời tối ưu trải nghiệm di động thông qua việc hỗ trợ **ghi số điện ngoại tuyến (Offline Mode với Dexie.js)**, tích hợp **thanh toán trực tuyến SePay VietQR (tự động đối soát Webhook)** và tự động hóa hệ thống **chăm sóc khách hàng (Email Ticket System)**. Quy trình nghiệp vụ được thiết kế chặt chẽ, phân quyền rõ ràng giữa Chủ trọ (Owner) và Người quản lý dãy (Manager) theo quy tắc cô lập dữ liệu BR-14.

---

## 2. Các Tính năng Cốt lõi (System Features)

### 2.1. Phân hệ Quản trị & Cấu hình Hệ thống (Chủ trọ - Owner)
* **Quản lý Cơ sở vật chất:** Khởi tạo, chỉnh sửa và quản lý danh mục Dãy trọ (Building) và Phòng trọ (Room). Cấu hình diện tích, sức chứa tối đa và giá thuê gốc của từng phòng.
* **Quản lý Hợp đồng (Contract Management):** Thiết lập hợp đồng thuê điện tử gắn với Khách đại diện (Tenant), lưu trữ ngày bắt đầu, ngày kết thúc, tiền cọc. Tự động chuyển trạng thái phòng sang "Đang thuê" khi kích hoạt hợp đồng.
* **Dashboard Giám sát Toàn diện:** Giao diện trực quan hiển thị 4 chỉ số kinh doanh cốt lõi:
    1. *Doanh thu tháng hiện tại* (Tổng tiền từ các hóa đơn đã thanh toán).
    2. *Tỷ lệ lấp đầy* (Phòng đang thuê / Tổng số phòng x 100%).
    3. *Số lượng phòng trống* sẵn sàng đón khách.
    4. *Số lượng Ticket sự cố chưa xử lý* (Trạng thái OPEN).
* **Quản lý Nhân sự & Phân vùng Dữ liệu (BR-14):** Tạo tài khoản và phân quyền cho Quản lý (Manager), cô lập phạm vi theo từng dãy trọ phụ trách.

### 2.2. Phân hệ Ghi số điện & Vận hành (Chủ trọ & Quản lý)
* **Nhập chỉ số điện Offline-First (FR-18, NFR-09):** Cho phép Quản lý kiểm tra và nhập chỉ số điện trực tiếp trên điện thoại ngay cả khi **mất mạng WiFi / 4G**.
* **Cơ chế Đồng bộ Tự động (Auto-Sync):** Dữ liệu chỉ số điện được lưu vào IndexedDB của trình duyệt (`Dexie.js`) và tự động đồng bộ lên máy chủ trung tâm khi có mạng trở lại.
* **Tính toán & Phát hành Hóa đơn tự động:** Vào ngày 28 hàng tháng, hệ thống tự động đối chiếu chỉ số cũ, chỉ số mới, áp đơn giá điện/nước và cộng tiền phòng để sinh hóa đơn tự động.

### 2.3. Phân hệ Khách thuê & Thanh toán (Khách thuê - Tenant)
* **Tra cứu hóa đơn định kỳ:** Xem chi tiết bảng phân rã dòng tiền (Tiền phòng, Tiền điện, Nước, Rác, WiFi) và lịch sử thanh toán.
* **Thanh toán trực tuyến SePay VietQR (CR-01):** Khách thuê nhấn "Thanh toán", hệ thống hiển thị mã VietQR động theo chuẩn NAPAS247 (chứa số tài khoản, số tiền và nội dung chuyển khoản tự sinh).
* **Đối soát tự động tức thì (SePay Webhook):** Khi ngân hàng ghi nhận chuyển khoản, SePay gửi tín hiệu Webhook tức thời đến Backend Web API, tự động gạch nợ sang trạng thái "Đã thanh toán" (PAID).

### 2.4. Phân hệ Tương tác & Xử lý Sự cố (Ticket System)
* **Gửi Ticket báo sự cố:** Khách thuê chụp ảnh, mô tả nội dung hư hỏng cơ sở vật chất (điều hòa, bóng đèn, vòi sen) và gửi lên hệ thống.
* **Hệ thống Thông báo Email tự động:** Tự động gửi Email thông báo cho Quản lý phụ trách dãy và cập nhật tiến độ xử lý cho Khách thuê.

---

## 3. Công nghệ Sử dụng & Kiến trúc (Tech Stack)

### 3.1. Backend (Server-side)
* **Nền tảng:** **ASP.NET Core Web API (.NET 10)** kiến trúc **Clean Architecture** (Domain, Application, Infrastructure, WebApi).
* **ORM:** **Entity Framework Core 10** kết hợp **Npgsql PostgreSQL**, gồm trọn bộ **16 Entities & 16 Fluent API Configurations**, Migration `AddFullDomainSchema`, **Global Query Filters** (cô lập dữ liệu Manager `BR-14`, Tenant `NFR-05`, Soft Delete), và chuỗi **SaveChangesInterceptors** (`AuditableEntitySaveChangesInterceptor` + `AuditLogSaveChangesInterceptor` Append-Only theo `NFR-11`).
* **Múi giờ:** Khóa cứng chuẩn `Asia/Ho_Chi_Minh` (UTC+7 theo NFR-13) ở cả cấp độ DateTimeProvider và container Linux.
* **Bảo mật:** Mã hóa mật khẩu `BCrypt` (cost $\ge$ 10 theo NFR-04), cấp quyền JWT Bearer Token theo ma trận RBAC.

### 3.2. Frontend (Client-side)
* **Framework:** **Next.js 16 (App Router)** + **React 19** + **TypeScript**.
* **UI & Styling:** **Tailwind CSS 4** + **shadcn/ui**, thiết kế chuẩn **Mobile-First từ 360px** (`NFR-08`), mọi tác vụ vận hành chính $\le 3$ chạm (`NFR-07`).
* **Typography:** Font chữ **`Be Vietnam Pro`** chuẩn tiếng Việt có dấu sắc nét (`NFR-12`).
* **Offline Storage:** **Dexie.js** (IndexedDB) lưu trữ cục bộ dữ liệu chỉ số điện ngoại tuyến (`NFR-09`).
* **State Management:** **TanStack Query** quản lý cache giúp Dashboard tải nhanh $< 3\text{s}$ (`NFR-01`).

### 3.3. Database & DevOps
* **Cơ sở dữ liệu:** **PostgreSQL 16** (Docker Compose cho Local Dev, **Supabase Cloud** cho môi trường Production).
* **Đóng gói:** Dockerfile đa tầng (Multi-stage build) và `docker-compose.yml`.
* **CI/CD:** **GitHub Actions** tự động hóa kiểm tra biên dịch (.NET 10 + Next.js 16), chạy **407 Unit, E2E, Security & Scale Tests** song song và sao lưu DB hàng ngày (`db-backup.yml`, lưu 30 ngày theo `NFR-10`).

---

## 4. Cấu trúc Dự án (Monorepo)

```text
Boarding-House-Management/
├── .agent/                 # Agent rules, skills (impeccable, daily-plan-execution)
├── .github/
│   └── workflows/ci.yml    # GitHub Actions CI pipeline (.NET 10 + Next.js)
├── backend/                # ASP.NET Core .NET 10 Web API (Clean Architecture)
│   ├── src/
│   │   ├── MBHMS.Domain/           # Thực thể lõi, Enums, Rules constants (BR-01 -> BR-14)
│   │   ├── MBHMS.Application/      # DTOs, Interfaces, Validators
│   │   ├── MBHMS.Infrastructure/   # EF Core DbContext, PostgreSQL, Interceptors, Migrations
│   │   └── MBHMS.WebApi/           # REST Controllers, Middlewares, Program.cs
│   ├── tests/
│   │   └── MBHMS.UnitTests/        # Bộ kiểm thử tự động xUnit (370 Tests PASS)
│   ├── Dockerfile                  # Dockerfile đa tầng khóa múi giờ UTC+7
│   └── MBHMS.sln                   # Solution file .NET 10
├── frontend/               # Next.js App Router (TypeScript + Tailwind CSS + shadcn/ui)
│   ├── src/
│   │   ├── app/                    # 4 Route Groups: (public), (auth), (admin), (tenant)
│   │   ├── components/ui/          # Thư viện component shadcn/ui
│   │   ├── components/layout/      # AppShell, BottomNav (360px), Sidebar, Header
│   │   ├── lib/                    # api-client.ts, offline-db.ts, formatters.ts
│   │   └── types/                  # TypeScript Interfaces đồng bộ Backend
│   └── package.json
├── docs/                   # Hồ sơ Phân tích Nghiệp vụ (BA), Kiến trúc & Kế hoạch
│   ├── PROJECT_STATE.md    # Trạng thái tổng kết Giai đoạn 1–2 & Sẵn sàng Sprint 1
│   ├── MBHMS_SRS_v1.0.md   # Tài liệu SRS Baseline v1.0 hoàn chỉnh (CP-04 Gate 1)
│   ├── 02_vision_and_scope.md # Tầm nhìn, Phạm vi & Ma trận phân quyền RBAC chi tiết
│   ├── 03_data_dictionary.md  # Từ điển dữ liệu 16 bảng (PostgreSQL 16 <-> .NET 10 EF Core)
│   ├── 04_api_contract.md  # Đặc tả 8 nhóm RESTful API Endpoints, Offline Sync & SePay Webhook
│   ├── CR-01_Change_Payment_Gateway_To_SePay.md # Phiếu thay đổi sang SePay VietQR & Webhook
│   ├── database/           # Script SQL Idempotent Supabase (16 bảng) & hướng dẫn 2 Buckets
│   ├── diagrams/           # Sơ đồ ERD, Use Case, 3 Sequence & 5 BPMN 2.0 (.svg/.dbml/.puml/.bpmn)
│   ├── use-cases/          # Đặc tả chi tiết 10 Use Cases cốt lõi (UC-01 -> UC-10)
│   ├── design/             # Low-fi Wireframes SVG & 13 màn hình Mockup Hi-Fi v2.0 (PNG 2x)
│   ├── requirements/       # Ma trận truy vết (RTM.md), SRS gốc & 7 Ghi chú triển khai
│   ├── planning/           # Master Plan (70 ngày + 10 ngày Buffer) & Daily Plans (DAY-001 -> DAY-055)
│   └── development/        # DEVELOPMENT_LOG.md (Nhật ký phát triển Append-Only)
├── scripts/                # Scripts kiểm toán phạm vi (verify-scope.ps1)
├── docker-compose.yml      # Khởi chạy Postgres 16 & Backend .NET 10
├── PRODUCT.md              # Bối cảnh sản phẩm định hình bởi Impeccable
├── DESIGN.md               # Hệ thống thiết kế Tokens & Typography
├── AGENTS.md               # Quy tắc phát triển Daily Plan-Driven
└── README.md               # Tài liệu giới thiệu dự án
```

### 4.1. Mục lục Truy cập Nhanh Hồ sơ Phân tích & Thiết kế (`BA & Architecture Docs`)

| Nhóm Tài liệu | Tệp / Thư mục Chính thức | Mốc Kiểm soát |
| :--- | :--- | :---: |
| **Trạng thái Dự án & Sẵn sàng Sprint 1** | [docs/PROJECT_STATE.md](./docs/PROJECT_STATE.md) · [Supabase Setup](./docs/database/SUPABASE_SETUP.md) | `CP-04 Gate 2` |
| **Đặc tả Yêu cầu Phần mềm (SRS v1.0)** | [docs/MBHMS_SRS_v1.0.md](./docs/MBHMS_SRS_v1.0.md) | `CP-04 Gate 1` |
| **Từ điển Dữ liệu 16 Bảng & Sơ đồ ERD** | [docs/03_data_dictionary.md](./docs/03_data_dictionary.md) · [docs/diagrams/erd.svg](./docs/diagrams/erd.svg) | `CP-01` & `CP-04` |
| **RESTful API Contract (8 Nhóm API)** | [docs/04_api_contract.md](./docs/04_api_contract.md) · [CR-01 SePay](./docs/CR-01_Change_Payment_Gateway_To_SePay.md) | `CP-04 Gate 2` |
| **10 Use Cases, 3 Sequence & 5 BPMN 2.0** | [UC 01–05](./docs/use-cases/01_rooms_and_contracts.md) · [UC 06–10](./docs/use-cases/02_billing_tickets_auth.md) · [Sơ đồ](./docs/diagrams) | `CP-02` |
| **Wireframes, 13 Mockup Hi-Fi v2.0 & Design System** | [docs/design/README.md](./docs/design/README.md) · [Mockups PNG 2x](./docs/design/mockups_hifi) · [DESIGN.md](./DESIGN.md) | `CP-03 (v2.0)` |
| **Ma trận Truy vết Yêu cầu & Ghi chú Triển khai** | [docs/requirements/RTM.md](./docs/requirements/RTM.md) · [IMPLEMENTATION_NOTES.md](./docs/requirements/IMPLEMENTATION_NOTES.md) | `Live Sync` |

---

## 5. Hướng dẫn Khởi chạy Cục bộ (Local Development Guide)

### 5.1. Yêu cầu Tiên quyết
* **.NET 10 SDK** (phiên bản 10.0.x)
* **Node.js** (phiên bản 20.x hoặc mới hơn) & **npm**
* **Docker Desktop** (nếu khởi chạy qua Docker container)

### 5.2. Khởi chạy Nhanh với Docker Compose
Khởi chạy đồng thời cơ sở dữ liệu PostgreSQL và Backend Web API:

```bash
# 1. Khởi chạy toàn bộ container nền
docker compose up -d

# 2. Kiểm tra trạng thái các service
docker compose ps
```

Container Backend sẽ lắng nghe tại `http://localhost:5143`.

### 5.3. Khởi chạy Thủ công Từng Thành phần

#### Bước 1: Cơ sở Dữ liệu & Backend Web API
```bash
# Di chuyển vào thư mục backend
cd backend

# Áp dụng migration khởi tạo vào PostgreSQL
dotnet ef database update --project src/MBHMS.Infrastructure --startup-project src/MBHMS.WebApi

# Khởi chạy Backend Web API server
dotnet run --project src/MBHMS.WebApi
```

* **Swagger UI:** Truy cập `http://localhost:5143/swagger` để kiểm thử API và nút Authorize Bearer Token.
* **Health Check API:** Truy cập `http://localhost:5143/api/health` kiểm tra trạng thái kết nối Database và giờ UTC+7.

#### Bước 2: Khởi chạy Frontend Next.js
```bash
# Di chuyển vào thư mục frontend
cd frontend

# Cài đặt thư viện dependencies
npm install --legacy-peer-deps

# Khởi chạy server phát triển
npm run dev
```

* Truy cập giao diện ứng dụng tại `http://localhost:3000`.

---

## 6. Hướng dẫn Triển khai Cloud (Smoke Deploy Guide)

### 6.1. Backend lên Render / Railway (Free Tier)
1. Kết nối repository GitHub với Render / Railway.
2. Chọn hình thức build bằng `Dockerfile` (đường dẫn: `backend/Dockerfile`).
3. Khai báo các Environment Variables:
   * `ConnectionStrings__DefaultConnection`: Chuỗi kết nối Supabase Cloud PostgreSQL.
   * `ASPNETCORE_ENVIRONMENT`: `Production`
   * `TZ`: `Asia/Ho_Chi_Minh`
4. Kiểm tra endpoint công khai: `https://<backend-app>.onrender.com/api/health`.

### 6.2. Frontend lên Vercel (Free Tier)
1. Import repository GitHub trên Vercel.
2. Thiết lập Root Directory: `frontend`.
3. Khai báo Environment Variable:
   * `NEXT_PUBLIC_API_URL`: `https://<backend-app>.onrender.com/api`
4. Deploy và truy cập URL Vercel kiểm tra thông suốt 3 tầng: `Frontend (Vercel) -> Backend (.NET 10) -> Database (Supabase)`.

---

## 7. Tổng kết Mốc Giai đoạn 1 (Phase 1 Baseline: v0.1.0-foundation)

| Ngày | Nội dung hoàn thành | Trạng thái |
| :---: | :--- | :---: |
| **DAY-001** | Nghiên cứu SRS, phân tích kiến trúc Monorepo và ma trận MoSCoW | ✅ COMPLETED |
| **DAY-002** | Khởi tạo GitHub repo, phân nhánh Git Flow, cấu hình Conventional Commits | ✅ COMPLETED |
| **DAY-003** | Xây dựng khung Ma trận truy vết yêu cầu phần mềm (`RTM.md`) | ✅ COMPLETED |
| **DAY-004** | Thiết lập môi trường .NET 10, Node.js, Docker Compose PostgreSQL 16 | ✅ COMPLETED |
| **DAY-005** | Chốt hạ tầng Cloud Supabase, SePay VietQR, Mailtrap & lập phiếu CR-01 | ✅ COMPLETED |
| **DAY-006** | Biên soạn tài liệu Vision & Scope (`02_vision_and_scope.md`) và ma trận RBAC | ✅ COMPLETED |
| **DAY-007** | Dựng khung Backend .NET 10 Clean Architecture, Swagger JWT, UTC+7 | ✅ COMPLETED |
| **DAY-008** | Dựng khung Frontend Next.js App Router, shadcn/ui, Dexie.js, PRODUCT/DESIGN.md | ✅ COMPLETED |
| **DAY-009** | Cấu hình EF Core, Npgsql, Soft Delete, migration InitialCreate, canConnect | ✅ COMPLETED |
| **DAY-010** | Đóng gói Dockerfile đa tầng, GitHub Actions CI, README.md, Release Tag v0.1.0 | ✅ COMPLETED |

---

## 8. Tổng kết Mốc Giai đoạn 2 (Phase 2 Baseline: `cp-04-analysis-baseline` / `v0.2-phase2`)

| Cụm Ngày | Mốc Kiểm Soát | Nội dung hoàn thành | Trạng thái |
| :---: | :---: | :--- | :---: |
| **DAY-011** | `cp-01-erd-approved` | Thiết kế sơ đồ ERD chuẩn hóa 16 bảng (`erd.dbml` / `erd.svg`) | ✅ COMPLETED |
| **DAY-012 → 015** | `cp-02-flows-approved` | Use Case Overview, 10 đặc tả UC, 3 Sequence Diagrams & 5 BPMN 2.0 | ✅ COMPLETED |
| **DAY-016 → 018** | `cp-03-ui-ux-approved` | Low-fi Wireframes & nâng cấp trọn bộ **13 Mockup Hi-Fi v2.0** (`ui-ux-pro-max` Trust Teal) | ✅ COMPLETED |
| **DAY-019 → 020** | `cp-04-ba-docs-approved` | Từ điển Dữ liệu 16 bảng (`03_data_dictionary.md`) & Tài liệu `MBHMS_SRS_v1.0.md` | ✅ COMPLETED |
| **DAY-021 → 024** | `CP-04 Gate 2` | `04_api_contract.md`, 16 Entities + Fluent API, Global Query Filters (`BR-14`), `AuditLogSaveChangesInterceptor` (`NFR-11`), `36/36` xUnit Tests PASS | ✅ COMPLETED |
| **DAY-025** | **`cp-04-analysis-baseline`** | Đối chiếu chéo 3 lớp, xuất `supabase_schema_v1.0.sql` + `SUPABASE_SETUP.md`, chốt `PROJECT_STATE.md`, đóng Giai đoạn 2 | ✅ COMPLETED |

---

## 9. Tổng kết Mốc Giai đoạn 3 — Sprint 1 (Phase 3 Baseline: `v0.3-phase3`)

| Cụm Ngày | Yêu Cầu Bao Phủ | Nội dung hoàn thành | Trạng thái |
| :---: | :---: | :--- | :---: |
| **DAY-026 → 027** | `FR-44`–`FR-48`, `NOTE-01..04` | Auth JWT + BCrypt (`cost=11`), Remember Me, Lockout 5 lần/15 phút, Idle Timeout, Resend Email, Quản lý Manager phân dãy (`BR-14`) & Hồ sơ cá nhân | ✅ COMPLETED |
| **DAY-028 → 029** | `FR-01`–`FR-06`, `BR-10`, `NOTE-06` | CRUD Dãy trọ & Phòng (`1/2/4` người, 4 trạng thái), Sơ đồ phòng Grid 4 màu `/room-grid`, Supabase Storage upload tối đa 5 ảnh & `FilePreviewModal` | ✅ COMPLETED |
| **DAY-030 → 031** | `FR-07`, `FR-08`, `FR-12`, `BR-13` | Hồ sơ Khách thuê CCCD 12 số duy nhất (`409`), ảnh CCCD Signed URL 15 phút (`NFR-06`), Lập & kích hoạt Hợp đồng đồng bộ phòng `OCCUPIED` + `AuditLogs` | ✅ COMPLETED |
| **DAY-032 → 033** | `FR-09`–`FR-11`, `FR-14`, `BR-11` | Upload PDF `<= 10MB` Private Bucket, nhúng trực tiếp PDF `<iframe>`, Cổng Tenant chỉ đọc `/my-contracts`, Gia hạn nối tiếp & Chấm dứt phạt cọc `50%` (`< 30` ngày) | ✅ COMPLETED |
| **DAY-034 → 035** | `FR-13`, `NOTE-05`, **`v0.3-phase3`** | Background Job nhắc HĐ sắp hết hạn trước 30 ngày (`08:00 UTC+7`), `ExpiringContractsBanner` trên 4 màn hình, 5 kịch bản E2E Sprint 1 (`141/141` Tests PASS) & Tổng duyệt Phase 3 | ✅ COMPLETED |

---

## 10. Tổng kết Mốc Giai đoạn 4 — Sprint 2 (Phase 4 Baseline: `v0.4-phase4`)

| Cụm Ngày | Yêu Cầu Bao Phủ | Nội dung hoàn thành | Trạng thái |
| :---: | :---: | :--- | :---: |
| **DAY-036 → 037** | `FR-15`–`FR-18`, `BR-01`, `NFR-09` | Chốt chỉ số điện hàng tháng, tính kWh tự động, cảnh báo vượt `> 200%` TB 3 tháng, ảnh công tơ Signed URL, Offline-First `Dexie.js` + `sync-batch` Idempotent qua `ClientSyncId` | ✅ COMPLETED |
| **DAY-038 → 039** | `FR-19`–`FR-22`, `BR-01..07`, `NOTE-07`, `NFR-02` | Chủ nhà tùy chỉnh 5 đơn giá dịch vụ (`UtilityPriceSettings`), máy tính dịch vụ tự động, biểu đồ điện 12 tháng Recharts, Cronjob sinh hóa đơn ngày 28 (64 phòng `< 30s`) lưu cứng 17 cột Snapshot | ✅ COMPLETED |
| **DAY-040 → 041** | `FR-23`, `FR-24`, `FR-37`, `NOTE-05` | Quản lý phụ thu & giảm trừ trên hóa đơn Nháp kèm `AuditLogs`, phát hành đơn lẻ & hàng loạt (`DRAFT → SENT`), gửi Email HTML 7 khoản mục qua Resend + Thông báo In-app & Cổng `/my-invoices` | ✅ COMPLETED |
| **DAY-042 → 043** | `FR-25`, `FR-26`, `CR-01`, `NFR-07` | SePay VietQR động (`GET /qr`, $\le 3$ chạm), xác nhận thu tiền mặt, Webhook đối soát tự động `POST /api/webhooks/sepay` xác thực `Apikey` hằng thời gian + Idempotent `ExternalTransactionId` + Lịch sử giao dịch | ✅ COMPLETED |
| **DAY-044 → 045** | `FR-27`–`FR-29`, `BR-08`, `BR-09`, `NOTE-06`, **`v0.4-phase4`** | Cronjob quá hạn `00:05 UTC+7` sau `23:59` ngày `05` (không lãi phạt), nhắc nợ mốc `>= 3` ngày, `OverdueInvoicesBanner`, xuất & nhúng trực tiếp PDF Hóa đơn A4 (`QuestPDF`), 4 kịch bản E2E Sprint 2 (`262/262` Tests PASS) & Tổng duyệt Phase 4 | ✅ COMPLETED |

---

## 11. Tổng kết Mốc Giai đoạn 5 — Sprint 3 (Phase 5 Feature Freeze: `v0.5-phase5`)

| Cụm Ngày | Yêu Cầu Bao Phủ | Nội dung hoàn thành | Trạng thái |
| :---: | :---: | :--- | :---: |
| **DAY-046 → 047** | `FR-30`–`FR-34`, `NOTE-06`, `BR-14` | Ticket sự cố kèm tối đa 3 ảnh Signed URL (`FilePreviewModal`), 4 trạng thái (`NEW → IN_PROGRESS → RESOLVED → CLOSED` + quy tắc chờ 3 ngày đóng sớm), bình luận 2 chiều & đánh giá `1–5` sao | ✅ COMPLETED |
| **DAY-048 → 049** | `FR-35`–`FR-38`, `NOTE-05`, `BR-14` | Hộp thông báo In-app (`NotificationBell` + `OnScreenRemindersBanner`), chuẩn hóa 4 mẫu Email HTML Trust Teal, Owner gửi thông báo toàn dãy (`POST /api/notifications/broadcast`) & tinh chỉnh UAT Trust Teal Mẫu 3 | ✅ COMPLETED |
| **DAY-050 → 052** | `FR-39`–`FR-43`, `NFR-01`, `BR-14` | Dashboard 4 KPI thật `< 3s` (64 phòng / 3 dãy), Báo cáo Doanh thu 12 tháng Recharts, Công nợ quá hạn theo dãy, Tỷ lệ lấp đầy & Xuất Excel OpenXML `.xlsx` (hoàn tất **48/48 FRs MVP 100%**) | ✅ COMPLETED |
| **DAY-053 → 054** | `NFR-07`, `NFR-08`, `NFR-10`, `NFR-13` | Backup DB tự động hàng ngày 30 ngày (`db-backup.yml` + `backup-db.ps1`), khóa cứng `Asia/Ho_Chi_Minh` (`UTC+7`), Responsive `360px+` + Mobile Drawer & `BottomNav` theo vai trò, Tự động sinh mã phòng (`{Dãy}{Tầng}{01..}`) | ✅ COMPLETED |
| **DAY-055** | **Feature Freeze (`v0.5-phase5`)** | Bộ 5 kịch bản E2E Sprint 3 (`Sprint3EndToEndLifecycleTests`), Tổng duyệt 4 trụ cột (`0/0` Backend, `25/25` Frontend, **`370/370` Tests PASS**, `0` secret leaks, `0` vi phạm UI) & đồng bộ hồ sơ chốt Phase 5 | ✅ COMPLETED |

---

## 12. Tổng kết Mốc Giai đoạn 6 — Tích hợp, Cloud Deploy & Nghiệm thu UAT (`v0.6-phase6`)

| Cụm Ngày | Trọng Tâm Kiểm Thử & Triển Khai | Nội dung hoàn thành | Trạng thái |
| :---: | :--- | :--- | :---: |
| **DAY-056 → 057** | Test Plan `104` TC & Full-System E2E | Ban hành `TEST_PLAN_AND_CASES.md` (5 chương, 104 TC), xây dựng `FullSystemEndToEndTests.cs` (`5/5` kịch bản E2E xuyên 3 Sprint + SePay VietQR & Webhook — `375/375` PASS) | ✅ COMPLETED |
| **DAY-058 → 060** | Bảo mật `BR-14`, Scale 64 phòng & Zero-Bug Gate | `CrossBuildingSecurityAndOfflineAuditTests.cs` (`14` tests `AC-03`/`AC-06`), `ScalePerformanceBenchmarkTests.cs` (`6` tests 64 phòng / 768 HĐ `< 3s`/`< 30s`), Brotli/Gzip, xử lý sạch `DEF-001`..`DEF-003` (`395/395` PASS) | ✅ COMPLETED |
| **DAY-061 → 062** | Seed Data 64 Phòng & Deploy Cloud Free Tier | `DbInitializer.SeedDemoDatasetAsync` (`1` Owner, `2` Manager, `10` Tenant, `3` Dãy, `64` Phòng), `render.yaml`, `CLOUD_DEPLOYMENT_GUIDE.md`, deploy thực tế lên Render + Vercel + Supabase (`6/6` Smoke-Test PASS) & vá `DEF-004`..`DEF-008` (`407/407` PASS) | ✅ COMPLETED |
| **DAY-063 → 064** | Phiên UAT Vai Chị Lan & UI Polish | Chạy `uat-cloud-walkthrough.ps1` (`13/13` Live Cloud UAT PASS), duyệt 4 vai trò Desktop/Mobile (`UAT_SESSION_REPORT_DAY63.md`), khắc phục `UAT-01`..`UAT-06`, chốt **`104/104` TC (`100%`) PASS** | ✅ COMPLETED |
| **DAY-065** | **Nghiệm thu MVP (`v0.6-phase6`)** | Tổng duyệt 4 trụ cột (`0/0` Backend, **`407/407` xUnit**, `25/25` Frontend, `13/13` Cloud UAT, `0` secret leaks), ban hành `MVP_ACCEPTANCE_REPORT_PHASE6.md` xác nhận **`8/8` AC PASS** | ✅ COMPLETED |

---

*Dự án phát triển theo phương pháp **Daily Plan-Driven Development** với sự hỗ trợ của Antigravity AI Agent.*
