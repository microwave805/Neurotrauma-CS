namespace Neurotrauma
{
    public class CharacterPatches
    {
        public static bool Override_BleedingUpdate(CharacterHealth characterHealth, Limb targetLimb, float deltaTime)
        {
            return false;
        }
    }

    // Formerly CharacterPatches.lua
    public static class AimWobblePatch
    {
        private static readonly Identifier AnalgesiaId = NTPerfCache.GetIdentifier("analgesia");

        public static bool Prefix_GetAimWobble(AnimController __instance, ref float __result)
        {
            CharacterHealth? charHealth = __instance.Character?.CharacterHealth;
            if (charHealth != null)
            {
                Affliction? aff = NTPerfCache.GetAfflictionFast(charHealth, AnalgesiaId);
                if (aff != null && aff.Strength >= 20f)
                {
                    __result = 0f;
                    return false;
                }
            }

            return true;
        }
    }

    // Formerly OnFire.lua
    public static class BurningPatch
    {
        public static void Postfix_ApplyStatusEffects(Character __instance, ActionType actionType, float deltaTime)
        {
            if (actionType != ActionType.OnFire) return;
            if (!HF.IsCharacterValid(__instance) || __instance.IsDead || __instance.Removed) return;

            if (__instance.IsHuman)
            {
                float burnAmount = deltaTime * 3f;
                NTHuman? ntHuman = NTHuman.TryGetActiveCycle(__instance, out NTHuman? activeHuman)
                    ? activeHuman
                    : NTHuman.getNTHumanFromCharacter(__instance);

                if (ntHuman != null)
                {
                    ntHuman.BeginUpdateCycle(forDamage: true);
                    try
                    {
                        if (!ntHuman.HasGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Luabotomy, "luabotomy"))
                        {
                            ntHuman.SetGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Luabotomy, "luabotomy", 1f);
                        }

                        int burningSlot = NTPerfCache.WellKnownSlots.Burning;
                        ntHuman.AddLimbAfflictionFast(burningSlot, "burning", LimbType.Torso, burnAmount);
                        ntHuman.AddLimbAfflictionFast(burningSlot, "burning", LimbType.Head, burnAmount);
                        ntHuman.AddLimbAfflictionFast(burningSlot, "burning", LimbType.LeftArm, burnAmount);
                        ntHuman.AddLimbAfflictionFast(burningSlot, "burning", LimbType.RightArm, burnAmount);
                        ntHuman.AddLimbAfflictionFast(burningSlot, "burning", LimbType.LeftLeg, burnAmount);
                        ntHuman.AddLimbAfflictionFast(burningSlot, "burning", LimbType.RightLeg, burnAmount);
                    }
                    finally
                    {
                        ntHuman.EndUpdateCycle();
                    }
                }
                else
                {
                    if (!HF.HasAffliction(__instance, "luabotomy")) HF.SetAffliction(__instance, "luabotomy", 1f, null, 0);

                    HF.AddAfflictionLimb(__instance, "burning", LimbType.Torso, burnAmount, null);
                    HF.AddAfflictionLimb(__instance, "burning", LimbType.Head, burnAmount, null);
                    HF.AddAfflictionLimb(__instance, "burning", LimbType.LeftArm, burnAmount, null);
                    HF.AddAfflictionLimb(__instance, "burning", LimbType.RightArm, burnAmount, null);
                    HF.AddAfflictionLimb(__instance, "burning", LimbType.LeftLeg, burnAmount, null);
                    HF.AddAfflictionLimb(__instance, "burning", LimbType.RightLeg, burnAmount, null);
                }
            }
            else
            {
                Limb mainLimb = __instance.AnimController?.MainLimb;
                if (mainLimb == null) return;

                HF.AddAfflictionLimb(__instance, "burning", mainLimb.type, deltaTime * 5f, null);
            }
        }
    }
}