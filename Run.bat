@echo off
cd /d "%~dp0"
dotnet build -c Release --nologo -v q
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [LOI] Build that bai. Hay kiem tra da cai .NET 10 SDK hoac dong app cu truoc khi chay.
    pause
    exit /b 1
)
start "" "%~dp0bin\Release\net10.0-windows\WplacePainter.exe"
