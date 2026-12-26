Komorebi Status · Windows x64
https://github.com/SoraShu/komorebi-status

使用前
  发行包自带 .NET 桌面运行时。窗口管理器 komorebi 和快捷键工具 whkd 需要单独安装。
  https://github.com/LGUG2Z/komorebi
  https://github.com/LGUG2Z/whkd

启动
  便携版请先完整解压。双击 KomorebiStatus.exe 或在开始菜单中选择 Komorebi Status。
  使用 Start-with-whkd.cmd 或开始菜单中的 Komorebi Status with whkd 可一起启动
  komorebi 和 whkd。不会启动官方 bar，也不会修改开机启动项。
  尚未配置 komorebi 时，可点击“启动 komorebi”并选择“试用预览”。

操作
  点击当前工作区查看列表，点击其他工作区切换。按住 Shift 点击可发送当前窗口组。
  点击布局图标选择布局，点击堆叠内的图标切换窗口，点击当前图标展开列表。
  在工作区、布局、堆叠区域使用滚轮可循环切换。左右停靠的任务栏会自动显示竖排。
  右键状态条或托盘图标可打开设置、暂停和恢复窗口管理，或退出小工具。
  位置、外观和紧凑模式等偏好保存在 %LOCALAPPDATA%\KomorebiStatus\settings.json。

更新和卸载
  更新前先从设置退出小工具。便携版可替换或删除解压目录。
  安装版可运行新版 MSI 升级，也可在 Windows 的“已安装的应用”中卸载。
  卸载保留个人设置，不会卸载 komorebi 或 whkd。

MIT License · 详见 LICENSE。运行时许可和第三方声明见 THIRD-PARTY-NOTICES.txt。
