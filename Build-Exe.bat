@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

rem dong goi 1 file WplacePainter.exe doc lap (khong can cai .net tren may nhan) vao thu muc publish\
if not exist "%~dp0scripts\Bootstrap.ps1" (
    echo [LOI] Khong tim thay "%~dp0scripts\Bootstrap.ps1".
    pause
    exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Bootstrap.ps1" --publish-exe %*
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [LOI] Dong goi that bai ^(ma loi %ERRORLEVEL%^).
    pause
    exit /b %ERRORLEVEL%
)

if /i "%~1"=="--no-pause" exit /b 0
echo.
echo Bam phim bat ky de dong...
pause >nul
