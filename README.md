# Mini Boarding House Management System (MBHMS)

[![MBHMS Monorepo CI](https://github.com/vothang4105/Boarding-House-Management/actions/workflows/ci.yml/badge.svg)](https://github.com/vothang4105/Boarding-House-Management/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![Next.js](https://img.shields.io/badge/Next.js-16-black?logo=next.js)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-336791?logo=postgresql)
![Tailwind CSS](https://img.shields.io/badge/Tailwind_CSS-4.0-38B2AC?logo=tailwind-css)
![Release](https://img.shields.io/badge/Release-v1.0--release-0F766E)
![Tests](https://img.shields.io/badge/Tests-407%2F407_xUnit_%7C_104%2F104_UAT-success)

> **Live Public Demo (Cloud Free Tier — 64 phòng / 3 dãy trọ):**
> - **Web Application (Vercel):** https://boarding-house-management-xi.vercel.app
> - **Backend API & Swagger UI (Render):** https://mbhms-api.onrender.com/swagger
> - **Health Check Endpoint:** https://mbhms-api.onrender.com/api/health
> - **Bộ Hồ sơ Bàn giao & Slide Bảo vệ (`v1.0-release`):** [FINAL_HANDOVER_PACKAGE_v1.0.md](./docs/handover/FINAL_HANDOVER_PACKAGE_v1.0.md) · [Bộ 14 Slide 16:9](./docs/handover/MBHMS_DEFENSE_SLIDES.html) · [Kịch bản & 15 Q&A](./docs/handover/DEFENSE_PRESENTATION_OUTLINE_AND_QA.md)
> - **Tài khoản Demo (4 vai trò):** Xem nhanh ở [Mục 6.4](#64-nạp-dữ-liệu-mẫu-64-phòng--tài-khoản-demo) hoặc chi tiết tại [docs/database/DEMO_SEED_CREDENTIALS.md](./docs/database/DEMO_SEED_CREDENTIALS.md)
>
> *Lưu ý: Backend triển khai trên Render Free Tier có thể mất ~30–50 giây khởi động lại (cold start) ở lần truy cập đầu tiên sau khi nghỉ.*

Hệ thống **Quản lý Nhà trọ Mini (MBHMS)** là giải pháp web toàn diện giúp số hóa quy trình vận hành, quản lý hợp đồng, ghi chỉ số điện ngoại tuyến, phát hành hóa đơn định kỳ, thanh toán VietQR đối soát tự động và chăm sóc khách thuê cho mô hình nhà trọ vừa và nhỏ (thiết kế theo bài toán thực tế **3 dãy — 64 phòng** tại Làng Đại học Thủ Đức, TP.HCM).

---

## Mục lục

1. [Tổng quan Dự án](#1-tổng-quan-dự-án-project-overview)
2. [Ảnh chụp Giao diện Thực tế](#2-ảnh-chụp-giao-diện-thực-tế-live-screenshots)
3. [Kiến trúc Hệ thống & Công nghệ](#3-kiến-trúc-hệ-thống--công-nghệ)
4. [Tính năng Cốt lõi theo 4 Vai trò](#4-tính-năng-cốt-lõi-theo-4-vai-trò)
5. [Cấu trúc Monorepo & Thư viện Tài liệu](#5-cấu-trúc-monorepo--thư-viện-tài-liệu)
6. [Hướng dẫn Cài đặt & Khởi chạy Cục bộ](#6-hướng-dẫn-cài-đặt--khởi-chạy-cục-bộ-local-setup)
7. [Triển khai Cloud & Kiểm thử Tự động](#7-triển-khai-cloud--kiểm-thử-tự-động)
8. [Xử lý Sự cố Thường gặp](#8-xử-lý-sự-cố-thường-gặp-troubleshooting)
9. [Lộ trình Phát triển & Các Mốc Release](#9-lộ-trình-phát-triển--các-mốc-release)

---

## 1. Tổng quan Dự án (Project Overview)

MBHMS thay thế hoàn toàn sổ sách và bảng tính Excel rời rạc bằng một nền tảng tập trung với **48/48 yêu cầu chức năng MVP (100%)** đã vượt qua nghiệm thu UAT (`8/8` Acceptance Criteria, `104/104` Test Cases, `407/407` Automated Tests):

- **Ghi chỉ số điện Offline-First (`Dexie.js` / IndexedDB):** Quản lý dãy có thể đi chốt số điện ở khu vực sóng yếu/mất mạng và tự động đồng bộ Idempotent qua `ClientSyncId` khi có kết nối trở lại.
- **Tự động hóa Chu kỳ Hóa đơn & Thanh toán SePay VietQR (`CR-01`):** Cronjob ngày 28 sinh hóa đơn hàng loạt cho 64 phòng (`< 30s`), xuất PDF A4 (`QuestPDF`) nhúng xem trực tiếp, tạo mã VietQR động chuẩn NAPAS247 và gạch nợ tức thời qua SePay Webhook.
- **Cô lập Dữ liệu Đa tầng (`BR-14`):** Áp dụng `EF Core Global Query Filters` kết hợp phân quyền RBAC ở Backend, chặn tuyệt đối Manager dãy này truy cập dữ liệu dãy khác và chặn IDOR giữa các khách thuê.
- **Trải nghiệm Mobile-First (`360px+`):** Thiết kế theo hệ màu Trust Teal (`DESIGN.md`), font tiếng Việt `Be Vietnam Pro`, thao tác trọng yếu của cư dân `<= 3` chạm.

---

## 2. Ảnh chụp Giao diện Thực tế (Live Screenshots)

Toàn bộ ảnh dưới đây được chụp trực tiếp từ môi trường triển khai thực tế tại **Vercel + Render + Supabase** (dữ liệu mẫu 64 phòng / 3 dãy):

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="./docs/screenshots/01_guest_public_rooms.png" alt="Danh sách phòng trống công khai" />
      <p align="center"><b>1. Cổng Khách vãng lai (<code>/rooms</code>)</b><br/>Tìm kiếm, lọc phòng trống theo loại phòng/mức giá & đặt lịch xem phòng.</p>
    </td>
    <td width="50%" valign="top">
      <img src="./docs/screenshots/02_login_screen.png" alt="Màn hình đăng nhập MBHMS" />
      <p align="center"><b>2. Đăng nhập & Bảo mật (<code>/login</code>)</b><br/>JWT + BCrypt (cost 11), Ghi nhớ tài khoản, khóa sai 5 lần/15 phút.</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="./docs/screenshots/03_owner_dashboard.png" alt="Dashboard Chủ nhà 64 phòng" />
      <p align="center"><b>3. Dashboard Chủ trọ (<code>/dashboard</code>)</b><br/>4 KPI thực tế (64 phòng / 3 dãy), lọc theo dãy & tháng, biểu đồ doanh thu.</p>
    </td>
    <td width="50%" valign="top">
      <img src="./docs/screenshots/04_room_grid.png" alt="Sơ đồ phòng 4 trạng thái màu sắc" />
      <p align="center"><b>4. Sơ đồ Phòng Grid 4 màu (<code>/room-grid</code>)</b><br/>Trực quan hóa 4 trạng thái (Trống, Đang thuê, Đặt cọc, Bảo trì) theo dãy.</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="./docs/screenshots/05_electricity_offline.png" alt="Ghi chỉ số điện Offline-First" />
      <p align="center"><b>5. Ghi Chỉ số Điện Offline-First (<code>/electricity</code>)</b><br/>Lưu tạm IndexedDB khi mất mạng, cảnh báo điện tăng &gt; 200% TB 3 tháng.</p>
    </td>
    <td width="50%" valign="top">
      <img src="./docs/screenshots/06_invoices_sepay_vietqr.png" alt="Thanh toán SePay VietQR chuẩn NAPAS247" />
      <p align="center"><b>6. Hóa đơn &amp; SePay VietQR (<code>/my-invoices</code>)</b><br/>Mã QR chuyển khoản động NAPAS247 kèm sao chép nhanh &amp; đối soát Webhook.</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="./docs/screenshots/08_reports_analytics.png" alt="Báo cáo Doanh thu 12 tháng & Xuất Excel" />
      <p align="center"><b>7. Báo cáo Doanh thu &amp; Công nợ (<code>/reports</code>)</b><br/>Biểu đồ 12 tháng Recharts, công nợ quá hạn, tỷ lệ lấp đầy &amp; Xuất Excel <code>.xlsx</code>.</p>
    </td>
    <td width="50%" valign="top" align="center">
      <img src="./docs/screenshots/07_tenant_portal_mobile.png" width="230" alt="Cổng cư dân Mobile-First 390px" />
      <p align="center"><b>8. Cổng Cư dân Mobile-First (<code>390×844</code>)</b><br/>Nhắc hóa đơn trực tiếp, nút VietQR 1 chạm &amp; <code>BottomNav</code> tối ưu di động.</p>
    </td>
  </tr>
</table>

---

## 3. Kiến trúc Hệ thống & Công nghệ

### 3.1. Sơ đồ Kiến trúc Triển khai (System Architecture)

```mermaid
flowchart LR
    subgraph Client["Frontend — Vercel (Next.js 16 App Router)"]
        UI["UI Trust Teal\nTailwind CSS 4 + shadcn/ui"]
        TQ["TanStack Query\nCache & State"]
        IDB["Dexie.js (IndexedDB)\nOffline Electricity Queue"]
        UI --> TQ
        UI --> IDB
    end

    subgraph API["Backend — Render (ASP.NET Core .NET 10 Clean Architecture)"]
        WEB["WebApi\nControllers + JWT + Swagger"]
        APP["Application\nServices + Validators + DTOs"]
        INF["Infrastructure\nEF Core 10 + BR-14 Query Filters\nAuditLog Interceptor + Cronjobs"]
        DOM["Domain\n16 Entities + Business Rules"]
        WEB --> APP --> INF --> DOM
    end

    subgraph External["Cloud Data & Third-Party Integrations"]
        SB_DB[("Supabase Cloud\nPostgreSQL 16 (ap-southeast-1)")]
        SB_ST[("Supabase Storage\nPublic Rooms + Private Signed URLs")]
        SEPAY["SePay VietQR & Webhook\nNAPAS247 Auto-Reconciliation"]
        RESEND["Resend Email\nTransactional HTML Emails"]
        GHA["GitHub Actions\nCI Build/Test + Daily DB Backup"]
    end

    TQ -- "HTTPS REST API + Refresh Cookie" --> WEB
    IDB -- "POST /sync-batch (Idempotent)" --> WEB
    INF -- "Npgsql (SSL)" --> SB_DB
    INF -- "Upload / 15m Signed URL" --> SB_ST
    SEPAY -- "POST /api/webhooks/sepay (Apikey)" --> WEB
    INF -- "HTTPS API" --> RESEND
    GHA -. "Daily pg_dump (30d retention)" .-> SB_DB
```

### 3.2. Ngăn xếp Công nghệ (Tech Stack)

| Tầng | Công nghệ & Thư viện | Điểm nhấn Kỹ thuật |
| :--- | :--- | :--- |
| **Backend** | **ASP.NET Core Web API (.NET 10)**, C# 13 | Clean Architecture 4 lớp (`Domain`, `Application`, `Infrastructure`, `WebApi`), nén phản hồi Brotli/Gzip, khóa cứng múi giờ `Asia/Ho_Chi_Minh` (`UTC+7`). |
| **ORM & Database** | **EF Core 10**, **PostgreSQL 16** (`Npgsql`), **Supabase** | 16 Entities & 16 Fluent API Configurations, **Global Query Filters** (`BR-14`, Tenant Isolation, Soft Delete), **AuditLog Interceptor** Append-Only (`NFR-11`). |
| **Bảo mật & Tài liệu** | **JWT Bearer**, **BCrypt (`cost >= 11`)**, **QuestPDF**, **OpenXML** | HttpOnly Refresh Cookie (`SameSite=None; Secure`), Lockout 5 lần/15 phút, Signed URL 15 phút cho ảnh CCCD & Hợp đồng PDF, xuất PDF Hóa đơn & Excel `.xlsx`. |
| **Frontend** | **Next.js 16 (Turbopack)**, **React 19**, **TypeScript** | App Router 4 Route Groups (`(public)`, `(auth)`, `(admin)`, `(tenant)`), **Tailwind CSS 4**, **shadcn/ui**, **Recharts**, **TanStack Query**, font `Be Vietnam Pro`. |
| **Offline-First** | **Dexie.js** (IndexedDB) | Lưu cục bộ bản ghi chốt điện khi mất mạng và đồng bộ hàng loạt chống trùng lặp bằng `ClientSyncId`. |
| **Tích hợp & DevOps** | **SePay VietQR**, **Resend**, **Docker**, **GitHub Actions** | Đối soát chuyển khoản tự động, gửi email HTML 4 mẫu Trust Teal, CI tự động chạy **407 xUnit tests** + Next.js build và backup DB hàng ngày (30 ngày). |

---

## 4. Tính năng Cốt lõi theo 4 Vai trò

| Vai trò | Phạm vi & Nghiệp vụ Chính |
| :--- | :--- |
| **Chủ trọ (`OWNER`)** | Toàn quyền trên 3 dãy / 64 phòng: Dashboard 4 KPI & biểu đồ 12 tháng, quản lý dãy/phòng/khách thuê/hợp đồng (upload PDF, gia hạn, chấm dứt tính phạt cọc 50% nếu báo `< 30` ngày), tùy chỉnh 5 đơn giá dịch vụ, phân quyền Quản lý theo dãy (`BR-14`), phát hành hóa đơn & phụ thu, gửi thông báo toàn dãy (Broadcast), xem & xuất Excel báo cáo doanh thu/công nợ/lấp đầy. |
| **Quản lý dãy (`MANAGER`)** | Vận hành toàn bộ nghiệp vụ phòng, hợp đồng, ghi chỉ số điện **Offline-First**, theo dõi hóa đơn và xử lý phiếu sự cố **chỉ trong phạm vi dãy trọ được phân công** (`BR-14` chặn `403 Forbidden` khi truy cập trái dãy). |
| **Khách thuê (`TENANT`)** | Cổng cư dân Mobile-First (`<= 3` chạm): xem hợp đồng & đọc file PDF trực tiếp trên màn hình, xem lịch sử tiêu thụ điện 12 tháng, tra cứu & tải PDF hóa đơn, thanh toán 1 chạm qua **SePay VietQR**, gửi phiếu sự cố kèm tối đa 3 ảnh, bình luận 2 chiều & đánh giá `1–5` sao sau khi hoàn tất. |
| **Khách vãng lai (`GUEST`)** | Duyệt công khai danh sách phòng đang trống (`/rooms`), lọc theo loại phòng (Đơn/Đôi/Gia đình) & mức giá, xem tiện ích và gửi yêu cầu đặt lịch xem phòng trực tiếp. |

---

## 5. Cấu trúc Monorepo & Thư viện Tài liệu

```text
Boarding-House-Management/
├── .agent/                         # Quy tắc phát triển (clean-ui-copy) & kỹ năng chuyên biệt
├── .github/workflows/
│   ├── ci.yml                      # CI pipeline tự động build .NET 10 + 407 xUnit Tests + Next.js 16
│   └── db-backup.yml               # Cronjob sao lưu PostgreSQL hàng ngày lưu giữ 30 ngày (NFR-10)
├── backend/                        # ASP.NET Core .NET 10 Web API (Clean Architecture)
│   ├── src/
│   │   ├── MBHMS.Domain/           # 16 Entities, Enums & Business Rules (BR-01 -> BR-14)
│   │   ├── MBHMS.Application/      # Services, DTOs, Interfaces, Validators
│   │   ├── MBHMS.Infrastructure/   # EF Core DbContext, Interceptors, Background Jobs, SePay/Resend/PDF/Excel, Demo Seed
│   │   └── MBHMS.WebApi/           # REST Controllers, Middlewares, Swagger JWT, Program.cs
│   ├── tests/MBHMS.UnitTests/      # Bộ kiểm thử tự động xUnit (407 Tests PASS: Unit, E2E, BR-14 Security, Scale)
│   ├── Dockerfile                  # Dockerfile đa tầng khóa cứng múi giờ Asia/Ho_Chi_Minh
│   └── MBHMS.sln
├── frontend/                       # Next.js 16 App Router (TypeScript + Tailwind CSS 4 + shadcn/ui)
│   ├── src/
│   │   ├── app/                    # 4 Route Groups: (public), (auth), (admin), (tenant) — 25 routes
│   │   ├── components/             # ui/, layout/ (AppShell, Sidebar, BottomNav), common/ (PdfInlineViewer), invoices/
│   │   ├── lib/                    # api-client.ts, offline-db.ts (Dexie.js), formatters.ts
│   │   └── providers/              # AuthProvider, QueryProvider
│   ├── .env.example
│   └── package.json
├── docs/                           # Hồ sơ BA, Kiến trúc, Kiểm thử & Bàn giao đầy đủ
│   ├── handover/                   # FINAL_HANDOVER_PACKAGE_v1.0.md, 14 Slide 16:9, Q&A 15 câu, Storyboard Video Demo
│   ├── screenshots/                # 8 ảnh chụp màn hình thực tế từ Live Cloud App
│   ├── testing/                    # TEST_PLAN_AND_CASES.md (104 TC), UAT_SESSION_REPORT_DAY63.md, MVP_ACCEPTANCE_REPORT_PHASE6.md
│   ├── deployment/                 # CLOUD_DEPLOYMENT_GUIDE.md (Supabase + Render + Vercel)
│   ├── database/                   # supabase_schema_v1.0.sql, SUPABASE_SETUP.md, DEMO_SEED_CREDENTIALS.md
│   ├── diagrams/                   # ERD 16 bảng, Use Case, 3 Sequence & 5 BPMN 2.0 (.svg/.dbml/.puml/.bpmn)
│   ├── design/                     # Low-fi Wireframes SVG & 13 Mockups Hi-Fi v2.0 (PNG 2x)
│   ├── use-cases/                  # 10 đặc tả Use Cases cốt lõi (UC-01 -> UC-10)
│   ├── requirements/               # RTM.md (100% truy vết), SRS.md & IMPLEMENTATION_NOTES.md
│   ├── planning/                   # MASTER_PLAN.md (70 ngày + 10 ngày Buffer) & Daily Plans (DAY-001 -> DAY-070)
│   ├── development/                # DEVELOPMENT_LOG.md (Nhật ký phát triển Append-Only)
│   ├── MBHMS_SRS_v1.0.md           # Tài liệu Đặc tả Yêu cầu Phần mềm Baseline v1.0
│   ├── 03_data_dictionary.md       # Từ điển dữ liệu 16 bảng
│   ├── 04_api_contract.md          # Đặc tả 8 nhóm RESTful API Endpoints
│   └── PROJECT_STATE.md            # Trạng thái tổng thể dự án hiện tại
├── scripts/
│   ├── verify-scope.ps1            # Kiểm toán ranh giới Target Files theo Daily Plan
│   ├── backup-db.ps1               # Script sao lưu PostgreSQL cục bộ
│   ├── smoke-test-cloud.ps1        # Smoke-test 6 bước hạ tầng Cloud
│   ├── uat-cloud-walkthrough.ps1   # Kiểm thử tự động 13 luồng UAT 4 vai trò trên Cloud Live
│   └── demo-rehearsal-prep.ps1     # Đánh thức Cloud & xác minh 5 bước tiền kỳ trước Demo/Bảo vệ
├── mbhms.openapi.json              # Đặc tả OpenAPI 3.0.4 xuất từ Swashbuckle (15 Controllers / 86 Endpoints)
├── MBHMS.postman_collection.json   # Bộ Postman Collection v2.1 (10 thư mục / 86 Endpoints + Test Scripts)
├── MBHMS.local.postman_environment.json  # Postman Environment cục bộ (http://localhost:5143)
├── MBHMS.cloud.postman_environment.json  # Postman Environment Cloud Live (https://mbhms-api.onrender.com)
├── docker-compose.yml              # Khởi chạy PostgreSQL 16 + Backend .NET 10 cục bộ
├── render.yaml                     # Render Infrastructure-as-Code Blueprint
├── .env.example                    # Mẫu cấu hình biến môi trường Backend
├── PRODUCT.md                      # Định vị sản phẩm & trải nghiệm người dùng
├── DESIGN.md                       # Hệ thống Design Tokens Trust Teal & Typography
├── AGENTS.md                       # Quy tắc phát triển Daily Plan-Driven
└── README.md
```

### 5.1. Mục lục Truy cập Nhanh Hồ sơ Dự án

| Nhóm Tài liệu | Đường dẫn Chính thức | Trạng thái |
| :--- | :--- | :---: |
| **Hồ sơ Bàn giao, Slide Bảo vệ & Video Demo** | [FINAL_HANDOVER_PACKAGE_v1.0.md](./docs/handover/FINAL_HANDOVER_PACKAGE_v1.0.md) · [14 Slides 16:9](./docs/handover/MBHMS_DEFENSE_SLIDES.html) · [15 Q&A](./docs/handover/DEFENSE_PRESENTATION_OUTLINE_AND_QA.md) · [Video Script](./docs/handover/VIDEO_DEMO_SCRIPT_AND_STORYBOARD.md) | **`v1.0-release`** |
| **Tài liệu API (OpenAPI 3.0 & Postman `86` Endpoints)** | [mbhms.openapi.json](./mbhms.openapi.json) · [MBHMS.postman_collection.json](./MBHMS.postman_collection.json) · [Local Env](./MBHMS.local.postman_environment.json) · [Cloud Env](./MBHMS.cloud.postman_environment.json) | `86/86 Verified` |
| **Biên bản Nghiệm thu MVP & Test Plan (`104` TC)** | [MVP_ACCEPTANCE_REPORT_PHASE6.md](./docs/testing/MVP_ACCEPTANCE_REPORT_PHASE6.md) · [TEST_PLAN_AND_CASES.md](./docs/testing/TEST_PLAN_AND_CASES.md) · [UAT Day 63](./docs/testing/UAT_SESSION_REPORT_DAY63.md) | `v0.6-phase6` |
| **Hướng dẫn Deploy Cloud & Tài khoản Demo** | [CLOUD_DEPLOYMENT_GUIDE.md](./docs/deployment/CLOUD_DEPLOYMENT_GUIDE.md) · [DEMO_SEED_CREDENTIALS.md](./docs/database/DEMO_SEED_CREDENTIALS.md) · [render.yaml](./render.yaml) | `Live Verified` |
| **Đặc tả Yêu cầu (SRS v1.0) & Ma trận RTM** | [MBHMS_SRS_v1.0.md](./docs/MBHMS_SRS_v1.0.md) · [RTM.md](./docs/requirements/RTM.md) · [IMPLEMENTATION_NOTES.md](./docs/requirements/IMPLEMENTATION_NOTES.md) | `100% Sync` |
| **CSDL 16 Bảng, ERD & API Contract** | [03_data_dictionary.md](./docs/03_data_dictionary.md) · [erd.svg](./docs/diagrams/erd.svg) · [04_api_contract.md](./docs/04_api_contract.md) · [CR-01 SePay](./docs/CR-01_Change_Payment_Gateway_To_SePay.md) | `Baseline v1.0` |
| **Use Cases, BPMN 2.0, Sequence & Design System** | [UC 01–05](./docs/use-cases/01_rooms_and_contracts.md) · [UC 06–10](./docs/use-cases/02_billing_tickets_auth.md) · [Design Mockups](./docs/design/README.md) · [DESIGN.md](./DESIGN.md) | `Approved` |
| **Trạng thái & Nhật ký Phát triển** | [PROJECT_STATE.md](./docs/PROJECT_STATE.md) · [MASTER_PLAN.md](./docs/planning/MASTER_PLAN.md) · [DEVELOPMENT_LOG.md](./docs/development/DEVELOPMENT_LOG.md) | **`70/70 Completed`** |

---

## 6. Hướng dẫn Cài đặt & Khởi chạy Cục bộ (Local Setup)

### 6.1. Yêu cầu Tiên quyết

- **.NET 10 SDK** (`10.0.x`)
- **Node.js** (`20.x` trở lên) & **npm**
- **Docker Desktop** (khuyến nghị để chạy nhanh PostgreSQL 16)
- **EF Core CLI** *(nếu chạy migration thủ công)*: `dotnet tool install --global dotnet-ef`

### 6.2. Bước 1 — Clone Dự án & Khai báo Biến Môi trường

```bash
git clone https://github.com/vothang4105/Boarding-House-Management.git
cd Boarding-House-Management

# Tạo tệp cấu hình cục bộ từ template (không commit tệp .env thật lên Git)
cp .env.example .env
cp frontend/.env.example frontend/.env.local
```

Các biến môi trường cốt lõi cần lưu ý (xem đầy đủ trong [.env.example](./.env.example) và [frontend/.env.example](./frontend/.env.example)):

| Biến môi trường | Vị trí | Mô tả ngắn gọn |
| :--- | :---: | :--- |
| `ConnectionStrings__DefaultConnection` | Backend | Chuỗi kết nối PostgreSQL 16 local hoặc Supabase Session Pooler (`SSL Mode=Require`). |
| `Jwt__Secret` | Backend | Chuỗi khóa bí mật ký JWT tối thiểu 32 ký tự. |
| `Database__AutoMigrate` / `Seed__EnableDemoData` | Backend | Tự áp dụng migration khi khởi động (`true/false`) và bật nạp 64 phòng mẫu Idempotent. |
| `Supabase__Url` / `Supabase__ServiceRoleKey` | Backend | Lưu ảnh phòng (Public Bucket) và ảnh CCCD/Hợp đồng PDF (Private Bucket Signed URL 15 phút). |
| `SePay__BankCode` / `SePay__AccountNumber` / `SePay__WebhookSecret` | Backend | Cấu hình tạo VietQR động chuẩn NAPAS247 và khóa `Apikey` xác thực SePay Webhook. |
| `Email__Resend__ApiKey` | Backend | Gửi email HTML thông báo hóa đơn, quá hạn, sự cố và đặt lại mật khẩu. |
| `NEXT_PUBLIC_API_URL` | Frontend | URL gốc Backend API kết thúc bằng `/api` (Local: `http://localhost:5143/api`). |

### 6.3. Bước 2 — Khởi chạy Ứng dụng

#### Cách A: Khởi chạy nhanh PostgreSQL + Backend bằng Docker Compose

```bash
# Khởi chạy container PostgreSQL 16 (port 5432) và Backend .NET 10 (port 5143)
docker compose up -d
docker compose ps
```

Sau đó mở terminal thứ hai để khởi chạy Frontend:

```bash
cd frontend
npm install --legacy-peer-deps
npm run dev
```

#### Cách B: Khởi chạy Thủ công từng thành phần (Dev Mode)

```bash
# 1. Chỉ khởi chạy PostgreSQL 16 container (nếu chưa cài Postgres local)
docker compose up -d postgres

# 2. Áp dụng migration và chạy Backend .NET 10 Web API
cd backend
dotnet ef database update --project src/MBHMS.Infrastructure --startup-project src/MBHMS.WebApi
dotnet run --project src/MBHMS.WebApi
```

```bash
# 3. Ở terminal khác, khởi chạy Frontend Next.js 16
cd frontend
npm install --legacy-peer-deps
npm run dev
```

- **Frontend Web App:** `http://localhost:3000`
- **Backend Swagger UI:** `http://localhost:5143/swagger`
- **Backend Health Check:** `http://localhost:5143/api/health`

### 6.4. Nạp Dữ liệu Mẫu 64 Phòng & Tài khoản Demo

Hệ thống tích hợp bộ Seed 100% Idempotent (`1 Owner`, `2 Managers`, `10 Tenants`, `3 Dãy`, `64 Phòng`, `10 Hợp đồng`, `60 Chỉ số điện`, `60 Hóa đơn`, `4 Tickets`):

```bash
# Chạy một lần để nạp bộ dữ liệu mẫu 64 phòng vào DB cục bộ
dotnet run --project backend/src/MBHMS.WebApi/MBHMS.WebApi.csproj -- --seed-demo
```

Hoặc đặt biến môi trường `Seed__EnableDemoData=true` khi khởi chạy trên Docker/Cloud.

| Vai trò | Họ và tên | Email đăng nhập | Mật khẩu Demo | Phạm vi Trải nghiệm |
| :---: | :--- | :--- | :---: | :--- |
| **OWNER** | Nguyễn Thị Lan | `lan.owner@mbhms.vn` | `Owner@2026!` | Toàn bộ **3 Dãy / 64 Phòng**, Dashboard, Báo cáo, Broadcast |
| **MANAGER** | Trần Quốc Bảo | `bao.manager@mbhms.vn` | `Demo@2026!` | Chỉ **Dãy A (`22` phòng)** — bị chặn `403` khi chạm Dãy B/C (`BR-14`) |
| **MANAGER** | Lê Hoàng Nam | `nam.manager@mbhms.vn` | `Demo@2026!` | **Dãy B (`22` phòng)** & **Dãy C (`20` phòng)** (`BR-14`) |
| **TENANT** | Trần Thị Ngọc Anh | `anh.a102@sv.vn` | `Demo@2026!` | Phòng **A102** — có hóa đơn chờ thanh toán **SePay VietQR** & cảnh báo điện `> 200%` |

*Danh sách đầy đủ cả 10 tài khoản cư dân (bao gồm hóa đơn `PAID`, `SENT`, `OVERDUE`, `DRAFT` và các trạng thái Ticket) xem tại [docs/database/DEMO_SEED_CREDENTIALS.md](./docs/database/DEMO_SEED_CREDENTIALS.md).*

---

## 7. Triển khai Cloud & Kiểm thử Tự động

### 7.1. Triển khai Cloud Free Tier (Supabase + Render + Vercel)

Quy trình triển khai từng bước (cấu hình Session Pooler IPv4, 2 Storage Buckets, 26 biến môi trường Render Blueprint `render.yaml`, CORS + Cross-Site Cookie và Vercel Root Directory) được hướng dẫn chi tiết tại **[docs/deployment/CLOUD_DEPLOYMENT_GUIDE.md](./docs/deployment/CLOUD_DEPLOYMENT_GUIDE.md)**.

### 7.2. Bộ Lệnh Kiểm thử & Xác minh Chất lượng

```bash
# 1. Biên dịch Backend & chạy trọn bộ 407 bài kiểm thử tự động xUnit
#    (Unit, Full-System E2E, BR-14 Cross-Building Security, Offline Sync, Scale 64 rooms)
dotnet build backend/MBHMS.sln -m:1
dotnet test backend/tests/MBHMS.UnitTests/MBHMS.UnitTests.csproj --no-build --verbosity minimal

# 2. Kiểm tra kiểu TypeScript & biên dịch Production Frontend (Next.js 16 Turbopack)
npx --prefix frontend tsc -p frontend/tsconfig.json --noEmit
npm --prefix frontend run build
```

```powershell
# 3. Smoke-test 6 bước hạ tầng Cloud (Health, Swagger, Auth, CORS, VietQR)
powershell -ExecutionPolicy Bypass -File scripts/smoke-test-cloud.ps1 `
  -ApiBaseUrl "https://mbhms-api.onrender.com" `
  -FrontendUrl "https://boarding-house-management-xi.vercel.app"

# 4. Chạy kịch bản UAT tự động 13 bước cho 4 vai trò trên Cloud Live
powershell -ExecutionPolicy Bypass -File scripts/uat-cloud-walkthrough.ps1 `
  -ApiBaseUrl "https://mbhms-api.onrender.com" `
  -FrontendUrl "https://boarding-house-management-xi.vercel.app"

# 5. Kiểm toán phạm vi tệp Daily Plan
powershell -ExecutionPolicy Bypass -File scripts/verify-scope.ps1 `
  docs/planning/daily-plans/DAY-070.md

# 6. Đánh thức Cloud & xác minh 5 bước sẵn sàng trước khi Demo/Bảo vệ
powershell -ExecutionPolicy Bypass -File scripts/demo-rehearsal-prep.ps1
```

### 7.3. Tài liệu API Swagger & Hướng dẫn Import Postman (`86/86` Endpoints)

1. **Swagger OpenAPI 3.0.4:** Mở trực tiếp `http://localhost:5143/swagger` (hoặc `https://mbhms-api.onrender.com/swagger`), hoặc import tệp [mbhms.openapi.json](./mbhms.openapi.json) vào Swagger Editor / Insomnia / Postman.
2. **Import vào Postman (3 bước):**
   - Chọn **Import** trong Postman và kéo thả tệp [MBHMS.postman_collection.json](./MBHMS.postman_collection.json) cùng [MBHMS.local.postman_environment.json](./MBHMS.local.postman_environment.json) (hoặc [MBHMS.cloud.postman_environment.json](./MBHMS.cloud.postman_environment.json)).
   - Chọn Environment tương ứng ở góc trên phải Postman.
   - Chạy request `02. Authentication & Security -> Đăng nhập (Tự lưu accessToken)`: script tự động lưu Bearer JWT vào `{{accessToken}}` để gọi ngay toàn bộ `86` endpoints (riêng `POST /api/webhooks/sepay` dùng header `Authorization: Apikey {{sepayWebhookSecret}}`).

---

## 8. Xử lý Sự cố Thường gặp (Troubleshooting)

| Triệu chứng | Nguyên nhân | Cách khắc phục |
| :--- | :--- | :--- |
| **Gọi API trên Live Demo bị chậm 30–50 giây ở lần đầu** | Render Free Tier tự ngủ sau 15 phút không có truy cập. | Chờ một lần gọi `GET /api/health` đánh thức container; các yêu cầu tiếp theo phản hồi `< 1.8s`. |
| **Lỗi peer dependency khi chạy `npm install` ở `frontend/`** | React 19 + một số gói UI cần cờ tương thích peer deps. | Luôn dùng `npm install --legacy-peer-deps`. |
| **Lỗi kết nối PostgreSQL cổng `5432` khi chạy local** | Máy đã có dịch vụ PostgreSQL chạy sẵn chiếm cổng `5432`. | Dừng Postgres local hoặc đổi ánh xạ cổng trong `docker-compose.yml` và `ConnectionStrings__DefaultConnection`. |
| **Phiên đăng nhập không giữ được giữa Vercel & Render** | Trình duyệt chặn cookie khác tên miền nếu thiếu cờ SameSite. | Đảm bảo biến môi trường Render có `Auth__CrossSiteCookie=true` và `Cors__AllowedOrigins__0` khớp chính xác URL Vercel (không có dấu `/` ở cuối). |
| **Giờ hóa đơn/quá hạn lệch ngày** | Container không cấu hình múi giờ Việt Nam. | Luôn giữ `TZ=Asia/Ho_Chi_Minh` trong Docker/Render (`NFR-13`). |

---

## 9. Lộ trình Phát triển & Các Mốc Release

| Giai đoạn | Lịch trình | Git Tag / Mốc | Trọng tâm & Kết quả Chính | Trạng thái |
| :--- | :---: | :---: | :--- | :---: |
| **Giai đoạn 1** | Ngày 01 – 10 | `v0.1.0-foundation` | Khởi động, Monorepo (.NET 10 + Next.js 16), PostgreSQL 16, Docker & GitHub Actions CI | ✅ Hoàn tất |
| **Giai đoạn 2** | Ngày 11 – 25 | `v0.2-phase2` | SRS v1.0, ERD 16 bảng, 10 Use Cases, 5 BPMN, 13 Hi-Fi Mockups, API Contract & EF Core Interceptors | ✅ Hoàn tất |
| **Giai đoạn 3** | Ngày 26 – 35 | `v0.3-phase3` | Sprint 1: Auth JWT/BCrypt, RBAC `BR-14`, Dãy/Phòng/Grid, Khách thuê, Hợp đồng PDF & Nhắc hạn (`141` tests) | ✅ Hoàn tất |
| **Giai đoạn 4** | Ngày 36 – 45 | `v0.4-phase4` | Sprint 2: Điện Offline-First `Dexie.js`, Hóa đơn tự động ngày 28, SePay VietQR/Webhook, PDF A4 (`262` tests) | ✅ Hoàn tất |
| **Giai đoạn 5** | Ngày 46 – 55 | `v0.5-phase5` | Sprint 3: Tickets, Thông báo In-app/Email/Broadcast, Dashboard, Recharts/Excel, Backup 30d, Feature Freeze (`370` tests) | ✅ Hoàn tất |
| **Giai đoạn 6** | Ngày 56 – 65 | `v0.6-phase6` | Test Plan `104` TC, E2E, Security `BR-14`, Scale 64 phòng, Cloud Deploy Live & Nghiệm thu UAT (`407` tests, `8/8` AC) | ✅ Hoàn tất |
| **Giai đoạn 7** | Ngày 66 – 70 | `v1.0-release` | Đóng gói README chuẩn GitHub, UX Sidebar 4 nhóm, OpenAPI/Postman `86/86`, Video Demo `2m 28s`, 14 Slides 16:9 & Hồ sơ Bàn giao | ✅ Hoàn tất |
| **Dự phòng (Buffer)** | Ngày 71 – 80 | *Final Defense* | Regression Testing, Audit UI/UX chuyên sâu bằng `impeccable` & Tổng duyệt kịch bản bảo vệ | ⏳ Kế hoạch |

<details>
<summary><b>Xem chi tiết lịch sử hoàn thành từng Giai đoạn (Giai đoạn 1 → Giai đoạn 7)</b></summary>

### Giai đoạn 1 (`v0.1.0-foundation` — Ngày 1–10)
- **DAY-001 → DAY-005:** Phân tích SRS/MoSCoW, khởi tạo Git Flow & Conventional Commits, khung `RTM.md`, môi trường `.NET 10` / `Node.js` / `PostgreSQL 16`, chốt hạ tầng Supabase + SePay (`CR-01`) + Resend.
- **DAY-006 → DAY-010:** Tài liệu Vision & Scope (`02_vision_and_scope.md`), dựng khung Clean Architecture Backend & Next.js Frontend, EF Core migration khởi tạo, Dockerfile đa tầng UTC+7 & GitHub Actions CI.

### Giai đoạn 2 (`v0.2-phase2` / `cp-04-analysis-baseline` — Ngày 11–25)
- **DAY-011 → DAY-018:** ERD 16 bảng (`erd.svg`), 10 Use Cases, 3 Sequence Diagrams, 5 BPMN 2.0, Wireframes Low-fi & trọn bộ **13 Mockup Hi-Fi v2.0** Trust Teal.
- **DAY-019 → DAY-025:** `03_data_dictionary.md`, `MBHMS_SRS_v1.0.md`, `04_api_contract.md`, 16 EF Core Entities + Global Query Filters (`BR-14`) + `AuditLogSaveChangesInterceptor` (`NFR-11`), xuất `supabase_schema_v1.0.sql` (`36/36` xUnit tests PASS).

### Giai đoạn 3 — Sprint 1 (`v0.3-phase3` — Ngày 26–35)
- **DAY-026 → DAY-035:** Auth JWT + BCrypt (`cost=11`), Remember Me, Lockout 5 lần/15 phút, Idle Timeout, Manager `BR-14`, CRUD Dãy/Phòng & Grid 4 màu, Hồ sơ Khách thuê CCCD duy nhất (`409`), Hợp đồng PDF nhúng trực tiếp (`<iframe>`), Gia hạn & Chấm dứt phạt cọc 50%, Job nhắc HĐ sắp hết hạn 30 ngày (`141/141` tests PASS).

### Giai đoạn 4 — Sprint 2 (`v0.4-phase4` — Ngày 36–45)
- **DAY-036 → DAY-045:** Chốt điện + cảnh báo `> 200%`, Offline-First `Dexie.js` + `sync-batch` Idempotent, tùy chỉnh 5 đơn giá, Cronjob sinh hóa đơn ngày 28 (`< 30s` / 64 phòng), phụ thu/giảm trừ, Email hóa đơn Resend, SePay VietQR & Webhook đối soát tự động, Cronjob quá hạn sau ngày 05, xuất & nhúng PDF Hóa đơn A4 (`262/262` tests PASS).

### Giai đoạn 5 — Sprint 3 (`v0.5-phase5` — Ngày 46–55)
- **DAY-046 → DAY-055:** Ticket sự cố 4 trạng thái + 3 ảnh + bình luận + đánh giá `1–5` sao, Hộp thông báo In-app & Banner nhắc việc trực tiếp, Broadcast theo dãy, Dashboard 4 KPI `< 3s`, Báo cáo doanh thu 12 tháng Recharts + Công nợ + Xuất Excel `.xlsx`, Backup DB tự động 30 ngày, Responsive `360px+` & Feature Freeze **48/48 FRs MVP** (`370/370` tests PASS).

### Giai đoạn 6 — Tích hợp, Cloud Deploy & UAT (`v0.6-phase6` — Ngày 56–65)
- **DAY-056 → DAY-060:** Test Plan `104` TC, `FullSystemEndToEndTests.cs`, `CrossBuildingSecurityAndOfflineAuditTests.cs`, `ScalePerformanceBenchmarkTests.cs` (64 phòng / 768 HĐ `< 3s` / `< 30s`), Brotli/Gzip & Zero-Bug Gate (`DEF-001..003`).
- **DAY-061 → DAY-065:** Seed 64 phòng / 3 dãy Idempotent, triển khai Cloud Live trên Render + Vercel + Supabase, vá nóng Mobile/Cloud (`DEF-004..008`), UAT 4 vai trò (`13/13` Live Cloud PASS + `UAT-01..06`), ban hành `MVP_ACCEPTANCE_REPORT_PHASE6.md` xác nhận **`8/8` AC PASS**, **`104/104` TC PASS**, **`407/407` xUnit PASS**.

### Giai đoạn 7 — Đóng gói & Bàn giao Sản phẩm (`v1.0-release` — Ngày 66–70)
- **DAY-066 & `ADHOC-UX-01`:** Chụp 8 ảnh thực tế từ Cloud Live (`docs/screenshots/`), nâng cấp `README.md` chuẩn GitHub Portfolio; sắp xếp lại thanh điều hướng 4 cụm (`TỔNG QUAN · QUẢN LÝ · VẬN HÀNH · HỆ THỐNG`) & hợp nhất màn hình `Phòng trọ` (`[Sơ đồ | Danh sách]`, `6/6` Live Browser Test PASS).
- **DAY-067 → DAY-069:** Khắc phục lỗi Swashbuckle upload `[FromForm]` trên 5 Controllers, xuất `mbhms.openapi.json` (`3.0.4`, `86` ops) khớp 1–1 với `MBHMS.postman_collection.json` + 2 Environments; xây dựng bộ kịch bản, script `demo-rehearsal-prep.ps1` & Video Demo bản chốt (`2m 28s` Full HD 1080p); thiết kế bộ **14 Slide thuyết trình 16:9** (`MBHMS_DEFENSE_SLIDES.html`) & **Ngân hàng 15 câu hỏi phản biện** (`DEFENSE_PRESENTATION_OUTLINE_AND_QA.md`).
- **DAY-070 (`v1.0-release`):** Tổng duyệt mới 4 trụ cột (`dotnet build` `0/0`, **`407/407` xUnit PASS**, `tsc` `0` lỗi, `next build` `25/25`, Live Cloud `5/5` PASS, `0` secret leaks), ban hành `FINAL_HANDOVER_PACKAGE_v1.0.md` xác nhận **`16/16` Deliverables** & **`8/8` AC**, đồng bộ `SRS.md`, `RTM.md v2.0`, `PROJECT_STATE.md` & `DEVELOPMENT_LOG.md`.

</details>

---

*Dự án được xây dựng theo quy trình **Daily Plan-Driven Development** (xem [AGENTS.md](./AGENTS.md)) — Phát hành bàn giao chính thức **`v1.0-release`** (Ngày 70/70).*
