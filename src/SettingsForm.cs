using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace BrightnessTray
{
    public class SettingsForm : Form
    {
        private readonly AppSettings _settings;
        private readonly Action _onSaved;

        private ComboBox _themeCombo;
        private ComboBox _trayModeCombo;
        private ComboBox _langCombo;
        private CheckBox _startupCheck;
        private CheckBox _hotkeyCheck;
        private NumericUpDown _hotkeyStepNum;
        private CheckBox _scheduleCheck;
        private ListBox _ruleList;
        private TextBox _timeBox;
        private NumericUpDown _brightNum;
        private List<ScheduleRule> _editingRules;

        public SettingsForm(AppSettings settings, Action onSaved)
        {
            _settings = settings;
            _onSaved = onSaved;
            _editingRules = new List<ScheduleRule>();
            for (int i = 0; i < settings.ScheduleRules.Count; i++)
            {
                var r = settings.ScheduleRules[i];
                _editingRules.Add(new ScheduleRule
                {
                    Time = r.Time,
                    Brightness = r.Brightness,
                    Enabled = r.Enabled
                });
            }

            Text = _settings.T("BrightnessTray 设置", "BrightnessTray Settings");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(14);
            Font = new Font("Microsoft YaHei UI", 9f);

            BuildUi();
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Dock = DockStyle.Fill
            };

            // Row 1: Theme
            var rowTheme = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
            rowTheme.Controls.Add(new Label { Text = _settings.T("界面主题:", "Theme:"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 8, 0) });
            _themeCombo = new ComboBox { Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
            _themeCombo.Items.AddRange(new object[] { "Auto", "Dark", "Light" });
            _themeCombo.SelectedItem = _settings.ThemeMode;
            if (_themeCombo.SelectedIndex < 0) _themeCombo.SelectedIndex = 0;
            rowTheme.Controls.Add(_themeCombo);
            root.Controls.Add(rowTheme);

            // Row 1b: Tray Display Mode
            var rowTray = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
            rowTray.Controls.Add(new Label { Text = _settings.T("任务栏显示:", "Tray Display:"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 8, 0) });
            _trayModeCombo = new ComboBox { Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
            _trayModeCombo.Items.AddRange(new object[] { _settings.T("图标", "Icon"), _settings.T("亮度数值", "Brightness Number") });
            _trayModeCombo.SelectedIndex = string.Equals(_settings.TrayDisplayMode, "Number", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            rowTray.Controls.Add(_trayModeCombo);
            root.Controls.Add(rowTray);

            // Row 1c: Language
            var rowLang = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
            rowLang.Controls.Add(new Label { Text = _settings.T("界面语言:", "Language:"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 8, 0) });
            _langCombo = new ComboBox { Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
            _langCombo.Items.AddRange(new object[] { "简体中文", "English" });
            _langCombo.SelectedIndex = _settings.IsEnglish() ? 1 : 0;
            rowLang.Controls.Add(_langCombo);
            root.Controls.Add(rowLang);

            // Row 2: Startup
            _startupCheck = new CheckBox
            {
                Text = _settings.T("开机自动启动", "Launch at startup"),
                AutoSize = true,
                Checked = AppSettings.GetLaunchAtStartup(),
                Margin = new Padding(0, 0, 0, 8)
            };
            root.Controls.Add(_startupCheck);

            // Row 3: Hotkey
            _hotkeyCheck = new CheckBox
            {
                Text = _settings.T("启用全局快捷键 (Ctrl+Alt+↑ / ↓)", "Enable global hotkeys (Ctrl+Alt+↑ / ↓)"),
                AutoSize = true,
                Checked = _settings.HotkeysEnabled,
                Margin = new Padding(0, 0, 0, 6)
            };
            root.Controls.Add(_hotkeyCheck);

            var rowStep = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(18, 0, 0, 10) };
            rowStep.Controls.Add(new Label { Text = _settings.T("快捷键步进 (%):", "Hotkey step (%):"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 8, 0) });
            _hotkeyStepNum = new NumericUpDown
            {
                Width = 68,
                Minimum = 1,
                Maximum = 50,
                Value = Math.Max(1, Math.Min(50, _settings.HotkeyStep))
            };
            rowStep.Controls.Add(_hotkeyStepNum);
            root.Controls.Add(rowStep);

            // Row 4: Schedule
            _scheduleCheck = new CheckBox
            {
                Text = _settings.T("启用定时自动调节亮度", "Enable scheduled brightness"),
                AutoSize = true,
                Checked = _settings.ScheduleEnabled,
                Margin = new Padding(0, 0, 0, 6)
            };
            root.Controls.Add(_scheduleCheck);

            _ruleList = new ListBox
            {
                Width = 420,
                Height = 120,
                Margin = new Padding(0, 0, 0, 8)
            };
            RefreshRuleList();
            root.Controls.Add(_ruleList);

            // Row 5: Add/Delete Rule
            var rowRule = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 14) };
            rowRule.Controls.Add(new Label { Text = _settings.T("时间:", "Time:"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 4, 0) });
            _timeBox = new TextBox { Width = 64, Text = "22:00", Margin = new Padding(0, 2, 10, 0) };
            rowRule.Controls.Add(_timeBox);

            rowRule.Controls.Add(new Label { Text = _settings.T("亮度(%):", "Brightness(%):"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 4, 0) });
            _brightNum = new NumericUpDown
            {
                Width = 60,
                Minimum = 0,
                Maximum = 100,
                Value = 30,
                Margin = new Padding(0, 2, 10, 0)
            };
            rowRule.Controls.Add(_brightNum);

            var addBtn = new Button { Text = _settings.T("添加", "Add"), AutoSize = true, MinimumSize = new Size(60, 26), Padding = new Padding(6, 2, 6, 2) };
            addBtn.Click += delegate
            {
                DateTime dt;
                if (!DateTime.TryParseExact(_timeBox.Text.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                {
                    MessageBox.Show("时间格式请使用 HH:mm，例如 08:30 或 22:00。", "格式错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string norm = dt.ToString("HH:mm");
                int br = (int)_brightNum.Value;
                bool updated = false;
                for (int i = 0; i < _editingRules.Count; i++)
                {
                    if (_editingRules[i].Time == norm)
                    {
                        _editingRules[i].Brightness = br;
                        _editingRules[i].Enabled = true;
                        updated = true;
                        break;
                    }
                }
                if (!updated)
                {
                    _editingRules.Add(new ScheduleRule { Time = norm, Brightness = br, Enabled = true });
                }
                _editingRules.Sort(delegate(ScheduleRule a, ScheduleRule b) { return string.CompareOrdinal(a.Time, b.Time); });
                RefreshRuleList();
            };
            rowRule.Controls.Add(addBtn);

            var delBtn = new Button { Text = _settings.T("删除", "Delete"), AutoSize = true, MinimumSize = new Size(60, 26), Padding = new Padding(6, 2, 6, 2) };
            delBtn.Click += delegate
            {
                int idx = _ruleList.SelectedIndex;
                if (idx >= 0 && idx < _editingRules.Count)
                {
                    _editingRules.RemoveAt(idx);
                    RefreshRuleList();
                }
            };
            rowRule.Controls.Add(delBtn);
            root.Controls.Add(rowRule);

            // Row 6: Version & Project Link + Save / Cancel
            var verLink = new LinkLabel
            {
                Text = "v1.1.0 · github.com/ovoME/BrightnessTray",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 10),
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            verLink.LinkClicked += delegate
            {
                try { System.Diagnostics.Process.Start("https://github.com/ovoME/BrightnessTray"); } catch { }
            };
            root.Controls.Add(verLink);

            var rowActions = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Fill,
                Margin = new Padding(0)
            };
            var cancelBtn = new Button { Text = _settings.T("取消", "Cancel"), AutoSize = true, MinimumSize = new Size(80, 30), Padding = new Padding(8, 2, 8, 2) };
            cancelBtn.Click += delegate { Close(); };

            var saveBtn = new Button { Text = _settings.T("保存", "Save"), AutoSize = true, MinimumSize = new Size(80, 30), Padding = new Padding(8, 2, 8, 2), Margin = new Padding(0, 0, 8, 0) };
            saveBtn.Click += delegate
            {
                _settings.ThemeMode = Convert.ToString(_themeCombo.SelectedItem);
                _settings.TrayDisplayMode = _trayModeCombo.SelectedIndex == 1 ? "Number" : "Icon";
                _settings.Language = _langCombo.SelectedIndex == 1 ? "en" : "zh-CN";
                _settings.HotkeysEnabled = _hotkeyCheck.Checked;
                _settings.HotkeyStep = (int)_hotkeyStepNum.Value;
                _settings.ScheduleEnabled = _scheduleCheck.Checked;
                _settings.ScheduleRules = new List<ScheduleRule>(_editingRules);
                _settings.Save();

                AppSettings.SetLaunchAtStartup(_startupCheck.Checked, Application.ExecutablePath);
                if (_onSaved != null) _onSaved();
                Close();
            };

            rowActions.Controls.Add(cancelBtn);
            rowActions.Controls.Add(saveBtn);
            root.Controls.Add(rowActions);

            Controls.Add(root);
        }

        private void RefreshRuleList()
        {
            _ruleList.Items.Clear();
            for (int i = 0; i < _editingRules.Count; i++)
            {
                _ruleList.Items.Add(_editingRules[i].ToString());
            }
        }
    }
}
