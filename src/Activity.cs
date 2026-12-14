using System;
using System.Runtime.InteropServices;
using System.Text;

namespace SecondDim
{
    internal sealed class ActivityWatcher
    {
        public int LastCursorX;
        public int LastCursorY;

        public bool CursorOn(MonitorInfo m)
        {
            Native.POINT pt;
            if (!Native.GetCursorPos(out pt)) return false;
            LastCursorX = pt.X;
            LastCursorY = pt.Y;
            IntPtr hMon = Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST);
            return IsMonitor(hMon, m.DeviceName);
        }

        public bool ForegroundOn(MonitorInfo m)
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            IntPtr hMon = Native.MonitorFromWindow(fg, Native.MONITOR_DEFAULTTONEAREST);
            return IsMonitor(hMon, m.DeviceName);
        }

        static bool IsMonitor(IntPtr hMon, string deviceName)
        {
            if (hMon == IntPtr.Zero) return false;
            Native.MONITORINFOEX mi = new Native.MONITORINFOEX();
            mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX));
            if (!Native.GetMonitorInfo(hMon, ref mi)) return false;
            return string.Equals(mi.szDevice, deviceName, StringComparison.OrdinalIgnoreCase);
        }

        // Ищет полноэкранное окно на любом мониторе, кроме выбранного.
        public bool HasFullscreenOutside(MonitorInfo chosen)
        {
            bool found = false;
            string chosenDevice = chosen == null ? "" : chosen.DeviceName;

            Native.EnumWindowsProc cb = delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (found) return false;
                if (!Native.IsWindowVisible(hWnd)) return true;
                if (Native.IsIconic(hWnd)) return true;
                if ((Native.GetWindowLong(hWnd, Native.GWL_EXSTYLE) & Native.WS_EX_TOOLWINDOW) != 0) return true;
                if (IsCloaked(hWnd)) return true;

                string cls = ClassOf(hWnd);
                if (IsShellClass(cls)) return true;

                if ((Native.GetWindowLong(hWnd, Native.GWL_STYLE) & Native.WS_MAXIMIZE) != 0) return true;

                IntPtr hMon = Native.MonitorFromWindow(hWnd, Native.MONITOR_DEFAULTTONEAREST);
                if (hMon == IntPtr.Zero) return true;

                Native.MONITORINFOEX mi = new Native.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX));
                if (!Native.GetMonitorInfo(hMon, ref mi)) return true;
                if (string.Equals(mi.szDevice, chosenDevice, StringComparison.OrdinalIgnoreCase)) return true;

                Native.RECT r;
                if (!GetBounds(hWnd, out r)) return true;

                if (r.Left > mi.rcMonitor.Left || r.Top > mi.rcMonitor.Top ||
                    r.Right < mi.rcMonitor.Right || r.Bottom < mi.rcMonitor.Bottom) return true;

                int mw = mi.rcMonitor.Right - mi.rcMonitor.Left;
                int mh = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
                if (mw <= 0 || mh <= 0) return true;

                double cw = r.Right - r.Left;
                double ch = r.Bottom - r.Top;
                if (cw < mw * 0.95 || ch < mh * 0.95) return true;

                found = true;
                return false;
            };

            Native.EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return found;
        }

        static bool GetBounds(IntPtr hWnd, out Native.RECT r)
        {
            // DWM учитывает невидимые рамки. Если он недоступен, берём обычные границы окна.
            if (Native.DwmGetFrameBounds(hWnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(Native.RECT))) == 0 &&
                r.Right > r.Left && r.Bottom > r.Top)
            {
                return true;
            }
            if (Native.GetWindowRect(hWnd, out r) && r.Right > r.Left && r.Bottom > r.Top) return true;
            return false;
        }

        static bool IsCloaked(IntPtr hWnd)
        {
            int cloaked;
            if (Native.DwmGetInt(hWnd, Native.DWMWA_CLOAKED, out cloaked, sizeof(int)) != 0) return false;
            return cloaked != 0;
        }

        static string ClassOf(IntPtr hWnd)
        {
            StringBuilder sb = new StringBuilder(256);
            Native.GetClassName(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        static bool IsShellClass(string cls)
        {
            switch (cls)
            {
                case "Progman":
                case "WorkerW":
                case "Shell_TrayWnd":
                case "Shell_SecondaryTrayWnd":
                case "Windows.UI.Core.CoreWindow":
                case "MultitaskingViewFrame":
                case "ForegroundStaging":
                case "XamlExplorerHostIslandWindow":
                    return true;
            }
            return false;
        }
    }
}
