using System.Diagnostics.CodeAnalysis;

namespace Neurotrauma;

internal static class NTPerfCache
{
    internal const ulong SeenGenStep = 1UL << 8;
    internal const ulong SeenGenMask = ~0xFFUL;
    internal const ulong SeenAnyBit = 1UL << 6;

    internal readonly struct SlotEntry
    {
        public readonly string Id;
        public readonly NTAfflictions.NTAfflictionPrefab Prefab;
        public readonly AfflictionPrefab? XmlPrefab;
        public readonly Identifier Identifier;
        public readonly LimbType IndicatorLimb;
        public readonly LimbType NormalizedIndicatorLimb;
        public readonly bool IsConst;

        public SlotEntry(
            string id,
            NTAfflictions.NTAfflictionPrefab prefab,
            AfflictionPrefab? xmlPrefab,
            Identifier identifier,
            LimbType indicatorLimb,
            LimbType normalizedIndicatorLimb,
            bool isConst)
        {
            Id = id;
            Prefab = prefab;
            XmlPrefab = xmlPrefab;
            Identifier = identifier;
            IndicatorLimb = indicatorLimb;
            NormalizedIndicatorLimb = normalizedIndicatorLimb;
            IsConst = isConst;
        }
    }

    internal readonly struct ConstantEntry
    {
        public readonly string Id;
        public readonly NTAfflictions.NTAfflictionPrefab Prefab;
        public readonly int SlotId;
        public readonly LimbType IndicatorLimb;
        public readonly bool LimbSpecific;
        public readonly bool HasXmlPrefab;

        public ConstantEntry(
            string id,
            NTAfflictions.NTAfflictionPrefab prefab,
            int slotId,
            LimbType indicatorLimb,
            bool limbSpecific,
            bool hasXmlPrefab)
        {
            Id = id;
            Prefab = prefab;
            SlotId = slotId;
            IndicatorLimb = indicatorLimb;
            LimbSpecific = limbSpecific;
            HasXmlPrefab = hasXmlPrefab;
        }
    }

    private static readonly Dictionary<string, Identifier> identifierCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, AfflictionPrefab> afflictionPrefabCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<AfflictionPrefab, bool> prefabAffectsVitality = new(ReferenceEqualityComparer.Instance);
    private static readonly HashSet<string> vitalityAfflictionIds = new(StringComparer.OrdinalIgnoreCase);
    private static int vitalityListVersion;
    private static int vitalityListSyncedVersion = -1;
    private static int vitalityListSyncedCount = -1;

    [ThreadStatic]
    private static ulong[]? fetchSeenMarks;

    [ThreadStatic]
    private static ulong fetchSeenGeneration;

