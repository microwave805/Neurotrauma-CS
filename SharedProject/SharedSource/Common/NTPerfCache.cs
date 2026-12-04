using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Barotrauma.LuaCs.Events;

namespace Neurotrauma;

internal static class NTPerfCache
{
    [Flags]
    internal enum CycleHookFlags : ushort
    {
        None = 0,
        PreHook = 1 << 0,
        UpdateStats = 1 << 1,
        FetchAfflictions = 1 << 2,
        UpdateAfflictions = 1 << 3,
        UpdateSymptoms = 1 << 4,
        PostHook = 1 << 5,
        ApplyAffliction = 1 << 6,
        ReduceAffliction = 1 << 7,
        RecalculateVitality = 1 << 8,
        All = 0x1FF
    }

    [Flags]
    internal enum HotGroupBits : uint
    {
        None = 0,
        StatsBasic = 1u << 0,
        BloodPressureInputs = 1u << 1,
        IncreasedHeartrateInputs = 1u << 2,
        NeurotraumaInputs = 1u << 3,
        BurnInputs = 1u << 4,
        GiveInAndStunInputs = 1u << 5,
        OrganDamageAny = 1u << 6,
        HypoxemiaInputs = 1u << 7,
        WheelchairOrProne = 1u << 8
    }

    internal const ulong SeenGenStep = 1UL << 8;
    internal const ulong SeenGenMask = ~0xFFUL;
    internal const ulong SeenAnyBit = 1UL << 6;

    internal sealed class AfflictionPrefabInfo
    {
        public readonly AfflictionPrefab Prefab;
        public readonly int AllSlotId;
        public readonly int LimbSlotId;
        public readonly uint HotGroupBits;
        public readonly string IdString;
        public readonly LimbType NormalizedIndicatorLimb;
        public int EffectsCount;
        public bool CanGrantResistance;
        public bool CanDecreaseOrParalyzeVitality;
        public bool CanGrantAbilityFlags;
        public NTAfflictions.NTAfflictionPrefab? NtPrefab;
        public int NtIndexEpoch;
        public int NtSlotId;
        public int ConstIndex;
        public bool IsConst;

        public AfflictionPrefabInfo(
            AfflictionPrefab prefab,
            int allSlotId,
            int limbSlotId,
            uint hotGroupBits,
            int effectsCount,
            bool canGrantResistance,
            bool canDecreaseOrParalyzeVitality,
            bool canGrantAbilityFlags)
        {
            Prefab = prefab;
            AllSlotId = allSlotId;
            LimbSlotId = limbSlotId;
            HotGroupBits = hotGroupBits;
            IdString = prefab.Identifier.Value;
            NormalizedIndicatorLimb = NormalizeLimbTypeFast(prefab.IndicatorLimb);
            EffectsCount = effectsCount;
            CanGrantResistance = canGrantResistance;
            CanDecreaseOrParalyzeVitality = canDecreaseOrParalyzeVitality;
            CanGrantAbilityFlags = canGrantAbilityFlags;
            NtIndexEpoch = -1;
            NtSlotId = -1;
            ConstIndex = -1;
        }
    }

    internal readonly struct StringAfflictionEntry
    {
        public readonly Identifier Identifier;
        public readonly AfflictionPrefab? Prefab;
        public readonly Func<AfflictionPrefab, float, Affliction>? CustomCtorFactory;
        public readonly int[]? TypeMatchAllSlotIds;
        public readonly int[]? TypeMatchLimbSlotIds;
        public readonly int AllSlotId;
        public readonly int LimbSlotId;
        public readonly uint HotGroupBits;
        public readonly int EffectsCount;
        public readonly float MaxStrength;
        public readonly bool AffectsVitality;
        public readonly bool CanDecreaseOrParalyzeVitality;
        public readonly bool CanGrantAbilityFlags;
        public readonly bool HasResistanceEffects;
        public readonly bool TargetsHuman;
        public readonly bool CanFastWrite;
        public readonly bool UsesStandardAfflictionCtor;
        public readonly bool IsStunType;
        public readonly bool IsUltraFastSimpleGlobal;
        public readonly bool IsUltraFastSimpleLimb;

        public StringAfflictionEntry(
            Identifier identifier,
            AfflictionPrefab? prefab,
            Func<AfflictionPrefab, float, Affliction>? customCtorFactory,
            int[]? typeMatchAllSlotIds,
            int[]? typeMatchLimbSlotIds,
            int allSlotId,
            int limbSlotId,
            uint hotGroupBits,
            int effectsCount,
            float maxStrength,
            bool affectsVitality,
            bool canDecreaseOrParalyzeVitality,
            bool canGrantAbilityFlags,
            bool hasResistanceEffects,
            bool targetsHuman,
            bool canFastWrite,
            bool usesStandardAfflictionCtor,
            bool isStunType,
            bool isUltraFastSimpleGlobal,
            bool isUltraFastSimpleLimb)
        {
            Identifier = identifier;
            Prefab = prefab;
            CustomCtorFactory = customCtorFactory;
            TypeMatchAllSlotIds = typeMatchAllSlotIds;
            TypeMatchLimbSlotIds = typeMatchLimbSlotIds;
            AllSlotId = allSlotId;
            LimbSlotId = limbSlotId;
            HotGroupBits = hotGroupBits;
            EffectsCount = effectsCount;
            MaxStrength = maxStrength;
            AffectsVitality = affectsVitality;
            CanDecreaseOrParalyzeVitality = canDecreaseOrParalyzeVitality;
            CanGrantAbilityFlags = canGrantAbilityFlags;
            HasResistanceEffects = hasResistanceEffects;
            TargetsHuman = targetsHuman;
            CanFastWrite = canFastWrite;
            UsesStandardAfflictionCtor = usesStandardAfflictionCtor;
            IsStunType = isStunType;
            IsUltraFastSimpleGlobal = isUltraFastSimpleGlobal;
            IsUltraFastSimpleLimb = isUltraFastSimpleLimb;
        }
    }

    internal readonly struct SlotEntry
    {
        public readonly string Id;
        public readonly NTAfflictions.NTAfflictionPrefab Prefab;
        public readonly AfflictionPrefab? XmlPrefab;
        public readonly Identifier Identifier;
        public readonly LimbType IndicatorLimb;
        public readonly LimbType NormalizedIndicatorLimb;
        public readonly bool IsConst;
        public readonly int ConstIndex;

        public SlotEntry(
            string id,
            NTAfflictions.NTAfflictionPrefab prefab,
            AfflictionPrefab? xmlPrefab,
            Identifier identifier,
            LimbType indicatorLimb,
            LimbType normalizedIndicatorLimb,
            bool isConst,
            int constIndex = -1)
        {
            Id = id;
            Prefab = prefab;
            XmlPrefab = xmlPrefab;
            Identifier = identifier;
            IndicatorLimb = indicatorLimb;
            NormalizedIndicatorLimb = normalizedIndicatorLimb;
            IsConst = isConst;
            ConstIndex = constIndex;
        }
    }

    internal readonly struct ConstantEntry
    {
        public readonly string Id;
        public readonly NTAfflictions.NTAfflictionPrefab Prefab;
        public readonly int SlotId;
        public readonly int ConstIndex;
        public readonly LimbType IndicatorLimb;
        public readonly bool LimbSpecific;
        public readonly bool HasXmlPrefab;
        public readonly bool IsDefaultBurnManager;
        public readonly byte BuiltinConstKind;

        public ConstantEntry(
            string id,
            NTAfflictions.NTAfflictionPrefab prefab,
            int slotId,
            int constIndex,
            LimbType indicatorLimb,
            bool limbSpecific,
            bool hasXmlPrefab,
            bool isDefaultBurnManager,
            byte builtinConstKind = 0)
        {
            Id = id;
            Prefab = prefab;
            SlotId = slotId;
            ConstIndex = constIndex;
            IndicatorLimb = indicatorLimb;
            LimbSpecific = limbSpecific;
            HasXmlPrefab = hasXmlPrefab;
            IsDefaultBurnManager = isDefaultBurnManager;
            BuiltinConstKind = builtinConstKind;
        }
    }

    private static readonly Dictionary<string, Identifier> identifierCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, AfflictionPrefab> afflictionPrefabCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, StringAfflictionEntry> stringAfflictionCache = new(StringComparer.Ordinal);
    private static StringAfflictionEntry[] entriesByAllSlot = Array.Empty<StringAfflictionEntry>();
    private static readonly Dictionary<AfflictionPrefab, AfflictionPrefabInfo> prefabInfoMap = new(ReferenceEqualityComparer.Instance);
    private static readonly Dictionary<AfflictionPrefab, (bool Value, int EffectsCount)> prefabAffectsVitality = new(ReferenceEqualityComparer.Instance);
    private static readonly Dictionary<ConstructorInfo, Func<AfflictionPrefab, float, Affliction>?> customCtorFactories = new();
    private static readonly Dictionary<Identifier, int[]> typeMatchSlotsByType = new();
    private static readonly HashSet<string> vitalityAfflictionIds = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Func<Dictionary<Affliction, CharacterHealth.LimbHealth>, int>? afflictionsDictVersionGetter =
        BuildDictIntFieldGetter<Affliction, CharacterHealth.LimbHealth>("_version");
    private static readonly Func<Dictionary<Affliction, CharacterHealth.LimbHealth>, int>? afflictionsDictFreeCountGetter =
        BuildDictIntFieldGetter<Affliction, CharacterHealth.LimbHealth>("_freeCount");
    private static readonly Func<Dictionary<string, int>, int>? stringIntDictVersionGetter =
        BuildDictIntFieldGetter<string, int>("_version");
    private static readonly Func<List<KeyValuePair<string, LimbType>>, int>? kvpListVersionGetter =
        BuildListIntFieldGetter<KeyValuePair<string, LimbType>>("_version");
    private static int allSlotCount;
    private static int limbSlotCount;
    private static int[] allSlotToLimbSlot = Array.Empty<int>();
    private static int allSlotEpoch = 1;
    private static AfflictionPrefab? sentinelEffectsPrefab;
    private static int syncedSentinelEffectsCount = -1;
    private static bool typeMatchIndexBuilt;
    private static int syncedPrefabsCount = -1;
    private static int vitalityListVersion;
    private static int vitalityListSyncedVersion = -1;
    private static int vitalityListSyncedCount = -1;

    internal static CycleHookFlags WaveHookFlags;
    internal static bool UseWaveHookFlags;
    internal static bool AllBuiltinConstantsDefault;
    private static bool waveHookFlagsValid;

