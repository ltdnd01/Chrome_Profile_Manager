# Chrome Profile Dock 1.3

Thanh Dock nổi cho Windows 11 x64 gom các profile Google Chrome trên màn hình. Bạn có thể kéo Dock tự do hoặc để Dock bám một trong bốn cạnh màn hình. Dock dùng `ITaskbarList` để ẩn nút cửa sổ trên Taskbar. Các cửa sổ Chrome vẫn độc lập để chia màn hình, kéo sang màn hình phụ và chuyển bằng Alt+Tab.

## Chạy ứng dụng

Máy cần .NET Desktop Runtime 8 x64 (hoặc .NET 8 SDK x64 cho lần setup đầu tiên). Nhấp đúp **`start.bat`** hoặc **`Source_Code\publish\ChromeProfileDock.exe`**. Nếu dùng bản ZIP trong `Source_Code\releases\`, giải nén cả thư mục rồi mở `ChromeProfileDock.exe`. Mỗi phiên Windows chỉ chạy một Dock (dùng Mutex nội bộ, không mở cổng HTTP/TCP server). Khi nâng cấp, thoát bản cũ từ khay hệ thống trước khi mở bản mới.

- `start.bat`: Tự động kiểm tra mã nguồn trong `Source_Code\src\`. Nếu chưa có bản chạy hoặc có code mới, script tự đóng an toàn bản Dock đang chạy (khôi phục Taskbar), tự `dotnet build` + `dotnet publish` ra `Source_Code\publish\`, mở bản mới và tự đóng cửa sổ CMD. Nếu không có thay đổi mới, app mở ngay lập tức.
- `start.bat --settings`: Mở thẳng cửa sổ Cài đặt (hoặc nhấp **⚙** trên Dock / chọn **Cài đặt** từ khay hệ thống).
- `start.bat --setup` (hoặc `--rebuild`): Buộc đóng bản cũ, biên dịch và đóng gói lại bản Release trước khi chạy.

## Kéo Dock

Giữ chuột trái trên vạch nhỏ ở đầu Dock hoặc trên một profile rồi kéo. Thả chuột để lưu màn hình và vị trí. Nhấp một lần vào profile vẫn chuyển cửa sổ như trước.

- **Giữa màn hình** — Dock xếp dọc và luôn hiện. Bạn có thể kéo qua màn hình phụ.
- **Sát mép trên hoặc dưới** — Khi khung cách mép vùng làm việc khoảng 14 px, Dock chuyển thành hàng ngang. Nếu Taskbar ở dưới, Dock nằm ngay phía trên Taskbar. Kéo về giữa màn hình để trở lại dạng dọc.
- **Sát mép trái hoặc phải** — Dock bám theo cạnh tương ứng và dùng lại tùy chọn tự ẩn. Khi Dock thu gọn, rê chuột để mở rồi kéo.

Bạn cũng có thể chọn **Mép dưới** trong **Cài đặt → Vị trí Dock** hoặc **Sát mép dưới (Bottom)** trong menu khay hệ thống. Chọn **Tự do** để trở về vị trí tự do đã lưu.

## Thu nhỏ và đổi nền

Trong **Cài đặt → 2. Hiển thị & Tự ẩn**, thay đổi có hiệu lực ngay và được lưu tự động.

| Tùy chọn | Cách dùng |
| --- | --- |
| Kích thước biểu tượng | Chọn 18, 24, 34, 42 hoặc 50 px. Mặc định cho cấu hình mới là 24 px. |
| Rộng tối đa | Mép trên và dưới dùng chung giới hạn từ 192 đến 2400 px. Hai cạnh bên và chế độ tự do dùng mức riêng từ 48 đến 200 px. Dùng phím mũi tên trên thanh trượt để chỉnh từng px. |
| Độ trong suốt nền | 0% là nền đặc. Ở 100%, nền giữ mức màu 1/255 để Windows nhận chuột giữa các biểu tượng. Chữ và biểu tượng giữ nguyên độ đậm. |
| Màu nền | Nhấn **Chọn màu…**, chọn màu hoặc nhập RGB rồi bấm **OK**. **Mặc định** trả màu về `#171A20`. |

Kích thước tính theo px ở mức hiển thị Windows 100% và thay đổi theo DPI của màn hình. Nếu thiếu chỗ, Dock rút gọn tên, sau đó chỉ hiện biểu tượng và tự thu nhỏ biểu tượng khi cần. Rê chuột để xem tên đầy đủ. Dùng con lăn để cuộn khi danh sách dài. Các nút ghim, tạm dừng và cài đặt sẽ xếp dọc trên Dock hẹp.

Cấu hình lưu ở `data/settings.json` tại thư mục gốc dự án hoặc bên cạnh ứng dụng khi dùng bản ZIP. Bản nâng cấp đọc được cấu hình cũ.

## Quản lý cửa sổ và Taskbar

