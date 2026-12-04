using Barotrauma.Items.Components;
using FarseerPhysics.Dynamics;

namespace Neurotrauma;

public static class OnDamaged
{
    public static readonly Dictionary<string, Action<Character, float, LimbType>> OnDamagedMethods = new();

    public static readonly List<Func<CharacterHealth, List<Affliction>, Limb, List<Affliction>>> ModifyingOnDamagedHooks = new();

    public static readonly List<Action<CharacterHealth, AttackResult, Limb>> OnDamagedHooks = new();

    private static readonly Identifier DeepDivingId = NTPerfCache.GetIdentifier("deepdiving");
    private static readonly Identifier DeepDivingLargeId = NTPerfCache.GetIdentifier("deepdivinglarge");
    private static readonly Identifier SmallItemId = NTPerfCache.GetIdentifier("smallitem");

    private static readonly Func<Dictionary<string, Action<Character, float, LimbType>>, int>? onDamagedDictVersionGetter =
        NTPerfCache.BuildDictIntFieldGetter<string, Action<Character, float, LimbType>>("_version");
    private static Action<Character, float, LimbType>?[] onDamagedByAllSlot = Array.Empty<Action<Character, float, LimbType>?>();
    private static int cachedOnDamagedDictVer = -1;
    private static int cachedOnDamagedCount = -1;
    private static int cachedOnDamagedAllSlotEpoch = -1;
    private static bool cachedOnDamagedComplete;

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static Action<Character, float, LimbType>?[]? GetOnDamagedDispatchTable(out bool complete)
    {
        Func<Dictionary<string, Action<Character, float, LimbType>>, int>? verGetter = onDamagedDictVersionGetter;
        if (verGetter == null)
        {
            complete = false;
            return null;
        }

        int ver = verGetter(OnDamagedMethods);
        int count = OnDamagedMethods.Count;
        int epoch = NTPerfCache.AllSlotEpoch;
        if (ver != cachedOnDamagedDictVer || count != cachedOnDamagedCount || epoch != cachedOnDamagedAllSlotEpoch)
        {
            RebuildOnDamagedDispatchTable(ver, count, epoch);
        }

        complete = cachedOnDamagedComplete;
        return onDamagedByAllSlot;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RebuildOnDamagedDispatchTable(int ver, int count, int epoch)
    {
        bool allResolved = true;
        Action<Character, float, LimbType>?[] table = onDamagedByAllSlot;
        if (table.Length > 0)
        {
            Array.Clear(table, 0, table.Length);
        }

        if (count > 0)
        {
            foreach (KeyValuePair<string, Action<Character, float, LimbType>> kvp in OnDamagedMethods)
            {
                AfflictionPrefab? prefab = NTPerfCache.GetAfflictionPrefab(kvp.Key);
                if (prefab == null)
                {
                    allResolved = false;
                    continue;
                }

                int slot = NTPerfCache.GetAllPrefabSlotId(prefab);
                if (slot < 0)
                {
                    allResolved = false;
                    continue;
                }

                if (slot >= table.Length)
                {
                    int newLen = table.Length == 0 ? Math.Max(NTPerfCache.AllSlotCount, 256) : table.Length;
                    while (newLen <= slot)
                    {
                        newLen *= 2;
                    }
                    Array.Resize(ref table, newLen);
                }

                table[slot] = kvp.Value;
            }
        }

        onDamagedByAllSlot = table;
        cachedOnDamagedDictVer = ver;
        cachedOnDamagedCount = count;
        cachedOnDamagedAllSlotEpoch = epoch;
        cachedOnDamagedComplete = allResolved;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static NTHuman? ResolveNTHuman(Character character)
    {
        return NTHuman.TryGetActiveCycle(character, out NTHuman? activeHuman)
            ? activeHuman
            : NTHuman.getNTHumanFromCharacter(character);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool HasGlobal(NTHuman? ntHuman, Character c, int slot, string id)
    {
        return ntHuman != null
            ? ntHuman.HasGlobalAfflictionFast(slot, id)
            : HF.HasAffliction(c, id);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddGlobal(NTHuman? ntHuman, Character c, int slot, string id, float delta)
    {
        if (ntHuman != null)
        {
            ntHuman.AddGlobalAfflictionFast(slot, id, delta);
        }
        else
        {
            HF.AddAffliction(c, id, delta);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddLimb(NTHuman? ntHuman, Character c, int slot, string id, LimbType limb, float delta)
    {
        if (ntHuman != null)
        {
            ntHuman.AddLimbAfflictionFast(slot, id, limb, delta);
        }
        else
        {
            HF.AddAfflictionLimb(c, id, limb, delta);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddResisted(NTHuman? ntHuman, Character c, int slot, string id, float strength)
    {
        if (ntHuman != null)
        {
            ntHuman.AddGlobalAfflictionResistedFast(slot, id, strength);
        }
        else
        {
            HF.AddAfflictionResisted(c, id, strength);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool HasLungs(NTHuman? ntHuman, Character c) => !HasGlobal(ntHuman, c, NTPerfCache.WellKnownSlots.LungRemoved, "lungremoved");

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool HasHeart(NTHuman? ntHuman, Character c) => !HasGlobal(ntHuman, c, NTPerfCache.WellKnownSlots.HeartRemoved, "heartremoved");

    /// <summary>
    /// Reduces Concussion amount based on worn armor.
    /// </summary>
    /// <param name="Armor">Item ID of worn armor.</param>
    /// <param name="Strength">Amount of Strength of the Concussion Affliction.</param>
    /// <returns></returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static float GetCalculatedConcussionReduction(Item Armor, float Strength)
    {
        if (Armor == null)
        {
            return 0f;
        }

        if (!Armor.HasTag(DeepDivingId) &&
            !Armor.HasTag(DeepDivingLargeId) &&
            !Armor.HasTag(SmallItemId))
        {
            return 0f;
        }

        var wearable = Armor.GetComponent<Wearable>();
        if (wearable == null)
        {
            return 0f;
        }

        var modifiers = wearable.damageModifiers;
        for (int i = 0; i < modifiers.Count; i++)
        {
            DamageModifier modifier = modifiers[i];
            if (modifier.AfflictionIdentifiers.Contains("concussion"))
            {
                return Strength - (Strength * modifier.DamageMultiplier);
            }
        }

        return 0f;
    }

    public static void Override_DamageLimb(
    Character __instance,
    Vector2 worldPosition,
    Limb hitLimb,
    IEnumerable<Affliction> afflictions,
    float stun,
    bool playSound,
    Vector2 attackImpulse,
    Character ?attacker = null,
    float damageMultiplier = 1f,
    bool allowStacking = true,
    float penetration = 0f,
    bool shouldImplode = false,
    bool ignoreDamageOverlay = false,
    bool recalculateVitality = true)
    {
        // Confirm the attack data is valid.
        if (__instance == null || __instance.IsDead || !(__instance.IsHuman) ||
            afflictions == null ||
            hitLimb == null || hitLimb.IsSevered ||
            attacker == null ||
            !NTConfig.Hot.Calculations)
        {
            return;
        }

        // Pull the Evil Falldamage abusing creatures from config.
        IEnumerable<string>? creatureCategory = NTConfig.Hot.CreatureNoFallDamage;
        if (creatureCategory is List<string> creatureList)
        {
            for (int i = 0; i < creatureList.Count; i++)
            {
                if (attacker.SpeciesName == creatureList[i])
                {
                    HF.AddAffliction(__instance, "stopcreatureabuse", 2f);
                    break;
                }
            }
        }
        else if (creatureCategory != null)
        {
            foreach (string species in creatureCategory)
            {
                if (attacker.SpeciesName == species)
                {
                    HF.AddAffliction(__instance, "stopcreatureabuse", 2f);
                    break;
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void Override_ApplyDamage(
        CharacterHealth __instance,
        Limb hitLimb,
        AttackResult attackResult,
        bool allowStacking = true,
        bool recalculateVitality = true)
    {
        // Confirm the attack data is valid.
        if (__instance == null || __instance.Character == null || __instance.Character.IsDead || !(__instance.Character.IsHuman) ||
            attackResult.Afflictions == null || attackResult.Afflictions.Count == 0 ||
            hitLimb == null || hitLimb.IsSevered ||
            !NTConfig.Hot.Calculations)
        {
            return;
        }

        Character character = __instance.Character;
        NTHuman? ntHuman = ResolveNTHuman(character);

        ntHuman?.BeginUpdateCycle(forDamage: true);
        try
        {
            // Check for Luabotomy.
            if (ntHuman != null)
            {
                if (!ntHuman.HasGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Luabotomy, "luabotomy"))
                {
                    ntHuman.SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Luabotomy, "luabotomy", 1f);
                }
            }
            else if (!HF.HasAffliction(character, "luabotomy"))
            {
                HF.SetAffliction(character, "luabotomy", 1f);
            }

            List<Affliction> Afflictions = attackResult.Afflictions;

            // NT Compatibility Modifying OnDamaged Hooks
            int modHookCount = OnDamaged.ModifyingOnDamagedHooks.Count;
            if (modHookCount > 0)
            {
                for (int i = 0; i < modHookCount; i++)
                {
                    Afflictions = OnDamaged.ModifyingOnDamagedHooks[i](__instance, Afflictions, hitLimb);
                }
                ntHuman?.RefreshCycleStateAfterExternalCall(forDamage: true);
            }

            // Run the method corresponding to the identifier (if it exists)
            int affCount = Afflictions.Count;
            LimbType hitLimbType = hitLimb.type;
            Action<Character, float, LimbType>?[]? dispatchTable = GetOnDamagedDispatchTable(out bool dispatchComplete);
            for (int i = 0; i < affCount; i++)
            {
                Affliction affliction = Afflictions[i];
                AfflictionPrefab prefab = affliction.Prefab;
                Action<Character, float, LimbType>? method = null;
                if (dispatchTable != null)
                {
                    int slot = NTPerfCache.GetAllPrefabSlotId(prefab);
                    if ((uint)slot < (uint)dispatchTable.Length)
                    {
                        method = dispatchTable[slot];
                        if (method == null && !dispatchComplete)
                        {
                            OnDamaged.OnDamagedMethods.TryGetValue(prefab.Identifier.Value, out method);
                        }
                    }
                    else
                    {
                        OnDamaged.OnDamagedMethods.TryGetValue(prefab.Identifier.Value, out method);
                    }
                }
                else
                {
                    OnDamaged.OnDamagedMethods.TryGetValue(prefab.Identifier.Value, out method);
                }

                if (method != null)
                {
                    float Resistance = ntHuman != null
                        ? ntHuman.GetResistanceInCycle(__instance, prefab, hitLimbType)
                        : NTPerfCache.GetResistanceFast(__instance, prefab, hitLimbType);
                    double rawStrength = (double)affliction.Strength * (1f - Resistance);
                    float Strength = double.IsFinite(rawStrength) ? (float)rawStrength : 0f;
                    method(character, Strength, hitLimbType);
                }
            }
        }
        finally
        {
            ntHuman?.EndUpdateCycle();
        }

        int ntcHookCount = NTC.OnDamagedHooks.Count;
        if (ntcHookCount > 0)
        {
            for (int i = 0; i < ntcHookCount; i++)
            {
                NTC.OnDamagedHooks[i](__instance, attackResult, hitLimb);
            }
        }

        int onDamagedHookCount = OnDamaged.OnDamagedHooks.Count;
        if (onDamagedHookCount > 0)
        {
            for (int i = 0; i < onDamagedHookCount; i++)
            {
                OnDamaged.OnDamagedHooks[i](__instance, attackResult, hitLimb);
            }
        }
    }

    public static void InitializeOnDamagedMethods()
    {
        OnDamagedMethods["gunshotwound"] = GunshotWound;
        OnDamagedMethods["explosiondamage"] = ExplosionDamage;
        OnDamagedMethods["bitewounds"] = BiteWounds;
        OnDamagedMethods["lacerations"] = Lacerations;
        OnDamagedMethods["blunttrauma"] = BluntTrauma;
        OnDamagedMethods["internaldamage"] = InternalDamage;

        PreJitCombatHandlers();
    }

    private static void PreJitCombatHandlers()
    {
        try
        {
            NTPerfCache.EnsureCachesFreshForCycle();
            GetOnDamagedDispatchTable(out _);

            const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags InstFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            Type onDamagedType = typeof(OnDamaged);
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(Override_ApplyDamage), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(Override_DamageLimb), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(GetOnDamagedDispatchTable), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(GetCalculatedConcussionReduction), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(GunshotWound), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(ExplosionDamage), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(BiteWounds), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(Lacerations), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(BluntTrauma), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(InternalDamage), StaticFlags));
            PrepareMethodSafe(onDamagedType.GetMethod(nameof(FallOffChair), StaticFlags));

            Type hfType = typeof(HF);
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.AmputateLimbAndGenerateItem), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.AmputateLimb), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.BreakLimb), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.DislocateLimb), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.ArteryCutLimb), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.LimbIsBroken), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.LimbIsDislocated), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.LimbIsAmputated), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.LimbToProstheticSlot), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.SpawnItemAtCharacter), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.GetItemInOuterWearFast), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.GetItemInHeadWearFast), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod(nameof(HF.GetItemInProstheticSlotFast), StaticFlags));
            PrepareMethodSafe(hfType.GetMethod("SetAfflictionLimbCore", StaticFlags));
            PrepareMethodSafe(hfType.GetMethod("AddAfflictionLimbCore", StaticFlags));
            PrepareMethodSafe(hfType.GetMethod("ApplyAfflictionFastInCycle", StaticFlags));
            PrepareMethodSafe(hfType.GetMethod("SetGlobalAfflictionInCycle", StaticFlags));
            PrepareMethodSafe(hfType.GetMethod("AddGlobalAfflictionInCycle", StaticFlags));
            PrepareMethodSafe(hfType.GetMethod("SetLimbAfflictionInCycle", StaticFlags));
            PrepareMethodSafe(hfType.GetMethod("AddLimbAfflictionInCycle", StaticFlags));
            PrepareMethodSafe(hfType.GetMethod("AddGlobalAfflictionResistedInCycle", StaticFlags));
            PrepareMethodSafe(hfType.GetMethod("SetGlobalAfflictionWithExistingInCycle", StaticFlags));
            HF.PreJitAmputationHelpers();

            Type ntHumanType = typeof(NTHuman);
            PrepareMethodSafe(ntHumanType.GetMethod("BeginUpdateCycle", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("RefreshCycleState", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("EndUpdateCycle", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("GetResistanceInCycle", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("FlushVitalityIfDirty", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("RecordAfflictionInSnap", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("RefreshAfflictionSnapshot", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("UpdateStats", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("UpdateDefaultStatsFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("FetchAndUpdateAfflictionsFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("ExecuteAllUnseenDefaultConstantsFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("TryExecuteBuiltinConstFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("TryExecuteBuiltinActiveFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("PreHook", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("PostHook", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("SetGlobalAfflictionFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("AddGlobalAfflictionFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("SetLimbAfflictionFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("AddLimbAfflictionFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("AddLimbAfflictionAtIndexFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("AddGlobalAfflictionResistedFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("HasLimbAfflictionFast", InstFlags));
            PrepareMethodSafe(ntHumanType.GetMethod("GetLimbStrengthFast", InstFlags));

            Type huType = typeof(NTHumanUpdate);
            PrepareMethodSafe(huType.GetMethod(nameof(NTHumanUpdate.ThinkUpdate), StaticFlags));
            PrepareMethodSafe(huType.GetMethod("ExecuteHumanUpdate", StaticFlags));

            Type perfType = typeof(NTPerfCache);
            PrepareMethodSafe(perfType.GetMethod("InstantiateFast", StaticFlags));
            PrepareMethodSafe(perfType.GetMethod("GetAllPrefabSlotId", StaticFlags));
            PrepareMethodSafe(perfType.GetMethod("GetPrefabInfoUnchecked", StaticFlags));
            PrepareMethodSafe(perfType.GetMethod("GetResistanceFromListFast", StaticFlags));
            PrepareMethodSafe(perfType.GetMethod("ComputeDamageCycleHookFlags", StaticFlags));
            PrepareMethodSafe(perfType.GetMethod("ComputeCycleHookFlags", StaticFlags));
            Type? hookInspectorType = perfType.GetNestedType("EventHookInspector", BindingFlags.NonPublic);
            if (hookInspectorType != null)
            {
                PrepareMethodSafe(hookInspectorType.GetMethod("ComputeDamageCycleHookFlags", StaticFlags));
                PrepareMethodSafe(hookInspectorType.GetMethod("ComputeCycleHookFlags", StaticFlags));
            }

            PrepareMethodSafe(typeof(CharacterInventory).GetMethod("GetItemInLimbSlot", InstFlags));
            PrepareMethodSafe(typeof(AchievementManager).GetMethod("OnAfflictionReceived", StaticFlags));
            PrepareMethodSafe(typeof(AchievementManager).GetMethod("OnAfflictionRemoved", StaticFlags));
            PrepareMethodSafe(typeof(MedicalClinic).GetMethod("OnAfflictionCountChanged", StaticFlags));

            foreach (MethodInfo m in typeof(LuaCsTimer).GetMethods(InstFlags))
            {
                if (m.Name == "Wait")
                {
                    PrepareMethodSafe(m);
                }
            }
        }
        catch
        {
        }
    }

    private static void PrepareMethodSafe(MethodInfo? method)
    {
        if (method == null)
        {
            return;
        }

        try
        {
            RuntimeHelpers.PrepareMethod(method.MethodHandle);
        }
        catch
        {
        }
    }

    // Causes Foreign Bodies, Rib Fractures, Pneumothorax, Tamponade, Internal Bleeding, Fractures, Neurotrauma
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void GunshotWound(Character Character, float Strength, LimbType LimbType)
    {
        // Normalize just in case
        LimbType = NTPerfCache.NormalizeLimbTypeFast(LimbType);

        bool CauseFullForeignBody = false;

        // Deal with Multipliers
        NTHuman? NTCharacter = ResolveNTHuman(Character);
        bool hasTags = NTCharacter != null && NTCharacter.Tags.Tags.Count > 0;

        float FractureChance = (hasTags ? NTC.GetMultiplier(NTCharacter, "anyfracturechance") : 1f) * NTConfig.Hot.FractureChance;
        float PneumothoraxChance = (hasTags ? NTC.GetMultiplier(NTCharacter, "pneumothoraxchance") : 1f) * NTConfig.Hot.PneumothoraxChance;
        float TamponadeChance = (hasTags ? NTC.GetMultiplier(NTCharacter, "tamponadechance") : 1f) * NTConfig.Hot.TamponadeChance;
        float AmputationChance = (hasTags ? NTC.GetMultiplier(NTCharacter, "traumamputatechance") : 1f) * NTConfig.Hot.TraumaticAmputationChance;
        float ForeignBodyMultiplier = hasTags ? NTC.GetMultiplier(NTCharacter, "foreignbodymultiplier") : 1f;

        // Torso-specific injuries
        if (Strength >= 1 && LimbType == LimbType.Torso)
        {
            bool hitOrgan = false;

            // Rib Injuries
            if (HF.Chance(Math.Clamp(Strength * 0.02f, 0f, 0.3f) * FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
                CauseFullForeignBody = true;
            }

            // Lung Injuries
            if (HasLungs(NTCharacter, Character) && HF.Chance(0.3f * PneumothoraxChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Pneumothorax, "pneumothorax", 5);
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.LungDamage, "lungdamage", Strength);
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.OrganDamage, "organdamage", Strength / 4);
                hitOrgan = true;
            }

            // Heart Injuries
            if (HasHeart(NTCharacter, Character) && !hitOrgan && Strength >= 5 && HF.Chance(Strength / 50f * TamponadeChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Tamponade, "tamponade", 5);
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.HeartDamage, "heartdamage", Strength);
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.OrganDamage, "organdamage", Strength / 4);
                hitOrgan = true;
            }

            // Internal Bleeding
            if (Strength >= 5)
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.InternalBleeding, "internalbleeding", Strength * HF.RandomRange(0.3f, 0.6f));
            }

            // Liver + Kidney Injuries
            if (!hitOrgan && Strength >= 2 && HF.Chance(0.5f))
            {
                AddLimb(NTCharacter, Character, NTPerfCache.WellKnownSlots.OrganDamage, "organdamage", LimbType, Strength / 4);
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.InfectedCavity, "infectedcavity", 5);

                if (HF.Chance(0.5f))
                {
                    AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.LiverDamage, "liverdamage", Strength);
                }
                else
                {
                    AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.KidneyDamage, "kidneydamage", Strength);
                }
            }
        }

        // Head-specific injuries
        if (Strength >= 1 && LimbType == LimbType.Head)
        {
            if (HF.Chance(Strength / 90f * FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
                CauseFullForeignBody = true;
            }

            if (Strength >= 5 && HF.Chance(0.7f))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Neurotrauma, "neurotrauma", Strength * HF.RandomRange(0.1f, 0.4f));
            }
        }

        // Extremity-specific injuries
        if (Strength >= 1 && HF.LimbIsExtremity(LimbType))
        {
            // Traumatic Amputation
            if (HF.LimbIsBroken(Character, LimbType, false)
                && !HF.LimbIsAmputated(Character, LimbType)
                && HF.Chance(Strength / 60f * AmputationChance))
            {
                HF.AmputateLimbAndGenerateItem(null, LimbType, Character, true);
            }

            // Fractures
            if (HF.Chance(Strength / 60f * FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
                CauseFullForeignBody = true;
            }
        }

        // Foreign Bodies
        if (CauseFullForeignBody)
        {
            AddLimb(NTCharacter, Character, NTPerfCache.WellKnownSlots.ForeignBody, "foreignbody", LimbType, Math.Clamp(Strength, 0, 30) * ForeignBodyMultiplier);
        }
        else if (HF.Chance(0.75f))
        {
            AddLimb(NTCharacter, Character, NTPerfCache.WellKnownSlots.ForeignBody, "foreignbody", LimbType, Math.Clamp(Strength / 4f, 0, 20) * ForeignBodyMultiplier);
        }

        FallOffChair(NTCharacter, Character, Strength);
    }

    // Causes Foreign Bodies, Rib Fractures, Pneumothorax, Internal Bleeding, Fractures
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void ExplosionDamage(Character Character, float Strength, LimbType LimbType)
    {
        // Normalize just in case
        LimbType = NTPerfCache.NormalizeLimbTypeFast(LimbType);

        // Deal with Multipliers
        NTHuman? NTCharacter = ResolveNTHuman(Character);

        // Possible Foreign Bodies
        if (HF.Chance(0.75f))
        {
            AddLimb(NTCharacter, Character, NTPerfCache.WellKnownSlots.ForeignBody, "foreignbody", LimbType, Strength / 2f * NTC.GetMultiplier(NTCharacter, "foreignbodymultiplier"));
        }

        // Torso-specific injuries
        if (Strength >= 1 && LimbType == LimbType.Torso)
        {
            // Fractures
            if (Strength >= 10 && HF.Chance(Strength / 50f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Pneumothorax
            if (HasLungs(NTCharacter, Character) && Strength >= 5 && HF.Chance(Strength / 50f * NTC.GetMultiplier(NTCharacter, "pneumothoraxchance") * NTConfig.Hot.PneumothoraxChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Pneumothorax, "pneumothorax", 5);
            }

            // Internal Bleeding
            if (Strength >= 5)
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.InternalBleeding, "internalbleeding", Strength * HF.RandomRange(0.2f, 0.5f));
            }
        }

        // Head-specific injuries
        if (Strength >= 1 && LimbType == LimbType.Head)
        {
            // Concussion (Armor-Reduced)
            if (Strength >= 15 && HF.Chance(Math.Min(Strength / 60f, 0.7f)))
            {
                var OuterClothes = HF.GetItemInOuterWearFast(Character);
                var HeadWear = HF.GetItemInHeadWearFast(Character);

                float Reduction = Math.Max(10f - GetCalculatedConcussionReduction(OuterClothes!, 10f) - GetCalculatedConcussionReduction(HeadWear!, 10f), 0f);

                AddResisted(NTCharacter, Character, NTPerfCache.WellKnownSlots.Concussion, "concussion", Reduction);
            }

            // Fractured Skull
            if (Strength >= 15 && HF.Chance(Math.Min(Strength / 60f, 0.7f) * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Neck Fracture
            if (Strength >= 15 && HF.Chance(Math.Min(Strength / 60f, 0.7f) * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.FracturedNeck, "fracturedneck", 5);
            }

            // Remove the head
            if (Strength >= 75 && HF.Chance(0.25f))
            {
                HF.GetItemInHeadWear(Character)?.Drop(Character, true);
                HF.GetItemInHeadSet(Character)?.Drop(Character, true);

                HF.AmputateLimbAndGenerateItem(null, LimbType, Character, true);
            }
        }

        // Extremities
        if (Strength >= 1 && HF.LimbIsExtremity(LimbType))
        {
            // Traumatic Amputations
            if (HF.LimbIsBroken(Character, LimbType, false) 
                && !HF.LimbIsAmputated(Character, LimbType) 
                && HF.Chance(Strength / 60f * NTC.GetMultiplier(NTCharacter, "traumamputatechance") * NTConfig.Hot.TraumaticAmputationChance))
            {
                HF.AmputateLimbAndGenerateItem(null, LimbType, Character, true);
            }

            // Fractures
            if (HF.Chance(Strength / 60f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Dislocations
            if (HF.Chance(0.35f * NTC.GetMultiplier(NTCharacter, "dislocationchance") * NTConfig.Hot.DislocationChance) && !HF.LimbIsAmputated(Character, LimbType))
            {
                HF.DislocateLimb(Character, LimbType);
            }
        }

        FallOffChair(NTCharacter,Character,Strength,25);
    }

    // Causes Rib Fractures, Pneumothorax, Internal Bleeding, Concussion, Fractures
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void BiteWounds(Character Character, float Strength, LimbType LimbType)
    {
        // Normalize just in case
        LimbType = NTPerfCache.NormalizeLimbTypeFast(LimbType);

        // Deal with Multipliers
        var NTCharacter = ResolveNTHuman(Character);

        // Torso-specific injuries
        if (Strength >= 1 && LimbType == LimbType.Torso)
        {
            // Rib fractures
            if (Strength >= 10 && HF.Chance((Strength - 10f) / 50f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Pneumothorax
            if (HasLungs(NTCharacter, Character) && Strength >= 5 && HF.Chance((Strength - 5f) / 50f * NTC.GetMultiplier(NTCharacter, "pneumothoraxchance") * NTConfig.Hot.PneumothoraxChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Pneumothorax, "pneumothorax", 5);
            }

            // Internal Bleeding
            if (Strength >= 5)
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.InternalBleeding, "internalbleeding", Strength * HF.RandomRange(0.2f, 0.5f));
            }
        }

        // Head-specific injuries
        if (Strength >= 1 && LimbType == LimbType.Head)
        {
            // Concussion (Armor-Reduced)
            if (Strength >= 15 && HF.Chance(Math.Min(Strength / 60f, 0.7f)))
            {
                var OuterClothes = HF.GetItemInOuterWearFast(Character);
                var HeadWear = HF.GetItemInHeadWearFast(Character);

                float Reduction = Math.Max(10f - GetCalculatedConcussionReduction(OuterClothes!, 10f) - GetCalculatedConcussionReduction(HeadWear!, 10f), 0f);

                AddResisted(NTCharacter, Character, NTPerfCache.WellKnownSlots.Concussion, "concussion", Reduction);
            }

            // Fractured Skull
            if (Strength >= 15 && HF.Chance(Math.Min((Strength - 10f) / 60f, 0.7f) * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }
        }

        // Extremities
        if (Strength >= 1 && HF.LimbIsExtremity(LimbType))
        {
            // Traumatic Amputation
            if (HF.LimbIsBroken(Character, LimbType, false) 
                && !(HF.LimbIsAmputated(Character, LimbType)) 
                && HF.Chance((Strength - 5f) / 60f * NTC.GetMultiplier(NTCharacter, "traumamputatechance") * NTConfig.Hot.TraumaticAmputationChance))
            {
                HF.AmputateLimbAndGenerateItem(Character.LastAttacker, LimbType, Character, true);
            }

            // Fractures
            if (HF.Chance((Strength - 5f) / 60f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }
        }
    }

    // Causes Rib Fractures, Pneumothorax, Tamponade, Internal Bleeding, Fractures
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void Lacerations(Character Character, float Strength, LimbType LimbType)
    {
        // Normalize just in case
        LimbType = NTPerfCache.NormalizeLimbTypeFast(LimbType);

        // Deal with Multipliers
        var NTCharacter = ResolveNTHuman(Character);

        // Torso-specific injuries
        if (Strength >= 1 && LimbType == LimbType.Torso)
        {
            // Rib fractures
            if (Strength >= 10 && HF.Chance((Strength - 10f) / 50f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Pneumothorax
            if (HasLungs(NTCharacter, Character) && Strength >= 5 && HF.Chance((Strength - 5f) / 50f * NTC.GetMultiplier(NTCharacter, "pneumothoraxchance") * NTConfig.Hot.PneumothoraxChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Pneumothorax, "pneumothorax", 5);
            }

            // Tamponade
            if (HasHeart(NTCharacter, Character) && Strength >= 5 && HF.Chance((Strength - 5f) / 50f * NTC.GetMultiplier(NTCharacter, "tamponadechance") * NTConfig.Hot.TamponadeChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Tamponade, "tamponade", 5);
            }

            // Internal bleeding
            if (Strength >= 5)
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.InternalBleeding, "internalbleeding", Strength * HF.RandomRange(0.2f, 0.5f));
            }
        }

        // Head-specific injuries
        if (Strength >= 1 && LimbType == LimbType.Head)
        {
            if (Strength >= 15 && HF.Chance(Math.Min((Strength - 15f) / 60f, 0.7f) * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }
        }

        // Extremities
        if (Strength >= 1 && HF.LimbIsExtremity(LimbType))
        {
            // Traumatic amputation
            if (HF.LimbIsBroken(Character, LimbType, false)
                && !HF.LimbIsAmputated(Character, LimbType)
                && HF.Chance(Strength / 60f * NTC.GetMultiplier(NTCharacter, "traumamputatechance") * NTConfig.Hot.TraumaticAmputationChance))
            {
                HF.AmputateLimbAndGenerateItem(null, LimbType, Character, true);
            }

            // Fractures
            if (HF.Chance((Strength - 5f) / 60f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }
        }
    }

    // Causes Rib Fractures, Organ Damage, Pneumothorax, Concussion, Fractures, Neurotrauma
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void BluntTrauma(Character Character, float Strength, LimbType LimbType)
    {
        // Normalize just in case
        LimbType = NTPerfCache.NormalizeLimbTypeFast(LimbType);

        // Deal with Multipliers
        NTHuman? NTCharacter = ResolveNTHuman(Character);

        bool FractureImmune = HasGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.CprFractureBuff, "cpr_fracturebuff");

        // Torso
        if (!FractureImmune && Strength >= 1 && LimbType == LimbType.Torso)
        {
            // Fractured Ribs
            if (HF.Chance(Strength / 50f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Specific Organ Damage
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.LungDamage, "lungdamage", Strength * HF.RandomRange(0f, 1f));
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.HeartDamage, "heartdamage", Strength * HF.RandomRange(0f, 1f));
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.LiverDamage, "liverdamage", Strength * HF.RandomRange(0f, 1f));
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.KidneyDamage, "kidneydamage", Strength * HF.RandomRange(0f, 1f));
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.OrganDamage, "organdamage", Strength * HF.RandomRange(0f, 1f));

            // Pneumothorax
            if (HasLungs(NTCharacter, Character) && Strength >= 5 && HF.Chance(
                Strength / 50f * NTC.GetMultiplier(NTCharacter, "pneumothoraxchance") * NTConfig.Hot.PneumothoraxChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Pneumothorax, "pneumothorax", 5);
            }
        }

        // Head
        if (!FractureImmune && Strength >= 1 && LimbType == LimbType.Head)
        {
            // Concussion (Armor-Reduced)
            if (Strength >= 15 && HF.Chance(Math.Min(Strength / 60f, 0.7f)))
            {
                var OuterClothes = HF.GetItemInOuterWearFast(Character);
                var HeadWear = HF.GetItemInHeadWearFast(Character);

                float Reduction = Math.Max(10f - GetCalculatedConcussionReduction(OuterClothes!, 10f) - GetCalculatedConcussionReduction(HeadWear!, 10f), 0f);

                AddResisted(NTCharacter, Character, NTPerfCache.WellKnownSlots.Concussion, "concussion", Reduction);
            }

            // Fractured Skull
            if (Strength >= 15 && HF.Chance(Math.Min((Strength - 10f) / 60f, 0.7f) * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Fractured Neck
            if (Strength >= 15 && HF.Chance(Math.Min((Strength - 10f) / 60f, 0.7f) * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.FracturedNeck, "fracturedneck", 5);
            }

            // Neurotrauma
            if (Strength >= 5 && HF.Chance(0.7f))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Neurotrauma, "neurotrauma", Strength * HF.RandomRange(0.1f, 0.4f));
            }
        }

        // Extremities
        if (!FractureImmune && Strength >= 1 && HF.LimbIsExtremity(LimbType))
        {
            // Traumatic Amputation
            if (Strength > 15
                && HF.LimbIsBroken(Character, LimbType, false)
                && !(HF.LimbIsAmputated(Character, LimbType))
                && HF.Chance(Strength / 100f * NTC.GetMultiplier(NTCharacter, "traumamputatechance") * NTConfig.Hot.TraumaticAmputationChance))
            {
                HF.AmputateLimbAndGenerateItem(null, LimbType, Character, true);
            }

            // Fractures
            if (HF.Chance((Strength - 2f) / 60f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Dislocation
            if (HF.Chance(Math.Clamp((Strength - 2f) / 80f, 0f, 0.5f)
                * NTC.GetMultiplier(NTCharacter, "dislocationchance")
                * NTConfig.Hot.DislocationChance)
                && !(HF.LimbIsAmputated(Character, LimbType)))
            {
                HF.DislocateLimb(Character, LimbType);
            }
        }

        FallOffChair(NTCharacter, Character, Strength, 30);
    }

    // Causes Rib Fractures, Organ Damage, Pneumothorax, Concussion, Fractures
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void InternalDamage(Character Character, float Strength, LimbType LimbType)
    {
        // Normalize just in case
        LimbType = NTPerfCache.NormalizeLimbTypeFast(LimbType);

        // Deal with Multipliers
        var NTCharacter = ResolveNTHuman(Character);

        // Torso
        if (Strength >= 1 && LimbType == LimbType.Torso)
        {
            // Fractured Ribs
            if (HF.Chance((Strength - 5f) / 50f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Specific Organ Damage
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.LungDamage, "lungdamage", Strength * HF.RandomRange(0f, 1f));
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.HeartDamage, "heartdamage", Strength * HF.RandomRange(0f, 1f));
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.LiverDamage, "liverdamage", Strength * HF.RandomRange(0f, 1f));
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.KidneyDamage, "kidneydamage", Strength * HF.RandomRange(0f, 1f));
            AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.OrganDamage, "organdamage", Strength * HF.RandomRange(0f, 1f));

            // Pneumothorax
            if (HasLungs(NTCharacter, Character) && Strength >= 5 && HF.Chance(
                (Strength - 5f) / 50f * NTC.GetMultiplier(NTCharacter, "pneumothoraxchance") * NTConfig.Hot.PneumothoraxChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.Pneumothorax, "pneumothorax", 5);
            }
        }

        // Head
        if (Strength >= 1 && LimbType == LimbType.Head)
        {
            // Concussion (Armor-Reduced)
            if (Strength >= 15 && HF.Chance(Math.Min(Strength / 60f, 0.7f)))
            {
                var OuterClothes = HF.GetItemInOuterWearFast(Character);
                var HeadWear = HF.GetItemInHeadWearFast(Character);

                float Reduction = Math.Max(10f - GetCalculatedConcussionReduction(OuterClothes!, 10f) - GetCalculatedConcussionReduction(HeadWear!, 10f), 0f);

                AddResisted(NTCharacter, Character, NTPerfCache.WellKnownSlots.Concussion, "concussion", Reduction);
            }

            // Fractured Skull
            if (Strength >= 15 && HF.Chance(Math.Min((Strength - 5f) / 60f, 0.7f) * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Fractured Neck
            if (Strength >= 15 && HF.Chance(Math.Min((Strength - 5f) / 60f, 0.7f) * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                AddGlobal(NTCharacter, Character, NTPerfCache.WellKnownSlots.FracturedNeck, "fracturedneck", 5);
            }
        }

        // Extremities
        if (Strength >= 1 && HF.LimbIsExtremity(LimbType))
        {
            // Traumatic Amputation
            if (Strength > 10
                && HF.LimbIsBroken(Character, LimbType, false)
                && !(HF.LimbIsAmputated(Character, LimbType))
                && HF.Chance((Strength - 10f) / 60f * NTC.GetMultiplier(NTCharacter, "traumamputatechance") * NTConfig.Hot.TraumaticAmputationChance))
            {
                HF.AmputateLimbAndGenerateItem(null, LimbType, Character, true);
            }

            // Fractures
            if (HF.Chance((Strength - 5f) / 60f * NTC.GetMultiplier(NTCharacter, "anyfracturechance") * NTConfig.Hot.FractureChance))
            {
                HF.BreakLimb(Character, LimbType);
            }

            // Dislocations
            if (HF.Chance(0.25f * NTC.GetMultiplier(NTCharacter, "dislocationchance") * NTConfig.Hot.DislocationChance) && !(HF.LimbIsAmputated(Character, LimbType)))
            {
                HF.DislocateLimb(Character, LimbType);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void FallOffChair(NTHuman NTCharacter, Character Character, double Strength, double MinimumStrength = 20)
    {
        // TODO: make it work
        return;
        if (NTCharacter != null && HF.IsCharacterValid(Character))
        {
            if (NTCharacter.GetAffliction("onwheelchair").Strength > 0 && Strength > MinimumStrength)
            {
                Item WheelChair = HF.GetItemInOuterWear(Character);
                if (WheelChair == null) return;
                WheelChair.Drop(Character);
                Vector2 CharacterDirection = HF.GetCharacterLimb(Character, LimbType.Torso).LinearVelocity;
                WheelChair.body.ApplyLinearImpulse(CharacterDirection * 15); // Move the wheel chair in the direction of the damage.
                WheelChair.body.ApplyTorque((float)HF.Magnitude(CharacterDirection * 5));
                NTCharacter.GetAffliction("onwheelchair").Strength = 0;
            }
        }
    }
}