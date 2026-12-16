@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

rem goi bootstrap powershell de tu dong kiem tra va tai .net 10 con thieu truoc khi build/chay
if not exist "%~dp0scripts\Bootstrap.ps1" (
    echo [LOI] Khong tim thay "%~dp0scripts\Bootstrap.ps1".
    pause
    exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Bootstrap.ps1" %*
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [LOI] Khoi chay that bai ^(ma loi %ERRORLEVEL%^).
    pause
    exit /b %ERRORLEVEL%
)
