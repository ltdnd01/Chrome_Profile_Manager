# User Request Log (Shared Project Knowledge)

> Lưu ngày tháng năm, tên phiên chat (kèm ID) và danh sách các yêu cầu trong phiên chat đó. Yêu cầu đã hoàn thành đánh dấu `[x]`.

## 2026-12-26 — Restructure Project Directory (`5d4577e7-e777-49cf-b1a0-ab8f92a8d50e`)

- [x] Tái cấu trúc thư mục dự án theo sơ đồ chuẩn:
  - `.common/` (commit lên Git làm knowledge chung: `user_request.md`, `history/`).
  - `External/` (ignore trong `.gitignore`, sử dụng nội bộ: `.important/`, `Documents/Requirements/`, `Test/Test Cases/`, `Test/Playwright Test/`, `Review/`).
  - `Source_Code/` (tổ chức toàn bộ mã nguồn `.NET`, kiểm thử, tài liệu kiến trúc và gói phát hành).
  - Các file chuẩn ở thư mục gốc: `AGENTS.md`, `CLAUDE.md`, `.gitignore`, `README.md`, `start.bat` (không tạo `start_server.bat` do dự án là ứng dụng WPF Desktop thuần, không có server riêng).

## 2026-12-27 — Push Code to GitHub (`5d4577e7-e777-49cf-b1a0-ab8f92a8d50e`)

- [x] Cấu hình remote `origin` (`https://github.com/ltdnd01/Chrome_Profile_Manager.git`) và commit toàn bộ thay đổi cấu trúc mới.
- [ ] Chạy `git push -u origin HEAD:refs/heads/main` (bị chặn bởi rule `git push` trong môi trường agent, cần người dùng thực thi trực tiếp).
- [x] Khi thanh Dock ở trạng thái nằm ngang (`Top` / `Bottom`), chuyển vạch trạng thái đang chạy/đang chọn từ cạnh trái sang nằm ngang ở dưới chân mỗi profile và cập nhật chiều cao layout tương ứng.
- [x] Cho phép sắp xếp thứ tự các profile (lưu trong `DockSettings.ProfileOrder`, hỗ trợ kéo thả / nút ▲▼ / Sắp xếp A–Z / Mặc định trong `SettingsWindow` và di chuyển nhanh trên menu chuột phải của Dock).
- [x] Nâng cấp `start.bat` tự phát hiện mã nguồn mới, tự đóng an toàn bản Dock cũ (qua thông điệp `ChromeProfileDock_ExitApp_v1` / `--exit`), tự build + publish lại và khởi chạy bản mới.
