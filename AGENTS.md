# AGENTS.md — Hướng dẫn cho AI Agent

Tài liệu này mô tả cấu trúc dự án, quy tắc làm việc và lệnh chuẩn dành cho các AI Agent khi làm việc với **Chrome Profile Dock** (Windows 11 x64, `.NET 8` WPF Desktop App).

## 1. Cấu trúc thư mục

```text
root/
├── .common/                    # Commit lên Git làm knowledge chung
│   ├── user_request.md         # Lưu ngày, tên phiên chat (kèm ID) và trạng thái [x]/[ ] từng yêu cầu
│   └── history/                # yyyy-MM-dd-<tom-tat-thought-bang-tieng-anh>.md
├── External/                   # Đã ignore trong .gitignore (chỉ dùng nội bộ)
│   ├── .important/
│   │   ├── user_request.md
│   │   └── history/
│   ├── Documents/
│   │   └── Requirements/
│   ├── Test/
│   │   ├── Test Cases/
│   │   └── Playwright Test/
│   └── Review/
├── Source_Code/                # Toàn bộ mã nguồn, test, tài liệu kỹ thuật
│   ├── ChromeProfileDock.sln
│   ├── src/
│   │   ├── ChromeProfileDock.Core/   # Lõi nghiệp vụ thuần (.NET 8)
│   │   └── ChromeProfileDock/        # Ứng dụng WPF + Win32/COM Interop
│   ├── tests/
│   │   └── ChromeProfileDock.Tests/  # Kiểm thử xUnit
│   ├── docs/
│   │   └── decisions/                # Hồ sơ quyết định kiến trúc (ADR)
│   └── releases/                     # Gói bản phát hành (.zip)
├── AGENTS.md
├── CLAUDE.md
├── .gitignore
├── README.md
└── start.bat                   # Setup lần đầu & khởi chạy app (tự đóng cửa sổ CMD)
```

> **Lưu ý về Server / Port:** Đây là ứng dụng **Windows Desktop WPF thuần** (không có backend server riêng và không mở cổng HTTP/TCP), nên không sử dụng `start_server.bat`. Ứng dụng dùng single-instance Mutex `Local\ChromeProfileDock_SingleInstance_v1`.

## 2. Quy tắc ghi nhận Knowledge & Tài liệu

- **`.common/` (Commit lên Git):**
  - Cập nhật `.common/user_request.md` với ngày tháng năm (`yyyy-MM-dd`), tên phiên chat (kèm ID) và đánh dấu `[x]` cho yêu cầu đã hoàn thành.
  - Ghi tóm tắt tư duy ngắn gọn (input và lý do dẫn đến output) vào `.common/history/yyyy-MM-dd-<brief-summary-in-english>.md`.
- **`External/` (Gitignored — nội bộ):**
  - Lưu tài liệu yêu cầu, test case, kết quả review và ghi chú nội bộ tại `External/`. Tuyệt đối không gỡ `External/` khỏi `.gitignore`.

## 3. Lệnh biên dịch, kiểm thử và khởi chạy

```powershell
# Biên dịch Release
dotnet build Source_Code/ChromeProfileDock.sln -c Release

# Chạy toàn bộ kiểm thử đơn vị (xUnit)
dotnet test Source_Code/ChromeProfileDock.sln -c Release --nologo

# Đóng gói bản chạy ra Source_Code/publish
dotnet publish Source_Code/src/ChromeProfileDock/ChromeProfileDock.csproj -c Release -o Source_Code/publish

# Chạy ứng dụng (tự setup nếu chưa build, xong tự tắt tab CMD)
.\start.bat
.\start.bat --settings
.\start.bat --setup
```

## 4. Ràng buộc kỹ thuật quan trọng

- **Cảnh báo biên dịch:** Cả 3 project đều bật `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`; mọi thay đổi phải build sạch không cảnh báo.
- **Kiến trúc Win32 / COM:** Tham khảo `Source_Code/docs/decisions/ADR-001-win32-taskbar-and-profile-mapping.md`. Luôn ẩn/khôi phục Taskbar qua `ITaskbarList` (không dùng `WS_EX_TOOLWINDOW`) và luôn khôi phục cửa sổ Chrome khi thoát ứng dụng.
- **Đọc dữ liệu Chrome:** Luôn mở `Local State` ở chế độ chỉ đọc, không khóa file (`FileShare.ReadWrite | FileShare.Delete`).
- **Lưu cấu hình `settings.json`:** `JsonDockSettingsStore.ResolveUnifiedSettingsFilePath` neo tệp cấu hình ở `<repo_root>/data/settings.json` khi chạy trong repo (`bin/` hoặc `publish/`) và tự động fallback sang `<AppContext.BaseDirectory>/data/settings.json` khi chạy bản portable.
