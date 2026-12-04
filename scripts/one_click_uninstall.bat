@echo off
chcp 65001 >nul 2>&1
setlocal enabledelayedexpansion

echo.
echo ============================================================
echo   SolidWorks Add-in - One-Click Uninstall
echo ============================================================
echo.

set "DLL_PATH=%~dp0..\bin\Release\SWAddinDemo.dll"
set "REGASM=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\regasm.exe"
set "LOG_DIR=%ProgramData%\SWAddinDemo"

echo [0/4] Checking admin privileges...
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo   [ERROR] Requires Administrator!
    echo   Right-click and select Run as Administrator.
    echo.
    pause
    exit /b 1
)
echo   OK.
echo.

echo [1/4] Checking SolidWorks...
tasklist /fi "imagename eq SLDWORKS.exe" 2>nul | find /i "SLDWORKS.exe" >nul
if %errorLevel% equ 0 (
    echo   [WARNING] SolidWorks is running.
    echo   Please close SolidWorks first for clean uninstall.
    echo.
    set /p "CLOSE=Continue anyway? (Y/N): "
    if /i "!CLOSE!" neq "Y" (
        echo   Cancelled.
        pause
        exit /b 0
    )
)

echo [2/4] Unregistering COM component...
if exist "%REGASM%" (
    if exist "%DLL_PATH%" (
        "%REGASM%" "%DLL_PATH%" /unregister /tlb >nul 2>&1
        echo   COM unregistered.
    ) else (
        echo   [WARNING] DLL not found, skipping unregistration.
    )
) else (
    echo   [WARNING] regasm.exe not found.
)
echo.

echo [3/4] Removing SolidWorks Add-ins registry key...
reg delete "HKLM\SOFTWARE\SolidWorks\Addins\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}" /f >nul 2>&1
echo   Registry key removed.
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
echo   UNINSTALL COMPLETE!
echo ============================================================
echo.
echo   Please restart SolidWorks.
echo   If tab still appears: right-click toolbar > Customize > Tabs
echo   and manually remove "AI Plugin Demo".
echo.
pause
