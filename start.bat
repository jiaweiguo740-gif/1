@echo off
chcp 65001 >nul
set "ROOT=%~dp0"
echo [Star Prism 2.0] Building ^& syncing official Antigravity plugin...
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%ROOT%tools\install-plugin.ps1"
if errorlevel 1 (
    echo [ERROR] Setup failed.
    pause
    exit /b 1
)
echo [Star Prism 2.0] Launching desktop pet...
start "" wscript.exe "%ROOT%start.vbs"
echo Done! Remember to click Apply on "碎镜星穹 · Star Prism" in Antigravity Themes.
