@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo [ERROR] csc.exe not found at %CSC%
    exit /b 1
)

"%CSC%" /nologo /target:winexe /optimize+ /win32icon:"%~dp0app.ico" /out:"%~dp0BrightnessTray.exe" ^
    /reference:System.dll ^
    /reference:System.Drawing.dll ^
    /reference:System.Windows.Forms.dll ^
    /reference:System.Management.dll ^
    "%~dp0src\*.cs"

if %errorlevel% neq 0 (
    echo [ERROR] Compilation failed.
    exit /b %errorlevel%
)

echo [OK] Built %~dp0BrightnessTray.exe
dir "%~dp0BrightnessTray.exe"
