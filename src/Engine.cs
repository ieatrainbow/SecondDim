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
        volatile bool testActive;
        volatile string lastError;
        int busy;

        int lastX;
        int lastY;
        bool hasCursor;
        DateTime lastActivity = DateTime.Now;
        volatile int lastBrightness = -1;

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

        public bool Busy
        {
            get { return busy != 0; }
        }

        public string LastError
        {
            get { return lastError; }
        }

        public void Start()
        {
            Resolve();
            timer.Start();
            // Пока идёт начальное чтение, тест и смена монитора должны ждать.
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate { StartupRead(); });
        }

        public void Resolve()
        {
            if (busy != 0) return;

            if (dimmed && brightness != null)
            {
                try
                {
                    if (brightness.SetPercent(settings.BasePercent, 500))
                    {
                        ClearError();
                        Log.Write("monitor switch restore " + settings.BasePercent + "%");
                    }
                    else
                    {
                        Log.Write("monitor switch restore failed");
                    }
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }
            }

            dimmed = false;
            lastBrightness = -1;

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
            lastX = 0;
            lastY = 0;
            if (found == null) Log.Write("monitor: none");
            else Log.Write("monitor: " + found.HardwareId + " " + found.DeviceName + " " + found.PhysicalWidth + "x" + found.PhysicalHeight);
            OnChanged();
        }

        public int ReadBrightness()
        {
            if (brightness == null) return -1;
            int value = brightness.GetPercent();
            if (value >= 0)
            {
                lastBrightness = value;
                ClearError();
            }
            else
            {
                lastBrightness = -1;
                RaiseError("error.ddc");
            }
            OnChanged();
            return value;
        }

        void StartupRead()
        {
            int baseRevision = settings.BaseRevision;
            try
            {
                if (disposed) return;
                Brightness target = brightness;
                if (target == null) return;
                int current = target.GetPercent();
                if (current < 0)
                {
                    RaiseError("error.ddc");
                    return;
                }
                ClearError();
                if (disposed) return;

                if (current <= settings.DimPercent + 2)
                {
                    int restore = settings.BasePercent;
                    if (!target.SetPercent(restore, 800, IsExiting))
                    {
                        if (!disposed) RaiseError("error.ddc");
                        return;
                    }
                    current = restore;
                    Log.Write("startup restore " + current + "%");
                }
                else if (current != settings.BasePercent)
                {
                    if (disposed) return;
                    if (settings.BaseRevision == baseRevision)
                    {
                        settings.BasePercent = current;
                        settings.Save();
                    }
                    else
                    {
                        Log.Write("startup keep user base " + settings.BasePercent + "%");
                    }
                }

                if (disposed) return;
                lastBrightness = current;
                Log.Write("startup brightness " + current + "%");
            }
            finally
            {
                Interlocked.Exchange(ref busy, 0);
                if (!disposed) OnChanged();
            }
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
            Brightness targetBrightness = brightness;
            if (targetBrightness == null) return;
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;

            dimmed = dim;
            int target = dim ? settings.DimPercent : settings.BasePercent;
            if (dim && target >= settings.BasePercent) target = Math.Max(0, settings.BasePercent - 1);
            int rampMs = settings.RampMs;

            OnChanged();

            int value = target;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                try
                {
                    ok = targetBrightness.SetPercent(value, rampMs, IsExiting);
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }

                if (!ok)
                {
                    if (!disposed)
                    {
                        dimmed = false;
                        RaiseError("error.ddc");
                    }
                }
                else
                {
                    lastBrightness = value;
                    ClearError();
                    Log.Write(dim ? "dim " + value + "%" : "restore " + value + "%");
                }

                Interlocked.Exchange(ref busy, 0);
                if (!disposed) OnChanged();
            });
        }

        public void TestDim()
        {
            Brightness target = brightness;
            if (monitor == null || target == null) return;
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;

            testActive = true;
            int dimPercent = settings.DimPercent;
            int basePercent = settings.BasePercent;
            int rampMs = settings.RampMs;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (!target.SetPercent(dimPercent, rampMs, IsExiting))
                    {
                        if (!disposed) RaiseError("error.ddc");
                        return;
                    }

                    dimmed = true;
                    lastBrightness = dimPercent;
                    ClearError();
                    if (!disposed) OnChanged();

                    for (int waited = 0; waited < 2500; waited += 50)
                    {
                        if (disposed) return;
                        Thread.Sleep(50);
                    }
                    if (disposed) return;

                    if (target.SetPercent(basePercent, rampMs, IsExiting))
                    {
                        lastBrightness = basePercent;
                        dimmed = false;
                        lastActivity = DateTime.Now;
                        ClearError();
                    }
                    else if (!disposed)
                    {
                        dimmed = false;
                        RaiseError("error.ddc");
                    }
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }
                finally
                {
                    testActive = false;
                    Interlocked.Exchange(ref busy, 0);
                    if (!disposed) OnChanged();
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
                    if (brightness.SetPercent(value, 0))
                    {
                        lastBrightness = value;
                        ClearError();
                    }
                    else
                    {
                        lastBrightness = -1;
                        RaiseError("error.ddc");
                    }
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

        void ClearError()
        {
            lastError = null;
        }

        void RaiseError(string key)
        {
            // После ошибки фактическая яркость неизвестна.
            lastBrightness = -1;
            lastError = key;
            Log.Write("error " + key);
            EventHandler<string> handler = Error;
            if (handler != null) handler(this, key);
        }

        bool IsExiting()
        {
            return disposed;
        }

        void WaitForIdle(int timeoutMs)
        {
            // Фоновые операции прерываются по disposed. Ждём, пока они отпустят busy.
            int waited = 0;
            while (busy != 0 && waited < timeoutMs)
            {
                Thread.Sleep(20);
                waited += 20;
            }
            if (busy != 0) Log.Write("exit wait timeout");
        }

        public void Dispose()
        {
            bool wasTesting = testActive;
            disposed = true;
            timer.Stop();
            timer.Dispose();

            WaitForIdle(3000);

            Brightness target = brightness;
            if (target != null && (dimmed || wasTesting))
            {
                try
                {
                    if (target.SetPercent(settings.BasePercent, 500))
                    {
                        Log.Write("exit restore " + settings.BasePercent + "%");
                    }
                    else
                    {
                        Log.Write("exit restore failed");
                    }
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }
            }
            dimmed = false;
        }
    }
}
