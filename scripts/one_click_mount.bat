@echo off
chcp 65001 >nul 2>&1
setlocal enabledelayedexpansion

echo.
echo ============================================================
echo   SolidWorks Add-in - One-Click Mount and Launch
echo ============================================================
echo.

set "PROJECT_DIR=%~dp0.."
set "DLL_PATH=%PROJECT_DIR%\bin\Release\SWAddinDemo.dll"
set "PROJ_FILE=%PROJECT_DIR%\src\SWAddinDemo\SWAddinDemo.csproj"
set "REGASM=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\regasm.exe"
set "LOG_FILE=%ProgramData%\SWAddinDemo\log.txt"

echo [0/4] Checking admin privileges...
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo.
    echo   [ERROR] Requires Administrator!
    echo   Right-click and select Run as Administrator.
    echo.
    pause
    exit /b 1
)
echo   OK.
echo.

echo [1/4] Building project...
where dotnet >nul 2>&1
if %errorLevel% neq 0 (
    echo   [ERROR] dotnet CLI not found.
    pause
    exit /b 1
)

dotnet build "%PROJ_FILE%" -c Release -p:Platform=x64 --nologo --verbosity quiet
if %errorLevel% neq 0 (
    echo   [ERROR] Build failed!
    pause
    exit /b 1
)
if not exist "%DLL_PATH%" (
    echo   [ERROR] DLL not found.
    pause
    exit /b 1
)
echo   Build OK.
echo.

echo [2/4] Unregistering old version...
"%REGASM%" "%DLL_PATH%" /unregister >nul 2>&1
echo   Done.
echo.

echo [3/4] Registering COM component...
"%REGASM%" "%DLL_PATH%" /codebase /tlb
if %errorLevel% neq 0 (
    echo.
    echo   [ERROR] COM registration failed! Error: %errorLevel%
    echo   Make sure interop DLLs exist next to SWAddinDemo.dll
    echo   Path: %DLL_PATH%
    pause
    exit /b 1
)
echo   COM registered.
echo.

echo [4/5] Writing SolidWorks Add-ins registry keys...
reg add "HKLM\SOFTWARE\SolidWorks\Addins\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}" /ve /t REG_DWORD /d 0 /f >nul
reg add "HKLM\SOFTWARE\SolidWorks\Addins\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}" /v "Description" /t REG_SZ /d "SWAddinDemo" /f >nul
reg add "HKLM\SOFTWARE\SolidWorks\Addins\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}" /v "Title" /t REG_SZ /d "AI Plugin Demo" /f >nul
echo   Registry keys written.
echo.

echo [5/5] Launching SolidWorks...
tasklist /fi "imagename eq SLDWORKS.exe" 2>nul | find /i "SLDWORKS.exe" >nul
if %errorLevel% equ 0 (
    echo   SolidWorks already running.
    echo   Go to: Tools ^> Add-ins ^> check SWAddinDemo
    goto :done
)

set "SW_EXE="
for %%d in (
    "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS"
    "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS 2024"
    "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS 2023"
    "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS 2022"
    "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS 2021"
) do (
    if exist "%%~d\SLDWORKS.exe" (
        set "SW_EXE=%%~d\SLDWORKS.exe"
        goto :sw_found
    )
)

:sw_found
if "%SW_EXE%"=="" (
    echo   [WARNING] SolidWorks not found.
    echo   Please launch it manually, then press any key...
    pause >nul
    goto :done
)

echo   Found: !SW_EXE!
start "" "!SW_EXE!"
timeout /t 5 /nobreak >nul

:done
echo.
echo ============================================================
echo   MOUNT COMPLETE!
echo ============================================================
echo.
echo   1. Tools ^> Add-ins ^> check SWAddinDemo
echo   2. Open Part/Assembly/Drawing
echo   3. Find AI Plugin Demo tab
echo   4. Click Test Button
echo.
if exist "%LOG_FILE%" (
    echo   Log file: %LOG_FILE%
    echo   Last 8 lines:
    powershell -NoProfile -Command "Get-Content '%LOG_FILE%' -Tail 8"
) else (
    echo   [INFO] Log file not created yet. It appears after SW loads the add-in.
)
echo ============================================================
echo.
pause