    internal static Func<Dictionary<TKey, TValue>, int>? BuildDictIntFieldGetter<TKey, TValue>(string fieldName)
        where TKey : notnull
    {
        try
        {
            Type dictType = typeof(Dictionary<TKey, TValue>);
            FieldInfo? field = dictType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null || field.FieldType != typeof(int))
            {
                return null;
            }

            ParameterExpression dictParam = Expression.Parameter(dictType, "dict");
            return Expression.Lambda<Func<Dictionary<TKey, TValue>, int>>(
                Expression.Field(dictParam, field),
                dictParam).Compile();
        }
        catch
        {
            return null;
        }
    }

    private static Func<List<T>, int>? BuildListIntFieldGetter<T>(string fieldName)
    {
        try
        {
            Type listType = typeof(List<T>);
            FieldInfo? field = listType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null || field.FieldType != typeof(int))
            {
                return null;
            }

            ParameterExpression listParam = Expression.Parameter(listType, "list");
            return Expression.Lambda<Func<List<T>, int>>(
                Expression.Field(listParam, field),
                listParam).Compile();
        }
        catch
        {
            return null;
        }
    }

    internal static bool HasKvpListVersionGetter
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => kvpListVersionGetter != null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int GetKvpListVersion(List<KeyValuePair<string, LimbType>> list)
    {
        return kvpListVersionGetter != null ? kvpListVersionGetter(list) : -1;
    }

    internal static bool HasAfflictionsDictVersionGetter
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => afflictionsDictVersionGetter != null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int GetAfflictionsDictVersion(Dictionary<Affliction, CharacterHealth.LimbHealth> dict)
    {
        return afflictionsDictVersionGetter != null ? afflictionsDictVersionGetter(dict) : -1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int GetAfflictionsDictFreeCount(Dictionary<Affliction, CharacterHealth.LimbHealth> dict)
    {
        return afflictionsDictFreeCountGetter != null ? afflictionsDictFreeCountGetter(dict) : -1;
    }

    internal static bool HasStringIntDictVersionGetter
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => stringIntDictVersionGetter != null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int GetStringIntDictVersion(Dictionary<string, int> dict)
    {
        return stringIntDictVersionGetter != null ? stringIntDictVersionGetter(dict) : -1;
    }

    [ThreadStatic]
    private static ulong[]? fetchSeenMarks;

    [ThreadStatic]
    private static ulong fetchSeenGeneration;

    internal static int AllSlotCount
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => allSlotCount;
    }

    internal static int LimbSlotCount
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => limbSlotCount;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int GetLimbSlotId(int allSlotId)
    {
        int[] map = allSlotToLimbSlot;
        return (uint)allSlotId < (uint)map.Length ? map[allSlotId] : -1;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void StoreLimbSlotMapping(int allSlotId, int limbSlotId)
    {
        if (allSlotId >= allSlotToLimbSlot.Length)
        {
            int newLen = allSlotToLimbSlot.Length == 0 ? 256 : allSlotToLimbSlot.Length;
            while (newLen <= allSlotId)
            {
                newLen *= 2;
            }
            int oldLen = allSlotToLimbSlot.Length;
            Array.Resize(ref allSlotToLimbSlot, newLen);
            Array.Fill(allSlotToLimbSlot, -1, oldLen, newLen - oldLen);
        }

        allSlotToLimbSlot[allSlotId] = limbSlotId;
    }

    internal static int AllSlotEpoch
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => allSlotEpoch;
    }

    internal static int EntriesByAllSlotLength
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => entriesByAllSlot.Length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ref readonly StringAfflictionEntry GetEntryRefOrNullBySlot(int allSlotId)
    {
        StringAfflictionEntry[] table = entriesByAllSlot;
        if ((uint)allSlotId < (uint)table.Length)
        {
            ref readonly StringAfflictionEntry entry = ref table[allSlotId];
            AfflictionPrefab? p = entry.Prefab;
            if (p != null && (p.effects?.Count ?? -1) == entry.EffectsCount)
            {
                return ref entry;
            }
        }

        return ref Unsafe.NullRef<StringAfflictionEntry>();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void StoreEntryBySlot(int allSlotId, in StringAfflictionEntry entry)
    {
        if (allSlotId < 0)
        {
            return;
        }

        if (allSlotId >= entriesByAllSlot.Length)
        {
            int newLen = entriesByAllSlot.Length == 0 ? 256 : entriesByAllSlot.Length;
            while (newLen <= allSlotId)
            {
                newLen *= 2;
            }
            Array.Resize(ref entriesByAllSlot, newLen);
        }

        entriesByAllSlot[allSlotId] = entry;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    internal static void EnsureCachesFreshForCycle()
    {
        AfflictionPrefab? sentinel = sentinelEffectsPrefab;
        if (sentinel != null && (sentinel.effects?.Count ?? -1) != syncedSentinelEffectsCount)
        {
            OnSentinelEffectsCountChanged(sentinel);
        }

        EnsureVitalityCacheFresh();
        WellKnownSlots.EnsureFresh();
        WellKnownSymptoms.EnsureFresh();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void OnSentinelEffectsCountChanged(AfflictionPrefab sentinel)
    {
        syncedSentinelEffectsCount = sentinel.effects?.Count ?? -1;
        prefabAffectsVitality.Clear();
        stringAfflictionCache.Clear();
        if (entriesByAllSlot.Length > 0)
        {
            Array.Clear(entriesByAllSlot, 0, entriesByAllSlot.Length);
        }
        allSlotEpoch++;
        WellKnownSlots.Invalidate();
    }

    internal static void RefreshAllBuiltinConstantsDefault()
    {
        NTAfflictionIndex.EnsureFresh();
        ConstantEntry[] constants = NTAfflictionIndex.Constants;
        if (constants.Length != 16 || NTAfflictionIndex.HasDuplicateConstant)
        {
            AllBuiltinConstantsDefault = false;
            return;
        }

        for (int i = 0; i < 16; i++)
        {
            ref readonly ConstantEntry c = ref constants[i];
            NTAfflictions.NTAfflictionPrefab p = c.Prefab;
            int expectedDelay = i == 1 ? 2 : 0;
            float expectedDefault = (i == 11 || i == 13) ? 100f : 0f;
            bool expectedLimbSpecific = i == 10;

            if (c.BuiltinConstKind != (byte)(i + 1)
                || !ReferenceEquals(p.UpdateAction, p.BuiltinDefaultAction)
                || p.Delay != expectedDelay
                || p.DefaultStrength != expectedDefault
                || p.LimbSpecific != expectedLimbSpecific
                || p.DelayLimbUpdates)
            {
                AllBuiltinConstantsDefault = false;
                return;
            }

            if (!expectedLimbSpecific && !c.HasXmlPrefab)
            {
                if (!NTAfflictionIndex.TryResolveConstantIndicatorLimb(i, out _))
                {
                    AllBuiltinConstantsDefault = false;
                    return;
                }
            }
        }

        AllBuiltinConstantsDefault = true;
    }

    internal static class WellKnownSlots
    {
        private static int syncedEpoch = -1;
        private static int syncedPrefabsCount = -1;

        public static int AfThiamine = -1;
        public static int Sepsis = -1;
        public static int Hypoxemia = -1;
        public static int RadiationSickness = -1;
        public static int LiverDamage = -1;
        public static int AfStreptokinase = -1;
        public static int Bloodloss = -1;
        public static int Stasis = -1;
        public static int Analgesia = -1;
        public static int Anesthesia = -1;
        public static int Drunk = -1;
        public static int OpiateWithdrawal = -1;
        public static int ChemWithdrawal = -1;
        public static int AlcoholWithdrawal = -1;
        public static int Fibrillation = -1;
        public static int CardiacArrest = -1;
        public static int LungDamage = -1;
        public static int LungRemoved = -1;
        public static int ForceProne = -1;
        public static int SpinalCordInjury = -1;
        public static int Vomiting = -1;
        public static int NauseaNt = -1;
        public static int OpiateOverdose = -1;
        public static int AfAdrenaline = -1;
        public static int StimulatedBoneGrowth = -1;
        public static int Burn = -1;
        public static int Burning = -1;
        public static int Bandaged = -1;
        public static int BandagedDirty = -1;
        public static int Dislocation = -1;
        public static int PlasterCast = -1;
        public static int FracturedExtremity = -1;
        public static int FracturedSkull = -1;
        public static int FracturedRibs = -1;
        public static int TAmputation = -1;
        public static int SAmputation = -1;
        public static int ThAmputation = -1;
        public static int ShAmputation = -1;
        public static int AmputationNt = -1;
        public static int Stun = -1;
        public static int Slowdown = -1;
        public static int Unconsciousness = -1;
        public static int Luabotomy = -1;

        public static int OxygenLow = -1;
        public static int Psychosis = -1;
        public static int RespiratoryArrest = -1;
        public static int FracturedNeck = -1;
        public static int BrainRemoved = -1;
        public static int Tamponade = -1;
        public static int IncreasedHeartrate = -1;
        public static int InfectedCavity = -1;
        public static int HeartAttack = -1;
        public static int HeartDamage = -1;
        public static int HeartRemoved = -1;
        public static int KidneyDamage = -1;
        public static int OrganDamage = -1;
        public static int Pneumothorax = -1;
        public static int LuabotomyPurger = -1;
        public static int StopCreatureAbuse = -1;
        public static int TShockTimeout = -1;
        public static int GiveIn = -1;
        public static int CprBuff = -1;
        public static int CprBuffAuto = -1;
        public static int CprFractureBuff = -1;
        public static int StasisBagOverlay = -1;
        public static int BodyBagOverlay = -1;
        public static int LockedHands = -1;
        public static int AfOpioid = -1;
        public static int AfAnaesthetic = -1;
        public static int SafeSurgery = -1;
        public static int ArtificialVentilation = -1;
        public static int Stroke = -1;
        public static int Neurotrauma = -1;
        public static int Seizure = -1;
        public static int Coma = -1;
        public static int NeedleC = -1;
        public static int AfSaline = -1;
        public static int AfRingersSolution = -1;
        public static int AfMannitol = -1;
        public static int AfImmunosuppressant = -1;
        public static int AfPressureDrug = -1;
        public static int AfAntibiotics = -1;
        public static int CaviClean = -1;
        public static int TraumaticShock = -1;
        public static int BalloonedAorta = -1;
        public static int AorticRupture = -1;
        public static int InternalBleeding = -1;
        public static int BoneDamage = -1;
        public static int CombatStimulant = -1;
        public static int ShockPain = -1;
        public static int RetractedSkin = -1;
        public static int SuturedI = -1;
        public static int SuturedW = -1;
        public static int Bleeding = -1;
        public static int Tourniqueted = -1;
        public static int ArterialCut = -1;
        public static int Gangrene = -1;
        public static int Iced = -1;
        public static int Ointmented = -1;
        public static int InfectedWound = -1;
        public static int ForeignBody = -1;
        public static int FirstDegreeBurn = -1;
        public static int SecondDegreeBurn = -1;
        public static int ThirdDegreeBurn = -1;
        public static int AcidBurn = -1;
        public static int Lacerations = -1;
        public static int GunshotWound = -1;
        public static int ExplosionDamage = -1;
        public static int BiteWounds = -1;
        public static int BluntTrauma = -1;
        public static int InternalDamage = -1;
        public static int BloodPressure = -1;
        public static int Alkalosis = -1;
        public static int Acidosis = -1;
        public static int HemoTransfusionShock = -1;
        public static int Immunity = -1;
        public static int ShortnessOfBreath = -1;
        public static int OnWheelchair = -1;
        public static int Hyperventilation = -1;
        public static int Hypoventilation = -1;
        public static int Concussion = -1;
        public static int Inflammation = -1;
        public static int Spasm = -1;
        public static int LayTable = -1;
        public static int HealDamage = -1;
        public static int HuskInfection = -1;
        public static int HuskInfectionResistance = -1;
        public static int Paralysis = -1;
        public static int RlCyber = -1;
        public static int TriggerSymRespiratoryArrest = -1;
        public static int TriggerSymSeizure = -1;
        public static int TriggerSymStroke = -1;
        public static int TriggerSymComa = -1;
        public static int TriggerSymCardiacArrest = -1;

        internal static void Invalidate()
        {
            syncedEpoch = -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void EnsureFresh()
        {
            if (syncedEpoch == allSlotEpoch)
            {
                return;
            }

            Rebuild();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Rebuild()
        {
            EnsurePrefabCollectionFresh();
            EnsureVitalityCacheFresh();

            AfThiamine = ResolveSlot("afthiamine");
            Sepsis = ResolveSlot("sepsis");
            Hypoxemia = ResolveSlot("hypoxemia");
            RadiationSickness = ResolveSlot("radiationsickness");
            LiverDamage = ResolveSlot("liverdamage");
            AfStreptokinase = ResolveSlot("afstreptokinase");
            Bloodloss = ResolveSlot("bloodloss");
            Stasis = ResolveSlot("stasis");
            Analgesia = ResolveSlot("analgesia");
            Anesthesia = ResolveSlot("anesthesia");
            Drunk = ResolveSlot("drunk");
            OpiateWithdrawal = ResolveSlot("opiatewithdrawal");
            ChemWithdrawal = ResolveSlot("chemwithdrawal");
            AlcoholWithdrawal = ResolveSlot("alcoholwithdrawal");
            Fibrillation = ResolveSlot("fibrillation");
            CardiacArrest = ResolveSlot("cardiacarrest");
            LungDamage = ResolveSlot("lungdamage");
            LungRemoved = ResolveSlot("lungremoved");
            ForceProne = ResolveSlot("forceprone");
            SpinalCordInjury = ResolveSlot("spinalcordinjury");
            Vomiting = ResolveSlot("vomiting");
            NauseaNt = ResolveSlot("nausea_nt");
            OpiateOverdose = ResolveSlot("opiateoverdose");
            AfAdrenaline = ResolveSlot("afadrenaline");
            StimulatedBoneGrowth = ResolveSlot("stimulatedbonegrowth");
            Burn = ResolveSlot("burn");
            Burning = ResolveSlot("burning");
            Bandaged = ResolveSlot("bandaged");
            BandagedDirty = ResolveSlot("bandageddirty");
            Dislocation = ResolveSlot("dislocation");
            PlasterCast = ResolveSlot("plastercast");
            FracturedExtremity = ResolveSlot("fracturedextremity");
            FracturedSkull = ResolveSlot("fracturedskull");
            FracturedRibs = ResolveSlot("fracturedribs");
            TAmputation = ResolveSlot("t_amputation");
            SAmputation = ResolveSlot("s_amputation");
            ThAmputation = ResolveSlot("th_amputation");
            ShAmputation = ResolveSlot("sh_amputation");
            AmputationNt = ResolveSlot("amputation_nt");
            Stun = ResolveSlot("stun");
            Slowdown = ResolveSlot("slowdown");
            Unconsciousness = ResolveSlot("unconsciousness");
            Luabotomy = ResolveSlot("luabotomy");

            OxygenLow = ResolveSlot("oxygenlow");
            Psychosis = ResolveSlot("psychosis");
            RespiratoryArrest = ResolveSlot("respiratoryarrest");
            FracturedNeck = ResolveSlot("fracturedneck");
            BrainRemoved = ResolveSlot("brainremoved");
            Tamponade = ResolveSlot("tamponade");
            IncreasedHeartrate = ResolveSlot("increasedheartrate");
            InfectedCavity = ResolveSlot("infectedcavity");
            HeartAttack = ResolveSlot("heartattack");
            HeartDamage = ResolveSlot("heartdamage");
            HeartRemoved = ResolveSlot("heartremoved");
            KidneyDamage = ResolveSlot("kidneydamage");
            OrganDamage = ResolveSlot("organdamage");
            Pneumothorax = ResolveSlot("pneumothorax");
            LuabotomyPurger = ResolveSlot("luabotomypurger");
            StopCreatureAbuse = ResolveSlot("stopcreatureabuse");
            TShockTimeout = ResolveSlot("tshocktimeout");
            GiveIn = ResolveSlot("givein");
            CprBuff = ResolveSlot("cpr_buff");
            CprBuffAuto = ResolveSlot("cpr_buff_auto");
            CprFractureBuff = ResolveSlot("cpr_fracturebuff");
            StasisBagOverlay = ResolveSlot("stasisbagoverlay");
            BodyBagOverlay = ResolveSlot("bodybagoverlay");
            LockedHands = ResolveSlot("lockedhands");
            AfOpioid = ResolveSlot("afopioid");
            AfAnaesthetic = ResolveSlot("afanaesthetic");
            SafeSurgery = ResolveSlot("safesurgery");
            ArtificialVentilation = ResolveSlot("artificialventilation");
            Stroke = ResolveSlot("stroke");
            Neurotrauma = ResolveSlot("neurotrauma");
            Seizure = ResolveSlot("seizure");
            Coma = ResolveSlot("coma");
            NeedleC = ResolveSlot("needlec");
            AfSaline = ResolveSlot("afsaline");
            AfRingersSolution = ResolveSlot("afringerssolution");
            AfMannitol = ResolveSlot("afmannitol");
            AfImmunosuppressant = ResolveSlot("afimmunosuppressant");
            AfPressureDrug = ResolveSlot("afpressuredrug");
            AfAntibiotics = ResolveSlot("afantibiotics");
            CaviClean = ResolveSlot("caviclean");
            TraumaticShock = ResolveSlot("traumaticshock");
            BalloonedAorta = ResolveSlot("balloonedaorta");
            AorticRupture = ResolveSlot("aorticrupture");
            InternalBleeding = ResolveSlot("internalbleeding");
            BoneDamage = ResolveSlot("bonedamage");
            CombatStimulant = ResolveSlot("combatstimulant");
            ShockPain = ResolveSlot("shockpain");
            RetractedSkin = ResolveSlot("retractedskin");
            SuturedI = ResolveSlot("suturedi");
            SuturedW = ResolveSlot("suturedw");
            Bleeding = ResolveSlot("bleeding");
            Tourniqueted = ResolveSlot("tourniqueted");
            ArterialCut = ResolveSlot("arterialcut");
            Gangrene = ResolveSlot("gangrene");
            Iced = ResolveSlot("iced");
            Ointmented = ResolveSlot("ointmented");
            InfectedWound = ResolveSlot("infectedwound");
            ForeignBody = ResolveSlot("foreignbody");
            FirstDegreeBurn = ResolveSlot("firstdegreeburn");
            SecondDegreeBurn = ResolveSlot("seconddegreeburn");
            ThirdDegreeBurn = ResolveSlot("thirddegreeburn");
            AcidBurn = ResolveSlot("acidburn");
            Lacerations = ResolveSlot("lacerations");
            GunshotWound = ResolveSlot("gunshotwound");
            ExplosionDamage = ResolveSlot("explosiondamage");
            BiteWounds = ResolveSlot("bitewounds");
            BluntTrauma = ResolveSlot("blunttrauma");
            InternalDamage = ResolveSlot("internaldamage");
            BloodPressure = ResolveSlot("bloodpressure");
            Alkalosis = ResolveSlot("alkalosis");
            Acidosis = ResolveSlot("acidosis");
            HemoTransfusionShock = ResolveSlot("hemotransfusionshock");
            Immunity = ResolveSlot("immunity");
            ShortnessOfBreath = ResolveSlot("shortnessofbreath");
            OnWheelchair = ResolveSlot("onwheelchair");
            Hyperventilation = ResolveSlot("hyperventilation");
            Hypoventilation = ResolveSlot("hypoventilation");
            Concussion = ResolveSlot("concussion");
            Inflammation = ResolveSlot("inflammation");
            Spasm = ResolveSlot("spasm");
            LayTable = ResolveSlot("laytable");
            HealDamage = ResolveSlot("healdamage");
            HuskInfection = ResolveSlot("huskinfection");
            HuskInfectionResistance = ResolveSlot("huskinfectionresistance");
            Paralysis = ResolveSlot("paralysis");
            RlCyber = ResolveSlot("rl_cyber");
            TriggerSymRespiratoryArrest = ResolveSlot("triggersym_respiratoryarrest");
            TriggerSymSeizure = ResolveSlot("triggersym_seizure");
            TriggerSymStroke = ResolveSlot("triggersym_stroke");
            TriggerSymComa = ResolveSlot("triggersym_coma");
            TriggerSymCardiacArrest = ResolveSlot("triggersym_cardiacarrest");

            WellKnownLimbSlots.RebuildFromWellKnownSlots();

            AfflictionPrefab? sentinel = GetAfflictionPrefab("bloodloss") ?? GetAfflictionPrefab("internaldamage");
            sentinelEffectsPrefab = sentinel;
            syncedSentinelEffectsCount = sentinel?.effects?.Count ?? -1;

            syncedEpoch = allSlotEpoch;
            syncedPrefabsCount = AfflictionPrefab.Prefabs.prefabs.Count;
        }

        private static int ResolveSlot(string id)
        {
            return TryGetStringAfflictionEntry(id, out StringAfflictionEntry entry) ? entry.AllSlotId : -1;
        }
    }

    internal static class WellKnownLimbSlots
    {
        public static int Burn = -1;
        public static int FirstDegreeBurn = -1;
        public static int SecondDegreeBurn = -1;
        public static int ThirdDegreeBurn = -1;
        public static int Bleeding = -1;
        public static int Bandaged = -1;
        public static int BandagedDirty = -1;
        public static int Ointmented = -1;
        public static int Iced = -1;
        public static int Tourniqueted = -1;
        public static int PlasterCast = -1;
        public static int Dislocation = -1;
        public static int FracturedExtremity = -1;
        public static int Lacerations = -1;
        public static int GunshotWound = -1;
        public static int BiteWounds = -1;
        public static int ExplosionDamage = -1;
        public static int BluntTrauma = -1;
        public static int InfectedWound = -1;
        public static int ForeignBody = -1;
        public static int InternalDamage = -1;
        public static int Inflammation = -1;
        public static int Gangrene = -1;
        public static int StimulatedBoneGrowth = -1;

        internal static void RebuildFromWellKnownSlots()
        {
            Burn = GetLimbSlotId(WellKnownSlots.Burn);
            FirstDegreeBurn = GetLimbSlotId(WellKnownSlots.FirstDegreeBurn);
            SecondDegreeBurn = GetLimbSlotId(WellKnownSlots.SecondDegreeBurn);
            ThirdDegreeBurn = GetLimbSlotId(WellKnownSlots.ThirdDegreeBurn);
            Bleeding = GetLimbSlotId(WellKnownSlots.Bleeding);
            Bandaged = GetLimbSlotId(WellKnownSlots.Bandaged);
            BandagedDirty = GetLimbSlotId(WellKnownSlots.BandagedDirty);
            Ointmented = GetLimbSlotId(WellKnownSlots.Ointmented);
            Iced = GetLimbSlotId(WellKnownSlots.Iced);
            Tourniqueted = GetLimbSlotId(WellKnownSlots.Tourniqueted);
            PlasterCast = GetLimbSlotId(WellKnownSlots.PlasterCast);
            Dislocation = GetLimbSlotId(WellKnownSlots.Dislocation);
            FracturedExtremity = GetLimbSlotId(WellKnownSlots.FracturedExtremity);
            Lacerations = GetLimbSlotId(WellKnownSlots.Lacerations);
            GunshotWound = GetLimbSlotId(WellKnownSlots.GunshotWound);
            BiteWounds = GetLimbSlotId(WellKnownSlots.BiteWounds);
            ExplosionDamage = GetLimbSlotId(WellKnownSlots.ExplosionDamage);
            BluntTrauma = GetLimbSlotId(WellKnownSlots.BluntTrauma);
            InfectedWound = GetLimbSlotId(WellKnownSlots.InfectedWound);
            ForeignBody = GetLimbSlotId(WellKnownSlots.ForeignBody);
            InternalDamage = GetLimbSlotId(WellKnownSlots.InternalDamage);
            Inflammation = GetLimbSlotId(WellKnownSlots.Inflammation);
            Gangrene = GetLimbSlotId(WellKnownSlots.Gangrene);
            StimulatedBoneGrowth = GetLimbSlotId(WellKnownSlots.StimulatedBoneGrowth);
        }
    }

    internal static class WellKnownSymptoms
    {
        private static int syncedIndexEpoch = -1;

        public static NTAfflictions.NTAfflictionPrefab? Unconsciousness;
        public static NTAfflictions.NTAfflictionPrefab? Hyperventilation;
        public static NTAfflictions.NTAfflictionPrefab? Hypoventilation;
        public static NTAfflictions.NTAfflictionPrefab? ShortnessOfBreath;
        public static NTAfflictions.NTAfflictionPrefab? Cough;
        public static NTAfflictions.NTAfflictionPrefab? Headache;
        public static NTAfflictions.NTAfflictionPrefab? Lightheadedness;
        public static NTAfflictions.NTAfflictionPrefab? BlurredVision;
        public static NTAfflictions.NTAfflictionPrefab? PaleSkin;
        public static NTAfflictions.NTAfflictionPrefab? Confusion;
        public static NTAfflictions.NTAfflictionPrefab? Weakness;
        public static NTAfflictions.NTAfflictionPrefab? ChestPain;
        public static NTAfflictions.NTAfflictionPrefab? AbdominalPain;
        public static NTAfflictions.NTAfflictionPrefab? AbdominalDiscomfort;
        public static NTAfflictions.NTAfflictionPrefab? NauseaNt;
        public static NTAfflictions.NTAfflictionPrefab? Nausea;
        public static NTAfflictions.NTAfflictionPrefab? Vomiting;
        public static NTAfflictions.NTAfflictionPrefab? VomitingBlood;
        public static NTAfflictions.NTAfflictionPrefab? Fever;
        public static NTAfflictions.NTAfflictionPrefab? Sweating;
        public static NTAfflictions.NTAfflictionPrefab? Palpitations;
        public static NTAfflictions.NTAfflictionPrefab? LegSwelling;
        public static NTAfflictions.NTAfflictionPrefab? Bloating;
        public static NTAfflictions.NTAfflictionPrefab? Jaundice;
        public static NTAfflictions.NTAfflictionPrefab? Craving;
        public static NTAfflictions.NTAfflictionPrefab? Wheezing;
        public static NTAfflictions.NTAfflictionPrefab? IntensePain;
        public static NTAfflictions.NTAfflictionPrefab? OnWheelchair;
        public static NTAfflictions.NTAfflictionPrefab? ForceProne;
        public static NTAfflictions.NTAfflictionPrefab? LockLeftArm;
        public static NTAfflictions.NTAfflictionPrefab? LockRightArm;
        public static NTAfflictions.NTAfflictionPrefab? LockLeftLeg;
        public static NTAfflictions.NTAfflictionPrefab? LockRightLeg;

        internal static void Invalidate()
        {
            syncedIndexEpoch = -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void EnsureFresh()
        {
            NTAfflictionIndex.EnsureFresh();
            if (syncedIndexEpoch == NTAfflictionIndex.IndexEpoch)
            {
                return;
            }

            Rebuild();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Rebuild()
        {
            var registry = NTAfflictions.NTAfflictionsPrefabRegistry;

            Unconsciousness = ResolveSymptom(registry, "unconsciousness");
            Hyperventilation = ResolveSymptom(registry, "hyperventilation");
            Hypoventilation = ResolveSymptom(registry, "hypoventilation");
            ShortnessOfBreath = ResolveSymptom(registry, "shortnessofbreath");
            Cough = ResolveSymptom(registry, "cough");
            Headache = ResolveSymptom(registry, "headache");
            Lightheadedness = ResolveSymptom(registry, "lightheadedness");
            BlurredVision = ResolveSymptom(registry, "blurredvision");
            PaleSkin = ResolveSymptom(registry, "paleskin");
            Confusion = ResolveSymptom(registry, "confusion");
            Weakness = ResolveSymptom(registry, "weakness");
            ChestPain = ResolveSymptom(registry, "chestpain");
            AbdominalPain = ResolveSymptom(registry, "abdominalpain");
            AbdominalDiscomfort = ResolveSymptom(registry, "abdominaldiscomfort");
            NauseaNt = ResolveSymptom(registry, "nausea_nt");
            Nausea = ResolveSymptom(registry, "nausea");
            Vomiting = ResolveSymptom(registry, "vomiting");
            VomitingBlood = ResolveSymptom(registry, "vomitingblood");
            Fever = ResolveSymptom(registry, "fever");
            Sweating = ResolveSymptom(registry, "sweating");
            Palpitations = ResolveSymptom(registry, "palpitations");
            LegSwelling = ResolveSymptom(registry, "legswelling");
            Bloating = ResolveSymptom(registry, "bloating");
            Jaundice = ResolveSymptom(registry, "jaundice");
            Craving = ResolveSymptom(registry, "craving");
            Wheezing = ResolveSymptom(registry, "wheezing");
            IntensePain = ResolveSymptom(registry, "intensepain");
            OnWheelchair = ResolveSymptom(registry, "onwheelchair");
            ForceProne = ResolveSymptom(registry, "forceprone");
            LockLeftArm = ResolveSymptom(registry, "lockleftarm");
            LockRightArm = ResolveSymptom(registry, "lockrightarm");
            LockLeftLeg = ResolveSymptom(registry, "lockleftleg");
            LockRightLeg = ResolveSymptom(registry, "lockrightleg");

            syncedIndexEpoch = NTAfflictionIndex.IndexEpoch;
        }

        private static NTAfflictions.NTAfflictionPrefab? ResolveSymptom(
            Dictionary<string, NTAfflictions.NTAfflictionPrefab> registry,
            string id)
        {
            if (registry.TryGetValue(id, out NTAfflictions.NTAfflictionPrefab? prefab))
            {
                if (prefab.Real)
                {
                    TryGetStringAfflictionEntry(id, out _);
                }
                return prefab;
            }

            return null;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    internal static int GetAllPrefabSlotId(AfflictionPrefab prefab)
    {
        if (prefabInfoMap.TryGetValue(prefab, out AfflictionPrefabInfo? info))
        {
            return info.AllSlotId;
        }

        return CreatePrefabInfoBasicSlow(prefab).AllSlotId;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    internal static AfflictionPrefabInfo GetPrefabInfoUnchecked(AfflictionPrefab prefab)
    {
        if (prefabInfoMap.TryGetValue(prefab, out AfflictionPrefabInfo? info))
        {
            int effectsCount = prefab.effects?.Count ?? -1;
            if (info.EffectsCount == effectsCount && info.NtIndexEpoch == NTAfflictionIndex.IndexEpoch)
            {
                return info;
            }

            return RefreshPrefabInfoSlow(info, prefab, effectsCount);
        }

        return CreateAndSyncPrefabInfoSlow(prefab);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static uint ComputeHotGroupBits(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return 0u;
        }

        return id.ToLowerInvariant() switch
        {
            "stasis" => (uint)HotGroupBits.StatsBasic,
            "anesthesia" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.BloodPressureInputs | HotGroupBits.GiveInAndStunInputs),
            "drunk" => (uint)HotGroupBits.StatsBasic,
            "analgesia" => (uint)HotGroupBits.StatsBasic,
            "dislocation" => (uint)HotGroupBits.StatsBasic,
            "fracturedextremity" => (uint)HotGroupBits.StatsBasic,
            "forceprone" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.WheelchairOrProne),
            "afthiamine" => (uint)HotGroupBits.StatsBasic,
            "sepsis" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.IncreasedHeartrateInputs | HotGroupBits.NeurotraumaInputs),
            "hypoxemia" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.IncreasedHeartrateInputs | HotGroupBits.NeurotraumaInputs | HotGroupBits.HypoxemiaInputs),
            "radiationsickness" => (uint)HotGroupBits.StatsBasic,
            "liverdamage" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.BloodPressureInputs | HotGroupBits.NeurotraumaInputs | HotGroupBits.OrganDamageAny),
            "afstreptokinase" => (uint)HotGroupBits.StatsBasic,
            "bloodloss" => (uint)HotGroupBits.StatsBasic,
            "opiatewithdrawal" => (uint)HotGroupBits.StatsBasic,
            "chemwithdrawal" => (uint)HotGroupBits.StatsBasic,
            "alcoholwithdrawal" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.BloodPressureInputs | HotGroupBits.IncreasedHeartrateInputs),
            "fibrillation" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.BloodPressureInputs | HotGroupBits.IncreasedHeartrateInputs),
            "cardiacarrest" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.BloodPressureInputs | HotGroupBits.IncreasedHeartrateInputs),
            "lungdamage" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.OrganDamageAny),
            "lungremoved" => (uint)HotGroupBits.StatsBasic,
            "spinalcordinjury" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.GiveInAndStunInputs),
            "vomiting" => (uint)HotGroupBits.StatsBasic,
            "nausea_nt" => (uint)HotGroupBits.StatsBasic,
            "opiateoverdose" => (uint)HotGroupBits.StatsBasic,
            "afadrenaline" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.BloodPressureInputs | HotGroupBits.IncreasedHeartrateInputs),
            "stimulatedbonegrowth" => (uint)HotGroupBits.StatsBasic,
            "burn" => (uint)(HotGroupBits.StatsBasic | HotGroupBits.BurnInputs),
            "firstdegreeburn" => (uint)HotGroupBits.BurnInputs,
            "seconddegreeburn" => (uint)HotGroupBits.BurnInputs,
            "thirddegreeburn" => (uint)HotGroupBits.BurnInputs,
            "tamponade" => (uint)HotGroupBits.BloodPressureInputs,
            "afpressuredrug" => (uint)(HotGroupBits.BloodPressureInputs | HotGroupBits.IncreasedHeartrateInputs),
            "afsaline" => (uint)HotGroupBits.BloodPressureInputs,
            "afringerssolution" => (uint)HotGroupBits.BloodPressureInputs,
            "kidneydamage" => (uint)(HotGroupBits.BloodPressureInputs | HotGroupBits.NeurotraumaInputs | HotGroupBits.OrganDamageAny),
            "traumaticshock" => (uint)(HotGroupBits.BloodPressureInputs | HotGroupBits.IncreasedHeartrateInputs | HotGroupBits.NeurotraumaInputs),
            "heartdamage" => (uint)HotGroupBits.OrganDamageAny,
            "heartremoved" => (uint)HotGroupBits.IncreasedHeartrateInputs,
            "acidosis" => (uint)HotGroupBits.IncreasedHeartrateInputs,
            "pneumothorax" => (uint)(HotGroupBits.IncreasedHeartrateInputs | HotGroupBits.HypoxemiaInputs),
            "increasedheartrate" => (uint)HotGroupBits.IncreasedHeartrateInputs,
            "aorticrupture" => (uint)HotGroupBits.IncreasedHeartrateInputs,
            "neurotrauma" => (uint)HotGroupBits.NeurotraumaInputs,
            "stroke" => (uint)HotGroupBits.NeurotraumaInputs,
            "unconsciousness" => (uint)(HotGroupBits.GiveInAndStunInputs | HotGroupBits.WheelchairOrProne),
            "givein" => (uint)HotGroupBits.GiveInAndStunInputs,
            "onwheelchair" => (uint)HotGroupBits.WheelchairOrProne,
            _ => 0u
        };
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static AfflictionPrefabInfo CreatePrefabInfoBasicSlow(AfflictionPrefab prefab)
    {
        int slot = allSlotCount++;
        int limbSlot = prefab.LimbSpecific ? limbSlotCount++ : -1;
        StoreLimbSlotMapping(slot, limbSlot);
        uint hotGroupBits = ComputeHotGroupBits(prefab.Identifier.Value);
        int effectsCount = prefab.effects?.Count ?? -1;
        bool canGrantResistance = ComputeCanGrantResistance(prefab, effectsCount);
        bool canDecreaseOrParalyzeVitality = ComputeCanDecreaseOrParalyzeVitality(prefab, effectsCount);
        bool canGrantAbilityFlags = ComputeCanGrantAbilityFlags(prefab, effectsCount);
        var info = new AfflictionPrefabInfo(prefab, slot, limbSlot, hotGroupBits, effectsCount, canGrantResistance, canDecreaseOrParalyzeVitality, canGrantAbilityFlags);
        prefabInfoMap[prefab] = info;
        return info;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static AfflictionPrefabInfo CreateAndSyncPrefabInfoSlow(AfflictionPrefab prefab)
    {
        AfflictionPrefabInfo info = CreatePrefabInfoBasicSlow(prefab);
        SyncPrefabInfoNtFields(info, prefab);
        return info;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static AfflictionPrefabInfo RefreshPrefabInfoSlow(AfflictionPrefabInfo info, AfflictionPrefab prefab, int effectsCount)
    {
        if (info.EffectsCount != effectsCount)
        {
            bool prevRes = info.CanGrantResistance;
            bool prevVit = info.CanDecreaseOrParalyzeVitality;
            bool prevFlags = info.CanGrantAbilityFlags;
            info.CanGrantResistance = ComputeCanGrantResistance(prefab, effectsCount);
            info.CanDecreaseOrParalyzeVitality = ComputeCanDecreaseOrParalyzeVitality(prefab, effectsCount);
            info.CanGrantAbilityFlags = ComputeCanGrantAbilityFlags(prefab, effectsCount);
            info.EffectsCount = effectsCount;
            if (prevRes != info.CanGrantResistance
                || prevVit != info.CanDecreaseOrParalyzeVitality
                || prevFlags != info.CanGrantAbilityFlags)
            {
                allSlotEpoch++;
            }
        }

        if (info.NtIndexEpoch != NTAfflictionIndex.IndexEpoch)
        {
            SyncPrefabInfoNtFields(info, prefab);
        }

        return info;
    }

    private static void SyncPrefabInfoNtFields(AfflictionPrefabInfo info, AfflictionPrefab prefab)
    {
        if (NTAfflictionIndex.TryGetUnchecked(prefab, out NTAfflictions.NTAfflictionPrefab? ntPrefab))
        {
            info.NtPrefab = ntPrefab;
            int ntSlotId = ntPrefab.SlotId;
            info.NtSlotId = ntSlotId;
            SlotEntry[] slots = NTAfflictionIndex.Slots;
            if ((uint)ntSlotId < (uint)slots.Length && ReferenceEquals(slots[ntSlotId].Prefab, ntPrefab))
            {
                info.IsConst = slots[ntSlotId].IsConst;
                info.ConstIndex = slots[ntSlotId].ConstIndex;
            }
            else
            {
                info.IsConst = ntPrefab.Const;
                info.ConstIndex = -1;
            }
        }
        else
        {
            info.NtPrefab = null;
            info.NtSlotId = -1;
            info.IsConst = false;
            info.ConstIndex = -1;
        }

        info.NtIndexEpoch = NTAfflictionIndex.IndexEpoch;
    }

    internal static void NotifyVitalityAfflictionsChanged()
    {
        vitalityListVersion++;
        if (entriesByAllSlot.Length > 0)
        {
            Array.Clear(entriesByAllSlot, 0, entriesByAllSlot.Length);
        }
        WellKnownSlots.Invalidate();
        WellKnownSymptoms.Invalidate();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void EnsureVitalityCacheFresh()
    {
        var vitalityList = NTC.AfflictionsAffectingVitality;
        if (vitalityListSyncedVersion != vitalityListVersion || vitalityListSyncedCount != vitalityList.Count)
        {
            RebuildVitalityCache(vitalityList);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool AffectsVitality(AfflictionPrefab prefab, string? id = null)
    {
        EnsureVitalityCacheFresh();

        int effectsCount = prefab.effects?.Count ?? -1;
        if (prefabAffectsVitality.TryGetValue(prefab, out var cached) && cached.EffectsCount == effectsCount)
        {
            return cached.Value;
        }

        return ComputeAffectsVitalitySlow(prefab, id, effectsCount);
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
        stringAfflictionCache.Clear();
        if (entriesByAllSlot.Length > 0)
        {
            Array.Clear(entriesByAllSlot, 0, entriesByAllSlot.Length);
        }
        WellKnownSlots.Invalidate();
        WellKnownSymptoms.Invalidate();
        vitalityListSyncedVersion = vitalityListVersion;
        vitalityListSyncedCount = vitalityList.Count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ComputeAffectsVitalitySlow(AfflictionPrefab prefab, string? id, int effectsCount)
    {
        if (prefab.AfflictionType == AfflictionPrefab.ParalysisType)
        {
            prefabAffectsVitality[prefab] = (true, effectsCount);
            return true;
        }

        string prefabId = prefab.Identifier.Value;
        if ((!string.IsNullOrEmpty(prefabId) && vitalityAfflictionIds.Contains(prefabId))
            || (!string.IsNullOrEmpty(id) && vitalityAfflictionIds.Contains(id)))
        {
            prefabAffectsVitality[prefab] = (true, effectsCount);
            return true;
        }

        List<AfflictionPrefab.Effect>? effects = prefab.effects;
        if (effects == null)
        {
            prefabAffectsVitality[prefab] = (true, effectsCount);
            return true;
        }

        if (effectsCount == 0)
        {
            ContentXElement? config = prefab.configElement;
            bool result = false;
            if (config == null)
            {
                result = true;
            }
            else
            {
                foreach (ContentXElement child in config.Elements())
                {
                    if (string.Equals(child.Name.LocalName, "effect", StringComparison.OrdinalIgnoreCase))
                    {
                        if (child.GetAttributeFloat("minvitalitydecrease", 0f) != 0f
                            || child.GetAttributeFloat("maxvitalitydecrease", 0f) != 0f)
                        {
                            result = true;
                            break;
                        }
                    }
                }
            }

            prefabAffectsVitality[prefab] = (result, effectsCount);
            return result;
        }

        for (int i = 0; i < effectsCount; i++)
        {
            AfflictionPrefab.Effect effect = effects[i];
            if (effect.MinVitalityDecrease != 0f || effect.MaxVitalityDecrease != 0f)
            {
                prefabAffectsVitality[prefab] = (true, effectsCount);
                return true;
            }
        }

        prefabAffectsVitality[prefab] = (false, effectsCount);
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool PrefabCanGrantResistance(AfflictionPrefab prefab)
    {
        int effectsCount = prefab.effects?.Count ?? -1;
        if (prefabInfoMap.TryGetValue(prefab, out AfflictionPrefabInfo? info) && info.EffectsCount == effectsCount)
        {
            return info.CanGrantResistance;
        }

        return GetOrUpdateCanGrantResistanceSlow(prefab, effectsCount);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool GetOrUpdateCanGrantResistanceSlow(AfflictionPrefab prefab, int effectsCount)
    {
        if (prefabInfoMap.TryGetValue(prefab, out AfflictionPrefabInfo? info))
        {
            bool prevRes = info.CanGrantResistance;
            bool prevVit = info.CanDecreaseOrParalyzeVitality;
            bool prevFlags = info.CanGrantAbilityFlags;
            bool canGrant = ComputeCanGrantResistance(prefab, effectsCount);
            info.CanGrantResistance = canGrant;
            info.CanDecreaseOrParalyzeVitality = ComputeCanDecreaseOrParalyzeVitality(prefab, effectsCount);
            info.CanGrantAbilityFlags = ComputeCanGrantAbilityFlags(prefab, effectsCount);
            info.EffectsCount = effectsCount;
            if (prevRes != info.CanGrantResistance
                || prevVit != info.CanDecreaseOrParalyzeVitality
                || prevFlags != info.CanGrantAbilityFlags)
            {
                allSlotEpoch++;
            }
            return canGrant;
        }

        return CreatePrefabInfoBasicSlow(prefab).CanGrantResistance;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ComputeCanDecreaseOrParalyzeVitality(AfflictionPrefab prefab, int effectsCount)
    {
        if (prefab.AfflictionType == AfflictionPrefab.ParalysisType)
        {
            return true;
        }

        List<AfflictionPrefab.Effect>? effects = prefab.effects;
        if (effects == null)
        {
            return true;
        }

        if (effectsCount == 0)
        {
            return false;
        }

        for (int i = 0; i < effectsCount; i++)
        {
            AfflictionPrefab.Effect effect = effects[i];
            if (effect.MinVitalityDecrease != 0f || effect.MaxVitalityDecrease != 0f)
            {
                return true;
            }
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ComputeCanGrantAbilityFlags(AfflictionPrefab prefab, int effectsCount)
    {
        List<AfflictionPrefab.Effect>? effects = prefab.effects;
        if (effects == null)
        {
            return true;
        }

        if (effectsCount == 0)
        {
            return false;
        }

        for (int i = 0; i < effectsCount; i++)
        {
            if (effects[i].AfflictionAbilityFlags != AbilityFlags.None)
            {
                return true;
            }
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ComputeCanGrantResistance(AfflictionPrefab prefab, int effectsCount)
    {
        List<AfflictionPrefab.Effect>? effects = prefab.effects;
        if (effects == null)
        {
            return true;
        }

        if (effectsCount == 0)
        {
            return false;
        }

        for (int i = 0; i < effectsCount; i++)
        {
            if (!effects[i].ResistanceFor.IsDefaultOrEmpty)
            {
                return true;
            }
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void EnsurePrefabCollectionFresh()
    {
        int currentCount = AfflictionPrefab.Prefabs.prefabs.Count;
        if (syncedPrefabsCount < 0)
        {
            syncedPrefabsCount = currentCount;
            return;
        }

        if (currentCount != syncedPrefabsCount)
        {
            InvalidateAfflictionCache();
            syncedPrefabsCount = currentCount;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void EnsureTypeMatchIndexBuilt()
    {
        if (typeMatchIndexBuilt)
        {
            return;
        }

        typeMatchSlotsByType.Clear();
        Dictionary<Identifier, List<int>>? grouped = null;

        foreach (AfflictionPrefab prefab in AfflictionPrefab.Prefabs)
        {
            Identifier typeId = prefab.AfflictionType;
            if (typeId.IsEmpty || typeId == prefab.Identifier)
            {
                continue;
            }

            grouped ??= new Dictionary<Identifier, List<int>>();
            if (!grouped.TryGetValue(typeId, out List<int>? slots))
            {
                slots = new List<int>(2);
                grouped[typeId] = slots;
            }

            slots.Add(GetAllPrefabSlotId(prefab));
        }

        if (grouped != null)
        {
            foreach (KeyValuePair<Identifier, List<int>> kvp in grouped)
            {
                typeMatchSlotsByType[kvp.Key] = kvp.Value.ToArray();
            }
        }

        typeMatchIndexBuilt = true;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Func<AfflictionPrefab, float, Affliction>? GetOrCompileCustomCtorFactory(ConstructorInfo? ctor)
    {
        if (ctor == null || ctor.DeclaringType == null || !typeof(Affliction).IsAssignableFrom(ctor.DeclaringType))
        {
            return null;
        }

        if (customCtorFactories.TryGetValue(ctor, out Func<AfflictionPrefab, float, Affliction>? cached))
        {
            return cached;
        }

        Func<AfflictionPrefab, float, Affliction>? compiled = null;
        try
        {
            ParameterInfo[] parameters = ctor.GetParameters();
            if (parameters.Length == 2
                && parameters[0].ParameterType.IsAssignableFrom(typeof(AfflictionPrefab))
                && parameters[1].ParameterType == typeof(float))
            {
                ParameterExpression prefabParam = Expression.Parameter(typeof(AfflictionPrefab), "prefab");
                ParameterExpression strengthParam = Expression.Parameter(typeof(float), "strength");
                Expression prefabArg = parameters[0].ParameterType == typeof(AfflictionPrefab)
                    ? prefabParam
                    : Expression.Convert(prefabParam, parameters[0].ParameterType);
                NewExpression newExpr = Expression.New(ctor, prefabArg, strengthParam);
                Expression body = ctor.DeclaringType == typeof(Affliction)
                    ? newExpr
                    : Expression.Convert(newExpr, typeof(Affliction));
                compiled = Expression.Lambda<Func<AfflictionPrefab, float, Affliction>>(body, prefabParam, strengthParam).Compile();
            }
        }
        catch
        {
            compiled = null;
        }

        customCtorFactories[ctor] = compiled;
        return compiled;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    internal static Affliction InstantiateFast(in StringAfflictionEntry entry, float strength, Character? source)
    {
        AfflictionPrefab prefab = entry.Prefab!;
        if (entry.UsesStandardAfflictionCtor)
        {
            return new Affliction(prefab, strength) { Source = source };
        }

        Func<AfflictionPrefab, float, Affliction>? factory = entry.CustomCtorFactory;
        if (factory != null)
        {
            Affliction aff = factory(prefab, strength);
            aff.Source = source;
            return aff;
        }

        return prefab.Instantiate(strength, source);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetStringAfflictionEntry(string? id, out StringAfflictionEntry entry)
    {
        if (string.IsNullOrEmpty(id))
        {
            entry = new StringAfflictionEntry(
                Identifier.Empty,
                null,
                null,
                null,
                null,
                -1,
                -1,
                0u,
                -1,
                0f,
                affectsVitality: true,
                canDecreaseOrParalyzeVitality: true,
                canGrantAbilityFlags: true,
                hasResistanceEffects: true,
                targetsHuman: false,
                canFastWrite: false,
                usesStandardAfflictionCtor: false,
                isStunType: false,
                isUltraFastSimpleGlobal: false,
                isUltraFastSimpleLimb: false);
            return false;
        }

        EnsureVitalityCacheFresh();

        if (stringAfflictionCache.TryGetValue(id, out entry))
        {
            AfflictionPrefab? p = entry.Prefab;
            if (p != null && (p.effects?.Count ?? -1) == entry.EffectsCount)
            {
                return true;
            }
        }

        return ResolveStringAfflictionEntrySlow(id, out entry);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ResolveStringAfflictionEntrySlow(string id, out StringAfflictionEntry entry)
    {
        EnsurePrefabCollectionFresh();

        Identifier identifier = GetIdentifier(id);
        AfflictionPrefab? prefab = GetAfflictionPrefab(id);
        if (prefab == null)
        {
            entry = new StringAfflictionEntry(
                identifier,
                null,
                null,
                null,
                null,
                -1,
                -1,
                0u,
                -1,
                0f,
                affectsVitality: true,
                canDecreaseOrParalyzeVitality: true,
                canGrantAbilityFlags: true,
                hasResistanceEffects: true,
                targetsHuman: false,
                canFastWrite: false,
                usesStandardAfflictionCtor: false,
                isStunType: false,
                isUltraFastSimpleGlobal: false,
                isUltraFastSimpleLimb: false);
            return false;
        }

        EnsureTypeMatchIndexBuilt();

        AfflictionPrefabInfo info = GetPrefabInfoUnchecked(prefab);
        int effectsCount = info.EffectsCount;
        int allSlotId = info.AllSlotId;
        int limbSlotId = info.LimbSlotId;
        bool affectsVitality = AffectsVitality(prefab, id);
        bool canDecreaseOrParalyzeVitality = info.CanDecreaseOrParalyzeVitality;
        bool canGrantAbilityFlags = info.CanGrantAbilityFlags;
        bool hasResistance = info.CanGrantResistance;

        bool targetsHuman;
        Identifier[]? targetSpecies = prefab.TargetSpecies;
        if (targetSpecies == null || targetSpecies.Length == 0)
        {
            targetsHuman = true;
        }
        else
        {
            targetsHuman = false;
            Identifier humanSpecies = CharacterPrefab.HumanSpeciesName;
            for (int i = 0; i < targetSpecies.Length; i++)
            {
                if (targetSpecies[i] == humanSpecies)
                {
                    targetsHuman = true;
                    break;
                }
            }
        }

        bool isStunType = prefab.AfflictionType == AfflictionPrefab.StunType;
        bool canFastWrite = targetsHuman
            && prefab.AfflictionType != AfflictionPrefab.EMPType;

        ConstructorInfo? ctor = prefab.constructor;
        bool usesStandardAfflictionCtor = ctor?.DeclaringType == typeof(Affliction);
        bool isHuskType = ctor?.DeclaringType != null && typeof(AfflictionHusk).IsAssignableFrom(ctor.DeclaringType);
        Func<AfflictionPrefab, float, Affliction>? customCtorFactory = usesStandardAfflictionCtor
            ? null
            : GetOrCompileCustomCtorFactory(ctor);

        bool isUltraFastSimpleBase = canFastWrite
            && prefab.Duration == 0f
            && !isStunType
            && !hasResistance
            && !isHuskType;
        bool isUltraFastSimpleGlobal = isUltraFastSimpleBase && !prefab.LimbSpecific;
        bool isUltraFastSimpleLimb = isUltraFastSimpleBase && prefab.LimbSpecific && limbSlotId >= 0;

        typeMatchSlotsByType.TryGetValue(identifier, out int[]? typeMatchAllSlotIds);
        int[]? typeMatchLimbSlotIds = null;
        if (typeMatchAllSlotIds != null)
        {
            int limbMatchCount = 0;
            for (int i = 0; i < typeMatchAllSlotIds.Length; i++)
            {
                if (GetLimbSlotId(typeMatchAllSlotIds[i]) >= 0)
                {
                    limbMatchCount++;
                }
            }

            if (limbMatchCount > 0)
            {
                typeMatchLimbSlotIds = new int[limbMatchCount];
                int dst = 0;
                for (int i = 0; i < typeMatchAllSlotIds.Length; i++)
                {
                    int ls = GetLimbSlotId(typeMatchAllSlotIds[i]);
                    if (ls >= 0)
                    {
                        typeMatchLimbSlotIds[dst++] = ls;
                    }
                }
            }
        }

        entry = new StringAfflictionEntry(
            identifier,
            prefab,
            customCtorFactory,
            typeMatchAllSlotIds,
            typeMatchLimbSlotIds,
            allSlotId,
            limbSlotId,
            info.HotGroupBits,
            effectsCount,
            prefab.MaxStrength,
            affectsVitality,
            canDecreaseOrParalyzeVitality,
            canGrantAbilityFlags,
            hasResistance,
            targetsHuman,
            canFastWrite,
            usesStandardAfflictionCtor,
            isStunType,
            isUltraFastSimpleGlobal,
            isUltraFastSimpleLimb);

        stringAfflictionCache[id] = entry;
        StoreEntryBySlot(allSlotId, in entry);
        return true;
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

        float abilityResistance = charHealth.Character.abilityResistances.Count == 0
            ? 1f
            : charHealth.Character.GetAbilityResistance(prefab);
        return 1f - (1f - resistance) * abilityResistance;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float GetAbilityOnlyResistanceFast(CharacterHealth charHealth, AfflictionPrefab prefab)
    {
        return charHealth.Character.abilityResistances.Count == 0
            ? 0f
            : 1f - charHealth.Character.GetAbilityResistance(prefab);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal static float GetResistanceFromListFast(
        CharacterHealth charHealth,
        List<Affliction> resistanceAfflictions,
        AfflictionPrefab prefab,
        LimbType limbType)
    {
        float resistance = 0f;
        Identifier targetId = prefab.Identifier;
        Identifier targetType = prefab.AfflictionType;
        int count = resistanceAfflictions.Count;

        for (int idx = 0; idx < count; idx++)
        {
            Affliction aff = resistanceAfflictions[idx];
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

        float abilityResistance = charHealth.Character.abilityResistances.Count == 0
            ? 1f
            : charHealth.Character.GetAbilityResistance(prefab);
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
        stringAfflictionCache.Clear();
        if (entriesByAllSlot.Length > 0)
        {
            Array.Clear(entriesByAllSlot, 0, entriesByAllSlot.Length);
        }
        prefabAffectsVitality.Clear();
        prefabInfoMap.Clear();
        typeMatchSlotsByType.Clear();
        typeMatchIndexBuilt = false;
        syncedPrefabsCount = -1;
        sentinelEffectsPrefab = null;
        syncedSentinelEffectsCount = -1;
        allSlotCount = 0;
        limbSlotCount = 0;
        if (allSlotToLimbSlot.Length > 0)
        {
            Array.Fill(allSlotToLimbSlot, -1);
        }
        allSlotEpoch++;
        vitalityListVersion++;
        waveHookFlagsValid = false;
        AllBuiltinConstantsDefault = false;
        WellKnownSlots.Invalidate();
        WellKnownSymptoms.Invalidate();
        NTAfflictionIndex.Invalidate();
        EventHookInspector.InvalidateHarmonyCache();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static CycleHookFlags ComputeCycleHookFlags(IEventService? service)
    {
        return EventHookInspector.ComputeCycleHookFlags(service);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static CycleHookFlags ComputeDamageCycleHookFlags(IEventService? service)
    {
        return EventHookInspector.ComputeDamageCycleHookFlags(service);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void RefreshWaveHookFlags(IEventService? service)
    {
        WaveHookFlags = EventHookInspector.ComputeCycleHookFlags(service);
        waveHookFlagsValid = true;
        RefreshAllBuiltinConstantsDefault();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static CycleHookFlags GetCycleHookFlagsForBeginCycle(IEventService? service, bool forDamage = false)
    {
        if (UseWaveHookFlags && waveHookFlagsValid)
        {
            return WaveHookFlags;
        }

        if (forDamage && !UseWaveHookFlags)
        {
            return EventHookInspector.ComputeDamageCycleHookFlags(service);
        }

        CycleHookFlags flags = EventHookInspector.ComputeCycleHookFlags(service);
        if (UseWaveHookFlags)
        {
            WaveHookFlags = flags;
            waveHookFlagsValid = true;
        }

        return flags;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool HasEventSubscribers(IEventService? service, string eventName)
    {
        return EventHookInspector.HasEventSubscribers(service, eventName);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool HasApplyAfflictionHooks()
    {
        return EventHookInspector.HasApplyAfflictionHooks(LuaCsSetup.Instance?.EventService);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool HasApplyAfflictionHooks(IEventService? service)
    {
        return EventHookInspector.HasApplyAfflictionHooks(service);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool HasThirdPartyApplyAfflictionPatch(IEventService? service)
    {
        return EventHookInspector.HasThirdPartyApplyAfflictionPatch(service);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool HasReduceAfflictionHooks(IEventService? service)
    {
        return EventHookInspector.HasReduceAfflictionHooks(service);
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

    internal static int AfflictionIndexEpoch
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => NTAfflictionIndex.IndexEpoch;
    }

    internal static int ConstantSlotEstimate
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => NTAfflictionIndex.ConstantSlotEstimate;
    }

    internal static bool HasDuplicateConstant
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => NTAfflictionIndex.HasDuplicateConstant;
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
        private static int indexEpoch = 1;

        internal static int IndexEpoch
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => indexEpoch;
        }

        private static readonly Dictionary<AfflictionPrefab, NTAfflictions.NTAfflictionPrefab?> prefabToNT =
            new(ReferenceEqualityComparer.Instance);
        private static readonly HashSet<string> constantIds = new(StringComparer.Ordinal);

        internal static SlotEntry[] Slots = Array.Empty<SlotEntry>();
        internal static ConstantEntry[] Constants = Array.Empty<ConstantEntry>();
        internal static int SlotCount;
        internal static int ConstantSlotEstimate;
        internal static bool HasDuplicateConstant;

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
                entry.ConstIndex,
                indicatorLimb,
                entry.LimbSpecific,
                hasXmlPrefab: true,
                entry.IsDefaultBurnManager,
                entry.BuiltinConstKind);

            if ((uint)entry.SlotId < (uint)Slots.Length)
            {
                ref SlotEntry slot = ref Slots[entry.SlotId];
                slot.Prefab.XmlAllSlotId = GetAllPrefabSlotId(xmlPrefab);
                slot.Prefab.XmlAllSlotEpoch = allSlotEpoch;
                slot = new SlotEntry(
                    slot.Id,
                    slot.Prefab,
                    xmlPrefab,
                    slot.Identifier,
                    indicatorLimb,
                    NormalizeLimbTypeFast(indicatorLimb),
                    slot.IsConst,
                    slot.ConstIndex);

                if (string.Equals(xmlPrefab.Identifier.Value, slot.Id, StringComparison.Ordinal))
                {
                    prefabToNT[xmlPrefab] = slot.Prefab;
                    if (prefabInfoMap.TryGetValue(xmlPrefab, out AfflictionPrefabInfo? info))
                    {
                        info.NtIndexEpoch = -1;
                    }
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
            int nextSymptomBit = 0;

            foreach (var kvp in registry)
            {
                string id = kvp.Key;
                NTAfflictions.NTAfflictionPrefab ntPrefab = kvp.Value;
                ntPrefab.SlotId = nextSlot;
                ntPrefab.SymptomBit = ntPrefab.Symptom ? nextSymptomBit++ : -1;

                Identifier identifier = GetIdentifier(id);
                AfflictionPrefab? xmlPrefab = GetAfflictionPrefab(id);
                if (xmlPrefab != null)
                {
                    ntPrefab.XmlAllSlotId = GetAllPrefabSlotId(xmlPrefab);
                    ntPrefab.XmlAllSlotEpoch = allSlotEpoch;
                }
                else
                {
                    ntPrefab.XmlAllSlotId = -1;
                    ntPrefab.XmlAllSlotEpoch = -1;
                }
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
                    isConst,
                    constIndex: -1);

                if (xmlPrefab != null && string.Equals(xmlPrefab.Identifier.Value, id, StringComparison.Ordinal))
                {
                    prefabToNT[xmlPrefab] = ntPrefab;
                }

                nextSlot++;
            }

            var constEntries = new List<ConstantEntry>(constList.Count);
            int estimate = 0;
            int limbCount = HF.LimbsToCheck.Count;
            bool hasDuplicateConst = false;

            for (int i = 0; i < constList.Count; i++)
            {
                string affId = constList[i];
                if (!registry.TryGetValue(affId, out NTAfflictions.NTAfflictionPrefab? ntPrefab))
                {
                    continue;
                }

                int slotId = ntPrefab.SlotId;
                ref SlotEntry slot = ref slots[slotId];
                int constIdx = constEntries.Count;
                if (slot.ConstIndex >= 0)
                {
                    hasDuplicateConst = true;
                }
                else
                {
                    slot = new SlotEntry(
                        slot.Id,
                        slot.Prefab,
                        slot.XmlPrefab,
                        slot.Identifier,
                        slot.IndicatorLimb,
                        slot.NormalizedIndicatorLimb,
                        slot.IsConst,
                        constIdx);
                }

                bool hasXml = slot.XmlPrefab != null;
                bool isDefaultBurnManager = string.Equals(affId, "burnmanager", StringComparison.Ordinal)
                    && NTAfflictionsToAdd.DefaultBurnManagerAction != null
                    && ReferenceEquals(ntPrefab.UpdateAction, NTAfflictionsToAdd.DefaultBurnManagerAction);
                byte builtinConstKind = ntPrefab.BuiltinConstKind != 0
                    && ReferenceEquals(ntPrefab.UpdateAction, ntPrefab.BuiltinDefaultAction)
                    && !ntPrefab.DelayLimbUpdates
                    ? ntPrefab.BuiltinConstKind
                    : (byte)0;

                constEntries.Add(new ConstantEntry(
                    affId,
                    ntPrefab,
                    slotId,
                    constIdx,
                    slot.IndicatorLimb,
                    ntPrefab.LimbSpecific,
                    hasXml,
                    isDefaultBurnManager,
                    builtinConstKind));

                estimate += ntPrefab.LimbSpecific ? limbCount : 1;
            }

            Slots = slots;
            SlotCount = nextSlot;
            Constants = constEntries.Count > 0 ? constEntries.ToArray() : Array.Empty<ConstantEntry>();
            ConstantSlotEstimate = estimate;
            HasDuplicateConstant = hasDuplicateConst;

            builtVersion = cacheVersion;
            builtRegistryCount = registry.Count;
            builtConstCount = constList.Count;
            indexEpoch++;
            RefreshAllBuiltinConstantsDefault();
        }
    }

    private static class EventHookInspector
    {
        private static readonly bool reflectionReady;
        private static readonly FieldInfo? subscribersField;
        private static readonly FieldInfo? legacySubscribersField;
        private static readonly FieldInfo? aliasEventFactoryField;
        private static readonly FieldInfo? subscribedDispatchersField;
        private static readonly FieldInfo? luaPatcherField;
        private static readonly FieldInfo? aliasItem1Field;
        private static readonly ConstructorInfo? typeStringKeyStringCtor;
        private static readonly object? applyAfflictionTypeKey;
        private static readonly object? applyAfflictionStringKey;
        private static readonly object? preHookKey;
        private static readonly object? updateStatsKey;
        private static readonly object? fetchAfflictionsKey;
        private static readonly object? updateAfflictionsKey;
        private static readonly object? updateSymptomsKey;
        private static readonly object? postHookKey;

        private static readonly FieldInfo? patcherRegisteredField;
        private static readonly FieldInfo? patcherCompatPrefixField;
        private static readonly FieldInfo? patcherCompatPostfixField;

        private static readonly MethodInfo? miApplyAffliction;
        private static readonly MethodInfo? miAddLimbAfflictionLimb;
        private static readonly MethodInfo? miAddLimbAfflictionCore;
        private static readonly MethodInfo? miAddAffliction;
        private static readonly MethodInfo? miReduceAfflictionOnLimb;
        private static readonly MethodInfo? miReduceMatchingAfflictions;
        private static readonly MethodInfo? miRecalculateVitality;
        private static readonly MethodInfo? miCalculateVitality;
        private static readonly bool harmonyMethodsResolved;
        private static readonly bool harmonyReduceMethodsResolved;
        private static readonly bool harmonyVitalityMethodsResolved;
        private static readonly Func<ConcurrentDictionary<IEventService, IEventService>, bool>? dispatchersAreAllBucketsEmpty;
        private static readonly Func<object, bool>? subscribersOuterIsEmpty;
        private static readonly Func<object, bool>? legacyOuterIsEmpty;
        private static readonly Func<object, bool>? aliasOuterIsEmpty;
        private static readonly Func<object, bool>? subscribersBucketIsEmpty;
        private static readonly Func<object, bool>? legacyBucketIsEmpty;
        private static readonly Func<object, bool>? patcherRegIsEmpty;
        private static readonly Func<object, bool>? patcherPrefixIsEmpty;
        private static readonly Func<object, bool>? patcherPostfixIsEmpty;

        private static readonly Dictionary<string, object> eventNameKeyCache = new(StringComparer.Ordinal);

        private static EventService? cachedEventService;
        private static IDictionary? cachedSubscribersDict;
        private static IDictionary? cachedLegacyDict;
        private static IDictionary? cachedAliasDict;
        private static ConcurrentDictionary<IEventService, IEventService>? cachedDispatchersDict;
        private static ICollection? cachedPatcherReg;
        private static ICollection? cachedPatcherPrefix;
        private static ICollection? cachedPatcherPostfix;

        private static bool harmonyChecked;
        private static bool harmonyHasThirdPartyPatch;
        private static bool harmonyHasReduceAfflictionPatch;
        private static bool harmonyHasRecalculateVitalityPatch;
        private static int harmonyCheckedPatcherWatermark = -1;

        static EventHookInspector()
        {
            const BindingFlags PrivInst = BindingFlags.Instance | BindingFlags.NonPublic;
            const BindingFlags AnyInst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            try
            {
                Type healthType = typeof(CharacterHealth);
                miApplyAffliction = healthType.GetMethod(
                    "ApplyAffliction",
                    AnyInst,
                    null,
                    new[] { typeof(Limb), typeof(Affliction), typeof(bool), typeof(bool), typeof(bool) },
                    null);
                miAddLimbAfflictionLimb = healthType.GetMethod(
                    "AddLimbAffliction",
                    AnyInst,
                    null,
                    new[] { typeof(Limb), typeof(Affliction), typeof(bool), typeof(bool) },
                    null);
                miAddLimbAfflictionCore = healthType.GetMethod(
                    "AddLimbAffliction",
                    AnyInst,
                    null,
                    new[] { typeof(CharacterHealth.LimbHealth), typeof(Limb), typeof(Affliction), typeof(bool), typeof(bool) },
                    null);
                miAddAffliction = healthType.GetMethod(
                    "AddAffliction",
                    AnyInst,
                    null,
                    new[] { typeof(Affliction), typeof(bool) },
                    null);
                miReduceAfflictionOnLimb = healthType.GetMethod(
                    "ReduceAfflictionOnLimb",
                    AnyInst,
                    null,
                    new[] { typeof(Limb), typeof(Identifier), typeof(float), typeof(ActionType?), typeof(Character) },
                    null);
                miReduceMatchingAfflictions = healthType.GetMethod(
                    "ReduceMatchingAfflictions",
                    AnyInst,
                    null,
                    new[] { typeof(float), typeof(ActionType?), typeof(Character) },
                    null);
                miRecalculateVitality = healthType.GetMethod(
                    "RecalculateVitality",
                    AnyInst,
                    null,
                    Type.EmptyTypes,
                    null);
                miCalculateVitality = healthType.GetMethod(
                    "CalculateVitality",
                    AnyInst,
                    null,
                    Type.EmptyTypes,
                    null);

                harmonyMethodsResolved = miApplyAffliction != null
                    && miAddLimbAfflictionLimb != null
                    && miAddLimbAfflictionCore != null
                    && miAddAffliction != null;

                harmonyReduceMethodsResolved = miReduceAfflictionOnLimb != null
                    && miReduceMatchingAfflictions != null;

                harmonyVitalityMethodsResolved = miRecalculateVitality != null
                    && miCalculateVitality != null;

                Type eventServiceType = typeof(EventService);
                subscribersField = eventServiceType.GetField("_subscribers", PrivInst);
                legacySubscribersField = eventServiceType.GetField("_luaLegacyEventsSubscribers", PrivInst);
                aliasEventFactoryField = eventServiceType.GetField("_luaAliasEventFactory", PrivInst);
                subscribedDispatchersField = eventServiceType.GetField("_subscribedEventDispatchers", PrivInst);
                luaPatcherField = eventServiceType.GetField("_luaPatcher", PrivInst);

                dispatchersAreAllBucketsEmpty = BuildTypedConcurrentDictAreAllBucketsEmpty<IEventService, IEventService>();
                subscribersOuterIsEmpty = BuildOuterDictIsEmpty(subscribersField);
                legacyOuterIsEmpty = BuildOuterDictIsEmpty(legacySubscribersField);
                aliasOuterIsEmpty = BuildOuterDictIsEmpty(aliasEventFactoryField);
                subscribersBucketIsEmpty = BuildBucketIsEmpty(subscribersField);
                legacyBucketIsEmpty = BuildBucketIsEmpty(legacySubscribersField);

                Type? typeStringKeyType = eventServiceType.GetNestedType("TypeStringKey", BindingFlags.NonPublic);
                ConstructorInfo? typeCtor = typeStringKeyType?.GetConstructor(new[] { typeof(Type) });
                typeStringKeyStringCtor = typeStringKeyType?.GetConstructor(new[] { typeof(string) });

                if (aliasEventFactoryField != null && aliasEventFactoryField.FieldType.IsGenericType)
                {
                    Type[] args = aliasEventFactoryField.FieldType.GetGenericArguments();
                    if (args.Length == 2)
                    {
                        aliasItem1Field = args[1].GetField("Item1");
                    }
                }

                Type? luaPatcherType = eventServiceType.Assembly.GetType("Barotrauma.LuaCs.LuaPatcherService");
                if (luaPatcherType != null)
                {
                    patcherRegisteredField = luaPatcherType.GetField("registeredPatches", PrivInst);
                    patcherCompatPrefixField = luaPatcherType.GetField("compatHookPrefixMethods", PrivInst);
                    patcherCompatPostfixField = luaPatcherType.GetField("compatHookPostfixMethods", PrivInst);
                    patcherRegIsEmpty = BuildOuterDictIsEmpty(patcherRegisteredField);
                    patcherPrefixIsEmpty = BuildOuterDictIsEmpty(patcherCompatPrefixField);
                    patcherPostfixIsEmpty = BuildOuterDictIsEmpty(patcherCompatPostfixField);
                }

                if (subscribersField != null
                    && legacySubscribersField != null
                    && aliasEventFactoryField != null
                    && subscribedDispatchersField != null
                    && typeCtor != null
                    && typeStringKeyStringCtor != null)
                {
                    applyAfflictionTypeKey = typeCtor.Invoke(new object[] { typeof(IEventCharacterApplyAffliction) });
                    applyAfflictionStringKey = typeStringKeyStringCtor.Invoke(new object[] { "character.applyAffliction" });
                    preHookKey = typeStringKeyStringCtor.Invoke(new object[] { "Neurotrauma.HumanUpdate.PreHook" });
                    updateStatsKey = typeStringKeyStringCtor.Invoke(new object[] { "Neurotrauma.HumanUpdate.UpdateStats" });
                    fetchAfflictionsKey = typeStringKeyStringCtor.Invoke(new object[] { "Neurotrauma.HumanUpdate.FetchAfflictions" });
                    updateAfflictionsKey = typeStringKeyStringCtor.Invoke(new object[] { "Neurotrauma.HumanUpdate.UpdateAfflictions" });
                    updateSymptomsKey = typeStringKeyStringCtor.Invoke(new object[] { "Neurotrauma.HumanUpdate.UpdateSymptoms" });
                    postHookKey = typeStringKeyStringCtor.Invoke(new object[] { "Neurotrauma.HumanUpdate.PostHook" });
                    reflectionReady = applyAfflictionTypeKey != null
                        && applyAfflictionStringKey != null
                        && preHookKey != null
                        && updateStatsKey != null
                        && fetchAfflictionsKey != null
                        && updateAfflictionsKey != null
                        && updateSymptomsKey != null
                        && postHookKey != null;
                }
            }
            catch
            {
                reflectionReady = false;
                harmonyMethodsResolved = false;
                harmonyReduceMethodsResolved = false;
                harmonyVitalityMethodsResolved = false;
            }
        }

        internal static void InvalidateHarmonyCache()
        {
            harmonyChecked = false;
            harmonyCheckedPatcherWatermark = -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool EnsureServiceBound(EventService eventService)
        {
            if (ReferenceEquals(cachedEventService, eventService))
            {
                return cachedSubscribersDict != null && cachedLegacyDict != null && cachedDispatchersDict != null;
            }

            return BindServiceSlow(eventService);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool BindServiceSlow(EventService eventService)
        {
            cachedEventService = eventService;
            cachedSubscribersDict = subscribersField?.GetValue(eventService) as IDictionary;
            cachedLegacyDict = legacySubscribersField?.GetValue(eventService) as IDictionary;
            cachedAliasDict = aliasEventFactoryField?.GetValue(eventService) as IDictionary;
            cachedDispatchersDict = subscribedDispatchersField?.GetValue(eventService) as ConcurrentDictionary<IEventService, IEventService>;

            object? patcherObj = luaPatcherField?.GetValue(eventService);
            if (patcherObj != null)
            {
                cachedPatcherReg = patcherRegisteredField?.GetValue(patcherObj) as ICollection;
                cachedPatcherPrefix = patcherCompatPrefixField?.GetValue(patcherObj) as ICollection;
                cachedPatcherPostfix = patcherCompatPostfixField?.GetValue(patcherObj) as ICollection;
            }
            else
            {
                cachedPatcherReg = null;
                cachedPatcherPrefix = null;
                cachedPatcherPostfix = null;
            }

            harmonyChecked = false;
            harmonyCheckedPatcherWatermark = -1;

            return cachedSubscribersDict != null && cachedLegacyDict != null && cachedDispatchersDict != null;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static object GetOrCreateStringKey(string eventName)
        {
            if (eventNameKeyCache.TryGetValue(eventName, out object? key))
            {
                return key;
            }

            return CreateStringKeySlow(eventName);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static object CreateStringKeySlow(string eventName)
        {
            object key = typeStringKeyStringCtor!.Invoke(new object[] { eventName });
            eventNameKeyCache[eventName] = key;
            return key;
        }

        private static Func<ConcurrentDictionary<TKey, TValue>, bool>? BuildTypedConcurrentDictAreAllBucketsEmpty<TKey, TValue>()
            where TKey : notnull
        {
            try
            {
                Type dictType = typeof(ConcurrentDictionary<TKey, TValue>);
                MethodInfo? method = dictType.GetMethod(
                    "AreAllBucketsEmpty",
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null);
                if (method == null || method.ReturnType != typeof(bool))
                {
                    return null;
                }

                ParameterExpression dictParam = Expression.Parameter(dictType, "dict");
                return Expression.Lambda<Func<ConcurrentDictionary<TKey, TValue>, bool>>(
                    Expression.Call(dictParam, method),
                    dictParam).Compile();
            }
            catch
            {
                return null;
            }
        }

        private static Func<object, bool>? BuildOuterDictIsEmpty(FieldInfo? outerDictField)
        {
            try
            {
                if (outerDictField == null || !outerDictField.FieldType.IsGenericType)
                {
                    return null;
                }

                Type dictType = outerDictField.FieldType;
                if (dictType.GetGenericTypeDefinition() != typeof(ConcurrentDictionary<,>))
                {
                    return null;
                }

                MethodInfo? method = dictType.GetMethod(
                    "AreAllBucketsEmpty",
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null);
                if (method == null || method.ReturnType != typeof(bool))
                {
                    return null;
                }

                ParameterExpression objParam = Expression.Parameter(typeof(object), "dict");
                return Expression.Lambda<Func<object, bool>>(
                    Expression.Call(Expression.Convert(objParam, dictType), method),
                    objParam).Compile();
            }
            catch
            {
                return null;
            }
        }

        private static Func<object, bool>? BuildBucketIsEmpty(FieldInfo? outerDictField)
        {
            try
            {
                if (outerDictField == null || !outerDictField.FieldType.IsGenericType)
                {
                    return null;
                }

                Type[] outerArgs = outerDictField.FieldType.GetGenericArguments();
                if (outerArgs.Length != 2)
                {
                    return null;
                }

                Type bucketType = outerArgs[1];
                if (!bucketType.IsGenericType || bucketType.GetGenericTypeDefinition() != typeof(ConcurrentDictionary<,>))
                {
                    return null;
                }

                MethodInfo? method = bucketType.GetMethod(
                    "AreAllBucketsEmpty",
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null);
                if (method == null || method.ReturnType != typeof(bool))
                {
                    return null;
                }

                ParameterExpression objParam = Expression.Parameter(typeof(object), "bucket");
                return Expression.Lambda<Func<object, bool>>(
                    Expression.Call(Expression.Convert(objParam, bucketType), method),
                    objParam).Compile();
            }
            catch
            {
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsDispatchersEmpty(ConcurrentDictionary<IEventService, IEventService> dict)
        {
            Func<ConcurrentDictionary<IEventService, IEventService>, bool>? fast = dispatchersAreAllBucketsEmpty;
            return fast != null ? fast(dict) : dict.IsEmpty;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool HasNonEmptyBucket(object? bucket, Func<object, bool>? fastIsEmpty)
        {
            if (bucket == null)
            {
                return false;
            }

            if (fastIsEmpty != null)
            {
                return !fastIsEmpty(bucket);
            }

            return bucket is ICollection coll && coll.Count > 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool HasSubscribersForKeyNoDispatchers(object keyObj)
        {
            if (HasNonEmptyBucket(cachedLegacyDict![keyObj], legacyBucketIsEmpty))
            {
                return true;
            }

            if (HasNonEmptyBucket(cachedSubscribersDict![keyObj], subscribersBucketIsEmpty))
            {
                return true;
            }

            if (cachedAliasDict != null && aliasItem1Field != null)
            {
                object? aliasTuple = cachedAliasDict[keyObj];
                if (aliasTuple != null)
                {
                    object? targetKey = aliasItem1Field.GetValue(aliasTuple);
                    if (targetKey != null && HasNonEmptyBucket(cachedSubscribersDict[targetKey], subscribersBucketIsEmpty))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        internal static CycleHookFlags ComputeDamageCycleHookFlags(IEventService? service)
        {
            const CycleHookFlags ConservativeHumanUpdateFlags =
                CycleHookFlags.PreHook
                | CycleHookFlags.UpdateStats
                | CycleHookFlags.FetchAfflictions
                | CycleHookFlags.UpdateAfflictions
                | CycleHookFlags.UpdateSymptoms
                | CycleHookFlags.PostHook;

            CycleHookFlags flags = ConservativeHumanUpdateFlags;

            int watermark = GetPatcherWatermark(service);
            if (!harmonyChecked || watermark != harmonyCheckedPatcherWatermark)
            {
                RecomputeHarmonyPatchState(watermark);
            }

            if (harmonyHasThirdPartyPatch)
            {
                flags |= CycleHookFlags.ApplyAffliction;
            }

            if (harmonyHasReduceAfflictionPatch)
            {
                flags |= CycleHookFlags.ReduceAffliction;
            }

            if (harmonyHasRecalculateVitalityPatch)
            {
                flags |= CycleHookFlags.RecalculateVitality;
            }

            if ((flags & CycleHookFlags.ApplyAffliction) != 0)
            {
                return flags;
            }

            if (!reflectionReady || service is not EventService eventService || !EnsureServiceBound(eventService))
            {
                return flags | CycleHookFlags.ApplyAffliction;
            }

            if (!IsDispatchersEmpty(cachedDispatchersDict!))
            {
                return flags | CycleHookFlags.ApplyAffliction;
            }

            bool subsEmpty = subscribersOuterIsEmpty != null && subscribersOuterIsEmpty(cachedSubscribersDict!);
            bool legacyEmpty = legacyOuterIsEmpty != null && legacyOuterIsEmpty(cachedLegacyDict!);
            if (subsEmpty && legacyEmpty)
            {
                return flags;
            }

            if ((!subsEmpty && HasNonEmptyBucket(cachedSubscribersDict![applyAfflictionTypeKey!], subscribersBucketIsEmpty))
                || (!legacyEmpty && HasNonEmptyBucket(cachedLegacyDict![applyAfflictionStringKey!], legacyBucketIsEmpty)))
            {
                flags |= CycleHookFlags.ApplyAffliction;
            }

            return flags;
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        internal static CycleHookFlags ComputeCycleHookFlags(IEventService? service)
        {
            CycleHookFlags flags = CycleHookFlags.None;

            int watermark = GetPatcherWatermark(service);
            if (!harmonyChecked || watermark != harmonyCheckedPatcherWatermark)
            {
                RecomputeHarmonyPatchState(watermark);
            }

            if (harmonyHasThirdPartyPatch)
            {
                flags |= CycleHookFlags.ApplyAffliction;
            }

            if (harmonyHasReduceAfflictionPatch)
            {
                flags |= CycleHookFlags.ReduceAffliction;
            }

            if (harmonyHasRecalculateVitalityPatch)
            {
                flags |= CycleHookFlags.RecalculateVitality;
            }

            const CycleHookFlags AllEventServiceHooks =
                CycleHookFlags.PreHook
                | CycleHookFlags.UpdateStats
                | CycleHookFlags.FetchAfflictions
                | CycleHookFlags.UpdateAfflictions
                | CycleHookFlags.UpdateSymptoms
                | CycleHookFlags.PostHook
                | CycleHookFlags.ApplyAffliction;

            if (!reflectionReady || service is not EventService eventService || !EnsureServiceBound(eventService))
            {
                return flags | AllEventServiceHooks;
            }

            if (!IsDispatchersEmpty(cachedDispatchersDict!))
            {
                return flags | AllEventServiceHooks;
            }

            bool subsEmpty = subscribersOuterIsEmpty != null && subscribersOuterIsEmpty(cachedSubscribersDict!);
            bool legacyEmpty = legacyOuterIsEmpty != null && legacyOuterIsEmpty(cachedLegacyDict!);
            if (subsEmpty && legacyEmpty)
            {
                return flags;
            }

            bool aliasEmpty = cachedAliasDict == null || subsEmpty || (aliasOuterIsEmpty != null && aliasOuterIsEmpty(cachedAliasDict));

            if (HasSubscribersForKeyFast(preHookKey!, subsEmpty, legacyEmpty, aliasEmpty))
            {
                flags |= CycleHookFlags.PreHook;
            }

            if (HasSubscribersForKeyFast(updateStatsKey!, subsEmpty, legacyEmpty, aliasEmpty))
            {
                flags |= CycleHookFlags.UpdateStats;
            }

            if (HasSubscribersForKeyFast(fetchAfflictionsKey!, subsEmpty, legacyEmpty, aliasEmpty))
            {
                flags |= CycleHookFlags.FetchAfflictions;
            }

            if (HasSubscribersForKeyFast(updateAfflictionsKey!, subsEmpty, legacyEmpty, aliasEmpty))
            {
                flags |= CycleHookFlags.UpdateAfflictions;
            }

            if (HasSubscribersForKeyFast(updateSymptomsKey!, subsEmpty, legacyEmpty, aliasEmpty))
            {
                flags |= CycleHookFlags.UpdateSymptoms;
            }

            if (HasSubscribersForKeyFast(postHookKey!, subsEmpty, legacyEmpty, aliasEmpty))
            {
                flags |= CycleHookFlags.PostHook;
            }

            if ((flags & CycleHookFlags.ApplyAffliction) == 0)
            {
                if ((!subsEmpty && HasNonEmptyBucket(cachedSubscribersDict![applyAfflictionTypeKey!], subscribersBucketIsEmpty))
                    || (!legacyEmpty && HasNonEmptyBucket(cachedLegacyDict![applyAfflictionStringKey!], legacyBucketIsEmpty)))
                {
                    flags |= CycleHookFlags.ApplyAffliction;
                }
            }

            return flags;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool HasSubscribersForKeyFast(object keyObj, bool subsEmpty, bool legacyEmpty, bool aliasEmpty)
        {
            if (!legacyEmpty && HasNonEmptyBucket(cachedLegacyDict![keyObj], legacyBucketIsEmpty))
            {
                return true;
            }

            if (!subsEmpty && HasNonEmptyBucket(cachedSubscribersDict![keyObj], subscribersBucketIsEmpty))
            {
                return true;
            }

            if (!aliasEmpty && aliasItem1Field != null)
            {
                object? aliasTuple = cachedAliasDict![keyObj];
                if (aliasTuple != null)
                {
                    object? targetKey = aliasItem1Field.GetValue(aliasTuple);
                    if (targetKey != null && HasNonEmptyBucket(cachedSubscribersDict![targetKey], subscribersBucketIsEmpty))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        internal static bool HasEventSubscribers(IEventService? service, string eventName)
        {
            if (!reflectionReady || service is not EventService eventService || string.IsNullOrEmpty(eventName))
            {
                return true;
            }

            if (!EnsureServiceBound(eventService))
            {
                return true;
            }

            if (!IsDispatchersEmpty(cachedDispatchersDict!))
            {
                return true;
            }

            return HasSubscribersForKeyNoDispatchers(GetOrCreateStringKey(eventName));
        }

        internal static bool HasApplyAfflictionHooks(IEventService? service)
        {
            if (HasThirdPartyApplyAfflictionPatch(service))
            {
                return true;
            }

            if (!reflectionReady || service is not EventService eventService)
            {
                return true;
            }

            if (!EnsureServiceBound(eventService))
            {
                return true;
            }

            if (!IsDispatchersEmpty(cachedDispatchersDict!))
            {
                return true;
            }

            if (HasNonEmptyBucket(cachedSubscribersDict![applyAfflictionTypeKey!], subscribersBucketIsEmpty))
            {
                return true;
            }

            if (HasNonEmptyBucket(cachedLegacyDict![applyAfflictionStringKey!], legacyBucketIsEmpty))
            {
                return true;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetCollectionCountFast(ICollection? coll, Func<object, bool>? fastIsEmpty)
        {
            if (coll == null)
            {
                return 0;
            }

            if (fastIsEmpty != null && fastIsEmpty(coll))
            {
                return 0;
            }

            return coll.Count;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetPatcherWatermark(IEventService? service)
        {
            if (reflectionReady && service is EventService eventService && EnsureServiceBound(eventService))
            {
                return GetCollectionCountFast(cachedPatcherReg, patcherRegIsEmpty)
                    + GetCollectionCountFast(cachedPatcherPrefix, patcherPrefixIsEmpty)
                    + GetCollectionCountFast(cachedPatcherPostfix, patcherPostfixIsEmpty);
            }

            return 0;
        }

        internal static bool HasThirdPartyApplyAfflictionPatch(IEventService? service)
        {
            if (!harmonyMethodsResolved)
            {
                return true;
            }

            int watermark = GetPatcherWatermark(service);
            if (harmonyChecked && watermark == harmonyCheckedPatcherWatermark)
            {
                return harmonyHasThirdPartyPatch;
            }

            RecomputeHarmonyPatchState(watermark);
            return harmonyHasThirdPartyPatch;
        }

        internal static bool HasReduceAfflictionHooks(IEventService? service)
        {
            if (!harmonyReduceMethodsResolved)
            {
                return true;
            }

            int watermark = GetPatcherWatermark(service);
            if (harmonyChecked && watermark == harmonyCheckedPatcherWatermark)
            {
                return harmonyHasReduceAfflictionPatch;
            }

            RecomputeHarmonyPatchState(watermark);
            return harmonyHasReduceAfflictionPatch;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RecomputeHarmonyPatchState(int watermark)
        {
            harmonyHasThirdPartyPatch = !harmonyMethodsResolved
                || HasAnyPatch(miApplyAffliction!)
                || HasAnyPatch(miAddLimbAfflictionLimb!)
                || HasAnyPatch(miAddAffliction!)
                || HasNonLuaCsCorePatch(miAddLimbAfflictionCore!);

            harmonyHasReduceAfflictionPatch = !harmonyReduceMethodsResolved
                || HasAnyPatch(miReduceAfflictionOnLimb!)
                || HasAnyPatch(miReduceMatchingAfflictions!);

            harmonyHasRecalculateVitalityPatch = !harmonyVitalityMethodsResolved
                || HasAnyPatch(miRecalculateVitality!)
                || HasAnyPatch(miCalculateVitality!);

            harmonyCheckedPatcherWatermark = watermark;
            harmonyChecked = true;
        }

        private static bool HasAnyPatch(MethodInfo method)
        {
            Patches? info = Harmony.GetPatchInfo(method);
            if (info == null)
            {
                return false;
            }

            return info.Prefixes.Count > 0
                || info.Postfixes.Count > 0
                || info.Transpilers.Count > 0
                || info.Finalizers.Count > 0
                || info.ILManipulators.Count > 0;
        }

        private static bool HasNonLuaCsCorePatch(MethodInfo method)
        {
            Patches? info = Harmony.GetPatchInfo(method);
            if (info == null)
            {
                return false;
            }

            if (info.Postfixes.Count > 0
                || info.Transpilers.Count > 0
                || info.Finalizers.Count > 0
                || info.ILManipulators.Count > 0)
            {
                return true;
            }

            for (int i = 0; i < info.Prefixes.Count; i++)
            {
                MethodInfo? pm = info.Prefixes[i].PatchMethod;
                if (pm == null
                    || !string.Equals(pm.Name, "CharacterHealth_AddLimbAffliction_Pre", StringComparison.Ordinal)
                    || !string.Equals(pm.DeclaringType?.FullName, "Barotrauma.LuaCs.HarmonyEventPatchesService", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
