using Slots = Neurotrauma.NTPerfCache.WellKnownSlots;
using LimbSlots = Neurotrauma.NTPerfCache.WellKnownLimbSlots;
using HotGroups = Neurotrauma.NTPerfCache.HotGroupBits;
using Sym = Neurotrauma.NTPerfCache.WellKnownSymptoms;
using BoolStat = Neurotrauma.NTStats.BuiltinBoolSlot;
using FloatStat = Neurotrauma.NTStats.BuiltinFloatSlot;

namespace Neurotrauma;

public partial class NTHuman
{
    private const ulong ConstBitLungDamage = 1UL << ((int)BuiltinConstKind.LungDamage - 1);
    private const ulong ConstBitIncreasedHeartrate = 1UL << ((int)BuiltinConstKind.IncreasedHeartrate - 1);
    private const ulong ConstBitHeartDamage = 1UL << ((int)BuiltinConstKind.HeartDamage - 1);
    private const ulong ConstBitKidneyDamage = 1UL << ((int)BuiltinConstKind.KidneyDamage - 1);
    private const ulong ConstBitLiverDamage = 1UL << ((int)BuiltinConstKind.LiverDamage - 1);
    private const ulong ConstBitGiveIn = 1UL << ((int)BuiltinConstKind.GiveIn - 1);
    private const ulong ConstBitLockedHands = 1UL << ((int)BuiltinConstKind.LockedHands - 1);
    private const ulong ConstBitNeurotrauma = 1UL << ((int)BuiltinConstKind.Neurotrauma - 1);
    private const ulong ConstBitSlowdown = 1UL << ((int)BuiltinConstKind.Slowdown - 1);
    private const ulong ConstBitStun = 1UL << ((int)BuiltinConstKind.Stun - 1);
    private const ulong ConstBitBloodPressure = 1UL << ((int)BuiltinConstKind.BloodPressure - 1);
    private const ulong ConstBitHypoxemia = 1UL << ((int)BuiltinConstKind.Hypoxemia - 1);
    private const ulong ConstBitImmunity = 1UL << ((int)BuiltinConstKind.Immunity - 1);
    private const ulong ConstBitOnWheelchair = 1UL << ((int)BuiltinConstKind.OnWheelchair - 1);
    private const ulong ConstBitForceProne = 1UL << ((int)BuiltinConstKind.ForceProne - 1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool SnapLimbHasCompact(Affliction?[] lSnap, uint[] lGen, uint gen, int compactLimbSlot, int healthIndex, float minAmount = 0f)
    {
        Affliction? aff = SnapLimbAffCompact(lSnap, lGen, gen, compactLimbSlot, healthIndex);
        return aff != null && aff.Strength >= minAmount;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryResolveStandardLimbHealthIndex(LimbType limbType, out int healthIndex, out bool isSevered)
    {
        Character? target = this.Human;
        if (hasStandardLimbHealths && !hasMultipleLimbsOfSameType && target != null && !target.IdFreed)
        {
            LimbType resolved = limbType switch
            {
                LimbType.LeftLeg or LimbType.LeftFoot => IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.LeftLeg)) ? LimbType.LeftThigh : limbType,
                LimbType.RightLeg or LimbType.RightFoot => IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.RightLeg)) ? LimbType.RightThigh : limbType,
                _ => limbType
            };

