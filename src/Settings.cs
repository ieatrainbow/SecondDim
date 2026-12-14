using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using Microsoft.Win32;

namespace SecondDim
{
    [DataContract]
    internal sealed class MonitorBaseSetting
    {
        [DataMember] public string Key;
        [DataMember] public int Percent;
    }

    [DataContract]
    internal sealed class MonitorScaleSetting
    {
        [DataMember] public string Key;
        [DataMember] public int Max;
    }

    [DataContract]
    internal sealed class Settings
    {
        // null означает первый запуск без сохранённого выбора. Пустой массив
        // означает, что пользователь снял все флажки.
        [DataMember] public string[] MonitorDeviceIds;
        [DataMember] public List<MonitorBaseSetting> MonitorBases;
        [DataMember] public List<MonitorScaleSetting> MonitorScales;
        // Старые поля одиночного монитора. Нужны только для чтения
        // настроек прошлых версий и не записываются в новый файл.
        [DataMember(EmitDefaultValue = false)] public string MonitorDeviceId;
        [DataMember(EmitDefaultValue = false)] public string MonitorMaxKey;
        [DataMember(EmitDefaultValue = false)] public int MonitorMax;
        // Исходная яркость по умолчанию для монитора без сохранённого значения.
        [DataMember] public int BasePercent;
        [DataMember] public int DimPercent;
        [DataMember] public int IdleSeconds;
        [DataMember] public bool FullscreenOnly;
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
            MonitorDeviceIds = null;
            MonitorBases = new List<MonitorBaseSetting>();
            MonitorScales = new List<MonitorScaleSetting>();
            MonitorDeviceId = null;
            MonitorMaxKey = null;
            MonitorMax = 0;
            BasePercent = 35;
            DimPercent = 15;
            IdleSeconds = 120;
            FullscreenOnly = true;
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

            if (MonitorBases == null) MonitorBases = new List<MonitorBaseSetting>();
            if (MonitorScales == null) MonitorScales = new List<MonitorScaleSetting>();

            string legacyId = MonitorDeviceId;
            if (MonitorDeviceIds == null && legacyId.Length > 0)
            {
                MonitorDeviceIds = new string[] { legacyId };
            }
            if (MonitorDeviceIds != null)
            {
                List<string> ids = new List<string>();
                List<string> seen = new List<string>();
                for (int i = 0; i < MonitorDeviceIds.Length; i++)
                {
                    string key = MonitorDeviceIds[i];
                    if (string.IsNullOrEmpty(key)) continue;
                    bool duplicate = false;
                    for (int j = 0; j < seen.Count; j++)
                    {
                        if (string.Equals(seen[j], key, StringComparison.OrdinalIgnoreCase))
                        {
                            duplicate = true;
                            break;
                        }
                    }
                    if (duplicate) continue;
                    seen.Add(key);
                    ids.Add(key);
                }
                MonitorDeviceIds = ids.ToArray();
            }

            List<MonitorBaseSetting> bases = new List<MonitorBaseSetting>();
            for (int i = 0; i < MonitorBases.Count; i++)
            {
                MonitorBaseSetting item = MonitorBases[i];
                if (item == null || string.IsNullOrEmpty(item.Key)) continue;
                int percent = item.Percent;
                if (percent < 1) percent = 1;
                if (percent > 100) percent = 100;
                int existing = FindBaseIndex(bases, item.Key);
                if (existing >= 0) bases[existing].Percent = percent;
                else
                {
                    MonitorBaseSetting copy = new MonitorBaseSetting();
                    copy.Key = item.Key;
                    copy.Percent = percent;
                    bases.Add(copy);
                }
            }
            MonitorBases = bases;

            List<MonitorScaleSetting> scales = new List<MonitorScaleSetting>();
            for (int i = 0; i < MonitorScales.Count; i++)
            {
                MonitorScaleSetting item = MonitorScales[i];
                if (item == null || string.IsNullOrEmpty(item.Key)) continue;
                if (item.Max <= 0 || (uint)item.Max > Brightness.MaximumVcpValue) continue;
                int existing = FindScaleIndex(scales, item.Key);
                if (existing >= 0) scales[existing].Max = item.Max;
                else
                {
                    MonitorScaleSetting copy = new MonitorScaleSetting();
                    copy.Key = item.Key;
                    copy.Max = item.Max;
                    scales.Add(copy);
                }
            }
            MonitorScales = scales;

