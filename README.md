# Hardware Monitor

A small Windows 10/11 app (C# / WPF, Fluent design) that shows live **CPU and GPU temperature, clock speed (GHz) and usage %**, **RAM usage**, plus **network download/upload (MB/s)**, refreshed every second.

![Hardware Monitor readout in the Windows taskbar](docs/taskbar.png)

## Features
- **In-taskbar readout**: two compact lines that sit in the taskbar, next to the weather / tray area. They match the taskbar colour and hide with it (auto-hide, full-screen games).
- **Dashboard**: macOS 27-style "Liquid Glass" window with a translucent sidebar, traffic-light window buttons, ring gauges, 60-second usage and network graphs, and a Clear-to-Tinted glass slider. It follows Windows light/dark mode.
- **Taskbar button badge**: the pinned icon shows CPU temperature, with CPU load as the progress fill.
- **Mini widget**: optional always-on-top floating panel.
- **Start with Windows**: a switch in the dashboard sidebar. It starts the app at sign-in with only the taskbar readout (no window, no UAC prompt), using a Task Scheduler task because the app needs administrator rights.
- Picks the discrete GPU (NVIDIA / AMD) over integrated graphics, and counts only physical network adapters.

## Download
Grab `HwMonitor.exe` from the [Releases](../../releases) page. It's a single self-contained file, so no .NET install is needed.
The app asks for administrator rights (UAC) because CPU sensors need them.

### CPU temperature needs the PawnIO driver
Install it once from an admin terminal, then restart the app:
```
winget install namazso.PawnIO
```
Without it the app shows an approximate ACPI temperature marked with `~`. GPU readings and network speed work either way.

## Using it
| Where | Action |
|---|---|
| Taskbar readout | Double-click: open dashboard. Right-click: move left/right, reset position, hide, exit |
| Dashboard | **Show in taskbar** / **Always on top** switches, **Mini widget** button. X hides the dashboard while the taskbar readout is on |
| Pinned icon | Clicking it again brings the dashboard back (single instance) |

Settings are stored in `%LOCALAPPDATA%\HwMonitor\settings.json`.

## Build from source
Requirements: Visual Studio 2026 (".NET desktop development" workload) / .NET 10 SDK.

- **Run / debug**: open `HwMonitor.sln` and press F5 (Visual Studio restarts as administrator).
- **Single exe**: double-click `Build-Exe.bat` and the result is `publish\HwMonitor.exe`.
  Or in Visual Studio: right-click the project, then **Publish**, then the `SingleExe` profile.
- **Install for yourself**: `Install.bat` installs to `%LOCALAPPDATA%\HwMonitor` and adds a Start menu shortcut. Then right-click the taskbar icon and choose **Pin to taskbar**.

GitHub Actions (`.github/workflows/build.yml`) builds the exe on every push. Pushing a tag such as `v1.0.0` creates a Release with `HwMonitor.exe` attached.

## Project layout
| File | Purpose |
|---|---|
| `Services/HardwareService.cs` | CPU/GPU sensors via LibreHardwareMonitorLib |
| `Services/CpuFallback.cs` | CPU clock and ACPI temperature from Windows counters when the driver is missing |
| `Services/NetworkService.cs` | Network speed across physical adapters |
| `Services/MemoryService.cs` | RAM in use / available (same numbers as Task Manager) |
| `Services/AutoStart.cs` | Start with Windows (Task Scheduler task) |
| `TaskbarWidget.xaml(.cs)` | Readout embedded in the Windows taskbar |
| `MainWindow.xaml(.cs)` | Dashboard, update loop, taskbar badge |
| `MiniWindow.xaml(.cs)` | Floating mini widget |

## Credits
- [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0) for sensor access
- [WPF UI](https://github.com/lepoco/wpfui) (MIT) for Fluent controls
