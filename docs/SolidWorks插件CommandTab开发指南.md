# SolidWorks 插件 CommandTab 选项卡开发完整指南

> 适用于 SolidWorks 2019-2024，.NET Framework 4.8，C# Class Library。
> 本指南覆盖从零到选项卡显示的全部 API 调用链和踩坑点。

## 结论标注体系

每条关键结论按以下三类标注，避免把某次调试结果当成通用规则：

| 标记 | 含义 |
|---|---|
| `[官方规范]` | SolidWorks API Help 明确规定，可跨项目复用 |
| `[项目实测]` | 在 SW2022 SP05 本项目中验证过，其他环境需重新验证 |
| `[待验证]` | 推测性方案，尚未在本项目真机验证 |

使用方式：看到 `[项目实测]` 的结论时，先确认自己的环境和本项目一致；看到 `[待验证]` 时，不要直接照抄到生产代码。

---

## 一、项目结构

```
YourAddin/
├── Core/
│   └── SwAddin.cs              ← 插件入口，实现 ISwAddin 接口
├── Commands/
│   ├── CommandManagerSetup.cs  ← CommandGroup + CommandTab 管理
│   └── TabManager.cs           ← Tab 创建和按钮添加
├── Utils/
│   └── Logger.cs               ← 日志工具
└── Properties/
    └── AssemblyInfo.cs         ← COM 注册信息
```

---

## 二、COM 注册属性（SwAddin.cs 类声明）

### 正确写法

```csharp
using System.Runtime.InteropServices;
using SolidWorks.Interop.swpublished;

[ComVisible(true)]
[Guid("你的固定GUID")]                              // 用 guidgen.exe 生成一次即可
[ClassInterface(ClassInterfaceType.AutoDual)]       // [项目实测] 本项目验证方案，见下方说明
[ProgId("YourNamespace.SwAddin")]
public class SwAddin : ISwAddin
```

### 错误写法（会报 InvalidCastException）

```csharp
// ❌ 这样写 SetAddinCallbackInfo2 会报 InvalidCastException
[ClassInterface(ClassInterfaceType.None)]
[ComDefaultInterface(typeof(ISwAddin))]
```

**[项目实测]**：本项目在 SW2022 SP05 上使用 `AutoDual` 验证通过。`AutoDual` 让 COM 运行时自动生成双接口，SW 的 QI（QueryInterface）能找到 `ISwAddin`。`None` + `ComDefaultInterface` 在本项目早期调试中出现过 `InvalidCastException`。这是当前项目已验证方案，不是所有插件的强制要求。

---

## 三、ConnectToSW 方法（插件连接入口）

SolidWorks 加载插件时调用此方法，是整个插件的起点。

```csharp
public bool ConnectToSW(object ThisSW, int Cookie)
{
    // 1. 获取 ISldWorks 引用
    _swApp = (ISldWorks)ThisSW;
    _addinCookie = Cookie;

    // 2. ⚠️ 必须调用：告诉 SW 保持此插件加载
    _swApp.SetAddinCallbackInfo2(0L, this, _addinCookie);
    //                              ↑     ↑         ↑
    //                           Int64  回调对象  Cookie
    //                           (固定0L)  (this)

    // 3. 初始化 CommandManager（创建选项卡和按钮）
    _cmdManagerSetup = new CommandManagerSetup(_swApp, _addinCookie);
    _cmdManagerSetup.Initialize();

    return true;
}
```

**回调机制说明**：
- `SetAddinCallbackInfo2` 的第二个参数 `this` 是回调对象
- SW 通过**反射**在此对象上按方法名查找回调方法
- 回调方法必须是 `public`、无参、在 SwAddin 类上
- ⚠️ `AddCommandItem2` 的 Callback 参数只写**纯方法名**，不要加类名前缀（见 4.6 节）
```

---

## 四、CommandManager 完整调用链

这是选项卡开发的核心。调用顺序不能错：

```
GetCommandManager(cookie)
    ↓
RemoveCommandGroup2(旧组)          ← 清理旧的 CommandGroup
    ↓
RemoveCommandTab(旧Tab)            ← ⚠️ 清理旧的 Tab 缓存
    ↓
CreateCommandGroup2()              ← 创建 CommandGroup 容器
    ↓
SetupIcons()                       ← 设置图标（必须在 AddCommandItem 之前）
    ↓
  .SmallIconList = "路径"           ← 16x16 图标条 BMP
  .LargeIconList = "路径"           ← 24x24 图标条 BMP
    ↓
AddCommandItem2()                  ← 添加按钮到组
    ↓
.Activate()                        ← 激活 CommandGroup
    ↓
get_CommandID(index)               ← 获取 SW 分配的实际 CommandID
    ↓
AddCommandTab(docType, title)      ← 创建选项卡（按文档类型）
    ↓
.AddCommandTabBox()                ← 在选项卡内创建按钮容器
    ↓
.AddCommands(ids, styles)          ← 把按钮放进容器
```

### 4.1 获取 CommandManager

```csharp
ICommandManager _cmdMgr = _swApp.GetCommandManager(_cookie);
// cookie 来自 ConnectToSW 的第二个参数，必须用同一个
```

### 4.2 清理旧的 CommandGroup

```csharp
// ✅ 推荐：直接按 GroupID 删除，无需遍历
// GroupID 是常量，不需要先按名称查找
try
{
    _cmdMgr.RemoveCommandGroup2(GroupId, true);
}
catch
{
    // 组不存在，忽略
}

// ❌ 不推荐：遍历所有组按名称查找再按 ID 删除（冗余 + COM 泄漏风险）
// GetGroups() 返回的 COM 对象需要逐个 Marshal.ReleaseComObject，容易遗漏
```

⚠️ **不要用 `GetGroups()` 遍历查找**：
- 遍历得到的 `ICommandGroup` COM 对象如果不释放会泄漏
- 最终还是按 GroupID 删除，遍历查找是多余步骤

### 4.3 清理旧的 Tab 缓存（⚠️ 必须做）

```csharp
// SW 会持久化 Tab 记录，不清理会复用旧的空 Tab
string tabTitle = "Your Tab Title";
int[] docTypes = new int[] {
    (int)swDocumentTypes_e.swDocPART,       // 1
    (int)swDocumentTypes_e.swDocASSEMBLY,   // 2
    (int)swDocumentTypes_e.swDocDRAWING     // 3
};

