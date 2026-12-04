using MoonSharp.Interpreter;
using static Neurotrauma.NTItems;

namespace Neurotrauma;

public partial class NTStats
{

    public class NTStat
    {
        public string Name { get; private set; }

        public NTStat(string name) 
        {
            this.Name = name;
        }
    }


    public class NTStatFloat : NTStat
    {
        public float MinStrength { get; private set; }
        public float MaxStrength { get; private set; }
        public float DefaultStrength { get; private set; }
        public string ID;

        public Func<NTHuman, float, float>? UpdateFunction { get; private set; }

        public NTStatFloat(string Name, float MinStrength, float MaxStrength, float DefaultStrength, Func<NTHuman, float, float>? Update) : base(Name)
        {
            this.MinStrength = MinStrength;
            this.MaxStrength = MaxStrength;
            this.DefaultStrength = DefaultStrength;
            this.UpdateFunction = Update;
            this.ID = Name;
        }

        public NTStatFloat(string Name, float MinStrength, float MaxStrength, float DefaultStrength, LuaCsFunc? Update) : base(Name)
        {
            this.MinStrength = MinStrength;
            this.MaxStrength = MaxStrength;
            this.DefaultStrength = DefaultStrength;
            this.ID = Name;

            this.UpdateFunction = (NTHuman A, float B) =>
            {
                try
                {
                    if (Update == null) return this.DefaultStrength;

                    object ret = Update(A, B);

                    return ret switch
                    {
                        DynValue dv => (float) dv.CastToNumber(),
                        float f => f,
                        _ => this.DefaultStrength
                    };
                }
                catch (Exception e)
                {
                    HF.PrintError($"[Lua] Error when updating Stat {Name} : {e.Message}");
                    return this.DefaultStrength;
                }

            };
        }

        public float Get(NTHuman C, float deltaTime, float defaultStrength = 0)
        {
            return (UpdateFunction != null) ? UpdateFunction.Invoke(C, deltaTime) : defaultStrength;
        }

    }

    public class NTStatBool : NTStat
    {

        public bool DefaultValue { get; private set; }
        public Func<NTHuman, float, bool>? UpdateFunction { get; private set; }

        public NTStatBool(string Name, bool DefaultValue, Func<NTHuman, float, bool>? Update) : base(Name)
        {
            this.DefaultValue = DefaultValue;
            this.UpdateFunction = Update;
        }

        public NTStatBool(string Name,bool DefaultValue, LuaCsFunc? Update) : base(Name)
        {
            this.DefaultValue = DefaultValue;

            this.UpdateFunction = (NTHuman A, float B) =>
            {
                try
                {
                    if (Update == null) return this.DefaultValue;

                    object ret = Update(A, B);

                    return ret switch
                    {
                        DynValue dv => dv.CastToBool(),
                        bool b => b,
                        _ => ret != null
                    };
                }
                catch (Exception e)
                {
                    HF.PrintError($"[Lua] Error when updating Stat {Name} : {e.Message}");
                    return this.DefaultValue;
                }

            };
        }

        public bool Get(NTHuman C, float deltaTime, bool defaultValue = false)
        {
            return (UpdateFunction != null) ? UpdateFunction.Invoke(C, deltaTime) : defaultValue;
        }

    }


    public static Dictionary<string, NTStat> StatRegistry = new Dictionary<string, NTStat>();

    internal static class BuiltinBoolSlot
    {
        public const int Stasis = 0;
        public const int Sedated = 1;
        public const int LockLeftArm = 2;
        public const int LockRightArm = 3;
        public const int LockLeftLeg = 4;
        public const int LockRightLeg = 5;
        public const int ForceProne = 6;
        public const int Wheelchaired = 7;
        public const int Count = 8;
    }

    internal static class BuiltinFloatSlot
    {
        public const int HealingRate = 0;
        public const int SpecificOrganDamageHealMultiplier = 1;
        public const int NewOrganDamage = 2;
        public const int ClottingRate = 3;
        public const int BloodAmount = 4;
        public const int Withdrawal = 5;
        public const int AvailableOxygen = 6;
        public const int SpeedMultiplier = 7;
        public const int Slowdown = 8;
        public const int BonegrowthCount = 9;
        public const int BurnDamage = 10;
        public const int Count = 11;
    }

