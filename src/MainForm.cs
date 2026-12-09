using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QingRunEyeCare
{
    internal sealed class MainForm : Form
    {
        private const int HotkeyApply = 0x5111;
        private const int HotkeyRestore = 0x5112;

        private static MainForm _current;

        private readonly GammaEngine _engine = new GammaEngine();
        private readonly AppSettings _settings = AppSettings.Load();
        private readonly List<ThemePreset> _presets = ThemePreset.BuiltIn();
        private readonly Dictionary<string, ThemeCard> _cards =
            new Dictionary<string, ThemeCard>(StringComparer.OrdinalIgnoreCase);

        private ThemePreset _customPreset;
        private ThemePreset _selectedPreset;
        private StatusBadge _statusBadge;
        private Label _selectionLabel;
        private Label _statusLabel;
        private Label _hotkeyLabel;
        private TrackBar _intensitySlider;
        private Label _intensityValue;
        private ActionButton _applyButton;
        private ActionButton _restoreButton;
        private Timer _intensityTimer;
        private ToolTip _toolTip;
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayApplyItem;
        private ToolStripMenuItem _trayRestoreItem;
        private bool _allowExit;
        private bool _displayChangePending;
        private bool _hotkeysRegistered;
        private Icon _appIcon;

        internal MainForm(bool recovered, string recoveryMessage)
        {
            _current = this;
            _customPreset = ThemePreset.Custom(_settings.CustomTint);
            _presets.Add(_customPreset);

            Text = "清润护眼";
            ClientSize = new Size(780, 704);
            MinimumSize = new Size(796, 743);
            MaximumSize = new Size(796, 743);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiPalette.Background;
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            _appIcon = CreateAppIcon();
            Icon = _appIcon;

            BuildInterface();
            BuildTray();
            RestoreSelectionFromSettings();
            UpdateStatus(recovered ? recoveryMessage : "");
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        internal static void EmergencyRestore()
        {
            MainForm form = _current;
            if (form != null)
            {
                try
                {
                    form._engine.Restore();
                }
                catch
                {
                }
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            uint modifiers = NativeMethods.ModControl | NativeMethods.ModAlt | NativeMethods.ModShift | NativeMethods.ModNoRepeat;
            bool apply = NativeMethods.RegisterHotKey(Handle, HotkeyApply, modifiers, (uint)Keys.G);
            bool restore = NativeMethods.RegisterHotKey(Handle, HotkeyRestore, modifiers, (uint)Keys.R);
            _hotkeysRegistered = apply && restore;
            if (!_hotkeysRegistered)
            {
                if (apply)
                {
                    NativeMethods.UnregisterHotKey(Handle, HotkeyApply);
                }
                if (restore)
                {
                    NativeMethods.UnregisterHotKey(Handle, HotkeyRestore);
                }
            }
            _hotkeyLabel.Text = _hotkeysRegistered
                ? "Ctrl + Alt + Shift + G 应用    Ctrl + Alt + Shift + R 恢复"
                : "快捷键被其他程序占用，仍可使用面板按钮";
            _hotkeyLabel.ForeColor = _hotkeysRegistered ? UiPalette.Muted : UiPalette.Warning;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WmHotKey)
            {
                int id = m.WParam.ToInt32();
                if (id == HotkeyApply)
                {
                    ApplySelected();
                }
                else if (id == HotkeyRestore)
                {
                    RestoreColors(true);
                }
            }
            else if (m.Msg == NativeMethods.WmShowExisting)
            {
                ShowPanel();
            }
            else if (m.Msg == NativeMethods.WmRestoreRequested)
            {
                bool restored = RestoreColors(false);
                ShowPanel();
                m.Result = restored ? new IntPtr(1) : IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            bool systemClosing =
                e.CloseReason == CloseReason.WindowsShutDown ||
                e.CloseReason == CloseReason.TaskManagerClosing;

            if (_engine.IsActive && !_allowExit && !systemClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }

            if (_engine.IsActive)
            {
                _engine.Restore();
            }

            if (_intensityTimer != null)
            {
                _intensityTimer.Stop();
            }
            _settings.Save();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            UnregisterHotkeys();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }
            if (_intensityTimer != null)
            {
                _intensityTimer.Dispose();
                _intensityTimer = null;
            }
            if (_toolTip != null)
            {
                _toolTip.Dispose();
                _toolTip = null;
            }
            if (_appIcon != null)
            {
                _appIcon.Dispose();
                _appIcon = null;
            }
            if (_current == this)
            {
                _current = null;
            }
            base.OnFormClosed(e);
        }

        private void BuildInterface()
        {
            BrandMark mark = new BrandMark();
            mark.Location = new Point(24, 22);
            Controls.Add(mark);

            Label title = MakeLabel("清润护眼", 17f, FontStyle.Bold, UiPalette.Text);
            title.Location = new Point(84, 21);
            title.Size = new Size(220, 30);
            Controls.Add(title);

            Label subtitle = MakeLabel("全局舒适屏幕配色", 9f, FontStyle.Regular, UiPalette.Muted);
            subtitle.Location = new Point(86, 48);
            subtitle.Size = new Size(220, 22);
            Controls.Add(subtitle);

            _statusBadge = new StatusBadge();
            _statusBadge.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
            _statusBadge.Location = new Point(ClientSize.Width - 138, 30);
            _statusBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            Controls.Add(_statusBadge);

            Panel divider = new Panel();
            divider.BackColor = UiPalette.Border;
            divider.Location = new Point(24, 88);
            divider.Size = new Size(ClientSize.Width - 48, 1);
            divider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(divider);

            Label choose = MakeLabel("配色", 10.5f, FontStyle.Bold, UiPalette.Text);
            choose.Location = new Point(26, 105);
            choose.Size = new Size(180, 24);
            Controls.Add(choose);

            _selectionLabel = MakeLabel("", 8.5f, FontStyle.Regular, UiPalette.Muted);
            _selectionLabel.TextAlign = ContentAlignment.MiddleRight;
            _selectionLabel.Location = new Point(410, 105);
            _selectionLabel.Size = new Size(342, 24);
            _selectionLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_selectionLabel);

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Location = new Point(20, 132);
            grid.Size = new Size(740, 292);
            grid.BackColor = Color.Transparent;
            grid.ColumnCount = 3;
            grid.RowCount = 4;
            grid.Padding = new Padding(0);
            grid.Margin = new Padding(0);
            for (int column = 0; column < 3; column++)
            {
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3333f));
            }
            for (int row = 0; row < 4; row++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
            }

            foreach (ThemePreset preset in _presets)
            {
                ThemeCard card = new ThemeCard(preset);
                card.Dock = DockStyle.Fill;
                card.ThemeSelected += ThemeCardSelected;
                _cards[preset.Id] = card;
                grid.Controls.Add(card);
            }
            Controls.Add(grid);

            Panel strengthPanel = new Panel();
            strengthPanel.Location = new Point(24, 439);
            strengthPanel.Size = new Size(732, 93);
            strengthPanel.BackColor = UiPalette.Surface;
            strengthPanel.Paint += PaintRoundedSurface;
            Controls.Add(strengthPanel);

            Label intensityLabel = MakeLabel("柔和强度", 9f, FontStyle.Bold, UiPalette.Text);
            intensityLabel.Location = new Point(18, 13);
            intensityLabel.Size = new Size(92, 22);
            strengthPanel.Controls.Add(intensityLabel);

            _intensityValue = MakeLabel("", 9f, FontStyle.Bold, UiPalette.Primary);
            _intensityValue.TextAlign = ContentAlignment.MiddleRight;
            _intensityValue.Location = new Point(601, 13);
            _intensityValue.Size = new Size(108, 22);
            strengthPanel.Controls.Add(_intensityValue);

            _intensitySlider = new TrackBar();
            _intensitySlider.Minimum = 20;
            _intensitySlider.Maximum = 90;
            _intensitySlider.TickFrequency = 10;
            _intensitySlider.SmallChange = 5;
            _intensitySlider.LargeChange = 10;
            _intensitySlider.Location = new Point(16, 38);
            _intensitySlider.Size = new Size(694, 38);
            _intensitySlider.BackColor = UiPalette.Surface;
            _intensitySlider.ValueChanged += IntensityChanged;
            strengthPanel.Controls.Add(_intensitySlider);

            _toolTip = new ToolTip();
            _toolTip.SetToolTip(_intensitySlider, "数值越高，屏幕色彩覆盖越明显。");
            _toolTip.SetToolTip(_statusBadge, "显示当前是否正在调节屏幕色彩。");

            _statusLabel = MakeLabel("", 8.5f, FontStyle.Regular, UiPalette.Muted);
            _statusLabel.Location = new Point(27, 543);
            _statusLabel.Size = new Size(732, 23);
            Controls.Add(_statusLabel);

            _restoreButton = new ActionButton(false, "恢复原色", "restore");
            _restoreButton.Location = new Point(24, 575);
            _restoreButton.Size = new Size(216, 48);
            _restoreButton.Click += delegate { RestoreColors(true); };
            Controls.Add(_restoreButton);

            _applyButton = new ActionButton(true, "应用此配色", "apply");
            _applyButton.Location = new Point(252, 575);
            _applyButton.Size = new Size(504, 48);
            _applyButton.Click += delegate { ApplySelected(); };
            Controls.Add(_applyButton);

            Label safetyDot = MakeLabel("●", 8f, FontStyle.Regular, Color.FromArgb(99, 151, 103));
            safetyDot.Location = new Point(25, 645);
            safetyDot.Size = new Size(18, 20);
            Controls.Add(safetyDot);

            Label safety = MakeLabel("仅临时调整显示色彩，不修改系统设置与注册表", 8.2f, FontStyle.Regular, UiPalette.Muted);
            safety.Location = new Point(43, 645);
            safety.Size = new Size(355, 20);
            Controls.Add(safety);

            _hotkeyLabel = MakeLabel("", 8.1f, FontStyle.Regular, UiPalette.Muted);
            _hotkeyLabel.TextAlign = ContentAlignment.MiddleRight;
            _hotkeyLabel.Location = new Point(381, 645);
            _hotkeyLabel.Size = new Size(374, 20);
            Controls.Add(_hotkeyLabel);

            _intensityTimer = new Timer();
            _intensityTimer.Interval = 260;
            _intensityTimer.Tick += IntensityTimerTick;
        }

        private void BuildTray()
        {
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);

            ToolStripMenuItem open = new ToolStripMenuItem("打开护眼配色");
            open.Font = new Font(_trayMenu.Font, FontStyle.Bold);
            open.Click += delegate { ShowPanel(); };
            _trayMenu.Items.Add(open);
            _trayMenu.Items.Add(new ToolStripSeparator());

            foreach (ThemePreset preset in _presets)
            {
                ThemePreset captured = preset;
                ToolStripMenuItem item = new ToolStripMenuItem(preset.Name);
                item.Image = CreateMenuSwatch(preset.Tint);
                item.Click += delegate
                {
                    SelectPreset(captured);
                    ApplySelected();
                };
                _trayMenu.Items.Add(item);
            }

            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayRestoreItem = new ToolStripMenuItem("恢复原色");
            _trayRestoreItem.Click += delegate { RestoreColors(true); };
            _trayMenu.Items.Add(_trayRestoreItem);

            _trayApplyItem = new ToolStripMenuItem("应用当前选择");
            _trayApplyItem.Click += delegate { ApplySelected(); };
            _trayMenu.Items.Add(_trayApplyItem);

            _trayMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem exit = new ToolStripMenuItem("退出并恢复");
            exit.Click += delegate { ExitAndRestore(); };
            _trayMenu.Items.Add(exit);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "清润护眼";
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { ShowPanel(); };
        }

        private void RestoreSelectionFromSettings()
        {
            ThemePreset selected = null;
            foreach (ThemePreset preset in _presets)
            {
                if (string.Equals(preset.Id, _settings.SelectedThemeId, StringComparison.OrdinalIgnoreCase))
                {
                    selected = preset;
                    break;
                }
            }
            if (selected == null)
            {
                selected = _presets[0];
            }

            _intensitySlider.Value = Math.Max(
                _intensitySlider.Minimum,
                Math.Min(_intensitySlider.Maximum, _settings.Intensity));
            SelectPreset(selected);
        }

        private void ThemeCardSelected(object sender, EventArgs e)
        {
            ThemeCard card = sender as ThemeCard;
            if (card == null || card.Preset == null)
            {
                return;
            }

            if (card.Preset.Id == "custom")
            {
                using (ColorDialog dialog = new ColorDialog())
                {
                    dialog.FullOpen = true;
                    dialog.Color = _customPreset.Tint;
                    dialog.CustomColors = new int[] { ColorTranslator.ToOle(_customPreset.Tint) };
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        ThemePreset updated = ThemePreset.Custom(dialog.Color);
                        _customPreset.Tint = updated.Tint;
                        _settings.CustomTint = _customPreset.Tint;
                        card.SetPreset(_customPreset);
                        if (_cards.ContainsKey("custom"))
                        {
                            _cards["custom"].SetPreset(_customPreset);
                        }
                        UpdateTraySwatch();
                    }
                }
            }

            SelectPreset(card.Preset);
        }

        private void SelectPreset(ThemePreset preset)
        {
            _selectedPreset = preset;
            foreach (KeyValuePair<string, ThemeCard> pair in _cards)
            {
                pair.Value.Selected = string.Equals(pair.Key, preset.Id, StringComparison.OrdinalIgnoreCase);
            }
            _selectionLabel.Text = preset.Name + "  " + preset.Hex;
            UpdateStatus("");
        }

        private void IntensityChanged(object sender, EventArgs e)
        {
            _settings.Intensity = _intensitySlider.Value;
            _intensityValue.Text = _intensitySlider.Value.ToString() + "%";
            UpdateStatus("");
            if (_engine.IsActive && !_engine.PendingRestoreRequired && _selectedPreset != null)
            {
                _intensityTimer.Stop();
                _intensityTimer.Start();
            }
        }

        private void IntensityTimerTick(object sender, EventArgs e)
        {
            _intensityTimer.Stop();
            if (!_engine.IsActive || _engine.PendingRestoreRequired || _selectedPreset == null)
            {
                return;
            }

            GammaOperationResult result = _engine.Apply(_selectedPreset, _intensitySlider.Value);
            if (!result.Success)
            {
                UpdateStatus(result.Message);
                ShowError(result.Message);
                return;
            }
            UpdateStatus("");
        }

        private void ApplySelected()
        {
            if (_selectedPreset == null)
            {
                return;
            }

            _intensityTimer.Stop();
            GammaOperationResult result = _engine.Apply(_selectedPreset, _intensitySlider.Value);
            if (!result.Success)
            {
                UpdateStatus(result.Message);
                ShowError(result.Message);
                return;
            }

            _settings.SelectedThemeId = _selectedPreset.Id;
            _settings.Intensity = _intensitySlider.Value;
            _settings.CustomTint = _customPreset.Tint;
            _settings.Save();
            UpdateStatus("");
        }

        private bool RestoreColors(bool showError)
        {
            _intensityTimer.Stop();
            GammaOperationResult result = _engine.Restore();
            UpdateStatus(result.Message);
            if (!result.Success && showError)
            {
                ShowError(result.Message);
            }
            return result.Success;
        }

        private void UpdateStatus(string temporaryMessage)
        {
            if (_selectedPreset != null)
            {
                _selectionLabel.Text = _selectedPreset.Name + "  " + _selectedPreset.Hex;
            }
            if (_intensitySlider != null && _intensityValue != null)
            {
                _intensityValue.Text = _intensitySlider.Value.ToString() + "%";
            }

            if (_engine.PendingRestoreRequired)
            {
                _statusBadge.SetState("待恢复", false);
                _statusLabel.Text = string.IsNullOrWhiteSpace(temporaryMessage)
                    ? "检测到尚未完成的色彩恢复，请点击“恢复原色”重试。"
                    : temporaryMessage;
                _statusLabel.ForeColor = UiPalette.Warning;
                _restoreButton.Enabled = true;
                _applyButton.Enabled = false;
                _applyButton.Text = "请先恢复原色";
                _trayRestoreItem.Enabled = true;
                _trayApplyItem.Enabled = false;
                _trayApplyItem.Text = "请先恢复原色";
                _trayIcon.Text = "清润护眼 · 待恢复";
            }
            else if (_engine.IsActive)
            {
                _statusBadge.SetState("已启用 · " + _engine.ActiveIntensity + "%", true);
                _statusLabel.Text = string.Format(
                    "已应用 · {0} · {1}% · {2} 台显示器",
                    _engine.ActiveThemeName,
                    _engine.ActiveIntensity,
                    _engine.ActiveDeviceCount);
                _statusLabel.ForeColor = UiPalette.Primary;
                _restoreButton.Enabled = true;
                _applyButton.Enabled = true;
                _applyButton.Text = "更新此配色";
                _trayRestoreItem.Enabled = true;
                _trayApplyItem.Enabled = true;
                _trayApplyItem.Text = "应用当前选择";
                _trayIcon.Text = "清润护眼 · " + _engine.ActiveThemeName;
            }
            else
            {
                _statusBadge.SetState("未启用", false);
                _statusLabel.Text = string.IsNullOrWhiteSpace(temporaryMessage)
                    ? "当前显示为系统原始色彩"
                    : temporaryMessage;
                _statusLabel.ForeColor = string.IsNullOrWhiteSpace(temporaryMessage)
                    ? UiPalette.Muted
                    : UiPalette.Warning;
                _restoreButton.Enabled = false;
                _applyButton.Enabled = true;
                _applyButton.Text = "应用此配色";
                _trayRestoreItem.Enabled = false;
                _trayApplyItem.Enabled = true;
                _trayApplyItem.Text = "应用当前选择 · " + (_selectedPreset == null ? "" : _selectedPreset.Name);
                _trayIcon.Text = "清润护眼 · 未启用";
            }

            if (_statusBadge != null)
            {
                _statusBadge.Location = new Point(ClientSize.Width - _statusBadge.Width - 22, 30);
            }
        }

        private void UpdateTraySwatch()
        {
            if (_trayMenu == null)
            {
                return;
            }
            for (int i = 0; i < _trayMenu.Items.Count; i++)
            {
                ToolStripMenuItem item = _trayMenu.Items[i] as ToolStripMenuItem;
                if (item != null && item.Text == "自定义")
                {
                    if (item.Image != null)
                    {
                        item.Image.Dispose();
                    }
                    item.Image = CreateMenuSwatch(_customPreset.Tint);
                    break;
                }
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_displayChangePending)
            {
                return;
            }
            _displayChangePending = true;
            try
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    _displayChangePending = false;
                    if (_engine.IsActive)
                    {
                        _intensityTimer.Stop();
                        GammaOperationResult result = _engine.Restore();
                        UpdateStatus(result.Success
                            ? "显示设置已变化，已自动恢复原始色彩，请重新应用。"
                            : result.Message);
                    }
                }));
            }
            catch
            {
                _displayChangePending = false;
            }
        }

        private void ShowPanel()
        {
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
            BringToFront();
        }

        private void HideToTray()
        {
            Hide();
        }

        private void ExitAndRestore()
        {
            _intensityTimer.Stop();
            GammaOperationResult result = _engine.Restore();
            if (!result.Success)
            {
                UpdateStatus(result.Message);
                DialogResult choice = MessageBox.Show(
                    this,
                    result.Message + "\r\n\r\n恢复记录会保留，下次启动时仍可继续恢复。是否仍然退出？",
                    "恢复尚未完成",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (choice != DialogResult.Yes)
                {
                    ShowPanel();
                    return;
                }
            }

            _allowExit = true;
            Close();
        }

        private void UnregisterHotkeys()
        {
            if (!IsHandleCreated)
            {
                return;
            }
            NativeMethods.UnregisterHotKey(Handle, HotkeyApply);
            NativeMethods.UnregisterHotKey(Handle, HotkeyRestore);
        }

        private void ShowError(string message)
        {
            ShowPanel();
            MessageBox.Show(
                this,
                message,
                "清润护眼",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private static void PaintRoundedSurface(object sender, PaintEventArgs e)
        {
            Panel panel = sender as Panel;
            if (panel == null)
            {
                return;
            }
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
            using (GraphicsPath path = UiPalette.RoundedRect(bounds, 10))
            using (Pen pen = new Pen(UiPalette.Border))
            {
                e.Graphics.DrawPath(pen, path);
            }
        }

        private static Label MakeLabel(string text, float size, FontStyle style, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = false;
            label.BackColor = Color.Transparent;
            label.ForeColor = color;
            label.Font = new Font("Microsoft YaHei UI", size, style);
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.UseMnemonic = false;
            return label;
        }

        private static Bitmap CreateMenuSwatch(Color color)
        {
            Bitmap bitmap = new Bitmap(16, 16);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                using (SolidBrush brush = new SolidBrush(color))
                using (Pen pen = new Pen(Color.FromArgb(130, 0, 0, 0)))
                {
                    graphics.FillEllipse(brush, 1, 1, 13, 13);
                    graphics.DrawEllipse(pen, 1, 1, 13, 13);
                }
            }
            return bitmap;
        }

        private static Icon CreateAppIcon()
        {
            using (Bitmap bitmap = new Bitmap(64, 64))
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                using (SolidBrush background = new SolidBrush(UiPalette.Primary))
                {
                    graphics.FillEllipse(background, 2, 2, 60, 60);
                }
                using (Pen screenPen = new Pen(Color.FromArgb(245, 250, 243), 3.3f))
                {
                    Rectangle screen = new Rectangle(17, 20, 30, 20);
                    using (GraphicsPath path = UiPalette.RoundedRect(screen, 4))
                    {
                        graphics.DrawPath(screenPen, path);
                    }
                    graphics.DrawLine(screenPen, 26, 48, 38, 48);
                    graphics.DrawLine(screenPen, 32, 40, 32, 48);
                }
                using (GraphicsPath leaf = new GraphicsPath())
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(174, 216, 158)))
                {
                    leaf.AddBezier(32, 34, 36, 26, 44, 26, 46, 27);
                    leaf.AddBezier(46, 27, 45, 35, 38, 38, 32, 34);
                    leaf.CloseFigure();
                    graphics.FillPath(fill, leaf);
                }

                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(handle))
                    {
                        return (Icon)temporary.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(handle);
                }
            }
        }
    }
}
