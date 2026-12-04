using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Barotrauma.LuaCs.Compatibility;
using MonoMod.RuntimeDetour;
using static Neurotrauma.NTAfflictions;
using static Neurotrauma.NTAfflictions.NTSymptoms;

namespace Neurotrauma;

public class NTHuman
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
            }
            return;
        }

        SetFloatStat(NTStats.BuiltinFloatNames[slot], val);
    }

    private void SyncBuiltinStatsFromDicts()
    {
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
    private static Affliction? SnapLimbAff(Affliction?[] lSnap, uint[] lGen, uint gen, int slot, int healthIndex)
    {
        if (slot < 0)
        {
            return null;
        }

        int limbSlot = slot * 6 + healthIndex;
        return (uint)limbSlot < (uint)lGen.Length && lGen[limbSlot] == gen ? lSnap[limbSlot] : null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float SnapLimbStrength(Affliction?[] lSnap, uint[] lGen, uint gen, int slot, int healthIndex)
    {
        Affliction? aff = SnapLimbAff(lSnap, lGen, gen, slot, healthIndex);
        return aff != null ? HF.NormalizeFloat(aff.Strength) : 0f;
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
            Affliction? dislocAff = SnapLimbAff(lSnap, lGen, gen, NTPerfCache.WellKnownSlots.Dislocation, healthIndex);
            if (dislocAff != null
                && dislocAff.Strength >= minAmount
                && SnapLimbStrength(lSnap, lGen, gen, NTPerfCache.WellKnownSlots.Bandaged, healthIndex) <= 0f
                && SnapLimbStrength(lSnap, lGen, gen, NTPerfCache.WellKnownSlots.BandagedDirty, healthIndex) <= 0f)
            {
                return true;
            }
        }

        if (hasFrac)
        {
            Affliction? fracAff = SnapLimbAff(lSnap, lGen, gen, NTPerfCache.WellKnownSlots.FracturedExtremity, healthIndex);
            if (fracAff != null
                && fracAff.Strength >= minAmount
                && SnapLimbStrength(lSnap, lGen, gen, NTPerfCache.WellKnownSlots.PlasterCast, healthIndex) <= 0f)
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateDefaultStatsFast(float deltaTime, NTStats.StatUpdatePlan plan)
    {
        Character character = this.Human;
        CharacterHealth charHealth = character.CharacterHealth;
        EnsureSnapshotSynced(charHealth);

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

        bool hasSymptoms = this.Symptoms.HasAnySymptoms;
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

        Item? outerWear = HF.GetItemInOuterWearFast(character);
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
        bool hasTags = this.Tags.Tags.Count > 0;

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
        public readonly bool IsConst;

        public ActiveNtAffliction(
            NTAfflictionPrefab prefab,
            string id,
            LimbType limb,
            int slotId,
            int constIndex,
            AfflictionPriority priority,
            bool isConst)
        {
            Prefab = prefab;
            Id = id;
            Limb = limb;
            SlotId = slotId;
            ConstIndex = constIndex;
            Priority = priority;
            IsConst = isConst;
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
    private readonly List<FetchedAffliction> fetchedBuffer = new(48);
    private readonly List<Affliction> resistanceAfflictions = new(4);
    private Affliction?[] globalSnap = Array.Empty<Affliction?>();
    private uint[] globalSnapGen = Array.Empty<uint>();
    private Affliction?[] limbSnap = Array.Empty<Affliction?>();
    private uint[] limbSnapGen = Array.Empty<uint>();
    private bool hasStandardLimbHealths;
    private bool limbsHaveStandardHealthIndices;
    private Limb[]? cachedLimbsRef;
    private Limb?[]? cachedLimbsByType;
    private Limb? cachedTorsoLimb;
    private bool hasMultipleLimbsOfSameType;
    private LimbType[]? limbHealthNormalizedTypes;
    private byte severedMask;
    private bool hasAnyResistanceAffliction;
    private bool paramsCacheInitialized;
    private CharacterParams? cachedParamsRef;
    private bool cachedDoesBleed;
    private bool cachedNeedsOxygen;
    private bool isHumanSpecies;
    private bool hasStandardImmunities;
    private NTPerfCache.CycleHookFlags cycleHookFlags;
    private bool cycleHasApplyAfflictionHooks;
    private bool cycleHasReduceAfflictionPatch;
    private bool vitalityDirty;
    private int cycleDepth;
    private bool cycleManagedByHooks;
    private Character? prevActiveCycleCharacter;
    private NTHuman? prevActiveCycleHuman;
    private bool increasedHeartrateDelayReached;
    private int affDelayCachedVer;
    private int affDelayCachedCount;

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

    internal void FlushVitalityIfDirty()
    {
        if (!vitalityDirty)
        {
            return;
        }

        vitalityDirty = false;
        CharacterHealth? charHealth = this.Human?.CharacterHealth;
        if (charHealth != null && !this.Human!.IdFreed)
        {
            charHealth.RecalculateVitality();
        }
    }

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
            int healthIndex = limb.HealthIndex;
            if ((uint)healthIndex < 6u)
            {
                int limbSlot = allSlotId * 6 + healthIndex;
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
        EnsureSnapshotSynced(charHealth);

        if (hasStandardLimbHealths)
        {
            int healthIndex = limb.HealthIndex;
            if ((uint)healthIndex < 6u)
            {
                int limbSlot = allSlotId * 6 + healthIndex;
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

        int healthIndex = limb.HealthIndex;
        if ((uint)healthIndex < 6u)
        {
            int limbSlot = allSlotId * 6 + healthIndex;
            uint[] gens = limbSnapGen;
            if ((uint)limbSlot < (uint)gens.Length && gens[limbSlot] == cycleGen)
            {
                return limbSnap[limbSlot];
            }
        }

        return null;
    }

    internal void RecordAfflictionInSnap(
        CharacterHealth charHealth,
        int allSlotId,
        AfflictionPrefab prefab,
        Affliction added,
        Limb? limb,
        bool hasResistanceEffects,
        bool dictAppendedAtEnd)
    {
        if (allSlotId >= globalSnapGen.Length)
        {
            EnsureGlobalSnapCapacity(allSlotId + 1);
        }

        uint gen = cycleGen;
        if (!prefab.LimbSpecific)
        {
            globalSnap[allSlotId] = added;
            globalSnapGen[allSlotId] = gen;
        }
        else
        {
            if (hasStandardLimbHealths && limb != null)
            {
                int healthIndex = limb.HealthIndex;
                if ((uint)healthIndex < 6u)
                {
                    int limbSlot = allSlotId * 6 + healthIndex;
                    if (limbSlot >= limbSnapGen.Length)
                    {
                        EnsureLimbSnapCapacity(Math.Max(allSlotId + 1, globalSnapGen.Length));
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
            if (!hasAnyResistanceAffliction && added.Strength >= prefab.ActivationThreshold)
            {
                hasAnyResistanceAffliction = true;
            }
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

                    activeNtBuffer.Add(new ActiveNtAffliction(
                        info.NtPrefab,
                        info.IdString,
                        limbType,
                        info.NtSlotId,
                        info.ConstIndex,
                        info.NtPrefab.Priority,
                        info.IsConst));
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void SetGlobalAfflictionFast(int allSlotId, string fallbackId, float strength, Character? aggressor = null)
    {
        if (cycleDepth > 0)
        {
            ref readonly NTPerfCache.StringAfflictionEntry entry = ref NTPerfCache.GetEntryRefOrNullBySlot(allSlotId);
            if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in entry)))
            {
                HF.SetGlobalAfflictionInCycle(this, in entry, fallbackId, strength, aggressor);
                return;
            }
        }

        HF.SetAffliction(this.Human, fallbackId, strength, aggressor);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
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
                HF.AddGlobalAfflictionInCycle(this, in entry, fallbackId, delta, aggressor);
                return;
            }
        }

        HF.AddAffliction(this.Human, fallbackId, delta, aggressor);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void SetLimbAfflictionFast(int allSlotId, string fallbackId, LimbType limb, float strength, Character? aggressor = null)
    {
        if (cycleDepth > 0)
        {
            ref readonly NTPerfCache.StringAfflictionEntry entry = ref NTPerfCache.GetEntryRefOrNullBySlot(allSlotId);
            if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in entry)))
            {
                HF.SetLimbAfflictionInCycle(this, in entry, fallbackId, limb, strength, aggressor);
                return;
            }
        }

        HF.SetAfflictionLimb(this.Human, fallbackId, limb, strength, aggressor);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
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
                HF.AddLimbAfflictionInCycle(this, in entry, fallbackId, limb, delta, aggressor);
                return;
            }
        }

        HF.AddAfflictionLimb(this.Human, fallbackId, limb, delta, aggressor);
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
            RefreshCycleState(recomputeHookFlags: false);
        }
    }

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
                || limbHealthNormalizedTypes == null
                || limbHealthNormalizedTypes.Length != lhCount;

            if (rebuildLimbCache)
            {
                limbLayoutChanged = true;
                cachedLimbsByType ??= new Limb?[LimbTypeSlotCount];
                Array.Clear(cachedLimbsByType, 0, cachedLimbsByType.Length);
                hasMultipleLimbsOfSameType = animController!.HasMultipleLimbsOfSameType;
                limbsHaveStandardHealthIndices = true;
            }

            byte mask = 0;
            for (int i = 0; i < limbs.Length; i++)
            {
                Limb? subLimb = limbs[i];
                if (subLimb == null)
                {
                    continue;
                }

                if (subLimb.IsSevered)
                {
                    int idx = NTPerfCache.LimbTypeToIndex(NTPerfCache.NormalizeLimbTypeFast(subLimb.type));
                    if (idx >= 0)
                    {
                        mask |= (byte)(1 << idx);
                    }
                }

                if (rebuildLimbCache)
                {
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
            }

            severedMask = mask;

            if (rebuildLimbCache)
            {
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
        }

        NTPerfCache.EnsureAfflictionIndexFresh();
        int dictVer = NTPerfCache.GetAfflictionsDictVersion(charHealth.afflictions);
        if (snapDictVersionValid
            && NTPerfCache.HasAfflictionsDictVersionGetter
            && ReferenceEquals(snapCharHealthRef, charHealth)
            && dictVer == snapDictVersion
            && charHealth.afflictions.Count == snapAfflictionCount
            && snapAllSlotEpoch == NTPerfCache.AllSlotEpoch
            && snapAfflictionIndexEpoch == NTPerfCache.AfflictionIndexEpoch
            && !activeNtBufferDirty)
        {
            bool anyRes = false;
            int resCount = resistanceAfflictions.Count;
            for (int i = 0; i < resCount; i++)
            {
                Affliction resAff = resistanceAfflictions[i];
                if (resAff.Strength >= resAff.Prefab.ActivationThreshold)
                {
                    anyRes = true;
                    break;
                }
            }
            hasAnyResistanceAffliction = anyRes;
            return;
        }

        RefreshAfflictionSnapshot(charHealth);
    }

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
        snapAllSlotEpoch = NTPerfCache.AllSlotEpoch;
        int idxEpoch = NTPerfCache.AfflictionIndexEpoch;
        snapAfflictionIndexEpoch = idxEpoch;
        activeNtIndexEpoch = idxEpoch;
        activeNtBufferDirty = false;
        hasActiveLimbConst = false;
        activeNtBuffer.Clear();
        resistanceAfflictions.Clear();
        hasAnyResistanceAffliction = false;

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
                        int limbSlot = slot * 6 + lhIdx;
                        if (limbSlot >= lGen.Length)
                        {
                            EnsureLimbSnapCapacity(Math.Max(slot + 1, globalSnapGen.Length));
                            lSnap = limbSnap;
                            lGen = limbSnapGen;
                        }
                        lSnap[limbSlot] = aff;
                        lGen[limbSlot] = gen;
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
                if (!hasAnyResistanceAffliction && aff.Strength >= prefab.ActivationThreshold)
                {
                    hasAnyResistanceAffliction = true;
                }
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

                activeNtBuffer.Add(new ActiveNtAffliction(
                    ntPrefab,
                    info.IdString,
                    limbType,
                    info.NtSlotId,
                    info.ConstIndex,
                    ntPrefab.Priority,
                    info.IsConst));
            }
        }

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
    private void EnsureLimbSnapCapacity(int requiredSlots)
    {
        int currentSlots = limbSnapGen.Length / 6;
        int newLen = currentSlots == 0 ? 256 : currentSlots;
        while (newLen < requiredSlots)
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

    internal void FetchAndUpdateAfflictionsFast(int prioMask, float deltaTime)
    {
        NTPerfCache.EnsureAfflictionIndexFresh();

        CharacterHealth charHealth = this.Human.CharacterHealth;
        EnsureActiveNtBufferSynced(charHealth);

        NTPerfCache.ConstantEntry[] constants = NTPerfCache.GetConstantEntries();
        bool useBitmaskOnly = constants.Length <= 64
            && !NTPerfCache.HasDuplicateConstant
            && !hasActiveLimbConst;

        List<FetchedAffliction> fetched = fetchedBuffer;
        fetched.Clear();

        if (useBitmaskOnly)
        {
            ulong seenConstMask = 0UL;

            if (prioMask != 0)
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

                    fetched.Add(new FetchedAffliction(item.Prefab, item.Id, item.Limb, item.IsConst));

                    int constIdx = item.ConstIndex;
                    if ((uint)constIdx < 64u)
                    {
                        seenConstMask |= 1UL << constIdx;
                    }
                }
            }

            this.UpdateSymptoms();

            Dictionary<string, int>? limbUpdateDelays = null;
            int fetchedCount = fetched.Count;
            for (int i = 0; i < fetchedCount; i++)
            {
                FetchedAffliction item = fetched[i];
                ExecuteAfflictionUpdate(item.Prefab, item.Id, item.Limb, item.IsConst, deltaTime, ref limbUpdateDelays);
            }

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
                        && !HasAnyAfflictionInSnap(NTPerfCache.WellKnownSlots.Burn)
                        && !HasAnyAfflictionInSnap(NTPerfCache.WellKnownSlots.FirstDegreeBurn)
                        && !HasAnyAfflictionInSnap(NTPerfCache.WellKnownSlots.SecondDegreeBurn)
                        && !HasAnyAfflictionInSnap(NTPerfCache.WellKnownSlots.ThirdDegreeBurn))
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

            return;
        }

        int slotCount = NTPerfCache.SlotCount;
        ulong[] seenMarks = NTPerfCache.AcquireFetchSeenMarks(slotCount, out ulong seenGen);

        if (prioMask != 0)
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

                fetched.Add(new FetchedAffliction(item.Prefab, item.Id, item.Limb, item.IsConst));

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
                            fetched.Add(new FetchedAffliction(c.Prefab, c.Id, limb, isConst: true));
                        }
                    }
                    else
                    {
                        bool duplicate = false;
                        for (int k = 0; k < fetched.Count; k++)
                        {
                            if (fetched[k].Limb == limb && string.Equals(fetched[k].Id, c.Id, StringComparison.Ordinal))
                            {
                                duplicate = true;
                                break;
                            }
                        }

                        if (!duplicate)
                        {
                            seenBits |= NTPerfCache.SeenAnyBit;
                            fetched.Add(new FetchedAffliction(c.Prefab, c.Id, limb, isConst: true));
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
                fetched.Add(new FetchedAffliction(c.Prefab, c.Id, indicatorLimb, isConst: true));
            }
        }

        this.UpdateSymptoms();

        Dictionary<string, int>? fallbackLimbUpdateDelays = null;
        int fallbackFetchedCount = fetched.Count;
        for (int i = 0; i < fallbackFetchedCount; i++)
        {
            FetchedAffliction item = fetched[i];
            ExecuteAfflictionUpdate(item.Prefab, item.Id, item.Limb, item.IsConst, deltaTime, ref fallbackLimbUpdateDelays);
        }
    }

    /// <summary>
    /// First calls "Neurotrauma.HumanUpdate.FetchAfflictions" event, then returns a list of every afflictions present on the character that have are defined by Neurotrauma or its addon combined with the Limb they are on. Non limb specific afflictions are associated with thei indicator limb. Constant afflictions are added at the end.
    /// </summary>
    /// <param name="priorities"></param>
    /// <returns></returns>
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

        int initialCapacity = Math.Max(afflictions.Count + NTPerfCache.ConstantSlotEstimate, 32);
        var r = new List<KeyValuePair<string, LimbType>>(initialCapacity);

        ulong[] seenMarks = NTPerfCache.AcquireFetchSeenMarks(slotCount, out ulong seenGen);

        int prioMask = 0;
        for (int i = 0; i < priorities.Count; i++)
        {
            prioMask |= 1 << (int)priorities[i];
        }

        if (prioMask != 0 && afflictions.Count > 0)
        {
            if (cycleDepth > 0)
            {
                EnsureActiveNtBufferSynced(charHealth);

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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ExecuteAfflictionUpdate(
        NTAfflictionPrefab aff,
        string affID,
        LimbType limb,
        bool isConst,
        float deltaTime,
        ref Dictionary<string, int>? limbUpdateDelays)
    {
        if (cycleDepth > 0
            && isConst
            && aff.BuiltinConstKind != 0
            && ReferenceEquals(aff.UpdateAction, aff.BuiltinDefaultAction)
            && !aff.DelayLimbUpdates
            && TryExecuteBuiltinConstFast(aff, affID, limb, deltaTime))
        {
            return;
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

                Item? outerWear = HF.GetItemInOuterWearFast(human);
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

    [MethodImpl(MethodImplOptions.NoInlining)]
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

    [MethodImpl(MethodImplOptions.NoInlining)]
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

    [MethodImpl(MethodImplOptions.NoInlining)]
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

    [MethodImpl(MethodImplOptions.NoInlining)]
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

    [MethodImpl(MethodImplOptions.NoInlining)]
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

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ExecuteLockedHandsFast(Character human, uint[] gGen, uint gen, string affID)
    {
        Inventory inv = human.Inventory;
        Item? leftHandItem;
        Item? rightHandItem;
        Item? handcuffs = null;
        Inventory.ItemSlot[]? slots = inv.slots;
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
        bool lockLeftArm = GetBoolStatFast(NTStats.BuiltinBoolSlot.LockLeftArm);
        bool lockRightArm = GetBoolStatFast(NTStats.BuiltinBoolSlot.LockRightArm);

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

    [MethodImpl(MethodImplOptions.NoInlining)]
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

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ExecuteBurnManagerActive(LimbType limb, bool hasBurn, bool hasFirst, bool hasSecond, bool hasThird)
    {
        float burn = hasBurn ? GetLimbStrengthFast(NTPerfCache.WellKnownSlots.Burn, limb, "burn") : 0f;
        if (burn < 1f)
        {
            if (hasFirst) SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.FirstDegreeBurn, "firstdegreeburn", limb, 0f);
            if (hasSecond) SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.SecondDegreeBurn, "seconddegreeburn", limb, 0f);
            if (hasThird) SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.ThirdDegreeBurn, "thirddegreeburn", limb, 0f);
            return;
        }

        float firstVal = burn > 20f ? 0f : burn * 5f;
        if (firstVal > 0f || hasFirst)
        {
            SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.FirstDegreeBurn, "firstdegreeburn", limb, firstVal);
        }

        float secondVal = (burn <= 20f || burn > 50f) ? 0f : Math.Max(5f, (burn - 20f) / 30f * 100f);
        if (secondVal > 0f || hasSecond)
        {
            SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.SecondDegreeBurn, "seconddegreeburn", limb, secondVal);
        }

        float thirdVal = burn <= 50f ? 0f : Math.Clamp((burn - 50f) / 50f * 100f, 5f, 100f);
        if (thirdVal > 0f || hasThird)
        {
            SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.ThirdDegreeBurn, "thirddegreeburn", limb, thirdVal);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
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

        double desiredBloodPressure = baseBp;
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

        bool hasTags = this.Tags.Tags.Count > 0;
        if (hasTags)
        {
            desiredBloodPressure *= NTC.GetMultiplier(this, "bloodpressure");
        }

        if (str == 100f && desiredBloodPressure == 100.0 && bloodAmount >= 60f)
        {
            return;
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

    [MethodImpl(MethodImplOptions.NoInlining)]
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
    public void UpdateAfflictions(List<KeyValuePair<string, LimbType>> AfflictionsList, float deltaTime)
    {
        this.UpdateSymptoms();

        if (HasHookInCycle(NTPerfCache.CycleHookFlags.UpdateAfflictions, "Neurotrauma.HumanUpdate.UpdateAfflictions"))
        {
            EventService.Call("Neurotrauma.HumanUpdate.UpdateAfflictions", this, AfflictionsList, deltaTime);
            RefreshCycleStateAfterExternalCall();
        }

        NTPerfCache.EnsureAfflictionIndexFresh();
        NTPerfCache.SlotEntry[] slots = NTPerfCache.GetSlots();

        // Contains the delayed update times for limbs
        Dictionary<string, int>? limbUpdateDelays = null;

        for (int i = 0; i < AfflictionsList.Count; i++)
        {
            KeyValuePair<string, LimbType> kvp = AfflictionsList[i];
            string affID = kvp.Key;
            LimbType limb = kvp.Value;

            NTAfflictionPrefab? aff = Initialization.NTAfflLoader.Get(affID);

            if (aff == null)
            {
                HF.PrintError($"Error getting a NTAfflictionPrefab from the ID {affID} : The ID does not match any NTAfflictionPrefab!");
                continue;
            }

            int slotId = aff.SlotId;
            bool isConst = (uint)slotId < (uint)slots.Length && ReferenceEquals(slots[slotId].Prefab, aff)
                ? slots[slotId].IsConst
                : NTPerfCache.IsConstantAffliction(affID);

            ExecuteAfflictionUpdate(aff, affID, limb, isConst, deltaTime, ref limbUpdateDelays);
        }
    }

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
        if (Affliction.ID == "unconsciousness" && this.Human.HasAbilityFlag(AbilityFlags.AlwaysStayConscious))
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


    // TODO: find a better name and maybe make a better system but this will have to do for now
    private class NTSymptomsStorage
    {
        private NTHuman Human;
        private int totalSymptomCount;

        internal bool HasAnySymptoms
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => totalSymptomCount > 0;
        }


        private Dictionary<String, NTSymptomData> HeadAfflictions;
        private Dictionary<String, NTSymptomData> TorsoAfflictions;
        private Dictionary<String, NTSymptomData> RightArmAfflictions;
        private Dictionary<String, NTSymptomData> LeftArmAfflictions;
        private Dictionary<String, NTSymptomData> RightLegAfflictions;
        private Dictionary<String, NTSymptomData> LeftLegAfflictions;
        private Dictionary<String, NTSymptomData> NonLimbSpecificAfflictions;
        private readonly List<(string Key, NTAfflictionPrefab Affliction)> expiredSymptoms = new();

        public NTSymptomsStorage(NTHuman Human)
        {
            this.Human = Human;

            this.HeadAfflictions = new Dictionary<String, NTSymptomData>();
            this.TorsoAfflictions = new Dictionary<String, NTSymptomData>();
            this.RightArmAfflictions = new Dictionary<String, NTSymptomData>();
            this.LeftArmAfflictions = new Dictionary<String, NTSymptomData>();
            this.RightLegAfflictions = new Dictionary<String, NTSymptomData>();
            this.LeftLegAfflictions = new Dictionary<String, NTSymptomData>();
            this.NonLimbSpecificAfflictions = new Dictionary<String, NTSymptomData>();
        }

        /// <summary>
        /// Returns the Dict containing every symptoms on this limb. Use LimbType.None for the non limb specific Dict.
        /// </summary>
        public Dictionary<String, NTSymptomData> getDictFromLimb(LimbType limb)
        {
            switch(limb)
            {
                case LimbType.Head: return this.HeadAfflictions;
                case LimbType.Torso: return this.TorsoAfflictions;
                case LimbType.RightArm: return this.RightArmAfflictions;
                case LimbType.LeftArm: return this.LeftArmAfflictions;
                case LimbType.RightLeg: return this.RightLegAfflictions;
                case LimbType.LeftLeg: return this.LeftLegAfflictions;
                default: return this.NonLimbSpecificAfflictions;
            }

        }

        public void AddSymptom(NTAfflictionPrefab Aff, int Duration, LimbType limb)
        {
            Dictionary<String, NTSymptomData> l = this.getDictFromLimb(limb);

            // If the symptom is already present, we set the duration as the highest between the new duration and the one already set.
            if (l.TryGetValue(Aff.ID, out NTSymptomData? existingSymptom))
            {
                if (Duration > existingSymptom.Duration)
                {
                    existingSymptom.Duration = Duration;
                }
                return;
            }

            NTSymptomData d = new NTSymptomData(Aff, Duration, Aff.LimbSpecific ? limb : LimbType.None);

            l.Add(Aff.ID, d);
            totalSymptomCount++;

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
            if (totalSymptomCount == 0)
            {
                return;
            }

            Dictionary<String, NTSymptomData> l = this.getDictFromLimb(limb);
            if (l.Remove(Aff.ID))
            {
                totalSymptomCount--;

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
            }

        }

        public bool HasSymptom(NTAfflictionPrefab Aff, LimbType limb)
        {
            if (totalSymptomCount == 0)
            {
                return false;
            }

            Dictionary<String, NTSymptomData> l = this.getDictFromLimb(limb);

            return l.ContainsKey(Aff.ID);
        }

        /// <summary>
        /// This counts down the duration of every symptoms and remove the ones where duration reaches 0.
        /// </summary>
        private void TickAfflictions(Dictionary<String, NTSymptomData> Afflictions, LimbType? Limb)
        {
            if (Afflictions.Count == 0)
            {
                return;
            }

            expiredSymptoms.Clear();
            foreach (KeyValuePair<string, NTSymptomData> Item in Afflictions)
            {
                Item.Value.Duration--;

                if (Item.Value.Duration <= 0)
                {
                    expiredSymptoms.Add((Item.Key, Item.Value.Affliction));
                }
            }

            for (int i = 0; i < expiredSymptoms.Count; i++)
            {
                var (key, affliction) = expiredSymptoms[i];

                if (affliction.Real)
                {
                    int xmlSlot = affliction.XmlAllSlotEpoch == NTPerfCache.AllSlotEpoch ? affliction.XmlAllSlotId : -1;
                    if (Limb.HasValue)
                    {
                        this.Human.SetLimbAfflictionFast(xmlSlot, affliction.ID, Limb.Value, 0f);
                    }
                    else
                    {
                        this.Human.SetGlobalAfflictionFast(xmlSlot, affliction.ID, 0f);
                    }
                }

                // because bread removes better than key
                if (Afflictions.Remove(key))
                {
                    totalSymptomCount--;
                }
            }

            expiredSymptoms.Clear();
        }

        public void UpdateSymptoms()
        {
            if (totalSymptomCount == 0)
            {
                return;
            }

            TickAfflictions(HeadAfflictions, LimbType.Head);
            TickAfflictions(TorsoAfflictions, LimbType.Torso);
            TickAfflictions(RightArmAfflictions, LimbType.RightArm);
            TickAfflictions(LeftArmAfflictions, LimbType.LeftArm);
            TickAfflictions(RightLegAfflictions, LimbType.RightLeg);
            TickAfflictions(LeftLegAfflictions, LimbType.LeftLeg);
            TickAfflictions(NonLimbSpecificAfflictions, null);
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