    internal static readonly string[] BuiltinBoolNames =
    {
        "stasis",
        "sedated",
        "lockleftarm",
        "lockrightarm",
        "lockleftleg",
        "lockrightleg",
        "forceprone",
        "wheelchaired",
    };

    internal static readonly string[] BuiltinFloatNames =
    {
        "healingrate",
        "specificOrganDamageHealMultiplier",
        "neworgandamage",
        "clottingrate",
        "bloodamount",
        "withdrawal",
        "availableoxygen",
        "speedmultiplier",
        "slowdown",
        "bonegrowthCount",
        "burndamage",
    };

    internal static readonly Func<NTHuman, float, bool>?[] DefaultBoolStatFns =
        new Func<NTHuman, float, bool>?[BuiltinBoolSlot.Count];
    internal static readonly Func<NTHuman, float, float>?[] DefaultFloatStatFns =
        new Func<NTHuman, float, float>?[BuiltinFloatSlot.Count];

    internal readonly struct BoolStatPlanEntry
    {
        public readonly string Name;
        public readonly int BuiltinSlot;
        public readonly Func<NTHuman, float, bool>? UpdateFn;
        public readonly bool DefaultVal;

        public BoolStatPlanEntry(string name, int builtinSlot, Func<NTHuman, float, bool>? updateFn, bool defaultVal)
        {
            Name = name;
            BuiltinSlot = builtinSlot;
            UpdateFn = updateFn;
            DefaultVal = defaultVal;
        }
    }

    internal readonly struct FloatStatPlanEntry
    {
        public readonly string Name;
        public readonly int BuiltinSlot;
        public readonly Func<NTHuman, float, float>? UpdateFn;
        public readonly float DefaultVal;

        public FloatStatPlanEntry(string name, int builtinSlot, Func<NTHuman, float, float>? updateFn, float defaultVal)
        {
            Name = name;
            BuiltinSlot = builtinSlot;
            UpdateFn = updateFn;
            DefaultVal = defaultVal;
        }
    }

    internal sealed class StatUpdatePlan
    {
        public readonly BoolStatPlanEntry[] BoolStats;
        public readonly FloatStatPlanEntry[] FloatStats;
        public readonly int KeysVersion;
        public readonly bool AllBuiltinStatsDefault;
        public readonly BoolStatPlanEntry[] ExtraBoolStats;
        public readonly FloatStatPlanEntry[] ExtraFloatStats;

        public StatUpdatePlan(
            BoolStatPlanEntry[] boolStats,
            FloatStatPlanEntry[] floatStats,
            int keysVersion,
            bool allBuiltinStatsDefault,
            BoolStatPlanEntry[] extraBoolStats,
            FloatStatPlanEntry[] extraFloatStats)
        {
            BoolStats = boolStats;
            FloatStats = floatStats;
            KeysVersion = keysVersion;
            AllBuiltinStatsDefault = allBuiltinStatsDefault;
            ExtraBoolStats = extraBoolStats;
            ExtraFloatStats = extraFloatStats;
        }
    }

    private static int statRegistryVersion = 1;
    private static int statRegistryKeysVersion = 1;
    private static int builtPlanVersion = -1;
    private static int builtPlanRegistryCount = -1;
    private static StatUpdatePlan? cachedPlan;

