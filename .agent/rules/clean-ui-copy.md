# Clean UI Copy & Inline Document Display Rule

## 1. Nguyên tắc Tối giản Văn bản Giao diện (Bắt buộc cho mọi Màn hình Frontend)
- **Không đặt chữ giải thích thừa trong dấu ngoặc đơn `(...)` trên giao diện:**
  - Tránh các nhãn dư thừa như: `(tùy chọn)`, `(tự động)`, `(12 số)`, `(VNĐ/tháng)`, `(không thể thay đổi)`, `(trang này)`, `(tối đa 5 ảnh)`, `(Liên kết bảo mật hiệu lực 15 phút)`, `(chế độ chỉ đọc)`, `(Offline)`, `(Trống / Đặt cọc)`, `(VD: A101)`...
  - Chỉ giữ dấu ngoặc khi là dữ liệu nghiệp vụ thật cần thiết (ví dụ bộ đếm ngắn trên bộ lọc nếu cần, hoặc tốt hơn nữa dùng badge/số tách riêng).
- **Không thêm dòng mô tả/giải thích nhỏ không cần thiết (`subtitle`, `CardDescription`, `DialogDescription`, ghi chú chữ nhỏ dưới tiêu đề/form):**
  - Tiêu đề trang (`<h1>`), tiêu đề thẻ (`CardTitle`), tiêu đề hộp thoại (`DialogTitle`) và nhãn trường (`label`) phải đủ rõ nghĩa để tự đứng độc lập.
  - Bỏ các dòng `<p className="text-sm text-muted-foreground">...</p>`, `<CardDescription>`, `<DialogDescription>` lặp lại ý nghĩa của tiêu đề hoặc giải thích nghiệp vụ nội bộ (khi Dialog bắt buộc có `DialogDescription` cho accessibility thì đặt `className="sr-only"`).
- **Tuyệt đối không lộ mã kỹ thuật nội bộ trên UI:**
  - Cấm tuyệt đối `FR-*`, `BR-*`, `NFR-*`, `NOTE-*`, `UC-*`, `CR-*`, tên thư viện (`Dexie.js`, `IndexedDB`, `BCrypt`, `JWT`, `DESIGN.md`) xuất hiện trên giao diện người dùng cuối.

## 2. Nguyên tắc Hiển thị Tệp PDF Trực tiếp
- Các tài liệu PDF (Hợp đồng PDF, Hóa đơn PDF) phải **tự động nhúng và hiển thị trực tiếp ngay trên màn hình** (qua `<iframe>`), không bắt người dùng bấm thêm nút mới mở modal xem.
- Thanh công cụ phía trên khung PDF chỉ giữ các nút hành động thiết yếu: **Toàn màn hình**, **Tải xuống**, **Tab mới** (và **Thay PDF** đối với Quản trị).

## 3. Tự kiểm tra Trước khi Kết thúc Mỗi Ngày
- Rà soát mọi file `.tsx` vừa tạo/chỉnh sửa để bảo đảm 0 giải thích thừa trong ngoặc, 0 dòng mô tả thừa dưới tiêu đề/modal, 0 mã kỹ thuật nội bộ trên UI.
