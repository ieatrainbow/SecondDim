using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace SecondDim
{
    internal sealed class MonitorInfo
    {
        public string DeviceName = "";
        public string DeviceId = "";
        public string HardwareId = "";
        public bool IsPrimary;
        public Rectangle Bounds;
        public int PhysicalWidth;
        public int PhysicalHeight;

        // Устойчивый ключ для настроек. DeviceName нужен, если Windows
        // не вернула DeviceID для монитора.
        public string Key
        {
            get { return DeviceId.Length > 0 ? DeviceId : DeviceName; }
        }
    }

    internal static class MonitorList
    {
        public static List<MonitorInfo> Enumerate()
        {
            List<MonitorInfo> list = new List<MonitorInfo>();
            Native.MonitorEnumProc cb = delegate(IntPtr hMon, IntPtr hdc, IntPtr rect, IntPtr data)
            {
                Native.MONITORINFOEX mi = new Native.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX));
                if (!Native.GetMonitorInfo(hMon, ref mi)) return true;

                Native.DISPLAY_DEVICE dd = new Native.DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                string id = "";
                if (Native.EnumDisplayDevices(mi.szDevice, 0, ref dd, 0)) id = dd.DeviceID ?? "";

                MonitorInfo info = new MonitorInfo();
                info.DeviceName = mi.szDevice;
                info.DeviceId = id;
                info.HardwareId = ParseHardwareId(id);
                info.IsPrimary = (mi.dwFlags & Native.MONITORINFOF_PRIMARY) != 0;
                info.Bounds = Rectangle.FromLTRB(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right, mi.rcMonitor.Bottom);
                info.PhysicalWidth = info.Bounds.Width;
                info.PhysicalHeight = info.Bounds.Height;

                Native.DEVMODE dm = new Native.DEVMODE();
                dm.dmSize = (short)Marshal.SizeOf(typeof(Native.DEVMODE));
                if (Native.EnumDisplaySettings(mi.szDevice, Native.ENUM_CURRENT_SETTINGS, ref dm))
                {
                    if (dm.dmPelsWidth > 0) info.PhysicalWidth = dm.dmPelsWidth;
                    if (dm.dmPelsHeight > 0) info.PhysicalHeight = dm.dmPelsHeight;
                }

                list.Add(info);
                return true;
            };
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return list;
        }

        internal static string ParseHardwareId(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return "";
            string[] parts = deviceId.Split('\\');
            if (parts.Length >= 2) return parts[1];
            return "";
        }

        public static IntPtr FindHandle(string deviceId, string hardwareId, string deviceName, bool primary)
        {
            IntPtr found = IntPtr.Zero;
            string wantId = deviceId ?? "";
            string wantHw = hardwareId ?? "";
            string wantName = deviceName ?? "";

            Native.MonitorEnumProc cb = delegate(IntPtr hMon, IntPtr hdc, IntPtr rect, IntPtr data)
            {
                Native.MONITORINFOEX mi = new Native.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX));
                if (!Native.GetMonitorInfo(hMon, ref mi)) return true;

                Native.DISPLAY_DEVICE dd = new Native.DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                string id = "";
                if (Native.EnumDisplayDevices(mi.szDevice, 0, ref dd, 0)) id = dd.DeviceID ?? "";

                bool match = false;
                if (wantId.Length > 0 && string.Equals(id, wantId, StringComparison.OrdinalIgnoreCase)) match = true;
                if (!match && wantHw.Length > 0 &&
                    string.Equals(ParseHardwareId(id), wantHw, StringComparison.OrdinalIgnoreCase)) match = true;
                if (!match && wantId.Length == 0 && wantHw.Length == 0 && wantName.Length > 0 &&
                    string.Equals(mi.szDevice, wantName, StringComparison.OrdinalIgnoreCase)) match = true;
                if (!match && wantId.Length == 0 && wantHw.Length == 0 && wantName.Length == 0)
                {
                    bool isPrimary = (mi.dwFlags & Native.MONITORINFOF_PRIMARY) != 0;
                    match = isPrimary == primary;
                }

                if (match)
                {
                    found = hMon;
                    return false;
                }
                return true;
            };
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return found;
        }
    }

    // Выбирает мониторы для настроек. Если сохранённый ключ не найден,
    // другой монитор не подставляется: пользователь должен выбрать его сам.
    // null означает первый запуск без сохранённого выбора.
    internal static class MonitorPicker
    {
        public static List<MonitorInfo> PickMany(List<MonitorInfo> list, string[] savedKeys)
        {
            List<MonitorInfo> result = new List<MonitorInfo>();
            if (list == null) return result;

            if (savedKeys == null)
            {
                if (list.Count == 0) return result;
                for (int i = 0; i < list.Count; i++)
                {
                    if (!list[i].IsPrimary)
                    {
                        result.Add(list[i]);
                        return result;
                    }
                }
                result.Add(list[0]);
                return result;
            }

            for (int i = 0; i < list.Count; i++)
            {
                MonitorInfo info = list[i];
                for (int j = 0; j < savedKeys.Length; j++)
                {
                    string key = savedKeys[j];
                    if (string.IsNullOrEmpty(key)) continue;
                    if (string.Equals(info.DeviceId, key, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(info.DeviceName, key, StringComparison.OrdinalIgnoreCase))
                    {
                        result.Add(info);
                        break;
                    }
                }
            }
            return result;
        }

        public static bool Matches(MonitorInfo info, string key)
        {
            if (info == null || string.IsNullOrEmpty(key)) return false;
            return string.Equals(info.DeviceId, key, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(info.DeviceName, key, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class Brightness
    {
        // DDC/CI передаёт значения VCP как 16-битные числа. Значение
        // 0xFFFFFFFF и другие большие числа означают ошибку, а не шкалу.
        internal const uint MaximumVcpValue = 0xFFFF;

        readonly string deviceId;
        readonly string hardwareId;
        readonly string deviceName;
        readonly bool primary;
        uint lastMaximum;

        public Brightness(string deviceId, string hardwareId, string deviceName, bool primary, uint maximum)
        {
            this.deviceId = deviceId;
            this.hardwareId = hardwareId;
            this.deviceName = deviceName;
            this.primary = primary;
            if (maximum > 0 && maximum <= MaximumVcpValue) lastMaximum = maximum;
        }

        public uint Maximum
        {
            get { return lastMaximum; }
        }

        Native.PHYSICAL_MONITOR[] Open(out uint count)
        {
            count = 0;
            IntPtr hMon = MonitorList.FindHandle(deviceId, hardwareId, deviceName, primary);
            if (hMon == IntPtr.Zero) return null;
            uint n;
            if (!Native.GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out n) || n == 0) return null;
            Native.PHYSICAL_MONITOR[] arr = new Native.PHYSICAL_MONITOR[n];
            if (!Native.GetPhysicalMonitorsFromHMONITOR(hMon, n, arr)) return null;
            count = n;
            return arr;
        }

        static void Close(Native.PHYSICAL_MONITOR[] arr, uint count)
        {
            if (arr != null && count > 0) Native.DestroyPhysicalMonitors(count, arr);
        }

        bool ReadRaw(Native.PHYSICAL_MONITOR[] arr, out uint current, out uint maximum)
        {
            current = 0;
            maximum = 0;
            // DDC/CI иногда не отвечает с первого раза. Три попытки по 80 мс.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint type, cur, max;
                if (Native.GetVCPFeatureAndVCPFeatureReply(arr[0].hPhysicalMonitor, Native.VCP_BRIGHTNESS, out type, out cur, out max) &&
                    ValidReading(cur, max))
                {
                    current = cur;
                    maximum = max;
                    lastMaximum = max;
                    return true;
                }
                System.Threading.Thread.Sleep(80);
            }
            return false;
        }

        internal static bool ValidReading(uint current, uint maximum)
        {
            return maximum > 0 && maximum <= MaximumVcpValue && current <= maximum;
        }

        public int GetPercent()
        {
            uint count;
            Native.PHYSICAL_MONITOR[] arr = Open(out count);
            if (arr == null) return -1;
            try
            {
                uint cur, max;
                if (!ReadRaw(arr, out cur, out max)) return -1;
                return (int)Math.Round(100.0 * cur / max);
            }
            finally
            {
                Close(arr, count);
            }
        }

        public bool SetPercent(int percent, int rampMs)
        {
            return SetPercent(percent, rampMs, null);
        }

        public bool SetPercent(int percent, int rampMs, Func<bool> abort)
        {
            if (abort != null && abort()) return false;
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;

            uint count;
            Native.PHYSICAL_MONITOR[] arr = Open(out count);
            if (arr == null) return false;
            try
            {
                if (abort != null && abort()) return false;
                uint cur, max;
                bool known = ReadRaw(arr, out cur, out max);
                if (!known)
                {
                    // Некоторые мониторы не отдают текущую яркость, но принимают запись.
                    // Используем последнюю известную или сохранённую шкалу,
                    // иначе распространённую шкалу 0–100. Шкала может отличаться
                    // от фактической, поэтому она сохраняется между запусками.
                    max = lastMaximum > 0 ? lastMaximum : 100;
                    cur = 0;
                    Log.Write("ddc read failed, direct write " + percent + "%");
                }

                if (rampMs <= 0 || !known)
                {
                    if (abort != null && abort()) return false;
                    return WriteRaw(arr, ToRaw(percent, max));
                }

                int from = (int)Math.Round(100.0 * cur / max);
                if (from == percent)
                {
                    if (abort != null && abort()) return false;
                    return WriteRaw(arr, ToRaw(percent, max));
                }

                // Шаг не чаще 40 мс, от 4 до 40 шагов на переход.
                int steps = RampSteps(rampMs);
                System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 1; i <= steps; i++)
                {
                    if (abort != null && abort()) return false;
                    int value = (int)Math.Round(from + (percent - from) * (double)i / steps);
                    if (!WriteRaw(arr, ToRaw(value, max))) return false;
                    int dueMs = (int)Math.Round((double)rampMs * i / steps);
                    int remain = dueMs - (int)sw.ElapsedMilliseconds;
                    if (remain > 0) System.Threading.Thread.Sleep(remain);
                }
                return true;
            }
            finally
            {
                Close(arr, count);
            }
        }

        static bool WriteRaw(Native.PHYSICAL_MONITOR[] arr, uint value)
        {
            return Native.SetVCPFeature(arr[0].hPhysicalMonitor, Native.VCP_BRIGHTNESS, value);
        }

        internal static int RampSteps(int rampMs)
        {
            // Не меньше 4 шагов. Для перехода от 160 мс шаг не чаще 40 мс.
            return Math.Max(4, Math.Min(40, rampMs / 40));
        }

        internal static uint ToRaw(int percent, uint maximum)
        {
            return (uint)Math.Round(maximum * (double)percent / 100.0);
        }
    }
}