foreach (int docType in docTypes)
{
    ICommandTab oldTab = null;
    try
    {
        oldTab = _cmdMgr.GetCommandTab(docType, tabTitle);
        if (oldTab != null)
        {
            _cmdMgr.RemoveCommandTab((CommandTab)oldTab);
            //                       ⚠️ 必须强转为 CommandTab，ICommandTab 不行
        }
    }
    catch (Exception ex)
    {
        Logger.Log($"RemoveExistingTabs docType={docType}: {ex.Message}");
    }
    finally
    {
        // ⚠️ 必须在 finally 中释放，否则 RemoveCommandTab 抛异常时 COM 泄漏
        if (oldTab != null) Marshal.ReleaseComObject(oldTab);
    }
}
```

> **[项目实测] 本项目采用先删后建**
>
> 本项目在 SW2022 SP05 上实测：复用已有 Tab 时反复调用 `AddCommandTabBox()` 导致按钮翻倍（5→10→15...）。
> 因此本项目选择先删后建，并且只删名为 `AI Plugin Demo` 的自有 Tab，不碰用户其他 Tab。
> Tab 不可见的真正原因是 `HasToolbar = false`，不是先删后建。
>
> **[官方规范] 复用 Tab 本身不是错误**。SolidWorks API 提供 `GetCommandTabBoxCount()`、`CommandTabBoxes()`、
> `RemoveCommandTabBox()` 用于管理分组。按钮翻倍的根因是重复创建 Box 且未清理旧 Box，不是复用 Tab 本身。
> 如果项目需要保留用户对选项卡的自定义布局，应走"复用 Tab + 检查并迁移 Box"路线，但这属于架构改造，
> 需重新真机验证。当前项目未采用该路线。

### 4.4 创建 CommandGroup

```csharp
int err = 0;
ICommandGroup _cmdGroup = _cmdMgr.CreateCommandGroup2(
    98765,                    // GroupID：int，必须全局唯一，不能和其他插件冲突
    "YourGroupName",          // Name：显示在 SW 自定义对话框
    "Tooltip text",           // Tooltip
    "Hint text",              // Hint
    -1,                       // Position：-1=默认位置
    true,                     // IgnorePrevious：true=忽略之前版本的设置
    ref err);                 // Error：输出错误码

_cmdGroup.HasToolbar = true;  // ⚠️ 必须为 true，见下方警告
_cmdGroup.HasMenu = true;     // 允许出现在菜单
```

> **⚠️ HasToolbar 必须为 true**
>
> 即使 `AddCommandTab`、`AddCommandTabBox`、`AddCommands` 全部返回成功，`HasToolbar = false` 时 SolidWorks **不会渲染** Tab。
> 这是 SW 内部行为，API 不会报错，日志一切正常，但 UI 上看不到选项卡。
>
> 如果你只想显示 Ribbon Tab 而不显示经典工具栏，仍然需要设为 `true`。
> `HasToolbar` 控制的是整个 CommandGroup 的 UI 可见性，不仅仅是经典工具栏。

### 4.5 设置图标（⚠️ 必须在 AddCommandItem2 之前）

SolidWorks 要求图标格式：**单个 BMP 文件，多个图标横向拼接**。

```
┌────┬────┬────┬────┐
│icon│icon│icon│icon│   ← 每个图标宽 = stripHeight
│ 0  │ 1  │ 2  │ 3  │   ← 通过 imageIndex 索引
└────┴────┴────┴────┘
```

```csharp
// 生成图标 BMP 文件
private void CreateIconStrip(string filePath, int iconWidth, int iconHeight, Color color)
{
    int count = 1; // 你有几个按钮就写几
    using (Bitmap bmp = new Bitmap(iconWidth * count, iconHeight, PixelFormat.Format24bppRgb))
    {
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(color);
            // 可选：画文字
            using (Font font = new Font("Arial", iconWidth >= 24 ? 10f : 7f, FontStyle.Bold))
            using (Brush brush = new SolidBrush(Color.White))
            {
                g.DrawString("AI", font, brush, 2, 2);
            }
        }
        bmp.Save(filePath, ImageFormat.Bmp); // 必须是 BMP 格式
    }
}

// 设置到 CommandGroup
CreateIconStrip(smallIconPath, 16, 16, Color.SteelBlue);  // 小图标 16x16
CreateIconStrip(largeIconPath, 24, 24, Color.SteelBlue);  // 大图标 24x24

_cmdGroup.SmallIconList = smallIconPath;   // ⚠️ 赋值的是文件路径字符串
_cmdGroup.LargeIconList = largeIconPath;
```

### 4.6 添加按钮（AddCommandItem2）

⚠️ **官方签名（SW2022，9 参数）**：
`AddCommandItem2(Name, Position, HintString, ToolTip, ImageListIndex, CallbackFunction, EnableMethod, UserID, MenuTBOption)`

```csharp
int cmdIndex = _cmdGroup.AddCommandItem2(
    "Button Name",            // 1 Name：按钮显示文字
    0,                        // 2 Position：组内位置（0=开头，-1=末尾）
    "Hint text",              // 3 HintString：状态栏提示
    "Tooltip text",           // 4 ToolTip：鼠标悬停提示
    0,                        // 5 ImageListIndex：图标索引（⚠️ 不能是 -1）
    "OnClick",                // 6 CallbackFunction：纯方法名，不加类名前缀
    "",                       // 7 EnableMethod：空=始终启用
    0,                        // 8 UserID：自定义 ID，不用就传 0（⚠️ 不是按钮类型）
    (int)(swCommandItemType_e.swToolbarItem | swCommandItemType_e.swMenuItem));  // 9 MenuTBOption：按钮类型

// 返回值 cmdIndex 是组内索引，get_CommandID 接收的是它，不是 UserID
int commandId = _cmdGroup.get_CommandID(cmdIndex);
```

**⚠️ Callback 方法的要求**：
- 必须是 `public` 方法
- 必须是**无参**方法
- ⚠️ **返回类型必须是 `void`**（不是 `int`！`int` 返回类型是给 `EnableMethod` 用的）
  - ✅ 正确：`public void OnButtonClick() { ... }`
  - ❌ 错误：`public int OnButtonClick() { ... return 1; }`（SW 反射查找 void 方法，int 签名不匹配，按钮点击无响应且无报错）
- 必须在 **SwAddin 类上**（不能在其他类上，SW 通过反射在 AddinCallbacks 对象上查找）
- ⚠️ **方法名格式：只写纯方法名，不要加类名前缀**
  - ✅ 正确：`"OnSampleButtonClick"`
  - ❌ 错误：`"SwAddin.OnSampleButtonClick"`（加了类名前缀会导致 SW 找不到回调，按钮点击无响应且无报错）

### 4.7 激活 CommandGroup

```csharp
bool result = _cmdGroup.Activate();
// 如果返回 false，检查 GroupID 是否与其他插件冲突
```

### 4.8 获取实际 CommandID

```csharp
// SW 内部会重新分配 CommandID，必须用 get_CommandID 获取实际值
// 参数是 AddCommandItem2 的返回值（组内索引），不是 UserID
int itemIndex = _cmdGroup.AddCommandItem2(...);
int commandId = _cmdGroup.get_CommandID(itemIndex);
```

### 4.9 创建 CommandTab（选项卡）

```csharp
// 每种文档类型需要单独创建 Tab
// swDocPART=1, swDocASSEMBLY=2, swDocDRAWING=3
ICommandTab tab = _cmdMgr.AddCommandTab(
    (int)swDocumentTypes_e.swDocPART,  // 文档类型
    "Your Tab Title");                  // Tab 标题
