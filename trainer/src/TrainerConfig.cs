// [FIXED] 配置：提供与 BepInEx 相同的最小 API，界面代码无需改动。
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text;

namespace Thronefall.Trainer
{
    internal sealed class ConfigDescription
    {
        internal string Description { get; }
        internal object Range { get; }

        internal ConfigDescription(string description)
        {
            Description = description;
        }

        internal ConfigDescription(string description, object range)
        {
            Description = description;
            Range = range;
        }
    }

    internal sealed class AcceptableValueRange<T>
    {
        internal T Min { get; }
        internal T Max { get; }

        internal AcceptableValueRange(T min, T max)
        {
            Min = min;
            Max = max;
        }
    }

    internal interface IConfigEntry
    {
        string Section { get; }
        string Key { get; }
        string SerializedValue { get; }
    }

    internal sealed class ConfigEntry<T> : IConfigEntry
    {
        private readonly TrainerConfig _config;
        private readonly T _defaultValue;
        private T _value;

        internal ConfigEntry(TrainerConfig config, string section, string key, T defaultValue, ConfigDescription description)
        {
            _config = config;
            Section = section;
            Key = key;
            _defaultValue = defaultValue;
            Description = description;
            _value = defaultValue;
        }

        string IConfigEntry.Section => Section;
        string IConfigEntry.Key => Key;
        public string Section { get; }
        public string Key { get; }
        internal ConfigDescription Description { get; }
        internal event EventHandler SettingChanged;

        internal T Value
        {
            get => _value;
            set
            {
                T next = Clamp(value);
                if (EqualityComparer<T>.Default.Equals(_value, next)) return;
                _value = next;
                try { SettingChanged?.Invoke(this, EventArgs.Empty); } catch { }
                _config.MarkDirty();
            }
        }

        string IConfigEntry.SerializedValue => TrainerConfig.Format(_value);

        private T Clamp(T value)
        {
            if (Description?.Range is AcceptableValueRange<T> range && value is IComparable<T>)
            {
                if (Comparer<T>.Default.Compare(value, range.Min) < 0) return range.Min;
                if (Comparer<T>.Default.Compare(value, range.Max) > 0) return range.Max;
            }
            return value;
        }
    }

    internal sealed class TrainerConfig
    {
        private readonly string _path;
        private readonly Dictionary<string, string> _raw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<IConfigEntry> _entries = new List<IConfigEntry>();
        private readonly object _sync = new object();
        private bool _dirty;

        internal TrainerConfig(string path)
        {
            _path = path;
            Load();
        }

        internal string ConfigFilePath => _path;
        internal bool Dirty => _dirty;

        internal ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description = null)
            => Bind(section, key, defaultValue, new ConfigDescription(description));

        internal ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, ConfigDescription description)
        {
            var entry = new ConfigEntry<T>(this, section, key, defaultValue, description);
            if (_raw.TryGetValue(section + "\u0001" + key, out string raw))
                entry.Value = Parse(raw, defaultValue);
            _entries.Add(entry);
            return entry;
        }

        internal void MarkDirty() => _dirty = true;

        internal void Save()
        {
            lock (_sync)
            {
                TrainerPaths.Ensure();
                var sections = new List<string>();
                var grouped = new Dictionary<string, List<IConfigEntry>>(StringComparer.Ordinal);
                foreach (var entry in _entries)
                {
                    if (!grouped.TryGetValue(entry.Section, out var list))
                    {
                        list = new List<IConfigEntry>();
                        grouped.Add(entry.Section, list);
                        sections.Add(entry.Section);
                    }
                    list.Add(entry);
                }

                var text = new StringBuilder();
                foreach (string section in sections)
                {
                    text.Append('[').Append(section).Append(']').AppendLine();
                    foreach (var entry in grouped[section])
                        text.Append(entry.Key).Append('=').Append(entry.SerializedValue).AppendLine();
                    text.AppendLine();
                }

                string temp = _path + ".tmp";
                File.WriteAllText(temp, text.ToString(), new UTF8Encoding(false));
                File.Copy(temp, _path, true);
                File.Delete(temp);
                _dirty = false;
            }
        }

        internal static string Format(object value)
        {
            if (value == null) return "";
            return TypeDescriptor.GetConverter(value.GetType()).ConvertToInvariantString(value) ?? "";
        }

        private static T Parse<T>(string raw, T fallback)
        {
            try
            {
                return (T)TypeDescriptor.GetConverter(typeof(T)).ConvertFromInvariantString(raw);
            }
            catch
            {
                return fallback;
            }
        }

        private void Load()
        {
            if (!File.Exists(_path)) return;
            string section = "";
            foreach (string line in File.ReadAllLines(_path))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal)) continue;
                if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
                {
                    section = trimmed.Substring(1, trimmed.Length - 2).Trim();
                    continue;
                }
                int index = trimmed.IndexOf('=');
                if (index <= 0) continue;
                string key = trimmed.Substring(0, index).Trim();
                string value = trimmed.Substring(index + 1).Trim();
                _raw[section + "\u0001" + key] = value;
            }
        }
    }
}
