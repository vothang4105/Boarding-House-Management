---
task_id: ADHOC-UX-01
title: Tái cấu trúc Thanh điều hướng 4 cụm (Sidebar + Mobile Drawer) & Gộp màn hình Phòng trọ (Sơ đồ + Danh sách)
date: 2027-01-24
status: COMPLETED
---

# Out-of-Band Implementation Plan - ADHOC-UX-01

## 1. Objective (Mục tiêu cốt lõi)

Thực hiện gói cải tiến UX ngoài luồng đã được người dùng duyệt trên nhánh `release/phase7-packaging-handover` (sau khi commit khép kín Ngày 66):

1. **Tái cấu trúc Thanh điều hướng Admin (`Sidebar.tsx` & Mobile Drawer `Header.tsx`):**
   - Đồng bộ 1 nguồn cấu trúc menu dùng chung cho Desktop Sidebar & Mobile Drawer.
   - Tổ chức lại 11 mục phẳng của Chủ trọ / Quản lý dãy thành **4 cụm ngữ cảnh rõ ràng** + **2 nhóm Accordion mở mượt (`180ms`)** tự động mở khi đang đứng ở trang con và hiển thị dấu sáng nhẹ ở mục cha nếu người dùng chủ động gập lại:
     - **`TỔNG QUAN`**: `Bảng điều khiển` (`/dashboard`), `Báo cáo` (`/reports`).
     - **`QUẢN LÝ`**:
       - `Nhà & Phòng` (Accordion) -> `Phòng trọ` (`/room-grid`), `Dãy trọ` (`/buildings`).
       - `Khách thuê & Hợp đồng` (Accordion) -> `Hợp đồng` (`/contracts`), `Khách thuê` (`/tenants`).
     - **`VẬN HÀNH`**: `Ghi điện nước` (`/electricity`), `Hóa đơn` (`/invoices`), `Sự cố` (`/tickets`).
     - **`HỆ THỐNG`** *(chỉ hiển thị với Chủ trọ — `OWNER`)*: `Quản lý tài khoản` (`/managers`).
   - **Giữ nguyên 100% UI hiện tại** cho Khách thuê (`TENANT`) và Khách vãng lai (`GUEST`).
2. **Gộp `Sơ đồ phòng` (`/room-grid`) và `Quản lý phòng` (`/manage-rooms`) thành 1 màn hình thống nhất `Phòng trọ`:**
   - Tách hộp thoại CRUD (`Thêm phòng` tự sinh mã, `Sửa phòng` nhập tiền định dạng dấu `.`, `Đổi trạng thái`, `Xóa phòng`) vào component tái sử dụng `frontend/src/components/rooms/RoomCrudDialogs.tsx`.
   - Nâng cấp `frontend/src/app/(admin)/room-grid/page.tsx` thành màn hình thống nhất `Phòng trọ` có nút chuyển góc nhìn **`[ Sơ đồ | Danh sách ]`**, hỗ trợ `?view=grid|list` và `?buildingId=<id>`, thao tác Thêm / Sửa / Đổi trạng thái / Xóa / Upload 5 ảnh ngay trên cùng 1 màn hình.
   - Chuyển `frontend/src/app/(admin)/manage-rooms/page.tsx` sang redirect mượt tới `/room-grid?view=list` (giữ `buildingId`) để bảo toàn tương thích ngược.
   - Cập nhật link xem phòng từ `frontend/src/app/(admin)/buildings/page.tsx` sang `/room-grid?buildingId=${building.id}`.

---

## 2. Tasks (Thứ tự thực hiện)

- **Task 1:** Tái cấu trúc `Sidebar.tsx` và `Header.tsx` dùng chung `SidebarNavList` 4 cụm + 2 nhóm Accordion (giữ nguyên UI Khách thuê & Khách vãng lai).
- **Task 2:** Tách `RoomCrudDialogs.tsx`, hợp nhất `room-grid/page.tsx` (`[Sơ đồ | Danh sách]` + CRUD & ảnh tại chỗ), chuyển hướng `/manage-rooms` và cập nhật link từ `buildings/page.tsx`.
- **Task 3:** Kiểm tra `tsc --noEmit`, `next build`, kiểm thử trực tiếp 6 kịch bản trên trình duyệt Desktop & Mobile, ghi nhật ký `DEVELOPMENT_LOG.md` và kiểm toán phạm vi tệp.

---

## 3. Target Files (Ranh giới Tệp Cứng)

### Tệp Tạo mới (Create):
- `docs/planning/daily-plans/ADHOC-UX-01.md`
- `frontend/src/components/rooms/RoomCrudDialogs.tsx`

### Tệp Chỉnh sửa (Modify):
- `frontend/src/components/layout/Sidebar.tsx`
- `frontend/src/components/layout/Header.tsx`
- `frontend/src/app/(admin)/room-grid/page.tsx`
- `frontend/src/app/(admin)/manage-rooms/page.tsx`
- `frontend/src/app/(admin)/buildings/page.tsx`
- `docs/development/DEVELOPMENT_LOG.md`

---

## 4. Technical Constraints (Ràng buộc Kỹ thuật)

- `0` thay đổi Backend, `0` thư viện npm mới, `0` thay đổi UI Khách thuê/Khách vãng lai.
- Tuân thủ tuyệt đối `.agent/rules/clean-ui-copy.md` và `impeccable` (`craft-floor.md`).
- Giữ nguyên phân quyền `BR-14` theo dãy cho Quản lý.

---

## 5. Acceptance Criteria (Tiêu chí Nghiệm thu)

- [x] **AC-1 (Sidebar & Mobile Drawer):** 4 cụm `TỔNG QUAN` · `QUẢN LÝ` (`Nhà & Phòng`, `Khách thuê & Hợp đồng`) · `VẬN HÀNH` · `HỆ THỐNG` (Owner-only) hoạt động mượt trên Desktop & Mobile; UI `TENANT` & `GUEST` không đổi.
- [x] **AC-2 (Màn hình `Phòng trọ` thống nhất):** Chuyển `[Sơ đồ | Danh sách]` giữ nguyên bộ lọc; Thêm / Sửa / Đổi trạng thái / Xóa / Upload 5 ảnh chạy ngay tại chỗ.
- [x] **AC-3 (Tương thích ngược):** `/manage-rooms` và liên kết từ `/buildings` chuyển mượt sang `/room-grid` đúng chế độ xem và đúng dãy.
- [x] **AC-4 (Build & Live Web Test):** `tsc --noEmit` `0` errors, `npm --prefix frontend run build` `0` errors, kiểm thử trực tiếp trên trình duyệt Desktop & Mobile PASS.
- [x] **AC-5 (Scope Audit):** `scripts/verify-scope.ps1 -PlanFile docs/planning/daily-plans/ADHOC-UX-01.md` trả về `[SCOPE AUDIT PASSED]`.
