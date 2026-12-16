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
  4. `03 - Tenant & Guest (360px)` *(Bộ 5 sheet SVG chuẩn `360px` đã xuất sẵn tại `docs/design/wireframes_tenant_guest/` để kéo thả trực tiếp vào Figma do giới hạn MCP Starter trong phiên Ngày 17)*.
  5. `04 - Hi-Fi Mockups & Handoff Kit (Ngày 18 / CP-03)`: Trọn bộ **11 màn hình Hi-Fi PNG 2x** tại `docs/design/mockups_hifi/` (tương ứng `1440px` & `360px`, chuẩn `Be Vietnam Pro` + `shadcn/ui`, sẵn sàng hút sang Figma bằng `html.to.design` hoặc làm nguồn thị giác cho AI code **Sprint 1–3**).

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
| **CRUD Dãy trọ (`FR-01`) & Tạo tài khoản Manager (`FR-47`)** | ✅ Hiển thị đầy đủ | ❌ Ẩn hoàn toàn | ✅ Đạt `BR-14` |
| Sơ đồ phòng, Hợp đồng, Nhập điện Offline, Hóa đơn dãy, Ticket | ✅ Xem/thao tác 3 dãy | ✅ Chỉ trong dãy được phân công | ✅ Đạt `BR-14` |

---

## 4. Danh mục Bản vẽ Low-fi Wireframes – Cụm Tenant & Guest (Ngày 17)

