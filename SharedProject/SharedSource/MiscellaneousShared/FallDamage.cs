using Barotrauma.Items.Components;
using static Neurotrauma.HF;
using static Neurotrauma.NTC;

namespace Neurotrauma
{
    public static class NTFallDamage
    {

        private static readonly Identifier DeepDivingId = NTPerfCache.GetIdentifier("deepdiving");
        private static readonly Identifier DeepDivingLargeId = NTPerfCache.GetIdentifier("deepdivinglarge");
        private static readonly Identifier ClothingId = NTPerfCache.GetIdentifier("clothing");
        private static readonly Identifier SmallItemId = NTPerfCache.GetIdentifier("smallitem");
        private static readonly Identifier BluntTraumaId = NTPerfCache.GetIdentifier("blunttrauma");
        private static readonly Identifier ConcussionId = NTPerfCache.GetIdentifier("concussion");

        public static bool HasLungs(Character C)
        {
            return !HasAffliction(C, "lungremoved");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool HasLungsFast(NTHuman? ntHuman, Character c)
        {
            return ntHuman != null
                ? !ntHuman.HasGlobalAfflictionFast(NTPerfCache.WellKnownSlots.LungRemoved, "lungremoved")
                : !HasAffliction(c, "lungremoved");
        }

        public static double GetReduction(double strength, Item armor, string type = "blunttrauma")
        {
            Wearable wearable = armor.GetComponent<Wearable>();
            if (wearable == null) { return 0; }

            var modifiers = wearable.damageModifiers;
            for (int i = 0; i < modifiers.Count; i++)
            {
                DamageModifier modifier = modifiers[i];
                if (modifier.AfflictionIdentifiers.Contains(type))
                {
                    return strength - strength * modifier.DamageMultiplier;
                }
            }
            return 0;
        }

        public static double GetCalculatedReductionSuit(Item Armor, double Strength, LimbType Limb)
        {
            if (Armor == null) { return 0; }
            double Reduction = 0;

            if (Armor.HasTag(DeepDivingLargeId) || Armor.HasTag(DeepDivingId))
            {
                Reduction = GetReduction(Strength, Armor);
            }
            else if (Armor.HasTag(ClothingId) || Armor.HasTag(SmallItemId))
            {
                Reduction = GetReduction(Strength, Armor);
            }

            return Reduction;
        }

        public static double GetCalculatedReductionClothes(Item Armor, double Strength, LimbType Limb)
        {
            if (Armor == null) { return 0; }
            double Reduction = 0;

            if (Armor.HasTag(DeepDivingLargeId) || Armor.HasTag(DeepDivingId))
            {
                Reduction = GetReduction(Strength, Armor);
            }
            else if (Armor.HasTag(ClothingId) || Armor.HasTag(SmallItemId))
            {
                Reduction = GetReduction(Strength, Armor);
            }

            return Reduction;
        }

        public static double GetCalculatedReductionHelmet(Item Armor, double Strength, LimbType Limb)
        {
            if (Armor == null) { return 0; }
            double Reduction = 0;

            if (Armor.HasTag(SmallItemId))
            {
                Reduction = GetReduction(Strength, Armor);
            }

            return Reduction;
        }

        public static double GetCalculatedConcussionReduction(Item Armor, double Strength, LimbType Limb)
        {
            if (Armor == null) { return 0; }
            double Reduction = 0;

            if (Armor.HasTag(DeepDivingLargeId) || Armor.HasTag(DeepDivingId))
            {
                Reduction = GetReduction(Strength, Armor, ConcussionId.Value);
            }
            else if (Armor.HasTag(ClothingId) || Armor.HasTag(SmallItemId))
            {
                Reduction = GetReduction(Strength, Armor, ConcussionId.Value);
            }

            return Reduction;
        }

        public static void OnChangeFallDamage(float impactDamage, Character character, Vector2 impactPos, Vector2 velocity)
        {
            if (!NTConfig.Hot.Calculations) return;

            if (!character.IsHuman) return;

            if (character.InWater) return;

            if (character.SelectedBy != null) return;

            NTHuman? ntHuman = NTHuman.TryGetActiveCycle(character, out NTHuman? activeHuman)
                ? activeHuman
                : NTHuman.getNTHumanFromCharacter(character);

            ntHuman?.BeginUpdateCycle(forDamage: true);
            try
            {
                if (ntHuman != null)
                {
                    if (ntHuman.HasGlobalAfflictionFast(NTPerfCache.WellKnownSlots.CprFractureBuff, "cpr_fracturebuff")
                        || ntHuman.HasGlobalAfflictionFast(NTPerfCache.WellKnownSlots.StopCreatureAbuse, "stopcreatureabuse"))
                    {
                        return;
                    }

                    if (!ntHuman.HasGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Luabotomy, "luabotomy"))
                    {
                        ntHuman.SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Luabotomy, "luabotomy", 1, character);
                    }
                }
                else
                {
                    if (HasAffliction(character, "cpr_fracturebuff") || HasAffliction(character, "stopcreatureabuse")) return;

                    if (!HasAffliction(character, "luabotomy")) SetAffliction(character, "luabotomy", 1, character, 0);
                }

                double VelocityMagnitude = Magnitude(velocity);
                VelocityMagnitude = Math.Pow(VelocityMagnitude, 1.3);

                // apply fall damage to all limbs based on fall direction
                Vector2 MainLimbPos = character.AnimController.MainLimb.WorldPosition;

                Dictionary<LimbType, double> LimbDotResults = new();
                double MinDotRes = 1000;

                Vector2 NormalizedVelocity = new(velocity.X, velocity.Y);
                NormalizedVelocity.Normalize();

                Limb[] limbs = character.AnimController.Limbs;
                int limbsToCheckCount = LimbsToCheck.Count;
                for (int i = 0; i < limbs.Length; i++)
                {
                    Limb Limb = limbs[i];
                    for (int j = 0; j < limbsToCheckCount; j++)
                    {
                        LimbType Type = LimbsToCheck[j];
                        if (Limb.type != Type) continue;
                        // Fetch the direction of each limb relative to the torso.
                        Vector2 LimbPosition = Limb.WorldPosition;
                        Vector2 PosDif = LimbPosition - MainLimbPos;
                        PosDif.X /= 100;
                        PosDif.Y /= 100;
                        double PosDifMagnitude = Magnitude(PosDif);
                        if (PosDifMagnitude > 1) PosDif.Normalize();

                        // Compare those directions to the direction we're moving.
                        // This will later be used to hurt the limbs facing impact more than the others
                        double LimbDot = Vector2.Dot(PosDif, NormalizedVelocity);
                        LimbDotResults[Type] = LimbDot;
                        if (MinDotRes > LimbDot) MinDotRes = LimbDot;
                        break;
                    }
                }

                // shift all weights out of the negatives
                // increase the weight of all limbs if speed is high
                // the effect of this is that, at higher speeds, all limbs take damage instead of mainly the ones facing the impact site
                double speedBoost = Math.Max(0, (VelocityMagnitude - 30) / 10);
                foreach (KeyValuePair<LimbType, double> Pair in LimbDotResults)
                {
                    LimbType Type = Pair.Key;
                    double DotResult = Pair.Value;
                    LimbDotResults[Type] = DotResult - MinDotRes + speedBoost;
                }

                double WeightSum = 0;
                foreach (KeyValuePair<LimbType, double> Pair in LimbDotResults)
                {
                    WeightSum += Pair.Value;
                }

                double baseVelPow = Math.Pow(Math.Max(0, VelocityMagnitude - 10), 1.5);
                float fallDamageConfig = NTConfig.Hot.FallDamage;
                float fallDamageCeilingConfig = NTConfig.Hot.FallDamageCeiling;

                foreach (KeyValuePair<LimbType, double> Pair in LimbDotResults)
                {
                    double RelativeWeight = Pair.Value / WeightSum;

                    // lets limit the numbers to the max value of blunttrauma so that resistances make sense
                    double DamageInflictedToThisLimb = Math.Min(
                        RelativeWeight * baseVelPow * fallDamageConfig * .5,
                        fallDamageCeilingConfig * 60);

                    CauseFallDamage(character, Pair.Key, DamageInflictedToThisLimb);
                }
            }
            finally
            {
                ntHuman?.EndUpdateCycle();
            }
        }

