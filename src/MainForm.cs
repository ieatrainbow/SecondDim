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
            string text;
            if (Info.HardwareId.Length > 0 && Info.DeviceName.Length > 0)
                text = Info.HardwareId + " · " + Info.DeviceName;
            else if (Info.HardwareId.Length > 0)
                text = Info.HardwareId;
            else
                text = Info.DeviceName;
            text += " — " + Info.PhysicalWidth + "x" + Info.PhysicalHeight;
            if (Info.IsPrimary) text += " (" + Loc.T("monitor.primary") + ")";
            return text;
        }
    }

    internal sealed class MonitorOption
    {
        public readonly string Key;
        public readonly MonitorInfo Info;

        public MonitorOption(string key, MonitorInfo info)
        {
            Key = key;
            Info = info;
        }
    }

    internal sealed class MainForm : Form
    {
        const int PadLeft = 20;
        const int FieldLeft = 180;
        const int FieldWidth = 276;
        const int SliderWidth = 192;
        const int NumLeft = 380;
        const int NumWidth = 72;
        const int UnitLeft = 456;
        const int UnitWidth = 38;
        const int RowPitch = 44;
        const int FirstRow = 50;
        const int BottomTop = 322;
        const int BottomHeight = 30;
        const int BottomGap = 8;
        const int InfoButtonSize = 30;
        const int TestButtonWidth = 64;

        readonly Settings settings;
        readonly Engine engine;

        // Список, который показан в selectMonitor. Отмеченные флажки
        // сопоставляются с мониторами по ключу, а не по порядку перечисления.
        List<MonitorOption> listedOptions = new List<MonitorOption>();

        readonly int padLeft;
        readonly int fieldLeft;
        readonly int fieldWidth;
        readonly int sliderWidth;
        readonly int numLeft;
        readonly int numWidth;
        readonly int unitLeft;
        readonly int unitWidth;
        readonly int rowPitch;
        readonly int firstRow;
        readonly int bottomTop;
        readonly int bottomHeight;
        readonly int bottomGap;
        readonly int infoButtonSize;
        readonly int testButtonWidth;

        Label labelMonitor;
        Label labelBase;
        Label labelDim;
        Label labelIdle;
        Label labelBaseUnit;
        Label labelDimUnit;
        Label labelIdleUnit;
        DarkMultiSelect selectMonitor;
        DarkSlider sliderBase;
        DarkSlider sliderDim;
        DarkSlider sliderIdle;
        DarkNumberBox numBase;
        DarkNumberBox numDim;
        DarkNumberBox numIdle;
        DarkCheckBox checkFullscreen;
        DarkCheckBox checkAutostart;
        DarkCheckBox checkStartMin;
        DarkButton buttonRefresh;
        DarkButton buttonTest;
        DarkButton buttonInfo;
        DarkButton buttonLang;
        DarkSwitch switchAutomation;
        StatusLight statusLight;
        ToolTip toolTip;

        readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer();

        bool loading;
        bool syncing;
        bool updatingAutomation;
        bool savePending;

        public event EventHandler LanguageChanged;
        public event EventHandler HiddenToTray;

        public MainForm(Settings settings, Engine engine)
        {
            this.settings = settings;
            this.engine = engine;

            // Размеры заданы для 96 DPI и масштабируются один раз при создании окна.
            padLeft = Dpi.System(PadLeft);
            fieldLeft = Dpi.System(FieldLeft);
            fieldWidth = Dpi.System(FieldWidth);
            sliderWidth = Dpi.System(SliderWidth);
            numLeft = Dpi.System(NumLeft);
            numWidth = Dpi.System(NumWidth);
            unitLeft = Dpi.System(UnitLeft);
            unitWidth = Dpi.System(UnitWidth);
            rowPitch = Dpi.System(RowPitch);
            firstRow = Dpi.System(FirstRow);
            bottomTop = Dpi.System(BottomTop);
            bottomHeight = Dpi.System(BottomHeight);
            bottomGap = Dpi.System(BottomGap);
            infoButtonSize = Dpi.System(InfoButtonSize);
            testButtonWidth = Dpi.System(TestButtonWidth);

            // Ползунки меняются часто; сохраняем настройки после короткой паузы.
            saveTimer.Interval = 400;
            saveTimer.Tick += delegate
            {
                saveTimer.Stop();
                savePending = false;
                settings.Save();
            };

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

            int rowHeight = Dpi.System(30);
            int sliderHeight = Dpi.System(26);
            int checkHeight = Dpi.System(22);
            int statusHeight = Dpi.System(24);

            Text = "SecondDim";
            Font = Theme.Body;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            ClientSize = new Size(Dpi.System(514), Dpi.System(372));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            // Размеры уже умножены на Dpi.System, поэтому WinForms не масштабирует их повторно.
            AutoScaleMode = AutoScaleMode.None;
            Icon = AppIcon.Get();

            labelMonitor = MakeLabel(firstRow);
            selectMonitor = new DarkMultiSelect();
            selectMonitor.SetBounds(fieldLeft, firstRow, fieldWidth, rowHeight);
            selectMonitor.SelectionChanged += MonitorChanged;

            buttonRefresh = new DarkButton();
            buttonRefresh.DrawRefresh = true;
            buttonRefresh.SetBounds(fieldLeft + fieldWidth + Dpi.System(8), firstRow, rowHeight, rowHeight);
            buttonRefresh.Click += delegate { RefreshNow(); };
            toolTip.SetToolTip(buttonRefresh, Loc.T("monitor.refresh"));

            labelBase = MakeLabel(firstRow + rowPitch);
            sliderBase = new DarkSlider();
            sliderBase.Minimum = 1;
            sliderBase.Maximum = 100;
            sliderBase.SetBounds(fieldLeft, firstRow + rowPitch + Dpi.System(2), sliderWidth, sliderHeight);
            sliderBase.ValueChanged += SliderBaseChanged;

            numBase = new DarkNumberBox();
            numBase.Minimum = 1;
            numBase.Maximum = 100;
            numBase.SetBounds(numLeft, firstRow + rowPitch, numWidth, rowHeight);
            numBase.ValueChanged += NumberBaseChanged;
            labelBaseUnit = MakeUnitLabel(firstRow + rowPitch, "%");

            labelDim = MakeLabel(firstRow + rowPitch * 2);
            sliderDim = new DarkSlider();
            sliderDim.Minimum = 0;
            sliderDim.Maximum = 99;
            sliderDim.SetBounds(fieldLeft, firstRow + rowPitch * 2 + Dpi.System(2), sliderWidth, sliderHeight);
            sliderDim.ValueChanged += SliderDimChanged;

            numDim = new DarkNumberBox();
            numDim.Minimum = 0;
            numDim.Maximum = 99;
            numDim.SetBounds(numLeft, firstRow + rowPitch * 2, numWidth, rowHeight);
            numDim.ValueChanged += NumberDimChanged;
            labelDimUnit = MakeUnitLabel(firstRow + rowPitch * 2, "%");

            labelIdle = MakeLabel(firstRow + rowPitch * 3);
            sliderIdle = new DarkSlider();
            sliderIdle.Minimum = 5;
            sliderIdle.Maximum = 3600;
            sliderIdle.SmallChange = 10;
            sliderIdle.SoftScale = true;
            sliderIdle.SnapStep = 5;
            sliderIdle.SetBounds(fieldLeft, firstRow + rowPitch * 3 + Dpi.System(2), sliderWidth, sliderHeight);
            sliderIdle.ValueChanged += SliderIdleChanged;

            numIdle = new DarkNumberBox();
            numIdle.Minimum = 5;
            numIdle.Maximum = 3600;
            numIdle.Increment = 10;
            numIdle.SetBounds(numLeft, firstRow + rowPitch * 3, numWidth, rowHeight);
            numIdle.ValueChanged += NumberIdleChanged;
            labelIdleUnit = MakeUnitLabel(firstRow + rowPitch * 3, Loc.T("idle.unit"));

            checkFullscreen = new DarkCheckBox();
            checkFullscreen.SetBounds(padLeft, Dpi.System(220), Dpi.System(360), checkHeight);
            checkFullscreen.CheckedChanged += FullscreenChanged;

            // Разделитель отделяет настройку затемнения от автозапуска и трея.
            Panel separator = new Panel();
            separator.BackColor = Theme.Border;
            separator.AccessibleRole = AccessibleRole.Separator;
            separator.SetBounds(padLeft, Dpi.System(248), ClientSize.Width - padLeft * 2, Dpi.System(1));

            checkAutostart = new DarkCheckBox();
            checkAutostart.SetBounds(padLeft, Dpi.System(260), Dpi.System(300), checkHeight);
            checkAutostart.CheckedChanged += AutostartChanged;

            checkStartMin = new DarkCheckBox();
            checkStartMin.SetBounds(padLeft, Dpi.System(288), Dpi.System(300), checkHeight);
            checkStartMin.CheckedChanged += StartMinChanged;

            statusLight = new StatusLight();
            // Внутри StatusLight точка имеет отступ 4 px. Сдвигаем элемент,
            // чтобы левый край точки совпал с левым краем подписей.
            statusLight.SetBounds(padLeft - Dpi.System(4), Dpi.System(16),
                ClientSize.Width - padLeft * 2 + Dpi.System(4), statusHeight);

            buttonInfo = new DarkButton();
            buttonInfo.DrawInfo = true;
            buttonInfo.SetBounds(padLeft, bottomTop, infoButtonSize, bottomHeight);
            buttonInfo.Click += delegate { ShowInfo(); };

            buttonLang = new DarkButton();
            buttonLang.SetBounds(padLeft + infoButtonSize + bottomGap, bottomTop, Dpi.System(44), bottomHeight);
            buttonLang.Click += delegate { ToggleLanguage(); };

            buttonTest = new DarkButton();
            buttonTest.SetBounds(buttonLang.Right + bottomGap, bottomTop, testButtonWidth, bottomHeight);
            buttonTest.Click += delegate { engine.TestDim(); };

            switchAutomation = new DarkSwitch();
            switchAutomation.Checked = true;
            switchAutomation.CheckedChanged += AutomationChanged;
            switchAutomation.SetBounds(0, bottomTop, Dpi.System(100), bottomHeight);

            Controls.Add(labelMonitor);
            Controls.Add(selectMonitor);
            Controls.Add(buttonRefresh);
            Controls.Add(labelBase);
            Controls.Add(sliderBase);
            Controls.Add(numBase);
            Controls.Add(labelBaseUnit);
            Controls.Add(labelDim);
            Controls.Add(sliderDim);
            Controls.Add(numDim);
            Controls.Add(labelDimUnit);
            Controls.Add(labelIdle);
            Controls.Add(sliderIdle);
            Controls.Add(numIdle);
            Controls.Add(labelIdleUnit);
            Controls.Add(checkFullscreen);
            Controls.Add(separator);
            Controls.Add(checkAutostart);
            Controls.Add(checkStartMin);
            Controls.Add(statusLight);
            Controls.Add(buttonInfo);
            Controls.Add(buttonLang);
            Controls.Add(buttonTest);
            Controls.Add(switchAutomation);

            selectMonitor.TabIndex = 0;
            buttonRefresh.TabIndex = 1;
            sliderBase.TabIndex = 2;
            numBase.TabIndex = 3;
            sliderDim.TabIndex = 4;
            numDim.TabIndex = 5;
            sliderIdle.TabIndex = 6;
            numIdle.TabIndex = 7;
            checkFullscreen.TabIndex = 8;
            checkAutostart.TabIndex = 9;
            checkStartMin.TabIndex = 10;
            buttonInfo.TabIndex = 11;
            buttonLang.TabIndex = 12;
            buttonTest.TabIndex = 13;
            switchAutomation.TabIndex = 14;

            ResumeLayout(false);
        }

        Label MakeLabel(int top)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Font = Theme.Body;
            label.ForeColor = Theme.Text;
            label.BackColor = Color.Transparent;
            label.Location = new Point(padLeft, top + Dpi.System(6));
            return label;
        }

        Label MakeUnitLabel(int top, string text)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.Font = Theme.Body;
            label.ForeColor = Theme.Muted;
            label.BackColor = Color.Transparent;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.SetBounds(unitLeft, top, unitWidth, Dpi.System(30));
            label.Text = text;
            return label;
        }

        void LoadValues()
        {
            loading = true;
            try
            {
                RefreshMonitors();
                SyncValues();
                checkFullscreen.Checked = settings.FullscreenOnly;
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

        int CurrentBasePercent()
        {
            List<bool> states = selectMonitor.GetChecked();
            for (int i = 0; i < listedOptions.Count && i < states.Count; i++)
            {
                if (states[i] && listedOptions[i].Info != null)
                    return settings.GetBasePercent(listedOptions[i].Key);
            }
            return settings.BasePercent;
        }

        // Переносит значения из настроек в поля. Вызывающий код выставляет loading.
        void SyncValues()
        {
            int baseValue = CurrentBasePercent();
            if (sliderBase.Value != baseValue) sliderBase.Value = baseValue;
            if (numBase.Value != baseValue) numBase.Value = baseValue;

            int limit = Math.Max(0, baseValue - 1);
            if (sliderDim.Maximum != limit) sliderDim.Maximum = limit;
            if (numDim.Maximum != limit) numDim.Maximum = limit;
            int dimValue = Math.Min(settings.DimPercent, limit);
            if (sliderDim.Value != dimValue) sliderDim.Value = dimValue;
            if (numDim.Value != dimValue) numDim.Value = dimValue;

            if (sliderIdle.Value != settings.IdleSeconds) sliderIdle.Value = settings.IdleSeconds;
            if (numIdle.Value != settings.IdleSeconds) numIdle.Value = settings.IdleSeconds;
        }

        public void RefreshMonitors()
        {
            bool prev = loading;
            loading = true;
            try
            {
                string[] saved = settings.MonitorDeviceIds;
                List<MonitorInfo> list = MonitorList.Enumerate();
                List<MonitorInfo> chosen = MonitorPicker.PickMany(list, saved);
                List<MonitorOption> options = new List<MonitorOption>();
                List<string> labels = new List<string>();
                List<bool> states = new List<bool>();

                for (int i = 0; i < list.Count; i++)
                {
                    MonitorInfo info = list[i];
                    bool isChecked = false;
                    for (int j = 0; j < chosen.Count; j++)
                    {
                        if (ReferenceEquals(chosen[j], info))
                        {
                            isChecked = true;
                            break;
                        }
                    }
                    options.Add(new MonitorOption(info.Key, info));
                    labels.Add(new MonitorItem(info).ToString());
                    states.Add(isChecked);
                }

                if (saved != null)
                {
                    for (int i = 0; i < saved.Length; i++)
                    {
                        string key = saved[i];
                        if (string.IsNullOrEmpty(key)) continue;
                        bool present = false;
                        for (int j = 0; j < list.Count; j++)
                        {
                            if (MonitorPicker.Matches(list[j], key))
                            {
                                present = true;
                                break;
                            }
                        }
                        if (present) continue;
                        options.Add(new MonitorOption(key, null));
                        labels.Add(FormatMissingKey(key));
                        states.Add(true);
                    }
                }

                listedOptions = options;
                selectMonitor.SetItems(labels, states);
            }
            finally
            {
                loading = prev;
            }
        }

        static string FormatMissingKey(string key)
        {
            string hardware = MonitorList.ParseHardwareId(key);
            string name = hardware.Length > 0 ? hardware : key;
            if (name.StartsWith(@"\\.\", StringComparison.Ordinal)) name = name.Substring(4);
            return name + " — " + Loc.T("monitor.missing");
        }

        void RefreshNow()
        {
            RefreshMonitors();
            if (!engine.Busy) engine.Refresh();
            RefreshMonitors();
            UpdateStatus();
        }

        void MonitorChanged(object sender, EventArgs e)
        {
            if (loading) return;
            if (engine.Busy)
            {
                RefreshMonitors();
                UpdateStatus();
                return;
            }

            int fillBase = numBase.Value;
            List<bool> states = selectMonitor.GetChecked();
            List<string> keys = new List<string>();
            for (int i = 0; i < listedOptions.Count && i < states.Count; i++)
            {
                if (!states[i]) continue;
                MonitorOption option = listedOptions[i];
                keys.Add(option.Key);
                if (!settings.HasBasePercent(option.Key))
                    settings.SetBasePercent(option.Key, fillBase);
            }
            settings.MonitorDeviceIds = keys.ToArray();
            SaveNow();

            bool prev = loading;
            loading = true;
            try { SyncValues(); }
            finally { loading = prev; }

            engine.Resolve();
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
            int value = numBase.Value;
            settings.BasePercent = value;
            List<bool> states = selectMonitor.GetChecked();
            for (int i = 0; i < listedOptions.Count && i < states.Count; i++)
            {
                if (states[i]) settings.SetBasePercent(listedOptions[i].Key, value);
            }
            settings.TouchBase();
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
            SaveSoon();
        }

        void SliderDimChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { numDim.Value = sliderDim.Value; }
            finally { syncing = false; }
            settings.DimPercent = numDim.Value;
            SaveSoon();
        }

        void NumberDimChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { sliderDim.Value = numDim.Value; }
            finally { syncing = false; }
            settings.DimPercent = numDim.Value;
            SaveSoon();
        }

        void SliderIdleChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { numIdle.Value = sliderIdle.Value; }
            finally { syncing = false; }
            settings.IdleSeconds = numIdle.Value;
            SaveSoon();
        }

        void NumberIdleChanged(object sender, EventArgs e)
        {
            if (loading || syncing) return;
            syncing = true;
            try { sliderIdle.Value = numIdle.Value; }
            finally { syncing = false; }
            settings.IdleSeconds = numIdle.Value;
            SaveSoon();
        }

        void FullscreenChanged(object sender, EventArgs e)
        {
            if (loading) return;
            settings.FullscreenOnly = checkFullscreen.Checked;
            SaveNow();
        }

        void AutostartChanged(object sender, EventArgs e)
        {
            if (loading) return;
            settings.Autostart = checkAutostart.Checked;
            if (!Autostart.Apply(settings.Autostart, settings.StartMinimized))
            {
                settings.Autostart = Autostart.IsEnabled();
                SetCheckedSilently(checkAutostart, settings.Autostart);
                ShowAutostartError();
            }
            SaveNow();
        }

        void StartMinChanged(object sender, EventArgs e)
        {
            if (loading) return;
            settings.StartMinimized = checkStartMin.Checked;
            if (settings.Autostart && !Autostart.Apply(true, settings.StartMinimized))
            {
                settings.StartMinimized = Autostart.ReadStartMinimized();
                SetCheckedSilently(checkStartMin, settings.StartMinimized);
                if (!Autostart.IsEnabled())
                {
                    settings.Autostart = false;
                    SetCheckedSilently(checkAutostart, false);
                }
                ShowAutostartError();
            }
            SaveNow();
        }

        void SetCheckedSilently(DarkCheckBox box, bool value)
        {
            bool prev = loading;
            loading = true;
            try { box.Checked = value; }
            finally { loading = prev; }
        }

        void ShowAutostartError()
        {
            MessageBox.Show(this, Loc.T("error.autostart"), "SecondDim",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void AutomationChanged(object sender, EventArgs e)
        {
            if (updatingAutomation) return;
            engine.Paused = !switchAutomation.Checked;
        }

        void ToggleLanguage()
        {
            settings.Language = settings.Language == "en" ? "ru" : "en";
            Loc.Set(settings.Language);
            SaveNow();
            Log.Write("language " + settings.Language);
            ApplyLanguage();
            EventHandler handler = LanguageChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        void SaveSoon()
        {
            savePending = true;
            saveTimer.Stop();
            saveTimer.Start();
        }

        void SaveNow()
        {
            saveTimer.Stop();
            savePending = false;
            settings.Save();
        }

        public void FlushSettings()
        {
            if (savePending) SaveNow();
        }

        void ShowInfo()
        {
            using (InfoForm info = new InfoForm())
            {
                info.ShowDialog(this);
            }
        }

        public void ApplyLanguage()
        {
            bool en = settings.Language == "en";
            buttonLang.Text = en ? "RU" : "EN";
            toolTip.SetToolTip(buttonLang, Loc.T(en ? "lang.to.ru" : "lang.to.en"));
            toolTip.SetToolTip(buttonRefresh, Loc.T("monitor.refresh"));
            toolTip.SetToolTip(buttonInfo, Loc.T("info.tooltip"));

            labelMonitor.Text = Loc.T("monitor.label");
            labelBase.Text = Loc.T("base.label");
            labelDim.Text = Loc.T("dim.label");
            labelIdle.Text = Loc.T("idle.label");
            labelIdleUnit.Text = Loc.T("idle.unit");
            checkFullscreen.Text = Loc.T("fullscreen.check");
            checkAutostart.Text = Loc.T("autostart.check");
            checkStartMin.Text = Loc.T("startmin.check");
            buttonTest.Text = Loc.T("test.button");
            switchAutomation.Text = Loc.T("automation.label");
            switchAutomation.AccessibleName = Loc.T("automation.label");
            toolTip.SetToolTip(switchAutomation, Loc.T("automation.tooltip"));
            toolTip.SetToolTip(checkFullscreen, Loc.T("fullscreen.tooltip"));

            selectMonitor.AccessibleName = Loc.T("monitor.label");
            sliderBase.AccessibleName = Loc.T("base.label");
            numBase.SetAccessibleLabel(Loc.T("base.label"));
            sliderDim.AccessibleName = Loc.T("dim.label");
            numDim.SetAccessibleLabel(Loc.T("dim.label"));
            sliderIdle.AccessibleName = Loc.T("idle.label");
            numIdle.SetAccessibleLabel(Loc.T("idle.label"));
            checkFullscreen.AccessibleName = Loc.T("fullscreen.check");
            checkAutostart.AccessibleName = Loc.T("autostart.check");
            checkStartMin.AccessibleName = Loc.T("startmin.check");
            buttonRefresh.AccessibleName = Loc.T("monitor.refresh");
            buttonInfo.AccessibleName = Loc.T("info.tooltip");
            buttonLang.AccessibleName = Loc.T(en ? "lang.to.ru" : "lang.to.en");
            buttonTest.AccessibleName = Loc.T("test.button");
            UpdateAutomationSwitch();

            bool prevLoading = loading;
            loading = true;
            try
            {
                // RefreshMonitors отмечает мониторы по ключам из настроек.
                RefreshMonitors();
            }
            finally
            {
                loading = prevLoading;
            }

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
            int width = switchAutomation.GetPreferredSize(Size.Empty).Width;
            switchAutomation.SetBounds(ClientSize.Width - padLeft - width, bottomTop, width, bottomHeight);
        }

        void UpdateAutomationSwitch()
        {
            updatingAutomation = true;
            try { switchAutomation.Checked = !engine.Paused; }
            finally { updatingAutomation = false; }
        }

        void UpdateStatus()
        {
            bool busy = engine.Busy;
            selectMonitor.Enabled = !busy;
            buttonTest.Enabled = engine.HasMonitor && !busy;

            string error = engine.LastError;
            if (error != null)
            {
                string text = Loc.T(error);
                statusLight.Text = text;
                statusLight.AccessibleName = text;
                statusLight.ForeColor = Theme.Error;
                statusLight.LampColor = Theme.Error;
                statusLight.LampOn = false;
                toolTip.SetToolTip(statusLight, text);
                return;
            }

            statusLight.ForeColor = Theme.Text;
            toolTip.SetToolTip(statusLight, null);

            string state;
            bool dimmed = false;
            if (!engine.HasMonitor)
            {
                state = Loc.T("state.nomonitor");
                statusLight.LampColor = Theme.Error;
            }
            else if (engine.Paused)
            {
                state = Loc.T("state.paused");
                statusLight.LampColor = Theme.Muted;
            }
            else if (engine.Dimmed)
            {
                state = Loc.T("state.dimmed");
                statusLight.LampColor = Theme.Accent;
                dimmed = true;
            }
            else
            {
                state = Loc.T("state.normal");
                statusLight.LampColor = Theme.Muted;
            }

            statusLight.LampOn = dimmed;
            statusLight.Text = state;
            statusLight.AccessibleName = state;
        }

        void EngineChanged(object sender, EventArgs e)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new EventHandler(EngineChanged), sender, e);
                return;
            }
            if (!loading)
            {
                loading = true;
                try { SyncValues(); }
                finally { loading = false; }
            }
            UpdateStatus();
            UpdateAutomationSwitch();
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
                EventHandler handler = HiddenToTray;
                if (handler != null) handler(this, EventArgs.Empty);
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DarkTitleBar.Enable(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LayoutBottomButtons();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                saveTimer.Stop();
                if (savePending) settings.Save();
                savePending = false;
                saveTimer.Dispose();
                if (toolTip != null) toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
