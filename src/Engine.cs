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
        // Яркость могла быть изменена, даже если dimmed уже сброшен после ошибки.
        // По этому флагу выход пытается вернуть исходную яркость.
        volatile bool mayBeDimmed;
        volatile string lastError;

        // DDC/CI не принимает параллельные команды. busy = 0 — операция завершена,
        // busy != 0 — идёт чтение, тест, переход или смена монитора.
        int busy;

        int lastX;
        int lastY;
        bool hasCursor;
        // Монотонное время в миллисекундах. Не зависит от перевода часов.
        volatile int lastActivity = Environment.TickCount;
        volatile int lastBrightness = -1;

        public event EventHandler Changed;
        public event EventHandler<string> Error;

        public Engine(Settings settings)
        {
            this.settings = settings;
            // Проверка активности и полноэкранного окна.
            timer.Interval = 500;
            timer.Tick += new EventHandler(Tick);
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
                lastActivity = Environment.TickCount;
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

            RestoreBeforeMonitorChange();
            ResetBrightnessState();
            ClearError();
            ApplyMonitor(MonitorPicker.Pick(MonitorList.Enumerate(), settings.MonitorDeviceId), true);
            OnChanged();
        }

        // Обновляет сведения о мониторе без сброса затемнения. Используется
        // после смены настроек экрана и по кнопке обновления.
        public void Refresh()
        {
            if (busy != 0) return;

            MonitorInfo found = MonitorPicker.Pick(MonitorList.Enumerate(), settings.MonitorDeviceId);
            if (SameMonitor(monitor, found))
            {
                bool reapply = dimmed;
                if (found == null)
                {
                    lastBrightness = -1;
                    ClearError();
                }
                ApplyMonitor(found, false);
                if (reapply) Reapply();
                else OnChanged();
                return;
            }

            RestoreBeforeMonitorChange();
            ResetBrightnessState();
            ClearError();
            ApplyMonitor(found, true);
            OnChanged();
        }

        // Повторно применяет текущее состояние после выхода из сна.
        public void Reapply()
        {
            if (busy != 0 || monitor == null || brightness == null) return;
            bool dim = dimmed && !paused;
            Log.Write("reapply " + (dim ? "dim" : "restore"));
            BeginTransition(dim);
        }

        void RestoreBeforeMonitorChange()
        {
            if (!(dimmed || mayBeDimmed) || brightness == null) return;
            mayBeDimmed = true;
            try
            {
                if (brightness.SetPercent(settings.BasePercent, 500))
                {
                    mayBeDimmed = false;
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

        void ResetBrightnessState()
        {
            dimmed = false;
            lastBrightness = -1;
            // Новый монитор этой программой ещё не затемнялся.
            mayBeDimmed = false;
        }

        void ApplyMonitor(MonitorInfo found, bool resetActivity)
        {
            monitor = found;
            brightness = found == null ? null : CreateBrightness(found);
            if (resetActivity)
            {
                lastActivity = Environment.TickCount;
                hasCursor = false;
                lastX = 0;
                lastY = 0;
            }
            if (found == null)
            {
                Log.Write(string.IsNullOrEmpty(settings.MonitorDeviceId)
                    ? "monitor: none"
                    : "monitor not found " + settings.MonitorDeviceId);
            }
            else
            {
                Log.Write("monitor: " + found.HardwareId + " " + found.DeviceName + " " +
                    found.PhysicalWidth + "x" + found.PhysicalHeight);
            }
        }

        static bool SameMonitor(MonitorInfo a, MonitorInfo b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            return string.Equals(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
        }

        Brightness CreateBrightness(MonitorInfo info)
        {
            uint maximum = 0;
            if (settings.MonitorMax > 0 &&
                string.Equals(settings.MonitorMaxKey, info.Key, StringComparison.OrdinalIgnoreCase))
            {
                maximum = (uint)settings.MonitorMax;
            }
            return new Brightness(info.DeviceId, info.HardwareId, info.DeviceName, info.IsPrimary, maximum);
        }

        void CacheMaximum(Brightness target)
        {
            if (target == null || monitor == null) return;
            uint maximum = target.Maximum;
            if (maximum == 0) return;

            string key = monitor.Key;
            if (settings.MonitorMax == (int)maximum &&
                string.Equals(settings.MonitorMaxKey, key, StringComparison.OrdinalIgnoreCase)) return;

            settings.MonitorMax = (int)maximum;
            settings.MonitorMaxKey = key;
            settings.Save();
            Log.Write("vcp maximum " + maximum + " " + key);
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
                CacheMaximum(target);
                if (disposed) return;

                if (current <= settings.DimPercent + 2)
                {
                    int restore = settings.BasePercent;
                    mayBeDimmed = true;
                    // Короткий переход при старте.
                    if (!target.SetPercent(restore, 800, IsExiting))
                    {
                        if (!disposed) RaiseError("error.ddc");
                        return;
                    }
                    mayBeDimmed = false;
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
            catch (Exception ex)
            {
                Log.Write(ex);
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
                // Возврат курсора на монитор тоже считается активностью.
                if (!hasCursor || watcher.LastCursorX != lastX || watcher.LastCursorY != lastY) activity = true;
                lastX = watcher.LastCursorX;
                lastY = watcher.LastCursorY;
                hasCursor = true;
            }
            else
            {
                hasCursor = false;
            }

            if (foregroundOn) activity = true;
            if (activity) lastActivity = Environment.TickCount;

            int idleMs = unchecked(Environment.TickCount - lastActivity);
            bool shouldDim = ShouldDim(paused, foregroundOn, idleMs, settings.IdleSeconds,
                settings.FullscreenOnly,
                delegate { return watcher.HasFullscreenOutside(monitor); });

            if (shouldDim && !dimmed) BeginTransition(true);
            else if (!shouldDim && (dimmed || mayBeDimmed)) BeginTransition(false);
        }

        internal static bool ShouldDim(bool paused, bool foregroundOn, int idleMs, int idleSeconds,
            bool fullscreenOnly, Func<bool> fullscreenOutside)
        {
            if (paused || foregroundOn || idleMs < idleSeconds * 1000) return false;
            // В режиме без полноэкранного окна поиск окна не нужен.
            return !fullscreenOnly || fullscreenOutside();
        }

        void BeginTransition(bool dim)
        {
            Brightness targetBrightness = brightness;
            if (targetBrightness == null) return;
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;

            dimmed = dim;
            mayBeDimmed = true;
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

                CacheMaximum(targetBrightness);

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
                    if (!dim) mayBeDimmed = false;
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
            mayBeDimmed = true;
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

                    // Тест держит затемнение 2,5 секунды.
                    for (int waited = 0; waited < 2500; waited += 50)
                    {
                        if (disposed) return;
                        Thread.Sleep(50);
                    }
                    if (disposed) return;

                    if (target.SetPercent(basePercent, rampMs, IsExiting))
                    {
                        mayBeDimmed = false;
                        lastBrightness = basePercent;
                        dimmed = false;
                        lastActivity = Environment.TickCount;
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
                    if (!disposed) CacheMaximum(target);
                    testActive = false;
                    Interlocked.Exchange(ref busy, 0);
                    if (!disposed) OnChanged();
                }
            });
        }

        void OnChanged()
        {
            EventHandler handler = Changed;
            if (handler == null) return;
            try
            {
                handler(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                Log.Write(ex);
            }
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
            if (handler == null) return;
            try
            {
                handler(this, key);
            }
            catch (Exception ex)
            {
                Log.Write(ex);
            }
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

            // Даём фоновой операции до 3 секунд, чтобы не писать в монитор одновременно.
            WaitForIdle(3000);

            Brightness target = brightness;
            if (target != null && (dimmed || wasTesting || mayBeDimmed))
            {
                try
                {
                    // Короткий переход при выходе.
                    if (target.SetPercent(settings.BasePercent, 500))
                    {
                        mayBeDimmed = false;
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
