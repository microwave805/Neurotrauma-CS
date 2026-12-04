using static Barotrauma.Networking.MessageFragment;
using static Neurotrauma.NTAfflictions;
using Slots = Neurotrauma.NTPerfCache.WellKnownSlots;
using Symptoms = Neurotrauma.NTPerfCache.WellKnownSymptoms;
using BoolStat = Neurotrauma.NTStats.BuiltinBoolSlot;
using FloatStat = Neurotrauma.NTStats.BuiltinFloatSlot;

namespace Neurotrauma;

internal enum BuiltinConstKind : byte
{
    None = 0,
    LungDamage = 1,
    IncreasedHeartrate = 2,
    HeartDamage = 3,
    KidneyDamage = 4,
    LiverDamage = 5,
    GiveIn = 6,
    LockedHands = 7,
    Neurotrauma = 8,
    Slowdown = 9,
    Stun = 10,
    BurnManager = 11,
    BloodPressure = 12,
    Hypoxemia = 13,
    Immunity = 14,
    OnWheelchair = 15,
    ForceProne = 16,
}

internal enum BuiltinActiveKind : byte
{
    None = 0,
    OxygenLow = 1,
    Drunk = 2,
    RadiationSickness = 3,
    RespiratoryArrest = 4,
    FracturedRibs = 5,
    FracturedNeck = 6,
    FracturedSkull = 7,
    OpiateOverdose = 8,
    Tamponade = 9,
    Fibrillation = 10,
    CardiacArrest = 11,
    InfectedCavity = 12,
    Pneumothorax = 13,
    Luabotomy = 14,
    Stasis = 15,
    OpiateWithdrawal = 16,
    Coma = 17,
    AfAdrenaline = 18,
    AfThiamine = 19,
    AfAntibiotics = 20,
    TraumaticShock = 21,
    InternalBleeding = 22,
    BoneDamage = 23,
    SuturedI = 24,
    SuturedW = 25,
    Bleeding = 26,
    StimulatedBoneGrowth = 27,
    FracturedExtremity = 28,
    Dislocation = 29,
    Tourniqueted = 30,
    PlasterCast = 31,
    Gangrene = 32,
    Bandaged = 33,
    BandagedDirty = 34,
    Iced = 35,
    Ointmented = 36,
    InfectedWound = 37,
    ForeignBody = 38,
    Burn = 39,
    Lacerations = 40,
    GunshotWound = 41,
    ExplosionDamage = 42,
    BiteWounds = 43,
    BluntTrauma = 44,
    InternalDamage = 45,
    Alkalosis = 46,
    Acidosis = 47,
    Sepsis = 48,
    Vomiting = 49,
    NauseaNt = 50,
    ShortnessOfBreath = 51,
    Hyperventilation = 52,
    Hypoventilation = 53,
    Concussion = 54,
    Inflammation = 55,
    Seizure = 56,
}

public class NTAfflictionsToAdd
{

    private static List<NTAfflictionPrefab> AfflictionsToAdd = new List<NTAfflictionPrefab>();

    internal static readonly Identifier ArmLockId = NTPerfCache.GetIdentifier("armlock");
    internal static readonly Identifier HandcuffsId = NTPerfCache.GetIdentifier("handcuffs");
    internal static readonly Identifier NtWheelchairId = NTPerfCache.GetIdentifier("nt_wheelchair");
    private static readonly Identifier StasisBagId = NTPerfCache.GetIdentifier("stasisbag");
    private static readonly Identifier BodyBagId = NTPerfCache.GetIdentifier("bodybag");

    internal static Action<NTHuman, string, LimbType, float>? DefaultBurnManagerAction;

