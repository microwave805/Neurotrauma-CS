
using Barotrauma.Networking;

namespace Neurotrauma
{
    public static class SpeakAboutIssuesPatch
    {
        private readonly struct SpeakAfflictionEntry
        {
            public readonly string Identifier;
            public readonly float MinStrength;
            public readonly int VoiceLineCount;
            public readonly Identifier AfflictionId;
            public readonly Identifier DialogTag;

            public SpeakAfflictionEntry(string identifier, float minStrength, int voiceLineCount)
            {
                Identifier = identifier;
                MinStrength = minStrength;
                VoiceLineCount = voiceLineCount;
                AfflictionId = NTPerfCache.GetIdentifier(identifier);
                DialogTag = NTPerfCache.GetIdentifier($"{identifier}DialogSym");
            }
        }

        // A list that contains the Identifier of an affliction, the strength at which a character should report them, and the amount of unique voicelines.
        private static readonly List<SpeakAfflictionEntry> Afflictions = new()
        {
            // AffIdentifier                          MinStrength  #OfLines
            new("fracturedneck",        1f,        2),
            new("carotidarterialcut",   1f,        2),
            new("arterialcut",          1f,        2),
            new("vomitingblood",        1f,        3),
            new("paleskin",             1f,        2),
            new("confusion",            1f,        3),
            new("lightheadedness",      1f,        3),
            new("abdominalpain",        1f,        3),
            new("inflammation",         1f,        3),
            new("gangrene",             1f,        3),
            new("fever",                1f,        3),
            new("headache",             1f,        4),
            new("blurredvision",        1f,        3),
            new("fracturedribs",        10f,       3),
            new("fracturedskull",       10f,       3),
            new("fracturedextremity",   10f,       3),
            new("dislocation",          10f,       3),
            new("chestpain",            1f,        2),
            new("weakness",             1f,        2),
            new("sweating",             1f,        3),
            new("shortnessofbreath",    1f,        3),
            new("bloating",             1f,        2),
            new("legswelling",          1f,        2),
            new("craving",              1f,        2),
            new("palpitations",         1f,        3)
        };

        /// <summary>
        /// Registers an affliction (or updates its threshold/voiceline count if already present) for the NPC 'SpeakAboutIssues' Patch.
        /// </summary>
        /// <param name="Identifier"></param>
        /// <param name="MinStrength"></param>
        /// <param name="VoiceLineCount">How many numbered voicelines exist in the Localization File. Defaults to 1.</param>
        public static void AddAfflictionToSpeakAbout(string Identifier, float MinStrength, int VoiceLineCount = 1)
        {
            int existingIndex = -1;
            for (int i = 0; i < Afflictions.Count; i++)
            {
                if (Afflictions[i].Identifier == Identifier)
                {
                    existingIndex = i;
                    break;
                }
            }

            SpeakAfflictionEntry entry = new(Identifier, MinStrength, VoiceLineCount);

            // If it already exists, update the entry; else we add a new entry to the list.
            if (existingIndex >= 0)
            {
                Afflictions[existingIndex] = entry;
            }
            else
            {
                Afflictions.Add(entry);
            }
        }

        public static void Postfix_SpeakAboutIssues(HumanAIController __instance)
        {
            Character? character = __instance.Character;
            if (character == null || character.CharacterHealth == null) return;

            CharacterHealth charHealth = character.CharacterHealth;

            // Go over the List above and if a character has them, force them to play a voice line on the Radio.
            int count = Afflictions.Count;
            for (int i = 0; i < count; i++)
            {
                SpeakAfflictionEntry entry = Afflictions[i];
                Affliction? aff = NTPerfCache.GetAfflictionFast(charHealth, entry.AfflictionId);
                if (aff == null || aff.Strength < entry.MinStrength) continue;

                // Randomly pick a VoiceLine from Localization, based on the 'known' amount of them.
                int VoiceLineToSay = Rand.Range(1, entry.VoiceLineCount + 1);
                string LocalizationKey = $"npcdialogsym.{entry.Identifier}_{VoiceLineToSay}";
                string Message = TextManager.Get(LocalizationKey).Value;

                // If the rolled VoiceLine doesnt exist in this language, default to the first one (which SHOULD!! exist).
                if (string.IsNullOrEmpty(Message) && VoiceLineToSay != 1)
                {
                    LocalizationKey = $"npcdialogsym.{entry.Identifier}_1";
                    Message = TextManager.Get(LocalizationKey).Value;
                }

                // If the message is STILL empty then something went wrong!! Throw an error for that affliction.
                if (string.IsNullOrEmpty(Message))
                {
                    HF.PrintError($"NPC Voiceline for Affliction {entry.Identifier} was not found! Possibly empty localization?");
                    continue;
                }

                // Play the selected message on the Radio.
                ChatMessageType chatType = ChatMessage.CanUseRadio(character) ? ChatMessageType.Radio : ChatMessageType.Default;
                float IntervalBetweenSameMessage = 600f;
                int DelayBeforeSendingMessage = Rand.Range(0, 5);

                character.Speak(Message, chatType, DelayBeforeSendingMessage, entry.DialogTag, IntervalBetweenSameMessage);

                break;
            }
        }
    }
}