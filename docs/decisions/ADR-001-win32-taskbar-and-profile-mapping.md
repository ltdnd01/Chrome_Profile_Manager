# ADR-001: Cơ chế tách cửa sổ Chrome khỏi Taskbar và ánh xạ Profile trên Windows 11

## Trạng thái (Status)
Accepted

## Ngày (Date)
2026-12-26

## Bối cảnh (Context)
Người dùng làm việc đồng thời với hơn 10 profile Google Chrome trên Windows 11. Mặc định, mỗi profile Chrome tạo một biểu tượng riêng biệt trên thanh Taskbar khiến Taskbar bị quá tải. Người dùng cần một công cụ gom các profile Chrome vào một thanh **Dock nổi bám mép màn hình (Trên / Trái / Phải)** và ẩn các nút cửa sổ Chrome lẻ dưới Taskbar, với ràng buộc bắt buộc:
1. Vẫn mở và hiển thị song song nhiều cửa sổ Chrome cùng lúc trên màn hình chính và màn hình phụ.
2. Giữ nguyên khả năng chia màn hình (`Win + Mũi tên` / Snap Layouts) và chuyển đổi cửa sổ bằng `Alt+Tab`.
3. Không làm mất hoặc khóa dữ liệu phiên làm việc của Chrome, và không ẩn nhầm các ứng dụng khác hoặc các Web App độc lập (PWA như ChatGPT).

## Quyết định (Decision)

1. **Quản lý hiển thị Taskbar bằng giao diện COM `ITaskbarList` (`CLSID_TaskbarList`):**
   - Sử dụng `ITaskbarList::DeleteTab(HWND)` để gỡ nút cửa sổ Chrome khỏi thanh Taskbar Windows 11 mà không thay đổi kiểu cửa sổ mở rộng (`GWL_EXSTYLE`).
   - Sử dụng `ITaskbarList::AddTab(HWND)` để khôi phục ngay lập tức toàn bộ cửa sổ Chrome về lại thanh Taskbar khi người dùng tạm dừng chế độ ẩn hoặc thoát công cụ.
   - Lắng nghe thông điệp hệ thống `RegisterWindowMessage("TaskbarCreated")` để tự động khởi tạo lại COM và đồng bộ lại trạng thái khi `explorer.exe` khởi động lại.

2. **Ánh xạ `HWND` sang thư mục Profile qua `SHGetPropertyStoreForWindow` kết hợp `Local State`:**
   - Đọc danh sách toàn bộ profile đã cấu hình (tên, màu, ảnh đại diện) ở chế độ chỉ đọc không khóa file (`FileShare.ReadWrite | FileShare.Delete`) từ `%LOCALAPPDATA%\Google\Chrome\User Data\Local State` và `Google Profile.ico`.
   - Trên mỗi cửa sổ top-level `Chrome_WidgetWin_1` thuộc tiến trình `chrome.exe`, truy vấn `IPropertyStore` của cửa sổ qua `SHGetPropertyStoreForWindow` để đọc:
     - `PKEY_AppUserModel_RelaunchCommand` (`--profile-directory="..."`) — nguồn chính xác tuyệt đối để lấy tên thư mục profile.
     - `PKEY_AppUserModel_RelaunchIconResource` (`...\<ProfileDir>\Google Profile.ico,0`) — nguồn dự phòng thứ hai.
     - `PKEY_AppUserModel_ID` (`Chrome.UserData.<SanitizedProfile>` hoặc `Chrome`) — nguồn dự phòng thứ ba và dùng để phát hiện PWA độc lập (`Chrome._crx_...`).

3. **Xây dựng bằng `.NET 8` (WPF + C# Win32 P/Invoke):**
   - Sử dụng runtime `.NET WindowsDesktop` có sẵn trên Windows 11 của máy người dùng, không cần cài đặt thêm Electron hay thư viện bên thứ ba nặng nề, hỗ trợ DPI đa màn hình (`PerMonitorV2`) và cửa sổ trong suốt bám cạnh mượt mà.

## Các phương án thay thế đã cân nhắc (Alternatives Considered)

### Phương án A: Gắn cờ `WS_EX_TOOLWINDOW` (và gỡ `WS_EX_APPWINDOW`) lên cửa sổ Chrome
- **Ưu điểm:** Tự động ẩn cửa sổ khỏi Taskbar bằng Window Style.
- **Nhược điểm:** Windows 11 loại bỏ hoàn toàn mọi cửa sổ `WS_EX_TOOLWINDOW` khỏi danh sách **`Alt+Tab`** và làm thay đổi giao diện khung tiêu đề/hành vi Snap của cửa sổ.
- **Lý do loại bỏ:** Vi phạm trực tiếp ràng buộc cốt lõi của người dùng là vẫn phải dùng `Alt+Tab` và chia màn hình bình thường.

### Phương án B: Dùng `SetParent` nhúng tất cả cửa sổ Chrome vào một cửa sổ khung chứa Tab
- **Ưu điểm:** Gom tất cả vào chung 1 cửa sổ vật lý.
- **Nhược điểm:** Phá vỡ kiến trúc GPU compositing (`DirectComposition`), tỷ lệ DPI đa màn hình, menu chuột phải/popup extension của Chromium, và không cho phép kéo từng profile sang hai màn hình độc lập.
- **Lý do loại bỏ:** Gây lỗi hiển thị nghiêm trọng trên Chromium hiện đại và không cho phép mở song song trên nhiều màn hình.

### Phương án C: Xác định profile của cửa sổ Chrome dựa trên `PID` và tham số dòng lệnh tiến trình
- **Ưu điểm:** Cách làm phổ biến với các ứng dụng thông thường.
- **Nhược điểm:** Google Chrome gom tất cả các cửa sổ thuộc mọi profile dưới **cùng một tiến trình trình duyệt chính (`PID` duy nhất)**. Kiểm tra thực nghiệm trên máy cho thấy cả 10 cửa sổ Chrome đang mở đều mang cùng một `PID`.
- **Lý do loại bỏ:** Hoàn toàn không thể phân biệt các profile đang chạy nếu dựa vào `PID`.

## Hệ quả (Consequences)
- **Tích cực:** Các cửa sổ Chrome hoạt động nguyên bản 100% (Snap, đa màn hình, `Alt+Tab`, GPU, thông báo), Taskbar được giải phóng hoàn toàn khỏi các nút Chrome lẻ, và các PWA như ChatGPT vẫn giữ nguyên biểu tượng riêng trên Taskbar.
- **Lưu ý vận hành:** Với các biểu tượng profile Chrome mà người dùng từng chủ động **ghim cứng (Pin to taskbar)** vào Windows 11, Windows chặn phần mềm bên thứ ba tự động gỡ ghim ngầm. Người dùng chỉ cần nhấp chuột phải chọn *Unpin from taskbar* một lần duy nhất cho các shortcut ghim cũ và mở trực tiếp mọi profile từ thanh Dock mới.
