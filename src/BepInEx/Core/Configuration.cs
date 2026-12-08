// Adapted from BepInEx (Copyright the BepInEx contributors); LGPL-2.1, see src/BepInEx/LICENSE.
// BepInEx 6's configuration (stand-in, see Core.cs): ConfigFile reads and writes the same .cfg files BepInEx does
// (BepInEx\config\<GUID>.cfg; "## description", "# Setting type", "Key = value" under [Section]), so a plugin keeps
// its settings whether the game runs with BepInEx or with Works.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BepInEx.Configuration
{
    public class ConfigDefinition : IEquatable<ConfigDefinition>
    {
        public ConfigDefinition(string section, string key)
        {
            if (section == null) throw new ArgumentNullException("section");
            if (key == null) throw new ArgumentNullException("key");
            Section = section; Key = key;
        }
        public string Section { get; private set; }
        public string Key { get; private set; }
        public bool Equals(ConfigDefinition other) { return other != null && string.Equals(Section, other.Section) && string.Equals(Key, other.Key); }
        public override bool Equals(object obj) { return Equals(obj as ConfigDefinition); }
        public override int GetHashCode() { unchecked { return Section.GetHashCode() * 397 ^ Key.GetHashCode(); } }
        public static bool operator ==(ConfigDefinition a, ConfigDefinition b) { return ReferenceEquals(a, b) || (!ReferenceEquals(a, null) && a.Equals(b)); }
        public static bool operator !=(ConfigDefinition a, ConfigDefinition b) { return !(a == b); }
        public override string ToString() { return Section + "." + Key; }
    }

    public class ConfigDescription
    {
        public ConfigDescription(string description, AcceptableValueBase acceptableValues = null, params object[] tags)
        {
            if (description == null) throw new ArgumentNullException("description");
            Description = description; AcceptableValues = acceptableValues; Tags = tags ?? new object[0];
        }
        public string Description { get; private set; }
        public AcceptableValueBase AcceptableValues { get; private set; }
        public object[] Tags { get; private set; }
        public static ConfigDescription Empty { get { return new ConfigDescription(""); } }
    }

    public abstract class AcceptableValueBase
    {
        protected AcceptableValueBase(Type valueType) { ValueType = valueType; }
        public Type ValueType { get; private set; }
        public abstract object Clamp(object value);
        public abstract bool IsValid(object value);
        public abstract string ToDescriptionString();
    }

    public class AcceptableValueRange<T> : AcceptableValueBase where T : IComparable
    {
        public AcceptableValueRange(T minValue, T maxValue) : base(typeof(T))
        {
            if (maxValue == null) throw new ArgumentNullException("maxValue");
            if (minValue == null) throw new ArgumentNullException("minValue");
            if (minValue.CompareTo(maxValue) >= 0) throw new ArgumentException("minValue has to be lower than maxValue");
            MinValue = minValue; MaxValue = maxValue;
        }
        public virtual T MinValue { get; private set; }
        public virtual T MaxValue { get; private set; }
        public override object Clamp(object value)
        {
            if (MinValue.CompareTo(value) > 0) return MinValue;
            if (MaxValue.CompareTo(value) < 0) return MaxValue;
            return value;
        }
        public override bool IsValid(object value) { return MinValue.CompareTo(value) <= 0 && MaxValue.CompareTo(value) >= 0; }
        public override string ToDescriptionString() { return "# Acceptable value range: From " + MinValue + " to " + MaxValue; }
    }

    public class AcceptableValueList<T> : AcceptableValueBase where T : IEquatable<T>
    {
        public AcceptableValueList(params T[] acceptableValues) : base(typeof(T))
        {
            if (acceptableValues == null) throw new ArgumentNullException("acceptableValues");
            if (acceptableValues.Length == 0) throw new ArgumentException("At least one acceptable value is needed", "acceptableValues");
            AcceptableValues = acceptableValues;
        }
        public virtual T[] AcceptableValues { get; private set; }
        public override object Clamp(object value) { return IsValid(value) ? value : AcceptableValues[0]; }
        public override bool IsValid(object value) { return value is T && AcceptableValues.Any(x => x.Equals((T)value)); }
        public override string ToDescriptionString() { return "# Acceptable values: " + string.Join(", ", AcceptableValues.Select(x => x.ToString()).ToArray()); }
    }

    public sealed class SettingChangedEventArgs : EventArgs
    {
        public SettingChangedEventArgs(ConfigEntryBase changedSetting) { ChangedSetting = changedSetting; }
        public ConfigEntryBase ChangedSetting { get; private set; }
    }

    public abstract class ConfigEntryBase
    {
        protected internal ConfigEntryBase(ConfigFile configFile, ConfigDefinition definition, Type settingType, object defaultValue, ConfigDescription configDescription)
        {
            if (configFile == null) throw new ArgumentNullException("configFile");
            if (definition == null) throw new ArgumentNullException("definition");
            if (settingType == null) throw new ArgumentNullException("settingType");
            ConfigFile = configFile; Definition = definition; SettingType = settingType;
            Description = configDescription ?? ConfigDescription.Empty;
            if (Description.AcceptableValues != null && !SettingType.IsAssignableFrom(Description.AcceptableValues.ValueType))
                throw new ArgumentException("configDescription.AcceptableValues is for a different type than the type of this setting");
            DefaultValue = defaultValue;
        }
        public ConfigFile ConfigFile { get; private set; }
        public ConfigDefinition Definition { get; private set; }
        public ConfigDescription Description { get; private set; }
        public Type SettingType { get; private set; }
        public object DefaultValue { get; private set; }
        public abstract object BoxedValue { get; set; }

        public string GetSerializedValue() { return TomlTypeConverter.ConvertToString(BoxedValue, SettingType); }
        public void SetSerializedValue(string value)
        {
            try { BoxedValue = TomlTypeConverter.ConvertToValue(value, SettingType); }
            catch (Exception e)
            {
                BepInEx.Logging.Logger.Write(BepInEx.Logging.LogLevel.Warning, "config", "Config value of setting \"" + Definition + "\" could not be parsed and will be ignored. Reason: " + e.Message + "; Value: " + value);
            }
        }
        protected T ClampValue<T>(T value)
        {
            if (Description.AcceptableValues != null) return (T)Description.AcceptableValues.Clamp(value);
            return value;
        }
        protected void OnSettingChanged(object sender) { ConfigFile.OnSettingChanged(sender, this); }

        public void WriteDescription(StreamWriter writer)
        {
            if (!string.IsNullOrEmpty(Description.Description)) writer.WriteLine("## " + Description.Description.Replace("\n", "\n## "));
            writer.WriteLine("# Setting type: " + SettingType.Name);
            writer.WriteLine("# Default value: " + TomlTypeConverter.ConvertToString(DefaultValue, SettingType));
            if (Description.AcceptableValues != null) writer.WriteLine(Description.AcceptableValues.ToDescriptionString());
            else if (SettingType.IsEnum)
            {
                writer.WriteLine("# Acceptable values: " + string.Join(", ", Enum.GetNames(SettingType)));
                if (SettingType.GetCustomAttributes(typeof(FlagsAttribute), true).Any())
                    writer.WriteLine("# Multiple values can be set at the same time by separating them with , (e.g. Debug, Warning)");
            }
        }
    }

    public sealed class ConfigEntry<T> : ConfigEntryBase
    {
        T typedValue;
        internal ConfigEntry(ConfigFile configFile, ConfigDefinition definition, T defaultValue, ConfigDescription configDescription)
            : base(configFile, definition, typeof(T), defaultValue, configDescription)
        {
            configFile.SettingChanged += (sender, args) => { if (args.ChangedSetting == this) { var h = SettingChanged; if (h != null) h(sender, args); } };
            typedValue = ClampValue(defaultValue);
        }
        public event EventHandler SettingChanged;
        public T Value
        {
            get { return typedValue; }
            set
            {
                value = ClampValue(value);
                if (Equals(typedValue, value)) return;
                typedValue = value;
                OnSettingChanged(this);
            }
        }
        public override object BoxedValue { get { return Value; } set { Value = (T)value; } }
    }

    public class ConfigFile : IDictionary<ConfigDefinition, ConfigEntryBase>
    {
        static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
        readonly object ioLock = new object();
        readonly BepInPlugin owner;
        readonly Dictionary<ConfigDefinition, ConfigEntryBase> entries = new Dictionary<ConfigDefinition, ConfigEntryBase>();
        readonly Dictionary<ConfigDefinition, string> orphaned = new Dictionary<ConfigDefinition, string>();
        bool disableSaving;

        public ConfigFile(string configPath, bool saveOnInit) : this(configPath, saveOnInit, null) { }
        public ConfigFile(string configPath, bool saveOnInit, BepInPlugin ownerMetadata)
        {
            owner = ownerMetadata;
            if (configPath == null) throw new ArgumentNullException("configPath");
            ConfigFilePath = Path.GetFullPath(configPath);
            SaveOnConfigSet = true;
            if (File.Exists(ConfigFilePath)) Reload();
            else if (saveOnInit) Save();
        }

        public string ConfigFilePath { get; private set; }
        public bool SaveOnConfigSet { get; set; }
        public event EventHandler ConfigReloaded;
        public event EventHandler<SettingChangedEventArgs> SettingChanged;
        protected Dictionary<ConfigDefinition, ConfigEntryBase> Entries { get { return entries; } }
        protected Dictionary<ConfigDefinition, string> OrphanedEntries { get { return orphaned; } }

        public void Reload()
        {
            lock (ioLock)
            {
                orphaned.Clear();
                string section = string.Empty;
                foreach (string raw in File.ReadAllLines(ConfigFilePath))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("#")) continue;
                    if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2); continue; }
                    var split = line.Split(new[] { '=' }, 2);
                    if (split.Length != 2) continue;
                    var def = new ConfigDefinition(section, split[0].Trim());
                    ConfigEntryBase entry;
                    entries.TryGetValue(def, out entry);
                    if (entry != null) { disableSaving = true; try { entry.SetSerializedValue(split[1].Trim()); } finally { disableSaving = false; } }
                    else orphaned[def] = split[1].Trim();
                }
            }
            var h = ConfigReloaded; if (h != null) try { h(this, EventArgs.Empty); } catch (Exception e) { BepInEx.Logging.Logger.Write(BepInEx.Logging.LogLevel.Error, "config", e); }
        }

        public void Save()
        {
            lock (ioLock)
            {
                var dir = Path.GetDirectoryName(ConfigFilePath);
                if (dir != null) Directory.CreateDirectory(dir);
                using (var writer = new StreamWriter(ConfigFilePath, false, Utf8NoBom))
                {
                    if (owner != null)
                    {
                        writer.WriteLine("## Settings file was created by plugin " + owner.Name + " v" + owner.VersionText);
                        writer.WriteLine("## Plugin GUID: " + owner.GUID);
                        writer.WriteLine();
                    }
                    var all = entries.Select(x => new { x.Key, entry = x.Value, value = x.Value.GetSerializedValue() })
                        .Concat(orphaned.Select(x => new { x.Key, entry = (ConfigEntryBase)null, value = x.Value }));
                    foreach (var section in all.GroupBy(x => x.Key.Section).OrderBy(x => x.Key, StringComparer.Ordinal))
                    {
                        writer.WriteLine("[" + section.Key + "]");
                        foreach (var e in section)
                        {
                            writer.WriteLine();
                            if (e.entry != null) e.entry.WriteDescription(writer);
                            writer.WriteLine(e.Key.Key + " = " + e.value);
                        }
                        writer.WriteLine();
                    }
                }
            }
        }

        public ConfigEntry<T> Bind<T>(ConfigDefinition configDefinition, T defaultValue, ConfigDescription configDescription = null)
        {
            if (!TomlTypeConverter.CanConvert(typeof(T)))
                throw new ArgumentException("Type " + typeof(T) + " is not supported by the config system. Supported types: " + string.Join(", ", TomlTypeConverter.GetSupportedTypes().Select(x => x.Name).ToArray()));
            lock (ioLock)
            {
                ConfigEntryBase existing;
                if (entries.TryGetValue(configDefinition, out existing)) return (ConfigEntry<T>)existing;
                var entry = new ConfigEntry<T>(this, configDefinition, defaultValue, configDescription);
                entries[configDefinition] = entry;
                string saved;
                if (orphaned.TryGetValue(configDefinition, out saved))
                {
                    disableSaving = true;
                    try { entry.SetSerializedValue(saved); } finally { disableSaving = false; }
                    orphaned.Remove(configDefinition);
                }
                if (SaveOnConfigSet) Save();
                return entry;
            }
        }
        public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, ConfigDescription configDescription = null) { return Bind(new ConfigDefinition(section, key), defaultValue, configDescription); }
        public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description) { return Bind(new ConfigDefinition(section, key), defaultValue, new ConfigDescription(description)); }

        public bool TryGetEntry<T>(ConfigDefinition configDefinition, out ConfigEntry<T> entry)
        {
            lock (ioLock)
            {
                ConfigEntryBase e;
                if (entries.TryGetValue(configDefinition, out e)) { entry = (ConfigEntry<T>)e; return true; }
                entry = null; return false;
            }
        }
        public bool TryGetEntry<T>(string section, string key, out ConfigEntry<T> entry) { return TryGetEntry(new ConfigDefinition(section, key), out entry); }

        internal void OnSettingChanged(object sender, ConfigEntryBase changedEntry)
        {
            if (changedEntry == null) throw new ArgumentNullException("changedEntry");
            // (Reload and a saved value bound: SettingChanged as in BepInEx, but no Save of a file being read.)
            if (SaveOnConfigSet && !disableSaving) Save();
            var h = SettingChanged;
            if (h == null) return;
            var args = new SettingChangedEventArgs(changedEntry);
            foreach (EventHandler<SettingChangedEventArgs> d in h.GetInvocationList())
                try { d(sender, args); } catch (Exception e) { BepInEx.Logging.Logger.Write(BepInEx.Logging.LogLevel.Error, "config", e); }
        }

        // IDictionary
        public ConfigEntryBase this[ConfigDefinition key] { get { lock (ioLock) return entries[key]; } set { throw new InvalidOperationException("Directly setting a config entry is not supported"); } }
        public ConfigEntryBase this[string section, string key] { get { return this[new ConfigDefinition(section, key)]; } }
        public ICollection<ConfigDefinition> Keys { get { lock (ioLock) return entries.Keys.ToList(); } }
        public ICollection<ConfigEntryBase> Values { get { lock (ioLock) return entries.Values.ToList(); } }
        public int Count { get { lock (ioLock) return entries.Count; } }
        public bool IsReadOnly { get { return false; } }
        public bool ContainsKey(ConfigDefinition key) { lock (ioLock) return entries.ContainsKey(key); }
        public bool Contains(KeyValuePair<ConfigDefinition, ConfigEntryBase> item) { lock (ioLock) return ((ICollection<KeyValuePair<ConfigDefinition, ConfigEntryBase>>)entries).Contains(item); }
        public bool TryGetValue(ConfigDefinition key, out ConfigEntryBase value) { lock (ioLock) return entries.TryGetValue(key, out value); }
        public void Add(ConfigDefinition key, ConfigEntryBase value) { throw new InvalidOperationException("Directly adding a config entry is not supported"); }
        public void Add(KeyValuePair<ConfigDefinition, ConfigEntryBase> item) { Add(item.Key, item.Value); }
        public bool Remove(ConfigDefinition key) { lock (ioLock) return entries.Remove(key); }
        public bool Remove(KeyValuePair<ConfigDefinition, ConfigEntryBase> item) { lock (ioLock) return ((ICollection<KeyValuePair<ConfigDefinition, ConfigEntryBase>>)entries).Remove(item); }
        public void Clear() { lock (ioLock) entries.Clear(); }
        public void CopyTo(KeyValuePair<ConfigDefinition, ConfigEntryBase>[] array, int arrayIndex) { lock (ioLock) ((ICollection<KeyValuePair<ConfigDefinition, ConfigEntryBase>>)entries).CopyTo(array, arrayIndex); }
        public IEnumerator<KeyValuePair<ConfigDefinition, ConfigEntryBase>> GetEnumerator() { lock (ioLock) return entries.ToList().GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }

    public class TypeConverter
    {
        public Func<object, Type, string> ConvertToString { get; set; }
        public Func<string, Type, object> ConvertToObject { get; set; }
    }

    // Values as text in .cfg files, as BepInEx writes them (invariant numbers, lower-case booleans, escaped strings).
    public static class TomlTypeConverter
    {
        static readonly Dictionary<Type, TypeConverter> converters = new Dictionary<Type, TypeConverter>
        {
            { typeof(string), new TypeConverter {
                ConvertToString = (o, t) => Escape((string)o),
                ConvertToObject = (s, t) => Regex.IsMatch(s, @"^""?\w:\\(?!\\)(?!.+\\\\)") ? s : Unescape(s) } },
            { typeof(bool), new TypeConverter { ConvertToString = (o, t) => o.ToString().ToLowerInvariant(), ConvertToObject = (s, t) => bool.Parse(s) } },
            { typeof(byte), Num(s => byte.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(sbyte), Num(s => sbyte.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(short), Num(s => short.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(ushort), Num(s => ushort.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(int), Num(s => int.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(uint), Num(s => uint.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(long), Num(s => long.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(ulong), Num(s => ulong.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(float), Num(s => float.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(double), Num(s => double.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(decimal), Num(s => decimal.Parse(s, NumberFormatInfo.InvariantInfo)) },
            { typeof(Enum), new TypeConverter { ConvertToString = (o, t) => o.ToString(), ConvertToObject = (s, t) => Enum.Parse(t, s, true) } },
        };
        static TypeConverter Num(Func<string, object> parse)
        {
            return new TypeConverter { ConvertToString = (o, t) => ((IFormattable)o).ToString(null, NumberFormatInfo.InvariantInfo), ConvertToObject = (s, t) => parse(s) };
        }

        public static string ConvertToString(object value, Type valueType)
        {
            var c = GetConverter(valueType);
            if (c == null) throw new InvalidOperationException("Cannot convert from type " + valueType);
            return c.ConvertToString(value, valueType);
        }
        public static object ConvertToValue(string value, Type valueType)
        {
            var c = GetConverter(valueType);
            if (c == null) throw new InvalidOperationException("Cannot convert to type " + valueType.Name);
            return c.ConvertToObject(value, valueType);
        }
        public static T ConvertToValue<T>(string value) { return (T)ConvertToValue(value, typeof(T)); }
        public static TypeConverter GetConverter(Type valueType)
        {
            if (valueType == null) throw new ArgumentNullException("valueType");
            TypeConverter c;
            if (valueType.IsEnum) return converters[typeof(Enum)];
            lock (converters) converters.TryGetValue(valueType, out c);
            return c;
        }
        public static bool AddConverter(Type type, TypeConverter converter)
        {
            if (type == null) throw new ArgumentNullException("type");
            if (converter == null) throw new ArgumentNullException("converter");
            lock (converters) { if (converters.ContainsKey(type)) return false; converters.Add(type, converter); return true; }
        }
        public static bool CanConvert(Type type) { return GetConverter(type) != null; }
        public static IEnumerable<Type> GetSupportedTypes() { lock (converters) return converters.Keys.ToList(); }

        static string Escape(string txt)
        {
            if (string.IsNullOrEmpty(txt)) return string.Empty;
            var sb = new StringBuilder(txt.Length + 2);
            foreach (char c in txt)
                switch (c)
                {
                    case '\0': sb.Append(@"\0"); break;
                    case '\a': sb.Append(@"\a"); break;
                    case '\b': sb.Append(@"\b"); break;
                    case '\t': sb.Append(@"\t"); break;
                    case '\n': sb.Append(@"\n"); break;
                    case '\v': sb.Append(@"\v"); break;
                    case '\f': sb.Append(@"\f"); break;
                    case '\r': sb.Append(@"\r"); break;
                    case '\'': sb.Append(@"\'"); break;
                    case '\\': sb.Append(@"\\"); break;
                    case '\"': sb.Append(@"\"""); break;
                    default: sb.Append(c); break;
                }
            return sb.ToString();
        }
        static string Unescape(string txt)
        {
            if (string.IsNullOrEmpty(txt)) return txt;
            var sb = new StringBuilder(txt.Length);
            for (int i = 0; i < txt.Length;)
            {
                int j = txt.IndexOf('\\', i);
                if (j < 0 || j == txt.Length - 1) j = txt.Length;
                sb.Append(txt, i, j - i);
                if (j >= txt.Length) break;
                char c = txt[j + 1];
                switch (c)
                {
                    case '0': sb.Append('\0'); break;
                    case 'a': sb.Append('\a'); break;
                    case 'b': sb.Append('\b'); break;
                    case 't': sb.Append('\t'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'v': sb.Append('\v'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'r': sb.Append('\r'); break;
                    case '\'': sb.Append('\''); break;
                    case '\"': sb.Append('\"'); break;
                    case '\\': sb.Append('\\'); break;
                    default: sb.Append('\\').Append(c); break;
                }
                i = j + 2;
            }
            return sb.ToString();
        }
    }
}
