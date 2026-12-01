using System;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace BrightnessTray
{
    public class MonitorItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int Brightness { get; set; }
        public int MinRaw { get; set; }
        public int MaxRaw { get; set; }
        public bool IsWmi { get; set; }
        public IntPtr PhysicalHandle { get; set; }
        public string WmiInstanceName { get; set; }
        public string SourceTag { get; set; }
    }

    public class MonitorManager : IDisposable
    {
        private readonly List<MonitorItem> _monitors = new List<MonitorItem>();
        private readonly List<PHYSICAL_MONITOR> _ownedHandles = new List<PHYSICAL_MONITOR>();
        private readonly object _lock = new object();
        private readonly Dictionary<string, int> _pendingWrites = new Dictionary<string, int>();
        private readonly AutoResetEvent _writeSignal = new AutoResetEvent(false);
        private readonly Thread _workerThread;
        private volatile bool _disposed = false;

        public event EventHandler MonitorsChanged;
        public event EventHandler BrightnessChanged;

        public MonitorManager()
        {
            _workerThread = new Thread(WriteWorkerLoop);
            _workerThread.IsBackground = true;
            _workerThread.Name = "BrightnessWriteWorker";
            _workerThread.Start();
            RefreshMonitors();
        }

        public List<MonitorItem> GetMonitors()
        {
            lock (_lock)
            {
                return new List<MonitorItem>(_monitors);
            }
        }

        public void RefreshMonitors()
        {
            var discovered = new List<MonitorItem>();
            var newHandles = new List<PHYSICAL_MONITOR>();

            // 1. Discover internal/laptop displays via WMI
            try
            {
                DiscoverWmiMonitors(discovered);
            }
            catch
            {
                // WMI may not be supported on desktop-only systems without internal panels
            }

            // 2. Discover external displays via DDC/CI
            try
            {
                DiscoverDdcMonitors(discovered, newHandles);
            }
            catch
            {
                // Ignore enumeration errors
            }

            lock (_lock)
            {
                ReleaseOwnedHandlesLocked();
                _monitors.Clear();
                _monitors.AddRange(discovered);
                _ownedHandles.AddRange(newHandles);
            }

            var handler = MonitorsChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public void SetBrightness(string monitorId, int percent)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;

            lock (_lock)
            {
                for (int i = 0; i < _monitors.Count; i++)
                {
                    if (_monitors[i].Id == monitorId)
                    {
                        _monitors[i].Brightness = percent;
                        _pendingWrites[monitorId] = percent;
                        break;
                    }
                }
            }
            _writeSignal.Set();
            var handler = BrightnessChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void SetAllBrightness(int percent)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;

            lock (_lock)
            {
                for (int i = 0; i < _monitors.Count; i++)
                {
                    _monitors[i].Brightness = percent;
                    _pendingWrites[_monitors[i].Id] = percent;
                }
            }
            _writeSignal.Set();
            var handler = BrightnessChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void AdjustAllBrightness(int delta)
        {
            lock (_lock)
            {
                for (int i = 0; i < _monitors.Count; i++)
                {
                    int next = _monitors[i].Brightness + delta;
                    if (next < 0) next = 0;
                    if (next > 100) next = 100;
                    _monitors[i].Brightness = next;
                    _pendingWrites[_monitors[i].Id] = next;
                }
            }
            _writeSignal.Set();
            var handler = BrightnessChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void TurnOffMonitor(string monitorId)
        {
            MonitorItem target = null;
            lock (_lock)
            {
                for (int i = 0; i < _monitors.Count; i++)
                {
                    if (_monitors[i].Id == monitorId)
                    {
                        target = _monitors[i];
                        break;
                    }
                }
            }
            if (target == null) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                if (target.IsWmi)
                {
                    FlyoutForm.TurnOffDisplays();
                }
                else
                {
                    // VCP 0xD6: Power Mode (4 = Off, 5 = Power off)
                    if (!SetVCPFeature(target.PhysicalHandle, 0xD6, 4))
                    {
                        SetVCPFeature(target.PhysicalHandle, 0xD6, 5);
                    }
                }
            });
        }

        private void WriteWorkerLoop()
        {
            while (!_disposed)
            {
                _writeSignal.WaitOne(500);
                if (_disposed) break;

                // Coalesce rapid slider drags
                Thread.Sleep(25);

                List<KeyValuePair<MonitorItem, int>> batch = new List<KeyValuePair<MonitorItem, int>>();
                lock (_lock)
                {
                    if (_pendingWrites.Count == 0) continue;
                    foreach (var kvp in _pendingWrites)
                    {
                        for (int i = 0; i < _monitors.Count; i++)
                        {
                            if (_monitors[i].Id == kvp.Key)
                            {
                                batch.Add(new KeyValuePair<MonitorItem, int>(_monitors[i], kvp.Value));
                                break;
                            }
                        }
                    }
                    _pendingWrites.Clear();
                }

                for (int i = 0; i < batch.Count; i++)
                {
                    if (_disposed) break;
                    ApplyBrightnessToHardware(batch[i].Key, batch[i].Value);
                }
            }
        }

        private void ApplyBrightnessToHardware(MonitorItem item, int percent)
        {
            if (item.IsWmi)
            {
                try
                {
                    using (var searcher = new ManagementObjectSearcher("root\\wmi", "SELECT * FROM WmiMonitorBrightnessMethods"))
                    {
                        foreach (ManagementObject obj in searcher.Get())
                        {
                            using (obj)
                            {
                                string inst = Convert.ToString(obj["InstanceName"]);
                                if (string.Equals(inst, item.WmiInstanceName, StringComparison.OrdinalIgnoreCase))
                                {
                                    obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)percent });
                                    break;
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
            }
            else
            {
                uint min = (uint)item.MinRaw;
                uint max = (uint)item.MaxRaw;
                if (max <= min) max = 100;
                uint raw = min + (uint)Math.Round((max - min) * (percent / 100.0));
                if (!SetMonitorBrightness(item.PhysicalHandle, raw))
                {
                    SetVCPFeature(item.PhysicalHandle, 0x10, raw);
                }
            }
        }

        private void DiscoverWmiMonitors(List<MonitorItem> output)
        {
            using (var searcher = new ManagementObjectSearcher("root\\wmi", "SELECT * FROM WmiMonitorBrightness"))
            {
                int idx = 1;
                foreach (ManagementObject obj in searcher.Get())
                {
                    using (obj)
                    {
                        bool active = true;
                        try { active = Convert.ToBoolean(obj["Active"]); } catch { }
                        if (!active) continue;

                        string inst = Convert.ToString(obj["InstanceName"]);
                        int current = Convert.ToInt32(obj["CurrentBrightness"]);
                        output.Add(new MonitorItem
                        {
                            Id = "WMI:" + inst,
                            Name = idx == 1 ? "Built-in Display" : ("Built-in Display " + idx),
                            Brightness = Math.Max(0, Math.Min(100, current)),
                            MinRaw = 0,
                            MaxRaw = 100,
                            IsWmi = true,
                            WmiInstanceName = inst,
                            SourceTag = "WMI"
                        });
                        idx++;
                    }
                }
            }
        }

        private void DiscoverDdcMonitors(List<MonitorItem> output, List<PHYSICAL_MONITOR> ownedHandles)
        {
            Dictionary<string, string> edidNames = LoadEdidMonitorNames();
            int monitorIndex = 1;
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData)
            {
                string deviceId;
                string deviceName = GetDeviceFriendlyName(hMonitor, out deviceId);
                string edidName = MatchEdidName(deviceId, edidNames);
                uint count = 0;
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out count) || count == 0)
                {
                    return true;
                }

                PHYSICAL_MONITOR[] pMonitors = new PHYSICAL_MONITOR[count];
                if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, pMonitors))
                {
                    return true;
                }

                for (int i = 0; i < pMonitors.Length; i++)
                {
                    PHYSICAL_MONITOR pm = pMonitors[i];
                    uint min = 0, cur = 0, max = 100;
                    bool supported = GetMonitorBrightness(pm.hPhysicalMonitor, out min, out cur, out max);

                    if (!supported)
                    {
                        uint vcpType = 0;
                        supported = GetVCPFeatureAndVCPFeatureReply(pm.hPhysicalMonitor, 0x10, out vcpType, out cur, out max);
                        min = 0;
                    }

                    if (supported && max > min)
                    {
                        int pct = (int)Math.Round(((double)(cur - min) / (max - min)) * 100.0);
                        pct = Math.Max(0, Math.Min(100, pct));

                        string pmDesc = (pm.szPhysicalMonitorDescription ?? "").Trim();
                        string friendly = ChooseBestName(edidName, deviceName, pmDesc, monitorIndex);

                        ownedHandles.Add(pm);
                        output.Add(new MonitorItem
                        {
                            Id = "DDC:" + monitorIndex + ":" + friendly,
                            Name = friendly,
                            Brightness = pct,
                            MinRaw = (int)min,
                            MaxRaw = (int)max,
                            IsWmi = false,
                            PhysicalHandle = pm.hPhysicalMonitor,
                            SourceTag = "DDC/CI"
                        });
                        monitorIndex++;
                    }
                    else
                    {
                        DestroyPhysicalMonitor(pm.hPhysicalMonitor);
                    }
                }
                return true;
            }, IntPtr.Zero);
        }

        private static string ChooseBestName(string edidName, string deviceName, string pmDesc, int index)
        {
            if (!string.IsNullOrEmpty(edidName))
            {
                return edidName;
            }
            if (!string.IsNullOrEmpty(deviceName) &&
                !deviceName.Equals("Generic PnP Monitor", StringComparison.OrdinalIgnoreCase))
            {
                return deviceName;
            }
            if (!string.IsNullOrEmpty(pmDesc) &&
                !pmDesc.Equals("Generic PnP Monitor", StringComparison.OrdinalIgnoreCase))
            {
                return pmDesc;
            }
            return "External Monitor " + index;
        }

        private static string GetDeviceFriendlyName(IntPtr hMonitor, out string deviceId)
        {
            deviceId = string.Empty;
            MONITORINFOEX mi = new MONITORINFOEX();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
            if (!GetMonitorInfo(hMonitor, ref mi))
            {
                return string.Empty;
            }

            DISPLAY_DEVICE dd = new DISPLAY_DEVICE();
            dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            if (EnumDisplayDevices(mi.szDevice, 0, ref dd, 0))
            {
                deviceId = (dd.DeviceID ?? "").Trim();
                return (dd.DeviceString ?? "").Trim();
            }
            return string.Empty;
        }

        private static Dictionary<string, string> LoadEdidMonitorNames()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\wmi", "SELECT InstanceName, UserFriendlyName FROM WmiMonitorID"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        using (obj)
                        {
                            string inst = Convert.ToString(obj["InstanceName"]);
                            ushort[] arr = obj["UserFriendlyName"] as ushort[];
                            if (string.IsNullOrEmpty(inst) || arr == null) continue;

                            var chars = new List<char>();
                            for (int i = 0; i < arr.Length; i++)
                            {
                                if (arr[i] == 0) break;
                                chars.Add((char)arr[i]);
                            }
                            string name = new string(chars.ToArray()).Trim();
                            if (string.IsNullOrEmpty(name)) continue;

                            // InstanceName is like DISPLAY\DELA123\5&...
                            string[] parts = inst.Split('\\');
                            if (parts.Length >= 2 && !string.IsNullOrEmpty(parts[1]))
                            {
                                map[parts[1]] = name;
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return map;
        }

        private static string MatchEdidName(string deviceId, Dictionary<string, string> edidNames)
        {
            if (string.IsNullOrEmpty(deviceId) || edidNames.Count == 0) return string.Empty;
            // DeviceID is like MONITOR\DELA123\{4d36e96e-...}\0001
            string[] parts = deviceId.Split('\\');
            if (parts.Length >= 2)
            {
                string name;
                if (edidNames.TryGetValue(parts[1], out name))
                {
                    return name;
                }
            }
            return string.Empty;
        }

        private void ReleaseOwnedHandlesLocked()
        {
            if (_ownedHandles.Count > 0)
            {
                try
                {
                    DestroyPhysicalMonitors((uint)_ownedHandles.Count, _ownedHandles.ToArray());
                }
                catch
                {
                }
                _ownedHandles.Clear();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _writeSignal.Set();
            try { _workerThread.Join(500); } catch { }
            lock (_lock)
            {
                ReleaseOwnedHandlesLocked();
            }
            _writeSignal.Dispose();
        }

        #region Win32 P/Invoke

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;
            public uint StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool DestroyPhysicalMonitor(IntPtr hMonitor);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, [In] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte bVCPCode, out uint pvct, out uint pdwCurrentValue, out uint pdwMaximumValue);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool SetVCPFeature(IntPtr hMonitor, byte bVCPCode, uint dwNewValue);

        #endregion
    }
}
