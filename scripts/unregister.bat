@echo off
chcp 65001 >nul 2>&1
setlocal enabledelayedexpansion

echo.
echo ============================================================
echo   SWAddinDemo - Unregister
echo   COM Unregister -^> Registry Cleanup -^> Log Cleanup
echo ============================================================
echo.

set "DLL_PATH=%~dp0..\bin\Release\SWAddinDemo.dll"
set "REGASM=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\regasm.exe"
set "CLSID={5FBE0ABE-5E00-4726-8B8D-1B181558A93C}"
set "LOG_DIR=%ProgramData%\SWAddinDemo"

echo [1/4] Checking administrator privileges...
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo   [ERROR] Administrator privileges required.
    echo   Right-click this file and select "Run as administrator".
    echo.
    pause
    exit /b 1
)
echo   OK.
echo.

echo [2/4] Checking SolidWorks process...
tasklist /fi "imagename eq SLDWORKS.exe" 2>nul | find /i "SLDWORKS.exe" >nul
if %errorLevel% equ 0 (
    echo   [WARNING] SolidWorks is running.
    echo   Close it for a clean unregister, then press any key to continue.
    pause >nul
)
echo   OK.
echo.

echo [3/4] Unregistering COM component and removing registry keys...
if exist "%REGASM%" (
    if exist "%DLL_PATH%" (
        "%REGASM%" "%DLL_PATH%" /unregister /tlb >nul 2>&1
        echo   COM unregistered.
    ) else (
        echo   [INFO] DLL not found, cleaning registry entries directly.
    )
) else (
    echo   [WARNING] regasm.exe not found, cleaning registry entries directly.
)
reg delete "HKLM\SOFTWARE\SolidWorks\Addins\%CLSID%" /f >nul 2>&1
reg delete "HKCR\CLSID\%CLSID%" /f >nul 2>&1
reg delete "HKCR\SWAddinDemo.SwAddin" /f >nul 2>&1
echo   Registry keys removed.
echo.

echo [4/4] Cleaning up logs...
if exist "%LOG_DIR%" (
    rd /s /q "%LOG_DIR%" 2>nul
    if exist "%LOG_DIR%" (
        echo   [WARNING] Could not delete: %LOG_DIR%
    ) else (
        echo   Logs cleaned.
    )
) else (
    echo   No logs to clean.
)
echo.

echo ============================================================
echo   UNREGISTRATION COMPLETE!
echo ============================================================
echo.
echo   Restart SolidWorks. If the tab still appears:
echo   right-click toolbar ^> Customize ^> Tabs, remove "AI Plugin Demo".
echo.
pause
