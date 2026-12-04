namespace Neurotrauma;

public partial class NTStats
{
    static NTStatLoader loader = Initialization.NTStatsLoader;
    internal static readonly Identifier NtWheelchairId = NTPerfCache.GetIdentifier("nt_wheelchair");

    public static void DefineAllStats()
    {

        List<NTStat> l = new List<NTStat>();

        l.Add(new NTStatFloat("healingrate", 0, 100, 1, (C, dt) =>
        {
            return NTC.GetMultiplier(C, "healingrate");
        }));

        l.Add(new NTStatFloat("specificOrganDamageHealMultiplier", 0, 100, 1, (C, dt) =>
        {
            return NTC.GetMultiplier(C, "anyspecificorgandamage")
                + Math.Clamp(C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.AfThiamine, "afthiamine"), 0f, 1f) * 4f;
        }));

        l.Add(new NTStatFloat("neworgandamage", 0, 100, 1, (C,dt) =>
        {
            return (
                C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Sepsis, "sepsis") / 300f
                + C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Hypoxemia, "hypoxemia") / 400f
                + Math.Max(C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.RadiationSickness, "radiationsickness") - 25f, 0f) / 400f
               )
                * NTC.GetMultiplier(C, "anyorgandamage")
                * NTConfig.Hot.OrganDamageGainInt
                * dt;
        }));

        l.Add(new NTStatFloat("clottingrate", 0, 100, 1, (C, dt) =>
        {
            return Math.Clamp(1f - C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.LiverDamage, "liverdamage") / 100f, 0f, 1f)
                    * C.GetFloatStatFast(BuiltinFloatSlot.HealingRate)
                    * Math.Clamp(1f - C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.AfStreptokinase, "afstreptokinase"), 0f, 1f)
                    * NTC.GetMultiplier(C, "clottingrate");
        }));

        l.Add(new NTStatFloat("bloodamount", 0, 100, 1, (C, dt) =>
        {
            return Math.Clamp(100f - C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Bloodloss, "bloodloss"), 0f, 100f);
        }));

        l.Add(new NTStatBool("stasis", false, (C, dt) =>
        {
            return C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Stasis, "stasis") > 0f;
        }));

        l.Add(new NTStatBool("sedated", false, (C, dt) =>
        {
            return C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Analgesia, "analgesia") > 0f
                    || C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Anesthesia, "anesthesia") > 10f
                    || C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Drunk, "drunk") > 20f
                    || C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Stasis, "stasis") > 0f;
        }));

        l.Add(new NTStatFloat("withdrawal", 0, 100, 1, (C, dt) =>
        {
            return Math.Max(
                Math.Max(
                    C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.OpiateWithdrawal, "opiatewithdrawal"),
                    C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.ChemWithdrawal, "chemwithdrawal")),
                C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.AlcoholWithdrawal, "alcoholwithdrawal"));
        }));

        l.Add(new NTStatFloat("availableoxygen", 0, 100, 1, (C, dt) =>
        {
            float Res = Math.Clamp(C.Human.Oxygen, 0f, 100f);
            // heart isnt pumping blood? no new oxygen is getting into the bloodstream, no matter how oxygen rich the air in the lungs
            Res *= (1f - C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Fibrillation, "fibrillation") / 100f);
            // and uuuh, maybe also dont let people without lungs or broken lungs use the oxygen where their lungs should be
            if (C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.CardiacArrest, "cardiacarrest") > 1f
                || C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.LungDamage, "lungdamage") == 100f
                || C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.LungRemoved, "lungremoved") > 0.1) Res = 0f;
            return Res;
        }));

        l.Add(new NTStatBool("lockleftarm", false, (C, dt) =>
        {
            return HF.LimbLockedInitialFast(C, LimbType.LeftArm, NTPerfCache.WellKnownSymptoms.LockLeftArm, "lockleftarm");
        }));

        l.Add(new NTStatBool("lockrightarm", false, (C, dt) =>
        {
            return HF.LimbLockedInitialFast(C, LimbType.RightArm, NTPerfCache.WellKnownSymptoms.LockRightArm, "lockrightarm");
        }));

        l.Add(new NTStatBool("lockleftleg", false, (C, dt) =>
        {
            return HF.LimbLockedInitialFast(C, LimbType.LeftLeg, NTPerfCache.WellKnownSymptoms.LockLeftLeg, "lockleftleg");
        }));

        l.Add(new NTStatBool("lockrightleg", false, (C, dt) =>
        {
            return HF.LimbLockedInitialFast(C, LimbType.RightLeg, NTPerfCache.WellKnownSymptoms.LockRightLeg, "lockrightleg");
        }));

        l.Add(new NTStatBool("forceprone", false, (C, dt) =>
        {
            return C.HasGlobalAfflictionFast(NTPerfCache.WellKnownSlots.ForceProne, "forceprone");
        }));

        l.Add(new NTStatBool("wheelchaired", false, (C, dt) =>
        {
            Item? OutWearItem = HF.GetItemInOuterWearFast(C.Human);
            bool Res = OutWearItem != null && OutWearItem.Prefab.Identifier == NtWheelchairId;

            if (Res)
            {
                C.SetBoolStatFast(BuiltinBoolSlot.LockLeftLeg, C.GetBoolStatFast(BuiltinBoolSlot.LockLeftArm));
                C.SetBoolStatFast(BuiltinBoolSlot.LockRightLeg, C.GetBoolStatFast(BuiltinBoolSlot.LockRightArm));
            }

            return Res;
        }));

        l.Add(new NTStatFloat("speedmultiplier", 0, 100, 1, (C, dt) =>
        {
            float Res = 1f;
            if (C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.SpinalCordInjury, "spinalcordinjury") > 0f) Res = -9001f;
            if (C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Vomiting, "vomiting") > 0f) Res *= .8f;
            if (C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.NauseaNt, "nausea_nt") > 0f) Res *= .9f;
            if (C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Anesthesia, "anesthesia") > 0f) Res *= .5f;
            if (C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.OpiateOverdose, "opiateoverdose") > 50f) Res *= .5f;

            float withdrawal = C.GetFloatStatFast(BuiltinFloatSlot.Withdrawal);
            if (withdrawal > 80f)
            {
                Res *= .5f;
            }
            else if (withdrawal > 40f)
            {
                Res *= .7f;
            }
            else if (withdrawal > 20f)
            {
                Res *= .9f;
            }

            float drunk = C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.Drunk, "drunk");
            if (drunk > 80f)
            {
                Res *= .5f;
            }
            else if (drunk > 40f)
            {
                Res *= .7f;
            }
            else if (drunk > 20f)
            {
                Res *= .8f;
            }

            float adrenaline = C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.AfAdrenaline, "afadrenaline");
            Res += adrenaline / 100f;

            Res *= (float)NTC.GetSpeed(C);

            bool wheelchair = C.GetBoolStatFast(BuiltinBoolSlot.Wheelchaired);
            bool leftLeg = C.GetBoolStatFast(BuiltinBoolSlot.LockLeftLeg);
            bool rightLeg = C.GetBoolStatFast(BuiltinBoolSlot.LockRightLeg);
            bool leftArm = C.GetBoolStatFast(BuiltinBoolSlot.LockLeftArm);
            bool rightArm = C.GetBoolStatFast(BuiltinBoolSlot.LockRightArm);

            if (leftLeg || rightLeg)
            {
                if (adrenaline < 0.1 || wheelchair)
                {
                    Res *= .5f;
                }
            }

            bool isProne = leftLeg && rightLeg;

            if (isProne && C.Human.IsClimbing)
            {
                Res *= .5f;
            }

            if ((isProne || wheelchair) && leftArm && rightArm)
            {
                Res = -9001f;
            }
            else if (isProne && (leftArm || rightArm))
            {
                Res *= .8f;
            }

            return Res;
        }));

        l.Add(new NTStatFloat("slowdown", 0, 100, 0, (C, dt) =>
        {
            return Math.Clamp(100f * (1f - C.GetFloatStatFast(BuiltinFloatSlot.SpeedMultiplier)), 0f, 100f);
        }));

        l.Add(new NTStatFloat("bonegrowthCount", 0, 100, 0, (C, dt) =>
        {
            int slot = NTPerfCache.WellKnownSlots.StimulatedBoneGrowth;
            if (!C.HasAnyAfflictionInSnap(slot))
            {
                return 0f;
            }

            float count = 0f;
            List<LimbType> limbs = HF.LimbsToCheck;
            for (int i = 0; i < limbs.Count; i++)
            {
                if (C.GetLimbStrengthFast(slot, limbs[i], "stimulatedbonegrowth") > 0f) count++;
            }
            return count;
        }));

        l.Add(new NTStatFloat("burndamage", 0, 100, 0, (C, dt) =>
        {
            int slot = NTPerfCache.WellKnownSlots.Burn;
            if (!C.HasAnyAfflictionInSnap(slot))
            {
                return 0f;
            }

            float total = 0f;
            List<LimbType> limbs = HF.LimbsToCheck;
            for (int i = 0; i < limbs.Count; i++)
            {
                total += C.GetLimbStrengthFast(slot, limbs[i], "burn", 0f);
            }
            return total;
        }));

        for (int i = 0; i < l.Count; i++)
        {
            if (l[i] is NTStatBool boolStat)
            {
                int slot = GetBuiltinBoolSlot(boolStat.Name);
                if (slot >= 0)
                {
                    DefaultBoolStatFns[slot] = boolStat.UpdateFunction;
                }
            }
            else if (l[i] is NTStatFloat floatStat)
            {
                int slot = GetBuiltinFloatSlot(floatStat.Name);
                if (slot >= 0)
                {
                    DefaultFloatStatFns[slot] = floatStat.UpdateFunction;
                }
            }
        }

        loader.Registers(l);
    }
}