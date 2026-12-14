using System;
using System.Threading;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class TrayContext : ApplicationContext
    {
        readonly Settings settings;
        readonly Engine engine;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly ToolStripMenuItem openItem;
        readonly ToolStripMenuItem pauseItem;
        readonly ToolStripMenuItem testItem;
        readonly ToolStripMenuItem exitItem;
        readonly System.Windows.Forms.Timer uiTimer;
        readonly EventWaitHandle showEvent;

        MainForm form;
        volatile bool dirty;

        public TrayContext(Settings settings, bool startHidden)
        {
            this.settings = settings;
            Loc.Set(settings.Language);

            engine = new Engine(settings);
            engine.Changed += delegate { dirty = true; };
            engine.Error += delegate(object sender, string key) { Log.Write("engine error " + key); dirty = true; };

            menu = new ContextMenuStrip();
            menu.Renderer = new DarkMenuRenderer();
            menu.BackColor = Theme.Surface;
            menu.ForeColor = Theme.Text;
            menu.Font = Theme.Body;
            menu.Padding = new Padding(2);
            openItem = new ToolStripMenuItem();
            openItem.Click += delegate { ShowForm(); };
            pauseItem = new ToolStripMenuItem();
            pauseItem.CheckOnClick = true;
            pauseItem.Click += delegate
            {
                engine.Paused = pauseItem.Checked;
                dirty = true;
            };
            testItem = new ToolStripMenuItem();
            testItem.Click += delegate { engine.TestDim(); };
            exitItem = new ToolStripMenuItem();
            exitItem.Click += delegate { ExitApp(); };

            menu.Items.Add(openItem);
            menu.Items.Add(pauseItem);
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
            uiTimer.Interval = 300;
            uiTimer.Tick += delegate
            {
                if (showEvent.WaitOne(0)) ShowForm();
                if (dirty)
                {
                    dirty = false;
                    UpdateTray();
                }
            };
            uiTimer.Start();

            engine.Start();
            ApplyMenuLanguage();
            UpdateTray();

            Autostart.Apply(settings.Autostart, settings.StartMinimized);
            Log.Write("started, hidden=" + startHidden);

            if (!startHidden) ShowForm();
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
            }
            form.ShowFromTray();
        }

        void ApplyMenuLanguage()
        {
            openItem.Text = Loc.T("tray.open");
            pauseItem.Text = Loc.T("tray.pause");
            testItem.Text = Loc.T("tray.test");
            exitItem.Text = Loc.T("tray.exit");
            menu.PerformLayout();
            menu.Invalidate(true);
            Log.Write("tray menu " + Loc.Language);
        }

        void UpdateTray()
        {
            pauseItem.Checked = engine.Paused;

            string tip;
            if (!engine.HasMonitor) tip = Loc.T("tray.tip.off");
            else if (engine.Paused) tip = Loc.T("tray.tip.paused");
            else if (engine.Dimmed) tip = Loc.T("tray.tip.dimmed");
            else tip = Loc.T("tray.tip.normal");

            if (tray.Text != tip) tray.Text = tip;
        }

        void ExitApp()
        {
            uiTimer.Stop();
            engine.Dispose();
            tray.Visible = false;
            tray.Dispose();
            if (form != null && !form.IsDisposed) form.Dispose();
            Log.Write("exit");
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (uiTimer != null) uiTimer.Dispose();
                if (menu != null) menu.Dispose();
                if (tray != null) tray.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
