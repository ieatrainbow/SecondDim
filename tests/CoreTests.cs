using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;

namespace SecondDim.Tests
{
    internal static class CoreTests
    {
        public static void Run()
        {
            HardwareId();
            MonitorKeys();
            MonitorPick();
            RawValues();
            VcpReading();
            RampSteps();
            DimCondition();
            FullscreenBounds();
            Locations();
        }

        static void HardwareId()
        {
            TestProgram.Equal("DELA1B2",
                MonitorList.ParseHardwareId(@"MONITOR\DELA1B2\{4d36e96e-e325-11ce-bfc1-08002be10318}"),
                "hardware id");
            TestProgram.Equal("", MonitorList.ParseHardwareId(""), "empty hardware id");
            TestProgram.Equal("", MonitorList.ParseHardwareId("MONITOR"), "hardware id without slash");
        }

        static void MonitorKeys()
        {
            MonitorInfo withId = new MonitorInfo();
            withId.DeviceId = @"MONITOR\DELA1B2\{4d36e96e-e325-11ce-bfc1-08002be10318}";
            withId.DeviceName = @"\\.\DISPLAY1";
            TestProgram.Equal(withId.DeviceId, withId.Key, "monitor key uses device id");

            MonitorInfo withoutId = new MonitorInfo();
            withoutId.DeviceName = @"\\.\DISPLAY2";
            TestProgram.Equal(withoutId.DeviceName, withoutId.Key, "monitor key falls back to device name");
        }

        static void MonitorPick()
        {
            MonitorInfo primary = Monitor("PRIMARY", @"\\.\DISPLAY1", true);
            MonitorInfo secondary = Monitor("SECOND", @"\\.\DISPLAY2", false);
            MonitorInfo third = Monitor("THIRD", @"\\.\DISPLAY3", false);
            List<MonitorInfo> all = new List<MonitorInfo>();
            all.Add(primary);
            all.Add(secondary);
            all.Add(third);

            List<MonitorInfo> defaults = MonitorPicker.PickMany(all, null);
            TestProgram.Equal(1, defaults.Count, "pick default count");
            TestProgram.Check(ReferenceEquals(secondary, defaults[0]),
                "pick first non-primary without saved keys");

            List<MonitorInfo> one = MonitorPicker.PickMany(all, new string[] { primary.DeviceId });
            TestProgram.Equal(1, one.Count, "pick saved device id count");
            TestProgram.Check(ReferenceEquals(primary, one[0]), "pick saved device id");

            List<MonitorInfo> many = MonitorPicker.PickMany(all,
                new string[] { secondary.DeviceName, third.DeviceId, "missing" });
            TestProgram.Equal(2, many.Count, "pick several saved keys");
            TestProgram.Check(ReferenceEquals(secondary, many[0]), "pick saved device name");
            TestProgram.Check(ReferenceEquals(third, many[1]), "pick second saved monitor");

            List<MonitorInfo> missing = MonitorPicker.PickMany(all, new string[] { "missing" });
            TestProgram.Equal(0, missing.Count, "missing saved monitor stays missing");

            List<MonitorInfo> none = MonitorPicker.PickMany(all, new string[0]);
            TestProgram.Equal(0, none.Count, "empty selection picks nothing");

            TestProgram.Equal(0, MonitorPicker.PickMany(new List<MonitorInfo>(), null).Count,
                "pick from empty list");

            List<MonitorInfo> onlyPrimary = new List<MonitorInfo>();
            onlyPrimary.Add(primary);
            List<MonitorInfo> primaryDefault = MonitorPicker.PickMany(onlyPrimary, null);
            TestProgram.Equal(1, primaryDefault.Count, "pick primary default count");
            TestProgram.Check(ReferenceEquals(primary, primaryDefault[0]),
                "pick primary when it is the only monitor");

            TestProgram.Check(MonitorPicker.Matches(primary, primary.DeviceId), "match device id");
            TestProgram.Check(MonitorPicker.Matches(secondary, secondary.DeviceName), "match device name");
            TestProgram.Check(!MonitorPicker.Matches(primary, "missing"), "match missing key");
        }