```

### 4.10 添加 CommandTabBox 和按钮

```csharp
// TabBox = 选项卡内的一个按钮组容器
ICommandTabBox tabBox = tab.AddCommandTabBox();

// 添加按钮到 TabBox
int[] commandIds = new int[] { commandId };           // 4.8 获取的 CommandID
int[] commandStyles = new int[] {
    (int)swCommandTabButtonTextDisplay_e.swCommandTabButton_TextBelow
    // 值 = 2，文字显示在图标下方
    // 其他选项：swCommandTabButton_NoText(1), swCommandTabButton_TextHorizontal(4)
};

tabBox.AddCommands(commandIds, commandStyles);
```

---

## 五、枚举值速查

### 文档类型 swDocumentTypes_e

| 枚举 | 值 | 说明 |
|------|----|------|
| `swDocPART` | 1 | 零件 |
| `swDocASSEMBLY` | 2 | 装配体 |
| `swDocDRAWING` | 3 | 工程图 |

### 按钮文字显示 swCommandTabButtonTextDisplay_e

| 枚举 | 值 | 说明 |
|------|----|------|
| `swCommandTabButton_NoText` | 1 | 只显示图标 |
| `swCommandTabButton_TextBelow` | 2 | 图标下方显示文字 |
| `swCommandTabButton_TextHorizontal` | 4 | 图标右侧显示文字 |

### 按钮类型 swCommandItemType_e

| 枚举 | 说明 |
|------|------|
| `swToolbarItem` | 出现在工具栏 |
| `swMenuItem` | 出现在菜单 |
| `swToolbarItem \| swMenuItem` | 两者都出现 |

---

## 六、注册流程

### 6.1 AssemblyInfo.cs

```csharp
[assembly: ComVisible(false)]           // 程序集级别不可见，按类控制
[assembly: Guid("你的程序集GUID")]
[assembly: AssemblyVersion("1.0.0.1")]  // ⚠️ 每次重新注册要递增
```

### 6.2 编译

```bash
dotnet build YourAddin.csproj -c Release
# ⚠️ 编译前必须关闭 SolidWorks，否则 DLL 被锁定
```

### 6.3 注册 COM（需要管理员权限）

```bash
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\regasm.exe "bin\Release\YourAddin.dll" /codebase /tlb
# /codebase：在注册表中写入 DLL 路径
# /tlb：生成类型库
```

### 6.4 写 SW 插件注册表键（⚠️ 必须做，regasm 不会自动写）

> **这是两个独立的注册步骤，缺一不可：**
> 1. `regasm /codebase` → 注册 COM（让 SW 能找到 DLL）
> 2. `REG ADD HKLM\SOFTWARE\SolidWorks\Addins\{CLSID}` → 让 SW 插件列表显示
>
> 缺少第 2 步时：ConnectToSW 会被调用（插件能加载），但不出现在「工具 → 插件」列表中，用户无法手动启用/禁用。

```reg
; regasm 只注册 COM，SW 插件列表需要额外写这个键
[HKEY_LOCAL_MACHINE\SOFTWARE\SolidWorks\Addins\{你的GUID}]
"Title"="Your Addin Title"
"Description"="Your Addin Description"
; 默认值 (DWORD) = 0 表示不自动加载，1 表示自动加载
```

或者用批处理写：
```bat
REG ADD "HKLM\SOFTWARE\SolidWorks\Addins\{你的GUID}" /ve /t REG_DWORD /d 0 /f
REG ADD "HKLM\SOFTWARE\SolidWorks\Addins\{你的GUID}" /v "Description" /t REG_SZ /d "你的插件名" /f
REG ADD "HKLM\SOFTWARE\SolidWorks\Addins\{你的GUID}" /v "Title" /t REG_SZ /d "你的插件名" /f
```

或者用代码写：
```csharp
// 在注册脚本或安装程序中
RegistryKey key = Registry.LocalMachine.CreateSubKey(
    @"SOFTWARE\SolidWorks\Addins\{你的GUID}");
key.SetValue("", 0, RegistryValueKind.DWord);
key.SetValue("Title", "Your Addin");
key.SetValue("Description", "Description");
```

### 6.5 批处理文件必须使用 CRLF 换行

`.bat` 文件在 Windows cmd.exe 中执行时，必须使用 CRLF（`\r\n`）换行符。
如果使用 LF（`\n`），会出现命令解析乱码：

```
'orks'不是内部或外部命令，也不是可运行的程序或批处理文件。
'EGASM'不是内部或外部命令，也不是可运行的程序或批处理文件。
```

转换方法：
- VS Code：右下角点击 "LF" → 选择 "CRLF"
- 命令行：`sed -i 's/$/\r/' register.bat`
- Git：`.gitattributes` 中添加 `*.bat text eol=crlf`

### 6.6 .csproj Interop 引用配置（⚠️ Private 必须为 true）

```xml
<ItemGroup>
  <Reference Include="SolidWorks.Interop.sldworks">
    <HintPath>$(SolidWorksInstallDir)\api\redist\SolidWorks.Interop.sldworks.dll</HintPath>
    <Private>true</Private>   <!-- ⚠️ 必须为 true，见下方说明 -->
    <EmbedInteropTypes>false</EmbedInteropTypes>
  </Reference>
  <Reference Include="SolidWorks.Interop.swconst">
    <HintPath>$(SolidWorksInstallDir)\api\redist\SolidWorks.Interop.swconst.dll</HintPath>
    <Private>true</Private>
    <EmbedInteropTypes>false</EmbedInteropTypes>
  </Reference>
  <Reference Include="SolidWorks.Interop.swpublished">
    <HintPath>$(SolidWorksInstallDir)\api\redist\SolidWorks.Interop.swpublished.dll</HintPath>
    <Private>true</Private>
    <EmbedInteropTypes>false</EmbedInteropTypes>
  </Reference>
