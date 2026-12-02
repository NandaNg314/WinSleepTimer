using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;

namespace SleepTimer.Setup
{
    internal sealed class ExistingInstallInfo
    {
        public bool IsInstalled { get; set; }
        public string InstallDir { get; set; }
        public string InstalledVersion { get; set; }
        public string DesktopShortcutPath { get; set; }
        public string StartMenuShortcutPath { get; set; }
    }

    internal sealed class InstallOptions
    {
        public string InstallDir { get; set; }
        public bool CreateDesktopShortcut { get; set; }
        public bool CreateStartMenuShortcut { get; set; }
        public bool EnableAutoStart { get; set; }
    }

    internal sealed class UninstallOptions
    {
        public string InstallDirOverride { get; set; }
        public bool PurgeUserData { get; set; }
    }

    internal sealed class OperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string InstalledExePath { get; set; }
        public bool DeferredSelfCleanup { get; set; }
    }

    internal static class InstallerEngine
    {
        public const string AppName = "SleepTimer";
        public const string AppVersion = "2.2.0";
        public const string Publisher = "SleepTimer";
        public const string PayloadResourceName = "SleepTimer.Payload.exe";
        public const string UninstallRegKeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\SleepTimer";

        public static string GetDefaultInstallDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                AppName);
        }

        public static string GetUserDataDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppName);
        }

        public static string GetDefaultDesktopShortcutPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                AppName + ".lnk");
        }

        public static string GetDefaultStartMenuShortcutPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                AppName,
                AppName + ".lnk");
        }

        public static ExistingInstallInfo DetectExistingInstall()
        {
            ExistingInstallInfo info = new ExistingInstallInfo();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallRegKeyPath, false))
                {
                    if (key != null)
                    {
                        string loc = key.GetValue("InstallLocation") as string;
                        string ver = key.GetValue("DisplayVersion") as string;
                        info.DesktopShortcutPath = key.GetValue("DesktopShortcutPath") as string;
                        info.StartMenuShortcutPath = key.GetValue("StartMenuShortcutPath") as string;

                        if (!string.IsNullOrEmpty(loc))
                        {
                            info.InstallDir = loc;
                            info.InstalledVersion = string.IsNullOrEmpty(ver) ? Strings.UnknownVersion : ver;
                            info.IsInstalled = File.Exists(Path.Combine(loc, AppName + ".exe"));
                        }
                    }
                }
            }
            catch
            {
                // 忽略注册表访问异常
            }
            return info;
        }

        public static OperationResult Install(InstallOptions options)
        {
            try
            {
                if (options == null || string.IsNullOrWhiteSpace(options.InstallDir))
                {
                    return Fail(Strings.ErrSelectValidDir);
                }

                string installDir = Path.GetFullPath(options.InstallDir.Trim());
                string root = Path.GetPathRoot(installDir);
                if (!string.IsNullOrEmpty(root) &&
                    string.Equals(installDir.TrimEnd('\\', '/'), root.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                {
                    return Fail(Strings.ErrRootDirForbidden);
                }

                // 1. 优雅结束正在运行的 SleepTimer 进程，避免覆盖 exe 被占用
                StopRunningMainApp();

                if (!Directory.Exists(installDir))
                {
                    Directory.CreateDirectory(installDir);
                }

                // 2. 释放内嵌主程序 SleepTimer.exe
                string mainExePath = Path.Combine(installDir, AppName + ".exe");
                ExtractEmbeddedPayload(mainExePath);

                // 3. 复制本安装器为 Uninstall.exe 供 Windows「已安装的应用」调用卸载
                string currentExe = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
                string uninstallExePath = Path.Combine(installDir, "Uninstall.exe");
                if (!string.Equals(currentExe, uninstallExePath, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(currentExe, uninstallExePath, true);
                }

                // 4. 创建/更新快捷方式
                string desktopLnk = "";
                if (options.CreateDesktopShortcut)
                {
                    desktopLnk = GetDefaultDesktopShortcutPath();
                    ShellLinkHelper.CreateShortcut(desktopLnk, mainExePath, "", Strings.ShortcutDesc);
                }

                string startMenuLnk = "";
                if (options.CreateStartMenuShortcut)
                {
                    startMenuLnk = GetDefaultStartMenuShortcutPath();
                    ShellLinkHelper.CreateShortcut(startMenuLnk, mainExePath, "", Strings.ShortcutDesc);
                }

                // 5. 开机自启动：勾选则开启；若此前已有旧自启动项（升级/从便携版迁入），同步修正路径指向新安装位置
                string startupErr;
                if (options.EnableAutoStart)
                {
                    StartupManager.SetEnabled(mainExePath, true, out startupErr);
                }
                else if (StartupManager.HasAnyRegisteredEntry())
                {
                    StartupStatus curSt = StartupManager.GetStatus(mainExePath);
                    if (!curSt.IsDisabledByTaskManager && curSt.PointsToDifferentPath)
                    {
                        StartupManager.SetEnabled(mainExePath, true, out startupErr);
                    }
                }

                // 6. 写入 Windows 每用户标准卸载注册表项（无需管理员权限，自动出现在 Win11 设置→已安装的应用）
                long totalBytes = new FileInfo(mainExePath).Length;
                if (File.Exists(uninstallExePath)) totalBytes += new FileInfo(uninstallExePath).Length;
                int sizeKb = Math.Max(128, (int)Math.Ceiling(totalBytes / 1024.0));

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegKeyPath))
                {
                    if (key == null) return Fail(Strings.ErrWriteUninstallReg);
                    key.SetValue("DisplayName", AppName, RegistryValueKind.String);
                    key.SetValue("DisplayVersion", AppVersion, RegistryValueKind.String);
                    key.SetValue("Publisher", Publisher, RegistryValueKind.String);
                    key.SetValue("URLInfoAbout", "https://github.com/NandaNg314/WinSleepTimer", RegistryValueKind.String);
                    key.SetValue("DisplayIcon", mainExePath + ",0", RegistryValueKind.String);
                    key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                    key.SetValue("UninstallString", "\"" + uninstallExePath + "\" --uninstall", RegistryValueKind.String);
                    key.SetValue("QuietUninstallString", "\"" + uninstallExePath + "\" --uninstall --silent", RegistryValueKind.String);
                    key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture), RegistryValueKind.String);
                    key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    key.SetValue("DesktopShortcutPath", desktopLnk, RegistryValueKind.String);
                    key.SetValue("StartMenuShortcutPath", startMenuLnk, RegistryValueKind.String);
                }

                return new OperationResult
                {
                    Success = true,
                    Message = string.Format(CultureInfo.InvariantCulture, Strings.FmtInstallSuccess, AppVersion, installDir),
                    InstalledExePath = mainExePath
                };
            }
            catch (Exception ex)
            {
                return Fail(string.Format(CultureInfo.InvariantCulture, Strings.FmtInstallFailed, ex.Message));
            }
        }

        public static OperationResult Uninstall(UninstallOptions options)
        {
            try
            {
                ExistingInstallInfo existing = DetectExistingInstall();
                string currentExe = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
                string installDir = options != null && !string.IsNullOrWhiteSpace(options.InstallDirOverride)
                    ? Path.GetFullPath(options.InstallDirOverride.Trim())
                    : (!string.IsNullOrEmpty(existing.InstallDir)
                        ? existing.InstallDir
                        : Path.GetDirectoryName(currentExe));

                // 1. 停止正在运行的 SleepTimer 主程序
                StopRunningMainApp();

                // 2. 清理开机自启动项
                string unusedErr;
                StartupManager.SetEnabled("", false, out unusedErr);

                // 3. 删除桌面和开始菜单快捷方式
                TryDeleteFile(existing.DesktopShortcutPath);
                TryDeleteFile(GetDefaultDesktopShortcutPath());

                string smLnk = !string.IsNullOrEmpty(existing.StartMenuShortcutPath)
                    ? existing.StartMenuShortcutPath
                    : GetDefaultStartMenuShortcutPath();
                TryDeleteFile(smLnk);
                TryDeleteEmptyDir(Path.GetDirectoryName(smLnk));

                // 4. 按用户勾选决定是否清除本地配置与同步缓存
                if (options != null && options.PurgeUserData)
                {
                    string userData = GetUserDataDir();
                    if (Directory.Exists(userData))
                    {
                        try { Directory.Delete(userData, true); } catch { }
                    }
                }

                // 5. 移除 Windows 卸载注册表项
                try
                {
                    Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKeyPath, false);
                }
                catch { }

                // 6. 精确清理本程序安装的文件（严禁对未知自定义目录执行 rmdir /s /q）
                bool needDeferred = false;
                if (!string.IsNullOrEmpty(installDir) && Directory.Exists(installDir))
                {
                    string mainExe = Path.Combine(installDir, AppName + ".exe");
                    TryDeleteFile(mainExe);

                    string uninstallExe = Path.Combine(installDir, "Uninstall.exe");
                    if (string.Equals(currentExe, uninstallExe, StringComparison.OrdinalIgnoreCase))
                    {
                        needDeferred = true;
                        ScheduleSelfDelete(uninstallExe, installDir);
                    }
                    else
                    {
                        TryDeleteFile(uninstallExe);
                        TryDeleteEmptyDir(installDir);
                    }
                }

                return new OperationResult
                {
                    Success = true,
                    Message = Strings.UninstallSuccess,
                    DeferredSelfCleanup = needDeferred
                };
            }
            catch (Exception ex)
            {
                return Fail(string.Format(CultureInfo.InvariantCulture, Strings.FmtUninstallFailed, ex.Message));
            }
        }

        private static void ExtractEmbeddedPayload(string targetPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(PayloadResourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, Strings.FmtMissingPayload, PayloadResourceName));
                }

                string tmpPath = targetPath + ".tmp";
                using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.CopyTo(fs);
                }

                if (File.Exists(targetPath))
                {
                    File.Delete(targetPath);
                }
                File.Move(tmpPath, targetPath);
            }
        }

        private static void StopRunningMainApp()
        {
            Process[] procs = Process.GetProcessesByName(AppName);
            for (int i = 0; i < procs.Length; i++)
            {
                using (Process p = procs[i])
                {
                    try
                    {
                        if (p.Id == Process.GetCurrentProcess().Id) continue;
                        try { p.CloseMainWindow(); } catch { }
                        if (!p.WaitForExit(1200))
                        {
                            p.Kill();
                            p.WaitForExit(2000);
                        }
                    }
                    catch
                    {
                        // 进程已退出时忽略
                    }
                }
            }
            Thread.Sleep(150);
        }

        private static void ScheduleSelfDelete(string selfExePath, string installDir)
        {
            try
            {
                // 延迟删除自身 exe，并仅在目录为空时移除目录（不带 /s，杜绝误删用户自定义目录内其他文件）
                string cmdArgs = string.Format(
                    CultureInfo.InvariantCulture,
                    "/c ping 127.0.0.1 -n 3 >nul & del /f /q \"{0}\" >nul 2>&1 & rmdir \"{1}\" >nul 2>&1",
                    selfExePath,
                    installDir);

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                psi.Arguments = cmdArgs;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch
            {
                // 延迟清理失败不影响主卸载完成
            }
        }

        private static void TryDeleteFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        private static void TryDeleteEmptyDir(string dirPath)
        {
            if (string.IsNullOrEmpty(dirPath)) return;
            try
            {
                if (Directory.Exists(dirPath) &&
                    Directory.GetFiles(dirPath).Length == 0 &&
                    Directory.GetDirectories(dirPath).Length == 0)
                {
                    Directory.Delete(dirPath, false);
                }
            }
            catch { }
        }

        private static OperationResult Fail(string msg)
        {
            return new OperationResult { Success = false, Message = msg };
        }
    }
}
