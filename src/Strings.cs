using System;
using System.Globalization;
using System.Text;

namespace SleepTimer
{
    internal enum LanguagePreference
    {
        Auto = 0,
        ZhCn = 1,
        EnUs = 2
    }

    internal static class Strings
    {
        private static LanguagePreference currentPreference = LanguagePreference.Auto;

        public static LanguagePreference CurrentPreference
        {
            get { return currentPreference; }
            set { currentPreference = value; }
        }

        public static bool IsSystemChinese()
        {
            try
            {
                string name = CultureInfo.CurrentUICulture.Name ?? "";
                return name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsChinese
        {
            get
            {
                if (currentPreference == LanguagePreference.ZhCn) return true;
                if (currentPreference == LanguagePreference.EnUs) return false;
                return IsSystemChinese();
            }
        }

        private static string L(string zh, string en)
        {
            return IsChinese ? zh : en;
        }

        public static string GetLanguageDisplayName(LanguagePreference pref)
        {
            if (pref == LanguagePreference.ZhCn) return "简体中文";
            if (pref == LanguagePreference.EnUs) return "English";
            return L("跟随系统", "Auto");
        }

        public static string GetThemeDisplayName(ThemePreference pref)
        {
            if (pref == ThemePreference.Dark) return L("深色", "Dark");
            if (pref == ThemePreference.Light) return L("浅色", "Light");
            return L("跟随系统", "Auto");
        }

        // ---- 顶部栏与提示 ----
        public static string HeaderSynced { get { return L("系统已同步", "Synced"); } }
        public static string HeaderLocalMode { get { return L("本地模式", "Local"); } }
        public static string TipSyncNow { get { return L("立刻与系统同步关机状态 (F5)", "Sync with Windows now (F5)"); } }
        public static string FmtTipTheme { get { return L("切换主题（当前：{0}）", "Theme: {0}"); } }
        public static string FmtTipLanguage { get { return L("切换语言（当前：{0}）", "Language: {0}"); } }

        // ---- Hero 状态卡 ----
        public static string BadgeIdle { get { return L("空闲中", "Idle"); } }
        public static string BadgeScheduled { get { return L("定时运行中", "Scheduled"); } }
        public static string BadgeImminent { get { return L("即将关机", "Imminent"); } }
        public static string BadgeExternal { get { return L("外部关机计划", "External Plan"); } }
        public static string MetaLiveSync { get { return L("系统事件实时同步", "Live EventLog Sync"); } }
        public static string MetaLocalSync { get { return L("本地同步模式", "Local Sync Mode"); } }
        public static string MetaForceMode { get { return L("强制关闭 /f", "Force Close (/f)"); } }
        public static string MetaStandardMode { get { return L("标准关机", "Standard"); } }
        public static string MainIdleSubtitle { get { return L("系统当前无待执行的定时关机", "No scheduled shutdown active"); } }
        public static string MainExternalTitle { get { return L("待执行中", "Pending"); } }
        public static string FmtShutdownAt { get { return L("将于 {0} 关机", "Shuts down {0}"); } }
        public static string FmtExternalSubtitle { get { return L("由 {0} 于 {1} 发起，可点击下方取消或覆盖", "Started by {0} at {1}. Cancel or override below."); } }
        public static string ExternalFallbackProc { get { return L("外部程序", "External process"); } }
        public static string ExternalFallbackTime { get { return L("刚刚", "just now"); } }

        // ---- 模式与配置 ----
        public static string ModeCountdown { get { return L("倒计时关机", "Countdown"); } }
        public static string ModeSpecificTime { get { return L("指定时刻关机", "Specific Time"); } }
        public static string MinutesUnit { get { return L("分钟后关机", "minutes"); } }
        public static string[] AfterPresetLabels
        {
            get
            {
                return IsChinese
                    ? new string[] { "30 分钟", "1 小时", "2 小时", "4 小时" }
                    : new string[] { "30 min", "1 hr", "2 hrs", "4 hrs" };
            }
        }
        public static string[] AtPresetLabels
        {
            get
            {
                return IsChinese
                    ? new string[] { "+30 分", "23:00", "00:00", "01:00" }
                    : new string[] { "+30m", "23:00", "00:00", "01:00" };
            }
        }
        public static string FmtPreview { get { return L("预计 {0} {1} 关机 · {2}", "Est. {0} {1} · {2}"); } }
        public static string DayToday { get { return L("今天", "today"); } }
        public static string DayTomorrow { get { return L("明天", "tomorrow"); } }

        // ---- 选项开关 ----
        public static string OptForceClose { get { return L("强制关闭未保存的程序 (/f)", "Force close unsaved apps (/f)"); } }
        public static string TipForceClose { get { return L("开启后到点将强制终止未保存的窗口，不弹出确认拦截", "Force-close applications with unsaved changes without warning"); } }
        public static string OptMinToTray { get { return L("关闭窗口时最小化到托盘", "Minimize to tray on close"); } }
        public static string TipMinToTray { get { return L("关闭窗口后常驻托盘持续同步系统状态，不中断已设定的定时关机", "Keep syncing in the system tray when closed without aborting active schedules"); } }
        public static string OptAutoStart { get { return L("开机自启动（静默驻留托盘）", "Launch at startup (tray)"); } }
        public static string TipAutoStart { get { return L("登录 Windows 后自动静默启动至系统托盘（无需管理员权限）", "Start silently in the system tray at Windows sign-in (no admin required)"); } }
        public static string TipAutoStartDisabledByTaskMgr { get { return L("当前在 Windows 任务管理器「启动应用」中被禁用，重新打开即可恢复启用", "Disabled in Windows Task Manager Startup Apps; toggle on to re-enable"); } }
        public static string TipAutoStartDiffPath { get { return L("检测到旧自启动指向另一路径，打开后将同步更新为当前程序位置", "Existing startup entry points to another path; toggle on to update"); } }

        // ---- 主次按钮 ----
        public static string BtnStart { get { return L("开始定时关机", "Schedule Shutdown"); } }
        public static string BtnUpdate { get { return L("更新定时计划", "Update Schedule"); } }
        public static string BtnOverride { get { return L("覆盖为新定时", "Override Schedule"); } }
        public static string BtnCancel { get { return L("取消定时关机", "Cancel Shutdown"); } }

        // ---- 托盘菜单与通知 ----
        public static string TrayShow { get { return L("显示 SleepTimer", "Show SleepTimer"); } }
        public static string TrayQuick30 { get { return L("30 分钟后关机", "Shutdown in 30 min"); } }
        public static string TrayQuick60 { get { return L("1 小时后关机", "Shutdown in 1 hr"); } }
        public static string TrayQuick120 { get { return L("2 小时后关机", "Shutdown in 2 hrs"); } }
        public static string TraySyncNow { get { return L("立刻与系统同步", "Sync with Windows Now"); } }
        public static string TrayExit { get { return L("退出程序", "Exit"); } }
        public static string TrayTipIdle { get { return L("SleepTimer · 空闲中", "SleepTimer · Idle"); } }
        public static string FmtTrayTipRemaining { get { return L("SleepTimer · 剩余 {0}", "SleepTimer · {0} left"); } }
        public static string TrayTipExternal { get { return L("SleepTimer · 检测到外部关机计划", "SleepTimer · External shutdown active"); } }
        public static string TrayBalloonHiddenActive { get { return L("窗口已最小化到托盘，定时关机与状态同步在后台继续运行。", "Minimized to tray. Active schedule and sync continue in background."); } }
        public static string TrayBalloonHiddenIdle { get { return L("窗口已最小化到托盘，单击托盘图标可随时恢复。", "Minimized to tray. Click the tray icon anytime to restore."); } }
        public static string TraySyncTitle { get { return L("SleepTimer 状态同步", "SleepTimer Sync"); } }

        // ---- Toast 与同步提示 ----
        public static string FmtToastThemeChanged { get { return L("主题已切换为：{0}", "Theme set to: {0}"); } }
        public static string FmtToastLanguageChanged { get { return L("界面语言已切换为：{0}", "Language set to: {0}"); } }
        public static string ToastAutoStartOn { get { return L("已开启开机自启动（登录后将静默驻留托盘）", "Startup enabled (launches silently to tray)"); } }
        public static string ToastAutoStartOff { get { return L("已关闭开机自启动", "Startup disabled"); } }
        public static string ToastAutoStartFail { get { return L("设置开机自启动失败", "Failed to update startup setting"); } }
        public static string ToastManualSyncScheduled { get { return L("已同步：系统存在进行中的定时关机", "Synced: Active shutdown schedule found"); } }
        public static string ToastManualSyncExternal { get { return L("已同步：检测到外部发起的关机计划", "Synced: External shutdown plan detected"); } }
        public static string ToastManualSyncIdle { get { return L("已同步：当前系统无待执行的关机计划", "Synced: No scheduled shutdown active"); } }

        // ---- ShutdownSync 反馈文案 ----
        public static string ErrTooClose { get { return L("关机时间过近（至少需要 10 秒后），请重新调整。", "Target time is too close (at least 10 seconds required)."); } }
        public static string ErrAccessDeniedSchedule { get { return L("权限不足，无法调整系统关机计划，请尝试以管理员身份运行。", "Access denied (code 5). Try running as administrator."); } }
        public static string FmtErrScheduleFailed { get { return L("设置定时关机失败（代码 {0}）。", "Failed to schedule shutdown (code {0})."); } }
        public static string FmtMsgScheduled { get { return L("已设定于 {0} 关机", "Shutdown scheduled for {0}"); } }
        public static string ErrAccessDeniedCancel { get { return L("取消失败：权限不足（代码 5），请以管理员身份运行。", "Cancel failed: Access denied (code 5)."); } }
        public static string FmtErrCancelFailed { get { return L("取消定时关机失败（代码 {0}）。", "Failed to cancel shutdown (code {0})."); } }
        public static string MsgCancelled { get { return L("已取消系统定时关机", "Scheduled shutdown cancelled"); } }
        public static string MsgAlreadyIdle { get { return L("系统当前无待执行的关机计划，状态已同步", "No active shutdown found; status synced"); } }
        public static string NoticeExternalCancelled { get { return L("检测到系统定时关机已被外部取消，状态已同步", "External cancellation detected; status synced"); } }
        public static string NoticeRecoveredFromEvent { get { return L("已从系统事件同步 SleepTimer 定时关机计划", "Recovered active schedule from Windows Event Log"); } }
        public static string NoticeExternalScheduled { get { return L("检测到外部程序发起了系统关机计划，已同步状态", "External shutdown schedule detected and synced"); } }
        public static string NoticeElapsedReset { get { return L("原定时关机时间已过，已恢复空闲状态", "Scheduled time elapsed; reset to Idle"); } }
        public static string ErrInvalidExePath { get { return L("未找到有效的可执行文件路径，无法设置开机自启动。", "Executable path not found; cannot configure startup."); } }
        public static string ErrOpenRunKey { get { return L("无法打开当前用户启动项注册表键。", "Unable to open HKCU Run registry key."); } }
        public static string FmtErrStartupFailed { get { return L("修改开机自启动失败：{0}", "Failed to update startup entry: {0}"); } }

        // ---- 安装与卸载向导文案 ----
        public static string SetupWindowTitle { get { return L("SleepTimer 安装程序", "SleepTimer Setup"); } }
        public static string UninstallWindowTitle { get { return L("卸载 SleepTimer", "Uninstall SleepTimer"); } }
        public static string SetupSubtitleInstall { get { return L("v{0} · 现代 Windows 定时关机与系统同步工具", "v{0} · Lightweight Windows shutdown timer with live sync"); } }
        public static string SetupSubtitleUpgrade { get { return L("升级至 v{0} · 自动保留现有偏好", "Upgrade to v{0} · Preserves existing settings"); } }
        public static string UninstallSubtitle { get { return L("从当前用户环境干净移除程序与启动项", "Cleanly remove SleepTimer from your user profile"); } }
        public static string SetupPathTitle { get { return L("安装位置", "Install Location"); } }
        public static string SetupBrowse { get { return L("浏览", "Browse"); } }
        public static string SetupBrowseDesc { get { return L("选择 SleepTimer 安装文件夹", "Select SleepTimer installation folder"); } }
        public static string SetupPathHintFresh { get { return L("仅安装至当前用户目录，无需管理员权限 · 约占 250 KB", "Per-user install, no admin required · ~250 KB"); } }
        public static string FmtSetupPathHintUpgrade { get { return L("已检测到旧版 v{0}，安装将无缝覆盖升级并保留个人配置", "Detected v{0}; will upgrade in place and keep settings"); } }
        public static string SetupOptDesktop { get { return L("创建桌面快捷方式", "Create Desktop shortcut"); } }
        public static string SetupOptStartMenu { get { return L("添加到开始菜单", "Add to Start Menu"); } }
        public static string SetupOptAutoStart { get { return L("随 Windows 开机自启动（静默驻留托盘）", "Launch at startup (minimized to tray)"); } }
        public static string SetupBtnInstall { get { return L("立即安装", "Install"); } }
        public static string SetupBtnUpgrade { get { return L("立即升级", "Upgrade"); } }
        public static string SetupBtnCancel { get { return L("取消", "Cancel"); } }
        public static string SetupBtnFinish { get { return L("完成", "Finish"); } }
        public static string SetupDoneInstallTitle { get { return L("安装已完成", "Installation Complete"); } }
        public static string SetupDoneUpgradeTitle { get { return L("升级已完成", "Upgrade Complete"); } }
        public static string SetupDoneUninstallTitle { get { return L("卸载已完成", "Uninstall Complete"); } }
        public static string SetupLaunchAfter { get { return L("完成后立即启动 SleepTimer", "Launch SleepTimer now"); } }
        public static string FmtUninstallInfo { get { return L("将关闭运行中的 SleepTimer，移除程序文件、桌面与开始菜单快捷方式及开机自启动项。\n安装位置：{0}", "Closes running SleepTimer and removes binaries, shortcuts, and startup entry.\nLocation: {0}"); } }
        public static string UninstallOptPurge { get { return L("同时清除个人偏好设置与状态缓存", "Also remove user settings and sync cache"); } }
        public static string UninstallBtnConfirm { get { return L("确认卸载", "Uninstall"); } }
        public static string ShortcutDesc { get { return L("SleepTimer · Windows 定时关机与状态同步工具", "SleepTimer · Windows Shutdown Timer"); } }
        public static string UnknownVersion { get { return L("未知版本", "unknown"); } }

        public static string ErrSelectValidDir { get { return L("请先选择有效的安装路径。", "Please select a valid installation folder."); } }
        public static string ErrRootDirForbidden { get { return L("不能直接安装到磁盘根目录，请选择子文件夹。", "Cannot install directly to a drive root. Please choose a subfolder."); } }
        public static string ErrWriteUninstallReg { get { return L("无法写入 Windows 应用注册表信息。", "Failed to write Windows uninstall registry entries."); } }
        public static string FmtInstallSuccess { get { return L("SleepTimer v{0} 已安装至 {1}", "SleepTimer v{0} installed to {1}"); } }
        public static string FmtInstallFailed { get { return L("安装失败：{0}", "Installation failed: {0}"); } }
        public static string UninstallSuccess { get { return L("SleepTimer 已从系统中干净卸载。", "SleepTimer has been cleanly removed."); } }
        public static string FmtUninstallFailed { get { return L("卸载失败：{0}", "Uninstall failed: {0}"); } }
        public static string FmtMissingPayload { get { return L("安装包内缺少主程序资源：{0}", "Embedded payload missing: {0}"); } }

        public static string FormatFriendlyTarget(DateTime targetLocal)
        {
            DateTime today = DateTime.Today;
            string time = targetLocal.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            if (IsChinese)
            {
                if (targetLocal.Date == today) return "今天 " + time;
                if (targetLocal.Date == today.AddDays(1)) return "明天 " + time;
                return targetLocal.ToString("MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }

            if (targetLocal.Date == today) return "today at " + time;
            if (targetLocal.Date == today.AddDays(1)) return "tomorrow at " + time;
            return "on " + targetLocal.ToString("MM-dd", CultureInfo.InvariantCulture) + " at " + time;
        }

        public static string FormatDuration(TimeSpan span)
        {
            if (span.TotalSeconds < 60)
            {
                int sec = Math.Max(1, (int)Math.Ceiling(span.TotalSeconds));
                return IsChinese
                    ? string.Format(CultureInfo.InvariantCulture, "{0} 秒后", sec)
                    : string.Format(CultureInfo.InvariantCulture, "in {0}s", sec);
            }

            int totalMinutes = (int)Math.Ceiling(span.TotalMinutes);
            int days = totalMinutes / 1440;
            int hours = (totalMinutes % 1440) / 60;
            int mins = totalMinutes % 60;

            StringBuilder sb = new StringBuilder();
            if (IsChinese)
            {
                if (days > 0) sb.Append(days).Append(" 天");
                if (hours > 0)
                {
                    if (sb.Length > 0) sb.Append(" ");
                    sb.Append(hours).Append(" 小时");
                }
                if (mins > 0 || sb.Length == 0)
                {
                    if (sb.Length > 0) sb.Append(" ");
                    sb.Append(mins).Append(" 分钟");
                }
                sb.Append("后");
                return sb.ToString();
            }

            sb.Append("in ");
            bool needSpace = false;
            if (days > 0)
            {
                sb.Append(days).Append("d");
                needSpace = true;
            }
            if (hours > 0)
            {
                if (needSpace) sb.Append(" ");
                sb.Append(hours).Append(hours == 1 ? " hr" : " hrs");
                needSpace = true;
            }
            if (mins > 0 || !needSpace)
            {
                if (needSpace) sb.Append(" ");
                sb.Append(mins).Append(" min");
            }
            return sb.ToString();
        }
    }
}
