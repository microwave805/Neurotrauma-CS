using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Barotrauma;
using MoonSharp.Interpreter;

namespace Neurotrauma
{
    public enum ConfigEntryType
    {
        Category,
        Float,
        Bool,
        String,
        Integer
    }

    public class ConfigEntry
    {
        public LocalizedString? Name;
        public ConfigEntryType Type;
        public object? Default;
        public object? Value;
        public float[]? Range;
        public bool Group;
        public bool Resettable;
        public LocalizedString? Description;
        public LocalizedString? Style;
        public float Boxsize;
        public bool NoMLTB;
        public string? Page;
        public string? Expansion;
        public bool? IsClientside = false;
    }

    public class ConfigExpansion
    {
        public string? Name;
        public Dictionary<string, ConfigEntry>? ConfigData;
    }

    public static partial class NTConfig
    {
        public static Dictionary<string, ConfigEntry> Entries = new Dictionary<string, ConfigEntry>();
        public static List<ConfigExpansion> Expansions = new List<ConfigExpansion>();

        private static int hotBoundEntriesCount = -1;
        private static bool hotEntriesBound;

        private static ConfigEntry? entryCalculations;
        private static ConfigEntry? entryDebugMode;
        private static ConfigEntry? entryUpdateIntervalHigh;
        private static ConfigEntry? entryOrganDamageGain;
        private static ConfigEntry? entryNeurotraumaGain;
        private static ConfigEntry? entryFibrillationSpeed;
        private static ConfigEntry? entrySepsisRate;
        private static ConfigEntry? entryInfectionRate;
        private static ConfigEntry? entryGangreneSpeed;
        private static ConfigEntry? entryHeartAttackChance;
        private static ConfigEntry? entryStrokeChance;
        private static ConfigEntry? entryFracturesRemoveCasts;
        private static ConfigEntry? entryFractureChance;
        private static ConfigEntry? entryPneumothoraxChance;
        private static ConfigEntry? entryTamponadeChance;
        private static ConfigEntry? entryTraumaticAmputationChance;
        private static ConfigEntry? entryDislocationChance;
        private static ConfigEntry? entryFallDamage;
        private static ConfigEntry? entryFallDamageCeiling;
        private static ConfigEntry? entryFallDamageSeriousInjuryChance;
        private static ConfigEntry? entrySurgeryTableHealsMore;
        private static ConfigEntry? entryDoExtraMatriarchHealing;
        private static ConfigEntry? entryCreatureNoFallDamage;

        internal static class Hot
        {
            public static bool Calculations = true;
            public static bool DebugMode = false;
            public static float UpdateIntervalHigh = 120f;
            public static float OrganDamageGain = 1f;
            public static int OrganDamageGainInt = 1;
            public static float NeurotraumaGain = 1f;
            public static float FibrillationSpeed = 1f;
            public static float SepsisRate = 1f;
            public static float InfectionRate = 1f;
            public static float GangreneSpeed = 1f;
            public static float HeartAttackChance = 1f;
            public static float StrokeChance = 1f;
            public static bool FracturesRemoveCasts = true;
            public static float FractureChance = 1f;
            public static int FractureChanceInt = 1;
            public static float PneumothoraxChance = 1f;
            public static int PneumothoraxChanceInt = 1;
            public static float TamponadeChance = 1f;
            public static float TraumaticAmputationChance = 1f;
            public static float DislocationChance = 1f;
            public static float FallDamage = 1f;
            public static float FallDamageCeiling = 1f;
            public static float FallDamageSeriousInjuryChance = 1f;
            public static int FallDamageSeriousInjuryChanceInt = 1;
            public static bool SurgeryTableHealsMore = false;
            public static bool DoExtraMatriarchHealing = false;
            public static IEnumerable<string>? CreatureNoFallDamage = null;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool ReadHotBool(ConfigEntry? entry, bool defaultValue)
            => entry?.Value is bool b ? b : defaultValue;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float ReadHotFloat(ConfigEntry? entry, float defaultValue)
            => entry?.Value is float f ? f : defaultValue;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ReadHotInt(ConfigEntry? entry, int defaultValue)
        {
            object? value = entry?.Value;
            if (value is int i) return i;
            if (value is float f) return (int)f;
            return defaultValue;
        }