</ItemGroup>
```

> **⚠️ Private=true 是必须的**
>
> `Private=true` 会将 SW2022 的 interop DLL 复制到输出目录。
> 运行时 .NET 优先从输出目录加载，避免 GAC 中旧版 interop 被加载。
>
> 如果设为 `Private=false`，GAC 中的旧版 interop 会被优先加载，
> 导致 `Method not found` 异常（如 `Get6` 方法不存在）。

---

## 七、Dispose 清理

```csharp
public void Dispose()
{
    // 1. 删除 CommandGroup（会自动移除关联的 Tab）
    _cmdMgr.RemoveCommandGroup2(GroupId, true);

    // 2. 释放 COM 对象
    Marshal.ReleaseComObject(_cmdGroup);
    Marshal.ReleaseComObject(_cmdMgr);

    // 3. 清理临时图标文件
    File.Delete(smallIconPath);
    File.Delete(largeIconPath);

    // 4. 释放 SW 引用
    Marshal.ReleaseComObject(_swApp);
}
```

---

## 八、调试技巧

### 查看日志

```csharp
// 在每个关键步骤后写日志
Logger.Log($"SetAddinCallbackInfo2 result: {registered}");
Logger.Log($"CommandGroup created: Name={_cmdGroup.Name}");
Logger.Log($"AddCommandItem2: cmdIndex={cmdIndex}");
Logger.Log($"CommandGroup.Activate result: {result}");
Logger.Log($"Resolved command ID: {commandId}");
Logger.Log($"Tab created for docType={docType}");
```

### 推荐：写入 %TEMP% 诊断日志

插件运行在 SolidWorks 进程内，`Console.WriteLine` 和 `Debug.Print` 不一定可见。
建议在 `ConnectToSW` 中写入文件日志，便于事后分析：

```csharp
private static void DiagLog(string msg)
{
    try
    {
        string dir = Path.Combine(Path.GetTempPath(), "YourAddinName");
        Directory.CreateDirectory(dir);
        File.AppendAllText(Path.Combine(dir, "connect.log"),
            $"[{DateTime.Now:HH:mm:ss}] {msg}\r\n");
    }
    catch { }
}
```

在 `ConnectToSW` 的每个关键步骤调用 `DiagLog()`，重启 SW 后检查 `%TEMP%\YourAddinName\connect.log`。
如果日志显示全部成功但 Tab 不可见，优先检查 `HasToolbar` 是否为 `true`。

### 反射查看枚举（当不确定枚举名时）

```powershell
$dll = [System.Reflection.Assembly]::LoadFile("path\to\SolidWorks.Interop.swconst.dll")
$types = $dll.GetTypes() | Where-Object { $_.Name -like '*CommandTab*' }
foreach ($t in $types) { $t.FullName }

$type = $dll.GetType('SolidWorks.Interop.swconst.swCommandTabButtonTextDisplay_e')
[Enum]::GetNames($type) | ForEach-Object { "$_ = $([int][Enum]::Parse($type, $_))" }
```

### 检查 COM 注册状态

```bash
reg query "HKLM\SOFTWARE\Classes\CLSID\{你的GUID}\InprocServer32"
# 应该看到：Assembly, CodeBase, RuntimeVersion 等
```

---

## 九、常见错误对照表

| 错误 | 原因 | 解决 |
|------|------|------|
| `InvalidCastException` at `SetAddinCallbackInfo2` | COM 接口暴露方式错误 | 改用 `[ClassInterface(ClassInterfaceType.AutoDual)]` |
| Tab 创建 API 全部成功但界面不显示 | `CommandGroup.HasToolbar = false` | 设为 `true`，SW 的 Tab 渲染依赖此属性 |
| Tab 创建成功但界面不显示 | 按钮无图标 (`imageIndex=-1`) | 生成 BMP 图标条，`imageIndex=0` |
| Tab 显示但按钮是空的 | 复用了旧的无图标 Tab 缓存 | 初始化时先 `RemoveCommandTab` |
| Tab 先删后建后不显示 | `HasToolbar = false`（不是缓存问题） | 设 `HasToolbar = true`，先删后建完全可靠 |
| `CreateCommandGroup2` 返回 null | GroupID 与其他插件冲突 | 换一个唯一的 GroupID |
| `CreateCommandGroup2` 返回 `errors=1` | 旧 GroupID 缓存残留 | 先 `RemoveCommandGroup2` 再创建；换新 GroupID |
| `Activate` 返回 false | GroupID 冲突或组已存在 | 先删除旧组再创建 |
| 插件不出现在工具→插件列表 | 缺少 `HKLM\SOFTWARE\SolidWorks\Addins\{CLSID}` 键 | regasm 后额外写入 SW Addins 注册表键 |
| 注册脚本执行乱码（'orks'/'EGASM'不是命令） | `.bat` 文件使用了 LF 换行符 | 转为 CRLF（VS Code 右下角切换 / `sed`） |
| 编译报 "文件被锁定" | SW 正在加载该 DLL | 先关闭 SW 再编译 |
| regasm 报权限不足 | 需要管理员权限 | 用 `Start-Process -Verb RunAs` |
| 枚举名编译报错 | SW 版本间枚举名不同 | 用反射查 DLL 确认实际名称 |
| `RemoveCommandTab` 类型转换错误 | 参数需要 `CommandTab` 不是 `ICommandTab` | 强转 `(CommandTab)oldTab` |
| 按钮点击无响应、无报错、无弹窗 | Callback 写了 `"ClassName.MethodName"` 格式 | 只写纯方法名 `"MethodName"`，不要加类名前缀 |
| 按钮点击无响应、无报错、无弹窗 | Callback 返回类型是 `int` 而非 `void` | 改为 `public void OnClick()`，`int` 是给 EnableMethod 用的 |
| `Method not found` 异常（如 `Get6`） | GAC 中有旧版 SW interop DLL 优先加载 | `.csproj` 中 interop 引用设为 `<Private>true</Private>` |
| 每次重启后按钮翻倍 | 复用 Tab 时反复调用 `AddCommandTabBox()` 未清理旧 Box | [项目实测] 本项目先删后建自有 Tab；[待验证] 也可遍历 `CommandTabBoxes` 并 `RemoveCommandTabBox` 后重建 |
| `_mainCmdGroup` / `_mainCommandIds` 始终为 null | 字段声明后未赋值 | CreateCommandGroup 成功后立即赋值 |

---

## 十、代码审查常见问题清单

以下是实际开发中容易出现的代码质量问题，新项目应避免：

### 10.1 字符串字面量重复

```csharp
// ❌ "AI Plugin Demo" 在 4 个地方重复出现
string tabTitle = "AI Plugin Demo";          // RemoveExistingTabs
_cmdMgr.AddCommandTab(docType, "AI Plugin Demo");  // CreateTabs x3

// ✅ 提取为常量
private const string TabTitle = "AI Plugin Demo";
// 所有地方引用 TabTitle
```

### 10.2 文档类型数组重复

```csharp
// ❌ docTypes 在 RemoveExistingTabs 和 CreateTabs 各写一遍
int[] docTypes = new int[] { 1, 2, 3 };  // RemoveExistingTabs
EnsureTabExists(..., 1);                   // CreateTabs
EnsureTabExists(..., 2);
EnsureTabExists(..., 3);

