@echo off
setlocal
cd /d "%~dp0"

rem ============================================================================
rem Chrome Profile Dock - Auto-Build Setup & Launcher
rem App Type : Windows Desktop WPF (.NET 8 x64)
rem Port Info: N/A (Desktop app, no HTTP/TCP server port;
rem            uses single-instance Mutex: Local\ChromeProfileDock_SingleInstance_v1)
rem Usage    : start.bat [--settings | --setup | --rebuild | --exit | ...]
rem Behavior : Automatically detects source changes under Source_Code\src,
rem            gracefully closes any running Dock (restoring Taskbar),
rem            rebuilds & publishes Release, launches detached, and closes CMD.
rem ============================================================================

set "SRC_DIR=%~dp0Source_Code\src"
set "CSPROJ_PATH=%~dp0Source_Code\src\ChromeProfileDock\ChromeProfileDock.csproj"
set "PUBLISH_DIR=%~dp0Source_Code\publish"
set "PUBLISH_EXE=%PUBLISH_DIR%\ChromeProfileDock.exe"
set "PUBLISH_DLL=%PUBLISH_DIR%\ChromeProfileDock.dll"

if /i "%~1"=="--exit" (
    call :graceful_stop
    exit /b 0
)

set "FORCE_BUILD=0"
if /i "%~1"=="--setup" (
    set "FORCE_BUILD=1"
    shift
) else if /i "%~1"=="--rebuild" (
    set "FORCE_BUILD=1"
    shift
)

set "NEEDS_BUILD=0"
if "%FORCE_BUILD%"=="1" (
    set "NEEDS_BUILD=1"
) else if not exist "%PUBLISH_EXE%" (
    set "NEEDS_BUILD=1"
) else if not exist "%PUBLISH_DLL%" (
    set "NEEDS_BUILD=1"
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "$outputs = @($env:PUBLISH_EXE, $env:PUBLISH_DLL, (Join-Path $env:PUBLISH_DIR 'ChromeProfileDock.Core.dll')) | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { (Get-Item -LiteralPath $_).LastWriteTimeUtc }; $builtAt = ($outputs | Measure-Object -Maximum).Maximum; $newer = Get-ChildItem -LiteralPath $env:SRC_DIR -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' -and $_.LastWriteTimeUtc -gt $builtAt } | Select-Object -First 1; if ($newer) { exit 2 } else { exit 0 }"
    if errorlevel 2 set "NEEDS_BUILD=1"
)

if "%NEEDS_BUILD%"=="0" (
    start "" "%PUBLISH_EXE%" %*
    exit /b 0
)

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [ERROR] Khong tim thay .NET SDK. Vui long cai dat .NET 8 SDK x64.
    pause
    exit /b 1
)

rem 1. Gracefully request any running Dock instance to exit and restore Chrome Taskbar buttons.
call :graceful_stop

echo [BUILD] Phat hien thay doi hoac chua co ban chay. Dang bien dich ChromeProfileDock...
dotnet build "%CSPROJ_PATH%" -c Release --nologo
if errorlevel 1 (
    echo [ERROR] dotnet build that bai.
    pause
    exit /b 1
)

rem 2. Fallback: if a legacy pre-update instance ignored the graceful exit message, stop it after build succeeds so publish can overwrite.
powershell -NoProfile -ExecutionPolicy Bypass -Command "$procs = Get-Process -Name 'ChromeProfileDock' -ErrorAction SilentlyContinue; if ($procs) { $procs | Stop-Process -Force -ErrorAction SilentlyContinue; for ($i = 0; $i -lt 30; $i++) { if (-not (Get-Process -Name 'ChromeProfileDock' -ErrorAction SilentlyContinue)) { break }; Start-Sleep -Milliseconds 100 } }"

echo [PUBLISH] Dang dong goi ban moi ra Source_Code\publish...
dotnet publish "%CSPROJ_PATH%" -c Release --no-build -o "%PUBLISH_DIR%" --nologo
if errorlevel 1 (
    echo [ERROR] dotnet publish that bai.
    pause
    exit /b 1
)

if exist "%PUBLISH_EXE%" (
    if "%FORCE_BUILD%"=="1" (
        start "" "%PUBLISH_EXE%" %1 %2 %3 %4 %5 %6 %7 %8 %9
    ) else (
        start "" "%PUBLISH_EXE%" %*
    )
    exit /b 0
)

echo [ERROR] Khong tim thay file thuc thi sau khi publish: "%PUBLISH_EXE%"
pause
exit /b 1

:graceful_stop
powershell -NoProfile -ExecutionPolicy Bypass -Command "$procs = Get-Process -Name 'ChromeProfileDock' -ErrorAction SilentlyContinue; if (-not $procs) { exit 0 }; $q = [char]34; $sig = '[DllImport(' + $q + 'user32.dll' + $q + ', CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s); [DllImport(' + $q + 'user32.dll' + $q + ', CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string w); [DllImport(' + $q + 'user32.dll' + $q + ')] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);'; Add-Type -Namespace Win32 -Name Native -MemberDefinition $sig; $msg = [Win32.Native]::RegisterWindowMessage('ChromeProfileDock_ExitApp_v1'); $hwnd = [Win32.Native]::FindWindow($null, 'Chrome Profile Dock'); if ($hwnd -ne [IntPtr]::Zero -and $msg -ne 0) { [void][Win32.Native]::PostMessage($hwnd, $msg, [IntPtr]::Zero, [IntPtr]::Zero) }; for ($i = 0; $i -lt 30; $i++) { if (-not (Get-Process -Name 'ChromeProfileDock' -ErrorAction SilentlyContinue)) { break }; Start-Sleep -Milliseconds 100 }"
exit /b 0