    internal static int StatRegistryVersion => statRegistryVersion;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int GetBuiltinBoolSlot(string statId) => statId switch
    {
        "stasis" => BuiltinBoolSlot.Stasis,
        "sedated" => BuiltinBoolSlot.Sedated,
        "lockleftarm" => BuiltinBoolSlot.LockLeftArm,
        "lockrightarm" => BuiltinBoolSlot.LockRightArm,
        "lockleftleg" => BuiltinBoolSlot.LockLeftLeg,
        "lockrightleg" => BuiltinBoolSlot.LockRightLeg,
        "forceprone" => BuiltinBoolSlot.ForceProne,
        "wheelchaired" => BuiltinBoolSlot.Wheelchaired,
        _ => -1
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int GetBuiltinFloatSlot(string statId) => statId switch
    {
        "healingrate" => BuiltinFloatSlot.HealingRate,
        "specificOrganDamageHealMultiplier" => BuiltinFloatSlot.SpecificOrganDamageHealMultiplier,
        "neworgandamage" => BuiltinFloatSlot.NewOrganDamage,
        "clottingrate" => BuiltinFloatSlot.ClottingRate,
        "bloodamount" => BuiltinFloatSlot.BloodAmount,
        "withdrawal" => BuiltinFloatSlot.Withdrawal,
        "availableoxygen" => BuiltinFloatSlot.AvailableOxygen,
        "speedmultiplier" => BuiltinFloatSlot.SpeedMultiplier,
        "slowdown" => BuiltinFloatSlot.Slowdown,
        "bonegrowthCount" => BuiltinFloatSlot.BonegrowthCount,
        "burndamage" => BuiltinFloatSlot.BurnDamage,
        _ => -1
    };

    internal static void NotifyRegistryChanged(bool keysChanged)
    {
        statRegistryVersion++;
        if (keysChanged)
        {
            statRegistryKeysVersion++;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static StatUpdatePlan GetUpdatePlan()
    {
        StatUpdatePlan? plan = cachedPlan;
        if (plan != null
            && builtPlanVersion == statRegistryVersion
            && builtPlanRegistryCount == StatRegistry.Count)
        {
            return plan;
        }

        return RebuildUpdatePlan();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static StatUpdatePlan RebuildUpdatePlan()
    {
        if (builtPlanRegistryCount >= 0 && builtPlanRegistryCount != StatRegistry.Count)
        {
            statRegistryKeysVersion++;
        }

        var boolList = new List<BoolStatPlanEntry>(BuiltinBoolSlot.Count);
        var floatList = new List<FloatStatPlanEntry>(BuiltinFloatSlot.Count);

        foreach (KeyValuePair<string, NTStat> kvp in StatRegistry)
        {
            string name = kvp.Key;
            NTStat stat = kvp.Value;

            if (stat is NTStatBool boolStat)
            {
                boolList.Add(new BoolStatPlanEntry(name, GetBuiltinBoolSlot(name), boolStat.UpdateFunction, boolStat.DefaultValue));
            }
            else if (stat is NTStatFloat floatStat)
            {
                floatList.Add(new FloatStatPlanEntry(name, GetBuiltinFloatSlot(name), floatStat.UpdateFunction, floatStat.DefaultStrength));
            }
        }

        BoolStatPlanEntry[] boolArr = boolList.Count > 0 ? boolList.ToArray() : Array.Empty<BoolStatPlanEntry>();
        FloatStatPlanEntry[] floatArr = floatList.Count > 0 ? floatList.ToArray() : Array.Empty<FloatStatPlanEntry>();

        bool allBuiltinStatsDefault = boolArr.Length >= BuiltinBoolSlot.Count && floatArr.Length >= BuiltinFloatSlot.Count;
        if (allBuiltinStatsDefault)
        {
            for (int i = 0; i < BuiltinBoolSlot.Count; i++)
            {
                Func<NTHuman, float, bool>? defaultFn = DefaultBoolStatFns[i];
                if (defaultFn == null
                    || boolArr[i].BuiltinSlot != i
                    || !ReferenceEquals(boolArr[i].UpdateFn, defaultFn))
                {
                    allBuiltinStatsDefault = false;
                    break;
                }
            }
        }

        if (allBuiltinStatsDefault)
        {
            for (int i = 0; i < BuiltinFloatSlot.Count; i++)
            {
                Func<NTHuman, float, float>? defaultFn = DefaultFloatStatFns[i];
                if (defaultFn == null
                    || floatArr[i].BuiltinSlot != i
                    || !ReferenceEquals(floatArr[i].UpdateFn, defaultFn))
                {
                    allBuiltinStatsDefault = false;
                    break;
                }
            }
        }

        BoolStatPlanEntry[] extraBools = allBuiltinStatsDefault && boolArr.Length > BuiltinBoolSlot.Count
            ? boolArr[BuiltinBoolSlot.Count..]
            : Array.Empty<BoolStatPlanEntry>();
        FloatStatPlanEntry[] extraFloats = allBuiltinStatsDefault && floatArr.Length > BuiltinFloatSlot.Count
            ? floatArr[BuiltinFloatSlot.Count..]
            : Array.Empty<FloatStatPlanEntry>();

        var plan = new StatUpdatePlan(
            boolArr,
            floatArr,
            statRegistryKeysVersion,
            allBuiltinStatsDefault,
            extraBools,
            extraFloats);

        cachedPlan = plan;
        builtPlanVersion = statRegistryVersion;
        builtPlanRegistryCount = StatRegistry.Count;
        return plan;
    }

    public class NTStatLoader
    {
        public string ModID { get; private set; }

        /// <summary>
        /// Create a new instance of the NTStatLoader class for a specific mod. This allows you to register new Stats and interact with the StatsRegistry.
        /// </summary>
        /// <param name="ModID">The name of your mod, helps with debugging and organization</param>
        public NTStatLoader(string ModID)
        {
            this.ModID = ModID;
        }

        /// <summary>
        /// Adds a new Stat to the StatRegistry. If a Stat with the same ID already exists, it will not be added and an error will be printed to the console.
        /// </summary>
        /// <returns>true if the stat was registered successfully, false otherwise (the id already has a Stat assigned to it).</returns>
        /// <example>
        /// <code>
        /// NTStatLoader loader = new NTStats.NTStatLoader("MyMod");
        /// loader.Register(new NTStatDouble("MyDoubleStat", 0, 100, 50));
        /// loader.Register(new NTStatBool("MyBoolStat", false));
        /// </code>
        /// </example>
        public bool Register(NTStat Stat)
        {
            // TODO: set debug mode to false when going public to avoid spamming console like retards
            if (NTConfig.Hot.DebugMode)
            {
                HF.PrintUtility($"[{this.ModID}] Registering stat: {Stat.Name}");
            }

            if (StatRegistry.ContainsKey(Stat.Name))
            {
                HF.PrintError($"[{this.ModID}] Stat with ID '{Stat.Name}' already is registered.");
                return false;
            }

            StatRegistry.Add(Stat.Name, Stat);
            NotifyRegistryChanged(keysChanged: true);
            return true;
        }

        public bool Registers(List<NTStat> Stats)
        {
            bool r = true;

            foreach (var stat in Stats)
            {
                if (!Register(stat)) r = false;

            }

            return r;
        }

        /// <summary>
        /// Overrides the Stat matching the given Stat Name. If RegisterInstead is set to true, it will register the given function if the given item has no function to override.
        /// </summary>
        /// <returns>true if the function was overridden or registered successfully, false otherwise.</returns>
        public bool Override(string StatName, NTStat Stat, bool RegisterInstead = false)
        {
            // TODO: set debug mode to false when going public to avoid spamming console like retards
            if (NTConfig.Hot.DebugMode)
            {
                HF.PrintUtility($"[{this.ModID}] Overriding stat: {StatName}");
            }

            if (!StatRegistry.TryGetValue(StatName, out NTStat? existing))
            {
                if (RegisterInstead)
                {
                    HF.PrintWarning($"[{this.ModID}] Stat with ID '{StatName}' is not registered. Will Register instead.");
                    return Register(Stat);
                }

                HF.PrintError($"[{this.ModID}] Stat with ID '{StatName}' is not registered.");
                return false;

            }

            bool typeChanged = existing.GetType() != Stat.GetType();
            StatRegistry[StatName] = Stat;
            NotifyRegistryChanged(keysChanged: typeChanged);
            return true;
        }

        /// <summary>
        /// Removes the Stat associated with the given Stat Name.
        /// </summary>
        /// <returns>true if there was a function to remove, false otherwise.</returns>
        public bool Remove(string StatName)
        {
            // TODO: set debug mode to false when going public to avoid spamming console like retards
            if (NTConfig.Hot.DebugMode)
            {
                HF.PrintUtility($"[{this.ModID}] Removing stat: {StatName}");
            }


            if (!StatRegistry.Remove(StatName))
            {
                HF.PrintError($"[{this.ModID}] Stat with ID '{StatName}' is not registered.");
                return false;
            }

            NotifyRegistryChanged(keysChanged: true);
            return true;
        }

        /// <summary>
        /// Check if the given stat name is present in the Stat Registry.
        /// </summary>
        /// <param name="StatName">The Name of the Stat you want to check.</param>
        /// <returns>true if the stat is registered, false otherwise.</returns>
        public bool Exists(string StatName)
        {
            return StatRegistry.ContainsKey(StatName);
        }


        /// <summary>
        /// Returns the function associated with the given item ID, or null if no function is registered for that item.
        /// </summary>
        /// <param name="StatName">The Name of the Stat you want to retrieve.</param>
        /// <returns>The function associated with the stat name, or null if not found.</returns>
        public NTStat? Get(string StatName)
        {
            return StatRegistry.TryGetValue(StatName, out NTStat? stat) ? stat : null;
        }
    }
}