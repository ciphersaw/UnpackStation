<div align="center">

<img src="docs/assets/UnpackStation-banner.png" alt="UnpackStation" width="1200" />

**无需运行安装程序，即可将 Windows 安装包解包到指定目录。**

便携式 WPF 工具，支持 Inno Setup、MSI、NSIS、CAB SFX 和压缩包；无需安装、
无需管理员权限，解包出的内容绝不会被执行。

[![release](https://img.shields.io/github/v/release/ciphersaw/UnpackStation?style=flat-square)](https://github.com/ciphersaw/UnpackStation/releases)
[![平台：Windows x64](https://img.shields.io/badge/Platform-Windows_x64-0078D6?style=flat-square&logo=windows&logoColor=white)](#构建运行测试与发布)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![便携](https://img.shields.io/badge/Portable-self--contained-2EA44F?style=flat-square)](#构建运行测试与发布)
[![引擎](https://img.shields.io/badge/Engines-Inno%20Setup%20%7C%20MSI%20%7C%207z-6F42C1?style=flat-square)](#功能概览)
[![不执行安装包](https://img.shields.io/badge/Installer%20execution-never-EA4C38?style=flat-square)](#功能概览)
[![Stars](https://img.shields.io/github/stars/ciphersaw/UnpackStation?style=flat-square&logo=github)](https://github.com/ciphersaw/UnpackStation/stargazers)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow?style=flat-square)](LICENSE)
[![GitHub](https://img.shields.io/badge/GitHub-ciphersaw%2FUnpackStation-181717?style=flat-square&logo=github&logoColor=white)](https://github.com/ciphersaw/UnpackStation)

[English](README.md) · 简体中文

[功能概览](#功能概览) · [使用方法](#使用方法) · [前置条件：.NET 10 SDK](#前置条件net-10-sdk) · [构建、运行、测试与发布](#构建运行测试与发布) · [测试](#测试) · [许可声明](#许可声明)

</div>

---

## 功能概览

支持的安装包格式及其处理方式：

- `.exe` 包：通过 `Inno Setup Setup Data` 签名识别 Inno Setup 安装程序，并使用随附的
  `engines/innoextract/x64/innoextract.exe` 解包（1.13.0，zlib/libpng 许可；绝不运行安装程序）。
  其他 exe 包通过动态加载随附的 `engines/7z/x64/7z.dll`（7-Zip 26.01 x64）按内容探测
  NSIS / CAB SFX / 通用 SFX / 7z / zip。无需 COM 注册，也无需系统安装 7-Zip。
- `.msi` 包：调用系统 `msiexec /a` 执行管理安装，以正确处理内嵌和外部 CAB 文件。
- 不支持的格式会给出明确原因，而不是猜测；InstallShield 仍会报告为不支持。

## 使用方法

<p align="center">
  <img src="docs/assets/UnpackStation-main-window.png" alt="未选择安装包时的 UnpackStation 主界面" width="1080" />
</p>

上图是尚未选择安装包时的主界面。截图以英文界面为例，下面使用简体中文界面对应的
名称，按界面从上到下说明操作流程：

1. **选择安装包**：将 `.exe` / `.msi` 拖到顶部的“将安装包拖到这里，或单击选择文件”区域，
   或单击该区域浏览并选择文件；右侧是 **设置** 按钮。
2. **查看包信息**：选中文件后，中间的 **包信息** 区域会显示从安装包探测到的
   **格式**、**引擎**、**条目数** 和 **安装路径**。
3. **确认输出目录**：检查 **输出目录** 输入框，也可单击 **浏览** 手动选择。初始值由安装包
   自身的安装位置推导，每次解包前仍可修改。
4. **开始解包**：单击 **开始解包**。按钮下方的状态文字和进度条会显示当前阶段，
   初始为 **就绪**；**取消** 可中止正在进行的解包，成功后可单击 **打开输出目录**。
5. **查看日志**：下方 **日志** 区域记录启动、引擎和安全检查信息，右上角提供
   **复制诊断信息** 和 **清空**。

### 界面设置

界面提供英文和简体中文两种语言。单击顶部拖放横条右侧的齿轮按钮打开设置窗口，
在 **语言** 下拉框中切换即可立即生效；选择同时保存到
带格式化的 `%LOCALAPPDATA%\UnpackStation\settings.json`，下次启动时自动沿用。如果没有保存过选择，
仅当系统界面语言为中文时才默认使用中文。

界面文本（提示、状态、关于窗口和崩溃报告）支持中英文切换；引擎给出的兼容性说明与
底层诊断日志保留原始技术文本，便于排错。同一个设置窗口中也提供 **关于** 入口，点击后
打开原有的关于窗口。

### 默认解压路径

设置窗口中的 **默认解压路径** 决定以后选择安装包时输出目录的基准位置，有两种模式：

- **跟随安装包目录**：默认选项，使用安装包所在目录，只需选择、无需填写。
- **自定义路径**：指定一个上级目录，例如 `D:\Program Files`，解压结果放在
  `D:\Program Files\nodejs` 这样以包名命名的子目录中。路径为空或无效时暂时按跟随安装包目录处理。

该设置立即生效（已手动修改过的输出目录不会被覆盖），与语言选择一起保存到同一个
`settings.json`；主界面中的输出目录仍可随时手动修改。

### 解包行为与安全

默认输出目录由安装包自身的安装位置推导，并直接指向**实际包含解包结果的目录**。
输出目录中已存在的文件会被跳过，不会被覆盖。

所有引擎共用一个带主题的进度条（阶段 + 百分比），但各自保留自然的计量单位：
Inno Setup 用 `innoextract --list` 的条目数作为分母，MSI 用 `File` 表行数作为分母，
7z 通过归档回调报告已写入字节数。如果无法取得分母，进度条会保持不确定状态，而不会
编造百分比。无论使用哪种引擎，进度日志都限制为每 5% 一行。

NSIS 安装程序会跳过其运行时插件和临时文件（`$PLUGINSDIR`、`$TEMP`），只解包真实安装
会产生的文件，并保持相同目录结构。Inno Setup 使用 `innoextract -m` 排除临时文件，让
`app\` 负载直接出现在所选输出目录中。选中文件时也会执行同一套只读列举，因此 Inno Setup
包同样能自动推导默认输出目录，而不是回退到源文件所在目录。

当包内没有单一顶层目录时，隔离目录名取自安装程序自身的应用名：Inno Setup 通过
`innoextract --info` 读取 AppName，其他 EXE 包回退到 PE 版本资源
（`ProductName` / `FileDescription`）。只有两者都不可用时才使用安装文件名。

安全性：路径穿越防护（含符号链接和目录联接）、解压炸弹防护（超过 20 GB 或 100,000
个文件时中止）、为解包出的可执行文件添加 Mark of the Web、标准用户权限
（`asInvoker`，不提权）、PerMonitorV2 DPI 感知和长路径支持。本工具绝不运行它解包出的
任何内容。

失败时，可单击日志右上角的 **复制诊断信息** 获取源路径、引擎、退出码 / HRESULT、
异常和警告。未处理的异常还会写入 `%LOCALAPPDATA%\UnpackStation\crash.log`。

## 前置条件：.NET 10 SDK

本项目目标框架为 `net10.0-windows`（WPF），因此下一节中的所有命令在开发机器上都需要
.NET 10 SDK。目标机器不需要它：发布的应用是自包含的。

检查是否已安装：

```bash
dotnet --info
```

如果找不到 `dotnet`，请使用官方安装程序安装 Windows x64 .NET 10 SDK（其中包含 WPF
所需的 Windows Desktop 目标包），或将 SDK 压缩包解压到任意目录，例如
`%USERPROFILE%\.dotnet`。对于解压版 SDK，请将该目录加入用户 `PATH`，以便在任意终端中使用
`dotnet`：

```powershell
$sdk = Join-Path $env:USERPROFILE '.dotnet'
$userPath = [Environment]::GetEnvironmentVariable('Path', 'User')
$parts = @($userPath -split ';' | Where-Object { $_ })
if ($parts -notcontains $sdk) {
    [Environment]::SetEnvironmentVariable('Path', (($parts + $sdk) -join ';'), 'User')
}
```

之后请打开**新的**终端 —— 正在运行的终端仍使用旧的 `PATH` —— 并再次运行
`dotnet --info`。如果不想修改 `PATH`，也可以在下面每条命令中都使用 SDK 的完整路径，
例如 `& "$env:USERPROFILE\.dotnet\dotnet.exe" run --project src/UnpackStation.csproj`。

## 构建、运行、测试与发布

以下命令均在仓库根目录执行，并假设 `.NET 10 SDK` 已作为 `dotnet` 可用（见上面的
**前置条件**）。默认构建会把 `engines/` 复制到 exe 旁边；单文件发布则会嵌入引擎。
`EngineFiles` 同时支持这两种布局。

### `dotnet run` —— 开发并启动

```bash
dotnet run --project src/UnpackStation.csproj
```

一步完成还原、构建 Debug 配置并启动 WPF 窗口。修改代码时用这条命令最快看到效果，
且无需发布步骤 —— SDK 会提供运行时。需要 Release 配置时加上 `-c Release`；在终端中按
`Ctrl+C` 或关闭窗口即可停止。构建出的 `src/bin/Debug/net10.0-windows/UnpackStation.exe`
也可以直接启动。由于 `dotnet run` 会先重新构建，请先关闭正在运行的实例：运行中的进程
会锁定 exe 及其 dll，导致构建失败。

### `dotnet build` —— 仅编译

```bash
dotnet build UnpackStation.sln -c Debug
```

编译解决方案中的两个项目并报告编译错误，但不启动应用。适合快速检查整个解决方案是否
仍能构建，或只需要 `src/bin/` 下的二进制文件时使用。

### `dotnet test` —— 运行测试

```bash
dotnet test UnpackStation.sln -c Debug
```

构建解决方案并运行 `tests/` 中的 xUnit 测试套件。修改解包、MSI 或路径处理代码后，
以及提交前都应运行。测试样例见下面的 **测试** 一节。

### `dotnet publish` —— 生成发布包

支持两种自包含的 win-x64 发布。`PackRelease.cs` 会发布并打包到 `dist/` 下的 zip。

| 模式 | 命令 | 产物 |
|---|---|---|
| 便携版（默认） | `dotnet run PackRelease.cs` | `dist/UnpackStation-v1.0.0-win-x64-portable.zip` |
| 单 exe | `dotnet run PackRelease.cs -- --mode single` | `dist/UnpackStation-v1.0.0-win-x64-single.zip` |
| 两者 | `dotnet run PackRelease.cs -- --mode all` | 上述两个 zip |

每次打包都会在 `dist/` 生成 `SHA256SUMS.txt`，记录本次产物各 zip 的 SHA-256 摘要，
采用 GNU `sha256sum -c` 兼容格式。在 `dist/` 目录下即可校验下载完整性：

```bash
sha256sum -c SHA256SUMS.txt        # Linux / macOS / Git Bash
dotnet run PackRelease.cs -- --verify   # 无需外部工具
```

`--single-file` 和 `--all` 分别是 `--mode single` 和 `--mode all` 的别名。每种模式都会
先删除旧输出，再重新发布到 `publish-portable/` 或 `publish-single/`，确保 zip 中不会混入
过期的可执行文件。自定义发布目录必须已经存在，并按原样打包。`--mode all` 对两种布局
都使用默认路径。若要覆盖单一布局的路径：

```bash
dotnet run PackRelease.cs -- --mode portable <publishDir> <outputZip>
dotnet run PackRelease.cs -- --mode single <publishDir> <outputZip>
```

便携版中，`7z.dll` 和 `innoextract.exe` 保留在 exe 旁边的 `engines/...` 下，可按其许可
替换。单 exe 版会将其内嵌，首次使用时释放到
`%LOCALAPPDATA%\UnpackStation\runtime\<hash>\engines\...`，通过 SHA-256 校验，后续运行
会复用。由于只提供 x64 引擎，项目固定使用 `<PlatformTarget>x64</PlatformTarget>`。
`dist/`、`publish-portable/` 和 `publish-single/` 是构建产物，已被 git 忽略。

## 测试

集成测试样例由 `tests/TestFixtures.cs` 在运行时生成，因此仓库中不跟踪二进制测试样例。
测试套件中少量刻意使用的非 ASCII 字符串字面量是 Unicode 路径输入数据，不是界面文本。

## 许可声明

UnpackStation 本身采用 [MIT 许可](LICENSE)。应用“关于”窗口中显示以下第三方声明。
本工具不使用 innounp（GPLv3），不复制 UniExtract2 代码，也没有 GPL/AGPL 依赖。

### 7-Zip（LGPL）

1. **本软件通过动态加载方式使用 7-Zip 的部分功能**（`7z.dll`）。
2. **7-Zip 采用 GNU LGPL 许可**（部分代码受 unRAR 限制或采用 BSD 许可）。
3. **7-Zip 源代码见 [www.7-zip.org](https://www.7-zip.org)。**

发布包附带 `engines/7z/License.txt`；该文件是 `7z.dll` 二进制再分发的权威依据。

### innoextract（zlib/libpng）

1. **Inno Setup 包由随附的 innoextract 1.13.0 通过子进程解包**；安装程序本身绝不运行。
2. **innoextract 采用 zlib/libpng 许可**，属于宽松许可，不是 GPL/AGPL。
3. **源代码：** [github.com/crazy-max/innoextract](https://github.com/crazy-max/innoextract)，
   即 Daniel Scharrer 的 innoextract 的分支。

发布包附带 `engines/innoextract/LICENSE.txt`；该文件是 `innoextract.exe` 二进制再分发的
权威依据。
