# CLAUDE.md

Hướng dẫn làm việc trong dự án **Chrome Profile Dock** (Windows 11 x64, `.NET 8` WPF Desktop App). Đồng bộ chuẩn với [AGENTS.md](./AGENTS.md).

## Cấu trúc thư mục chính

- `.common/`: Knowledge chung (commit lên Git) gồm `user_request.md` và `history/yyyy-MM-dd-<brief-thought-in-english>.md`.
- `External/`: Tài liệu nội bộ (gitignored) gồm `.important/`, `Documents/Requirements/`, `Test/Test Cases/`, `Test/Playwright Test/`, `Review/`.
- `Source_Code/`: Mã nguồn `.NET 8` (`ChromeProfileDock.sln`, `src/ChromeProfileDock.Core/`, `src/ChromeProfileDock/`, `tests/ChromeProfileDock.Tests/`, `docs/decisions/`, `releases/`).
- `start.bat`: Tự động setup (`dotnet restore` + `dotnet publish`) nếu chưa có bản chạy, sau đó khởi chạy `ChromeProfileDock.exe` tách tiến trình và đóng ngay cửa sổ CMD. Dự án không có server/port riêng nên không cần `start_server.bat`.

## Lệnh nhanh

```powershell
dotnet build Source_Code/ChromeProfileDock.sln -c Release
dotnet test Source_Code/ChromeProfileDock.sln -c Release --nologo
dotnet publish Source_Code/src/ChromeProfileDock/ChromeProfileDock.csproj -c Release -o Source_Code/publish
```

## Quy ước bắt buộc

1. Tuân thủ `TreatWarningsAsErrors=true` và chạy đủ `dotnet test` sau mọi thay đổi trong `Source_Code/`.
2. Tham khảo `Source_Code/docs/decisions/ADR-001-win32-taskbar-and-profile-mapping.md` trước khi sửa phần Win32/COM Interop (`ITaskbarList`, `SHGetPropertyStoreForWindow`, `SetWinEventHook`).
3. Không commit `External/`, `.important/`, `data/`, `bin/`, `obj/`, `publish/`.
4. Ghi nhận yêu cầu đã xử lý và tóm tắt reasoning vào `.common/user_request.md` và `.common/history/` cho các thay đổi dùng chung.
