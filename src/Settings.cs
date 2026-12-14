using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using Microsoft.Win32;

namespace SecondDim
{
    [DataContract]
    internal sealed class Settings
    {
        [DataMember] public string MonitorDeviceId;
        [DataMember] public string MonitorMaxKey;
        [DataMember] public int MonitorMax;
        [DataMember] public int BasePercent;
        [DataMember] public int DimPercent;
        [DataMember] public int IdleSeconds;
        [DataMember] public int RampMs;
        [DataMember] public bool Autostart;
        [DataMember] public bool StartMinimized;
        [DataMember] public bool CloseHintShown;
        [DataMember] public string Language;

        public Settings()
        {
            Reset();
        }

        void Reset()
        {
            MonitorDeviceId = "";
            MonitorMaxKey = "";
            MonitorMax = 0;
            BasePercent = 35;
            DimPercent = 15;
            IdleSeconds = 120;
            RampMs = 2000;
            Autostart = false;
            StartMinimized = false;
            CloseHintShown = false;
            Language = "ru";
        }

        // При десериализации конструктор не выполняется. Недостающие
        // в JSON поля получают значения по умолчанию.
        [OnDeserializing]
        void SetDefaults(StreamingContext context)
        {
            Reset();
        }

        // Фоновое чтение при старте и окно настроек могут сохранять одновременно.
        static readonly object saveGate = new object();

        // Счётчик изменений исходной яркости из окна. Не сериализуется.
        internal int BaseRevision;

        // Файл не удалось прочитать; используются значения по умолчанию.
        internal bool LoadFailed;

        public void TouchBase()
        {
            BaseRevision++;
        }