        internal static void RefreshHotCache()
        {
            RefreshHotCache(rebindEntries: false);
        }

        private static void RefreshHotCache(bool rebindEntries)
        {
            if (rebindEntries || !hotEntriesBound || Entries.Count != hotBoundEntriesCount)
            {
                Entries.TryGetValue("NT_Calculations", out entryCalculations);
                Entries.TryGetValue("NT_DEBUG_MODE", out entryDebugMode);
                Entries.TryGetValue("NT_UpdateInterval_High", out entryUpdateIntervalHigh);
                Entries.TryGetValue("NT_organDamageGain", out entryOrganDamageGain);
                Entries.TryGetValue("NT_neurotraumaGain", out entryNeurotraumaGain);
                Entries.TryGetValue("NT_fibrillationSpeed", out entryFibrillationSpeed);
                Entries.TryGetValue("NT_SepsisRate", out entrySepsisRate);
                Entries.TryGetValue("NT_infectionRate", out entryInfectionRate);
                Entries.TryGetValue("NT_gangrenespeed", out entryGangreneSpeed);
                Entries.TryGetValue("NT_heartattackChance", out entryHeartAttackChance);
                Entries.TryGetValue("NT_strokeChance", out entryStrokeChance);
                Entries.TryGetValue("NT_fracturesRemoveCasts", out entryFracturesRemoveCasts);
                Entries.TryGetValue("NT_fractureChance", out entryFractureChance);
                Entries.TryGetValue("NT_pneumothoraxChance", out entryPneumothoraxChance);
                Entries.TryGetValue("NT_tamponadeChance", out entryTamponadeChance);
                Entries.TryGetValue("NT_traumaticAmputationChance", out entryTraumaticAmputationChance);
                Entries.TryGetValue("NT_dislocationChance", out entryDislocationChance);
                Entries.TryGetValue("NT_falldamage", out entryFallDamage);
                Entries.TryGetValue("NT_falldamageCeiling", out entryFallDamageCeiling);
                Entries.TryGetValue("NT_falldamageSeriousInjuryChance", out entryFallDamageSeriousInjuryChance);
                Entries.TryGetValue("NT_SurgeryTableHealsMore", out entrySurgeryTableHealsMore);
                Entries.TryGetValue("NT_DoExtraMatriarchHealing", out entryDoExtraMatriarchHealing);
                Entries.TryGetValue("NT_creatureNoFallDamage", out entryCreatureNoFallDamage);

                hotBoundEntriesCount = Entries.Count;
                hotEntriesBound = true;
            }

            Hot.Calculations = ReadHotBool(entryCalculations, true);
            Hot.DebugMode = ReadHotBool(entryDebugMode, false);
            Hot.UpdateIntervalHigh = ReadHotFloat(entryUpdateIntervalHigh, 120f);
            Hot.OrganDamageGain = ReadHotFloat(entryOrganDamageGain, 1f);
            Hot.OrganDamageGainInt = ReadHotInt(entryOrganDamageGain, 1);
            Hot.NeurotraumaGain = ReadHotFloat(entryNeurotraumaGain, 1f);
            Hot.FibrillationSpeed = ReadHotFloat(entryFibrillationSpeed, 1f);
            Hot.SepsisRate = ReadHotFloat(entrySepsisRate, 1f);
            Hot.InfectionRate = ReadHotFloat(entryInfectionRate, 1f);
            Hot.GangreneSpeed = ReadHotFloat(entryGangreneSpeed, 1f);
            Hot.HeartAttackChance = ReadHotFloat(entryHeartAttackChance, 1f);
            Hot.StrokeChance = ReadHotFloat(entryStrokeChance, 1f);
            Hot.FracturesRemoveCasts = ReadHotBool(entryFracturesRemoveCasts, true);
            Hot.FractureChance = ReadHotFloat(entryFractureChance, 1f);
            Hot.FractureChanceInt = ReadHotInt(entryFractureChance, 1);
            Hot.PneumothoraxChance = ReadHotFloat(entryPneumothoraxChance, 1f);
            Hot.PneumothoraxChanceInt = ReadHotInt(entryPneumothoraxChance, 1);
            Hot.TamponadeChance = ReadHotFloat(entryTamponadeChance, 1f);
            Hot.TraumaticAmputationChance = ReadHotFloat(entryTraumaticAmputationChance, 1f);
            Hot.DislocationChance = ReadHotFloat(entryDislocationChance, 1f);
            Hot.FallDamage = ReadHotFloat(entryFallDamage, 1f);
            Hot.FallDamageCeiling = ReadHotFloat(entryFallDamageCeiling, 1f);
            Hot.FallDamageSeriousInjuryChance = ReadHotFloat(entryFallDamageSeriousInjuryChance, 1f);
            Hot.FallDamageSeriousInjuryChanceInt = ReadHotInt(entryFallDamageSeriousInjuryChance, 1);
            Hot.SurgeryTableHealsMore = ReadHotBool(entrySurgeryTableHealsMore, false);
            Hot.DoExtraMatriarchHealing = ReadHotBool(entryDoExtraMatriarchHealing, false);
            Hot.CreatureNoFallDamage = entryCreatureNoFallDamage?.Value as IEnumerable<string>;
        }