- Trong mục **Vị trí Dock**, chọn màn hình và cạnh bám. Bật **Tự thu gọn** để chỉ giữ dải kích hoạt ở mép khi chuột rời Dock.
- Dock đọc tên và biểu tượng từ dữ liệu Chrome. Các profile đang mở vẫn xuất hiện dù bạn đã bỏ chọn trong danh sách.
- Trong **Cài đặt → 4. Thứ tự & Profile hiển thị trên Dock**, bạn có thể kéo thả, bấm **▲ / ▼**, chọn **Sắp xếp A–Z** hoặc **Mặc định** để sắp xếp thứ tự hiển thị (hoặc chuột phải vào profile trên Dock để di chuyển nhanh sang trái/phải hoặc lên/xuống). Thứ tự được lưu tự động vào `data/settings.json`.
- Theo mặc định, Dock giữ nút của ứng dụng web độc lập (PWA). Các shortcut đã ghim vào Taskbar vẫn còn. Bạn có thể bỏ ghim thủ công nếu muốn.
- Chọn **Khôi phục tất cả lên Taskbar ngay** hoặc **Thoát** ở khay hệ thống để trả lại các nút Chrome. Nên dùng **Thoát** để ứng dụng có dịp khôi phục các nút trước khi dừng.

## Biên dịch và kiểm thử

Dùng .NET SDK hỗ trợ .NET 8 trên Windows.

| Câu lệnh | Mô tả |
| :--- | :--- |
| `dotnet build Source_Code/ChromeProfileDock.sln -c Release` | Biên dịch toàn bộ solution ở chế độ Release |
| `dotnet test Source_Code/ChromeProfileDock.sln -c Release --nologo` | Chạy toàn bộ bộ kiểm thử tự động (`xUnit`) |
| `dotnet run --project Source_Code/src/ChromeProfileDock/ChromeProfileDock.csproj -c Release` | Chạy trực tiếp từ mã nguồn |
| `dotnet publish Source_Code/src/ChromeProfileDock/ChromeProfileDock.csproj -c Release -o Source_Code/publish` | Đóng gói bản chạy ra thư mục `Source_Code/publish/` |

---

## Thao tác chuột trên thanh Dock

| Thao tác | Hành vi |
| :--- | :--- |
| **Chuột trái** (Profile đang đóng) | Mở cửa sổ Chrome đúng profile đó |
| **Chuột trái** (Profile có 1 cửa sổ) | Đưa cửa sổ đó lên trước mặt (hoặc thu nhỏ nếu đang active) |
| **Chuột trái** (Profile có 2+ cửa sổ) | Xoay vòng lần lượt qua các cửa sổ đang mở của profile đó |
| **Chuột giữa** (Nhấp con lăn) | Luôn mở thêm một cửa sổ mới cho profile đó (`--new-window`) |
| **Chuột phải** vào một Profile | Mở danh sách tiêu đề từng cửa sổ để chọn chính xác, thu nhỏ tất cả, di chuyển thứ tự trái/phải (hoặc lên/xuống), hoặc ẩn bớt profile ít dùng khỏi Dock |
| **Biểu tượng ở System Tray** (Góc phải dưới) | Nhấp trái/đúp để hiện Dock; chuột phải để đổi nhanh cạnh bám, mở Cài đặt, khôi phục Taskbar hoặc Thoát |

---

## Cấu trúc dự án

- `.common/`: Knowledge chung được commit lên Git (`user_request.md`, `history/`).
- `External/`: Tài liệu, kịch bản kiểm thử và review nội bộ (được bỏ qua trong `.gitignore`).
- `Source_Code/`:
  - `Source_Code/ChromeProfileDock.sln`: File solution chính.
  - `Source_Code/src/ChromeProfileDock.Core/`: Lõi nghiệp vụ thuần (đọc `Local State` không khóa file, khớp `HWND` qua `PKEY_AppUserModel_*`, lọc PWA, tính toán tọa độ bám cạnh đa màn hình, điều phối trạng thái ẩn/khôi phục Taskbar, lưu cấu hình JSON cục bộ tại `data/settings.json`).
  - `Source_Code/src/ChromeProfileDock/`: Ứng dụng giao diện `WPF` (`PerMonitorV2` DPI) + tầng `Win32 / COM Interop` (`ITaskbarList`, `SHGetPropertyStoreForWindow`, `SetWinEventHook`) + `SystemTrayService`.
  - `Source_Code/tests/ChromeProfileDock.Tests/`: Bộ kiểm thử đơn vị và tích hợp (`xUnit`).
  - `Source_Code/docs/decisions/ADR-001-win32-taskbar-and-profile-mapping.md`: Hồ sơ quyết định kiến trúc giải thích lý do lựa chọn `ITaskbarList` và `SHGetPropertyStoreForWindow`.
  - `Source_Code/releases/`: Các bản đóng gói ZIP đã phát hành.
- `AGENTS.md` / `CLAUDE.md`: Quy chuẩn làm việc cho AI Agent.
- `start.bat`: Script setup và khởi chạy ứng dụng.
