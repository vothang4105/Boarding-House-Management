# Hướng Dẫn Bộ Dữ Liệu Mẫu Demo & UAT (64 Phòng / 3 Dãy Trọ)

> **Dự án:** Mini Boarding House Management System (MBHMS v1.0)  
> **Tiêu chuẩn đáp ứng:** SRS v1.0 Mục 7.2 & `MASTER_PLAN.md` Ngày 61 (`1 Owner`, `2 Managers`, `10 Tenants`, `64 Rooms`, `3 Buildings`)  
> **Nguồn triển khai:** `backend/src/MBHMS.Infrastructure/Persistence/Seed/DbInitializer.cs` (`SeedDemoDatasetAsync`)

---

## 1. Cách Kích Hoạt Nạp Dữ Liệu Mẫu (100% Idempotent)

Bộ dữ liệu mẫu được thiết kế **tuyệt đối Idempotent** (nếu cơ sở dữ liệu đã có dãy trọ thì tự động bỏ qua, không bao giờ ghi trùng dữ liệu).

### Cách A — Chạy trực tiếp bằng tham số dòng lệnh (Local hoặc One-off Command)
```powershell
dotnet run --project backend/src/MBHMS.WebApi/MBHMS.WebApi.csproj -- --seed-demo
```

### Cách B — Kích hoạt qua biến môi trường (Docker / Render / Railway cho Môi trường Demo UAT)
```env
Seed__EnableDemoData=true
Seed__OwnerEmail=lan.owner@mbhms.vn
Seed__OwnerPassword=<mật_khẩu_chủ_trọ_hoặc_mặc_định_dev>
Seed__DemoDefaultPassword=<mật_khẩu_demo_manager_tenant_hoặc_mặc_định_dev>
```
> **Lưu ý bảo mật:** Mọi mật khẩu trước khi lưu vào bảng `Users` đều được băm một chiều bằng **`BCrypt` (`WorkFactor = 11`)** (`NFR-04`, `NOTE-04`). Trên môi trường Production thật, tắt `Seed__EnableDemoData=false` sau khi nạp dữ liệu mẫu lần đầu.

---

## 2. Danh Sách Tài Khoản Đăng Nhập Demo (`1 Owner` · `2 Managers` · `10 Tenants`)

| Vai trò | Họ và tên | Email đăng nhập | Mật khẩu mặc định (Dev/Demo) | Phạm vi Dữ liệu / Phòng phụ trách |
| :---: | :--- | :--- | :---: | :--- |
| **OWNER** | Nguyễn Thị Lan | `lan.owner@mbhms.vn` | `Owner@2026!` | Toàn bộ **3 Dãy / 64 Phòng**, Dashboard, Báo cáo, Đơn giá dịch vụ, Broadcast |
| **MANAGER** | Trần Quốc Bảo | `bao.manager@mbhms.vn` | `Demo@2026!` | Chỉ **Dãy A (`22` phòng: `A101`–`A306`)** — bị chặn `403` khi chạm Dãy B/C (`BR-14`) |
| **MANAGER** | Lê Hoàng Nam | `nam.manager@mbhms.vn` | `Demo@2026!` | **Dãy B (`22` phòng)** & **Dãy C (`20` phòng)** — bị chặn `403` khi chạm Dãy A (`BR-14`) |
| **TENANT** | Nguyễn Văn Minh | `minh.a101@sv.vn` | `Demo@2026!` | Phòng **`A101`** (HĐ sắp hết hạn `18 ngày`, Hóa đơn `PAID`, có Ticket `NEW` mức `URGENT`) |
| **TENANT** | Trần Thị Ngọc Anh | `anh.a102@sv.vn` | `Demo@2026!` | Phòng **`A102`** (Phòng Đôi 2 người, cảnh báo điện `> 200%`, Hóa đơn **`SENT`** sẵn sàng test SePay VietQR, Ticket `IN_PROGRESS`) |
| **TENANT** | Phạm Quốc Huy | `huy.a103@sv.vn` | `Demo@2026!` | Phòng **`A103`** (Hóa đơn **`OVERDUE` trễ 4 ngày** — test Báo cáo công nợ & Banner nhắc nợ) |
| **TENANT** | Võ Thị Thanh Thảo | `thao.a104@sv.vn` | `Demo@2026!` | Phòng **`A104`** (Phòng Đôi 2 người, Hóa đơn `PAID`) |
| **TENANT** | Lê Đức Thắng | `thang.b101@sv.vn` | `Demo@2026!` | Phòng **`B101`** (HĐ sắp hết hạn `24 ngày`, Hóa đơn `PAID`, Ticket **`RESOLVED`** chờ khách đóng & đánh giá) |
| **TENANT** | Hoàng Mỹ Linh | `linh.b102@sv.vn` | `Demo@2026!` | Phòng **`B102`** (Phòng Đôi 2 người, Hóa đơn **`SENT`** sẵn sàng test SePay VietQR) |
| **TENANT** | Đỗ Gia Bảo | `bao.b103@sv.vn` | `Demo@2026!` | Phòng **`B103`** (Hóa đơn **`OVERDUE` trễ 4 ngày**) |
| **TENANT** | Bùi Quang Khải | `khai.c101@sv.vn` | `Demo@2026!` | Phòng **`C101`** (Hóa đơn `PAID`, Ticket **`CLOSED`** đã đánh giá **`5 sao`**) |
| **TENANT** | Ngô Thùy Trang | `trang.c102@sv.vn` | `Demo@2026!` | Phòng **`C102`** (Phòng Đôi 2 người, Hóa đơn **`DRAFT`** sẵn sàng test thêm phụ thu & phát hành) |
| **TENANT** | Đinh Tuấn Kiệt | `kiet.c103@sv.vn` | `Demo@2026!` | Phòng **`C103`** (Hóa đơn **`DRAFT`** sẵn sàng test phát hành hàng loạt) |