| Tệp Sơ đồ Luồng SVG | Mã Màn Hình | Vai trò | Breakpoint | Phạm vi Nghiệp vụ & Yêu cầu |
| :--- | :--- | :---: | :---: | :--- |
| [01_tenant_auth_home_notifications.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_tenant_guest/01_tenant_auth_home_notifications.svg) | `WF-TN-01`, `WF-TN-02` | Tenant | `360px` | Kích hoạt lần đầu từ email (`FR-44`), Đăng nhập/Quên MK (`FR-45`, `FR-46`), Hồ sơ & Đổi MK (`FR-48`), Trang chủ + Thẻ hóa đơn tháng hiện tại + Chuông thông báo (`FR-36`) |
| [02_tenant_invoices_sepay_vietqr.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_tenant_guest/02_tenant_invoices_sepay_vietqr.svg) | `WF-TN-03` | Tenant | `360px` | Danh sách hóa đơn 3 trạng thái (`Chờ thanh toán`, `Quá hạn`, `Đã thanh toán` – ẩn Nháp `FR-27`), Chi tiết khoản mục & Xuất PDF (`FR-29`), Thanh toán **SePay VietQR** (QR động, nút Sao chép, Tải ảnh QR, đối soát Webhook `FR-25`, `CR-01`) |
| [03_tenant_contract_electricity_history.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_tenant_guest/03_tenant_contract_electricity_history.svg) | `WF-TN-04` | Tenant | `360px` | Hợp đồng chế độ Chỉ đọc + tải PDF qua Signed URL (`FR-14`, `NFR-06`) & Lịch sử chỉ số điện 12 tháng (`FR-20`) |
| [04_tenant_tickets_and_rating.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_tenant_guest/04_tenant_tickets_and_rating.svg) | `WF-TN-05` | Tenant | `360px` | Danh sách sự cố, Form báo sự cố tối đa 3 ảnh (`FR-30`), Chi tiết bình luận (`FR-31`, `FR-35`) & Đánh giá 1–5 sao khi Đã đóng (`FR-34`) |
| [05_guest_public_portal_and_booking.svg](file:///d:/TaDuss/Boarding-House-Management/docs/design/wireframes_tenant_guest/05_guest_public_portal_and_booking.svg) | `WF-GS-01`, `WF-GS-02`, `WF-GS-03` | Guest | `360px` | Danh sách phòng `Trống` công khai (`FR-03`, `FR-04`), Chi tiết 5 ảnh (`FR-06`) + Bảng giá dịch vụ + Sticky Bar, Form đặt lịch xem tách 5 ô + 2 trạng thái phản hồi (Thành công & Phòng vừa hết trống `AF-02` – `UC-02`) |

### 4.1. Bảng Kiểm chứng Số lần Chạm – Luồng Tenant & Guest (`NFR-07`, `360px`)

| Luồng Thao tác | Chạm 1 | Chạm 2 | Chạm 3 | Tổng số chạm | Kết luận `NFR-07` |
| :--- | :--- | :--- | :--- | :---: | :---: |
| **Luồng 1 – Thanh toán SePay VietQR (`Tenant`)** | Chạm nút `Thanh toán ngay` trên thẻ hóa đơn Trang chủ | Mở thẳng màn hình `SePay VietQR` (chạm `Sao chép` / `Tải ảnh QR`) | *(Hoàn tất trong 1–2 chạm)* | **1–2 chạm** | ✅ Đạt ($\le 3$) |
| **Luồng 2 – Tạo Ticket Sự cố (`Tenant`)** | Chạm tab `Sự cố` ở `BottomNav` | Chạm nút `+ Báo sự cố mới` | Điền form & chạm `Gửi báo cáo sự cố` | **3 chạm** | ✅ Đạt ($\le 3$) |
| **Luồng 3 – Đăng ký Xem phòng (`Guest`)** | Chạm thẻ phòng trống muốn xem | Chạm nút `Đăng ký xem phòng` ở Sticky Bottom Bar | Điền form & chạm `Gửi đăng ký` | **3 chạm** | ✅ Đạt ($\le 3$) |

---

## 5. Bộ 13 Màn hình Mockup Hi-Fi Chính thức (PNG 2x Handoff Kit — v2.0 `ui-ux-pro-max` Swiss Trust Teal)

> Các tệp PNG 2x dưới đây được thiết kế lại đồng bộ 100% theo chuẩn **`ui-ux-pro-max` (Minimalism & Swiss Style • Trust Teal `#0F766E` • Dark Pine Sidebar `#0B2524` • Ocean Accent `#0369A1`)**, khóa đồng bộ tuyệt đối với [DESIGN.md](file:///d:/TaDuss/Boarding-House-Management/DESIGN.md) (v2.0) và [globals.css](file:///d:/TaDuss/Boarding-House-Management/frontend/src/app/globals.css), dùng làm nguồn thiết kế chính thức cho **Sprint 1–3**.

| STT | Tệp PNG 2x (`docs/design/mockups_hifi/`) | Kích thước (2x) | Vai trò | Màn hình Hi-Fi & Thành phần Chính |
| :---: | :--- | :---: | :---: | :--- |
| 01 | [01_login.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/01_login.png) | `2880×1800` | Tất cả | Đăng nhập chung (`1440px` Editorial Split + `360px` Preview), lỗi tiếng Việt, Quên MK & Cổng Guest |
| 02 | [02_owner_dashboard.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/02_owner_dashboard.png) | `2880×1800` | Owner | Dashboard Tổng quan (`1440px`), 4 Bullet KPI, biểu đồ 12 tháng có lưới ngang & mục tiêu `140tr`, việc cần xử lý |
| 03 | [03_room_grid.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/03_room_grid.png) | `2880×1800` | Owner, Manager | Sơ đồ phòng Grid 4 trạng thái + Contextual Detail Inspector (`A102`, `UC-02`) & cô lập `BR-14` |
| 04 | [04_contract_detail_terminate.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/04_contract_detail_terminate.png) | `2880×1800` | Owner, Manager | Chi tiết Hợp đồng (1 đại diện `BR-12`, sức chứa `2/2`, PDF Signed URL) & Modal Thanh lý hoàn `100%` / trừ `50%` cọc |
| 05 | [05_electricity_offline.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/05_electricity_offline.png) | `750×1680` | Manager, Owner | Nhập chỉ số điện Offline-first `Dexie.js` (`375px`), banner Offline/chờ sync, cảnh báo `> 200%` (`FR-17`) |
| 06 | [06_invoice_detail_debt.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/06_invoice_detail_debt.png) | `750×1760` | Manager, Owner | Chi tiết Hóa đơn 7 khoản mục (`375px`), phụ thu, nút `"Xác nhận đã đóng tiền mặt"`, SePay & Công nợ Dãy A |
| 07 | [07_tenant_home.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/07_tenant_home.png) | `750×1624` | Tenant | Trang chủ Khách thuê (`375px`), chuông badge `3`, thẻ Hóa đơn Trust Teal `2.500.000₫` + 1 chạm VietQR, BottomNav 4 tab |
| 08 | [08_tenant_sepay_vietqr.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/08_tenant_sepay_vietqr.png) | `750×1660` | Tenant | Thanh toán **SePay VietQR** (`375px`), QR động sắc nét, nút `"Sao chép"`, `"Chi tiết PDF"`, `"Tải ảnh QR"`, chờ Webhook |
| 09 | [09_tenant_ticket_rating.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/09_tenant_ticket_rating.png) | `750×1760` | Tenant | Form báo Sự cố (tối đa 3 ảnh `FR-30`) & Biến thể Ticket `Đã đóng` kèm đánh giá `1–5` sao (`FR-34`) |
| 10 | [10_guest_room_list.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/10_guest_room_list.png) | `750×1640` | Guest | Danh sách phòng `Trống` công khai (`375px`), bộ lọc Dãy / Loại / Giá, thẻ 1 cột kèm tiện ích |
| 11 | [11_guest_room_detail.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/11_guest_room_detail.png) | `750×1760` | Guest | Chi tiết phòng `5` ảnh (`375px`), bảng đơn giá dịch vụ `BR-01..BR-05`, Form đặt lịch `5` ô (`UC-02`) & Sticky CTA |
| 12 | [12_owner_reports_buildings.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/12_owner_reports_buildings.png) | `2880×1800` | Owner Only | Quản lý 3 Dãy trọ & Quản lý khóa dãy (`FR-01`, `FR-47`, `BR-14`), Bảng Công nợ Quá hạn (`FR-41`), Xuất Excel & Thông báo chung (`FR-38`) |
| 13 | [13_tenant_contract_electric.png](file:///d:/TaDuss/Boarding-House-Management/docs/design/mockups_hifi/13_tenant_contract_electric.png) | `750×1720` | Tenant | Hợp đồng Chế độ Chỉ đọc + tải PDF Signed URL (`FR-14`, `NFR-06`) & Biểu đồ Lịch sử chỉ số điện 12 tháng (`FR-20`) |
