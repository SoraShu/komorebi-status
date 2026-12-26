# 构建与贡献

欢迎提交 Issue 和 Pull Request。报告显示问题时，请附上 Windows 和 komorebi 版本、任务栏停靠方向、缩放比例、显示器数量及复现步骤。截图或日志中请遮盖个人窗口标题和本机路径。

## 项目结构

| 路径 | 内容 |
| --- | --- |
| `src/KomorebiStatus/Komorebi` | 本地通信、状态解析、指令和预览数据 |
| `src/KomorebiStatus/Shell` | 原生任务栏探测、空位计算和子窗口 |
| `src/KomorebiStatus/UI` | WPF 控件、弹出面板和图标 |
| `tests/KomorebiStatus.Tests` | 独立测试程序，失败时返回非零退出码 |
| `scripts`、`installer` | PowerShell 发布脚本和 WiX 安装包 |
| [Windows 工作流](.github/workflows/windows.yml) | 构建、测试、验证安装和附加发行文件 |

## 编译与验证

在 Windows x64 上安装 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（8.0.4xx）和 [PowerShell 7](https://github.com/PowerShell/PowerShell)。从仓库根目录运行以下命令。默认测试使用模拟服务，无需运行 komorebi。

```powershell
dotnet build .\KomorebiStatus.sln -c Release
dotnet run --project .\tests\KomorebiStatus.Tests -c Release --no-build
dotnet run --project .\src\KomorebiStatus -c Release --no-build -- --demo
```

默认测试检查通信、断线重连、状态解析、指令、空间分配、任务栏读数缺失时的处理，以及不同屏幕坐标和缩放比例下的提示框位置。试用预览前请先退出当前运行的小工具。另有五组可选桌面检查。

```powershell
dotnet run --project .\tests\KomorebiStatus.Tests -c Release --no-build -- --probe
dotnet run --project .\tests\KomorebiStatus.Tests -c Release --no-build -- --desktop
dotnet run --project .\tests\KomorebiStatus.Tests -c Release --no-build -- --sides
dotnet run --project .\tests\KomorebiStatus.Tests -c Release --no-build -- --live
dotnet run --project .\tests\KomorebiStatus.Tests -c Release --no-build -- --live-pause
```

- `--probe` 检查真实任务栏的停靠方向、尺寸和空位。
- `--sides` 在两侧临时创建测试窗口，隐藏并恢复测试按钮以检查空位识别，同时检查竖排布局、停靠方向切换、点击、滚轮、菜单和提示位置，不改系统任务栏。
- `--desktop` 短暂嵌入模拟组件，验证点击、滚轮、菜单对齐、紧凑图标和焦点。测试会直接打开提示框，测量它和任务栏之间的距离，检查长标题换行和刷新后关闭提示的行为。组件、菜单和提示图像保存在 `.local`。测试假设有足够空位显示完整控件，并且测试期间前台窗口未变化。
- `--desktop` 和 `--sides` 还会回放打开开始菜单时任务栏按钮读数暂时消失的情况，检查子窗口是否保持可见且位置不变、内容能否在读数恢复后更新，以及任务栏确实满载时是否只提示一次。
- `--live` 要求已启动且未暂停的 komorebi，验证查询、通知订阅、显示器匹配和解除订阅，不修改工作区。
- `--live-pause` 会在实际运行的 komorebi 上短暂暂停并立即恢复，验证状态和错误通知。已暂停的会话不会被修改。

## 本地打包

```powershell
.\scripts\publish.ps1
.\scripts\publish.ps1 -SelfContained
.\scripts\package.ps1
```

第一条命令将需要 .NET 8 桌面运行时的精简版写到 `dist`，第二条命令生成自包含的 `artifacts\standalone`。请先退出正在使用目标目录的旧实例。第三条命令可单独运行，它会还原项目固定版本的 WiX 工具，生成自包含的 ZIP、MSI 和 `SHA256SUMS.txt`，输出到 `artifacts\release\<版本号>`。首次构建需要访问 NuGet。

安装包面向当前用户。WiX 的 `UpgradeCode` 和组件 GUID 应保持稳定。脚本对 MSI 运行一致性检查，跳过仅针对每台机器安装的 ICE91。CI 还会在干净的 Windows 环境运行 `scripts/test-install.ps1`，实际安装、核对 ZIP 内文件与快捷方式、启动程序并卸载。

## 发布

1. 把 `src/KomorebiStatus/KomorebiStatus.csproj` 的 `Version` 设为 `X.Y.Z`，同步将 `app.manifest` 的 `assemblyIdentity` 设为 `X.Y.Z.0`，在 `docs/releases` 添加版本说明。
2. 合并到 `main`，确认 Windows 构建及安装测试通过。也可在 Actions 手动运行工作流以下载测试包。
3. 在 GitHub Releases 中以相同提交创建标签 `vX.Y.Z`，填写说明并发布。单独推送标签不会发布文件。
4. `release.published` 会按该标签重新构建，并在校验通过后上传便携 ZIP、MSI 和校验文件。只有上传任务有仓库内容写入权限。工作流使用 GitHub 提供的临时令牌，无需自行配置密钥。

若版本与标签不符，工作流会停止。上传中断时可重跑对应的发布任务，同名资产会被替换。此流程依赖 Release 发布后允许附加资产。
