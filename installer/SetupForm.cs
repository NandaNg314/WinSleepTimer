using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SleepTimer.Setup
{
    internal static class SetupProgram
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static readonly IntPtr DpiAwarenessPerMonitorV2 = new IntPtr(-4);

        [STAThread]
        private static int Main(string[] args)
        {
            EnableHighDpi();

            bool uninstallMode = false;
            bool silentMode = false;
            bool createDesktop = true;
            bool createStartMenu = true;
            bool enableAutoStart = false;
            bool purgeUserData = false;
            string customDir = null;
            LanguagePreference langPref = LanguagePreference.Auto;

            string exeName = Path.GetFileNameWithoutExtension(Application.ExecutablePath) ?? "";
            if (exeName.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                uninstallMode = true;
            }

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i] ?? "";
                    if (Eq(a, "--uninstall") || Eq(a, "/U") || Eq(a, "-u")) uninstallMode = true;
                    else if (Eq(a, "--silent") || Eq(a, "/S") || Eq(a, "-s")) silentMode = true;
                    else if (Eq(a, "--no-desktop")) createDesktop = false;
                    else if (Eq(a, "--no-startmenu")) createStartMenu = false;
                    else if (Eq(a, "--autostart")) enableAutoStart = true;
                    else if (Eq(a, "--purge")) purgeUserData = true;
                    else if (Eq(a, "--lang=en")) langPref = LanguagePreference.EnUs;
                    else if (Eq(a, "--lang=zh")) langPref = LanguagePreference.ZhCn;
                    else if (a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
                        customDir = a.Substring(6).Trim('"');
                    else if (a.StartsWith("/D=", StringComparison.OrdinalIgnoreCase))
                        customDir = a.Substring(3).Trim('"');
                }
            }

            Strings.CurrentPreference = langPref;

            if (silentMode)
            {
                if (uninstallMode)
                {
                    OperationResult uRes = InstallerEngine.Uninstall(new UninstallOptions
                    {
                        InstallDirOverride = customDir,
                        PurgeUserData = purgeUserData
                    });
                    return uRes.Success ? 0 : 1;
                }
                else
                {
                    ExistingInstallInfo existing = InstallerEngine.DetectExistingInstall();
                    string dir = !string.IsNullOrEmpty(customDir)
                        ? customDir
                        : (existing.IsInstalled ? existing.InstallDir : InstallerEngine.GetDefaultInstallDir());
                    OperationResult iRes = InstallerEngine.Install(new InstallOptions
                    {
                        InstallDir = dir,
                        CreateDesktopShortcut = createDesktop,
                        CreateStartMenuShortcut = createStartMenu,
                        EnableAutoStart = enableAutoStart
                    });
                    return iRes.Success ? 0 : 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(uninstallMode, customDir, langPref));
            return 0;
        }

        private static bool Eq(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static void EnableHighDpi()
        {
            try
            {
                if (SetProcessDpiAwarenessContext(DpiAwarenessPerMonitorV2)) return;
            }
            catch { }

            try
            {
                SetProcessDPIAware();
            }
            catch { }
        }
    }

    internal sealed class SetupForm : Form
    {
        private const int WmDpiChanged = 0x02E0;
        private const int LogicalWidth = 476;

        private readonly bool isUninstallMode;
        private readonly ExistingInstallInfo existingInstall;
        private readonly int logicalHeight;

        private LanguagePreference languagePreference;
        private ThemePalette palette;
        private float dpiScale = 1f;
        private bool finished;
        private string installedExePath;
        private string lastDoneMessage;

        // 顶部品牌区与语言切换按钮
        private Panel headerPanel;
        private ModernButton btnLangToggle;
        private ToolTip toolTip;

        // 安装视图控件
        private RoundedCardPanel pathCard;
        private Label lblPathTitle;
        private Panel pathInputWrap;
        private TextBox txtInstallDir;
        private ModernButton btnBrowse;
        private Label lblPathHint;

        private RoundedCardPanel optionsCard;
        private ModernToggleRow toggleDesktop;
        private Panel div1;
        private ModernToggleRow toggleStartMenu;
        private Panel div2;
        private ModernToggleRow toggleAutoStart;

        // 卸载视图控件
        private RoundedCardPanel uninstallCard;
        private Label lblUninstallInfo;
        private Panel divUninstall;
        private ModernToggleRow togglePurgeData;

        // 完成视图控件
        private RoundedCardPanel doneCard;
        private Label lblDoneTitle;
        private Label lblDoneDetail;
        private Panel divDone;
        private ModernToggleRow toggleLaunchAfter;

        // 底部按钮与提示
        private ModernButton btnPrimary;
        private ModernButton btnSecondary;
        private ToastBanner toast;

        public SetupForm(bool uninstallMode, string customDir, LanguagePreference initialLang)
        {
            isUninstallMode = uninstallMode;
            languagePreference = initialLang;
            Strings.CurrentPreference = languagePreference;
            existingInstall = InstallerEngine.DetectExistingInstall();
            logicalHeight = isUninstallMode ? 356 : 478;
            palette = ThemeHelper.Resolve(ThemePreference.Auto);

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            BuildUi(customDir);
            dpiScale = ThemeHelper.GetWindowDpiScale(Handle);
            ApplyLocalizedTexts();
            ApplyThemeAndLayout();

            SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
        }

        private int S(float logicalPx)
        {
            return (int)Math.Round(logicalPx * dpiScale);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ApplyWindowChrome(Handle, palette);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (txtInstallDir != null)
            {
                txtInstallDir.SelectionStart = 0;
                txtInstallDir.SelectionLength = 0;
            }
            if (btnPrimary != null && btnPrimary.CanFocus)
            {
                btnPrimary.Focus();
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmDpiChanged)
            {
                int newDpi = (int)(m.WParam.ToInt64() & 0xFFFF);
                if (newDpi >= 72 && newDpi <= 480)
                {
                    dpiScale = newDpi / 96.0f;
                    ApplyThemeAndLayout();
                }
            }
            base.WndProc(ref m);
        }

        private void BuildUi(string customDir)
        {
            toolTip = new ToolTip();
            toolTip.InitialDelay = 300;

            headerPanel = new Panel();
            headerPanel.Paint += HeaderPanel_Paint;
            Controls.Add(headerPanel);

            btnLangToggle = new ModernButton();
            btnLangToggle.Variant = ModernButtonVariant.IconOnly;
            btnLangToggle.IconKind = VectorIconKind.Language;
            btnLangToggle.CornerRadius = 7f;
            btnLangToggle.Click += delegate { ToggleLanguage(); };
            headerPanel.Controls.Add(btnLangToggle);

            if (!isUninstallMode)
            {
                pathCard = new RoundedCardPanel();
                Controls.Add(pathCard);

                lblPathTitle = new Label();
                pathCard.Controls.Add(lblPathTitle);

                pathInputWrap = new Panel();
                pathInputWrap.Paint += PathInputWrap_Paint;
                pathCard.Controls.Add(pathInputWrap);

                txtInstallDir = new TextBox();
                txtInstallDir.BorderStyle = BorderStyle.None;
                txtInstallDir.Text = !string.IsNullOrEmpty(customDir)
                    ? customDir
                    : (existingInstall.IsInstalled ? existingInstall.InstallDir : InstallerEngine.GetDefaultInstallDir());
                pathInputWrap.Controls.Add(txtInstallDir);

                btnBrowse = new ModernButton();
                btnBrowse.Variant = ModernButtonVariant.Neutral;
                btnBrowse.CornerRadius = 8f;
                btnBrowse.Click += BtnBrowse_Click;
                pathCard.Controls.Add(btnBrowse);

                lblPathHint = new Label();
                lblPathHint.AutoEllipsis = true;
                pathCard.Controls.Add(lblPathHint);

                optionsCard = new RoundedCardPanel();
                Controls.Add(optionsCard);

                toggleDesktop = new ModernToggleRow();
                toggleDesktop.SetCheckedSilent(true);
                optionsCard.Controls.Add(toggleDesktop);

                div1 = new Panel();
                optionsCard.Controls.Add(div1);

                toggleStartMenu = new ModernToggleRow();
                toggleStartMenu.SetCheckedSilent(true);
                optionsCard.Controls.Add(toggleStartMenu);

                div2 = new Panel();
                optionsCard.Controls.Add(div2);

                toggleAutoStart = new ModernToggleRow();
                bool hadStartup = existingInstall.IsInstalled && StartupManager.HasAnyRegisteredEntry();
                toggleAutoStart.SetCheckedSilent(hadStartup);
                optionsCard.Controls.Add(toggleAutoStart);
            }
            else
            {
                uninstallCard = new RoundedCardPanel();
                Controls.Add(uninstallCard);

                lblUninstallInfo = new Label();
                uninstallCard.Controls.Add(lblUninstallInfo);

                divUninstall = new Panel();
                uninstallCard.Controls.Add(divUninstall);

                togglePurgeData = new ModernToggleRow();
                togglePurgeData.SetCheckedSilent(false);
                uninstallCard.Controls.Add(togglePurgeData);
            }

            doneCard = new RoundedCardPanel();
            doneCard.Visible = false;
            doneCard.Paint += DoneCard_Paint;
            Controls.Add(doneCard);

            lblDoneTitle = new Label();
            lblDoneTitle.TextAlign = ContentAlignment.MiddleCenter;
            doneCard.Controls.Add(lblDoneTitle);

            lblDoneDetail = new Label();
            lblDoneDetail.TextAlign = ContentAlignment.TopCenter;
            doneCard.Controls.Add(lblDoneDetail);

            divDone = new Panel();
            doneCard.Controls.Add(divDone);

            toggleLaunchAfter = new ModernToggleRow();
            toggleLaunchAfter.SetCheckedSilent(true);
            doneCard.Controls.Add(toggleLaunchAfter);

            btnPrimary = new ModernButton();
            btnPrimary.Variant = isUninstallMode ? ModernButtonVariant.Danger : ModernButtonVariant.Primary;
            btnPrimary.CornerRadius = 10f;
            btnPrimary.Click += BtnPrimary_Click;
            Controls.Add(btnPrimary);

            btnSecondary = new ModernButton();
            btnSecondary.Variant = ModernButtonVariant.Neutral;
            btnSecondary.CornerRadius = 10f;
            btnSecondary.Click += delegate { Close(); };
            Controls.Add(btnSecondary);

            toast = new ToastBanner();
            Controls.Add(toast);
            toast.BringToFront();
        }

        private void ApplyLocalizedTexts()
        {
            Strings.CurrentPreference = languagePreference;
            Text = isUninstallMode ? Strings.UninstallWindowTitle : Strings.SetupWindowTitle;

            toolTip.SetToolTip(btnLangToggle, string.Format(
                CultureInfo.InvariantCulture,
                Strings.FmtTipLanguage,
                Strings.GetLanguageDisplayName(languagePreference)));

            if (!isUninstallMode)
            {
                lblPathTitle.Text = Strings.SetupPathTitle;
                btnBrowse.Text = Strings.SetupBrowse;
                lblPathHint.Text = existingInstall.IsInstalled
                    ? string.Format(CultureInfo.InvariantCulture, Strings.FmtSetupPathHintUpgrade, existingInstall.InstalledVersion)
                    : Strings.SetupPathHintFresh;

                toggleDesktop.Title = Strings.SetupOptDesktop;
                toggleStartMenu.Title = Strings.SetupOptStartMenu;
                toggleAutoStart.Title = Strings.SetupOptAutoStart;
            }
            else
            {
                string targetDir = existingInstall.IsInstalled
                    ? existingInstall.InstallDir
                    : Path.GetDirectoryName(Application.ExecutablePath);
                lblUninstallInfo.Text = string.Format(CultureInfo.InvariantCulture, Strings.FmtUninstallInfo, targetDir);
                togglePurgeData.Title = Strings.UninstallOptPurge;
            }

            toggleLaunchAfter.Title = Strings.SetupLaunchAfter;
            btnSecondary.Text = Strings.SetupBtnCancel;

            if (finished)
            {
                lblDoneTitle.Text = isUninstallMode
                    ? Strings.SetupDoneUninstallTitle
                    : (existingInstall.IsInstalled ? Strings.SetupDoneUpgradeTitle : Strings.SetupDoneInstallTitle);
                if (!string.IsNullOrEmpty(lastDoneMessage)) lblDoneDetail.Text = lastDoneMessage;
                btnPrimary.Text = Strings.SetupBtnFinish;
            }
            else
            {
                btnPrimary.Text = isUninstallMode
                    ? Strings.UninstallBtnConfirm
                    : (existingInstall.IsInstalled ? Strings.SetupBtnUpgrade : Strings.SetupBtnInstall);
            }
        }

        private void ToggleLanguage()
        {
            languagePreference = Strings.IsChinese ? LanguagePreference.EnUs : LanguagePreference.ZhCn;
            ApplyLocalizedTexts();
            ApplyThemeAndLayout();
        }

        private void ApplyThemeAndLayout()
        {
            SuspendLayout();

            palette = ThemeHelper.Resolve(ThemePreference.Auto);
            BackColor = palette.CanvasBg;
            ForeColor = palette.TextPrimary;
            ThemeHelper.ApplyWindowChrome(Handle, palette);

            ClientSize = new Size(S(LogicalWidth), S(logicalHeight));

            int padX = S(20);
            int contentW = ClientSize.Width - padX * 2;
            string uiFont = ThemeHelper.GetUiFontFamily();

            headerPanel.BackColor = palette.CanvasBg;
            headerPanel.SetBounds(padX, S(16), contentW, S(44));

            int langBtnSz = S(28);
            btnLangToggle.SetBounds(contentW - langBtnSz, S(6), langBtnSz, langBtnSz);
            btnLangToggle.ApplyTheme(palette, dpiScale);

            if (!isUninstallMode)
            {
                pathCard.SetBounds(padX, S(72), contentW, S(114));
                pathCard.ApplyTheme(palette, dpiScale);

                lblPathTitle.BackColor = palette.CardBg;
                lblPathTitle.ForeColor = palette.TextSecondary;
                lblPathTitle.Font = new Font(uiFont, 8.8f, FontStyle.Bold);
                lblPathTitle.SetBounds(S(16), S(14), contentW - S(32), S(18));

                int browseW = S(74);
                int rowH = S(36);
                int inputW = contentW - S(32) - browseW - S(8);
                pathInputWrap.BackColor = palette.CardBg;
                pathInputWrap.SetBounds(S(16), S(38), inputW, rowH);

                txtInstallDir.BackColor = palette.InputBg;
                txtInstallDir.ForeColor = palette.TextPrimary;
                txtInstallDir.Font = new Font(uiFont, 9f, FontStyle.Regular);
                int tbH = txtInstallDir.PreferredHeight;
                txtInstallDir.SetBounds(S(10), Math.Max(2, (rowH - tbH) / 2), inputW - S(20), tbH);

                btnBrowse.SetBounds(S(16) + inputW + S(8), S(38), browseW, rowH);
                btnBrowse.ApplyTheme(palette, dpiScale);

                lblPathHint.BackColor = palette.CardBg;
                lblPathHint.ForeColor = palette.TextMuted;
                lblPathHint.Font = new Font(uiFont, 8.3f, FontStyle.Regular);
                lblPathHint.SetBounds(S(16), S(82), contentW - S(32), S(20));

                optionsCard.SetBounds(padX, S(198), contentW, S(126));
                optionsCard.ApplyTheme(palette, dpiScale);

                int insetX = S(6);
                int insetY = S(6);
                int optH = S(37);
                toggleDesktop.SetBounds(insetX, insetY, contentW - insetX * 2, optH);
                toggleDesktop.ApplyTheme(palette, dpiScale);

                div1.BackColor = palette.Divider;
                div1.SetBounds(S(16), insetY + optH + S(1), contentW - S(32), 1);

                int y2 = insetY + optH + S(2);
                toggleStartMenu.SetBounds(insetX, y2, contentW - insetX * 2, optH);
                toggleStartMenu.ApplyTheme(palette, dpiScale);

                div2.BackColor = palette.Divider;
                div2.SetBounds(S(16), y2 + optH + S(1), contentW - S(32), 1);

                int y3 = y2 + optH + S(2);
                toggleAutoStart.SetBounds(insetX, y3, contentW - insetX * 2, optH);
                toggleAutoStart.ApplyTheme(palette, dpiScale);
            }
            else
            {
                uninstallCard.SetBounds(padX, S(72), contentW, S(138));
                uninstallCard.ApplyTheme(palette, dpiScale);

                lblUninstallInfo.BackColor = palette.CardBg;
                lblUninstallInfo.ForeColor = palette.TextSecondary;
                lblUninstallInfo.Font = new Font(uiFont, 9f, FontStyle.Regular);
                lblUninstallInfo.SetBounds(S(16), S(16), contentW - S(32), S(68));

                divUninstall.BackColor = palette.Divider;
                divUninstall.SetBounds(S(16), S(88), contentW - S(32), 1);

                togglePurgeData.SetBounds(S(6), S(93), contentW - S(12), S(38));
                togglePurgeData.ApplyTheme(palette, dpiScale);
            }

            int doneH = isUninstallMode ? S(138) : S(252);
            doneCard.SetBounds(padX, S(72), contentW, doneH);
            doneCard.ApplyTheme(palette, dpiScale);

            lblDoneTitle.BackColor = palette.CardBg;
            lblDoneTitle.ForeColor = palette.TextPrimary;
            lblDoneTitle.Font = new Font(uiFont, 12.5f, FontStyle.Bold);
            lblDoneTitle.SetBounds(S(20), S(74), contentW - S(40), S(28));

            lblDoneDetail.BackColor = palette.CardBg;
            lblDoneDetail.ForeColor = palette.TextSecondary;
            lblDoneDetail.Font = new Font(uiFont, 8.8f, FontStyle.Regular);
            lblDoneDetail.SetBounds(S(20), S(106), contentW - S(40), S(48));

            divDone.Visible = !isUninstallMode;
            toggleLaunchAfter.Visible = !isUninstallMode;
            if (!isUninstallMode)
            {
                divDone.BackColor = palette.Divider;
                divDone.SetBounds(S(16), S(196), contentW - S(32), 1);
                toggleLaunchAfter.SetBounds(S(6), S(202), contentW - S(12), S(38));
                toggleLaunchAfter.ApplyTheme(palette, dpiScale);
            }

            int btnTop = ClientSize.Height - S(104);
            btnPrimary.SetBounds(padX, btnTop, contentW, S(42));
            btnPrimary.ApplyTheme(palette, dpiScale);

            btnSecondary.SetBounds(padX, btnTop + S(50), contentW, S(38));
            btnSecondary.ApplyTheme(palette, dpiScale);

            toast.SetBounds(padX + S(10), btnTop - S(48), contentW - S(20), S(36));
            toast.ApplyTheme(palette, dpiScale);

            ResumeLayout(true);
            headerPanel.Invalidate();
            if (pathInputWrap != null) pathInputWrap.Invalidate();
        }

        private void HeaderPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);

            float badgeSz = 36f * dpiScale;
            RectangleF iconBg = new RectangleF(0f, (headerPanel.Height - badgeSz) / 2f, badgeSz, badgeSz);
            Color c1 = isUninstallMode ? palette.StatusRed : Color.FromArgb(255, 18, 128, 255);
            Color c2 = isUninstallMode ? Color.FromArgb(255, 195, 36, 30) : Color.FromArgb(255, 0, 88, 204);

            using (GraphicsPath p = DrawUtils.CreateRoundedRect(iconBg, 9f * dpiScale))
            using (LinearGradientBrush lgb = new LinearGradientBrush(iconBg, c1, c2, LinearGradientMode.Vertical))
            {
                g.FillPath(lgb, p);
            }

            DrawUtils.DrawVectorIcon(
                g,
                VectorIconKind.Power,
                new RectangleF(iconBg.X + 7f * dpiScale, iconBg.Y + 7f * dpiScale, badgeSz - 14f * dpiScale, badgeSz - 14f * dpiScale),
                Color.White,
                2.0f * dpiScale);

            string uiFont = ThemeHelper.GetUiFontFamily();
            string title = isUninstallMode ? Strings.UninstallWindowTitle : Strings.SetupWindowTitle;
            string sub = isUninstallMode
                ? Strings.UninstallSubtitle
                : string.Format(
                    CultureInfo.InvariantCulture,
                    existingInstall.IsInstalled ? Strings.SetupSubtitleUpgrade : Strings.SetupSubtitleInstall,
                    InstallerEngine.AppVersion);

            float tx = badgeSz + 12f * dpiScale;
            float maxTextW = Math.Max(80f, headerPanel.Width - tx - 36f * dpiScale);
            using (Font tf = new Font(uiFont, 11.5f, FontStyle.Bold))
            using (Font sf = new Font(uiFont, 8.4f, FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(palette.TextPrimary))
            using (SolidBrush sb = new SolidBrush(palette.TextSecondary))
            using (StringFormat fmt = new StringFormat())
            {
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(title, tf, tb, new RectangleF(tx, 2f * dpiScale, maxTextW, 22f * dpiScale), fmt);
                g.DrawString(sub, sf, sb, new RectangleF(tx, 24f * dpiScale, maxTextW, 18f * dpiScale), fmt);
            }
        }

        private void PathInputWrap_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);
            RectangleF r = new RectangleF(0.5f, 0.5f, pathInputWrap.Width - 1.5f, pathInputWrap.Height - 1.5f);
            using (GraphicsPath p = DrawUtils.CreateRoundedRect(r, 8f * dpiScale))
            using (SolidBrush fill = new SolidBrush(palette.InputBg))
            using (Pen pen = new Pen(palette.InputBorder, 1f))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
            }
        }

        private void DoneCard_Paint(object sender, PaintEventArgs e)
        {
            if (!doneCard.Visible) return;
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);

            float circleSz = 42f * dpiScale;
            RectangleF circle = new RectangleF((doneCard.Width - circleSz) / 2f, 22f * dpiScale, circleSz, circleSz);
            Color fillCol = ThemeHelper.Blend(palette.CardBg, palette.StatusGreen, palette.IsDark ? 0.18f : 0.12f);
            using (SolidBrush fb = new SolidBrush(fillCol))
            using (Pen bp = new Pen(Color.FromArgb(90, palette.StatusGreen), 1.2f))
            {
                g.FillEllipse(fb, circle);
                g.DrawEllipse(bp, circle);
            }

            DrawUtils.DrawVectorIcon(
                g,
                VectorIconKind.Check,
                new RectangleF(circle.X + 9f * dpiScale, circle.Y + 9f * dpiScale, circleSz - 18f * dpiScale, circleSz - 18f * dpiScale),
                palette.StatusGreen,
                2.2f * dpiScale);
        }

        private void BtnBrowse_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = Strings.SetupBrowseDesc;
                if (Directory.Exists(txtInstallDir.Text))
                {
                    dlg.SelectedPath = txtInstallDir.Text;
                }
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    string selected = dlg.SelectedPath.TrimEnd('\\', '/');
                    string leaf = Path.GetFileName(selected);
                    if (!string.Equals(leaf, InstallerEngine.AppName, StringComparison.OrdinalIgnoreCase))
                    {
                        selected = Path.Combine(selected, InstallerEngine.AppName);
                    }
                    txtInstallDir.Text = selected;
                }
            }
        }

        private void BtnPrimary_Click(object sender, EventArgs e)
        {
            if (finished)
            {
                if (!isUninstallMode && toggleLaunchAfter.Checked && !string.IsNullOrEmpty(installedExePath) && File.Exists(installedExePath))
                {
                    try { Process.Start(installedExePath); } catch { }
                }
                Close();
                return;
            }

            btnPrimary.Enabled = false;
            btnSecondary.Enabled = false;
            Cursor = Cursors.WaitCursor;
            Application.DoEvents();

            OperationResult res;
            if (!isUninstallMode)
            {
                res = InstallerEngine.Install(new InstallOptions
                {
                    InstallDir = txtInstallDir.Text,
                    CreateDesktopShortcut = toggleDesktop.Checked,
                    CreateStartMenuShortcut = toggleStartMenu.Checked,
                    EnableAutoStart = toggleAutoStart.Checked
                });
            }
            else
            {
                res = InstallerEngine.Uninstall(new UninstallOptions
                {
                    PurgeUserData = togglePurgeData.Checked
                });
            }

            Cursor = Cursors.Default;

            if (!res.Success)
            {
                btnPrimary.Enabled = true;
                btnSecondary.Enabled = true;
                toast.ShowMessage(res.Message, VectorIconKind.Alert, palette.StatusRed, 4500);
                return;
            }

            finished = true;
            installedExePath = res.InstalledExePath;
            lastDoneMessage = res.Message;

            if (pathCard != null) pathCard.Visible = false;
            if (optionsCard != null) optionsCard.Visible = false;
            if (uninstallCard != null) uninstallCard.Visible = false;

            lblDoneTitle.Text = isUninstallMode
                ? Strings.SetupDoneUninstallTitle
                : (existingInstall.IsInstalled ? Strings.SetupDoneUpgradeTitle : Strings.SetupDoneInstallTitle);
            lblDoneDetail.Text = res.Message;
            doneCard.Visible = true;
            doneCard.Invalidate();

            btnPrimary.Variant = ModernButtonVariant.Primary;
            btnPrimary.Text = Strings.SetupBtnFinish;
            btnPrimary.Enabled = true;
            btnSecondary.Visible = false;
        }

        private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (!IsDisposed) ApplyThemeAndLayout();
                }));
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
                if (toolTip != null) toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
