using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BrightnessTray
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        public static void TrimWorkingSet()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized);
                SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
            }
            catch
            {
            }
        }

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, "BrightnessTray_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext());
            }
        }
    }

    internal class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;

        public const int HOTKEY_UP = 1;
        public const int HOTKEY_DOWN = 2;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public event Action<int> HotkeyPressed;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
        }

        public void UpdateHotkeys(bool enabled)
        {
            UnregisterAll();
            if (!enabled) return;

            RegisterHotKey(Handle, HOTKEY_UP, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.Up);
            RegisterHotKey(Handle, HOTKEY_DOWN, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.Down);
        }

        private void UnregisterAll()
        {
            try { UnregisterHotKey(Handle, HOTKEY_UP); } catch { }
            try { UnregisterHotKey(Handle, HOTKEY_DOWN); } catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                var handler = HotkeyPressed;
                if (handler != null) handler(id);
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            UnregisterAll();
            DestroyHandle();
        }
    }

    internal class TrayAppContext : ApplicationContext
    {
        private readonly AppSettings _settings;
        private readonly MonitorManager _manager;
        private readonly NotifyIcon _trayIcon;
        private readonly FlyoutForm _flyout;
        private readonly HotkeyWindow _hotkeyWin;
        private readonly System.Windows.Forms.Timer _scheduleTimer;
        private SettingsForm _settingsForm;
        private string _lastScheduleMinute = "";
        private Icon _currentTrayIcon;
        private int _lastTrayBrightness = -1;
        private string _lastTrayMode = "";
        private bool _lastTrayDark = false;

        public TrayAppContext()
        {
            _settings = AppSettings.Load();
            _manager = new MonitorManager();
            RestoreSavedBrightness();
            _flyout = new FlyoutForm(_manager, _settings, OpenSettings);

            _trayIcon = new NotifyIcon
            {
                Text = "BrightnessTray",
                Visible = true,
                ContextMenuStrip = BuildContextMenu()
            };
            UpdateTrayIcon();

            _manager.BrightnessChanged += delegate
            {
                UpdateTrayIcon();
                SaveCurrentBrightness();
            };
            _manager.MonitorsChanged += delegate { UpdateTrayIcon(); };

            _trayIcon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (_flyout.Visible)
                    {
                        _flyout.Hide();
                    }
                    else if (!_flyout.WasJustDeactivated())
                    {
                        _flyout.ShowNearTray();
                    }
                }
            };

            _hotkeyWin = new HotkeyWindow();
            _hotkeyWin.HotkeyPressed += OnHotkeyPressed;
            _hotkeyWin.UpdateHotkeys(_settings.HotkeysEnabled);

            _scheduleTimer = new System.Windows.Forms.Timer { Interval = 20000 };
            _scheduleTimer.Tick += OnScheduleTick;
            _scheduleTimer.Start();

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            SystemEvents.SessionEnding += OnSessionEnding;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            _flyout.VisibleChanged += delegate
            {
                if (!_flyout.Visible) Program.TrimWorkingSet();
            };
            Program.TrimWorkingSet();
        }

        private void RestoreSavedBrightness()
        {
            if (_settings.SavedMonitorBrightness.Count == 0) return;
            var monitors = _manager.GetMonitors();
            for (int i = 0; i < monitors.Count; i++)
            {
                int saved;
                if (_settings.SavedMonitorBrightness.TryGetValue(monitors[i].Id, out saved))
                {
                    if (monitors[i].Brightness != saved)
                    {
                        _manager.SetBrightness(monitors[i].Id, saved);
                    }
                }
            }
        }

        private void SaveCurrentBrightness()
        {
            var monitors = _manager.GetMonitors();
            for (int i = 0; i < monitors.Count; i++)
            {
                _settings.SavedMonitorBrightness[monitors[i].Id] = monitors[i].Brightness;
            }
            _settings.Save();
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            SaveCurrentBrightness();
        }

        private ContextMenuStrip BuildContextMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add(_settings.T("调节亮度", "Adjust Brightness"), null, delegate { _flyout.ShowNearTray(); });
            menu.Items.Add(_settings.T("关闭显示器", "Turn Off Displays"), null, delegate { FlyoutForm.TurnOffDisplays(); });
            menu.Items.Add(_settings.T("刷新显示器", "Refresh Monitors"), null, delegate
            {
                _manager.RefreshMonitors();
                _flyout.RebuildMonitorList();
            });
            menu.Items.Add(_settings.T("设置...", "Settings..."), null, delegate { OpenSettings(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_settings.T("退出", "Exit"), null, delegate { ExitApp(); });
            return menu;
        }

        private void OpenSettings()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Activate();
                return;
            }
            _settingsForm = new SettingsForm(_settings, delegate
            {
                _flyout.ApplyLanguage();
                _flyout.ApplyTheme();
                _trayIcon.ContextMenuStrip = BuildContextMenu();
                _hotkeyWin.UpdateHotkeys(_settings.HotkeysEnabled);
                _lastScheduleMinute = "";
                UpdateTrayIcon();
            });
            _settingsForm.Show();
            _settingsForm.Activate();
        }

        private void OnHotkeyPressed(int id)
        {
            int delta = (id == HotkeyWindow.HOTKEY_UP) ? _settings.HotkeyStep : -_settings.HotkeyStep;
            _manager.AdjustAllBrightness(delta);
            if (_flyout.Visible)
            {
                _flyout.SyncUiFromManager();
            }
        }

        private void OnScheduleTick(object sender, EventArgs e)
        {
            if (string.Equals(_settings.TrayDisplayMode, "Number", StringComparison.OrdinalIgnoreCase))
            {
                _manager.RefreshMonitors();
            }

            if (!_settings.ScheduleEnabled) return;
            string nowStr = DateTime.Now.ToString("HH:mm");
            if (nowStr == _lastScheduleMinute) return;

            for (int i = 0; i < _settings.ScheduleRules.Count; i++)
            {
                var rule = _settings.ScheduleRules[i];
                if (rule.Enabled && rule.Time == nowStr)
                {
                    _lastScheduleMinute = nowStr;
                    _manager.SetAllBrightness(rule.Brightness);
                    if (_flyout.Visible) _flyout.SyncUiFromManager();
                    break;
                }
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            try
            {
                _flyout.BeginInvoke((MethodInvoker)delegate
                {
                    _manager.RefreshMonitors();
                    _flyout.RebuildMonitorList();
                });
            }
            catch
            {
            }
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            try
            {
                _flyout.BeginInvoke((MethodInvoker)delegate
                {
                    _flyout.ApplyTheme();
                    UpdateTrayIcon();
                });
            }
            catch
            {
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                try
                {
                    _flyout.BeginInvoke((MethodInvoker)delegate
                    {
                        _manager.RefreshMonitors();
                        _flyout.RebuildMonitorList();
                    });
                }
                catch
                {
                }
            }
        }

        private void UpdateTrayIcon()
        {
            var monitors = _manager.GetMonitors();
            int displayBrightness = monitors.Count > 0 ? monitors[0].Brightness : 0;
            bool darkTaskbar = AppSettings.IsTaskbarDark();
            string mode = _settings.TrayDisplayMode ?? "Icon";

            if (_currentTrayIcon != null &&
                _lastTrayBrightness == displayBrightness &&
                _lastTrayMode == mode &&
                _lastTrayDark == darkTaskbar)
            {
                return;
            }

            _lastTrayBrightness = displayBrightness;
            _lastTrayMode = mode;
            _lastTrayDark = darkTaskbar;

            Icon nextIcon = string.Equals(mode, "Number", StringComparison.OrdinalIgnoreCase)
                ? Win11Helper.CreateNumberTrayIcon(displayBrightness, darkTaskbar)
                : Win11Helper.CreateSunTrayIcon(darkTaskbar);

            Icon oldIcon = _currentTrayIcon;
            _currentTrayIcon = nextIcon;
            _trayIcon.Icon = nextIcon;
            _trayIcon.Text = monitors.Count > 0
                ? string.Format("BrightnessTray - {0}%", displayBrightness)
                : "BrightnessTray";

            if (oldIcon != null)
            {
                oldIcon.Dispose();
            }
        }

        private void ExitApp()
        {
            SaveCurrentBrightness();
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            SystemEvents.SessionEnding -= OnSessionEnding;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _scheduleTimer.Stop();
            _scheduleTimer.Dispose();
            _hotkeyWin.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_currentTrayIcon != null) _currentTrayIcon.Dispose();
            _flyout.Dispose();
            _manager.Dispose();
            Application.Exit();
        }
    }
}
