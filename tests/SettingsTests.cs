using System;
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
            TestProgram.Equal("", s.MonitorDeviceId, "default monitor");
            TestProgram.Equal("", s.MonitorMaxKey, "default monitor max key");
            TestProgram.Equal(0, s.MonitorMax, "default monitor max");

            Settings plain = new Settings();
            TestProgram.Equal(35, plain.BasePercent, "new settings base");
            TestProgram.Equal(15, plain.DimPercent, "new settings dim");
            TestProgram.Equal(120, plain.IdleSeconds, "new settings idle");
            TestProgram.Equal(2000, plain.RampMs, "new settings ramp");
            TestProgram.Equal("ru", plain.Language, "new settings language");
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
            TestProgram.Equal("", empty.MonitorDeviceId, "null monitor");
        }

        static void MonitorMaximum()
        {
            Settings valid = Parse(@"{""MonitorMaxKey"":""MON1"",""MonitorMax"":255}");
            TestProgram.Equal("MON1", valid.MonitorMaxKey, "monitor max key");
            TestProgram.Equal(255, valid.MonitorMax, "monitor max value");

            Settings low = Parse(@"{""MonitorMax"":-1}");
            TestProgram.Equal(0, low.MonitorMax, "monitor max lower bound");

            Settings high = Parse(@"{""MonitorMax"":65536}");
            TestProgram.Equal(0, high.MonitorMax, "monitor max upper bound");

            Settings limit = Parse(@"{""MonitorMax"":65535}");
            TestProgram.Equal(65535, limit.MonitorMax, "monitor max 16 bit limit");

            Settings nullKey = Parse(@"{""MonitorMaxKey"":null}");
            TestProgram.Equal("", nullKey.MonitorMaxKey, "null monitor max key");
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
            original.MonitorDeviceId = @"MONITOR\DELA1B2\{00000000-0000-0000-0000-000000000000}";
            original.MonitorMaxKey = "MON1";
            original.MonitorMax = 255;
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

                TestProgram.Equal(original.MonitorDeviceId, copy.MonitorDeviceId, "round-trip monitor");
                TestProgram.Equal(original.MonitorMaxKey, copy.MonitorMaxKey, "round-trip monitor max key");
                TestProgram.Equal(original.MonitorMax, copy.MonitorMax, "round-trip monitor max");
                TestProgram.Equal(original.BasePercent, copy.BasePercent, "round-trip base");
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
                original.BasePercent = 42;
                original.DimPercent = 12;
                original.MonitorMaxKey = "MON1";
                original.MonitorMax = 255;
                original.FullscreenOnly = false;
                original.Language = "en";
                original.SaveTo(path);

                TestProgram.Check(File.Exists(path), "settings file saved");
                TestProgram.Check(File.ReadAllText(path).IndexOf('\n') >= 0, "settings json indent");

                Settings copy = Settings.Load(path);
                TestProgram.Equal(42, copy.BasePercent, "file round-trip base");
                TestProgram.Equal(12, copy.DimPercent, "file round-trip dim");
                TestProgram.Equal("MON1", copy.MonitorMaxKey, "file round-trip max key");
                TestProgram.Equal(255, copy.MonitorMax, "file round-trip max");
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
