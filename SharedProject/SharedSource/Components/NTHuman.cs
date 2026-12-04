using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Barotrauma.LuaCs.Compatibility;
using MonoMod.RuntimeDetour;
using static Neurotrauma.NTAfflictions;
using static Neurotrauma.NTAfflictions.NTSymptoms;

namespace Neurotrauma;

public partial class NTHuman
{
    // How often should we update this human?
    public enum NTHumanPriority
    {
        HIGH,
        MEDIUM,
        LOW
    }

    public static Dictionary<Character, NTHuman> NTHumans = new Dictionary<Character, NTHuman>();

    // TODO: We might want to get our own ?
    private static IEventService EventService = LuaCsSetup.Instance.EventService;

    public Dictionary<String, bool> BoolStats { get; private set; }
    public Dictionary<String, float> FloatStats { get; private set; }

    internal readonly bool[] builtinBoolValues = new bool[NTStats.BuiltinBoolSlot.Count];
    internal readonly float[] builtinFloatValues = new float[NTStats.BuiltinFloatSlot.Count];
    private int builtinBoolMask;
    private int builtinFloatMask;
    private int constructedStatKeysVersion;
    private bool statsAreCleanDefaults;

    public Dictionary<String, int> AffDelay {  get; private set; }

    private NTSymptomsStorage Symptoms;
    public Character Human {  get; private set; }

    public CharacterTags Tags { get; private set; }

    public NTHumanPriority UpdatePriority { get; set; } = NTHumanPriority.HIGH;

    public NTHuman(Character Human)
    {
        this.Human = Human;
        this.Symptoms = new NTSymptomsStorage(this);

        this.AffDelay = new Dictionary<String, int>();

        NTStats.StatUpdatePlan plan = NTStats.GetUpdatePlan();
        this.BoolStats = new Dictionary<String, bool>(plan.BoolStats.Length);
        this.FloatStats = new Dictionary<String, float>(plan.FloatStats.Length);

        this.Tags = new CharacterTags();

        NTHumans.Add(Human, this);

        if (NTConfig.Hot.DebugMode) HF.Print($"New NTHuman {this.Human.Name} created !");

        int bMask = 0;
        NTStats.BoolStatPlanEntry[] boolPlan = plan.BoolStats;
        for (int i = 0; i < boolPlan.Length; i++)
        {
            ref readonly NTStats.BoolStatPlanEntry entry = ref boolPlan[i];
            this.BoolStats.Add(entry.Name, entry.DefaultVal);
            if (entry.BuiltinSlot >= 0)
            {
                builtinBoolValues[entry.BuiltinSlot] = entry.DefaultVal;
                bMask |= 1 << entry.BuiltinSlot;
            }
        }
        builtinBoolMask = bMask;

        int fMask = 0;
        NTStats.FloatStatPlanEntry[] floatPlan = plan.FloatStats;
        for (int i = 0; i < floatPlan.Length; i++)
        {
            ref readonly NTStats.FloatStatPlanEntry entry = ref floatPlan[i];
            this.FloatStats.Add(entry.Name, entry.DefaultVal);
            if (entry.BuiltinSlot >= 0)
            {
                builtinFloatValues[entry.BuiltinSlot] = entry.DefaultVal;
                fMask |= 1 << entry.BuiltinSlot;
            }
        }
        builtinFloatMask = fMask;
        constructedStatKeysVersion = plan.KeysVersion;
    }


    /// <summary>
    /// Returns the NTHuman instance associated with the given Character. If no NTHuman exists for that Character, returns null.
    /// </summary>
    public static NTHuman? getNTHumanFromCharacter(Character Human)
    {
        if (Human == null) return null;
        return NTHumans.TryGetValue(Human, out NTHuman? ntHuman) ? ntHuman : null;
    }

    public static void RemoveNTHuman(NTHuman Human)
    {
        NTHumans.Remove(Human.Human);
    }