// ✅ 提取为静态只读数组，两处共用
private static readonly int[] AllDocTypes = new int[]
{
    (int)swDocumentTypes_e.swDocPART,
    (int)swDocumentTypes_e.swDocASSEMBLY,
    (int)swDocumentTypes_e.swDocDRAWING
};
// 两处都用 foreach (int docType in AllDocTypes) 循环
```

### 10.3 GetGroups 遍历泄漏 COM 对象

```csharp
// ❌ 遍历 GetGroups() 但不释放 ICommandGroup COM 对象
object groupsObj = _cmdMgr.GetGroups();
if (groupsObj is object[] groups)
{
    foreach (object g in groups)
    {
        if (g is ICommandGroup existingGroup)  // COM 对象未释放
        { ... }
    }
}

// ✅ 直接按 ID 删除，无需遍历
try { _cmdMgr.RemoveCommandGroup2(GroupId, true); } catch { }
```

### 10.4 COM 对象在异常路径泄漏

```csharp
// ❌ RemoveCommandTab 抛异常时 oldTab 未释放
ICommandTab oldTab = _cmdMgr.GetCommandTab(docType, tabTitle);
if (oldTab != null)
{
    _cmdMgr.RemoveCommandTab((CommandTab)oldTab);  // 可能抛异常
    Marshal.ReleaseComObject(oldTab);               // 异常时跳过
}

// ✅ finally 中释放
ICommandTab oldTab = null;
try
{
    oldTab = _cmdMgr.GetCommandTab(docType, tabTitle);
    if (oldTab != null) _cmdMgr.RemoveCommandTab((CommandTab)oldTab);
}
finally
{
    if (oldTab != null) Marshal.ReleaseComObject(oldTab);
}
```

### 10.5 Logger 每次调用创建目录

```csharp
// ❌ 每次 Log() 都调 Directory.CreateDirectory（P/Invoke 开销）
public static void Log(string message)
{
    Directory.CreateDirectory(LogDirectory);  // 每次都调
    File.AppendAllText(LogFilePath, line);
}

// ✅ 只创建一次
private static bool _directoryCreated;

public static void Log(string message)
{
    if (!_directoryCreated)
    {
        Directory.CreateDirectory(LogDirectory);
        _directoryCreated = true;
    }
    File.AppendAllText(LogFilePath, line);
}
```

### 10.6 临时文件目录未清理

```csharp
// ❌ 只删文件不删目录，%TEMP% 下堆积空目录
File.Delete(_smallIconPath);
File.Delete(_largeIconPath);
// SWAddinDemo_Icons 目录残留

// ✅ 文件和目录一起清理
string tempDir = Path.GetDirectoryName(_smallIconPath);
File.Delete(_smallIconPath);
File.Delete(_largeIconPath);
Directory.Delete(tempDir, false);
```

### 10.7 回调方法包装冗余

```csharp
// ❌ SwAddin 的回调方法只做 try-catch-log + 转发，SampleCommand 内部已处理
public void OnSampleButtonClick()
{
    try
    {
        Logger.Log("OnSampleButtonClick: Invoked");  // 冗余日志
        _sampleCommand?.OnSampleButtonClick();        // SampleCommand 内部已有 try-catch
    }
    catch (Exception ex)
    {
        Logger.LogError("OnSampleButtonClick failed", ex);  // SampleCommand 已记录
    }
}

// ✅ 直接委托
public void OnSampleButtonClick()
{
    _sampleCommand?.OnSampleButtonClick();
}
```

### 10.8 死代码：不可能到达的 null 检查

```csharp
// ❌ 强制转换在前，null 检查在后，null 永远不可达
_swApp = (ISldWorks)ThisSW;      // 如果是 null，这里已经抛 InvalidCastException
if (_swApp == null) { ... }       // 永远不会执行

// ✅ 如果需要 null 安全，用 as 转换
_swApp = ThisSW as ISldWorks;
if (_swApp == null)
{
    Logger.LogError("ThisSW is not ISldWorks");
    return false;
}
```

---

## 十一、最小可运行模板（代码审查后的清洁版本）

```csharp
// SwAddin.cs - 最简插件入口
[ComVisible(true)]
[Guid("AABBCCDD-1122-3344-5566-778899AABBCC")]
[ClassInterface(ClassInterfaceType.AutoDual)]
[ProgId("MyAddin.SwAddin")]
public class SwAddin : ISwAddin
{
    private ISldWorks _swApp;
    private int _cookie;

    public bool ConnectToSW(object ThisSW, int Cookie)
    {
        _swApp = (ISldWorks)ThisSW;
        _cookie = Cookie;
        _swApp.SetAddinCallbackInfo2(0L, this, _cookie);

        // TODO: 在这里初始化 CommandGroup 和 Tab
        return true;
    }

    public bool DisconnectFromSW()
    {
        // TODO: 清理资源
        Marshal.ReleaseComObject(_swApp);
        return true;
    }

    // 回调方法必须 public、无参、在 SwAddin 类上
    public void OnButtonClick()
    {
        System.Windows.Forms.MessageBox.Show("Hello from add-in!");
    }
}
```

---

## 十二、实战踩坑补充（SWPipeDemo 项目验证）

以下问题在实际移植到另一个插件项目时遇到，原文档未覆盖或未详细说明。

### 12.1 `CreateCommandGroup2` 错误码含义

原文档只提到"返回 null = GroupID 冲突"，但 `ref err` 输出的错误码具体含义未列出：

| err 值 | 含义 | 解决 |
|--------|------|------|
| 0 | 成功 | — |
| 1 | GroupID 与已有组冲突（最常见） | 换一个更大的唯一 ID（如 98766） |
| 2 | 内部错误 | 检查 ICommandManager 是否有效 |

⚠️ `err=1` 时 `CreateCommandGroup2` **仍会返回一个非 null 的 ICommandGroup 对象**，但后续 `Activate()` 会抛 `AccessViolationException`。所以必须检查 `err` 值，不能只判 null。

### 12.2 `AddCommandItem2` 参数签名（SW2022：9 参数）

官方签名与参数含义：

```csharp
int cmdIndex = _cmdGroup.AddCommandItem2(
    "Name",          // 1 Name
    0,               // 2 Position：组内位置
    "Hint text",     // 3 HintString：状态栏提示
    "Tooltip text",  // 4 ToolTip：悬停提示
    0,               // 5 ImageListIndex：图标索引（不能用 -1 配 toolbar item）
    "Callback",      // 6 CallbackFunction
    "",              // 7 EnableMethod
    0,               // 8 UserID：自定义 ID，不用传 0
    (int)(swCommandItemType_e.swToolbarItem | swCommandItemType_e.swMenuItem));  // 9 MenuTBOption