---

## 3. Phân Bố Quy Mô 3 Dãy Trọ & 64 Phòng

| Dãy trọ | Quản lý phụ trách | Tổng phòng | Đang thuê (`OCCUPIED`) | Đặt cọc (`DEPOSITED`) | Bảo trì (`MAINTENANCE`) | Phòng trống (`EMPTY`) |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: |
| **Dãy A — Khu Nhà Trọ Lan Anh** | Trần Quốc Bảo | **22** | 4 (`A101`–`A104`) | 2 (`A105`–`A106`) | 1 (`A107`) | 15 (`A108`, `A201`–`A306`) |
| **Dãy B — Khu Nhà Trọ Lan Anh** | Lê Hoàng Nam | **22** | 3 (`B101`–`B103`) | 2 (`B104`–`B105`) | 1 (`B106`) | 16 (`B107`–`B306`) |
| **Dãy C — Khu Nhà Trọ Lan Anh** | Lê Hoàng Nam | **20** | 3 (`C101`–`C103`) | 1 (`C104`) | 1 (`C105`) | 15 (`C106`–`C304`) |
| **TỔNG CỘNG** | **2 Quản lý** | **64** | **10** | **5** | **3** | **46** |

- **3 loại phòng (`BR-10`):** Phân bổ đều `SINGLE` (`1` người · `1.900.000₫`), `DOUBLE` (`2` người · `2.600.000₫`), `FAMILY` (`4` người · `3.800.000₫`).
- **Dữ liệu vận hành có sẵn cho phiên UAT Ngày 63:**
  - `10` Hợp đồng `ACTIVE` (gồm `2` hợp đồng sắp hết hạn trong `18` và `24` ngày để hiện ngay `ExpiringContractsBanner`).
  - `60` bản ghi Chỉ số điện (6 tháng × 10 phòng, gồm phòng `A102` tăng `195 kWh > 200%` TB 3 tháng).
  - `60` Hóa đơn (5 tháng lịch sử `PAID` cho Biểu đồ Doanh thu + kỳ gần nhất đủ `4` `PAID`, `2` `SENT`, `2` `OVERDUE`, `2` `DRAFT`).
  - `4` Sự cố Ticket (đủ `NEW`, `IN_PROGRESS`, `RESOLVED`, `CLOSED` 5 sao) & `6` thông báo In-app chưa đọc.
