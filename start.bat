@echo off
setlocal
cd /d "%~dp0"

rem ============================================================================
rem Chrome Profile Dock - Project Setup & Launcher
rem App Type : Windows Desktop WPF (.NET 8 x64)
rem Port Info: N/A (Desktop app, no HTTP/TCP server port;
rem            uses single-instance Mutex: Local\ChromeProfileDock_SingleInstance_v1)
rem Usage    : start.bat [--settings | --setup | ...]
rem ============================================================================

set "SLN_PATH=%~dp0Source_Code\ChromeProfileDock.sln"
set "CSPROJ_PATH=%~dp0Source_Code\src\ChromeProfileDock\ChromeProfileDock.csproj"
set "PUBLISH_DIR=%~dp0Source_Code\publish"
set "PUBLISH_EXE=%PUBLISH_DIR%\ChromeProfileDock.exe"
set "BUILD_EXE=%~dp0Source_Code\src\ChromeProfileDock\bin\Release\net8.0-windows\ChromeProfileDock.exe"

set "FORCE_SETUP=0"
if /i "%~1"=="--setup" (
    set "FORCE_SETUP=1"
    shift
)

if "%FORCE_SETUP%"=="0" (
    if exist "%PUBLISH_EXE%" (
        start "" "%PUBLISH_EXE%" %*
        exit /b 0
    )
    if exist "%BUILD_EXE%" (
        start "" "%BUILD_EXE%" %*
        exit /b 0
    )
)

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [ERROR] Khong tim thay .NET SDK / Runtime. Vui long cai dat .NET 8 SDK x64.
    pause
    exit /b 1
)

echo [SETUP] Dang khoi phuc goi va dong goi ChromeProfileDock...
dotnet restore "%SLN_PATH%" --nologo
if errorlevel 1 (
    echo [ERROR] dotnet restore that bai.
    pause
    exit /b 1
)

dotnet publish "%CSPROJ_PATH%" -c Release -o "%PUBLISH_DIR%" --nologo
if errorlevel 1 (
    echo [ERROR] dotnet publish that bai.
    pause
    exit /b 1
)

if exist "%PUBLISH_EXE%" (
    if "%FORCE_SETUP%"=="1" (
        start "" "%PUBLISH_EXE%" %1 %2 %3 %4 %5 %6 %7 %8 %9
    ) else (
        start "" "%PUBLISH_EXE%" %*
    )
    exit /b 0
)

echo [ERROR] Khong tim thay file thuc thi sau khi publish: "%PUBLISH_EXE%"
pause
exit /b 1