            Limb? realLimb = GetCachedLimb(resolved, excludeSevered: false);
            if (realLimb != null)
            {
                int hi = realLimb.HealthIndex;
                if ((uint)hi < 6u)
                {
                    healthIndex = hi;
                    isSevered = realLimb.IsSevered;
                    return true;
                }
            }
        }

        healthIndex = -1;
        isSevered = false;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void ExecuteAllUnseenDefaultConstantsFast(CharacterHealth charHealth, ulong seenConstMask, float dT)
    {
        Character human = this.Human;
        EnsureSnapshotSynced(charHealth);

        Affliction?[] gSnap = globalSnap;
        uint[] gGen = globalSnapGen;
        uint gen = cycleGen;
        uint hotMask = snapHotGroupMask;
        bool[] bVals = builtinBoolValues;
        float[] fVals = builtinFloatValues;

        bool stasis = bVals[BoolStat.Stasis];

        if (hotMask == 0u
            && !stasis
            && !this.Symptoms.HasAnySymptoms
            && statsAreCleanDefaults
            && dT >= 0f
            && (seenConstMask & (ConstBitBloodPressure | ConstBitImmunity)) == (ConstBitBloodPressure | ConstBitImmunity)
            && increasedHeartrateDelayReached
            && NTPerfCache.HasStringIntDictVersionGetter
            && affDelayCachedCount == this.AffDelay.Count
            && affDelayCachedVer == NTPerfCache.GetStringIntDictVersion(this.AffDelay))
        {
            float cleanBp = SnapGlobalStrength(gSnap, gGen, gen, Slots.BloodPressure);
            if (cleanBp >= 81f && cleanBp <= 120f && !SnapPresent(gGen, gen, Slots.Slowdown))
            {
                Item? cleanOuterWear = GetOuterWearInCycleFast(human);
                if (cleanOuterWear == null || cleanOuterWear.Prefab.Identifier != NTAfflictionsToAdd.NtWheelchairId)
                {
                    if ((seenConstMask & ConstBitLockedHands) == 0)
                    {
                        ExecuteLockedHandsFast(human, gGen, gen, "lockedhands");
                    }
                    return;
                }
            }
        }
        float newOrganDamage = fVals[FloatStat.NewOrganDamage];
        bool canSkipEmptyOrganDamage = newOrganDamage == 0f
            && fVals[FloatStat.HealingRate] >= 0f
            && fVals[FloatStat.SpecificOrganDamageHealMultiplier] >= 0f
            && dT >= 0f;

        bool noOrganAfflictions = canSkipEmptyOrganDamage && (hotMask & (uint)HotGroups.OrganDamageAny) == 0u;

        if ((seenConstMask & ConstBitLungDamage) == 0 && !stasis && !noOrganAfflictions)
        {
            if (!(canSkipEmptyOrganDamage && !SnapPresent(gGen, gen, Slots.LungDamage)))
            {
                float curStr = SnapGlobalStrength(gSnap, gGen, gen, Slots.LungDamage);
                if (!(curStr <= 0f && canSkipEmptyOrganDamage && !SnapPresent(gGen, gen, Slots.LungDamage)))
                {
                    ExecuteLungDamageActive("lungdamage", curStr, newOrganDamage, dT);
                    gSnap = globalSnap;
                    gGen = globalSnapGen;
                    gen = cycleGen;
                    hotMask = snapHotGroupMask;
                }
            }
        }

        if ((seenConstMask & ConstBitIncreasedHeartrate) == 0)
        {
            if (!((hotMask & (uint)HotGroups.IncreasedHeartrateInputs) == 0u
                && increasedHeartrateDelayReached
                && NTPerfCache.HasStringIntDictVersionGetter
                && affDelayCachedCount == this.AffDelay.Count
                && affDelayCachedVer == NTPerfCache.GetStringIntDictVersion(this.AffDelay)
                && fVals[FloatStat.BloodAmount] >= 60f
                && SnapGlobalStrength(gSnap, gGen, gen, Slots.BloodPressure) >= 81f))
            {
                ExecuteIncreasedHeartrateFast(charHealth, gSnap, gGen, gen, "increasedheartrate", dT);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }
        }

        if ((seenConstMask & ConstBitHeartDamage) == 0 && !stasis && !(canSkipEmptyOrganDamage && (hotMask & (uint)HotGroups.OrganDamageAny) == 0u))
        {
            if (!(canSkipEmptyOrganDamage && !SnapPresent(gGen, gen, Slots.HeartDamage)))
            {
                float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.HeartDamage);
                if (!(str <= 0f && canSkipEmptyOrganDamage && !SnapPresent(gGen, gen, Slots.HeartDamage)))
                {
                    ExecuteHeartDamageActive("heartdamage", str, newOrganDamage, dT);
                    gSnap = globalSnap;
                    gGen = globalSnapGen;
                    gen = cycleGen;
                    hotMask = snapHotGroupMask;
                }
            }
        }

        if ((seenConstMask & ConstBitKidneyDamage) == 0 && !stasis)
        {
            float bp = SnapGlobalStrength(gSnap, gGen, gen, Slots.BloodPressure);
            if (!(canSkipEmptyOrganDamage && bp <= 120f && ((hotMask & (uint)HotGroups.OrganDamageAny) == 0u || !SnapPresent(gGen, gen, Slots.KidneyDamage))))
            {
                float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.KidneyDamage);
                if (!(str <= 0f && canSkipEmptyOrganDamage && bp <= 120f && !SnapPresent(gGen, gen, Slots.KidneyDamage)))
                {
                    ExecuteKidneyDamageActive("kidneydamage", str, newOrganDamage, bp, dT);
                    gSnap = globalSnap;
                    gGen = globalSnapGen;
                    gen = cycleGen;
                    hotMask = snapHotGroupMask;
                }
            }
        }

        if ((seenConstMask & ConstBitLiverDamage) == 0 && !stasis && !(canSkipEmptyOrganDamage && (hotMask & (uint)HotGroups.OrganDamageAny) == 0u))
        {
            if (!(canSkipEmptyOrganDamage && !SnapPresent(gGen, gen, Slots.LiverDamage)))
            {
                float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.LiverDamage);
                if (!(str <= 0f && canSkipEmptyOrganDamage && !SnapPresent(gGen, gen, Slots.LiverDamage)))
                {
                    ExecuteLiverDamageActive("liverdamage", str, newOrganDamage, dT);
                    gSnap = globalSnap;
                    gGen = globalSnapGen;
                    gen = cycleGen;
                    hotMask = snapHotGroupMask;
                }
            }
        }

        if ((seenConstMask & ConstBitGiveIn) == 0
            && ((hotMask & (uint)HotGroups.GiveInAndStunInputs) != 0u || this.Symptoms.HasAnySymptoms))
        {
            bool needsGiveIn = (this.Symptoms.HasAnySymptoms && HasSymptomFast(Sym.Unconsciousness, "unconsciousness"))
                || SnapGlobalStrength(gSnap, gGen, gen, Slots.Unconsciousness) > 0f
                || SnapGlobalStrength(gSnap, gGen, gen, Slots.SpinalCordInjury) > 0f;

            if (needsGiveIn || SnapPresent(gGen, gen, Slots.GiveIn))
            {
                SetGlobalAfflictionFast(Slots.GiveIn, "givein", needsGiveIn ? 2f : 0f);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }
        }

        if ((seenConstMask & ConstBitLockedHands) == 0)
        {
            ExecuteLockedHandsFast(human, gGen, gen, "lockedhands");
            gSnap = globalSnap;
            gGen = globalSnapGen;
            gen = cycleGen;
            hotMask = snapHotGroupMask;
        }

        if ((seenConstMask & ConstBitNeurotrauma) == 0 && !stasis)
        {
            if ((hotMask & (uint)HotGroups.NeurotraumaInputs) != 0u
                || fVals[FloatStat.HealingRate] < 0f
                || dT < 0f)
            {
                ExecuteNeurotraumaFast(gSnap, gGen, gen, "neurotrauma", dT);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }
        }

        if ((seenConstMask & ConstBitSlowdown) == 0)
        {
            float slowdown = fVals[FloatStat.Slowdown];
            int slowdownSlot = Slots.Slowdown;
            if ((uint)slowdownSlot < (uint)gGen.Length && gGen[slowdownSlot] == gen)
            {
                Affliction? existingSlowdown = gSnap[slowdownSlot];
                if (existingSlowdown == null
                    || existingSlowdown.Strength != slowdown
                    || existingSlowdown.Prefab.Duration != 0f
                    || charHealth.MaxVitality != 100f)
                {
                    SetGlobalAfflictionFast(slowdownSlot, "slowdown", slowdown);
                    gSnap = globalSnap;
                    gGen = globalSnapGen;
                    gen = cycleGen;
                    hotMask = snapHotGroupMask;
                }
            }
            else if (slowdown > 0f)
            {
                SetGlobalAfflictionFast(slowdownSlot, "slowdown", slowdown);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }
        }

        if ((seenConstMask & ConstBitStun) == 0
            && ((hotMask & (uint)HotGroups.GiveInAndStunInputs) != 0u || this.Symptoms.HasAnySymptoms))
        {
            if (SnapGlobalStrength(gSnap, gGen, gen, Slots.SpinalCordInjury) > 0f
                || SnapGlobalStrength(gSnap, gGen, gen, Slots.Anesthesia) > 15f
                || (this.Symptoms.HasAnySymptoms && HasSymptomFast(Sym.Unconsciousness, "unconsciousness")))
            {
                float val = Math.Max(5f, SnapGlobalStrength(gSnap, gGen, gen, Slots.Stun));
                SetGlobalAfflictionFast(Slots.Stun, "stun", val);
                human.Stun = val;
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }
        }

        if ((hotMask & (uint)HotGroups.BurnInputs) != 0u)
        {
            bool hasBurn = SnapPresent(gGen, gen, Slots.Burn);
            bool hasFirst = SnapPresent(gGen, gen, Slots.FirstDegreeBurn);
            bool hasSecond = SnapPresent(gGen, gen, Slots.SecondDegreeBurn);
            bool hasThird = SnapPresent(gGen, gen, Slots.ThirdDegreeBurn);
            if (hasBurn || hasFirst || hasSecond || hasThird)
            {
                ExecuteBurnManagerAllLimbsFast(hasBurn, hasFirst, hasSecond, hasThird);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }
        }

        if ((seenConstMask & ConstBitBloodPressure) == 0)
        {
            ExecuteBloodPressureFast(charHealth, gSnap, gGen, gen, "bloodpressure");
            gSnap = globalSnap;
            gGen = globalSnapGen;
            gen = cycleGen;
            hotMask = snapHotGroupMask;
        }

        if ((seenConstMask & ConstBitHypoxemia) == 0 && !stasis)
        {
            float availOxy = fVals[FloatStat.AvailableOxygen];
            if ((hotMask & (uint)HotGroups.HypoxemiaInputs) != 0u
                || availOxy < 50f
                || availOxy > 100f
                || fVals[FloatStat.BloodAmount] < 60f
                || SnapGlobalStrength(gSnap, gGen, gen, Slots.BloodPressure) < 70f)
            {
                ExecuteHypoxemiaFast(gSnap, gGen, gen, "hypoxemia", dT);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }
        }

        if ((seenConstMask & ConstBitImmunity) == 0)
        {
            int immSlot = Slots.Immunity;
            bool skipImmunity = false;
            if ((uint)immSlot < (uint)gGen.Length && gGen[immSlot] == gen)
            {
                Affliction? immAff = gSnap[immSlot];
                if (immAff != null && immAff.Strength == 100f && dT >= 0f)
                {
                    skipImmunity = true;
                }
            }

            if (!skipImmunity)
            {
                ExecuteImmunitySlow(human, charHealth, "immunity", dT);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }
        }

        if ((seenConstMask & ConstBitOnWheelchair) == 0)
        {
            Item? outerWear = GetOuterWearInCycleFast(human);
            bool hasWheelchairMask = (hotMask & (uint)HotGroups.WheelchairOrProne) != 0u;
            bool keep = (!hasWheelchairMask || SnapGlobalStrength(gSnap, gGen, gen, Slots.Unconsciousness) <= 0f)
                && ((this.Symptoms.HasAnySymptoms && HasSymptomFast(Sym.OnWheelchair, "onwheelchair"))
                    || (outerWear != null && outerWear.Prefab.Identifier == NTAfflictionsToAdd.NtWheelchairId));

            if (keep || (hasWheelchairMask && SnapPresent(gGen, gen, Slots.OnWheelchair)))
            {
                SetGlobalAfflictionFast(Slots.OnWheelchair, "onwheelchair", keep ? 2f : 0f);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }

            if (!keep)
            {
                if (this.Symptoms.HasAnySymptoms)
                {
                    SetSymptomFalseFast(Sym.OnWheelchair, "onwheelchair");
                    gSnap = globalSnap;
                    gGen = globalSnapGen;
                    gen = cycleGen;
                    hotMask = snapHotGroupMask;
                }
            }
            else
            {
                ExecuteOnWheelchairActive(charHealth);
                gSnap = globalSnap;
                gGen = globalSnapGen;
                gen = cycleGen;
                hotMask = snapHotGroupMask;
            }
        }

        if ((seenConstMask & ConstBitForceProne) == 0)
        {
            bool hasProneMask = (hotMask & (uint)HotGroups.WheelchairOrProne) != 0u;
            bool keep = (!hasProneMask || SnapGlobalStrength(gSnap, gGen, gen, Slots.Unconsciousness) <= 0f)
                && !human.IsClimbing
                && !bVals[BoolStat.Wheelchaired]
                && ((this.Symptoms.HasAnySymptoms && HasSymptomFast(Sym.ForceProne, "forceprone"))
                    || (bVals[BoolStat.LockLeftLeg] && bVals[BoolStat.LockRightLeg]));

            if (keep || (hasProneMask && SnapPresent(gGen, gen, Slots.ForceProne)))
            {
                SetGlobalAfflictionFast(Slots.ForceProne, "forceprone", keep ? 2f : 0f);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteBurnManagerAllLimbsFast(bool hasBurn, bool hasFirst, bool hasSecond, bool hasThird)
    {
        List<LimbType> limbsToCheck = HF.LimbsToCheck;
        int limbsCount = limbsToCheck.Count;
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
                    ExecuteBurnManagerActive(limb, hasBurn, hasFirst, hasSecond, hasThird);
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
                    ExecuteBurnManagerActive(limb, hasBurn, hasFirst, hasSecond, hasThird);
                }
            }
        }
    }

    internal void InvokeBuiltinConst(BuiltinConstKind kind, string id, LimbType limb, float dT)
    {
        if (cycleDepth > 0)
        {
            InvokeBuiltinConstInCycle(kind, id, limb, dT);
            return;
        }

        BeginUpdateCycle();
        try
        {
            SyncBuiltinStatsFromDicts();
            InvokeBuiltinConstInCycle(kind, id, limb, dT);
        }
        finally
        {
            EndUpdateCycle();
        }
    }

    internal void InvokeBuiltinActive(BuiltinActiveKind kind, string id, LimbType limb, float dT)
    {
        if (cycleDepth > 0)
        {
            TryExecuteBuiltinActiveFast((byte)kind, id, limb, dT);
            return;
        }

        BeginUpdateCycle();
        try
        {
            SyncBuiltinStatsFromDicts();
            TryExecuteBuiltinActiveFast((byte)kind, id, limb, dT);
        }
        finally
        {
            EndUpdateCycle();
        }
    }

    private void InvokeBuiltinConstInCycle(BuiltinConstKind kind, string id, LimbType limb, float dT)
    {
        Character? human = this.Human;
        CharacterHealth? charHealth = human?.CharacterHealth;
        if (human == null || charHealth == null)
        {
            return;
        }

        EnsureSnapshotSynced(charHealth);
        ExecuteBuiltinConstBody(kind, human, charHealth, globalSnap, globalSnapGen, cycleGen, id, limb, dT);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool ExecuteBuiltinConstBody(
        BuiltinConstKind kind,
        Character human,
        CharacterHealth charHealth,
        Affliction?[] gSnap,
        uint[] gGen,
        uint gen,
        string affID,
        LimbType limb,
        float dT)
    {
        switch (kind)
        {
            case BuiltinConstKind.LungDamage:
            {
                if (GetBoolStatFast(BoolStat.Stasis)) return true;

                float curStr = SnapGlobalStrength(gSnap, gGen, gen, Slots.LungDamage);
                float newOrganDamage = GetFloatStatFast(FloatStat.NewOrganDamage);
                if (curStr <= 0f && newOrganDamage == 0f
                    && GetFloatStatFast(FloatStat.HealingRate) >= 0f
                    && GetFloatStatFast(FloatStat.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !SnapPresent(gGen, gen, Slots.LungDamage))
                {
                    return true;
                }

                ExecuteLungDamageActive(affID, curStr, newOrganDamage, dT);
                return true;
            }

            case BuiltinConstKind.IncreasedHeartrate:
                ExecuteIncreasedHeartrateBody(charHealth, gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinConstKind.HeartDamage:
            {
                if (GetBoolStatFast(BoolStat.Stasis)) return true;

                float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.HeartDamage);
                float newOrganDamage = GetFloatStatFast(FloatStat.NewOrganDamage);
                if (str <= 0f && newOrganDamage == 0f
                    && GetFloatStatFast(FloatStat.HealingRate) >= 0f
                    && GetFloatStatFast(FloatStat.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !SnapPresent(gGen, gen, Slots.HeartDamage))
                {
                    return true;
                }

                ExecuteHeartDamageActive(affID, str, newOrganDamage, dT);
                return true;
            }

            case BuiltinConstKind.KidneyDamage:
            {
                if (GetBoolStatFast(BoolStat.Stasis)) return true;

                float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.KidneyDamage);
                float newOrganDamage = GetFloatStatFast(FloatStat.NewOrganDamage);
                float bp = SnapGlobalStrength(gSnap, gGen, gen, Slots.BloodPressure);
                if (str <= 0f && newOrganDamage == 0f && bp <= 120f
                    && GetFloatStatFast(FloatStat.HealingRate) >= 0f
                    && GetFloatStatFast(FloatStat.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !SnapPresent(gGen, gen, Slots.KidneyDamage))
                {
                    return true;
                }

                ExecuteKidneyDamageActive(affID, str, newOrganDamage, bp, dT);
                return true;
            }

            case BuiltinConstKind.LiverDamage:
            {
                if (GetBoolStatFast(BoolStat.Stasis)) return true;

                float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.LiverDamage);
                float newOrganDamage = GetFloatStatFast(FloatStat.NewOrganDamage);
                if (str <= 0f && newOrganDamage == 0f
                    && GetFloatStatFast(FloatStat.HealingRate) >= 0f
                    && GetFloatStatFast(FloatStat.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !SnapPresent(gGen, gen, Slots.LiverDamage))
                {
                    return true;
                }

                ExecuteLiverDamageActive(affID, str, newOrganDamage, dT);
                return true;
            }

            case BuiltinConstKind.GiveIn:
            {
                bool needsGiveIn = HasSymptomFast(Sym.Unconsciousness, "unconsciousness")
                    || SnapGlobalStrength(gSnap, gGen, gen, Slots.Unconsciousness) > 0f
                    || SnapGlobalStrength(gSnap, gGen, gen, Slots.SpinalCordInjury) > 0f;

                if (needsGiveIn || SnapPresent(gGen, gen, Slots.GiveIn))
                {
                    SetGlobalAfflictionFast(Slots.GiveIn, affID, needsGiveIn ? 2f : 0f);
                }
                return true;
            }

            case BuiltinConstKind.LockedHands:
                ExecuteLockedHandsFast(human, gGen, gen, affID);
                return true;

            case BuiltinConstKind.Neurotrauma:
                if (GetBoolStatFast(BoolStat.Stasis)) return true;
                ExecuteNeurotraumaFast(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinConstKind.Slowdown:
            {
                float slowdown = GetFloatStatFast(FloatStat.Slowdown);
                int slowdownSlot = Slots.Slowdown;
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
                if (SnapGlobalStrength(gSnap, gGen, gen, Slots.SpinalCordInjury) > 0f
                    || SnapGlobalStrength(gSnap, gGen, gen, Slots.Anesthesia) > 15f
                    || HasSymptomFast(Sym.Unconsciousness, "unconsciousness"))
                {
                    float val = Math.Max(5f, SnapGlobalStrength(gSnap, gGen, gen, Slots.Stun));
                    SetGlobalAfflictionFast(Slots.Stun, affID, val);
                    human.Stun = val;
                }
                return true;
            }

            case BuiltinConstKind.BurnManager:
            {
                bool hasBurn = SnapPresent(gGen, gen, Slots.Burn);
                bool hasFirst = SnapPresent(gGen, gen, Slots.FirstDegreeBurn);
                bool hasSecond = SnapPresent(gGen, gen, Slots.SecondDegreeBurn);
                bool hasThird = SnapPresent(gGen, gen, Slots.ThirdDegreeBurn);
                if (hasBurn || hasFirst || hasSecond || hasThird)
                {
                    ExecuteBurnManagerActive(limb, hasBurn, hasFirst, hasSecond, hasThird);
                }
                return true;
            }

            case BuiltinConstKind.BloodPressure:
                ExecuteBloodPressureBody(gSnap, gGen, gen, affID);
                return true;

            case BuiltinConstKind.Hypoxemia:
                if (GetBoolStatFast(BoolStat.Stasis)) return true;
                ExecuteHypoxemiaFast(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinConstKind.Immunity:
                ExecuteImmunityBody(human, gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinConstKind.OnWheelchair:
            {
                Item? outerWear = GetOuterWearInCycleFast(human);
                bool keep = SnapGlobalStrength(gSnap, gGen, gen, Slots.Unconsciousness) <= 0f
                    && (HasSymptomFast(Sym.OnWheelchair, "onwheelchair")
                        || (outerWear != null && outerWear.Prefab.Identifier == NTAfflictionsToAdd.NtWheelchairId));

                if (keep || SnapPresent(gGen, gen, Slots.OnWheelchair))
                {
                    SetGlobalAfflictionFast(Slots.OnWheelchair, affID, keep ? 2f : 0f);
                }

                if (!keep)
                {
                    SetSymptomFalseFast(Sym.OnWheelchair, affID);
                }
                else
                {
                    ExecuteOnWheelchairActive(charHealth);
                }
                return true;
            }

            case BuiltinConstKind.ForceProne:
            {
                bool keep = SnapGlobalStrength(gSnap, gGen, gen, Slots.Unconsciousness) <= 0f
                    && !human.IsClimbing
                    && !GetBoolStatFast(BoolStat.Wheelchaired)
                    && (HasSymptomFast(Sym.ForceProne, "forceprone")
                        || (GetBoolStatFast(BoolStat.LockLeftLeg) && GetBoolStatFast(BoolStat.LockRightLeg)));

                if (keep || SnapPresent(gGen, gen, Slots.ForceProne))
                {
                    SetGlobalAfflictionFast(Slots.ForceProne, affID, keep ? 2f : 0f);
                }
                return true;
            }

            default:
                return false;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool TryExecuteBuiltinActiveFast(byte activeKind, string affID, LimbType limb, float dT)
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

        switch ((BuiltinActiveKind)activeKind)
        {
            case BuiltinActiveKind.OxygenLow:
                if (SnapGlobalStrength(gSnap, gGen, gen, Slots.RespiratoryArrest) > 0f)
                {
                    AddGlobalAfflictionFast(Slots.OxygenLow, affID, 15f * dT);
                }
                return true;

            case BuiltinActiveKind.Drunk:
                if (SnapGlobalStrength(gSnap, gGen, gen, Slots.Drunk) > 100f)
                {
                    SetSymptomTrueFast(Sym.Vomiting, "vomiting", 2);
                }
                return true;

            case BuiltinActiveKind.RadiationSickness:
                ExecuteRadiationSicknessActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.RespiratoryArrest:
                ExecuteRespiratoryArrestActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.FracturedRibs:
                if (SnapGlobalStrength(gSnap, gGen, gen, Slots.FracturedRibs) > 0f)
                {
                    AddGlobalAfflictionFast(Slots.FracturedRibs, affID, 4f * dT);
                }
                if (GetGlobalStrengthFast(Slots.FracturedRibs, affID) > 0f
                    && GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                    && !GetBoolStatFast(BoolStat.Sedated))
                {
                    SetSymptomTrueFast(Sym.ChestPain, "chestpain", 3);
                }
                return true;

            case BuiltinActiveKind.FracturedNeck:
                if (SnapGlobalStrength(gSnap, gGen, gen, Slots.FracturedNeck) > 0f)
                {
                    AddGlobalAfflictionFast(Slots.FracturedNeck, affID, 4f * dT);
                }
                return true;

            case BuiltinActiveKind.FracturedSkull:
                if (SnapGlobalStrength(gSnap, gGen, gen, Slots.FracturedSkull) > 0f)
                {
                    AddGlobalAfflictionFast(Slots.FracturedSkull, affID, 4f * dT);
                }
                if (GetGlobalStrengthFast(Slots.FracturedSkull, affID) > 0f
                    && GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                {
                    SetSymptomTrueFast(Sym.Headache, "headache", 3);
                }
                return true;

            case BuiltinActiveKind.OpiateOverdose:
                ExecuteOpiateOverdoseActive(gSnap, gGen, gen, dT);
                return true;

            case BuiltinActiveKind.Tamponade:
                ExecuteTamponadeActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.Fibrillation:
            {
                if (SnapGlobalStrength(gSnap, gGen, gen, Slots.CardiacArrest) >= 1f
                    || SnapGlobalStrength(gSnap, gGen, gen, Slots.HeartRemoved) >= 1f)
                {
                    SetGlobalAfflictionFast(Slots.Fibrillation, affID, 0f);
                    return true;
                }
                float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.Fibrillation);
                if (str > 20f && HF.Chance((float)Math.Pow(str / 100f, 4f)))
                {
                    AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
                }
                return true;
            }

            case BuiltinActiveKind.CardiacArrest:
                AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", 0.18f * dT);
                if (GetGlobalStrengthFast(Slots.CardiacArrest, affID) > 1f && HF.Chance(0.05f))
                {
                    AddGlobalAfflictionFast(Slots.Coma, "coma", 14f);
                }
                return true;

            case BuiltinActiveKind.InfectedCavity:
                ExecuteInfectedCavityActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.Pneumothorax:
                ExecutePneumothoraxActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.Luabotomy:
            {
                int luaSlot = Slots.Luabotomy;
                if ((uint)luaSlot < (uint)gGen.Length && gGen[luaSlot] == gen)
                {
                    Affliction? existing = gSnap[luaSlot];
                    if (existing != null
                        && existing.Strength == 0.1f
                        && existing.Prefab.Duration == 0f
                        && charHealth.MaxVitality == 100f)
                    {
                        return true;
                    }
                }
                SetGlobalAfflictionFast(luaSlot, affID, 0.1f);
                return true;
            }

            case BuiltinActiveKind.Stasis:
                ExecuteStasisActive(affID, dT);
                return true;

            case BuiltinActiveKind.OpiateWithdrawal:
                ExecuteOpiateWithdrawalActive(gSnap, gGen, gen);
                return true;

            case BuiltinActiveKind.Coma:
                ExecuteComaActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.AfAdrenaline:
                AddGlobalAfflictionFast(Slots.AfAdrenaline, affID, -1f * dT);
                if (GetGlobalStrengthFast(Slots.AfAdrenaline, affID) > 1f)
                {
                    SetSymptomTrueFast(Sym.Hyperventilation, "hyperventilation", 2);
                }
                return true;

            case BuiltinActiveKind.AfThiamine:
                AddGlobalAfflictionFast(Slots.AfThiamine, affID, -0.25f * dT);
                return true;

            case BuiltinActiveKind.AfAntibiotics:
                ExecuteAfAntibioticsActive(affID, dT);
                return true;

            case BuiltinActiveKind.TraumaticShock:
                ExecuteTraumaticShockActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.InternalBleeding:
                ExecuteInternalBleedingActive(affID, dT);
                return true;

            case BuiltinActiveKind.BoneDamage:
                ExecuteBoneDamageActive(human, gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.SuturedI:
                AddLimbAfflictionFast(Slots.SuturedI, affID, limb, -1f * dT);
                return true;

            case BuiltinActiveKind.SuturedW:
                AddLimbAfflictionFast(Slots.SuturedW, affID, limb, -0.3f * dT);
                return true;

            case BuiltinActiveKind.Bleeding:
                ExecuteBleedingActive(human, gGen, gen, affID, limb, dT);
                return true;

            case BuiltinActiveKind.StimulatedBoneGrowth:
                if (GetLimbStrengthFast(Slots.StimulatedBoneGrowth, limb, affID) > 0f)
                {
                    AddLimbAfflictionFast(Slots.StimulatedBoneGrowth, affID, limb, -0.5f * dT);
                }
                return true;

            case BuiltinActiveKind.FracturedExtremity:
                ExecuteFracturedExtremityActive(human, gSnap, gGen, gen, affID, limb, dT);
                return true;

            case BuiltinActiveKind.Dislocation:
                ExecuteDislocationActive(gGen, gen, affID, limb, dT);
                return true;

            case BuiltinActiveKind.Tourniqueted:
                if (GetLimbStrengthFast(Slots.Tourniqueted, limb, affID) > 0f && HF.Chance(0.1f))
                {
                    AddLimbAfflictionFast(Slots.Gangrene, "gangrene", limb, 0.5f * NTConfig.Hot.GangreneSpeed * dT);
                }
                return true;

            case BuiltinActiveKind.PlasterCast:
                ExecutePlasterCastActive(human, affID, limb, dT);
                return true;

            case BuiltinActiveKind.Gangrene:
                ExecuteGangreneActive(human, affID, limb, dT);
                return true;

            case BuiltinActiveKind.Bandaged:
                ExecuteBandagedActive(gGen, gen, affID, limb, dT);
                return true;

            case BuiltinActiveKind.BandagedDirty:
                ExecuteBandagedDirtyActive(gGen, gen, affID, limb, dT);
                return true;

            case BuiltinActiveKind.Iced:
                ExecuteIcedActive(gGen, gen, affID, limb, dT);
                return true;

            case BuiltinActiveKind.Ointmented:
                if (GetLimbStrengthFast(Slots.Ointmented, limb, affID) > 0f)
                {
                    AddLimbAfflictionFast(Slots.Ointmented, affID, limb, -0.6f * dT);
                }
                return true;

            case BuiltinActiveKind.InfectedWound:
                ExecuteInfectedWoundActive(gSnap, gGen, gen, affID, limb, dT);
                return true;

            case BuiltinActiveKind.ForeignBody:
                ExecuteForeignBodyActive(human, gGen, gen, affID, limb, dT);
                return true;

            case BuiltinActiveKind.Burn:
                ExecuteOpenWoundActive(gSnap, gGen, gen, Slots.Burn, LimbSlots.Burn, affID, limb, dT, 50f, 20f);
                return true;

            case BuiltinActiveKind.Lacerations:
                ExecuteOpenWoundActive(gSnap, gGen, gen, Slots.Lacerations, LimbSlots.Lacerations, affID, limb, dT, 50f, 40f);
                return true;

            case BuiltinActiveKind.GunshotWound:
                ExecuteOpenWoundActive(gSnap, gGen, gen, Slots.GunshotWound, LimbSlots.GunshotWound, affID, limb, dT, 50f, 40f);
                return true;

            case BuiltinActiveKind.ExplosionDamage:
                ExecuteOpenWoundActive(gSnap, gGen, gen, Slots.ExplosionDamage, LimbSlots.ExplosionDamage, affID, limb, dT, 50f, 40f);
                return true;

            case BuiltinActiveKind.BiteWounds:
                ExecuteOpenWoundActive(gSnap, gGen, gen, Slots.BiteWounds, LimbSlots.BiteWounds, affID, limb, dT, 100f, 30f);
                return true;

            case BuiltinActiveKind.BluntTrauma:
                ExecuteBluntTraumaActive(gSnap, gGen, gen, affID, limb, dT);
                return true;

            case BuiltinActiveKind.InternalDamage:
            {
                float str = GetLimbStrengthFast(Slots.InternalDamage, limb, affID);
                if (str != 0f && str < 50f)
                {
                    AddLimbAfflictionFast(Slots.InternalDamage, affID, limb, -0.05f * GetFloatStatFast(FloatStat.HealingRate) * dT);
                }
                return true;
            }

            case BuiltinActiveKind.Alkalosis:
                ExecuteAlkalosisActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.Acidosis:
                ExecuteAcidosisActive(affID, dT);
                return true;

            case BuiltinActiveKind.Sepsis:
                ExecuteSepsisActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.Vomiting:
                AddGlobalAfflictionFast(Slots.Alkalosis, "alkalosis", Math.Clamp(SnapGlobalStrength(gSnap, gGen, gen, Slots.Vomiting), 0f, 1f) * 0.1f * dT);
                return true;

            case BuiltinActiveKind.NauseaNt:
            {
                float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.NauseaNt);
                if (str > 0f)
                {
                    AddGlobalAfflictionFast(Slots.Alkalosis, "alkalosis", Math.Clamp(str, 0f, 1f) * 0.1f * dT);
                }
                return true;
            }

            case BuiltinActiveKind.ShortnessOfBreath:
                if (SnapGlobalStrength(gSnap, gGen, gen, Slots.RespiratoryArrest) > 0f)
                {
                    SetGlobalAfflictionFast(Slots.ShortnessOfBreath, affID, 0f);
                    SetSymptomFalseFast(Sym.ShortnessOfBreath, affID);
                }
                return true;

            case BuiltinActiveKind.Hyperventilation:
                if (SnapGlobalStrength(gSnap, gGen, gen, Slots.RespiratoryArrest) > 0f)
                {
                    SetGlobalAfflictionFast(Slots.Hyperventilation, affID, 0f);
                    SetSymptomFalseFast(Sym.Hyperventilation, affID);
                    return true;
                }
                AddGlobalAfflictionFast(Slots.Alkalosis, "alkalosis", Math.Clamp(SnapGlobalStrength(gSnap, gGen, gen, Slots.Hyperventilation), 0f, 1f) * 0.09f * dT);
                return true;

            case BuiltinActiveKind.Hypoventilation:
                ExecuteHypoventilationActive(gSnap, gGen, gen, affID, dT);
                return true;

            case BuiltinActiveKind.Concussion:
                ExecuteConcussionActive(affID, dT);
                return true;

            case BuiltinActiveKind.Inflammation:
            {
                float str = GetLimbStrengthFast(Slots.Inflammation, limb, affID);
                if (str > 0f)
                {
                    SetLimbAfflictionFast(Slots.Inflammation, affID, limb, str - (0.1f * dT));
                }
                return true;
            }

            case BuiltinActiveKind.Seizure:
                ExecuteSeizureActive(affID, dT);
                return true;

            default:
                return false;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteSeizureActive(string affID, float dT)
    {
        AddGlobalAfflictionFast(Slots.Seizure, affID, -1f * dT);
        if (GetGlobalStrengthFast(Slots.Seizure, affID) > 0.1f)
        {
            SetSymptomTrueFast(Sym.Unconsciousness, "unconsciousness", 2);
            List<LimbType> limbs = HF.LimbsToCheck;
            for (int i = 0; i < limbs.Count; i++)
            {
                if (HF.Chance(0.5f))
                {
                    AddLimbAfflictionFast(Slots.Spasm, "spasm", limbs[i], 10f);
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteRadiationSicknessActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        float strength = SnapGlobalStrength(gSnap, gGen, gen, Slots.RadiationSickness);
        AddGlobalAfflictionFast(Slots.RadiationSickness, affID, -0.02f * dT);

        if (strength > 25f && !GetBoolStatFast(BoolStat.Stasis))
        {
            float excess = Math.Max(strength - 25f, 0f);
            bool hasTags = this.Tags.Tags.Count > 0;
            float lungMult = hasTags ? NTC.GetMultiplier(this, "lungdamagegain") : 1f;
            AddGlobalAfflictionFast(Slots.LungDamage, "lungdamage", excess / 800f * lungMult * dT);

            float boneMult = hasTags ? NTC.GetMultiplier(this, "bonedamagegain") : 1f;
            AddGlobalAfflictionFast(Slots.BoneDamage, "bonedamage", excess / 600f * boneMult * dT);
        }

        double radSicknessAbove50 = strength >= 50f ? strength : 0;
        if (HF.Chance((float)(radSicknessAbove50 / 200 * 0.1)))
        {
            AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
        }

        if (strength > 80f)
        {
            SetSymptomTrueFast(Sym.NauseaNt, "nausea_nt", 2);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteRespiratoryArrestActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        if (!GetBoolStatFast(BoolStat.Stasis)
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.LungRemoved) <= 0f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.BrainRemoved) <= 0f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.OpiateOverdose) <= 60f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.LungDamage) <= 99f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.TraumaticShock) <= 30f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.Neurotrauma) <= 100f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.Hypoxemia) <= 70f)
        {
            AddGlobalAfflictionFast(
                Slots.RespiratoryArrest,
                affID,
                (2.5f + HF.BoolToNum(SnapGlobalStrength(gSnap, gGen, gen, Slots.Unconsciousness) < 0.1f, 22.5f)) * -dT);
        }

        if (GetGlobalStrengthFast(Slots.CardiacArrest, "cardiacarrest") <= 0f
            && GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") > 0f
            && GetGlobalStrengthFast(Slots.ArtificialVentilation, "artificialventilation") <= 0.1f)
        {
            AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", 0.18f * dT);
        }

        SetSymptomFalseFast(Sym.Hypoventilation, "hypoventilation");
        SetSymptomFalseFast(Sym.Hyperventilation, "hyperventilation");
        SetSymptomFalseFast(Sym.ShortnessOfBreath, "shortnessofbreath");
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteOpiateOverdoseActive(Affliction?[] gSnap, uint[] gGen, uint gen, float dT)
    {
        float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.OpiateOverdose);
        if (str > 30f)
        {
            SetSymptomTrueFast(Sym.Hypoventilation, "hypoventilation", 2);

            if (str > 60f)
            {
                AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);
                SetSymptomTrueFast(Sym.Unconsciousness, "unconsciousness", 2);

                if (HF.Chance(str / 500f))
                {
                    AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteTamponadeActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        if (SnapGlobalStrength(gSnap, gGen, gen, Slots.HeartRemoved) > 0f)
        {
            SetGlobalAfflictionFast(Slots.Tamponade, affID, 0f);
        }

        float str = GetGlobalStrengthFast(Slots.Tamponade, affID);
        if (str > 0f)
        {
            SetGlobalAfflictionFast(
                Slots.Tamponade,
                affID,
                Math.Clamp(
                    str + dT * (0.5f - HF.BoolToNum(str > 5f) * Math.Clamp(GetGlobalStrengthFast(Slots.NeedleC, "needlec"), 0f, 1f)),
                    0f,
                    100f));
        }

        if (str > 10f)
        {
            if (GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") <= 0f)
            {
                SetSymptomTrueFast(Sym.ShortnessOfBreath, "shortnessofbreath", 3);
            }

            if (str > 20f
                && GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                && GetGlobalStrengthFast(Slots.LungRemoved, "lungremoved") <= 0f)
            {
                SetSymptomTrueFast(Sym.Cough, "cough", 3);
            }

            if (str > 30f)
            {
                SetSymptomTrueFast(Sym.Weakness, "weakness", 3);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteInfectedCavityActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        if (GetBoolStatFast(BoolStat.Stasis)) return;

        float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.InfectedCavity);
        if (str > 0f)
        {
            AddGlobalAfflictionFast(Slots.Immunity, "immunity", -dT * Math.Min(1.4f, Math.Max(1f, .8f + str / 100f)));

            float cavityAbove70 = str >= 70f ? str : 0f;
            if (HF.Chance((float)Math.Pow(cavityAbove70 / 100f, 10)))
            {
                AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", dT * NTConfig.Hot.SepsisRate);
            }

            if (str > 5f)
            {
                SetSymptomTrueFast(Sym.Nausea, "nausea", 2);
                SetSymptomTrueFast(Sym.Fever, "fever", 2);

                bool conscious = GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;
                if (conscious && !GetBoolStatFast(BoolStat.Sedated))
                {
                    SetSymptomTrueFast(Sym.AbdominalPain, "abdominalpain", 2);
                }

                if (str > 40f && conscious)
                {
                    SetSymptomTrueFast(Sym.AbdominalDiscomfort, "abdominaldiscomfort", 2);
                }
            }

            if (GetGlobalStrengthFast(Slots.AfAntibiotics, "afantibiotics") < 0.1f || str > 20f)
            {
                if (GetGlobalStrengthFast(Slots.CombatStimulant, "combatstimulant") > 0f) return;

                AddGlobalAfflictionFast(Slots.InfectedCavity, affID, dT * (.65f - .0125f * Math.Max(.44f * GetGlobalStrengthFast(Slots.Immunity, "immunity"), 20f)));
            }
            else
            {
                AddGlobalAfflictionFast(Slots.InfectedCavity, affID, dT * -0.8f);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecutePneumothoraxActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.Pneumothorax);
        if (str > 0f)
        {
            SetGlobalAfflictionFast(
                Slots.Pneumothorax,
                affID,
                Math.Clamp(
                    str + dT * (0.5f - HF.BoolToNum(str > 15f) * Math.Clamp(SnapGlobalStrength(gSnap, gGen, gen, Slots.NeedleC), 0f, 1f)),
                    0f,
                    100f));
        }

        if (str > 15f)
        {
            SetSymptomTrueFast(Sym.Hyperventilation, "hyperventilation", 2);

            if (str > 40f && GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") <= 0f)
            {
                SetSymptomTrueFast(Sym.ShortnessOfBreath, "shortnessofbreath", 2);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteStasisActive(string affID, float dT)
    {
        AddGlobalAfflictionFast(Slots.Stasis, affID, -1f * dT);
        SetSymptomTrueFast(Sym.Unconsciousness, "unconsciousness", 2);
        AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
        AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);

        if (HasGlobalAfflictionFast(Slots.HuskInfection, "huskinfection")
            && GetGlobalStrengthFast(Slots.HuskInfection, "huskinfection") < 100f)
        {
            AddGlobalAfflictionFast(Slots.HuskInfection, "huskinfection", -0.075f * dT);

            if (!HasGlobalAfflictionFast(Slots.HuskInfectionResistance, "huskinfectionresistance")
                || GetGlobalStrengthFast(Slots.HuskInfectionResistance, "huskinfectionresistance") <= 0f)
            {
                AddGlobalAfflictionFast(Slots.HuskInfection, "huskinfection", -0.075f * dT);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteOpiateWithdrawalActive(Affliction?[] gSnap, uint[] gGen, uint gen)
    {
        float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.OpiateWithdrawal);
        if (str > 20f)
        {
            if (SnapGlobalStrength(gSnap, gGen, gen, Slots.Unconsciousness) <= 0f)
            {
                SetSymptomTrueFast(Sym.Craving, "craving", 2);
            }

            if (str > 30f)
            {
                SetSymptomTrueFast(Sym.Sweating, "sweating", 2);

                if (str > 40f)
                {
                    SetSymptomTrueFast(Sym.NauseaNt, "nausea_nt", 2);
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteComaActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        if (GetBoolStatFast(BoolStat.Stasis)) return;

        if (SnapGlobalStrength(gSnap, gGen, gen, Slots.Acidosis) < 20f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.Alkalosis) < 20f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.HeartDamage) < 30f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.LungDamage) < 40f
            && GetFloatStatFast(FloatStat.AvailableOxygen) > 60f)
        {
            AddGlobalAfflictionFast(Slots.Coma, affID, -0.5f * dT);
        }
        else
        {
            AddGlobalAfflictionFast(Slots.Coma, affID, -0.2f * dT);
        }

        float str = GetGlobalStrengthFast(Slots.Coma, affID);
        if (str > 15f)
        {
            SetSymptomTrueFast(Sym.Unconsciousness, "unconsciousness", 2);

            if (str > 40f && HF.Chance(0.03f))
            {
                AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteAfAntibioticsActive(string affID, float dT)
    {
        AddGlobalAfflictionFast(Slots.AfAntibiotics, affID, -0.5f * dT);
        AddGlobalAfflictionFast(Slots.OrganDamage, "organdamage", 0.2f * dT);
        AddGlobalAfflictionFast(Slots.KidneyDamage, "kidneydamage", 0.175f * dT);
        AddGlobalAfflictionFast(Slots.LiverDamage, "liverdamage", 0.175f * dT);
        AddGlobalAfflictionFast(Slots.HeartDamage, "heartdamage", 0.1f * dT);
        AddGlobalAfflictionFast(Slots.LungDamage, "lungdamage", 0.1f * dT);

        if (HasGlobalAfflictionFast(Slots.HuskInfection, "huskinfection")
            && GetGlobalStrengthFast(Slots.HuskInfection, "huskinfection") < 75f)
        {
            AddGlobalAfflictionFast(Slots.HuskInfection, "huskinfection", -0.5f * dT);
        }

        if (GetGlobalStrengthFast(Slots.Sepsis, "sepsis") > 0f)
        {
            AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", -1f * dT);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteTraumaticShockActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        if (SnapGlobalStrength(gSnap, gGen, gen, Slots.TShockTimeout) > 0f)
        {
            SetGlobalAfflictionFast(Slots.TraumaticShock, affID, 0f);
            return;
        }

        bool isSedated = GetBoolStatFast(BoolStat.Sedated);
        bool isSafeSurgery = SnapGlobalStrength(gSnap, gGen, gen, Slots.SafeSurgery) > 0f;
        bool isAnesthesized = SnapGlobalStrength(gSnap, gGen, gen, Slots.Anesthesia) > 15f;
        bool shouldReduce = (isSedated && isSafeSurgery) || isAnesthesized;

        AddGlobalAfflictionFast(Slots.TraumaticShock, affID, (0.5f + HF.BoolToNum(shouldReduce, 1.5f)) * -dT);

        float str = GetGlobalStrengthFast(Slots.TraumaticShock, affID);
        if (str > 5f)
        {
            if (GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") < 0.1f)
            {
                AddGlobalAfflictionFast(Slots.ShockPain, "shockpain", 10f * dT);
                AddGlobalAfflictionFast(Slots.Psychosis, "psychosis", str / 100f * dT);
            }

            if (str > 30f && HF.Chance(0.2f))
            {
                AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);
            }

            if (str > 40f && HF.Chance(0.1f))
            {
                AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteInternalBleedingActive(string affID, float dT)
    {
        if (GetBoolStatFast(BoolStat.Stasis)) return;

        AddGlobalAfflictionFast(Slots.InternalBleeding, affID, -dT * 0.02f * GetFloatStatFast(FloatStat.ClottingRate));

        float str = GetGlobalStrengthFast(Slots.InternalBleeding, affID);
        if (str > 0f)
        {
            AddGlobalAfflictionFast(Slots.Bloodloss, "bloodloss", str * (1f / 40f) * dT);

            if (str > 50f)
            {
                SetSymptomTrueFast(Sym.VomitingBlood, "vomitingblood", 2);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteBoneDamageActive(Character human, Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        if (GetBoolStatFast(BoolStat.Stasis)) return;

        float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.BoneDamage);
        if (!(str > 0f)) return;

        SetGlobalAfflictionFast(Slots.BoneDamage, affID, HF.OrganDamageCalc(this, str, dT));

        float boneGrowthCount = GetFloatStatFast(FloatStat.BonegrowthCount);
        if (str < 90f)
        {
            if (boneGrowthCount != 0f)
            {
                AddGlobalAfflictionFast(Slots.BoneDamage, affID, -boneGrowthCount * 0.3f * dT);
            }
        }
        else if (boneGrowthCount >= 6f)
        {
            AddGlobalAfflictionFast(Slots.BoneDamage, affID, -2f * dT);
        }

        if (str <= 90f) return;

        List<LimbType> limbs = HF.LimbsToCheck;
        for (int i = 0; i < limbs.Count; i++)
        {
            if (HF.Chance(0.01f))
            {
                HF.BreakLimb(human, limbs[i]);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteBleedingActive(Character human, uint[] gGen, uint gen, string affID, LimbType limb, float dT)
    {
        float str;
        bool tourniqueted;
        float bandaged;
        float dirty;

        if (TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out bool isSevered))
        {
            Affliction?[] lSnap = limbSnap;
            uint[] lGen = limbSnapGen;
            str = SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bleeding, healthIndex);
            if (!(str > 0f)) return;

            tourniqueted = !isSevered
                && SnapPresent(gGen, gen, Slots.Tourniqueted)
                && SnapLimbHasCompact(lSnap, lGen, gen, LimbSlots.Tourniqueted, healthIndex);

            if (!tourniqueted)
            {
                float res = !hasAnyResistanceAffliction && human.abilityResistances.Count == 0
                    ? 0f
                    : GetResistanceFast(Slots.Bloodloss, "bloodloss", limb);
                AddGlobalAfflictionFast(Slots.Bloodloss, "bloodloss", str * (1f - res) / 60f * dT);
            }

            if (cycleGen == gen)
            {
                lSnap = limbSnap;
                lGen = limbSnapGen;
                bandaged = SnapPresent(globalSnapGen, gen, Slots.Bandaged) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bandaged, healthIndex) : 0f;
                dirty = SnapPresent(globalSnapGen, gen, Slots.BandagedDirty) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.BandagedDirty, healthIndex) : 0f;
            }
            else
            {
                bandaged = HasAnyAfflictionInSnap(Slots.Bandaged) ? GetLimbStrengthFast(Slots.Bandaged, limb, "bandaged") : 0f;
                dirty = HasAnyAfflictionInSnap(Slots.BandagedDirty) ? GetLimbStrengthFast(Slots.BandagedDirty, limb, "bandageddirty") : 0f;
            }

            AddLimbAfflictionAtIndexFast(
                Slots.Bleeding,
                LimbSlots.Bleeding,
                affID,
                limb,
                healthIndex,
                -(GetFloatStatFast(FloatStat.ClottingRate) * 0.1f
                    + Math.Clamp(bandaged, 0f, 1f) * 0.5f
                    + Math.Clamp(dirty, 0f, 1f) * 0.25f) * dT);
            return;
        }
        else
        {
            str = GetLimbStrengthFast(Slots.Bleeding, limb, affID);
            if (!(str > 0f)) return;

            if (!HasAnyAfflictionInSnap(Slots.Tourniqueted)
                || !HasLimbAfflictionFast(Slots.Tourniqueted, limb, "tourniqueted"))
            {
                float res = !hasAnyResistanceAffliction && human.abilityResistances.Count == 0
                    ? 0f
                    : GetResistanceFast(Slots.Bloodloss, "bloodloss", limb);
                AddGlobalAfflictionFast(Slots.Bloodloss, "bloodloss", str * (1f - res) / 60f * dT);
            }

            bandaged = HasAnyAfflictionInSnap(Slots.Bandaged) ? GetLimbStrengthFast(Slots.Bandaged, limb, "bandaged") : 0f;
            dirty = HasAnyAfflictionInSnap(Slots.BandagedDirty) ? GetLimbStrengthFast(Slots.BandagedDirty, limb, "bandageddirty") : 0f;
        }

        AddLimbAfflictionFast(
            Slots.Bleeding,
            affID,
            limb,
            -(GetFloatStatFast(FloatStat.ClottingRate) * 0.1f
                + Math.Clamp(bandaged, 0f, 1f) * 0.5f
                + Math.Clamp(dirty, 0f, 1f) * 0.25f) * dT);
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteFracturedExtremityActive(Character human, Affliction?[] gSnap, uint[] gGen, uint gen, string affID, LimbType limb, float dT)
    {
        float str;
        bool hasCast;
        bool hasBandage;

        if (TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out bool isSevered))
        {
            Affliction?[] lSnap = limbSnap;
            uint[] lGen = limbSnapGen;
            str = SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.FracturedExtremity, healthIndex);
            if (!(str > 0f)) return;

            hasCast = !isSevered
                && SnapPresent(gGen, gen, Slots.PlasterCast)
                && SnapLimbHasCompact(lSnap, lGen, gen, LimbSlots.PlasterCast, healthIndex);
            hasBandage = !isSevered
                && ((SnapPresent(gGen, gen, Slots.Bandaged) && SnapLimbHasCompact(lSnap, lGen, gen, LimbSlots.Bandaged, healthIndex))
                    || (SnapPresent(gGen, gen, Slots.BandagedDirty) && SnapLimbHasCompact(lSnap, lGen, gen, LimbSlots.BandagedDirty, healthIndex)));
        }
        else
        {
            str = GetLimbStrengthFast(Slots.FracturedExtremity, limb, affID);
            if (!(str > 0f)) return;

            hasCast = HasAnyAfflictionInSnap(Slots.PlasterCast)
                && HasLimbAfflictionFast(Slots.PlasterCast, limb, "plastercast");
            hasBandage = (HasAnyAfflictionInSnap(Slots.Bandaged) && HasLimbAfflictionFast(Slots.Bandaged, limb, "bandaged"))
                || (HasAnyAfflictionInSnap(Slots.BandagedDirty) && HasLimbAfflictionFast(Slots.BandagedDirty, limb, "bandageddirty"));
        }

        if (limb == LimbType.LeftArm || limb == LimbType.RightArm)
        {
            if (str > 90f && str < 100f && hasBandage)
            {
                return;
            }
        }

        if (!hasCast)
        {
            AddLimbAfflictionFast(Slots.FracturedExtremity, affID, limb, 2f * dT);
        }

        if (!hasCast && (limb == LimbType.LeftLeg || limb == LimbType.RightLeg))
        {
            if (HasGlobalAfflictionFast(Slots.AfAdrenaline, "afadrenaline", 1f)
                && !human.IsRagdolled
                && !human.IsIncapacitated
                && GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                && GetGlobalStrengthFast(Slots.Paralysis, "paralysis") <= 0f
                && human.AnimController.TargetMovement.LengthSquared() > 0.01f)
            {
                AddLimbAfflictionFast(Slots.Bleeding, "bleeding", limb, 5f);
            }
        }

        if (!hasCast && !GetBoolStatFast(BoolStat.Sedated) && (HF.LimbIsExtremity(limb) || !hasBandage))
        {
            SetSymptomTrueFast(Sym.IntensePain, "intensepain", 2, limb);
            AddLimbAfflictionFast(Slots.InternalDamage, "internaldamage", limb, 0.1f * dT);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteDislocationActive(uint[] gGen, uint gen, string affID, LimbType limb, float dT)
    {
        float str;
        bool unprotected;

        if (TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _))
        {
            Affliction?[] lSnap = limbSnap;
            uint[] lGen = limbSnapGen;
            str = SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Dislocation, healthIndex);
            if (!(str > 0f)) return;
            if (GetBoolStatFast(BoolStat.Sedated)) return;

            unprotected = (!SnapPresent(gGen, gen, Slots.PlasterCast) || SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.PlasterCast, healthIndex) <= 0f)
                && (!SnapPresent(gGen, gen, Slots.Bandaged) || SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bandaged, healthIndex) <= 0f)
                && (!SnapPresent(gGen, gen, Slots.BandagedDirty) || SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.BandagedDirty, healthIndex) <= 0f);
        }
        else
        {
            str = GetLimbStrengthFast(Slots.Dislocation, limb, affID);
            if (!(str > 0f)) return;
            if (GetBoolStatFast(BoolStat.Sedated)) return;

            unprotected = (!HasAnyAfflictionInSnap(Slots.PlasterCast) || GetLimbStrengthFast(Slots.PlasterCast, limb, "plastercast") <= 0f)
                && (!HasAnyAfflictionInSnap(Slots.Bandaged) || GetLimbStrengthFast(Slots.Bandaged, limb, "bandaged") <= 0f)
                && (!HasAnyAfflictionInSnap(Slots.BandagedDirty) || GetLimbStrengthFast(Slots.BandagedDirty, limb, "bandageddirty") <= 0f);
        }

        if (unprotected)
        {
            AddLimbAfflictionFast(Slots.InternalDamage, "internaldamage", limb, 0.1f * dT);
            if (limb == LimbType.LeftLeg || limb == LimbType.RightLeg)
            {
                SetFloatStatFast(FloatStat.SpeedMultiplier, GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.8f);
            }

            SetSymptomTrueFast(Sym.IntensePain, "intensepain", 2, limb);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecutePlasterCastActive(Character human, string affID, LimbType limb, float dT)
    {
        float str = GetLimbStrengthFast(Slots.PlasterCast, limb, affID);
        if (!(str > 0f)) return;

        if (limb == LimbType.LeftLeg || limb == LimbType.RightLeg)
        {
            SetFloatStatFast(FloatStat.SpeedMultiplier, GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.8f);
        }

        LimbType normLimb = NTPerfCache.NormalizeLimbTypeFast(limb);
        float healDelta = -(100.0f / 300.0f) * dT;
        if (normLimb == LimbType.Head)
        {
            AddLimbAfflictionFast(Slots.FracturedSkull, "fracturedskull", normLimb, healDelta, human);
        }
        else if (normLimb == LimbType.Torso)
        {
            AddLimbAfflictionFast(Slots.FracturedRibs, "fracturedribs", normLimb, healDelta, human);
        }
        else
        {
            AddLimbAfflictionFast(Slots.FracturedExtremity, "fracturedextremity", normLimb, healDelta, human);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteGangreneActive(Character human, string affID, LimbType limb, float dT)
    {
        float str = GetLimbStrengthFast(Slots.Gangrene, limb, affID);
        if (!(str > 0f)) return;

        if (!HF.LimbIsExtremity(limb)) return;

        if (HF.LimbIsAmputated(human, limb))
        {
            SetLimbAfflictionFast(Slots.Gangrene, affID, limb, 0f);
            return;
        }

        if (HF.Chance(str < 15f ? 0f : str / 1000f))
        {
            AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", dT * NTConfig.Hot.SepsisRate);
        }

        if (str < 15f)
        {
            AddLimbAfflictionFast(Slots.Gangrene, affID, limb, -0.01f * GetFloatStatFast(FloatStat.HealingRate) * dT);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteBandagedActive(uint[] gGen, uint gen, string affID, LimbType limb, float dT)
    {
        float str;
        float woundDamage;
        float bleeding;
        float dirtyBandageStrength;

        if (TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _))
        {
            Affliction?[] lSnap = limbSnap;
            uint[] lGen = limbSnapGen;
            str = SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bandaged, healthIndex);
            if (!(str > 0f)) return;

            woundDamage =
                (SnapPresent(gGen, gen, Slots.Burn) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Burn, healthIndex) : 0f)
                + (SnapPresent(gGen, gen, Slots.Lacerations) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Lacerations, healthIndex) : 0f)
                + (SnapPresent(gGen, gen, Slots.GunshotWound) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.GunshotWound, healthIndex) : 0f)
                + (SnapPresent(gGen, gen, Slots.BiteWounds) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.BiteWounds, healthIndex) : 0f)
                + (SnapPresent(gGen, gen, Slots.ExplosionDamage) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.ExplosionDamage, healthIndex) : 0f);

            bleeding = SnapPresent(gGen, gen, Slots.Bleeding) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bleeding, healthIndex) : 0f;
            float bandageDirtifySpeed = 0.1f + Math.Clamp(woundDamage / 100f, 0f, 0.4f) + bleeding / 20f;

            AddLimbAfflictionAtIndexFast(Slots.Bandaged, LimbSlots.Bandaged, affID, limb, healthIndex, -bandageDirtifySpeed * dT);

            if (cycleGen == gen)
            {
                dirtyBandageStrength = SnapPresent(globalSnapGen, gen, Slots.BandagedDirty)
                    ? SnapLimbStrengthCompact(limbSnap, limbSnapGen, gen, LimbSlots.BandagedDirty, healthIndex)
                    : 0f;
            }
            else
            {
                dirtyBandageStrength = HasAnyAfflictionInSnap(Slots.BandagedDirty)
                    ? GetLimbStrengthFast(Slots.BandagedDirty, limb, "bandageddirty")
                    : 0f;
            }

            if (str <= 0.5f)
            {
                SetLimbAfflictionFast(Slots.BandagedDirty, "bandageddirty", limb, Math.Max(dirtyBandageStrength, 1f));
                SetLimbAfflictionFast(Slots.Bandaged, affID, limb, 0f);
            }

            if (dirtyBandageStrength > 0f)
            {
                AddLimbAfflictionAtIndexFast(Slots.BandagedDirty, LimbSlots.BandagedDirty, "bandageddirty", limb, healthIndex, bandageDirtifySpeed * dT);
            }
        }
        else
        {
            str = GetLimbStrengthFast(Slots.Bandaged, limb, affID);
            if (!(str > 0f)) return;

            woundDamage =
                (HasAnyAfflictionInSnap(Slots.Burn) ? GetLimbStrengthFast(Slots.Burn, limb, "burn") : 0f)
                + (HasAnyAfflictionInSnap(Slots.Lacerations) ? GetLimbStrengthFast(Slots.Lacerations, limb, "lacerations") : 0f)
                + (HasAnyAfflictionInSnap(Slots.GunshotWound) ? GetLimbStrengthFast(Slots.GunshotWound, limb, "gunshotwound") : 0f)
                + (HasAnyAfflictionInSnap(Slots.BiteWounds) ? GetLimbStrengthFast(Slots.BiteWounds, limb, "bitewounds") : 0f)
                + (HasAnyAfflictionInSnap(Slots.ExplosionDamage) ? GetLimbStrengthFast(Slots.ExplosionDamage, limb, "explosiondamage") : 0f);

            bleeding = HasAnyAfflictionInSnap(Slots.Bleeding) ? GetLimbStrengthFast(Slots.Bleeding, limb, "bleeding") : 0f;
            float bandageDirtifySpeed = 0.1f + Math.Clamp(woundDamage / 100f, 0f, 0.4f) + bleeding / 20f;

            AddLimbAfflictionFast(Slots.Bandaged, affID, limb, -bandageDirtifySpeed * dT);

            dirtyBandageStrength = HasAnyAfflictionInSnap(Slots.BandagedDirty)
                ? GetLimbStrengthFast(Slots.BandagedDirty, limb, "bandageddirty")
                : 0f;

            if (str <= 0.5f)
            {
                SetLimbAfflictionFast(Slots.BandagedDirty, "bandageddirty", limb, Math.Max(dirtyBandageStrength, 1f));
                SetLimbAfflictionFast(Slots.Bandaged, affID, limb, 0f);
            }

            if (dirtyBandageStrength > 0f)
            {
                AddLimbAfflictionFast(Slots.BandagedDirty, "bandageddirty", limb, bandageDirtifySpeed * dT);
            }
        }

        SetFloatStatFast(FloatStat.SpeedMultiplier, GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.9f);
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteBandagedDirtyActive(uint[] gGen, uint gen, string affID, LimbType limb, float dT)
    {
        float woundDamage;
        float bleeding;

        if (TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _))
        {
            Affliction?[] lSnap = limbSnap;
            uint[] lGen = limbSnapGen;
            float str = SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.BandagedDirty, healthIndex);
            if (!(str > 0f)) return;

            if (SnapPresent(gGen, gen, Slots.Bandaged) && SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bandaged, healthIndex) > 0f)
            {
                SetLimbAfflictionFast(Slots.Bandaged, "bandaged", limb, 0f);
                gGen = globalSnapGen;
                gen = cycleGen;
                lSnap = limbSnap;
                lGen = limbSnapGen;
            }

            woundDamage =
                (SnapPresent(gGen, gen, Slots.Burn) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Burn, healthIndex) : 0f)
                + (SnapPresent(gGen, gen, Slots.Lacerations) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Lacerations, healthIndex) : 0f)
                + (SnapPresent(gGen, gen, Slots.GunshotWound) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.GunshotWound, healthIndex) : 0f)
                + (SnapPresent(gGen, gen, Slots.BiteWounds) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.BiteWounds, healthIndex) : 0f)
                + (SnapPresent(gGen, gen, Slots.ExplosionDamage) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.ExplosionDamage, healthIndex) : 0f);

            bleeding = SnapPresent(gGen, gen, Slots.Bleeding) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bleeding, healthIndex) : 0f;
        }
        else
        {
            float str = GetLimbStrengthFast(Slots.BandagedDirty, limb, affID);
            if (!(str > 0f)) return;

            if (HasAnyAfflictionInSnap(Slots.Bandaged) && GetLimbStrengthFast(Slots.Bandaged, limb, "bandaged") > 0f)
            {
                SetLimbAfflictionFast(Slots.Bandaged, "bandaged", limb, 0f);
            }

            woundDamage =
                (HasAnyAfflictionInSnap(Slots.Burn) ? GetLimbStrengthFast(Slots.Burn, limb, "burn") : 0f)
                + (HasAnyAfflictionInSnap(Slots.Lacerations) ? GetLimbStrengthFast(Slots.Lacerations, limb, "lacerations") : 0f)
                + (HasAnyAfflictionInSnap(Slots.GunshotWound) ? GetLimbStrengthFast(Slots.GunshotWound, limb, "gunshotwound") : 0f)
                + (HasAnyAfflictionInSnap(Slots.BiteWounds) ? GetLimbStrengthFast(Slots.BiteWounds, limb, "bitewounds") : 0f)
                + (HasAnyAfflictionInSnap(Slots.ExplosionDamage) ? GetLimbStrengthFast(Slots.ExplosionDamage, limb, "explosiondamage") : 0f);

            bleeding = HasAnyAfflictionInSnap(Slots.Bleeding) ? GetLimbStrengthFast(Slots.Bleeding, limb, "bleeding") : 0f;
        }

        float bandageDirtifySpeed = 0.1f + Math.Clamp(woundDamage / 100f, 0f, 0.4f) + bleeding / 20f;
        AddLimbAfflictionFast(Slots.BandagedDirty, affID, limb, bandageDirtifySpeed * dT);
        SetFloatStatFast(FloatStat.SpeedMultiplier, GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.9f);
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteIcedActive(uint[] gGen, uint gen, string affID, LimbType limb, float dT)
    {
        float str = GetLimbStrengthFast(Slots.Iced, limb, affID);
        if (!(str > 0f)) return;

        AddLimbAfflictionFast(Slots.Iced, affID, limb, -1.7f * dT);
        SetFloatStatFast(FloatStat.SpeedMultiplier, GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.95f);

        if (limb == LimbType.Torso)
        {
            AddGlobalAfflictionFast(Slots.InternalBleeding, "internalbleeding", -0.2f * dT);
        }

        if (HasAnyAfflictionInSnap(Slots.BluntTrauma))
        {
            AddLimbAfflictionFast(Slots.BluntTrauma, "blunttrauma", limb, -Math.Clamp(str, 0f, 1f) * 0.3f * GetFloatStatFast(FloatStat.HealingRate) * dT);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteInfectedWoundActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, LimbType limb, float dT)
    {
        float str;
        float bandaged;
        float ointmented;
        float dirtyBandage;
        float woundGain = 0f;
        float iced = 0f;

        if (TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _))
        {
            Affliction?[] lSnap = limbSnap;
            uint[] lGen = limbSnapGen;
            str = SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.InfectedWound, healthIndex);
            if (!(str > 0f)) return;
            if (GetBoolStatFast(BoolStat.Stasis)) return;

            bandaged = SnapPresent(gGen, gen, Slots.Bandaged) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bandaged, healthIndex) : 0f;
            ointmented = SnapPresent(gGen, gen, Slots.Ointmented) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Ointmented, healthIndex) : 0f;
            dirtyBandage = SnapPresent(gGen, gen, Slots.BandagedDirty) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.BandagedDirty, healthIndex) : 0f;
            if (dirtyBandage > 10f)
            {
                woundGain =
                    (SnapPresent(gGen, gen, Slots.Burn) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Burn, healthIndex) : 0f)
                    + (SnapPresent(gGen, gen, Slots.Lacerations) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Lacerations, healthIndex) : 0f)
                    + (SnapPresent(gGen, gen, Slots.GunshotWound) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.GunshotWound, healthIndex) : 0f)
                    + (SnapPresent(gGen, gen, Slots.BiteWounds) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.BiteWounds, healthIndex) : 0f)
                    + (SnapPresent(gGen, gen, Slots.ExplosionDamage) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.ExplosionDamage, healthIndex) : 0f);
            }

            float bandageOrOintment = Math.Clamp(bandaged, 0f, 1f) * 1.5f + ointmented * 3f;
            float infectIndex = (-SnapGlobalStrength(gSnap, gGen, gen, Slots.Immunity) / 200f - bandageOrOintment) * dT;
            if (dirtyBandage > 10f && woundGain > 5f)
            {
                infectIndex += (woundGain / 40f + dirtyBandage / 20f) * dT;
            }

            infectIndex /= 5f;
            if (infectIndex > 0f)
            {
                iced = SnapPresent(gGen, gen, Slots.Iced) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Iced, healthIndex) : 0f;
                infectIndex *= NTConfig.Hot.InfectionRate * Math.Clamp(iced, 1f, 10f);
            }

            AddLimbAfflictionAtIndexFast(Slots.InfectedWound, LimbSlots.InfectedWound, affID, limb, healthIndex, infectIndex);

            if (HF.Chance(str + infectIndex < 50f ? 0f : (str + infectIndex) / 1000f))
            {
                AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", dT * NTConfig.Hot.SepsisRate);
            }

            if (str > 10f)
            {
                AddLimbAfflictionAtIndexFast(Slots.Inflammation, LimbSlots.Inflammation, "inflammation", limb, healthIndex, 0.5f * dT);
            }
        }
        else
        {
            str = GetLimbStrengthFast(Slots.InfectedWound, limb, affID);
            if (!(str > 0f)) return;
            if (GetBoolStatFast(BoolStat.Stasis)) return;

            bandaged = HasAnyAfflictionInSnap(Slots.Bandaged) ? GetLimbStrengthFast(Slots.Bandaged, limb, "bandaged") : 0f;
            ointmented = HasAnyAfflictionInSnap(Slots.Ointmented) ? GetLimbStrengthFast(Slots.Ointmented, limb, "ointmented") : 0f;
            float bandageOrOintment = Math.Clamp(bandaged, 0f, 1f) * 1.5f + ointmented * 3f;
            float infectIndex = (-GetGlobalStrengthFast(Slots.Immunity, "immunity") / 200f - bandageOrOintment) * dT;

            dirtyBandage = HasAnyAfflictionInSnap(Slots.BandagedDirty) ? GetLimbStrengthFast(Slots.BandagedDirty, limb, "bandageddirty") : 0f;
            if (dirtyBandage > 10f)
            {
                woundGain =
                    (HasAnyAfflictionInSnap(Slots.Burn) ? GetLimbStrengthFast(Slots.Burn, limb, "burn") : 0f)
                    + (HasAnyAfflictionInSnap(Slots.Lacerations) ? GetLimbStrengthFast(Slots.Lacerations, limb, "lacerations") : 0f)
                    + (HasAnyAfflictionInSnap(Slots.GunshotWound) ? GetLimbStrengthFast(Slots.GunshotWound, limb, "gunshotwound") : 0f)
                    + (HasAnyAfflictionInSnap(Slots.BiteWounds) ? GetLimbStrengthFast(Slots.BiteWounds, limb, "bitewounds") : 0f)
                    + (HasAnyAfflictionInSnap(Slots.ExplosionDamage) ? GetLimbStrengthFast(Slots.ExplosionDamage, limb, "explosiondamage") : 0f);

                if (woundGain > 5f)
                {
                    infectIndex += (woundGain / 40f + dirtyBandage / 20f) * dT;
                }
            }

            infectIndex /= 5f;
            if (infectIndex > 0f)
            {
                iced = HasAnyAfflictionInSnap(Slots.Iced) ? GetLimbStrengthFast(Slots.Iced, limb, "iced") : 0f;
                infectIndex *= NTConfig.Hot.InfectionRate * Math.Clamp(iced, 1f, 10f);
            }

            AddLimbAfflictionFast(Slots.InfectedWound, affID, limb, infectIndex);

            if (HF.Chance(str + infectIndex < 50f ? 0f : (str + infectIndex) / 1000f))
            {
                AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", dT * NTConfig.Hot.SepsisRate);
            }

            if (str > 10f)
            {
                AddLimbAfflictionFast(Slots.Inflammation, "inflammation", limb, 0.5f * dT);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteForeignBodyActive(Character human, uint[] gGen, uint gen, string affID, LimbType limb, float dT)
    {
        bool resolved = TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _);
        float str = resolved
            ? SnapLimbStrengthCompact(limbSnap, limbSnapGen, gen, LimbSlots.ForeignBody, healthIndex)
            : GetLimbStrengthFast(Slots.ForeignBody, limb, affID);

        if (!(str > 0f)) return;

        if (str < 15f)
        {
            if (resolved)
            {
                AddLimbAfflictionAtIndexFast(Slots.ForeignBody, LimbSlots.ForeignBody, affID, limb, healthIndex, -0.05f * GetFloatStatFast(FloatStat.HealingRate) * dT);
            }
            else
            {
                AddLimbAfflictionFast(Slots.ForeignBody, affID, limb, -0.05f * GetFloatStatFast(FloatStat.HealingRate) * dT);
            }
        }

        float foreignBodyAbove20 = str >= 20f ? str : 0f;
        float foreignBodyCutChance = (float)Math.Pow(foreignBodyAbove20 / 100f, 6) * 0.5f;

        float bleeding = resolved && cycleGen == gen
            ? (SnapPresent(globalSnapGen, gen, Slots.Bleeding) ? SnapLimbStrengthCompact(limbSnap, limbSnapGen, gen, LimbSlots.Bleeding, healthIndex) : 0f)
            : (HasAnyAfflictionInSnap(Slots.Bleeding) ? GetLimbStrengthFast(Slots.Bleeding, limb, "bleeding") : 0f);

        if (bleeding > 80f || HF.Chance(foreignBodyCutChance))
        {
            HF.ArteryCutLimb(human, limb);
        }

        if (HF.Chance(foreignBodyCutChance))
        {
            AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", dT * NTConfig.Hot.SepsisRate);
        }

        if (str > 15f)
        {
            if (resolved)
            {
                AddLimbAfflictionAtIndexFast(Slots.Inflammation, LimbSlots.Inflammation, "inflammation", limb, healthIndex, 0.5f * dT);
            }
            else
            {
                AddLimbAfflictionFast(Slots.Inflammation, "inflammation", limb, 0.5f * dT);
            }
        }

        if (GetBoolStatFast(BoolStat.Stasis)) return;

        float foreignBodyInfectIndex = str / 40f * dT;
        if (resolved)
        {
            AddLimbAfflictionAtIndexFast(Slots.InfectedWound, LimbSlots.InfectedWound, "infectedwound", limb, healthIndex, foreignBodyInfectIndex / 5f);
        }
        else
        {
            AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", limb, foreignBodyInfectIndex / 5f);
        }
        AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(foreignBodyInfectIndex / 3f, 0f, 10f)));

        bool hasDirtyOver10 = resolved && cycleGen == gen
            ? (SnapPresent(globalSnapGen, gen, Slots.BandagedDirty) && SnapLimbStrengthCompact(limbSnap, limbSnapGen, gen, LimbSlots.BandagedDirty, healthIndex) > 10f)
            : (HasAnyAfflictionInSnap(Slots.BandagedDirty) && GetLimbStrengthFast(Slots.BandagedDirty, limb, "bandageddirty") > 10f);

        if (hasDirtyOver10)
        {
            float foreignBodyDirtyIndex = str / 40f * dT;
            if (resolved)
            {
                AddLimbAfflictionAtIndexFast(Slots.InfectedWound, LimbSlots.InfectedWound, "infectedwound", limb, healthIndex, foreignBodyDirtyIndex / 5f);
            }
            else
            {
                AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", limb, foreignBodyDirtyIndex / 5f);
            }
            AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(foreignBodyDirtyIndex / 3f, 0f, 10f)));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteOpenWoundActive(
        Affliction?[] gSnap,
        uint[] gGen,
        uint gen,
        int selfSlot,
        int selfCompactLimbSlot,
        string affID,
        LimbType limb,
        float dT,
        float healCap,
        float infectDiv)
    {
        bool resolved = TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _);
        float str;
        if (resolved)
        {
            Affliction?[] lSnap = limbSnap;
            uint[] lGen = limbSnapGen;
            str = SnapLimbStrengthCompact(lSnap, lGen, gen, selfCompactLimbSlot, healthIndex);
            if (!(str > 0f)) return;

            if (str < healCap)
            {
                float bandaged = SnapPresent(gGen, gen, Slots.Bandaged) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bandaged, healthIndex) : 0f;
                float ointmented = SnapPresent(gGen, gen, Slots.Ointmented) ? SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Ointmented, healthIndex) : 0f;
                AddLimbAfflictionAtIndexFast(
                    selfSlot,
                    selfCompactLimbSlot,
                    affID,
                    limb,
                    healthIndex,
                    -((SnapGlobalStrength(gSnap, gGen, gen, Slots.Immunity) / 3000f
                        + Math.Clamp(bandaged, 0f, 1f) * 0.1f
                        + Math.Clamp(ointmented, 0f, 1f) * 0.12f)
                        * GetFloatStatFast(FloatStat.HealingRate)
                        * dT));
            }
        }
        else
        {
            str = GetLimbStrengthFast(selfSlot, limb, affID);
            if (!(str > 0f)) return;

            if (str < healCap)
            {
                float bandaged = HasAnyAfflictionInSnap(Slots.Bandaged) ? GetLimbStrengthFast(Slots.Bandaged, limb, "bandaged") : 0f;
                float ointmented = HasAnyAfflictionInSnap(Slots.Ointmented) ? GetLimbStrengthFast(Slots.Ointmented, limb, "ointmented") : 0f;
                AddLimbAfflictionFast(
                    selfSlot,
                    affID,
                    limb,
                    -((GetGlobalStrengthFast(Slots.Immunity, "immunity") / 3000f
                        + Math.Clamp(bandaged, 0f, 1f) * 0.1f
                        + Math.Clamp(ointmented, 0f, 1f) * 0.12f)
                        * GetFloatStatFast(FloatStat.HealingRate)
                        * dT));
            }
        }

        if (GetBoolStatFast(BoolStat.Stasis)) return;

        float infectIndex = str / infectDiv * dT;
        if (resolved)
        {
            AddLimbAfflictionAtIndexFast(Slots.InfectedWound, LimbSlots.InfectedWound, "infectedwound", limb, healthIndex, infectIndex / 5f);
        }
        else
        {
            AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", limb, infectIndex / 5f);
        }
        AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(infectIndex / 3f, 0f, 10f)));

        bool hasDirtyOver10 = resolved && cycleGen == gen
            ? (SnapPresent(globalSnapGen, gen, Slots.BandagedDirty) && SnapLimbStrengthCompact(limbSnap, limbSnapGen, gen, LimbSlots.BandagedDirty, healthIndex) > 10f)
            : (HasAnyAfflictionInSnap(Slots.BandagedDirty) && GetLimbStrengthFast(Slots.BandagedDirty, limb, "bandageddirty") > 10f);

        if (hasDirtyOver10)
        {
            float dirtyIndex = str / 40f * dT;
            if (resolved)
            {
                AddLimbAfflictionAtIndexFast(Slots.InfectedWound, LimbSlots.InfectedWound, "infectedwound", limb, healthIndex, dirtyIndex / 5f);
            }
            else
            {
                AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", limb, dirtyIndex / 5f);
            }
            AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(dirtyIndex / 3f, 0f, 10f)));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteBluntTraumaActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, LimbType limb, float dT)
    {
        if (TryResolveStandardLimbHealthIndex(limb, out int healthIndex, out _))
        {
            Affliction?[] lSnap = limbSnap;
            uint[] lGen = limbSnapGen;
            float str = SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.BluntTrauma, healthIndex);
            if (str == 0f || str >= 100f) return;

            float isIced = SnapPresent(gGen, gen, Slots.Iced) ? Math.Clamp(SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Iced, healthIndex), 0f, 1f) : 0f;
            float isBandaged = SnapPresent(gGen, gen, Slots.Bandaged) ? Math.Clamp(SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Bandaged, healthIndex), 0f, 1f) : 0f;
            float isOintmented = SnapPresent(gGen, gen, Slots.Ointmented) ? Math.Clamp(SnapLimbStrengthCompact(lSnap, lGen, gen, LimbSlots.Ointmented, healthIndex), 0f, 1f) : 0f;

            float bftHealRate = (
                SnapGlobalStrength(gSnap, gGen, gen, Slots.Immunity) / 8000f
                + isIced * 0.3f
                + isBandaged * 0.1f
                + isOintmented * 0.12f
            ) * GetFloatStatFast(FloatStat.HealingRate) * dT;

            AddLimbAfflictionAtIndexFast(Slots.BluntTrauma, LimbSlots.BluntTrauma, affID, limb, healthIndex, -bftHealRate);
        }
        else
        {
            float str = GetLimbStrengthFast(Slots.BluntTrauma, limb, affID);
            if (str == 0f || str >= 100f) return;

            float isIced = HasAnyAfflictionInSnap(Slots.Iced) ? Math.Clamp(GetLimbStrengthFast(Slots.Iced, limb, "iced"), 0f, 1f) : 0f;
            float isBandaged = HasAnyAfflictionInSnap(Slots.Bandaged) ? Math.Clamp(GetLimbStrengthFast(Slots.Bandaged, limb, "bandaged"), 0f, 1f) : 0f;
            float isOintmented = HasAnyAfflictionInSnap(Slots.Ointmented) ? Math.Clamp(GetLimbStrengthFast(Slots.Ointmented, limb, "ointmented"), 0f, 1f) : 0f;

            float bftHealRate = (
                GetGlobalStrengthFast(Slots.Immunity, "immunity") / 8000f
                + isIced * 0.3f
                + isBandaged * 0.1f
                + isOintmented * 0.12f
            ) * GetFloatStatFast(FloatStat.HealingRate) * dT;

            AddLimbAfflictionFast(Slots.BluntTrauma, affID, limb, -bftHealRate);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteAlkalosisActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        if (GetBoolStatFast(BoolStat.Stasis)) return;

        float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.Alkalosis);
        AddGlobalAfflictionFast(Slots.Alkalosis, affID, -dT * 0.03f);

        float acidosis = GetGlobalStrengthFast(Slots.Acidosis, "acidosis");
        if (acidosis > 1f && str > 1f)
        {
            float min = Math.Min(acidosis, str);
            AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", -min);
            AddGlobalAfflictionFast(Slots.Alkalosis, affID, -min);
        }

        if (str > 20f)
        {
            if (GetGlobalStrengthFast(Slots.CardiacArrest, "cardiacarrest") <= 0f)
            {
                SetSymptomTrueFast(Sym.Palpitations, "palpitations", 2);
            }

            if (str > 60f && HF.Chance(0.05f))
            {
                AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteAcidosisActive(string affID, float dT)
    {
        if (GetBoolStatFast(BoolStat.Stasis)) return;

        AddGlobalAfflictionFast(Slots.Acidosis, affID, -dT * 0.03f);

        float str = GetGlobalStrengthFast(Slots.Acidosis, affID);
        if (str > 15f)
        {
            bool isConscious = GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;
            if (isConscious)
            {
                SetSymptomTrueFast(Sym.Confusion, "confusion", 2);

                if (str > 20f)
                {
                    SetSymptomTrueFast(Sym.Headache, "headache", 2);
                }
            }

            if (str > 35f)
            {
                SetSymptomTrueFast(Sym.Weakness, "weakness", 2);

                if (str > 60f)
                {
                    if (HF.Chance(0.05f + (str - 60f) / 100f))
                    {
                        AddGlobalAfflictionFast(Slots.Coma, "coma", 14f);
                    }

                    if (HF.Chance(0.05f))
                    {
                        AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
                    }
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteSepsisActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        if (GetBoolStatFast(BoolStat.Stasis)) return;

        float str = SnapGlobalStrength(gSnap, gGen, gen, Slots.Sepsis);
        if (str > 0.1f)
        {
            AddGlobalAfflictionFast(Slots.Sepsis, affID, 0.05f * dT);
        }

        if (str != 0f)
        {
            float boneMult = this.Tags.Tags.Count > 0 ? NTC.GetMultiplier(this, "bonedamagegain") : 1f;
            AddGlobalAfflictionFast(Slots.BoneDamage, "bonedamage", str / 500f * boneMult * dT);
        }

        if (str > 5f)
        {
            SetSymptomTrueFast(Sym.Fever, "fever", 2);

            List<LimbType> limbs = HF.LimbsToCheck;
            for (int i = 0; i < limbs.Count; i++)
            {
                LimbType limb = limbs[i];
                if (HF.LimbIsExtremity(limb) && HF.Chance(0.04f))
                {
                    AddLimbAfflictionFast(Slots.Gangrene, "gangrene", limb, (0.5f + str / 150f) * NTConfig.Hot.GangreneSpeed * dT);
                }
            }

            if (str > 15f)
            {
                SetSymptomTrueFast(Sym.Hyperventilation, "hyperventilation", 2);

                if (str > 40f && GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                {
                    SetSymptomTrueFast(Sym.Confusion, "confusion", 2);
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteHypoventilationActive(Affliction?[] gSnap, uint[] gGen, uint gen, string affID, float dT)
    {
        if (SnapGlobalStrength(gSnap, gGen, gen, Slots.RespiratoryArrest) > 0f)
        {
            SetGlobalAfflictionFast(Slots.Hypoventilation, affID, 0f);
            SetSymptomFalseFast(Sym.Hypoventilation, affID);
            return;
        }

        if (SnapGlobalStrength(gSnap, gGen, gen, Slots.Hyperventilation) > 0f
            && SnapGlobalStrength(gSnap, gGen, gen, Slots.Hypoventilation) > 0f)
        {
            SetGlobalAfflictionFast(Slots.Hypoventilation, affID, 0f);
            SetSymptomFalseFast(Sym.Hypoventilation, affID);
            SetGlobalAfflictionFast(Slots.Hyperventilation, "hyperventilation", 0f);
            SetSymptomFalseFast(Sym.Hyperventilation, "hyperventilation");
        }

        if (GetGlobalStrengthFast(Slots.Hypoventilation, affID) > 0f
            && GetGlobalStrengthFast(Slots.ArtificialVentilation, "artificialventilation") <= 0.1f)
        {
            AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", 0.09f * dT);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private void ExecuteConcussionActive(string affID, float dT)
    {
        AddGlobalAfflictionFast(Slots.Concussion, affID, -0.01f * dT);

        float str = GetGlobalStrengthFast(Slots.Concussion, affID);
        if (str <= 0f) return;

        if (HF.Chance(Math.Clamp(str / 10f * 0.08f, 0.02f, 0.08f)))
        {
            double case_ = Random.Shared.NextDouble();
            bool isConscious = GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;

            if (case_ < 0.25)
            {
                SetSymptomTrueFast(Sym.NauseaNt, "nausea_nt", (int)(5 + Random.Shared.NextDouble() * 10));
            }
            else if (case_ < 0.5)
            {
                if (isConscious)
                {
                    SetSymptomTrueFast(Sym.BlurredVision, "blurredvision", (int)(5 + Random.Shared.NextDouble() * 9));
                }
            }
            else if (case_ < 0.75)
            {
                if (isConscious && !GetBoolStatFast(BoolStat.Sedated))
                {
                    SetSymptomTrueFast(Sym.Headache, "headache", (int)(6 + Random.Shared.NextDouble() * 8));
                }
            }
            else
            {
                if (isConscious)
                {
                    SetSymptomTrueFast(Sym.Confusion, "confusion", (int)(6 + Random.Shared.NextDouble() * 8));
                }
            }
        }
    }
}
