# Komorebi Status

[![Windows](https://github.com/SoraShu/komorebi-status/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/SoraShu/komorebi-status/actions/workflows/windows.yml)
[![Release](https://img.shields.io/github/v/release/SoraShu/komorebi-status)](https://github.com/SoraShu/komorebi-status/releases/latest)
[![MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

[English quick start](docs/english.md) · [下载最新版](https://github.com/SoraShu/komorebi-status/releases/latest) · [构建与贡献](CONTRIBUTING.md)

把 [komorebi](https://github.com/LGUG2Z/komorebi) 的工作区、布局和当前堆叠放进 Windows 原生任务栏。开始菜单、固定应用、系统托盘和时钟保持原样。状态条跟随任务栏显示和隐藏，不占用桌面工作区。

![任务栏预览，展示七个工作区、BSP 布局和三个堆叠窗口](docs/images/taskbar-preview.png)

上图是预览模式在真实任务栏上的截图。连接后显示实际名称、窗口图标和标题，不会出现“预览”标记。

## 开始使用

在 Windows x64 上安装并配置 [komorebi](https://github.com/LGUG2Z/komorebi)。需要快捷键时另行安装 [whkd](https://github.com/LGUG2Z/whkd)。从 [GitHub Releases](https://github.com/SoraShu/komorebi-status/releases/latest) 下载以下任一版本。两者都包含 .NET 桌面运行时和简明使用说明。

| 版本 | 启动小工具 | 一起启动 komorebi 和 whkd |
| --- | --- | --- |
| 便携版 `*-portable.zip` | 完整解压后双击 `KomorebiStatus.exe` | 双击 `Start-with-whkd.cmd` |
| 安装版 `*.msi` | 安装后从开始菜单打开 **Komorebi Status** | 选择 **Komorebi Status with whkd** |

安装版仅供当前用户使用，程序目录为 `%LOCALAPPDATA%\Komorebi Status`。两个版本都不修改开机启动项。发布文件未做代码签名。可用 PowerShell 运行 `Get-FileHash .\文件名 -Algorithm SHA256`，与同一 Release 中的 `SHA256SUMS.txt` 对照。

启动时会复用已有进程，不传 `--bar`，不修改 komorebi 或 whkd 配置。关闭 komorebi 后小工具会等待重新连接。尚未连接时，点击任务栏上的 **启动 komorebi** 可选择启动方式，或先试用预览。

- 推荐 Windows 11 x64 原生任务栏。已在系统版本 10.0.26320 和 komorebi 0.1.41 上测试。竖排使用左右两侧的模拟任务栏窗口验证。
- 请使用和 Explorer、komorebi 相同的普通用户身份运行。启动入口会查找标准安装目录和 PATH 下的程序。
- 如果已有官方 bar 正在运行，请从原有启动方式移除 `--bar`。小工具不会主动结束其他程序。

## 操作

| 区域 | 点击 | 滚轮 |
| --- | --- | --- |
| 工作区 | 切换工作区。点击当前工作区展开全部工作区 | 在可见工作区之间循环 |
| 布局图标 | 展开九种布局，也可切换平铺、独占和浮动层 | 按菜单顺序循环切换布局 |
| 堆叠图标 | 点击其他窗口的图标直接切换，点击当前图标打开列表 | 在当前堆叠内切换 |
| 窗口标题或序号 | 展开完整堆叠，按标题和应用选择窗口 | 在当前堆叠内切换 |
| 更多选项（…） | 打开设置、暂停或恢复窗口管理、退出小工具 |  |

工作区的实色底表示当前选中，其他工作区下方的小点表示有窗口。按住 **Shift** 点击另一个工作区，可把当前平铺窗口组发送过去并留在原工作区。操作对象是整个容器，堆叠内的窗口会一起移动。

普通模式下，有多个堆叠窗口时，`2/3` 表示当前选中第 2 个，共 3 个。空间足够时直接展示最多四个快捷图标，窗口多时保持当前图标可见。真实连接下，列表还可锁定容器、将所有平铺窗口堆叠、移出当前窗口或拆分堆叠。操作可用性取决于当前窗口和工作区状态。

<p>
  <img src="docs/images/layouts.png" width="326" alt="九种布局和模式切换"/>
  <img src="docs/images/stack.png" width="326" alt="堆叠选择和锁定"/>
</p>

**紧凑模式**的堆叠区只显示应用图标，单窗口也显示实际应用图标。有多个窗口时，高亮框标出当前项。点击其他图标切换，点击当前图标展开完整列表。剩余空间不足时保留当前窗口和相邻图标，仍可滚轮切换。空工作区用空窗口图标占位。

![紧凑模式预览，三个窗口只显示图标，当前窗口标有高亮框](docs/images/compact.png)

悬停在工作区、布局、堆叠图标或更多选项上时，提示框会在任务栏外侧对准按钮居中显示。提示框朝桌面内侧弹出。提示框和任务栏之间留有随系统缩放调整的空隙。长窗口标题自动换行，紧凑模式也可以悬停查看标题。

![按实测位置合成的预览，布局提示位于任务栏上方](docs/images/hover.png)

点击任务栏按钮时，菜单对准该按钮，朝桌面内侧展开。靠近屏幕边缘时菜单向内移动，保证内容可见。右键打开的菜单按鼠标位置对齐。

右键点击状态条或托盘图标可打开设置。横排时位置可选自动、靠左、靠右，竖排时对应自动、靠上、靠下。外观可跟随系统或指定明暗。可以隐藏空工作区、改用数字编号、隐藏窗口标题或启用紧凑模式。设置仅保存到 `%LOCALAPPDATA%\KomorebiStatus\settings.json`。

<details>
<summary>工作区、设置和离线界面</summary>
<p>
  <img src="docs/images/workspaces.png" width="310" alt="工作区列表"/>
  <img src="docs/images/offline.png" width="310" alt="离线启动"/>
</p>
<p>
  <img src="docs/images/settings.png" width="310" alt="浅色设置"/>
  <img src="docs/images/dark.png" width="310" alt="深色设置"/>
</p>
</details>

## 左右停靠

系统任务栏停靠在屏幕左侧或右侧时，小工具会自动改为竖排，无需重启。它沿任务栏从上到下排列工作区、布局和堆叠，避开系统按钮和托盘。左侧任务栏的菜单和提示向右展开，右侧任务栏则向左展开。多屏可分别使用不同方向。小工具只跟随现有任务栏，不更改 Windows 的停靠设置。

- 名称放不下时，用该工作区的编号代替。悬停可查看原名。
- 窄栏里的堆叠只显示图标，选中项有高亮框。普通模式下，任务栏足够宽且打开「显示窗口标题」时，图标旁会显示标题。紧凑模式始终只显示图标。
- 高度不足时，优先保留当前工作区和窗口。只剩一个按钮时，点击进入面板即可查看布局和堆叠。右键仍可打开设置。

![模拟竖排效果，左侧为普通模式，右侧为紧凑模式](docs/images/vertical.png)

## 常见问题

**任务栏没空位怎么办？** 小工具会定期检查空位，空间不足时逐步收起标题、布局文字和工作区名称。如果所有可显示状态条的任务栏都放不下最小按钮，小工具会提示一次，出现空位时自动恢复。此时可以从托盘图标操作，图标也可能在折叠菜单里。

**打开开始菜单或搜索时会怎样？** Windows 有时会暂时停止提供任务栏按钮的位置。只要任务栏本身没变，已显示的状态条就会留在原位，读数恢复后再刷新内容。如果这时刚启动小工具，或 Explorer 刚重建任务栏，小工具会等到能确认空位后再显示，期间可以用托盘图标。

**为什么没有显示预期的窗口？** 这里显示的是当前聚焦容器的堆叠，和整个工作区内的窗口总数可能不同。浮动、独占和最大化窗口会单独识别。没有可用应用图标时，使用文字或通用图标。多显示器按句柄和屏幕坐标匹配，只在存在 Windows 任务栏且能匹配到 komorebi 显示器时显示。

**快捷键还有效吗？** 小工具不注册全局快捷键。现有 whkd 绑定保持不变。使用默认示例绑定时，`Alt + 1…7` 可切换工作区，`Alt + [` 和 `Alt + ]` 切换堆叠窗口，`Alt + P` 暂停或恢复。在暂停状态下需先恢复再切换工作区或布局。

**无法连接怎么办？** 在终端运行 `komorebic check` 和 `komorebic state`，确认服务已经启动且当前用户能读取状态。默认连接 `%LOCALAPPDATA%\komorebi\komorebi.sock`，通过本地命名管道接收通知，订阅不可用时改为定期查询。窗口标题只在内存中用于显示，不写入设置或上传。切换工作区、堆叠或图层时，若启用了鼠标跟随焦点，会在指令批次中暂时关闭并恢复此选项，方便继续用滚轮操作。

**如何更新或卸载？** 右键状态条，选择“退出小工具”。这只结束小工具，不停止 komorebi 和 whkd。便携版可直接删除解压目录，安装版请从 Windows 的“已安装的应用”中卸载。升级前先退出小工具，保留的设置将在下次启动时继续使用。需要清除偏好设置时，可删除上面列出的设置文件。

## 启动参数

从发布目录运行。

```powershell
.\KomorebiStatus.exe
.\KomorebiStatus.exe --start
.\KomorebiStatus.exe --start --whkd
.\KomorebiStatus.exe --demo
.\KomorebiStatus.exe --exit
```

依次为只启动小工具、同时启动 komorebi、同时启动 komorebi 和 whkd、使用模拟数据、退出小工具。预览模式不会向窗口管理器发送窗口操作指令。每个会话只运行一个实例。已有实例时直接运行程序可打开设置，使用预览参数前请先退出已有实例。

## 开发

项目使用 C#、.NET 8、WPF、Win32 和 UI Automation。源码位于 [src](src/KomorebiStatus)，[tests](tests/KomorebiStatus.Tests) 包含离线测试和可选桌面检查。参阅[构建与贡献指南](CONTRIBUTING.md)了解本地运行、打包以及发布流程。

## 实现参考

- [komorebi 客户端协议](https://github.com/LGUG2Z/komorebi/blob/v0.1.41/komorebi-client/src/lib.rs) 与 [官方工作区组件](https://github.com/LGUG2Z/komorebi/blob/v0.1.41/komorebi-bar/src/widgets/komorebi.rs)
- [TaskbarLyrics](https://github.com/ANYNC/TaskbarLyrics) 的任务栏嵌入和空位检测思路。此项目通过 HwndSource 直接创建透明子窗口，挂在 Explorer 的任务栏上，不注入 DLL，不替换系统任务栏。Windows 没有为这种嵌入提供稳定的公开插件接口，系统更新或第三方任务栏改造可能影响显示。

## 许可

Komorebi Status 使用 [MIT 许可证](LICENSE)。它是独立的第三方项目。发布包包含 .NET 运行时及相应的第三方声明。komorebi 和 whkd 需另行安装，分别适用各自的[许可条款](https://github.com/LGUG2Z/komorebi#license)与[项目许可](https://github.com/LGUG2Z/whkd#license)。
