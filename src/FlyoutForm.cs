using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace BrightnessTray
{
    public class FlyoutForm : Form
    {
        private readonly MonitorManager _manager;
        private readonly AppSettings _settings;
        private readonly Action _openSettingsAction;

        private ThemePalette _palette;
        private Panel _headerPanel;
        private Label _titleLabel;
        private Button _linkBtn;
        private Button _offBtn;
        private Button _refreshBtn;
        private Button _settingsBtn;
        private Panel _contentPanel;
        private ToolTip _toolTip;

        private readonly Dictionary<string, BrightnessSlider> _sliders = new Dictionary<string, BrightnessSlider>();
        private readonly Dictionary<string, Label> _pctLabels = new Dictionary<string, Label>();
        private bool _updatingUi = false;
        private DateTime _lastDeactivated = DateTime.MinValue;

        public FlyoutForm(MonitorManager manager, AppSettings settings, Action openSettingsAction)
        {
            _manager = manager;
            _settings = settings;
            _openSettingsAction = openSettingsAction;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            Width = 425;
            Font = new Font("Microsoft YaHei UI", 9f);

            BuildLayout();
            ApplyTheme();
            RebuildMonitorList();
        }

        public bool WasJustDeactivated()
        {
            return (DateTime.UtcNow - _lastDeactivated).TotalMilliseconds < 250;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Win11Helper.ApplyRoundedCorners(Handle);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_TOOLWINDOW = 0x00000080;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            _lastDeactivated = DateTime.UtcNow;
            Hide();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                Hide();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(_palette.CardBorder, 1))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        private void BuildLayout()
        {
            _headerPanel = new Panel
            {
                Left = 1,
                Top = 1,
                Width = Width - 2,
                Height = 42
            };

            _titleLabel = new Label
            {
                Text = "BrightnessTray",
                AutoSize = true,
                Left = 14,
                Top = 12,
                Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold)
            };

            _settingsBtn = CreateHeaderButton("设置", Width - 66);
            _settingsBtn.Click += delegate
            {
                Hide();
                if (_openSettingsAction != null) _openSettingsAction();
            };

            _refreshBtn = CreateHeaderButton("刷新", Width - 124);
            _refreshBtn.Click += delegate
            {
                _manager.RefreshMonitors();
                RebuildMonitorList();
            };

            _offBtn = CreateHeaderButton("关屏", Width - 182);
            _offBtn.Click += delegate
            {
                Hide();
                TurnOffDisplays();
            };

            _linkBtn = CreateHeaderButton("联动", Width - 240);
            _linkBtn.Click += delegate
            {
                _settings.LinkMonitors = !_settings.LinkMonitors;
                _settings.Save();
                UpdateLinkButtonStyle();
            };

            _headerPanel.Controls.Add(_titleLabel);
            _headerPanel.Controls.Add(_linkBtn);
            _headerPanel.Controls.Add(_offBtn);
            _headerPanel.Controls.Add(_refreshBtn);
            _headerPanel.Controls.Add(_settingsBtn);

            _toolTip = new ToolTip
            {
                InitialDelay = 300,
                ReshowDelay = 150,
                AutoPopDelay = 5000,
                ShowAlways = true
            };
            ApplyLanguage();

            _contentPanel = new Panel
            {
                Left = 1,
                Top = 43,
                Width = Width - 2,
                AutoScroll = true
            };

            Controls.Add(_headerPanel);
            Controls.Add(_contentPanel);
        }

        private Button CreateHeaderButton(string text, int left)
        {
            var btn = new Button
            {
                Text = text,
                Left = left,
                Top = 8,
                Width = 54,
                Height = 26,
                Padding = new Padding(0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Microsoft YaHei UI", 8.5f),
                TabStop = false
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        public void ApplyLanguage()
        {
            _linkBtn.Text = _settings.T("联动", "Link");
            _offBtn.Text = _settings.T("关屏", "Off");
            _refreshBtn.Text = _settings.T("刷新", "Refresh");
            _settingsBtn.Text = _settings.T("设置", "Settings");

            _toolTip.SetToolTip(_linkBtn, _settings.T("开启后拖动任意滑块将同步调节所有显示器亮度", "Sync all monitor sliders when dragging"));
            _toolTip.SetToolTip(_offBtn, _settings.T("立即关闭显示器屏幕（移动鼠标或按键唤醒）", "Turn off displays (move mouse or press a key to wake)"));
            _toolTip.SetToolTip(_refreshBtn, _settings.T("重新扫描并刷新已连接的显示器列表", "Rescan connected monitors"));
            _toolTip.SetToolTip(_settingsBtn, _settings.T("打开设置（主题、任务栏显示、语言、快捷键、定时、自启）", "Open settings (theme, tray, language, hotkeys, schedule, startup)"));
            if (_palette != null) RebuildMonitorList();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        public static void TurnOffDisplays()
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                System.Threading.Thread.Sleep(250);
                PostMessage((IntPtr)0xFFFF, 0x0112, (IntPtr)0xF170, (IntPtr)2);
            });
        }

        public void ApplyTheme()
        {
            bool dark = AppSettings.IsDarkTheme(_settings.ThemeMode);
            _palette = ThemePalette.Create(dark);

            BackColor = _palette.WindowBg;
            _headerPanel.BackColor = _palette.WindowBg;
            _contentPanel.BackColor = _palette.WindowBg;
            _titleLabel.ForeColor = _palette.TextPrimary;

            StyleHeaderButton(_offBtn, false);
            StyleHeaderButton(_refreshBtn, false);
            StyleHeaderButton(_settingsBtn, false);
            UpdateLinkButtonStyle();

            foreach (Control ctrl in _contentPanel.Controls)
            {
                var card = ctrl as Panel;
                if (card != null)
                {
                    card.BackColor = _palette.CardBg;
                    foreach (Control child in card.Controls)
                    {
                        var lbl = child as Label;
                        if (lbl != null)
                        {
                            string tag = lbl.Tag as string;
                            if (tag == "badge")
                            {
                                lbl.BackColor = _palette.BadgeBg;
                                lbl.ForeColor = _palette.TextSecondary;
                            }
                            else if (tag == "pct")
                            {
                                lbl.ForeColor = _palette.TextPrimary;
                            }
                            else
                            {
                                lbl.ForeColor = _palette.TextPrimary;
                            }
                        }
                        var slider = child as BrightnessSlider;
                        if (slider != null) slider.SetPalette(_palette);
                    }
                }
                else if (ctrl is Label)
                {
                    ctrl.ForeColor = _palette.TextSecondary;
                }
            }
            Invalidate();
        }

        private void StyleHeaderButton(Button btn, bool active)
        {
            btn.BackColor = active ? _palette.Accent : _palette.WindowBg;
            btn.ForeColor = active ? (_palette.WindowBg.R < 128 ? Color.Black : Color.White) : _palette.TextPrimary;
            btn.FlatAppearance.MouseOverBackColor = active ? _palette.AccentHover : _palette.ButtonHover;
        }

        private void UpdateLinkButtonStyle()
        {
            if (_palette == null) return;
            StyleHeaderButton(_linkBtn, _settings.LinkMonitors);
        }

        public void RebuildMonitorList()
        {
            _contentPanel.Controls.Clear();
            _sliders.Clear();
            _pctLabels.Clear();

            var monitors = _manager.GetMonitors();
            int y = 6;
            int cardW = Width - 26;

            if (monitors.Count == 0)
            {
                var emptyLabel = new Label
                {
                    Text = _settings.T("未检测到可调节亮度的显示器。\n外接显示器请在显示器 OSD 菜单中开启 DDC/CI。", "No controllable monitors found.\nPlease enable DDC/CI in your external monitor's OSD menu."),
                    Left = 14,
                    Top = 14,
                    Width = Width - 30,
                    Height = 52,
                    ForeColor = _palette.TextSecondary,
                    TextAlign = ContentAlignment.MiddleCenter
                };
                _contentPanel.Controls.Add(emptyLabel);
                y = 78;
            }
            else
            {
                for (int i = 0; i < monitors.Count; i++)
                {
                    var m = monitors[i];
                    var card = new Panel
                    {
                        Left = 12,
                        Top = y,
                        Width = cardW,
                        Height = 102,
                        BackColor = _palette.CardBg
                    };

                    var nameLbl = new Label
                    {
                        Text = m.Name,
                        Left = 12,
                        Top = 10,
                        Width = cardW - 164,
                        Height = 22,
                        AutoEllipsis = true,
                        ForeColor = _palette.TextPrimary,
                        Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular)
                    };

                    var powerBtn = new Button
                    {
                        Text = "⏻",
                        Left = cardW - 148,
                        Top = 9,
                        Width = 24,
                        Height = 22,
                        Padding = new Padding(0),
                        FlatStyle = FlatStyle.Flat,
                        Cursor = Cursors.Hand,
                        BackColor = _palette.BadgeBg,
                        ForeColor = _palette.TextSecondary,
                        Font = new Font("Segoe UI Symbol", 8.5f),
                        TextAlign = ContentAlignment.MiddleCenter,
                        UseCompatibleTextRendering = true,
                        TabStop = false
                    };
                    powerBtn.FlatAppearance.BorderSize = 0;
                    powerBtn.FlatAppearance.MouseOverBackColor = _palette.ButtonHover;
                    _toolTip.SetToolTip(powerBtn, _settings.T("关闭此显示器", "Turn off this monitor"));
                    string mName = m.Name;
                    string mId = m.Id;
                    powerBtn.Click += delegate
                    {
                        string msg = _settings.T(
                            "确定要关闭显示器「" + mName + "」吗？\n\n警告：部分外接显示器通过 DDC/CI 关闭后，可能需要按显示器实体电源键才能重新唤醒。",
                            "Turn off monitor \"" + mName + "\"?\n\nWarning: Some external monitors powered off via DDC/CI may require pressing the physical power button to wake up.");
                        string cap = _settings.T("确认关闭显示器", "Confirm Turn Off Monitor");
                        if (MessageBox.Show(msg, cap, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                        {
                            _manager.TurnOffMonitor(mId);
                        }
                    };

                    var badgeLbl = new Label
                    {
                        Text = m.SourceTag,
                        Tag = "badge",
                        Left = cardW - 118,
                        Top = 11,
                        Width = 58,
                        Height = 19,
                        TextAlign = ContentAlignment.MiddleCenter,
                        BackColor = _palette.BadgeBg,
                        ForeColor = _palette.TextSecondary,
                        Font = new Font("Microsoft YaHei UI", 7.5f)
                    };

                    var pctLbl = new Label
                    {
                        Text = m.Brightness + "%",
                        Tag = "pct",
                        Left = cardW - 56,
                        Top = 10,
                        Width = 46,
                        Height = 22,
                        Cursor = Cursors.Hand,
                        TextAlign = ContentAlignment.MiddleRight,
                        ForeColor = _palette.TextPrimary,
                        Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold)
                    };
                    _toolTip.SetToolTip(pctLbl, _settings.T("点击手动输入亮度 (0-100)", "Click to enter brightness (0-100)"));

                    var pctInput = new TextBox
                    {
                        Left = cardW - 54,
                        Top = 9,
                        Width = 44,
                        Height = 22,
                        Visible = false,
                        TextAlign = HorizontalAlignment.Right,
                        BackColor = _palette.WindowBg,
                        ForeColor = _palette.TextPrimary,
                        BorderStyle = BorderStyle.FixedSingle,
                        Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold)
                    };

                    var slider = new BrightnessSlider
                    {
                        Left = 8,
                        Top = 36,
                        Width = cardW - 16,
                        Height = 28,
                        Value = m.Brightness
                    };
                    slider.SetPalette(_palette);

                    string monitorId = m.Id;
                    slider.ValueChanged += delegate
                    {
                        if (_updatingUi) return;
                        int val = slider.Value;
                        if (_settings.LinkMonitors)
                        {
                            _updatingUi = true;
                            foreach (var kvp in _sliders)
                            {
                                kvp.Value.Value = val;
                            }
                            foreach (var kvp in _pctLabels)
                            {
                                kvp.Value.Text = val + "%";
                            }
                            _updatingUi = false;
                            _manager.SetAllBrightness(val);
                        }
                        else
                        {
                            pctLbl.Text = val + "%";
                            _manager.SetBrightness(monitorId, val);
                        }
                    };

                    var presetBar = new FlowLayoutPanel
                    {
                        Left = 8,
                        Top = 68,
                        Width = cardW - 16,
                        Height = 28,
                        WrapContents = false,
                        AutoScroll = false,
                        BackColor = Color.Transparent
                    };

                    for (int p = 0; p < _settings.Presets.Count; p++)
                    {
                        int presetVal = _settings.Presets[p];
                        var pBtn = new Button
                        {
                            Text = presetVal + "%",
                            AutoSize = true,
                            MinimumSize = new Size(40, 22),
                            Height = 22,
                            Padding = new Padding(4, 0, 4, 0),
                            Margin = new Padding(0, 2, 6, 0),
                            FlatStyle = FlatStyle.Flat,
                            Cursor = Cursors.Hand,
                            BackColor = _palette.BadgeBg,
                            ForeColor = _palette.TextPrimary,
                            Font = new Font("Microsoft YaHei UI", 8f),
                            TabStop = false
                        };
                        pBtn.FlatAppearance.BorderSize = 0;
                        pBtn.FlatAppearance.MouseOverBackColor = _palette.ButtonHover;
                        _toolTip.SetToolTip(pBtn, _settings.T("左键一键设为 " + presetVal + "%，右键删除此预设", "Left-click to set " + presetVal + "%, right-click to remove"));
                        pBtn.MouseUp += delegate(object s, MouseEventArgs me)
                        {
                            if (me.Button == MouseButtons.Right)
                            {
                                _settings.Presets.Remove(presetVal);
                                _settings.Save();
                                RebuildMonitorList();
                            }
                            else if (me.Button == MouseButtons.Left)
                            {
                                slider.Value = presetVal;
                                if (_settings.LinkMonitors)
                                {
                                    _updatingUi = true;
                                    foreach (var kvp in _sliders) kvp.Value.Value = presetVal;
                                    foreach (var kvp in _pctLabels) kvp.Value.Text = presetVal + "%";
                                    _updatingUi = false;
                                    _manager.SetAllBrightness(presetVal);
                                }
                                else
                                {
                                    pctLbl.Text = presetVal + "%";
                                    _manager.SetBrightness(monitorId, presetVal);
                                }
                            }
                        };
                        presetBar.Controls.Add(pBtn);
                    }

                    var addPresetBtn = new Button
                    {
                        Text = "+",
                        Width = 26,
                        Height = 22,
                        Padding = new Padding(0),
                        Margin = new Padding(0, 2, 0, 0),
                        FlatStyle = FlatStyle.Flat,
                        Cursor = Cursors.Hand,
                        BackColor = _palette.BadgeBg,
                        ForeColor = _palette.Accent,
                        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                        TextAlign = ContentAlignment.MiddleCenter,
                        UseCompatibleTextRendering = true,
                        TabStop = false
                    };
                    addPresetBtn.FlatAppearance.BorderSize = 0;
                    addPresetBtn.FlatAppearance.MouseOverBackColor = _palette.ButtonHover;
                    _toolTip.SetToolTip(addPresetBtn, _settings.T("保存当前亮度为快捷预设", "Save current brightness as preset"));
                    addPresetBtn.Click += delegate
                    {
                        int cur = slider.Value;
                        if (!_settings.Presets.Contains(cur))
                        {
                            _settings.Presets.Add(cur);
                            _settings.Presets.Sort();
                            _settings.Save();
                            RebuildMonitorList();
                        }
                    };
                    presetBar.Controls.Add(addPresetBtn);

                    card.Controls.Add(nameLbl);
                    card.Controls.Add(powerBtn);
                    card.Controls.Add(badgeLbl);
                    card.Controls.Add(pctLbl);
                    card.Controls.Add(pctInput);
                    card.Controls.Add(slider);
                    card.Controls.Add(presetBar);

                    Action commitManualInput = delegate
                    {
                        if (!pctInput.Visible) return;
                        pctInput.Visible = false;
                        pctLbl.Visible = true;
                        int val;
                        if (int.TryParse(pctInput.Text.Trim(), out val))
                        {
                            val = Math.Max(0, Math.Min(100, val));
                            slider.Value = val;
                            if (_settings.LinkMonitors)
                            {
                                _updatingUi = true;
                                foreach (var kvp in _sliders) kvp.Value.Value = val;
                                foreach (var kvp in _pctLabels) kvp.Value.Text = val + "%";
                                _updatingUi = false;
                                _manager.SetAllBrightness(val);
                            }
                            else
                            {
                                pctLbl.Text = val + "%";
                                _manager.SetBrightness(monitorId, val);
                            }
                        }
                    };

                    pctLbl.Click += delegate
                    {
                        pctInput.Text = slider.Value.ToString();
                        pctLbl.Visible = false;
                        pctInput.Visible = true;
                        pctInput.Focus();
                        pctInput.SelectAll();
                    };

                    pctInput.KeyDown += delegate(object s, KeyEventArgs ke)
                    {
                        if (ke.KeyCode == Keys.Enter)
                        {
                            ke.SuppressKeyPress = true;
                            commitManualInput();
                        }
                        else if (ke.KeyCode == Keys.Escape)
                        {
                            ke.SuppressKeyPress = true;
                            pctInput.Visible = false;
                            pctLbl.Visible = true;
                        }
                    };

                    pctInput.Leave += delegate { commitManualInput(); };

                    _contentPanel.Controls.Add(card);
                    _sliders[monitorId] = slider;
                    _pctLabels[monitorId] = pctLbl;

                    y += 110;
                }
            }

            int maxContentH = 420;
            int contentH = Math.Min(maxContentH, y + 6);
            _contentPanel.Height = contentH;
            Height = 44 + contentH;
            PositionNearTray();
        }

        public void SyncUiFromManager()
        {
            var monitors = _manager.GetMonitors();
            _updatingUi = true;
            for (int i = 0; i < monitors.Count; i++)
            {
                BrightnessSlider slider;
                Label pct;
                if (_sliders.TryGetValue(monitors[i].Id, out slider))
                {
                    slider.Value = monitors[i].Brightness;
                }
                if (_pctLabels.TryGetValue(monitors[i].Id, out pct))
                {
                    pct.Text = monitors[i].Brightness + "%";
                }
            }
            _updatingUi = false;
        }

        public void ShowNearTray()
        {
            SyncUiFromManager();
            PositionNearTray();
            Show();
            Activate();
        }

        private void PositionNearTray()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int margin = 12;
            int x = wa.Right - Width - margin;
            int y = wa.Bottom - Height - margin;
            if (x < wa.Left) x = wa.Left + margin;
            if (y < wa.Top) y = wa.Top + margin;
            Location = new Point(x, y);
        }
    }
}
