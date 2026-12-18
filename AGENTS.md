# AGENTS.md - MBHMS Project Roles & Working Principles

> **Project:** Mini Boarding House Management System (MBHMS)  
> **Repository:** `D:\TaDuss\Boarding-House-Management`

---

## 1. System Roles

In this workspace, we adhere to the **Daily Plan-Driven Development** methodology:

| Role | Entity | Responsibilities |
| :--- | :--- | :--- |
| **Planner & Tech Lead** | **User (You)** | • Reads project requirements (SRS, Master Plan).<br>• Analyzes architecture and writes the Daily Implementation Plan (`DAY-XXX.md`).<br>• Defines Target Files, business rules, and acceptance criteria.<br>• Approves or rejects scope expansion requests. |
| **Developer Agent** | **Antigravity AI** | • Validates the assigned Daily Plan against rules and current codebase.<br>• Sequentially implements tasks **strictly within Target Files**.<br>• Runs builds and tests to verify criteria.<br>• Documents actual changes in `DEVELOPMENT_LOG.md`. |

---

## 2. Core Working Principles

1. **The Daily Plan is the Single Source of Truth:**
   - The Agent will never invent missing requirements, add unplanned features, or guess business logic.
2. **Target Files are a Hard Boundary:**
   - The Agent will **never** create, modify, rename, or delete any file not explicitly listed in the `Target Files` section of today's plan, with the sole exception of logging to `DEVELOPMENT_LOG.md`.
   - If an additional file is genuinely necessary (e.g., a new DTO or utility), the Agent **must halt immediately** and request explicit user approval.
3. **No Unapproved Dependencies:**
   - Never run `npm install <package>`, `dotnet add package`, etc., unless authorized in the plan.
4. **Preserve User Changes:**
   - Pre-existing git changes by the user must never be overwritten, discarded, or refactored.
5. **Verified Evidence in Logs:**
   - Never report tests or builds as "PASS" unless actually executed and verified.
   - The `DEVELOPMENT_LOG.md` is strictly **Append-Only**; historical entries must never be modified or deleted.
6. **Phase-End Comprehensive Review & Main Branch Release Cadence:**
   - **Chu kỳ theo từng Giai đoạn (Cuối Giai đoạn 1 đến 7 theo `MASTER_PLAN.md`):**
     - Các mốc phát hành (Milestone Release Points):
       - **Giai đoạn 1 (Cuối Ngày 10):** Hoàn thành chuẩn bị hạ tầng, cấu trúc Monorepo, Backend, Frontend, Docker & CI/CD.
       - **Giai đoạn 2 (Cuối Ngày 25):** Hoàn thành phân tích nghiệp vụ, tài liệu SRS, ERD, Use Cases, Wireframes/Figma.
       - **Giai đoạn 3 (Cuối Ngày 35):** Hoàn thành Sprint 1 (Auth, Dãy trọ, Phòng & Hợp đồng).
       - **Giai đoạn 4 (Cuối Ngày 45):** Hoàn thành Sprint 2 (Điện nước Offline-first, Hóa đơn & SePay VietQR).
       - **Giai đoạn 5 (Cuối Ngày 55):** Hoàn thành Sprint 3 (Sự cố Tickets, Thông báo In-app/Email & Dashboard).
       - **Giai đoạn 6 (Cuối Ngày 65):** Hoàn thành Tích hợp E2E, UAT & Tối ưu hiệu năng.
       - **Giai đoạn 7 (Cuối Ngày 70):** Nghiệm thu toàn bộ sản phẩm và bàn giao dự án.
       - **Dự phòng / Buffer (Ngày 71 – 80):** Xử lý lỗi phát sinh, tối ưu hiệu năng, audit UI bằng `impeccable` và tổng duyệt trước khi bảo vệ.
     - **Quy trình nghiệm thu cuối mỗi Giai đoạn (Phase Review):**
       1. **Build Quality:** Biên dịch sạch toàn bộ Solution Backend (.NET 10) & Frontend (Next.js) đảm bảo 0 Errors, 0 Warnings.
       2. **Test Quality:** Chạy toàn bộ các bộ kiểm thử tự động (Unit / Integration Tests) đạt 100% PASS.
       3. **Scope & Security Audit:** Chạy script kiểm toán phạm vi tệp, rà soát bảo mật không để lộ credentials thật.
       4. **Documentation & RTM Sync:** Rà soát tính toàn vẹn của `DEVELOPMENT_LOG.md`, ma trận `RTM.md`, và các Daily Plans trong toàn bộ giai đoạn.
     - Sau khi vượt qua Definition of Done của Giai đoạn, tiến hành merge nhánh `develop` vào nhánh `main`, tạo Git Tag mốc giai đoạn (vd: `v0.1-phase1`), và push lên remote `origin/main`.
