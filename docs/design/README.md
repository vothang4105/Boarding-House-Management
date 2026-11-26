# MBHMS – Tài liệu Thiết kế Giao diện & Low-fi Wireframes (CP-03)

> **Dự án:** Mini Boarding House Management System (MBHMS)  
> **Nhánh làm việc:** `docs/cp3-ui-ux`  
> **Tài liệu chuẩn tham chiếu:** [PRODUCT.md](file:///d:/TaDuss/Boarding-House-Management/PRODUCT.md), [DESIGN.md](file:///d:/TaDuss/Boarding-House-Management/DESIGN.md), [RTM.md](file:///d:/TaDuss/Boarding-House-Management/docs/requirements/RTM.md), [CR-01](file:///d:/TaDuss/Boarding-House-Management/docs/CR-01_Change_Payment_Gateway_To_SePay.md)  
> **Ngày khởi tạo:** 2026-11-27 (Ngày 16)

---

## 1. Liên kết Không gian Figma & Quy ước Thiết lập

- **Liên kết File Figma trực tiếp (CP-03 Low-fi & Hi-fi):** https://www.figma.com/design/RT38JpVcHl4c4frghFCTTn (`fileKey: RT38JpVcHl4c4frghFCTTn` — *"MBHMS - Low-fi Wireframes (CP-03)"*)
- **Cấu trúc Trang đã dựng trực tiếp trên Figma:**
  1. `00 - Cover & Low-fi Tokens` (`node-id=0:1`): Biến màu Low-fi Grayscale (`Low-Fi Grayscale`) & thư viện Component dùng chung (`LF/Button Primary`, `LF/Button Outline`, `LF/KPI Card`).
  2. `01 - Owner (1440px & 360px)` (`node-id=2:2`): Trọn bộ **6 màn hình** chiến lược của Chủ trọ (`WF-OW-03`, `WF-OW-04`, `WF-OW-05` Desktop `1440px` + `WF-OM-01`, `WF-OW-03`, `WF-OW-04` Mobile `360px`).
  3. `02 - Manager & Ops (360px)` (`node-id=2:3`): Trọn bộ **7 màn hình** vận hành Mobile-First `360px` cho Manager & Owner (`WF-OP-06a/b`, `WF-OP-07a/b`, `WF-OP-08`, `WF-OP-09`, `WF-OP-10`).
  4. *Mở rộng tiếp theo:* `03 - Tenant & Guest (Ngày 17)` và `04 - Hi-fi Mockups shadcn/ui (Ngày 18 / CP-03)`.

### Quy chuẩn Khung lưới & Thang màu Low-fi
| Hạng mục | Quy chuẩn áp dụng |
| :--- | :--- |
| **Desktop Frame** | `1440px` (`Sidebar` trái `256px` cố định, vùng nội dung `max-w-7xl`, lưới 12 cột) cho Owner |
| **Mobile Frame** | `360px` (`Header` `56–64px`, `BottomNav` đáy `64px` gồm 4 mục $\ge 44\times 44\text{px}$, `padding 16px`, `pb-24`) cho Manager & Owner (`NFR-08`) |
| **Bảng màu Low-fi** | Thuần thang xám: `#FFFFFF` (nền), `#F8FAFC` / `#F1F5F9` (thẻ), `#CBD5E1` (viền), `#64748B` (placeholder/phụ), `#0F172A` (chữ chính/CTA) |
| **Font & Địa phương hóa** | `Be Vietnam Pro`, 100% tiếng Việt chuẩn mực, tiền tệ `2.500.000₫` (`NFR-12`), múi giờ `Asia/Ho_Chi_Minh` (`NFR-13`) |
| **Cổng thanh toán** | 100% **SePay VietQR + Webhook (`CR-01`)** song song với Tiền mặt (`CASH`); 0 tham chiếu `VNPay` |

---

## 2. Danh mục Bản vẽ Low-fi Wireframes – Cụm Owner & Manager (Ngày 16)

| Tệp Sơ đồ Luồng SVG | Mã Màn Hình | Vai trò | Breakpoint | Phạm vi Nghiệp vụ & Yêu cầu |
| :--- | :--- | :---: | :---: | :--- |
| [01_owner_auth_shell_dashboard.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_owner_manager/01_owner_auth_shell_dashboard.svg) | `WF-OM-01`, `WF-OM-02`, `WF-OW-03` | Owner, Manager | `1440px` + `360px` | Đăng nhập, Quên mật khẩu (`FR-45`, `FR-46`, `FR-48`), App Shell, Chuông thông báo (`FR-36`), Chuyển 3 dãy, Dashboard 4 KPI & Việc cần xử lý (`FR-39`, `NFR-01`) |
| [02_owner_reports_buildings_rbac.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_owner_manager/02_owner_reports_buildings_rbac.svg) | `WF-OW-04`, `WF-OW-05` | Owner Only | `1440px` + `360px` | Doanh thu 12 tháng (`FR-40`), Tỷ lệ lấp đầy (`FR-42`), Công nợ quá hạn + Số ngày trễ (`FR-41`), Xuất Excel `.xlsx` (`FR-43`), CRUD Dãy trọ (`FR-01`), Tạo Manager gắn dãy (`FR-47`, `BR-14`), Thông báo chung (`FR-38`) |
| [03_ops_room_grid_and_viewing.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_owner_manager/03_ops_room_grid_and_viewing.svg) | `WF-OP-06` | Manager, Owner | `360px` + `1440px` | Sơ đồ phòng Grid 4 trạng thái (`FR-02`–`FR-05`), lọc loại phòng Đơn 1 / Đôi 2 / GĐ 3–4 (`BR-10`), Chi tiết tối đa 5 ảnh (`FR-06`) & Tab Đơn xem phòng (`UC-02`: Pending/Confirmed/Completed/Cancelled + Gọi nhanh) |
| [04_ops_tenants_and_contracts.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_owner_manager/04_ops_tenants_and_contracts.svg) | `WF-OP-07` | Manager, Owner | `360px` | Hồ sơ khách CCCD 12 số duy nhất & ảnh 2 mặt (`FR-07`, `BR-13`, `NFR-06`), Tạo HĐ (1 đại diện `BR-12`, bộ đếm sức chứa `BR-10`, xe máy `BR-05`, cọc 1 tháng `BR-06`, PDF $\le 10\text{MB}$ `FR-09`), Modal Gia hạn (`FR-10`) & Chấm dứt hoàn `100%` vs trừ `50%` cọc (`FR-11`, `BR-11`) |
| [05_ops_electricity_offline_first.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_owner_manager/05_ops_electricity_offline_first.svg) | `WF-OP-08` | Manager, Owner | `360px` | Nhập điện Offline-first `Dexie.js` (`Đang Offline` / `Chờ đồng bộ` / `Đã đồng bộ` – `FR-18`, `NFR-09`), tự tính kWh (`FR-16`), chụp ảnh đồng hồ (`FR-15`), cảnh báo $> 200\%$ TB 3 tháng (`FR-17`), lịch sử 12 tháng (`FR-20`) |
| [06_ops_invoices_sepay_and_tickets.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_owner_manager/06_ops_invoices_sepay_and_tickets.svg) | `WF-OP-09`, `WF-OP-10` | Manager, Owner | `360px` | Hóa đơn 4 trạng thái (`Nháp`, `Đã gửi`, `Đã trả`, `Quá hạn` – `FR-27`), thêm/sửa phụ thu (`FR-23`), đối soát SePay VietQR (`CR-01`) vs `"Đã đóng tiền mặt"` (`FR-25`), In/Xuất PDF (`FR-29`), Công nợ dãy (`FR-41`), Ticket 4 trạng thái & bình luận (`FR-31`–`FR-33`) |

---

## 3. Kiểm duyệt Trải nghiệm $\le 3$ Lần Chạm (`NFR-07`) & Phân tách `BR-14`

### 3.1. Bảng Kiểm chứng Số lần Chạm (Luồng Chính của Manager trên `360px`)

| Luồng Thao tác | Chạm 1 | Chạm 2 | Chạm 3 | Tổng số chạm | Kết luận `NFR-07` |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **Nhập chỉ số điện (Offline/Online)** | Mở tab `Nhập điện` ở `BottomNav` | Chạm ô `Chỉ số mới` phòng cần ghi & nhập số | Chạm nút `Lưu` (ghi ngay Dexie.js / API) | **3 chạm** | ✅ Đạt ($\le 3$) |
| **Xác nhận Đã đóng tiền mặt** | Mở tab `Hóa đơn` ở `BottomNav` | Chạm nút `Đã đóng tiền mặt` trên thẻ phòng | Chạm `Xác nhận` trên hộp thoại | **3 chạm** | ✅ Đạt ($\le 3$) |
| **Cập nhật Trạng thái Ticket** | Mở tab `Ticket` (hoặc chạm thông báo chuông) | Chạm chọn thẻ Ticket cần xử lý | Chọn trạng thái mới trong Dropdown (`Mới` $\rightarrow$ `Đang xử lý` $\rightarrow$ `Đã xử lý` $\rightarrow$ `Đã đóng`) | **3 chạm** | ✅ Đạt ($\le 3$) |
| **Xử lý Đơn đăng ký xem phòng** | Mở phòng từ `Sơ đồ phòng Grid` | Chạm tab `Đơn xem phòng` | Chạm nút `Gọi` hoặc `Xác nhận hẹn / Hoàn tất` | **3 chạm** | ✅ Đạt ($\le 3$) |

### 3.2. Bảng Kiểm tra Tách biệt Phạm vi Owner vs Manager (`BR-14`)

| Thành phần Giao diện / Tính năng | Chủ trọ (`Owner`) | Quản lý (`Manager`) | Kiểm chứng |
| :--- | :---: | :---: | :---: |
| Bộ lọc chuyển giữa 3 Dãy (`Dãy A`, `Dãy B`, `Dãy C`) | ✅ Hiển thị đầy đủ | ❌ Ẩn hoàn toàn (khóa cứng dãy `Buildings.ManagerId`) | ✅ Đạt `BR-14` |
| Tab Dashboard 4 KPI & Báo cáo Doanh thu 12T / Lấp đầy / Xuất Excel | ✅ Hiển thị đầy đủ | ❌ Ẩn hoàn toàn | ✅ Đạt `BR-14` |
| CRUD Dãy trọ (`FR-01`) & Tạo tài khoản Manager (`FR-47`) | ✅ Hiển thị đầy đủ | ❌ Ẩn hoàn toàn | ✅ Đạt `BR-14` |
| Sơ đồ phòng, Hợp đồng, Nhập điện Offline, Hóa đơn dãy, Ticket | ✅ Xem/thao tác 3 dãy | ✅ Chỉ trong dãy được phân công | ✅ Đạt `BR-14` |
