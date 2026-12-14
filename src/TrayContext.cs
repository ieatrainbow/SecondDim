using System;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SecondDim
{
    internal sealed class TrayContext : ApplicationContext
    {
        readonly Settings settings;
        readonly Engine engine;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly ToolStripMenuItem openItem;
        readonly ToolStripMenuItem autoDimItem;
        readonly ToolStripMenuItem testItem;
        readonly ToolStripMenuItem exitItem;
        readonly System.Windows.Forms.Timer uiTimer;
        readonly EventWaitHandle showEvent;

        MainForm form;
        volatile bool dirty;
        volatile string pendingError;
        volatile bool displayPending;
        volatile bool resumePending;
        bool errorBalloonShown;
        bool shuttingDown;

        public TrayContext(Settings settings, bool startHidden)
        {
            this.settings = settings;
            Loc.Set(settings.Language);

            engine = new Engine(settings);
            engine.Changed += delegate { dirty = true; };
            engine.Error += delegate(object sender, string key)
            {
                Log.Write("engine error " + key);
                pendingError = key;
                dirty = true;
            };

            menu = new ContextMenuStrip();
            menu.Renderer = new DarkMenuRenderer();
            menu.BackColor = Theme.Surface;
            menu.ForeColor = Theme.Text;
            menu.Font = Theme.Body;
            menu.Padding = new Padding(2);
            openItem = new ToolStripMenuItem();
            openItem.Click += delegate { ShowForm(); };
            autoDimItem = new ToolStripMenuItem();
            autoDimItem.CheckOnClick = true;
            autoDimItem.Click += delegate
            {
                engine.Paused = !autoDimItem.Checked;
                dirty = true;
            };
            testItem = new ToolStripMenuItem();
            testItem.Click += delegate { engine.TestDim(); };
            exitItem = new ToolStripMenuItem();
            exitItem.Click += delegate { ExitApp(); };

            menu.Items.Add(openItem);
            menu.Items.Add(autoDimItem);
            menu.Items.Add(testItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            tray = new NotifyIcon();
            tray.Icon = AppIcon.Get();
            tray.ContextMenuStrip = menu;
            tray.Text = Loc.T("tray.tip.normal");
            tray.Visible = true;
            tray.DoubleClick += delegate { ShowForm(); };

            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\SecondDim.Show");

            uiTimer = new System.Windows.Forms.Timer();
            // Проверка запроса на показ окна и фоновых ошибок.
            uiTimer.Interval = 300;
            uiTimer.Tick += delegate
            {
                if (showEvent.WaitOne(0)) ShowForm();
                string error = pendingError;
                if (error != null)
                {
                    pendingError = null;
                    NotifyError(error);
                }
                if (displayPending && !engine.Busy)
                {
                    displayPending = false;
                    resumePending = false;
                    Log.Write("display changed");
                    engine.Refresh();
                    if (form != null && !form.IsDisposed) form.RefreshMonitors();
                }
                if (resumePending && !engine.Busy)
                {
                    resumePending = false;
                    Log.Write("resume");
                    engine.Reapply();
                }
                if (dirty)
                {
                    dirty = false;
                    UpdateTray();
                }
            };
            uiTimer.Start();

            try
            {
                SystemEvents.DisplaySettingsChanged += DisplayChanged;
                SystemEvents.PowerModeChanged += PowerModeChanged;
            }
            catch (Exception ex)
            {
                Log.Write("system events " + ex.Message);
            }

            engine.Start();
            ApplyMenuLanguage();
            UpdateTray();

            Log.Write("started, hidden=" + startHidden);
            Log.Write("version " + Application.ProductVersion + " " +
                Environment.OSVersion.VersionString + " dpi " + Dpi.System(96));
            int selectedCount = settings.MonitorDeviceIds == null ? 0 : settings.MonitorDeviceIds.Length;
            Log.Write("settings monitors=" + selectedCount + " defaultBase=" + settings.BasePercent +
                " dim=" + settings.DimPercent + " idle=" + settings.IdleSeconds +
                " ramp=" + settings.RampMs + " fullscreenOnly=" + settings.FullscreenOnly);

            if (!startHidden) ShowForm();
        }

        void DisplayChanged(object sender, EventArgs e)
        {
            displayPending = true;
        }

        void PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) resumePending = true;
        }

        void ShowForm()
        {
            if (form == null || form.IsDisposed)
            {
                form = new MainForm(settings, engine);
                form.LanguageChanged += delegate
                {
                    ApplyMenuLanguage();
                    UpdateTray();
                };
                form.HiddenToTray += delegate { ShowCloseHint(); };
            }
            form.ShowFromTray();
        }

        void ApplyMenuLanguage()
        {
            openItem.Text = Loc.T("tray.open");
            autoDimItem.Text = Loc.T("automation.label");
            testItem.Text = Loc.T("tray.test");
            exitItem.Text = Loc.T("tray.exit");
            menu.PerformLayout();
            menu.Invalidate(true);
            Log.Write("tray menu " + Loc.Language);
        }

        void ShowCloseHint()
        {
            if (settings.CloseHintShown) return;
            settings.CloseHintShown = true;
            settings.Save();
            tray.ShowBalloonTip(5000, "SecondDim", Loc.T("tray.close.text"), ToolTipIcon.Info);
            Log.Write("close hint shown");
        }

        void NotifyError(string key)
        {
            if (errorBalloonShown) return;
            if (form != null && !form.IsDisposed && form.Visible &&
                form.WindowState != FormWindowState.Minimized) return;

            errorBalloonShown = true;
            tray.ShowBalloonTip(5000, "SecondDim", Loc.T(key), ToolTipIcon.Warning);
            Log.Write("error balloon " + key);
        }

        void UpdateTray()
        {
            autoDimItem.Checked = !engine.Paused;
            testItem.Enabled = engine.HasMonitor && !engine.Busy;

            string tip;
            if (!engine.HasMonitor) tip = Loc.T("tray.tip.off");
            else if (engine.Paused) tip = Loc.T("tray.tip.paused");
            else if (engine.Dimmed) tip = Loc.T("tray.tip.dimmed");
            else tip = Loc.T("tray.tip.normal");

            if (tray.Text != tip) tray.Text = tip;
        }

        void Shutdown()
        {
            if (shuttingDown) return;
            shuttingDown = true;
            try
            {
                uiTimer.Stop();
                if (form != null && !form.IsDisposed) form.FlushSettings();
                engine.Dispose();
                if (form != null && !form.IsDisposed) form.Dispose();
            }
            catch (Exception ex)
            {
                Log.Write(ex);
            }
        }

        void ExitApp()
        {
            Shutdown();
            tray.Visible = false;
            Log.Write("exit");
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Shutdown();
                try
                {
                    SystemEvents.DisplaySettingsChanged -= DisplayChanged;
                    SystemEvents.PowerModeChanged -= PowerModeChanged;
                }
                catch (Exception ex)
                {
                    Log.Write("system events " + ex.Message);
                }
                if (uiTimer != null) uiTimer.Dispose();
                if (menu != null) menu.Dispose();
                if (tray != null) tray.Dispose();
                if (showEvent != null) showEvent.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
