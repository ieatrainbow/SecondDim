using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Text;

namespace SecondDim.Tests
{
    internal static class SettingsTests
    {
        public static void Run()
        {
            Defaults();
            PartialJson();
            Bounds();
            MonitorMaximum();
            MonitorLists();
            Migration();
            Bom();
            RoundTrip();
            FileRoundTrip();
            CorruptFile();
            AutostartCommand();
            BrokenJson();
        }

        static Settings Parse(string json)
        {
            using (MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                return Settings.FromJson(stream);
            }
        }

        static void Defaults()
        {
            Settings s = Parse("{}");
            TestProgram.Equal(35, s.BasePercent, "default base");
            TestProgram.Equal(15, s.DimPercent, "default dim");
            TestProgram.Equal(120, s.IdleSeconds, "default idle");
            TestProgram.Equal(true, s.FullscreenOnly, "default fullscreen only");
            TestProgram.Equal(2000, s.RampMs, "default ramp");
            TestProgram.Equal(false, s.Autostart, "default autostart");
            TestProgram.Equal(false, s.StartMinimized, "default start minimized");
            TestProgram.Equal(false, s.CloseHintShown, "default close hint");
            TestProgram.Equal("ru", s.Language, "default language");
            TestProgram.Check(s.MonitorDeviceIds == null, "default monitor list unconfigured");
            TestProgram.NotNull(s.MonitorBases, "default monitor bases list");
            TestProgram.Equal(0, s.MonitorBases.Count, "default monitor bases empty");
            TestProgram.NotNull(s.MonitorScales, "default monitor scales list");
            TestProgram.Equal(0, s.MonitorScales.Count, "default monitor scales empty");
            TestProgram.Check(s.MonitorDeviceId == null, "default legacy monitor omitted");

            Settings plain = new Settings();
            TestProgram.Equal(35, plain.BasePercent, "new settings base");
            TestProgram.Equal(15, plain.DimPercent, "new settings dim");
            TestProgram.Equal(120, plain.IdleSeconds, "new settings idle");
            TestProgram.Equal(2000, plain.RampMs, "new settings ramp");
            TestProgram.Equal("ru", plain.Language, "new settings language");
            TestProgram.Check(plain.MonitorDeviceIds == null, "new settings unconfigured monitors");
        }

        static void PartialJson()
        {
            Settings s = Parse(@"{""Language"":""en""}");
            TestProgram.Equal("en", s.Language, "partial language");
            TestProgram.Equal(35, s.BasePercent, "partial base");
            TestProgram.Equal(15, s.DimPercent, "partial dim");
            TestProgram.Equal(120, s.IdleSeconds, "partial idle");
            TestProgram.Equal(true, s.FullscreenOnly, "partial fullscreen only");
            TestProgram.Equal(2000, s.RampMs, "partial ramp");

            Settings b = Parse(@"{""BasePercent"":50}");
            TestProgram.Equal(50, b.BasePercent, "partial base value");
            TestProgram.Equal(15, b.DimPercent, "partial base keeps dim");
            TestProgram.Equal(120, b.IdleSeconds, "partial base keeps idle");
            TestProgram.Equal(true, b.FullscreenOnly, "partial base keeps fullscreen only");
            TestProgram.Equal("ru", b.Language, "partial base keeps language");

            Settings focus = Parse(@"{""FullscreenOnly"":false}");
            TestProgram.Equal(false, focus.FullscreenOnly, "fullscreen only off");
            TestProgram.Equal(35, focus.BasePercent, "fullscreen only keeps base");
        }

        static void Bounds()
        {
            Settings low = Parse(@"{""BasePercent"":0,""DimPercent"":-5,""IdleSeconds"":1,""RampMs"":-1,""Language"":""de""}");
            TestProgram.Equal(1, low.BasePercent, "base lower bound");
            TestProgram.Equal(0, low.DimPercent, "dim lower bound");
            TestProgram.Equal(5, low.IdleSeconds, "idle lower bound");
            TestProgram.Equal(0, low.RampMs, "ramp lower bound");
            TestProgram.Equal("ru", low.Language, "unknown language");

            Settings high = Parse(@"{""BasePercent"":101,""DimPercent"":100,""IdleSeconds"":7200,""RampMs"":20000}");
            TestProgram.Equal(100, high.BasePercent, "base upper bound");
            TestProgram.Equal(99, high.DimPercent, "dim below base");
            TestProgram.Equal(3600, high.IdleSeconds, "idle upper bound");
            TestProgram.Equal(10000, high.RampMs, "ramp upper bound");

            Settings equal = Parse(@"{""BasePercent"":50,""DimPercent"":50}");
            TestProgram.Equal(49, equal.DimPercent, "dim equal to base");

            Settings empty = Parse(@"{""MonitorDeviceId"":null}");
            TestProgram.Check(empty.MonitorDeviceId == null, "null legacy monitor");
            TestProgram.Check(empty.MonitorDeviceIds == null, "null legacy monitor keeps list unconfigured");
        }

