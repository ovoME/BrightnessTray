using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BrightnessTraySetup
{
    internal static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0 && string.Equals(args[0], "/uninstall", StringComparison.OrdinalIgnoreCase))
            {
                RunUninstall();
                return;
            }

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
        }

        private static void RunUninstall()
        {
            var res = MessageBox.Show(
                "确定要卸载 BrightnessTray 吗？",
                "卸载 BrightnessTray",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            try
            {
                foreach (var p in Process.GetProcessesByName("BrightnessTray"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }
            }
            catch { }

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key != null && key.GetValue("BrightnessTray") != null) key.DeleteValue("BrightnessTray", false);
                }
            }
            catch { }

            string installDir = null;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BrightnessTray", false))
                {
                    if (key != null) installDir = key.GetValue("InstallLocation") as string;
                }
            }
            catch { }

            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BrightnessTray", false);
            }
            catch { }

            string desktopLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "BrightnessTray.lnk");
            string startLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "BrightnessTray.lnk");
            try { if (File.Exists(desktopLink)) File.Delete(desktopLink); } catch { }
            try { if (File.Exists(startLink)) File.Delete(startLink); } catch { }

            string configDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BrightnessTray");
            try { if (Directory.Exists(configDir)) Directory.Delete(configDir, true); } catch { }

            MessageBox.Show("BrightnessTray 已彻底卸载，所有文件与配置均已清理。", "卸载完成", MessageBoxButtons.OK, MessageBoxIcon.Information);

            if (!string.IsNullOrEmpty(installDir) && Directory.Exists(installDir))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + installDir + "\"",
                        WindowStyle = ProcessWindowStyle.Hidden,
                        CreateNoWindow = true
                    });
                }
                catch { }
            }
        }
    }

    public class SetupForm : Form
    {
        private ComboBox _langCombo;
        private Label _titleLbl;
        private Label _subLbl;
        private Label _dirLbl;
        private Button _browseBtn;
        private TextBox _pathBox;
        private CheckBox _desktopCheck;
        private CheckBox _startMenuCheck;
        private CheckBox _startupCheck;
        private CheckBox _launchCheck;
        private Button _cancelBtn;
        private Button _installBtn;
        private bool _isEn = false;

        private string T(string zh, string en) { return _isEn ? en : zh; }

        public SetupForm()
        {
            Text = "BrightnessTray 安装向导";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(18);
            Font = new Font("Microsoft YaHei UI", 9f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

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

            var langRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
            langRow.Controls.Add(new Label { Text = "语言 / Language:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 8, 0) });
            _langCombo = new ComboBox { Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
            _langCombo.Items.AddRange(new object[] { "简体中文", "English" });
            bool isSysZh = System.Globalization.CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            _isEn = !isSysZh;
            _langCombo.SelectedIndex = _isEn ? 1 : 0;
            _langCombo.SelectedIndexChanged += delegate
            {
                _isEn = _langCombo.SelectedIndex == 1;
                ApplyLanguage();
            };
            langRow.Controls.Add(_langCombo);
            root.Controls.Add(langRow);

            _titleLbl = new Label
            {
                Text = "欢迎安装 BrightnessTray",
                Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };
            root.Controls.Add(_titleLbl);

            _subLbl = new Label
            {
                Text = "轻量级多显示器亮度调节工具（支持 DDC/CI 与内置屏幕）",
                ForeColor = Color.DimGray,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 14)
            };
            root.Controls.Add(_subLbl);

            _dirLbl = new Label
            {
                Text = "安装目录:",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };
            root.Controls.Add(_dirLbl);

            var pathRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 12) };
            string defaultDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs\\BrightnessTray");
            _pathBox = new TextBox { Width = 320, Text = defaultDir, Margin = new Padding(0, 2, 8, 0) };
            _browseBtn = new Button { Text = "浏览...", AutoSize = true, MinimumSize = new Size(72, 26), Padding = new Padding(6, 2, 6, 2) };
            _browseBtn.Click += delegate
            {
                using (var dlg = new FolderBrowserDialog())
                {
                    dlg.SelectedPath = _pathBox.Text;
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        _pathBox.Text = Path.Combine(dlg.SelectedPath, "BrightnessTray");
                    }
                }
            };
            pathRow.Controls.Add(_pathBox);
            pathRow.Controls.Add(_browseBtn);
            root.Controls.Add(pathRow);

            _desktopCheck = new CheckBox { Text = "创建桌面快捷方式", AutoSize = true, Checked = true, Margin = new Padding(0, 0, 0, 6) };
            _startMenuCheck = new CheckBox { Text = "创建开始菜单快捷方式", AutoSize = true, Checked = true, Margin = new Padding(0, 0, 0, 6) };
            _startupCheck = new CheckBox { Text = "开机自动启动", AutoSize = true, Checked = true, Margin = new Padding(0, 0, 0, 6) };
            _launchCheck = new CheckBox { Text = "安装完成后立即运行 BrightnessTray", AutoSize = true, Checked = true, Margin = new Padding(0, 0, 0, 16) };

            root.Controls.Add(_desktopCheck);
            root.Controls.Add(_startMenuCheck);
            root.Controls.Add(_startupCheck);
            root.Controls.Add(_launchCheck);

            var verLink = new LinkLabel
            {
                Text = "v1.2.1 · github.com/ovoME/BrightnessTray",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12),
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            verLink.LinkClicked += delegate
            {
                try { Process.Start("https://github.com/ovoME/BrightnessTray"); } catch { }
            };
            root.Controls.Add(verLink);

            var btnRow = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Fill,
                Margin = new Padding(0)
            };
            _cancelBtn = new Button { Text = "取消", AutoSize = true, MinimumSize = new Size(84, 30), Padding = new Padding(8, 2, 8, 2) };
            _cancelBtn.Click += delegate { Close(); };

            _installBtn = new Button { Text = "立即安装", AutoSize = true, MinimumSize = new Size(96, 30), Padding = new Padding(10, 2, 10, 2), Margin = new Padding(0, 0, 8, 0) };
            _installBtn.Click += OnInstallClick;

            btnRow.Controls.Add(_cancelBtn);
            btnRow.Controls.Add(_installBtn);
            root.Controls.Add(btnRow);

            Controls.Add(root);
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            Text = T("BrightnessTray 安装向导", "BrightnessTray Setup");
            _titleLbl.Text = T("欢迎安装 BrightnessTray", "Welcome to BrightnessTray");
            _subLbl.Text = T("轻量级多显示器亮度调节工具（支持 DDC/CI 与内置屏幕）", "Lightweight multi-monitor brightness utility (DDC/CI & WMI)");
            _dirLbl.Text = T("安装目录:", "Install Directory:");
            _browseBtn.Text = T("浏览...", "Browse...");
            _desktopCheck.Text = T("创建桌面快捷方式", "Create Desktop shortcut");
            _startMenuCheck.Text = T("创建开始菜单快捷方式", "Create Start Menu shortcut");
            _startupCheck.Text = T("开机自动启动", "Launch at startup");
            _launchCheck.Text = T("安装完成后立即运行 BrightnessTray", "Launch BrightnessTray after installation");
            _cancelBtn.Text = T("取消", "Cancel");
            _installBtn.Text = T("立即安装", "Install");
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            string targetDir = _pathBox.Text.Trim();
            if (string.IsNullOrEmpty(targetDir))
            {
                MessageBox.Show("请选择有效的安装目录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                _installBtn.Enabled = false;

                foreach (var p in Process.GetProcessesByName("BrightnessTray"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }

                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                string exePath = Path.Combine(targetDir, "BrightnessTray.exe");

                string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BrightnessTray");
                string cfgPath = Path.Combine(cfgDir, "settings.ini");
                if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
                if (!File.Exists(cfgPath))
                {
                    File.WriteAllText(cfgPath, "Language=" + (_isEn ? "en" : "zh-CN") + Environment.NewLine, System.Text.Encoding.UTF8);
                }

                using (Stream resStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BrightnessTray.exe"))
                {
                    if (resStream == null) throw new Exception("安装包内缺少 BrightnessTray.exe 资源。");
                    using (FileStream fs = File.Create(exePath))
                    {
                        resStream.CopyTo(fs);
                    }
                }

                string uninstallerPath = Path.Combine(targetDir, "Uninstall.exe");
                try { File.Copy(Application.ExecutablePath, uninstallerPath, true); } catch { }

                if (_desktopCheck.Checked)
                {
                    CreateShortcut(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "BrightnessTray.lnk"),
                        exePath, targetDir);
                }

                if (_startMenuCheck.Checked)
                {
                    CreateShortcut(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "BrightnessTray.lnk"),
                        exePath, targetDir);
                }

                if (_startupCheck.Checked)
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                    {
                        if (key != null) key.SetValue("BrightnessTray", "\"" + exePath + "\"");
                    }
                }

                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BrightnessTray"))
                {
                    if (key != null)
                    {
                        key.SetValue("DisplayName", "BrightnessTray");
                        key.SetValue("DisplayIcon", exePath);
                        key.SetValue("InstallLocation", targetDir);
                        key.SetValue("UninstallString", "\"" + uninstallerPath + "\" /uninstall");
                        key.SetValue("Publisher", "BrightnessTray");
                        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    }
                }

                if (_launchCheck.Checked)
                {
                    Process.Start(exePath);
                }

                MessageBox.Show(T("BrightnessTray 安装成功！", "BrightnessTray installed successfully!"), T("安装完成", "Complete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                _installBtn.Enabled = true;
                MessageBox.Show("安装失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
            Type scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath + ",0" });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }
    }
}