int commandId = _cmdGroup.get_CommandID(cmdIndex);  // 用返回值，不是 UserID
```

⚠️ **易错点**：第 8 位是 `UserID`，第 9 位才是 `swCommandItemType_e` 按钮类型（`swMenuItem=1`、`swToolbarItem=2`、组合=3）。把按钮类型写到第 8 位、第 9 位传 0，是常见错误。

⚠️ 早前文档把第 2 位说成 `UserID`、第 8 位说成按钮类型、第 9 位说成 `MenuPosition`——这些描述均与官方签名不符，已按 SW2022 API Help 更正。如果编译报"没有重载采用 10 个参数"，说明该 SW 版本只提供 9 参数版本。

### 12.3 `RemoveCommandTab` 的强转要求（补充细节）

原文档 4.3 节已提到需要 `(CommandTab)` 强转，但容易被忽略。再强调一次：

```csharp
// ❌ 编译通过，运行时 COM 报类型不匹配
_cmdMgr.RemoveCommandTab(oldTab);           // ICommandTab

// ❌ 编译报错：无法从 ICommandTab 转换为 CommandTab
_cmdMgr.RemoveCommandTab((CommandTab)oldTab); // 但 oldTab 声明为 ICommandTab

// ✅ 正确写法：声明为 ICommandTab，强转为 CommandTab 传入
ICommandTab oldTab = _cmdMgr.GetCommandTab(docType, tabTitle);
if (oldTab != null)
{
    _cmdMgr.RemoveCommandTab((CommandTab)oldTab);
}
```

原理：`RemoveCommandTab` 的参数类型是 `CommandTab`（类），不是 `ICommandTab`（接口）。COM 运行时需要精确匹配。

### 12.4 版本升级后必须重新注册

原文档 6.1 节提到 `AssemblyVersion` 要递增，但没有强调**为什么**以及**不递增会怎样**：

- `regasm /codebase` 会在注册表中写入 DLL 路径 + 版本信息
- SolidWorks 加载插件时会缓存 COM 类信息
- 如果版本号不变，SW 可能**复用旧的缓存**，即使 DLL 文件已更新

**正确流程**：
1. 修改代码
2. 递增 `AssemblyInfo.cs` 中的版本号（如 `1.0.0.0` → `1.0.0.1`）
3. 编译
4. 先 `regasm /unregister` 旧版本
5. 再 `regasm /codebase /tlb` 注册新版本
6. 重启 SolidWorks

### 12.5 `EnableMethod` 回调的返回值含义

原文档 4.6 节只写了 `EnableMethod: ""` 表示始终启用，但没有说明自定义启用方法的写法：

```csharp
// AddCommandItem2 的第 7 个参数
_cmdGroup.AddCommandItem2(
    "Button", 0, "Tooltip", "Hint", 0,
    "OnButtonClick",         // Callback：点击时调用
    "OnButtonClickEnable",   // EnableMethod：SW 轮询此方法决定按钮是否可点
    ...);

// EnableMethod 的要求：
// - public 方法
// - 无参
// - 返回 int：1 = 启用, 0 = 禁用
// - SW 会在 UI 刷新时频繁调用，不要做耗时操作
public int OnButtonClickEnable()
{
    return 1;  // 1=启用, 0=禁用（灰色不可点）
}
```

典型用法：根据当前文档类型或选择状态动态启用/禁用按钮。例如只在装配体中启用：

```csharp
public int OnCreatePipeEnable()
{
    try
    {
        var model = (ModelDoc2)_swApp.ActiveDoc;
        return (model != null && model.GetType() == (int)swDocumentTypes_e.swDocASSEMBLY) ? 1 : 0;
    }
    catch { return 0; }
}
```

---

## 十三、实战踩坑补充（电气工艺项目验证）

以下问题在「电气工艺」插件项目中实际遇到，原文档未覆盖或未详细说明。

### 13.1 `HasToolbar = false` 导致 Tab 完全不显示（最隐蔽的坑）

**现象**：`ConnectToSW` 日志显示所有步骤成功（CreateCommandGroup OK、Activate True、AddCommands OK、Tab creation 3/3 succeeded），但 SolidWorks 功能区看不到选项卡。

**根因**：`CommandGroup.HasToolbar = false`。

```csharp
// ❌ 这样写 Tab 不显示，但日志一切正常
cmdGroup.HasToolbar = false;  // EnableCommandManagerRibbonTab=true 时的常见写法
cmdGroup.HasMenu = true;

// ✅ 必须为 true
cmdGroup.HasToolbar = true;
cmdGroup.HasMenu = true;
```

**为什么隐蔽**：
- API 调用全部返回成功
- 日志没有任何错误
- `AddCommandTab` 返回非 null 对象
- `AddCommands` 返回 true
- 唯一的问题是 UI 上看不到

**排查方法**：如果日志显示全部成功但 Tab 不可见，第一个检查项就是 `HasToolbar`。

### 13.2 先删后建 Tab 导致新 Tab 不可见（误诊）

**现象**：`RemoveCommandTab` + `AddCommandTab` 都成功，但新 Tab 不显示。

**误诊**：曾认为是 SW 缓存机制导致，尝试改为复用已有 Tab。但该次尝试同时存在 Box 重复创建问题（见 13.9），不能据此判定复用 Tab 本身错误。

**[项目实测] 真正根因**：`HasToolbar = false`（见 13.1）。只要 `HasToolbar = true`，本项目采用的先删后建方案工作正常。

**[项目实测] 本项目的处理方式**：始终先删后建自有 Tab。这是本项目验证过的方案，不是所有插件的唯一正确做法。

**[官方规范] 另一条路线**：复用已有 Tab 并用 `GetCommandTabBoxCount()` / `CommandTabBoxes()` / `RemoveCommandTabBox()` 管理分组，可以保留用户自定义布局。选择该路线需要重新真机验证。

### 13.3 批处理文件 LF 换行导致注册脚本乱码

**现象**：运行 `register_addin.bat` 时报错：
```
'orks'不是内部或外部命令，也不是可运行的程序或批处理文件。
'EGASM'不是内部或外部命令，也不是可运行的程序或批处理文件。
```

**根因**：`.bat` 文件使用了 LF（`\n`）换行符，Windows cmd.exe 无法正确解析。

**解决**：
```bash
sed -i 's/$/\r/' register.bat
```
或在 VS Code 右下角点击 "LF" → 选择 "CRLF"。

### 13.4 SW Addins 注册表键缺失

**现象**：插件能加载（ConnectToSW 被调用），但不出现在「工具 → 插件」列表中。

**根因**：只运行了 `regasm /codebase`，没有写入 `HKLM\SOFTWARE\SolidWorks\Addins\{CLSID}`。

**解决**：注册脚本中增加：
```bat
REG ADD "HKLM\SOFTWARE\SolidWorks\Addins\{CLSID}" /ve /t REG_DWORD /d 0 /f
REG ADD "HKLM\SOFTWARE\SolidWorks\Addins\{CLSID}" /v "Description" /t REG_SZ /d "插件名" /f
REG ADD "HKLM\SOFTWARE\SolidWorks\Addins\{CLSID}" /v "Title" /t REG_SZ /d "插件名" /f
```

### 13.5 `_mainCmdGroup` / `_mainCommandIds` 声明后未赋值

**现象**：`OnIdleNotify` 处理器永远 early return，Tab 创建的备用路径不执行。

**根因**：字段声明了但从未赋值，null 检查失败后直接 return。

**解决**：在 `CreateCommandGroup` 成功后立即赋值 `_mainCmdGroup`，在 `get_CommandID` 循环后赋值 `_mainCommandIds`。

### 13.6 GroupID 更改后旧缓存残留

**现象**：更改 GroupID（如 900001 → 900101）后，`CreateCommandGroup2` 返回 `errors=1`。

**根因**：SW 内部缓存了旧 GroupID 的命令组信息。

**解决**：
1. 注册脚本中清理旧 GroupID 的注册表缓存
2. 先 `RemoveCommandGroup2(旧GroupID)` 再创建新组
3. 重启 SolidWorks 清除内存缓存

### 13.7 Callback 返回类型必须是 void，不能是 int

**现象**：Tab 显示正常，按钮可见，但点击无响应、无报错、无弹窗。

**根因**：回调方法声明为 `public int OnXxxClick()` 而非 `public void OnXxxClick()`。

```csharp
// ❌ 错误：返回 int
public int OnProjectInfoClick()
{
    // ... 业务逻辑 ...
    return 1;  // SW 不认识这个签名，按钮点击无响应
}

