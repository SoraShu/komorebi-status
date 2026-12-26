# Komorebi Status

[中文](../README.md) · [Downloads](https://github.com/SoraShu/komorebi-status/releases/latest) · [MIT license](../LICENSE)

See workspaces, switch layouts and focus stacked windows directly in the native Windows taskbar. The current interface is in Simplified Chinese.

![Workspaces, layout and stacked windows](images/taskbar-preview.png)

## Quick start

Install and configure [komorebi](https://github.com/LGUG2Z/komorebi) on Windows x64. Install [whkd](https://github.com/LGUG2Z/whkd) separately if you use it for keyboard shortcuts. Both release packages include the .NET desktop runtime.

| Package | Start the widget | Start the widget, komorebi and whkd |
| --- | --- | --- |
| Portable ZIP | Extract the archive and run `KomorebiStatus.exe` | Run `Start-with-whkd.cmd` |
| Per-user MSI | Open **Komorebi Status** in the Start menu | Open **Komorebi Status with whkd** |

The app reuses running processes, leaves your configuration and startup settings alone, and omits `--bar` when starting komorebi. To try the interface with sample data, exit the running widget and launch `KomorebiStatus.exe --demo`. Release binaries are unsigned. Each release includes SHA-256 checksums.

## Controls

- Click a workspace to focus it. Click the current workspace for the full list. Shift-click another workspace to send the focused container there.
- Click the layout icon to choose one of nine layouts or change the tiling mode.
- Click a window icon to focus it or click the active icon to show the stack. Scroll over any of these three sections to cycle through entries.
- Right-click the strip or tray icon for settings. **紧凑模式** toggles compact mode. **退出小工具** exits the widget without stopping komorebi or whkd.

The strip follows the taskbar edge. If there is no room, use the tray icon. Vertical placement was tested with simulated taskbar windows. Windows updates and shell modifications can affect embedding.

![Vertical taskbars in normal and compact modes](images/vertical.png)

## Update or remove

Exit the widget first. Replace the extracted portable folder or run the new MSI. To uninstall the MSI, use **Installed apps** in Windows Settings. Preferences remain in `%LOCALAPPDATA%\KomorebiStatus\settings.json`.

This is an independent MIT-licensed project. The external tools retain their own licenses. See [CONTRIBUTING.md](../CONTRIBUTING.md) for the build and release process.
