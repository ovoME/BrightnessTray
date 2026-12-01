@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%~dp0BrightnessTray.exe" (
    call "%~dp0build.bat"
    if %errorlevel% neq 0 exit /b %errorlevel%
)

"%CSC%" /nologo /target:winexe /optimize+ /win32icon:"%~dp0app.ico" /out:"%~dp0BrightnessTraySetup.exe" ^
    /reference:System.dll ^
    /reference:System.Drawing.dll ^
    /reference:System.Windows.Forms.dll ^
    /resource:"%~dp0BrightnessTray.exe",BrightnessTray.exe ^
    "%~dp0src_setup\SetupForm.cs"

if %errorlevel% neq 0 (
    echo [ERROR] Setup compilation failed.
    exit /b %errorlevel%
)

echo [OK] Built %~dp0BrightnessTraySetup.exe
dir "%~dp0BrightnessTraySetup.exe"
