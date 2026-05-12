@echo off
REM ============================================================
REM SolidWorks Add-in COM Registration Script
REM ============================================================
REM This script registers the SWAddinDemo DLL as a COM component
REM so that SolidWorks can discover and load it.
REM
REM Run this script as Administrator.
REM ============================================================

echo.
echo ============================================================
echo  SWAddinDemo - COM Registration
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

REM Check if DLL exists
if not exist "%DLL_PATH%" (
    echo [ERROR] DLL not found: %DLL_PATH%
    echo         Please build the project first (Release configuration, x64).
    echo.
    pause
    exit /b 1
)

REM Check if regasm exists
if not exist "%REGASM%" (
    echo [ERROR] regasm.exe not found at: %REGASM%
    echo         Please install .NET Framework 4.8.
    echo.
    pause
    exit /b 1
)

echo Registering: %DLL_PATH%
echo Using:       %REGASM%
echo.

REM Register with /codebase flag
REM /codebase: Registers the assembly in the COM+ component registry
REM            and adds a Codebase entry pointing to the DLL location
REM /tlb:      Generates and registers a type library
"%REGASM%" "%DLL_PATH%" /codebase /tlb

if %errorLevel% equ 0 (
    echo.
    echo ============================================================
    echo  Registration SUCCESSFUL!
    echo ============================================================
    echo.

    REM Write SolidWorks Add-in registry keys so it appears in the Add-ins dialog
    echo Writing SolidWorks Add-in registry keys...
    reg add "HKLM\SOFTWARE\SolidWorks\Addins\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}" /ve /t REG_DWORD /d 0 /f
    reg add "HKLM\SOFTWARE\SolidWorks\Addins\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}" /v "Description" /t REG_SZ /d "SWAddinDemo" /f
    reg add "HKLM\SOFTWARE\SolidWorks\Addins\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}" /v "Title" /t REG_SZ /d "AI Plugin Demo" /f
    echo.
    echo  Registry keys written successfully.
    echo.
    echo  The add-in is now registered. You can:
    echo    1. Launch SolidWorks
    echo    2. Go to Tools ^> Add-ins
    echo    3. Find "SWAddinDemo" in the list
    echo    4. Check the box to enable it
    echo.
    echo  The "AI Plugin Demo" tab should appear in the CommandManager.
    echo.
) else (
    echo.
    echo ============================================================
    echo  Registration FAILED! (Error code: %errorLevel%)
    echo ============================================================
    echo.
    echo  Common fixes:
    echo    - Make sure you're running as Administrator
    echo    - Make sure the DLL is built for x64
    echo    - Make sure .NET Framework 4.8 is installed
    echo.
)

pause
