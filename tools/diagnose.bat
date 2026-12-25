@echo off
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0diagnose.ps1"
echo.
echo Report saved here: LiteWallpaper-diag.txt
echo Please send that file back.
pause