            // Перенос значений одиночного монитора из старых версий.
            if (legacyId.Length > 0 && FindBaseIndex(MonitorBases, legacyId) < 0)
            {
                MonitorBaseSetting migratedBase = new MonitorBaseSetting();
                migratedBase.Key = legacyId;
                migratedBase.Percent = BasePercent;
                MonitorBases.Add(migratedBase);
            }
            if (MonitorMaxKey.Length > 0 && MonitorMax > 0 &&
                FindScaleIndex(MonitorScales, MonitorMaxKey) < 0)
            {
                MonitorScaleSetting migratedScale = new MonitorScaleSetting();
                migratedScale.Key = MonitorMaxKey;
                migratedScale.Max = MonitorMax;
                MonitorScales.Add(migratedScale);
            }

            MonitorDeviceId = null;
            MonitorMaxKey = null;
            MonitorMax = 0;
        }

        static int FindBaseIndex(List<MonitorBaseSetting> list, string key)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Key, key, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        static int FindScaleIndex(List<MonitorScaleSetting> list, string key)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Key, key, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public int GetBasePercent(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                lock (saveGate)
                {
                    int index = FindBaseIndex(MonitorBases, key);
                    if (index >= 0) return MonitorBases[index].Percent;
                }
            }
            return BasePercent;
        }

        public bool HasBasePercent(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            lock (saveGate)
            {
                return FindBaseIndex(MonitorBases, key) >= 0;
            }
        }

        public void SetBasePercent(string key, int percent)
        {
            if (percent < 1) percent = 1;
            if (percent > 100) percent = 100;
            if (string.IsNullOrEmpty(key)) return;
            lock (saveGate)
            {
                int index = FindBaseIndex(MonitorBases, key);
                if (index >= 0)
                {
                    MonitorBases[index].Percent = percent;
                }
                else
                {
                    MonitorBaseSetting item = new MonitorBaseSetting();
                    item.Key = key;
                    item.Percent = percent;
                    MonitorBases.Add(item);
                }
            }
        }

        public int GetMonitorMax(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            lock (saveGate)
            {
                int index = FindScaleIndex(MonitorScales, key);
                if (index >= 0) return MonitorScales[index].Max;
            }
            return 0;
        }

        public void SetMonitorMax(string key, uint maximum)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (maximum == 0 || maximum > Brightness.MaximumVcpValue) return;
            lock (saveGate)
            {
                int index = FindScaleIndex(MonitorScales, key);
                if (index >= 0)
                {
                    MonitorScales[index].Max = (int)maximum;
                }
                else
                {
                    MonitorScaleSetting item = new MonitorScaleSetting();
                    item.Key = key;
                    item.Max = (int)maximum;
                    MonitorScales.Add(item);
                }
            }
        }

        Settings Clone()
        {
            Settings copy = (Settings)MemberwiseClone();
            if (MonitorDeviceIds != null) copy.MonitorDeviceIds = (string[])MonitorDeviceIds.Clone();
            copy.MonitorBases = new List<MonitorBaseSetting>();
            for (int i = 0; i < MonitorBases.Count; i++)
            {
                MonitorBaseSetting item = MonitorBases[i];
                if (item == null) continue;
                MonitorBaseSetting clone = new MonitorBaseSetting();
                clone.Key = item.Key;
                clone.Percent = item.Percent;
                copy.MonitorBases.Add(clone);
            }
            copy.MonitorScales = new List<MonitorScaleSetting>();
            for (int i = 0; i < MonitorScales.Count; i++)
            {
                MonitorScaleSetting item = MonitorScales[i];
                if (item == null) continue;
                MonitorScaleSetting clone = new MonitorScaleSetting();
                clone.Key = item.Key;
                clone.Max = item.Max;
                copy.MonitorScales.Add(clone);
            }
            return copy;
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