        static MonitorInfo Monitor(string deviceId, string deviceName, bool primary)
        {
            MonitorInfo info = new MonitorInfo();
            info.DeviceId = deviceId;
            info.DeviceName = deviceName;
            info.IsPrimary = primary;
            return info;
        }

        static void RawValues()
        {
            TestProgram.Equal(35u, Brightness.ToRaw(35, 100), "raw 35 of 100");
            TestProgram.Equal(128u, Brightness.ToRaw(50, 255), "raw 50 of 255");
            TestProgram.Equal(30u, Brightness.ToRaw(15, 200), "raw 15 of 200");
            TestProgram.Equal(0u, Brightness.ToRaw(0, 100), "raw 0");
            TestProgram.Equal(100u, Brightness.ToRaw(100, 100), "raw 100");
        }

        static void VcpReading()
        {
            TestProgram.Check(Brightness.ValidReading(50, 100), "vcp reading valid");
            TestProgram.Check(Brightness.ValidReading(0, 100), "vcp reading zero current");
            TestProgram.Check(!Brightness.ValidReading(101, 100), "vcp current above maximum");
            TestProgram.Check(!Brightness.ValidReading(0, 0), "vcp zero maximum");
            TestProgram.Check(!Brightness.ValidReading(0xFFFFFFFF, 0xFFFFFFFF), "vcp all ones rejected");
            TestProgram.Check(!Brightness.ValidReading(50, 0x10000), "vcp maximum above 16 bit");
            TestProgram.Check(Brightness.ValidReading(50, 0xFFFF), "vcp maximum 16 bit");
        }

        static void RampSteps()
        {
            TestProgram.Equal(40, Brightness.RampSteps(2000), "ramp steps 2000");
            TestProgram.Equal(40, Brightness.RampSteps(10000), "ramp steps 10000");
            TestProgram.Equal(5, Brightness.RampSteps(200), "ramp steps 200");
            TestProgram.Equal(4, Brightness.RampSteps(100), "ramp steps 100");
            TestProgram.Equal(4, Brightness.RampSteps(0), "ramp steps 0");
        }

        static void DimCondition()
        {
            Func<bool> outside = delegate { return true; };
            TestProgram.Check(Engine.ShouldDim(false, false, 120000, 120, true, outside), "dim when idle");
            TestProgram.Check(Engine.ShouldDim(false, false, 119999, 120, true, outside) == false, "dim before idle");
            TestProgram.Check(Engine.ShouldDim(true, false, 120000, 120, true, outside) == false, "dim when paused");
            TestProgram.Check(Engine.ShouldDim(false, true, 120000, 120, true, outside) == false, "dim with foreground");
            TestProgram.Check(Engine.ShouldDim(false, false, 120000, 120, true,
                delegate { return false; }) == false, "dim without fullscreen");

            TestProgram.Check(Engine.ShouldDim(false, false, 120000, 120, false,
                delegate { return false; }), "dim without fullscreen option");
            TestProgram.Check(Engine.ShouldDim(false, false, 119999, 120, false,
                delegate { return false; }) == false, "fullscreen option off before idle");
            TestProgram.Check(Engine.ShouldDim(true, false, 120000, 120, false,
                delegate { return false; }) == false, "fullscreen option off when paused");

            bool called = false;
            Func<bool> track = delegate
            {
                called = true;
                return true;
            };
            Engine.ShouldDim(true, false, 0, 120, true, track);
            TestProgram.Check(!called, "fullscreen check skipped when paused");

            called = false;
            Engine.ShouldDim(false, false, 120000, 120, false, track);
            TestProgram.Check(!called, "fullscreen check skipped when option is off");
        }

