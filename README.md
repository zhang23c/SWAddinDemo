# SWAddinDemo — SolidWorks 插件开发脚手架

SWAddinDemo 是一个 SolidWorks COM 插件示例，用来演示如何在 CommandManager 中创建选项卡、添加按钮、响应点击，并完成插件注册与加载。它在零件、装配体、工程图三种文档环境中都能工作，可作为开发实际功能插件的起点。

## 功能

- 标准 COM 插件注册与生命周期管理
- 在 CommandManager 中创建名为 `AI Plugin Demo` 的选项卡
- 一个测试按钮，点击后弹出消息框
- 自动生成按钮图标（16×16 和 24×24 像素的 BMP 条带）
- 文件日志，输出到 `%ProgramData%\SWAddinDemo\log.txt`
- 一键挂载脚本：编译、注册、启动 SolidWorks
- 卸载时清理 COM 注册和 SolidWorks 插件注册表项

## 环境要求

| 项目 | 要求 |
|---|---|
| 操作系统 | Windows 10 或 Windows 11 |
| 运行时 | .NET Framework 4.8 |
| SolidWorks | 2019 及以上版本；开发环境为 SW2022 |
| 构建工具 | Visual Studio 2019/2022，或 .NET SDK |
| 权限 | 注册 COM 组件需要管理员权限 |

## 项目结构

```
SWAddinDemo/
├── SWAddinDemo.sln
├── README.md
├── src/SWAddinDemo/
│   ├── SWAddinDemo.csproj                 # 项目配置，含 SolidWorksInstallDir 变量
│   ├── Core/SwAddin.cs                    # 插件入口，实现 ISwAddin 接口
│   ├── Commands/
│   │   ├── CommandManagerSetup.cs         # 命令组创建、图标生成、选项卡管理
│   │   ├── TabManager.cs                  # 选项卡与按钮分组的创建、COM 释放
│   │   └── SampleCommand.cs               # 按钮点击回调
│   ├── Utils/Logger.cs                    # 文件日志
│   └── Properties/AssemblyInfo.cs         # COM 元数据
├── scripts/
│   ├── one_click_mount.bat                # 编译 → 注册 → 启动 SolidWorks
│   ├── one_click_uninstall.bat            # 反注册 → 删注册表 → 清日志
│   ├── register.bat                       # 仅注册 COM 组件
│   └── unregister.bat                     # 仅反注册 COM 组件
├── lib/                                   # SolidWorks Interop DLL 备份
└── docs/
    └── SolidWorks插件CommandTab开发指南.md  # API 签名、踩坑记录与完整模板
```

## 快速开始

### 方式一：一键挂载

1. 关闭正在运行的 SolidWorks。
2. 以管理员身份运行 `scripts\one_click_mount.bat`。
3. 脚本依次执行：编译 Release/x64 版本、注销旧 COM 组件、注册新 DLL、写入 SolidWorks 插件注册表项、启动 SolidWorks。
4. 在 SolidWorks 中选择 **工具 > 插件**，勾选 `SWAddinDemo`。
5. 打开任意零件、装配体或工程图文档，功能区出现 **AI Plugin Demo** 选项卡。

### 方式二：手动构建

```bash
dotnet build src/SWAddinDemo/SWAddinDemo.csproj -c Release -p:Platform=x64
scripts\register.bat
```

`register.bat` 需要管理员权限。

### 指定 SolidWorks 安装目录

项目通过 `SolidWorksInstallDir` 属性定位 Interop DLL，默认值为 `E:\SW2022\SOLIDWORKS`。在其他机器上构建时覆盖它：

```bash
dotnet build src/SWAddinDemo/SWAddinDemo.csproj -c Release -p:Platform=x64 -p:SolidWorksInstallDir="C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS 2022"
```

也可以把 `lib\` 目录里的 Interop DLL 复制到目标机器后修改项目引用。

## 添加按钮

添加一个新按钮需要四步。

### 1. 写回调方法

在 `SwAddin.cs` 中添加方法。方法必须是 `public`、无参、返回 `void`：

```csharp
public void OnMyNewButtonClick()
{
    MessageBox.Show("按钮已触发");
}
```

### 2. 注册命令项

在 `CommandManagerSetup.cs` 的 `AddCommandItems()` 中添加：

```csharp
// 参数顺序：(名称, 位置, 状态栏提示, 悬浮提示, 图标索引, 回调, 启用方法, UserID, 按钮类型)
int itemIndex = _cmdGroup.AddCommandItem2(
    "My New Button",
    1,
    "状态栏提示",
    "悬浮提示",
    0,
    "OnMyNewButtonClick",
    "",
    0,
    (int)(swCommandItemType_e.swToolbarItem | swCommandItemType_e.swMenuItem));
