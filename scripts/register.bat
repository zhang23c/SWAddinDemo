@echo off
chcp 65001 >nul 2>&1
setlocal enabledelayedexpansion

echo.
echo ============================================================
echo   SWAddinDemo - Register
echo   Build -^> COM Register -^> Registry -^> Launch
echo ============================================================
echo.

set "PROJECT_DIR=%~dp0.."
set "PROJ_FILE=%PROJECT_DIR%\src\SWAddinDemo\SWAddinDemo.csproj"
set "DLL_PATH=%PROJECT_DIR%\bin\Release\SWAddinDemo.dll"
set "REGASM=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\regasm.exe"
set "CLSID={5FBE0ABE-5E00-4726-8B8D-1B181558A93C}"
set "LOG_FILE=%ProgramData%\SWAddinDemo\log.txt"

echo [1/6] Checking administrator privileges...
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

echo [2/6] Checking SolidWorks process...
tasklist /fi "imagename eq SLDWORKS.exe" 2>nul | find /i "SLDWORKS.exe" >nul
if %errorLevel% equ 0 (
    echo   [WARNING] SolidWorks is running and may lock the DLL.
    echo   Close SolidWorks now, then press any key to continue.
    pause >nul
)
echo   OK.
echo.

echo [3/6] Checking build tools...
where dotnet >nul 2>&1
if %errorLevel% neq 0 (
    echo   [ERROR] dotnet CLI not found.
    echo.
    pause
    exit /b 1
)
if not exist "%REGASM%" (
    echo   [ERROR] regasm.exe not found: %REGASM%
    echo   Install .NET Framework 4.8.
    echo.
    pause
    exit /b 1
)
echo   OK.
echo.

echo [4/6] Detecting SolidWorks install directory...
set "SW_DIR=%SOLIDWORKS_INSTALL_DIR%"
if not defined SW_DIR (
    for %%d in (
        "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS"
        "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS 2024"
        "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS 2023"
        "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS 2022"
        "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS 2021"
        "E:\SW2022\SOLIDWORKS"
    ) do (
        if exist "%%~d\api\redist\SolidWorks.Interop.sldworks.dll" (
            set "SW_DIR=%%~d"
            goto :sw_found
        )
    )
)
:sw_found
if defined SW_DIR (
    echo   Found: !SW_DIR!
    set "SW_PROP=-p:SolidWorksInstallDir=!SW_DIR!"
) else (
    echo   [WARNING] SolidWorks install directory not found.
    echo   Build will use the csproj default (E:\SW2022\SOLIDWORKS).
    echo   Set SOLIDWORKS_INSTALL_DIR or pass -p:SolidWorksInstallDir manually.
    set "SW_PROP="
)
echo.

echo Building latest code (Release / x64)...
dotnet build "%PROJ_FILE%" -c Release -p:Platform=x64 !SW_PROP! --nologo --verbosity quiet
if %errorLevel% neq 0 (
    echo   [ERROR] Build failed.
    echo.
    pause
    exit /b 1
)
if not exist "%DLL_PATH%" (
    echo   [ERROR] DLL not found: %DLL_PATH%
    echo.
    pause
    exit /b 1
)
echo   Build OK.
echo.

echo [5/6] Registering COM component...
if exist "%DLL_PATH%" "%REGASM%" "%DLL_PATH%" /unregister >nul 2>&1
REM Clear stale registrations pointing to an old DLL path.
reg delete "HKCR\CLSID\%CLSID%" /f >nul 2>&1
reg delete "HKCR\SWAddinDemo.SwAddin" /f >nul 2>&1
"%REGASM%" "%DLL_PATH%" /codebase /tlb
if %errorLevel% neq 0 (
    echo   [ERROR] COM registration failed.
    echo.
    pause
    exit /b 1
)
echo   COM registered.
echo.

echo [6/6] Writing SolidWorks Add-ins registry keys...
reg add "HKLM\SOFTWARE\SolidWorks\Addins\%CLSID%" /ve /t REG_DWORD /d 0 /f >nul
reg add "HKLM\SOFTWARE\SolidWorks\Addins\%CLSID%" /v "Description" /t REG_SZ /d "SWAddinDemo" /f >nul
reg add "HKLM\SOFTWARE\SolidWorks\Addins\%CLSID%" /v "Title" /t REG_SZ /d "AI Plugin Demo" /f >nul
echo   Registry keys written.
echo.

echo ============================================================
echo   REGISTRATION COMPLETE!
echo ============================================================
echo.
echo   1. In SolidWorks: Tools ^> Add-ins ^> check SWAddinDemo
echo   2. Open a Part / Assembly / Drawing
echo   3. Find the "AI Plugin Demo" tab
echo   4. Click "Test Button"
echo.
if exist "%LOG_FILE%" (
    echo   Log file: %LOG_FILE%
    echo   Last 8 lines:
    powershell -NoProfile -Command "Get-Content '%LOG_FILE%' -Tail 8"
) else (
    echo   [INFO] Log file not created yet. It appears after SW loads the add-in.
)
echo.
pause
