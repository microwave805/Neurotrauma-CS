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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.OxygenLow, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Drunk, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.RadiationSickness, ID, Limb, dT))
            .Build()); 

        // Respiratory Arrest
        // Not constant; gets applied by other sources, removes itself however.
        // Type: Non-Limb Specific, Interrim
        // Caused By: Lung Damage, TraumaShock, Neurotrauma, Hypoxemia, Opiate Overdose, Stasis, Morbusine Poisoning.
        // Effects: Oxygen Low, Acidosis.

        AfflictionsToAdd.Add(
            builder.New("respiratoryarrest")
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.RespiratoryArrest, ID, Limb, dT))
            .Build());

        // Rib Fractures
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Internal Wounds (DMG), Open Wounds (DMG), Bone Death.
        // Effects: Pneumothorax if not Bandaged (XML), Chest Pain.
        AfflictionsToAdd.Add(
            builder.New("fracturedribs")
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.FracturedRibs, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.FracturedNeck, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.FracturedSkull, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.OpiateOverdose, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.LungDamage, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Tamponade, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.IncreasedHeartrate, ID, Limb, dT))
            .Build()
            );

        // Fibrillation
        // Type: Non-Limb Specific, Mechanic
        // Not constant; gets applied by other sources.
        // Effects: Cardiac Arrest.
        AfflictionsToAdd.Add(
            builder.New("fibrillation")
            .SetPriority(AfflictionPriority.MEDIUM)
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Fibrillation, ID, Limb, dT))
            .Build()
            );

        // Cardiac Arrest
        // Type: Non-Limb Specific, Lethal
        // Not constant; gets applied by other sources.
        // Caused By: Heart Removed, Brain Removed, Heart Damage, Traumatic Shock, Coma, Hypoxemia, Fibrillation, Stasis.
        // Effects: Coma, Acidosis, Hypotension, Hypoxemia.
        AfflictionsToAdd.Add(
            builder.New("cardiacarrest")
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.CardiacArrest, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.InfectedCavity, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.HeartDamage, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.KidneyDamage, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.LiverDamage, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Pneumothorax, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Luabotomy, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.GiveIn, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Stasis, ID, Limb, dT))
            .Build()
        );

        // Locked Hands
        // Constant; too complicated otherwise.
        // Type: Functionality
        // Effects: Prevent usage of the left/right arms when triggered.
        AfflictionsToAdd.Add(
            builder.New("lockedhands")
            .IsConst(true)
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.LockedHands, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.OpiateWithdrawal, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.Neurotrauma, ID, Limb, dT))
            .Build()
            );

        // Seizure
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Stroke, Acidosis, Alkalosis, Withdrawal, Opiate Overdose, Anesthesia, Radiation Sickness
        // Effects: Unconsciousness, Spasms
        AfflictionsToAdd.Add(
            builder.New("seizure")
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Seizure, ID, Limb, dT))
            .Build()
            );

        // Coma
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Stroke, Cardiac Arrest, High Acidosis, Morbusine Poisoning, Naloxone fail.
        // Effects: Cardiac Arrest, Unconsciousness.
        AfflictionsToAdd.Add(
            builder.New("coma")
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Coma, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.AfAdrenaline, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.AfThiamine, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.AfAntibiotics, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.TraumaticShock, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.InternalBleeding, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.BoneDamage, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.Slowdown, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.Stun, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.SuturedI, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.SuturedW, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Bleeding, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.StimulatedBoneGrowth, ID, Limb, dT))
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
           .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.FracturedExtremity, ID, Limb, dT))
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
           .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Dislocation, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Tourniqueted, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.PlasterCast, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Gangrene, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Bandaged, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.BandagedDirty, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Iced, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Ointmented, ID, Limb, dT))
            .Build()
            );

        AfflictionsToAdd.Add(
            builder.New("infectedwound")
            .IsLimbSpecific(true)
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.InfectedWound, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.ForeignBody, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Burn, ID, Limb, dT))
            .Build()
            );

        // Burn manager
        Action<NTHuman, string, LimbType, float> burnManagerAction = static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.BurnManager, ID, Limb, dT);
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Lacerations, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.GunshotWound, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.ExplosionDamage, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.BiteWounds, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.BluntTrauma, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.InternalDamage, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.BloodPressure, ID, Limb, dT))
            .Build());

        // Hypoxemia
        // Constant, too complicated otherwise
        // Type: Blood Affliction
        // Caused By: Oxygen Low, Blood Loss.
        // Effects: Changes Blood Pressure, Specific Organ Damage (requires them to be Constant).
        AfflictionsToAdd.Add(
            builder.New("hypoxemia")
            .IsConst(true)
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.Hypoxemia, ID, Limb, dT))
            .Build());

        // Alkalosis
        // Not constant; gets applied by other sources.
        // Type: Blood
        // Caused By: Hyperventilation, Vomiting, Blood Pack items.
        // Effects: Seizures, Palpitations.
        AfflictionsToAdd.Add(
            builder.New("alkalosis")
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Alkalosis, ID, Limb, dT))
            .Build()
            );


        // Acidosis
        // Not constant; gets applied by other sources.
        // Type: Blood
        // Caused By: Hypoventilation, Respiratory Arrest, Cardiac Arrest, Kidney Damage, Saline, Blood Pack items.
        // Effects: Seizures, Coma, Increased Heartrate, Fibrillation, Headache, Confusion, Weakness.
        AfflictionsToAdd.Add(
            builder.New("acidosis")
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Acidosis, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Sepsis, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.Immunity, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Vomiting, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.NauseaNt, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.ShortnessOfBreath, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.OnWheelchair, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinConst(BuiltinConstKind.ForceProne, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Hyperventilation, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Hypoventilation, ID, Limb, dT))
            .Build());

        // Concussion
        // Not constant; gets applied by other sources.
        // Type: Non-Limb Specific
        // Caused By: Head trauma.
        // Effects: Nausea, Blurred Vision, Headache, Confusion (random).
        AfflictionsToAdd.Add(
            builder.New("concussion")
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Concussion, ID, Limb, dT))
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
            .SetUpdateAction(static (C, ID, Limb, dT) => C.InvokeBuiltinActive(BuiltinActiveKind.Inflammation, ID, Limb, dT))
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