```

`AddCommandItem2` 的返回值是组内索引。用这个索引调用 `get_CommandID(itemIndex)` 拿到 SolidWorks 分配的真实命令 ID。

### 3. 把命令加入选项卡

在 `TabManager.cs` 的 `CreateTab()` 中，把新按钮的命令 ID 加入 `commandIds` 数组：

```csharp
int[] commandIds = new int[] { existingButtonId, newButtonId };
```

图标条按按钮数量生成。按钮增加一个，`CreateIconStrip()` 的图标条带数量相应增加。

### 4. 重新构建并注册

```bash
dotnet build src/SWAddinDemo/SWAddinDemo.csproj -c Release -p:Platform=x64
scripts\one_click_mount.bat
```

## 验证挂载是否成功

查看日志：

```bash
type %ProgramData%\SWAddinDemo\log.txt
```

一次成功的加载包含以下关键行：

```
AddCommandItem2: itemIndex=0
Resolved command ID for itemIndex=0: 41678
Creating tab 'AI Plugin Demo' for document type 1...
AddCommands result: True
SWAddin.ConnectToSW: Completed successfully
```

三种文档类型（零件=1、装配体=2、工程图=3）都要出现 `AddCommands result: True`。点击按钮后应出现 `SampleCommand.OnSampleButtonClick invoked` 和 `completed successfully`。

调试断点：Visual Studio → **调试 > 附加到进程** → 选择 `SLDWORKS.exe`。

## 关键约束

| 约束 | 说明 |
|---|---|
| `AddCommandItem2` 第 8/9 参数 | 第 8 位是 `UserID`，不用时传 `0`；第 9 位才是 `swCommandItemType_e` 按钮类型。传反会导致按钮类型失效 |
| `get_CommandID` 的参数 | 接收 `AddCommandItem2` 返回的组内索引，不是 `UserID` |
| 回调方法签名 | `public`、无参、返回 `void`；返回 `int` 会导致点击无响应且不报错 |
| 回调方法名 | 只写纯方法名，例如 `"OnMyNewButtonClick"`；加类名前缀会导致回调找不到 |
| `HasToolbar` | 必须为 `true`；设为 `false` 时选项卡完全不显示，且日志无错误 |
| 选项卡重建 | 每次启动先删后建名为 `AI Plugin Demo` 的选项卡，避免按钮重复。只删本插件名字的选项卡，不碰用户其他选项卡 |
| 初始化失败 | `SetAddinCallbackInfo2` 或 `Initialize` 返回 `false` 时，`ConnectToSW` 返回 `false`，不对外报告加载成功 |
| 批处理换行 | 所有 `.bat` 文件使用 CRLF 换行，LF 会导致脚本乱码 |

## 已知问题与修复记录

| # | 问题 | 处理方式 |
|---|---|---|
| 1 | Interop DLL `Private=false` 导致 GAC 旧版优先加载，报 `Method not found` | 改为 `Private=true` 并关闭 `EmbedInteropTypes` |
| 2 | 复用已有选项卡导致每次重启按钮翻倍 | 按选项卡名称先删后建 |
| 3 | `AddCommandItem2` 参数顺序错误 | 第 8 位传 `UserID=0`，第 9 位传按钮类型 |
| 4 | `get_CommandID` 硬编码传 `0` | 改用 `AddCommandItem2` 返回的索引 |
| 5 | 初始化失败仍返回加载成功 | `ConnectToSW` 检查返回值，失败返回 `false` |
| 6 | `CreateTabs` 返回值被丢弃 | 统计成功数，全部失败时初始化失败 |
| 7 | 一键挂载脚本漏写 SolidWorks 插件注册表项 | 补上三个 `reg add` 命令 |
| 8 | 卸载脚本漏删注册表项 | 补上 `reg delete` |
| 9 | Interop DLL 路径写死为本机目录 | 改用 `SolidWorksInstallDir` 属性，构建时可覆盖 |

更多 API 细节和踩坑记录见 `docs/SolidWorks插件CommandTab开发指南.md`。

## 兼容性

| SolidWorks 版本 | 状态 |
|---|---|
| 2019 – 2021 | 预计兼容，未逐版本验证 |
| 2022 | 已验证 |
| 2023 – 2024 | 预计兼容，未逐版本验证 |

## 许可证

本项目作为插件开发脚手架和参考实现提供。