        private static ConfigEntryType StringToConfigEntry(string Type)
        {
            switch (Type)
            {
                case "category":
                    return ConfigEntryType.Category;
                case "float":
                    return ConfigEntryType.Float;
                case "integer":
                    return ConfigEntryType.Integer;
                case "bool":
                    return ConfigEntryType.Bool;
                case "string":
                    return ConfigEntryType.String;
                default:
                    return ConfigEntryType.Category;
            }
        }

        // This translates the Lua config options so the C# GUI can use them.
        public static void AddConfigOptions(Table Expansion)
        {
            ConfigExpansion LuaExpansion = new() { Name = Expansion.Get("Name").IsNil() ? "Unknown" : Expansion.Get("Name").String, ConfigData = new Dictionary<string, ConfigEntry>() };
            DynValue ConfigDataValue = Expansion.Get("ConfigData");

            if (ConfigDataValue.IsNil() || ConfigDataValue.Type != DataType.Table) return;

            foreach (TablePair Kvp in ConfigDataValue.Table.Pairs)
            {
                if (Kvp.Value.Type != DataType.Table) continue;

                ConfigEntry Entry = new();
                Table SubInfo = Kvp.Value.Table;

                // So, Lua tables get wrapped by DynValue (as far as I understand it) because Lua tables are just 'throw whatever the fuck we want' in there type beats.
                // To actually use it, we have to force-convert the entries into the fields we have up above so the client's GUI script can interpret them.
                foreach (TablePair Pair in SubInfo.Pairs)
                {
                    if (Pair.Key == null) continue;

                    string Key = Pair.Key.String;

                    if (Key.Equals("type", StringComparison.OrdinalIgnoreCase) || Key.Equals("page", StringComparison.OrdinalIgnoreCase)) continue;

                    FieldInfo? Field = typeof(ConfigEntry).GetFields().FirstOrDefault(F => string.Equals(F.Name, Key, StringComparison.OrdinalIgnoreCase));
                    if (Field == null) continue;

                    DynValue Dyn = Pair.Value;

                    // Localized String!
                    if (Field.FieldType == typeof(LocalizedString))
                    {
                        if (Dyn.Type == DataType.String)
                        {
                            Field.SetValue(Entry, TextManager.Get(Dyn.String).Fallback(Dyn.String));
                        }
                        else if (Dyn.Type == DataType.UserData && Dyn.UserData.Object is LocalizedString Localized)
                        {
                            Field.SetValue(Entry, Localized);
                        }
                    }
                    // String!
                    else if (Field.FieldType == typeof(string))
                    {
                        Field.SetValue(Entry, Dyn.String);
                    }
                    // Bool!
                    else if (Field.FieldType == typeof(bool))
                    {
                        Field.SetValue(Entry, Dyn.Boolean);
                    }
                    // Float / Scalar!
                    else if (Field.FieldType == typeof(float))
                    {
                        Field.SetValue(Entry, (float)Dyn.Number);
                    }
                    // Floats but in a table! (Think the Ranges)
                    else if (Field.FieldType == typeof(float[]) && Dyn.Type == DataType.Table)
                    {
                        Field.SetValue(Entry, Dyn.Table.Pairs.Select(P => (float)P.Value.Number).ToArray());
                    }
                    // Whatever else may appear!
                    else if (Field.FieldType == typeof(object))
                    {
                        Field.SetValue(Entry, Dyn.Type switch
                        {
                            DataType.Number => (float)Dyn.Number,
                            DataType.Boolean => Dyn.Boolean,
                            DataType.String => Dyn.String,
                            DataType.Table => Dyn.Table.Pairs.Select(P => P.Value.ToObject()).ToList(),
                            _ => null
                        });
                    }
                }

                // Types! (Think Categories)
                DynValue TypeValue = SubInfo.Get("type");
                if (!TypeValue.IsNil())
                {
                    Entry.Type = StringToConfigEntry(TypeValue.String);
                }

                Entry.Value = Entry.Default;

                // Page!
                DynValue PageValue = SubInfo.Get("page");
                if (!PageValue.IsNil())
                {
                    Entry.Page = PageValue.String;
                }

                // Name!
                if (!Expansion.Get("Name").IsNil())
                {
                    Entry.Expansion = Expansion.Get("Name").String;
                }

                LuaExpansion.ConfigData.Add(Kvp.Key.String, Entry);
                Entries[Kvp.Key.String] = Entry;
            }

            Expansions.Add(LuaExpansion);
            RefreshHotCache(rebindEntries: true);
        }

