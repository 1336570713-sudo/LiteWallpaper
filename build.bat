@echo off
setlocal
chcp 65001 >nul

set "SRC=%~dp0src\LiteWallpaper"
set "OUT=%~dp0release\LiteWallpaper.exe"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] .NET Framework 4.x compiler not found. Install .NET Framework 4.0+.
    pause
    exit /b 1
)

rem csc.rsp in the Framework directory already references all standard
rem .NET Framework 4.x assemblies; adding GAC paths causes CS1703 duplicates.

if not exist "%~dp0release" mkdir "%~dp0release"

rem Ship the optional LAV Filters installer next to the exe (decoder install prompt).
if exist "%~dp0tools\LAVFilters-0.83-Installer.exe" (
    if not exist "%~dp0release\LAVFilters-0.83-Installer.exe" (
        copy /y "%~dp0tools\LAVFilters-0.83-Installer.exe" "%~dp0release\" >nul
    )
)

"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu ^
    /out:"%OUT%" ^
    /win32icon:"%SRC%\Assets\app.ico" ^
    /resource:"%SRC%\Assets\app.ico",app.ico ^
    "%SRC%\Program.cs" ^
    "%SRC%\AppState.cs" ^
    "%SRC%\MainForm.cs" ^
    "%SRC%\WallpaperForm.cs" ^
    "%SRC%\DirectShow.cs" ^
    "%SRC%\DesktopHost.cs" ^
    "%SRC%\LavInstaller.cs" ^
    "%SRC%\Settings.cs" ^
    "%SRC%\TrayController.cs" ^
    "%SRC%\DesktopSwitch.cs" ^
    "%SRC%\Properties\AssemblyInfo.cs"

set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
    echo.
    echo [ERROR] Build failed, code %RC%. Please send the messages above to the developer.
    pause
    exit /b 1
)

echo.
echo [OK] Portable executable: %OUT%
for %%F in ("%OUT%") do echo     Size: %%~zF bytes
echo.
pause
