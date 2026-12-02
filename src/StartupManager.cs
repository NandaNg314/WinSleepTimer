using System;
using System.IO;
using Microsoft.Win32;

namespace SleepTimer
{
    internal sealed class StartupStatus
    {
        public bool IsEnabled { get; set; }
        public bool IsDisabledByTaskManager { get; set; }
        public bool PointsToDifferentPath { get; set; }
        public string RegisteredExePath { get; set; }
    }

    internal static class StartupManager
    {
        public const string ValueName = "SleepTimer";
        private const string RunKeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        private const string ApprovedRunKeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run";

        // Windows 10/11 StartupApproved 启用状态标准 12 字节值（首字节偶数表示已启用）
        private static readonly byte[] ApprovedEnabledBytes = new byte[]
        {
            0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
        };

        public static StartupStatus GetStatus(string currentExePath)
        {
            StartupStatus status = new StartupStatus();
            try
            {
                string rawValue = null;
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (runKey != null)
                    {
                        rawValue = runKey.GetValue(ValueName) as string;
                    }
                }

                if (string.IsNullOrEmpty(rawValue))
                {
                    return status;
                }

                string registeredExe = ExtractExePath(rawValue);
                status.RegisteredExePath = registeredExe;

                bool disabledInTaskMgr = IsDisabledInStartupApproved();
                status.IsDisabledByTaskManager = disabledInTaskMgr;

                if (!string.IsNullOrEmpty(currentExePath) && !string.IsNullOrEmpty(registeredExe))
                {
                    string normCurrent = NormalizePath(currentExePath);
                    string normRegistered = NormalizePath(registeredExe);
                    status.PointsToDifferentPath = !string.Equals(normCurrent, normRegistered, StringComparison.OrdinalIgnoreCase);
                }

                status.IsEnabled = !disabledInTaskMgr &&
                    !status.PointsToDifferentPath &&
                    !string.IsNullOrEmpty(registeredExe) &&
                    File.Exists(registeredExe);
            }
            catch
            {
                // 注册表读取受限时安全返回未启用
            }
            return status;
        }

        public static bool HasAnyRegisteredEntry()
        {
            try
            {
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (runKey != null)
                    {
                        string val = runKey.GetValue(ValueName) as string;
                        return !string.IsNullOrEmpty(val);
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool SetEnabled(string exePath, bool enable, out string errorMessage)
        {
            errorMessage = null;
            try
            {
                if (enable)
                {
                    if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                    {
                        errorMessage = Strings.ErrInvalidExePath;
                        return false;
                    }

                    string fullPath = Path.GetFullPath(exePath);
                    string command = "\"" + fullPath + "\" --minimized";

                    using (RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                    {
                        if (runKey == null)
                        {
                            errorMessage = Strings.ErrOpenRunKey;
                            return false;
                        }
                        runKey.SetValue(ValueName, command, RegistryValueKind.String);
                    }

                    // 若此前被任务管理器「启动应用」禁用过，同步恢复为启用状态以确保真实生效
                    ClearOrEnableStartupApproved(true);
                }
                else
                {
                    using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                    {
                        if (runKey != null && runKey.GetValue(ValueName) != null)
                        {
                            runKey.DeleteValue(ValueName, false);
                        }
                    }

                    ClearOrEnableStartupApproved(false);
                }

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = string.Format(Strings.FmtErrStartupFailed, ex.Message);
                return false;
            }
        }

        private static bool IsDisabledInStartupApproved()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ApprovedRunKeyPath, false))
                {
                    if (key == null) return false;
                    byte[] data = key.GetValue(ValueName) as byte[];
                    if (data != null && data.Length >= 1)
                    {
                        // 首字节最低位为 1（如 0x03、0x07）表示已被任务管理器禁用
                        return (data[0] & 0x01) == 1;
                    }
                }
            }
            catch { }
            return false;
        }

        private static void ClearOrEnableStartupApproved(bool enabling)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ApprovedRunKeyPath, true))
                {
                    if (key == null) return;
                    if (key.GetValue(ValueName) == null) return;

                    if (enabling)
                    {
                        key.SetValue(ValueName, ApprovedEnabledBytes, RegistryValueKind.Binary);
                    }
                    else
                    {
                        key.DeleteValue(ValueName, false);
                    }
                }
            }
            catch
            {
                // StartupApproved 权限受限时不影响主 Run 键
            }
        }

        private static string ExtractExePath(string commandLine)
        {
            if (string.IsNullOrEmpty(commandLine)) return "";
            string trimmed = commandLine.Trim();
            if (trimmed.StartsWith("\"", StringComparison.Ordinal))
            {
                int closeIdx = trimmed.IndexOf('"', 1);
                if (closeIdx > 1) return trimmed.Substring(1, closeIdx - 1);
                return trimmed.Trim('"');
            }

            int exeIdx = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx > 0)
            {
                return trimmed.Substring(0, exeIdx + 4);
            }

            int spaceIdx = trimmed.IndexOf(' ');
            return spaceIdx > 0 ? trimmed.Substring(0, spaceIdx) : trimmed;
        }

        private static string NormalizePath(string path)
        {
            try
            {
                return Path.GetFullPath(path).TrimEnd('\\', '/');
            }
            catch
            {
                return path ?? "";
            }
        }
    }
}