        static void FullscreenBounds()
        {
            Native.RECT monitor = Rect(0, 0, 1920, 1080);

            TestProgram.Check(ActivityWatcher.CoversMonitor(Rect(0, 0, 1920, 1080), monitor), "fullscreen exact");
            TestProgram.Check(ActivityWatcher.CoversMonitor(Rect(9, 5, 1911, 1075), monitor), "fullscreen 99 percent");
            TestProgram.Check(!ActivityWatcher.CoversMonitor(Rect(10, 6, 1910, 1074), monitor), "fullscreen below 99 percent");
            TestProgram.Check(!ActivityWatcher.CoversMonitor(Rect(48, 27, 1872, 1053), monitor), "fullscreen work area rejected");
            TestProgram.Check(!ActivityWatcher.CoversMonitor(Rect(0, 0, 1920, 1032), monitor), "fullscreen without taskbar area rejected");
            TestProgram.Check(!ActivityWatcher.CoversMonitor(Rect(0, 0, 1000, 1000), monitor), "fullscreen too small");
            TestProgram.Check(ActivityWatcher.CoversMonitor(Rect(1, 0, 1920, 1080), monitor), "fullscreen one pixel offset");
            TestProgram.Check(!ActivityWatcher.CoversMonitor(Rect(200, 0, 1920, 1080), monitor), "fullscreen shifted too far");
            TestProgram.Check(ActivityWatcher.CoversMonitor(Rect(-10, -10, 1930, 1090), monitor), "fullscreen larger than monitor");
            TestProgram.Check(!ActivityWatcher.CoversMonitor(Rect(0, 0, 0, 0), monitor), "fullscreen empty monitor");
        }

        static Native.RECT Rect(int left, int top, int right, int bottom)
        {
            Native.RECT rect = new Native.RECT();
            rect.Left = left;
            rect.Top = top;
            rect.Right = right;
            rect.Bottom = bottom;
            return rect;
        }

        static void Locations()
        {
            Dictionary<string, string> ru = Dictionary("Ru");
            Dictionary<string, string> en = Dictionary("En");
            if (ru == null || en == null) return;

            TestProgram.Equal(ru.Count, en.Count, "RU/EN key count");
            foreach (string key in ru.Keys)
            {
                TestProgram.Check(!string.IsNullOrEmpty(ru[key]), "RU value " + key);
                if (!en.ContainsKey(key))
                {
                    TestProgram.Check(false, "EN key " + key);
                    continue;
                }
                TestProgram.Check(!string.IsNullOrEmpty(en[key]), "EN value " + key);
                TestProgram.Equal(Placeholders(ru[key]), Placeholders(en[key]), "placeholders " + key);
            }

            Loc.Set("en");
            TestProgram.Equal("Monitors", Loc.T("monitor.label"), "EN lookup");
            Loc.Set("ru");
            TestProgram.Equal("Мониторы", Loc.T("monitor.label"), "RU lookup");
            Loc.Set("de");
            TestProgram.Equal("ru", Loc.Language, "unknown language falls back");
            TestProgram.Equal("unknown.key", Loc.T("unknown.key"), "unknown key");

            string[] tips = { "tray.tip.normal", "tray.tip.dimmed", "tray.tip.paused", "tray.tip.off" };
            Loc.Set("ru");
            for (int i = 0; i < tips.Length; i++)
            {
                TestProgram.Check(Loc.T(tips[i]).Length <= 63, "tray text length ru " + tips[i]);
            }
            Loc.Set("en");
            for (int i = 0; i < tips.Length; i++)
            {
                TestProgram.Check(Loc.T(tips[i]).Length <= 63, "tray text length en " + tips[i]);
            }
            Loc.Set("ru");
        }

        static Dictionary<string, string> Dictionary(string field)
        {
            FieldInfo info = typeof(Loc).GetField(field, BindingFlags.NonPublic | BindingFlags.Static);
            TestProgram.NotNull(info, "Loc." + field);
            if (info == null) return null;
            Dictionary<string, string> value = info.GetValue(null) as Dictionary<string, string>;
            TestProgram.NotNull(value, "Loc." + field + " value");
            return value;
        }

        static string Placeholders(string value)
        {
            MatchCollection matches = Regex.Matches(value, @"\{[^}]+\}");
            List<string> list = new List<string>();
            foreach (Match match in matches) list.Add(match.Value);
            list.Sort(StringComparer.Ordinal);
            return string.Join(",", list.ToArray());
        }
    }
}
