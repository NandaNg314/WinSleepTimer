using System;
using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SleepTimer
{
    internal enum ThemePreference
    {
        Auto = 0,
        Dark = 1,
        Light = 2
    }

    internal sealed class ThemePalette
    {
        public bool IsDark { get; private set; }

        public Color CanvasBg { get; private set; }
        public Color CardBg { get; private set; }
        public Color CardBorder { get; private set; }
        public Color CardTopHighlight { get; private set; }
        public Color CardShadow { get; private set; }

        public Color SubSurfaceBg { get; private set; }
        public Color SegmentActiveBg { get; private set; }
        public Color SegmentActiveBorder { get; private set; }

        public Color InputBg { get; private set; }
        public Color InputBorder { get; private set; }
        public Color InputFocusBorder { get; private set; }

        public Color TextPrimary { get; private set; }
        public Color TextSecondary { get; private set; }
        public Color TextMuted { get; private set; }

        public Color Accent { get; private set; }
        public Color AccentHover { get; private set; }
        public Color AccentPressed { get; private set; }
        public Color AccentText { get; private set; }

        public Color NeutralBtnBg { get; private set; }
        public Color NeutralBtnHover { get; private set; }
        public Color NeutralBtnPressed { get; private set; }
        public Color NeutralBtnBorder { get; private set; }

        public Color PillSelectedBg { get; private set; }
        public Color PillSelectedBorder { get; private set; }
        public Color PillSelectedText { get; private set; }

        public Color DangerBg { get; private set; }
        public Color DangerHover { get; private set; }
        public Color DangerPressed { get; private set; }
        public Color DangerBorder { get; private set; }
        public Color DangerText { get; private set; }

        public Color DisabledBg { get; private set; }
        public Color DisabledBorder { get; private set; }
        public Color DisabledText { get; private set; }

        public Color StatusGreen { get; private set; }
        public Color StatusAmber { get; private set; }
        public Color StatusRed { get; private set; }
        public Color StatusIdle { get; private set; }

        public Color SwitchTrackOff { get; private set; }
        public Color SwitchThumb { get; private set; }

        public Color ToastBg { get; private set; }
        public Color ToastBorder { get; private set; }
        public Color ToastText { get; private set; }

        public Color Divider { get; private set; }

        public static readonly ThemePalette Dark = new ThemePalette
        {
            IsDark = true,
            CanvasBg = Color.FromArgb(9, 9, 11),
            CardBg = Color.FromArgb(18, 18, 21),
            CardBorder = Color.FromArgb(24, 255, 255, 255),
            CardTopHighlight = Color.FromArgb(18, 255, 255, 255),
            CardShadow = Color.FromArgb(0, 0, 0, 0),

            SubSurfaceBg = Color.FromArgb(27, 27, 32),
            SegmentActiveBg = Color.FromArgb(42, 42, 49),
            SegmentActiveBorder = Color.FromArgb(26, 255, 255, 255),

            InputBg = Color.FromArgb(24, 24, 29),
            InputBorder = Color.FromArgb(28, 255, 255, 255),
            InputFocusBorder = Color.FromArgb(10, 132, 255),

            TextPrimary = Color.FromArgb(237, 237, 239),
            TextSecondary = Color.FromArgb(161, 161, 170),
            TextMuted = Color.FromArgb(113, 113, 122),

            Accent = Color.FromArgb(10, 132, 255),
            AccentHover = Color.FromArgb(41, 151, 255),
            AccentPressed = Color.FromArgb(0, 113, 227),
            AccentText = Color.White,

            NeutralBtnBg = Color.FromArgb(28, 28, 33),
            NeutralBtnHover = Color.FromArgb(39, 39, 46),
            NeutralBtnPressed = Color.FromArgb(48, 48, 56),
            NeutralBtnBorder = Color.FromArgb(24, 255, 255, 255),

            PillSelectedBg = Color.FromArgb(22, 44, 68),
            PillSelectedBorder = Color.FromArgb(135, 10, 132, 255),
            PillSelectedText = Color.FromArgb(110, 184, 255),

            DangerBg = Color.FromArgb(32, 20, 22),
            DangerHover = Color.FromArgb(46, 24, 28),
            DangerPressed = Color.FromArgb(58, 28, 33),
            DangerBorder = Color.FromArgb(95, 255, 69, 58),
            DangerText = Color.FromArgb(255, 105, 97),

            DisabledBg = Color.FromArgb(21, 21, 25),
            DisabledBorder = Color.FromArgb(14, 255, 255, 255),
            DisabledText = Color.FromArgb(88, 88, 98),

            StatusGreen = Color.FromArgb(48, 209, 88),
            StatusAmber = Color.FromArgb(255, 159, 10),
            StatusRed = Color.FromArgb(255, 69, 58),
            StatusIdle = Color.FromArgb(113, 113, 122),

            SwitchTrackOff = Color.FromArgb(46, 46, 54),
            SwitchThumb = Color.FromArgb(244, 244, 245),

            ToastBg = Color.FromArgb(34, 34, 40),
            ToastBorder = Color.FromArgb(36, 255, 255, 255),
            ToastText = Color.FromArgb(244, 244, 245),

            Divider = Color.FromArgb(20, 255, 255, 255)
        };

        public static readonly ThemePalette Light = new ThemePalette
        {
            IsDark = false,
            CanvasBg = Color.FromArgb(245, 245, 247),
            CardBg = Color.White,
            CardBorder = Color.FromArgb(20, 0, 0, 0),
            CardTopHighlight = Color.FromArgb(255, 255, 255, 255),
            CardShadow = Color.FromArgb(14, 0, 0, 0),

            SubSurfaceBg = Color.FromArgb(236, 236, 240),
            SegmentActiveBg = Color.White,
            SegmentActiveBorder = Color.FromArgb(18, 0, 0, 0),

            InputBg = Color.FromArgb(248, 248, 250),
            InputBorder = Color.FromArgb(30, 0, 0, 0),
            InputFocusBorder = Color.FromArgb(0, 113, 227),

            TextPrimary = Color.FromArgb(29, 29, 31),
            TextSecondary = Color.FromArgb(110, 110, 115),
            TextMuted = Color.FromArgb(134, 134, 139),

            Accent = Color.FromArgb(0, 113, 227),
            AccentHover = Color.FromArgb(0, 119, 237),
            AccentPressed = Color.FromArgb(0, 98, 196),
            AccentText = Color.White,

            NeutralBtnBg = Color.White,
            NeutralBtnHover = Color.FromArgb(242, 242, 246),
            NeutralBtnPressed = Color.FromArgb(232, 232, 238),
            NeutralBtnBorder = Color.FromArgb(26, 0, 0, 0),

            PillSelectedBg = Color.FromArgb(235, 244, 255),
            PillSelectedBorder = Color.FromArgb(120, 0, 113, 227),
            PillSelectedText = Color.FromArgb(0, 102, 204),

            DangerBg = Color.White,
            DangerHover = Color.FromArgb(255, 244, 244),
            DangerPressed = Color.FromArgb(255, 234, 234),
            DangerBorder = Color.FromArgb(74, 215, 0, 21),
            DangerText = Color.FromArgb(215, 0, 21),

            DisabledBg = Color.FromArgb(241, 241, 244),
            DisabledBorder = Color.FromArgb(14, 0, 0, 0),
            DisabledText = Color.FromArgb(164, 164, 170),

            StatusGreen = Color.FromArgb(34, 184, 68),
            StatusAmber = Color.FromArgb(224, 134, 0),
            StatusRed = Color.FromArgb(224, 46, 36),
            StatusIdle = Color.FromArgb(142, 142, 147),

            SwitchTrackOff = Color.FromArgb(210, 210, 216),
            SwitchThumb = Color.White,

            ToastBg = Color.FromArgb(29, 29, 31),
            ToastBorder = Color.FromArgb(24, 255, 255, 255),
            ToastText = Color.White,

            Divider = Color.FromArgb(16, 0, 0, 0)
        };
    }

    internal static class ThemeHelper
    {
        private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwaCaptionColor = 35;
        private const int DwmwaTextColor = 36;
        private const int DwmwcpRound = 2;

        private static string cachedDisplayFontFamily;
        private static string cachedZhUiFontFamily;
        private static string cachedEnUiFontFamily;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        public static bool IsSystemDarkMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val is int)
                        {
                            return ((int)val) == 0;
                        }
                    }
                }
            }
            catch
            {
                // 注册表读取异常时默认浅色
            }
            return false;
        }

        public static ThemePalette Resolve(ThemePreference preference)
        {
            if (preference == ThemePreference.Dark) return ThemePalette.Dark;
            if (preference == ThemePreference.Light) return ThemePalette.Light;
            return IsSystemDarkMode() ? ThemePalette.Dark : ThemePalette.Light;
        }

        public static string GetPreferenceDisplayName(ThemePreference preference)
        {
            return Strings.GetThemeDisplayName(preference);
        }

        public static void ApplyWindowChrome(IntPtr hwnd, ThemePalette palette)
        {
            if (hwnd == IntPtr.Zero) return;

            int dark = palette.IsDark ? 1 : 0;
            try
            {
                if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeBefore20H1, ref dark, sizeof(int));
                }
            }
            catch
            {
                // 旧版系统忽略 DWM 扩展属性
            }

            try
            {
                int corner = DwmwcpRound;
                DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref corner, sizeof(int));

                // Win11 原生标题栏背景与主画布融合，消除割裂感
                int captionColor = ToColorRef(palette.CanvasBg);
                DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref captionColor, sizeof(int));

                int textColor = ToColorRef(palette.TextPrimary);
                DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref textColor, sizeof(int));
            }
            catch
            {
                // Win10 不支持 CaptionColor/Corner 时安全忽略
            }
        }

        public static float GetWindowDpiScale(IntPtr hwnd)
        {
            try
            {
                if (hwnd != IntPtr.Zero)
                {
                    uint dpi = GetDpiForWindow(hwnd);
                    if (dpi >= 72 && dpi <= 480)
                    {
                        return dpi / 96.0f;
                    }
                }
            }
            catch
            {
                // 兼容缺少 GetDpiForWindow 的系统
            }

            using (Graphics g = Graphics.FromHwnd(hwnd))
            {
                return g.DpiX / 96.0f;
            }
        }

        public static string GetDisplayFontFamily()
        {
            if (cachedDisplayFontFamily != null) return cachedDisplayFontFamily;
            // 严禁使用带斜杠 0 的 Consolas 等字体，优先无斜杠现代无衬线字体
            cachedDisplayFontFamily = PickInstalledFont(new string[]
            {
                "Segoe UI Variable Display",
                "Segoe UI",
                "Microsoft YaHei UI"
            });
            return cachedDisplayFontFamily;
        }

        public static string GetUiFontFamily()
        {
            if (Strings.IsChinese)
            {
                if (cachedZhUiFontFamily == null)
                {
                    cachedZhUiFontFamily = PickInstalledFont(new string[]
                    {
                        "Microsoft YaHei UI",
                        "Segoe UI Variable Text",
                        "Segoe UI"
                    });
                }
                return cachedZhUiFontFamily;
            }

            if (cachedEnUiFontFamily == null)
            {
                cachedEnUiFontFamily = PickInstalledFont(new string[]
                {
                    "Segoe UI Variable Text",
                    "Segoe UI",
                    "Microsoft YaHei UI"
                });
            }
            return cachedEnUiFontFamily;
        }

        public static Color Blend(Color bg, Color fg, float alpha)
        {
            int r = (int)Math.Round(bg.R * (1f - alpha) + fg.R * alpha);
            int g = (int)Math.Round(bg.G * (1f - alpha) + fg.G * alpha);
            int b = (int)Math.Round(bg.B * (1f - alpha) + fg.B * alpha);
            return Color.FromArgb(255, ClampByte(r), ClampByte(g), ClampByte(b));
        }

        private static int ClampByte(int value)
        {
            if (value < 0) return 0;
            if (value > 255) return 255;
            return value;
        }

        private static int ToColorRef(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }

        private static string PickInstalledFont(string[] candidates)
        {
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    FontFamily[] families = ifc.Families;
                    for (int i = 0; i < candidates.Length; i++)
                    {
                        for (int j = 0; j < families.Length; j++)
                        {
                            if (string.Equals(families[j].Name, candidates[i], StringComparison.OrdinalIgnoreCase))
                            {
                                return families[j].Name;
                            }
                        }
                    }
                }
            }
            catch
            {
                // 忽略字体枚举异常
            }
            return "Microsoft YaHei UI";
        }
    }
}