    internal static void NotifyVitalityAfflictionsChanged()
    {
        vitalityListVersion++;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool AffectsVitality(AfflictionPrefab prefab, string? id = null)
    {
        var vitalityList = NTC.AfflictionsAffectingVitality;
        if (vitalityListSyncedVersion != vitalityListVersion || vitalityListSyncedCount != vitalityList.Count)
        {
            RebuildVitalityCache(vitalityList);
        }

        if (prefabAffectsVitality.TryGetValue(prefab, out bool cached))
        {
            return cached;
        }

        return ComputeAffectsVitalitySlow(prefab, id);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RebuildVitalityCache(List<string> vitalityList)
    {
        vitalityAfflictionIds.Clear();
        for (int i = 0; i < vitalityList.Count; i++)
        {
            string entry = vitalityList[i];
            if (!string.IsNullOrEmpty(entry))
            {
                vitalityAfflictionIds.Add(entry);
            }
        }

        prefabAffectsVitality.Clear();
        vitalityListSyncedVersion = vitalityListVersion;
        vitalityListSyncedCount = vitalityList.Count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ComputeAffectsVitalitySlow(AfflictionPrefab prefab, string? id)
    {
        if (prefab.AfflictionType == AfflictionPrefab.ParalysisType)
        {
            prefabAffectsVitality[prefab] = true;
            return true;
        }

        string prefabId = prefab.Identifier.Value;
        if ((!string.IsNullOrEmpty(prefabId) && vitalityAfflictionIds.Contains(prefabId))
            || (!string.IsNullOrEmpty(id) && vitalityAfflictionIds.Contains(id)))
        {
            prefabAffectsVitality[prefab] = true;
            return true;
        }

        List<AfflictionPrefab.Effect>? effects = prefab.effects;
        if (effects == null)
        {
            return true;
        }

        int count = effects.Count;
        if (count == 0)
        {
            ContentXElement? config = prefab.configElement;
            if (config == null)
            {
                return true;
            }

            foreach (ContentXElement child in config.Elements())
            {
                if (string.Equals(child.Name.LocalName, "effect", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            prefabAffectsVitality[prefab] = false;
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            AfflictionPrefab.Effect effect = effects[i];
            if (effect.MinVitalityDecrease != 0f || effect.MaxVitalityDecrease != 0f)
            {
                prefabAffectsVitality[prefab] = true;
                return true;
            }
        }

        prefabAffectsVitality[prefab] = false;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Affliction? GetAfflictionFast(CharacterHealth charHealth, Identifier identifier)
    {
        if (identifier.IsEmpty)
        {
            return null;
        }

        foreach (KeyValuePair<Affliction, CharacterHealth.LimbHealth> kvp in charHealth.afflictions)
        {
            if (kvp.Key.Prefab.Identifier == identifier)
            {
                return kvp.Key;
            }
        }

        return null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Affliction? GetAfflictionOnLimbFast(CharacterHealth charHealth, Identifier identifier, Limb limb)
    {
        if (identifier.IsEmpty)
        {
            return null;
        }

        var limbHealths = charHealth.limbHealths;
        int healthIndex = limb.HealthIndex;
        if ((uint)healthIndex >= (uint)limbHealths.Count)
        {
            return charHealth.GetAffliction(identifier, limb);
        }

        CharacterHealth.LimbHealth targetLimbHealth = limbHealths[healthIndex];
        foreach (KeyValuePair<Affliction, CharacterHealth.LimbHealth> kvp in charHealth.afflictions)
        {
            if (ReferenceEquals(kvp.Value, targetLimbHealth) && kvp.Key.Prefab.Identifier == identifier)
            {
                return kvp.Key;
            }
        }

        return null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Affliction? GetAfflictionByPrefabFast(CharacterHealth charHealth, AfflictionPrefab prefab)
    {
        foreach (KeyValuePair<Affliction, CharacterHealth.LimbHealth> kvp in charHealth.afflictions)
        {
            if (kvp.Value == null && ReferenceEquals(kvp.Key.Prefab, prefab))
            {
                return kvp.Key;
            }
        }

        return null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Affliction? GetAfflictionOnLimbByPrefabFast(CharacterHealth charHealth, AfflictionPrefab prefab, Limb limb)
    {
        var limbHealths = charHealth.limbHealths;
        int healthIndex = limb.HealthIndex;
        if ((uint)healthIndex >= (uint)limbHealths.Count)
        {
            return null;
        }

        CharacterHealth.LimbHealth targetLimbHealth = limbHealths[healthIndex];
        foreach (KeyValuePair<Affliction, CharacterHealth.LimbHealth> kvp in charHealth.afflictions)
        {
            if (ReferenceEquals(kvp.Value, targetLimbHealth) && ReferenceEquals(kvp.Key.Prefab, prefab))
            {
                return kvp.Key;
            }
        }

        return null;
    }

    internal static float GetResistanceFast(CharacterHealth charHealth, AfflictionPrefab prefab, LimbType limbType)
    {
        float resistance = 0f;
        Identifier targetId = prefab.Identifier;
        Identifier targetType = prefab.AfflictionType;

        foreach (KeyValuePair<Affliction, CharacterHealth.LimbHealth> kvp in charHealth.afflictions)
        {
            Affliction aff = kvp.Key;
            if (aff.Strength < aff.Prefab.ActivationThreshold)
            {
                continue;
            }

            AfflictionPrefab.Effect? effect = aff.GetActiveEffect();
            if (effect == null)
            {
                continue;
            }

            ImmutableArray<Identifier> resistanceFor = effect.ResistanceFor;
            if (resistanceFor.IsDefaultOrEmpty)
            {
                continue;
            }

            bool matches = false;
            for (int i = 0; i < resistanceFor.Length; i++)
            {
                Identifier rId = resistanceFor[i];
                if (rId == targetId || rId == targetType)
                {
                    matches = true;
                    break;
                }
            }

            if (!matches)
            {
                continue;
            }

            if (limbType != LimbType.None)
            {
                ImmutableArray<LimbType> resistanceLimbs = effect.ResistanceLimbs;
                if (!resistanceLimbs.IsDefaultOrEmpty)
                {
                    bool limbMatch = false;
                    for (int i = 0; i < resistanceLimbs.Length; i++)
                    {
                        if (resistanceLimbs[i] == limbType)
                        {
                            limbMatch = true;
                            break;
                        }
                    }

                    if (!limbMatch)
                    {
                        continue;
                    }
                }
            }

            resistance += MathHelper.Lerp(effect.MinResistance, effect.MaxResistance, effect.GetStrengthFactor(aff));
        }

        float abilityResistance = charHealth.Character.GetAbilityResistance(prefab);
        return 1f - (1f - resistance) * abilityResistance;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Identifier GetIdentifier(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return Identifier.Empty;
        }

        if (identifierCache.TryGetValue(id, out Identifier cached))
        {
            return cached;
        }

        Identifier created = id.ToIdentifier();
        _ = created.HashCode;
        identifierCache[id] = created;
        return created;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static AfflictionPrefab? GetAfflictionPrefab(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        if (afflictionPrefabCache.TryGetValue(id, out AfflictionPrefab? cached))
        {
            return cached;
        }

        if (AfflictionPrefab.Prefabs.TryGet(GetIdentifier(id), out AfflictionPrefab? prefab) && prefab != null)
        {
            afflictionPrefabCache[id] = prefab;
            return prefab;
        }

        return null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static LimbType NormalizeLimbTypeFast(LimbType limb) => limb switch
    {
        LimbType.LeftHand or LimbType.LeftForearm => LimbType.LeftArm,
        LimbType.RightHand or LimbType.RightForearm => LimbType.RightArm,
        LimbType.LeftFoot or LimbType.LeftThigh => LimbType.LeftLeg,
        LimbType.RightFoot or LimbType.RightThigh => LimbType.RightLeg,
        LimbType.Waist => LimbType.Torso,
        _ => limb
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int LimbTypeToIndex(LimbType limb) => limb switch
    {
        LimbType.Head => 0,
        LimbType.Torso => 1,
        LimbType.LeftArm => 2,
        LimbType.RightArm => 3,
        LimbType.LeftLeg => 4,
        LimbType.RightLeg => 5,
        _ => -1
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static LimbType IndexToLimbType(int index) => index switch
    {
        0 => LimbType.Head,
        1 => LimbType.Torso,
        2 => LimbType.LeftArm,
        3 => LimbType.RightArm,
        4 => LimbType.LeftLeg,
        5 => LimbType.RightLeg,
        _ => LimbType.None
    };

    internal static ulong[] AcquireFetchSeenMarks(int slotCount, out ulong generation)
    {
        ulong[]? marks = fetchSeenMarks;
        if (marks == null || marks.Length < slotCount)
        {
            int newLen = Math.Max(slotCount, 256);
            marks = new ulong[newLen];
            fetchSeenMarks = marks;
            fetchSeenGeneration = SeenGenStep;
            generation = SeenGenStep;
            return marks;
        }

        ulong gen = fetchSeenGeneration + SeenGenStep;
        if (gen == 0)
        {
            Array.Clear(marks, 0, marks.Length);
            gen = SeenGenStep;
        }

        fetchSeenGeneration = gen;
        generation = gen;
        return marks;
    }

    internal static void InvalidateAfflictionCache()
    {
        afflictionPrefabCache.Clear();
        prefabAffectsVitality.Clear();
        vitalityListVersion++;
        NTAfflictionIndex.Invalidate();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void EnsureAfflictionIndexFresh()
    {
        NTAfflictionIndex.EnsureFresh();
    }

    internal static int SlotCount
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => NTAfflictionIndex.SlotCount;
    }

    internal static int ConstantSlotEstimate
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => NTAfflictionIndex.ConstantSlotEstimate;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static SlotEntry[] GetSlots() => NTAfflictionIndex.Slots;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ConstantEntry[] GetConstantEntries() => NTAfflictionIndex.Constants;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetNTAffliction(
        AfflictionPrefab xmlPrefab,
        [NotNullWhen(true)] out NTAfflictions.NTAfflictionPrefab? ntPrefab)
    {
        NTAfflictionIndex.EnsureFresh();
        return NTAfflictionIndex.TryGetUnchecked(xmlPrefab, out ntPrefab);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetNTAfflictionUnchecked(
        AfflictionPrefab xmlPrefab,
        [NotNullWhen(true)] out NTAfflictions.NTAfflictionPrefab? ntPrefab)
    {
        return NTAfflictionIndex.TryGetUnchecked(xmlPrefab, out ntPrefab);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryResolveConstantIndicatorLimb(int constantIndex, out LimbType indicatorLimb)
    {
        return NTAfflictionIndex.TryResolveConstantIndicatorLimb(constantIndex, out indicatorLimb);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsConstantAffliction(string id)
    {
        NTAfflictionIndex.EnsureFresh();
        return NTAfflictionIndex.IsConstantUnchecked(id);
    }

    internal static class NTAfflictionIndex
    {
        private static int cacheVersion = 1;
        private static int builtVersion;
        private static int builtRegistryCount = -1;
        private static int builtConstCount = -1;

        private static readonly Dictionary<AfflictionPrefab, NTAfflictions.NTAfflictionPrefab?> prefabToNT =
            new(ReferenceEqualityComparer.Instance);
        private static readonly HashSet<string> constantIds = new(StringComparer.Ordinal);

        internal static SlotEntry[] Slots = Array.Empty<SlotEntry>();
        internal static ConstantEntry[] Constants = Array.Empty<ConstantEntry>();
        internal static int SlotCount;
        internal static int ConstantSlotEstimate;

        internal static void Invalidate()
        {
            cacheVersion++;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void EnsureFresh()
        {
            if (builtVersion == cacheVersion
                && builtRegistryCount == NTAfflictions.NTAfflictionsPrefabRegistry.Count
                && builtConstCount == NTAfflictions.ConstantAfflicitonPrefabs.Count)
            {
                return;
            }

            Rebuild();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool TryGetUnchecked(
            AfflictionPrefab xmlPrefab,
            [NotNullWhen(true)] out NTAfflictions.NTAfflictionPrefab? ntPrefab)
        {
            if (prefabToNT.TryGetValue(xmlPrefab, out ntPrefab))
            {
                return ntPrefab != null;
            }

            return TryGetSlow(xmlPrefab, out ntPrefab);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryGetSlow(
            AfflictionPrefab xmlPrefab,
            [NotNullWhen(true)] out NTAfflictions.NTAfflictionPrefab? ntPrefab)
        {
            string id = xmlPrefab.Identifier.Value;
            if (NTAfflictions.NTAfflictionsPrefabRegistry.TryGetValue(id, out ntPrefab))
            {
                prefabToNT[xmlPrefab] = ntPrefab;
                return true;
            }

            prefabToNT[xmlPrefab] = null;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsConstantUnchecked(string id)
        {
            return constantIds.Contains(id);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool TryResolveConstantIndicatorLimb(int constantIndex, out LimbType indicatorLimb)
        {
            ref ConstantEntry entry = ref Constants[constantIndex];
            AfflictionPrefab? xmlPrefab = GetAfflictionPrefab(entry.Id);
            if (xmlPrefab == null)
            {
                indicatorLimb = LimbType.None;
                return false;
            }

            indicatorLimb = xmlPrefab.IndicatorLimb;
            entry = new ConstantEntry(
                entry.Id,
                entry.Prefab,
                entry.SlotId,
                indicatorLimb,
                entry.LimbSpecific,
                hasXmlPrefab: true);

            if ((uint)entry.SlotId < (uint)Slots.Length)
            {
                ref SlotEntry slot = ref Slots[entry.SlotId];
                slot = new SlotEntry(
                    slot.Id,
                    slot.Prefab,
                    xmlPrefab,
                    slot.Identifier,
                    indicatorLimb,
                    NormalizeLimbTypeFast(indicatorLimb),
                    slot.IsConst);

                if (string.Equals(xmlPrefab.Identifier.Value, slot.Id, StringComparison.Ordinal))
                {
                    prefabToNT[xmlPrefab] = slot.Prefab;
                }
            }

            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Rebuild()
        {
            var registry = NTAfflictions.NTAfflictionsPrefabRegistry;
            var constList = NTAfflictions.ConstantAfflicitonPrefabs;

            constantIds.Clear();
            for (int i = 0; i < constList.Count; i++)
            {
                constantIds.Add(constList[i]);
            }

            prefabToNT.Clear();

            int count = registry.Count;
            var slots = count > 0 ? new SlotEntry[count] : Array.Empty<SlotEntry>();
            int nextSlot = 0;

            foreach (var kvp in registry)
            {
                string id = kvp.Key;
                NTAfflictions.NTAfflictionPrefab ntPrefab = kvp.Value;
                ntPrefab.SlotId = nextSlot;

                Identifier identifier = GetIdentifier(id);
                AfflictionPrefab? xmlPrefab = GetAfflictionPrefab(id);
                LimbType indicatorLimb = xmlPrefab != null ? xmlPrefab.IndicatorLimb : LimbType.None;
                LimbType normalizedIndicatorLimb = NormalizeLimbTypeFast(indicatorLimb);
                bool isConst = constantIds.Contains(id);

                slots[nextSlot] = new SlotEntry(
                    id,
                    ntPrefab,
                    xmlPrefab,
                    identifier,
                    indicatorLimb,
                    normalizedIndicatorLimb,
                    isConst);

                if (xmlPrefab != null && string.Equals(xmlPrefab.Identifier.Value, id, StringComparison.Ordinal))
                {
                    prefabToNT[xmlPrefab] = ntPrefab;
                }

                nextSlot++;
            }

            Slots = slots;
            SlotCount = nextSlot;

            var constEntries = new List<ConstantEntry>(constList.Count);
            int estimate = 0;
            int limbCount = HF.LimbsToCheck.Count;

            for (int i = 0; i < constList.Count; i++)
            {
                string affId = constList[i];
                if (!registry.TryGetValue(affId, out NTAfflictions.NTAfflictionPrefab? ntPrefab))
                {
                    continue;
                }

                int slotId = ntPrefab.SlotId;
                ref readonly SlotEntry slot = ref slots[slotId];
                bool hasXml = slot.XmlPrefab != null;

                constEntries.Add(new ConstantEntry(
                    affId,
                    ntPrefab,
                    slotId,
                    slot.IndicatorLimb,
                    ntPrefab.LimbSpecific,
                    hasXml));

                estimate += ntPrefab.LimbSpecific ? limbCount : 1;
            }

            Constants = constEntries.Count > 0 ? constEntries.ToArray() : Array.Empty<ConstantEntry>();
            ConstantSlotEstimate = estimate;

            builtVersion = cacheVersion;
            builtRegistryCount = registry.Count;
            builtConstCount = constList.Count;
        }
    }
}