        public static void CauseFallDamage(Character character, LimbType limbtype, double strength)
        {
            Item Armor1 = GetItemInOuterWear(character);
            Item Armor2 = GetItemInInnerWear(character);
            if (limbtype != LimbType.Head)
            {
                strength = Math.Max(
                    strength
                        - GetCalculatedReductionSuit(Armor1, strength, limbtype)
                        - GetCalculatedReductionHelmet(Armor2, strength, limbtype),
                    0
                );
            }
            else
            {
                Armor2 = GetItemInHeadWear(character);
                strength = Math.Max(
                    strength
                        - GetCalculatedReductionSuit(Armor1, strength, limbtype)
                        - GetCalculatedReductionHelmet(Armor2, strength, limbtype),
                    0
                );
            }

            // additionally calculate the affliction reduced damage
            AfflictionPrefab prefab = NTPerfCache.GetAfflictionPrefab("blunttrauma") ?? AfflictionPrefab.Prefabs[BluntTraumaId];
            NTHuman? activeHuman;
            bool inCycle = NTHuman.TryGetActiveCycle(character, out activeHuman);
            double resistance = inCycle
                ? activeHuman!.GetResistanceInCycle(character.CharacterHealth, prefab, limbtype)
                : NTPerfCache.GetResistanceFast(character.CharacterHealth, prefab, limbtype);
            if (resistance >= 1) return;
            strength *= (1 - resistance);
            strength = HF.NormalizeDouble(strength);
            if (inCycle)
            {
                activeHuman!.AddLimbAfflictionFast(NTPerfCache.WellKnownSlots.BluntTrauma, "blunttrauma", limbtype, (float)strength, character);
            }
            else
            {
                AddAfflictionLimb(character, "blunttrauma", limbtype, (float)strength, character);
            }

            // return earlier if the strength value is not high enough for damage checks
            if (strength < 1) return;

            bool FractureImmune = false;

            double InjuryChanceMultiplier = NTConfig.Hot.FallDamageSeriousInjuryChanceInt;

            NTHuman? NTCharacter = inCycle ? activeHuman : NTHuman.getNTHumanFromCharacter(character);

            // torso
            if ((!FractureImmune) && strength >= 1 && limbtype == LimbType.Torso)
            {

                if (Chance((float)(
                        (strength - 15)
                            / 100
                            * GetMultiplier(NTCharacter, "anyfracturechance")
                            * NTConfig.Hot.FractureChanceInt
                            * InjuryChanceMultiplier
                        )))
                {
                    BreakLimb(character, limbtype);
                    if (HasLungsFast(NTCharacter, character) && strength >= 5 && Chance((float)(strength / 70 * GetMultiplier(NTCharacter, "pneumothoraxchance") * NTConfig.Hot.PneumothoraxChanceInt)))
                    {
                        if (inCycle)
                        {
                            activeHuman!.AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Pneumothorax, "pneumothorax", 5, character);
                        }
                        else
                        {
                            AddAffliction(character, "pneumothorax", 5, character);
                        }
                    }
                }

            }