// ✅ 正确：返回 void
public void OnProjectInfoClick()
{
    // ... 业务逻辑 ...
}
```

**为什么隐蔽**：
- 编译通过，无任何警告
- SW 通过反射按方法名查找回调，找不到匹配的 `void` 方法时静默失败
- 不会抛异常，不会弹错误提示
- `int` 返回类型是给 `EnableMethod`（启用/禁用判断）用的，不是给 `Callback` 用的

**排查方法**：如果按钮可见但点击无反应，检查回调方法的返回类型是否为 `void`。

### 13.8 GAC 旧版 interop DLL 导致 "Method not found"

**现象**：按钮点击后报错 `Method not found: 'Int32 SolidWorks.Interop.sldworks.ICustomPropertyManager.Get6(...)'`

**根因**：GAC（全局程序集缓存）中注册了旧版 SW interop DLL，运行时优先从 GAC 加载，而非从 SW2022 安装目录加载。旧版 DLL 没有 `Get6` 方法。

**解决**：`.csproj` 中 interop 引用必须设为 `<Private>true</Private>`，将 SW2022 的 interop DLL 复制到输出目录，使其优先于 GAC 加载：

```xml
<Reference Include="SolidWorks.Interop.sldworks">
  <HintPath>$(SolidWorksInstallDir)\api\redist\SolidWorks.Interop.sldworks.dll</HintPath>
  <Private>true</Private>  <!-- 必须为 true，否则 GAC 旧版优先 -->
  <EmbedInteropTypes>false</EmbedInteropTypes>
</Reference>
```

> ⚠️ 有些指南建议 "Private 设为 false"，这是**错误的**。开发阶段必须 `Private=true`，
> 否则 GAC 中的旧版 interop 会被加载，导致 API 方法签名不匹配。

### 13.9 复用已有 Tab 时按钮翻倍

**现象**：每次重启 SolidWorks 后，选项卡中的按钮翻倍（5 个变 10 个、15 个...）。

**[项目实测] 根因**：复用已有 Tab 时反复调用 `AddCommandTabBox()`，每次都新建按钮容器，旧容器里的按钮没被清除。问题出在 Box 管理，不是 Tab 复用本身。

**[待验证] 另一种解法**：复用 Tab 后遍历 `CommandTabBoxes()`，对每个旧 Box 调 `RemoveCommandTabBox()` 再重建。本项目早期尝试未达预期，但未做完整回归测试，不能判定为无效。

**[项目实测] 本项目采用的解法**：始终先删后建自有 Tab，只删名为 `AI Plugin Demo` 的 Tab。当前项目用这个方案在 SW2022 SP05 上验证通过。代价是用户对该 Tab 的自定义布局不会保留。

> Tab 不可见的真正原因是 `HasToolbar = false`（见 13.1），不是先删后建。
> 本项目的结论是"本项目验证有效"，不是"所有项目必须如此"。

---

## 十四、完整 register.bat 模板

以下模板包含所有必需步骤（regasm + SW Addins 键 + Assembly 版本修复 + CRLF 换行）：

```bat
@echo off
echo ========================================
echo  SolidWorks Addin Registration
echo ========================================
echo.

set REGASM=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\regasm.exe
set OBJ_DLL=D:\YourProject\src\YourAddin\obj\Release\net48\YourAddin.dll
set BIN_DLL=D:\YourProject\src\YourAddin\bin\Release\net48\YourAddin.dll
set CLSID={你的GUID}
set ADDIN_NAME=你的插件名

REM Copy obj to bin if bin is missing or empty
if not exist "%BIN_DLL%" (
    echo Copying DLL from obj to bin...
    copy "%OBJ_DLL%" "%BIN_DLL%"
) else (
    for %%A in ("%BIN_DLL%") do if %%~zA==0 (
        echo Bin DLL is empty, copying from obj...
        copy "%OBJ_DLL%" "%BIN_DLL%"
    )
)

echo.
echo [1/5] Unregistering old version...
"%REGASM%" "%BIN_DLL%" /unregister
echo.

echo [2/5] Registering new version...
"%REGASM%" "%BIN_DLL%" /codebase /tlb
echo.

echo [3/5] Fixing registry Assembly version...
REG ADD "HKLM\SOFTWARE\Classes\CLSID\%CLSID%\InprocServer32" /v Assembly /t REG_SZ /d "YourAddin, Version=1.0.0.2, Culture=neutral, PublicKeyToken=null" /f
echo.

echo [4/5] Registering SolidWorks Addin keys...
REG ADD "HKLM\SOFTWARE\SolidWorks\Addins\%CLSID%" /ve /t REG_DWORD /d 0 /f
REG ADD "HKLM\SOFTWARE\SolidWorks\Addins\%CLSID%" /v "Description" /t REG_SZ /d "%ADDIN_NAME%" /f
REG ADD "HKLM\SOFTWARE\SolidWorks\Addins\%CLSID%" /v "Title" /t REG_SZ /d "%ADDIN_NAME%" /f
echo.

