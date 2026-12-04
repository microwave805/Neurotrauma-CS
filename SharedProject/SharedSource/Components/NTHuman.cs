using System.Diagnostics.CodeAnalysis;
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

        this.BoolStats = new Dictionary<String, bool>();
        this.FloatStats = new Dictionary<String, float>();

        this.Tags = new CharacterTags();

        NTHumans.Add(Human, this);

        if (NTConfig.Get("NT_DEBUG_MODE", false)) HF.Print($"New NTHuman {this.Human.Name} created !");

        foreach (var item in NTStats.StatRegistry)
        {
            string name = item.Key;
            NTStats.NTStat stat = item.Value;

            if (stat is NTStats.NTStatBool)
            {
                this.BoolStats.Add(name, ((NTStats.NTStatBool)stat).DefaultValue);
            }
            else if (stat is NTStats.NTStatFloat)
            {
                this.FloatStats.Add(name, ((NTStats.NTStatFloat)stat).DefaultStrength);
            }
        }
    }


    /// <summary>
    /// Returns the NTHuman instance associated with the given Character. If no NTHuman exists for that Character, returns null.
    /// </summary>
    public static NTHuman? getNTHumanFromCharacter(Character Human)
    {
        if (NTHumans.ContainsKey(Human))
        {
            return NTHumans[Human];
        }
        return null;
    }

    public static void RemoveNTHuman(NTHuman Human)
    {
        NTHumans.Remove(Human.Human);
    }

    #region Stats
    // ========== STATS    ==========

    public void UpdateStats(float deltaTime)
    {
        if (NTPerfCache.HasEventSubscribers(EventService, "Neurotrauma.HumanUpdate.UpdateStats"))
        {
            EventService.Call("Neurotrauma.HumanUpdate.UpdateStats", this, deltaTime);
            RefreshCycleStateAfterExternalCall();
        }

        foreach (var i in BoolStats)
        {
            string id = i.Key;
            bool val = i.Value;

            var stat = NTStats.StatRegistry[id];

            BoolStats[id] = ((NTStats.NTStatBool)stat).UpdateFunction?.Invoke(this, deltaTime) ?? val;
        }

        foreach (var i in FloatStats)
        {
            string id = i.Key;
            float val = i.Value;

            var stat = NTStats.StatRegistry[id];

            FloatStats[id] = ((NTStats.NTStatFloat)stat).UpdateFunction?.Invoke(this, deltaTime) ?? val;
        }
    }

    public bool GetBoolStat(string StatID)
    {
        if (BoolStats.ContainsKey(StatID))
        {
            return BoolStats[StatID];
        }

        HF.PrintError($"Trying to get an unknown bool stat : {StatID}. Target character : {this.Human.DisplayName}");

        return false;
    }

    public float GetFloatStat(string StatID)
    {
        if (FloatStats.ContainsKey(StatID))
        {
            return FloatStats[StatID];
        }

        HF.PrintError($"Trying to get an unknown double stat : {StatID}. Target character : {this.Human.DisplayName}");

        return 0;
    }

    public void SetBoolStat(string StatID, bool val)
    {
        if (BoolStats.ContainsKey(StatID))
        {
            BoolStats[StatID] = val;
            return;
        }

        HF.PrintError($"Trying to set an unknown bool stat : {StatID}. Target character : {this.Human.DisplayName}");
    }

    public void SetFloatStat(string StatID, float val)
    {
        if (FloatStats.ContainsKey(StatID))
        {
            FloatStats[StatID] = val;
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

    private uint cycleGen;
    private int snapAllSlotEpoch;
    private int snapAfflictionCount;
    private Affliction?[] globalSnap = Array.Empty<Affliction?>();
    private uint[] globalSnapGen = Array.Empty<uint>();
    private Affliction?[] limbSnap = Array.Empty<Affliction?>();
    private uint[] limbSnapGen = Array.Empty<uint>();
    private bool hasStandardLimbHealths;
    private bool limbsHaveStandardHealthIndices;
    private Limb[]? cachedLimbsRef;
    private Limb?[]? cachedLimbsByType;
    private bool hasMultipleLimbsOfSameType;
    private LimbType[]? limbHealthNormalizedTypes;
    private byte severedMask;
    private bool hasAnyResistanceAffliction;
    private bool isHumanSpecies;
    private bool hasStandardImmunities;
    private bool cycleHasApplyAfflictionHooks;
    private bool cycleHasReduceAfflictionPatch;
    private bool vitalityDirty;
    private int cycleDepth;
    private bool cycleManagedByHooks;
    private Character? prevActiveCycleCharacter;
    private NTHuman? prevActiveCycleHuman;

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

    internal void BeginUpdateCycle(bool managedByHooks = false)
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

        RefreshCycleState();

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

        return NTPerfCache.GetResistanceFast(charHealth, prefab, limbType);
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
        int allSlotId,
        AfflictionPrefab prefab,
        Affliction added,
        Limb? limb,
        bool hasResistanceEffects,
        int newAfflictionCount)
    {
        if (allSlotId >= globalSnapGen.Length)
        {
            EnsureSnapCapacity(allSlotId + 1);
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

        if (!hasAnyResistanceAffliction && hasResistanceEffects && added.Strength >= prefab.ActivationThreshold)
        {
            hasAnyResistanceAffliction = true;
        }

        snapAfflictionCount = newAfflictionCount;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void RefreshCycleStateAfterExternalCall()
    {
        if (cycleDepth > 0)
        {
            RefreshCycleState();
        }
    }

    private void RefreshCycleState()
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

        if (limbs != null)
        {
            bool rebuildLimbCache = !ReferenceEquals(cachedLimbsRef, limbs)
                || cachedLimbsByType == null
                || limbHealthNormalizedTypes == null
                || limbHealthNormalizedTypes.Length != lhCount;

            if (rebuildLimbCache)
            {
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
            }

            hasStandardLimbHealths = lhCount == 6 && limbsHaveStandardHealthIndices;
        }
        else
        {
            severedMask = 0;
            hasStandardLimbHealths = false;
        }

        CharacterParams? charParams = character.Params;
        CharacterParams.HealthParams? healthParams = charParams?.Health;
        isHumanSpecies = character.SpeciesName == CharacterPrefab.HumanSpeciesName;
        hasStandardImmunities = charParams != null
            && healthParams != null
            && !charParams.IsMachine
            && charHealth.DoesBleed
            && character.NeedsOxygen
            && !healthParams.StunImmunity
            && !healthParams.PoisonImmunity
            && (healthParams.ImmunityIdentifiers is ImmutableHashSet<Identifier> immSet
                ? immSet.Count == 0
                : healthParams.ImmunityIdentifiers is IReadOnlyCollection<Identifier> immColl
                    ? immColl.Count == 0
                    : !healthParams.ImmunityIdentifiers.Any());

        cycleHasApplyAfflictionHooks = NTPerfCache.HasApplyAfflictionHooks(EventService);
        cycleHasReduceAfflictionPatch = NTPerfCache.HasReduceAfflictionHooks(EventService);

        RefreshAfflictionSnapshot(charHealth);
    }

    internal void RefreshAfflictionSnapshot(CharacterHealth charHealth)
    {
        int requiredSlots = Math.Max(NTPerfCache.AllSlotCount, 256);
        if (globalSnapGen.Length < requiredSlots)
        {
            EnsureSnapCapacity(requiredSlots);
        }

        uint gen = cycleGen + 1;
        if (gen == 0)
        {
            Array.Clear(globalSnapGen, 0, globalSnapGen.Length);
            Array.Clear(limbSnapGen, 0, limbSnapGen.Length);
            gen = 1;
        }

        cycleGen = gen;
        snapAllSlotEpoch = NTPerfCache.AllSlotEpoch;
        hasAnyResistanceAffliction = false;

        var limbHealths = charHealth.limbHealths;
        bool standardLimbs = hasStandardLimbHealths && limbHealths.Count == 6;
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

            int slot = NTPerfCache.GetAllPrefabSlotId(prefab);
            if (slot >= gGen.Length)
            {
                EnsureSnapCapacity(slot + 1);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                lSnap = limbSnap;
                lGen = limbSnapGen;
            }

            CharacterHealth.LimbHealth? lh = kvp.Value;
            if (lh == null)
            {
                gSnap[slot] = aff;
                gGen[slot] = gen;
            }
            else
            {
                if (standardLimbs)
                {
                    int lhIdx = ReferenceEquals(lh, lh0) ? 0
                        : ReferenceEquals(lh, lh1) ? 1
                        : ReferenceEquals(lh, lh2) ? 2
                        : ReferenceEquals(lh, lh3) ? 3
                        : ReferenceEquals(lh, lh4) ? 4
                        : ReferenceEquals(lh, lh5) ? 5
                        : -1;

                    if (lhIdx >= 0)
                    {
                        int limbSlot = slot * 6 + lhIdx;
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

            if (!hasAnyResistanceAffliction
                && aff.Strength >= prefab.ActivationThreshold
                && NTPerfCache.PrefabCanGrantResistance(prefab))
            {
                hasAnyResistanceAffliction = true;
            }
        }

        snapAfflictionCount = charHealth.afflictions.Count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void EnsureSnapCapacity(int requiredSlots)
    {
        int newLen = globalSnapGen.Length == 0 ? 256 : globalSnapGen.Length;
        while (newLen < requiredSlots)
        {
            newLen *= 2;
        }

        Array.Resize(ref globalSnap, newLen);
        Array.Resize(ref globalSnapGen, newLen);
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

        if (NTPerfCache.HasEventSubscribers(EventService, "Neurotrauma.HumanUpdate.PreHook"))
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

    /// <summary>
    /// First calls "Neurotrauma.HumanUpdate.FetchAfflictions" event, then returns a list of every afflictions present on the character that have are defined by Neurotrauma or its addon combined with the Limb they are on. Non limb specific afflictions are associated with thei indicator limb. Constant afflictions are added at the end.
    /// </summary>
    /// <param name="priorities"></param>
    /// <returns></returns>
    public List<KeyValuePair<string, LimbType>> FetchAfflictions(List<AfflictionPriority> priorities)
    {
        if (NTPerfCache.HasEventSubscribers(EventService, "Neurotrauma.HumanUpdate.FetchAfflictions"))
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

    /// <summary>
    /// First calls UpdateSymptoms() then calls every NTAffliction Update function for every NTAffliction in the given list.
    /// </summary>
    /// <param name="AfflictionsList">The list of affliction IDs with their target LimbType</param>
    public void UpdateAfflictions(List<KeyValuePair<string, LimbType>> AfflictionsList, float deltaTime)
    {
        this.UpdateSymptoms();

        if (NTPerfCache.HasEventSubscribers(EventService, "Neurotrauma.HumanUpdate.UpdateAfflictions"))
        {
            EventService.Call("Neurotrauma.HumanUpdate.UpdateAfflictions", this, AfflictionsList, deltaTime);
            RefreshCycleStateAfterExternalCall();
        }

        // Contains the delayed update times for limbs
        Dictionary<string, int>? limbUpdateDelays = null;

        foreach (var kvp in AfflictionsList)
        {
            string affID = kvp.Key;
            LimbType limb = kvp.Value;

            var aff = Initialization.NTAfflLoader.Get(affID);

            if (aff == null)
            {
                HF.PrintError($"Error getting a NTAfflictionPrefab from the ID {affID} : The ID does not match any NTAfflictionPrefab!");
                continue;
            }

            if (aff.Delay != 0)
            {
                if (this.AffDelay.TryGetValue(affID, out var delay))
                {
                    if (delay != aff.Delay)
                    {
                        this.AffDelay[affID] = delay + 1;
                    }
                }
                else
                {
                    this.AffDelay.Add(affID, 1);
                    continue;
                }
            }

            // Should be updated ? Not present ? Set it as default value

            if (aff.DefaultStrength != 0)
            {
                if (aff.LimbSpecific)
                {
                    if (!this.HasAfflictionLimb(affID, limb))
                    {
                        this.SetAfflictionLimb(affID, limb, aff.DefaultStrength);
                    }
                }
                else
                {
                    if (!this.HasAffliction(affID))
                    {
                        this.SetAffliction(affID, aff.DefaultStrength);
                    }
                }
            }

            // Priority afflictions only run every N cycles, so they need N times the deltaTime.
            // Constant afflictions run every cycle, so they keep the plain deltaTime.
            // Why did cookie forgor?
            float affDeltaTime = deltaTime;

            if (!NTPerfCache.IsConstantAffliction(affID))
            {
                affDeltaTime = deltaTime
                    * NTHumanUpdate.GetUpdateInterval(aff.Priority)
                    / NTHumanUpdate.GetUpdateInterval(AfflictionPriority.HIGH);
            }

            if (aff.DelayLimbUpdates && aff.LimbSpecific)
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
            else
            {
                aff.Update(this, affID, limb, affDeltaTime);
            }

        }
    }

    public void PostHook(float deltaTime)
    {
        FlushVitalityIfDirty();

        if (NTPerfCache.HasEventSubscribers(EventService, "Neurotrauma.HumanUpdate.PostHook"))
        {
            EventService.Call("Neurotrauma.HumanUpdate.PostHook", this, deltaTime);
            RefreshCycleStateAfterExternalCall();
        }

        SetAffliction("slowdown", Math.Clamp(100*(1f - GetFloatStat("speedmultiplier")), 0, 100));

        if (this.Human != null && this.Human.IdFreed == false)
        {
            this.Human.SetStun((float)GetAfflictionStrength("stun"));

            FlushVitalityIfDirty();

            if (this.Human.Health < 0)
            {
                SetSymptomTrue("unconsciousness", 2);
                SetAffliction("unconsciousness", 100);
            }

            SetFloatStat("speedmultiplier", 1f);
            NTC.CharacterSpeedMultipliers.Remove(this);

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

        if (Affliction.LimbSpecific == false) Limb = LimbType.None;

        return this.Symptoms.HasSymptom(Affliction, Limb);

    }

    /// <summary>
    /// This counts down the duration of every symptoms and remove the ones where duration reaches 0.
    /// </summary>
    public void UpdateSymptoms()
    {
        if (NTPerfCache.HasEventSubscribers(EventService, "Neurotrauma.HumanUpdate.UpdateSymptoms"))
        {
            EventService.Call("Neurotrauma.HumanUpdate.UpdateSymptoms", this);
            RefreshCycleStateAfterExternalCall();
        }
        this.Symptoms.UpdateSymptoms();
    }


    // TODO: find a better name and maybe make a better system but this will have to do for now
    private class NTSymptomsStorage
    {
        private NTHuman Human;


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

            if (Aff.Real == false)
            {
                return;
            }

            if (Aff.LimbSpecific)
            {
                this.Human.SetAfflictionLimb(Aff.ID, limb, (float)Aff.MaxStrength);
            }
            else
            {
                this.Human.SetAffliction(Aff.ID, (float) Aff.MaxStrength);
            }

        }

        public void RemoveSymptom(NTAfflictionPrefab Aff, LimbType limb)
        {
            if (this.HasSymptom(Aff, limb))
            {
                Dictionary<String, NTSymptomData> l = this.getDictFromLimb(limb);

                l.Remove(Aff.ID);

                if (Aff.Real == false)
                {
                    return;
                }

                if (Aff.LimbSpecific)
                {
                    this.Human.SetAfflictionLimb(Aff.ID, limb, 0);
                }
                else
                {
                    this.Human.SetAffliction(Aff.ID, 0);
                }
            }

        }

        public bool HasSymptom(NTAfflictionPrefab Aff, LimbType limb)
        {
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
                    if (Limb.HasValue)
                    {
                        this.Human.SetAfflictionLimb(affliction.ID, Limb.Value, 0);
                    }
                    else
                    {
                        this.Human.SetAffliction(affliction.ID, 0);
                    }
                }

                // because bread removes better than key
                Afflictions.Remove(key);
            }

            expiredSymptoms.Clear();
        }

        public void UpdateSymptoms()
        {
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
            if (!HasTag(Prefix, TagID)) return;
            Tags.Remove(Prefix + "_" + TagID);
        }

        public bool HasTag(string Prefix, string TagID)
        {
            return Tags.ContainsKey(Prefix + "_" + TagID);
        }

        public float GetTag(string Prefix, string TagID)
        {
            if (!HasTag(Prefix, TagID)) return 1;
            return Tags[Prefix + "_" + TagID];
        }
    }

    #endregion

}