            // head
            if ((!FractureImmune) && strength >= 1 && limbtype == LimbType.Head)
            {

                if (strength >= 15 && Chance((float)Math.Min(strength / 100, .7)))
                {
                    float concussionAmount = (float)Math.Max(
                        10
                            - GetCalculatedConcussionReduction(Armor1, 10, limbtype)
                            - GetCalculatedConcussionReduction(Armor2, 10, limbtype),
                        0);
                    if (inCycle)
                    {
                        activeHuman!.AddGlobalAfflictionResistedFast(NTPerfCache.WellKnownSlots.Concussion, "concussion", concussionAmount, character);
                    }
                    else
                    {
                        AddAfflictionResisted(character, "concussion", concussionAmount, character);
                    }
                }

                if (strength >= 15
                    && Chance((float)(
                        Math.Min((strength - 15) / 100, .7)
                            * GetMultiplier(NTCharacter, "anyfracturechance")
                            * NTConfig.Hot.FractureChanceInt
                            * InjuryChanceMultiplier)))
                {
                    BreakLimb(character, limbtype);
                }
                if (strength >= 55
                    && Chance((float)(
                        Math.Min((strength - 15) / 100, .7)
                            * GetMultiplier(NTCharacter, "anyfracturechance")
                            * NTConfig.Hot.FractureChanceInt
                            * InjuryChanceMultiplier)))
                {
                    if (inCycle)
                    {
                        activeHuman!.AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.FracturedNeck, "fracturedneck", 5, character);
                    }
                    else
                    {
                        AddAffliction(character, "fracturedneck", 5, character);
                    }
                }
                if (strength >= 5 && Chance(.7f))
                {
                    float neuroAmount = (float)(strength * Rand.Range(0.1, 0.4));
                    if (inCycle)
                    {
                        activeHuman!.AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Neurotrauma, "neurotrauma", neuroAmount, character);
                    }
                    else
                    {
                        AddAffliction(character, "neurotrauma", neuroAmount, character);
                    }
                }
            }

            // extremeties
            if ((!FractureImmune) && strength >= 1 && LimbIsExtremity(limbtype))
            {
                if (Chance((float)(
                        (strength - 15)
                            / 100
                            * NTC.GetMultiplier(NTCharacter, "anyfracturechance")
                            * NTConfig.Hot.FractureChanceInt
                            * InjuryChanceMultiplier)))
                {
                    BreakLimb(character, limbtype);
                    if (Chance((float)(strength - 2) / 60))
                    {
                        //this is here to simulate open fractures
                        ArteryCutLimb(character, limbtype);
                    }
                }

                if (!LimbIsAmputated(character, limbtype) && Chance((float)(
                Math.Clamp((strength - 5) / 120, 0, 0.5)
                    * NTC.GetMultiplier(NTCharacter, "dislocationchance")
                    * NTConfig.Hot.DislocationChance
                    * InjuryChanceMultiplier)))
                {
                    DislocateLimb(character, limbtype);
                }
            }
        }

    }
}
