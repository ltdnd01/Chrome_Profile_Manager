@echo off
setlocal
cd /d "%~dp0"

if exist "%~dp0publish\ChromeProfileDock.exe" (
    start "" "%~dp0publish\ChromeProfileDock.exe" %*
    exit /b 0
)

if exist "%~dp0src\ChromeProfileDock\bin\Release\net8.0-windows\ChromeProfileDock.exe" (
    start "" "%~dp0src\ChromeProfileDock\bin\Release\net8.0-windows\ChromeProfileDock.exe" %*
    exit /b 0
)

echo Dang khoi chay ChromeProfileDock qua .NET SDK...
dotnet run --project "%~dp0src\ChromeProfileDock\ChromeProfileDock.csproj" -c Release -- %*