    public static void AddAfflictions()
    {
        NTAfflictionPrefabBuilder builder = new NTAfflictionPrefabBuilder();

        // Oxygen Low
        // Not constant; gets applied by other sourcess
        // Type: Non-Limb Specific, Vanilla Override
        // Caused By: Lack of Oxygen, Respiratory Arrest
        // Effects: Hypoxemia
        AfflictionsToAdd.Add(
            builder.New("oxygenlow")
            .SetStrengths(0, 200, 0)
            .SetUpdateAction((NTHuman C, string ID, LimbType Limb, float DeltaTime) =>
            {
                if (C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") > 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.OxygenLow, ID, 15f * DeltaTime);
                }
            })
            .Build()
            );

        // Drunk
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Vanilla Override
        // Caused By: ROOOTT BEEERRRRRR.
        // Effects: idk.

        AfflictionsToAdd.Add(
            builder.New("drunk")
            .SetStrengths(0, 200, 0)
            .SetUpdateAction((NTHuman C, string ID, LimbType Limb, float DeltaTime) =>
            {
                float strength = C.GetGlobalStrengthFast(Slots.Drunk, ID);

                // Effects:
                // Vomiting
                if (strength > 100f)
                {
                    C.SetSymptomTrueFast(Symptoms.Vomiting, "vomiting", 2);
                }
            })
            .Build());

        // Psychosis
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Vanilla Override
        // Caused By: no root beer.
        // Effects: Psychosis.
        AfflictionsToAdd.Add(
            builder.New("psychosis")
            .SetStrengths(0, 200, 0)
            .SetPriority(AfflictionPriority.MEDIUM)
            .Build());

        
        // Radiation Sickness
        // Not constant; gets applied by other sources.
        // Type: Damage, Vanilla Override
        // Caused By: Health Scanner, Radiotoxin, Radiation, Certain Damage.
        // Effects: Burns (XML), Screen Grain (XML), Specific Organ Damage, Bone Damage.
        AfflictionsToAdd.Add(
            builder.New("radiationsickness")
            .SetStrengths(0, 200, 0)
            .SetUpdateAction((NTHuman C, string ID, LimbType Limb, float DeltaTime) =>
            {
                float strength = C.GetGlobalStrengthFast(Slots.RadiationSickness, ID);

                // Passive Regeneration
                C.AddGlobalAfflictionFast(Slots.RadiationSickness, ID, -0.02f * DeltaTime);

                // Effects:   
                if (strength > 25f && !C.GetBoolStatFast(BoolStat.Stasis))
                {
                    float excess = Math.Max(strength - 25f, 0f);

                    // Additional Lung Damage
                    C.AddGlobalAfflictionFast(Slots.LungDamage, "lungdamage", excess / 800f * NTC.GetMultiplier(C, "lungdamagegain") * DeltaTime);

                    // Bone Damage
                    C.AddGlobalAfflictionFast(Slots.BoneDamage, "bonedamage", excess / 600f * NTC.GetMultiplier(C, "bonedamagegain") * DeltaTime);
                }

                // Heart Damage (in NewOrganDamage)
                // Liver Damage (in NewOrganDamage)
                // Kidney Damage (in NewOrganDamage)

                // Seizures
                double RadSicknessAbove50 = strength >= 50f ? strength : 0;
                if (HF.Chance((float)(RadSicknessAbove50 / 200 * 0.1)))
                {
                    C.AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
                }

                // Nausea
                if (strength > 80f)
                {
                    C.SetSymptomTrueFast(Symptoms.NauseaNt, "nausea_nt", 2);
                }
            })
            .Build()); 

        // Respiratory Arrest
        // Not constant; gets applied by other sources, removes itself however.
        // Type: Non-Limb Specific, Interrim
        // Caused By: Lung Damage, TraumaShock, Neurotrauma, Hypoxemia, Opiate Overdose, Stasis, Morbusine Poisoning.
        // Effects: Oxygen Low, Acidosis.

        AfflictionsToAdd.Add(
            builder.New("respiratoryarrest")
            .SetUpdateAction((NTHuman C, string ID, LimbType Limb, float dT) =>
            {
                // Removal Conditions
                if (!C.GetBoolStatFast(BoolStat.Stasis) // Not in Stasis
                        && C.GetGlobalStrengthFast(Slots.LungRemoved, "lungremoved") <= 0f // No Lungs Removed
                        && C.GetGlobalStrengthFast(Slots.BrainRemoved, "brainremoved") <= 0f // No Brain Removed
                        && C.GetGlobalStrengthFast(Slots.OpiateOverdose, "opiateoverdose") <= 60f // Below Opiate Overdose Threshold
                        && C.GetGlobalStrengthFast(Slots.LungDamage, "lungdamage") <= 99f // Below Lung Damage Threshold
                        && C.GetGlobalStrengthFast(Slots.TraumaticShock, "traumaticshock") <= 30f // Below Traumatic Shock Threshold
                        && C.GetGlobalStrengthFast(Slots.Neurotrauma, "neurotrauma") <= 100f // Below Neurotrauma Threshold
                        && C.GetGlobalStrengthFast(Slots.Hypoxemia, "hypoxemia") <= 70f // Below Hypoxemia Threshold
                        )
                {
                    // Passive Regeneration
                    C.AddGlobalAfflictionFast(Slots.RespiratoryArrest, ID, (2.5f + HF.BoolToNum(C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") < 0.1f, 22.5f)) * -dT);
                }

                // Effects:
                // Acidosis
                // Shares increase with Cardiac Arrest
                if (C.GetGlobalStrengthFast(Slots.CardiacArrest, "cardiacarrest") <= 0f
                        && C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") > 0f
                        && C.GetGlobalStrengthFast(Slots.ArtificialVentilation, "artificialventilation") <= 0.1f)
                {
                    C.AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", 0.18f * dT);
                }

                C.SetSymptomFalseFast(Symptoms.Hypoventilation, "hypoventilation");
                C.SetSymptomFalseFast(Symptoms.Hyperventilation, "hyperventilation");
                C.SetSymptomFalseFast(Symptoms.ShortnessOfBreath, "shortnessofbreath");
            })
            .Build());

        // Rib Fractures
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Internal Wounds (DMG), Open Wounds (DMG), Bone Death.
        // Effects: Pneumothorax if not Bandaged (XML), Chest Pain.
        AfflictionsToAdd.Add(
            builder.New("fracturedribs")
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.FracturedRibs, ID) > 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.FracturedRibs, ID, 4f * dT);
                }

                // Effects:
                // Chest Pain
                if (C.GetGlobalStrengthFast(Slots.FracturedRibs, ID) > 0f
                    && C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                    && !C.GetBoolStatFast(BoolStat.Sedated))
                {
                    C.SetSymptomTrueFast(Symptoms.ChestPain, "chestpain", 3);
                }
            })
            .Build()
            );

        // Neck Fracture
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Internal Wounds (DMG), Open Wounds (DMG), Bone Death.
        // Effects: Spinal Cord Injury if not Bandaged (XML), Internal Damage if not Bandaged (XML).
        AfflictionsToAdd.Add(
            builder.New("fracturedneck")
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.FracturedNeck, ID) > 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.FracturedNeck, ID, 4f * dT);
                }
            })
            .Build()
            );

        // Skull Fracture
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Internal Wounds (DMG), Open Wounds (DMG), Bone Death.
        // Effects: Headache, prevents Neurotrauma Regeneration.
        AfflictionsToAdd.Add(
            builder.New("fracturedskull")
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.FracturedSkull, ID) > 0f)
                {
                    // Passive Increase
                    C.AddGlobalAfflictionFast(Slots.FracturedSkull, ID, 4f * dT);
                }

                // Effects:
                // Headache
                if (C.GetGlobalStrengthFast(Slots.FracturedSkull, ID) > 0f
                    && C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                {
                    C.SetSymptomTrueFast(Symptoms.Headache, "headache", 3);
                }

                // Neurotrauma Regeneration (in Neurotrauma itself)
            })
            .Build()
            );

        // =============== Drugs =============== //

        // Opiate Overdose
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Drug, Vanilla Override
        // Caused By: Application of Opiates.
        // Effects: Respiratory Arrest, Unconsciousness, Seizures, Death.
        AfflictionsToAdd.Add(
            builder.New("opiateoverdose")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.OpiateOverdose, ID);

                // Effects:
                if (str > 30f)
                {
                    // Hypoventilation
                    C.SetSymptomTrueFast(Symptoms.Hypoventilation, "hypoventilation", 2);

                    if (str > 60f)
                    {
                        // Respiratory Arrest
                        C.AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);

                        // Unconsciousness
                        C.SetSymptomTrueFast(Symptoms.Unconsciousness, "unconsciousness", 2);

                        // Seizures
                        if (HF.Chance(str / 500f))
                        {
                            C.AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
                        }
                    }
                }
            })
            .Build()
            );

        // =============== Organs =============== //

        // Lung Damage
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Organ Damage
        // Caused By: ABX, LiOxy, Ambubag, HemoTransShock, RadSickness, Sepsis, Hypoxemia, BFT (DMG), GSW (DMG).
        // Effects: Cough, Shortness of Breath, Respiratory Arrest
        AfflictionsToAdd.Add(
            builder.New("lungdamage")
            .IsConst(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress while in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float curStr = C.GetGlobalStrengthFast(Slots.LungDamage, ID);
                float newOrganDamage = C.GetFloatStatFast(FloatStat.NewOrganDamage);
                if (curStr <= 0f && newOrganDamage == 0f
                    && C.GetFloatStatFast(FloatStat.HealingRate) >= 0f
                    && C.GetFloatStatFast(FloatStat.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !C.HasAnyAfflictionInSnap(Slots.LungDamage))
                {
                    return;
                }

                float LungDamage = HF.OrganDamageCalc(C, curStr + NTC.GetMultiplier(C, "lungdamagegain") * newOrganDamage, dT);

                // Passive Regeneration / Increase
                C.SetGlobalAfflictionFast(Slots.LungDamage, ID, LungDamage);

                float str = C.GetGlobalStrengthFast(Slots.LungDamage, ID);

                // Effects:
                // Shortness of Breath
                if (str > 45f)
                {
                    if (C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") <= 0f)
                    {
                        C.SetSymptomTrueFast(Symptoms.ShortnessOfBreath, "shortnessofbreath", 2);
                    }

                    // Cough
                    if (str > 50f
                        && C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                        && C.GetGlobalStrengthFast(Slots.LungRemoved, "lungremoved") <= 0f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Cough, "cough", 2);
                    }

                    // Respiratory Arrest
                    if (str > 99f && HF.Chance(0.8f))
                    {
                        C.AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);
                    }
                }
            })
            .Build()
            );

        // Lung Removed
        // Not constant; gets applied by other sources.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 2x.
        // Effects: Respiratory Arrest, Unconsciousness, eventual Death.
        AfflictionsToAdd.Add(
            builder.New("lungremoved")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.LungRemoved, ID);

                if (str <= 0f) return;

                // State check; strength is 1 if Retracted Skin is present, else 100.
                C.SetGlobalAfflictionFast(Slots.LungRemoved, ID, 1f + HF.BoolToNum(C.HasLimbAfflictionFast(Slots.RetractedSkin, LimbType.Torso, "retractedskin", 99f), 99f));

                // Effects:
                // Respiratory Arrest
                C.AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);

                // Unconsciousness
                C.SetSymptomTrueFast(Symptoms.Unconsciousness, "unconsciousness", 2);
            })
            .Build()
            );

        // Lung Swap
        // Not constant; gets applied by other sources, removed on surgery end.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 1x.
        // Effects: None.
        AfflictionsToAdd.Add(
            builder.New("lungswap").Build());

        // Brain Removed
        // Not constant; gets applied by other sources.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 2x.
        // Effects: Cardiac Arrest, Respiratory Arrest, Unconsciousness, eventual Death.
        AfflictionsToAdd.Add(
            builder.New("brainremoved")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.BrainRemoved, ID);

                if (str <= 0f) return;
                // State check; strength is 1 if Retracted Skin is present, else 100.
                C.SetGlobalAfflictionFast(Slots.BrainRemoved, ID, 1f + HF.BoolToNum(C.HasLimbAfflictionFast(Slots.RetractedSkin, LimbType.Head, "retractedskin", 99f), 99f));

                // Effects:
                // Cardiac Arrest
                C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);

                // Respiratory Arrest
                C.AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);

                // Unconsciousness
                C.SetSymptomTrueFast(Symptoms.Unconsciousness, "unconsciousness", 2);

                // Neurotrauma
                float NeurotraumaGain = 2.4f;
                if (C.GetGlobalStrengthFast(Slots.AfMannitol, "afmannitol") <= 0.5f)
                {
                    NeurotraumaGain += 1.6f;
                }

                C.AddGlobalAfflictionFast(Slots.Neurotrauma, "neurotrauma", NeurotraumaGain);
            })
            .Build()
            );

        // Brain Swap
        // Not constant; gets applied by other sources, removed on surgery end.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 1x.
        // Effects: None.
        AfflictionsToAdd.Add(
            builder.New("brainswap").Build());

        // Cardiac Tamponade
        // Type: Non-Limb Specific
        // Not constant; gets applied by other sources.
        // Caused By: Open Wounds (DMG) to Torso.
        // Effects: Decreases Blood Pressure, Weakness, Cough, Shortness of Breath.
        // Additional interaction with: Needle.
        AfflictionsToAdd.Add(
            builder.New("tamponade")
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Cannot have Cardiac Tamponade without a heart.
                if (C.GetGlobalStrengthFast(Slots.HeartRemoved, "heartremoved") > 0f)
                {
                    C.SetGlobalAfflictionFast(Slots.Tamponade, ID, 0f);
                }

                float str = C.GetGlobalStrengthFast(Slots.Tamponade, ID);

                // Passive Regeneration / Increase
                // Increases if there is no needle until 100%; else decreases until 5%.
                if (str > 0f)
                {
                    C.SetGlobalAfflictionFast(Slots.Tamponade, ID, Math.Clamp(str + dT * (0.5f - HF.BoolToNum(str > 5f) * Math.Clamp(C.GetGlobalStrengthFast(Slots.NeedleC, "needlec"), 0f, 1f)),
                        0f,
                        100f
                    ));
                }

                // Effects:
                // Shortness of Breath
                if (str > 10f)
                {
                    if (C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") <= 0f)
                    {
                        C.SetSymptomTrueFast(Symptoms.ShortnessOfBreath, "shortnessofbreath", 3);
                    }

                    // Cough
                    if (str > 20f
                        && C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                        && C.GetGlobalStrengthFast(Slots.LungRemoved, "lungremoved") <= 0f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Cough, "cough", 3);
                    }

                    // Weakness
                    if (str > 30f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Weakness, "weakness", 3);
                    }
                }
            })
            .Build()
            );

        // Increased Heartrate (previously Tachycardia)
        // Type: Non-Limb Specific
        // Constant; too complicated otherwise.
        // Harmless Causes: Sepsis, Blood Loss, Acidosis, Pneumothorax, Adrenaline, Alcohol Withdrawal.
        // Harmful Causes: Aortic Rupture, Acidosis, Hypotension, Hypoxemia, Traumatic Shock.
        AfflictionsToAdd.Add(
            builder.New("increasedheartrate")
            .IsConst(true)
            .SetDelay(2)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Fibrillation cannot occur without a (beating) heart
                if (C.GetGlobalStrengthFast(Slots.CardiacArrest, "cardiacarrest") > 0f
                    || C.GetGlobalStrengthFast(Slots.HeartRemoved, "heartremoved") > 0f)
                {
                    if (C.HasAnyAfflictionInSnap(Slots.Fibrillation))
                    {
                        C.SetGlobalAfflictionFast(Slots.Fibrillation, "fibrillation", 0f);
                    }
                    if (C.HasAnyAfflictionInSnap(Slots.IncreasedHeartrate))
                    {
                        C.SetGlobalAfflictionFast(Slots.IncreasedHeartrate, ID, 0f);
                    }
                    return;
                }

                float acidosis = C.GetGlobalStrengthFast(Slots.Acidosis, "acidosis");
                float afAdrenaline = C.GetGlobalStrengthFast(Slots.AfAdrenaline, "afadrenaline");

                // Harmless symptom (does not lead to Fibrillation)
                bool hasSymHarmless =
                    C.GetGlobalStrengthFast(Slots.Sepsis, "sepsis") > 20f
                    || C.GetFloatStatFast(FloatStat.BloodAmount) < 60f
                    || acidosis > 20f
                    || C.GetGlobalStrengthFast(Slots.Pneumothorax, "pneumothorax") > 30f
                    || afAdrenaline > 1f
                    || C.GetGlobalStrengthFast(Slots.AlcoholWithdrawal, "alcoholwithdrawal") > 75f;

                float str = C.GetGlobalStrengthFast(Slots.IncreasedHeartrate, ID);
                if (hasSymHarmless && str < 2f)
                {
                    C.SetGlobalAfflictionFast(Slots.IncreasedHeartrate, ID, 2f);
                }

                // Fibrillation speed calculation
                float fibrillationSpeed = -0.1f
                    + Math.Clamp(C.GetGlobalStrengthFast(Slots.AorticRupture, "aorticrupture"), 0f, 2f)
                    + Math.Clamp(acidosis / 200f, 0f, 0.5f)
                    + Math.Clamp(
                        0.9f - ((C.GetGlobalStrengthFast(Slots.BloodPressure, "bloodpressure") + Math.Clamp(C.GetGlobalStrengthFast(Slots.AfPressureDrug, "afpressuredrug") * 5f, 0f, 20f)) / 90f),
                        0f, 1f
                    ) * 2f
                    + Math.Clamp(C.GetGlobalStrengthFast(Slots.Hypoxemia, "hypoxemia") / 100f, 0f, 1f) * 1.5f
                    + Math.Clamp((C.GetGlobalStrengthFast(Slots.TraumaticShock, "traumaticshock") - 5f) / 40f, 0f, 3f)
                    - Math.Clamp(afAdrenaline, 0f, 0.9f);

                // Adrenaline halves Fibrillation speed
                if (fibrillationSpeed > 0f && afAdrenaline > 0f)
                {
                    fibrillationSpeed /= 2f;
                }

                // Apply Fibrillation multipliers only when progressing
                if (fibrillationSpeed > 0f)
                {
                    fibrillationSpeed *= NTC.GetMultiplier(C, "fibrillation") * NTConfig.Hot.FibrillationSpeed;
                }

                // Progress IncreasedHeartrate or Fibrillation
                if (C.GetGlobalStrengthFast(Slots.Fibrillation, "fibrillation") <= 0f)
                {
                    if (fibrillationSpeed > 0f || hasSymHarmless || str > 0f || C.HasAnyAfflictionInSnap(Slots.IncreasedHeartrate))
                    {
                        C.AddGlobalAfflictionFast(Slots.IncreasedHeartrate, ID, fibrillationSpeed * 5f * dT);

                        if (C.GetGlobalStrengthFast(Slots.IncreasedHeartrate, ID) >= 100f)
                        {
                            C.SetGlobalAfflictionFast(Slots.Fibrillation, "fibrillation", 5f);
                            C.SetGlobalAfflictionFast(Slots.IncreasedHeartrate, ID, 0f);
                        }
                    }
                }
                else
                {
                    C.AddGlobalAfflictionFast(Slots.Fibrillation, "fibrillation", fibrillationSpeed * dT);
                    if (hasSymHarmless || str > 0f || C.HasAnyAfflictionInSnap(Slots.IncreasedHeartrate))
                    {
                        C.SetGlobalAfflictionFast(Slots.IncreasedHeartrate, ID, 0f);
                    }
                }
            })
            .Build()
            );

        // Fibrillation
        // Type: Non-Limb Specific, Mechanic
        // Not constant; gets applied by other sources.
        // Effects: Cardiac Arrest.
        AfflictionsToAdd.Add(
            builder.New("fibrillation")
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Fibrillation cannot occur without a (beating) heart
                if (C.GetGlobalStrengthFast(Slots.CardiacArrest, "cardiacarrest") >= 1f
                    || C.GetGlobalStrengthFast(Slots.HeartRemoved, "heartremoved") >= 1f)
                {
                    C.SetGlobalAfflictionFast(Slots.Fibrillation, ID, 0f);
                    return;
                }

                float str = C.GetGlobalStrengthFast(Slots.Fibrillation, ID);

                // Cardiac Arrest
                if (str > 20f && HF.Chance((float)Math.Pow(str / 100f, 4f)))
                {
                    C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
                }

            })
            .Build()
            );

        // Cardiac Arrest
        // Type: Non-Limb Specific, Lethal
        // Not constant; gets applied by other sources.
        // Caused By: Heart Removed, Brain Removed, Heart Damage, Traumatic Shock, Coma, Hypoxemia, Fibrillation, Stasis.
        // Effects: Coma, Acidosis, Hypotension, Hypoxemia.
        AfflictionsToAdd.Add(
            builder.New("cardiacarrest")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Effects:
                // Acidosis
                // Shares increase with Respiratory Arrest
                float AcidosisIncrease = 0.18f * dT;

                C.AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", AcidosisIncrease);

                // Coma
                if (C.GetGlobalStrengthFast(Slots.CardiacArrest, ID) > 1f && HF.Chance(0.05f))
                {
                    C.AddGlobalAfflictionFast(Slots.Coma, "coma", 14f);
                }

                // Hypotension (in BloodPressure constant itself)
                // Hypoxemia (in Hypoxemia constant itself)
            })
            .Build()
            );

        // Infected Cavity
        // Type: Non-Limb Specific, Lethal
        // Not constant; gets applied by other sources.
        // Caused By: Damage.
        // Effects: Sepsis, Nausea, Fever, Abdominal Pain.
        AfflictionsToAdd.Add(
            builder.New("infectedcavity")
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float str = C.GetGlobalStrengthFast(Slots.InfectedCavity, ID);

                if (str > 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -dT * (Math.Min(1.4f, Math.Max(1f, .8f + str / 100f)))); // Lose Immunity

                    // Effects:
                    // Sepsis
                    float CavityAbove70 = str >= 70f ? str : 0f;

                    if (HF.Chance((float)Math.Pow(CavityAbove70 / 100f, 10)))
                    {
                        C.AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", dT * NTConfig.Hot.SepsisRate);
                    }

                    // Nausea & Fever & Abdominal Pain
                    if (str > 5f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Nausea, "nausea", 2);
                        C.SetSymptomTrueFast(Symptoms.Fever, "fever", 2);

                        bool conscious = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;
                        if (conscious && !C.GetBoolStatFast(BoolStat.Sedated))
                        {
                            C.SetSymptomTrueFast(Symptoms.AbdominalPain, "abdominalpain", 2);
                        }

                        // Abdominal Discomfort
                        if (str > 40f && conscious)
                        {
                            C.SetSymptomTrueFast(Symptoms.AbdominalDiscomfort, "abdominaldiscomfort", 2);
                        }
                    }

                    if (C.GetGlobalStrengthFast(Slots.AfAntibiotics, "afantibiotics") < 0.1f || str > 20f)
                    {
                        if (C.GetGlobalStrengthFast(Slots.CombatStimulant, "combatstimulant") > 0f) return;

                        C.AddGlobalAfflictionFast(Slots.InfectedCavity, ID, dT * (.65f - .0125f * Math.Max(.44f * C.GetGlobalStrengthFast(Slots.Immunity, "immunity"), 20f))); // Gain infections
                    }
                    else
                    {
                        C.AddGlobalAfflictionFast(Slots.InfectedCavity, ID, dT * -0.8f); // Lose infection
                    }
                }
            })
            .Build()
            );

        // Heart Attack
        // Type: Non-Limb Specific, Lethal
        // Not constant; gets applied by other sources.
        // Caused By: Hypertension, Antibiotic Glue (XML).
        // Effects: Sweating, Shortness of Breath, Heart Damage.
        AfflictionsToAdd.Add(
            builder.New("heartattack")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Cannot have a heart attack without a heart.
                if (C.GetGlobalStrengthFast(Slots.HeartRemoved, "heartremoved") > 0f)
                {
                    C.SetGlobalAfflictionFast(Slots.HeartAttack, ID, 0f);
                    return;
                }

                // Passive Regeneration
                C.AddGlobalAfflictionFast(Slots.HeartAttack, ID, -1f * dT);

                // Effects:
                // Sweating
                C.SetSymptomTrueFast(Symptoms.Sweating, "sweating", 2);

                // Shortness of Breath
                if (C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") <= 0f)
                {
                    C.SetSymptomTrueFast(Symptoms.ShortnessOfBreath, "shortnessofbreath", 2);
                }

                // Heart Damage
                C.AddGlobalAfflictionFast(Slots.HeartDamage, "heartdamage", Math.Clamp(C.GetGlobalStrengthFast(Slots.HeartAttack, "heartattack"), 0f, 0.5f) * dT);
            })
            .Build()
            );

        // Heart Damage
        // Type: Non-Limb Specific, Organ Damage
        // Constant for Regeneration
        // Caused By: Heart Attack, ABX, LiOxy, HemoTransShock, Mannitol, RadSickness, Sepsis, Hypoxemia, BFT (DMG), GSW (DMG), Sufforin Poisoning (XML).
        // Effects: Cough, Leg Swelling, Shortness of Breath, Cardiac Arrest.
        AfflictionsToAdd.Add(
            builder.New("heartdamage")
            .IsConst(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress while in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float str = C.GetGlobalStrengthFast(Slots.HeartDamage, ID);
                float newOrganDamage = C.GetFloatStatFast(FloatStat.NewOrganDamage);
                if (str <= 0f && newOrganDamage == 0f
                    && C.GetFloatStatFast(FloatStat.HealingRate) >= 0f
                    && C.GetFloatStatFast(FloatStat.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !C.HasAnyAfflictionInSnap(Slots.HeartDamage))
                {
                    return;
                }

                float HeartDamage = HF.OrganDamageCalc(C, str + NTC.GetMultiplier(C, "heartdamagegain") * newOrganDamage, dT);

                // Passive Regeneration / Increase
                C.SetGlobalAfflictionFast(Slots.HeartDamage, ID, HeartDamage);

                // Effects:
                // Cough
                if (str > 50f)
                {
                    if (C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                        && C.GetGlobalStrengthFast(Slots.LungRemoved, "lungremoved") <= 0f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Cough, "cough", 2);
                    }

                    // Leg Swelling & Shortness of Breath
                    if (str > 80f)
                    {
                        if (C.GetGlobalStrengthFast(Slots.RlCyber, "rl_cyber", 0f) < 0.1f)
                        {
                            C.SetSymptomTrueFast(Symptoms.LegSwelling, "legswelling", 2);
                        }

                        if (C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") <= 0f)
                        {
                            C.SetSymptomTrueFast(Symptoms.ShortnessOfBreath, "shortnessofbreath", 2);
                        }

                        // Cardiac Arrest
                        if (str > 99f && HF.Chance(0.3f))
                        {
                            C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
                        }
                    }
                }
            })
            .Build()
            );

        // Heart Removed
        // Not constant; gets applied by other sources.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 2x.
        // Effects: Cardiac Arrest.
        AfflictionsToAdd.Add(
            builder.New("heartremoved")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.HeartRemoved, ID) <= 0f) return;
                // State check; strength is 1 if Retracted Skin is present, else 100.
                C.SetGlobalAfflictionFast(Slots.HeartRemoved, ID, 1f + HF.BoolToNum(C.HasLimbAfflictionFast(Slots.RetractedSkin, LimbType.Torso, "retractedskin", 99f), 99f));

                // Effects:
                // Cardiac Arrest
                C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
            })
            .Build()
            );

        // Heart Swap
        // Not constant; gets applied by other sources, removed on surgery end.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 1x.
        // Effects: None.
        AfflictionsToAdd.Add(
            builder.New("heartswap").Build());


        // Kidney Damage
        // Type: Non-Limb Specific, Organ Damage
        // Constant for Regeneration
        // Caused By: ABX, LiOxy, HemoTransShock, Mannitol, RadSickness, Hypertension, Sepsis, Hypoxemia, BFT (DMG), GSW (DMG), Sufforin Poisoning (XML).
        // Effects: Acidosis, Leg Swelling, Hypertension, Bone Damage, Vomiting, Neurotrauma, Nausea.
        AfflictionsToAdd.Add(
            builder.New("kidneydamage")
            .IsConst(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress while in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float str = C.GetGlobalStrengthFast(Slots.KidneyDamage, ID);
                float newOrganDamage = C.GetFloatStatFast(FloatStat.NewOrganDamage);
                float bp = C.GetGlobalStrengthFast(Slots.BloodPressure, "bloodpressure");

                if (str <= 0f && newOrganDamage == 0f && bp <= 120f
                    && C.GetFloatStatFast(FloatStat.HealingRate) >= 0f
                    && C.GetFloatStatFast(FloatStat.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !C.HasAnyAfflictionInSnap(Slots.KidneyDamage))
                {
                    return;
                }

                float KidneyDamage = HF.KidneyDamageCalc(C, str
                    + NTC.GetMultiplier(C, "kidneydamagegain") * (newOrganDamage
                    + Math.Clamp((bp - 120f) / 160f, 0f, 0.5f) * dT * 0.5f), dT);

                // Passive Regeneration / Increase
                C.SetGlobalAfflictionFast(Slots.KidneyDamage, ID, KidneyDamage);

                // Effects:
                // Acidosis
                if (str > 80f)
                {
                    float AcidosisIncrease = (str - 80f) / 20.0f * 0.1f * dT;
                    C.AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", AcidosisIncrease);
                }

                // Hypertension (in BloodPressure constant)

                // Nausea & Leg Swelling
                if (str > 60f)
                {
                    C.SetSymptomTrueFast(Symptoms.NauseaNt, "nausea_nt", 2);

                    if (C.GetGlobalStrengthFast(Slots.RlCyber, "rl_cyber", 0f) < 0.1f)
                    {
                        C.SetSymptomTrueFast(Symptoms.LegSwelling, "legswelling", 2);
                    }

                    // Vomiting
                    if (!C.HasSymptomFast(Symptoms.Vomiting, "vomiting") && HF.Chance((str - 60f) / 40f * 0.07f))
                    {
                        C.SetSymptomTrueFast(Symptoms.Vomiting, "vomiting", Rand.Range(3, 11));
                    }

                    // Bone Damage
                    if (str > 70f)
                    {
                        C.AddGlobalAfflictionFast(Slots.BoneDamage, "bonedamage", (str - 70f) / 30f * 0.15f * dT);
                    }
                }
            })
            .Build()
            );

        // Kidney Removed
        // Not constant; gets applied by other sources.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 2x.
        // Effects: None; Kidney Damage 100% via Removal Surgery causes effects.
        AfflictionsToAdd.Add(
            builder.New("kidneyremoved").Build());

        // Kidney Swap
        // Not constant; gets applied by other sources, removed on surgery end.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 1x.
        // Effects: None.
        AfflictionsToAdd.Add(
            builder.New("kidneyswap").Build());

        // Liver Damage
        // Type: Non-Limb Specific, Organ Damage
        // Constant for Regeneration
        // Caused By: ABX, LiOxy, HemoTransShock, RadSickness, Sepsis, Hypoxemia, Drunk, BFT (DMG), GSW (DMG), Sufforin Poisoning (XML).
        // Effects: Leg Swelling, Internal Bleeding, Vomiting Blood, Hypertension, Neurotrauma, AbdomDiscomfort, Jaundice, Bloating.
        AfflictionsToAdd.Add(
            builder.New("liverdamage")
            .IsConst(true)
            .SetUpdateAction((C,ID,Limb,dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float str = C.GetGlobalStrengthFast(Slots.LiverDamage, ID);
                float newOrganDamage = C.GetFloatStatFast(FloatStat.NewOrganDamage);
                if (str <= 0f && newOrganDamage == 0f
                    && C.GetFloatStatFast(FloatStat.HealingRate) >= 0f
                    && C.GetFloatStatFast(FloatStat.SpecificOrganDamageHealMultiplier) >= 0f
                    && dT >= 0f
                    && !C.HasAnyAfflictionInSnap(Slots.LiverDamage))
                {
                    return;
                }

                float LiverDamage = HF.OrganDamageCalc(C, str + NTC.GetMultiplier(C, "liverdamagegain") * newOrganDamage, dT);

                // Passive Regeneration / Increase
                C.SetGlobalAfflictionFast(Slots.LiverDamage, ID, LiverDamage);

                // Effects:
                // Hypertension (in BloodPressure constant itself)

                // Leg Swelling
                if (str > 40f)
                {
                    if (C.GetGlobalStrengthFast(Slots.RlCyber, "rl_cyber", 0f) < 0.1f)
                    {
                        C.SetSymptomTrueFast(Symptoms.LegSwelling, "legswelling", 2);
                    }

                    if (str > 50f)
                    {
                        // Bloating
                        C.SetSymptomTrueFast(Symptoms.Bloating, "bloating", 2);

                        if (str > 65f)
                        {
                            // Abdominal Discomfort
                            if (C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                            {
                                C.SetSymptomTrueFast(Symptoms.AbdominalDiscomfort, "abdominaldiscomfort", 2);
                            }

                            if (str > 80f)
                            {
                                // Jaundice
                                C.SetSymptomTrueFast(Symptoms.Jaundice, "jaundice", 2);

                                if (str >= 99f && HF.Chance(0.05f))
                                {
                                    // Internal Bleeding & Vomiting Blood
                                    C.SetSymptomTrueFast(Symptoms.VomitingBlood, "vomitingblood", Random.Shared.Next(3, 10));
                                    C.AddGlobalAfflictionFast(Slots.InternalBleeding, "internalbleeding", 2f);
                                }
                            }
                        }
                    }
                }
            })
            .Build()
            );

        // Organ Damage
        // Type: Non-Limb Specific, Organ Damage
        // Not constant; gets applied by other sources.
        // Caused By: Many things.
        // Effects: Many things.
        AfflictionsToAdd.Add(
            builder.New("organdamage").Build());

        // Liver Removed
        // Not constant; gets applied by other sources.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 2x.
        // Effects: None; Liver Damage 100% via Removal Surgery causes effects.
        AfflictionsToAdd.Add(
            builder.New("liverremoved").Build());

        // Liver Swap
        // Not constant; gets applied by other sources, removed on surgery end.
        // Type: Surgical Action
        // Caused By: Organ Removal Scalpel action 1x.
        // Effects: None.
        AfflictionsToAdd.Add(
            builder.New("liverswap").Build());

        // Pneumothorax
        // Type: Non-Limb Specific
        // Not constant; gets applied by other sources.
        // Caused By: Rib Fracture, Trauma to the Torso, Needle application.
        // Effects: Shortness of Breath, Hyperventilation, Increased Heartrate
        // Additional interaction with: Needle.
        AfflictionsToAdd.Add(
            builder.New("pneumothorax")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.Pneumothorax, ID);

                // Passive Regeneration / Increase
                // Increases if there is no needle until 100%; else decreases until 5%.
                if (str > 0f)
                {
                    C.SetGlobalAfflictionFast(Slots.Pneumothorax, ID, Math.Clamp(str + dT * (0.5f - HF.BoolToNum(str > 15f) * Math.Clamp(C.GetGlobalStrengthFast(Slots.NeedleC, "needlec"), 0f, 1f)),
                        0f,
                        100f
                    ));
                }

                // Effects:
                // Increased Heartrate (in IncreasedHeartrate constant)

                // Hyperventilation
                if (str > 15f)
                {
                    C.SetSymptomTrueFast(Symptoms.Hyperventilation, "hyperventilation", 2);

                    // Shortness of Breath
                    if (str > 40f && C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") <= 0f)
                    {
                        C.SetSymptomTrueFast(Symptoms.ShortnessOfBreath, "shortnessofbreath", 2);
                    }
                }
            })
            .Build()
            );

        // =============== Utility =============== //
        // Luabotomy
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: None.
        // Used to determine whether or not someone should be updated.
        AfflictionsToAdd.Add(
            builder.New("luabotomy")
            .SetStrengths(0, 15, 0)
            .SetPriority(AfflictionPriority.LOW)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                C.SetGlobalAfflictionFast(Slots.Luabotomy, ID, 0.1f);
            })
            .Build()
            );

        // Luabotomy Purger
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: Removes Luabotomy, then itself.
        AfflictionsToAdd.Add(
            builder.New("luabotomypurger")
            .SetStrengths(0, 2, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                C.SetGlobalAfflictionFast(Slots.LuabotomyPurger, ID, 0f);
                C.SetGlobalAfflictionFast(Slots.Luabotomy, "luabotomy", 0f);
            })
            .Build()
            );
        // StopCreatureAbuse
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: None.
        // Used to decrease additional fall damage for certain creatures.
        AfflictionsToAdd.Add(
            builder.New("stopcreatureabuse")
            .SetStrengths(0, 2, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                C.AddGlobalAfflictionFast(Slots.StopCreatureAbuse, ID, -0.5f * dT);
            })
            .Build()
            );

        // TShockTimeout
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: Removes Traumatic Shock.
        // Applied during level change to prevent Traumatic Shock from taking place.
        AfflictionsToAdd.Add(
            builder.New("tshocktimeout")
            .SetStrengths(0, 300, 0)
            .SetPriority(AfflictionPriority.LOW)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                C.AddGlobalAfflictionFast(Slots.TShockTimeout, ID, -1f * dT);
            })
            .Build()
            );

        // GiveIn
        // Constant; STOP FLICKERING!!!!!!!!!!!!!!!!!!!!
        // Type: Functionality
        // Effects: Enables give-in button.
        // Allows you to die while stuck in certain afflictions like Spinal Cord Injury, which are not lethal yet prevent character use.
        AfflictionsToAdd.Add(
            builder.New("givein")
            .IsConst(true)
            .SetStrengths(0, 2, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                bool NeedsGiveIn = C.HasSymptomFast(Symptoms.Unconsciousness, "unconsciousness")
                    || C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") > 0f
                    || C.GetGlobalStrengthFast(Slots.SpinalCordInjury, "spinalcordinjury") > 0f;

                if (NeedsGiveIn || C.HasAnyAfflictionInSnap(Slots.GiveIn))
                {
                    C.SetGlobalAfflictionFast(Slots.GiveIn, ID, NeedsGiveIn ? 2f : 0f);
                }
            })
            .Build()
        );

        // CPR Buff
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: Decreases Cardiac Arrest and Fibrillation while increasing Blood Pressure.
        // Originally done in XML.
        AfflictionsToAdd.Add(
            builder.New("cpr_buff")
            .SetStrengths(0, 2, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {

                float multiplier = 1f;

                // Passive Decrease
                C.AddGlobalAfflictionFast(Slots.CprBuff, ID, -0.5f * dT);

                // Effects:
                // Reduce Cardiac Arrest
                C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", -2f * dT * multiplier);

                // Reduce Fibrillation
                C.AddGlobalAfflictionFast(Slots.Fibrillation, "fibrillation", -1f * dT * multiplier);

                // Increase Blood Pressure
                C.AddGlobalAfflictionFast(Slots.BloodPressure, "bloodpressure", 5f * dT * multiplier);

                // If Cardiac Arrest is above 0 and below or equal to 5, clear it and apply Fibrillation
                float CardiacArrest = C.GetGlobalStrengthFast(Slots.CardiacArrest, "cardiacarrest");
                if (CardiacArrest > 0f && CardiacArrest <= 5f)
                {
                    C.SetGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 0f);
                    C.AddGlobalAfflictionFast(Slots.Fibrillation, "fibrillation", 20f);
                }
            })
            .Build()
            );

        // CPR Buff AutoPulse
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: Decreases Cardiac Arrest and Fibrillation while increasing Blood Pressure.
        // Originally done in XML.
        AfflictionsToAdd.Add(
            builder.New("cpr_buff_auto")
            .SetStrengths(0, 2, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                C.AddGlobalAfflictionFast(Slots.CprBuffAuto, ID, -0.5f * dT);

                // Effects:
                // Reduce Cardiac Arrest
                C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", -15f * dT);

                // Reduce Fibrillation
                C.AddGlobalAfflictionFast(Slots.Fibrillation, "fibrillation", -1f * dT);

                // Increase Blood Pressure
                C.AddGlobalAfflictionFast(Slots.BloodPressure, "bloodpressure", 5f * dT);

                // Reduce Oxygen Low
                C.AddGlobalAfflictionFast(Slots.OxygenLow, "oxygenlow", -3f * dT);

                // If Cardiac Arrest is above 0 and below or equal to 0.5, clear it and apply Fibrillation
                float CardiacArrest = C.GetGlobalStrengthFast(Slots.CardiacArrest, "cardiacarrest");
                if (CardiacArrest > 0f && CardiacArrest <= 0.5f)
                {
                    C.SetGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 0f);
                    C.AddGlobalAfflictionFast(Slots.Fibrillation, "fibrillation", 20f);
                }
            })
            .Build()
            );

        // CPR Fracture Buff
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: Prevents Fractures from fall damage during CPR.
        // Originally done in XML.
        AfflictionsToAdd.Add(
            builder.New("cpr_fracturebuff")
            .SetStrengths(0, 2, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                C.AddGlobalAfflictionFast(Slots.CprFractureBuff, ID, -0.5f * dT);
            })
            .Build()
            );

        // Stasis Bag Overlay
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: Overlays the stasis bag sprite.
        // Applied via Stasis Bag item.
        AfflictionsToAdd.Add(
            builder.New("stasisbagoverlay")
            .SetStrengths(0, 2, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                Item? outer = HF.GetItemInOuterWear(C.Human);
                bool hasStasisBag = outer != null && outer.Prefab.Identifier == StasisBagId;
                C.SetGlobalAfflictionFast(Slots.StasisBagOverlay, ID, hasStasisBag ? 2f : 0f);
            })
            .Build()
            );

        // BodyBag Overlay
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: Overlays the body bag sprite.
        // Applied via Body Bag item.
        AfflictionsToAdd.Add(
            builder.New("bodybagoverlay")
            .SetStrengths(0, 2, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                Item? outer = HF.GetItemInOuterWear(C.Human);
                bool hasBodyBag = outer != null && outer.Prefab.Identifier == BodyBagId;
                C.SetGlobalAfflictionFast(Slots.BodyBagOverlay, ID, hasBodyBag ? 2f : 0f);
            })
            .Build()
            );

        // Stasis
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Effects: Enables Stasis stattype.
        // Applied via Stasis Bag item.
        AfflictionsToAdd.Add(
            builder.New("stasis")
            .SetStrengths(0, 3, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                C.AddGlobalAfflictionFast(Slots.Stasis, ID, -1f * dT);

                // Effects:
                // Unconsciousness
                C.SetSymptomTrueFast(Symptoms.Unconsciousness, "unconsciousness", 2);

                // Cardiac Arrest
                C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);

                // Respiratory Arrest
                C.AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);

                // Reduce Husk Infection if below 100
                if (C.HasGlobalAfflictionFast(Slots.HuskInfection, "huskinfection")
                    && C.GetGlobalStrengthFast(Slots.HuskInfection, "huskinfection") < 100f)
                {
                    C.AddGlobalAfflictionFast(Slots.HuskInfection, "huskinfection", -0.075f * dT);

                    // Additional reduction if no Husk Infection Resistance
                    if (!C.HasGlobalAfflictionFast(Slots.HuskInfectionResistance, "huskinfectionresistance")
                        || C.GetGlobalStrengthFast(Slots.HuskInfectionResistance, "huskinfectionresistance") <= 0f)
                    {
                        C.AddGlobalAfflictionFast(Slots.HuskInfection, "huskinfection", -0.075f * dT);
                    }
                }
            })
            .Build()
        );

        // Locked Hands
        // Constant; too complicated otherwise.
        // Type: Functionality
        // Effects: Prevent usage of the left/right arms when triggered.
        AfflictionsToAdd.Add(
            builder.New("lockedhands")
            .IsConst(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                Inventory inv = C.Human.Inventory;

                // Arm lock items
                Item? LeftHandItem = inv.GetItemAt(5);
                Item? LeftLockItem = LeftHandItem != null && LeftHandItem.Prefab.Identifier == ArmLockId ? LeftHandItem : null;

                Item? RightHandItem = inv.GetItemAt(6);
                Item? RightLockItem = RightHandItem != null && RightHandItem.Prefab.Identifier == ArmLockId ? RightHandItem : null;

                // Handcuffs Check (only indices 0..6 count as equipped/held)
                Item? Handcuffs = null;
                int maxSlot = Math.Min(6, inv.Capacity - 1);
                for (int i = 0; i <= maxSlot; i++)
                {
                    Item? item = inv.GetItemAt(i);
                    if (item != null && item.Prefab.Identifier == HandcuffsId)
                    {
                        Handcuffs = item;
                        break;
                    }
                }
                bool Handcuffed = Handcuffs != null;

                if (Handcuffed)
                {
                    // Drop non-handcuff items
                    if (LeftHandItem != null && LeftHandItem != Handcuffs && LeftLockItem == null)
                    {
                        LeftHandItem.Drop(C.Human);
                    }

                    if (RightHandItem != null && RightHandItem != Handcuffs && RightLockItem == null)
                    {
                        RightHandItem.Drop(C.Human);
                    }
                }

                bool LeftArmLocked = LeftLockItem != null && !Handcuffed;
                bool RightArmLocked = RightLockItem != null && !Handcuffed;
                bool lockLeftArm = C.GetBoolStatFast(BoolStat.LockLeftArm);
                bool lockRightArm = C.GetBoolStatFast(BoolStat.LockRightArm);

                if (LeftArmLocked && !lockLeftArm)
                {
                    HF.RemoveItem(LeftLockItem);
                }

                if (RightArmLocked && !lockRightArm)
                {
                    HF.RemoveItem(RightLockItem);
                }

                if (!LeftArmLocked && lockLeftArm)
                {
                    HF.ForceArmLock(C.Human, "LeftArm");
                }

                if (!RightArmLocked && lockRightArm)
                {
                    HF.ForceArmLock(C.Human, "RightArm");
                }

                bool locked = (lockLeftArm && lockRightArm) || Handcuffed;
                if (locked || C.HasAnyAfflictionInSnap(Slots.LockedHands))
                {
                    C.SetGlobalAfflictionFast(Slots.LockedHands, ID, locked ? 100f : 0f);
                }
            })
            .Build()
            );

        // Opioids in Blood
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Opioids
        // Effects: Hypoventilation.
        AfflictionsToAdd.Add(
            builder.New("afopioid")
            .SetStrengths(0,200,0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Decreases itself by 0.3/s or 0.6/2s; originally done in XML
                C.AddGlobalAfflictionFast(Slots.AfOpioid, ID, -0.3f * dT);

                // Effects:
                // Hypoventilation
                if (C.GetGlobalStrengthFast(Slots.AfOpioid, ID) > 1f)
                {
                    C.SetSymptomTrueFast(Symptoms.Hypoventilation, "hypoventilation", 2);
                }
            })
            .Build()
            );

        // Anaesthetic in Blood
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Propofol
        // Effects: Hypoventilation.
        AfflictionsToAdd.Add(
            builder.New("afanaesthetic")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Decreases itself by 0.3/s or 0.6/2s; originally done in XML
                C.AddGlobalAfflictionFast(Slots.AfAnaesthetic, ID, -0.3f * dT);

                // Effects:
                // Hypoventilation
                if (C.GetGlobalStrengthFast(Slots.AfAnaesthetic, ID) > 1f)
                {
                    C.SetSymptomTrueFast(Symptoms.Hypoventilation, "hypoventilation", 2);
                }
            })
            .Build()
            );

        // Safe Surgery (via Surgery Table)
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Surgery Table / Hospital Bed
        // Effects: Reduces / Prevents Traumatic Shock.
        AfflictionsToAdd.Add(
            builder.New("safesurgery")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                C.AddGlobalAfflictionFast(Slots.SafeSurgery, ID, -30f * dT);
            })
            .Build()
            );

        // Artificial Ventilation (via Surgery Table)
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Surgery Table / Hospital Bed
        // Effects: Reduces Oxygen Low
        AfflictionsToAdd.Add(
            builder.New("artificialventilation")
            .SetUpdateAction((C,ID,Limb, dT) =>
            {
                // Passive Decrease
                C.AddGlobalAfflictionFast(Slots.ArtificialVentilation, ID, -20f * dT);

                // Reduce Oxygen Low if lungs are present
                if (C.GetGlobalStrengthFast(Slots.LungRemoved, "lungremoved") <= 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.OxygenLow, "oxygenlow", -100f * dT);
                }
            })
            .Build()
            );

        // Chem Withdrawal
        AfflictionsToAdd.Add(
            builder.New("chemwithdrawal")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.ChemWithdrawal, ID);

                // Craving
                if (str > 20f)
                {
                    if (C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Craving, "craving", 2);
                    }

                    // Sweating
                    if (str > 30f)
                    {
                        C.SetSymptomTrue("sweating_nt", 2);

                        // Nausea
                        if (str > 40f)
                        {
                            C.SetSymptomTrueFast(Symptoms.Nausea, "nausea", 2);
                        }
                    }
                }
            })
            .Build()
            );

        // Opiate Withdrawal
        AfflictionsToAdd.Add(
            builder.New("opiatewithdrawal")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.OpiateWithdrawal, ID);

                // Craving
                if (str > 20f)
                {
                    if (C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Craving, "craving", 2);
                    }

                    // Sweating
                    if (str > 30f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Sweating, "sweating", 2);

                        // Nausea
                        if (str > 40f)
                        {
                            C.SetSymptomTrueFast(Symptoms.NauseaNt, "nausea_nt", 2);
                        }
                    }
                }
            })
            .Build()
            );

        // Alcohol Addiction
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Consuming alcohol.
        // Effects: Alcohol Withdrawal if not eternally drinking (XML).
        AfflictionsToAdd.Add(
            builder.New("alcoholaddiction")
            .Build()
            );

        // Alcohol Withdrawal
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Not consuming Alcohol with an addiction (applies via XML).
        // Effects: Craving, Sweating, Nausea, Fever, Vomiting, Headache, Confusion, Increased Heartrate, Seizure, Hypertension. 
        AfflictionsToAdd.Add(
            builder.New("alcoholwithdrawal")
            .SetUpdateAction((C,ID,Limb,dT) =>
            {
                // Effects:
                // Hypertension (in BloodPressure constant)
                // Increased Heartrate (in IncreasedHeartrate constant)

                float str = C.GetGlobalStrengthFast(Slots.AlcoholWithdrawal, ID);

                // Craving
                if (str > 20f)
                {
                    bool conscious = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;
                    if (conscious)
                    {
                        C.SetSymptomTrueFast(Symptoms.Craving, "craving", 2);
                    }

                    // Sweating
                    if (str > 30f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Sweating, "sweating", 2);

                        // Nausea
                        if (str > 40f)
                        {
                            C.SetSymptomTrueFast(Symptoms.NauseaNt, "nausea_nt", 2);

                            if (str > 50f)
                            {
                                // Headache
                                if (conscious)
                                {
                                    C.SetSymptomTrueFast(Symptoms.Headache, "headache", 2);
                                }

                                // Seizure
                                if (HF.Chance(str / 1000f))
                                {
                                    C.AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
                                }

                                // Vomiting
                                if (str > 60f)
                                {
                                    C.SetSymptomTrueFast(Symptoms.Vomiting, "vomiting", 2);

                                    // Confusion
                                    if (str > 80f && conscious)
                                    {
                                        C.SetSymptomTrueFast(Symptoms.Confusion, "confusion", 2);

                                        // Fever
                                        if (str > 90f)
                                        {
                                            C.SetSymptomTrueFast(Symptoms.Fever, "fever", 2);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            })
            .Build()
            );

        // On Fire!
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Being on fire too long.
        // Effects: Visibly on fire (XML), burns (XML).
        AfflictionsToAdd.Add(builder.New("onfire").SetStrengths(0, 1, 0).Build());

        // Screaming
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Fractures, Amputations, Dislocations.
        // Effects: Character screams (XML).
        AfflictionsToAdd.Add(builder.New("screaming").SetStrengths(0, 1, 0).Build());

        // Severe Pain
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Fractures, Amputations, Dislocations.
        // Effects: Character screams (XML), gets momentarily stunned (XML).
        AfflictionsToAdd.Add(builder.New("severepain").SetStrengths(0, 2, 0).Build());

        // Pain
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Damage.
        // Effects: Damage Sounds (XML), Slowdown (XML). Removes self via XML.
        AfflictionsToAdd.Add(builder.New("pain").SetStrengths(0, 2, 0).Build());

        // Shock Pain
        // Not constant; gets applied by other sources.
        // Type: Functionality
        // Caused By: Traumatic Shock.
        // Effects: Damage Sounds (XML), Slowdown (XML). Removes self via XML.
        AfflictionsToAdd.Add(builder.New("shockpain").SetStrengths(0,2,0).Build());

        // Analgesia
        // Not constant; gets applied by other sources.
        // Type: Functionality, Surgery, Buff
        // Caused By: Painkillers.
        // Effects: Damage resistance (XML), allows surgery, reduces Pain (XML), applies screen changes (XML). Removes self via XML.
        AfflictionsToAdd.Add(builder.New("analgesia").Build());

        // Anesthesia
        // Not constant; gets applied by other sources.
        // Type: Functionality, Surgery
        // Caused By: Propofol.
        // Effects: Applies Analgesia (XML) and has side effects. Increases and removes self via XML.
        AfflictionsToAdd.Add(
           builder.New("anesthesia")
           .SetUpdateAction((C, ID, Limb, dT) =>
           {
               // Technically speaking, the lower the update interval the mroe frequent side-effects are. side effects chance should scale with delta time -Cookie 

               // Apply random side-effects.
               if (!HF.Chance(0.06f)) return;

               double casecount = 7;
               double case_ = Random.Shared.NextDouble();

               if (case_ < 1 / casecount)
               {
                   C.SetSymptomTrueFast(Symptoms.VomitingBlood, "vomitingblood", (int)(5 + Random.Shared.NextDouble() * 10));
               }
               else if (case_ < 2 / casecount)
               {
                   if (C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                   {
                       C.SetSymptomTrueFast(Symptoms.BlurredVision, "blurredvision", (int)(5 + Random.Shared.NextDouble() * 10));
                   }
               }
               else if (case_ < 3 / casecount)
               {
                   if (C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                   {
                       C.SetSymptomTrueFast(Symptoms.Confusion, "confusion", (int)(5 + Random.Shared.NextDouble() * 10));
                   }
               }
               else if (case_ < 4 / casecount)
               {
                   C.SetSymptomTrueFast(Symptoms.Fever, "fever", (int)(5 + Random.Shared.NextDouble() * 10));
               }
               else if (case_ < 5 / casecount)
               {
                   C.AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
               }
               else if (case_ < 6 / casecount)
               {
                   HF.Fibrillate(C.Human, (float)(5 + Random.Shared.NextDouble() * 30));
               }
               else
               {
                   C.AddGlobalAfflictionFast(Slots.Psychosis, "psychosis", 10f);
               }
           })
           .Build()
           );

       // =============== Head =============== //

       // Stroke
       // Not constant; gets applied by other sources.
       // Type: Non-Limb Specific
       // Caused By: Hypertension.
       // Effects: Headache, Coma, Seizure, Neurotrauma.
       AfflictionsToAdd.Add(
            builder.New("stroke")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                // Passive Regeneration
                C.AddGlobalAfflictionFast(Slots.Stroke, ID, (1.0f / 20f) * C.GetFloatStatFast(FloatStat.ClottingRate) * -dT);

                float str = C.GetGlobalStrengthFast(Slots.Stroke, ID);

                // Effects:
                // Headache
                if (str > 1f && C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                {
                    C.SetSymptomTrueFast(Symptoms.Headache, "headache", 2);
                }

                // Coma & Seizure
                if (str > 1f && HF.Chance(0.05f))
                {
                    C.AddGlobalAfflictionFast(Slots.Coma, "coma", 14f);
                    C.AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
                }
            })
            .Build()
            );

        // Neurotrauma
        // Constant for Regeneration
        // Type: Non-Limb Specific, Organ Damage, Lethal
        // Caused By: Stroke, Liver Damage, Kidney Damage, Sepsis, Hypoxemia, Items, Traumatic Shock, Cyanide Poisoning, GSW (DMG).
        // Effects: Unconsciousness, Respiratory Arrest
         AfflictionsToAdd.Add(
            builder.New("neurotrauma")
            .IsConst(true)
            .SetStrengths(0, 200, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float FractureModifier = C.HasAnyAfflictionInSnap(Slots.FracturedSkull)
                    && C.HasLimbAfflictionFast(Slots.FracturedSkull, LimbType.Head, "fracturedskull", 1f)
                    ? 0f : 1f;

                float PassiveRegeneration = (
                    -0.1f * C.GetFloatStatFast(FloatStat.HealingRate) * FractureModifier
                    + C.GetGlobalStrengthFast(Slots.Hypoxemia, "hypoxemia") / 100f
                    + Math.Clamp(C.GetGlobalStrengthFast(Slots.Stroke, "stroke"), 0f, 20f) * 0.1f
                    + C.GetGlobalStrengthFast(Slots.Sepsis, "sepsis") / 100f * 0.4f
                    + C.GetGlobalStrengthFast(Slots.LiverDamage, "liverdamage") / 800f
                    + C.GetGlobalStrengthFast(Slots.KidneyDamage, "kidneydamage") / 1000f
                    + C.GetGlobalStrengthFast(Slots.TraumaticShock, "traumaticshock") / 100f
                ) * dT;

                if (PassiveRegeneration > 0f)
                {
                    PassiveRegeneration *= NTC.GetMultiplier(C, "neurotraumagain")
                        * NTConfig.Hot.NeurotraumaGain
                        * (1f - Math.Clamp(C.GetGlobalStrengthFast(Slots.AfMannitol, "afmannitol"), 0f, 0.5f));
                }
                else if (PassiveRegeneration < -0.04f * dT)
                {
                    PassiveRegeneration *= 2.5f;
                }

                float Strength = Math.Clamp(C.GetGlobalStrengthFast(Slots.Neurotrauma, ID) + PassiveRegeneration, 0f, 200f);

                if (Strength > 0f || C.HasAnyAfflictionInSnap(Slots.Neurotrauma))
                {
                    C.SetGlobalAfflictionFast(Slots.Neurotrauma, ID, Strength);
                }

                // Effects:
                // Unconsciousness & Respiratory Arrest
                if (Strength > 100f)
                {
                    C.SetSymptomTrueFast(Symptoms.Unconsciousness, "unconsciousness", 2);

                    if (HF.Chance(0.05f))
                    {
                        C.AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);
                    }
                }
            })
            .Build()
            );

        // Seizure
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Stroke, Acidosis, Alkalosis, Withdrawal, Opiate Overdose, Anesthesia, Radiation Sickness
        // Effects: Unconsciousness, Spasms
        AfflictionsToAdd.Add(
            builder.New("seizure")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Regeneration:
                C.AddGlobalAfflictionFast(Slots.Seizure, ID, -1f * dT);

                // Effects:
                // Spasms
                if (C.GetGlobalStrengthFast(Slots.Seizure, ID) > 0.1f)
                {
                    C.SetSymptomTrueFast(Symptoms.Unconsciousness, "unconsciousness", 2);

                    List<LimbType> limbs = HF.LimbsToCheck;
                    for (int i = 0; i < limbs.Count; i++)
                    {
                        if (HF.Chance(0.5f))
                        {
                            C.AddLimbAfflictionFast(Slots.Spasm, "spasm", limbs[i], 10f);
                        }
                    }
                }
            })
            .Build()
            );

        // Coma
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Stroke, Cardiac Arrest, High Acidosis, Morbusine Poisoning, Naloxone fail.
        // Effects: Cardiac Arrest, Unconsciousness.
        AfflictionsToAdd.Add(
            builder.New("coma")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                // Passive Regeneration
                if (C.GetGlobalStrengthFast(Slots.Acidosis, "acidosis") < 20f
                    && C.GetGlobalStrengthFast(Slots.Alkalosis, "alkalosis") < 20f
                    && C.GetGlobalStrengthFast(Slots.HeartDamage, "heartdamage") < 30f
                    && C.GetGlobalStrengthFast(Slots.LungDamage, "lungdamage") < 40f
                    && C.GetFloatStatFast(FloatStat.AvailableOxygen) > 60f)
                {
                    C.AddGlobalAfflictionFast(Slots.Coma, ID, -0.5f * dT);
                }
                else
                {
                    C.AddGlobalAfflictionFast(Slots.Coma, ID, -0.2f * dT);
                }

                // Effects:

                float str = C.GetGlobalStrengthFast(Slots.Coma, ID);

                // Unconsciousness
                if (str > 15f)
                {
                    C.SetSymptomTrueFast(Symptoms.Unconsciousness, "unconsciousness", 2);

                    // Cardiac Arrest
                    if (str > 40f && HF.Chance(0.03f))
                    {
                        C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
                    }
                }
            })
            .Build()
            );

        // Spinal Cord Injury
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Unstable Neck Fractures.
        // Effects: Paralysis (XML), Analgesia (XML).
        AfflictionsToAdd.Add(
            builder.New("spinalcordinjury")
            .Build()
            );

        // Carotid Arterial Cut
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Damage.
        // Effects: Blood Loss (XML), Internal Bleeding (XML). Increases self via XML.
        AfflictionsToAdd.Add(
            builder.New("carotidarterialcut")
            .Build()
            );

        // =============== Item Derived =============== //

        // Adrenaline in Blood
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Adrenaline item.
        // Effects: Melee Damage increased (XML), Analgesia (XML).
        AfflictionsToAdd.Add(
            builder.New("afadrenaline")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive decrease
                C.AddGlobalAfflictionFast(Slots.AfAdrenaline, ID, -1f * dT);

                float str = C.GetGlobalStrengthFast(Slots.AfAdrenaline, ID);

                // Effects:
                // Hyperventilation
                if (str > 1f)
                {
                    C.SetSymptomTrueFast(Symptoms.Hyperventilation, "hyperventilation", 2);
                }
            })
            .Build()
            );

        // Needle in Chest
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Needle item.
        // Effects: Reduced Pneumothorax / Cardiac Tamponade.
        AfflictionsToAdd.Add(
            builder.New("needlec")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                C.AddGlobalAfflictionFast(Slots.NeedleC, ID, -0.15f * dT);
            })
            .Build()
            );

        // Saline in Blood
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Saline item.
        // Effects: Increased Acidosis, Blood Pressure.
        AfflictionsToAdd.Add(
            builder.New("afsaline")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                C.AddGlobalAfflictionFast(Slots.AfSaline, ID, -0.25f * dT);
                C.AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", 0.1f * dT);
            })
            .Build()
            );

        // Ringers Solution in Blood
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Ringer's Solution item.
        // Effects: Increased Alkalosis, Blood Pressure.
        AfflictionsToAdd.Add(
            builder.New("afringerssolution")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Originally had a maxstrength of 100, and reduced by 0.25 per second in XML.
                // Adjusted, that became 0.5 per 2 seconds.
                C.AddGlobalAfflictionFast(Slots.AfRingersSolution, ID, -0.25f * dT);

                // Effects:
                // Alkalosis
                C.AddGlobalAfflictionFast(Slots.Alkalosis, "alkalosis", 0.1f * dT);

                // Blood Pressure (in BloodPressure constant)
            })
            .Build()
            );


        // Mannitol in Blood
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Mannitol Item.
        // Effects: Reduce Neurotrauma.
        AfflictionsToAdd.Add(
            builder.New("afmannitol")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Originally had a maxstrength of 100, and reduced by 0.5 per second in XML.
                // Adjusted, that became 1 per 2 seconds.
                C.AddGlobalAfflictionFast(Slots.AfMannitol, ID, -0.5f * dT);

                // Effects:
                // Reduce Neurotrauma if Blood Pressure and Hypoxemia conditions are met.
                if (C.GetGlobalStrengthFast(Slots.BloodPressure, "bloodpressure") >= 70f
                    && C.GetGlobalStrengthFast(Slots.Hypoxemia, "hypoxemia") <= 30f)
                {
                    C.AddGlobalAfflictionFast(Slots.Neurotrauma, "neurotrauma", -2f * dT);
                }
            })
            .Build()
            );


        // Immunosuppressants in Blood
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Azathioprine Item.
        // Effects: Reduce Immunity.
        AfflictionsToAdd.Add(
            builder.New("afimmunosuppressant")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Originally had a maxstrength of 100, and reduced by 0.25 per second in XML.
                // Adjusted, that became 0.5 per 2 seconds.
                C.AddGlobalAfflictionFast(Slots.AfImmunosuppressant, ID, -0.25f * dT);

                // Effects:
                // Reduce Immunity
                if (C.GetGlobalStrengthFast(Slots.Immunity, "immunity") > 8.5f)
                {
                    C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -4f * dT);
                }
            })
            .Build()
            );

        // Pressure-increasing drugs in Blood
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Nitroglycerin, Sodium Nitroprusside Items.
        // Effects: Increase target Blood Pressure.
        AfflictionsToAdd.Add(
            builder.New("afpressuredrug")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Originally had a maxstrength of 100, and reduced by 0.25 per second in XML.
                // Adjusted, that became 0.5 per 2 seconds.
                C.AddGlobalAfflictionFast(Slots.AfPressureDrug, ID, -0.25f * dT);

                // Effects:
                // Blood Pressure (in BloodPressure constant)
            })
            .Build()
            );

        // Thiamine in Blood
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Thiamine Item.
        // Effects: Increase specific organ damage healing.
        AfflictionsToAdd.Add(
            builder.New("afthiamine")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Originally had a maxstrength of 100, and reduced by 0.25 per second in XML.
                // Adjusted, that became 0.5 per 2 seconds.
                C.AddGlobalAfflictionFast(Slots.AfThiamine, ID, -0.25f * dT);

                // Effects:
                // Additional Healing (in HF.NewOrganDamage)
            })
            .Build()
            );

        // Streptokinase in Blood
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Streptokinase Item.
        // Effects: Increase stroke chance, cure Heart Attack / Hemotransfusion shock.
        AfflictionsToAdd.Add(
            builder.New("afstreptokinase")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Originally had a maxstrength of 100, and reduced by 0.25 per second in XML.
                // Adjusted, that became 0.5 per 2 seconds.
                C.AddGlobalAfflictionFast(Slots.AfStreptokinase, ID, -0.25f * dT);

                // Effects:
                // Cures Heart Attack / HemoTransShock in ItemFunctions
                // Hypertension Stroke (in BloodPressure constant)
            })
            .Build()
            );

        // Antibiotics in Blood
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Item Derived
        // Caused By: Broad-Spectrum Antibiotics Item.
        // Effects: Decreases Sepsis, extra Organ Damage, decreased Husk Infection.
        AfflictionsToAdd.Add(
            builder.New("afantibiotics")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Originally had a maxstrength of 100, and reduced by 0.25 per second in XML.
                // Adjusted, that became 0.5 per 2 seconds.
                C.AddGlobalAfflictionFast(Slots.AfAntibiotics, ID, -0.5f * dT);

                // Effects:
                // Specific Organ Damage
                C.AddGlobalAfflictionFast(Slots.OrganDamage, "organdamage", 0.2f * dT);
                C.AddGlobalAfflictionFast(Slots.KidneyDamage, "kidneydamage", 0.175f * dT);
                C.AddGlobalAfflictionFast(Slots.LiverDamage, "liverdamage", 0.175f * dT);
                C.AddGlobalAfflictionFast(Slots.HeartDamage, "heartdamage", 0.1f * dT);
                C.AddGlobalAfflictionFast(Slots.LungDamage, "lungdamage", 0.1f * dT);

                // Reduce Husk Infection
                if (C.HasGlobalAfflictionFast(Slots.HuskInfection, "huskinfection")
                    && C.GetGlobalStrengthFast(Slots.HuskInfection, "huskinfection") < 75f)
                {
                    C.AddGlobalAfflictionFast(Slots.HuskInfection, "huskinfection", -0.5f * dT);
                }

                // Sepsis
                if (C.GetGlobalStrengthFast(Slots.Sepsis, "sepsis") > 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", -1f * dT);
                }
            })
            .Build()
            );

        // =============== Surgical =============== //
        // Cavity Cleaning
        // Not constant; gets applied by other sources
        // Type: Surgery, Non-Limb Specific
        // Caused By: Antiseptic Sprayer + Saline
        // Effects: Cures Infected Cavity
        AfflictionsToAdd.Add(
            builder.New("caviclean")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Once it hits 100, remove itself and infected cavity.
                if (C.GetGlobalStrengthFast(Slots.CaviClean, ID) == 100f)
                {
                    C.SetGlobalAfflictionFast(Slots.CaviClean, ID, 0f);
                    C.SetGlobalAfflictionFast(Slots.InfectedCavity, "infectedcavity", 0f);
                }
            })
            .Build()
            );


        // Traumatic Shock
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific, Lethal
        // Caused By: Unsafe Surgery
        // Effects: Hypotension, Cardiac Arrest, Respiratory Arrest, Neurotrauma, Psychosis, Pain.
        AfflictionsToAdd.Add(
            builder.New("traumaticshock")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Removes on TShockTimeout
                if (C.GetGlobalStrengthFast(Slots.TShockTimeout, "tshocktimeout") > 0f)
                {
                    C.SetGlobalAfflictionFast(Slots.TraumaticShock, ID, 0f);
                    return;
                }

                // Passive Decrease
                bool IsSedated = C.GetBoolStatFast(BoolStat.Sedated);
                bool IsSafeSurgery = C.GetGlobalStrengthFast(Slots.SafeSurgery, "safesurgery") > 0f;
                bool IsAnesthesized = C.GetGlobalStrengthFast(Slots.Anesthesia, "anesthesia") > 15f;

                bool ShouldReduce = (IsSedated && IsSafeSurgery || IsAnesthesized);

                C.AddGlobalAfflictionFast(Slots.TraumaticShock, ID, (0.5f + HF.BoolToNum(ShouldReduce, 1.5f)) * -dT);

                float str = C.GetGlobalStrengthFast(Slots.TraumaticShock, ID);

                // Effects:
                // Pain & Psychosis
                if (str > 5f)
                {
                    if (C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") < 0.1f)
                    {
                        C.AddGlobalAfflictionFast(Slots.ShockPain, "shockpain", 10f * dT);
                        C.AddGlobalAfflictionFast(Slots.Psychosis, "psychosis", str / 100f * dT);
                    }

                    // Respiratory Arrest
                    if (str > 30f && HF.Chance(0.2f))
                    {
                        C.AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);
                    }

                    // Cardiac Arrest
                    if (str > 40f && HF.Chance(0.1f))
                    {
                        C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
                    }
                }
            })
            .Build()
            );

        // Ballooned Aorta
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Endovascular Balloon item.
        // Effects: Gangrene in extremities (XML), Organ Damage, Specific Organ Damage, Reduced Bleeding in extremities (XML).
        AfflictionsToAdd.Add(
            builder.New("balloonedaorta")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Effects:
                // Vanilla Organ Damage
                C.AddGlobalAfflictionFast(Slots.OrganDamage, "organdamage", 0.5f * dT);

                // Specific Organ Damage
                C.AddGlobalAfflictionFast(Slots.LiverDamage, "liverdamage", 0.5f * dT);
                C.AddGlobalAfflictionFast(Slots.KidneyDamage, "kidneydamage", 0.5f * dT);
            })
            .Build()
            );

        // =============== Torso =============== //
        // Aortic Rupture
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Damage.
        // Effects: Blood Loss (XML), Internal Bleeding (XML), Chest Pain, Abdominal Pain, Unconsciousness.
        AfflictionsToAdd.Add(
            builder.New("aorticrupture")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.AorticRupture, ID);

                if (str > 0f)
                {
                    bool conscious = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;

                    // Unconsciousness
                    C.SetSymptomTrueFast(Symptoms.Unconsciousness, "unconsciousness", 2);

                    // Chest Pain & Abdominal Pain
                    if (conscious && !C.GetBoolStatFast(BoolStat.Sedated))
                    {
                        C.SetSymptomTrueFast(Symptoms.ChestPain, "chestpain", 2);
                        C.SetSymptomTrueFast(Symptoms.AbdominalPain, "abdominalpain", 2);
                    }
                }
            })
            .Build()
            );

        // Internal Bleeding
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Damage.
        // Effects: Blood Loss (XML), Internal Bleeding (XML), Chest Pain, Abdominal Pain, Unconsciousness.
        AfflictionsToAdd.Add(
            builder.New("internalbleeding")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                // Passive Regeneration
                C.AddGlobalAfflictionFast(Slots.InternalBleeding, ID, -dT * 0.02f * C.GetFloatStatFast(FloatStat.ClottingRate));

                float str = C.GetGlobalStrengthFast(Slots.InternalBleeding, ID);

                // Effects:
                // Blood Loss
                if (str > 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.Bloodloss, "bloodloss", str * (1f / 40f) * dT);

                    // Vomiting Blood
                    if (str > 50f)
                    {
                        C.SetSymptomTrueFast(Symptoms.VomitingBlood, "vomitingblood", 2);
                    }
                }
            })
            .Build()
            );

        // =============== Bones =============== //

        // Bone Damage
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Kidney Damage, Radiation Sickness, Sepsis, Hypoxemia.
        // Effects: Bone Death, Fractures.
        // Fractures
        AfflictionsToAdd.Add(
            builder.New("bonedamage")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float str = C.GetGlobalStrengthFast(Slots.BoneDamage, ID);

                if (!(str > 0f)) return;

                // Passive Regeneration
                C.SetGlobalAfflictionFast(Slots.BoneDamage, ID, HF.OrganDamageCalc(C, str, dT));

                // Bone Regeneration
                float boneGrowthCount = C.GetFloatStatFast(FloatStat.BonegrowthCount);
                if (str < 90f)
                {
                    if (boneGrowthCount != 0f)
                    {
                        C.AddGlobalAfflictionFast(Slots.BoneDamage, ID, -boneGrowthCount * 0.3f * dT);
                    }
                }
                else if (boneGrowthCount >= 6f)
                {
                    C.AddGlobalAfflictionFast(Slots.BoneDamage, ID, -2f * dT);
                }

                if (str <= 90f) return;

                // Fractures
                List<LimbType> limbs = HF.LimbsToCheck;
                for (int i = 0; i < limbs.Count; i++)
                {
                    if (HF.Chance(0.01f))
                    {
                        HF.BreakLimb(C.Human, limbs[i]);
                    }
                }
            })
            .Build()
            );

        // =============== MUST RUN AFTER EVERYTHING ELSE =============== //
        // Probably needs even special treatment than this.

        // Slowdown 
        // Constant; too complicated otherwise.
        // Type: Functionality
        // Effects: Decreases character by a percentage proportional to the affliction strength.

        // TODO: move it to post update

        AfflictionsToAdd.Add(
            builder.New("slowdown")
            .IsConst(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float slowdown = C.GetFloatStatFast(FloatStat.Slowdown);
                if (slowdown > 0f || C.HasAnyAfflictionInSnap(Slots.Slowdown))
                {
                    C.SetGlobalAfflictionFast(Slots.Slowdown, ID, slowdown);
                }
            })
            .Build()
            );

        // Stun 
        // Constant; too complicated otherwise.
        // Type: Functionality
        // Effects: Used to stun the character.
        AfflictionsToAdd.Add(
            builder.New("stun")
            .SetStrengths(0, 30, 0)
            .IsConst(true)
            .SetUpdateAction((C,ID,Limb,dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.SpinalCordInjury, "spinalcordinjury") > 0f
                   || C.GetGlobalStrengthFast(Slots.Anesthesia, "anesthesia") > 15f
                   || C.HasSymptomFast(Symptoms.Unconsciousness, "unconsciousness"))
                {
                    float val = Math.Max(5f, C.GetGlobalStrengthFast(Slots.Stun, ID));

                    C.SetGlobalAfflictionFast(Slots.Stun, ID, val);
                    C.Human.Stun = val;
                }
                else
                {
                    // C.AddAffliction(ID, -2.5f * dT);
                    // C.SetAffliction(ID, 0);
                }
            })
            .Build()
            );

        // Stun 
        // Constant; too complicated otherwise.
        // Type: Functionality
        // Effects: Used to stun the character.
        AfflictionsToAdd.Add(
            builder.New("combatstimulant")
            .Build());

        // Surgical Incision
        // Not constant; gets applied by other sources.
        // Type: Limb Specific, Surgical
        // Caused By: Scalpel.
        // Effects: Blood Loss, Traumatic Shock, increases self in XML.
        AfflictionsToAdd.Add(
            builder.New("surgeryincision")
            .IsLimbSpecific(true)
            .Build());

        // Clamped Bleeding
        // Not constant; gets applied by other sources.
        // Type: Limb Specific, Surgical
        // Caused By: Hemostat.
        // Effects: Prevents Surgery Incision Blood Loss (Scalpel XML).
        AfflictionsToAdd.Add(
            builder.New("clampedbleeding")
            .IsLimbSpecific(true)
            .Build());

        // Drilled Bones
        // Not constant; gets applied by other sources.
        // Type: Limb Specific, Surgical
        // Caused By: Surgical Drill.
        // Effects: Applies Traumatic Shock (XML).
        AfflictionsToAdd.Add(
            builder.New("drilledbones")
            .IsLimbSpecific(true)
            .Build());

        // Retracted Skin
        // Not constant; gets applied by other sources.
        // Type: Limb Specific, Surgical
        // Caused By: Skin Retractors.
        // Effects: Applies Traumatic Shock (XML).
        AfflictionsToAdd.Add(
            builder.New("retractedskin")
            .IsLimbSpecific(true)
            .Build());

        // Sutured Incision
        // Not constant; gets applied by other sources.
        // Type: Limb Specific, Surgical
        // Caused By: Stitching a Surgical Incision.
        // Effects: None.
        AfflictionsToAdd.Add(
            builder.New("suturedi")
            .IsLimbSpecific(true)
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Originally had a maxstrength of 100, and reduced by 1 per second in XML.
                // Adjusted, that became 0.44 per 2 seconds.
                // math ain't mathing -cookie
                C.AddLimbAfflictionFast(Slots.SuturedI, ID, Limb, -1f * dT);
            })
            .Build()
            );

        // Sutured Wound
        // Not constant; gets applied by other sources.
        // Type: Limb Specific, Surgical
        // Caused By: Stitching an Open Wound.
        // Effects: Vitality damage proportional to affliction strength.
        AfflictionsToAdd.Add(
            builder.New("suturedw")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Decrease
                // Originally had a maxstrength of 100, and reduced by 1 per second in XML.
                // Adjusted, that became 0.44 per 2 seconds.
                // math ain't mathing -cookie
                C.AddLimbAfflictionFast(Slots.SuturedW, ID, Limb, -0.3f * dT);
            })
            .Build()
            );

        // Sawed Bones
        // Not constant; gets applied by other sources.
        // Type: Limb Specific, Surgical
        // Caused By: Surgical Saw.
        // Effects: Applies Traumatic Shock (XML).
        AfflictionsToAdd.Add(
            builder.New("sawedbones")
            .IsLimbSpecific(true)
            .Build());

        // Bleeding
        // Not constant; gets applied by other sources.
        // Type: Limb Specific, Basegame Override
        // Caused By: Damage, failed skill checks.
        // Effects: Blood Loss (Hardcoded?)
        AfflictionsToAdd.Add(
            builder.New("bleeding")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.Bleeding, Limb, ID);

                if (!(str > 0f)) return;

                if (!C.HasAnyAfflictionInSnap(Slots.Tourniqueted)
                    || !C.HasLimbAfflictionFast(Slots.Tourniqueted, Limb, "tourniqueted"))
                {
                    // Vanilla formula
                    C.AddGlobalAfflictionFast(Slots.Bloodloss, "bloodloss", str * (1f - C.GetResistanceFast(Slots.Bloodloss, "bloodloss", Limb)) / 60f * dT);
                }

                // Passive Regeneration
                float bandaged = C.HasAnyAfflictionInSnap(Slots.Bandaged) ? C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged") : 0f;
                float dirty = C.HasAnyAfflictionInSnap(Slots.BandagedDirty) ? C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty") : 0f;
                C.AddLimbAfflictionFast(Slots.Bleeding, ID, Limb, -(C.GetFloatStatFast(FloatStat.ClottingRate) * 0.1f
                    + Math.Clamp(bandaged, 0f, 1f) * 0.5f
                    + Math.Clamp(dirty, 0f, 1f) * 0.25f
                ) * dT);
            })
            .Build()
            );

        // Stimulated Bone Growth
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Damage, failed skill checks.
        // Effects: Decreases bone damage.
        AfflictionsToAdd.Add(
            builder.New("stimulatedbonegrowth")
            .SetPriority(AfflictionPriority.MEDIUM)
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.StimulatedBoneGrowth, Limb, ID);

                if (!(str > 0f)) return;

                C.AddLimbAfflictionFast(Slots.StimulatedBoneGrowth, ID, Limb, -0.5f * dT);
            })
            .Build()
            );

        // Arm + Leg Fractures
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Damage, failed skill checks.
        // Effects: Pain, lost ability of limb, Internal Damage.
        AfflictionsToAdd.Add(
           builder.New("fracturedextremity")
           .IsLimbSpecific(true)
           .SetUpdateAction((C, ID, Limb, dT) =>
           {
               float str = C.GetLimbStrengthFast(Slots.FracturedExtremity, Limb, ID);

               if (!(str > 0f)) return;

               bool HasCast = C.HasAnyAfflictionInSnap(Slots.PlasterCast)
                   && C.HasLimbAfflictionFast(Slots.PlasterCast, Limb, "plastercast");
               bool HasBandage = (C.HasAnyAfflictionInSnap(Slots.Bandaged) && C.HasLimbAfflictionFast(Slots.Bandaged, Limb, "bandaged"))
                   || (C.HasAnyAfflictionInSnap(Slots.BandagedDirty) && C.HasLimbAfflictionFast(Slots.BandagedDirty, Limb, "bandageddirty"));

               // Arms: halt progression between 90-100 if bandaged
               if (Limb == LimbType.LeftArm || Limb == LimbType.RightArm)
               {
                   if (str > 90f && str < 100f && HasBandage)
                   {
                       return;
                   }
               }

               // Passive Increase if no cast
               if (!HasCast)
               {
                   C.AddLimbAfflictionFast(Slots.FracturedExtremity, ID, Limb, 2f * dT);
               }

               // Legs: adrenaline causes Bleeding if moving consciously while injured!
               if (!HasCast && (Limb == LimbType.LeftLeg || Limb == LimbType.RightLeg))
               {
                   if (C.HasGlobalAfflictionFast(Slots.AfAdrenaline, "afadrenaline", 1f)
                       && !C.Human.IsRagdolled
                       && !C.Human.IsIncapacitated
                       && C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                       && C.GetGlobalStrengthFast(Slots.Paralysis, "paralysis") <= 0f
                       && C.Human.AnimController.TargetMovement.LengthSquared() > 0.01f)
                   {
                       C.AddLimbAfflictionFast(Slots.Bleeding, "bleeding", Limb, 5f);
                   }
               }

               // Internal Damage if no cast
               if (!HasCast && !C.GetBoolStatFast(BoolStat.Sedated) && (HF.LimbIsExtremity(Limb) || !HasBandage))
               {
                   C.SetSymptomTrueFast(Symptoms.IntensePain, "intensepain", 2, Limb);
                   C.AddLimbAfflictionFast(Slots.InternalDamage, "internaldamage", Limb, 0.1f * dT);
               }
           })
           .Build()
           );

        // Arm + Leg Dislocation
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Damage, failed skill checks.
        // Effects: Pain (XML), lost ability of limb, Internal Damage.
        AfflictionsToAdd.Add(
           builder.New("dislocation")
           .IsLimbSpecific(true)
           .SetUpdateAction((C, ID, Limb, dT) =>
           {
               float str = C.GetLimbStrengthFast(Slots.Dislocation, Limb, ID);

               if (!(str > 0f)) return;

               // If painlessness is present, don't cause problems
               if (C.GetBoolStatFast(BoolStat.Sedated)) return;

               if ((!C.HasAnyAfflictionInSnap(Slots.PlasterCast) || C.GetLimbStrengthFast(Slots.PlasterCast, Limb, "plastercast") <= 0f)
                   && (!C.HasAnyAfflictionInSnap(Slots.Bandaged) || C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged") <= 0f)
                   && (!C.HasAnyAfflictionInSnap(Slots.BandagedDirty) || C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty") <= 0f))
               {
                   C.AddLimbAfflictionFast(Slots.InternalDamage, "internaldamage", Limb, 0.1f * dT);
                   if (Limb == LimbType.LeftLeg || Limb == LimbType.RightLeg)
                   {
                       C.SetFloatStatFast(FloatStat.SpeedMultiplier, C.GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.8f); // slow the character down.
                   }

                   C.SetSymptomTrueFast(Symptoms.IntensePain, "intensepain", 2, Limb);
               }
           })
           .Build()
           );

       // Tourniquet around Extremity
       // Not constant; gets applied by other sources.
       // Type: Limb Specific
       // Caused By: Tourniquet item.
       // Effects: Reduces Bleeding (XML), Gangrene.
       AfflictionsToAdd.Add(
            builder.New("tourniqueted")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.Tourniqueted, Limb, ID);

                if (!(str > 0f)) return;

                if (HF.Chance(0.1f))
                {
                    C.AddLimbAfflictionFast(Slots.Gangrene, "gangrene", Limb, 0.5f * NTConfig.Hot.GangreneSpeed * dT);
                }
            })
            .Build()
            );

        // Plaster Cast
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Gypsum item.
        // Effects: Heals fractures, slows character.
        AfflictionsToAdd.Add(
            builder.New("plastercast")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.PlasterCast, Limb, ID);

                if (!(str > 0f)) return;

                // Effects:
                // Leg slowdown
                if (Limb == LimbType.LeftLeg || Limb == LimbType.RightLeg)
                {
                    C.SetFloatStatFast(FloatStat.SpeedMultiplier, C.GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.8f);
                }

                // Heal Fracture
                LimbType normLimb = NTPerfCache.NormalizeLimbTypeFast(Limb);
                float healDelta = -(100.0f / 300.0f) * dT;
                if (normLimb == LimbType.Head)
                {
                    C.AddLimbAfflictionFast(Slots.FracturedSkull, "fracturedskull", normLimb, healDelta, C.Human);
                }
                else if (normLimb == LimbType.Torso)
                {
                    C.AddLimbAfflictionFast(Slots.FracturedRibs, "fracturedribs", normLimb, healDelta, C.Human);
                }
                else
                {
                    C.AddLimbAfflictionFast(Slots.FracturedExtremity, "fracturedextremity", normLimb, healDelta, C.Human);
                }
            })
            .Build()
            );

        // Arterial Cut on Extremity
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Damage.
        // Effects: Blood Loss (XML).
        AfflictionsToAdd.Add(
            builder.New("arterialcut")
            .Build()
            );

        // Gangrene
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Tourniquets, Sepsis, Aortic Balloon (XML).
        // Effects: Blood Loss (XML).
        AfflictionsToAdd.Add(
            builder.New("gangrene")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.Gangrene, Limb, ID);

                if (!(str > 0f)) return;

                // Limb must be an extremity
                if (!HF.LimbIsExtremity(Limb)) return;

                if (HF.LimbIsAmputated(C.Human, Limb))
                {
                    C.SetLimbAfflictionFast(Slots.Gangrene, ID, Limb, 0f);
                    return;
                }

                if (HF.Chance(str < 15f ? 0f : str / 1000f))
                {
                    C.AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", dT * NTConfig.Hot.SepsisRate);
                }

                // Passive Regeneration below 15
                if (str < 15f)
                {
                    C.AddLimbAfflictionFast(Slots.Gangrene, ID, Limb, -0.01f * C.GetFloatStatFast(FloatStat.HealingRate) * dT);
                }
            })
            .Build()
            );

        // Bandage applied to Limb
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Bandage items.
        // Effects: Reduces bleeding, heals wounds, reduces infection.
        AfflictionsToAdd.Add(
            builder.New("bandaged")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.Bandaged, Limb, ID);

                if (!(str > 0f)) return;

                float WoundDamage =
                    (C.HasAnyAfflictionInSnap(Slots.Burn) ? C.GetLimbStrengthFast(Slots.Burn, Limb, "burn") : 0f)
                    + (C.HasAnyAfflictionInSnap(Slots.Lacerations) ? C.GetLimbStrengthFast(Slots.Lacerations, Limb, "lacerations") : 0f)
                    + (C.HasAnyAfflictionInSnap(Slots.GunshotWound) ? C.GetLimbStrengthFast(Slots.GunshotWound, Limb, "gunshotwound") : 0f)
                    + (C.HasAnyAfflictionInSnap(Slots.BiteWounds) ? C.GetLimbStrengthFast(Slots.BiteWounds, Limb, "bitewounds") : 0f)
                    + (C.HasAnyAfflictionInSnap(Slots.ExplosionDamage) ? C.GetLimbStrengthFast(Slots.ExplosionDamage, Limb, "explosiondamage") : 0f);

                float bleeding = C.HasAnyAfflictionInSnap(Slots.Bleeding) ? C.GetLimbStrengthFast(Slots.Bleeding, Limb, "bleeding") : 0f;
                float BandageDirtifySpeed = 0.1f
                    + Math.Clamp(WoundDamage / 100f, 0f, 0.4f)
                    + bleeding / 20f;

                // Dirtify bandage over time
                C.AddLimbAfflictionFast(Slots.Bandaged, ID, Limb, -BandageDirtifySpeed * dT);

                float DirtyBandageStrength = C.HasAnyAfflictionInSnap(Slots.BandagedDirty)
                    ? C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty")
                    : 0f;

                // Transition to dirty bandage
                if (str <= 0.5f)
                {
                    C.SetLimbAfflictionFast(Slots.BandagedDirty, "bandageddirty", Limb, Math.Max(DirtyBandageStrength, 1f));
                    C.SetLimbAfflictionFast(Slots.Bandaged, ID, Limb, 0f);
                }

                if (DirtyBandageStrength > 0f)
                {
                    C.AddLimbAfflictionFast(Slots.BandagedDirty, "bandageddirty", Limb, BandageDirtifySpeed * dT);
                }

                // Effects:
                // Slowdown
                C.SetFloatStatFast(FloatStat.SpeedMultiplier, C.GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.9f);
            })
            .Build()
            );

        // Dirty Bandage around Limb
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Dirtyfication.
        // Effects: Reduces bleeding, heals wounds, causes infection.
        AfflictionsToAdd.Add(
            builder.New("bandageddirty")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, ID);

                if (!(str > 0f)) return;

                if (C.HasAnyAfflictionInSnap(Slots.Bandaged) && C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged") > 0f)
                {
                    C.SetLimbAfflictionFast(Slots.Bandaged, "bandaged", Limb, 0f);
                }

                float WoundDamage =
                    (C.HasAnyAfflictionInSnap(Slots.Burn) ? C.GetLimbStrengthFast(Slots.Burn, Limb, "burn") : 0f)
                    + (C.HasAnyAfflictionInSnap(Slots.Lacerations) ? C.GetLimbStrengthFast(Slots.Lacerations, Limb, "lacerations") : 0f)
                    + (C.HasAnyAfflictionInSnap(Slots.GunshotWound) ? C.GetLimbStrengthFast(Slots.GunshotWound, Limb, "gunshotwound") : 0f)
                    + (C.HasAnyAfflictionInSnap(Slots.BiteWounds) ? C.GetLimbStrengthFast(Slots.BiteWounds, Limb, "bitewounds") : 0f)
                    + (C.HasAnyAfflictionInSnap(Slots.ExplosionDamage) ? C.GetLimbStrengthFast(Slots.ExplosionDamage, Limb, "explosiondamage") : 0f);

                float bleeding = C.HasAnyAfflictionInSnap(Slots.Bleeding) ? C.GetLimbStrengthFast(Slots.Bleeding, Limb, "bleeding") : 0f;
                float BandageDirtifySpeed = 0.1f
                    + Math.Clamp(WoundDamage / 100f, 0f, 0.4f)
                    + bleeding / 20f;

                C.AddLimbAfflictionFast(Slots.BandagedDirty, ID, Limb, BandageDirtifySpeed * dT);

                // Effects:
                // Slowdown
                C.SetFloatStatFast(FloatStat.SpeedMultiplier, C.GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.9f);
            })
            .Build()
            );

        // Gel Coolant Pack applied to Limb
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Gel Coolant Pack.
        // Effects: Amplifies healing, slows character.
        AfflictionsToAdd.Add(
            builder.New("iced")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.Iced, Limb, ID);

                if (!(str > 0f)) return;

                // Passive Decrease
                C.AddLimbAfflictionFast(Slots.Iced, ID, Limb, -1.7f * dT);

                // Effects:
                // Slowdown (5% per limb)
                C.SetFloatStatFast(FloatStat.SpeedMultiplier, C.GetFloatStatFast(FloatStat.SpeedMultiplier) * 0.95f);
                
                // Effects:
                // Reduce Internal Bleeding if on Torso
                if (Limb == LimbType.Torso)
                {
                    C.AddGlobalAfflictionFast(Slots.InternalBleeding, "internalbleeding", -0.2f * dT);
                }

                // Heal Blunt Force Trauma
                if (C.HasAnyAfflictionInSnap(Slots.BluntTrauma))
                {
                    C.AddLimbAfflictionFast(Slots.BluntTrauma, "blunttrauma", Limb, -Math.Clamp(str, 0f, 1f) * 0.3f * C.GetFloatStatFast(FloatStat.HealingRate) * dT);
                }
            })
            .Build()
            );

        // Antibiotic Ointment applied to Limb
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Antibiotic Ointment.
        // Effects: Amplifies healing.
        AfflictionsToAdd.Add(
            builder.New("ointmented")
            .IsLimbSpecific(true)
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.Ointmented, Limb, ID);

                if (!(str > 0f)) return;

                // Passive Decrease
                C.AddLimbAfflictionFast(Slots.Ointmented, ID, Limb, -0.6f * dT);
            })
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("infectedwound")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.InfectedWound, Limb, ID);

                if (!(str > 0f)) return;

                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                // Bandages counter at most 1.5 while ointment does wayy more.
                float bandaged = C.HasAnyAfflictionInSnap(Slots.Bandaged) ? C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged") : 0f;
                float ointmented = C.HasAnyAfflictionInSnap(Slots.Ointmented) ? C.GetLimbStrengthFast(Slots.Ointmented, Limb, "ointmented") : 0f;
                float BandageOrOintment = Math.Clamp(bandaged, 0f, 1f) * 1.5f + ointmented * 3f;
                float InfectIndex = (-C.GetGlobalStrengthFast(Slots.Immunity, "immunity") / 200f - BandageOrOintment) * dT;

                // Dirty bandage over open wounds :skull:
                float DirtyBandage = C.HasAnyAfflictionInSnap(Slots.BandagedDirty)
                    ? C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty")
                    : 0f;

                if (DirtyBandage > 10f)
                {
                    float WoundGain =
                        (C.HasAnyAfflictionInSnap(Slots.Burn) ? C.GetLimbStrengthFast(Slots.Burn, Limb, "burn") : 0f)
                        + (C.HasAnyAfflictionInSnap(Slots.Lacerations) ? C.GetLimbStrengthFast(Slots.Lacerations, Limb, "lacerations") : 0f)
                        + (C.HasAnyAfflictionInSnap(Slots.GunshotWound) ? C.GetLimbStrengthFast(Slots.GunshotWound, Limb, "gunshotwound") : 0f)
                        + (C.HasAnyAfflictionInSnap(Slots.BiteWounds) ? C.GetLimbStrengthFast(Slots.BiteWounds, Limb, "bitewounds") : 0f)
                        + (C.HasAnyAfflictionInSnap(Slots.ExplosionDamage) ? C.GetLimbStrengthFast(Slots.ExplosionDamage, Limb, "explosiondamage") : 0f);

                    if (WoundGain > 5f)
                    {
                        InfectIndex += (WoundGain / 40f + DirtyBandage / 20f) * dT;
                    }
                }

                InfectIndex /= 5f;

                if (InfectIndex > 0f)
                {
                    float iced = C.HasAnyAfflictionInSnap(Slots.Iced) ? C.GetLimbStrengthFast(Slots.Iced, Limb, "iced") : 0f;
                    InfectIndex *= NTConfig.Hot.InfectionRate * Math.Clamp(iced, 1f, 10f);
                }

                C.AddLimbAfflictionFast(Slots.InfectedWound, ID, Limb, InfectIndex);

                if (HF.Chance(str + InfectIndex < 50f ? 0f : (str + InfectIndex) / 1000f))
                {
                    C.AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", dT * NTConfig.Hot.SepsisRate);
                }

                // Effects:
                // Inflammation
                if (str > 10f)
                {
                    C.AddLimbAfflictionFast(Slots.Inflammation, "inflammation", Limb, 0.5f * dT);
                }
            })
            .Build()
            );

        // Foreign Body
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Damage, fractures.
        // Effects: Inflammation, Sepsis.
        AfflictionsToAdd.Add(
            builder.New("foreignbody")
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.ForeignBody, Limb, ID);

                if (!(str > 0f)) return;

                // Passive Decrease
                if (str < 15f)
                {
                    C.AddLimbAfflictionFast(Slots.ForeignBody, ID, Limb, -0.05f * C.GetFloatStatFast(FloatStat.HealingRate) * dT);
                }

                // Arterial Cut chance
                float ForeignBodyAbove20 = str >= 20f ? str : 0f;
                float ForeignBodyCutChance = (float)Math.Pow(ForeignBodyAbove20 / 100f, 6) * 0.5f;

                float bleeding = C.HasAnyAfflictionInSnap(Slots.Bleeding) ? C.GetLimbStrengthFast(Slots.Bleeding, Limb, "bleeding") : 0f;
                if (bleeding > 80f || HF.Chance(ForeignBodyCutChance))
                {
                    HF.ArteryCutLimb(C.Human, Limb);
                }

                // Effects:
                // Sepsis
                if (HF.Chance(ForeignBodyCutChance))
                {
                    C.AddGlobalAfflictionFast(Slots.Sepsis, "sepsis", dT * NTConfig.Hot.SepsisRate);
                }

                // Inflammation
                if (str > 15f)
                {
                    C.AddLimbAfflictionFast(Slots.Inflammation, "inflammation", Limb, 0.5f * dT);
                }

                // Infected Wounds
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float ForeignBodyInfectIndex = str / 40f * dT;
                C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, ForeignBodyInfectIndex / 5f);

                // Decrease Immunity
                C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(ForeignBodyInfectIndex / 3f, 0f, 10f)));

                if (C.HasAnyAfflictionInSnap(Slots.BandagedDirty) && C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty") > 10f)
                {
                    float ForeignBodyDirtyIndex = str / 40f * dT;
                    C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, ForeignBodyDirtyIndex / 5f);

                    // Decrease Immunity
                    C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(ForeignBodyDirtyIndex / 3f, 0f, 10f)));
                }
            })
            .Build()
            );

        // Burn
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Fire, items, damage.
        // Effects: Specific Burns, infection.
        AfflictionsToAdd.Add(
            builder.New("burn")
            .SetStrengths(0, 200, 0)
            .IsLimbSpecific(true)
            .SetUpdateAction((C,ID,Limb,dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.Burn, Limb, ID);

                if (!(str > 0f)) return;

                // Passive Decrease
                if (str < 50f)
                {
                    float bandaged = C.HasAnyAfflictionInSnap(Slots.Bandaged) ? C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged") : 0f;
                    float ointmented = C.HasAnyAfflictionInSnap(Slots.Ointmented) ? C.GetLimbStrengthFast(Slots.Ointmented, Limb, "ointmented") : 0f;
                    C.AddLimbAfflictionFast(Slots.Burn, ID, Limb, -((C.GetGlobalStrengthFast(Slots.Immunity, "immunity") / 3000f
                        + Math.Clamp(bandaged, 0f, 1f) * 0.1f
                        + Math.Clamp(ointmented, 0f, 1f) * 0.12f)
                    * C.GetFloatStatFast(FloatStat.HealingRate) * dT));
                }

                // Effects:
                // Infected Wounds
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float BurnInfectIndex = str / 20f * dT;
                C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, BurnInfectIndex / 5f);

                // Decrease Immunity
                C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(BurnInfectIndex / 3f, 0f, 10f)));

                // Dirty Bandage results
                if (C.HasAnyAfflictionInSnap(Slots.BandagedDirty) && C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty") > 10f)
                {
                    float BurnDirtyIndex = str / 40f * dT;
                    C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, BurnDirtyIndex / 5f);

                    // Decrease Immunity
                    C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(BurnDirtyIndex / 3f, 0f, 10f)));
                }
            })
            .Build()
            );

        // Burn manager
        Action<NTHuman, string, LimbType, float> burnManagerAction = (C, ID, Limb, dT) =>
        {
            bool hasBurn = C.HasAnyAfflictionInSnap(Slots.Burn);
            bool hasFirst = C.HasAnyAfflictionInSnap(Slots.FirstDegreeBurn);
            bool hasSecond = C.HasAnyAfflictionInSnap(Slots.SecondDegreeBurn);
            bool hasThird = C.HasAnyAfflictionInSnap(Slots.ThirdDegreeBurn);
            if (!hasBurn && !hasFirst && !hasSecond && !hasThird)
            {
                return;
            }

            float burn = hasBurn ? C.GetLimbStrengthFast(Slots.Burn, Limb, "burn") : 0f;
            if (burn < 1f)
            {
                if (hasFirst) C.SetLimbAfflictionFast(Slots.FirstDegreeBurn, "firstdegreeburn", Limb, 0f);
                if (hasSecond) C.SetLimbAfflictionFast(Slots.SecondDegreeBurn, "seconddegreeburn", Limb, 0f);
                if (hasThird) C.SetLimbAfflictionFast(Slots.ThirdDegreeBurn, "thirddegreeburn", Limb, 0f);
                return;
            }

            // Conversion:
            // First-degree Burns
            float firstVal = burn > 20f ? 0f : burn * 5f;
            if (firstVal > 0f || hasFirst)
            {
                C.SetLimbAfflictionFast(Slots.FirstDegreeBurn, "firstdegreeburn", Limb, firstVal);
            }

            // Second-degree Burns
            float secondVal = (burn <= 20f || burn > 50f) ? 0f : Math.Max(5f, (burn - 20f) / 30f * 100f);
            if (secondVal > 0f || hasSecond)
            {
                C.SetLimbAfflictionFast(Slots.SecondDegreeBurn, "seconddegreeburn", Limb, secondVal);
            }

            // Third-degree Burns
            float thirdVal = burn <= 50f ? 0f : Math.Clamp((burn - 50f) / 50f * 100f, 5f, 100f);
            if (thirdVal > 0f || hasThird)
            {
                C.SetLimbAfflictionFast(Slots.ThirdDegreeBurn, "thirddegreeburn", Limb, thirdVal);
            }
        };
        DefaultBurnManagerAction = burnManagerAction;
        AfflictionsToAdd.Add(
            builder.New("burnmanager")
            .IsReal(false)
            .IsConst(true)
            .IsLimbSpecific(true)
            .SetUpdateAction(burnManagerAction)
            .Build()
            );


        // First-degree Burns
        AfflictionsToAdd.Add(
            builder.New("firstdegreeburn")
            .IsLimbSpecific(true)
            .Build()
            );

        // Second-degree Burns
        AfflictionsToAdd.Add(
            builder.New("seconddegreeburn")
            .IsLimbSpecific(true)
            .Build()
            );

        // Third-degree Burns
        AfflictionsToAdd.Add(
            builder.New("thirddegreeburn")
            .IsLimbSpecific(true)
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("acidburn")
            .IsLimbSpecific(true)
            .SetStrengths(0, 200, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.AcidBurn, Limb, ID);

                if (!(str > 0f)) return;

                C.AddLimbAfflictionFast(Slots.Burn, "burn", Limb, str);
                C.SetLimbAfflictionFast(Slots.AcidBurn, ID, Limb, 0f);
            })
            .Build()
            );

        // Lacerations
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Damage, failed skill checks.
        // Effects: Damage, infection.
        AfflictionsToAdd.Add(
            builder.New("lacerations")
            .SetStrengths(0, 200, 0)
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.Lacerations, Limb, ID);

                if (!(str > 0f)) return;

                // Passive Regeneration
                if (str < 50f)
                {
                    float bandaged = C.HasAnyAfflictionInSnap(Slots.Bandaged) ? C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged") : 0f;
                    float ointmented = C.HasAnyAfflictionInSnap(Slots.Ointmented) ? C.GetLimbStrengthFast(Slots.Ointmented, Limb, "ointmented") : 0f;
                    C.AddLimbAfflictionFast(Slots.Lacerations, ID, Limb, -((
                            C.GetGlobalStrengthFast(Slots.Immunity, "immunity") / 3000f
                            + Math.Clamp(bandaged, 0f, 1f) * .1f
                            + Math.Clamp(ointmented, 0f, 1f) * .12f
                            )
                            * C.GetFloatStatFast(FloatStat.HealingRate)
                            * dT));
                }

                // Effects:
                // Infected Wounds
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float LacerationInfectIndex = str / 40f * dT;

                C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, LacerationInfectIndex / 5f);

                // Decrease Immunity
                C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(LacerationInfectIndex / 3f, 0f, 10f)));

                if (C.HasAnyAfflictionInSnap(Slots.BandagedDirty) && C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty") > 10f)
                {
                    float LacerationDirtyIndex = str / 40f * dT;
                    C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, LacerationDirtyIndex / 5f);

                    // Decrease Immunity
                    C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(LacerationDirtyIndex / 3f, 0f, 10f)));
                }
            })
            .Build());

        // Gunshot Wound
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Getting shot.
        // Effects: Damage, infection.
        AfflictionsToAdd.Add(
            builder.New("gunshotwound")
            .SetStrengths(0, 200, 0)
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.GunshotWound, Limb, ID);

                if (!(str > 0f)) return;

                // Passive Regeneration
                if (str < 50f)
                {
                    float bandaged = C.HasAnyAfflictionInSnap(Slots.Bandaged) ? C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged") : 0f;
                    float ointmented = C.HasAnyAfflictionInSnap(Slots.Ointmented) ? C.GetLimbStrengthFast(Slots.Ointmented, Limb, "ointmented") : 0f;
                    C.AddLimbAfflictionFast(Slots.GunshotWound, ID, Limb, -((
                        C.GetGlobalStrengthFast(Slots.Immunity, "immunity") / 3000f
                        + Math.Clamp(bandaged, 0f, 1f) * 0.1f
                        + Math.Clamp(ointmented, 0f, 1f) * 0.12f
                    ) * C.GetFloatStatFast(FloatStat.HealingRate) * dT));
                }

                // Effects:
                // Infected Wounds
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float GSWInfectIndex = str / 40f * dT;
                C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, GSWInfectIndex / 5f);

                // Decrease Immunity
                C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(GSWInfectIndex / 3f, 0f, 10f)));

                if (C.HasAnyAfflictionInSnap(Slots.BandagedDirty) && C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty") > 10f)
                {
                    float GSWDirtyIndex = str / 40f * dT;
                    C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, GSWDirtyIndex / 5f);

                    // Decrease Immunity
                    C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(GSWDirtyIndex / 3f, 0f, 10f)));
                }
            })
            .Build());

        // Explosion Damage
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Being near explosions.
        // Effects: Damage, infection.
        AfflictionsToAdd.Add(
            builder.New("explosiondamage")
            .SetStrengths(0, 200, 0)
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.ExplosionDamage, Limb, ID);

                if (!(str > 0f)) return;

                // Passive Regeneration
                if (str < 50f)
                {
                    float bandaged = C.HasAnyAfflictionInSnap(Slots.Bandaged) ? C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged") : 0f;
                    float ointmented = C.HasAnyAfflictionInSnap(Slots.Ointmented) ? C.GetLimbStrengthFast(Slots.Ointmented, Limb, "ointmented") : 0f;
                    C.AddLimbAfflictionFast(Slots.ExplosionDamage, ID, Limb, -((
                        C.GetGlobalStrengthFast(Slots.Immunity, "immunity") / 3000f
                        + Math.Clamp(bandaged, 0f, 1f) * 0.1f
                        + Math.Clamp(ointmented, 0f, 1f) * 0.12f
                    ) * C.GetFloatStatFast(FloatStat.HealingRate) * dT));
                }

                // Effects:
                // Infected Wounds
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float ExplosionDamageInfectIndex = str / 40f * dT;
                C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, ExplosionDamageInfectIndex / 5f);

                // Decrease Immunity
                C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(ExplosionDamageInfectIndex / 3f, 0f, 10f)));

                if (C.HasAnyAfflictionInSnap(Slots.BandagedDirty) && C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty") > 10f)
                {
                    float ExplosionDamageDirtyIndex = str / 40f * dT;
                    C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, ExplosionDamageDirtyIndex / 5f);

                    // Decrease Immunity
                    C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(ExplosionDamageDirtyIndex / 3f, 0f, 10f)));
                }
            })
            .Build());

        // Bite Wounds
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Being chomped.
        // Effects: Damage, infection.
        AfflictionsToAdd.Add(
            builder.New("bitewounds")
            .SetStrengths(0, 200, 0)
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.BiteWounds, Limb, ID);

                if (!(str > 0f)) return;

                // Passive Regenerations
                if (str < 100f)
                {
                    float bandaged = C.HasAnyAfflictionInSnap(Slots.Bandaged) ? C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged") : 0f;
                    float ointmented = C.HasAnyAfflictionInSnap(Slots.Ointmented) ? C.GetLimbStrengthFast(Slots.Ointmented, Limb, "ointmented") : 0f;
                    C.AddLimbAfflictionFast(Slots.BiteWounds, ID, Limb, -((C.GetGlobalStrengthFast(Slots.Immunity, "immunity") / 3000f
                        + Math.Clamp(bandaged, 0f, 1f) * 0.1f
                        + Math.Clamp(ointmented, 0f, 1f) * 0.12f
                    ) * C.GetFloatStatFast(FloatStat.HealingRate) * dT));
                }

                // Effects:
                // Infected Wounds
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float BitesInfectIndex = str / 30f * dT;

                C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, BitesInfectIndex / 5f);

                // Decrease Immunity
                C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(BitesInfectIndex / 3f, 0f, 10f)));

                if (C.HasAnyAfflictionInSnap(Slots.BandagedDirty) && C.GetLimbStrengthFast(Slots.BandagedDirty, Limb, "bandageddirty") > 10f)
                {
                    float BitesDirtyIndex = str / 40f * dT;
                    C.AddLimbAfflictionFast(Slots.InfectedWound, "infectedwound", Limb, BitesDirtyIndex / 5f);

                    // Decrease Immunity
                    C.AddGlobalAfflictionFast(Slots.Immunity, "immunity", -(Math.Clamp(BitesDirtyIndex / 3f, 0f, 10f)));
                }
            })
            .Build()
            );

        // Blunt Force Trauma
        // Not constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Fall damage or weapons.
        // Effects: Damage.
        AfflictionsToAdd.Add(
            builder.New("blunttrauma")
            .SetStrengths(0, 200, 0)
            .IsLimbSpecific(true)
            .SetUpdateAction((C,ID,Limb,dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.BluntTrauma, Limb, ID);

                if (str == 0f) return;

                // Passive Regeneration
                if (str < 100f)
                {
                    float IsIced = C.HasAnyAfflictionInSnap(Slots.Iced) ? Math.Clamp(C.GetLimbStrengthFast(Slots.Iced, Limb, "iced"), 0f, 1f) : 0f;
                    float IsBandaged = C.HasAnyAfflictionInSnap(Slots.Bandaged) ? Math.Clamp(C.GetLimbStrengthFast(Slots.Bandaged, Limb, "bandaged"), 0f, 1f) : 0f;
                    float IsOintmented = C.HasAnyAfflictionInSnap(Slots.Ointmented) ? Math.Clamp(C.GetLimbStrengthFast(Slots.Ointmented, Limb, "ointmented"), 0f, 1f) : 0f;

                    float BFTHealRate = (
                        C.GetGlobalStrengthFast(Slots.Immunity, "immunity") / 8000f
                        + IsIced * 0.3f
                        + IsBandaged * 0.1f
                        + IsOintmented * 0.12f
                    ) * C.GetFloatStatFast(FloatStat.HealingRate) * dT;

                    C.AddLimbAfflictionFast(Slots.BluntTrauma, ID, Limb, -BFTHealRate);
                }
            })
            .Build()
            );

        // Internal Damage
        // Not Constant; gets applied by other sources.
        // Type: Limb Specific
        // Caused By: Dislocations, Fractures, Neck Fractures, sustaining damage.
        // Effects: Damage.
        AfflictionsToAdd.Add(
            builder.New("internaldamage")
            .SetStrengths(0, 200, 0)
            .IsLimbSpecific(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.InternalDamage, Limb, ID);

                if (str == 0f) return;

                if (str < 50f)
                {
                    C.AddLimbAfflictionFast(Slots.InternalDamage, ID, Limb, -0.05f * C.GetFloatStatFast(FloatStat.HealingRate) * dT);
                }
            })
            .Build()
            );


        // Blood afflictions are literally the same to write as NonLimbAfflictions, they're just here for organization purposes.

        // Blood Loss
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Bleeding, Damage.
        // Effects: Changes Blood Pressure.
        AfflictionsToAdd.Add(
            builder.New("bloodloss")
            .SetStrengths(0, 200, 0)
            .Build());

        // Blood Pressure
        // Constant; too complicated otherwise.
        // Type: Vital Mechanic
        // Handles the entire blood pressure system and application of effects.
        AfflictionsToAdd.Add(
            builder.New("bloodpressure")
            .IsConst(true)
            .SetStrengths(0, 200, 100)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float str = C.GetGlobalStrengthFast(Slots.BloodPressure, ID);
                float BloodAmount = C.GetFloatStatFast(FloatStat.BloodAmount);

                float baseBp = BloodAmount;
                float tamponade = C.GetGlobalStrengthFast(Slots.Tamponade, "tamponade");
                if (tamponade != 0f) baseBp -= tamponade / 2f;
                float pressureDrug = C.GetGlobalStrengthFast(Slots.AfPressureDrug, "afpressuredrug");
                if (pressureDrug != 0f) baseBp -= Math.Clamp(pressureDrug * 5f, 0f, 45f);
                float anesthesia = C.GetGlobalStrengthFast(Slots.Anesthesia, "anesthesia");
                if (anesthesia != 0f) baseBp -= Math.Clamp(anesthesia, 0f, 15f);
                float adrenaline = C.GetGlobalStrengthFast(Slots.AfAdrenaline, "afadrenaline");
                if (adrenaline != 0f) baseBp += Math.Clamp(adrenaline * 10f, 0f, 30f);
                float saline = C.GetGlobalStrengthFast(Slots.AfSaline, "afsaline");
                if (saline != 0f) baseBp += Math.Clamp(saline * 5f, 0f, 30f);
                float ringers = C.GetGlobalStrengthFast(Slots.AfRingersSolution, "afringerssolution");
                if (ringers != 0f) baseBp += Math.Clamp(ringers * 5f, 0f, 30f);

                double desiredBloodPressure = baseBp;
                float liverDamage = C.GetGlobalStrengthFast(Slots.LiverDamage, "liverdamage");
                if (liverDamage != 0f) desiredBloodPressure *= (1 + 0.5 * Math.Pow(liverDamage / 100f, 2));
                float kidneyDamage = C.GetGlobalStrengthFast(Slots.KidneyDamage, "kidneydamage");
                if (kidneyDamage != 0f) desiredBloodPressure *= (1 + 0.5 * Math.Pow(kidneyDamage / 100f, 2));
                float alcoholWithdrawal = C.GetGlobalStrengthFast(Slots.AlcoholWithdrawal, "alcoholwithdrawal");
                if (alcoholWithdrawal != 0f) desiredBloodPressure *= (1f + alcoholWithdrawal / 200f);
                float traumaticShock = C.GetGlobalStrengthFast(Slots.TraumaticShock, "traumaticshock");
                if (traumaticShock != 0f) desiredBloodPressure *= Math.Clamp((100f - traumaticShock * 2f) / 100f, 0f, 1f);
                float fibrillation = C.GetGlobalStrengthFast(Slots.Fibrillation, "fibrillation");
                if (fibrillation != 0f) desiredBloodPressure *= ((100f - fibrillation) / 100f);
                float cardiacArrest = C.GetGlobalStrengthFast(Slots.CardiacArrest, "cardiacarrest");
                if (cardiacArrest != 0f) desiredBloodPressure *= (1f - Math.Min(1f, cardiacArrest));
                desiredBloodPressure *= NTC.GetMultiplier(C, "bloodpressure");

                if (str == 100f && desiredBloodPressure == 100.0 && BloodAmount >= 60f)
                {
                    return;
                }

                float bloodPressureLerp = 0.2f * NTC.GetMultiplier(C, "bloodpressurerate");

                if (desiredBloodPressure > str)
                {
                    bloodPressureLerp /= 3f;
                }

                // Move to desired amount
                C.SetGlobalAfflictionFast(Slots.BloodPressure, ID, (float)Math.Clamp(Double.Lerp(str, desiredBloodPressure, bloodPressureLerp), 5, 200));

                // Effects:
                // Hyperventilation
                if (str < 80f)
                {
                    C.SetSymptomTrueFast(Symptoms.Hyperventilation, "hyperventilation", 2);

                    // Lightheadedness & Headache
                    if (str < 60f)
                    {
                        bool IsConscious = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;
                        if (IsConscious)
                        {
                            C.SetSymptomTrueFast(Symptoms.Lightheadedness, "lightheadedness", 2);

                            if (!C.GetBoolStatFast(BoolStat.Sedated))
                            {
                                C.SetSymptomTrueFast(Symptoms.Headache, "headache", 2);
                            }
                        }

                        // Blurred Vision
                        if (str < 55f)
                        {
                            if (IsConscious)
                            {
                                C.SetSymptomTrueFast(Symptoms.BlurredVision, "blurredvision", 2);
                            }

                            // Pale Skin
                            if (str < 50f)
                            {
                                C.SetSymptomTrueFast(Symptoms.PaleSkin, "paleskin", 2);

                                // Confusion
                                if (str < 30f && IsConscious)
                                {
                                    C.SetSymptomTrueFast(Symptoms.Confusion, "confusion", 2);
                                }
                            }
                        }
                    }
                }

                // Pale Skin
                if (BloodAmount < 60f)
                {
                    C.SetSymptomTrueFast(Symptoms.PaleSkin, "paleskin", 2);

                    // Headache
                    if (BloodAmount < 50f)
                    {
                        if (C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                            && !C.GetBoolStatFast(BoolStat.Sedated))
                        {
                            C.SetSymptomTrueFast(Symptoms.Headache, "headache", 2);
                        }

                        // Weakness
                        if (BloodAmount < 40f)
                        {
                            C.SetSymptomTrueFast(Symptoms.Weakness, "weakness", 2);
                        }
                    }
                }

                // Heart Attack + Stroke
                if (str > 150f)
                {
                    float strepto = C.GetGlobalStrengthFast(Slots.AfStreptokinase, "afstreptokinase");
                    if (strepto <= 0f
                        && C.GetGlobalStrengthFast(Slots.HeartRemoved, "heartremoved") <= 0f
                        && HF.Chance(NTConfig.Hot.HeartAttackChance * ((str - 150f) / 50f * 0.02f)))
                    {
                        C.AddGlobalAfflictionFast(Slots.HeartAttack, "heartattack", 50f);
                    }

                    if (HF.Chance(NTConfig.Hot.StrokeChance * ((str - 150f) / 50f * 0.02f + Math.Clamp(strepto, 0f, 1f) * 0.05f)))
                    {
                        C.AddGlobalAfflictionFast(Slots.Stroke, "stroke", 5f);
                    }
                }
            })
            .Build());

        // Hypoxemia
        // Constant, too complicated otherwise
        // Type: Blood Affliction
        // Caused By: Oxygen Low, Blood Loss.
        // Effects: Changes Blood Pressure, Specific Organ Damage (requires them to be Constant).
        AfflictionsToAdd.Add(
            builder.New("hypoxemia")
            .IsConst(true)
            .SetUpdateAction((C, ID, Limb, dT) => 
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float availOxy = C.GetFloatStatFast(FloatStat.AvailableOxygen);
                float pneumo = C.GetGlobalStrengthFast(Slots.Pneumothorax, "pneumothorax");
                float clampedOxy = Math.Min(availOxy, 100f - pneumo / 2f);
                if (clampedOxy != availOxy)
                {
                    availOxy = clampedOxy;
                    C.SetFloatStatFast(FloatStat.AvailableOxygen, availOxy);
                }

                float str = C.GetGlobalStrengthFast(Slots.Hypoxemia, ID);
                float bloodAmount = C.GetFloatStatFast(FloatStat.BloodAmount);
                float bp = C.GetGlobalStrengthFast(Slots.BloodPressure, "bloodpressure");

                if (str == 0f && availOxy >= 50f && bp >= 70f && bloodAmount >= 60f && !C.HasAnyAfflictionInSnap(Slots.Hypoxemia))
                {
                    return;
                }

                float HypoxemiaGain = NTC.GetMultiplier(C, "hypoxemiagain");
                float RegularHypoxemiaChange = (-availOxy + 50f) / 8f;

                if (RegularHypoxemiaChange > 0f)
                {
                    RegularHypoxemiaChange *= HypoxemiaGain;
                }
                else
                {
                    RegularHypoxemiaChange = (float)Double.Lerp(RegularHypoxemiaChange * 2, 0, Math.Clamp((50 - bloodAmount) / 50, 0, 1));
                }

                // Passively Increase / Decrease
                C.SetGlobalAfflictionFast(Slots.Hypoxemia, ID, Math.Clamp(
                    str + (
                        -Math.Min(0f, (bp - 70f) / 7f) * HypoxemiaGain
                        - Math.Min(0f, (bloodAmount - 60f) / 4f) * HypoxemiaGain
                        + RegularHypoxemiaChange
                    ) * dT,
                    0f, 100f
                ));

                // Effects:
                // Bone Damage
                if (str != 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.BoneDamage, "bonedamage", str / 1000f * NTC.GetMultiplier(C, "bonedamagegain") * dT);
                }

                // Hyperventilation
                if (str > 10f)
                {
                    C.SetSymptomTrueFast(Symptoms.Hyperventilation, "hyperventilation", 2);

                    // Shortness of Breath
                    if (str > 20f)
                    {
                        if (C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") <= 0f)
                        {
                            C.SetSymptomTrueFast(Symptoms.ShortnessOfBreath, "shortnessofbreath", 2);
                        }

                        // Headache
                        if (str > 40f)
                        {
                            bool conscious = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;
                            if (conscious)
                            {
                                C.SetSymptomTrueFast(Symptoms.Headache, "headache", 2);
                            }

                            // Confusion
                            if (str > 50f)
                            {
                                if (conscious)
                                {
                                    C.SetSymptomTrueFast(Symptoms.Confusion, "confusion", 2);
                                }

                                // Respiratory Arrest
                                if (str > 70f && HF.Chance(0.05f))
                                {
                                    C.AddGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 200f);
                                }

                                // Unconsciousness & Cardiac Arrest
                                if (str > 80f)
                                {
                                    C.SetSymptomTrueFast(Symptoms.Unconsciousness, "unconsciousness", 2);

                                    if (HF.Chance(0.01f))
                                    {
                                        C.AddGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 200f);
                                    }
                                }
                            }
                        }
                    }
                }
            })
            .Build());

        // Alkalosis
        // Not constant; gets applied by other sources.
        // Type: Blood
        // Caused By: Hyperventilation, Vomiting, Blood Pack items.
        // Effects: Seizures, Palpitations.
        AfflictionsToAdd.Add(
            builder.New("alkalosis")
            .SetUpdateAction((C,ID,Limb,dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float str = C.GetGlobalStrengthFast(Slots.Alkalosis, ID);

                // Passive Increase / Decrease
                C.AddGlobalAfflictionFast(Slots.Alkalosis, ID, -dT * 0.03f);

                // Alkalosis Interaction
                float acidosis = C.GetGlobalStrengthFast(Slots.Acidosis, "acidosis");
                if (acidosis > 1f && str > 1f)
                {
                    float min = Math.Min(acidosis, str);
                    C.AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", -min);
                    C.AddGlobalAfflictionFast(Slots.Alkalosis, ID, -min);
                }

                // Effects:
                // Palpitations
                if (str > 20f)
                {
                    if (C.GetGlobalStrengthFast(Slots.CardiacArrest, "cardiacarrest") <= 0f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Palpitations, "palpitations", 2);
                    }

                    // Seizures
                    if (str > 60f && HF.Chance(0.05f))
                    {
                        C.AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
                    }
                }
            })
            .Build()
            );


        // Acidosis
        // Not constant; gets applied by other sources.
        // Type: Blood
        // Caused By: Hypoventilation, Respiratory Arrest, Cardiac Arrest, Kidney Damage, Saline, Blood Pack items.
        // Effects: Seizures, Coma, Increased Heartrate, Fibrillation, Headache, Confusion, Weakness.
        AfflictionsToAdd.Add(
            builder.New("acidosis")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                // Passive Decrease
                C.AddGlobalAfflictionFast(Slots.Acidosis, ID, -dT * 0.03f);

                // Effects:
                // Fibrillation (in IncreasedHeartrate constant)
                // Increased Heartrate (in IncreasedHeartrate constant)

                float str = C.GetGlobalStrengthFast(Slots.Acidosis, ID);

                // Confusion
                if (str > 15f)
                {
                    bool IsConscious = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;

                    if (IsConscious)
                    {
                        C.SetSymptomTrueFast(Symptoms.Confusion, "confusion", 2);

                        // Headache
                        if (str > 20f)
                        {
                            C.SetSymptomTrueFast(Symptoms.Headache, "headache", 2);
                        }
                    }

                    // Weakness
                    if (str > 35f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Weakness, "weakness", 2);

                        if (str > 60f)
                        {
                            // Coma
                            if (HF.Chance(0.05f + (str - 60f) / 100f))
                            {
                                C.AddGlobalAfflictionFast(Slots.Coma, "coma", 14f);
                            }

                            // Seizures
                            if (HF.Chance(0.05f))
                            {
                                C.AddGlobalAfflictionFast(Slots.Seizure, "seizure", 10f);
                            }
                        }
                    }
                }
            })
            .Build()
            );

        // Hemotransfusion Shock
        // Not constant; gets applied by other sources.
        // Type: Blood
        // Caused By: Wrong Blood Type, Bozo.
        // Effects: Vomiting, Chest Pain, Blood Loss (XML), Vanilla Organ Damage (XML), Liver Damage (XML), Heart Damage (XML), Kidney Damage (XML), Lung Damage (XML), Shortness of Breath, Abdominal Pain, Wheezing.
        AfflictionsToAdd.Add(
            builder.New("hemotransfusionshock")
            .SetUpdateAction((C,ID,Limb,dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.HemoTransfusionShock, ID);

                // Effects:
                if (str < 90f)
                {
                    bool IsConscious = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;
                    bool IsSedated = C.GetBoolStatFast(BoolStat.Sedated);
                    bool noRespArrest = C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") <= 0f;

                    // Wheezing
                    if (noRespArrest)
                    {
                        C.SetSymptomTrueFast(Symptoms.Wheezing, "wheezing", 2);
                    }

                    // Nausea
                    C.SetSymptomTrueFast(Symptoms.NauseaNt, "nausea_nt", 2);

                    // Abdominal Pain
                    if (str < 80f)
                    {
                        if (IsConscious && !IsSedated)
                        {
                            C.SetSymptomTrueFast(Symptoms.AbdominalPain, "abdominalpain", 2);
                        }

                        // Shortness of Breath
                        if (str < 70f)
                        {
                            if (noRespArrest)
                            {
                                C.SetSymptomTrueFast(Symptoms.ShortnessOfBreath, "shortnessofbreath", 2);
                            }

                            // Chest Pain
                            if (str < 60f)
                            {
                                if (IsConscious && !IsSedated)
                                {
                                    C.SetSymptomTrueFast(Symptoms.ChestPain, "chestpain", 2);
                                }

                                // Vomiting
                                if (str < 40f)
                                {
                                    C.SetSymptomTrueFast(Symptoms.Vomiting, "vomiting", 2);
                                }
                            }
                        }
                    }
                }
            })
            .Build()
            );

        // Sepsis
        // Not constant; gets applied by other sources.
        // Type: Blood
        // Caused By: Blood Pack Items, Gangrene, Foreign Bodies, Infected Wounds, Azathioprine failed skillcheck.
        // Effects: Organ Damage (via Stats), Gangrene, Fever, Hyperventilation, Increased Heartrate (Constant), Neurotrauma, Confusion, Bone Damage.
        AfflictionsToAdd.Add(
            builder.New("sepsis")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Does not progress in Stasis
                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float str = C.GetGlobalStrengthFast(Slots.Sepsis, ID);

                // Passive Increase
                if (str > 0.1f)
                {
                    C.AddGlobalAfflictionFast(Slots.Sepsis, ID, 0.05f * dT);
                }

                // Effects:
                // Bone Damage
                if (str != 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.BoneDamage, "bonedamage", str / 500f * NTC.GetMultiplier(C, "bonedamagegain") * dT);
                }

                // Fever
                if (str > 5f)
                {
                    C.SetSymptomTrueFast(Symptoms.Fever, "fever", 2);

                    // Gangrene
                    List<LimbType> limbs = HF.LimbsToCheck;
                    for (int i = 0; i < limbs.Count; i++)
                    {
                        LimbType limb = limbs[i];
                        if (HF.LimbIsExtremity(limb) && HF.Chance(0.04f))
                        {
                            C.AddLimbAfflictionFast(Slots.Gangrene, "gangrene", limb, (0.5f + str / 150f) * NTConfig.Hot.GangreneSpeed * dT);
                        }
                    }

                    // Hyperventilation
                    if (str > 15f)
                    {
                        C.SetSymptomTrueFast(Symptoms.Hyperventilation, "hyperventilation", 2);

                        // Confusion
                        if (str > 40f && C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f)
                        {
                            C.SetSymptomTrueFast(Symptoms.Confusion, "confusion", 2);
                        }
                    }
                }
            })
            .Build()
            );

        // Immunity
        // Constant; else too complicated.
        // Type: Blood, Mechanic
        // Caused By: Existing.
        // Effects: Increased regeneration for Burns and Wounds.
        AfflictionsToAdd.Add(
            builder.New("immunity")
            .SetStrengths(0,100,100)
            .IsConst(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.Immunity, ID, -1f);
                if (str == 100f && dT >= 0f)
                {
                    return;
                }

                if (str == -1f)
                {
                    if (NTBloodTypes.HasBloodType(C.Human))
                    {
                        C.SetGlobalAfflictionFast(Slots.Immunity, ID, 100f);
                    }
                    else
                    {
                        C.SetGlobalAfflictionFast(Slots.Immunity, ID, 100f);
                        NTBloodTypes.TryRandomizeBlood(C.Human);
                    }
                    str = C.GetGlobalStrengthFast(Slots.Immunity, ID, -1f);
                }

                if (C.GetBoolStatFast(BoolStat.Stasis)) return;

                float cur = str == -1f ? 0f : str;
                C.SetGlobalAfflictionFast(Slots.Immunity, ID, (float)Math.Clamp(cur + (0.5 + str / 100f) * dT, 5f, 100f));
            })
            .Build()
            );

        // Cough
        // Type: Symptom, Mental
        // Removes itself when conditions are NOT met. Applied by other afflictions. Removed when Unconscious.
        AfflictionsToAdd.Add(
            builder.New("cough")
            .IsSymptom(true)
            .Build()
            );

        // Pale Skin
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("paleskin")
            .IsSymptom(true)
            .Build()
            );

        // Lightheadedness
        // Type: Symptom, Mental
        // Removes itself when conditions are NOT met. Applied by other afflictions. Removed when Unconscious.
        AfflictionsToAdd.Add(
            builder.New("lightheadedness")
            .IsSymptom(true)
            .Build()
            );

        // Blurred Vision
        // Type: Symptom, Mental
        // Removes itself when conditions are NOT met. Applied by other afflictions. Removed when Unconscious.
        AfflictionsToAdd.Add(
            builder.New("blurredvision")
            .IsSymptom(true)
            .Build()
            );

        // Confusion
        // Type: Symptom, Mental
        // Removes itself when conditions are NOT met. Applied by other afflictions. Removed when Unconscious.
        AfflictionsToAdd.Add(
            builder.New("confusion")
            .IsSymptom(true)
            .Build()
            );

        // Headache
        // Type: Symptom, Mental, Pain
        // Removes itself when conditions are NOT met. Applied by other afflictions. Removed when Unconscious. Removed if under Painkillers.
        AfflictionsToAdd.Add(
            builder.New("headache")
            .IsSymptom(true)
            .Build()
            );

        // Leg Swelling
        // Type: Symptom, Organic
        // Removes itself when conditions are NOT met. Applied by other afflictions. Not present on Cybernetics.
        AfflictionsToAdd.Add(
            builder.New("legswelling")
            .IsSymptom(true)
            .Build()
            );

        // Weakness
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("weakness")
            .IsSymptom(true)
            .Build()
            );

        // Wheezing
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("wheezing")
            .IsSymptom(true)
            .Build()
            );

        // Vomiting
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        // Effects: Alkalosis
        AfflictionsToAdd.Add(
            builder.New("vomiting")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Effects:
                // Alkalosis
                C.AddGlobalAfflictionFast(Slots.Alkalosis, "alkalosis", Math.Clamp(C.GetGlobalStrengthFast(Slots.Vomiting, ID), 0f, 1f) * 0.1f * dT);
            })
            .Build()
            );

        // Vomiting Blood
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("vomitingblood")
            .IsSymptom(true)
            .Build()
            );

        // Fever
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("fever")
            .IsSymptom(true)
            .Build()
            );

        // Abdominal Discomfort
        // Type: Symptom, Mental
        // Removes itself when conditions are NOT met. Applied by other afflictions. Removed when Unconscious.
        AfflictionsToAdd.Add(
            builder.New("abdominaldiscomfort")
            .IsSymptom(true)
            .Build()
            );

        // Bloating
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("bloating")
            .IsSymptom(true)
            .Build()
            );

        // Jaundice
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("jaundice")
            .IsSymptom(true)
            .Build()
            );

        // Sweating
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("sweating")
            .IsSymptom(true)
            .Build()
            );

        // Palpitations
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("palpitations")
            .IsSymptom(true)
            .Build()
            );

        // Unconsciousness
        // Type: Symptom, Talent Interaction
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(builder.New("unconsciousness")
            .IsSymptom(true)
            .Build()
            );


        // Craving
        // Type: Symptom, Mental
        // Removes itself when conditions are NOT met. Applied by other afflictions. Removed when Unconscious.
        AfflictionsToAdd.Add(
            builder.New("craving")
            .IsSymptom(true)
            .Build()
            );

        // Fix this, it's not supposed to be like this
        // Nausea (NT)
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        // Effects: Alkalosis
        AfflictionsToAdd.Add(
            builder.New("nausea_nt")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetGlobalStrengthFast(Slots.NauseaNt, ID);

                if (str > 0f)
                {
                    C.AddGlobalAfflictionFast(Slots.Alkalosis, "alkalosis", Math.Clamp(str, 0f, 1f) * 0.1f * dT);
                }
            })
            .Build()
            );

        // Nausea
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("nausea")
            .IsSymptom(true)
            .Build()
            );


        // Chest Pain
        // Type: Symptom, Mental
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("chestpain")
            .IsSymptom(true)
            .Build()
            );

        // Abdominal Pain
        // Type: Symptom, Mental, Pain
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("abdominalpain")
            .IsSymptom(true)
            .Build()
            );

        // Intense Pain
        // Type: Symptom, Mental, Pain
        AfflictionsToAdd.Add(
            builder.New("intensepain")
            .IsSymptom(true)
            .IsLimbSpecific(true)
            .Build()
            );

        // Shortness of Breath
        // Type: Symptom
        // Removes itself when conditions are NOT met. Applied by other afflictions.
        AfflictionsToAdd.Add(
            builder.New("shortnessofbreath")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") > 0f)
                {
                    C.SetGlobalAfflictionFast(Slots.ShortnessOfBreath, ID, 0f);
                    C.SetSymptomFalseFast(Symptoms.ShortnessOfBreath, ID);
                    return;
                }
            })
            .Build()
            );

        // On Wheelchair
        // Constant.
        // Type: Functionality
        // Effects: Changes the animations of a character to one in a wheelchair.
        // Applied via Stats.
        AfflictionsToAdd.Add(
            builder.New("onwheelchair")
            .IsSymptom(true)
            .IsConst(true)
            .SetStrengths(0,2,0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Removal Conditions
                Item? outerWear = HF.GetItemInOuterWear(C.Human);
                bool keep = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                        && (C.HasSymptomFast(Symptoms.OnWheelchair, "onwheelchair")
                            || (outerWear != null && outerWear.Prefab.Identifier == NtWheelchairId));

                if (keep || C.HasAnyAfflictionInSnap(Slots.OnWheelchair))
                {
                    C.SetGlobalAfflictionFast(Slots.OnWheelchair, ID, keep ? 2f : 0f);
                }
                if (!keep)
                {
                    C.SetSymptomFalseFast(Symptoms.OnWheelchair, ID);
                    return;
                }

                float SpeedMult = .8f;
                if ((C.HasAnyAfflictionInSnap(Slots.FracturedExtremity) && C.HasLimbAfflictionFast(Slots.FracturedExtremity, LimbType.LeftArm, "fracturedextremity", 100f))
                    || (C.HasAnyAfflictionInSnap(Slots.Dislocation) && C.HasLimbAfflictionFast(Slots.Dislocation, LimbType.LeftArm, "dislocation", 100f))
                    || HF.LimbIsAmputated(C.Human, LimbType.LeftArm))
                {
                    SpeedMult -= .2f;
                }
                if ((C.HasAnyAfflictionInSnap(Slots.FracturedExtremity) && C.HasLimbAfflictionFast(Slots.FracturedExtremity, LimbType.RightArm, "fracturedextremity", 100f))
                    || (C.HasAnyAfflictionInSnap(Slots.Dislocation) && C.HasLimbAfflictionFast(Slots.Dislocation, LimbType.RightArm, "dislocation", 100f))
                    || HF.LimbIsAmputated(C.Human, LimbType.RightArm))
                {
                    SpeedMult -= .2f;
                }

                C.SetFloatStatFast(FloatStat.SpeedMultiplier, C.GetFloatStatFast(FloatStat.SpeedMultiplier) * SpeedMult); // slow the character down.
            })
            .Build()
            );

        // Force Prone
        // Constant; too complicated otherwise.
        // Type: Functionality
        // Effects: Changes the animations of a character to be unable to walk.
        AfflictionsToAdd.Add(
            builder.New("forceprone")
            .IsConst(true)
            .IsSymptom(true)
            .SetStrengths(0, 2, 0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Readability / 10 ?
                bool keep = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f
                    && !C.Human.IsClimbing
                    && !C.GetBoolStatFast(BoolStat.Wheelchaired)
                    && (C.HasSymptomFast(Symptoms.ForceProne, "forceprone")
                    || (C.GetBoolStatFast(BoolStat.LockLeftLeg) && C.GetBoolStatFast(BoolStat.LockRightLeg)));

                if (keep || C.HasAnyAfflictionInSnap(Slots.ForceProne))
                {
                    C.SetGlobalAfflictionFast(Slots.ForceProne, ID, keep ? 2f : 0f);
                }
            })
            .Build()
            );

        // Hyperventilation
        // Not constant; gets applied by other sources, removes itself however.
        // Type: Non-Limb Specific
        // Caused By: Hypotension, Hypoxemia, Pneumothorax, Sepsis, Adrenaline
        // Effects: Alkalosis.
        AfflictionsToAdd.Add(
            builder.New("hyperventilation")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") > 0f)
                {
                    C.SetGlobalAfflictionFast(Slots.Hyperventilation, ID, 0f);
                    C.SetSymptomFalseFast(Symptoms.Hyperventilation, ID);
                    return;
                }

                // Effects:
                // Alkalosis
                C.AddGlobalAfflictionFast(Slots.Alkalosis, "alkalosis", Math.Clamp(C.GetGlobalStrengthFast(Slots.Hyperventilation, ID), 0f, 1f) * 0.09f * dT);
            })
            .Build()
            );

        // Hypoventilation
        // Not constant; gets applied by other sources, removes itself however.
        // Type: Non-Limb Specific
        // Caused By: Opiate Overdose, Opiods, Anesthesia
        // Effects: Acidosis.
        AfflictionsToAdd.Add(
            builder.New("hypoventilation")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.RespiratoryArrest, "respiratoryarrest") > 0f)
                {
                    C.SetGlobalAfflictionFast(Slots.Hypoventilation, ID, 0f);
                    C.SetSymptomFalseFast(Symptoms.Hypoventilation, ID);
                    return;
                }
                // Counteracting with Hyperventilation
                if (C.GetGlobalStrengthFast(Slots.Hyperventilation, "hyperventilation") > 0f
                    && C.GetGlobalStrengthFast(Slots.Hypoventilation, ID) > 0f)
                {
                    C.SetGlobalAfflictionFast(Slots.Hypoventilation, ID, 0f);
                    C.SetSymptomFalseFast(Symptoms.Hypoventilation, ID);
                    C.SetGlobalAfflictionFast(Slots.Hyperventilation, "hyperventilation", 0f);
                    C.SetSymptomFalseFast(Symptoms.Hyperventilation, "hyperventilation");
                }

                // Effects:
                // Acidosis
                if (C.GetGlobalStrengthFast(Slots.Hypoventilation, ID) > 0f
                    && C.GetGlobalStrengthFast(Slots.ArtificialVentilation, "artificialventilation") <= 0.1f)
                {
                    C.AddGlobalAfflictionFast(Slots.Acidosis, "acidosis", 0.09f * dT);
                }
            })
            .Build());

        // Concussion
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Head trauma.
        // Effects: Nausea, Blurred Vision, Headache, Confusion (random).
        AfflictionsToAdd.Add(
            builder.New("concussion")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                // Passive Regeneration
                C.AddGlobalAfflictionFast(Slots.Concussion, ID, -0.01f * dT);

                float str = C.GetGlobalStrengthFast(Slots.Concussion, ID);

                if (str <= 0f) return;

                // Effects:
                // Random Symptom
                if (HF.Chance(Math.Clamp(str / 10f * 0.08f, 0.02f, 0.08f)))
                {
                    double case_ = Random.Shared.NextDouble();
                    bool IsConscious = C.GetGlobalStrengthFast(Slots.Unconsciousness, "unconsciousness") <= 0f;

                    if (case_ < 0.25)
                    {
                        // Nausea
                        C.SetSymptomTrueFast(Symptoms.NauseaNt, "nausea_nt", (int)(5 + Random.Shared.NextDouble() * 10));
                    }
                    else if (case_ < 0.5)
                    {
                        // Blurred Vision
                        if (IsConscious)
                        {
                            C.SetSymptomTrueFast(Symptoms.BlurredVision, "blurredvision", (int)(5 + Random.Shared.NextDouble() * 9));
                        }
                    }
                    else if (case_ < 0.75)
                    {
                        // Headache
                        if (IsConscious && !C.GetBoolStatFast(BoolStat.Sedated))
                        {
                            C.SetSymptomTrueFast(Symptoms.Headache, "headache", (int)(6 + Random.Shared.NextDouble() * 8));
                        }
                    }
                    else
                    {
                        // Confusion
                        if (IsConscious)
                        {
                            C.SetSymptomTrueFast(Symptoms.Confusion, "confusion", (int)(6 + Random.Shared.NextDouble() * 8));
                        }
                    }
                }
            })
            .Build()
            );

        //TODO: make non real afflictions a thing

        //SymptomsToAdd["lockleftarm"] = new("lockleftarm", 0, 100, 0, AfflictionPriority.HIGH);
        //SymptomsToAdd["lockleftarm"].Real = false;
        //SymptomsToAdd["lockrightarm"] = new("lockrightarm", 0, 100, 0, AfflictionPriority.HIGH);
        //SymptomsToAdd["lockrightarm"].Real = false;
        //SymptomsToAdd["lockleftleg"] = new("lockleftleg", 0, 100, 0, AfflictionPriority.HIGH);
        //SymptomsToAdd["lockleftleg"].Real = false;
        //SymptomsToAdd["lockrightleg"] = new("lockrightleg", 0, 100, 0, AfflictionPriority.HIGH);
        //SymptomsToAdd["lockrightleg"].Real = false;

        AfflictionsToAdd.Add(
            builder.New("lockleftarm")
            .IsReal(false)
            .IsSymptom(true)
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("lockrightarm")
            .IsReal(false)
            .IsSymptom(true)
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("lockleftleg")
            .IsReal(false)
            .IsSymptom(true)
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("lockrightleg")
            .IsReal(false)
            .IsSymptom(true)
            .Build()
            );

        // Trigger Symptoms
        AfflictionsToAdd.Add(
            builder.New("triggersym_respiratoryarrest")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.TriggerSymRespiratoryArrest, ID) <= 0f) return;
                C.SetGlobalAfflictionFast(Slots.RespiratoryArrest, "respiratoryarrest", 100f);
            })
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("triggersym_seizure")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.TriggerSymSeizure, ID) <= 0f) return;
                C.SetGlobalAfflictionFast(Slots.Seizure, "seizure", 100f);
            })
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("triggersym_stroke")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.TriggerSymStroke, ID) <= 0f) return;
                C.SetGlobalAfflictionFast(Slots.Stroke, "stroke", 100f);
            })
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("triggersym_coma")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.TriggerSymComa, ID) <= 0f) return;
                C.SetGlobalAfflictionFast(Slots.Coma, "coma", 100f);
            })
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("triggersym_cardiacarrest")
            .IsSymptom(true)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (C.GetGlobalStrengthFast(Slots.TriggerSymCardiacArrest, ID) <= 0f) return;
                C.SetGlobalAfflictionFast(Slots.CardiacArrest, "cardiacarrest", 100f);
            })
            .Build()
            );

        // Inflammation
        // Type: Limb-specific
        // Caused by: Foreign Bodies, Infected Wounds
        // Effects: Fever
        AfflictionsToAdd.Add(
            builder.New("inflammation")
            .IsLimbSpecific(true)
            .IsSymptom(true)
            .SetStrengths(0,2,0)
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                float str = C.GetLimbStrengthFast(Slots.Inflammation, Limb, ID);

                if (str > 0f)
                {
                    C.SetLimbAfflictionFast(Slots.Inflammation, ID, Limb, str - (0.1f * dT));
                }
            })
            .Build()
            );

        // Spasms
        // Type: Symptom
        // Caused By: Seizure
        // Effects: Makes character twitch on the ground via XML.
        AfflictionsToAdd.Add(
            builder.New("spasm")
            .IsSymptom(true)
            .Build());


        // Laytable
        // Not constant; gets applied by other sources, removes itself however.
        // Type: Non-Limb Specific
        // Caused By: Laying on surgery table.
        // Effects: Additional healing.
        AfflictionsToAdd.Add(
            builder.New("laytable")
            .SetUpdateAction((C, ID, Limb, dT) =>
            {
                if (!NTConfig.Hot.SurgeryTableHealsMore)
                {
                    C.SetGlobalAfflictionFast(Slots.LayTable, ID, 0f);
                    return;
                }

                // Bed applies 45 strength and it decays by 20/s, so you need to lay down a bit. If you leave the bed it drops below this threshold and healing stops.
                if (C.GetGlobalStrengthFast(Slots.LayTable, ID) < 75f)
                {
                    return;
                }

                // Internal bleeding
                C.AddGlobalAfflictionFast(Slots.InternalBleeding, "internalbleeding", -0.015f * dT);

                // Heart damage
                C.AddGlobalAfflictionFast(Slots.HeartDamage, "heartdamage", -0.004f * dT);

                // Lung damage
                C.AddGlobalAfflictionFast(Slots.LungDamage, "lungdamage", -0.004f * dT);

                // Liver damage
                C.AddGlobalAfflictionFast(Slots.LiverDamage, "liverdamage", -0.004f * dT);

                // Kidney Damage
                float kidney = C.GetGlobalStrengthFast(Slots.KidneyDamage, "kidneydamage");
                if (kidney >= 51f || kidney < 50f)
                {
                    C.AddGlobalAfflictionFast(Slots.KidneyDamage, "kidneydamage", -0.004f * dT);
                }
            })
            .Build());

        // Matriarch Genes
        // Not constant; gets applied by other sources, removes itself however.
        // Type: Non-Limb Specific
        // Caused By: Having matriarch genes equipped.
        // Effects: Additional healing.
        AfflictionsToAdd.Add(
             builder.New("healdamage")
             .SetUpdateAction((C, ID, Limb, dT) =>
             {
                 if (!NTConfig.Hot.DoExtraMatriarchHealing)
                 {
                     return;
                 }

                 float str = C.GetGlobalStrengthFast(Slots.HealDamage, ID);

                 // Basegame healing is in linear blocks. We'll adjust dynamically instead.
                 float HealAmount = 0.0009f * str * dT;

                 C.AddGlobalAfflictionFast(Slots.InternalBleeding, "internalbleeding", -HealAmount);
                 C.AddGlobalAfflictionFast(Slots.HeartDamage, "heartdamage", -HealAmount);
                 C.AddGlobalAfflictionFast(Slots.LungDamage, "lungdamage", -HealAmount);
                 C.AddGlobalAfflictionFast(Slots.LiverDamage, "liverdamage", -HealAmount);

                 // Ensure we don't regenerate a dead kidney
                 float kidney = C.GetGlobalStrengthFast(Slots.KidneyDamage, "kidneydamage");
                 if (kidney >= 51f || kidney < 50f)
                 {
                     C.AddGlobalAfflictionFast(Slots.KidneyDamage, "kidneydamage", -HealAmount);
                 }
             })
             .Build());

        // Stretchers
        // Make you drag fast
        // Applied by items.
        AfflictionsToAdd.Add(
            builder.New("stretchers")
            .Build()
            );

        for (int i = 0; i < AfflictionsToAdd.Count; i++)
        {
            NTAfflictionPrefab prefab = AfflictionsToAdd[i];
            BuiltinConstKind kind = prefab.ID switch
            {
                "lungdamage" => BuiltinConstKind.LungDamage,
                "increasedheartrate" => BuiltinConstKind.IncreasedHeartrate,
                "heartdamage" => BuiltinConstKind.HeartDamage,
                "kidneydamage" => BuiltinConstKind.KidneyDamage,
                "liverdamage" => BuiltinConstKind.LiverDamage,
                "givein" => BuiltinConstKind.GiveIn,
                "lockedhands" => BuiltinConstKind.LockedHands,
                "neurotrauma" => BuiltinConstKind.Neurotrauma,
                "slowdown" => BuiltinConstKind.Slowdown,
                "stun" => BuiltinConstKind.Stun,
                "burnmanager" => BuiltinConstKind.BurnManager,
                "bloodpressure" => BuiltinConstKind.BloodPressure,
                "hypoxemia" => BuiltinConstKind.Hypoxemia,
                "immunity" => BuiltinConstKind.Immunity,
                "onwheelchair" => BuiltinConstKind.OnWheelchair,
                "forceprone" => BuiltinConstKind.ForceProne,
                _ => BuiltinConstKind.None,
            };

            if (kind != BuiltinConstKind.None)
            {
                prefab.BuiltinConstKind = (byte)kind;
                prefab.BuiltinDefaultAction = prefab.UpdateAction;
            }
            else
            {
                BuiltinActiveKind activeKind = prefab.ID switch
                {
                    "oxygenlow" => BuiltinActiveKind.OxygenLow,
                    "drunk" => BuiltinActiveKind.Drunk,
                    "radiationsickness" => BuiltinActiveKind.RadiationSickness,
                    "respiratoryarrest" => BuiltinActiveKind.RespiratoryArrest,
                    "fracturedribs" => BuiltinActiveKind.FracturedRibs,
                    "fracturedneck" => BuiltinActiveKind.FracturedNeck,
                    "fracturedskull" => BuiltinActiveKind.FracturedSkull,
                    "opiateoverdose" => BuiltinActiveKind.OpiateOverdose,
                    "tamponade" => BuiltinActiveKind.Tamponade,
                    "fibrillation" => BuiltinActiveKind.Fibrillation,
                    "cardiacarrest" => BuiltinActiveKind.CardiacArrest,
                    "infectedcavity" => BuiltinActiveKind.InfectedCavity,
                    "pneumothorax" => BuiltinActiveKind.Pneumothorax,
                    "luabotomy" => BuiltinActiveKind.Luabotomy,
                    "stasis" => BuiltinActiveKind.Stasis,
                    "opiatewithdrawal" => BuiltinActiveKind.OpiateWithdrawal,
                    "coma" => BuiltinActiveKind.Coma,
                    "afadrenaline" => BuiltinActiveKind.AfAdrenaline,
                    "afthiamine" => BuiltinActiveKind.AfThiamine,
                    "afantibiotics" => BuiltinActiveKind.AfAntibiotics,
                    "traumaticshock" => BuiltinActiveKind.TraumaticShock,
                    "internalbleeding" => BuiltinActiveKind.InternalBleeding,
                    "bonedamage" => BuiltinActiveKind.BoneDamage,
                    "suturedi" => BuiltinActiveKind.SuturedI,
                    "suturedw" => BuiltinActiveKind.SuturedW,
                    "bleeding" => BuiltinActiveKind.Bleeding,
                    "stimulatedbonegrowth" => BuiltinActiveKind.StimulatedBoneGrowth,
                    "fracturedextremity" => BuiltinActiveKind.FracturedExtremity,
                    "dislocation" => BuiltinActiveKind.Dislocation,
                    "tourniqueted" => BuiltinActiveKind.Tourniqueted,
                    "plastercast" => BuiltinActiveKind.PlasterCast,
                    "gangrene" => BuiltinActiveKind.Gangrene,
                    "bandaged" => BuiltinActiveKind.Bandaged,
                    "bandageddirty" => BuiltinActiveKind.BandagedDirty,
                    "iced" => BuiltinActiveKind.Iced,
                    "ointmented" => BuiltinActiveKind.Ointmented,
                    "infectedwound" => BuiltinActiveKind.InfectedWound,
                    "foreignbody" => BuiltinActiveKind.ForeignBody,
                    "burn" => BuiltinActiveKind.Burn,
                    "lacerations" => BuiltinActiveKind.Lacerations,
                    "gunshotwound" => BuiltinActiveKind.GunshotWound,
                    "explosiondamage" => BuiltinActiveKind.ExplosionDamage,
                    "bitewounds" => BuiltinActiveKind.BiteWounds,
                    "blunttrauma" => BuiltinActiveKind.BluntTrauma,
                    "internaldamage" => BuiltinActiveKind.InternalDamage,
                    "alkalosis" => BuiltinActiveKind.Alkalosis,
                    "acidosis" => BuiltinActiveKind.Acidosis,
                    "sepsis" => BuiltinActiveKind.Sepsis,
                    "vomiting" => BuiltinActiveKind.Vomiting,
                    "nausea_nt" => BuiltinActiveKind.NauseaNt,
                    "shortnessofbreath" => BuiltinActiveKind.ShortnessOfBreath,
                    "hyperventilation" => BuiltinActiveKind.Hyperventilation,
                    "hypoventilation" => BuiltinActiveKind.Hypoventilation,
                    "concussion" => BuiltinActiveKind.Concussion,
                    "inflammation" => BuiltinActiveKind.Inflammation,
                    "seizure" => BuiltinActiveKind.Seizure,
                    _ => BuiltinActiveKind.None,
                };

                if (activeKind != BuiltinActiveKind.None)
                {
                    prefab.BuiltinActiveKind = (byte)activeKind;
                    prefab.BuiltinDefaultAction = prefab.UpdateAction;
                }
            }
        }

        Initialization.NTAfflLoader.Registers(AfflictionsToAdd);
    }
}