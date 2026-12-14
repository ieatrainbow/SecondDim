using System;
using System.Collections.Generic;
using System.Threading;

namespace SecondDim
{
    internal sealed class Engine : IDisposable
    {
        sealed class Target
        {
            public MonitorInfo Info;
            public Brightness Brightness;
            public volatile bool Dimmed;
            public volatile bool MayBeDimmed;
            public volatile int LastBrightness = -1;
        }

        readonly Settings settings;
        readonly ActivityWatcher watcher = new ActivityWatcher();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly List<Target> targets = new List<Target>();

        volatile bool dimmed;
        volatile bool paused;
        volatile bool disposed;
        volatile bool testActive;
        // Яркость хотя бы одного монитора могла быть изменена, даже если dimmed
        // уже сброшен после ошибки. По этому флагу выход возвращает исходную яркость.
        volatile bool mayBeDimmed;
        volatile string lastError;

        // DDC/CI не принимает параллельные команды. busy = 0 — операция завершена,
        // busy != 0 — идёт чтение, тест, переход или смена набора мониторов.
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
            get { return targets.Count > 0; }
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
            // Пока идёт начальное чтение, тест и смена мониторов должны ждать.
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate { StartupRead(); });
        }

        public void Resolve()
        {
            if (busy != 0) return;

            RestoreBeforeMonitorChange();
            ResetBrightnessState();
            ClearError();
            ApplyTargets(MonitorPicker.PickMany(MonitorList.Enumerate(), settings.MonitorDeviceIds), true);
            RecomputeState();
            OnChanged();
        }

        // Обновляет сведения о мониторах без сброса затемнения. Используется
        // после смены настроек экрана и по кнопке обновления.
        public void Refresh()
        {
            if (busy != 0) return;

            List<MonitorInfo> found = MonitorPicker.PickMany(MonitorList.Enumerate(), settings.MonitorDeviceIds);
            Dictionary<string, Target> old = new Dictionary<string, Target>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < targets.Count; i++)
            {
                old[targets[i].Info.Key] = targets[i];
            }

            bool sameSet = found.Count == targets.Count;
            if (sameSet)
            {
                for (int i = 0; i < found.Count; i++)
                {
                    if (!old.ContainsKey(found[i].Key))
                    {
                        sameSet = false;
                        break;
                    }
                }
            }

            if (sameSet)
            {
                bool reapply = dimmed;
                bool hadTargets = targets.Count > 0;
                List<Target> next = new List<Target>();
                for (int i = 0; i < found.Count; i++)
                {
                    MonitorInfo info = found[i];
                    Target target = old[info.Key];
                    target.Info = info;
                    target.Brightness = CreateBrightness(info);
                    next.Add(target);
                    LogTarget(target);
                }
                targets.Clear();
                targets.AddRange(next);
                if (!hadTargets)
                {
                    lastBrightness = -1;
                    ClearError();
                    LogNoMonitor();
                }
                RecomputeState();
                if (reapply) Reapply();
                else OnChanged();
                return;
            }

            bool hadAny = targets.Count > 0;
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                if (KeyInList(found, target.Info.Key)) continue;
                if (target.Dimmed || target.MayBeDimmed)
                {
                    RestoreTarget(target, 500);
                }
                Log.Write("monitor removed " + target.Info.Key);
            }

            List<Target> rebuilt = new List<Target>();
            for (int i = 0; i < found.Count; i++)
            {
                MonitorInfo info = found[i];
                Target existing;
                if (old.TryGetValue(info.Key, out existing))
                {
                    existing.Info = info;
                    existing.Brightness = CreateBrightness(info);
                    rebuilt.Add(existing);
                }
                else
                {
                    Target fresh = new Target();
                    fresh.Info = info;
                    fresh.Brightness = CreateBrightness(info);
                    rebuilt.Add(fresh);
                    Log.Write("monitor added " + info.Key);
                }
                LogTarget(rebuilt[rebuilt.Count - 1]);
            }

            targets.Clear();
            targets.AddRange(rebuilt);

            if (targets.Count == 0)
            {
                ResetBrightnessState();
                ClearError();
                ResetActivity();
                LogNoMonitor();
            }
            else if (!hadAny)
            {
                ResetActivity();
            }
            RecomputeState();
            if (dimmed) Reapply();
            else OnChanged();
        }

        static bool KeyInList(List<MonitorInfo> list, string key)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Key, key, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // Повторно применяет текущее состояние после выхода из сна.
        public void Reapply()
        {
            if (busy != 0 || targets.Count == 0) return;
            bool dim = dimmed && !paused;
            Log.Write("reapply " + (dim ? "dim" : "restore"));
            BeginTransition(dim, false);
        }

        void RestoreBeforeMonitorChange()
        {
            if (!(dimmed || mayBeDimmed)) return;
            Target[] list = targets.ToArray();
            for (int i = 0; i < list.Length; i++)
            {
                Target target = list[i];
                if (target.Dimmed || target.MayBeDimmed) RestoreTarget(target, 500);
            }
            RecomputeState();
        }

        bool RestoreTarget(Target target, int timeoutMs)
        {
            if (target == null || target.Brightness == null) return false;
            target.MayBeDimmed = true;
            try
            {
                int basePercent = settings.GetBasePercent(target.Info.Key);
                if (target.Brightness.SetPercent(basePercent, timeoutMs))
                {
                    target.Dimmed = false;
                    target.MayBeDimmed = false;
                    Log.Write("monitor switch restore " + target.Info.Key + " " + basePercent + "%");
                    return true;
                }
                target.Dimmed = false;
                Log.Write("monitor switch restore failed " + target.Info.Key);
            }
            catch (Exception ex)
            {
                target.Dimmed = false;
                Log.Write(ex);
            }
            return false;
        }

        void ResetBrightnessState()
        {
            dimmed = false;
            lastBrightness = -1;
            mayBeDimmed = false;
            // Новые цели этой программой ещё не затемнялись.
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                target.Dimmed = false;
                target.MayBeDimmed = false;
                target.LastBrightness = -1;
            }
        }

        void ApplyTargets(List<MonitorInfo> found, bool resetActivity)
        {
            targets.Clear();
            if (found != null)
            {
                for (int i = 0; i < found.Count; i++)
                {
                    MonitorInfo info = found[i];
                    Target target = new Target();
                    target.Info = info;
                    target.Brightness = CreateBrightness(info);
                    targets.Add(target);
                    LogTarget(target);
                }
            }
            if (resetActivity) ResetActivity();
            if (targets.Count == 0) LogNoMonitor();
        }

        void LogTarget(Target target)
        {
            MonitorInfo info = target.Info;
            Log.Write("monitor: " + info.HardwareId + " " + info.DeviceName + " " +
                info.PhysicalWidth + "x" + info.PhysicalHeight);
        }

        void LogNoMonitor()
        {
            string[] ids = settings.MonitorDeviceIds;
            if (ids == null || ids.Length == 0)
            {
                Log.Write("monitor: none");
            }
            else
            {
                Log.Write("monitor not found " + string.Join(",", ids));
            }
        }

        void ResetActivity()
        {
            lastActivity = Environment.TickCount;
            hasCursor = false;
            lastX = 0;
            lastY = 0;
        }

        void RecomputeState()
        {
            bool anyDimmed = false;
            bool anyMayBeDimmed = false;
            int brightnessValue = -1;
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                if (target.Dimmed) anyDimmed = true;
                if (target.MayBeDimmed) anyMayBeDimmed = true;
                if (brightnessValue < 0 && target.LastBrightness >= 0) brightnessValue = target.LastBrightness;
            }
            dimmed = anyDimmed;
            mayBeDimmed = anyMayBeDimmed;
            lastBrightness = brightnessValue;
        }

        Brightness CreateBrightness(MonitorInfo info)
        {
            uint maximum = (uint)settings.GetMonitorMax(info.Key);
            return new Brightness(info.DeviceId, info.HardwareId, info.DeviceName, info.IsPrimary, maximum);
        }

        void CacheMaximum(Target target)
        {
            if (target == null || target.Brightness == null) return;
            uint maximum = target.Brightness.Maximum;
            if (maximum == 0) return;

            string key = target.Info.Key;
            if (settings.GetMonitorMax(key) == (int)maximum) return;

            settings.SetMonitorMax(key, maximum);
            settings.Save();
            Log.Write("vcp maximum " + maximum + " " + key);
        }

        void StartupRead()
        {
            int baseRevision = settings.BaseRevision;
            try
            {
                if (disposed) return;
                Target[] list = targets.ToArray();
                if (list.Length == 0) return;
                bool failed = false;

                for (int i = 0; i < list.Length; i++)
                {
                    if (disposed) return;
                    Target target = list[i];
                    int current;
                    try
                    {
                        current = target.Brightness.GetPercent();
                    }
                    catch (Exception ex)
                    {
                        Log.Write(ex);
                        current = -1;
                    }
                    if (current < 0)
                    {
                        Log.Write("startup read failed " + target.Info.Key);
                        failed = true;
                        continue;
                    }
                    CacheMaximum(target);
                    if (disposed) return;

                    int savedBase = settings.GetBasePercent(target.Info.Key);
                    if (current <= settings.DimPercent + 2)
                    {
                        int restore = savedBase;
                        target.MayBeDimmed = true;
                        bool restored = false;
                        try
                        {
                            // Короткий переход при старте.
                            restored = target.Brightness.SetPercent(restore, 800, IsExiting);
                        }
                        catch (Exception ex)
                        {
                            Log.Write(ex);
                        }
                        if (!restored)
                        {
                            if (disposed) return;
                            Log.Write("startup restore failed " + target.Info.Key);
                            failed = true;
                            continue;
                        }
                        target.Dimmed = false;
                        target.MayBeDimmed = false;
                        current = restore;
                        Log.Write("startup restore " + target.Info.Key + " " + current + "%");
                    }
                    else if (current != savedBase)
                    {
                        if (disposed) return;
                        if (settings.BaseRevision == baseRevision)
                        {
                            settings.SetBasePercent(target.Info.Key, current);
                            settings.Save();
                            Log.Write("startup base " + target.Info.Key + " " + current + "%");
                        }
                        else
                        {
                            Log.Write("startup keep user base " + target.Info.Key + " " +
                                settings.GetBasePercent(target.Info.Key) + "%");
                        }
                    }

                    target.LastBrightness = current;
                    Log.Write("startup brightness " + target.Info.Key + " " + current + "%");
                }

                if (failed) RaiseError("error.ddc");
                else ClearError();
                RecomputeState();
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
            if (disposed || targets.Count == 0 || busy != 0) return;

            List<MonitorInfo> monitors = new List<MonitorInfo>(targets.Count);
            for (int i = 0; i < targets.Count; i++) monitors.Add(targets[i].Info);

            bool foregroundOn = watcher.ForegroundOnAny(monitors);
            bool cursorOn = watcher.CursorOnAny(monitors);
            bool activity = false;

            if (cursorOn)
            {
                // Возврат курсора на выбранный монитор тоже считается активностью.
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
                delegate { return watcher.HasFullscreenOutside(monitors); });

            if (shouldDim && !dimmed) BeginTransition(true, false);
            else if (!shouldDim && (dimmed || mayBeDimmed)) BeginTransition(false, true);
        }

        internal static bool ShouldDim(bool paused, bool foregroundOn, int idleMs, int idleSeconds,
            bool fullscreenOnly, Func<bool> fullscreenOutside)
        {
            if (paused || foregroundOn || idleMs < idleSeconds * 1000) return false;
            // В режиме без полноэкранного окна поиск окна не нужен.
            return !fullscreenOnly || fullscreenOutside();
        }

        int EffectiveDimPercent(Target target)
        {
            int basePercent = settings.GetBasePercent(target.Info.Key);
            int targetValue = settings.DimPercent;
            if (targetValue >= basePercent) targetValue = Math.Max(0, basePercent - 1);
            return targetValue;
        }

        void BeginTransition(bool dim, bool onlyPending)
        {
            List<Target> selected = new List<Target>();
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                if (!onlyPending || target.Dimmed || target.MayBeDimmed) selected.Add(target);
            }
            Target[] list = selected.ToArray();
            if (list.Length == 0) return;
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;

            int rampMs = settings.RampMs;
            int[] values = new int[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                values[i] = dim ? EffectiveDimPercent(list[i]) : settings.GetBasePercent(list[i].Info.Key);
                list[i].Dimmed = dim;
                list[i].MayBeDimmed = true;
            }
            RecomputeState();
            OnChanged();

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool failed = false;
                try
                {
                    for (int i = 0; i < list.Length; i++)
                    {
                        if (disposed) break;
                        Target target = list[i];
                        bool ok = false;
                        try
                        {
                            ok = target.Brightness.SetPercent(values[i], rampMs, IsExiting);
                        }
                        catch (Exception ex)
                        {
                            Log.Write(ex);
                        }

                        if (ok)
                        {
                            if (dim)
                            {
                                target.Dimmed = true;
                                target.MayBeDimmed = true;
                                Log.Write("dim " + target.Info.Key + " " + values[i] + "%");
                            }
                            else
                            {
                                target.Dimmed = false;
                                target.MayBeDimmed = false;
                                target.LastBrightness = values[i];
                                Log.Write("restore " + target.Info.Key + " " + values[i] + "%");
                            }
                            if (dim) target.LastBrightness = values[i];
                            CacheMaximum(target);
                        }
                        else if (!disposed)
                        {
                            target.Dimmed = false;
                            failed = true;
                            Log.Write((dim ? "dim failed " : "restore failed ") + target.Info.Key);
                            CacheMaximum(target);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }
                finally
                {
                    if (!disposed)
                    {
                        if (failed) RaiseError("error.ddc");
                        else ClearError();
                    }
                    RecomputeState();
                    Interlocked.Exchange(ref busy, 0);
                    if (!disposed) OnChanged();
                }
            });
        }

        public void TestDim()
        {
            Target[] list = targets.ToArray();
            if (list.Length == 0) return;
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;

            testActive = true;
            int rampMs = settings.RampMs;
            int[] dimValues = new int[list.Length];
            int[] baseValues = new int[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                dimValues[i] = EffectiveDimPercent(list[i]);
                baseValues[i] = settings.GetBasePercent(list[i].Info.Key);
                list[i].MayBeDimmed = true;
            }
            RecomputeState();
            OnChanged();

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool failed = false;
                try
                {
                    for (int i = 0; i < list.Length; i++)
                    {
                        if (disposed) return;
                        Target target = list[i];
                        bool ok = false;
                        try
                        {
                            ok = target.Brightness.SetPercent(dimValues[i], rampMs, IsExiting);
                        }
                        catch (Exception ex)
                        {
                            Log.Write(ex);
                        }
                        if (ok)
                        {
                            target.Dimmed = true;
                            target.LastBrightness = dimValues[i];
                            Log.Write("dim " + target.Info.Key + " " + dimValues[i] + "%");
                        }
                        else if (!disposed)
                        {
                            target.Dimmed = false;
                            failed = true;
                            Log.Write("dim failed " + target.Info.Key);
                        }
                        if (!disposed) CacheMaximum(target);
                    }

                    RecomputeState();
                    if (!disposed)
                    {
                        if (failed) RaiseError("error.ddc");
                        else ClearError();
                        OnChanged();
                    }

                    if (!disposed && dimmed)
                    {
                        // Тест держит затемнение 2,5 секунды.
                        for (int waited = 0; waited < 2500; waited += 50)
                        {
                            if (disposed) return;
                            Thread.Sleep(50);
                        }
                    }
                    if (disposed) return;

                    for (int i = 0; i < list.Length; i++)
                    {
                        if (disposed) return;
                        Target target = list[i];
                        bool ok = false;
                        try
                        {
                            ok = target.Brightness.SetPercent(baseValues[i], rampMs, IsExiting);
                        }
                        catch (Exception ex)
                        {
                            Log.Write(ex);
                        }
                        target.Dimmed = false;
                        if (ok)
                        {
                            target.MayBeDimmed = false;
                            target.LastBrightness = baseValues[i];
                            Log.Write("restore " + target.Info.Key + " " + baseValues[i] + "%");
                        }
                        else if (!disposed)
                        {
                            failed = true;
                            Log.Write("restore failed " + target.Info.Key);
                        }
                        if (!disposed) CacheMaximum(target);
                    }

                    if (!disposed)
                    {
                        lastActivity = Environment.TickCount;
                        if (failed) RaiseError("error.ddc");
                        else ClearError();
                    }
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }
                finally
                {
                    testActive = false;
                    RecomputeState();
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

            // Даём фоновой операции до 3 секунд, чтобы не писать в мониторы одновременно.
            WaitForIdle(3000);

            Target[] list = targets.ToArray();
            for (int i = 0; i < list.Length; i++)
            {
                Target target = list[i];
                if (!(target.Dimmed || wasTesting || target.MayBeDimmed)) continue;
                try
                {
                    int basePercent = settings.GetBasePercent(target.Info.Key);
                    // Короткий переход при выходе.
                    if (target.Brightness.SetPercent(basePercent, 500))
                    {
                        target.Dimmed = false;
                        target.MayBeDimmed = false;
                        Log.Write("exit restore " + target.Info.Key + " " + basePercent + "%");
                    }
                    else
                    {
                        Log.Write("exit restore failed " + target.Info.Key);
                    }
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                }
            }
            dimmed = false;
            mayBeDimmed = false;
        }
    }
}