        static void MonitorMaximum()
        {
            Settings valid = Parse(@"{""MonitorMaxKey"":""MON1"",""MonitorMax"":255}");
            TestProgram.Equal(255, valid.GetMonitorMax("MON1"), "legacy monitor max migrated");
            TestProgram.Check(valid.MonitorMaxKey == null, "legacy monitor max key cleared");
            TestProgram.Equal(0, valid.MonitorMax, "legacy monitor max cleared");

            Settings low = Parse(@"{""MonitorMaxKey"":""MON1"",""MonitorMax"":-1}");
            TestProgram.Equal(0, low.GetMonitorMax("MON1"), "monitor max lower bound");

            Settings high = Parse(@"{""MonitorMaxKey"":""MON1"",""MonitorMax"":65536}");
            TestProgram.Equal(0, high.GetMonitorMax("MON1"), "monitor max upper bound");

            Settings limit = Parse(@"{""MonitorMaxKey"":""MON1"",""MonitorMax"":65535}");
            TestProgram.Equal(65535, limit.GetMonitorMax("MON1"), "monitor max 16 bit limit");

            Settings nullKey = Parse(@"{""MonitorMaxKey"":null}");
            TestProgram.Check(nullKey.MonitorMaxKey == null, "null monitor max key");
        }

        static void MonitorLists()
        {
            Settings s = Parse(@"{""MonitorDeviceIds"":[""A"","""",""a"",""B""]," +
                @"""MonitorBases"":[{""Key"":""A"",""Percent"":0},{""Key"":""B"",""Percent"":120},{""Key"":""A"",""Percent"":50}]," +
                @"""MonitorScales"":[{""Key"":""A"",""Max"":0},{""Key"":""B"",""Max"":70000},{""Key"":""B"",""Max"":300}]}");
            TestProgram.Equal(2, s.MonitorDeviceIds.Length, "monitor ids deduplicated");
            TestProgram.Equal("A", s.MonitorDeviceIds[0], "monitor id first");
            TestProgram.Equal("B", s.MonitorDeviceIds[1], "monitor id second");
            TestProgram.Equal(50, s.GetBasePercent("A"), "base duplicate last");
            TestProgram.Equal(100, s.GetBasePercent("B"), "base upper bound");
            TestProgram.Equal(35, s.GetBasePercent("missing"), "base fallback default");
            TestProgram.Equal(300, s.GetMonitorMax("B"), "scale duplicate last");
            TestProgram.Equal(0, s.GetMonitorMax("A"), "scale zero rejected");
            TestProgram.Equal(0, s.GetMonitorMax("missing"), "scale fallback zero");

            Settings edit = new Settings();
            TestProgram.Check(!edit.HasBasePercent("MON1"), "base missing before set");
            edit.SetBasePercent("MON1", 0);
            TestProgram.Check(edit.HasBasePercent("MON1"), "base present after set");
            TestProgram.Equal(1, edit.GetBasePercent("MON1"), "base set lower bound");
            edit.SetBasePercent("mon1", 200);
            TestProgram.Equal(100, edit.GetBasePercent("MON1"), "base set upper bound and case-insensitive");
            edit.SetMonitorMax("MON1", 400);
            TestProgram.Equal(400, edit.GetMonitorMax("MON1"), "monitor scale set");
            edit.SetMonitorMax("MON1", 0);
            TestProgram.Equal(400, edit.GetMonitorMax("MON1"), "monitor scale zero ignored");
            edit.SetMonitorMax("MON1", 0x10000);
            TestProgram.Equal(400, edit.GetMonitorMax("MON1"), "monitor scale above limit ignored");

            Settings empty = Parse(@"{""MonitorDeviceIds"":[]}");
            TestProgram.NotNull(empty.MonitorDeviceIds, "empty selection stays configured");
            TestProgram.Equal(0, empty.MonitorDeviceIds.Length, "empty selection length");
        }

        static void Migration()
        {
            Settings old = Parse(@"{""MonitorDeviceId"":""MON1"",""MonitorMaxKey"":""MON1"",""MonitorMax"":255," +
                @"""BasePercent"":40,""DimPercent"":12,""MonitorBases"":[],""MonitorScales"":[]}");
            TestProgram.NotNull(old.MonitorDeviceIds, "migration creates list");
            TestProgram.Equal(1, old.MonitorDeviceIds.Length, "migration list length");
            TestProgram.Equal("MON1", old.MonitorDeviceIds[0], "migration monitor key");
            TestProgram.Equal(40, old.GetBasePercent("MON1"), "migration base");
            TestProgram.Equal(255, old.GetMonitorMax("MON1"), "migration max");
            TestProgram.Check(old.MonitorDeviceId == null, "migration clears legacy monitor");
            TestProgram.Check(old.MonitorMaxKey == null, "migration clears legacy max key");
            TestProgram.Equal(0, old.MonitorMax, "migration clears legacy max");

            string dir = TempFolder();
            try
            {
                string path = Path.Combine(dir, "settings.json");
                old.SaveTo(path);
                string text = File.ReadAllText(path);
                TestProgram.Check(text.IndexOf("\"MonitorDeviceId\"", StringComparison.Ordinal) < 0,
                    "saved settings omit legacy monitor field");
                TestProgram.Check(text.IndexOf("\"MonitorMaxKey\"", StringComparison.Ordinal) < 0,
                    "saved settings omit legacy max key");
                TestProgram.Check(text.IndexOf("\"MonitorDeviceIds\"", StringComparison.Ordinal) >= 0,
                    "saved settings contain monitor list");
                TestProgram.Check(text.IndexOf("\"MonitorBases\"", StringComparison.Ordinal) >= 0,
                    "saved settings contain monitor bases");
                Settings copy = Settings.Load(path);
                TestProgram.Equal("MON1", copy.MonitorDeviceIds[0], "migrated file monitor");
                TestProgram.Equal(40, copy.GetBasePercent("MON1"), "migrated file base");
                TestProgram.Equal(255, copy.GetMonitorMax("MON1"), "migrated file max");
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        static void Bom()
        {
            byte[] json = Encoding.UTF8.GetBytes(@"{""BasePercent"":44}");
            byte[] preamble = new UTF8Encoding(true).GetPreamble();
            byte[] data = new byte[preamble.Length + json.Length];
            Buffer.BlockCopy(preamble, 0, data, 0, preamble.Length);
            Buffer.BlockCopy(json, 0, data, preamble.Length, json.Length);

            using (MemoryStream stream = new MemoryStream(data))
            {
                Settings s = Settings.FromJson(stream);
                TestProgram.Equal(44, s.BasePercent, "BOM json");
            }
        }

        static void RoundTrip()
        {
            Settings original = new Settings();
            original.MonitorDeviceIds = new string[] { "MON1", "MON2" };
            original.SetBasePercent("MON1", 42);
            original.SetBasePercent("MON2", 64);
            original.SetMonitorMax("MON1", 255);
            original.SetMonitorMax("MON2", 1000);
            original.BasePercent = 42;
            original.DimPercent = 12;
            original.IdleSeconds = 300;
            original.FullscreenOnly = false;
            original.RampMs = 1500;
            original.Autostart = true;
            original.StartMinimized = true;
            original.CloseHintShown = true;
            original.Language = "en";

            using (MemoryStream stream = new MemoryStream())
            {
                Settings.WriteJson(original, stream);
                stream.Position = 0;
                Settings copy = Settings.FromJson(stream);

                TestProgram.Equal(2, copy.MonitorDeviceIds.Length, "round-trip monitor count");
                TestProgram.Equal("MON1", copy.MonitorDeviceIds[0], "round-trip monitor 1");
                TestProgram.Equal("MON2", copy.MonitorDeviceIds[1], "round-trip monitor 2");
                TestProgram.Equal(42, copy.GetBasePercent("MON1"), "round-trip base 1");
                TestProgram.Equal(64, copy.GetBasePercent("MON2"), "round-trip base 2");
                TestProgram.Equal(255, copy.GetMonitorMax("MON1"), "round-trip max 1");
                TestProgram.Equal(1000, copy.GetMonitorMax("MON2"), "round-trip max 2");
                TestProgram.Equal(original.BasePercent, copy.BasePercent, "round-trip base default");
                TestProgram.Equal(original.DimPercent, copy.DimPercent, "round-trip dim");
                TestProgram.Equal(original.IdleSeconds, copy.IdleSeconds, "round-trip idle");
                TestProgram.Equal(original.FullscreenOnly, copy.FullscreenOnly, "round-trip fullscreen only");
                TestProgram.Equal(original.RampMs, copy.RampMs, "round-trip ramp");
                TestProgram.Equal(original.Autostart, copy.Autostart, "round-trip autostart");
                TestProgram.Equal(original.StartMinimized, copy.StartMinimized, "round-trip start minimized");
                TestProgram.Equal(original.CloseHintShown, copy.CloseHintShown, "round-trip close hint");
                TestProgram.Equal(original.Language, copy.Language, "round-trip language");
            }
        }

        static string TempFolder()
        {
            string dir = Path.Combine(Path.GetTempPath(), "SecondDimTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        static void FileRoundTrip()
        {
            string dir = TempFolder();
            try
            {
                string path = Path.Combine(dir, "settings.json");
                Settings original = new Settings();
                original.MonitorDeviceIds = new string[] { "MON1", "MON2" };
                original.BasePercent = 42;
                original.DimPercent = 12;
                original.SetBasePercent("MON1", 42);
                original.SetBasePercent("MON2", 55);
                original.SetMonitorMax("MON1", 255);
                original.FullscreenOnly = false;
                original.Language = "en";
                original.SaveTo(path);

                TestProgram.Check(File.Exists(path), "settings file saved");
                TestProgram.Check(File.ReadAllText(path).IndexOf('\n') >= 0, "settings json indent");

                Settings copy = Settings.Load(path);
                TestProgram.Equal(42, copy.BasePercent, "file round-trip base");
                TestProgram.Equal(12, copy.DimPercent, "file round-trip dim");
                TestProgram.Equal(2, copy.MonitorDeviceIds.Length, "file round-trip monitor count");
                TestProgram.Equal(55, copy.GetBasePercent("MON2"), "file round-trip monitor base");
                TestProgram.Equal(255, copy.GetMonitorMax("MON1"), "file round-trip max");
                TestProgram.Equal(false, copy.FullscreenOnly, "file round-trip fullscreen only");
                TestProgram.Equal("en", copy.Language, "file round-trip language");
                TestProgram.Check(!copy.LoadFailed, "file round-trip not failed");
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        static void CorruptFile()
        {
            string dir = TempFolder();
            try
            {
                string path = Path.Combine(dir, "settings.json");
                File.WriteAllText(path, "{oops");

                Settings broken = Settings.Load(path);
                TestProgram.Check(broken.LoadFailed, "corrupt settings flagged");
                TestProgram.Equal(35, broken.BasePercent, "corrupt settings default base");
                TestProgram.Check(!File.Exists(path), "corrupt settings moved away");
                TestProgram.Check(File.Exists(path + ".bad"), "corrupt settings backup");

                Settings replacement = new Settings();
                replacement.BasePercent = 50;
                replacement.SaveTo(path);
                TestProgram.Check(File.Exists(path), "settings recreated");

                Settings loaded = Settings.Load(path);
                TestProgram.Equal(50, loaded.BasePercent, "recreated settings load");
                TestProgram.Check(!loaded.LoadFailed, "recreated settings not failed");
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        static void AutostartCommand()
        {
            string plain = Autostart.BuildCommand(false);
            TestProgram.Check(plain.StartsWith("\"", StringComparison.Ordinal), "autostart command opens quote");
            TestProgram.Check(plain.EndsWith("\"", StringComparison.Ordinal), "autostart command closes quote");
            TestProgram.Check(plain.IndexOf("--tray", StringComparison.Ordinal) < 0,
                "autostart command without tray");

            string tray = Autostart.BuildCommand(true);
            TestProgram.Check(tray.StartsWith("\"", StringComparison.Ordinal), "tray command opens quote");
            TestProgram.Check(tray.EndsWith("\" --tray", StringComparison.Ordinal),
                "tray command adds the argument");
        }

        static void BrokenJson()
        {
            bool threw = false;
            try
            {
                Parse("{oops");
            }
            catch (SerializationException)
            {
                threw = true;
            }
            TestProgram.Check(threw, "broken json throws");
        }
    }
}
