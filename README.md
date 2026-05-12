# SWAddinDemo - SolidWorks Add-in Demo

A minimal, production-quality SolidWorks COM Add-in that demonstrates CommandManager Tab integration.

## Features

- Proper COM Add-in registration and lifecycle management
- Creates an "AI Plugin Demo" tab in the SolidWorks CommandManager
- Adds a "Test Button" that shows a MessageBox when clicked
- Supports Part, Assembly, and Drawing document types
- Includes logging for debugging
- Clean resource disposal

## Project Structure

```
SWAddinDemo/
├── SWAddinDemo.sln                    # Visual Studio solution
├── README.md                          # This file
├── src/SWAddinDemo/
│   ├── SWAddinDemo.csproj             # Project file (.NET Framework 4.8, x64)
│   ├── Properties/
│   │   └── AssemblyInfo.cs            # COM metadata and assembly info
│   ├── Core/
│   │   ├── ISwAddin.cs                # COM interface (matches SolidWorks ISwAddin)
│   │   └── SwAddin.cs                 # Main entry point - lifecycle management
│   ├── Commands/
│   │   ├── CommandManagerSetup.cs     # ICommandGroup creation and activation
│   │   ├── TabManager.cs             # ICommandTab/ICommandTabBox creation
│   │   └── SampleCommand.cs          # Button click callback handler
│   ├── Utils/
│   │   └── Logger.cs                  # File logger (%ProgramData%\SWAddinDemo\log.txt)
│   └── Resources/
│       └── Icons/                     # (placeholder for button icons)
├── scripts/
│   ├── register.bat                   # COM registration (run as Admin)
│   ├── unregister.bat                 # COM unregistration (run as Admin)
│   └── debug-launch.bat              # Build + register + launch SolidWorks
└── lib/                               # SolidWorks Interop DLLs
    ├── SolidWorks.Interop.sldworks.dll
    ├── SolidWorks.Interop.swconst.dll
    └── SolidWorks.Interop.swpublished.dll
```

## Prerequisites

- Windows 10/11
- .NET Framework 4.8 (usually pre-installed on Windows 10 1903+)
- SolidWorks 2019 or later
- Visual Studio 2019/2022 (for building)
- Administrator privileges (for COM registration)

## Quick Start

### Option 1: Using Visual Studio (Recommended)

1. Open `SWAddinDemo.sln` in Visual Studio
2. Set configuration to **Release** and platform to **x64**
3. Build the solution (Ctrl+Shift+B)
4. Open a command prompt as Administrator
5. Run: `scripts\register.bat`
6. Launch SolidWorks
7. Go to **Tools > Add-ins**
8. Check **SWAddinDemo** in the list
9. The **"AI Plugin Demo"** tab should appear in the CommandManager

### Option 2: Using the Debug Launch Script

1. Open `SWAddinDemo.sln` in Visual Studio and build once
2. Run `scripts\debug-launch.bat` as Administrator
3. Follow the on-screen instructions to attach the debugger

## How It Works

### Add-in Lifecycle

```
SolidWorks starts
    ↓
Scans registry for COM classes implementing ISwAddin
    ↓
Shows add-in in Tools > Add-ins list
    ↓
User enables add-in (or auto-loads if previously enabled)
    ↓
SolidWorks calls ConnectToSW(ISldWorks app, int cookie)
    ↓
Add-in registers itself with SetAddinCallbackInfo2()
    ↓
Creates CommandGroup via ICommandManager.CreateCommandGroup2()
    ↓
Adds buttons via ICommandGroup.AddCommandItem2()
    ↓
Activates group via ICommandGroup.Activate()
    ↓
Creates CommandTabs via ICommandManager.AddCommandTab()
    ↓
Adds buttons to tabs via ICommandTabBox.AddCommands()
    ↓
[User clicks button → SolidWorks calls the registered callback method]
    ↓
SolidWorks exits or user disables add-in
    ↓
SolidWorks calls DisconnectFromSW()
    ↓
Add-in cleans up COM objects and resources
```

### CommandManager API Sequence

The correct initialization order is critical:

1. **Get CommandManager**: `_swApp.CommandManager`
2. **Create CommandGroup**: `cmdMgr.CreateCommandGroup2(groupId, title, tooltip, hint, pos, ignorePrev, ref err)`
3. **Add Command Items**: `cmdGroup.AddCommandItem2(name, id, tooltip, hint, imageIdx, callback, enableFn, cmdType, menuPos)`
4. **Activate Group**: `cmdGroup.Activate()`
5. **Create Tab**: `cmdMgr.AddCommandTab(docType, tabTitle)`
6. **Create Tab Box**: `tab.AddCommandTabBox()`
7. **Add Commands to Box**: `tabBox.AddCommands(ids, styles)`

### COM Registration

The add-in is registered as a COM component using:

```batch
regasm.exe SWAddinDemo.dll /codebase /tlb
```

This creates registry entries at:
- `HKCR\CLSID\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}` - The COM class
- `HKCR\SWAddinDemo.SwAddin` - The ProgId
- `HKLM\SOFTWARE\SolidWorks\AddIns\{5FBE0ABE-5E00-4726-8B8D-1B181558A93C}` - SolidWorks add-in registration

## Debugging

### Method 1: Attach to Process

1. Build the project in Visual Studio (Debug configuration)
2. Register the DLL: `scripts\register.bat`
3. Launch SolidWorks
4. In Visual Studio: **Debug > Attach to Process** > select `SLDWORKS.exe`
5. Set breakpoints in the add-in code
6. Enable the add-in in SolidWorks

### Method 2: Debug Launch Script

Run `scripts\debug-launch.bat` as Administrator. It will:
1. Build the project
2. Register the DLL
3. Launch SolidWorks
4. Show instructions for attaching the debugger

### Log File

The add-in writes detailed logs to:
```
%ProgramData%\SWAddinDemo\log.txt
```

Check this file if the add-in doesn't load or buttons don't appear.

## Troubleshooting

### Add-in doesn't appear in Tools > Add-ins

1. Make sure the DLL is registered: `regasm SWAddinDemo.dll /codebase`
2. Check that you're using the x64 build
3. Verify .NET Framework 4.8 is installed
4. Check the registry: `HKCR\SWAddinDemo.SwAddin` should exist

### Tab doesn't appear after enabling

1. Check the log file: `%ProgramData%\SWAddinDemo\log.txt`
2. Look for errors in `CreateCommandGroup2` or `Activate`
3. Known issue: SolidWorks 2022 SP5 may throw AccessViolationException on `Activate()`
4. Try restarting SolidWorks after enabling the add-in

### Button click doesn't work

1. Make sure `OnSampleButtonClick` is a public method on the `SwAddin` class
2. Check that the callback name in `AddCommandItem2` matches exactly
3. Check the log file for errors

### AccessViolationException on Activate()

This is a known issue in SolidWorks 2022 SP5. The add-in handles this with a fallback mechanism. If it still fails:
1. Try cleaning SolidWorks cache: delete `%APPDATA%\SolidWorks\*.cui` files
2. Restart SolidWorks
3. Try a different SolidWorks version/SP

## Compatibility

| SolidWorks Version | Status |
|---|---|
| 2019 | Should work |
| 2020 | Should work |
| 2021 | Should work |
| 2022 | Works (with AccessViolationException handling) |
| 2023 | Should work |
| 2024 | Should work |

## Interop DLLs

The `lib/` directory contains SolidWorks Interop DLLs for development. These are the type libraries that define the COM interfaces. They are:

- `SolidWorks.Interop.sldworks.dll` - Main SolidWorks API
- `SolidWorks.Interop.swconst.dll` - Constants and enumerations
- `SolidWorks.Interop.swpublished.dll` - Published interfaces (ISwAddin)

**Note**: These DLLs are version-specific. If you experience issues, copy the interop DLLs from your own SolidWorks installation:
```
C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist\
```

## Adding New Features

To add a new button:

1. Define a new constant ID in `CommandManagerSetup.cs`:
   ```csharp
   private const int NewButtonId = 1;
   ```

2. Add the command item in `AddCommandItems()`:
   ```csharp
   _cmdGroup.AddCommandItem2("New Button", NewButtonId, ...);
   ```

3. Add the callback method in `SwAddin.cs`:
   ```csharp
   public void OnNewButtonClick() { ... }
   ```

4. Add the button ID to the tab in `TabManager.cs`:
   ```csharp
   int[] commandIds = new int[] { SampleButtonId, NewButtonId };
   ```

## License

This project is provided as a demo/reference implementation.
