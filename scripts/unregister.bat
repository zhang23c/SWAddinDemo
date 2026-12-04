@echo off
REM ============================================================
REM SolidWorks Add-in COM Unregistration Script
REM ============================================================
REM This script unregisters the SWAddinDemo DLL from COM.
REM
REM Run this script as Administrator.
REM ============================================================

echo.
echo ============================================================
echo  SWAddinDemo - COM Unregistration
echo ============================================================
echo.

REM Check for administrator privileges
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [ERROR] This script requires Administrator privileges.
    echo         Right-click and select "Run as administrator".
    echo.
    pause
    exit /b 1
)

REM Set paths
set DLL_PATH=%~dp0..\bin\Release\SWAddinDemo.dll
set REGASM=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\regasm.exe

REM Check if regasm exists
if not exist "%REGASM%" (
    echo [ERROR] regasm.exe not found at: %REGASM%
    echo.
    pause
    exit /b 1
)

REM Unregister
echo Unregistering: %DLL_PATH%
echo.

if exist "%DLL_PATH%" (
    "%REGASM%" "%DLL_PATH%" /unregister /tlb
) else (
    echo [WARNING] DLL not found: %DLL_PATH%
    echo           Attempting to clean registry entries manually...
    echo.
)

REM Remove the SolidWorks Add-ins registration key
reg delete "HKLM\SOFTWARE\SolidWorks\Addins\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}" /f >nul 2>&1

if %errorLevel% equ 0 (
    echo.
    echo ============================================================
    echo  Unregistration SUCCESSFUL!
    echo ============================================================
    echo.
    echo  The add-in has been removed from COM registration.
    echo  Restart SolidWorks for changes to take effect.
    echo.
) else (
    echo.
    echo ============================================================
    echo  Unregistration FAILED! (Error code: %errorLevel%)
    echo ============================================================
    echo.
    echo  You may need to manually clean registry entries:
    echo    HKCR\CLSID\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}
    echo    HKCR\SWAddinDemo.SwAddin
    echo.
)

pause
