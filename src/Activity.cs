using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace SecondDim
{
    internal sealed class ActivityWatcher
    {
        public int LastCursorX;
        public int LastCursorY;

        public bool CursorOnAny(IList<MonitorInfo> monitors)
        {
            Native.POINT pt;
            if (!Native.GetCursorPos(out pt)) return false;
            LastCursorX = pt.X;
            LastCursorY = pt.Y;
            IntPtr hMon = Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST);
            return IsMonitor(hMon, monitors);
        }

        public bool ForegroundOnAny(IList<MonitorInfo> monitors)
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            IntPtr hMon = Native.MonitorFromWindow(fg, Native.MONITOR_DEFAULTTONEAREST);
            return IsMonitor(hMon, monitors);
        }

        static bool IsMonitor(IntPtr hMon, IList<MonitorInfo> monitors)
        {
            if (hMon == IntPtr.Zero || monitors == null || monitors.Count == 0) return false;
            Native.MONITORINFOEX mi = new Native.MONITORINFOEX();
            mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX));
            if (!Native.GetMonitorInfo(hMon, ref mi)) return false;
            for (int i = 0; i < monitors.Count; i++)
            {
                MonitorInfo m = monitors[i];
                if (m != null && string.Equals(mi.szDevice, m.DeviceName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static bool IsChosen(string deviceName, IList<MonitorInfo> chosen)
        {
            if (chosen == null) return false;
            for (int i = 0; i < chosen.Count; i++)
            {
                MonitorInfo m = chosen[i];
                if (m != null && string.Equals(deviceName, m.DeviceName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // Ищет полноэкранное окно на любом мониторе вне выбранного списка.
        // Окно должно занимать не меньше 99% монитора по ширине и высоте.
        public bool HasFullscreenOutside(IList<MonitorInfo> chosen)
        {
            bool found = false;

            Native.EnumWindowsProc cb = delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (found) return false;
                if (!Native.IsWindowVisible(hWnd)) return true;
                if (Native.IsIconic(hWnd)) return true;
                if ((Native.GetWindowLong(hWnd, Native.GWL_EXSTYLE) & Native.WS_EX_TOOLWINDOW) != 0) return true;
                if (IsCloaked(hWnd)) return true;

                string cls = ClassOf(hWnd);
                if (IsShellClass(cls)) return true;

                if (Native.IsZoomed(hWnd)) return true;
                if ((Native.GetWindowLong(hWnd, Native.GWL_STYLE) & Native.WS_MAXIMIZE) != 0) return true;

                IntPtr hMon = Native.MonitorFromWindow(hWnd, Native.MONITOR_DEFAULTTONEAREST);
                if (hMon == IntPtr.Zero) return true;

                Native.MONITORINFOEX mi = new Native.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX));
                if (!Native.GetMonitorInfo(hMon, ref mi)) return true;
                if (IsChosen(mi.szDevice, chosen)) return true;

                Native.RECT r;
                if (!GetBounds(hWnd, out r)) return true;

                if (!CoversMonitor(r, mi.rcMonitor)) return true;

                found = true;
                return false;
            };

            Native.EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return found;
        }

        internal static bool CoversMonitor(Native.RECT window, Native.RECT monitor)
        {
            int mw = monitor.Right - monitor.Left;
            int mh = monitor.Bottom - monitor.Top;
            if (mw <= 0 || mh <= 0) return false;

            // Края окна могут быть вложены в монитор не больше чем на 1%.
            // Порог исключает окна, развёрнутые на рабочий стол без панели задач.
            int toleranceX = (int)Math.Floor(mw * 0.01);
            int toleranceY = (int)Math.Floor(mh * 0.01);
            if (window.Left > monitor.Left + toleranceX || window.Top > monitor.Top + toleranceY ||
                window.Right < monitor.Right - toleranceX || window.Bottom < monitor.Bottom - toleranceY) return false;

            double cw = window.Right - window.Left;
            double ch = window.Bottom - window.Top;
            return cw * 100.0 >= mw * 99.0 && ch * 100.0 >= mh * 99.0;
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
