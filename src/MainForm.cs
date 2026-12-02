using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SleepTimer
{
    internal sealed class MainForm : Form
    {
        private const int WmDpiChanged = 0x02E0;
        private const int LogicalWidth = 432;
        private const int LogicalHeight = 650;

        private readonly ShutdownSyncService syncService;
        private readonly bool startMinimized;

        private ThemePreference themePreference;
        private LanguagePreference languagePreference;
        private ThemePalette palette;
        private float dpiScale = 1f;

        // 顶部工具栏
        private Panel headerPanel;
        private ModernButton btnSyncNow;
        private ModernButton btnLangToggle;
        private ModernButton btnThemeToggle;

        // Hero 状态卡片
        private HeroStatusCard heroCard;

        // 配置卡片
        private RoundedCardPanel configCard;
        private SegmentedControl modeSegment;
        private Panel afterPanel;
        private ModernStepper stepperMinutes;
        private Label lblMinutesUnit;
        private ModernButton[] afterQuickButtons;

        private Panel atPanel;
        private ModernStepper stepperHour;
        private Label lblTimeColon;
        private ModernStepper stepperMinute;
        private ModernButton[] atQuickButtons;

        private Panel previewDivider;
        private Label lblPreview;

        // 选项卡片
        private RoundedCardPanel optionsCard;
        private ModernToggleRow toggleForce;
        private Panel optionsDivider;
        private ModernToggleRow toggleTray;
        private Panel optionsDivider2;
        private ModernToggleRow toggleAutoStart;

        // 操作按钮与 Toast
        private ModernButton btnStart;
        private ModernButton btnCancel;
        private ToastBanner toast;

        // 辅助与托盘
        private ToolTip toolTip;
        private Timer uiTimer;
        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;
        private ToolStripMenuItem trayShowItem;
        private ToolStripMenuItem trayQuick30Item;
        private ToolStripMenuItem trayQuick60Item;
        private ToolStripMenuItem trayQuick120Item;
        private ToolStripMenuItem trayCancelItem;
        private ToolStripMenuItem traySyncItem;
        private ToolStripMenuItem trayExitItem;
        private IntPtr currentTrayHIcon;

        // 运行态追踪
        private SyncSnapshot currentSnapshot;
        private int lastDisplayedRemainingSec = int.MinValue;
        private int lastPreviewMinuteKey = -1;
        private DateTime lastActivatedSyncUtc = DateTime.MinValue;
        private bool allowExit;
        private bool trayTipShownOnce;
        private bool initializing = true;

        private static readonly int[] AfterPresets = new int[] { 30, 60, 120, 240 };

        public MainForm(bool startMinimized, LanguagePreference? langOverride)
        {
            this.startMinimized = startMinimized;
            syncService = new ShutdownSyncService();

            PersistedState saved = syncService.Settings;
            themePreference = (ThemePreference)saved.ThemeMode;
            languagePreference = langOverride.HasValue ? langOverride.Value : (LanguagePreference)saved.LanguageMode;
            Strings.CurrentPreference = languagePreference;
            palette = ThemeHelper.Resolve(themePreference);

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
            Text = "SleepTimer";
            KeyPreview = true;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // 图标提取失败时保持默认
            }

            BuildUi(saved);
            BuildTray();

            dpiScale = ThemeHelper.GetWindowDpiScale(Handle);
            ApplyLocalizedTexts();
            ApplyThemeAndLayout();

            syncService.SyncChanged += SyncService_SyncChanged;
            SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;

            uiTimer = new Timer();
            uiTimer.Interval = 200;
            uiTimer.Tick += UiTimer_Tick;
            uiTimer.Start();

            syncService.Start();
            currentSnapshot = syncService.Current;
            initializing = false;

            RefreshAllUi(true);

            if (this.startMinimized)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
            }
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
            if (startMinimized)
            {
                Hide();
            }
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            // 切回窗口时静默对账系统关机计划与开机自启动真实注册表状态
            if (!initializing)
            {
                SyncAutoStartToggleFromRegistry();
                if ((DateTime.UtcNow - lastActivatedSyncUtc).TotalSeconds >= 3.0)
                {
                    lastActivatedSyncUtc = DateTime.UtcNow;
                    syncService.SyncFromSystem(true);
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SaveCurrentPreferences();

            if (!allowExit && e.CloseReason == CloseReason.UserClosing && toggleTray.Checked)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }

            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == (int)Program.WmShowMainWindow)
            {
                RestoreFromTray();
                syncService.ReloadActiveFromDiskAndSync();
                return;
            }

            if (m.Msg == (int)Program.WmSyncState)
            {
                syncService.ReloadActiveFromDiskAndSync();
                return;
            }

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

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5)
            {
                TriggerManualSync();
                return true;
            }
            if (keyData == Keys.Escape)
            {
                if (toggleTray.Checked) HideToTray();
                else WindowState = FormWindowState.Minimized;
                return true;
            }
            if (keyData == (Keys.Control | Keys.Tab))
            {
                modeSegment.SelectedIndex = modeSegment.SelectedIndex == 0 ? 1 : 0;
                return true;
            }
            if (keyData == (Keys.Control | Keys.Shift | Keys.X))
            {
                ExecuteCancel(true);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D1)) { ApplyQuickPreset(0); return true; }
            if (keyData == (Keys.Control | Keys.D2)) { ApplyQuickPreset(1); return true; }
            if (keyData == (Keys.Control | Keys.D3)) { ApplyQuickPreset(2); return true; }
            if (keyData == (Keys.Control | Keys.D4)) { ApplyQuickPreset(3); return true; }

            if (keyData == Keys.Enter && ActiveControl != btnCancel)
            {
                ExecuteSchedule();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BuildUi(PersistedState saved)
        {
            toolTip = new ToolTip();
            toolTip.InitialDelay = 350;
            toolTip.ReshowDelay = 150;

            // 1. 顶部精简栏（品牌图标 + 标题 + 同步状态 + 同步/语言/主题 3 枚矢量微图标按钮）
            headerPanel = new Panel();
            headerPanel.Paint += HeaderPanel_Paint;
            Controls.Add(headerPanel);

            btnSyncNow = new ModernButton();
            btnSyncNow.Variant = ModernButtonVariant.IconOnly;
            btnSyncNow.IconKind = VectorIconKind.Sync;
            btnSyncNow.CornerRadius = 7f;
            btnSyncNow.Click += delegate { TriggerManualSync(); };
            headerPanel.Controls.Add(btnSyncNow);

            btnLangToggle = new ModernButton();
            btnLangToggle.Variant = ModernButtonVariant.IconOnly;
            btnLangToggle.IconKind = VectorIconKind.Language;
            btnLangToggle.CornerRadius = 7f;
            btnLangToggle.Click += delegate { CycleLanguagePreference(); };
            headerPanel.Controls.Add(btnLangToggle);

            btnThemeToggle = new ModernButton();
            btnThemeToggle.Variant = ModernButtonVariant.IconOnly;
            btnThemeToggle.CornerRadius = 7f;
            btnThemeToggle.Click += delegate { CycleThemePreference(); };
            headerPanel.Controls.Add(btnThemeToggle);

            // 2. Hero 倒计时与状态卡片
            heroCard = new HeroStatusCard();
            Controls.Add(heroCard);

            // 3. 定时配置卡片
            configCard = new RoundedCardPanel();
            Controls.Add(configCard);

            modeSegment = new SegmentedControl();
            modeSegment.Items = new string[] { Strings.ModeCountdown, Strings.ModeSpecificTime };
            modeSegment.SelectedIndex = saved.ModeIndex;
            modeSegment.SelectedIndexChanged += delegate
            {
                UpdateModePanels();
                UpdatePreviewText(true);
                SaveCurrentPreferences();
            };
            configCard.Controls.Add(modeSegment);

            // 3A. 倒计时模式面板
            afterPanel = new Panel();
            configCard.Controls.Add(afterPanel);

            stepperMinutes = new ModernStepper();
            stepperMinutes.Minimum = 1;
            stepperMinutes.Maximum = 43200;
            stepperMinutes.Step = 5;
            stepperMinutes.SetValueSilent(saved.LastMinutes);
            stepperMinutes.ValueChanged += delegate
            {
                SyncQuickPillSelection();
                UpdatePreviewText(true);
                SaveCurrentPreferences();
            };
            afterPanel.Controls.Add(stepperMinutes);

            lblMinutesUnit = new Label();
            lblMinutesUnit.TextAlign = ContentAlignment.MiddleLeft;
            afterPanel.Controls.Add(lblMinutesUnit);

            afterQuickButtons = new ModernButton[AfterPresets.Length];
            for (int i = 0; i < AfterPresets.Length; i++)
            {
                int presetMinutes = AfterPresets[i];
                ModernButton pill = new ModernButton();
                pill.Variant = ModernButtonVariant.Pill;
                pill.CornerRadius = 8f;
                pill.Tag = presetMinutes;
                pill.Click += delegate
                {
                    stepperMinutes.Value = presetMinutes;
                    SyncQuickPillSelection();
                    UpdatePreviewText(true);
                };
                afterPanel.Controls.Add(pill);
                afterQuickButtons[i] = pill;
            }

            // 3B. 指定时刻模式面板
            atPanel = new Panel();
            configCard.Controls.Add(atPanel);

            stepperHour = new ModernStepper();
            stepperHour.Minimum = 0;
            stepperHour.Maximum = 23;
            stepperHour.Step = 1;
            stepperHour.PadTwoDigits = true;
            stepperHour.WrapAround = true;
            stepperHour.SetValueSilent(saved.LastTargetHour);
            stepperHour.ValueChanged += delegate
            {
                SyncAtQuickPillSelection();
                UpdatePreviewText(true);
                SaveCurrentPreferences();
            };
            atPanel.Controls.Add(stepperHour);

            lblTimeColon = new Label();
            lblTimeColon.Text = ":";
            lblTimeColon.TextAlign = ContentAlignment.MiddleCenter;
            atPanel.Controls.Add(lblTimeColon);

            stepperMinute = new ModernStepper();
            stepperMinute.Minimum = 0;
            stepperMinute.Maximum = 59;
            stepperMinute.Step = 5;
            stepperMinute.PadTwoDigits = true;
            stepperMinute.WrapAround = true;
            stepperMinute.SetValueSilent(saved.LastTargetMinute);
            stepperMinute.ValueChanged += delegate
            {
                SyncAtQuickPillSelection();
                UpdatePreviewText(true);
                SaveCurrentPreferences();
            };
            atPanel.Controls.Add(stepperMinute);

            atQuickButtons = new ModernButton[4];
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                ModernButton pill = new ModernButton();
                pill.Variant = ModernButtonVariant.Pill;
                pill.CornerRadius = 8f;
                pill.Click += delegate { ApplyAtQuickPreset(idx); };
                atPanel.Controls.Add(pill);
                atQuickButtons[i] = pill;
            }

            previewDivider = new Panel();
            configCard.Controls.Add(previewDivider);

            lblPreview = new Label();
            lblPreview.TextAlign = ContentAlignment.MiddleLeft;
            lblPreview.AutoEllipsis = true;
            configCard.Controls.Add(lblPreview);

            // 4. 选项卡片
            optionsCard = new RoundedCardPanel();
            Controls.Add(optionsCard);

            toggleForce = new ModernToggleRow();
            toggleForce.SetCheckedSilent(saved.ForceClose);
            toggleForce.CheckedChanged += delegate { SaveCurrentPreferences(); };
            optionsCard.Controls.Add(toggleForce);

            optionsDivider = new Panel();
            optionsCard.Controls.Add(optionsDivider);

            toggleTray = new ModernToggleRow();
            toggleTray.SetCheckedSilent(saved.MinimizeToTrayOnClose);
            toggleTray.CheckedChanged += delegate { SaveCurrentPreferences(); };
            optionsCard.Controls.Add(toggleTray);

            optionsDivider2 = new Panel();
            optionsCard.Controls.Add(optionsDivider2);

            toggleAutoStart = new ModernToggleRow();
            SyncAutoStartToggleFromRegistry();
            toggleAutoStart.CheckedChanged += ToggleAutoStart_CheckedChanged;
            optionsCard.Controls.Add(toggleAutoStart);

            // 5. 主次操作按钮
            btnStart = new ModernButton();
            btnStart.Variant = ModernButtonVariant.Primary;
            btnStart.CornerRadius = 10f;
            btnStart.Click += delegate { ExecuteSchedule(); };
            Controls.Add(btnStart);

            btnCancel = new ModernButton();
            btnCancel.Variant = ModernButtonVariant.Danger;
            btnCancel.CornerRadius = 10f;
            btnCancel.Click += delegate { ExecuteCancel(false); };
            Controls.Add(btnCancel);

            // 6. 非阻塞悬浮 Toast
            toast = new ToastBanner();
            Controls.Add(toast);
            toast.BringToFront();

            UpdateModePanels();
            SyncQuickPillSelection();
            SyncAtQuickPillSelection();
        }

        private void BuildTray()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.ShowImageMargin = false;

            trayShowItem = new ToolStripMenuItem();
            trayShowItem.Click += delegate { RestoreFromTray(); };
            trayMenu.Items.Add(trayShowItem);

            trayMenu.Items.Add(new ToolStripSeparator());

            trayQuick30Item = AddTrayQuickItem(30);
            trayQuick60Item = AddTrayQuickItem(60);
            trayQuick120Item = AddTrayQuickItem(120);

            trayCancelItem = new ToolStripMenuItem();
            trayCancelItem.Click += delegate { ExecuteCancel(true); };
            trayMenu.Items.Add(trayCancelItem);

            trayMenu.Items.Add(new ToolStripSeparator());

            traySyncItem = new ToolStripMenuItem();
            traySyncItem.Click += delegate { TriggerManualSync(); };
            trayMenu.Items.Add(traySyncItem);

            trayExitItem = new ToolStripMenuItem();
            trayExitItem.Click += delegate
            {
                allowExit = true;
                Close();
            };
            trayMenu.Items.Add(trayExitItem);

            trayIcon = new NotifyIcon();
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.Visible = true;
            trayIcon.MouseClick += TrayIcon_MouseClick;
            trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private ToolStripMenuItem AddTrayQuickItem(int minutes)
        {
            ToolStripMenuItem item = new ToolStripMenuItem();
            item.Click += delegate
            {
                DateTime target = DateTime.Now.AddMinutes(minutes);
                ScheduleResult res = syncService.Schedule(target, toggleForce.Checked);
                currentSnapshot = res.Snapshot;
                if (res.Success)
                {
                    stepperMinutes.SetValueSilent(minutes);
                    modeSegment.SelectedIndex = 0;
                    SyncQuickPillSelection();
                    RefreshAllUi(true);
                    if (Visible)
                    {
                        ShowToast(res.Message, VectorIconKind.Check, palette.StatusGreen, 2800);
                    }
                    else
                    {
                        trayIcon.ShowBalloonTip(2000, "SleepTimer", res.Message, ToolTipIcon.Info);
                    }
                }
                else
                {
                    RestoreFromTray();
                    ShowToast(res.Message, VectorIconKind.Alert, palette.StatusRed, 4000);
                }
            };
            trayMenu.Items.Add(item);
            return item;
        }

        private void ApplyLocalizedTexts()
        {
            Strings.CurrentPreference = languagePreference;

            toolTip.SetToolTip(btnSyncNow, Strings.TipSyncNow);
            toolTip.SetToolTip(btnLangToggle, string.Format(
                CultureInfo.InvariantCulture,
                Strings.FmtTipLanguage,
                Strings.GetLanguageDisplayName(languagePreference)));

            modeSegment.Items = new string[] { Strings.ModeCountdown, Strings.ModeSpecificTime };
            lblMinutesUnit.Text = Strings.MinutesUnit;

            string[] afterLabels = Strings.AfterPresetLabels;
            for (int i = 0; i < afterQuickButtons.Length && i < afterLabels.Length; i++)
            {
                afterQuickButtons[i].Text = afterLabels[i];
            }

            string[] atLabels = Strings.AtPresetLabels;
            for (int i = 0; i < atQuickButtons.Length && i < atLabels.Length; i++)
            {
                atQuickButtons[i].Text = atLabels[i];
            }

            toggleForce.Title = Strings.OptForceClose;
            toolTip.SetToolTip(toggleForce, Strings.TipForceClose);

            toggleTray.Title = Strings.OptMinToTray;
            toolTip.SetToolTip(toggleTray, Strings.TipMinToTray);

            toggleAutoStart.Title = Strings.OptAutoStart;
            SyncAutoStartToggleFromRegistry();

            btnCancel.Text = Strings.BtnCancel;

            if (trayShowItem != null)
            {
                trayShowItem.Text = Strings.TrayShow;
                trayShowItem.Font = new Font(ThemeHelper.GetUiFontFamily(), 9f, FontStyle.Bold);
                trayQuick30Item.Text = Strings.TrayQuick30;
                trayQuick60Item.Text = Strings.TrayQuick60;
                trayQuick120Item.Text = Strings.TrayQuick120;
                trayCancelItem.Text = Strings.BtnCancel;
                traySyncItem.Text = Strings.TraySyncNow;
                trayExitItem.Text = Strings.TrayExit;
            }

            UpdateThemeToggleButton();
            UpdatePreviewText(true);
        }

        private void ApplyThemeAndLayout()
        {
            SuspendLayout();

            palette = ThemeHelper.Resolve(themePreference);
            BackColor = palette.CanvasBg;
            ForeColor = palette.TextPrimary;
            ThemeHelper.ApplyWindowChrome(Handle, palette);

            ClientSize = new Size(S(LogicalWidth), S(LogicalHeight));

            int padX = S(18);
            int contentW = ClientSize.Width - padX * 2;
            string uiFontName = ThemeHelper.GetUiFontFamily();

            // 1. Header（右侧 3 个 28x28 图标按钮：同步 / 语言 / 主题）
            headerPanel.BackColor = palette.CanvasBg;
            headerPanel.SetBounds(padX, S(12), contentW, S(28));

            int iconBtnSz = S(28);
            int iconGap = S(5);
            btnThemeToggle.SetBounds(contentW - iconBtnSz, 0, iconBtnSz, iconBtnSz);
            btnLangToggle.SetBounds(contentW - iconBtnSz * 2 - iconGap, 0, iconBtnSz, iconBtnSz);
            btnSyncNow.SetBounds(contentW - iconBtnSz * 3 - iconGap * 2, 0, iconBtnSz, iconBtnSz);

            btnSyncNow.ApplyTheme(palette, dpiScale);
            btnLangToggle.ApplyTheme(palette, dpiScale);
            btnThemeToggle.ApplyTheme(palette, dpiScale);
            UpdateThemeToggleButton();

            // 2. Hero Card
            heroCard.SetBounds(padX, S(48), contentW, S(144));
            heroCard.ApplyTheme(palette, dpiScale);

            // 3. Config Card
            configCard.SetBounds(padX, S(204), contentW, S(192));
            configCard.ApplyTheme(palette, dpiScale);

            int cardPad = S(16);
            int innerW = contentW - cardPad * 2;

            modeSegment.SetBounds(cardPad, S(14), innerW, S(34));
            modeSegment.ApplyTheme(palette, dpiScale);

            int bodyTop = S(60);
            int bodyH = S(92);

            afterPanel.BackColor = palette.CardBg;
            afterPanel.SetBounds(cardPad, bodyTop, innerW, bodyH);

            int stepperMinW = S(186);
            int stepperH = S(40);
            stepperMinutes.SetBounds(0, 0, stepperMinW, stepperH);
            stepperMinutes.ApplyTheme(palette, dpiScale);

            lblMinutesUnit.SetBounds(stepperMinW + S(12), 0, innerW - stepperMinW - S(12), stepperH);
            lblMinutesUnit.BackColor = palette.CardBg;
            lblMinutesUnit.ForeColor = palette.TextSecondary;
            lblMinutesUnit.Font = new Font(uiFontName, 9.5f, FontStyle.Regular);

            LayoutPillRow(afterQuickButtons, innerW, S(52), S(32), S(8));

            atPanel.BackColor = palette.CardBg;
            atPanel.SetBounds(cardPad, bodyTop, innerW, bodyH);

            int hmStepW = S(126);
            int colonW = S(24);
            int groupW = hmStepW * 2 + colonW;
            int groupStartX = Math.Max(0, (innerW - groupW) / 2);

            stepperHour.SetBounds(groupStartX, 0, hmStepW, stepperH);
            stepperHour.ApplyTheme(palette, dpiScale);

            lblTimeColon.SetBounds(groupStartX + hmStepW, 0, colonW, stepperH);
            lblTimeColon.BackColor = palette.CardBg;
            lblTimeColon.ForeColor = palette.TextSecondary;
            lblTimeColon.Font = new Font(ThemeHelper.GetDisplayFontFamily(), 16f, FontStyle.Bold);

            stepperMinute.SetBounds(groupStartX + hmStepW + colonW, 0, hmStepW, stepperH);
            stepperMinute.ApplyTheme(palette, dpiScale);

            LayoutPillRow(atQuickButtons, innerW, S(52), S(32), S(8));

            previewDivider.BackColor = palette.Divider;
            previewDivider.SetBounds(cardPad, S(156), innerW, 1);

            lblPreview.BackColor = palette.CardBg;
            lblPreview.ForeColor = palette.TextSecondary;
            lblPreview.Font = new Font(uiFontName, 8.8f, FontStyle.Regular);
            lblPreview.SetBounds(cardPad, S(162), innerW, S(22));

            // 4. Options Card（内部子控件留出圆角安全内距，确保卡片 14px 圆角边框完整呈现）
            optionsCard.SetBounds(padX, S(408), contentW, S(126));
            optionsCard.ApplyTheme(palette, dpiScale);

            int optInsetX = S(6);
            int optInsetY = S(6);
            int optRowH = S(37);
            toggleForce.SetBounds(optInsetX, optInsetY, contentW - optInsetX * 2, optRowH);
            toggleForce.ApplyTheme(palette, dpiScale);

            optionsDivider.BackColor = palette.Divider;
            optionsDivider.SetBounds(S(16), optInsetY + optRowH + S(1), contentW - S(32), 1);

            int row2Top = optInsetY + optRowH + S(2);
            toggleTray.SetBounds(optInsetX, row2Top, contentW - optInsetX * 2, optRowH);
            toggleTray.ApplyTheme(palette, dpiScale);

            optionsDivider2.BackColor = palette.Divider;
            optionsDivider2.SetBounds(S(16), row2Top + optRowH + S(1), contentW - S(32), 1);

            int row3Top = row2Top + optRowH + S(2);
            toggleAutoStart.SetBounds(optInsetX, row3Top, contentW - optInsetX * 2, optRowH);
            toggleAutoStart.ApplyTheme(palette, dpiScale);

            // 5. Action Buttons
            btnStart.SetBounds(padX, S(546), contentW, S(42));
            btnStart.ApplyTheme(palette, dpiScale);

            btnCancel.SetBounds(padX, S(596), contentW, S(38));
            btnCancel.ApplyTheme(palette, dpiScale);

            // 6. Toast Banner（精准内嵌悬浮于选项卡片底行区域，四角与卡片无缝融合）
            toast.SetBounds(padX + S(10), S(491), contentW - S(20), S(36));
            toast.ApplyTheme(palette, dpiScale);

            // 托盘菜单主题适配
            if (trayMenu != null)
            {
                trayMenu.BackColor = palette.CardBg;
                trayMenu.ForeColor = palette.TextPrimary;
                trayMenu.Renderer = new ModernMenuRenderer(palette);
            }

            ResumeLayout(true);
            headerPanel.Invalidate();
            RefreshAllUi(true);
        }

        private void LayoutPillRow(ModernButton[] pills, int totalW, int y, int h, int gap)
        {
            if (pills == null || pills.Length == 0) return;
            int n = pills.Length;
            int pillW = (totalW - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                int x = i * (pillW + gap);
                int w = (i == n - 1) ? (totalW - x) : pillW;
                pills[i].SetBounds(x, y, w, h);
                pills[i].ApplyTheme(palette, dpiScale);
            }
        }

        private void HeaderPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawUtils.SetupHighQuality(g);

            float iconSz = 16f * dpiScale;
            float iconY = (headerPanel.Height - iconSz) / 2f;
            DrawUtils.DrawVectorIcon(g, VectorIconKind.Power, new RectangleF(0f, iconY, iconSz, iconSz), palette.Accent, 1.85f * dpiScale);

            string uiFontName = ThemeHelper.GetUiFontFamily();
            using (Font titleFont = new Font(uiFontName, 10.5f, FontStyle.Bold))
            using (Font subFont = new Font(uiFontName, 8.2f, FontStyle.Regular))
            using (SolidBrush titleBrush = new SolidBrush(palette.TextPrimary))
            using (SolidBrush subBrush = new SolidBrush(palette.TextMuted))
            {
                float tx = iconSz + 7f * dpiScale;
                SizeF titleSz = g.MeasureString("SleepTimer", titleFont, 200, StringFormat.GenericTypographic);
                float ty = (headerPanel.Height - titleSz.Height) / 2f;
                g.DrawString("SleepTimer", titleFont, titleBrush, tx, ty, StringFormat.GenericTypographic);

                string syncTag = (currentSnapshot != null && currentSnapshot.EventLogAvailable)
                    ? Strings.HeaderSynced
                    : Strings.HeaderLocalMode;
                SizeF subSz = g.MeasureString(syncTag, subFont, 200, StringFormat.GenericTypographic);
                float sx = tx + titleSz.Width + 8f * dpiScale;
                float sy = (headerPanel.Height - subSz.Height) / 2f + 0.5f * dpiScale;
                g.DrawString(syncTag, subFont, subBrush, sx, sy, StringFormat.GenericTypographic);
            }
        }

        private void UpdateModePanels()
        {
            bool isAfter = (modeSegment.SelectedIndex == 0);
            afterPanel.Visible = isAfter;
            atPanel.Visible = !isAfter;
        }

        private void SyncQuickPillSelection()
        {
            int cur = stepperMinutes.Value;
            for (int i = 0; i < afterQuickButtons.Length; i++)
            {
                afterQuickButtons[i].IsSelected = ((int)afterQuickButtons[i].Tag == cur);
            }
        }

        private void SyncAtQuickPillSelection()
        {
            int h = stepperHour.Value;
            int m = stepperMinute.Value;
            atQuickButtons[0].IsSelected = false;
            atQuickButtons[1].IsSelected = (h == 23 && m == 0);
            atQuickButtons[2].IsSelected = (h == 0 && m == 0);
            atQuickButtons[3].IsSelected = (h == 1 && m == 0);
        }

        private void ApplyQuickPreset(int index)
        {
            if (modeSegment.SelectedIndex == 0)
            {
                if (index >= 0 && index < AfterPresets.Length)
                {
                    stepperMinutes.Value = AfterPresets[index];
                }
            }
            else
            {
                ApplyAtQuickPreset(index);
            }
        }

        private void ApplyAtQuickPreset(int index)
        {
            if (index == 0)
            {
                DateTime t = DateTime.Now.AddMinutes(30);
                stepperHour.SetValueSilent(t.Hour);
                stepperMinute.SetValueSilent(t.Minute);
            }
            else if (index == 1)
            {
                stepperHour.SetValueSilent(23);
                stepperMinute.SetValueSilent(0);
            }
            else if (index == 2)
            {
                stepperHour.SetValueSilent(0);
                stepperMinute.SetValueSilent(0);
            }
            else if (index == 3)
            {
                stepperHour.SetValueSilent(1);
                stepperMinute.SetValueSilent(0);
            }
            SyncAtQuickPillSelection();
            UpdatePreviewText(true);
            SaveCurrentPreferences();
        }

        private DateTime ComputeTargetLocalTime()
        {
            DateTime now = DateTime.Now;
            if (modeSegment.SelectedIndex == 0)
            {
                return now.AddMinutes(stepperMinutes.Value);
            }

            DateTime candidate = DateTime.Today
                .AddHours(stepperHour.Value)
                .AddMinutes(stepperMinute.Value);
            if (candidate <= now.AddSeconds(15))
            {
                candidate = candidate.AddDays(1);
            }
            return candidate;
        }

        private void UpdatePreviewText(bool force)
        {
            DateTime now = DateTime.Now;
            int minuteKey = now.Hour * 60 + now.Minute;
            if (!force && minuteKey == lastPreviewMinuteKey) return;
            lastPreviewMinuteKey = minuteKey;

            DateTime target = ComputeTargetLocalTime();
            TimeSpan diff = target - now;
            string dayPrefix = target.Date == DateTime.Today ? Strings.DayToday
                : (target.Date == DateTime.Today.AddDays(1) ? Strings.DayTomorrow : target.ToString("MM-dd", CultureInfo.InvariantCulture));

            lblPreview.Text = string.Format(
                CultureInfo.InvariantCulture,
                Strings.FmtPreview,
                dayPrefix,
                target.ToString("HH:mm", CultureInfo.InvariantCulture),
                Strings.FormatDuration(diff));
        }

        private void ExecuteSchedule()
        {
            DateTime targetLocal = ComputeTargetLocalTime();
            bool forceClose = toggleForce.Checked;

            SaveCurrentPreferences();
            ScheduleResult res = syncService.Schedule(targetLocal, forceClose);
            currentSnapshot = res.Snapshot;
            RefreshAllUi(true);

            if (res.Success)
            {
                ShowToast(res.Message, VectorIconKind.Check, palette.StatusGreen, 2800);
            }
            else
            {
                ShowToast(res.Message, VectorIconKind.Alert, palette.StatusRed, 4200);
            }
        }

        private void ExecuteCancel(bool fromShortcutOrTray)
        {
            CancelResult res = syncService.Cancel();
            currentSnapshot = res.Snapshot;
            RefreshAllUi(true);

            if (res.Outcome == CancelOutcome.Cancelled)
            {
                if (Visible) ShowToast(res.Message, VectorIconKind.Check, palette.StatusGreen, 2800);
                else if (fromShortcutOrTray) trayIcon.ShowBalloonTip(2000, "SleepTimer", res.Message, ToolTipIcon.Info);
            }
            else if (res.Outcome == CancelOutcome.AlreadyIdle)
            {
                if (Visible) ShowToast(res.Message, VectorIconKind.Info, palette.Accent, 2800);
            }
            else
            {
                if (!Visible) RestoreFromTray();
                ShowToast(res.Message, VectorIconKind.Alert, palette.StatusRed, 4200);
            }
        }

        private void TriggerManualSync()
        {
            SyncSnapshot snap = syncService.SyncFromSystem(false);
            currentSnapshot = snap;
            RefreshAllUi(true);

            string msg = snap.Kind == SyncStateKind.Scheduled
                ? Strings.ToastManualSyncScheduled
                : (snap.Kind == SyncStateKind.ExternalScheduled
                    ? Strings.ToastManualSyncExternal
                    : Strings.ToastManualSyncIdle);
            ShowToast(msg, VectorIconKind.Info, palette.Accent, 2400);
        }

        private void CycleLanguagePreference()
        {
            int next = ((int)languagePreference + 1) % 3;
            languagePreference = (LanguagePreference)next;
            Strings.CurrentPreference = languagePreference;
            SaveCurrentPreferences();
            ApplyLocalizedTexts();
            ApplyThemeAndLayout();
            ShowToast(
                string.Format(CultureInfo.InvariantCulture, Strings.FmtToastLanguageChanged, Strings.GetLanguageDisplayName(languagePreference)),
                VectorIconKind.Info,
                palette.Accent,
                2200);
        }

        private void CycleThemePreference()
        {
            int next = ((int)themePreference + 1) % 3;
            themePreference = (ThemePreference)next;
            SaveCurrentPreferences();
            ApplyThemeAndLayout();
            ShowToast(
                string.Format(CultureInfo.InvariantCulture, Strings.FmtToastThemeChanged, ThemeHelper.GetPreferenceDisplayName(themePreference)),
                VectorIconKind.Info,
                palette.Accent,
                2200);
        }

        private void UpdateThemeToggleButton()
        {
            if (themePreference == ThemePreference.Dark) btnThemeToggle.IconKind = VectorIconKind.ThemeDark;
            else if (themePreference == ThemePreference.Light) btnThemeToggle.IconKind = VectorIconKind.ThemeLight;
            else btnThemeToggle.IconKind = VectorIconKind.ThemeAuto;

            toolTip.SetToolTip(btnThemeToggle,
                string.Format(CultureInfo.InvariantCulture, Strings.FmtTipTheme, ThemeHelper.GetPreferenceDisplayName(themePreference)));
        }

        private void SyncService_SyncChanged(object sender, SyncChangedEventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (IsDisposed) return;
                    currentSnapshot = e.Snapshot;
                    RefreshAllUi(true);
                    if (!string.IsNullOrEmpty(e.Notice))
                    {
                        if (Visible)
                        {
                            ShowToast(
                                e.Notice,
                                e.IsWarningNotice ? VectorIconKind.Alert : VectorIconKind.Info,
                                e.IsWarningNotice ? palette.StatusAmber : palette.Accent,
                                3600);
                        }
                        else
                        {
                            trayIcon.ShowBalloonTip(2500, Strings.TraySyncTitle, e.Notice,
                                e.IsWarningNotice ? ToolTipIcon.Warning : ToolTipIcon.Info);
                        }
                    }
                }));
            }
            catch
            {
                // 窗口关闭竞态忽略
            }
        }

        private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (themePreference != ThemePreference.Auto) return;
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

        private void UiTimer_Tick(object sender, EventArgs e)
        {
            UpdatePreviewText(false);

            if (currentSnapshot == null) return;

            if (currentSnapshot.Kind == SyncStateKind.Scheduled && currentSnapshot.TargetUtc.HasValue)
            {
                heroCard.AdvancePulse(0.06f);
                TimeSpan remaining = currentSnapshot.TargetUtc.Value - DateTime.UtcNow;
                int remainSec = Math.Max(0, (int)Math.Ceiling(remaining.TotalSeconds));

                if (remainSec != lastDisplayedRemainingSec)
                {
                    RefreshAllUi(false);
                }

                if (remaining.TotalSeconds < -5.0)
                {
                    syncService.HandleCountdownElapsed();
                }
            }
            else if (currentSnapshot.Kind == SyncStateKind.ExternalScheduled)
            {
                heroCard.AdvancePulse(0.05f);
            }
        }

        private void RefreshAllUi(bool forceRebuild)
        {
            if (currentSnapshot == null) return;

            if (currentSnapshot.Kind == SyncStateKind.Scheduled && currentSnapshot.TargetUtc.HasValue)
            {
                DateTime targetUtc = currentSnapshot.TargetUtc.Value;
                DateTime targetLocal = targetUtc.ToLocalTime();
                TimeSpan remaining = targetUtc - DateTime.UtcNow;
                int remainSec = Math.Max(0, (int)Math.Ceiling(remaining.TotalSeconds));

                if (!forceRebuild && remainSec == lastDisplayedRemainingSec) return;
                lastDisplayedRemainingSec = remainSec;

                int hours = remainSec / 3600;
                int mins = (remainSec % 3600) / 60;
                int secs = remainSec % 60;
                string timeText = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", hours, mins, secs);

                Color dotColor = remainSec <= 60
                    ? palette.StatusRed
                    : (remainSec <= 300 ? palette.StatusAmber : palette.StatusGreen);
                string badge = remainSec <= 60 ? Strings.BadgeImminent : Strings.BadgeScheduled;
                string rightMeta = currentSnapshot.ForceClose ? Strings.MetaForceMode : Strings.MetaStandardMode;
                string sub = string.Format(CultureInfo.InvariantCulture, Strings.FmtShutdownAt, Strings.FormatFriendlyTarget(targetLocal));
                float progress = currentSnapshot.TotalSeconds > 0
                    ? Math.Max(0f, Math.Min(1f, (float)remainSec / currentSnapshot.TotalSeconds))
                    : 0f;

                heroCard.SetDisplay(badge, rightMeta, timeText, sub, dotColor, true, true, progress);

                btnStart.Text = Strings.BtnUpdate;
                btnCancel.Enabled = true;
                trayCancelItem.Enabled = true;

                UpdateTrayPresentation(SyncStateKind.Scheduled, dotColor,
                    string.Format(CultureInfo.InvariantCulture, Strings.FmtTrayTipRemaining, timeText));
            }
            else if (currentSnapshot.Kind == SyncStateKind.ExternalScheduled)
            {
                lastDisplayedRemainingSec = int.MinValue;
                string proc = string.IsNullOrEmpty(currentSnapshot.ExternalProcess)
                    ? Strings.ExternalFallbackProc
                    : currentSnapshot.ExternalProcess;
                string timeInfo = currentSnapshot.ExternalCreatedUtc.HasValue
                    ? currentSnapshot.ExternalCreatedUtc.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                    : Strings.ExternalFallbackTime;

                heroCard.SetDisplay(
                    Strings.BadgeExternal,
                    proc,
                    Strings.MainExternalTitle,
                    string.Format(CultureInfo.InvariantCulture, Strings.FmtExternalSubtitle, proc, timeInfo),
                    palette.StatusAmber,
                    true,
                    false,
                    1f);

                btnStart.Text = Strings.BtnOverride;
                btnCancel.Enabled = true;
                trayCancelItem.Enabled = true;

                UpdateTrayPresentation(SyncStateKind.ExternalScheduled, palette.StatusAmber, Strings.TrayTipExternal);
            }
            else
            {
                lastDisplayedRemainingSec = int.MinValue;
                string syncMeta = currentSnapshot.EventLogAvailable ? Strings.MetaLiveSync : Strings.MetaLocalSync;
                heroCard.SetDisplay(
                    Strings.BadgeIdle,
                    syncMeta,
                    "--:--:--",
                    Strings.MainIdleSubtitle,
                    palette.StatusIdle,
                    false,
                    true,
                    0f);

                btnStart.Text = Strings.BtnStart;
                btnCancel.Enabled = false;
                trayCancelItem.Enabled = false;

                UpdateTrayPresentation(SyncStateKind.Idle, null, Strings.TrayTipIdle);
            }

            headerPanel.Invalidate();
            UpdatePreviewText(forceRebuild);
        }

        private SyncStateKind lastTrayKind = (SyncStateKind)(-1);
        private Color? lastTrayDotColor;

        private void UpdateTrayPresentation(SyncStateKind kind, Color? dotColor, string tooltipText)
        {
            if (trayIcon == null) return;

            // WinForms NotifyIcon.Text 严格上限 63 字符
            string safeTip = tooltipText ?? "SleepTimer";
            if (safeTip.Length > 63) safeTip = safeTip.Substring(0, 63);
            if (trayIcon.Text != safeTip) trayIcon.Text = safeTip;

            bool dotSame = (dotColor.HasValue == lastTrayDotColor.HasValue) &&
                (!dotColor.HasValue || dotColor.Value.ToArgb() == lastTrayDotColor.Value.ToArgb());
            if (kind == lastTrayKind && dotSame && currentTrayHIcon != IntPtr.Zero) return;

            lastTrayKind = kind;
            lastTrayDotColor = dotColor;

            IntPtr oldHIcon = currentTrayHIcon;
            Icon oldIcon = trayIcon.Icon;

            IntPtr newHIcon;
            Icon newIcon = DrawUtils.CreateDynamicTrayIcon(kind != SyncStateKind.Idle, dotColor, out newHIcon);
            trayIcon.Icon = newIcon;
            currentTrayHIcon = newHIcon;

            if (oldIcon != null) oldIcon.Dispose();
            if (oldHIcon != IntPtr.Zero) DrawUtils.DestroyIcon(oldHIcon);
        }

        private void ShowToast(string message, VectorIconKind kind, Color accent, int durationMs)
        {
            toast.ShowMessage(message, kind, accent, durationMs);
        }

        private void HideToTray()
        {
            Hide();
            ShowInTaskbar = false;

            if (!trayTipShownOnce)
            {
                trayTipShownOnce = true;
                string tip = currentSnapshot != null && currentSnapshot.Kind == SyncStateKind.Scheduled
                    ? Strings.TrayBalloonHiddenActive
                    : Strings.TrayBalloonHiddenIdle;
                trayIcon.ShowBalloonTip(2000, "SleepTimer", tip, ToolTipIcon.Info);
            }
        }

        private void RestoreFromTray()
        {
            ShowInTaskbar = true;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
            BringToFront();
        }

        private void TrayIcon_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (Visible && WindowState != FormWindowState.Minimized)
                {
                    HideToTray();
                }
                else
                {
                    RestoreFromTray();
                    syncService.SyncFromSystem(true);
                }
            }
        }

        private void SyncAutoStartToggleFromRegistry()
        {
            if (toggleAutoStart == null) return;
            StartupStatus st = StartupManager.GetStatus(Application.ExecutablePath);
            toggleAutoStart.SetCheckedSilent(st.IsEnabled);

            if (st.IsDisabledByTaskManager)
            {
                toolTip.SetToolTip(toggleAutoStart, Strings.TipAutoStartDisabledByTaskMgr);
            }
            else if (st.PointsToDifferentPath && !string.IsNullOrEmpty(st.RegisteredExePath))
            {
                toolTip.SetToolTip(toggleAutoStart, Strings.TipAutoStartDiffPath);
            }
            else
            {
                toolTip.SetToolTip(toggleAutoStart, Strings.TipAutoStart);
            }
        }

        private void ToggleAutoStart_CheckedChanged(object sender, EventArgs e)
        {
            if (initializing) return;
            bool wantEnable = toggleAutoStart.Checked;
            string errorMessage;
            if (StartupManager.SetEnabled(Application.ExecutablePath, wantEnable, out errorMessage))
            {
                SyncAutoStartToggleFromRegistry();
                if (wantEnable)
                {
                    ShowToast(Strings.ToastAutoStartOn, VectorIconKind.Check, palette.StatusGreen, 2800);
                }
                else
                {
                    ShowToast(Strings.ToastAutoStartOff, VectorIconKind.Info, palette.Accent, 2400);
                }
            }
            else
            {
                toggleAutoStart.SetCheckedSilent(!wantEnable);
                ShowToast(errorMessage ?? Strings.ToastAutoStartFail, VectorIconKind.Alert, palette.StatusRed, 4000);
            }
        }

        private void SaveCurrentPreferences()
        {
            if (initializing) return;
            syncService.SavePreferences(
                modeSegment.SelectedIndex,
                stepperMinutes.Value,
                stepperHour.Value,
                stepperMinute.Value,
                toggleForce.Checked,
                themePreference,
                toggleTray.Checked,
                languagePreference);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
                if (uiTimer != null) uiTimer.Dispose();
                if (syncService != null) syncService.Dispose();
                if (trayIcon != null)
                {
                    trayIcon.Visible = false;
                    if (trayIcon.Icon != null) trayIcon.Icon.Dispose();
                    trayIcon.Dispose();
                }
                if (currentTrayHIcon != IntPtr.Zero)
                {
                    DrawUtils.DestroyIcon(currentTrayHIcon);
                    currentTrayHIcon = IntPtr.Zero;
                }
                if (trayMenu != null) trayMenu.Dispose();
                if (toolTip != null) toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
