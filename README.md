<div align="center">

# WinSleepTimer

**Lightweight Windows shutdown timer with real-time system event sync & native Windows 11 dark/light UI.**

**English** | [简体中文](README.zh-CN.md)

[![Build Windows Artifacts](https://github.com/NandaNg314/WinSleepTimer/actions/workflows/build.yml/badge.svg)](https://github.com/NandaNg314/WinSleepTimer/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/NandaNg314/WinSleepTimer)](https://github.com/NandaNg314/WinSleepTimer/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

</div>

Built purely on Windows' built-in `.NET Framework 4.x` with **zero external runtime dependencies**: the portable archive is ~**71 KB**, and the single-file graphical installer/uninstaller is ~**253 KB** — no .NET 8, Python, or Electron runtime required.

<p align="center">
  <img src="docs/screenshots/en-dark-active.png" alt="Dark Mode Active" width="31%" />
  &nbsp;
  <img src="docs/screenshots/en-light-active.png" alt="Light Mode Active" width="31%" />
  &nbsp;
  <img src="docs/screenshots/en-setup-dark.png" alt="Setup Wizard" width="33%" />
</p>

## Key Features

- **Real-Time Bidirectional Windows System Sync**
  - Uses `EventLogWatcher` to subscribe to Windows `System` log `User32` events (`1074` shutdown initiated / `1075` shutdown aborted) with zero polling overhead.
  - External cancellations (`shutdown /a` from CMD/PowerShell) automatically reset the UI to Idle with a non-blocking toast notice.
  - External schedules (`shutdown /s /t ...`) are detected in real time as an external shutdown plan, allowing one-click cancellation or override directly from the UI.
  - Survives app restarts with exact countdown recovery; even if the local state file is deleted, the target timestamp and `/f` flag are recovered directly from the `1074` event comment.
  - Single-instance protection: launching the executable again wakes the existing window (even when hidden in the system tray) and triggers a state sync.
- **Focused, Frictionless Shutdown Scheduling**
  - Two modes: **Countdown** (`1` – `43,200` minutes with `30m / 1h / 2h / 4h` quick presets) and **Specific Time** (`HH:mm` with `+30m / 23:00 / 00:00 / 01:00` presets).
  - Live target time and remaining duration preview, plus optional `/f` (force-close unsaved applications).
  - Jitter-free tabular countdown display (no slashed zero) with an embedded progress bar that shifts color at ≤5 min and ≤1 min.
- **Modern Windows 11 UI, Bilingual Support & System Tray**
  - Built-in **English & Simplified Chinese** UI that automatically follows Windows system language, with one-click live switching (`Auto / 中文 / English`) in both the main app and setup wizard (also supports `--lang=en` / `--lang=zh`).
  - Automatically follows Windows Dark/Light theme with a one-click cycle toggle (`Auto / Dark / Light`), seamlessly blending the native Win11 DWM title bar and rounded corners.
  - `PerMonitorV2` high-DPI aware for crisp rendering across 125% / 150% / 200% displays.
  - Minimize-to-tray background daemon with a live dynamic status-dot tray icon, countdown hover tooltip, and themed context menu; supports `--minimized` silent startup.
  - Built-in **Launch at Windows startup (minimized to tray)** toggle requiring no administrator privileges, staying in sync with Task Manager's `StartupApproved` state.
- **Headless CLI Automation (Agent / Script Friendly)**
  - Run `SleepTimer.exe --status --json`, `--schedule 60 --if-idle --json`, or `--cancel --json` without popping up a window; automatically synchronizes with any running tray/GUI instance in real time.
- **Portable & Installer Editions**
  - **Portable**: single executable, double-click and run.
  - **Installer**: matching modern dark/light single-file setup wizard installing per-user to `%LocalAppData%\Programs\SleepTimer` (no UAC prompt), supporting in-place upgrades, Desktop/Start Menu shortcuts, and clean uninstallation via Windows Settings → Installed Apps.

## Download & Installation

Grab the latest release from [GitHub Releases](https://github.com/NandaNg314/WinSleepTimer/releases):

- **Installer (Recommended)**: `SleepTimer-vX.Y.Z-Setup.exe` — double-click to install, upgrade, or uninstall. Supports silent CLI flags: `--silent`, `--dir="..."`, `--autostart`, `--no-desktop`, `--no-startmenu`, `--uninstall`, `--purge`.
- **Portable**: `SleepTimer-vX.Y.Z-Portable.zip` — extract and run `SleepTimer.exe` directly.

> **Windows SmartScreen Note**: Because this is an independent open-source project without a commercial code-signing certificate, Windows SmartScreen may show an "Unknown publisher" prompt on first launch. You can verify the file hash against `SHA256SUMS.txt` and click **More info → Run anyway**, or build directly from source using `build.ps1`.

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Enter` | Start / update scheduled shutdown |
| `Ctrl + Shift + X` | Cancel scheduled shutdown |
| `F5` | Sync state with Windows immediately |
| `Ctrl + Tab` | Switch between Countdown and Specific Time modes |
| `Ctrl + 1 ~ 4` | Select the 1st – 4th quick preset in the active mode |
| `Esc` | Minimize to system tray (or minimize window) |

## Build from Source

No Visual Studio or .NET SDK is needed — any Windows 10 / 11 machine has the built-in `.NET Framework 4.x` compiler (`csc.exe`) and PowerShell:

```powershell
git clone https://github.com/NandaNg314/WinSleepTimer.git
cd WinSleepTimer
.\build.ps1
```

Build outputs:
- `SleepTimer.exe` (standalone portable binary)
- `dist\SleepTimer-v2.3.0-Portable.zip` (portable archive)
- `dist\SleepTimer-v2.3.0-Setup.exe` (single-file graphical installer/uninstaller)
- `dist\SHA256SUMS.txt` (SHA-256 checksums)

Run the full automated verification suite (covering EventLog sync, auto-start registry handling, and sandboxed install/uninstall):

```powershell
.\tests\verify.ps1
```

## Project Structure

```text
├── build.ps1                 # Icon generator, compiler, portable ZIP & setup bundler
├── src/
│   ├── AssemblyInfo.cs       # Version & assembly metadata
│   ├── Strings.cs            # Built-in English & Simplified Chinese dictionary
│   ├── CliRunner.cs          # Headless CLI (--schedule/--cancel/--status/--json)
│   ├── Program.cs            # Entry point, Per-Monitor V2 DPI & single-instance mutex
│   ├── Theme.cs              # Dark/light design tokens & Win11 DWM chrome integration
│   ├── Controls.cs           # Custom-drawn modern controls (cards, segmented control, stepper, toggles, toast)
│   ├── StartupManager.cs     # Startup registry manager (Run + StartupApproved sync)
│   ├── ShutdownSync.cs       # Shutdown runner & Windows EventLog 1074/1075 sync engine
│   └── MainForm.cs           # Main window, system tray menu & shortcuts
├── installer/
│   ├── SetupAssemblyInfo.cs  # Installer assembly metadata
│   ├── ShellLinkHelper.cs    # Native COM IShellLinkW shortcut creator
│   ├── InstallerEngine.cs    # Per-user install, upgrade, registry registration & safe uninstaller
│   └── SetupForm.cs          # Modern setup/uninstall wizard UI & silent CLI handler
├── resources/
│   ├── app.manifest          # PerMonitorV2 DPI & Common Controls v6 manifest
│   └── SleepTimer.ico        # Multi-resolution vector-rendered icon (16–256 px)
└── tests/
    └── verify.ps1            # End-to-end automated verification suite
```

## License

[MIT License](LICENSE)