        public static void AddConfigOptions(ConfigExpansion Expansion)
        {
            if (Expansions.Any(e => e.Name == Expansion.Name)) return;

            Expansions.Add(Expansion);
            foreach (KeyValuePair<string, ConfigEntry> kvp in Expansion.ConfigData)
            {
                ConfigEntry entry = kvp.Value;
                entry.Value = entry.Default;
                entry.Expansion = Expansion.Name;
                Entries[kvp.Key] = entry;
            }
            RefreshHotCache(rebindEntries: true);
        }

        // This was used twice before, now its a helper. Convert the values from a stored config preset into usable types.
        private static void ConvertJsonValues(ConfigEntry entry, JsonElement value)
        {
            switch (entry.Type)
            {
                case ConfigEntryType.Bool:
                    entry.Value = value.GetBoolean();
                    break;

                case ConfigEntryType.Float:
                    entry.Value = (float)value.GetDouble();
                    break;

                case ConfigEntryType.Integer:
                    entry.Value = value.GetInt32();
                    break;

                case ConfigEntryType.String:
                    if (entry.Default is List<string> || value.ValueKind == JsonValueKind.Array)
                    {
                        entry.Value = value.EnumerateArray().Select(e => e.GetString()).ToList();
                    }
                    else
                    {
                        entry.Value = value.GetString();
                    }
                    break;
            }
        }

        public static void LoadConfig(string? path = null)
        {
            string TargetPath = path ?? DefaultConfigFilePath;

            if (!File.Exists(TargetPath))
            {
                return;
            }

            try
            {
                var readConfig = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(TargetPath));
                if (readConfig == null)
                {
                    return;
                }

                foreach (KeyValuePair<string, JsonElement> kvp in readConfig)
                {
                    if (Entries.TryGetValue(kvp.Key, out ConfigEntry? entry))
                    {
                        ConvertJsonValues(entry, kvp.Value);
                    }
                }

                RefreshHotCache();
            }
            catch (Exception ex)
            {
                HF.PrintError("Error loading config: " + ex.Message);
            }
        }

