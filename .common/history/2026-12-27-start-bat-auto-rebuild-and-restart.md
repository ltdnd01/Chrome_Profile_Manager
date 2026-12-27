# 2026-12-27 — Auto-Rebuild & Graceful Restart in start.bat

## Input Summary
- User asked for `start.bat` to automatically rebuild when code changes, close any running Dock instance cleanly, and launch the newly built version.

## Reasoning & Key Decisions
1. **Graceful Exit IPC (`ChromeProfileDock_ExitApp_v1` & `--exit`):** Added a registered Win32 window message `ChromeProfileDock_ExitApp_v1` handled in `DockWindow.WndProc` (dispatched via `Dispatcher.BeginInvoke` to `RequestGracefulShutdown()` so `SafeCleanup()` restores all hidden Chrome windows onto the Windows Taskbar cleanly before exiting) and a `--exit` CLI option in `App.OnStartup`.
2. **Accurate Staleness Detection (`start.bat`):** Compare the latest `LastWriteTimeUtc` across `Source_Code\src` (excluding `bin\` and `obj\`) against the maximum `LastWriteTimeUtc` of the published artifacts (`ChromeProfileDock.exe`, `ChromeProfileDock.dll`, `ChromeProfileDock.Core.dll`) because incremental .NET publishes update `.dll` even when the native `.exe` apphost timestamp stays unchanged.
3. **Safe Restart Flow:** When rebuild is required (or `--setup` / `--rebuild` is passed), `start.bat` first sends `ChromeProfileDock_ExitApp_v1` and waits up to 3s for graceful exit, runs `dotnet build`, falls back to stopping any pre-update legacy process that ignored the message only after build succeeds, runs `dotnet publish --no-build`, launches the new exe detached (`start ""`), and exits immediately so no CMD window stays open.

## Output Result
- Double-clicking `start.bat` launches instantly when code is unchanged, and automatically stops the old Dock, rebuilds, publishes, and starts the new Dock whenever source files change.
