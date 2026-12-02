using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SleepTimer
{
    internal enum ModernButtonVariant
    {
        Primary = 0,
        Neutral = 1,
        Pill = 2,
        Danger = 3,
        IconOnly = 4
    }

    internal enum VectorIconKind
    {
        None = 0,
        Power = 1,
        Sync = 2,
        ThemeAuto = 3,
        ThemeDark = 4,
        ThemeLight = 5,
        Check = 6,
        Alert = 7,
        Info = 8,
        Language = 9
    }

    internal static class DrawUtils
    {
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        public static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            float maxR = Math.Min(rect.Width, rect.Height) / 2.0f;
            float r = Math.Max(0.5f, Math.Min(radius, maxR));
            float d = r * 2.0f;

            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void SetupHighQuality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static void DrawVectorIcon(Graphics g, VectorIconKind kind, RectangleF bounds, Color color, float strokeWidth)
        {
            if (kind == VectorIconKind.None) return;

            float cx = bounds.X + bounds.Width / 2.0f;
            float cy = bounds.Y + bounds.Height / 2.0f;
            float r = Math.Min(bounds.Width, bounds.Height) * 0.36f;

            using (Pen pen = new Pen(color, strokeWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                switch (kind)
                {
                    case VectorIconKind.Power:
                        RectangleF arcRect = new RectangleF(cx - r, cy - r * 0.85f, r * 2f, r * 2f);
                        g.DrawArc(pen, arcRect, -50f, 280f);
                        g.DrawLine(pen, cx, cy - r * 1.15f, cx, cy - r * 0.1f);
                        break;

                    case VectorIconKind.Sync:
                        RectangleF syncRect = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);
                        g.DrawArc(pen, syncRect, -135f, 130f);
                        g.DrawArc(pen, syncRect, 45f, 130f);
                        // 右侧顺时针箭头
                        float ax1 = cx + r;
                        float ay1 = cy - r * 0.06f;
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(ax1 - r * 0.34f, ay1 - r * 0.24f),
                            new PointF(ax1, ay1),
                            new PointF(ax1 + r * 0.20f, ay1 - r * 0.34f)
                        });
                        // 左侧顺时针箭头
                        float ax2 = cx - r;
                        float ay2 = cy + r * 0.06f;
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(ax2 + r * 0.34f, ay2 + r * 0.24f),
                            new PointF(ax2, ay2),
                            new PointF(ax2 - r * 0.20f, ay2 + r * 0.34f)
                        });
                        break;

                    case VectorIconKind.ThemeLight:
                        float sunR = r * 0.46f;
                        g.DrawEllipse(pen, cx - sunR, cy - sunR, sunR * 2f, sunR * 2f);
                        for (int i = 0; i < 8; i++)
                        {
                            double ang = i * Math.PI / 4.0;
                            float cos = (float)Math.Cos(ang);
                            float sin = (float)Math.Sin(ang);
                            g.DrawLine(pen,
                                cx + cos * (r * 0.78f), cy + sin * (r * 0.78f),
                                cx + cos * (r * 1.08f), cy + sin * (r * 1.08f));
                        }
                        break;

                    case VectorIconKind.ThemeDark:
                        using (GraphicsPath moon = new GraphicsPath())
                        {
                            RectangleF outer = new RectangleF(cx - r * 0.95f, cy - r * 0.95f, r * 1.9f, r * 1.9f);
                            moon.AddArc(outer, -65f, 250f);
                            PointF pStart = new PointF(cx + r * 0.40f, cy - r * 0.86f);
                            PointF pCtrl = new PointF(cx - r * 0.30f, cy + r * 0.08f);
                            PointF pEnd = new PointF(cx + r * 0.86f, cy + r * 0.32f);
                            moon.AddBezier(pEnd, pCtrl, pCtrl, pStart);
                            g.DrawPath(pen, moon);
                        }
                        break;

                    case VectorIconKind.ThemeAuto:
                        RectangleF ring = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);
                        g.DrawEllipse(pen, ring);
                        using (SolidBrush halfBrush = new SolidBrush(color))
                        {
                            g.FillPie(halfBrush, ring.X, ring.Y, ring.Width, ring.Height, -90f, 180f);
                        }
                        break;

                    case VectorIconKind.Check:
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(cx - r * 0.75f, cy + r * 0.05f),
                            new PointF(cx - r * 0.20f, cy + r * 0.62f),
                            new PointF(cx + r * 0.82f, cy - r * 0.55f)
                        });
                        break;

                    case VectorIconKind.Alert:
                        g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
                        g.DrawLine(pen, cx, cy - r * 0.48f, cx, cy + r * 0.12f);
                        using (SolidBrush dot = new SolidBrush(color))
                        {
                            float dr = Math.Max(1.1f, strokeWidth * 0.65f);
                            g.FillEllipse(dot, cx - dr, cy + r * 0.44f - dr, dr * 2f, dr * 2f);
                        }
                        break;

                    case VectorIconKind.Info:
                        g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
                        g.DrawLine(pen, cx, cy - r * 0.10f, cx, cy + r * 0.48f);
                        using (SolidBrush dot = new SolidBrush(color))
                        {
                            float dr = Math.Max(1.1f, strokeWidth * 0.65f);
                            g.FillEllipse(dot, cx - dr, cy - r * 0.48f - dr, dr * 2f, dr * 2f);
                        }
                        break;

                    case VectorIconKind.Language:
                        // 极简地球仪线性图标（圆环 + 经线椭圆 + 纬线）
                        g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
                        g.DrawEllipse(pen, cx - r * 0.46f, cy - r, r * 0.92f, r * 2f);
                        g.DrawLine(pen, cx - r * 0.94f, cy, cx + r * 0.94f, cy);
                        break;
                }
            }
        }

        public static Icon CreateDynamicTrayIcon(bool isActive, Color? statusDotColor, out IntPtr rawHIcon)
        {
            const int sz = 32;
            using (Bitmap bmp = new Bitmap(sz, sz, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                SetupHighQuality(g);
                g.Clear(Color.Transparent);

                RectangleF bgRect = new RectangleF(2f, 2f, sz - 4f, sz - 4f);
                Color topColor = !isActive
                    ? Color.FromArgb(255, 64, 68, 78)
                    : Color.FromArgb(255, 18, 132, 255);
                Color bottomColor = !isActive
                    ? Color.FromArgb(255, 42, 45, 52)
                    : Color.FromArgb(255, 0, 92, 210);

                using (GraphicsPath path = CreateRoundedRect(bgRect, 7.5f))
                using (LinearGradientBrush lgb = new LinearGradientBrush(bgRect, topColor, bottomColor, LinearGradientMode.Vertical))
                {
                    g.FillPath(lgb, path);
                }

                DrawVectorIcon(g, VectorIconKind.Power, new RectangleF(5f, 5f, sz - 10f, sz - 10f), Color.White, 2.5f);

                if (statusDotColor.HasValue)
                {
                    RectangleF badgeOuter = new RectangleF(sz - 12f, 1f, 11f, 11f);
                    RectangleF badgeInner = new RectangleF(sz - 10.5f, 2.5f, 8f, 8f);
                    using (SolidBrush ringBrush = new SolidBrush(Color.FromArgb(230, 12, 12, 15)))
                    using (SolidBrush dotBrush = new SolidBrush(statusDotColor.Value))
                    {
                        g.FillEllipse(ringBrush, badgeOuter);
                        g.FillEllipse(dotBrush, badgeInner);
                    }
                }

                rawHIcon = bmp.GetHicon();
                return Icon.FromHandle(rawHIcon);
            }
        }
    }

    internal sealed class RoundedCardPanel : Panel
    {
        private ThemePalette palette = ThemePalette.Dark;
        private float cornerRadius = 14f;
        private float dpiScale = 1f;

        public RoundedCardPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
        }

        public void ApplyTheme(ThemePalette p, float scale)
        {
            palette = p;
            dpiScale = scale;
            BackColor = p.CardBg;
            Invalidate();
        }

        public float CornerRadius
        {
            get { return cornerRadius; }
            set { cornerRadius = value; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color outerBg = Parent != null ? Parent.BackColor : palette.CanvasBg;
            using (SolidBrush b = new SolidBrush(outerBg))
            {
                e.Graphics.FillRectangle(b, ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            DrawUtils.SetupHighQuality(e.Graphics);
            float r = cornerRadius * dpiScale;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (!palette.IsDark && palette.CardShadow.A > 0)
            {
                RectangleF shadowRect = new RectangleF(rect.X, rect.Y + 1f * dpiScale, rect.Width, rect.Height);
                using (GraphicsPath shadowPath = DrawUtils.CreateRoundedRect(shadowRect, r))
                using (SolidBrush sb = new SolidBrush(palette.CardShadow))
                {
                    e.Graphics.FillPath(sb, shadowPath);
                }
            }

            using (GraphicsPath path = DrawUtils.CreateRoundedRect(rect, r))
            using (SolidBrush fill = new SolidBrush(palette.CardBg))
            using (Pen border = new Pen(palette.CardBorder, 1f))
            {
                e.Graphics.FillPath(fill, path);

                if (palette.IsDark)
                {
                    // 深色一级卡片顶部 1px 微光内描边，增加立体层次
                    using (Pen topLight = new Pen(palette.CardTopHighlight, 1f))
                    {
                        float inset = Math.Min(r, Width * 0.25f);
                        e.Graphics.DrawLine(topLight, rect.X + inset, rect.Y + 1f, rect.Right - inset, rect.Y + 1f);
                    }
                }

                e.Graphics.DrawPath(border, path);
            }
        }
    }

    internal sealed class HeroStatusCard : Control
    {
        private ThemePalette palette = ThemePalette.Dark;
        private float dpiScale = 1f;

        private string badgeText = "空闲中";
        private string rightMetaText = "实时同步";
        private string mainValueText = "--:--:--";
        private string subtitleText = "系统当前不会自动关机";
        private Color statusColor = ThemePalette.Dark.StatusIdle;
        private bool isActive;
        private bool isTabularDigits = true;
        private float progressRatio;
        private float pulsePhase;

        public HeroStatusCard()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            TabStop = false;
        }

        public void ApplyTheme(ThemePalette p, float scale)
        {
            palette = p;
            dpiScale = scale;
            Invalidate();
        }

        public void SetDisplay(
            string badge,
            string rightMeta,
            string mainValue,
            string subtitle,
            Color dotColor,
            bool active,
            bool tabularDigits,
            float progress)
        {
            badgeText = badge ?? "";
            rightMetaText = rightMeta ?? "";
            mainValueText = mainValue ?? "";
            subtitleText = subtitle ?? "";
            statusColor = dotColor;
            isActive = active;
            isTabularDigits = tabularDigits;
            progressRatio = Math.Max(0f, Math.Min(1f, progress));
            Invalidate();
        }

        public void AdvancePulse(float delta)
        {
            if (!isActive) return;
            pulsePhase += delta;
            if (pulsePhase > 1f) pulsePhase -= 1f;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);

            Color outerBg = Parent != null ? Parent.BackColor : palette.CanvasBg;
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            float r = 14f * dpiScale;
            RectangleF cardRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            if (!palette.IsDark && palette.CardShadow.A > 0)
            {
                RectangleF sr = new RectangleF(cardRect.X, cardRect.Y + 1f * dpiScale, cardRect.Width, cardRect.Height);
                using (GraphicsPath sp = DrawUtils.CreateRoundedRect(sr, r))
                using (SolidBrush sb = new SolidBrush(palette.CardShadow))
                {
                    g.FillPath(sb, sp);
                }
            }

            using (GraphicsPath cardPath = DrawUtils.CreateRoundedRect(cardRect, r))
            using (SolidBrush cardFill = new SolidBrush(palette.CardBg))
            using (Pen cardBorder = new Pen(palette.CardBorder, 1f))
            {
                g.FillPath(cardFill, cardPath);
                if (palette.IsDark)
                {
                    using (Pen topLight = new Pen(palette.CardTopHighlight, 1f))
                    {
                        g.DrawLine(topLight, cardRect.X + r, cardRect.Y + 1f, cardRect.Right - r, cardRect.Y + 1f);
                    }
                }
                g.DrawPath(cardBorder, cardPath);
            }

            float padX = 18f * dpiScale;
            float topY = 14f * dpiScale;

            // 1. 顶部状态微光胶囊（6px 呼吸圆点 + 状态文本）
            string uiFontName = ThemeHelper.GetUiFontFamily();
            using (Font badgeFont = new Font(uiFontName, 8.5f, FontStyle.Bold))
            using (Font metaFont = new Font(uiFontName, 8.2f, FontStyle.Regular))
            {
                SizeF badgeTextSize = g.MeasureString(badgeText, badgeFont, 300, StringFormat.GenericTypographic);
                float dotSize = 6.5f * dpiScale;
                float pillH = 22f * dpiScale;
                float pillW = dotSize + badgeTextSize.Width + 22f * dpiScale;
                RectangleF pillRect = new RectangleF(padX, topY, pillW, pillH);

                Color pillFill = ThemeHelper.Blend(palette.CardBg, statusColor, palette.IsDark ? 0.16f : 0.11f);
                Color pillBorderColor = Color.FromArgb(palette.IsDark ? 65 : 55, statusColor);

                using (GraphicsPath pillPath = DrawUtils.CreateRoundedRect(pillRect, pillH / 2f))
                using (SolidBrush pf = new SolidBrush(pillFill))
                using (Pen pb = new Pen(pillBorderColor, 1f))
                {
                    g.FillPath(pf, pillPath);
                    g.DrawPath(pb, pillPath);
                }

                float dotX = pillRect.X + 8.5f * dpiScale;
                float dotY = pillRect.Y + (pillH - dotSize) / 2f;

                if (isActive)
                {
                    // 极克制的呼吸微光环
                    float wave = (float)(0.5 - 0.5 * Math.Cos(pulsePhase * Math.PI * 2.0));
                    float haloExpand = (2.2f + 2.4f * wave) * dpiScale;
                    int haloAlpha = (int)(75 - 45 * wave);
                    using (SolidBrush halo = new SolidBrush(Color.FromArgb(haloAlpha, statusColor)))
                    {
                        g.FillEllipse(halo,
                            dotX - haloExpand / 2f,
                            dotY - haloExpand / 2f,
                            dotSize + haloExpand,
                            dotSize + haloExpand);
                    }
                }

                using (SolidBrush dotBrush = new SolidBrush(statusColor))
                {
                    g.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);
                }

                Color badgeTextColor = isActive ? statusColor : palette.TextSecondary;
                using (SolidBrush bt = new SolidBrush(badgeTextColor))
                {
                    float tx = dotX + dotSize + 5.5f * dpiScale;
                    float ty = pillRect.Y + (pillH - badgeTextSize.Height) / 2f;
                    g.DrawString(badgeText, badgeFont, bt, tx, ty, StringFormat.GenericTypographic);
                }

                // 右上角弱化模式/同步标签
                if (!string.IsNullOrEmpty(rightMetaText))
                {
                    using (SolidBrush mt = new SolidBrush(palette.TextMuted))
                    using (StringFormat rightFmt = new StringFormat())
                    {
                        rightFmt.Alignment = StringAlignment.Far;
                        rightFmt.LineAlignment = StringAlignment.Center;
                        rightFmt.Trimming = StringTrimming.EllipsisCharacter;
                        rightFmt.FormatFlags = StringFormatFlags.NoWrap;
                        RectangleF metaRect = new RectangleF(
                            pillRect.Right + 8f * dpiScale,
                            topY,
                            Width - padX - (pillRect.Right + 8f * dpiScale),
                            pillH);
                        g.DrawString(rightMetaText, metaFont, mt, metaRect, rightFmt);
                    }
                }
            }

            // 2. 中部无斜杠等宽大号倒计时（逐字排版防跳动，完全杜绝 Consolas 斜杠零）
            Color mainColor = isActive ? palette.TextPrimary : palette.TextMuted;
            RectangleF displayArea = new RectangleF(padX, 44f * dpiScale, Width - padX * 2f, 54f * dpiScale);

            if (isTabularDigits)
            {
                string dispFontName = ThemeHelper.GetDisplayFontFamily();
                float fontSizePt = mainValueText.Length > 8 ? 27f : 33f;
                using (Font dispFont = new Font(dispFontName, fontSizePt, FontStyle.Bold))
                using (SolidBrush mainBrush = new SolidBrush(mainColor))
                {
                    DrawTabularText(g, mainValueText, dispFont, mainBrush, displayArea);
                }
            }
            else
            {
                using (Font dispFont = new Font(uiFontName, 21f, FontStyle.Bold))
                using (SolidBrush mainBrush = new SolidBrush(mainColor))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Near;
                    sf.LineAlignment = StringAlignment.Center;
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    sf.FormatFlags = StringFormatFlags.NoWrap;
                    g.DrawString(mainValueText, dispFont, mainBrush, displayArea, sf);
                }
            }

            // 3. 底部说明文字
            using (Font subFont = new Font(uiFontName, 9f, FontStyle.Regular))
            using (SolidBrush subBrush = new SolidBrush(isActive ? palette.TextSecondary : palette.TextMuted))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                RectangleF subRect = new RectangleF(padX, 102f * dpiScale, Width - padX * 2f, 22f * dpiScale);
                g.DrawString(subtitleText, subFont, subBrush, subRect, sf);
            }

            // 4. 极细圆角倒计时进度条
            float barH = 3.5f * dpiScale;
            RectangleF trackRect = new RectangleF(padX, Height - 14f * dpiScale, Width - padX * 2f, barH);
            using (GraphicsPath trackPath = DrawUtils.CreateRoundedRect(trackRect, barH / 2f))
            using (SolidBrush trackBrush = new SolidBrush(palette.SubSurfaceBg))
            {
                g.FillPath(trackBrush, trackPath);
            }

            if (isActive && progressRatio > 0.004f)
            {
                float fillW = Math.Max(barH, trackRect.Width * progressRatio);
                RectangleF fillRect = new RectangleF(trackRect.X, trackRect.Y, fillW, barH);
                using (GraphicsPath fillPath = DrawUtils.CreateRoundedRect(fillRect, barH / 2f))
                using (SolidBrush fillBrush = new SolidBrush(statusColor))
                {
                    g.FillPath(fillBrush, fillPath);
                }
            }
        }

        private void DrawTabularText(Graphics g, string text, Font font, Brush brush, RectangleF area)
        {
            if (string.IsNullOrEmpty(text)) return;

            StringFormat fmt = StringFormat.GenericTypographic;
            SizeF zeroSize = g.MeasureString("0", font, 200, fmt);
            float digitCellW = zeroSize.Width * 1.06f;
            float colonCellW = zeroSize.Width * 0.48f;
            float dashCellW = zeroSize.Width * 0.86f;

            float x = area.X;
            float y = area.Y + (area.Height - zeroSize.Height) / 2f;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                string s = ch.ToString();
                float cellW;
                float yOffset = 0f;

                if (ch == ':')
                {
                    cellW = colonCellW;
                    // 冒号轻微上移以对齐大写数字的视觉几何中心
                    yOffset = -zeroSize.Height * 0.06f;
                }
                else if (ch == '-')
                {
                    cellW = dashCellW;
                }
                else
                {
                    cellW = digitCellW;
                }

                SizeF chSize = g.MeasureString(s, font, 100, fmt);
                float drawX = x + (cellW - chSize.Width) / 2f;
                g.DrawString(s, font, brush, drawX, y + yOffset, fmt);
                x += cellW;
            }
        }
    }

    internal sealed class SegmentedControl : Control
    {
        private ThemePalette palette = ThemePalette.Dark;
        private float dpiScale = 1f;
        private string[] items = new string[] { "分钟后关机", "指定时刻" };
        private int selectedIndex;
        private int hoverIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public SegmentedControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public string[] Items
        {
            get { return items; }
            set
            {
                items = value != null && value.Length > 0 ? value : new string[] { "选项" };
                if (selectedIndex >= items.Length) selectedIndex = 0;
                Invalidate();
            }
        }

        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                int clamped = Math.Max(0, Math.Min(items.Length - 1, value));
                if (clamped == selectedIndex) return;
                selectedIndex = clamped;
                Invalidate();
                EventHandler handler = SelectedIndexChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public void ApplyTheme(ThemePalette p, float scale)
        {
            palette = p;
            dpiScale = scale;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTestIndex(e.X);
            if (idx != hoverIndex)
            {
                hoverIndex = idx;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverIndex != -1)
            {
                hoverIndex = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                int idx = HitTestIndex(e.X);
                if (idx >= 0) SelectedIndex = idx;
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left && selectedIndex > 0)
            {
                SelectedIndex = selectedIndex - 1;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right && selectedIndex < items.Length - 1)
            {
                SelectedIndex = selectedIndex + 1;
                e.Handled = true;
            }
        }

        private int HitTestIndex(int x)
        {
            if (items.Length == 0 || Width <= 0) return -1;
            int idx = (int)((long)x * items.Length / Width);
            return Math.Max(0, Math.Min(items.Length - 1, idx));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);

            Color outerBg = Parent != null ? Parent.BackColor : palette.CardBg;
            using (SolidBrush ob = new SolidBrush(outerBg))
            {
                g.FillRectangle(ob, ClientRectangle);
            }

            float outerR = 10f * dpiScale;
            RectangleF trackRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath trackPath = DrawUtils.CreateRoundedRect(trackRect, outerR))
            using (SolidBrush trackFill = new SolidBrush(palette.SubSurfaceBg))
            {
                g.FillPath(trackFill, trackPath);
            }

            float pad = 3f * dpiScale;
            float segW = (Width - pad * 2f) / items.Length;
            float segH = Height - pad * 2f;
            float innerR = Math.Max(4f, outerR - pad * 0.7f);

            string uiFontName = ThemeHelper.GetUiFontFamily();
            using (Font normalFont = new Font(uiFontName, 9.2f, FontStyle.Regular))
            using (Font activeFont = new Font(uiFontName, 9.2f, FontStyle.Bold))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;

                for (int i = 0; i < items.Length; i++)
                {
                    RectangleF segRect = new RectangleF(pad + i * segW, pad, segW, segH);
                    bool active = (i == selectedIndex);
                    bool hovered = (i == hoverIndex);

                    if (active)
                    {
                        using (GraphicsPath p = DrawUtils.CreateRoundedRect(segRect, innerR))
                        using (SolidBrush fill = new SolidBrush(palette.SegmentActiveBg))
                        using (Pen border = new Pen(palette.SegmentActiveBorder, 1f))
                        {
                            g.FillPath(fill, p);
                            g.DrawPath(border, p);
                        }
                    }
                    else if (hovered)
                    {
                        Color hoverFill = palette.IsDark
                            ? Color.FromArgb(14, 255, 255, 255)
                            : Color.FromArgb(10, 0, 0, 0);
                        using (GraphicsPath p = DrawUtils.CreateRoundedRect(segRect, innerR))
                        using (SolidBrush fill = new SolidBrush(hoverFill))
                        {
                            g.FillPath(fill, p);
                        }
                    }

                    Color textColor = active ? palette.TextPrimary : (hovered ? palette.TextPrimary : palette.TextSecondary);
                    using (SolidBrush tb = new SolidBrush(textColor))
                    {
                        g.DrawString(items[i], active ? activeFont : normalFont, tb, segRect, sf);
                    }
                }
            }
        }
    }

    internal sealed class ModernButton : Button
    {
        private ThemePalette palette = ThemePalette.Dark;
        private float dpiScale = 1f;
        private ModernButtonVariant variant = ModernButtonVariant.Neutral;
        private VectorIconKind iconKind = VectorIconKind.None;
        private bool isSelected;
        private bool isHovered;
        private bool isPressed;
        private float cornerRadius = 10f;

        public ModernButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
        }

        public ModernButtonVariant Variant
        {
            get { return variant; }
            set { variant = value; Invalidate(); }
        }

        public VectorIconKind IconKind
        {
            get { return iconKind; }
            set { iconKind = value; Invalidate(); }
        }

        public bool IsSelected
        {
            get { return isSelected; }
            set { if (isSelected != value) { isSelected = value; Invalidate(); } }
        }

        public float CornerRadius
        {
            get { return cornerRadius; }
            set { cornerRadius = value; Invalidate(); }
        }

        public void ApplyTheme(ThemePalette p, float scale)
        {
            palette = p;
            dpiScale = scale;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            isHovered = false;
            isPressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left)
            {
                isPressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            isPressed = false;
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled)
            {
                isHovered = false;
                isPressed = false;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);

            Color outerBg = Parent != null ? Parent.BackColor : palette.CanvasBg;
            using (SolidBrush ob = new SolidBrush(outerBg))
            {
                g.FillRectangle(ob, ClientRectangle);
            }

            Color bg;
            Color border;
            Color fg;
            bool drawBorder = true;

            if (!Enabled)
            {
                bg = variant == ModernButtonVariant.IconOnly ? Color.Transparent : palette.DisabledBg;
                border = palette.DisabledBorder;
                fg = palette.DisabledText;
                drawBorder = variant != ModernButtonVariant.IconOnly;
            }
            else
            {
                switch (variant)
                {
                    case ModernButtonVariant.Primary:
                        bg = isPressed ? palette.AccentPressed : (isHovered ? palette.AccentHover : palette.Accent);
                        border = Color.Transparent;
                        fg = palette.AccentText;
                        drawBorder = false;
                        break;

                    case ModernButtonVariant.Danger:
                        bg = isPressed ? palette.DangerPressed : (isHovered ? palette.DangerHover : palette.DangerBg);
                        border = palette.DangerBorder;
                        fg = palette.DangerText;
                        break;

                    case ModernButtonVariant.Pill:
                        if (isSelected)
                        {
                            bg = palette.PillSelectedBg;
                            border = palette.PillSelectedBorder;
                            fg = palette.PillSelectedText;
                        }
                        else
                        {
                            bg = isPressed ? palette.NeutralBtnPressed : (isHovered ? palette.NeutralBtnHover : palette.NeutralBtnBg);
                            border = palette.NeutralBtnBorder;
                            fg = palette.TextPrimary;
                        }
                        break;

                    case ModernButtonVariant.IconOnly:
                        bg = isPressed ? palette.NeutralBtnPressed : (isHovered ? palette.NeutralBtnHover : Color.Transparent);
                        border = isHovered ? palette.NeutralBtnBorder : Color.Transparent;
                        fg = isHovered ? palette.TextPrimary : palette.TextSecondary;
                        drawBorder = isHovered;
                        break;

                    default:
                        bg = isPressed ? palette.NeutralBtnPressed : (isHovered ? palette.NeutralBtnHover : palette.NeutralBtnBg);
                        border = palette.NeutralBtnBorder;
                        fg = palette.TextPrimary;
                        break;
                }
            }

            float pressOffset = (Enabled && isPressed) ? 0.8f * dpiScale : 0f;
            float r = cornerRadius * dpiScale;
            RectangleF rect = new RectangleF(0.5f, 0.5f + pressOffset, Width - 1.5f, Height - 1.5f - pressOffset);

            using (GraphicsPath path = DrawUtils.CreateRoundedRect(rect, r))
            {
                if (bg.A > 0)
                {
                    using (SolidBrush fill = new SolidBrush(bg))
                    {
                        g.FillPath(fill, path);
                    }
                }
                if (drawBorder && border.A > 0)
                {
                    using (Pen pen = new Pen(border, 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            if (variant == ModernButtonVariant.IconOnly && iconKind != VectorIconKind.None)
            {
                float iconBox = Math.Min(rect.Width, rect.Height) * 0.62f;
                RectangleF iconRect = new RectangleF(
                    rect.X + (rect.Width - iconBox) / 2f,
                    rect.Y + (rect.Height - iconBox) / 2f,
                    iconBox,
                    iconBox);
                DrawUtils.DrawVectorIcon(g, iconKind, iconRect, fg, 1.65f * dpiScale);
                return;
            }

            string uiFontName = ThemeHelper.GetUiFontFamily();
            float pt = variant == ModernButtonVariant.Primary ? 10.2f
                : (variant == ModernButtonVariant.Pill ? 8.8f : 9.5f);
            FontStyle fs = (variant == ModernButtonVariant.Primary || isSelected) ? FontStyle.Bold : FontStyle.Regular;

            using (Font textFont = new Font(uiFontName, pt, fs))
            using (SolidBrush tb = new SolidBrush(fg))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(Text, textFont, tb, rect, sf);
            }
        }
    }

    internal sealed class ModernStepper : Control
    {
        private readonly TextBox inputBox;
        private readonly Timer repeatTimer;
        private ThemePalette palette = ThemePalette.Dark;
        private float dpiScale = 1f;

        private int minimum = 1;
        private int maximum = 43200;
        private int step = 1;
        private int value = 60;
        private bool padTwoDigits;
        private bool wrapAround;

        private bool suppressTextEvent;
        private bool inputFocused;
        private int hoverPart;   // 0=none, -1=minus, 1=plus
        private int pressedPart; // 0=none, -1=minus, 1=plus
        private int repeatDirection;

        public event EventHandler ValueChanged;

        public ModernStepper()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;

            inputBox = new TextBox();
            inputBox.BorderStyle = BorderStyle.None;
            inputBox.TextAlign = HorizontalAlignment.Center;
            inputBox.MaxLength = 6;
            inputBox.KeyPress += InputBox_KeyPress;
            inputBox.KeyDown += InputBox_KeyDown;
            inputBox.TextChanged += InputBox_TextChanged;
            inputBox.GotFocus += InputBox_GotFocus;
            inputBox.LostFocus += InputBox_LostFocus;
            inputBox.MouseWheel += OnStepperMouseWheel;
            Controls.Add(inputBox);

            repeatTimer = new Timer();
            repeatTimer.Tick += RepeatTimer_Tick;

            MouseWheel += OnStepperMouseWheel;
            SyncTextFromValue();
        }

        public int Minimum
        {
            get { return minimum; }
            set { minimum = value; SetValueInternal(this.value, false); }
        }

        public int Maximum
        {
            get { return maximum; }
            set { maximum = value; SetValueInternal(this.value, false); }
        }

        public int Step
        {
            get { return step; }
            set { step = Math.Max(1, value); }
        }

        public bool PadTwoDigits
        {
            get { return padTwoDigits; }
            set { padTwoDigits = value; SyncTextFromValue(); }
        }

        public bool WrapAround
        {
            get { return wrapAround; }
            set { wrapAround = value; }
        }

        public int Value
        {
            get { return value; }
            set { SetValueInternal(value, true); }
        }

        public void SetValueSilent(int val)
        {
            SetValueInternal(val, false);
        }

        public void ApplyTheme(ThemePalette p, float scale)
        {
            palette = p;
            dpiScale = scale;
            inputBox.BackColor = p.InputBg;
            inputBox.ForeColor = p.TextPrimary;
            inputBox.Font = new Font(ThemeHelper.GetDisplayFontFamily(), 14.5f, FontStyle.Bold);
            LayoutInputBox();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInputBox();
        }

        private float SideBtnWidth
        {
            get { return Math.Min(Height * 0.96f, 38f * dpiScale); }
        }

        private void LayoutInputBox()
        {
            if (Width <= 0 || Height <= 0) return;
            int sideW = (int)Math.Round(SideBtnWidth);
            int boxW = Math.Max(20, Width - sideW * 2 - 4);
            int boxH = inputBox.PreferredHeight;
            int boxY = Math.Max(2, (Height - boxH) / 2);
            inputBox.SetBounds(sideW + 2, boxY, boxW, boxH);
        }

        private void SetValueInternal(int newVal, bool raiseEvent)
        {
            int normalized = newVal;
            if (wrapAround)
            {
                int range = maximum - minimum + 1;
                if (range > 0)
                {
                    normalized = ((newVal - minimum) % range + range) % range + minimum;
                }
            }
            else
            {
                if (normalized < minimum) normalized = minimum;
                if (normalized > maximum) normalized = maximum;
            }

            bool changed = (normalized != value);
            value = normalized;
            SyncTextFromValue();

            if (changed && raiseEvent)
            {
                EventHandler handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        private void SyncTextFromValue()
        {
            string formatted = padTwoDigits
                ? value.ToString("00", CultureInfo.InvariantCulture)
                : value.ToString(CultureInfo.InvariantCulture);

            if (inputBox.Text != formatted)
            {
                suppressTextEvent = true;
                inputBox.Text = formatted;
                inputBox.SelectionStart = inputBox.Text.Length;
                suppressTextEvent = false;
            }
        }

        private void StepBy(int delta)
        {
            SetValueInternal(value + delta, true);
        }

        private void InputBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar)) return;
            if (!char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
            }
        }

        private void InputBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up)
            {
                StepBy(step);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Down)
            {
                StepBy(-step);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void InputBox_TextChanged(object sender, EventArgs e)
        {
            if (suppressTextEvent) return;
            int parsed;
            if (int.TryParse(inputBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                if (parsed >= minimum && parsed <= maximum && parsed != value)
                {
                    value = parsed;
                    EventHandler handler = ValueChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        private void InputBox_GotFocus(object sender, EventArgs e)
        {
            inputFocused = true;
            inputBox.SelectAll();
            Invalidate();
        }

        private void InputBox_LostFocus(object sender, EventArgs e)
        {
            inputFocused = false;
            int parsed;
            if (int.TryParse(inputBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                SetValueInternal(parsed, true);
            }
            else
            {
                SyncTextFromValue();
            }
            Invalidate();
        }

        private void OnStepperMouseWheel(object sender, MouseEventArgs e)
        {
            if (e.Delta > 0) StepBy(step);
            else if (e.Delta < 0) StepBy(-step);
        }

        private int HitPart(int x)
        {
            float sw = SideBtnWidth;
            if (x <= sw) return -1;
            if (x >= Width - sw) return 1;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int part = HitPart(e.X);
            Cursor = part != 0 ? Cursors.Hand : Cursors.IBeam;
            if (part != hoverPart)
            {
                hoverPart = part;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverPart = 0;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            int part = HitPart(e.X);
            if (part == 0)
            {
                inputBox.Focus();
                return;
            }

            pressedPart = part;
            repeatDirection = part;
            StepBy(part * step);
            repeatTimer.Interval = 360;
            repeatTimer.Start();
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            repeatTimer.Stop();
            pressedPart = 0;
            repeatDirection = 0;
            Invalidate();
        }

        private void RepeatTimer_Tick(object sender, EventArgs e)
        {
            if (repeatDirection == 0)
            {
                repeatTimer.Stop();
                return;
            }
            repeatTimer.Interval = 65;
            StepBy(repeatDirection * step);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);

            Color outerBg = Parent != null ? Parent.BackColor : palette.CardBg;
            using (SolidBrush ob = new SolidBrush(outerBg))
            {
                g.FillRectangle(ob, ClientRectangle);
            }

            float r = 10f * dpiScale;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float sw = SideBtnWidth;

            using (GraphicsPath path = DrawUtils.CreateRoundedRect(rect, r))
            using (SolidBrush fill = new SolidBrush(palette.InputBg))
            {
                g.FillPath(fill, path);

                // 左右按钮悬停与按压区域裁剪填充
                Region oldClip = g.Clip;
                g.SetClip(path);

                DrawSideZone(g, new RectangleF(0f, 0f, sw, Height), -1);
                DrawSideZone(g, new RectangleF(Width - sw, 0f, sw, Height), 1);

                using (Pen divPen = new Pen(palette.Divider, 1f))
                {
                    g.DrawLine(divPen, sw, 6f * dpiScale, sw, Height - 6f * dpiScale);
                    g.DrawLine(divPen, Width - sw, 6f * dpiScale, Width - sw, Height - 6f * dpiScale);
                }

                g.Clip = oldClip;

                Color borderColor = inputFocused ? palette.InputFocusBorder : palette.InputBorder;
                float borderW = inputFocused ? 1.5f : 1f;
                using (Pen borderPen = new Pen(borderColor, borderW))
                {
                    g.DrawPath(borderPen, path);
                }
            }
        }

        private void DrawSideZone(Graphics g, RectangleF zone, int part)
        {
            if (pressedPart == part)
            {
                using (SolidBrush b = new SolidBrush(palette.NeutralBtnPressed))
                {
                    g.FillRectangle(b, zone);
                }
            }
            else if (hoverPart == part)
            {
                using (SolidBrush b = new SolidBrush(palette.NeutralBtnHover))
                {
                    g.FillRectangle(b, zone);
                }
            }

            Color signColor = hoverPart == part ? palette.TextPrimary : palette.TextSecondary;
            float cx = zone.X + zone.Width / 2f;
            float cy = zone.Y + zone.Height / 2f;
            float halfLen = 4.6f * dpiScale;

            using (Pen signPen = new Pen(signColor, 1.7f * dpiScale))
            {
                signPen.StartCap = LineCap.Round;
                signPen.EndCap = LineCap.Round;
                g.DrawLine(signPen, cx - halfLen, cy, cx + halfLen, cy);
                if (part > 0)
                {
                    g.DrawLine(signPen, cx, cy - halfLen, cx, cy + halfLen);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                repeatTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class ModernToggleRow : Control
    {
        private ThemePalette palette = ThemePalette.Dark;
        private float dpiScale = 1f;
        private bool isChecked;
        private bool isHovered;
        private string titleText = "";

        public event EventHandler CheckedChanged;

        public ModernToggleRow()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public string Title
        {
            get { return titleText; }
            set { titleText = value ?? ""; Invalidate(); }
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                Invalidate();
                EventHandler handler = CheckedChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public void SetCheckedSilent(bool value)
        {
            if (isChecked == value) return;
            isChecked = value;
            Invalidate();
        }

        public void ApplyTheme(ThemePalette p, float scale)
        {
            palette = p;
            dpiScale = scale;
            BackColor = p.CardBg;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            isHovered = false;
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Focus();
            Checked = !Checked;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space)
            {
                Checked = !Checked;
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);

            Color bg = Parent != null ? Parent.BackColor : palette.CardBg;
            using (SolidBrush b = new SolidBrush(bg))
            {
                g.FillRectangle(b, ClientRectangle);
            }

            if (isHovered)
            {
                Color hoverBg = palette.IsDark
                    ? Color.FromArgb(10, 255, 255, 255)
                    : Color.FromArgb(8, 0, 0, 0);
                RectangleF hr = new RectangleF(4f * dpiScale, 3f * dpiScale, Width - 8f * dpiScale, Height - 6f * dpiScale);
                using (GraphicsPath hp = DrawUtils.CreateRoundedRect(hr, 8f * dpiScale))
                using (SolidBrush hb = new SolidBrush(hoverBg))
                {
                    g.FillPath(hb, hp);
                }
            }

            float padX = 10f * dpiScale;
            float swW = 36f * dpiScale;
            float swH = 20f * dpiScale;
            RectangleF trackRect = new RectangleF(
                Width - padX - swW,
                (Height - swH) / 2f,
                swW,
                swH);

            using (Font textFont = new Font(ThemeHelper.GetUiFontFamily(), 9.2f, FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(palette.TextPrimary))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                RectangleF textRect = new RectangleF(padX, 0f, trackRect.X - padX - 10f * dpiScale, Height);
                g.DrawString(titleText, textFont, tb, textRect, sf);
            }

            Color trackColor = isChecked ? palette.Accent : palette.SwitchTrackOff;
            using (GraphicsPath tp = DrawUtils.CreateRoundedRect(trackRect, swH / 2f))
            using (SolidBrush tf = new SolidBrush(trackColor))
            {
                g.FillPath(tf, tp);
            }

            float thumbMargin = 2.2f * dpiScale;
            float thumbSize = swH - thumbMargin * 2f;
            float thumbX = isChecked ? (trackRect.Right - thumbMargin - thumbSize) : (trackRect.X + thumbMargin);
            float thumbY = trackRect.Y + thumbMargin;
            using (SolidBrush thumbBrush = new SolidBrush(palette.SwitchThumb))
            {
                g.FillEllipse(thumbBrush, thumbX, thumbY, thumbSize, thumbSize);
            }
        }
    }

    internal sealed class ToastBanner : Control
    {
        private readonly Timer hideTimer;
        private ThemePalette palette = ThemePalette.Dark;
        private float dpiScale = 1f;
        private string message = "";
        private VectorIconKind iconKind = VectorIconKind.Info;
        private Color iconColor = ThemePalette.Dark.StatusGreen;

        public ToastBanner()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Visible = false;
            Cursor = Cursors.Hand;

            hideTimer = new Timer();
            hideTimer.Interval = 3000;
            hideTimer.Tick += HideTimer_Tick;
        }

        public void ApplyTheme(ThemePalette p, float scale)
        {
            palette = p;
            dpiScale = scale;
            Invalidate();
        }

        public void ShowMessage(string text, VectorIconKind kind, Color accent, int durationMs)
        {
            message = text ?? "";
            iconKind = kind;
            iconColor = accent;
            hideTimer.Stop();
            hideTimer.Interval = Math.Max(1500, durationMs);
            Visible = true;
            BringToFront();
            Invalidate();
            hideTimer.Start();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            hideTimer.Stop();
            Visible = false;
        }

        private void HideTimer_Tick(object sender, EventArgs e)
        {
            hideTimer.Stop();
            Visible = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);

            Color outerBg = palette.CardBg;
            using (SolidBrush ob = new SolidBrush(outerBg))
            {
                g.FillRectangle(ob, ClientRectangle);
            }

            float r = 10f * dpiScale;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = DrawUtils.CreateRoundedRect(rect, r))
            using (SolidBrush fill = new SolidBrush(palette.ToastBg))
            using (Pen border = new Pen(palette.ToastBorder, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            float iconSize = 15f * dpiScale;
            float iconX = 12f * dpiScale;
            float iconY = (Height - iconSize) / 2f;
            DrawUtils.DrawVectorIcon(g, iconKind, new RectangleF(iconX, iconY, iconSize, iconSize), iconColor, 1.75f * dpiScale);

            using (Font f = new Font(ThemeHelper.GetUiFontFamily(), 8.8f, FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(palette.ToastText))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                RectangleF tr = new RectangleF(iconX + iconSize + 8f * dpiScale, 0f, Width - (iconX + iconSize + 18f * dpiScale), Height);
                g.DrawString(message, f, tb, tr, sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                hideTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class ModernMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly ThemePalette palette;

        public ModernMenuRenderer(ThemePalette p)
            : base(new ModernMenuColorTable(p))
        {
            palette = p;
            RoundedEdges = true;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? palette.TextPrimary : palette.DisabledText;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(palette.Divider, 1f))
            {
                e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
            }
        }
    }

    internal sealed class ModernMenuColorTable : ProfessionalColorTable
    {
        private readonly ThemePalette p;

        public ModernMenuColorTable(ThemePalette palette)
        {
            p = palette;
            UseSystemColors = false;
        }

        public override Color ToolStripDropDownBackground { get { return p.CardBg; } }
        public override Color MenuBorder { get { return p.CardBorder; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return p.NeutralBtnHover; } }
        public override Color ImageMarginGradientBegin { get { return p.CardBg; } }
        public override Color ImageMarginGradientMiddle { get { return p.CardBg; } }
        public override Color ImageMarginGradientEnd { get { return p.CardBg; } }
    }
}