        public static string Folder
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SecondDim");
            }
        }

        public static string FilePath
        {
            get { return Path.Combine(Folder, "settings.json"); }
        }

        // Переносит настройки из папок Dimly и MonitorDim.
        public static void Migrate()
        {
            try
            {
                string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string[] legacyNames = { "Dimly", "MonitorDim" };
                for (int i = 0; i < legacyNames.Length; i++)
                {
                    string oldFolder = Path.Combine(roaming, legacyNames[i]);
                    if (!Directory.Exists(oldFolder)) continue;

                    if (!Directory.Exists(Folder))
                    {
                        Directory.Move(oldFolder, Folder);
                        return;
                    }

                    string oldFile = Path.Combine(oldFolder, "settings.json");
                    if (!File.Exists(FilePath) && File.Exists(oldFile))
                    {
                        File.Copy(oldFile, FilePath, false);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
            }
        }

        public static Settings Load()
        {
            return Load(FilePath);
        }

        internal static Settings Load(string path)
        {
            try
            {
                lock (saveGate)
                {
                    if (!File.Exists(path)) return new Settings();
                    using (FileStream fs = File.OpenRead(path))
                    {
                        return FromJson(fs);
                    }
                }
            }
            catch (SerializationException ex)
            {
                Log.Write(ex);
                MoveBadSettings(path);
                return CorruptSettings();
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                return CorruptSettings();
            }
        }

        static void MoveBadSettings(string path)
        {
            try
            {
                string bad = path + ".bad";
                if (File.Exists(bad)) File.Delete(bad);
                File.Move(path, bad);
                Log.Write("settings moved to " + bad);
            }
            catch (Exception ex)
            {
                Log.Write(ex);
            }
        }

        static Settings CorruptSettings()
        {
            Settings result = new Settings();
            result.LoadFailed = true;
            return result;
        }

        internal static Settings FromJson(Stream stream)
        {
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(Settings));

            // Пропускаем метку BOM, если файл сохранён сторонним редактором.
            if (stream.CanSeek)
            {
                long start = stream.Position;
                if (stream.Length - start >= 3)
                {
                    int b1 = stream.ReadByte();
                    int b2 = stream.ReadByte();
                    int b3 = stream.ReadByte();
                    if (!(b1 == 0xEF && b2 == 0xBB && b3 == 0xBF)) stream.Position = start;
                }
            }

            Settings s = (Settings)ser.ReadObject(stream);
            if (s == null) return new Settings();
            s.Normalize();
            return s;
        }

        internal static void WriteJson(Settings value, Stream stream)
        {
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(Settings));
            // Отступы нужны, чтобы файл было удобно править вручную.
            using (XmlDictionaryWriter writer = JsonReaderWriterFactory.CreateJsonWriter(
                stream, Encoding.UTF8, false, true))
            {
                ser.WriteObject(writer, value);
            }
        }

        void Normalize()
        {
            if (BasePercent < 1) BasePercent = 1;
            if (BasePercent > 100) BasePercent = 100;
            if (DimPercent < 0) DimPercent = 0;
            if (DimPercent >= BasePercent) DimPercent = Math.Max(0, BasePercent - 1);
            if (IdleSeconds < 5) IdleSeconds = 5;
            if (IdleSeconds > 3600) IdleSeconds = 3600;
            if (RampMs < 0) RampMs = 0;
            if (RampMs > 10000) RampMs = 10000;
            if (Language != "en") Language = "ru";
            if (MonitorDeviceId == null) MonitorDeviceId = "";
            if (MonitorMaxKey == null) MonitorMaxKey = "";
            if (MonitorMax < 0 || (uint)MonitorMax > Brightness.MaximumVcpValue) MonitorMax = 0;
        }

        Settings Clone()
        {
            return (Settings)MemberwiseClone();
        }

        public void Save()
        {
            SaveTo(FilePath);
        }

        internal void SaveTo(string path)
        {
            string tmp = null;
            try
            {
                lock (saveGate)
                {
                    Normalize();
                    Settings copy = Clone();
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    using (FileStream fs = File.Create(tmp))
                    {
                        WriteJson(copy, fs);
                    }
                    if (File.Exists(path))
                    {
                        try
                        {
                            File.Replace(tmp, path, null);
                        }
                        catch (IOException)
                        {
                            // Не все файловые системы поддерживают атомарную замену.
                            File.Delete(path);
                            File.Move(tmp, path);
                        }
                        catch (PlatformNotSupportedException)
                        {
                            File.Delete(path);
                            File.Move(tmp, path);
                        }
                    }
                    else
                    {
                        File.Move(tmp, path);
                    }
                    tmp = null;
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
            }
            finally
            {
                if (tmp != null)
                {
                    try
                    {
                        if (File.Exists(tmp)) File.Delete(tmp);
                    }
                    catch
                    {
                    }
                }
            }
        }
    }

    internal static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "SecondDim";
        static readonly string[] LegacyValueNames = { "Dimly", "MonitorDim" };

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (key == null) return false;
                    return key.GetValue(ValueName) != null;
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                return false;
            }
        }

        internal static string BuildCommand(bool startMinimized)
        {
            string command = "\"" + System.Windows.Forms.Application.ExecutablePath + "\"";
            if (startMinimized) command += " --tray";
            return command;
        }

        public static bool IsCurrent(bool enabled, bool startMinimized)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    object raw = key == null ? null : key.GetValue(ValueName);
                    if (!enabled) return raw == null;
                    string value = raw as string;
                    return value != null &&
                        string.Equals(value, BuildCommand(startMinimized), StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                return false;
            }
        }

        public static bool ReadStartMinimized()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    string value = key == null ? null : key.GetValue(ValueName) as string;
                    return value != null && value.IndexOf("--tray", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                return false;
            }
        }

        public static bool Apply(bool enabled, bool startMinimized)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null) return false;
                    if (enabled)
                    {
                        key.SetValue(ValueName, BuildCommand(startMinimized), RegistryValueKind.String);
                    }
                    else
                    {
                        key.DeleteValue(ValueName, false);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
            }
            return IsCurrent(enabled, startMinimized);
        }

        public static bool RemoveLegacy()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return false;
                    bool removed = false;
                    for (int i = 0; i < LegacyValueNames.Length; i++)
                    {
                        string name = LegacyValueNames[i];
                        if (key.GetValue(name) == null) continue;
                        key.DeleteValue(name, false);
                        Log.Write("removed legacy autostart value " + name);
                        removed = true;
                    }
                    return removed;
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                return false;
            }
        }
    }

    internal static class Log
    {
        static readonly object gate = new object();
        static string path;

        public static string FilePath
        {
            get
            {
                if (path == null)
                {
                    path = Path.Combine(Settings.Folder, "app.log");
                }
                return path;
            }
        }

        public static void Write(string message)
        {
            try
            {
                lock (gate)
                {
                    Directory.CreateDirectory(Settings.Folder);
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine;
                    FileInfo fi = new FileInfo(FilePath);
                    // 256 КБ.
                    if (fi.Exists && fi.Length > 262144)
                    {
                        string old = FilePath + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath, line);
                }
            }
            catch
            {
            }
        }

        public static void Write(Exception ex)
        {
            Write(ex.ToString());
        }
    }
}
