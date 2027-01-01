# Checklist Tiền Kỳ, Kỹ Thuật Quay & Xuất Bản Video Demo MBHMS

> **Mục tiêu:** Quay một bản Video Demo **sắc nét (`1080p`), âm thanh sạch, `<= 5 phút` (`04:30 – 04:50`)**, không lộ thông tin cá nhân/bí mật và sẵn sàng đính kèm hồ sơ bàn giao Ngày 70.

---

## 1. Chuẩn Bị Tiền Kỳ (15 Phút Trước Khi Bấm Record)

### 1.1. Kiểm tra & Đánh thức Hệ thống (1 lệnh duy nhất)
Chạy script tiền kỳ để đánh thức Render Cloud, kiểm tra Vercel `200 OK` và xác nhận sẵn sàng dữ liệu demo 64 phòng:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/demo-rehearsal-prep.ps1
```

*(Nếu quay trên môi trường Local, truyền thêm tham số `-ApiBaseUrl "http://localhost:5143" -FrontendUrl "http://localhost:3000"`.)*

### 1.2. Chuẩn bị sẵn 3 Cửa sổ / Profile Trình duyệt (Tránh mất thời gian đăng nhập khi đang quay)
| Cửa sổ / Profile | Kích thước | Tài khoản đăng nhập sẵn | Trang mở sẵn |
| :--- | :---: | :--- | :--- |
| **Cửa sổ 1 — Guest & Owner** | Desktop `1920×1080` (Zoom `110%`) | Tab 1: Guest (ẩn danh `/rooms`)<br/>Tab 2: `lan.owner@mbhms.vn` / `Owner@2026!`<br/>Tab 3: `README.md` GitHub + Swagger `/swagger` | Tab 1: `/rooms`<br/>Tab 2: `/dashboard` |
| **Cửa sổ 2 — Manager Dãy A** | Desktop `1920×1080` (Profile riêng) | `bao.manager@mbhms.vn` / `Demo@2026!` | `/electricity` (mở sẵn DevTools -> tab Network để bật/tắt `Offline` 1 click) |
| **Cửa sổ 3 — Tenant Mobile** | DevTools Responsive **`390×844`** | `anh.a102@sv.vn` / `Demo@2026!` | `/portal` (có sẵn hóa đơn `HD202612A102` chờ thanh toán SePay VietQR) |

### 1.3. Vệ sinh Màn hình & Bảo mật
- [ ] Bật chế độ **Do Not Disturb / Focus Assist** trên Windows để chặn pop-up Zalo, Messenger, Email khi đang quay.
- [ ] Ẩn thanh Bookmarks trình duyệt (`Ctrl + Shift + B`) và đóng toàn bộ tab không liên quan.
- [ ] Tuyệt đối **không mở** file `.env`, bảng điều khiển Render/Supabase có lộ Service Role Key, JWT Secret hoặc Webhook Secret trong khung hình quay.

---

## 2. Thông Số Kỹ Thuật Quay & Thu Âm (OBS Studio / Loom)

| Thông số | Khuyến nghị chuẩn | Lý do |
| :--- | :--- | :--- |
| **Độ phân giải (Canvas & Output)** | `1920 × 1080` (Full HD `16:9`) | Đọc rõ chữ bảng số liệu, mã hóa đơn và QR Code khi giảng viên xem toàn màn hình |
| **Tốc độ khung hình (FPS)** | `30 fps` hoặc `60 fps` | Mượt mà khi mở Accordion Sidebar & chuyển tab `[Sơ đồ \| Danh sách]` |
| **Định dạng xuất** | `MP4` (`H.264 / AAC`) | Tương thích mọi trình duyệt, YouTube và Google Drive |
| **Thu âm giọng nói** | Micro gần miệng (`15–20 cm`), bật bộ lọc **Noise Suppression (RNNoise)** trong OBS | Giọng rõ, không lẫn tiếng quạt laptop hay tiếng gõ phím |
| **Zoom trình duyệt** | `110%` (Desktop) | Chữ và biểu đồ Recharts sắc nét ngay cả khi xem video ở khung nhỏ |

---

## 3. Quy Trình Dựng & Kiểm Duyệt Hậu Kỳ (CapCut / OBS)

- [ ] **Cắt khoảng trống (`dead air`):** Loại bỏ mọi đoạn chờ tải trang > `1.5s`, đoạn ngập ngừng hoặc thao tác chuột thừa.
- [ ] **Thêm chữ nổi ngắn (Callouts) ở 6 mốc chuyển cảnh:** dùng font sans-serif rõ dấu tiếng Việt (`Be Vietnam Pro` / `Inter`), nền tối mờ gọn gàng ở góc dưới trái, không che nội dung UI.
- [ ] **Kiểm tra tổng thời lượng:** khóa cứng **`<= 05:00`** (lý tưởng `04:30 – 04:50`).
- [ ] **Nghe lại toàn bộ video 1 lần từ đầu tới cuối:** đảm bảo âm lượng ổn định, không rè tiếng, không bị lộ thông tin nhạy cảm.

---

## 4. Quy Cách Lưu Trữ & Xuất Bản (Bàn giao Ngày 70)

> **Lưu ý Git:** Không commit tệp `.mp4` dung lượng lớn vào GitHub repository.

1. Tải video bản cuối (`MBHMS_v1.0_Demo_Video.mp4`) lên **YouTube (chế độ Unlisted — Không công khai)** hoặc **Google Drive (quyền Anyone with the link — Viewer)**.
2. Kiểm tra link mở được trong trình duyệt ẩn danh (không yêu cầu đăng nhập).
3. Gắn đường dẫn Video Demo chính thức vào:
   - Mục **Live Public Demo** ở đầu [README.md](../../README.md) (trong gói bàn giao Ngày 70).
   - Slide thuyết trình bảo vệ (Ngày 69).
   - Biên bản Bàn giao Sản phẩm cuối kỳ (Ngày 70).
