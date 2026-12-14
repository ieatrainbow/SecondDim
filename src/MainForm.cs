using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class MonitorItem
    {
        public readonly MonitorInfo Info;

        public MonitorItem(MonitorInfo info)
        {
            Info = info;
        }

        public override string ToString()
        {
            string name = Info.HardwareId.Length > 0 ? Info.HardwareId : Info.DeviceName;
            string text = name + " — " + Info.PhysicalWidth + "x" + Info.PhysicalHeight;
            if (Info.IsPrimary) text += " (" + Loc.T("monitor.primary") + ")";
            return text;
        }
    }

    internal sealed class MainForm : Form
    {
        const int PadLeft = 20;
        const int FieldLeft = 160;
        const int FieldWidth = 260;
        const int SliderWidth = 226;
        const int NumLeft = 394;
        const int NumWidth = 64;
        const int RowPitch = 44;
        const int FirstRow = 20;

        readonly Settings settings;
        readonly Engine engine;

        Label labelMonitor;
        Label labelBase;
        Label labelDim;
        Label labelIdle;
        Label labelStatus;
        Label labelHint;
        DarkSelect selectMonitor;
        DarkSlider sliderBase;
        DarkSlider sliderDim;
        DarkSlider sliderIdle;
        DarkNumberBox numBase;
        DarkNumberBox numDim;
        DarkNumberBox numIdle;
        DarkCheckBox checkAutostart;
        DarkCheckBox checkStartMin;
        DarkButton buttonRefresh;
        DarkButton buttonPause;
        DarkButton buttonTest;
        DarkButton buttonHide;
        DarkButton buttonLang;
        ToolTip toolTip;

        bool loading;
        bool syncing;

        public event EventHandler LanguageChanged;

        public MainForm(Settings settings, Engine engine)
        {
            this.settings = settings;
            this.engine = engine;

            BuildUi();
            LoadValues();

            engine.Changed += EngineChanged;
            engine.Error += EngineError;
        }

        void BuildUi()
        {
            SuspendLayout();

            toolTip = new ToolTip();
            toolTip.InitialDelay = 500;
            toolTip.ReshowDelay = 100;

            Text = "SecondDim";
            Font = Theme.Body;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            ClientSize = new Size(480, 362);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Icon = AppIcon.Get();

            labelMonitor = MakeLabel(FirstRow);
            selectMonitor = new DarkSelect();
            selectMonitor.SetBounds(FieldLeft, FirstRow, FieldWidth, 30);
            selectMonitor.SelectionChanged += MonitorChanged;

            buttonRefresh = new DarkButton();
            buttonRefresh.DrawRefresh = true;
            buttonRefresh.SetBounds(FieldLeft + FieldWidth + 8, FirstRow, 30, 30);
            buttonRefresh.Click += delegate { RefreshMonitors(); };
            toolTip.SetToolTip(buttonRefresh, Loc.T("monitor.refresh"));

            labelBase = MakeLabel(FirstRow + RowPitch);
            sliderBase = new DarkSlider();
            sliderBase.Minimum = 1;
            sliderBase.Maximum = 100;
            sliderBase.SetBounds(FieldLeft, FirstRow + RowPitch + 2, SliderWidth, 26);
            sliderBase.ValueChanged += SliderBaseChanged;

            numBase = new DarkNumberBox();
            numBase.Minimum = 1;
            numBase.Maximum = 100;
            numBase.SetBounds(NumLeft, FirstRow + RowPitch, NumWidth, 30);
            numBase.ValueChanged += NumberBaseChanged;

            labelDim = MakeLabel(FirstRow + RowPitch * 2);
            sliderDim = new DarkSlider();
            sliderDim.Minimum = 0;
            sliderDim.Maximum = 99;
            sliderDim.SetBounds(FieldLeft, FirstRow + RowPitch * 2 + 2, SliderWidth, 26);
            sliderDim.ValueChanged += SliderDimChanged;

            numDim = new DarkNumberBox();
            numDim.Minimum = 0;
            numDim.Maximum = 99;
            numDim.SetBounds(NumLeft, FirstRow + RowPitch * 2, NumWidth, 30);
            numDim.ValueChanged += NumberDimChanged;

            labelIdle = MakeLabel(FirstRow + RowPitch * 3);
            sliderIdle = new DarkSlider();
            sliderIdle.Minimum = 5;
            sliderIdle.Maximum = 3600;
            sliderIdle.SmallChange = 10;
            sliderIdle.SoftScale = true;
            sliderIdle.SetBounds(FieldLeft, FirstRow + RowPitch * 3 + 2, SliderWidth, 26);
            sliderIdle.ValueChanged += SliderIdleChanged;

            numIdle = new DarkNumberBox();
            numIdle.Minimum = 5;
            numIdle.Maximum = 3600;
            numIdle.Increment = 10;
            numIdle.SetBounds(NumLeft, FirstRow + RowPitch * 3, NumWidth, 30);
            numIdle.ValueChanged += NumberIdleChanged;

            checkAutostart = new DarkCheckBox();
            checkAutostart.SetBounds(PadLeft, 196, 300, 22);
            checkAutostart.CheckedChanged += AutostartChanged;

            checkStartMin = new DarkCheckBox();
            checkStartMin.SetBounds(PadLeft, 224, 300, 22);
            checkStartMin.CheckedChanged += StartMinChanged;

            labelStatus = new Label();
            labelStatus.AutoSize = true;
            labelStatus.Font = Theme.Body;
            labelStatus.ForeColor = Theme.Text;
            labelStatus.BackColor = Color.Transparent;
            labelStatus.SetBounds(PadLeft, 260, 440, 20);

            labelHint = new Label();
            labelHint.AutoSize = true;
            labelHint.Font = Theme.Small;
            labelHint.ForeColor = Theme.Muted;
            labelHint.BackColor = Color.Transparent;
            labelHint.SetBounds(PadLeft, 286, 440, 18);

            buttonLang = new DarkButton();
            buttonLang.SetBounds(PadLeft, 314, 40, 26);
            buttonLang.Font = Theme.Small;
            buttonLang.AutoSize = false;
            buttonLang.Click += delegate { ToggleLanguage(); };

            buttonPause = new DarkButton();
            buttonPause.SetBounds(0, 312, 96, 30);
            buttonPause.Click += delegate { TogglePause(); };

            buttonTest = new DarkButton();
            buttonTest.SetBounds(0, 312, 150, 30);
            buttonTest.Click += delegate { engine.TestDim(); };

            buttonHide = new DarkButton();
            buttonHide.Primary = true;
            buttonHide.SetBounds(0, 312, 130, 30);
            buttonHide.Click += delegate { HideToTray(); };

            Controls.Add(labelMonitor);
            Controls.Add(selectMonitor);
            Controls.Add(buttonRefresh);
            Controls.Add(labelBase);
            Controls.Add(sliderBase);
            Controls.Add(numBase);
            Controls.Add(labelDim);
            Controls.Add(sliderDim);
            Controls.Add(numDim);
            Controls.Add(labelIdle);
            Controls.Add(sliderIdle);
            Controls.Add(numIdle);
            Controls.Add(checkAutostart);
            Controls.Add(checkStartMin);
            Controls.Add(labelStatus);
            Controls.Add(labelHint);
            Controls.Add(buttonLang);
            Controls.Add(buttonPause);
            Controls.Add(buttonTest);
            Controls.Add(buttonHide);

            ResumeLayout(false);
        }

        static Label MakeLabel(int top)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Font = Theme.Body;
            label.ForeColor = Theme.Text;
            label.BackColor = Color.Transparent;
            label.Location = new Point(PadLeft, top + 6);
            return label;
        }

        void LoadValues()
        {
            loading = true;
            try
            {
                RefreshMonitors();
                sliderBase.Value = settings.BasePercent;
                numBase.Value = settings.BasePercent;
                sliderDim.Maximum = Math.Max(0, settings.BasePercent - 1);
                sliderDim.Value = Math.Min(settings.DimPercent, settings.BasePercent - 1);
                numDim.Maximum = Math.Max(0, settings.BasePercent - 1);
                numDim.Value = Math.Min(settings.DimPercent, settings.BasePercent - 1);
                sliderIdle.Value = settings.IdleSeconds;
                numIdle.Value = settings.IdleSeconds;
                checkAutostart.Checked = settings.Autostart;
                checkStartMin.Checked = settings.StartMinimized;
                buttonLang.Text = settings.Language == "en" ? "RU" : "EN";
            }
            finally
            {
                loading = false;
            }
            ApplyLanguage();
        }

        public void RefreshMonitors()
        {
            bool prev = loading;
            loading = true;
            try
            {
                string keep = settings.MonitorDeviceId;
                List<MonitorInfo> list = MonitorList.Enumerate();
                List<string> labels = new List<string>();
                int select = -1;
                for (int i = 0; i < list.Count; i++)
                {
                    MonitorItem item = new MonitorItem(list[i]);
                    labels.Add(item.ToString());
                    if (keep.Length > 0 && string.Equals(list[i].DeviceId, keep, StringComparison.OrdinalIgnoreCase)) select = i;
                }
                if (select < 0 && list.Count > 0)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (keep.Length == 0 && !list[i].IsPrimary) { select = i; break; }
                    }
                }
                if (select < 0 && labels.Count > 0) select = 0;

                selectMonitor.SetItems(labels);
                selectMonitor.SelectedIndex = select;
            }
            finally
            {
                loading = prev;
            }
        }

        void MonitorChanged(object sender, EventArgs e)
        {
            if (loading) return;
            List<MonitorInfo> list = MonitorList.Enumerate();
            if (selectMonitor.SelectedIndex >= 0 && selectMonitor.SelectedIndex < list.Count)
            {
                settings.MonitorDeviceId = list[selectMonitor.SelectedIndex].DeviceId;
                settings.Save();
                engine.Resolve();
            }
            UpdateStatus();
        }

        void SliderBaseChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { numBase.Value = sliderBase.Value; }
            finally { syncing = false; }
            ApplyBase();
        }

        void NumberBaseChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { sliderBase.Value = numBase.Value; }
            finally { syncing = false; }
            ApplyBase();
        }

        void ApplyBase()
        {
            settings.BasePercent = numBase.Value;
            int limit = Math.Max(0, settings.BasePercent - 1);
            if (numDim.Value > limit)
            {
                syncing = true;
                try
                {
                    numDim.Value = limit;
                    sliderDim.Value = limit;
                }
                finally { syncing = false; }
            }
            sliderDim.Maximum = limit;
            numDim.Maximum = limit;
            settings.DimPercent = numDim.Value;
            settings.Save();
        }

        void SliderDimChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { numDim.Value = sliderDim.Value; }
            finally { syncing = false; }
            settings.DimPercent = numDim.Value;
            settings.Save();
        }

        void NumberDimChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { sliderDim.Value = numDim.Value; }
            finally { syncing = false; }
            settings.DimPercent = numDim.Value;
            settings.Save();
        }

        void SliderIdleChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { numIdle.Value = sliderIdle.Value; }
            finally { syncing = false; }
            settings.IdleSeconds = numIdle.Value;
            settings.Save();
        }

        void NumberIdleChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { sliderIdle.Value = numIdle.Value; }
            finally { syncing = false; }
            settings.IdleSeconds = numIdle.Value;
            settings.Save();
        }

        void AutostartChanged(object sender, EventArgs e)
        {
            if (loading) return;
            settings.Autostart = checkAutostart.Checked;
            settings.Save();
            Autostart.Apply(settings.Autostart, settings.StartMinimized);
        }

        void StartMinChanged(object sender, EventArgs e)
        {
            if (loading) return;
            settings.StartMinimized = checkStartMin.Checked;
            settings.Save();
            if (settings.Autostart) Autostart.Apply(true, settings.StartMinimized);
        }

        void TogglePause()
        {
            engine.Paused = !engine.Paused;
        }

        void ToggleLanguage()
        {
            settings.Language = settings.Language == "en" ? "ru" : "en";
            Loc.Set(settings.Language);
            settings.Save();
            Log.Write("language " + settings.Language);
            ApplyLanguage();
            EventHandler handler = LanguageChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void ApplyLanguage()
        {
            bool en = settings.Language == "en";
            Text = "SecondDim — " + Loc.T("app.title");
            buttonLang.Text = en ? "RU" : "EN";
            toolTip.SetToolTip(buttonLang, Loc.T(en ? "lang.to.ru" : "lang.to.en"));
            toolTip.SetToolTip(buttonRefresh, Loc.T("monitor.refresh"));

            labelMonitor.Text = Loc.T("monitor.label");
            labelBase.Text = Loc.T("base.label");
            labelDim.Text = Loc.T("dim.label");
            labelIdle.Text = Loc.T("idle.label");
            checkAutostart.Text = Loc.T("autostart.check");
            checkStartMin.Text = Loc.T("startmin.check");
            buttonTest.Text = Loc.T("test.button");
            buttonHide.Text = Loc.T("hide.button");
            labelHint.Text = Loc.T("msg.hint");
            UpdatePauseButton();

            int previous = selectMonitor.SelectedIndex;
            RefreshMonitors();
            if (previous >= 0) selectMonitor.SelectedIndex = previous;

            LayoutBottomButtons();
            UpdateStatus();

            if (IsHandleCreated)
            {
                PerformLayout();
                Invalidate(true);
                Update();
            }
        }

        void LayoutBottomButtons()
        {
            int right = ClientSize.Width - PadLeft;
            buttonHide.Left = right - buttonHide.Width;
            buttonTest.Left = buttonHide.Left - 8 - buttonTest.Width;
            buttonPause.Left = buttonTest.Left - 8 - buttonPause.Width;
        }

        void UpdatePauseButton()
        {
            buttonPause.Text = Loc.T(engine.Paused ? "resume.button" : "pause.button");
        }

        void UpdateStatus()
        {
            string state;
            if (!engine.HasMonitor) state = Loc.T("state.nomonitor");
            else if (engine.Paused) state = Loc.T("state.paused");
            else if (engine.Dimmed) state = Loc.T("state.dimmed");
            else state = Loc.T("state.normal");

            string brightness = engine.LastBrightness >= 0
                ? string.Format(Loc.T("state.brightness"), engine.LastBrightness)
                : Loc.T("state.brightness.unknown");

            labelStatus.Text = state + " · " + brightness;
        }

        void EngineChanged(object sender, EventArgs e)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new EventHandler(EngineChanged), sender, e);
                return;
            }
            UpdateStatus();
            UpdatePauseButton();
        }

        void EngineError(object sender, string key)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new EventHandler<string>(EngineError), sender, key);
                return;
            }
            Log.Write("ui error " + key);
            UpdateStatus();
        }

        public void HideToTray()
        {
            ShowInTaskbar = false;
            Hide();
        }

        public void ShowFromTray()
        {
            ShowInTaskbar = true;
            if (!Visible) Show();
            WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DarkTitleBar.Enable(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && toolTip != null) toolTip.Dispose();
            base.Dispose(disposing);
        }
    }
}
