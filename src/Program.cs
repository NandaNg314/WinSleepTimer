using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SleepTimer
{
    internal static class Program
    {
        private const string MutexName = "Local\\SleepTimer_SingleInstance_v2";
        internal static readonly uint WmShowMainWindow = RegisterWindowMessage("SleepTimer_ShowMainWindow_v2");
        internal static readonly uint WmSyncState = RegisterWindowMessage("SleepTimer_SyncState_v2");

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static readonly IntPtr HwndBroadcast = new IntPtr(0xFFFF);
        private static readonly IntPtr DpiAwarenessContextPerMonitorAwareV2 = new IntPtr(-4);

        [STAThread]
        private static int Main(string[] args)
        {
            // 无窗口 CLI 模式（--schedule / --cancel / --status / --help）：直接执行并同步正在运行的托盘/GUI，不抢焦点
            if (CliRunner.IsCliInvocation(args))
            {
                return CliRunner.Run(args);
            }

            EnableHighDpi();

            bool createdNew;
            using (Mutex singleInstanceMutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // 已有实例在运行：唤醒其主窗口（含托盘最小化状态）并同步状态，避免多实例状态分裂
                    PostMessage(HwndBroadcast, WmShowMainWindow, IntPtr.Zero, IntPtr.Zero);
                    return 0;
                }

                bool startMinimized = false;
                LanguagePreference? langOverride = null;
                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        string arg = args[i] ?? "";
                        if (string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(arg, "-m", StringComparison.OrdinalIgnoreCase))
                        {
                            startMinimized = true;
                        }
                        else if (string.Equals(arg, "--lang=en", StringComparison.OrdinalIgnoreCase))
                        {
                            langOverride = LanguagePreference.EnUs;
                        }
                        else if (string.Equals(arg, "--lang=zh", StringComparison.OrdinalIgnoreCase))
                        {
                            langOverride = LanguagePreference.ZhCn;
                        }
                    }
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(startMinimized, langOverride));
                GC.KeepAlive(singleInstanceMutex);
            }

            return 0;
        }

        private static void EnableHighDpi()
        {
            try
            {
                // Win10 1703+ / Win11 首选 Per-Monitor V2，确保高缩放屏下文字与自绘矢量锐利
                if (SetProcessDpiAwarenessContext(DpiAwarenessContextPerMonitorAwareV2))
                {
                    return;
                }
            }
            catch
            {
                // 低版本系统缺少该导出函数时静默回退
            }

            try
            {
                SetProcessDPIAware();
            }
            catch
            {
                // 忽略旧环境不支持
            }
        }
    }
}