echo [5/5] Cleaning old GroupID cache...
REG DELETE "HKCU\SOFTWARE\SolidWorks\SOLIDWORKS 2022\Addins\%CLSID%" /f 2>nul
echo.

echo ========================================
echo  Done! Please restart SolidWorks.
echo ========================================
pause
```

> **⚠️ 此文件必须使用 CRLF 换行符**（见 6.5 节）。

---

## 十五、完整 .csproj 模板

以下模板包含所有必需配置（net48、x64、interop Private=true、SW 安装目录）：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <RootNamespace>YourAddin</RootNamespace>
    <AssemblyName>YourAddin</AssemblyName>
    <OutputType>Library</OutputType>
    <PlatformTarget>x64</PlatformTarget>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <Deterministic>true</Deterministic>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
    <RegisterForComInterop>false</RegisterForComInterop>
    <UseWindowsForms>true</UseWindowsForms>
  </PropertyGroup>

  <PropertyGroup>
    <!-- 本机 SW 安装目录；根据实际路径调整 -->
    <SolidWorksInstallDir Condition="'$(SolidWorksInstallDir)' == ''">E:\SW2022\SOLIDWORKS</SolidWorksInstallDir>
  </PropertyGroup>

  <ItemGroup>
    <!-- ⚠️ Private 必须为 true，否则 GAC 旧版 interop 优先加载导致 Method not found -->
    <Reference Include="SolidWorks.Interop.sldworks">
      <HintPath>$(SolidWorksInstallDir)\api\redist\SolidWorks.Interop.sldworks.dll</HintPath>
      <Private>true</Private>
      <EmbedInteropTypes>false</EmbedInteropTypes>
    </Reference>
    <Reference Include="SolidWorks.Interop.swconst">
      <HintPath>$(SolidWorksInstallDir)\api\redist\SolidWorks.Interop.swconst.dll</HintPath>
      <Private>true</Private>
      <EmbedInteropTypes>false</EmbedInteropTypes>
    </Reference>
    <Reference Include="SolidWorks.Interop.swpublished">
      <HintPath>$(SolidWorksInstallDir)\api\redist\SolidWorks.Interop.swpublished.dll</HintPath>
      <Private>true</Private>
      <EmbedInteropTypes>false</EmbedInteropTypes>
    </Reference>
    <Reference Include="System.Drawing" />
  </ItemGroup>
</Project>
```

---

## 十六、电气工艺项目完整调用链（实战验证版）

以下是「电气工艺」插件经过 9 次调试验证的完整调用链，每一步都对应本指南中的具体章节：

```csharp
public bool ConnectToSW(object thisSW, int cookie)
{
    _swApp = (SldWorks)thisSW;
    _cookie = cookie;

    // ① 注册回调（第三章）
    _swApp.SetAddinCallbackInfo2(0, this, _cookie);

    // ② 获取 CommandManager（4.1）
    _cmdMgr = _swApp.GetCommandManager(_cookie);

    // ③ 清理旧 CommandGroup（4.2）
    try { _cmdMgr.RemoveCommandGroup2(MainCommandGroupId, true); } catch { }

    // ④ 创建 CommandGroup（4.4）— HasToolbar=true 是关键！
    int err = 0;
    var cmdGroup = _cmdMgr.CreateCommandGroup2(
        MainCommandGroupId, "电气工艺", "项目级二次开发功能入口",
        "项目级二次开发功能入口", -1, true, ref err);
    cmdGroup.HasMenu = true;
    cmdGroup.HasToolbar = true;  // ⚠️ 必须为 true（13.1）

    // ⑤ 设置图标（4.5）— 必须在 AddCommandItem2 之前
    SetupIconStrips(cmdGroup);  // 生成 16x16 和 24x24 BMP 条带

    // ⑥ 添加按钮（4.6）— Callback 必须是 void（13.7）
    AddToolbarCommand(cmdGroup, "项目信息", "...", 900011, nameof(OnProjectInfoClick), 0);
    AddToolbarCommand(cmdGroup, "主通路设计", "...", 900012, nameof(OnMainRouteDesignClick), 1);
    // ... 更多按钮

    // ⑦ 激活 CommandGroup（4.7）
    cmdGroup.Activate();

    // ⑧ 获取实际 CommandID（4.8）— 必须在 Activate 之后
    int[] commandIds = new int[5];
    for (int i = 0; i < 5; i++)
        commandIds[i] = cmdGroup.get_CommandID(i);

    // ⑨ 为每种文档类型创建 Tab（4.9 + 4.10）— 先删后建（4.3）
    int[] docTypes = {
        (int)swDocumentTypes_e.swDocPART,
        (int)swDocumentTypes_e.swDocASSEMBLY,
        (int)swDocumentTypes_e.swDocDRAWING
    };
    int[] textStyles = new int[5];
    for (int i = 0; i < 5; i++)
        textStyles[i] = (int)swCommandTabButtonTextDisplay_e.swCommandTabButton_TextBelow;

    foreach (int docType in docTypes)
    {
        // 先删（4.3）
        CommandTab? oldTab = _cmdMgr.GetCommandTab(docType, "电气工艺");
        if (oldTab != null) { _cmdMgr.RemoveCommandTab(oldTab); Marshal.ReleaseComObject(oldTab); }

        // 后建（4.9 + 4.10）
        CommandTab? cmdTab = _cmdMgr.AddCommandTab(docType, "电气工艺");
        if (cmdTab == null) continue;
        CommandTabBox? tabBox = cmdTab.AddCommandTabBox();
        if (tabBox == null) continue;
        tabBox.AddCommands(commandIds, textStyles);
    }

    return true;
}

// 回调方法：必须 public、无参、返回 void（4.6 + 13.7）
public void OnProjectInfoClick()
{
    if (_swApp == null) return;
    // ... 业务逻辑 ...
}

// 启用方法：必须 public、无参、返回 int（12.5）
public int OnMenuEnable() => 1;
```

**对应问题清单**：

| 步骤 | 指南章节 | 曾踩的坑 |
|------|---------|---------|
| ④ HasToolbar | 4.4 + 13.1 | 设为 false 导致 Tab 不显示 |
| ⑤ 图标 | 4.5 | imageIndex=-1 导致按钮不可见 |
| ⑥ Callback 签名 | 4.6 + 13.7 | 返回 int 导致点击无响应 |
| ⑧ CommandID | 4.8 | 未赋值给 _mainCommandIds |
| ⑨ 先删后建 | 4.3 + 13.9 | 复用 Tab 导致按钮翻倍 |
| .csproj | 6.6 + 13.8 | Private=false 导致 GAC 旧版 interop 加载 |
| register.bat | 6.4 + 13.4 | 缺少 SW Addins 注册表键 |
| register.bat | 6.5 + 13.3 | LF 换行导致脚本乱码 |
