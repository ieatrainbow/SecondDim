using System;
using System.Collections.Generic;
using System.Threading;

namespace SecondDim
{
    internal sealed class Engine : IDisposable
    {
        readonly Settings settings;
        readonly ActivityWatcher watcher = new ActivityWatcher();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

        MonitorInfo monitor;
        Brightness brightness;

        volatile bool dimmed;
        volatile bool paused;
        volatile bool disposed;
        int busy;

        int lastX;
        int lastY;
        bool hasCursor;
        DateTime lastActivity = DateTime.Now;
        int lastBrightness = -1;

        public event EventHandler Changed;
        public event EventHandler<string> Error;

        public Engine(Settings settings)
        {
            this.settings = settings;
            timer.Interval = 500;
            timer.Tick += new EventHandler(Tick);
        }

        public MonitorInfo Monitor
        {
            get { return monitor; }
        }

        public int LastBrightness
        {
            get { return lastBrightness; }
        }

        public bool HasMonitor
        {
            get { return monitor != null && brightness != null; }
        }

        public bool Dimmed
        {
            get { return dimmed; }
        }

        public bool Paused
        {
            get { return paused; }
            set
            {
                paused = value;
                lastActivity = DateTime.Now;
                OnChanged();
            }
        }

        public void Start()
        {
            Resolve();
            timer.Start();
            ThreadPool.QueueUserWorkItem(delegate { StartupRead(); });
        }

        public void Resolve()
        {
            List<MonitorInfo> list = MonitorList.Enumerate();
            MonitorInfo found = null;
            for (int i = 0; i < list.Count; i++)
            {
                if (settings.MonitorDeviceId.Length > 0 &&
                    string.Equals(list[i].DeviceId, settings.MonitorDeviceId, StringComparison.OrdinalIgnoreCase))
                {
                    found = list[i];
                    break;
                }
            }

            if (found == null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (!list[i].IsPrimary)
                    {
                        found = list[i];
                        break;
                    }
                }
            }

            if (found == null && list.Count > 0) found = list[0];

            monitor = found;
            brightness = found == null ? null : new Brightness(found.DeviceId, found.HardwareId, found.IsPrimary);
            lastActivity = DateTime.Now;
            hasCursor = false;
            if (found == null) Log.Write("monitor: none");
            else Log.Write("monitor: " + found.HardwareId + " " + found.DeviceName + " " + found.PhysicalWidth + "x" + found.PhysicalHeight);
            OnChanged();
        }

        public int ReadBrightness()
        {
            if (brightness == null) return -1;
            int value = brightness.GetPercent();
            if (value >= 0) lastBrightness = value;
            OnChanged();
            return value;
        }

        void StartupRead()
        {
            if (brightness == null) return;
            int current = brightness.GetPercent();
            if (current < 0)
            {
                RaiseError("error.ddc");
                return;
            }

            if (current <= settings.DimPercent + 2)
            {
                brightness.SetPercent(settings.BasePercent, 800);
                current = settings.BasePercent;
                Log.Write("startup restore " + current + "%");
            }
            else if (current != settings.BasePercent)
            {
                settings.BasePercent = current;
                settings.Save();
            }

            lastBrightness = current;
            Log.Write("startup brightness " + current + "%");
            OnChanged();
        }

        void Tick(object sender, EventArgs e)
        {
            if (disposed || monitor == null || brightness == null) return;
            if (busy != 0) return;

            bool foregroundOn = watcher.ForegroundOn(monitor);
            bool cursorOn = watcher.CursorOn(monitor);
            bool activity = false;

            if (cursorOn)
            {
                if (hasCursor && (watcher.LastCursorX != lastX || watcher.LastCursorY != lastY)) activity = true;
                lastX = watcher.LastCursorX;
                lastY = watcher.LastCursorY;
                hasCursor = true;
            }
            else
            {
                hasCursor = false;
            }

            if (foregroundOn) activity = true;
            if (activity) lastActivity = DateTime.Now;

            bool shouldDim = !paused
                && !foregroundOn
                && (DateTime.Now - lastActivity).TotalSeconds >= settings.IdleSeconds
                && watcher.HasFullscreenOutside(monitor);

            if (shouldDim && !dimmed) BeginTransition(true);
            else if (!shouldDim && dimmed) BeginTransition(false);
        }

        void BeginTransition(bool dim)
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;

            dimmed = dim;
            int target = dim ? settings.DimPercent : settings.BasePercent;
            if (dim && target >= settings.BasePercent) target = Math.Max(0, settings.BasePercent - 1);

            OnChanged();

            int value = target;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                try
                {
                    ok = brightness.SetPercent(value, settings.RampMs);
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }

                if (!ok)
                {
                    dimmed = false;
                    RaiseError("error.ddc");
                }
                else
                {
                    lastBrightness = value;
                    Log.Write(dim ? "dim " + value + "%" : "restore " + value + "%");
                }

                Interlocked.Exchange(ref busy, 0);
                OnChanged();
            });
        }

        public void TestDim()
        {
            if (monitor == null || brightness == null) return;
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    brightness.SetPercent(settings.DimPercent, settings.RampMs);
                    Thread.Sleep(2500);
                    brightness.SetPercent(settings.BasePercent, settings.RampMs);
                    lastBrightness = settings.BasePercent;
                    dimmed = false;
                    lastActivity = DateTime.Now;
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }
                finally
                {
                    Interlocked.Exchange(ref busy, 0);
                    OnChanged();
                }
            });
        }

        public void SetBrightnessNow(int percent)
        {
            if (brightness == null) return;
            int value = percent;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (brightness.SetPercent(value, 0)) lastBrightness = value;
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }
                OnChanged();
            });
        }

        void OnChanged()
        {
            EventHandler handler = Changed;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        void RaiseError(string key)
        {
            Log.Write("error " + key);
            EventHandler<string> handler = Error;
            if (handler != null) handler(this, key);
        }

        public void Dispose()
        {
            disposed = true;
            timer.Stop();
            timer.Dispose();
            if (brightness != null && dimmed)
            {
                try
                {
                    brightness.SetPercent(settings.BasePercent, 500);
                    Log.Write("exit restore " + settings.BasePercent + "%");
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }
            }
        }
    }
}
