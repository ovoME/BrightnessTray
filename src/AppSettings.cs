using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace BrightnessTray
{
    public class ScheduleRule
    {
        public string Time { get; set; } // "HH:mm"
        public int Brightness { get; set; }
        public bool Enabled { get; set; }

        public override string ToString()
        {
            return string.Format("{0} -> {1}% ({2})", Time, Brightness, Enabled ? "启用" : "禁用");
        }
    }

    public class AppSettings
    {
        public bool LinkMonitors { get; set; }
        public string ThemeMode { get; set; } // Auto, Dark, Light
        public string TrayDisplayMode { get; set; } // Icon, Number
        public string Language { get; set; } // zh-CN, en
        public bool HotkeysEnabled { get; set; }
        public int HotkeyStep { get; set; }
        public bool ScheduleEnabled { get; set; }
        public List<ScheduleRule> ScheduleRules { get; set; }
        public List<int> Presets { get; set; }
        public Dictionary<string, int> SavedMonitorBrightness { get; set; }

        private static string ConfigDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "BrightnessTray");
            }
        }

        private static string ConfigPath
        {
            get { return Path.Combine(ConfigDir, "settings.ini"); }
        }

        public AppSettings()
        {
            LinkMonitors = false;
            ThemeMode = "Auto";
            TrayDisplayMode = "Icon";
            Language = "zh-CN";
            HotkeysEnabled = true;
            HotkeyStep = 10;
            ScheduleEnabled = false;
            ScheduleRules = new List<ScheduleRule>
            {
                new ScheduleRule { Time = "08:00", Brightness = 80, Enabled = true },
                new ScheduleRule { Time = "20:00", Brightness = 35, Enabled = true }
            };
            Presets = new List<int> { 30, 80 };
            SavedMonitorBrightness = new Dictionary<string, int>();
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(ConfigPath)) return s;
                var lines = File.ReadAllLines(ConfigPath, Encoding.UTF8);
                var loadedRules = new List<ScheduleRule>();
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();

                    if (key == "LinkMonitors") { bool b; if (bool.TryParse(val, out b)) s.LinkMonitors = b; }
                    else if (key == "ThemeMode") s.ThemeMode = val;
                    else if (key == "TrayDisplayMode") s.TrayDisplayMode = val;
                    else if (key == "Language") s.Language = val;
                    else if (key == "HotkeysEnabled") { bool b; if (bool.TryParse(val, out b)) s.HotkeysEnabled = b; }
                    else if (key == "HotkeyStep") { int n; if (int.TryParse(val, out n) && n >= 1 && n <= 50) s.HotkeyStep = n; }
                    else if (key == "ScheduleEnabled") { bool b; if (bool.TryParse(val, out b)) s.ScheduleEnabled = b; }
                    else if (key == "Presets")
                    {
                        var list = new List<int>();
                        var parts = val.Split(',');
                        for (int i = 0; i < parts.Length; i++)
                        {
                            int p;
                            if (int.TryParse(parts[i].Trim(), out p) && p >= 0 && p <= 100 && !list.Contains(p))
                            {
                                list.Add(p);
                            }
                        }
                        s.Presets = list;
                    }
                    else if (key == "MonitorBrightness")
                    {
                        int sep = val.LastIndexOf('|');
                        if (sep > 0)
                        {
                            string id = val.Substring(0, sep);
                            int br;
                            if (int.TryParse(val.Substring(sep + 1), out br))
                            {
                                s.SavedMonitorBrightness[id] = Math.Max(0, Math.Min(100, br));
                            }
                        }
                    }
                    else if (key == "Rule")
                    {
                        var parts = val.Split('|');
                        if (parts.Length >= 3)
                        {
                            int br;
                            bool en;
                            DateTime dt;
                            if (DateTime.TryParseExact(parts[0].Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt) &&
                                int.TryParse(parts[1].Trim(), out br) &&
                                bool.TryParse(parts[2].Trim(), out en))
                            {
                                loadedRules.Add(new ScheduleRule
                                {
                                    Time = dt.ToString("HH:mm"),
                                    Brightness = Math.Max(0, Math.Min(100, br)),
                                    Enabled = en
                                });
                            }
                        }
                    }
                }
                if (loadedRules.Count > 0)
                {
                    s.ScheduleRules = loadedRules;
                }
            }
            catch
            {
            }
            return s;
        }

        public void Save()
        {
            try
            {
                if (!Directory.Exists(ConfigDir)) Directory.CreateDirectory(ConfigDir);
                var sb = new StringBuilder();
                sb.AppendLine("LinkMonitors=" + LinkMonitors);
                sb.AppendLine("ThemeMode=" + (ThemeMode ?? "Auto"));
                sb.AppendLine("TrayDisplayMode=" + (TrayDisplayMode ?? "Icon"));
                sb.AppendLine("Language=" + (Language ?? "zh-CN"));
                sb.AppendLine("HotkeysEnabled=" + HotkeysEnabled);
                sb.AppendLine("HotkeyStep=" + HotkeyStep);
                sb.AppendLine("ScheduleEnabled=" + ScheduleEnabled);
                var presetStrs = new List<string>();
                for (int i = 0; i < Presets.Count; i++) presetStrs.Add(Presets[i].ToString());
                sb.AppendLine("Presets=" + string.Join(",", presetStrs.ToArray()));
                foreach (var kvp in SavedMonitorBrightness)
                {
                    sb.AppendLine("MonitorBrightness=" + kvp.Key + "|" + kvp.Value);
                }
                for (int i = 0; i < ScheduleRules.Count; i++)
                {
                    var r = ScheduleRules[i];
                    sb.AppendLine("Rule=" + r.Time + "|" + r.Brightness + "|" + r.Enabled);
                }
                File.WriteAllText(ConfigPath, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
            }
        }

        public bool IsEnglish()
        {
            return string.Equals(Language, "en", StringComparison.OrdinalIgnoreCase);
        }

        public string T(string zh, string en)
        {
            return IsEnglish() ? en : zh;
        }

        public static bool IsDarkTheme(string themeMode)
        {
            if (string.Equals(themeMode, "Dark", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(themeMode, "Light", StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val != null) return Convert.ToInt32(val) == 0;
                    }
                }
            }
            catch
            {
            }
            return true;
        }

        public static bool IsTaskbarDark()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SystemUsesLightTheme");
                        if (val != null) return Convert.ToInt32(val) == 0;
                    }
                }
            }
            catch
            {
            }
            return true;
        }

        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegName = "BrightnessTray";

        public static bool GetLaunchAtStartup()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, false))
                {
                    return key != null && key.GetValue(AppRegName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetLaunchAtStartup(bool enable, string exePath)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue(AppRegName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        if (key.GetValue(AppRegName) != null)
                        {
                            key.DeleteValue(AppRegName, false);
                        }
                    }
                }
            }
            catch
            {
            }
        }
    }
}