    #region Stats
    // ========== STATS    ==========

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool GetBoolStatFast(int slot)
    {
        if ((builtinBoolMask & (1 << slot)) != 0)
        {
            return builtinBoolValues[slot];
        }

        return GetBoolStat(NTStats.BuiltinBoolNames[slot]);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float GetFloatStatFast(int slot)
    {
        if ((builtinFloatMask & (1 << slot)) != 0)
        {
            return builtinFloatValues[slot];
        }

        return GetFloatStat(NTStats.BuiltinFloatNames[slot]);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void SetBoolStatFast(int slot, bool val)
    {
        if ((builtinBoolMask & (1 << slot)) != 0)
        {
            if (builtinBoolValues[slot] != val)
            {
                builtinBoolValues[slot] = val;
                BoolStats[NTStats.BuiltinBoolNames[slot]] = val;
                statsAreCleanDefaults = false;
            }
            return;
        }

        SetBoolStat(NTStats.BuiltinBoolNames[slot], val);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void SetFloatStatFast(int slot, float val)
    {
        if ((builtinFloatMask & (1 << slot)) != 0)
        {
            if (builtinFloatValues[slot] != val)
            {
                builtinFloatValues[slot] = val;
                FloatStats[NTStats.BuiltinFloatNames[slot]] = val;
                statsAreCleanDefaults = false;
            }
            return;
        }

        SetFloatStat(NTStats.BuiltinFloatNames[slot], val);
    }

    private void SyncBuiltinStatsFromDicts()
    {
        statsAreCleanDefaults = false;
        int bMask = 0;
        for (int i = 0; i < NTStats.BuiltinBoolSlot.Count; i++)
        {
            if (BoolStats.TryGetValue(NTStats.BuiltinBoolNames[i], out bool val))
            {
                builtinBoolValues[i] = val;
                bMask |= 1 << i;
            }
        }
        builtinBoolMask = bMask;

        int fMask = 0;
        for (int i = 0; i < NTStats.BuiltinFloatSlot.Count; i++)
        {
            if (FloatStats.TryGetValue(NTStats.BuiltinFloatNames[i], out float val))
            {
                builtinFloatValues[i] = val;
                fMask |= 1 << i;
            }
        }
        builtinFloatMask = fMask;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void UpdateStats(float deltaTime)
    {
        if (cycleDepth == 0)
        {
            NTPerfCache.EnsureCachesFreshForCycle();
        }

        if (HasHookInCycle(NTPerfCache.CycleHookFlags.UpdateStats, "Neurotrauma.HumanUpdate.UpdateStats"))
        {
            EventService.Call("Neurotrauma.HumanUpdate.UpdateStats", this, deltaTime);
            RefreshCycleStateAfterExternalCall();
        }

        NTStats.StatUpdatePlan plan = NTStats.GetUpdatePlan();
        if (constructedStatKeysVersion == plan.KeysVersion
            && BoolStats.Count == plan.BoolStats.Length
            && FloatStats.Count == plan.FloatStats.Length)
        {
            const int AllBuiltinBoolMask = (1 << NTStats.BuiltinBoolSlot.Count) - 1;
            const int AllBuiltinFloatMask = (1 << NTStats.BuiltinFloatSlot.Count) - 1;
            if (cycleDepth > 0
                && plan.AllBuiltinStatsDefault
                && builtinBoolMask == AllBuiltinBoolMask
                && builtinFloatMask == AllBuiltinFloatMask
                && this.Human?.CharacterHealth != null)
            {
                UpdateDefaultStatsFast(deltaTime, plan);
                return;
            }

            NTStats.BoolStatPlanEntry[] boolPlan = plan.BoolStats;
            for (int i = 0; i < boolPlan.Length; i++)
            {
                ref readonly NTStats.BoolStatPlanEntry entry = ref boolPlan[i];
                Func<NTHuman, float, bool>? fn = entry.UpdateFn;
                if (fn == null)
                {
                    continue;
                }

                bool next = fn(this, deltaTime);
                int slot = entry.BuiltinSlot;
                if (slot >= 0)
                {
                    if (builtinBoolValues[slot] != next)
                    {
                        builtinBoolValues[slot] = next;
                        BoolStats[entry.Name] = next;
                        statsAreCleanDefaults = false;
                    }
                }
                else
                {
                    ref bool slotRef = ref CollectionsMarshal.GetValueRefOrNullRef(BoolStats, entry.Name);
                    if (!Unsafe.IsNullRef(ref slotRef))
                    {
                        slotRef = next;
                    }
                    else
                    {
                        BoolStats[entry.Name] = next;
                    }
                }
            }

            NTStats.FloatStatPlanEntry[] floatPlan = plan.FloatStats;
            for (int i = 0; i < floatPlan.Length; i++)
            {
                ref readonly NTStats.FloatStatPlanEntry entry = ref floatPlan[i];
                Func<NTHuman, float, float>? fn = entry.UpdateFn;
                if (fn == null)
                {
                    continue;
                }

                float next = fn(this, deltaTime);
                int slot = entry.BuiltinSlot;
                if (slot >= 0)
                {
                    if (builtinFloatValues[slot] != next)
                    {
                        builtinFloatValues[slot] = next;
                        FloatStats[entry.Name] = next;
                        statsAreCleanDefaults = false;
                    }
                }
                else
                {
                    ref float slotRef = ref CollectionsMarshal.GetValueRefOrNullRef(FloatStats, entry.Name);
                    if (!Unsafe.IsNullRef(ref slotRef))
                    {
                        slotRef = next;
                    }
                    else
                    {
                        FloatStats[entry.Name] = next;
                    }
                }
            }

            return;
        }

        UpdateStatsFallback(deltaTime);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool SnapPresent(uint[] gGen, uint gen, int slot)
    {
        return (uint)slot < (uint)gGen.Length && gGen[slot] == gen;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float SnapGlobalStrength(Affliction?[] gSnap, uint[] gGen, uint gen, int slot)
    {
        if ((uint)slot < (uint)gGen.Length && gGen[slot] == gen)
        {
            Affliction? aff = gSnap[slot];
            return aff != null ? HF.NormalizeFloat(aff.Strength) : 0f;
        }

        return 0f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float SnapGlobalStrengthOrDefault(Affliction?[] gSnap, uint[] gGen, uint gen, int slot, float defaultValue)
    {
        if ((uint)slot < (uint)gGen.Length && gGen[slot] == gen)
        {
            Affliction? aff = gSnap[slot];
            return aff != null ? HF.NormalizeFloat(aff.Strength) : defaultValue;
        }

        return defaultValue;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool SnapHasGlobal(Affliction?[] gSnap, uint[] gGen, uint gen, int slot, float minAmount = 0f)
    {
        if ((uint)slot < (uint)gGen.Length && gGen[slot] == gen)
        {
            Affliction? aff = gSnap[slot];
            return aff != null && aff.Strength >= minAmount;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Affliction? SnapLimbAff(Affliction?[] lSnap, uint[] lGen, uint gen, int allSlotId, int healthIndex)
    {
        int compactLimbSlot = NTPerfCache.GetLimbSlotId(allSlotId);
        if (compactLimbSlot < 0)
        {
            return null;
        }

        int limbSlot = compactLimbSlot * 6 + healthIndex;
        return (uint)limbSlot < (uint)lGen.Length && lGen[limbSlot] == gen ? lSnap[limbSlot] : null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float SnapLimbStrength(Affliction?[] lSnap, uint[] lGen, uint gen, int slot, int healthIndex)
    {
        Affliction? aff = SnapLimbAff(lSnap, lGen, gen, slot, healthIndex);
        return aff != null ? HF.NormalizeFloat(aff.Strength) : 0f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Affliction? SnapLimbAffCompact(Affliction?[] lSnap, uint[] lGen, uint gen, int compactLimbSlot, int healthIndex)
    {
        if (compactLimbSlot < 0)
        {
            return null;
        }

        int limbSlot = compactLimbSlot * 6 + healthIndex;
        return (uint)limbSlot < (uint)lGen.Length && lGen[limbSlot] == gen ? lSnap[limbSlot] : null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float SnapLimbStrengthCompact(Affliction?[] lSnap, uint[] lGen, uint gen, int compactLimbSlot, int healthIndex)
    {
        Affliction? aff = SnapLimbAffCompact(lSnap, lGen, gen, compactLimbSlot, healthIndex);
        return aff != null ? HF.NormalizeFloat(aff.Strength) : 0f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Item? GetOuterWearInCycleFast(Character character)
    {
        Inventory? inv = character.Inventory;
        if (ReferenceEquals(cachedInventoryRef, inv))
        {
            Inventory.ItemSlot? slot = cachedOuterWearSlot;
            if (slot != null)
            {
                return slot.items.Count > 0 ? slot.items[0] : null;
            }
        }
        else if (inv != null)
        {
            RefreshInventorySlotCache(inv);
            Inventory.ItemSlot? slot = cachedOuterWearSlot;
            if (slot != null)
            {
                return slot.items.Count > 0 ? slot.items[0] : null;
            }
        }

        return HF.GetItemInOuterWearFast(character);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void RefreshInventorySlotCache(Inventory inv)
    {
        cachedInventoryRef = inv;
        cachedInvSlots = inv.slots;
        if (inv is CharacterInventory ci
            && ci.slots != null
            && ci.SlotTypes != null
            && ci.SlotTypes.Length > 4
            && ci.SlotTypes[4] == InvSlotType.OuterClothes
            && ci.slots.Length > 4)
        {
            cachedOuterWearSlot = ci.slots[4];
        }
        else
        {
            cachedOuterWearSlot = null;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool EvaluateLockLimbFast(
        LimbType limb,
        NTAfflictionPrefab? symptomPrefab,
        string key,
        bool isArm,
        bool hasSymptoms,
        bool hasDisloc,
        bool hasFrac,
        bool canLockFromInjury)
    {
        if (hasSymptoms && HasSymptomFast(symptomPrefab, key))
        {
            return true;
        }

        int limbIdx = NTPerfCache.LimbTypeToIndex(limb);
        if (limbIdx >= 0 && (severedMask & (1 << limbIdx)) != 0)
        {
            return true;
        }

        if (!canLockFromInjury)
        {
            return false;
        }

        if (!hasStandardLimbHealths || hasMultipleLimbsOfSameType || this.Human.IdFreed)
        {
            return HF.LimbLockedInitialFast(this, limb, symptomPrefab, key);
        }

        Limb? realLimb = GetCachedLimb(limb, excludeSevered: true);
        if (realLimb == null)
        {
            return false;
        }

        int healthIndex = realLimb.HealthIndex;
        if ((uint)healthIndex >= 6u)
        {
            return HF.LimbLockedInitialFast(this, limb, symptomPrefab, key);
        }

        Affliction?[] lSnap = limbSnap;
        uint[] lGen = limbSnapGen;
        uint gen = cycleGen;
        float minAmount = isArm ? 100f : 0f;

        if (hasDisloc)
        {
            Affliction? dislocAff = SnapLimbAffCompact(lSnap, lGen, gen, NTPerfCache.WellKnownLimbSlots.Dislocation, healthIndex);
            if (dislocAff != null
                && dislocAff.Strength >= minAmount
                && SnapLimbStrengthCompact(lSnap, lGen, gen, NTPerfCache.WellKnownLimbSlots.Bandaged, healthIndex) <= 0f
                && SnapLimbStrengthCompact(lSnap, lGen, gen, NTPerfCache.WellKnownLimbSlots.BandagedDirty, healthIndex) <= 0f)
            {
                return true;
            }
        }

        if (hasFrac)
        {
            Affliction? fracAff = SnapLimbAffCompact(lSnap, lGen, gen, NTPerfCache.WellKnownLimbSlots.FracturedExtremity, healthIndex);
            if (fracAff != null
                && fracAff.Strength >= minAmount
                && SnapLimbStrengthCompact(lSnap, lGen, gen, NTPerfCache.WellKnownLimbSlots.PlasterCast, healthIndex) <= 0f)
            {
                return true;
            }
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void UpdateDefaultStatsFast(float deltaTime, NTStats.StatUpdatePlan plan)
    {
        Character character = this.Human;
        CharacterHealth charHealth = character.CharacterHealth;
        EnsureSnapshotSynced(charHealth);

        bool hasSymptoms = this.Symptoms.HasAnySymptoms;
        bool hasTags = this.Tags.Tags.Count > 0;
        if ((snapHotGroupMask & (uint)NTPerfCache.HotGroupBits.StatsBasic) == 0u
            && !hasSymptoms
            && severedMask == 0
            && !hasTags
            && NTC.CharacterSpeedMultipliers.Count == 0
            && plan.ExtraBoolStats.Length == 0
            && plan.ExtraFloatStats.Length == 0)
        {
            Item? cleanOuterWear = GetOuterWearInCycleFast(character);
            bool cleanWheelchaired = cleanOuterWear != null && cleanOuterWear.Prefab.Identifier == NTStats.NtWheelchairId;
            float cleanAvailableOxygen = Math.Clamp(character.Oxygen, 0f, 100f);

            if (statsAreCleanDefaults && !cleanWheelchaired && cleanAvailableOxygen == 100f)
            {
                return;
            }

            bool[] cbVals = builtinBoolValues;
            if (cbVals[NTStats.BuiltinBoolSlot.Stasis]) { cbVals[NTStats.BuiltinBoolSlot.Stasis] = false; BoolStats["stasis"] = false; }
            if (cbVals[NTStats.BuiltinBoolSlot.Sedated]) { cbVals[NTStats.BuiltinBoolSlot.Sedated] = false; BoolStats["sedated"] = false; }
            if (cbVals[NTStats.BuiltinBoolSlot.LockLeftArm]) { cbVals[NTStats.BuiltinBoolSlot.LockLeftArm] = false; BoolStats["lockleftarm"] = false; }
            if (cbVals[NTStats.BuiltinBoolSlot.LockRightArm]) { cbVals[NTStats.BuiltinBoolSlot.LockRightArm] = false; BoolStats["lockrightarm"] = false; }
            if (cbVals[NTStats.BuiltinBoolSlot.LockLeftLeg]) { cbVals[NTStats.BuiltinBoolSlot.LockLeftLeg] = false; BoolStats["lockleftleg"] = false; }
            if (cbVals[NTStats.BuiltinBoolSlot.LockRightLeg]) { cbVals[NTStats.BuiltinBoolSlot.LockRightLeg] = false; BoolStats["lockrightleg"] = false; }
            if (cbVals[NTStats.BuiltinBoolSlot.ForceProne]) { cbVals[NTStats.BuiltinBoolSlot.ForceProne] = false; BoolStats["forceprone"] = false; }
            if (cbVals[NTStats.BuiltinBoolSlot.Wheelchaired] != cleanWheelchaired) { cbVals[NTStats.BuiltinBoolSlot.Wheelchaired] = cleanWheelchaired; BoolStats["wheelchaired"] = cleanWheelchaired; }

            float[] cfVals = builtinFloatValues;
            if (cfVals[NTStats.BuiltinFloatSlot.HealingRate] != 1f) { cfVals[NTStats.BuiltinFloatSlot.HealingRate] = 1f; FloatStats["healingrate"] = 1f; }
            if (cfVals[NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier] != 1f) { cfVals[NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier] = 1f; FloatStats["specificOrganDamageHealMultiplier"] = 1f; }
            if (cfVals[NTStats.BuiltinFloatSlot.NewOrganDamage] != 0f) { cfVals[NTStats.BuiltinFloatSlot.NewOrganDamage] = 0f; FloatStats["neworgandamage"] = 0f; }
            if (cfVals[NTStats.BuiltinFloatSlot.ClottingRate] != 1f) { cfVals[NTStats.BuiltinFloatSlot.ClottingRate] = 1f; FloatStats["clottingrate"] = 1f; }
            if (cfVals[NTStats.BuiltinFloatSlot.BloodAmount] != 100f) { cfVals[NTStats.BuiltinFloatSlot.BloodAmount] = 100f; FloatStats["bloodamount"] = 100f; }
            if (cfVals[NTStats.BuiltinFloatSlot.Withdrawal] != 0f) { cfVals[NTStats.BuiltinFloatSlot.Withdrawal] = 0f; FloatStats["withdrawal"] = 0f; }
            if (cfVals[NTStats.BuiltinFloatSlot.AvailableOxygen] != cleanAvailableOxygen) { cfVals[NTStats.BuiltinFloatSlot.AvailableOxygen] = cleanAvailableOxygen; FloatStats["availableoxygen"] = cleanAvailableOxygen; }
            if (cfVals[NTStats.BuiltinFloatSlot.SpeedMultiplier] != 1f) { cfVals[NTStats.BuiltinFloatSlot.SpeedMultiplier] = 1f; FloatStats["speedmultiplier"] = 1f; }
            if (cfVals[NTStats.BuiltinFloatSlot.Slowdown] != 0f) { cfVals[NTStats.BuiltinFloatSlot.Slowdown] = 0f; FloatStats["slowdown"] = 0f; }
            if (cfVals[NTStats.BuiltinFloatSlot.BonegrowthCount] != 0f) { cfVals[NTStats.BuiltinFloatSlot.BonegrowthCount] = 0f; FloatStats["bonegrowthCount"] = 0f; }
            if (cfVals[NTStats.BuiltinFloatSlot.BurnDamage] != 0f) { cfVals[NTStats.BuiltinFloatSlot.BurnDamage] = 0f; FloatStats["burndamage"] = 0f; }

            statsAreCleanDefaults = !cleanWheelchaired && cleanAvailableOxygen == 100f;
            return;
        }

        statsAreCleanDefaults = false;

        Affliction?[] gSnap = globalSnap;
        uint[] gGen = globalSnapGen;
        uint gen = cycleGen;

        // 8 built-in bool stats in exact BuiltinBoolSlot order
        float stasisStr = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Stasis);
        bool stasis = stasisStr > 0f;

        float anesthesiaStr = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Anesthesia);
        float drunkStr = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Drunk);
        bool sedated = stasis
            || SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Analgesia) > 0f
            || anesthesiaStr > 10f
            || drunkStr > 20f;

        bool lockLeftArm;
        bool lockRightArm;
        bool lockLeftLeg;
        bool lockRightLeg;

        bool hasDisloc = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.Dislocation);
        bool hasFrac = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.FracturedExtremity);
        if (!hasSymptoms && severedMask == 0 && !hasDisloc && !hasFrac)
        {
            lockLeftArm = false;
            lockRightArm = false;
            lockLeftLeg = false;
            lockRightLeg = false;
        }
        else
        {
            bool canLockFromInjury = (hasDisloc || hasFrac)
                && SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfAdrenaline) <= 0f;
            lockLeftArm = EvaluateLockLimbFast(LimbType.LeftArm, NTPerfCache.WellKnownSymptoms.LockLeftArm, "lockleftarm", isArm: true, hasSymptoms, hasDisloc, hasFrac, canLockFromInjury);
            lockRightArm = EvaluateLockLimbFast(LimbType.RightArm, NTPerfCache.WellKnownSymptoms.LockRightArm, "lockrightarm", isArm: true, hasSymptoms, hasDisloc, hasFrac, canLockFromInjury);
            lockLeftLeg = EvaluateLockLimbFast(LimbType.LeftLeg, NTPerfCache.WellKnownSymptoms.LockLeftLeg, "lockleftleg", isArm: false, hasSymptoms, hasDisloc, hasFrac, canLockFromInjury);
            lockRightLeg = EvaluateLockLimbFast(LimbType.RightLeg, NTPerfCache.WellKnownSymptoms.LockRightLeg, "lockrightleg", isArm: false, hasSymptoms, hasDisloc, hasFrac, canLockFromInjury);
        }

        bool forceProne = SnapHasGlobal(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.ForceProne);

        Item? outerWear = GetOuterWearInCycleFast(character);
        bool wheelchaired = outerWear != null && outerWear.Prefab.Identifier == NTStats.NtWheelchairId;
        if (wheelchaired)
        {
            lockLeftLeg = lockLeftArm;
            lockRightLeg = lockRightArm;
        }

        bool[] bVals = builtinBoolValues;
        if (bVals[NTStats.BuiltinBoolSlot.Stasis] != stasis) { bVals[NTStats.BuiltinBoolSlot.Stasis] = stasis; BoolStats["stasis"] = stasis; }
        if (bVals[NTStats.BuiltinBoolSlot.Sedated] != sedated) { bVals[NTStats.BuiltinBoolSlot.Sedated] = sedated; BoolStats["sedated"] = sedated; }
        if (bVals[NTStats.BuiltinBoolSlot.LockLeftArm] != lockLeftArm) { bVals[NTStats.BuiltinBoolSlot.LockLeftArm] = lockLeftArm; BoolStats["lockleftarm"] = lockLeftArm; }
        if (bVals[NTStats.BuiltinBoolSlot.LockRightArm] != lockRightArm) { bVals[NTStats.BuiltinBoolSlot.LockRightArm] = lockRightArm; BoolStats["lockrightarm"] = lockRightArm; }
        if (bVals[NTStats.BuiltinBoolSlot.LockLeftLeg] != lockLeftLeg) { bVals[NTStats.BuiltinBoolSlot.LockLeftLeg] = lockLeftLeg; BoolStats["lockleftleg"] = lockLeftLeg; }
        if (bVals[NTStats.BuiltinBoolSlot.LockRightLeg] != lockRightLeg) { bVals[NTStats.BuiltinBoolSlot.LockRightLeg] = lockRightLeg; BoolStats["lockrightleg"] = lockRightLeg; }
        if (bVals[NTStats.BuiltinBoolSlot.ForceProne] != forceProne) { bVals[NTStats.BuiltinBoolSlot.ForceProne] = forceProne; BoolStats["forceprone"] = forceProne; }
        if (bVals[NTStats.BuiltinBoolSlot.Wheelchaired] != wheelchaired) { bVals[NTStats.BuiltinBoolSlot.Wheelchaired] = wheelchaired; BoolStats["wheelchaired"] = wheelchaired; }

        NTStats.BoolStatPlanEntry[] extraBools = plan.ExtraBoolStats;
        if (extraBools.Length > 0)
        {
            for (int i = 0; i < extraBools.Length; i++)
            {
                ref readonly NTStats.BoolStatPlanEntry entry = ref extraBools[i];
                Func<NTHuman, float, bool>? fn = entry.UpdateFn;
                if (fn == null)
                {
                    continue;
                }

                bool next = fn(this, deltaTime);
                ref bool slotRef = ref CollectionsMarshal.GetValueRefOrNullRef(BoolStats, entry.Name);
                if (!Unsafe.IsNullRef(ref slotRef))
                {
                    slotRef = next;
                }
                else
                {
                    BoolStats[entry.Name] = next;
                }
            }

            EnsureSnapshotSynced(charHealth);
            gSnap = globalSnap;
            gGen = globalSnapGen;
            gen = cycleGen;
            anesthesiaStr = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Anesthesia);
            drunkStr = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Drunk);
            lockLeftArm = bVals[NTStats.BuiltinBoolSlot.LockLeftArm];
            lockRightArm = bVals[NTStats.BuiltinBoolSlot.LockRightArm];
            lockLeftLeg = bVals[NTStats.BuiltinBoolSlot.LockLeftLeg];
            lockRightLeg = bVals[NTStats.BuiltinBoolSlot.LockRightLeg];
            wheelchaired = bVals[NTStats.BuiltinBoolSlot.Wheelchaired];
        }

        // 11 built-in float stats in exact BuiltinFloatSlot order
        hasTags = this.Tags.Tags.Count > 0;

        float healingRate = hasTags ? NTC.GetMultiplier(this, "healingrate") : 1f;

        float specificOrganHealMult = (hasTags ? NTC.GetMultiplier(this, "anyspecificorgandamage") : 1f)
            + Math.Clamp(SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfThiamine), 0f, 1f) * 4f;

        float newOrganDamage = (
            SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Sepsis) / 300f
            + SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Hypoxemia) / 400f
            + Math.Max(SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.RadiationSickness) - 25f, 0f) / 400f
        )
            * (hasTags ? NTC.GetMultiplier(this, "anyorgandamage") : 1f)
            * NTConfig.Hot.OrganDamageGainInt
            * deltaTime;

        float clottingRate = Math.Clamp(1f - SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.LiverDamage) / 100f, 0f, 1f)
            * healingRate
            * Math.Clamp(1f - SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfStreptokinase), 0f, 1f)
            * (hasTags ? NTC.GetMultiplier(this, "clottingrate") : 1f);

        float bloodAmount = Math.Clamp(100f - SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Bloodloss), 0f, 100f);

        float withdrawal = Math.Max(
            Math.Max(
                SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.OpiateWithdrawal),
                SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.ChemWithdrawal)),
            SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AlcoholWithdrawal));

        float availableOxygen = Math.Clamp(character.Oxygen, 0f, 100f);
        availableOxygen *= (1f - SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Fibrillation) / 100f);
        if (SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.CardiacArrest) > 1f
            || SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.LungDamage) == 100f
            || SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.LungRemoved) > 0.1)
        {
            availableOxygen = 0f;
        }

        float speedMultiplier = 1f;
        if (SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.SpinalCordInjury) > 0f) speedMultiplier = -9001f;
        if (SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Vomiting) > 0f) speedMultiplier *= .8f;
        if (SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.NauseaNt) > 0f) speedMultiplier *= .9f;
        if (anesthesiaStr > 0f) speedMultiplier *= .5f;
        if (SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.OpiateOverdose) > 50f) speedMultiplier *= .5f;

        if (withdrawal > 80f) speedMultiplier *= .5f;
        else if (withdrawal > 40f) speedMultiplier *= .7f;
        else if (withdrawal > 20f) speedMultiplier *= .9f;

        if (drunkStr > 80f) speedMultiplier *= .5f;
        else if (drunkStr > 40f) speedMultiplier *= .7f;
        else if (drunkStr > 20f) speedMultiplier *= .8f;

        float adrenaline = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfAdrenaline);
        speedMultiplier += adrenaline / 100f;

        if (NTC.CharacterSpeedMultipliers.Count > 0)
        {
            speedMultiplier *= (float)NTC.GetSpeed(this);
        }

        if (lockLeftLeg || lockRightLeg)
        {
            if (adrenaline < 0.1 || wheelchaired)
            {
                speedMultiplier *= .5f;
            }
        }

        bool isProne = lockLeftLeg && lockRightLeg;

        if (isProne && character.IsClimbing)
        {
            speedMultiplier *= .5f;
        }

        if ((isProne || wheelchaired) && lockLeftArm && lockRightArm)
        {
            speedMultiplier = -9001f;
        }
        else if (isProne && (lockLeftArm || lockRightArm))
        {
            speedMultiplier *= .8f;
        }

        float slowdown = Math.Clamp(100f * (1f - speedMultiplier), 0f, 100f);

        float bonegrowthCount = 0f;
        int bonegrowthSlot = NTPerfCache.WellKnownSlots.StimulatedBoneGrowth;
        if (SnapPresent(gGen, gen, bonegrowthSlot))
        {
            List<LimbType> limbs = HF.LimbsToCheck;
            for (int i = 0; i < limbs.Count; i++)
            {
                if (GetLimbStrengthFast(bonegrowthSlot, limbs[i], "stimulatedbonegrowth") > 0f) bonegrowthCount++;
            }
        }

        float burnDamage = 0f;
        int burnSlot = NTPerfCache.WellKnownSlots.Burn;
        if (SnapPresent(gGen, gen, burnSlot))
        {
            List<LimbType> limbs = HF.LimbsToCheck;
            for (int i = 0; i < limbs.Count; i++)
            {
                burnDamage += GetLimbStrengthFast(burnSlot, limbs[i], "burn", 0f);
            }
        }

        float[] fVals = builtinFloatValues;
        if (fVals[NTStats.BuiltinFloatSlot.HealingRate] != healingRate) { fVals[NTStats.BuiltinFloatSlot.HealingRate] = healingRate; FloatStats["healingrate"] = healingRate; }
        if (fVals[NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier] != specificOrganHealMult) { fVals[NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier] = specificOrganHealMult; FloatStats["specificOrganDamageHealMultiplier"] = specificOrganHealMult; }
        if (fVals[NTStats.BuiltinFloatSlot.NewOrganDamage] != newOrganDamage) { fVals[NTStats.BuiltinFloatSlot.NewOrganDamage] = newOrganDamage; FloatStats["neworgandamage"] = newOrganDamage; }
        if (fVals[NTStats.BuiltinFloatSlot.ClottingRate] != clottingRate) { fVals[NTStats.BuiltinFloatSlot.ClottingRate] = clottingRate; FloatStats["clottingrate"] = clottingRate; }
        if (fVals[NTStats.BuiltinFloatSlot.BloodAmount] != bloodAmount) { fVals[NTStats.BuiltinFloatSlot.BloodAmount] = bloodAmount; FloatStats["bloodamount"] = bloodAmount; }
        if (fVals[NTStats.BuiltinFloatSlot.Withdrawal] != withdrawal) { fVals[NTStats.BuiltinFloatSlot.Withdrawal] = withdrawal; FloatStats["withdrawal"] = withdrawal; }
        if (fVals[NTStats.BuiltinFloatSlot.AvailableOxygen] != availableOxygen) { fVals[NTStats.BuiltinFloatSlot.AvailableOxygen] = availableOxygen; FloatStats["availableoxygen"] = availableOxygen; }
        if (fVals[NTStats.BuiltinFloatSlot.SpeedMultiplier] != speedMultiplier) { fVals[NTStats.BuiltinFloatSlot.SpeedMultiplier] = speedMultiplier; FloatStats["speedmultiplier"] = speedMultiplier; }
        if (fVals[NTStats.BuiltinFloatSlot.Slowdown] != slowdown) { fVals[NTStats.BuiltinFloatSlot.Slowdown] = slowdown; FloatStats["slowdown"] = slowdown; }
        if (fVals[NTStats.BuiltinFloatSlot.BonegrowthCount] != bonegrowthCount) { fVals[NTStats.BuiltinFloatSlot.BonegrowthCount] = bonegrowthCount; FloatStats["bonegrowthCount"] = bonegrowthCount; }
        if (fVals[NTStats.BuiltinFloatSlot.BurnDamage] != burnDamage) { fVals[NTStats.BuiltinFloatSlot.BurnDamage] = burnDamage; FloatStats["burndamage"] = burnDamage; }

        NTStats.FloatStatPlanEntry[] extraFloats = plan.ExtraFloatStats;
        if (extraFloats.Length > 0)
        {
            for (int i = 0; i < extraFloats.Length; i++)
            {
                ref readonly NTStats.FloatStatPlanEntry entry = ref extraFloats[i];
                Func<NTHuman, float, float>? fn = entry.UpdateFn;
                if (fn == null)
                {
                    continue;
                }

                float next = fn(this, deltaTime);
                ref float slotRef = ref CollectionsMarshal.GetValueRefOrNullRef(FloatStats, entry.Name);
                if (!Unsafe.IsNullRef(ref slotRef))
                {
                    slotRef = next;
                }
                else
                {
                    FloatStats[entry.Name] = next;
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void UpdateStatsFallback(float deltaTime)
    {
        SyncBuiltinStatsFromDicts();

        foreach (var i in BoolStats)
        {
            string id = i.Key;
            bool val = i.Value;

            var stat = NTStats.StatRegistry[id];
            bool next = ((NTStats.NTStatBool)stat).UpdateFunction?.Invoke(this, deltaTime) ?? val;
            BoolStats[id] = next;

            int slot = NTStats.GetBuiltinBoolSlot(id);
            if (slot >= 0)
            {
                builtinBoolValues[slot] = next;
                builtinBoolMask |= 1 << slot;
            }
        }

        foreach (var i in FloatStats)
        {
            string id = i.Key;
            float val = i.Value;

            var stat = NTStats.StatRegistry[id];
            float next = ((NTStats.NTStatFloat)stat).UpdateFunction?.Invoke(this, deltaTime) ?? val;
            FloatStats[id] = next;

            int slot = NTStats.GetBuiltinFloatSlot(id);
            if (slot >= 0)
            {
                builtinFloatValues[slot] = next;
                builtinFloatMask |= 1 << slot;
            }
        }
    }

    public bool GetBoolStat(string StatID)
    {
        if (BoolStats.TryGetValue(StatID, out bool val))
        {
            return val;
        }

        HF.PrintError($"Trying to get an unknown bool stat : {StatID}. Target character : {this.Human.DisplayName}");

        return false;
    }

    public float GetFloatStat(string StatID)
    {
        if (FloatStats.TryGetValue(StatID, out float val))
        {
            return val;
        }

        HF.PrintError($"Trying to get an unknown double stat : {StatID}. Target character : {this.Human.DisplayName}");

        return 0;
    }

    public void SetBoolStat(string StatID, bool val)
    {
        ref bool slotRef = ref CollectionsMarshal.GetValueRefOrNullRef(BoolStats, StatID);
        if (!Unsafe.IsNullRef(ref slotRef))
        {
            slotRef = val;
            int slot = NTStats.GetBuiltinBoolSlot(StatID);
            if (slot >= 0)
            {
                builtinBoolValues[slot] = val;
                builtinBoolMask |= 1 << slot;
                statsAreCleanDefaults = false;
            }
            return;
        }

        HF.PrintError($"Trying to set an unknown bool stat : {StatID}. Target character : {this.Human.DisplayName}");
    }

    public void SetFloatStat(string StatID, float val)
    {
        ref float slotRef = ref CollectionsMarshal.GetValueRefOrNullRef(FloatStats, StatID);
        if (!Unsafe.IsNullRef(ref slotRef))
        {
            slotRef = val;
            int slot = NTStats.GetBuiltinFloatSlot(StatID);
            if (slot >= 0)
            {
                builtinFloatValues[slot] = val;
                builtinFloatMask |= 1 << slot;
                statsAreCleanDefaults = false;
            }
            return;
        }

        HF.PrintError($"Trying to set an unknown double stat : {StatID}. Target character : {this.Human.DisplayName}");
    }

    #endregion

    #region Afflictions

    // TODO : add debug prints

    public Affliction GetAffliction(string AfflictionID)
    {
        return HF.GetAffliction(this.Human, AfflictionID);
    }

    public Affliction? GetAfflictionLimb(string AfflictionID, LimbType Limb)
    {
        return HF.GetAfflictionLimb(this.Human, AfflictionID, Limb);
    }

    public float GetAfflictionStrength(string AfflictionID, float DefaultValue = 0f)
    {
        return HF.GetAfflictionStrength(this.Human, AfflictionID, DefaultValue);
    }

    public float GetAfflictionStrengthLimb(string AfflictionID, LimbType Limb, float DefaultValue = 0f)
    {
        return HF.GetAfflictionStrengthLimb(this.Human, Limb, AfflictionID, DefaultValue);
    }

    public void AddAffliction(string AfflictionID, float Strength, NTHuman Aggressor) => AddAffliction(AfflictionID, Strength, Aggressor.Human);

    public void AddAffliction(string AfflictionID, float Strength, Character? Aggressor = null)
    {
        HF.AddAffliction(this.Human, AfflictionID, Strength, Aggressor);
    }

    public void AddAfflictionLimb(string AfflictionID, LimbType Limb, float Strength, NTHuman Aggressor) => AddAfflictionLimb(AfflictionID, Limb, Strength, Aggressor.Human);

    public void AddAfflictionLimb(string AfflictionID, LimbType Limb, float Strength, Character? Aggressor = null)
    {
        HF.AddAfflictionLimb(this.Human, AfflictionID, Limb, Strength, Aggressor);
    }

    public void AddAfflictionResisted(string AfflictionID, float Strength, Character? Aggressor = null)
    {
        HF.AddAfflictionResisted(this.Human, AfflictionID, Strength, Aggressor);
    }

    public void SetAffliction(string AfflictionID, float Strength, Character? Aggressor = null)
    {
        HF.SetAffliction(this.Human, AfflictionID, Strength, Aggressor);
    }

    public void SetAfflictionLimb(string AfflictionID, LimbType Limb, float Strength, Character? Aggressor = null)
    {
        HF.SetAfflictionLimb(this.Human, AfflictionID, Limb, Strength, Aggressor);
    }

    public bool HasAffliction(string AfflictionID = "", float MinAmount = 0)
    {
        return HF.HasAffliction(this.Human, AfflictionID, MinAmount);
    }

    public bool HasAfflictionLimb(string AfflictionID = "", LimbType TargetLimb = LimbType.Torso, float MinAmount = 0)
    {
        return HF.HasAfflictionLimb(this.Human, AfflictionID, TargetLimb, MinAmount);
    }

    public bool HasAfflictionExtremity(string AfflictionID = "", LimbType GivenLimbType = LimbType.Torso, double MinAmount = 0.5)
    {
        return HF.HasAfflictionExtremity(this.Human, AfflictionID, GivenLimbType, MinAmount);
    }

    #endregion

    #region Update
    // ==== UPDATE ====

    [ThreadStatic]
    internal static Character? ActiveCycleCharacter;

    [ThreadStatic]
    internal static NTHuman? ActiveCycleHuman;

    private const int LimbTypeSlotCount = 19;

    private readonly struct ActiveNtAffliction
    {
        public readonly NTAfflictionPrefab Prefab;
        public readonly string Id;
        public readonly LimbType Limb;
        public readonly int SlotId;
        public readonly int ConstIndex;
        public readonly AfflictionPriority Priority;
        public readonly byte PriorityBit;
        public readonly bool IsConst;
        public readonly bool IsExecutable;

        public ActiveNtAffliction(
            NTAfflictionPrefab prefab,
            string id,
            LimbType limb,
            int slotId,
            int constIndex,
            AfflictionPriority priority,
            bool isConst,
            bool isExecutable)
        {
            Prefab = prefab;
            Id = id;
            Limb = limb;
            SlotId = slotId;
            ConstIndex = constIndex;
            Priority = priority;
            PriorityBit = (byte)(1 << (int)priority);
            IsConst = isConst;
            IsExecutable = isExecutable;
        }
    }

    private readonly struct FetchedAffliction
    {
        public readonly NTAfflictionPrefab Prefab;
        public readonly string Id;
        public readonly LimbType Limb;
        public readonly bool IsConst;

        public FetchedAffliction(NTAfflictionPrefab prefab, string id, LimbType limb, bool isConst)
        {
            Prefab = prefab;
            Id = id;
            Limb = limb;
            IsConst = isConst;
        }
    }

    private uint cycleGen;
    private CharacterHealth? snapCharHealthRef;
    private int snapAllSlotEpoch;
    private int snapAfflictionCount;
    private int snapDictVersion;
    private bool snapDictVersionValid;
    private int snapAfflictionIndexEpoch = -1;
    private int activeNtIndexEpoch;
    private bool activeNtBufferDirty;
    private bool hasActiveLimbConst;
    private readonly List<ActiveNtAffliction> activeNtBuffer = new(32);
    private readonly List<ActiveNtAffliction> activeExecutableBuffer = new(24);
    private FetchedAffliction[] fetchedArray = new FetchedAffliction[48];
    private int lastFetchedExecCount;
    private readonly List<Affliction> resistanceAfflictions = new(4);
    private readonly List<(Affliction Aff, CharacterHealth.LimbHealth? LimbHealth)> vitalityAfflictions = new(8);
    private Affliction?[] globalSnap = Array.Empty<Affliction?>();
    private uint[] globalSnapGen = Array.Empty<uint>();
    private Affliction?[] limbSnap = Array.Empty<Affliction?>();
    private uint[] limbSnapGen = Array.Empty<uint>();
    private bool hasStandardLimbHealths;
    private bool limbsHaveStandardHealthIndices;
    private Limb[]? cachedLimbsRef;
    private Limb?[]? cachedLimbsByType;
    private byte[]? cachedLimbSeveredBits;
    private Limb? cachedTorsoLimb;
    private bool hasMultipleLimbsOfSameType;
    private LimbType[]? limbHealthNormalizedTypes;
    private byte severedMask;
    private bool hasAnyResistanceAffliction;
    private bool hasAnyAbilityFlagAffliction;
    private bool paramsCacheInitialized;
    private CharacterParams? cachedParamsRef;
    private bool cachedDoesBleed;
    private bool cachedNeedsOxygen;
    private bool isHumanSpecies;
    private bool hasStandardImmunities;
    private NTPerfCache.CycleHookFlags cycleHookFlags;
    private bool cycleHasApplyAfflictionHooks;
    private bool cycleHasReduceAfflictionPatch;
    private bool cycleHasRecalculateVitalityPatch;
    private bool cycleCanUltraFastWrite;
    private bool cycleCanUltraFastReduce;
    private bool vitalityDirty;
    private int cycleDepth;
    private bool cycleManagedByHooks;
    private Character? prevActiveCycleCharacter;
    private NTHuman? prevActiveCycleHuman;
    private bool increasedHeartrateDelayReached;
    private int affDelayCachedVer;
    private int affDelayCachedCount;
    private uint snapHotGroupMask;
    private Inventory? cachedInventoryRef;
    private Inventory.ItemSlot? cachedOuterWearSlot;
    private Inventory.ItemSlot?[]? cachedInvSlots;
    private List<KeyValuePair<string, LimbType>>? lastFetchedList;
    private int lastFetchedListVersion;
    private int lastFetchedListCount;
    private ulong lastFetchedSeenConstMask;
    private int lastFetchedIndexEpoch;
    private bool lastFetchedUsedBitmaskOnly;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool HasHookInCycle(NTPerfCache.CycleHookFlags flag, string eventName)
    {
        if (cycleDepth > 0)
        {
            return (cycleHookFlags & flag) != 0;
        }

        return NTPerfCache.HasEventSubscribers(EventService, eventName);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool HasFetchOrUpdateAfflictionsSubscribersInCycle()
    {
        if (cycleDepth > 0)
        {
            return (cycleHookFlags & (NTPerfCache.CycleHookFlags.FetchAfflictions | NTPerfCache.CycleHookFlags.UpdateAfflictions)) != 0;
        }

        return HasFetchOrUpdateAfflictionsSubscribers();
    }

    internal bool HasAnyResistanceAffliction
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => hasAnyResistanceAffliction;
    }

    internal bool CycleHasApplyAfflictionHooks
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => cycleHasApplyAfflictionHooks;
    }

    internal bool CanFastReduceInCycle
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => !cycleHasReduceAfflictionPatch && hasStandardLimbHealths;
    }

    internal int SnapAfflictionCount
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => snapAfflictionCount;
    }

    internal bool IsInUpdateCycle
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => cycleDepth > 0;
    }

    internal bool HasValidTorsoLimb
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            Limb? torso = cachedTorsoLimb;
            return torso != null && !torso.Removed;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetActiveCycle(Character? target, [NotNullWhen(true)] out NTHuman? activeHuman)
    {
        if (ReferenceEquals(target, ActiveCycleCharacter))
        {
            activeHuman = ActiveCycleHuman;
            return activeHuman != null;
        }

        activeHuman = null;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void BeginUpdateCycle(bool managedByHooks = false, bool forDamage = false)
    {
        if (cycleDepth > 0)
        {
            cycleDepth++;
            return;
        }

        prevActiveCycleCharacter = ActiveCycleCharacter;
        prevActiveCycleHuman = ActiveCycleHuman;
        cycleDepth = 1;
        cycleManagedByHooks = managedByHooks;
        vitalityDirty = false;

        NTPerfCache.EnsureCachesFreshForCycle();
        RefreshCycleState(recomputeHookFlags: true, forDamage: forDamage);

        ActiveCycleCharacter = this.Human;
        ActiveCycleHuman = this;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void FlushVitalityIfDirty()
    {
        if (!vitalityDirty)
        {
            return;
        }

        vitalityDirty = false;
        Character? human = this.Human;
        CharacterHealth? charHealth = human?.CharacterHealth;
        if (charHealth == null || human!.IdFreed)
        {
            return;
        }

        if (!cycleHasRecalculateVitalityPatch
            && ReferenceEquals(snapCharHealthRef, charHealth)
            && charHealth.afflictions.Count == snapAfflictionCount
            && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch
            && (!snapDictVersionValid || NTPerfCache.GetAfflictionsDictVersion(charHealth.afflictions) == snapDictVersion))
        {
            charHealth.vitality = charHealth.MaxVitality;
            charHealth.IsParalyzed = false;
            if (!charHealth.Unkillable && !charHealth.Character.GodMode)
            {
                int vitCount = vitalityAfflictions.Count;
                for (int i = 0; i < vitCount; i++)
                {
                    (Affliction aff, CharacterHealth.LimbHealth? lh) = vitalityAfflictions[i];
                    float decrease = aff.GetVitalityDecrease(charHealth);
                    if (decrease != 0f)
                    {
                        if (lh != null)
                        {
                            decrease *= CharacterHealth.GetVitalityMultiplier(aff, lh);
                        }
                        charHealth.vitality -= decrease;
                        aff.CalculateDamagePerSecond(decrease);
                    }
                    else if (aff.DamagePerSecond != 0f || aff.PreviousVitalityDecrease != 0f || aff.DamagePerSecondTimer >= 1f)
                    {
                        aff.CalculateDamagePerSecond(0f);
                    }
                    if (aff.Strength >= aff.Prefab.MaxStrength && aff.Prefab.AfflictionType == AfflictionPrefab.ParalysisType)
                    {
                        charHealth.IsParalyzed = true;
                    }
                }
            }

            if (charHealth.Vitality <= charHealth.MinVitality)
            {
                charHealth.KillIfOutOfVitality();
            }
            return;
        }

        charHealth.RecalculateVitality();
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void EndUpdateCycle()
    {
        if (cycleDepth <= 0)
        {
            return;
        }

        cycleDepth--;
        if (cycleDepth > 0)
        {
            return;
        }

        FlushVitalityIfDirty();
        cycleManagedByHooks = false;
        lastFetchedList = null;
        lastFetchedUsedBitmaskOnly = false;

        if (ReferenceEquals(ActiveCycleHuman, this))
        {
            ActiveCycleCharacter = prevActiveCycleCharacter;
            ActiveCycleHuman = prevActiveCycleHuman;
        }

        prevActiveCycleCharacter = null;
        prevActiveCycleHuman = null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void MarkVitalityDirty()
    {
        vitalityDirty = true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void MarkHasResistanceAffliction()
    {
        hasAnyResistanceAffliction = true;
        cycleCanUltraFastWrite = false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void MarkHotGroupBits(uint bits)
    {
        snapHotGroupMask |= bits;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool HasAbilityFlagInCycle(AbilityFlags flag)
    {
        Character? human = this.Human;
        if (human == null)
        {
            return false;
        }

        if ((human.abilityFlags & flag) != 0)
        {
            return true;
        }

        CharacterHealth? charHealth = human.CharacterHealth;
        if (charHealth == null)
        {
            return false;
        }

        if (cycleDepth > 0
            && !hasAnyAbilityFlagAffliction
            && charHealth.afflictions.Count == snapAfflictionCount
            && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch
            && (!snapDictVersionValid || NTPerfCache.GetAfflictionsDictVersion(charHealth.afflictions) == snapDictVersion))
        {
            return false;
        }

        return charHealth.HasFlag(flag);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool IsLimbSeveredInCycle(int normalizedLimbIdx)
    {
        return (severedMask & (1 << normalizedLimbIdx)) != 0;
    }

    internal void RefreshSeveredMask()
    {
        Limb[]? limbs = this.Human?.AnimController?.Limbs;
        if (limbs == null)
        {
            severedMask = 0;
            return;
        }

        byte mask = 0;
        for (int i = 0; i < limbs.Length; i++)
        {
            Limb? subLimb = limbs[i];
            if (subLimb != null && subLimb.IsSevered)
            {
                int idx = NTPerfCache.LimbTypeToIndex(NTPerfCache.NormalizeLimbTypeFast(subLimb.type));
                if (idx >= 0)
                {
                    mask |= (byte)(1 << idx);
                }
            }
        }

        severedMask = mask;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Limb? GetCachedLimb(LimbType limbType, bool excludeSevered)
    {
        AnimController? animController = this.Human.AnimController;
        if (animController == null)
        {
            return null;
        }

        Limb?[]? map = cachedLimbsByType;
        if (!hasMultipleLimbsOfSameType && map != null && ReferenceEquals(cachedLimbsRef, animController.Limbs) && (uint)limbType < (uint)map.Length)
        {
            Limb? limb = map[(int)limbType];
            if (limb == null || limb.Removed || (excludeSevered && limb.IsSevered))
            {
                return null;
            }

            return limb;
        }

        return animController.GetLimb(limbType, excludeSevered: excludeSevered);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float GetResistanceInCycle(CharacterHealth charHealth, AfflictionPrefab prefab, LimbType limbType)
    {
        EnsureSnapshotSynced(charHealth);

        if (!hasAnyResistanceAffliction)
        {
            return NTPerfCache.GetAbilityOnlyResistanceFast(charHealth, prefab);
        }

        return NTPerfCache.GetResistanceFromListFast(charHealth, resistanceAfflictions, prefab, limbType);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float GetResistanceInCycleUnchecked(CharacterHealth charHealth, AfflictionPrefab prefab, LimbType limbType)
    {
        if (!hasAnyResistanceAffliction)
        {
            return NTPerfCache.GetAbilityOnlyResistanceFast(charHealth, prefab);
        }

        return NTPerfCache.GetResistanceFromListFast(charHealth, resistanceAfflictions, prefab, limbType);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool CanFastWriteInCycle(CharacterHealth charHealth)
    {
        return !cycleHasApplyAfflictionHooks
            && isHumanSpecies
            && hasStandardImmunities
            && charHealth.MaxVitality == 100f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void EnsureSnapshotSynced(CharacterHealth charHealth)
    {
        if (charHealth.afflictions.Count != snapAfflictionCount || snapAllSlotEpoch != NTPerfCache.AllSlotEpoch)
        {
            RefreshAfflictionSnapshot(charHealth);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Affliction? GetGlobalSnap(CharacterHealth charHealth, int allSlotId)
    {
        EnsureSnapshotSynced(charHealth);

        uint[] gens = globalSnapGen;
        if ((uint)allSlotId >= (uint)gens.Length)
        {
            return null;
        }

        return gens[allSlotId] == cycleGen ? globalSnap[allSlotId] : null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Affliction? GetLimbSnap(CharacterHealth charHealth, int allSlotId, Limb limb, Identifier fallbackId)
    {
        EnsureSnapshotSynced(charHealth);

        if (hasStandardLimbHealths)
        {
            int compactLimbSlot = NTPerfCache.GetLimbSlotId(allSlotId);
            if (compactLimbSlot < 0)
            {
                return null;
            }

            int healthIndex = limb.HealthIndex;
            if ((uint)healthIndex < 6u)
            {
                int limbSlot = compactLimbSlot * 6 + healthIndex;
                uint[] gens = limbSnapGen;
                if ((uint)limbSlot >= (uint)gens.Length)
                {
                    return null;
                }

                return gens[limbSlot] == cycleGen ? limbSnap[limbSlot] : null;
            }
        }

        return NTPerfCache.GetAfflictionOnLimbFast(charHealth, fallbackId, limb);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Affliction? GetLimbSnapByPrefab(CharacterHealth charHealth, int allSlotId, AfflictionPrefab prefab, Limb limb)
    {
        return GetLimbSnapByPrefabCompact(charHealth, NTPerfCache.GetLimbSlotId(allSlotId), prefab, limb);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Affliction? GetLimbSnapByPrefabCompact(CharacterHealth charHealth, int compactLimbSlot, AfflictionPrefab prefab, Limb limb)
    {
        EnsureSnapshotSynced(charHealth);

        if (hasStandardLimbHealths)
        {
            if (compactLimbSlot < 0)
            {
                return null;
            }

            int healthIndex = limb.HealthIndex;
            if ((uint)healthIndex < 6u)
            {
                int limbSlot = compactLimbSlot * 6 + healthIndex;
                uint[] gens = limbSnapGen;
                if ((uint)limbSlot >= (uint)gens.Length)
                {
                    return null;
                }

                return gens[limbSlot] == cycleGen ? limbSnap[limbSlot] : null;
            }
        }

        return NTPerfCache.GetAfflictionOnLimbByPrefabFast(charHealth, prefab, limb);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Affliction? GetLimbSnapBySlot(CharacterHealth charHealth, int allSlotId, Limb limb)
    {
        EnsureSnapshotSynced(charHealth);

        int compactLimbSlot = NTPerfCache.GetLimbSlotId(allSlotId);
        if (compactLimbSlot < 0)
        {
            return null;
        }

        int healthIndex = limb.HealthIndex;
        if ((uint)healthIndex < 6u)
        {
            int limbSlot = compactLimbSlot * 6 + healthIndex;
            uint[] gens = limbSnapGen;
            if ((uint)limbSlot < (uint)gens.Length && gens[limbSlot] == cycleGen)
            {
                return limbSnap[limbSlot];
            }
        }

        return null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Affliction? GetLimbSnapByCompactSlotUnchecked(int compactLimbSlot, int healthIndex)
    {
        if (compactLimbSlot < 0)
        {
            return null;
        }

        int limbSlot = compactLimbSlot * 6 + healthIndex;
        uint[] gens = limbSnapGen;
        return (uint)limbSlot < (uint)gens.Length && gens[limbSlot] == cycleGen ? limbSnap[limbSlot] : null;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void RecordAfflictionInSnap(
        CharacterHealth charHealth,
        int allSlotId,
        int compactLimbSlot,
        uint hotGroupBits,
        AfflictionPrefab prefab,
        Affliction added,
        Limb? limb,
        CharacterHealth.LimbHealth? limbHealth,
        bool hasResistanceEffects,
        bool canDecreaseOrParalyzeVitality,
        bool canGrantAbilityFlags,
        bool dictAppendedAtEnd)
    {
        if (allSlotId >= globalSnapGen.Length)
        {
            EnsureGlobalSnapCapacity(allSlotId + 1);
        }

        snapHotGroupMask |= hotGroupBits;
        if (canGrantAbilityFlags)
        {
            hasAnyAbilityFlagAffliction = true;
        }

        uint gen = cycleGen;
        if (!prefab.LimbSpecific)
        {
            globalSnap[allSlotId] = added;
            globalSnapGen[allSlotId] = gen;
        }
        else
        {
            if (hasStandardLimbHealths && limb != null && compactLimbSlot >= 0)
            {
                int healthIndex = limb.HealthIndex;
                if ((uint)healthIndex < 6u)
                {
                    int limbSlot = compactLimbSlot * 6 + healthIndex;
                    if (limbSlot >= limbSnapGen.Length)
                    {
                        EnsureLimbSnapCapacity(Math.Max(compactLimbSlot + 1, NTPerfCache.LimbSlotCount));
                    }
                    limbSnap[limbSlot] = added;
                    limbSnapGen[limbSlot] = gen;
                }
            }

            if (globalSnapGen[allSlotId] != gen)
            {
                globalSnap[allSlotId] = added;
                globalSnapGen[allSlotId] = gen;
            }
        }

        if (hasResistanceEffects)
        {
            resistanceAfflictions.Add(added);
            if (!hasAnyResistanceAffliction
                && added.Strength >= prefab.ActivationThreshold
                && added.GetActiveEffect() is { ResistanceFor.IsDefaultOrEmpty: false })
            {
                hasAnyResistanceAffliction = true;
                cycleCanUltraFastWrite = false;
            }
        }

        if (canDecreaseOrParalyzeVitality)
        {
            vitalityAfflictions.Add((added, limbHealth));
        }

        snapCharHealthRef = charHealth;
        snapAfflictionCount = charHealth.afflictions.Count;
        snapDictVersion = NTPerfCache.GetAfflictionsDictVersion(charHealth.afflictions);
        snapDictVersionValid = NTPerfCache.HasAfflictionsDictVersionGetter;

        if (!activeNtBufferDirty)
        {
            NTPerfCache.EnsureAfflictionIndexFresh();
            if (activeNtIndexEpoch != NTPerfCache.AfflictionIndexEpoch)
            {
                activeNtBufferDirty = true;
                return;
            }

            NTPerfCache.AfflictionPrefabInfo info = NTPerfCache.GetPrefabInfoUnchecked(prefab);
            if (info.NtPrefab != null)
            {
                if (dictAppendedAtEnd)
                {
                    LimbType limbType;
                    if (prefab.LimbSpecific)
                    {
                        LimbType[]? limbHealthTypes = limbHealthNormalizedTypes;
                        if (limb != null
                            && limbHealthTypes != null
                            && (uint)limb.HealthIndex < (uint)limbHealthTypes.Length
                            && limbHealthTypes[limb.HealthIndex] != LimbType.None)
                        {
                            limbType = limbHealthTypes[limb.HealthIndex];
                        }
                        else if (limb != null)
                        {
                            limbType = NTPerfCache.NormalizeLimbTypeFast(limb.type);
                        }
                        else
                        {
                            limbType = NTPerfCache.NormalizeLimbTypeFast(charHealth.GetAfflictionLimb(added).type);
                        }
                    }
                    else
                    {
                        limbType = info.NormalizedIndicatorLimb;
                    }

                    if (info.IsConst && info.NtPrefab.LimbSpecific)
                    {
                        hasActiveLimbConst = true;
                    }

                    bool isExecutable = info.IsConst || !info.NtPrefab.IsNoOpUpdate();
                    var activeItem = new ActiveNtAffliction(
                        info.NtPrefab,
                        info.IdString,
                        limbType,
                        info.NtSlotId,
                        info.ConstIndex,
                        info.NtPrefab.Priority,
                        info.IsConst,
                        isExecutable);
                    activeNtBuffer.Add(activeItem);
                    if (isExecutable)
                    {
                        activeExecutableBuffer.Add(activeItem);
                    }
                }
                else
                {
                    activeNtBufferDirty = true;
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool HasAnyAfflictionInSnap(int allSlotId)
    {
        if (cycleDepth <= 0 || allSlotId < 0)
        {
            return true;
        }

        Character? target = this.Human;
        CharacterHealth? charHealth = target?.CharacterHealth;
        if (charHealth == null)
        {
            return true;
        }

        return GetGlobalSnap(charHealth, allSlotId) != null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float GetGlobalStrengthFast(int allSlotId, string fallbackId, float defaultValue = 0f)
    {
        if (cycleDepth > 0 && allSlotId >= 0)
        {
            Character? target = this.Human;
            CharacterHealth? charHealth = target?.CharacterHealth;
            if (charHealth != null)
            {
                Affliction? aff = GetGlobalSnap(charHealth, allSlotId);
                return aff == null ? defaultValue : HF.NormalizeFloat(aff.Strength);
            }
        }

        return HF.GetAfflictionStrength(this.Human, fallbackId, defaultValue);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool HasGlobalAfflictionFast(int allSlotId, string fallbackId, float minAmount = 0f)
    {
        if (cycleDepth > 0 && allSlotId >= 0)
        {
            Character? target = this.Human;
            CharacterHealth? charHealth = target?.CharacterHealth;
            if (charHealth != null)
            {
                Affliction? aff = GetGlobalSnap(charHealth, allSlotId);
                return aff != null && aff.Strength >= minAmount;
            }
        }

        return HF.HasAffliction(this.Human, fallbackId, minAmount);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float GetLimbStrengthFast(int allSlotId, LimbType limbType, string fallbackId, float defaultValue = 0f)
    {
        if (cycleDepth > 0 && allSlotId >= 0)
        {
            Character? target = this.Human;
            CharacterHealth? charHealth = target?.CharacterHealth;
            if (target != null && charHealth != null && !target.IdFreed)
            {
                LimbType resolvedLimbType = limbType switch
                {
                    LimbType.LeftLeg or LimbType.LeftFoot => IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.LeftLeg)) ? LimbType.LeftThigh : limbType,
                    LimbType.RightLeg or LimbType.RightFoot => IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.RightLeg)) ? LimbType.RightThigh : limbType,
                    _ => limbType
                };

                Limb? realLimb = GetCachedLimb(resolvedLimbType, excludeSevered: false);
                if (realLimb == null)
                {
                    return defaultValue;
                }

                Affliction? aff = hasStandardLimbHealths
                    ? GetLimbSnapBySlot(charHealth, allSlotId, realLimb)
                    : GetLimbSnap(charHealth, allSlotId, realLimb, NTPerfCache.GetIdentifier(fallbackId));
                return aff == null ? defaultValue : HF.NormalizeFloat(aff.Strength);
            }
        }

        return HF.GetAfflictionStrengthLimb(this.Human, limbType, fallbackId, defaultValue);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool HasLimbAfflictionFast(int allSlotId, LimbType limbType, string fallbackId, float minAmount = 0f)
    {
        if (cycleDepth > 0 && allSlotId >= 0)
        {
            Character? target = this.Human;
            CharacterHealth? charHealth = target?.CharacterHealth;
            if (target != null && charHealth != null)
            {
                LimbType resolvedLimbType = limbType switch
                {
                    LimbType.LeftLeg or LimbType.LeftFoot => IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.LeftLeg)) ? LimbType.LeftThigh : limbType,
                    LimbType.RightLeg or LimbType.RightFoot => IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.RightLeg)) ? LimbType.RightThigh : limbType,
                    _ => limbType
                };

                Limb? realLimb = GetCachedLimb(resolvedLimbType, excludeSevered: true);
                if (realLimb == null)
                {
                    return false;
                }

                Affliction? aff = hasStandardLimbHealths
                    ? GetLimbSnapBySlot(charHealth, allSlotId, realLimb)
                    : GetLimbSnap(charHealth, allSlotId, realLimb, NTPerfCache.GetIdentifier(fallbackId));
                return aff != null && aff.Strength >= minAmount;
            }
        }

        return HF.HasAfflictionLimb(this.Human, fallbackId, limbType, minAmount);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void SetGlobalAfflictionFast(int allSlotId, string fallbackId, float strength, Character? aggressor = null)
    {
        if (cycleDepth > 0)
        {
            ref readonly NTPerfCache.StringAfflictionEntry entry = ref NTPerfCache.GetEntryRefOrNullBySlot(allSlotId);
            if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in entry)))
            {
                if (cycleCanUltraFastWrite && (aggressor == null || ReferenceEquals(aggressor, this.Human)) && entry.IsUltraFastSimpleGlobal)
                {
                    CharacterHealth charHealth = this.Human.CharacterHealth;
                    if (charHealth.afflictions.Count == snapAfflictionCount
                        && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch
                        && (uint)allSlotId < (uint)globalSnapGen.Length)
                    {
                        if (globalSnapGen[allSlotId] == cycleGen)
                        {
                            Affliction? existing = globalSnap[allSlotId];
                            if (existing != null)
                            {
                                float normalizedStrength = HF.NormalizeFloat(strength);
                                float prev = existing.Strength;
                                if (normalizedStrength <= 0f)
                                {
                                    if (prev <= 0f)
                                    {
                                        return;
                                    }

                                    existing.Strength = 0f;
                                    if (existing.Duration != 0f) existing.Duration = 0f;
                                    if (!ReferenceEquals(existing.Source, this.Human)) existing.Source = this.Human;
                                    if (entry.AffectsVitality)
                                    {
                                        vitalityDirty = true;
                                    }
                                    return;
                                }

                                float clamped = Math.Min(entry.MaxStrength, normalizedStrength);
                                if (clamped != prev)
                                {
                                    existing.Strength = clamped;
                                    if (existing.Duration != 0f) existing.Duration = 0f;
                                    if (!ReferenceEquals(existing.Source, this.Human)) existing.Source = this.Human;
                                    snapHotGroupMask |= entry.HotGroupBits;
                                    if (entry.AffectsVitality)
                                    {
                                        vitalityDirty = true;
                                    }
                                }
                                return;
                            }
                        }

                        if (HF.NormalizeFloat(strength) <= 0f)
                        {
                            return;
                        }
                    }
                }

                HF.SetGlobalAfflictionInCycle(this, in entry, fallbackId, strength, aggressor);
                return;
            }
        }

        HF.SetAffliction(this.Human, fallbackId, strength, aggressor);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void AddGlobalAfflictionFast(int allSlotId, string fallbackId, float delta, Character? aggressor = null)
    {
        if (delta == 0f)
        {
            return;
        }

        if (cycleDepth > 0)
        {
            ref readonly NTPerfCache.StringAfflictionEntry entry = ref NTPerfCache.GetEntryRefOrNullBySlot(allSlotId);
            if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in entry)))
            {
                if (cycleCanUltraFastWrite && (aggressor == null || ReferenceEquals(aggressor, this.Human)) && entry.IsUltraFastSimpleGlobal)
                {
                    CharacterHealth charHealth = this.Human.CharacterHealth;
                    if (charHealth.afflictions.Count == snapAfflictionCount
                        && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch
                        && (uint)allSlotId < (uint)globalSnapGen.Length)
                    {
                        if (globalSnapGen[allSlotId] == cycleGen)
                        {
                            Affliction? existing = globalSnap[allSlotId];
                            if (existing != null)
                            {
                                float prev = HF.NormalizeFloat(existing.Strength);
                                float next = HF.NormalizeFloat(prev + delta);
                                if (next <= 0f)
                                {
                                    if (prev <= 0f)
                                    {
                                        return;
                                    }

                                    existing.Strength = 0f;
                                    if (existing.Duration != 0f) existing.Duration = 0f;
                                    if (!ReferenceEquals(existing.Source, this.Human)) existing.Source = this.Human;
                                    if (entry.AffectsVitality)
                                    {
                                        vitalityDirty = true;
                                    }
                                    return;
                                }

                                float clamped = Math.Min(entry.MaxStrength, next);
                                if (clamped != prev)
                                {
                                    existing.Strength = clamped;
                                    if (existing.Duration != 0f) existing.Duration = 0f;
                                    if (!ReferenceEquals(existing.Source, this.Human)) existing.Source = this.Human;
                                    snapHotGroupMask |= entry.HotGroupBits;
                                    if (entry.AffectsVitality)
                                    {
                                        vitalityDirty = true;
                                    }
                                }
                                return;
                            }
                        }

                        if (HF.NormalizeFloat(delta) <= 0f)
                        {
                            return;
                        }
                    }
                }

                HF.AddGlobalAfflictionInCycle(this, in entry, fallbackId, delta, aggressor);
                return;
            }
        }

        HF.AddAffliction(this.Human, fallbackId, delta, aggressor);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void SetLimbAfflictionFast(int allSlotId, string fallbackId, LimbType limb, float strength, Character? aggressor = null)
    {
        if (cycleDepth > 0)
        {
            ref readonly NTPerfCache.StringAfflictionEntry entry = ref NTPerfCache.GetEntryRefOrNullBySlot(allSlotId);
            if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in entry)))
            {
                if (cycleCanUltraFastWrite && aggressor == null && entry.IsUltraFastSimpleLimb)
                {
                    CharacterHealth charHealth = this.Human.CharacterHealth;
                    if (charHealth.afflictions.Count == snapAfflictionCount
                        && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch
                        && TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _))
                    {
                        Affliction? existing = GetLimbSnapByCompactSlotUnchecked(entry.LimbSlotId, healthIndex);
                        if (existing != null)
                        {
                            float normalizedStrength = HF.NormalizeFloat(strength);
                            float prev = existing.Strength;
                            if (normalizedStrength <= 0f)
                            {
                                if (prev <= 0f)
                                {
                                    return;
                                }

                                existing.Strength = 0f;
                                if (existing.Duration != 0f) existing.Duration = 0f;
                                if (entry.AffectsVitality)
                                {
                                    vitalityDirty = true;
                                }
                                return;
                            }

                            float clamped = Math.Min(entry.MaxStrength, normalizedStrength);
                            if (clamped != prev)
                            {
                                existing.Strength = clamped;
                                if (existing.Duration != 0f) existing.Duration = 0f;
                                snapHotGroupMask |= entry.HotGroupBits;
                                if (entry.AffectsVitality)
                                {
                                    vitalityDirty = true;
                                }
                            }
                            return;
                        }
                        else if (HF.NormalizeFloat(strength) <= 0f)
                        {
                            return;
                        }
                    }
                }

                HF.SetLimbAfflictionInCycle(this, in entry, fallbackId, limb, strength, aggressor);
                return;
            }
        }

        HF.SetAfflictionLimb(this.Human, fallbackId, limb, strength, aggressor);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void AddLimbAfflictionFast(int allSlotId, string fallbackId, LimbType limb, float delta, Character? aggressor = null)
    {
        if (delta == 0f)
        {
            return;
        }

        if (cycleDepth > 0)
        {
            ref readonly NTPerfCache.StringAfflictionEntry entry = ref NTPerfCache.GetEntryRefOrNullBySlot(allSlotId);
            if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in entry)))
            {
                if (delta < 0f)
                {
                    if (cycleCanUltraFastReduce
                        && (aggressor == null || ReferenceEquals(aggressor, this.Human)))
                    {
                        CharacterHealth charHealth = this.Human.CharacterHealth;
                        if (charHealth.afflictions.Count == snapAfflictionCount
                            && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch
                            && TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _))
                        {
                            int[]? typeMatchSlots = entry.TypeMatchLimbSlotIds;
                            bool hasTypeMatch = false;
                            if (typeMatchSlots != null)
                            {
                                for (int i = 0; i < typeMatchSlots.Length; i++)
                                {
                                    if (GetLimbSnapByCompactSlotUnchecked(typeMatchSlots[i], healthIndex) != null)
                                    {
                                        hasTypeMatch = true;
                                        break;
                                    }
                                }
                            }

                            if (!hasTypeMatch)
                            {
                                Affliction? existing = GetLimbSnapByCompactSlotUnchecked(entry.LimbSlotId, healthIndex);
                                if (existing == null)
                                {
                                    return;
                                }

                                float amount = HF.NormalizeFloat(-delta);
                                if (amount <= 0f)
                                {
                                    return;
                                }

                                if (existing.Strength < amount)
                                {
                                    existing.Strength = 0f;
                                    AchievementManager.OnAfflictionRemoved(existing, this.Human);
                                }
                                else
                                {
                                    existing.Strength -= amount;
                                }

                                if (entry.AffectsVitality)
                                {
                                    vitalityDirty = true;
                                }
                                return;
                            }
                        }
                    }
                }
                else if (cycleCanUltraFastWrite
                    && (aggressor == null || ReferenceEquals(aggressor, this.Human))
                    && entry.IsUltraFastSimpleLimb)
                {
                    CharacterHealth charHealth = this.Human.CharacterHealth;
                    if (charHealth.afflictions.Count == snapAfflictionCount
                        && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch
                        && TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _))
                    {
                        Affliction? existing = GetLimbSnapByCompactSlotUnchecked(entry.LimbSlotId, healthIndex);
                        if (existing != null)
                        {
                            float prev = existing.Strength;
                            float clamped = Math.Min(entry.MaxStrength, prev + delta);
                            if (clamped != prev)
                            {
                                existing.Strength = clamped;
                                snapHotGroupMask |= entry.HotGroupBits;
                                if (entry.AffectsVitality)
                                {
                                    vitalityDirty = true;
                                }
                            }
                            if (existing.Duration != 0f) existing.Duration = 0f;
                            if (!ReferenceEquals(existing.Source, this.Human)) existing.Source = this.Human;
                            return;
                        }
                    }
                }

                HF.AddLimbAfflictionInCycle(this, in entry, fallbackId, limb, delta, aggressor);
                return;
            }
        }

        HF.AddAfflictionLimb(this.Human, fallbackId, limb, delta, aggressor);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void AddLimbAfflictionAtIndexFast(int allSlotId, int compactLimbSlot, string fallbackId, LimbType limb, int healthIndex, float delta)
    {
        if (delta == 0f)
        {
            return;
        }

        ref readonly NTPerfCache.StringAfflictionEntry entry = ref NTPerfCache.GetEntryRefOrNullBySlot(allSlotId);
        if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in entry)))
        {
            CharacterHealth charHealth = this.Human.CharacterHealth;
            if (charHealth.afflictions.Count == snapAfflictionCount && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch)
            {
                if (delta < 0f)
                {
                    if (cycleCanUltraFastReduce)
                    {
                        int[]? typeMatchSlots = entry.TypeMatchLimbSlotIds;
                        bool hasTypeMatch = false;
                        if (typeMatchSlots != null)
                        {
                            for (int i = 0; i < typeMatchSlots.Length; i++)
                            {
                                if (GetLimbSnapByCompactSlotUnchecked(typeMatchSlots[i], healthIndex) != null)
                                {
                                    hasTypeMatch = true;
                                    break;
                                }
                            }
                        }

                        if (!hasTypeMatch)
                        {
                            Affliction? existing = GetLimbSnapByCompactSlotUnchecked(compactLimbSlot, healthIndex);
                            if (existing == null)
                            {
                                return;
                            }

                            float amount = HF.NormalizeFloat(-delta);
                            if (amount <= 0f)
                            {
                                return;
                            }

                            if (existing.Strength < amount)
                            {
                                existing.Strength = 0f;
                                AchievementManager.OnAfflictionRemoved(existing, this.Human);
                            }
                            else
                            {
                                existing.Strength -= amount;
                            }

                            if (entry.AffectsVitality)
                            {
                                vitalityDirty = true;
                            }
                            return;
                        }
                    }
                }
                else if (cycleCanUltraFastWrite && entry.IsUltraFastSimpleLimb)
                {
                    Affliction? existing = GetLimbSnapByCompactSlotUnchecked(compactLimbSlot, healthIndex);
                    if (existing != null)
                    {
                        float prev = existing.Strength;
                        float clamped = Math.Min(entry.MaxStrength, prev + delta);
                        if (clamped != prev)
                        {
                            existing.Strength = clamped;
                            snapHotGroupMask |= entry.HotGroupBits;
                            if (entry.AffectsVitality)
                            {
                                vitalityDirty = true;
                            }
                        }
                        if (existing.Duration != 0f) existing.Duration = 0f;
                        if (!ReferenceEquals(existing.Source, this.Human)) existing.Source = this.Human;
                        return;
                    }
                }
            }

            HF.AddLimbAfflictionInCycle(this, in entry, fallbackId, limb, delta, null);
            return;
        }

        HF.AddAfflictionLimb(this.Human, fallbackId, limb, delta, null);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal float GetResistanceFast(int allSlotId, string fallbackId, LimbType limbType = LimbType.Torso)
    {
        if (cycleDepth > 0)
        {
            ref readonly NTPerfCache.StringAfflictionEntry entry = ref NTPerfCache.GetEntryRefOrNullBySlot(allSlotId);
            if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in entry)))
            {
                Character? target = this.Human;
                CharacterHealth? charHealth = target?.CharacterHealth;
                if (charHealth != null)
                {
                    return GetResistanceInCycle(charHealth, entry.Prefab!, limbType);
                }
            }
        }

        return HF.GetResistance(this.Human, fallbackId, limbType);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void AddGlobalAfflictionResistedFast(int allSlotId, string fallbackId, float strength, Character? aggressor = null)
    {
        if (cycleDepth > 0)
        {
            ref readonly NTPerfCache.StringAfflictionEntry entry = ref NTPerfCache.GetEntryRefOrNullBySlot(allSlotId);
            if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in entry)))
            {
                HF.AddGlobalAfflictionResistedInCycle(this, in entry, fallbackId, strength, aggressor);
                return;
            }
        }

        HF.AddAfflictionResisted(this.Human, fallbackId, strength, aggressor);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal void RefreshCycleStateAfterExternalCall(bool forDamage = false)
    {
        lastFetchedList = null;
        lastFetchedUsedBitmaskOnly = false;
        SyncBuiltinStatsFromDicts();
        NTPerfCache.EnsureCachesFreshForCycle();
        NTPerfCache.CycleHookFlags freshFlags = forDamage && !NTPerfCache.UseWaveHookFlags
            ? NTPerfCache.ComputeDamageCycleHookFlags(EventService)
            : NTPerfCache.ComputeCycleHookFlags(EventService);
        if (NTPerfCache.UseWaveHookFlags)
        {
            NTPerfCache.WaveHookFlags = freshFlags;
        }

        if (cycleDepth > 0)
        {
            cycleHookFlags = freshFlags;
            cycleHasApplyAfflictionHooks = (freshFlags & NTPerfCache.CycleHookFlags.ApplyAffliction) != 0;
            cycleHasReduceAfflictionPatch = (freshFlags & NTPerfCache.CycleHookFlags.ReduceAffliction) != 0;
            cycleHasRecalculateVitalityPatch = (freshFlags & NTPerfCache.CycleHookFlags.RecalculateVitality) != 0;
            NTPerfCache.RefreshAllBuiltinConstantsDefault();
            RefreshCycleState(recomputeHookFlags: false);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void RefreshCycleState(bool recomputeHookFlags = true, bool forDamage = false)
    {
        Character? character = this.Human;
        CharacterHealth? charHealth = character?.CharacterHealth;
        if (character == null || charHealth == null)
        {
            return;
        }

        AnimController? animController = character.AnimController;
        Limb[]? limbs = animController?.Limbs;
        int lhCount = charHealth.limbHealths.Count;
        bool prevHasStandardLimbHealths = hasStandardLimbHealths;
        bool limbLayoutChanged = false;

        if (limbs != null)
        {
            bool rebuildLimbCache = !ReferenceEquals(cachedLimbsRef, limbs)
                || cachedLimbsByType == null
                || cachedLimbSeveredBits == null
                || cachedLimbSeveredBits.Length != limbs.Length
                || limbHealthNormalizedTypes == null
                || limbHealthNormalizedTypes.Length != lhCount;

            if (!rebuildLimbCache)
            {
                byte mask = 0;
                byte[] sevBits = cachedLimbSeveredBits!;
                for (int i = 0; i < limbs.Length; i++)
                {
                    Limb? subLimb = limbs[i];
                    if (subLimb != null && subLimb.IsSevered)
                    {
                        mask |= sevBits[i];
                    }
                }
                severedMask = mask;
            }
            else
            {
                limbLayoutChanged = true;
                cachedLimbsByType ??= new Limb?[LimbTypeSlotCount];
                Array.Clear(cachedLimbsByType, 0, cachedLimbsByType.Length);
                byte[] sevBits = cachedLimbSeveredBits != null && cachedLimbSeveredBits.Length == limbs.Length
                    ? cachedLimbSeveredBits
                    : new byte[limbs.Length];
                Array.Clear(sevBits, 0, sevBits.Length);
                hasMultipleLimbsOfSameType = animController!.HasMultipleLimbsOfSameType;
                limbsHaveStandardHealthIndices = true;

                byte mask = 0;
                for (int i = 0; i < limbs.Length; i++)
                {
                    Limb? subLimb = limbs[i];
                    if (subLimb == null)
                    {
                        continue;
                    }

                    int idx = NTPerfCache.LimbTypeToIndex(NTPerfCache.NormalizeLimbTypeFast(subLimb.type));
                    byte bit = idx >= 0 ? (byte)(1 << idx) : (byte)0;
                    sevBits[i] = bit;

                    if (subLimb.IsSevered)
                    {
                        mask |= bit;
                    }

                    if ((uint)subLimb.HealthIndex >= 6u)
                    {
                        limbsHaveStandardHealthIndices = false;
                    }

                    if (!subLimb.Removed)
                    {
                        int typeInt = (int)subLimb.type;
                        if ((uint)typeInt < (uint)cachedLimbsByType!.Length && cachedLimbsByType[typeInt] == null)
                        {
                            cachedLimbsByType[typeInt] = subLimb;
                        }
                    }
                }

                cachedLimbSeveredBits = sevBits;
                severedMask = mask;

                LimbType[] map = limbHealthNormalizedTypes != null && limbHealthNormalizedTypes.Length == lhCount
                    ? limbHealthNormalizedTypes
                    : new LimbType[lhCount];

                for (int i = 0; i < lhCount; i++)
                {
                    LimbType resolved = LimbType.None;
                    for (int k = 0; k < limbs.Length; k++)
                    {
                        if (limbs[k].HealthIndex == i)
                        {
                            resolved = NTPerfCache.NormalizeLimbTypeFast(limbs[k].type);
                            break;
                        }
                    }

                    map[i] = resolved;
                }

                limbHealthNormalizedTypes = map;
                cachedLimbsRef = limbs;
                cachedTorsoLimb = !hasMultipleLimbsOfSameType && cachedLimbsByType != null
                    ? cachedLimbsByType[(int)LimbType.Torso]
                    : null;
            }

            hasStandardLimbHealths = lhCount == 6 && limbsHaveStandardHealthIndices;
        }
        else
        {
            severedMask = 0;
            hasStandardLimbHealths = false;
            cachedTorsoLimb = null;
        }

        if (limbLayoutChanged || prevHasStandardLimbHealths != hasStandardLimbHealths)
        {
            snapDictVersionValid = false;
        }

        CharacterParams? charParams = character.Params;
        bool doesBleed = charHealth.DoesBleed;
        bool needsOxygen = character.NeedsOxygen;
        if (!paramsCacheInitialized
            || !ReferenceEquals(cachedParamsRef, charParams)
            || cachedDoesBleed != doesBleed
            || cachedNeedsOxygen != needsOxygen)
        {
            paramsCacheInitialized = true;
            cachedParamsRef = charParams;
            cachedDoesBleed = doesBleed;
            cachedNeedsOxygen = needsOxygen;
            CharacterParams.HealthParams? healthParams = charParams?.Health;
            isHumanSpecies = character.SpeciesName == CharacterPrefab.HumanSpeciesName;
            hasStandardImmunities = charParams != null
                && healthParams != null
                && !charParams.IsMachine
                && doesBleed
                && needsOxygen
                && !healthParams.StunImmunity
                && !healthParams.PoisonImmunity
                && (healthParams.ImmunityIdentifiers is ImmutableHashSet<Identifier> immSet
                    ? immSet.Count == 0
                    : healthParams.ImmunityIdentifiers is IReadOnlyCollection<Identifier> immColl
                        ? immColl.Count == 0
                        : !healthParams.ImmunityIdentifiers.Any());
        }

        if (recomputeHookFlags)
        {
            NTPerfCache.CycleHookFlags flags = NTPerfCache.GetCycleHookFlagsForBeginCycle(EventService, forDamage);
            cycleHookFlags = flags;
            cycleHasApplyAfflictionHooks = (flags & NTPerfCache.CycleHookFlags.ApplyAffliction) != 0;
            cycleHasReduceAfflictionPatch = (flags & NTPerfCache.CycleHookFlags.ReduceAffliction) != 0;
            cycleHasRecalculateVitalityPatch = (flags & NTPerfCache.CycleHookFlags.RecalculateVitality) != 0;
        }

        if (!forDamage)
        {
            NTPerfCache.EnsureAfflictionIndexFresh();
        }

        int dictVer = NTPerfCache.GetAfflictionsDictVersion(charHealth.afflictions);
        if (snapDictVersionValid
            && NTPerfCache.HasAfflictionsDictVersionGetter
            && ReferenceEquals(snapCharHealthRef, charHealth)
            && dictVer == snapDictVersion
            && charHealth.afflictions.Count == snapAfflictionCount
            && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch
            && (forDamage || (snapAfflictionIndexEpoch == NTPerfCache.AfflictionIndexEpoch && !activeNtBufferDirty)))
        {
            bool anyRes = false;
            int resCount = resistanceAfflictions.Count;
            for (int i = 0; i < resCount; i++)
            {
                Affliction resAff = resistanceAfflictions[i];
                if (resAff.Strength >= resAff.Prefab.ActivationThreshold
                    && resAff.GetActiveEffect() is { ResistanceFor.IsDefaultOrEmpty: false })
                {
                    anyRes = true;
                    break;
                }
            }
            hasAnyResistanceAffliction = anyRes;
            if (charHealth.bloodlossAffliction != null && charHealth.bloodlossAffliction.Strength > 0f)
            {
                snapHotGroupMask |= (uint)NTPerfCache.HotGroupBits.StatsBasic;
            }
            UpdateUltraFastFlags(character, charHealth);
            return;
        }

        RefreshAfflictionSnapshot(charHealth);
        UpdateUltraFastFlags(character, charHealth);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void UpdateUltraFastFlags(Character character, CharacterHealth charHealth)
    {
        bool standardBody = hasStandardLimbHealths && !hasMultipleLimbsOfSameType && !character.IdFreed;
        cycleCanUltraFastWrite = standardBody
            && !cycleHasApplyAfflictionHooks
            && isHumanSpecies
            && hasStandardImmunities
            && charHealth.MaxVitality == 100f
            && !character.GodMode
            && !charHealth.Unkillable
            && !hasAnyResistanceAffliction
            && character.abilityResistances.Count == 0
            && HasValidTorsoLimb;
        cycleCanUltraFastReduce = standardBody
            && !cycleHasReduceAfflictionPatch
            && (character.characterTalents == null || character.characterTalents.Count == 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void RefreshAfflictionSnapshot(CharacterHealth charHealth)
    {
        NTPerfCache.EnsureAfflictionIndexFresh();

        int requiredSlots = Math.Max(NTPerfCache.AllSlotCount, 256);
        if (globalSnapGen.Length < requiredSlots)
        {
            EnsureGlobalSnapCapacity(requiredSlots);
        }

        uint gen = cycleGen + 1;
        if (gen == 0)
        {
            Array.Clear(globalSnapGen, 0, globalSnapGen.Length);
            if (limbSnapGen.Length > 0)
            {
                Array.Clear(limbSnapGen, 0, limbSnapGen.Length);
            }
            gen = 1;
        }

        cycleGen = gen;
        snapCharHealthRef = charHealth;
        int idxEpoch = NTPerfCache.AfflictionIndexEpoch;
        snapAfflictionIndexEpoch = idxEpoch;
        activeNtIndexEpoch = idxEpoch;
        activeNtBufferDirty = false;
        hasActiveLimbConst = false;
        activeNtBuffer.Clear();
        activeExecutableBuffer.Clear();
        resistanceAfflictions.Clear();
        vitalityAfflictions.Clear();
        hasAnyResistanceAffliction = false;
        hasAnyAbilityFlagAffliction = false;
        uint hotMask = 0u;
        int bloodlossSlot = NTPerfCache.WellKnownSlots.Bloodloss;

        var limbHealths = charHealth.limbHealths;
        int lhCount = limbHealths.Count;
        bool standardLimbs = hasStandardLimbHealths && lhCount == 6;
        CharacterHealth.LimbHealth? lh0 = null;
        CharacterHealth.LimbHealth? lh1 = null;
        CharacterHealth.LimbHealth? lh2 = null;
        CharacterHealth.LimbHealth? lh3 = null;
        CharacterHealth.LimbHealth? lh4 = null;
        CharacterHealth.LimbHealth? lh5 = null;
        if (standardLimbs)
        {
            lh0 = limbHealths[0];
            lh1 = limbHealths[1];
            lh2 = limbHealths[2];
            lh3 = limbHealths[3];
            lh4 = limbHealths[4];
            lh5 = limbHealths[5];
        }

        LimbType[]? limbHealthTypes = limbHealthNormalizedTypes;
        if (lhCount > 0 && (limbHealthTypes == null || limbHealthTypes.Length != lhCount))
        {
            limbHealthTypes = GetLimbHealthNormalizedTypes(charHealth);
        }

        Affliction?[] gSnap = globalSnap;
        uint[] gGen = globalSnapGen;
        Affliction?[] lSnap = limbSnap;
        uint[] lGen = limbSnapGen;

        foreach (KeyValuePair<Affliction, CharacterHealth.LimbHealth> kvp in charHealth.afflictions)
        {
            Affliction aff = kvp.Key;
            AfflictionPrefab? prefab = aff.Prefab;
            if (prefab == null)
            {
                continue;
            }

            NTPerfCache.AfflictionPrefabInfo info = NTPerfCache.GetPrefabInfoUnchecked(prefab);
            int slot = info.AllSlotId;
            if (info.HotGroupBits != 0u && (slot != bloodlossSlot || aff.Strength > 0f))
            {
                hotMask |= info.HotGroupBits;
            }
            if (info.CanGrantAbilityFlags)
            {
                hasAnyAbilityFlagAffliction = true;
            }
            if (slot >= gGen.Length)
            {
                EnsureGlobalSnapCapacity(slot + 1);
                gSnap = globalSnap;
                gGen = globalSnapGen;
            }

            CharacterHealth.LimbHealth? lh = kvp.Value;
            int lhIdx = -1;
            if (lh == null)
            {
                gSnap[slot] = aff;
                gGen[slot] = gen;
            }
            else
            {
                if (standardLimbs)
                {
                    lhIdx = ReferenceEquals(lh, lh0) ? 0
                        : ReferenceEquals(lh, lh1) ? 1
                        : ReferenceEquals(lh, lh2) ? 2
                        : ReferenceEquals(lh, lh3) ? 3
                        : ReferenceEquals(lh, lh4) ? 4
                        : ReferenceEquals(lh, lh5) ? 5
                        : -1;

                    if (lhIdx >= 0)
                    {
                        int compactLimbSlot = info.LimbSlotId;
                        if (compactLimbSlot >= 0)
                        {
                            int limbSlot = compactLimbSlot * 6 + lhIdx;
                            if (limbSlot >= lGen.Length)
                            {
                                EnsureLimbSnapCapacity(Math.Max(compactLimbSlot + 1, NTPerfCache.LimbSlotCount));
                                lSnap = limbSnap;
                                lGen = limbSnapGen;
                            }
                            lSnap[limbSlot] = aff;
                            lGen[limbSlot] = gen;
                        }
                    }
                }

                if (prefab.LimbSpecific && gGen[slot] != gen)
                {
                    gSnap[slot] = aff;
                    gGen[slot] = gen;
                }
            }

            if (info.CanGrantResistance)
            {
                resistanceAfflictions.Add(aff);
                if (!hasAnyResistanceAffliction
                    && aff.Strength >= prefab.ActivationThreshold
                    && aff.GetActiveEffect() is { ResistanceFor.IsDefaultOrEmpty: false })
                {
                    hasAnyResistanceAffliction = true;
                }
            }

            if (info.CanDecreaseOrParalyzeVitality)
            {
                vitalityAfflictions.Add((aff, lh));
            }

            NTAfflictionPrefab? ntPrefab = info.NtPrefab;
            if (ntPrefab != null)
            {
                LimbType limbType;
                if (prefab.LimbSpecific)
                {
                    if (lhIdx < 0 && lh != null && limbHealthTypes != null)
                    {
                        for (int i = 0; i < lhCount; i++)
                        {
                            if (ReferenceEquals(limbHealths[i], lh))
                            {
                                lhIdx = i;
                                break;
                            }
                        }
                    }

                    if (lhIdx >= 0 && limbHealthTypes != null && limbHealthTypes[lhIdx] != LimbType.None)
                    {
                        limbType = limbHealthTypes[lhIdx];
                    }
                    else
                    {
                        limbType = NTPerfCache.NormalizeLimbTypeFast(charHealth.GetAfflictionLimb(aff).type);
                    }
                }
                else
                {
                    limbType = info.NormalizedIndicatorLimb;
                }

                if (info.IsConst && ntPrefab.LimbSpecific)
                {
                    hasActiveLimbConst = true;
                }

                bool isExecutable = info.IsConst || !ntPrefab.IsNoOpUpdate();
                var activeItem = new ActiveNtAffliction(
                    ntPrefab,
                    info.IdString,
                    limbType,
                    info.NtSlotId,
                    info.ConstIndex,
                    ntPrefab.Priority,
                    info.IsConst,
                    isExecutable);
                activeNtBuffer.Add(activeItem);
                if (isExecutable)
                {
                    activeExecutableBuffer.Add(activeItem);
                }
            }
        }

        snapHotGroupMask = hotMask;
        snapAllSlotEpoch = NTPerfCache.AllSlotEpoch;
        snapAfflictionCount = charHealth.afflictions.Count;
        snapDictVersion = NTPerfCache.GetAfflictionsDictVersion(charHealth.afflictions);
        snapDictVersionValid = NTPerfCache.HasAfflictionsDictVersionGetter;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void EnsureGlobalSnapCapacity(int requiredSlots)
    {
        int newLen = globalSnapGen.Length == 0 ? 256 : globalSnapGen.Length;
        while (newLen < requiredSlots)
        {
            newLen *= 2;
        }

        Array.Resize(ref globalSnap, newLen);
        Array.Resize(ref globalSnapGen, newLen);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void EnsureLimbSnapCapacity(int requiredLimbSlots)
    {
        int currentSlots = limbSnapGen.Length / 6;
        int newLen = currentSlots == 0 ? 64 : currentSlots;
        while (newLen < requiredLimbSlots)
        {
            newLen *= 2;
        }

        Array.Resize(ref limbSnap, newLen * 6);
        Array.Resize(ref limbSnapGen, newLen * 6);
    }

    /// <summary>
    /// Gets called at the beginning of the Human Update cycle. Calls "Neurotrauma.HumanUpdate.PreHook" event.
    /// </summary>
    /// <param name="deltaTime"></param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void PreHook(float deltaTime)
    {
        if (cycleDepth == 0)
        {
            BeginUpdateCycle(managedByHooks: true);
        }

        if ((cycleHookFlags & NTPerfCache.CycleHookFlags.PreHook) != 0)
        {
            EventService.Call("Neurotrauma.HumanUpdate.PreHook", this, deltaTime);
            RefreshCycleStateAfterExternalCall();
        }

        return;
    }

    private LimbType[]? GetLimbHealthNormalizedTypes(CharacterHealth charHealth)
    {
        var limbs = this.Human.AnimController?.Limbs;
        if (limbs == null)
        {
            return null;
        }

        int lhCount = charHealth.limbHealths.Count;
        LimbType[]? map = limbHealthNormalizedTypes;
        if (map != null && ReferenceEquals(cachedLimbsRef, limbs) && map.Length == lhCount)
        {
            return map;
        }

        map = new LimbType[lhCount];
        for (int i = 0; i < lhCount; i++)
        {
            LimbType resolved = LimbType.None;
            for (int k = 0; k < limbs.Length; k++)
            {
                if (limbs[k].HealthIndex == i)
                {
                    resolved = NTPerfCache.NormalizeLimbTypeFast(limbs[k].type);
                    break;
                }
            }
            map[i] = resolved;
        }

        limbHealthNormalizedTypes = map;
        cachedLimbsRef = limbs;
        return map;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool HasFetchOrUpdateAfflictionsSubscribers()
    {
        return NTPerfCache.HasEventSubscribers(EventService, "Neurotrauma.HumanUpdate.FetchAfflictions")
            || NTPerfCache.HasEventSubscribers(EventService, "Neurotrauma.HumanUpdate.UpdateAfflictions");
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EnsureActiveNtBufferSynced(CharacterHealth charHealth)
    {
        if (activeNtBufferDirty
            || !ReferenceEquals(snapCharHealthRef, charHealth)
            || charHealth.afflictions.Count != snapAfflictionCount
            || snapAllSlotEpoch != NTPerfCache.AllSlotEpoch
            || activeNtIndexEpoch != NTPerfCache.AfflictionIndexEpoch
            || (snapDictVersionValid && NTPerfCache.GetAfflictionsDictVersion(charHealth.afflictions) != snapDictVersion))
        {
            RefreshAfflictionSnapshot(charHealth);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private FetchedAffliction[] GrowFetchedArray(int required)
    {
        int newLen = fetchedArray.Length == 0 ? 48 : fetchedArray.Length;
        while (newLen < required)
        {
            newLen *= 2;
        }
        Array.Resize(ref fetchedArray, newLen);
        return fetchedArray;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void FetchAndUpdateAfflictionsFast(int prioMask, float deltaTime)
    {
        NTPerfCache.EnsureAfflictionIndexFresh();

        CharacterHealth charHealth = this.Human.CharacterHealth;
        EnsureActiveNtBufferSynced(charHealth);

        NTPerfCache.ConstantEntry[] constants = NTPerfCache.GetConstantEntries();
        bool useBitmaskOnly = constants.Length <= 64
            && !NTPerfCache.HasDuplicateConstant
            && !hasActiveLimbConst;

        if (useBitmaskOnly)
        {
            ulong seenConstMask = 0UL;
            FetchedAffliction[] fetched = fetchedArray;
            int fetchedCount = 0;

            if (prioMask != 0)
            {
                ReadOnlySpan<ActiveNtAffliction> active = CollectionsMarshal.AsSpan(activeExecutableBuffer);
                int activeCount = active.Length;
                if (activeCount > fetched.Length)
                {
                    fetched = GrowFetchedArray(activeCount);
                }

                for (int i = 0; i < activeCount; i++)
                {
                    ref readonly ActiveNtAffliction item = ref active[i];
                    if ((prioMask & item.PriorityBit) == 0)
                    {
                        continue;
                    }

                    if (item.IsConst)
                    {
                        int constIdx = item.ConstIndex;
                        if ((uint)constIdx < 64u)
                        {
                            seenConstMask |= 1UL << constIdx;
                        }
                        fetched[fetchedCount++] = new FetchedAffliction(item.Prefab, item.Id, item.Limb, isConst: true);
                    }
                    else
                    {
                        fetched[fetchedCount++] = new FetchedAffliction(item.Prefab, item.Id, item.Limb, isConst: false);
                    }
                }
            }

            this.UpdateSymptoms();

            Dictionary<string, int>? limbUpdateDelays = null;
            for (int i = 0; i < fetchedCount; i++)
            {
                ref readonly FetchedAffliction item = ref fetched[i];
                ExecuteAfflictionUpdate(item.Prefab, item.Id, item.Limb, item.IsConst, deltaTime, ref limbUpdateDelays);
            }

            if (!NTPerfCache.UseWaveHookFlags)
            {
                NTPerfCache.RefreshAllBuiltinConstantsDefault();
            }

            const int AllBuiltinBoolMask = (1 << NTStats.BuiltinBoolSlot.Count) - 1;
            const int AllBuiltinFloatMask = (1 << NTStats.BuiltinFloatSlot.Count) - 1;
            if (NTPerfCache.AllBuiltinConstantsDefault
                && builtinBoolMask == AllBuiltinBoolMask
                && builtinFloatMask == AllBuiltinFloatMask)
            {
                ExecuteAllUnseenDefaultConstantsFast(charHealth, seenConstMask, deltaTime);
                return;
            }

            ExecuteUnseenConstantsFallback(constants, seenConstMask, deltaTime, ref limbUpdateDelays);
            return;
        }

        int slotCount = NTPerfCache.SlotCount;
        ulong[] seenMarks = NTPerfCache.AcquireFetchSeenMarks(slotCount, out ulong seenGen);
        FetchedAffliction[] fbFetched = fetchedArray;
        int fbCount = 0;

        if (prioMask != 0)
        {
            ReadOnlySpan<ActiveNtAffliction> active = CollectionsMarshal.AsSpan(activeExecutableBuffer);
            int activeCount = active.Length;
            if (activeCount > fbFetched.Length)
            {
                fbFetched = GrowFetchedArray(activeCount);
            }

            for (int i = 0; i < activeCount; i++)
            {
                ref readonly ActiveNtAffliction item = ref active[i];
                if ((prioMask & item.PriorityBit) == 0)
                {
                    continue;
                }

                fbFetched[fbCount++] = new FetchedAffliction(item.Prefab, item.Id, item.Limb, item.IsConst);

                int slotId = item.SlotId;
                if ((uint)slotId < (uint)seenMarks.Length)
                {
                    ulong entry = seenMarks[slotId];
                    ulong prevBits = (entry & NTPerfCache.SeenGenMask) == seenGen ? (entry & 0xFFUL) : 0UL;
                    int limbIdx = NTPerfCache.LimbTypeToIndex(item.Limb);
                    ulong newBits = NTPerfCache.SeenAnyBit | (limbIdx >= 0 ? (1UL << limbIdx) : 0UL);
                    seenMarks[slotId] = seenGen | prevBits | newBits;
                }
            }
        }

        List<LimbType> fallbackLimbs = HF.LimbsToCheck;
        int fallbackLimbsCount = fallbackLimbs.Count;

        for (int i = 0; i < constants.Length; i++)
        {
            ref readonly NTPerfCache.ConstantEntry c = ref constants[i];
            int slotId = c.SlotId;
            ulong entry = seenMarks[slotId];
            ulong seenBits = (entry & NTPerfCache.SeenGenMask) == seenGen ? (entry & 0xFFUL) : 0UL;

            if (c.LimbSpecific)
            {
                for (int j = 0; j < fallbackLimbsCount; j++)
                {
                    LimbType limb = fallbackLimbs[j];
                    int limbIdx = NTPerfCache.LimbTypeToIndex(limb);
                    if (limbIdx >= 0)
                    {
                        ulong bit = 1UL << limbIdx;
                        if ((seenBits & bit) == 0)
                        {
                            seenBits |= bit | NTPerfCache.SeenAnyBit;
                            if (fbCount >= fbFetched.Length) fbFetched = GrowFetchedArray(fbCount + 1);
                            fbFetched[fbCount++] = new FetchedAffliction(c.Prefab, c.Id, limb, isConst: true);
                        }
                    }
                    else
                    {
                        bool duplicate = false;
                        for (int k = 0; k < fbCount; k++)
                        {
                            if (fbFetched[k].Limb == limb && string.Equals(fbFetched[k].Id, c.Id, StringComparison.Ordinal))
                            {
                                duplicate = true;
                                break;
                            }
                        }

                        if (!duplicate)
                        {
                            seenBits |= NTPerfCache.SeenAnyBit;
                            if (fbCount >= fbFetched.Length) fbFetched = GrowFetchedArray(fbCount + 1);
                            fbFetched[fbCount++] = new FetchedAffliction(c.Prefab, c.Id, limb, isConst: true);
                        }
                    }
                }
                seenMarks[slotId] = seenGen | seenBits;
            }
            else
            {
                if ((seenBits & NTPerfCache.SeenAnyBit) != 0)
                {
                    continue;
                }

                LimbType indicatorLimb;
                if (c.HasXmlPrefab)
                {
                    indicatorLimb = c.IndicatorLimb;
                }
                else if (!NTPerfCache.TryResolveConstantIndicatorLimb(i, out indicatorLimb))
                {
                    continue;
                }

                seenMarks[slotId] = seenGen | seenBits | NTPerfCache.SeenAnyBit;
                if (fbCount >= fbFetched.Length) fbFetched = GrowFetchedArray(fbCount + 1);
                fbFetched[fbCount++] = new FetchedAffliction(c.Prefab, c.Id, indicatorLimb, isConst: true);
            }
        }

        this.UpdateSymptoms();

        Dictionary<string, int>? fallbackLimbUpdateDelays = null;
        for (int i = 0; i < fbCount; i++)
        {
            ref readonly FetchedAffliction item = ref fbFetched[i];
            ExecuteAfflictionUpdate(item.Prefab, item.Id, item.Limb, item.IsConst, deltaTime, ref fallbackLimbUpdateDelays);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ExecuteUnseenConstantsFallback(
        NTPerfCache.ConstantEntry[] constants,
        ulong seenConstMask,
        float deltaTime,
        ref Dictionary<string, int>? limbUpdateDelays)
    {
        List<LimbType> limbsToCheck = HF.LimbsToCheck;
        int limbsCount = limbsToCheck.Count;

        for (int i = 0; i < constants.Length; i++)
        {
            ref readonly NTPerfCache.ConstantEntry c = ref constants[i];
            if (c.LimbSpecific)
            {
                if (c.IsDefaultBurnManager
                    && ReferenceEquals(c.Prefab.UpdateAction, NTAfflictionsToAdd.DefaultBurnManagerAction)
                    && c.Prefab.Delay == 0
                    && c.Prefab.DefaultStrength == 0
                    && !c.Prefab.DelayLimbUpdates
                    && (snapHotGroupMask & (uint)NTPerfCache.HotGroupBits.BurnInputs) == 0u)
                {
                    continue;
                }

                ulong seenLimbBits = 0UL;
                for (int j = 0; j < limbsCount; j++)
                {
                    LimbType limb = limbsToCheck[j];
                    int limbIdx = NTPerfCache.LimbTypeToIndex(limb);
                    if (limbIdx >= 0)
                    {
                        ulong bit = 1UL << limbIdx;
                        if ((seenLimbBits & bit) == 0)
                        {
                            seenLimbBits |= bit;
                            ExecuteAfflictionUpdate(c.Prefab, c.Id, limb, isConst: true, deltaTime, ref limbUpdateDelays);
                        }
                    }
                    else
                    {
                        bool duplicate = false;
                        for (int k = 0; k < j; k++)
                        {
                            if (limbsToCheck[k] == limb)
                            {
                                duplicate = true;
                                break;
                            }
                        }

                        if (!duplicate)
                        {
                            ExecuteAfflictionUpdate(c.Prefab, c.Id, limb, isConst: true, deltaTime, ref limbUpdateDelays);
                        }
                    }
                }
            }
            else
            {
                if ((seenConstMask & (1UL << i)) != 0)
                {
                    continue;
                }

                LimbType indicatorLimb;
                if (c.HasXmlPrefab)
                {
                    indicatorLimb = c.IndicatorLimb;
                }
                else if (ReferenceEquals(constants, NTPerfCache.GetConstantEntries()))
                {
                    if (!NTPerfCache.TryResolveConstantIndicatorLimb(i, out indicatorLimb))
                    {
                        continue;
                    }
                }
                else
                {
                    AfflictionPrefab? xmlPrefab = NTPerfCache.GetAfflictionPrefab(c.Id);
                    if (xmlPrefab == null)
                    {
                        continue;
                    }
                    indicatorLimb = xmlPrefab.IndicatorLimb;
                }

                ExecuteAfflictionUpdate(c.Prefab, c.Id, indicatorLimb, isConst: true, deltaTime, ref limbUpdateDelays);
            }
        }
    }

    /// <summary>
    /// First calls "Neurotrauma.HumanUpdate.FetchAfflictions" event, then returns a list of every afflictions present on the character that have are defined by Neurotrauma or its addon combined with the Limb they are on. Non limb specific afflictions are associated with thei indicator limb. Constant afflictions are added at the end.
    /// </summary>
    /// <param name="priorities"></param>
    /// <returns></returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public List<KeyValuePair<string, LimbType>> FetchAfflictions(List<AfflictionPriority> priorities)
    {
        if (HasHookInCycle(NTPerfCache.CycleHookFlags.FetchAfflictions, "Neurotrauma.HumanUpdate.FetchAfflictions"))
        {
            EventService.Call("Neurotrauma.HumanUpdate.FetchAfflictions", this, priorities);
            RefreshCycleStateAfterExternalCall();
        }

        NTPerfCache.EnsureAfflictionIndexFresh();

        CharacterHealth charHealth = this.Human.CharacterHealth;
        var afflictions = charHealth.afflictions;
        int slotCount = NTPerfCache.SlotCount;
        var constants = NTPerfCache.GetConstantEntries();

        int initialCapacity;
        bool syncedInCycle = false;
        if (cycleDepth > 0)
        {
            EnsureActiveNtBufferSynced(charHealth);
            syncedInCycle = true;
            initialCapacity = activeNtBuffer.Count + constants.Length + 6;
        }
        else
        {
            initialCapacity = Math.Max(afflictions.Count + NTPerfCache.ConstantSlotEstimate, 32);
        }
        var r = new List<KeyValuePair<string, LimbType>>(initialCapacity);

        int prioMask = 0;
        for (int i = 0; i < priorities.Count; i++)
        {
            prioMask |= 1 << (int)priorities[i];
        }

        if (syncedInCycle
            && constants.Length <= 64
            && !NTPerfCache.HasDuplicateConstant
            && !hasActiveLimbConst)
        {
            FetchedAffliction[] fetched = fetchedArray;
            int execCount = 0;
            ulong seenConstMask = 0UL;

            List<LimbType> fastLimbs = HF.LimbsToCheck;
            int fastLimbsCount = fastLimbs.Count;
            int maxPossible = activeNtBuffer.Count + constants.Length + fastLimbsCount;
            if (r.Capacity < maxPossible)
            {
                r.Capacity = maxPossible;
            }
            CollectionsMarshal.SetCount(r, maxPossible);
            Span<KeyValuePair<string, LimbType>> dst = CollectionsMarshal.AsSpan(r);
            int writeIdx = 0;

            if (prioMask != 0 && afflictions.Count > 0)
            {
                ReadOnlySpan<ActiveNtAffliction> active = CollectionsMarshal.AsSpan(activeNtBuffer);
                int activeCount = active.Length;
                if (activeCount > fetched.Length)
                {
                    fetched = GrowFetchedArray(activeCount);
                }

                for (int i = 0; i < activeCount; i++)
                {
                    ref readonly ActiveNtAffliction item = ref active[i];
                    if ((prioMask & item.PriorityBit) == 0)
                    {
                        continue;
                    }

                    dst[writeIdx++] = new KeyValuePair<string, LimbType>(item.Id, item.Limb);

                    if (item.IsConst)
                    {
                        int constIdx = item.ConstIndex;
                        if ((uint)constIdx < 64u)
                        {
                            seenConstMask |= 1UL << constIdx;
                        }
                        fetched[execCount++] = new FetchedAffliction(item.Prefab, item.Id, item.Limb, isConst: true);
                    }
                    else if (item.IsExecutable)
                    {
                        fetched[execCount++] = new FetchedAffliction(item.Prefab, item.Id, item.Limb, isConst: false);
                    }
                }
            }

            for (int i = 0; i < constants.Length; i++)
            {
                ref readonly NTPerfCache.ConstantEntry c = ref constants[i];
                if (c.LimbSpecific)
                {
                    if (writeIdx + fastLimbsCount > dst.Length)
                    {
                        CollectionsMarshal.SetCount(r, writeIdx + fastLimbsCount);
                        dst = CollectionsMarshal.AsSpan(r);
                    }

                    ulong seenLimbBits = 0UL;
                    for (int j = 0; j < fastLimbsCount; j++)
                    {
                        LimbType limb = fastLimbs[j];
                        int limbIdx = NTPerfCache.LimbTypeToIndex(limb);
                        if (limbIdx >= 0)
                        {
                            ulong bit = 1UL << limbIdx;
                            if ((seenLimbBits & bit) == 0)
                            {
                                seenLimbBits |= bit;
                                dst[writeIdx++] = new KeyValuePair<string, LimbType>(c.Id, limb);
                            }
                        }
                        else
                        {
                            bool duplicate = false;
                            for (int k = 0; k < writeIdx; k++)
                            {
                                if (dst[k].Value == limb && string.Equals(dst[k].Key, c.Id, StringComparison.Ordinal))
                                {
                                    duplicate = true;
                                    break;
                                }
                            }
                            if (!duplicate)
                            {
                                dst[writeIdx++] = new KeyValuePair<string, LimbType>(c.Id, limb);
                            }
                        }
                    }
                }
                else
                {
                    if ((seenConstMask & (1UL << i)) != 0)
                    {
                        continue;
                    }

                    LimbType indicatorLimb;
                    if (c.HasXmlPrefab)
                    {
                        indicatorLimb = c.IndicatorLimb;
                    }
                    else if (!NTPerfCache.TryResolveConstantIndicatorLimb(i, out indicatorLimb))
                    {
                        continue;
                    }

                    if (writeIdx >= dst.Length)
                    {
                        CollectionsMarshal.SetCount(r, writeIdx + 16);
                        dst = CollectionsMarshal.AsSpan(r);
                    }
                    dst[writeIdx++] = new KeyValuePair<string, LimbType>(c.Id, indicatorLimb);
                }
            }

            CollectionsMarshal.SetCount(r, writeIdx);
            lastFetchedList = r;
            lastFetchedListCount = writeIdx;
            lastFetchedListVersion = NTPerfCache.GetKvpListVersion(r);
            lastFetchedSeenConstMask = seenConstMask;
            lastFetchedIndexEpoch = NTPerfCache.AfflictionIndexEpoch;
            lastFetchedExecCount = execCount;
            lastFetchedUsedBitmaskOnly = true;
            return r;
        }

        lastFetchedList = null;
        lastFetchedUsedBitmaskOnly = false;

        ulong[] seenMarks = NTPerfCache.AcquireFetchSeenMarks(slotCount, out ulong seenGen);

        if (prioMask != 0 && afflictions.Count > 0)
        {
            if (syncedInCycle)
            {
                List<ActiveNtAffliction> active = activeNtBuffer;
                int activeCount = active.Count;
                for (int i = 0; i < activeCount; i++)
                {
                    ActiveNtAffliction item = active[i];
                    if ((prioMask & (1 << (int)item.Priority)) == 0)
                    {
                        continue;
                    }

                    r.Add(new KeyValuePair<string, LimbType>(item.Id, item.Limb));

                    int slotId = item.SlotId;
                    if ((uint)slotId < (uint)seenMarks.Length)
                    {
                        ulong entry = seenMarks[slotId];
                        ulong prevBits = (entry & NTPerfCache.SeenGenMask) == seenGen ? (entry & 0xFFUL) : 0UL;
                        int limbIdx = NTPerfCache.LimbTypeToIndex(item.Limb);
                        ulong newBits = NTPerfCache.SeenAnyBit | (limbIdx >= 0 ? (1UL << limbIdx) : 0UL);
                        seenMarks[slotId] = seenGen | prevBits | newBits;
                    }
                }
            }
            else
            {
                var limbHealths = charHealth.limbHealths;
                int lhCount = limbHealths.Count;
                LimbType[]? limbHealthTypes = GetLimbHealthNormalizedTypes(charHealth);

                foreach (var kvp in afflictions)
                {
                    Affliction aff = kvp.Key;
                    AfflictionPrefab xmlPrefab = aff.Prefab;
                    if (xmlPrefab == null) continue;

                    if (!NTPerfCache.TryGetNTAfflictionUnchecked(xmlPrefab, out NTAfflictionPrefab? ntPrefab))
                    {
                        continue;
                    }

                    // Only fetch afflictions whose priority is part of this cycle
                    if ((prioMask & (1 << (int)ntPrefab.Priority)) == 0)
                    {
                        continue;
                    }

                    LimbType limbType;
                    if (xmlPrefab.LimbSpecific)
                    {
                        CharacterHealth.LimbHealth? limbHealth = kvp.Value;
                        int lhIdx = -1;
                        if (limbHealth != null && limbHealthTypes != null)
                        {
                            for (int i = 0; i < lhCount; i++)
                            {
                                if (ReferenceEquals(limbHealths[i], limbHealth))
                                {
                                    lhIdx = i;
                                    break;
                                }
                            }
                        }

                        if (lhIdx >= 0 && limbHealthTypes![lhIdx] != LimbType.None)
                        {
                            limbType = limbHealthTypes[lhIdx];
                        }
                        else
                        {
                            limbType = NTPerfCache.NormalizeLimbTypeFast(charHealth.GetAfflictionLimb(aff).type);
                        }
                    }
                    else
                    {
                        limbType = NTPerfCache.NormalizeLimbTypeFast(xmlPrefab.IndicatorLimb);
                    }

                    r.Add(new KeyValuePair<string, LimbType>(xmlPrefab.Identifier.Value, limbType));

                    int slotId = ntPrefab.SlotId;
                    if ((uint)slotId < (uint)seenMarks.Length)
                    {
                        ulong entry = seenMarks[slotId];
                        ulong prevBits = (entry & NTPerfCache.SeenGenMask) == seenGen ? (entry & 0xFFUL) : 0UL;
                        int limbIdx = NTPerfCache.LimbTypeToIndex(limbType);
                        ulong newBits = NTPerfCache.SeenAnyBit | (limbIdx >= 0 ? (1UL << limbIdx) : 0UL);
                        seenMarks[slotId] = seenGen | prevBits | newBits;
                    }
                }
            }
        }

        var limbsToCheck = HF.LimbsToCheck;
        int limbsCount = limbsToCheck.Count;

        for (int i = 0; i < constants.Length; i++)
        {
            ref readonly NTPerfCache.ConstantEntry c = ref constants[i];
            int slotId = c.SlotId;
            ulong entry = seenMarks[slotId];
            ulong seenBits = (entry & NTPerfCache.SeenGenMask) == seenGen ? (entry & 0xFFUL) : 0UL;

            // Limb specific constant affID gets called on every limbs
            if (c.LimbSpecific)
            {
                for (int j = 0; j < limbsCount; j++)
                {
                    LimbType limb = limbsToCheck[j];
                    int limbIdx = NTPerfCache.LimbTypeToIndex(limb);
                    if (limbIdx >= 0)
                    {
                        ulong bit = 1UL << limbIdx;
                        if ((seenBits & bit) == 0)
                        {
                            seenBits |= bit | NTPerfCache.SeenAnyBit;
                            r.Add(new KeyValuePair<string, LimbType>(c.Id, limb));
                        }
                    }
                    else
                    {
                        var kvp = new KeyValuePair<string, LimbType>(c.Id, limb);
                        if (!r.Contains(kvp))
                        {
                            seenBits |= NTPerfCache.SeenAnyBit;
                            r.Add(kvp);
                        }
                    }
                }
                seenMarks[slotId] = seenGen | seenBits;
            }
            else
            {
                if ((seenBits & NTPerfCache.SeenAnyBit) != 0)
                {
                    continue;
                }

                LimbType indicatorLimb;
                if (c.HasXmlPrefab)
                {
                    indicatorLimb = c.IndicatorLimb;
                }
                else if (!NTPerfCache.TryResolveConstantIndicatorLimb(i, out indicatorLimb))
                {
                    continue;
                }

                seenMarks[slotId] = seenGen | seenBits | NTPerfCache.SeenAnyBit;
                r.Add(new KeyValuePair<string, LimbType>(c.Id, indicatorLimb));
            }
        }

        return r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteAfflictionUpdate(
        NTAfflictionPrefab aff,
        string affID,
        LimbType limb,
        bool isConst,
        float deltaTime,
        ref Dictionary<string, int>? limbUpdateDelays)
    {
        if (cycleDepth > 0)
        {
            if (isConst)
            {
                if (aff.BuiltinConstKind != 0
                    && ReferenceEquals(aff.UpdateAction, aff.BuiltinDefaultAction)
                    && !aff.DelayLimbUpdates
                    && TryExecuteBuiltinConstFast(aff, affID, limb, deltaTime))
                {
                    return;
                }
            }
            else if (aff.BuiltinActiveKind != 0
                && ReferenceEquals(aff.UpdateAction, aff.BuiltinDefaultAction)
                && aff.Delay == 0
                && aff.DefaultStrength == 0f
                && !aff.DelayLimbUpdates)
            {
                float fastDeltaTime = aff.Priority == AfflictionPriority.HIGH
                    ? deltaTime
                    : aff.Priority == AfflictionPriority.MEDIUM
                        ? deltaTime * 2f
                        : deltaTime * 3f;
                if (TryExecuteBuiltinActiveFast(aff.BuiltinActiveKind, affID, limb, fastDeltaTime))
                {
                    return;
                }
            }
        }

        if (aff.Delay != 0)
        {
            if (this.AffDelay.TryGetValue(affID, out int delay))
            {
                if (delay != aff.Delay)
                {
                    this.AffDelay[affID] = delay + 1;
                }
            }
            else
            {
                this.AffDelay.Add(affID, 1);
                return;
            }
        }

        // Should be updated ? Not present ? Set it as default value
        if (aff.DefaultStrength != 0)
        {
            int xmlSlot = aff.XmlAllSlotEpoch == NTPerfCache.AllSlotEpoch ? aff.XmlAllSlotId : -1;
            if (aff.LimbSpecific)
            {
                if (!this.HasLimbAfflictionFast(xmlSlot, limb, affID))
                {
                    this.SetLimbAfflictionFast(xmlSlot, affID, limb, aff.DefaultStrength);
                }
            }
            else
            {
                if (!this.HasGlobalAfflictionFast(xmlSlot, affID))
                {
                    this.SetGlobalAfflictionFast(xmlSlot, affID, aff.DefaultStrength);
                }
            }
        }

        // Priority afflictions only run every N cycles, so they need N times the deltaTime.
        // Constant afflictions run every cycle, so they keep the plain deltaTime.
        float affDeltaTime = deltaTime;
        if (!isConst)
        {
            affDeltaTime = deltaTime
                * NTHumanUpdate.GetUpdateInterval(aff.Priority)
                / NTHumanUpdate.GetUpdateInterval(AfflictionPriority.HIGH);
        }

        if (aff.DelayLimbUpdates && aff.LimbSpecific)
        {
            ScheduleDelayedLimbUpdate(aff, affID, limb, affDeltaTime, ref limbUpdateDelays);
        }
        else
        {
            aff.Update(this, affID, limb, affDeltaTime);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool TryExecuteBuiltinConstFast(
        NTAfflictionPrefab aff,
        string affID,
        LimbType limb,
        float dT)
    {
        Character? human = this.Human;
        CharacterHealth? charHealth = human?.CharacterHealth;
        if (human == null || charHealth == null)
        {
            return false;
        }

        EnsureSnapshotSynced(charHealth);
        Affliction?[] gSnap = globalSnap;
        uint[] gGen = globalSnapGen;
        uint gen = cycleGen;

        switch ((BuiltinConstKind)aff.BuiltinConstKind)
        {
            case BuiltinConstKind.LungDamage:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;
                if (GetBoolStatFast(NTStats.BuiltinBoolSlot.Stasis)) return true;

                float curStr = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.LungDamage);
                float newOrganDamage = GetFloatStatFast(NTStats.BuiltinFloatSlot.NewOrganDamage);
                if (curStr <= 0f && newOrganDamage == 0f
                    && GetFloatStatFast(NTStats.BuiltinFloatSlot.HealingRate) >= 0f
                    && GetFloatStatFast(NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.LungDamage))
                {
                    return true;
                }

                ExecuteLungDamageActive(affID, curStr, newOrganDamage, dT);
                return true;
            }

            case BuiltinConstKind.IncreasedHeartrate:
                if (aff.Delay != 2 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;
                ExecuteIncreasedHeartrateFast(charHealth, gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinConstKind.HeartDamage:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;
                if (GetBoolStatFast(NTStats.BuiltinBoolSlot.Stasis)) return true;

                float str = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.HeartDamage);
                float newOrganDamage = GetFloatStatFast(NTStats.BuiltinFloatSlot.NewOrganDamage);
                if (str <= 0f && newOrganDamage == 0f
                    && GetFloatStatFast(NTStats.BuiltinFloatSlot.HealingRate) >= 0f
                    && GetFloatStatFast(NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.HeartDamage))
                {
                    return true;
                }

                ExecuteHeartDamageActive(affID, str, newOrganDamage, dT);
                return true;
            }

            case BuiltinConstKind.KidneyDamage:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;
                if (GetBoolStatFast(NTStats.BuiltinBoolSlot.Stasis)) return true;

                float str = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.KidneyDamage);
                float newOrganDamage = GetFloatStatFast(NTStats.BuiltinFloatSlot.NewOrganDamage);
                float bp = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.BloodPressure);
                if (str <= 0f && newOrganDamage == 0f && bp <= 120f
                    && GetFloatStatFast(NTStats.BuiltinFloatSlot.HealingRate) >= 0f
                    && GetFloatStatFast(NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.KidneyDamage))
                {
                    return true;
                }

                ExecuteKidneyDamageActive(affID, str, newOrganDamage, bp, dT);
                return true;
            }

            case BuiltinConstKind.LiverDamage:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;
                if (GetBoolStatFast(NTStats.BuiltinBoolSlot.Stasis)) return true;

                float str = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.LiverDamage);
                float newOrganDamage = GetFloatStatFast(NTStats.BuiltinFloatSlot.NewOrganDamage);
                if (str <= 0f && newOrganDamage == 0f
                    && GetFloatStatFast(NTStats.BuiltinFloatSlot.HealingRate) >= 0f
                    && GetFloatStatFast(NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.LiverDamage))
                {
                    return true;
                }

                ExecuteLiverDamageActive(affID, str, newOrganDamage, dT);
                return true;
            }

            case BuiltinConstKind.GiveIn:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;

                bool needsGiveIn = HasSymptomFast(NTPerfCache.WellKnownSymptoms.Unconsciousness, "unconsciousness")
                    || SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Unconsciousness) > 0f
                    || SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.SpinalCordInjury) > 0f;

                if (needsGiveIn || SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.GiveIn))
                {
                    SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.GiveIn, affID, needsGiveIn ? 2f : 0f);
                }
                return true;
            }

            case BuiltinConstKind.LockedHands:
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;
                ExecuteLockedHandsFast(human, gGen, gen, affID);
                return true;

            case BuiltinConstKind.Neurotrauma:
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;
                if (GetBoolStatFast(NTStats.BuiltinBoolSlot.Stasis)) return true;
                ExecuteNeurotraumaFast(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinConstKind.Slowdown:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;

                float slowdown = GetFloatStatFast(NTStats.BuiltinFloatSlot.Slowdown);
                int slowdownSlot = NTPerfCache.WellKnownSlots.Slowdown;
                if ((uint)slowdownSlot < (uint)gGen.Length && gGen[slowdownSlot] == gen)
                {
                    Affliction? existingSlowdown = gSnap[slowdownSlot];
                    if (existingSlowdown == null
                        || existingSlowdown.Strength != slowdown
                        || existingSlowdown.Prefab.Duration != 0f
                        || charHealth.MaxVitality != 100f)
                    {
                        SetGlobalAfflictionFast(slowdownSlot, affID, slowdown);
                    }
                }
                else if (slowdown > 0f)
                {
                    SetGlobalAfflictionFast(slowdownSlot, affID, slowdown);
                }
                return true;
            }

            case BuiltinConstKind.Stun:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;

                if (SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.SpinalCordInjury) > 0f
                    || SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Anesthesia) > 15f
                    || HasSymptomFast(NTPerfCache.WellKnownSymptoms.Unconsciousness, "unconsciousness"))
                {
                    float val = Math.Max(5f, SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Stun));
                    SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Stun, affID, val);
                    human.Stun = val;
                }
                return true;
            }

            case BuiltinConstKind.BurnManager:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || !aff.LimbSpecific) return false;

                bool hasBurn = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.Burn);
                bool hasFirst = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.FirstDegreeBurn);
                bool hasSecond = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.SecondDegreeBurn);
                bool hasThird = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.ThirdDegreeBurn);
                if (hasBurn || hasFirst || hasSecond || hasThird)
                {
                    ExecuteBurnManagerActive(limb, hasBurn, hasFirst, hasSecond, hasThird);
                }
                return true;
            }

            case BuiltinConstKind.BloodPressure:
                if (aff.Delay != 0 || aff.DefaultStrength != 100f || aff.LimbSpecific) return false;
                ExecuteBloodPressureFast(charHealth, gSnap, gGen, gen, affID);
                return true;

            case BuiltinConstKind.Hypoxemia:
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;
                if (GetBoolStatFast(NTStats.BuiltinBoolSlot.Stasis)) return true;
                ExecuteHypoxemiaFast(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinConstKind.Immunity:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 100f || aff.LimbSpecific) return false;

                int immSlot = NTPerfCache.WellKnownSlots.Immunity;
                if ((uint)immSlot < (uint)gGen.Length && gGen[immSlot] == gen)
                {
                    Affliction? immAff = gSnap[immSlot];
                    if (immAff != null && immAff.Strength == 100f && dT >= 0f)
                    {
                        return true;
                    }
                }

                ExecuteImmunitySlow(human, charHealth, affID, dT);
                return true;
            }

            case BuiltinConstKind.OnWheelchair:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;

                Item? outerWear = GetOuterWearInCycleFast(human);
                bool keep = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Unconsciousness) <= 0f
                    && (HasSymptomFast(NTPerfCache.WellKnownSymptoms.OnWheelchair, "onwheelchair")
                        || (outerWear != null && outerWear.Prefab.Identifier == NTAfflictionsToAdd.NtWheelchairId));

                if (keep || SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.OnWheelchair))
                {
                    SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.OnWheelchair, affID, keep ? 2f : 0f);
                }

                if (!keep)
                {
                    SetSymptomFalseFast(NTPerfCache.WellKnownSymptoms.OnWheelchair, affID);
                }
                else
                {
                    ExecuteOnWheelchairActive(charHealth);
                }
                return true;
            }

            case BuiltinConstKind.ForceProne:
            {
                if (aff.Delay != 0 || aff.DefaultStrength != 0f || aff.LimbSpecific) return false;

                bool keep = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Unconsciousness) <= 0f
                    && !human.IsClimbing
                    && !GetBoolStatFast(NTStats.BuiltinBoolSlot.Wheelchaired)
                    && (HasSymptomFast(NTPerfCache.WellKnownSymptoms.ForceProne, "forceprone")
                        || (GetBoolStatFast(NTStats.BuiltinBoolSlot.LockLeftLeg) && GetBoolStatFast(NTStats.BuiltinBoolSlot.LockRightLeg)));

                if (keep || SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.ForceProne))
                {
                    SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.ForceProne, affID, keep ? 2f : 0f);
                }
                return true;
            }

            default:
                return false;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteLungDamageActive(string affID, float curStr, float newOrganDamage, float dT)
    {
        float gainMult = this.Tags.Tags.Count > 0 ? NTC.GetMultiplier(this, "lungdamagegain") : 1f;
        float lungDamage = HF.OrganDamageCalc(this, curStr + gainMult * newOrganDamage, dT);
        SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.LungDamage, affID, lungDamage);

        float str = GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.LungDamage, affID);
        if (str > 45f)
        {
            if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.RespiratoryArrest, "respiratoryarrest") <= 0f)
            {
                SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.ShortnessOfBreath, "shortnessofbreath", 2);
            }

            if (str > 50f
                && GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Unconsciousness, "unconsciousness") <= 0f
                && GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.LungRemoved, "lungremoved") <= 0f)
            {
                SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Cough, "cough", 2);
            }

            if (str > 99f && HF.Chance(0.8f))
            {
                AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.RespiratoryArrest, "respiratoryarrest", 200f);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool CheckIncreasedHeartrateDelaySlow(string affID)
    {
        if (this.AffDelay.TryGetValue(affID, out int delay))
        {
            if (delay != 2)
            {
                this.AffDelay[affID] = delay + 1;
                delay = delay + 1;
            }

            if (delay == 2 && NTPerfCache.HasStringIntDictVersionGetter)
            {
                increasedHeartrateDelayReached = true;
                affDelayCachedCount = this.AffDelay.Count;
                affDelayCachedVer = NTPerfCache.GetStringIntDictVersion(this.AffDelay);
            }
            else
            {
                increasedHeartrateDelayReached = false;
            }
            return true;
        }

        this.AffDelay.Add(affID, 1);
        increasedHeartrateDelayReached = false;
        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteIncreasedHeartrateFast(
        CharacterHealth charHealth,
        Affliction?[] gSnap,
        uint[] gGen,
        uint gen,
        string affID,
        float dT)
    {
        if (!increasedHeartrateDelayReached
            || !NTPerfCache.HasStringIntDictVersionGetter
            || affDelayCachedCount != this.AffDelay.Count
            || affDelayCachedVer != NTPerfCache.GetStringIntDictVersion(this.AffDelay))
        {
            if (!CheckIncreasedHeartrateDelaySlow(affID))
            {
                return;
            }
        }

        if ((snapHotGroupMask & (uint)NTPerfCache.HotGroupBits.IncreasedHeartrateInputs) == 0u
            && GetFloatStatFast(NTStats.BuiltinFloatSlot.BloodAmount) >= 60f
            && SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.BloodPressure) >= 81f)
        {
            return;
        }

        if (SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.CardiacArrest) > 0f
            || SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.HeartRemoved) > 0f)
        {
            if (SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.Fibrillation))
            {
                SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Fibrillation, "fibrillation", 0f);
            }
            if (HasAnyAfflictionInSnap(NTPerfCache.WellKnownSlots.IncreasedHeartrate))
            {
                SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.IncreasedHeartrate, affID, 0f);
            }
            return;
        }

        float acidosis = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Acidosis);
        float afAdrenaline = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfAdrenaline);

        bool hasSymHarmless =
            SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Sepsis) > 20f
            || GetFloatStatFast(NTStats.BuiltinFloatSlot.BloodAmount) < 60f
            || acidosis > 20f
            || SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Pneumothorax) > 30f
            || afAdrenaline > 1f
            || SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AlcoholWithdrawal) > 75f;

        bool hasIncHr = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.IncreasedHeartrate);
        float str = hasIncHr ? SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.IncreasedHeartrate) : 0f;
        if (hasSymHarmless && str < 2f)
        {
            SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.IncreasedHeartrate, affID, 2f);
            EnsureSnapshotSynced(charHealth);
            gSnap = globalSnap;
            gGen = globalSnapGen;
            gen = cycleGen;
            hasIncHr = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.IncreasedHeartrate);
        }

        float fibrillationSpeed = -0.1f
            + Math.Clamp(SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AorticRupture), 0f, 2f)
            + Math.Clamp(acidosis / 200f, 0f, 0.5f)
            + Math.Clamp(
                0.9f - ((SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.BloodPressure)
                    + Math.Clamp(SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfPressureDrug) * 5f, 0f, 20f)) / 90f),
                0f, 1f) * 2f
            + Math.Clamp(SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Hypoxemia) / 100f, 0f, 1f) * 1.5f
            + Math.Clamp((SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.TraumaticShock) - 5f) / 40f, 0f, 3f)
            - Math.Clamp(afAdrenaline, 0f, 0.9f);

        if (fibrillationSpeed > 0f && afAdrenaline > 0f)
        {
            fibrillationSpeed /= 2f;
        }

        if (fibrillationSpeed > 0f)
        {
            float fibMult = this.Tags.Tags.Count > 0 ? NTC.GetMultiplier(this, "fibrillation") : 1f;
            fibrillationSpeed *= fibMult * NTConfig.Hot.FibrillationSpeed;
        }

        if (SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Fibrillation) <= 0f)
        {
            if (fibrillationSpeed > 0f || hasSymHarmless || str > 0f || hasIncHr)
            {
                AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.IncreasedHeartrate, affID, fibrillationSpeed * 5f * dT);

                if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.IncreasedHeartrate, affID) >= 100f)
                {
                    SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Fibrillation, "fibrillation", 5f);
                    SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.IncreasedHeartrate, affID, 0f);
                }
            }
        }
        else
        {
            AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Fibrillation, "fibrillation", fibrillationSpeed * dT);
            if (hasSymHarmless || str > 0f || HasAnyAfflictionInSnap(NTPerfCache.WellKnownSlots.IncreasedHeartrate))
            {
                SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.IncreasedHeartrate, affID, 0f);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteHeartDamageActive(string affID, float str, float newOrganDamage, float dT)
    {
        float gainMult = this.Tags.Tags.Count > 0 ? NTC.GetMultiplier(this, "heartdamagegain") : 1f;
        float heartDamage = HF.OrganDamageCalc(this, str + gainMult * newOrganDamage, dT);
        SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.HeartDamage, affID, heartDamage);

        if (str > 50f)
        {
            if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Unconsciousness, "unconsciousness") <= 0f
                && GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.LungRemoved, "lungremoved") <= 0f)
            {
                SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Cough, "cough", 2);
            }

            if (str > 80f)
            {
                if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.RlCyber, "rl_cyber", 0f) < 0.1f)
                {
                    SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.LegSwelling, "legswelling", 2);
                }

                if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.RespiratoryArrest, "respiratoryarrest") <= 0f)
                {
                    SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.ShortnessOfBreath, "shortnessofbreath", 2);
                }

                if (str > 99f && HF.Chance(0.3f))
                {
                    AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.CardiacArrest, "cardiacarrest", 200f);
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteKidneyDamageActive(string affID, float str, float newOrganDamage, float bp, float dT)
    {
        float gainMult = this.Tags.Tags.Count > 0 ? NTC.GetMultiplier(this, "kidneydamagegain") : 1f;
        float kidneyDamage = HF.KidneyDamageCalc(this, str
            + gainMult * (newOrganDamage
            + Math.Clamp((bp - 120f) / 160f, 0f, 0.5f) * dT * 0.5f), dT);
        SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.KidneyDamage, affID, kidneyDamage);

        if (str > 80f)
        {
            float acidosisIncrease = (str - 80f) / 20.0f * 0.1f * dT;
            AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Acidosis, "acidosis", acidosisIncrease);
        }

        if (str > 60f)
        {
            SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.NauseaNt, "nausea_nt", 2);

            if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.RlCyber, "rl_cyber", 0f) < 0.1f)
            {
                SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.LegSwelling, "legswelling", 2);
            }

            if (!HasSymptomFast(NTPerfCache.WellKnownSymptoms.Vomiting, "vomiting") && HF.Chance((str - 60f) / 40f * 0.07f))
            {
                SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Vomiting, "vomiting", Rand.Range(3, 11));
            }

            if (str > 70f)
            {
                AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.BoneDamage, "bonedamage", (str - 70f) / 30f * 0.15f * dT);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteLiverDamageActive(string affID, float str, float newOrganDamage, float dT)
    {
        float gainMult = this.Tags.Tags.Count > 0 ? NTC.GetMultiplier(this, "liverdamagegain") : 1f;
        float liverDamage = HF.OrganDamageCalc(this, str + gainMult * newOrganDamage, dT);
        SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.LiverDamage, affID, liverDamage);

        if (str > 40f)
        {
            if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.RlCyber, "rl_cyber", 0f) < 0.1f)
            {
                SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.LegSwelling, "legswelling", 2);
            }

            if (str > 50f)
            {
                SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Bloating, "bloating", 2);

                if (str > 65f)
                {
                    if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Unconsciousness, "unconsciousness") <= 0f)
                    {
                        SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.AbdominalDiscomfort, "abdominaldiscomfort", 2);
                    }

                    if (str > 80f)
                    {
                        SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Jaundice, "jaundice", 2);

                        if (str >= 99f && HF.Chance(0.05f))
                        {
                            SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.VomitingBlood, "vomitingblood", Random.Shared.Next(3, 10));
                            AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.InternalBleeding, "internalbleeding", 2f);
                        }
                    }
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteLockedHandsFast(Character human, uint[] gGen, uint gen, string affID)
    {
        Inventory inv = human.Inventory;
        Item? leftHandItem;
        Item? rightHandItem;
        Item? handcuffs = null;
        Inventory.ItemSlot?[]? slots = ReferenceEquals(cachedInventoryRef, inv) ? cachedInvSlots : inv.slots;
        if (slots != null)
        {
            int len = slots.Length;
            if (len > 5)
            {
                var slot5 = slots[5];
                leftHandItem = slot5 != null && slot5.items.Count > 0 ? slot5.items[0] : null;
            }
            else
            {
                leftHandItem = null;
            }

            if (len > 6)
            {
                var slot6 = slots[6];
                rightHandItem = slot6 != null && slot6.items.Count > 0 ? slot6.items[0] : null;
            }
            else
            {
                rightHandItem = null;
            }

            int maxSlot = Math.Min(6, Math.Min(inv.Capacity, len) - 1);
            int loopEnd = Math.Min(4, maxSlot);
            for (int i = 0; i <= loopEnd; i++)
            {
                var slot = slots[i];
                if (slot != null && slot.items.Count > 0)
                {
                    Item? item = slot.items[0];
                    if (item != null && item.Prefab.Identifier == NTAfflictionsToAdd.HandcuffsId)
                    {
                        handcuffs = item;
                        break;
                    }
                }
            }

            if (handcuffs == null && maxSlot >= 5 && leftHandItem != null && leftHandItem.Prefab.Identifier == NTAfflictionsToAdd.HandcuffsId)
            {
                handcuffs = leftHandItem;
            }
            if (handcuffs == null && maxSlot >= 6 && rightHandItem != null && rightHandItem.Prefab.Identifier == NTAfflictionsToAdd.HandcuffsId)
            {
                handcuffs = rightHandItem;
            }
        }
        else
        {
            leftHandItem = inv.GetItemAt(5);
            rightHandItem = inv.GetItemAt(6);
            int maxSlot = Math.Min(6, inv.Capacity - 1);
            for (int i = 0; i <= maxSlot; i++)
            {
                Item? item = inv.GetItemAt(i);
                if (item != null && item.Prefab.Identifier == NTAfflictionsToAdd.HandcuffsId)
                {
                    handcuffs = item;
                    break;
                }
            }
        }

        bool lockLeftArm = GetBoolStatFast(NTStats.BuiltinBoolSlot.LockLeftArm);
        bool lockRightArm = GetBoolStatFast(NTStats.BuiltinBoolSlot.LockRightArm);
        if (leftHandItem == null && rightHandItem == null && handcuffs == null && !lockLeftArm && !lockRightArm)
        {
            if (SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.LockedHands))
            {
                SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.LockedHands, affID, 0f);
            }
            return;
        }

        Item? leftLockItem = leftHandItem != null && leftHandItem.Prefab.Identifier == NTAfflictionsToAdd.ArmLockId ? leftHandItem : null;
        Item? rightLockItem = rightHandItem != null && rightHandItem.Prefab.Identifier == NTAfflictionsToAdd.ArmLockId ? rightHandItem : null;

        bool handcuffed = handcuffs != null;
        if (handcuffed)
        {
            if (leftHandItem != null && leftHandItem != handcuffs && leftLockItem == null)
            {
                leftHandItem.Drop(human);
            }

            if (rightHandItem != null && rightHandItem != handcuffs && rightLockItem == null)
            {
                rightHandItem.Drop(human);
            }
        }

        bool leftArmLocked = leftLockItem != null && !handcuffed;
        bool rightArmLocked = rightLockItem != null && !handcuffed;

        if (leftArmLocked && !lockLeftArm)
        {
            HF.RemoveItem(leftLockItem);
        }

        if (rightArmLocked && !lockRightArm)
        {
            HF.RemoveItem(rightLockItem);
        }

        if (!leftArmLocked && lockLeftArm)
        {
            HF.ForceArmLock(human, "LeftArm");
        }

        if (!rightArmLocked && lockRightArm)
        {
            HF.ForceArmLock(human, "RightArm");
        }

        bool locked = (lockLeftArm && lockRightArm) || handcuffed;
        if (locked || SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.LockedHands))
        {
            SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.LockedHands, affID, locked ? 100f : 0f);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteNeurotraumaFast(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        float fractureModifier = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.FracturedSkull)
            && HasLimbAfflictionFast(NTPerfCache.WellKnownSlots.FracturedSkull, LimbType.Head, "fracturedskull", 1f)
            ? 0f : 1f;

        float passiveRegeneration = (
            -0.1f * GetFloatStatFast(NTStats.BuiltinFloatSlot.HealingRate) * fractureModifier
            + SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Hypoxemia) / 100f
            + Math.Clamp(SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Stroke), 0f, 20f) * 0.1f
            + SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Sepsis) / 100f * 0.4f
            + SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.LiverDamage) / 800f
            + SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.KidneyDamage) / 1000f
            + SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.TraumaticShock) / 100f
        ) * dT;

        if (passiveRegeneration > 0f)
        {
            float gainMult = this.Tags.Tags.Count > 0 ? NTC.GetMultiplier(this, "neurotraumagain") : 1f;
            passiveRegeneration *= gainMult
                * NTConfig.Hot.NeurotraumaGain
                * (1f - Math.Clamp(SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfMannitol), 0f, 0.5f));
        }
        else if (passiveRegeneration < -0.04f * dT)
        {
            passiveRegeneration *= 2.5f;
        }

        bool hasNeuro = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.Neurotrauma);
        float strength = Math.Clamp((hasNeuro ? SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Neurotrauma) : 0f) + passiveRegeneration, 0f, 200f);

        if (strength > 0f || hasNeuro)
        {
            SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Neurotrauma, affID, strength);
        }

        if (strength > 100f)
        {
            SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Unconsciousness, "unconsciousness", 2);

            if (HF.Chance(0.05f))
            {
                AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.RespiratoryArrest, "respiratoryarrest", 200f);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteBurnManagerActive(LimbType limb, bool hasBurn, bool hasFirst, bool hasSecond, bool hasThird)
    {
        if (TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _))
        {
            Affliction?[] lSnap = limbSnap;
            uint[] lGen = limbSnapGen;
            uint gen = cycleGen;
            float burn = hasBurn ? SnapLimbStrengthCompact(lSnap, lGen, gen, NTPerfCache.WellKnownLimbSlots.Burn, healthIndex) : 0f;

            if (burn < 1f)
            {
                if (hasFirst)
                {
                    Affliction? firstAff = SnapLimbAffCompact(lSnap, lGen, gen, NTPerfCache.WellKnownLimbSlots.FirstDegreeBurn, healthIndex);
                    if (firstAff != null && firstAff.Strength > 0f)
                    {
                        SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.FirstDegreeBurn, "firstdegreeburn", limb, 0f);
                    }
                }
                if (hasSecond)
                {
                    Affliction? secondAff = SnapLimbAffCompact(limbSnap, limbSnapGen, cycleGen, NTPerfCache.WellKnownLimbSlots.SecondDegreeBurn, healthIndex);
                    if (secondAff != null && secondAff.Strength > 0f)
                    {
                        SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.SecondDegreeBurn, "seconddegreeburn", limb, 0f);
                    }
                }
                if (hasThird)
                {
                    Affliction? thirdAff = SnapLimbAffCompact(limbSnap, limbSnapGen, cycleGen, NTPerfCache.WellKnownLimbSlots.ThirdDegreeBurn, healthIndex);
                    if (thirdAff != null && thirdAff.Strength > 0f)
                    {
                        SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.ThirdDegreeBurn, "thirddegreeburn", limb, 0f);
                    }
                }
                return;
            }

            float firstVal = burn > 20f ? 0f : burn * 5f;
            if (firstVal > 0f || hasFirst)
            {
                Affliction? firstAff = SnapLimbAffCompact(lSnap, lGen, gen, NTPerfCache.WellKnownLimbSlots.FirstDegreeBurn, healthIndex);
                if (firstAff == null ? firstVal > 0f : firstAff.Strength != firstVal)
                {
                    SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.FirstDegreeBurn, "firstdegreeburn", limb, firstVal);
                }
            }

            float secondVal = (burn <= 20f || burn > 50f) ? 0f : Math.Max(5f, (burn - 20f) / 30f * 100f);
            if (secondVal > 0f || hasSecond)
            {
                Affliction? secondAff = SnapLimbAffCompact(limbSnap, limbSnapGen, cycleGen, NTPerfCache.WellKnownLimbSlots.SecondDegreeBurn, healthIndex);
                if (secondAff == null ? secondVal > 0f : secondAff.Strength != secondVal)
                {
                    SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.SecondDegreeBurn, "seconddegreeburn", limb, secondVal);
                }
            }

            float thirdVal = burn <= 50f ? 0f : Math.Clamp((burn - 50f) / 50f * 100f, 5f, 100f);
            if (thirdVal > 0f || hasThird)
            {
                Affliction? thirdAff = SnapLimbAffCompact(limbSnap, limbSnapGen, cycleGen, NTPerfCache.WellKnownLimbSlots.ThirdDegreeBurn, healthIndex);
                if (thirdAff == null ? thirdVal > 0f : thirdAff.Strength != thirdVal)
                {
                    SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.ThirdDegreeBurn, "thirddegreeburn", limb, thirdVal);
                }
            }
            return;
        }

        float fallbackBurn = hasBurn ? GetLimbStrengthFast(NTPerfCache.WellKnownSlots.Burn, limb, "burn") : 0f;
        if (fallbackBurn < 1f)
        {
            if (hasFirst) SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.FirstDegreeBurn, "firstdegreeburn", limb, 0f);
            if (hasSecond) SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.SecondDegreeBurn, "seconddegreeburn", limb, 0f);
            if (hasThird) SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.ThirdDegreeBurn, "thirddegreeburn", limb, 0f);
            return;
        }

        float fbFirstVal = fallbackBurn > 20f ? 0f : fallbackBurn * 5f;
        if (fbFirstVal > 0f || hasFirst)
        {
            SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.FirstDegreeBurn, "firstdegreeburn", limb, fbFirstVal);
        }

        float fbSecondVal = (fallbackBurn <= 20f || fallbackBurn > 50f) ? 0f : Math.Max(5f, (fallbackBurn - 20f) / 30f * 100f);
        if (fbSecondVal > 0f || hasSecond)
        {
            SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.SecondDegreeBurn, "seconddegreeburn", limb, fbSecondVal);
        }

        float fbThirdVal = fallbackBurn <= 50f ? 0f : Math.Clamp((fallbackBurn - 50f) / 50f * 100f, 5f, 100f);
        if (fbThirdVal > 0f || hasThird)
        {
            SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.ThirdDegreeBurn, "thirddegreeburn", limb, fbThirdVal);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteBloodPressureFast(
        CharacterHealth charHealth,
        Affliction?[] gSnap,
        uint[] gGen,
        uint gen,
        string affID)
    {
        int bpSlot = NTPerfCache.WellKnownSlots.BloodPressure;
        if (!SnapHasGlobal(gSnap, gGen, gen, bpSlot))
        {
            SetGlobalAfflictionFast(bpSlot, affID, 100f);
            EnsureSnapshotSynced(charHealth);
            gSnap = globalSnap;
            gGen = globalSnapGen;
            gen = cycleGen;
        }

        if (GetBoolStatFast(NTStats.BuiltinBoolSlot.Stasis)) return;

        float str = SnapGlobalStrength(gSnap, gGen, gen, bpSlot);
        float bloodAmount = GetFloatStatFast(NTStats.BuiltinFloatSlot.BloodAmount);
        bool hasTags = this.Tags.Tags.Count > 0;

        double desiredBloodPressure;
        if ((snapHotGroupMask & (uint)NTPerfCache.HotGroupBits.BloodPressureInputs) == 0u && !hasTags)
        {
            if (str == 100f && bloodAmount == 100f)
            {
                return;
            }
            desiredBloodPressure = bloodAmount;
        }
        else
        {
            float baseBp = bloodAmount;
            float tamponade = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Tamponade);
            if (tamponade != 0f) baseBp -= tamponade / 2f;
            float pressureDrug = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfPressureDrug);
            if (pressureDrug != 0f) baseBp -= Math.Clamp(pressureDrug * 5f, 0f, 45f);
            float anesthesia = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Anesthesia);
            if (anesthesia != 0f) baseBp -= Math.Clamp(anesthesia, 0f, 15f);
            float adrenaline = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfAdrenaline);
            if (adrenaline != 0f) baseBp += Math.Clamp(adrenaline * 10f, 0f, 30f);
            float saline = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfSaline);
            if (saline != 0f) baseBp += Math.Clamp(saline * 5f, 0f, 30f);
            float ringers = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AfRingersSolution);
            if (ringers != 0f) baseBp += Math.Clamp(ringers * 5f, 0f, 30f);

            desiredBloodPressure = baseBp;
            float liverDamage = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.LiverDamage);
            if (liverDamage != 0f) desiredBloodPressure *= (1 + 0.5 * Math.Pow(liverDamage / 100f, 2));
            float kidneyDamage = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.KidneyDamage);
            if (kidneyDamage != 0f) desiredBloodPressure *= (1 + 0.5 * Math.Pow(kidneyDamage / 100f, 2));
            float alcoholWithdrawal = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.AlcoholWithdrawal);
            if (alcoholWithdrawal != 0f) desiredBloodPressure *= (1f + alcoholWithdrawal / 200f);
            float traumaticShock = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.TraumaticShock);
            if (traumaticShock != 0f) desiredBloodPressure *= Math.Clamp((100f - traumaticShock * 2f) / 100f, 0f, 1f);
            float fibrillation = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Fibrillation);
            if (fibrillation != 0f) desiredBloodPressure *= ((100f - fibrillation) / 100f);
            float cardiacArrest = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.CardiacArrest);
            if (cardiacArrest != 0f) desiredBloodPressure *= (1f - Math.Min(1f, cardiacArrest));

            if (hasTags)
            {
                desiredBloodPressure *= NTC.GetMultiplier(this, "bloodpressure");
            }

            if (str == 100f && desiredBloodPressure == 100.0 && bloodAmount >= 60f)
            {
                return;
            }
        }

        float bloodPressureLerp = 0.2f * (hasTags ? NTC.GetMultiplier(this, "bloodpressurerate") : 1f);
        if (desiredBloodPressure > str)
        {
            bloodPressureLerp /= 3f;
        }

        SetGlobalAfflictionFast(bpSlot, affID, (float)Math.Clamp(Double.Lerp(str, desiredBloodPressure, bloodPressureLerp), 5, 200));

        if (str < 80f)
        {
            SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Hyperventilation, "hyperventilation", 2);

            if (str < 60f)
            {
                bool isConscious = GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Unconsciousness, "unconsciousness") <= 0f;
                if (isConscious)
                {
                    SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Lightheadedness, "lightheadedness", 2);

                    if (!GetBoolStatFast(NTStats.BuiltinBoolSlot.Sedated))
                    {
                        SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Headache, "headache", 2);
                    }
                }

                if (str < 55f)
                {
                    if (isConscious)
                    {
                        SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.BlurredVision, "blurredvision", 2);
                    }

                    if (str < 50f)
                    {
                        SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.PaleSkin, "paleskin", 2);

                        if (str < 30f && isConscious)
                        {
                            SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Confusion, "confusion", 2);
                        }
                    }
                }
            }
        }

        if (bloodAmount < 60f)
        {
            SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.PaleSkin, "paleskin", 2);

            if (bloodAmount < 50f)
            {
                if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Unconsciousness, "unconsciousness") <= 0f
                    && !GetBoolStatFast(NTStats.BuiltinBoolSlot.Sedated))
                {
                    SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Headache, "headache", 2);
                }

                if (bloodAmount < 40f)
                {
                    SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Weakness, "weakness", 2);
                }
            }
        }

        if (str > 150f)
        {
            float strepto = GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.AfStreptokinase, "afstreptokinase");
            if (strepto <= 0f
                && GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.HeartRemoved, "heartremoved") <= 0f
                && HF.Chance(NTConfig.Hot.HeartAttackChance * ((str - 150f) / 50f * 0.02f)))
            {
                AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.HeartAttack, "heartattack", 50f);
            }

            if (HF.Chance(NTConfig.Hot.StrokeChance * ((str - 150f) / 50f * 0.02f + Math.Clamp(strepto, 0f, 1f) * 0.05f)))
            {
                AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Stroke, "stroke", 5f);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteHypoxemiaFast(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        float availOxy = GetFloatStatFast(NTStats.BuiltinFloatSlot.AvailableOxygen);
        float pneumo = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Pneumothorax);
        float clampedOxy = Math.Min(availOxy, 100f - pneumo / 2f);
        if (clampedOxy != availOxy)
        {
            availOxy = clampedOxy;
            SetFloatStatFast(NTStats.BuiltinFloatSlot.AvailableOxygen, availOxy);
        }

        bool hasHypox = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.Hypoxemia);
        float str = hasHypox ? SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.Hypoxemia) : 0f;
        float bloodAmount = GetFloatStatFast(NTStats.BuiltinFloatSlot.BloodAmount);
        float bp = SnapGlobalStrength(gSnap, gGen, gen, NTPerfCache.WellKnownSlots.BloodPressure);

        if (str == 0f && availOxy >= 50f && bp >= 70f && bloodAmount >= 60f && !hasHypox)
        {
            return;
        }

        bool hasTags = this.Tags.Tags.Count > 0;
        float hypoxemiaGain = hasTags ? NTC.GetMultiplier(this, "hypoxemiagain") : 1f;
        float regularHypoxemiaChange = (-availOxy + 50f) / 8f;

        if (regularHypoxemiaChange > 0f)
        {
            regularHypoxemiaChange *= hypoxemiaGain;
        }
        else
        {
            regularHypoxemiaChange = (float)Double.Lerp(regularHypoxemiaChange * 2, 0, Math.Clamp((50 - bloodAmount) / 50, 0, 1));
        }

        SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Hypoxemia, affID, Math.Clamp(
            str + (
                -Math.Min(0f, (bp - 70f) / 7f) * hypoxemiaGain
                - Math.Min(0f, (bloodAmount - 60f) / 4f) * hypoxemiaGain
                + regularHypoxemiaChange
            ) * dT,
            0f, 100f));

        if (str != 0f)
        {
            float boneMult = hasTags ? NTC.GetMultiplier(this, "bonedamagegain") : 1f;
            AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.BoneDamage, "bonedamage", str / 1000f * boneMult * dT);
        }

        if (str > 10f)
        {
            SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Hyperventilation, "hyperventilation", 2);

            if (str > 20f)
            {
                if (GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.RespiratoryArrest, "respiratoryarrest") <= 0f)
                {
                    SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.ShortnessOfBreath, "shortnessofbreath", 2);
                }

                if (str > 40f)
                {
                    bool conscious = GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Unconsciousness, "unconsciousness") <= 0f;
                    if (conscious)
                    {
                        SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Headache, "headache", 2);
                    }

                    if (str > 50f)
                    {
                        if (conscious)
                        {
                            SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Confusion, "confusion", 2);
                        }

                        if (str > 70f && HF.Chance(0.05f))
                        {
                            AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.RespiratoryArrest, "respiratoryarrest", 200f);
                        }

                        if (str > 80f)
                        {
                            SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Unconsciousness, "unconsciousness", 2);

                            if (HF.Chance(0.01f))
                            {
                                AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.CardiacArrest, "cardiacarrest", 200f);
                            }
                        }
                    }
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ExecuteImmunitySlow(Character human, CharacterHealth charHealth, string affID, float dT)
    {
        int immSlot = NTPerfCache.WellKnownSlots.Immunity;
        EnsureSnapshotSynced(charHealth);
        if (!SnapHasGlobal(globalSnap, globalSnapGen, cycleGen, immSlot))
        {
            SetGlobalAfflictionFast(immSlot, affID, 100f);
            EnsureSnapshotSynced(charHealth);
        }

        float str = SnapGlobalStrengthOrDefault(globalSnap, globalSnapGen, cycleGen, immSlot, -1f);
        if (str == 100f && dT >= 0f)
        {
            return;
        }

        if (str == -1f)
        {
            if (NTBloodTypes.HasBloodType(human))
            {
                SetGlobalAfflictionFast(immSlot, affID, 100f);
            }
            else
            {
                SetGlobalAfflictionFast(immSlot, affID, 100f);
                NTBloodTypes.TryRandomizeBlood(human);
            }
            str = GetGlobalStrengthFast(immSlot, affID, -1f);
        }

        if (GetBoolStatFast(NTStats.BuiltinBoolSlot.Stasis)) return;

        float cur = str == -1f ? 0f : str;
        SetGlobalAfflictionFast(immSlot, affID, (float)Math.Clamp(cur + (0.5 + str / 100f) * dT, 5f, 100f));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ExecuteOnWheelchairActive(CharacterHealth charHealth)
    {
        EnsureSnapshotSynced(charHealth);
        uint[] gGen = globalSnapGen;
        uint gen = cycleGen;
        bool hasFrac = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.FracturedExtremity);
        bool hasDisloc = SnapPresent(gGen, gen, NTPerfCache.WellKnownSlots.Dislocation);

        float speedMult = .8f;
        if ((hasFrac && HasLimbAfflictionFast(NTPerfCache.WellKnownSlots.FracturedExtremity, LimbType.LeftArm, "fracturedextremity", 100f))
            || (hasDisloc && HasLimbAfflictionFast(NTPerfCache.WellKnownSlots.Dislocation, LimbType.LeftArm, "dislocation", 100f))
            || IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.LeftArm)))
        {
            speedMult -= .2f;
        }
        if ((hasFrac && HasLimbAfflictionFast(NTPerfCache.WellKnownSlots.FracturedExtremity, LimbType.RightArm, "fracturedextremity", 100f))
            || (hasDisloc && HasLimbAfflictionFast(NTPerfCache.WellKnownSlots.Dislocation, LimbType.RightArm, "dislocation", 100f))
            || IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.RightArm)))
        {
            speedMult -= .2f;
        }

        SetFloatStatFast(NTStats.BuiltinFloatSlot.SpeedMultiplier, GetFloatStatFast(NTStats.BuiltinFloatSlot.SpeedMultiplier) * speedMult);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ScheduleDelayedLimbUpdate(
        NTAfflictionPrefab aff,
        string affID,
        LimbType limb,
        float affDeltaTime,
        ref Dictionary<string, int>? limbUpdateDelays)
    {
        limbUpdateDelays ??= new Dictionary<string, int>();
        if (!limbUpdateDelays.TryGetValue(affID, out int currentDelay))
        {
            currentDelay = 0;
        }
        currentDelay += 2;
        limbUpdateDelays[affID] = currentDelay;
        HF.Wait(
        () => {
            aff.Update(this, affID, limb, affDeltaTime);
        }, 2 + currentDelay);
    }

    /// <summary>
    /// First calls UpdateSymptoms() then calls every NTAffliction Update function for every NTAffliction in the given list.
    /// </summary>
    /// <param name="AfflictionsList">The list of affliction IDs with their target LimbType</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void UpdateAfflictions(List<KeyValuePair<string, LimbType>> AfflictionsList, float deltaTime)
    {
        this.UpdateSymptoms();

        if (HasHookInCycle(NTPerfCache.CycleHookFlags.UpdateAfflictions, "Neurotrauma.HumanUpdate.UpdateAfflictions"))
        {
            EventService.Call("Neurotrauma.HumanUpdate.UpdateAfflictions", this, AfflictionsList, deltaTime);
            RefreshCycleStateAfterExternalCall();
        }

        NTPerfCache.EnsureAfflictionIndexFresh();

        if (cycleDepth > 0
            && lastFetchedUsedBitmaskOnly
            && ReferenceEquals(AfflictionsList, lastFetchedList)
            && AfflictionsList.Count == lastFetchedListCount
            && NTPerfCache.HasKvpListVersionGetter
            && NTPerfCache.GetKvpListVersion(AfflictionsList) == lastFetchedListVersion
            && lastFetchedIndexEpoch == NTPerfCache.AfflictionIndexEpoch)
        {
            lastFetchedList = null;
            lastFetchedUsedBitmaskOnly = false;
            ulong seenConstMask = lastFetchedSeenConstMask;

            Dictionary<string, int>? fastLimbUpdateDelays = null;
            FetchedAffliction[] fetched = fetchedArray;
            int fetchedCount = lastFetchedExecCount;
            for (int i = 0; i < fetchedCount; i++)
            {
                ref readonly FetchedAffliction item = ref fetched[i];
                ExecuteAfflictionUpdate(item.Prefab, item.Id, item.Limb, item.IsConst, deltaTime, ref fastLimbUpdateDelays);
            }

            if (!NTPerfCache.UseWaveHookFlags)
            {
                NTPerfCache.RefreshAllBuiltinConstantsDefault();
            }

            CharacterHealth? charHealth = this.Human?.CharacterHealth;
            const int AllBuiltinBoolMask = (1 << NTStats.BuiltinBoolSlot.Count) - 1;
            const int AllBuiltinFloatMask = (1 << NTStats.BuiltinFloatSlot.Count) - 1;
            if (charHealth != null
                && NTPerfCache.AllBuiltinConstantsDefault
                && builtinBoolMask == AllBuiltinBoolMask
                && builtinFloatMask == AllBuiltinFloatMask)
            {
                ExecuteAllUnseenDefaultConstantsFast(charHealth, seenConstMask, deltaTime);
                return;
            }

            ExecuteUnseenConstantsFallback(NTPerfCache.GetConstantEntries(), seenConstMask, deltaTime, ref fastLimbUpdateDelays);
            return;
        }

        lastFetchedList = null;
        lastFetchedUsedBitmaskOnly = false;

        NTPerfCache.SlotEntry[] slots = NTPerfCache.GetSlots();

        // Contains the delayed update times for limbs
        Dictionary<string, int>? limbUpdateDelays = null;

        Dictionary<string, NTAfflictionPrefab> registry = NTAfflictions.NTAfflictionsPrefabRegistry;

        for (int i = 0; i < AfflictionsList.Count; i++)
        {
            KeyValuePair<string, LimbType> kvp = AfflictionsList[i];
            string affID = kvp.Key;
            LimbType limb = kvp.Value;

            if (!registry.TryGetValue(affID, out NTAfflictionPrefab? aff) || aff == null)
            {
                HF.PrintError($"Error getting a NTAfflictionPrefab from the ID {affID} : The ID does not match any NTAfflictionPrefab!");
                continue;
            }

            if (aff.IsNoOpUpdate())
            {
                continue;
            }

            int slotId = aff.SlotId;
            bool isConst = (uint)slotId < (uint)slots.Length && ReferenceEquals(slots[slotId].Prefab, aff)
                ? slots[slotId].IsConst
                : NTPerfCache.IsConstantAffliction(affID);

            ExecuteAfflictionUpdate(aff, affID, limb, isConst, deltaTime, ref limbUpdateDelays);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void PostHook(float deltaTime)
    {
        if (cycleDepth == 0)
        {
            NTPerfCache.EnsureCachesFreshForCycle();
        }

        if (HasHookInCycle(NTPerfCache.CycleHookFlags.PostHook, "Neurotrauma.HumanUpdate.PostHook"))
        {
            FlushVitalityIfDirty();
            EventService.Call("Neurotrauma.HumanUpdate.PostHook", this, deltaTime);
            RefreshCycleStateAfterExternalCall();
        }

        float slowdownStrength = Math.Clamp(100f * (1f - GetFloatStatFast(NTStats.BuiltinFloatSlot.SpeedMultiplier)), 0f, 100f);
        CharacterHealth? charHealth = this.Human?.CharacterHealth;
        if (cycleDepth > 0 && charHealth != null && NTPerfCache.WellKnownSlots.Slowdown >= 0)
        {
            Affliction? existingSlowdown = GetGlobalSnap(charHealth, NTPerfCache.WellKnownSlots.Slowdown);
            if (existingSlowdown == null ? slowdownStrength > 0f : existingSlowdown.Strength != slowdownStrength)
            {
                SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Slowdown, "slowdown", slowdownStrength);
            }
        }
        else if (slowdownStrength > 0f || HasAnyAfflictionInSnap(NTPerfCache.WellKnownSlots.Slowdown))
        {
            SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Slowdown, "slowdown", slowdownStrength);
        }

        if (this.Human != null && this.Human.IdFreed == false)
        {
            float stunStrength = GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Stun, "stun");
            if ((double)stunStrength >= 1.0 / 60.0 || this.Human.Stun > 0f)
            {
                this.Human.SetStun(stunStrength);
            }

            FlushVitalityIfDirty();

            if (this.Human.Health < 0)
            {
                SetSymptomTrueFast(NTPerfCache.WellKnownSymptoms.Unconsciousness, "unconsciousness", 2);
                if (cycleDepth == 0
                    || charHealth == null
                    || NTPerfCache.WellKnownSlots.Unconsciousness < 0
                    || GetGlobalSnap(charHealth, NTPerfCache.WellKnownSlots.Unconsciousness)?.Strength != 100f)
                {
                    SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Unconsciousness, "unconsciousness", 100f);
                }
            }

            SetFloatStatFast(NTStats.BuiltinFloatSlot.SpeedMultiplier, 1f);
            if (NTC.CharacterSpeedMultipliers.Count > 0)
            {
                NTC.CharacterSpeedMultipliers.Remove(this);
            }

        }

        FlushVitalityIfDirty();

        if (cycleManagedByHooks)
        {
            EndUpdateCycle();
        }

        return;
    }

    #endregion

    #region Symptoms

    // ========== SYMPTOMS ==========

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void SetSymptomTrueFast(NTAfflictionPrefab? cachedPrefab, string fallbackId, int duration, LimbType limb = LimbType.None)
    {
        if (cachedPrefab != null)
        {
            this.SetSymptomTrue(cachedPrefab, duration, limb);
            return;
        }

        this.SetSymptomTrue(fallbackId, duration, limb);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void SetSymptomFalseFast(NTAfflictionPrefab? cachedPrefab, string fallbackId, LimbType limb = LimbType.None)
    {
        if (cachedPrefab != null)
        {
            if (cachedPrefab.Symptom && !this.Symptoms.HasAnySymptoms)
            {
                return;
            }

            this.SetSymptomFalse(cachedPrefab, limb);
            return;
        }

        this.SetSymptomFalse(fallbackId, limb);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool HasSymptomFast(NTAfflictionPrefab? cachedPrefab, string fallbackId, LimbType limb = LimbType.None)
    {
        if (!this.Symptoms.HasAnySymptoms)
        {
            return false;
        }

        if (cachedPrefab != null)
        {
            return this.HasSymptom(cachedPrefab, limb);
        }

        return this.HasSymptom(fallbackId, limb);
    }

    /// <summary>
    /// Make a symptom visible for the given Duration on the given Character. The duration is in amount of HumanUpdate cycles (should be 2s by default); the recommended Duration is 2. The LimbType is only relevant if the affliction is limbspecific.
    /// </summary>
    public void SetSymptomTrue(string AfflictionID, int Duration, LimbType Limb = LimbType.None)
    {
        NTAfflictionPrefab? aff = Initialization.NTAfflLoader.Get(AfflictionID);

        if (aff == null)
        {
            HF.PrintError($"Error getting a NTAfflictionPrefab from the ID {AfflictionID} : The ID does not match any NTAfflictionPrefab!");
            return;
        }

        this.SetSymptomTrue(aff, Duration, Limb);
    }

    /// <summary>
    /// Make a symptom visible for the given Duration on the given Character. The duration is in amount of HumanUpdate cycles (should be 2s by default); the recommended Duration is 2. The LimbType is only relevant if the affliction is limbspecific.
    /// </summary>
    public void SetSymptomTrue(NTAfflictionPrefab Affliction, int Duration, LimbType Limb = LimbType.None)
    {
        if (!Affliction.Symptom)
        {
            HF.PrintError($"Trying to interact with the Affliction {Affliction.ID} but it isn't a symptom!");
            return;
        }

        // Characters with AlwaysStayConscious never go unconscious
        if ((ReferenceEquals(Affliction, NTPerfCache.WellKnownSymptoms.Unconsciousness)
                || string.Equals(Affliction.ID, "unconsciousness", StringComparison.Ordinal))
            && HasAbilityFlagInCycle(AbilityFlags.AlwaysStayConscious))
        {
            return;
        }

        this.Symptoms.AddSymptom(Affliction, Duration, Limb);
    }

    /// <summary>
    /// Instantly removes a symptom. The LimbType is only relevant if the affliction is limbspecific.
    /// </summary>
    public void SetSymptomFalse(string AfflictionID, LimbType Limb = LimbType.None)
    {
        NTAfflictionPrefab? aff = Initialization.NTAfflLoader.Get(AfflictionID);

        if (aff == null)
        {
            HF.PrintError("Error getting a NTAfflictionPrefab from the ID : The ID does not match any NTAfflictionPrefab!");
            return;
        }

        this.SetSymptomFalse(aff, Limb);
    }

    /// <summary>
    /// Instantly removes a symptom. The LimbType is only relevant if the affliction is limbspecific.
    /// </summary>
    public void SetSymptomFalse(NTAfflictionPrefab Affliction, LimbType Limb = LimbType.None)
    {
        if (!Affliction.Symptom)
        {
            HF.PrintError($"Trying to interact with the Affliction {Affliction.ID} but it isn't a symptom!");
            return;
        }

        this.Symptoms.RemoveSymptom(Affliction, Limb);

    }

    /// <summary>
    /// Checks if a symptom is present. The LimbType is only relevant if the affliction is limbspecific.
    /// </summary>
    public bool HasSymptom(String AfflictionID, LimbType Limb = LimbType.None)
    {
        if (!this.Symptoms.HasAnySymptoms)
        {
            return false;
        }

        NTAfflictionPrefab? aff = Initialization.NTAfflLoader.Get(AfflictionID);

        if (aff == null)
        {
            HF.PrintError($"Error getting a NTAfflictionPrefab from the ID {AfflictionID} : The ID does not match any NTAfflictionPrefab!");
            return false;
        }

        return this.HasSymptom(aff, Limb);
    }

    /// <summary>
    /// Checks if a symptom is present. The LimbType is only relevant if the affliction is limbspecific.
    /// </summary>
    public bool HasSymptom(NTAfflictionPrefab Affliction, LimbType Limb = LimbType.None)
    {
        if (!Affliction.Symptom)
        {
            HF.PrintError($"Trying to interact with the Affliction {Affliction.ID} but it isn't a symptom!");
            return false;
        }

        if (!this.Symptoms.HasAnySymptoms)
        {
            return false;
        }

        if (Affliction.LimbSpecific == false) Limb = LimbType.None;

        return this.Symptoms.HasSymptom(Affliction, Limb);

    }

    /// <summary>
    /// This counts down the duration of every symptoms and remove the ones where duration reaches 0.
    /// </summary>
    public void UpdateSymptoms()
    {
        if (HasHookInCycle(NTPerfCache.CycleHookFlags.UpdateSymptoms, "Neurotrauma.HumanUpdate.UpdateSymptoms"))
        {
            EventService.Call("Neurotrauma.HumanUpdate.UpdateSymptoms", this);
            RefreshCycleStateAfterExternalCall();
        }
        if (!this.Symptoms.HasAnySymptoms)
        {
            return;
        }
        this.Symptoms.UpdateSymptoms();
    }


    private class NTSymptomsStorage
    {
        private struct SymptomEntry
        {
            public NTAfflictionPrefab Affliction;
            public LimbType Limb;
            public byte Bucket;
            public int Duration;
        }

        private readonly NTHuman Human;
        private SymptomEntry[]? entries;
        private int totalSymptomCount;
        private ulong nonLimbActiveMask;
        private List<(NTAfflictionPrefab Affliction, LimbType Limb, byte Bucket)>? expiredSymptoms;

        internal bool HasAnySymptoms
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => totalSymptomCount > 0;
        }

        public NTSymptomsStorage(NTHuman Human)
        {
            this.Human = Human;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte LimbToBucket(LimbType limb) => limb switch
        {
            LimbType.Head => 0,
            LimbType.Torso => 1,
            LimbType.RightArm => 2,
            LimbType.LeftArm => 3,
            LimbType.RightLeg => 4,
            LimbType.LeftLeg => 5,
            _ => 6
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool MatchesAffliction(NTAfflictionPrefab a, NTAfflictionPrefab b)
        {
            return ReferenceEquals(a, b) || string.Equals(a.ID, b.ID, StringComparison.Ordinal);
        }

        public void AddSymptom(NTAfflictionPrefab Aff, int Duration, LimbType limb)
        {
            byte bucket = LimbToBucket(limb);
            int bitIdx = Aff.SymptomBit;
            bool isMaskedNonLimb = bucket == 6 && (uint)bitIdx < 64u;
            ulong bit = isMaskedNonLimb ? (1UL << bitIdx) : 0UL;

            SymptomEntry[]? arr = entries;
            int count = totalSymptomCount;

            if (!isMaskedNonLimb || (nonLimbActiveMask & bit) != 0)
            {
                for (int i = 0; i < count; i++)
                {
                    ref SymptomEntry e = ref arr![i];
                    if (e.Bucket == bucket && MatchesAffliction(e.Affliction, Aff))
                    {
                        if (Duration > e.Duration)
                        {
                            e.Duration = Duration;
                        }
                        return;
                    }
                }
            }

            if (arr == null)
            {
                arr = new SymptomEntry[8];
                entries = arr;
            }
            else if (count == arr.Length)
            {
                Array.Resize(ref arr, arr.Length * 2);
                entries = arr;
            }

            arr[count] = new SymptomEntry
            {
                Affliction = Aff,
                Limb = Aff.LimbSpecific ? limb : LimbType.None,
                Bucket = bucket,
                Duration = Duration
            };
            totalSymptomCount = count + 1;
            if (isMaskedNonLimb)
            {
                nonLimbActiveMask |= bit;
            }

            if (Aff.Real == false)
            {
                return;
            }

            int xmlSlot = Aff.XmlAllSlotEpoch == NTPerfCache.AllSlotEpoch ? Aff.XmlAllSlotId : -1;
            if (Aff.LimbSpecific)
            {
                this.Human.SetLimbAfflictionFast(xmlSlot, Aff.ID, limb, (float)Aff.MaxStrength);
            }
            else
            {
                this.Human.SetGlobalAfflictionFast(xmlSlot, Aff.ID, (float)Aff.MaxStrength);
            }
        }

        public void RemoveSymptom(NTAfflictionPrefab Aff, LimbType limb)
        {
            int count = totalSymptomCount;
            if (count == 0)
            {
                return;
            }

            byte bucket = LimbToBucket(limb);
            int bitIdx = Aff.SymptomBit;
            bool isMaskedNonLimb = bucket == 6 && (uint)bitIdx < 64u;
            ulong bit = isMaskedNonLimb ? (1UL << bitIdx) : 0UL;
            if (isMaskedNonLimb && (nonLimbActiveMask & bit) == 0)
            {
                return;
            }

            SymptomEntry[] arr = entries!;
            for (int i = 0; i < count; i++)
            {
                if (arr[i].Bucket == bucket && MatchesAffliction(arr[i].Affliction, Aff))
                {
                    int last = count - 1;
                    if (i != last)
                    {
                        arr[i] = arr[last];
                    }
                    arr[last] = default;
                    totalSymptomCount = last;
                    if (isMaskedNonLimb)
                    {
                        nonLimbActiveMask &= ~bit;
                    }

                    if (Aff.Real == false)
                    {
                        return;
                    }

                    int xmlSlot = Aff.XmlAllSlotEpoch == NTPerfCache.AllSlotEpoch ? Aff.XmlAllSlotId : -1;
                    if (Aff.LimbSpecific)
                    {
                        this.Human.SetLimbAfflictionFast(xmlSlot, Aff.ID, limb, 0f);
                    }
                    else
                    {
                        this.Human.SetGlobalAfflictionFast(xmlSlot, Aff.ID, 0f);
                    }
                    return;
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasSymptom(NTAfflictionPrefab Aff, LimbType limb)
        {
            int count = totalSymptomCount;
            if (count == 0)
            {
                return false;
            }

            byte bucket = LimbToBucket(limb);
            int bitIdx = Aff.SymptomBit;
            if (bucket == 6 && (uint)bitIdx < 64u)
            {
                return (nonLimbActiveMask & (1UL << bitIdx)) != 0;
            }

            SymptomEntry[] arr = entries!;
            for (int i = 0; i < count; i++)
            {
                if (arr[i].Bucket == bucket && MatchesAffliction(arr[i].Affliction, Aff))
                {
                    return true;
                }
            }

            return false;
        }

        public void UpdateSymptoms()
        {
            int count = totalSymptomCount;
            if (count == 0)
            {
                return;
            }

            SymptomEntry[] arr = entries!;
            List<(NTAfflictionPrefab Affliction, LimbType Limb, byte Bucket)>? expired = null;

            for (int i = 0; i < count; )
            {
                ref SymptomEntry e = ref arr[i];
                e.Duration--;
                if (e.Duration <= 0)
                {
                    if (e.Bucket == 6 && (uint)e.Affliction.SymptomBit < 64u)
                    {
                        nonLimbActiveMask &= ~(1UL << e.Affliction.SymptomBit);
                    }

                    if (e.Affliction.Real)
                    {
                        expired ??= expiredSymptoms ??= new List<(NTAfflictionPrefab, LimbType, byte)>(4);
                        expired.Add((e.Affliction, e.Limb, e.Bucket));
                    }

                    int last = count - 1;
                    if (i != last)
                    {
                        arr[i] = arr[last];
                    }
                    arr[last] = default;
                    count = last;
                    totalSymptomCount = count;
                }
                else
                {
                    i++;
                }
            }

            if (expired != null && expired.Count > 0)
            {
                int expCount = expired.Count;
                for (int i = 0; i < expCount; i++)
                {
                    var (affliction, limb, bucket) = expired[i];
                    int xmlSlot = affliction.XmlAllSlotEpoch == NTPerfCache.AllSlotEpoch ? affliction.XmlAllSlotId : -1;
                    if (bucket < 6)
                    {
                        this.Human.SetLimbAfflictionFast(xmlSlot, affliction.ID, limb, 0f);
                    }
                    else
                    {
                        this.Human.SetGlobalAfflictionFast(xmlSlot, affliction.ID, 0f);
                    }
                }
                expired.Clear();
            }
        }
    }

    #endregion

    #region Tags

    /// <summary>
    /// Stores the Tags that our character has. Used by NTCompat for adding/setting tags and for giving speed multipliers.
    /// This acts as a replacement for NT's old Data system it used.
    /// </summary>
    public class CharacterTags
    {
        public Dictionary<string, float> Tags = new();

        public void SetTag(string Prefix, string TagID, float Amount = 1)
        {
            Tags[Prefix + "_" + TagID] = Amount;
        }

        public void SetTagsByPrefix(string Prefix, float Amount)
        {
            foreach (KeyValuePair<string, float> Pair in Tags) // Why is this read only?????
            {
                if (Pair.Key.StartsWith(Prefix))
                {
                    Tags[Pair.Key] = Amount;
                }
            }
        }

        public void SetTagsByTagID(string TagID, float Amount)
        {
            foreach (KeyValuePair<string, float> Pair in Tags)
            {
                if (Pair.Key.EndsWith(TagID))
                {
                    Tags[Pair.Key] = Amount;
                }
            }
        }

        public void RemoveTag(string Prefix, string TagID)
        {
            if (Tags.Count == 0) return;
            Tags.Remove(Prefix + "_" + TagID);
        }

        public bool HasTag(string Prefix, string TagID)
        {
            if (Tags.Count == 0) return false;
            return Tags.ContainsKey(Prefix + "_" + TagID);
        }

        public float GetTag(string Prefix, string TagID)
        {
            if (Tags.Count == 0) return 1f;
            return Tags.TryGetValue(Prefix + "_" + TagID, out float val) ? val : 1f;
        }
    }

    #endregion

}