
using Barotrauma;
using Barotrauma.Items.Components;
using HarmonyLib;
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Neurotrauma
{
    // oaegh
    [HarmonyPatch]
    public static class ProstheticSlotPatch
    {
        private static readonly Identifier SawedBonesId = NTPerfCache.GetIdentifier("sawedbones");

        private static bool HasBonesSawed(Character character, LimbType GivenLimbType)
        {
            if (character == null) return false;
            if (character.IsDead) return true;
            if (character.CharacterHealth == null) return false;

            CharacterHealth charHealth = character.CharacterHealth;
            LimbType limbType = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);
            if (limbType == LimbType.LeftLeg && HF.LimbIsAmputated(character, limbType))
            {
                limbType = LimbType.LeftThigh;
            }
            else if (limbType == LimbType.RightLeg && HF.LimbIsAmputated(character, limbType))
            {
                limbType = LimbType.RightThigh;
            }

            Limb? limb = character.AnimController?.GetLimb(limbType);
            if (limb == null) return false;

            Affliction? aff = NTPerfCache.GetAfflictionOnLimbFast(charHealth, SawedBonesId, limb);
            return aff != null && aff.Strength >= 100f;
        }

        [HarmonyPatch(typeof(Item), nameof(Item.IsStuckInHandSlot), MethodType.Getter), HarmonyPostfix]
        private static void IsStuckInHandSlot_Postfix(Item __instance, ref bool __result)
        {
            if (__result || __instance.ParentInventory is not CharacterInventory inventory || inventory.Owner is not Character character) return;

            int idx = inventory.FindIndex(__instance);
            if ((uint)idx >= (uint)inventory.SlotTypes.Length) return;

            LimbType limb = HF.ProstheticSlotToLimb(inventory.SlotTypes[idx]);
            if (limb != LimbType.None)
            {
                __result = !HasBonesSawed(character, limb);
            }
        }

        [HarmonyPatch(typeof(CharacterInventory), nameof(CharacterInventory.CanBePutInSlot), new Type[] { typeof(Item), typeof(int), typeof(bool), typeof(bool) }), HarmonyPostfix]
        private static void CanBePutInSlot_Postfix(CharacterInventory __instance, Item item, int i, bool allowReplacingIntactLimb, ref bool __result)
        {
            if (!__result || allowReplacingIntactLimb ||  __instance.Owner is not Character character) return;

            LimbType GivenLimbType = HF.ProstheticSlotToLimb(__instance.SlotTypes[i]);

            if (GivenLimbType != LimbType.None && !HasBonesSawed(character, GivenLimbType))
            {
                __result = false;
            }
        }

#if CLIENT
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.DrawSlot)), HarmonyPostfix]
        private static void DrawSlot_Postfix(SpriteBatch spriteBatch, Inventory inventory, VisualSlot slot, Item item, InvSlotType type)
        {
            if (item != null || inventory?.Owner is not Character character) return;

            LimbType GivenLimbType = HF.ProstheticSlotToLimb(type);

            if (GivenLimbType == LimbType.None || character.AnimController.HasIntactLimb(GivenLimbType) || HasBonesSawed(character, GivenLimbType)) return;

            Rectangle rect = slot.Rect;
            rect.Location += slot.DrawOffset.ToPoint();
            GUI.DrawRectangle(spriteBatch, rect, Color.Black * 0.65f, isFilled: true);
        }

        [HarmonyPatch(typeof(Inventory.SlotReference), nameof(Inventory.SlotReference.RefreshTooltip)), HarmonyPostfix]
        private static void RefreshTooltip_Postfix(Inventory.SlotReference __instance)
        {
            if (__instance.Item != null || __instance.ParentInventory is not CharacterInventory inventory || inventory.Owner is not Character character) return;

            InvSlotType ProstheticSlot = inventory.SlotTypes[__instance.SlotIndex];
            LimbType GivenLimbType = HF.ProstheticSlotToLimb(ProstheticSlot);

            if (GivenLimbType == LimbType.None ||  character.AnimController.HasIntactLimb(GivenLimbType) || HasBonesSawed(character, GivenLimbType)) return;

            RichString tooltip = RichString.ColorizeText(TextManager.Get($"slottype.{ProstheticSlot}"), GUIStyle.TextColorBright);
            tooltip += '\n' + TextManager.Get("Neurotrauma.Prosthetics.LimbNotSawed");
            __instance.Tooltip = RichString.Rich(tooltip);
        }
#endif
    }
}