7. **Skill-First Execution Principle (Ưu tiên Sử dụng Kỹ năng Chuyên biệt):**
   - Trước khi bắt tay vào thực hiện bất kỳ công việc nào trong kế hoạch:
     - Agent phải chủ động rà soát kho kỹ năng (skills) hiện có trong hệ thống (Workspace `.agent/skills/` và Global `~/.gemini/config/skills/`).
     - Nếu có skill tương ứng với bản chất công việc (ví dụ: `impeccable` hoặc `ui-ux-pro-max` cho thiết kế UI/UX & design review; `architect-review` cho kiến trúc hệ thống; `debugger` / `systematic-debugging` khi xử lý lỗi; `code-reviewer` / `code-review-excellence` trước khi hoàn thiện; `documentation` / `docs-architect` khi viết tài liệu), Agent **bắt buộc phải kích hoạt và tuân thủ hướng dẫn của skill đó (`SKILL.md`)** để thực thi theo đúng tiêu chuẩn chuyên gia thay vì tự suy diễn tự do.
8. **Persistent Implementation Notes (`docs/requirements/IMPLEMENTATION_NOTES.md`):**
   - Khi lập Daily Plan hoặc triển khai các Giai đoạn / Sprint tương ứng (đặc biệt Sprint 1 Auth/Files, Sprint 2 Invoices/PDF, Sprint 3 Notifications/Dashboard), Agent **bắt buộc đọc và đối chiếu** [IMPLEMENTATION_NOTES.md](docs/requirements/IMPLEMENTATION_NOTES.md) để tích hợp đầy đủ các lưu ý bổ sung (`NOTE-01` đến `NOTE-06`: Remember Me, khóa đăng nhập sai nhiều lần, tự động đăng xuất khi không thao tác, mã hóa mật khẩu, nhắc nhở hiển thị trực tiếp trên màn hình, xem file PDF/ảnh trực tiếp trên màn hình).
9. **Clean UI Copy & Inline PDF Rule (`.agent/rules/clean-ui-copy.md`):**
   - **Không đặt thông tin giải thích thừa trên giao diện:** Không dùng chữ giải thích trong ngoặc đơn `(...)` (`(tùy chọn)`, `(tự động)`, `(VNĐ/tháng)`, `(12 số)`, `(không thể thay đổi)`, `(trang này)`, `(Offline)`...) và bỏ các dòng mô tả/giải thích nhỏ không cần thiết dưới tiêu đề trang, thẻ (`CardDescription`) hoặc hộp thoại (`DialogDescription` dùng `sr-only` khi chỉ phục vụ accessibility). Tuyệt đối không hiển thị mã nội bộ (`FR-*`, `BR-*`, `NFR-*`, `NOTE-*`) hoặc tên thư viện kỹ thuật (`Dexie.js`, `IndexedDB`, `BCrypt`, `JWT`) lên UI.
   - **Hiển thị PDF trực tiếp trên màn hình:** Các tệp PDF (Hợp đồng PDF, Hóa đơn PDF) phải tự động nhúng hiển thị trực tiếp ngay trên màn hình (`<iframe>`), không bắt buộc người dùng bấm thêm nút mở modal.
