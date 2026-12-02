<div align="center">

# WinSleepTimer

**轻量、极简的 Windows 定时关机工具，具备系统事件双向实时同步与 Win11 原生深浅双主题界面。**

[English](README.md) | **简体中文**

[![Build Windows Artifacts](https://github.com/NandaNg314/WinSleepTimer/actions/workflows/build.yml/badge.svg)](https://github.com/NandaNg314/WinSleepTimer/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/NandaNg314/WinSleepTimer)](https://github.com/NandaNg314/WinSleepTimer/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

</div>

基于系统自带 `.NET Framework 4.x` 零依赖构建：便携压缩包仅约 **71 KB**，单文件图形安装/卸载程序仅约 **253 KB**，无需额外安装 .NET 8、Python 或 Electron 运行时。

<p align="center">
  <img src="docs/screenshots/dark-active.png" alt="深色模式运行态" width="31%" />
  &nbsp;
  <img src="docs/screenshots/light-active.png" alt="浅色模式运行态" width="31%" />
  &nbsp;
  <img src="docs/screenshots/setup-dark.png" alt="单文件安装程序" width="33%" />
</p>

## 核心特性

- **系统状态双向实时同步**
  - 通过 `EventLogWatcher` 实时监听 Windows `System` 日志中的 `User32` 事件（`1074` 发起关机 / `1075` 取消关机），零轮询开销；
  - 外部命令行（CMD / PowerShell）执行 `shutdown /a` 时自动同步回空闲并给出非阻塞提示；
  - 外部程序发起 `shutdown /s` 时自动识别为「外部关机计划」，支持在界面内一键取消或覆盖；
  - 关闭再重启软件自动恢复精确倒计时；即使本地状态文件被删除，也能直接从 `1074` 事件备注中还原目标时刻与 `/f` 标志；
  - 单实例保护：重复启动自动唤醒已有窗口（含托盘隐藏态），避免多窗口状态分裂。
- **聚焦定时关机的高效交互**
  - 支持「倒计时关机（`1` ~ `43200` 分钟，含 `30 分钟 / 1 小时 / 2 小时 / 4 小时` 快捷胶囊）」与「指定时刻关机（`HH:mm`，含 `+30 分 / 23:00 / 00:00 / 01:00` 睡前预设）」；
  - 实时预览预计关机时间与剩余时长，支持 `/f` 强制关闭未保存程序选项；
  - 精确无跳秒、无斜杠 `0` 的等宽倒计时大字与底部进度条，临近 5 分钟 / 1 分钟自动变色警示。
- **现代桌面视觉、中英双语与系统托盘**
  - 内置 **简体中文 / English 双语界面**，默认自动跟随 Windows 系统语言，主程序与安装向导均支持顶部地球仪图标一键实时热切换（同时支持 `--lang=zh` / `--lang=en` 启动参数）；
  - 自动跟随 Windows 深色/浅色主题，支持一键切换（跟随系统 / 深色 / 浅色），并通过 Win11 DWM 原生融合标题栏与圆角；
  - 声明 `PerMonitorV2` 高 DPI 感知，高缩放屏幕下字体与自绘矢量锐利无模糊；
  - 支持关闭窗口最小化到托盘驻留守护（动态状态圆点图标 + 悬浮剩余倒计时 + 托盘快捷菜单），支持 `--minimized` 静默启动；
  - 内置 **开机自启动（静默驻留托盘）** 开关，无需管理员权限，自动与 Windows 任务管理器「启动应用」的禁用状态保持同步。
- **无窗口 CLI 自动化接口（适配 AI Agent / 脚本）**
  - 支持 `SleepTimer.exe --status --json`、`--schedule 60 --if-idle --json`、`--cancel --json` 静默执行，不抢窗口焦点，并与后台托盘/主界面毫秒级同步倒计时。
- **便携版 + 安装版双形态**
  - **便携版**：单文件直接双击运行；
  - **安装版**：同套视觉风格的单文件图形向导，默认每用户安装至 `%LocalAppData%\Programs\SleepTimer`（免 UAC 提权），支持覆盖升级、桌面/开始菜单快捷方式及 Windows「设置 → 已安装的应用」一键干净卸载。

## 下载与安装

前往 [GitHub Releases](https://github.com/NandaNg314/WinSleepTimer/releases) 下载对应版本：

- **安装版（推荐）**：`SleepTimer-vX.Y.Z-Setup.exe` — 双击即可图形安装、升级或卸载；支持静默参数 `--silent`、`--dir="..."`、`--autostart`、`--no-desktop`、`--no-startmenu`、`--uninstall`、`--purge`。
- **便携版**：`SleepTimer-vX.Y.Z-Portable.zip` — 解压后直接双击 `SleepTimer.exe` 运行。

> **关于 Windows SmartScreen 提示**：本工具为个人开源项目，未购买商业代码签名证书。首次运行从网络下载的 `.exe` 时若出现「Windows 已保护你的电脑」，可核对 `SHA256SUMS.txt` 后点击「更多信息 → 仍要运行」，或直接克隆源码通过 `build.ps1` 在本地一键编译验证。

## 快捷键

| 快捷键 | 功能 |
|---|---|
| `Enter` | 开始 / 更新定时关机 |
| `Ctrl + Shift + X` | 取消定时关机 |
| `F5` | 立即与系统同步关机状态 |
| `Ctrl + Tab` | 切换「倒计时 / 指定时刻」模式 |
| `Ctrl + 1 ~ 4` | 快速选择当前模式的第 1 ~ 4 个快捷预设 |
| `Esc` | 最小化到托盘（或最小化窗口） |

## 从源码一键构建

无需安装 Visual Studio 或 .NET SDK，任意 Windows 10 / 11 系统自带的 `.NET Framework 4.x` 编译器（`csc.exe`）与 PowerShell 即可完成编译：

```powershell
git clone https://github.com/NandaNg314/WinSleepTimer.git
cd WinSleepTimer
.\build.ps1
```

构建完成后将自动生成：
- `SleepTimer.exe`（便携单文件）
- `dist\SleepTimer-v2.3.0-Portable.zip`（便携压缩包）
- `dist\SleepTimer-v2.3.0-Setup.exe`（单文件图形安装/卸载程序）
- `dist\SHA256SUMS.txt`（产物校验清单）

运行自动化回归测试（涵盖系统关机同步、EventLog 监听、开机自启动及安装卸载沙盒校验）：

```powershell
.\tests\verify.ps1
```

## 项目结构

```text
├── build.ps1                 # 一键生成图标、编译主程序、打包便携 ZIP 与单文件安装器
├── src/
│   ├── AssemblyInfo.cs       # 程序版本与元数据
│   ├── Strings.cs            # 内置中英双语词典（零外部资源 DLL）
│   ├── CliRunner.cs          # 无窗口 CLI 接口（--schedule/--cancel/--status/--json）
│   ├── Program.cs            # 入口、Per-Monitor V2 DPI 初始化与单实例唤醒
│   ├── Theme.cs              # 深浅色设计 Token 与 Win11 DWM 标题栏融合
│   ├── Controls.cs           # 自绘现代控件库（圆角卡片、分段控制器、步进器、开关、Toast）
│   ├── StartupManager.cs     # 开机自启动管理（Run + StartupApproved 状态同步）
│   ├── ShutdownSync.cs       # 关机控制与 Windows EventLog 1074/1075 双向同步引擎
│   └── MainForm.cs           # 主界面布局、托盘菜单与快捷键
├── installer/
│   ├── SetupAssemblyInfo.cs  # 安装程序元数据
│   ├── ShellLinkHelper.cs    # 原生 COM IShellLinkW 快捷方式创建器
│   ├── InstallerEngine.cs    # 安装、覆盖升级、应用注册与安全卸载引擎
│   └── SetupForm.cs          # 安装/卸载图形向导与静默 CLI 入口
├── resources/
│   ├── app.manifest          # PerMonitorV2 DPI 与 Common Controls v6 清单
│   └── SleepTimer.ico        # 7 档多尺寸矢量图标
└── tests/
    └── verify.ps1            # 全链路自动化验证套件
```

## License

[MIT License](LICENSE)