        public static string SaveConfig(string? TargetPath = null)
        {
            TargetPath = TargetPath ?? CurrentConfigPath;

            if (IsDefaultPreset(TargetPath))
            {
                string OriginalName = Path.GetFileNameWithoutExtension(TargetPath);
                TargetPath = GetPresetFilePath(OriginalName + " - Local Copy");
                SetActivePath(TargetPath);
            }

#if CLIENT
            if (IsDefaultPreset(TargetPath) && HF.GameIsMultiplayer() && GameMain.Client.IsServerOwner)
            {
                return TargetPath;
            }
#endif

            Dictionary<string, object> tableToSave = new Dictionary<string, object>(Entries.Count);
            foreach (KeyValuePair<string, ConfigEntry> kvp in Entries)
            {
                if (kvp.Value.Type != ConfigEntryType.Category)
                {
                    tableToSave[kvp.Key] = kvp.Value.Value;
                }
            }

            try
            {
                string? TargetDirectory = Path.GetDirectoryName(TargetPath);
                if (!string.IsNullOrEmpty(TargetDirectory) && !Directory.Exists(TargetDirectory))
                {
                    Directory.CreateDirectory(TargetDirectory);
                }

                string json = JsonSerializer.Serialize(tableToSave, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(TargetPath, json);
            }
            catch (Exception ex)
            {
                HF.PrintError("Error saving config: " + ex.Message);
            }

            return TargetPath;
        }

        public static void ResetConfig(bool ClientsideOnly = false)
        {
            foreach (var kvp in Entries)
            {
                ConfigEntry entry = kvp.Value;

                if (entry.Type == ConfigEntryType.Category)
                {
                    continue;
                }

                if (ClientsideOnly && entry.IsClientside != true)
                {
                    continue;
                }

                entry.Value = entry.Default;
            }

            RefreshHotCache();
        }

        // GO MY GETS!!!!!!!!
        // Lua get!
        public static object? Get(string key, object? defaultValue = null)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry) && entry.Value != null)
            {
                return entry.Value;
            }

            return defaultValue;
        }

        // Be sneaky and hide the functions from Lua so it stops trying to use an Overload and break
        [MoonSharpHidden]
        public static bool Get(string key, bool defaultValue)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry))
            {
                if (entry.Value == null) return defaultValue;
                if (entry.Value is bool) return (bool)entry.Value;
            }

            return defaultValue;
        }

        [MoonSharpHidden]
        public static float Get(string key, float defaultValue)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry))
            {
                if (entry.Value == null) return defaultValue;
                if (entry.Value is float) return (float)entry.Value;
            }
            return defaultValue;
        }

        [MoonSharpHidden]
        public static int Get(string key, int defaultValue)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry))
            {
                if (entry.Value == null) return defaultValue;
                if (entry.Value is int i) return i;
                if (entry.Value is float f) return (int)f;
            }
            return defaultValue;
        }

        [MoonSharpHidden]
        public static string Get(string key, string defaultValue)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry))
            {
                if (entry.Value == null) return defaultValue;
                if (entry.Value is string) return (string)entry.Value;
            }
            return defaultValue;
        }

        [MoonSharpHidden]
        public static double Get(string key, double defaultValue)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry))
            {
                if (entry.Value == null) return defaultValue;
                if (entry.Value is double) return (double)entry.Value;
            }
            return defaultValue;
        }

        [MoonSharpHidden]
        public static List<string> Get(string key, List<string> defaultValue)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry))
            {
                if (entry.Value == null) return defaultValue;
                if (entry.Value is List<string>) return (List<string>)entry.Value;
            }
            return defaultValue;
        }

        [MoonSharpHidden]
        public static IEnumerable<string> Get(string key, IEnumerable<string> defaultValue)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry))
            {
                if (entry.Value == null) return defaultValue;
                if (entry.Value is IEnumerable<string>) return (IEnumerable<string>)entry.Value;
            }
            return defaultValue;
        }

        [MoonSharpHidden]
        public static object? Get(string key)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry))
            {
                if (entry.Value == null) return null;
                if (entry.Value is object) return (object)entry.Value;
            }
            return null;
        }

        public static void Set(string key, object value)
        {
            if (Entries.TryGetValue(key, out ConfigEntry? entry))
            {
                entry.Value = value;
                RefreshHotCache();
            }
        }
    }
}