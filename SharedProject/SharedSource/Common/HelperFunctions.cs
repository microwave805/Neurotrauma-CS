using Barotrauma.Networking;
using MoonSharp.Interpreter;
using System.Xml.Linq;
using static Barotrauma.CharacterHealth;
using static System.Math;

namespace Neurotrauma
{
    /// <summary>
    /// A library used by NT and C# Addons.
    /// Provides helpful methods that deal with a multitude of things.
    /// Afflictions, Stats, Utility, Addons, Inventory and more.
    /// </summary>
    public static class HF // The HelperFunctions class
    {
        private static readonly Random Random = new Random();

        // All Extremity LimbTypes
        public static readonly List<LimbType> ArmsLegsToCheck = [LimbType.LeftArm, LimbType.RightArm, LimbType.LeftLeg, LimbType.RightLeg];

        // All Leg LimbTypes
        public static readonly List<LimbType> LegsToCheck = [LimbType.LeftLeg, LimbType.RightLeg];

        // All Arm LimbTypes
        public static readonly List<LimbType> ArmsToCheck = [LimbType.LeftArm, LimbType.RightArm];

        // All Prosthetic Slots
        public static readonly List<InvSlotType> ProstheticSlotTypes = [InvSlotType.LeftHandProsthetic, InvSlotType.RightHandProsthetic, InvSlotType.LeftLegProsthetic, InvSlotType.RightLegProsthetic];

        // All HealthUI Limbs
        public static readonly List<LimbType> LimbsToCheck = [LimbType.LeftArm, LimbType.RightArm, LimbType.LeftLeg, LimbType.RightLeg, LimbType.Torso, LimbType.Head];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsAmputatableLimb(LimbType limb)
        {
            return limb is LimbType.LeftArm or LimbType.RightArm or LimbType.LeftLeg or LimbType.RightLeg or LimbType.Head;
        }


        // Limb Dictionaries
        public static readonly Dictionary<LimbType, string> StringLimbsToCheck = new Dictionary<LimbType, string>()
        {
            { LimbType.LeftArm, "LeftArm" },
            { LimbType.RightArm, "RightArm" },
            { LimbType.LeftLeg, "LeftLeg" },
            { LimbType.RightLeg, "RightLeg" },
            { LimbType.Torso, "Torso" },
            { LimbType.Head, "Head" }
        };

        public static readonly Dictionary<LimbType, string> ShortHandLimbsToCheck = new Dictionary<LimbType, string>()
        {
            { LimbType.LeftArm, "la" },
            { LimbType.RightArm, "ra" },
            { LimbType.LeftLeg, "ll" },
            { LimbType.RightLeg, "rl" },
            { LimbType.Torso, "t" },
            { LimbType.Head, "h" }
        };

        public static readonly Dictionary<LimbType, double> DefaultLimbAffStrengths = new Dictionary<LimbType, double>()
        {
            { LimbType.Head, 0 },
            { LimbType.Torso, 0 },
            { LimbType.LeftArm, 0 },
            { LimbType.RightArm, 0 },
            { LimbType.LeftLeg, 0 },
            { LimbType.RightLeg, 0 }
        };

        public static readonly Dictionary<LimbType, int> DefaultLimbSymUpdateTime = new Dictionary<LimbType, int>()
        {
            { LimbType.Head, 0 },
            { LimbType.Torso, 0 },
            { LimbType.LeftArm, 0 },
            { LimbType.RightArm, 0 },
            { LimbType.LeftLeg, 0 },
            { LimbType.RightLeg, 0 }
        };

        // Determine the Prosthetic Inventory Slot from the respective LimbType
        public static InvSlotType LimbToProstheticSlot(LimbType limb) => limb switch
        {
            LimbType.LeftLeg => InvSlotType.LeftLegProsthetic,
            LimbType.RightLeg => InvSlotType.RightLegProsthetic,
            LimbType.LeftArm => InvSlotType.LeftHandProsthetic,
            LimbType.RightArm => InvSlotType.RightHandProsthetic,
            _ => InvSlotType.None
        };

        // Determine the LimbType from the respective Prosthetic Inventory Slot
        public static LimbType ProstheticSlotToLimb(InvSlotType slot) => slot switch
        {
            InvSlotType.LeftLegProsthetic => LimbType.LeftLeg,
            InvSlotType.RightLegProsthetic => LimbType.RightLeg,
            InvSlotType.LeftHandProsthetic => LimbType.LeftHand,
            InvSlotType.RightHandProsthetic => LimbType.RightHand,
            _ => LimbType.None
        };

        /// <summary>
        /// Returns the limb of a character given the LimbType.
        /// </summary>
        /// <param name="Character">Character to check.</param>
        /// <param name="GivenLimbType">LimbType to check.</param>
        /// <returns>The given limb on a character, else null.</returns>
        public static Limb GetCharacterLimb(Character Character, LimbType GivenLimbType)
        {
            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                return activeHuman.GetCachedLimb(GivenLimbType, excludeSevered: true)!;
            }

            return Character.AnimController.GetLimb(GivenLimbType);
        }

        /// <summary>
        /// Converts a limbtype into it's more common type. I.E LeftHand becomes LeftArm and RightFoot becomes RightArm. So on so forth.
        /// </summary>
        /// <param name="GivenLimbType">LimbType to check.</param>
        /// <returns>One of the Left/Right, Arm/Leg or Head/Torso Limbs.</returns>
        public static LimbType NormalizeLimbType(LimbType GivenLimbType) // Our beloved one and only normalize limb type.
        {
            return NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);
        }

        /// <summary>
        /// Shorthand method for lua's wait function
        /// </summary>
        /// <param name="method"></param>
        /// <param name="msDelay"></param>
        public static void Wait(Action method, int msDelay)
        {
            LuaCsSetup.Instance.Timer.Wait((params object[] _) => {
                method.Invoke();
            }, msDelay);
        }

        /// <summary>
        /// Converts our limbtype into a string.
        /// </summary>
        /// <param name="GivenLimbType">LimbType to check.</param>
        /// <returns>A LimbType as a string, else null.</returns>
        public static string ?LimbToString(LimbType GivenLimbType)
        {
            LimbType NormalizedLimb = NormalizeLimbType(GivenLimbType);
            StringLimbsToCheck.TryGetValue(NormalizedLimb, out string ?Value);
            return Value;
        }

        /// <summary>
        /// Validates if a string Identifier is valid for a search.
        /// </summary>
        /// <param name="Identifier">Any identifier that needs to be checked.</param>
        /// <returns>True if the Identifier is valid, else False.</returns>
        public static bool IsValidIdentifier(string Identifier)
        {
            return !(Identifier == null || Identifier == "");
        }

        /// <summary>
        /// Converts our affliction ID into an affliction with our limb prefix.
        /// </summary>
        /// <param name="GivenLimbType">LimbType to convert to a prefix.</param>
        /// <param name="Identifier">Affliction Identifier to append to a limb prefix.</param>
        /// <returns>A concatenated string composed of the limb and the affliction identifier, else null.</returns>
        public static string ?CreateLimbAfflictionID(LimbType GivenLimbType, string Identifier)
        {
            GivenLimbType = NormalizeLimbType(GivenLimbType);

            if (!ShortHandLimbsToCheck.TryGetValue(GivenLimbType, out string ?Value))
            {
                return null;
            }

            return $"{Value}_{Identifier}";
        }

        /// <summary>
        /// Checks our limb to see if it's an extremity.
        /// </summary>
        /// <param name="GivenLimbType">LimbType to check.</param>
        /// <returns>True if it is an extremity, else False.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool LimbIsExtremity(LimbType GivenLimbType)
        {
            return GivenLimbType != LimbType.Torso && GivenLimbType != LimbType.Head;
        }

        internal static bool HasPendingDeferredWork;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void UpdateHasPendingDeferredWork()
        {
            HasPendingDeferredWork = pendingArmLocks.Count > 0
                || pendingPositionItemSpawns.Count > 0
                || pendingCharacterItemSpawns.Count > 0;
        }

        private static readonly Identifier ArmLockId = NTPerfCache.GetIdentifier("armlock");
        private static readonly HashSet<(Character Character, bool IsLeft)> pendingArmLocks = new();
        private static readonly List<(Character Character, bool IsLeft)> pendingArmLocksDrain = new();

        internal static void FlushPendingArmLocks()
        {
            if (pendingArmLocks.Count == 0 || Entity.Spawner == null)
            {
                return;
            }

            pendingArmLocksDrain.Clear();
            foreach ((Character Character, bool IsLeft) entry in pendingArmLocks)
            {
                pendingArmLocksDrain.Add(entry);
            }
            pendingArmLocks.Clear();

            for (int i = 0; i < pendingArmLocksDrain.Count; i++)
            {
                (Character character, bool isLeft) = pendingArmLocksDrain[i];
                if (!IsCharacterValid(character) || character.IsDead)
                {
                    continue;
                }

                ForceArmLock(character, isLeft ? "LeftArm" : "RightArm");
            }

            pendingArmLocksDrain.Clear();
            UpdateHasPendingDeferredWork();
        }

        internal static void ClearPendingArmLocks()
        {
            if (pendingArmLocks.Count > 0)
            {
                pendingArmLocks.Clear();
            }
            UpdateHasPendingDeferredWork();
        }

        /// <summary>
        /// Locks an Arm by force-occupying that inventory slot.
        /// </summary>
        /// <param name="Character">The character whose arm to lock.</param>
        /// <param name="ArmToLock">The arm to lock, either "LeftArm" or "RightArm".</param>
        public static void ForceArmLock(Character Character, string ArmToLock)
        {
            // In Multiplayer, only run on the host.
#if CLIENT
                if (GameMain.IsMultiplayer)
                {
                    return;
                }
#endif

            if (!IsCharacterValid(Character) || Character.IsDead)
            {
                return;
            }

            // Safety check!
            if (ArmToLock != "LeftArm" && ArmToLock != "RightArm")
            {
                return;
            }

            // Determine which Arm should be locked, then set the Inventory Slot accordingly.
            bool IsLeft = ArmToLock == "LeftArm";

            if (Entity.Spawner == null)
            {
                pendingArmLocks.Add((Character, IsLeft));
                HasPendingDeferredWork = true;
                return;
            }

            if (Character.Inventory == null)
            {
                return;
            }

            int HandIndex = IsLeft ? 5 : 6;
            InvSlotType Slot = IsLeft ? InvSlotType.LeftHand : InvSlotType.RightHand;

            // Drop the previously held item.
            Item PrevItem = Character.Inventory.GetItemAt(HandIndex);

            if (PrevItem != null)
            {
                PrevItem.Drop(Character, true);
            }

            LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
            {
                if (!IsCharacterValid(Character) || Character.IsDead || Entity.Spawner == null)
                {
                    return;
                }

                ItemPrefab ArmLock = ItemPrefab.Find(null, ArmLockId);

                Entity.Spawner.AddItemToSpawnQueue(ArmLock, Character.WorldPosition, null, null, (Item spawnedItem) =>
                {
                    if (IsCharacterValid(Character) && Character.Inventory != null)
                    {
                        Character.Inventory.TryPutItem(spawnedItem, null, [Slot]);
                    }
                });
            }, 35);

            return;
        }

        /// <summary>
        /// Returns the damage resistance to an affliction for a Character.
        /// </summary>
        /// <param name="Character">Character to check for resistances.</param>
        /// <param name="Identifier">Affliction Identifier whose resistance we want checked.</param>
        /// <param name="GivenLimbType">LimbType to check in case of limb-specific resistances.</param>
        /// <returns></returns>
        public static float GetResistance(Character Character, string Identifier, LimbType GivenLimbType = LimbType.Torso) // Only returns health Resistance
        {
            NTPerfCache.TryGetStringAfflictionEntry(Identifier, out NTPerfCache.StringAfflictionEntry entry);
            AfflictionPrefab Prefab = entry.Prefab ?? AfflictionPrefab.Prefabs[entry.Identifier];
            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                return activeHuman.GetResistanceInCycle(Character.CharacterHealth, Prefab, GivenLimbType);
            }

            return NTPerfCache.GetResistanceFast(Character.CharacterHealth, Prefab, GivenLimbType);
        }

        /// <summary>
        /// Returns the damage resistance to an affliction present on an Item.
        /// </summary>
        /// <param name="Item">The item to check for resistances.</param>
        /// <param name="ResistanceID">The identifier of the Resistance we're checking for.</param>
        /// <returns>Actual damage multiplier for a type of resistance, else 1.</returns>
        public static float GetItemAfflictionResistance(Barotrauma.Item Item, string ResistanceID) // I thought this was a useful helper function. Credit to Antinous for the original method.
        {
            IEnumerable<ContentXElement> ItemElements = Item.Prefab.ConfigElement.Elements();
            foreach (ContentXElement ItemElement in ItemElements) // Iterate through our elements to find "Wearable"
            {
                if (ItemElement.Name == "Wearable")
                {
                    foreach (XElement Element in ItemElement.Elements())
                    {
                        if (Element.Name == "damagemodifier")
                        {
                            string Afflictions = Element.GetAttributeString("afflictiontypes", "").ToLower();
                            if (Afflictions.Contains(ResistanceID))
                            {
                                return (float)Convert.ToDouble(Element.GetAttributeString("damagemultiplier", "1"));
                            }
                        }
                    }
                }
            }
            return 1; // Womp Womp
        }

        /// <summary>
        /// Returns the depth of an item in the world; not to be confused with Sprite Depth.
        /// </summary>
        /// <param name="Item">Item to check.</param>
        /// <returns>Y-coordinate value of the given item</returns>
        public static float FindDepth(Barotrauma.Item Item)
        {
            return Level.Loaded.GetRealWorldDepth(Item.WorldPosition.Y);
        }

        /// <summary>
        /// Checks a character's inventory for a Barotrauma Item in a specific slot returns it.
        /// <para>If you want the Item Identifier, use GetCharacterInventorySlotIdentifier instead.</para>
        /// <para>Premade functions exist for Outer-, Head- and Innerwear; GetItemIn(LeftHand/RightHand/OuterWear/InnerWear/HeadWear/HeadSet) respectively.</para>
        /// </summary>
        /// <param name="Character">Character whose inventory to check.</param>
        /// <param name="Slot">Inventory slot index number.</param>
        /// <returns>The Item if present, else null.</returns>
        public static Barotrauma.Item GetCharacterInventorySlot(Character Character, int Slot)
        {
            return Character.Inventory.GetItemAt(Slot);
        }

        /// <summary>
        /// Checks the Right Hand inventory slot of a character for an item.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>The item if present, else null.</returns>
        public static Barotrauma.Item GetItemInRightHand(Character Character)
        {
            return GetCharacterInventorySlot(Character, 6);
        }

        /// <summary>
        /// Checks the Left Hand inventory slot of a character for an item.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>The item if present, else null.</returns>
        public static Barotrauma.Item GetItemInLeftHand(Character Character)
        {
            return GetCharacterInventorySlot(Character, 5);
        }

        /// <summary>
        /// Checks the Outerwear inventory slot of a character for an item.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>The item if present, else null.</returns>
        public static Barotrauma.Item GetItemInOuterWear(Character Character)
        {
            return GetCharacterInventorySlot(Character, 4);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        internal static Item? GetItemInOuterWearFast(Character? character)
        {
            if (character?.Inventory is CharacterInventory ci
                && ci.slots != null
                && ci.SlotTypes != null
                && ci.SlotTypes.Length > 4
                && ci.SlotTypes[4] == InvSlotType.OuterClothes
                && ci.slots.Length > 4)
            {
                var slot = ci.slots[4];
                if (slot != null && slot.items.Count > 0)
                {
                    return slot.items[0];
                }
                return null;
            }

            return character?.Inventory != null ? GetItemInOuterWear(character) : null;
        }

        /// <summary>
        /// Checks the InnerWear inventory slot of a character for an item.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>The item if present, else null.</returns>
        public static Barotrauma.Item GetItemInInnerWear(Character Character)
        {
            return GetCharacterInventorySlot(Character, 3);
        }

        /// <summary>
        /// Checks the HeadWear inventory slot of a character for an item.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>The item if present, else null.</returns>
        public static Barotrauma.Item GetItemInHeadWear(Character Character)
        {
            return GetCharacterInventorySlot(Character, 2);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        internal static Item? GetItemInHeadWearFast(Character? character)
        {
            if (character?.Inventory is CharacterInventory ci
                && ci.slots != null
                && ci.SlotTypes != null
                && ci.SlotTypes.Length > 2
                && ci.SlotTypes[2] == InvSlotType.Head
                && ci.slots.Length > 2)
            {
                var slot = ci.slots[2];
                if (slot != null && slot.items.Count > 0)
                {
                    return slot.items[0];
                }
                return null;
            }

            return character?.Inventory != null ? GetItemInHeadWear(character) : null;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        internal static Item? GetItemInProstheticSlotFast(Character? character, InvSlotType prostheticSlot)
        {
            if (prostheticSlot == InvSlotType.None)
            {
                return null;
            }

            if (character?.Inventory is CharacterInventory ci && ci.slots != null && ci.SlotTypes != null)
            {
                InvSlotType[] slotTypes = ci.SlotTypes;
                Inventory.ItemSlot[] slots = ci.slots;
                int len = slotTypes.Length < slots.Length ? slotTypes.Length : slots.Length;
                for (int i = len - 1; i >= 0; i--)
                {
                    if (slotTypes[i] == prostheticSlot)
                    {
                        Inventory.ItemSlot? slot = slots[i];
                        if (slot != null && slot.items.Count > 0)
                        {
                            return slot.items[0];
                        }
                        return null;
                    }
                }
                return null;
            }

            return character?.Inventory?.GetItemInLimbSlot(prostheticSlot);
        }

        /// <summary>
        /// Checks the HeadSet inventory slot of a character for an item.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>The item if present, else null.</returns>
        public static Barotrauma.Item GetItemInHeadSet(Character Character)
        {
            return GetCharacterInventorySlot(Character, 1);
        }

        /// <summary>
        /// Checks a character's inventory for a Barotrauma Item in a specific slot and returns the Identifier.
        /// <para>If you want the item itself, use GetCharacterInventorySlot instead.</para>
        /// <para>Premade functions exist for Outer-, Head- and Innerwear; Get(Outer/Head/Inner)WearIdentifier respectively.</para>
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <param name="Slot">Inventory slot index number.</param>
        /// <returns>Item Identifier, else 'null' as a string.</returns>
        public static string GetCharacterInventorySlotIdentifier(Character Character, int Slot)
        {
            Barotrauma.Item Item = GetCharacterInventorySlot(Character, Slot);
            if (Item == null)
            {
                return "null";
            }

            return Item.Prefab.Identifier.Value;
        }

        /// <summary>
        /// Checks the OuterWear inventory slot of a character for an item and pulls its identifier.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>The Item's Identifier if present, else 'null' as a string.</returns>
        public static string GetOuterWearIdentifier(Character Character)
        {
            return GetCharacterInventorySlotIdentifier(Character, 4);
        }

        /// <summary>
        /// Checks the InnerWear inventory slot of a character for an item and pulls its identifier.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>The Item's Identifier if present, else 'null' as a string.</returns>
        public static string GetInnerWearIdentifier(Character Character)
        {
            return GetCharacterInventorySlotIdentifier(Character, 3);
        }

        /// <summary>
        /// Checks the HeadWear inventory slot of a character for an item and pulls its identifier.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>The Item's Identifier if present, else 'null' as a string.</returns>
        public static string GetHeadWearIdentifier(Character Character)
        {
            return GetCharacterInventorySlotIdentifier(Character, 2);
        }

        /// <summary>
        /// Prints a message in the chatbox for a client.
        /// </summary>
        /// <param name="Client">The client to whom the message should be sent.</param>
        /// <param name="Message">The actual message to send.</param>
        /// <param name="Color">Color that the message should be.</param>
        public static void DMClient(Client ?Client, string Message, Color? Color)
        {
            var chatMessage = ChatMessage.Create("", Message, ChatMessageType.Server, null);
            if (Color.HasValue) chatMessage.Color = Color.Value;

#if SERVER
            if (Client == null) return;

            LuaGame.SendDirectChatMessage(chatMessage, Client);

#else
            if (GameMain.IsMultiplayer)
            {
                GameMain.Client?.AddChatMessage(chatMessage);
            }
            else if (GameMain.GameSession?.CrewManager != null)
            {
                GameMain.GameSession.CrewManager.AddSinglePlayerChatMessage("", chatMessage.Text, ChatMessageType.Server, Character.Controlled);
            }
#endif
        }

        /// <summary>
        /// // Pulls a ConfigData entry that holds an RGB value, and turns it into a color.
        /// </summary>
        /// <param name="ConfigKey">Identifier corresponding to a config entry, specifically one with comma-seperated RGB values.</param>
        /// <returns>RGB color value.</returns>
        public static Color GetColorFromConfigEntry(string ConfigEntry)
        {
            List<string> rgbList = NTConfig.Get(ConfigEntry, []);
            if (rgbList == null || rgbList.Count == 0) return new Color(127, 255, 255);

            var rgbString = rgbList[0];
            var rgb = rgbString.Split(',');

            if (rgb.Length < 3)
            {
                return new Color(127, 255, 255);
            }

            return new Color(byte.Parse(rgb[0]), byte.Parse(rgb[1]), byte.Parse(rgb[2])
            );
        }

        /// <summary>
        /// Returns the Length / Magnitude of a Vector2.
        /// </summary>
        /// <param name="Vector">Vector whose length needs to be known.</param>
        /// <returns>Length / Magnitude value, else null.</returns>
        public static double Magnitude(Vector2 Vector)
        {
            return (double)Vector.Length();
        }

        /// <summary>
        /// Returns an unrounded, random number within a specific range.
        /// </summary>
        /// <param name="Min">Minimum value</param>
        /// <param name="Max">Maximum value</param>
        /// <returns>Float within the given range.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static float RandomRange(float Min, float Max)
        {
            return Min + (float)Random.NextDouble() * (Max - Min);
        }

        /// <summary>
        /// Determines whether or not a 'chance' check passed.
        /// </summary>
        /// <param name="Chance">Numerical value to denote chance; i.e. 0.5 = 50%.</param>
        /// <returns>True if the chance check passed; else False.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static bool Chance(float Chance)
        {
            return Random.NextDouble() < Chance;
        }

        /// <summary>
        /// Converts a boolean into the Out parameter if true, else 0.
        /// </summary>
        /// <param name="Value"></param>
        /// <param name="Out"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static float BoolToNum(bool Value, float Out = 1)
        {
            return Value ? Out : 0f;
        }

        /// <summary>
        /// Checks if the game is currently paused. Multiplayer instances can never be paused.
        /// </summary>
        /// <returns>True if the game is paused, else False.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool GameIsPaused()
        {
#if SERVER
            return false;
#else
            return GameMain.Instance.Paused;
#endif
        }

        /// <summary>
        /// Checkes to see if a level is running.
        /// </summary>
        /// <returns>True if in a level, else false.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool InGame()
        {
#if SERVER
            if (GameMain.Server == null) return false;
            return GameMain.Server.GameStarted;
#elif SHARED
            return LuaGame.RoundStarted;
#endif
            if (GameMain.GameSession == null) return false;
            return GameMain.GameSession.IsRunning;
        }

        /// <summary>
        /// Checks to see if a game is Multiplayer.
        /// </summary>
        /// <returns>True if Multiplayer, else False.</returns>
        public static bool GameIsMultiplayer()
        {
            return GameMain.IsMultiplayer;
        }

        /// <summary>
        /// Checks to see if a game is Singleplayer.
        /// </summary>
        /// <returns>True if Singleplayer, else False.</returns>
        public static bool GameIsSingleplayer()
        {
            return GameMain.IsSingleplayer;
        }

        public static bool IsMain()
        {
#if SERVER
            return true;
#else
            if (GameIsSingleplayer())
            {
                return true;
            }
            else
            {
                return false;
            }
#endif
        }

        /// <summary>
        /// Gives an item to a character at a specific condition.
        /// </summary>
        /// <param name="Character">The character who will recieve the item.</param>
        /// <param name="ItemIdentifier">The identifier for the item to give.</param>
        /// <param name="Condition">The condition at which the item should be given.</param>
        public static void GiveItem(Character Character, string ItemIdentifier, float Condition = 100)
        {
            // HostSide Only
#if CLIENT
                if (HF.GameIsMultiplayer()) return;
#endif

            if (Entity.Spawner == null)
            {
                LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
                {
                    GiveItem(Character, ItemIdentifier, Condition);
                }, 35);

                return;
            }

            LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
            {
                ItemPrefab prefab = ItemPrefab.Find(null, ItemIdentifier.ToIdentifier());
                Entity.Spawner.AddItemToSpawnQueue(prefab, Character.WorldPosition, null, null, item =>
                {
                    item.Condition = Condition;
                    Character.Inventory.TryPutItem(item, null, [InvSlotType.Any]);
                });
            }, 35);

            return;
        }

        /// <summary>
        /// Spawns an item that runs a function on spawn-in.
        /// </summary>
        /// <param name="ItemIdentifier">The identifier for the item to spawn.</param>
        /// <param name="Inventory">The inventory in which to spawn the item.</param>
        /// <param name="Slot">The slot in which to put the item.</param>
        /// <param name="Position">The position in the world where to spawn the item.</param>
        /// <param name="Function">The function to run when the item is spawned.</param>
        /// <param name="Parameters">The parameters for the function used by the item.</param>
        public static void SpawnItemPlusFunction(string ItemIdentifier, Inventory Inventory, InvSlotType Slot, Vector2 Position, LuaCsAction ?Function, params object[] Parameters)
        {
#if CLIENT
                if (HF.GameIsMultiplayer()) return;
#endif

            if (Entity.Spawner == null)
            {
                LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
                {
                    SpawnItemPlusFunction(ItemIdentifier, Inventory, Slot, Position, Function, Parameters);
                }, 35);

                return;
            }

            LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
            {
                ItemPrefab prefab = ItemPrefab.Find(null, ItemIdentifier.ToIdentifier());

                Entity.Spawner.AddItemToSpawnQueue(prefab, Position, null, null, item =>
                {
                    if (Inventory != null)
                    {
                        Inventory.TryPutItem(item, null, [Slot], true, true);
                    }

                    // Not so sure on this part tbh - Lukako
                    object[] args = Parameters
                        .Concat(new object[] { item })
                        .ToArray();
                    Function?.Invoke(args);
                });

            }, 35);
        }

        /// <summary>
        /// Gives an item to a specified character, and takes a function to run on spawn.
        /// </summary>
        /// <param name="ItemIdentifier">The identifier for the item to give.</param>
        /// <param name="Character">The character to which the item should be given.</param>
        /// <param name="Function">The function to run when the item is spawned.</param>
        /// <param name="Parameters">The parameters for the function used by the item.</param>
        public static void GiveItemPlusFunction(string ItemIdentifier, Character Character, LuaCsAction Function, params object[] Parameters)
        {
#if CLIENT
                if (HF.GameIsMultiplayer()) return;
#endif

            if (Entity.Spawner == null)
            {
                LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
                {
                    GiveItemPlusFunction(ItemIdentifier, Character, Function, Parameters);
                }, 35);

                return;
            }

            LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
            {
                ItemPrefab prefab = ItemPrefab.Find(null, ItemIdentifier.ToIdentifier());

                Entity.Spawner.AddItemToSpawnQueue(prefab, Character.WorldPosition, null, null, item =>
                {
                    if (Character?.Inventory != null)
                    {
                        Character.Inventory.TryPutItem(item, null, [InvSlotType.Any]);
                    }

                    object[] args = Parameters
                        .Concat(new object[] { item })
                        .ToArray();

                    Function?.Invoke(args);
                });

            }, 35);
        }

        private readonly struct PendingCharacterItemSpawn
        {
            public readonly string ItemIdentifier;
            public readonly Character Target;

            public PendingCharacterItemSpawn(string itemIdentifier, Character target)
            {
                ItemIdentifier = itemIdentifier;
                Target = target;
            }
        }

        private static readonly List<(string ItemIdentifier, Vector2 Position)> pendingPositionItemSpawns = new();
        private static readonly List<(string ItemIdentifier, Vector2 Position)> pendingPositionItemSpawnsDrain = new();
        private static readonly List<PendingCharacterItemSpawn> pendingCharacterItemSpawns = new(4);
        private static readonly List<PendingCharacterItemSpawn> pendingCharacterItemSpawnsDrain = new(4);

        internal static void FlushPendingItemSpawns()
        {
            if (Entity.Spawner == null)
            {
                return;
            }

            if (pendingPositionItemSpawns.Count > 0)
            {
                pendingPositionItemSpawnsDrain.Clear();
                pendingPositionItemSpawnsDrain.AddRange(pendingPositionItemSpawns);
                pendingPositionItemSpawns.Clear();

                for (int i = 0; i < pendingPositionItemSpawnsDrain.Count; i++)
                {
                    (string itemId, Vector2 pos) = pendingPositionItemSpawnsDrain[i];
                    SpawnItemAt(itemId, pos);
                }

                pendingPositionItemSpawnsDrain.Clear();
            }

            if (pendingCharacterItemSpawns.Count > 0)
            {
                pendingCharacterItemSpawnsDrain.Clear();
                pendingCharacterItemSpawnsDrain.AddRange(pendingCharacterItemSpawns);
                pendingCharacterItemSpawns.Clear();

                for (int i = 0; i < pendingCharacterItemSpawnsDrain.Count; i++)
                {
                    PendingCharacterItemSpawn entry = pendingCharacterItemSpawnsDrain[i];
                    if (entry.Target != null && !entry.Target.Removed && !entry.Target.IdFreed)
                    {
                        SpawnItemAt(entry.ItemIdentifier, entry.Target.WorldPosition);
                    }
                }

                pendingCharacterItemSpawnsDrain.Clear();
            }

            UpdateHasPendingDeferredWork();
        }

        internal static void ClearPendingItemSpawns()
        {
            if (pendingPositionItemSpawns.Count > 0)
            {
                pendingPositionItemSpawns.Clear();
            }
            if (pendingCharacterItemSpawns.Count > 0)
            {
                pendingCharacterItemSpawns.Clear();
            }
            ClearRecentAmputations();
            UpdateHasPendingDeferredWork();
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        internal static void SpawnItemAtCharacter(string itemIdentifier, Character target)
        {
#if CLIENT
            if (HF.GameIsMultiplayer()) return;
#endif

            if (Entity.Spawner == null)
            {
                pendingCharacterItemSpawns.Add(new PendingCharacterItemSpawn(itemIdentifier, target));
                HasPendingDeferredWork = true;
                return;
            }

            SpawnItemAt(itemIdentifier, target.WorldPosition);
        }

        /// <summary>
        /// Spawns an item at a given position.
        /// </summary>
        /// <param name="ItemIdentifier">The identifier for the item to spawn.</param>
        /// <param name="Position">The position in the world where the item will be spawned.</param>
        public static void SpawnItemAt(string ItemIdentifier, Vector2 Position)
        {
#if CLIENT
                if (HF.GameIsMultiplayer()) return;
#endif

            if (Entity.Spawner == null)
            {
                pendingPositionItemSpawns.Add((ItemIdentifier, Position));
                HasPendingDeferredWork = true;
                return;
            }

            LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
            {
                if (Entity.Spawner == null)
                {
                    pendingPositionItemSpawns.Add((ItemIdentifier, Position));
                    HasPendingDeferredWork = true;
                    return;
                }

                ItemPrefab prefab = ItemPrefab.Find(null, NTPerfCache.GetIdentifier(ItemIdentifier));

                Entity.Spawner.AddItemToSpawnQueue(prefab, Position, null, null, null);
            }, 35);
        }

        /// <summary>
        /// Removes an item from the session.
        /// </summary>
        /// <param name="Item">A specific Item to be removed.</param>
        public static void RemoveItem(Item ?Item)
        {
#if CLIENT
                if (HF.GameIsMultiplayer()) return;
#endif

            if (Item == null || Item.Removed) return;

            if (Entity.Spawner == null)
            {
                LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
                {
                    RemoveItem(Item);
                }, 35);

                return;
            }

            Entity.Spawner.AddEntityToRemoveQueue(Item);
        }

        /// <summary>
        /// Checks an item to see if it has a specified tag.
        /// </summary>
        /// <param name="Item">The item to check for a tag.</param>
        /// <param name="Tag">The tag that gets checked for.</param>
        /// <returns></returns>
        public static bool ItemHasTag(Item Item, string Tag)
        {
            return Item != null && Item.HasTag(NTPerfCache.GetIdentifier(Tag));
        }

        /// <summary>
        /// Moves an item into a specified container.
        /// </summary>
        /// <param name="Container">The container in which the item shall be put.</param>
        /// <param name="Identifier">The identifier of the item that should be put into the container.</param>
        /// <param name="Index">The inventory slot index into which the item gets put.</param>
        public static void PutItemInContainer(Item Container, string Identifier, int Index = 0)
        {
#if CLIENT
                if (HF.GameIsMultiplayer()) return;
#endif

            if (Entity.Spawner == null)
            {
                LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
                {
                    PutItemInContainer(Container, Identifier, Index);
                }, 35);

                return;
            }

            Inventory ?inv = Container?.OwnInventory;
            if (inv == null) return;

            Item prevItem = inv.GetItemAt(Index);
            if (prevItem != null)
            {
                inv.RemoveItem(prevItem);
                prevItem.Drop(null, true, true);
            }

            LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
            {
                ItemPrefab prefab = ItemPrefab.Find(null, Identifier.ToIdentifier());

                Entity.Spawner.AddItemToSpawnQueue(prefab, Container!.WorldPosition, null, null,
                    item =>
                    {
                        inv.TryPutItem(item, null, new InvSlotType[] { (InvSlotType)Index }, true, true);
                    });

            }, 35);
        }

        /// <summary>
        /// Removes a character from the session.
        /// </summary>
        /// <param name="Character">The character that gets removed.</param>
        public static void RemoveCharacter(Character Character)
        {
#if SHARED
#if CLIENT
            if (LuaGame.IsMultiplayer())
            {
                return;
            }
#endif
            if (Character == null || Character.Removed) {return;}    

            if (Entity.Spawner == null)
            {
                LuaCsTimer.Wait((params object[] _) => { RemoveCharacter(Character); }, 35); // Thanks Evil and Misinformation Factory
                return;
            }
            
            Entity.Spawner.AddEntityToRemoveQueue(Character)
#endif
        }

        /// <summary>
        /// Converts our cause of death to a string.
        /// </summary>
        /// <param name="COD">The Cause-Of-Death.</param>
        /// <returns>A string containing the cause-of-death</returns>
        public static string CauseOfDeathToString(CauseOfDeath COD) // COD Zombies?????
        {
            string Res;

            if (COD.Affliction != null && COD.Affliction.CauseOfDeathDescription != null)
            {
                Res = Convert.ToString(COD.Affliction.CauseOfDeathDescription) ?? "";
            }
            else
            {
                Res = Convert.ToString(COD.Type) ?? "";
            }
            return Res ?? "";
        }

        /// <summary>
        /// Explodes a person into itty bitty pieces.
        /// </summary>
        /// <param name="GivenEntity">Entity to explode.</param>
        /// <param name="Range">Range of the explosion.</param>
        /// <param name="Force">Force of the explosion; used for knockback.</param>
        /// <param name="Damage">Amount of damage the explosion does to characters.</param>
        /// <param name="StructureDamage">Amount of damage the explosion does to structures.</param>
        /// <param name="ItemDamage">Amount of damage the explosion does to items.</param>
        /// <param name="EmpStrength">Strength of the EMP caused by the explosion.</param>
        /// <param name="BallastFloraStrength">Amount of damage the explosion does to Ballast Flora</param>
        public static void Explode(Entity GivenEntity, float Range = 0, float Force = 0, float Damage = 0, float StructureDamage = 0, float ItemDamage = 0, float EmpStrength = 0, float BallastFloraStrength = 0)
        {
            LuaGame.Explode(GivenEntity.WorldPosition, Range, Force, Damage, StructureDamage, ItemDamage, EmpStrength, BallastFloraStrength);
        }

        /// <summary>
        /// Converts an Identifier type into a String.
        /// </summary>
        /// <param name="Identifier">The identifier that should be turned into a string.</param>
        /// <returns></returns>
        public static string GetText(Identifier Identifier)
        {
            LocalizedString Text = TextManager.Get(Identifier);
            return Convert.ToString(Text) ?? "";
        }

        /// <summary>
        /// Returns a count of alive characters that have a certain type of job.
        /// </summary>
        /// <param name="JobIdentifier">The identifier of the job that will get its members tallied.</param>
        /// <returns></returns>
        public static int JobMemberCount(string JobIdentifier)
        {
            int Res = 0;
            foreach (Character Character in Character.CharacterList)
            {
                if (Character.IsHuman && !Character.IsDead && Character.Info.Job != null)
                {
                    if (Character.Info.Job.Prefab.Identifier.Value == JobIdentifier) { Res++; }
                }
            }
            return Res;
        }

        /// <summary>
        /// Sends a message to a client that pops into the GUI.
        /// </summary>
        /// <param name="Header"></param>
        /// <param name="Msg"></param>
        /// <param name="CharacterClient"></param>
        public static void SendTextBox(string Header, string Msg, Client CharacterClient)
        {
#if SERVER
            LuaGame.SendDirectChatMessage(Header, Msg, null, ChatMessageType.MessageBox, CharacterClient);
#elif CLIENT
            new GUIMessageBox(Header, Msg);
#endif
        }

        /// <summary>
        /// Shorthand for LuaCsLogger; prints a message into the console. Prefixed by [Neurotrauma C#].
        /// </summary>
        /// <param name="Message">The message to print.</param>
        public static void Print(string Message)
        {
            LuaCsLogger.Log("[Neurotrauma C#] " + Message);
        }

        /// <summary>
        /// Shorthand for LuaCsLogger; prints a red message into the console. Prefixed by [Neurotrauma C#].
        /// </summary>
        /// <param name="Message">The message to print.</param>
        public static void PrintError(string Message)
        {
            LuaCsLogger.Log("[Neurotrauma C#] " + Message, Color.Red);
        }

        /// <summary>
        /// Shorthand for LuaCsLogger; prints an orange message into the console. Prefixed by [Neurotrauma C#].
        /// </summary>
        /// <param name="Message">The message to print.</param>
        public static void PrintWarning(string Message)
        {
            LuaCsLogger.Log("[Neurotrauma C#] " + Message, Color.Orange);
        }

        /// <summary>
        /// Shorthand for LuaCsLogger; prints a blue message into the console. Prefixed by [Neurotrauma C#].
        /// </summary>
        /// <param name="Message">The message to print.</param>
        public static void PrintUtility(string Message)
        {
            LuaCsLogger.Log("[Neurotrauma C#] " + Message, Color.SkyBlue);
        }

        /// <summary>
        /// Gets the skill level of a character for a certain skill-type.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <param name="SkillType">The skill type to check.</param>
        /// <returns>The skill level if present, else 0.</returns>
        public static float GetSkillLevel(Character Character, Identifier SkillType)
        {
            return Character.GetSkillLevel(SkillType);
        }

        /// <summary>
        /// Gets the default skill level of a character for a certain skill-type.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <param name="SkillType">The skill type to check.</param>
        /// <returns>The skill level's default value.</returns>
        public static float GetBaseSkillLevel(Character Character, Identifier SkillType)
        {
            return Character.Info.Job.GetSkillLevel(SkillType);
        }

        /// <summary>
        /// Runs a chance function to see if a skillcheck is passed.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <param name="SkillType">The skill type to check.</param>
        /// <param name="RequiredAmount">The required amount of skill to guarantee a passed skillcheck.</param>
        /// <returns>True if the skill-check was passed, else False.</returns>
        public static bool GetSkillRequirementMet(Character Character, Identifier SkillType, float RequiredAmount)
        {
            float SkillLevel = GetSkillLevel(Character, SkillType);

            if (NTConfig.Get("NT_vanillaSkillCheck", false))
            {
                return Chance(Math.Clamp((100 - (RequiredAmount - SkillLevel)) / 100, 0, 1));
            }

            return Chance(Math.Clamp(SkillLevel / RequiredAmount, 0, 1));
        }

        public static float GetSkillLevel(Character Character, string SkillType)
        {
            return GetSkillLevel(Character, NTPerfCache.GetIdentifier(SkillType));
        }

        public static float GetBaseSkillLevel(Character Character, string SkillType)
        {
            return GetBaseSkillLevel(Character, NTPerfCache.GetIdentifier(SkillType));
        }

        public static bool GetSkillRequirementMet(Character Character, string SkillType, float RequiredAmount)
        {
            return GetSkillRequirementMet(Character, NTPerfCache.GetIdentifier(SkillType), RequiredAmount);
        }

        public static void GiveSkill(Character Character, string SkillType, float Amount)
        {
            GiveSkill(Character, NTPerfCache.GetIdentifier(SkillType), Amount);
        }

        public static void GiveSkillScaled(Character Character, string SkillType, float Amount)
        {
            GiveSkillScaled(Character, NTPerfCache.GetIdentifier(SkillType), Amount);
        }

        public static string GetText(string Identifier)
        {
            return GetText(NTPerfCache.GetIdentifier(Identifier));
        }

        // For performances reason the check is cached in NTInfo to avoid looping all the time
        /// <summary>
        /// Check to see if Surgery Plus is enabled.
        /// </summary>
        /// <returns>True if it is, else False.</returns>
        public static bool IsNTSPEnabled()
        {
            return NTInfo.NTSPEnabled;
        }

        /// <summary>
        /// Checks a characters Surgery Skill if NTSP is present; otherwise it checks their Medical Skill.
        /// </summary>
        /// <param name="Character"></param>
        /// <returns>Surgery / Medical skill as a float.</returns>
        public static float GetSurgerySkill(Character Character)
        {
            if (IsNTSPEnabled() && NTConfig.Get("NTCS_SurgeryPlus_enableSurgerySkill", false))
            {
                return Math.Max(5f, Math.Max(GetSkillLevel(Character, NTPerfCache.GetIdentifier("surgery")), GetSkillLevel(Character, NTPerfCache.GetIdentifier("medical")) / 4));
            }

            return GetSkillLevel(Character, NTPerfCache.GetIdentifier("medical"));
        }

        /// <summary>
        /// Runs a chance function to see if a skillcheck is passed.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <param name="RequiredAmount">The required amount of skill to guarantee a passed skillcheck.</param>
        /// <returns>True if the skill-check was passed, else False.</returns>
        public static bool GetSurgerySkillRequirementMet(Character Character, float RequiredAmount)
        {
            float SkillLevel = GetSurgerySkill(Character);

            if (NTConfig.Get("NT_vanillaSkillCheck", false))
            {
                return Chance(Math.Clamp((100 - (RequiredAmount - SkillLevel)) / 100, 0, 1));
            }
                
            return Chance(Math.Clamp(SkillLevel / RequiredAmount, 0, 1));
        }

        /// <summary>
        /// Increases a specific Skill's level by a given amount.
        /// </summary>
        /// <param name="Character">The character to give the skill.</param>
        /// <param name="SkillType">The skill type to increase.</param>
        /// <param name="Amount">The amount of skill the character should gain.</param>
        public static void GiveSkill(Character Character, Identifier SkillType, float Amount)
        {
            Character.Info.IncreaseSkillLevel(SkillType, Amount);
        }

        /// <summary>
        /// Increases a character's Surgery Skill by a given amount.
        /// </summary>
        /// <param name="Character">The character to give the skill.</param>
        /// <param name="Amount">The amount of skill the character should gain.</param>
        public static void GiveSurgerySkill(Character Character, float Amount)
        {
            if (IsNTSPEnabled() && NTConfig.Get("NTCS_SurgeryPlus_enableSurgerySkill", true))
            {
                Character.Info.IncreaseSkillLevel(NTPerfCache.GetIdentifier("surgery"), Amount);
            }
            else
            {
                Character.Info.IncreaseSkillLevel(NTPerfCache.GetIdentifier("medical"), Amount/4);
            }
        }

        /// <summary>
        /// Increases a specific Skill's level by a given amount, adjusted proportionally to the amount of skill they already have - the higher the skill already is the less experience they get..
        /// </summary>
        /// <param name="Character">The character to give the skill.</param>
        /// <param name="SkillType">The skill type to increase.</param>
        /// <param name="Amount">The amount of skill the character should gain.</param>
        public static void GiveSkillScaled(Character Character, Identifier SkillType, float Amount)
        {
            GiveSkill(Character, SkillType, (float)(Amount * 0.001 / Math.Max(GetSkillLevel(Character, SkillType), 1)));
        }

        /// <summary>
        /// Checks to see if a specific Flag is present on a character.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <param name="FlagType">The flag to check for.</param>
        /// <returns>True if the flag is present, else False.</returns>
        public static bool HasAbilityFlag(Character Character, AbilityFlags FlagType)
        {
            return Character.HasAbilityFlag(FlagType);
        }

        /// <summary>
        /// The current velocity of a character.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <returns>A Vector2 corresponding to the Linear Velocity of the character.</returns>
        public static Vector2 GetVelocity(Character Character)
        {
            if (Character == null || Character.AnimController == null || Character.AnimController.MainLimb == null || Character.AnimController.MainLimb.body == null) 
            { 
                return new Vector2(0, 0); 
            }

            return Character.AnimController.MainLimb.body.LinearVelocity;
        }

        /// <summary>
        /// Checks to see if a character has a specific talent.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <param name="Talent">The identifier of the talent to check for.</param>
        /// <returns>True if the talent is present, else False.</returns>
        public static bool HasTalent(Character Character, string Talent)
        {
            return Character.HasTalent(NTPerfCache.GetIdentifier(Talent));
        }

        /// <summary>
        /// Gives the distance between two characters.
        /// </summary>
        /// <param name="Character1">The first of the two characters.</param>
        /// <param name="Character2">The second of the two characters.</param>
        /// <returns>The distance between the two characters as a float.</returns>
        public static float CharacterDistance(Character Character1, Character Character2)
        {
            Vector2 Pos1 = Character1.WorldPosition;
            Vector2 Pos2 = Character2.WorldPosition;
            return Vector2.Distance(Pos1, Pos2);
        }

        /// <summary>
        /// Uppercases the first character of a string.
        /// </summary>
        /// <param name="Input">The string to amend.</param>
        /// <returns>The amended string.</returns>
        public static string FirstCharToUpper(string Input)
        {
            string UpperFirst = Input[0].ToString().ToUpper();
            string LowerLast = Input[1..];
            return UpperFirst + LowerLast;
        }

        /// <summary>
        /// Checks to see if at least one Addon is enabled.
        /// </summary>
        /// <returns>True if one or more addons are enabled, else False.</returns>
        public static bool UsingAddons()
        {
            return UsingLuaAddons() || UsingCSAddons();
        }

        /// <summary>
        /// Checks to see if a Lua addon is enabled.
        /// </summary>
        /// <returns>True if one or more Lua addons are enabled, else False.</returns>
        public static bool UsingLuaAddons()
        {
            return NTInfo.LuaRegisteredAddons.Count > 0;
        }

        /// <summary>
        /// Checks to see if a specific Lua addon is enabled.
        /// </summary>
        /// <param name="ModName">The mod name to check for.</param>
        /// <returns>True if the addon in question is enabled, else False.</returns>
        public static bool UsingLuaAddon(string ModName)
        {
            return NTInfo.LuaRegisteredAddons.ContainsKey(ModName);
        }

        /// <summary>
        /// Checks to see if a C# addon is enabled.
        /// </summary>
        /// <returns>True if one or more C# addons are enabled, else False.</returns>
        public static bool UsingCSAddons()
        {
            return NTInfo.RegisteredAddons.Count > 0;
        }

        /// <summary>
        /// Checks to see if a specific C# addon is enabled.
        /// </summary>
        /// <param name="ModName">The mod name to check for.</param>
        /// <returns>True if the addon in question is enabled, else False.</returns>
        public static bool UsingCSAddon(string ModName)
        {
            return NTInfo.RegisteredAddons.ContainsKey(ModName);
        }

        /// <summary>
        /// Clamps NTCS AffData between the Min and Max Strength set in the relevant Affliction.
        /// </summary>
        /// <param name="Value">Given Value to clamp.</param>
        /// <param name="Aff">The affliction that determines the values to clamp to.</param>
        /// <returns>A double with the clamped value.</returns>
        public static double AffClamp(double Value, NTAfflictions.NTAfflictionPrefab Aff)
        {
            return Math.Clamp(Value, Aff.MinStrength, Aff.MaxStrength);
        }

        /// <summary>
        /// Checks to see if a value somehow overflowed into infinity.
        /// </summary>
        /// <param name="Value">The value to check.</param>
        /// <returns>True if it is NaN/Infinity, else False.</returns>
        public static bool IsNaNOrInfinity(double Value)
        {
            return Double.IsNaN(Value) || Double.IsInfinity(Value);
        }

        /// <summary>
        /// Converts a NaN/Infinity into 0.
        /// </summary>
        /// <param name="Value">The value to convert.</param>
        /// <returns>0 or the original value.</returns>
        public static double NormalizeDouble(double Value)
        {
            if (IsNaNOrInfinity(Value))
            {
                return 0;
            }

            return Value;
        }

        /// <summary>
        /// Converts a NaN/Infinity into 0.
        /// </summary>
        /// <param name="Value">The value to convert.</param>
        /// <returns>0 or the original value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float NormalizeFloat(float Value)
        {
            return float.IsFinite(Value) ? Value : 0f;
        }

        /// <summary>
        /// Checks to see if a character is valid.
        /// </summary>
        /// <param name="character"></param>
        /// <returns>True if valid, else false.</returns>
        public static bool IsCharacterValid(Character character)
        {
            return (character != null && character.CharacterHealth != null && character.IdFreed == false);
        }

        // ---------------------------------------- Affliction Related Helper Functions -------------------------------------------------- \\

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static LimbType ResolveLegAmputationLimb(Character target, LimbType limbType, NTHuman? activeHuman = null)
        {
            switch (limbType)
            {
                case LimbType.LeftLeg:
                case LimbType.LeftFoot:
                    return (activeHuman != null
                        ? activeHuman.IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.LeftLeg))
                        : LimbIsAmputated(target, limbType))
                        ? LimbType.LeftThigh
                        : limbType;
                case LimbType.RightLeg:
                case LimbType.RightFoot:
                    return (activeHuman != null
                        ? activeHuman.IsLimbSeveredInCycle(NTPerfCache.LimbTypeToIndex(LimbType.RightLeg))
                        : LimbIsAmputated(target, limbType))
                        ? LimbType.RightThigh
                        : limbType;
                default:
                    return limbType;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ApplyAfflictionInternal(
            Character target,
            CharacterHealth charHealth,
            Limb realLimb,
            AfflictionPrefab prefab,
            Affliction affliction,
            bool allowStacking,
            bool recalculateVitality)
        {
            if (!prefab.LimbSpecific
                && !recalculateVitality
                && !NTPerfCache.HasThirdPartyApplyAfflictionPatch(LuaCsSetup.Instance?.EventService))
            {
                if (target.GodMode || (!prefab.IsBuff && charHealth.Unkillable))
                {
                    return;
                }

                charHealth.AddLimbAffliction(null, null, affliction, allowStacking, false);
                return;
            }

            charHealth.ApplyAffliction(
                realLimb,
                affliction,
                allowStacking,
                false,
                recalculateVitality
            );
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void ApplyAfflictionFastInCycle(
            Character target,
            CharacterHealth charHealth,
            NTHuman activeHuman,
            in NTPerfCache.StringAfflictionEntry entry,
            AfflictionPrefab prefab,
            Limb? realLimb,
            Affliction? existing,
            float strength,
            float resistance,
            Character? aggressor,
            bool allowStacking)
        {
            if (target.GodMode || (!prefab.IsBuff && charHealth.Unkillable))
            {
                return;
            }

            float appliedStrength;
            if (!activeHuman.HasAnyResistanceAffliction && resistance == 0f)
            {
                appliedStrength = strength * 100f / 100f;
                if (!allowStacking)
                {
                    appliedStrength = NormalizeFloat(appliedStrength);
                }
            }
            else
            {
                float scaled = strength * charHealth.MaxVitality / 100f / (1f - resistance);
                if (!allowStacking)
                {
                    scaled = NormalizeFloat(scaled);
                }

                float innerResistance = !activeHuman.HasAnyResistanceAffliction
                    ? resistance
                    : activeHuman.GetResistanceInCycle(charHealth, prefab, prefab.LimbSpecific ? realLimb!.type : LimbType.None);
                appliedStrength = scaled * (100f / charHealth.MaxVitality) * (1f - innerResistance);
            }

            if (entry.IsStunType && (double)appliedStrength < 1.0 / 60.0 && charHealth.Stun <= 0f)
            {
                return;
            }

            if (existing != null)
            {
                float prevStrength = existing.Strength;
                float nextStrength = allowStacking ? appliedStrength + prevStrength : appliedStrength;
                float clampedStrength = Math.Min(prefab.MaxStrength, nextStrength);
                bool strengthChanged = clampedStrength != prevStrength;
                if (strengthChanged)
                {
                    existing.Strength = clampedStrength;
                    if (clampedStrength > 0f && entry.HotGroupBits != 0u)
                    {
                        activeHuman.MarkHotGroupBits(entry.HotGroupBits);
                    }
                }
                if (ReferenceEquals(existing, charHealth.stunAffliction))
                {
                    target.SetStun(clampedStrength, allowStunDecrease: true, isNetworkMessage: true);
                }
                if (existing.Duration != prefab.Duration)
                {
                    existing.Duration = prefab.Duration;
                }
                if (aggressor != null && !ReferenceEquals(existing.Source, aggressor))
                {
                    existing.Source = aggressor;
                }

                if (entry.HasResistanceEffects
                    && clampedStrength >= prefab.ActivationThreshold
                    && existing.GetActiveEffect() is { ResistanceFor.IsDefaultOrEmpty: false })
                {
                    activeHuman.MarkHasResistanceAffliction();
                }

                if (strengthChanged && entry.AffectsVitality)
                {
                    activeHuman.MarkVitalityDirty();
                }

                return;
            }

            if (!(appliedStrength > 0f))
            {
                return;
            }

            Affliction added = NTPerfCache.InstantiateFast(in entry, Math.Min(prefab.MaxStrength, appliedStrength), aggressor);
            CharacterHealth.LimbHealth? lh = prefab.LimbSpecific ? charHealth.limbHealths[realLimb!.HealthIndex] : null;
            bool dictAppendedAtEnd = NTPerfCache.GetAfflictionsDictFreeCount(charHealth.afflictions) == 0;
            charHealth.afflictions.Add(added, lh!);
            AchievementManager.OnAfflictionReceived(added, target);
            MedicalClinic.OnAfflictionCountChanged(target);
            target.HealthUpdateInterval = 0f;
#if CLIENT
            if (CharacterHealth.OpenHealthWindow != charHealth && lh != null)
            {
                charHealth.selectedLimbIndex = -1;
            }
#endif
            activeHuman.RecordAfflictionInSnap(
                charHealth,
                entry.AllSlotId,
                entry.LimbSlotId,
                entry.HotGroupBits,
                prefab,
                added,
                realLimb,
                lh,
                entry.HasResistanceEffects,
                entry.CanDecreaseOrParalyzeVitality,
                entry.CanGrantAbilityFlags,
                dictAppendedAtEnd);

            if (entry.AffectsVitality)
            {
                activeHuman.MarkVitalityDirty();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SyncActiveCycleAfterFallbackWrite(
            NTHuman activeHuman,
            CharacterHealth charHealth,
            in NTPerfCache.StringAfflictionEntry entry,
            Limb realLimb,
            Affliction? existing,
            int prevCount)
        {
            if (activeHuman.CycleHasApplyAfflictionHooks)
            {
                activeHuman.RefreshAfflictionSnapshot(charHealth);
                return;
            }

            int newCount = charHealth.afflictions.Count;
            if (newCount != prevCount)
            {
                if (newCount == prevCount + 1 && existing == null && entry.Prefab != null)
                {
                    Affliction? added = entry.Prefab.LimbSpecific
                        ? NTPerfCache.GetAfflictionOnLimbByPrefabFast(charHealth, entry.Prefab, realLimb)
                        : NTPerfCache.GetAfflictionByPrefabFast(charHealth, entry.Prefab);

                    if (added != null)
                    {
                        CharacterHealth.LimbHealth? lh = null;
                        if (entry.Prefab.LimbSpecific)
                        {
                            charHealth.afflictions.TryGetValue(added, out lh);
                        }

                        activeHuman.RecordAfflictionInSnap(
                            charHealth,
                            entry.AllSlotId,
                            entry.LimbSlotId,
                            entry.HotGroupBits,
                            entry.Prefab,
                            added,
                            realLimb,
                            lh,
                            entry.HasResistanceEffects,
                            entry.CanDecreaseOrParalyzeVitality,
                            entry.CanGrantAbilityFlags,
                            dictAppendedAtEnd: false);
                        return;
                    }
                }

                activeHuman.RefreshAfflictionSnapshot(charHealth);
                return;
            }

            if (existing != null)
            {
                if (existing.Strength > 0f && entry.HotGroupBits != 0u)
                {
                    activeHuman.MarkHotGroupBits(entry.HotGroupBits);
                }

                if (entry.HasResistanceEffects
                    && entry.Prefab != null
                    && existing.Strength >= entry.Prefab.ActivationThreshold
                    && existing.GetActiveEffect() is { ResistanceFor.IsDefaultOrEmpty: false })
                {
                    activeHuman.MarkHasResistanceAffliction();
                }
            }
        }

        /// <summary>
        /// Checks a character for a specific affliction.
        /// </summary>
        /// <param name="Character">The character to check.</param>
        /// <param name="Identifier">The affliction identifier to look for.</param>
        /// <param name="MinAmount">The Minimum Amount of strength this affliction should have to return true.</param>
        /// <returns>True if the Affliction is present, else False.</returns>
        public static bool HasAffliction(Character Character, string Identifier = "", float MinAmount = 0)
        {
            if (string.IsNullOrEmpty(Identifier) || Character?.CharacterHealth == null)
            {
                return false;
            }

            NTPerfCache.TryGetStringAfflictionEntry(Identifier, out NTPerfCache.StringAfflictionEntry entry);
            Affliction? Aff = NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman) && entry.AllSlotId >= 0
                ? activeHuman.GetGlobalSnap(Character.CharacterHealth, entry.AllSlotId)
                : NTPerfCache.GetAfflictionFast(Character.CharacterHealth, entry.Identifier);
            return Aff != null && Aff.Strength >= MinAmount;
        }

        /// <summary>
        /// Checks a character for a specific affliction.
        /// </summary>
        /// <param name="Target">The character to check.</param>
        /// <param name="Identifier">The affliction identifier to look for.</param>
        /// <param name="GivenLimbType">The limb to check.</param>
        /// <param name="MinAmount">The Minimum Amount of strength this affliction should have to return true.</param>
        /// <returns>True if the Affliction is present, else False.</returns>
        public static bool HasAfflictionLimb(Character Target, string AfflictionID, LimbType GivenLimbType = LimbType.Torso, float MinAmount = 0)
        {
            if (string.IsNullOrEmpty(AfflictionID) || Target?.CharacterHealth == null) return false;

            NTHuman.TryGetActiveCycle(Target, out NTHuman? activeHuman);
            GivenLimbType = ResolveLegAmputationLimb(Target, GivenLimbType, activeHuman);

            Limb? limb = activeHuman != null
                ? activeHuman.GetCachedLimb(GivenLimbType, excludeSevered: true)
                : Target.AnimController.GetLimb(GivenLimbType);
            if (limb == null) return false;

            NTPerfCache.TryGetStringAfflictionEntry(AfflictionID, out NTPerfCache.StringAfflictionEntry entry);
            Affliction? aff = activeHuman != null && entry.AllSlotId >= 0
                ? activeHuman.GetLimbSnap(Target.CharacterHealth, entry.AllSlotId, limb, entry.Identifier)
                : NTPerfCache.GetAfflictionOnLimbFast(Target.CharacterHealth, entry.Identifier, limb);
            return aff != null && aff.Strength >= MinAmount;
        }

        /// <summary>
        /// Checks to see if an Extremity has an affliction.
        /// </summary>
        /// <param name="Target">The character to check.</param>
        /// <param name="AfflictionID">The affliction identifier to look for.</param>
        /// <param name="GivenLimbType">The limb to check.</param>
        /// <param name="MinAmount">The Minimum Amount of strength this affliction should have to return true.</param>
        /// <returns>True if the Affliction is present, else False.</returns>
        public static bool HasAfflictionExtremity(Character Target, string AfflictionID, LimbType GivenLimbType = LimbType.Torso, double MinAmount = 0.5)
        {
            Affliction? Aff = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType) switch
            {
                LimbType.LeftArm => GetAfflictionLimb(Target, AfflictionID, LimbType.LeftArm)
                    ?? GetAfflictionLimb(Target, AfflictionID, LimbType.LeftForearm)
                    ?? GetAfflictionLimb(Target, AfflictionID, LimbType.LeftHand),
                LimbType.RightArm => GetAfflictionLimb(Target, AfflictionID, LimbType.RightArm)
                    ?? GetAfflictionLimb(Target, AfflictionID, LimbType.RightForearm)
                    ?? GetAfflictionLimb(Target, AfflictionID, LimbType.RightHand),
                LimbType.LeftLeg => GetAfflictionLimb(Target, AfflictionID, LimbType.LeftLeg)
                    ?? GetAfflictionLimb(Target, AfflictionID, LimbType.LeftThigh)
                    ?? GetAfflictionLimb(Target, AfflictionID, LimbType.LeftFoot),
                LimbType.RightLeg => GetAfflictionLimb(Target, AfflictionID, LimbType.RightLeg)
                    ?? GetAfflictionLimb(Target, AfflictionID, LimbType.RightThigh)
                    ?? GetAfflictionLimb(Target, AfflictionID, LimbType.RightFoot),
                _ => null
            };

            return Aff != null && Aff.Strength >= MinAmount;
        }

        /// <summary>
        /// Fetches an Affliction from a character.
        /// </summary>
        /// <param name="Target">The character to check.</param>
        /// <param name="AfflictionID">The Affliction Identifier to fetch.</param>
        /// <returns>Returns a Barotrauma Affliction if present.</returns>
        public static Affliction GetAffliction(Character Target, String AfflictionID = "")
        {
            if (string.IsNullOrEmpty(AfflictionID))
            {
                return null!;
            }

            NTPerfCache.TryGetStringAfflictionEntry(AfflictionID, out NTPerfCache.StringAfflictionEntry entry);
            if (entry.Identifier.IsEmpty)
            {
                return null!;
            }

            if (NTHuman.TryGetActiveCycle(Target, out NTHuman? activeHuman) && entry.AllSlotId >= 0)
            {
                return activeHuman.GetGlobalSnap(Target.CharacterHealth, entry.AllSlotId)!;
            }

            return NTPerfCache.GetAfflictionFast(Target.CharacterHealth, entry.Identifier)!;
        }

        /// <summary>
        /// Fetches a limb-specific Affliction from a character.
        /// </summary>
        /// <param name="Target">The character to check.</param>
        /// <param name="AfflictionID">The Affliction Identifier to fetch.</param>
        /// <param name="GivenLimbType">Limb to grab the affliction from.</param>
        /// <returns>Returns a Barotrauma Affliction if present.</returns>
        public static Affliction ?GetAfflictionLimb(Character Target, String AfflictionID, LimbType GivenLimbType = LimbType.Torso)
        {
            if (Target == null || Target.CharacterHealth == null || Target.IdFreed || string.IsNullOrEmpty(AfflictionID)) return null;

            NTHuman.TryGetActiveCycle(Target, out NTHuman? activeHuman);
            GivenLimbType = ResolveLegAmputationLimb(Target, GivenLimbType, activeHuman);

            Limb? RealLimb = activeHuman != null
                ? activeHuman.GetCachedLimb(GivenLimbType, excludeSevered: false)
                : Target.AnimController.GetLimb(GivenLimbType, excludeSevered: false);
            if (RealLimb == null) return null;

            NTPerfCache.TryGetStringAfflictionEntry(AfflictionID, out NTPerfCache.StringAfflictionEntry entry);
            if (entry.Identifier.IsEmpty) return null;

            if (activeHuman != null && entry.AllSlotId >= 0)
            {
                return activeHuman.GetLimbSnap(Target.CharacterHealth, entry.AllSlotId, RealLimb, entry.Identifier);
            }

            return NTPerfCache.GetAfflictionOnLimbFast(Target.CharacterHealth, entry.Identifier, RealLimb);
        }

        /// <summary>
        /// Fetches the strength of an affliction.
        /// </summary>
        /// <param name="Target">The character to check.</param>
        /// <param name="AfflictionID">The Affliction Identifier to check.</param>
        /// <param name="DefaultValue">Fallback value.</param>
        /// <returns>Actual strength of the given affliction if present, else the defaultvalue.</returns>
        public static float GetAfflictionStrength(Character Target, string AfflictionID = "", float DefaultValue = 0)
        {
            Affliction aff = GetAffliction(Target, AfflictionID);

            if (aff == null)
            {
                return DefaultValue;
            }

            return NormalizeFloat(aff.Strength);
        }

        /// <summary>
        /// Fetches the strength of an affliction on a given limb.
        /// </summary>
        /// <param name="Target">The character to check.</param>
        /// <param name="GivenLimbType">The limb to check.</param>
        /// <param name="AfflictionID">The Affliction Identifier to check.</param>
        /// <param name="DefaultValue">Fallback value.</param>
        /// <returns>Actual strength of the given affliction if present, else the defaultvalue.</returns>
        public static float GetAfflictionStrengthLimb(Character Target, LimbType GivenLimbType = LimbType.Torso, string AfflictionID = "", float DefaultValue = 0)
        {
            Affliction? aff = GetAfflictionLimb(Target, AfflictionID, GivenLimbType);

            if (aff == null)
            {
                return DefaultValue;
            }

            return NormalizeFloat(aff.Strength);
        }

        /// <summary>
        /// Adds an affliction to a character with a given strength; adds on top of existing strength.
        /// </summary>
        /// <param name="Target">The character to add the affliction to.</param>
        /// <param name="AfflictionID">The affliction's identifier.</param>
        /// <param name="Strength">The strength of the affliction.</param>
        /// <param name="Aggressor">Possible aggressor that caused the affliction.</param>
        public static void AddAffliction(Character Target, string AfflictionID, float Strength, Character ?Aggressor = null)
        {
            if (Strength == 0f)
            {
                return;
            }

            NTPerfCache.TryGetStringAfflictionEntry(AfflictionID, out NTPerfCache.StringAfflictionEntry entry);
            NTHuman.TryGetActiveCycle(Target, out NTHuman? activeHuman);

            Affliction? aff = null;
            if (!entry.Identifier.IsEmpty)
            {
                aff = activeHuman != null && entry.AllSlotId >= 0
                    ? activeHuman.GetGlobalSnap(Target.CharacterHealth, entry.AllSlotId)
                    : NTPerfCache.GetAfflictionFast(Target.CharacterHealth, entry.Identifier);
            }

            float prev = aff == null ? 0f : NormalizeFloat(aff.Strength);
            SetAfflictionLimbCore(
                Target,
                AfflictionID,
                in entry,
                LimbType.Torso,
                NormalizeFloat(prev + Strength),
                Aggressor == null ? Target : Aggressor,
                activeHuman);
        }

        /// <summary>
        /// Sets an affliction on a character with a given strength; replacing existing strength.
        /// </summary>
        /// <param name="Target">The character to add the affliction to.</param>
        /// <param name="AfflictionID">The affliction's identifier.</param>
        /// <param name="Strength">The strength of the affliction.</param>
        /// <param name="Aggressor">Possible aggressor that caused the affliction.</param>
        /// <param name="PreviousStrength">Previous strength if hardcoded.</param>
        public static void SetAffliction(Character Target, string AfflictionID, float Strength, Character ?Aggressor = null, float PreviousStrength = 0)
        {         
            SetAfflictionLimb(Target, AfflictionID, LimbType.Torso, NormalizeFloat(Strength), Aggressor == null ? Target : Aggressor, PreviousStrength);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        internal static void SetGlobalAfflictionInCycle(
            NTHuman activeHuman,
            in NTPerfCache.StringAfflictionEntry entry,
            string fallbackId,
            float strength,
            Character? aggressor)
        {
            Character target = activeHuman.Human;
            CharacterHealth? charHealth = target?.CharacterHealth;
            AfflictionPrefab? prefab = entry.Prefab;
            if (prefab == null || target == null || charHealth == null)
            {
                SetAfflictionLimbCore(target!, fallbackId, in entry, LimbType.Torso, NormalizeFloat(strength), aggressor ?? target, activeHuman);
                return;
            }

            Character resolvedAggressor = aggressor ?? target;
            float normalizedStrength = NormalizeFloat(strength);

            if (prefab.LimbSpecific)
            {
                SetAfflictionLimbCore(target, fallbackId, in entry, LimbType.Torso, normalizedStrength, resolvedAggressor, activeHuman);
                return;
            }

            if (!activeHuman.HasValidTorsoLimb)
            {
                if (activeHuman.GetCachedLimb(LimbType.Torso, excludeSevered: false) == null)
                {
                    return;
                }
            }

            Affliction? existing = activeHuman.GetGlobalSnap(charHealth, entry.AllSlotId);
            SetGlobalAfflictionWithExistingInCycle(target, charHealth, activeHuman, in entry, prefab, existing, normalizedStrength, resolvedAggressor);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        internal static void AddGlobalAfflictionInCycle(
            NTHuman activeHuman,
            in NTPerfCache.StringAfflictionEntry entry,
            string fallbackId,
            float delta,
            Character? aggressor)
        {
            if (delta == 0f)
            {
                return;
            }

            Character target = activeHuman.Human;
            CharacterHealth? charHealth = target?.CharacterHealth;
            AfflictionPrefab? prefab = entry.Prefab;
            if (prefab == null || target == null || charHealth == null)
            {
                AddAffliction(target!, fallbackId, delta, aggressor);
                return;
            }

            Character resolvedAggressor = aggressor ?? target;
            Affliction? existing = activeHuman.GetGlobalSnap(charHealth, entry.AllSlotId);
            float prev = existing == null ? 0f : NormalizeFloat(existing.Strength);
            float next = NormalizeFloat(prev + delta);

            if (prefab.LimbSpecific)
            {
                SetAfflictionLimbCore(target, fallbackId, in entry, LimbType.Torso, next, resolvedAggressor, activeHuman);
                return;
            }

            if (!activeHuman.HasValidTorsoLimb)
            {
                if (activeHuman.GetCachedLimb(LimbType.Torso, excludeSevered: false) == null)
                {
                    return;
                }
            }

            SetGlobalAfflictionWithExistingInCycle(target, charHealth, activeHuman, in entry, prefab, existing, next, resolvedAggressor);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        internal static void AddGlobalAfflictionResistedInCycle(
            NTHuman activeHuman,
            in NTPerfCache.StringAfflictionEntry entry,
            string fallbackId,
            float strength,
            Character? aggressor)
        {
            Character target = activeHuman.Human;
            CharacterHealth? charHealth = target?.CharacterHealth;
            AfflictionPrefab? prefab = entry.Prefab;
            if (prefab == null || target == null || charHealth == null)
            {
                AddAfflictionResisted(target!, fallbackId, strength, aggressor);
                return;
            }

            Character resolvedAggressor = aggressor ?? target;
            Affliction? aff = activeHuman.GetGlobalSnap(charHealth, entry.AllSlotId);
            float prevStrength = aff == null ? 0f : NormalizeFloat(aff.Strength);
            float resistance = activeHuman.GetResistanceInCycle(charHealth, prefab, LimbType.Torso);
            float nextStrength = NormalizeFloat(strength * (1f - resistance) + prevStrength);

            if (!prefab.LimbSpecific)
            {
                if (!activeHuman.HasValidTorsoLimb && activeHuman.GetCachedLimb(LimbType.Torso, excludeSevered: false) == null)
                {
                    return;
                }

                SetGlobalAfflictionWithExistingInCycle(target, charHealth, activeHuman, in entry, prefab, aff, nextStrength, resolvedAggressor);
                return;
            }

            SetAfflictionLimbCore(target, fallbackId, in entry, LimbType.Torso, nextStrength, resolvedAggressor, activeHuman);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        private static void SetGlobalAfflictionWithExistingInCycle(
            Character target,
            CharacterHealth charHealth,
            NTHuman activeHuman,
            in NTPerfCache.StringAfflictionEntry entry,
            AfflictionPrefab prefab,
            Affliction? existing,
            float normalizedStrength,
            Character resolvedAggressor)
        {
            if (existing == null)
            {
                if (normalizedStrength <= 0f)
                {
                    return;
                }
            }
            else if (prefab.Duration == 0f && !ReferenceEquals(existing, charHealth.stunAffliction) && existing is not AfflictionHusk)
            {
                if (normalizedStrength <= 0f && existing.Strength <= 0f)
                {
                    if (ReferenceEquals(resolvedAggressor, target) || ReferenceEquals(existing.Source, resolvedAggressor))
                    {
                        return;
                    }
                }
                else if (charHealth.MaxVitality == 100f && normalizedStrength > 0f)
                {
                    float expected = Math.Clamp(NormalizeFloat(normalizedStrength * 100f / 100f), 0f, prefab.MaxStrength);
                    if (existing.Strength == expected && (ReferenceEquals(resolvedAggressor, target) || ReferenceEquals(existing.Source, resolvedAggressor)))
                    {
                        return;
                    }
                }
            }

            float resistance = activeHuman.GetResistanceInCycleUnchecked(charHealth, prefab, LimbType.Torso);
            if (resistance >= 1f)
            {
                return;
            }

            if (entry.CanFastWrite && activeHuman.CanFastWriteInCycle(charHealth))
            {
                ApplyAfflictionFastInCycle(
                    target,
                    charHealth,
                    activeHuman,
                    in entry,
                    prefab,
                    realLimb: null,
                    existing,
                    normalizedStrength,
                    resistance,
                    resolvedAggressor,
                    allowStacking: false);
                return;
            }

            SetGlobalAfflictionFallbackInCycle(target, charHealth, activeHuman, in entry, prefab, existing, normalizedStrength, resistance, resolvedAggressor);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetGlobalAfflictionFallbackInCycle(
            Character target,
            CharacterHealth charHealth,
            NTHuman activeHuman,
            in NTPerfCache.StringAfflictionEntry entry,
            AfflictionPrefab prefab,
            Affliction? existing,
            float normalizedStrength,
            float resistance,
            Character resolvedAggressor)
        {
            Limb? realLimb = activeHuman.GetCachedLimb(LimbType.Torso, excludeSevered: false);
            if (realLimb == null)
            {
                return;
            }

            float scaledStrength = normalizedStrength * charHealth.MaxVitality / 100f / (1f - resistance);
            Affliction affliction = prefab.Instantiate(NormalizeFloat(scaledStrength), resolvedAggressor);
            bool affectsVitality = entry.AffectsVitality;
            int prevCount = charHealth.afflictions.Count;

            ApplyAfflictionInternal(target, charHealth, realLimb, prefab, affliction, false, false);

            if (affectsVitality)
            {
                activeHuman.MarkVitalityDirty();
            }

            SyncActiveCycleAfterFallbackWrite(activeHuman, charHealth, in entry, realLimb, existing, prevCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        internal static void SetLimbAfflictionInCycle(
            NTHuman activeHuman,
            in NTPerfCache.StringAfflictionEntry entry,
            string fallbackId,
            LimbType limb,
            float strength,
            Character? aggressor)
        {
            SetAfflictionLimbCore(activeHuman.Human, fallbackId, in entry, limb, strength, aggressor, activeHuman);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        internal static void AddLimbAfflictionInCycle(
            NTHuman activeHuman,
            in NTPerfCache.StringAfflictionEntry entry,
            string fallbackId,
            LimbType limb,
            float delta,
            Character? aggressor)
        {
            if (delta == 0f)
            {
                return;
            }

            AddAfflictionLimbCore(activeHuman.Human, fallbackId, in entry, limb, delta, aggressor, activeHuman);
        }

        /// <summary>
        /// Sets a limb-specific affliction on a character with a given strength; replacing existing strength.
        /// </summary>
        /// <param name="Target">The character to add the affliction to.</param>
        /// <param name="AfflictionID">The affliction's identifier.</param>
        /// <param name="GivenLimbType"></param>
        /// <param name="Strength">The strength of the affliction.</param>
        /// <param name="Aggressor">Possible aggressor that caused the affliction.</param>
        /// <param name="PreviousStrength">Previous strength if hardcoded.</param>
        public static void SetAfflictionLimb(Character Target, string AfflictionID, LimbType GivenLimbType, float Strength, Character ?Aggressor = null, float PreviousStrength = 0)
        {
            NTPerfCache.TryGetStringAfflictionEntry(AfflictionID, out NTPerfCache.StringAfflictionEntry entry);
            NTHuman.TryGetActiveCycle(Target, out NTHuman? activeHuman);
            SetAfflictionLimbCore(Target, AfflictionID, in entry, GivenLimbType, Strength, Aggressor, activeHuman);
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void SetAfflictionLimbCore(
            Character Target,
            string AfflictionID,
            in NTPerfCache.StringAfflictionEntry entry,
            LimbType GivenLimbType,
            float Strength,
            Character? Aggressor,
            NTHuman? activeHuman)
        {
            GivenLimbType = ResolveLegAmputationLimb(Target, GivenLimbType, activeHuman);

            Limb? RealLimb = activeHuman != null
                ? activeHuman.GetCachedLimb(GivenLimbType, excludeSevered: false)
                : Target.AnimController.GetLimb(GivenLimbType, excludeSevered: false);
            if (RealLimb == null) return;

            AfflictionPrefab? Prefab = entry.Prefab;
            if (Prefab == null || Target == null || Target.CharacterHealth == null)
            {
                HF.PrintError(string.Format(
                    "Can't apply affliction to character limb\ncharacter = {0}, limbtype = {1}, affliction = {2}, strength = {3}",
                    Target != null ? Target.Name : "nil",
                    GivenLimbType.ToString(),
                    Prefab != null ? $"{Prefab.Name} ({Prefab.Identifier})" : AfflictionID ?? "nil",
                    Strength.ToString("F3")
                ));
                return;
            }

            CharacterHealth charHealth = Target.CharacterHealth;
            float normalizedStrength = NormalizeFloat(Strength);

            Affliction? existing;
            if (activeHuman != null)
            {
                existing = Prefab.LimbSpecific
                    ? activeHuman.GetLimbSnapByPrefabCompact(charHealth, entry.LimbSlotId, Prefab, RealLimb)
                    : activeHuman.GetGlobalSnap(charHealth, entry.AllSlotId);
            }
            else
            {
                existing = Prefab.LimbSpecific
                    ? NTPerfCache.GetAfflictionOnLimbByPrefabFast(charHealth, Prefab, RealLimb)
                    : NTPerfCache.GetAfflictionByPrefabFast(charHealth, Prefab);
            }

            if (existing == null)
            {
                if (normalizedStrength <= 0f)
                {
                    return;
                }
            }
            else if (Prefab.Duration == 0f && !ReferenceEquals(existing, charHealth.stunAffliction) && existing is not AfflictionHusk)
            {
                if (normalizedStrength <= 0f && existing.Strength <= 0f)
                {
                    if (Aggressor == null || ReferenceEquals(Aggressor, Target) || ReferenceEquals(existing.Source, Aggressor))
                    {
                        return;
                    }
                }
                else if (charHealth.MaxVitality == 100f && normalizedStrength > 0f)
                {
                    float expected = Math.Clamp(NormalizeFloat(normalizedStrength * 100f / 100f), 0f, Prefab.MaxStrength);
                    if (existing.Strength == expected && (Aggressor == null || ReferenceEquals(Aggressor, Target) || ReferenceEquals(existing.Source, Aggressor)))
                    {
                        return;
                    }
                }
            }

            float Resistance = activeHuman != null
                ? activeHuman.GetResistanceInCycleUnchecked(charHealth, Prefab, GivenLimbType)
                : NTPerfCache.GetResistanceFast(charHealth, Prefab, GivenLimbType);
            if (Resistance >= 1f)
            {
                return;
            }

            if (activeHuman != null
                && entry.CanFastWrite
                && activeHuman.CanFastWriteInCycle(charHealth)
                && (existing != null || !Prefab.LimbSpecific || (uint)RealLimb.HealthIndex < (uint)charHealth.limbHealths.Count))
            {
                ApplyAfflictionFastInCycle(
                    Target,
                    charHealth,
                    activeHuman,
                    in entry,
                    Prefab,
                    RealLimb,
                    existing,
                    normalizedStrength,
                    Resistance,
                    Aggressor,
                    allowStacking: false);
                return;
            }

            // Flip the resistances effects so we get the right values accounting for them
            float ScaledStrength = normalizedStrength * charHealth.MaxVitality / 100 / (1 - Resistance);
            Affliction Affliction = Prefab.Instantiate(NormalizeFloat(ScaledStrength), Aggressor);
            bool affectsVitality = entry.AffectsVitality;
            bool RecalculateVitality = activeHuman == null && affectsVitality;
            int prevCount = activeHuman != null ? charHealth.afflictions.Count : 0;

            ApplyAfflictionInternal(Target, charHealth, RealLimb, Prefab, Affliction, false, RecalculateVitality);

            if (activeHuman != null)
            {
                if (affectsVitality)
                {
                    activeHuman.MarkVitalityDirty();
                }

                SyncActiveCycleAfterFallbackWrite(activeHuman, charHealth, in entry, RealLimb, existing, prevCount);
            }
        }

        /// <summary>
        /// Adds a limb-specific affliction to a character with a given strength; adds on top of existing strength.
        /// </summary>
        /// <param name="Target">The character to add the affliction to.</param>
        /// <param name="AfflictionID">The affliction's identifier.</param>
        /// <param name="GivenLimbType">Limb to add the affliction to.</param>
        /// <param name="Strength">The strength of the affliction.</param>
        /// <param name="Aggressor">Possible aggressor that caused the affliction.</param>
        public static void AddAfflictionLimb(Character Target, string AfflictionID, LimbType GivenLimbType, float Strength, Character ?Aggressor = null)
        {
            if (Strength == 0f)
            {
                return;
            }

            NTPerfCache.TryGetStringAfflictionEntry(AfflictionID, out NTPerfCache.StringAfflictionEntry entry);
            NTHuman.TryGetActiveCycle(Target, out NTHuman? activeHuman);
            AddAfflictionLimbCore(Target, AfflictionID, in entry, GivenLimbType, Strength, Aggressor, activeHuman);
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void AddAfflictionLimbCore(
            Character Target,
            string AfflictionID,
            in NTPerfCache.StringAfflictionEntry entry,
            LimbType GivenLimbType,
            float Strength,
            Character? Aggressor,
            NTHuman? activeHuman)
        {
            GivenLimbType = ResolveLegAmputationLimb(Target, GivenLimbType, activeHuman);

            Limb? RealLimb = activeHuman != null
                ? activeHuman.GetCachedLimb(GivenLimbType, excludeSevered: false)
                : Target.AnimController.GetLimb(GivenLimbType, excludeSevered: false);
            if (RealLimb == null) return;

            if (Aggressor == null)
            {
                Aggressor = Target;
            }

            if (Strength < 0)
            {
                if (activeHuman != null
                    && activeHuman.CanFastReduceInCycle
                    && entry.AllSlotId >= 0
                    && !entry.Identifier.IsEmpty
                    && (Aggressor == null || Aggressor.characterTalents == null || Aggressor.characterTalents.Count == 0))
                {
                    CharacterHealth reduceHealth = Target.CharacterHealth;
                    if (reduceHealth != null
                        && reduceHealth.limbHealths.Count == 6
                        && (uint)RealLimb.HealthIndex < 6u)
                    {
                        activeHuman.EnsureSnapshotSynced(reduceHealth);
                        int healthIndex = RealLimb.HealthIndex;

                        bool hasTypeMatchOnLimb = false;
                        int[]? typeMatchLimbSlots = entry.TypeMatchLimbSlotIds;
                        if (typeMatchLimbSlots != null)
                        {
                            for (int i = 0; i < typeMatchLimbSlots.Length; i++)
                            {
                                if (activeHuman.GetLimbSnapByCompactSlotUnchecked(typeMatchLimbSlots[i], healthIndex) != null)
                                {
                                    hasTypeMatchOnLimb = true;
                                    break;
                                }
                            }
                        }

                        if (!hasTypeMatchOnLimb)
                        {
                            Affliction? existingReduce = activeHuman.GetLimbSnapByCompactSlotUnchecked(entry.LimbSlotId, healthIndex);
                            if (existingReduce == null)
                            {
                                return;
                            }

                            float amount = NormalizeFloat(-Strength);
                            if (amount <= 0f)
                            {
                                return;
                            }

                            if (existingReduce.Strength < amount)
                            {
                                existingReduce.Strength = 0f;
                                AchievementManager.OnAfflictionRemoved(existingReduce, Target);
                            }
                            else
                            {
                                existingReduce.Strength -= amount;
                            }

                            if (entry.AffectsVitality)
                            {
                                activeHuman.MarkVitalityDirty();
                            }

                            return;
                        }
                    }
                }

                Target.CharacterHealth.ReduceAfflictionOnLimb(
                    RealLimb,
                    entry.Identifier,
                    NormalizeFloat(-Strength),
                    null,
                    Aggressor);

                if (activeHuman != null && Target.CharacterHealth.afflictions.Count != activeHuman.SnapAfflictionCount)
                {
                    activeHuman.RefreshAfflictionSnapshot(Target.CharacterHealth);
                }

                return;
            }

            AfflictionPrefab? Prefab = entry.Prefab;
            if (Prefab == null || Target == null || Target.CharacterHealth == null)
            {
                return;
            }

            CharacterHealth charHealth = Target.CharacterHealth;
            float Resistance = activeHuman != null
                ? activeHuman.GetResistanceInCycle(charHealth, Prefab, GivenLimbType)
                : NTPerfCache.GetResistanceFast(charHealth, Prefab, GivenLimbType);

            if (Resistance >= 1f)
            {
                return;
            }

            Affliction? existing = null;
            if (activeHuman != null)
            {
                existing = Prefab.LimbSpecific
                    ? activeHuman.GetLimbSnapByPrefabCompact(charHealth, entry.LimbSlotId, Prefab, RealLimb)
                    : activeHuman.GetGlobalSnap(charHealth, entry.AllSlotId);

                if (entry.CanFastWrite
                    && activeHuman.CanFastWriteInCycle(charHealth)
                    && (existing != null || !Prefab.LimbSpecific || (uint)RealLimb.HealthIndex < (uint)charHealth.limbHealths.Count))
                {
                    ApplyAfflictionFastInCycle(
                        Target,
                        charHealth,
                        activeHuman,
                        in entry,
                        Prefab,
                        RealLimb,
                        existing,
                        Strength,
                        Resistance,
                        Aggressor,
                        allowStacking: true);
                    return;
                }
            }

            float ScaledStrength = Strength * charHealth.MaxVitality / 100 / (1 - Resistance);
            Affliction Affliction = Prefab.Instantiate(ScaledStrength, Aggressor);
            bool affectsVitality = entry.AffectsVitality;
            bool RecalculateVitality = activeHuman == null && affectsVitality;
            int prevCount = activeHuman != null ? charHealth.afflictions.Count : 0;

            // No need to manually calculate strength, just stack it - Lukako
            ApplyAfflictionInternal(Target, charHealth, RealLimb, Prefab, Affliction, true, RecalculateVitality);

            if (activeHuman != null)
            {
                if (affectsVitality)
                {
                    activeHuman.MarkVitalityDirty();
                }

                SyncActiveCycleAfterFallbackWrite(activeHuman, charHealth, in entry, RealLimb, existing, prevCount);
            }
        }

        /// <summary>
        /// Adds an affliction to a character, considering type resistance.
        /// </summary>
        /// <param name="Target">The character to add the affliction to.</param>
        /// <param name="AfflictionID">The affliction's identifier.</param>
        /// <param name="Strength">The amount of strength that should be added.</param>
        /// <param name="Aggressor">Possible aggressor that caused the affliction.</param>
        public static void AddAfflictionResisted(Character Target, string AfflictionID, float Strength, Character ?Aggressor = null)
        {
            if (Aggressor == null)
            {
                Aggressor = Target;
            }

            NTPerfCache.TryGetStringAfflictionEntry(AfflictionID, out NTPerfCache.StringAfflictionEntry entry);
            NTHuman.TryGetActiveCycle(Target, out NTHuman? activeHuman);

            Affliction? aff = null;
            if (!entry.Identifier.IsEmpty)
            {
                aff = activeHuman != null && entry.AllSlotId >= 0
                    ? activeHuman.GetGlobalSnap(Target.CharacterHealth, entry.AllSlotId)
                    : NTPerfCache.GetAfflictionFast(Target.CharacterHealth, entry.Identifier);
            }

            float PrevStrength = aff == null ? 0f : NormalizeFloat(aff.Strength);
            AfflictionPrefab prefab = entry.Prefab ?? AfflictionPrefab.Prefabs[entry.Identifier];
            float resistance = activeHuman != null
                ? activeHuman.GetResistanceInCycle(Target.CharacterHealth, prefab, LimbType.Torso)
                : NTPerfCache.GetResistanceFast(Target.CharacterHealth, prefab, LimbType.Torso);
            Strength *= 1 - resistance;

            SetAfflictionLimbCore(Target, AfflictionID, in entry, LimbType.Torso, NormalizeFloat(Strength + PrevStrength), Aggressor, activeHuman);
        }

        // Needed for some slow-acting Consumables. - Lukako
        /// <summary>
        /// Applies a given Affliction over a given Duration.
        /// </summary>
        /// <param name="Target">Character to apply the affliction to.</param>
        /// <param name="AfflictionID">Identifier of the affliction to apply.</param>
        /// <param name="TotalAmount">Total combined strength of applications.</param>
        /// <param name="Duration">Amount of time in seconds over which the application happens.</param>
        /// <param name="Aggressor">Character that's considered the one applying the affliction.</param>
        public static void ApplyAfflictionOverTime(Character Target, string AfflictionID, float TotalAmount, float Duration, Character ?Aggressor = null)
        {
            if (Aggressor == null)
            {
                Aggressor = Target;
            }

            int Applications = (int)Duration;
            if (Applications <= 0 || Target == null)
            {
                return;
            }

            float AfflictionAmountPerApplication = TotalAmount / Applications;

            void ApplyAfflictionAgain(int RemainingApplications)
            {
                if (RemainingApplications <= 0 || Target == null || Target.Removed)
                {
                    return;
                }

                HF.AddAffliction(Target, AfflictionID, AfflictionAmountPerApplication, Aggressor);

                LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
                {
                    ApplyAfflictionAgain(RemainingApplications - 1);
                }, 1000);
            }

            // Start the loop
            ApplyAfflictionAgain(Applications);
        }

        /// <summary>
        /// Applies a limb-specific affliction only when the clamped strength differs from the clamped previous strength.
        /// </summary>
        /// <param name="Character">The character to apply the affliction to.</param>
        /// <param name="LimbType">The limb type to apply the affliction to.</param>
        /// <param name="Identifier">The affliction's identifier.</param>
        /// <param name="Strength">The new strength of the affliction.</param>
        /// <param name="PreviousStrength">The previous strength of the affliction.</param>
        /// <param name="MinStrength">The minimum allowed strength.</param>
        /// <param name="MaxStrength">The maximum allowed strength.</param>
        public static void ApplyAfflictionChangeLimb(
            Character Character,
            LimbType LimbType,
            string Identifier,
            float Strength,
            float PreviousStrength,
            float MinStrength,
            float MaxStrength)
        {
            Strength = HF.Clamp(Strength, MinStrength, MaxStrength);
            PreviousStrength = HF.Clamp(PreviousStrength, MinStrength, MaxStrength);

            if (PreviousStrength != Strength)
            {
                SetAfflictionLimb(
                    Character,
                    Identifier,
                    LimbType,
                    Strength
                );
            }
        }


        // ---------------------------------------- Specific Affliction Helper Functions -------------------------------------------------- \\

        /// <summary>
        /// Dislocates a limb on a character.
        /// </summary>
        /// <param name="Character">Character whose limb will get dislocated.</param>
        /// <param name="GivenLimbType">Limb to dislocate.</param>
        /// <param name="Strength">Dislocation strength. Negative values will reduce it.</param>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public static void DislocateLimb(Character Character, LimbType GivenLimbType, float Strength = 1)
        {
            GivenLimbType = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);
            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                activeHuman.AddLimbAfflictionFast(NTPerfCache.WellKnownSlots.Dislocation, "dislocation", GivenLimbType, Strength, Character);
                return;
            }

            AddAfflictionLimb(Character, "dislocation", GivenLimbType, Strength, Character);
        }

        /// <summary>
        /// Fractures a limb on a character.
        /// </summary>
        /// <param name="Character">Character whose limb will get fractured.</param>
        /// <param name="GivenLimbType">Limb to fracture.</param>
        /// <param name="Strength">Fracture strength. Negative values will reduce it.</param>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public static void BreakLimb(Character Character, LimbType GivenLimbType, float Strength = 1)
        {
            GivenLimbType = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);

            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                if (GivenLimbType == LimbType.Head)
                {
                    activeHuman.AddLimbAfflictionFast(NTPerfCache.WellKnownSlots.FracturedSkull, "fracturedskull", GivenLimbType, Strength, Character);
                }
                else if (GivenLimbType == LimbType.Torso)
                {
                    activeHuman.AddLimbAfflictionFast(NTPerfCache.WellKnownSlots.FracturedRibs, "fracturedribs", GivenLimbType, Strength, Character);
                }
                else
                {
                    activeHuman.AddLimbAfflictionFast(NTPerfCache.WellKnownSlots.FracturedExtremity, "fracturedextremity", GivenLimbType, Strength, Character);

                    if (Strength > 0 && NTConfig.Hot.FracturesRemoveCasts
                        && activeHuman.HasAnyAfflictionInSnap(NTPerfCache.WellKnownSlots.PlasterCast))
                    {
                        activeHuman.SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.PlasterCast, "plastercast", GivenLimbType, 0);
                    }
                }
                return;
            }

            if (GivenLimbType == LimbType.Head)
            {
                AddAfflictionLimb(Character, "fracturedskull", GivenLimbType, Strength, Character);
            } 
            else if (GivenLimbType == LimbType.Torso) 
            {
                AddAfflictionLimb(Character, "fracturedribs", GivenLimbType, Strength, Character);
            } 
            else
            {
                AddAfflictionLimb(Character, "fracturedextremity", GivenLimbType, Strength, Character);

                if (Strength > 0 && NTConfig.Hot.FracturesRemoveCasts)
                {
                    SetAfflictionLimb(Character, "plastercast", GivenLimbType, 0);
                }
            }
        }

        /// <summary>
        /// Cuts an artery of a character.
        /// </summary>
        /// <param name="Character">Character to cut an artery of.</param>
        /// <param name="GivenLimbType">Limb to cut the artery of.</param>
        /// <param name="Strength">Arterial Cut strength. Negative values will reduce it.</param>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public static void ArteryCutLimb(Character Character, LimbType GivenLimbType, float Strength = 1)
        {
            GivenLimbType = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);
            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                if (GivenLimbType == LimbType.Torso)
                {
                    activeHuman.AddGlobalAfflictionFast(NTPerfCache.WellKnownSlots.AorticRupture, "aorticrupture", Strength);
                }
                else
                {
                    activeHuman.AddLimbAfflictionFast(NTPerfCache.WellKnownSlots.ArterialCut, "arterialcut", GivenLimbType, Strength, Character);
                }
                return;
            }

            if (GivenLimbType == LimbType.Torso)
            {
                AddAffliction(Character, "aorticrupture", Strength);
            }
            else
            {
                AddAfflictionLimb(Character, "arterialcut", GivenLimbType, Strength, Character);
            }
        }

        /// <summary>
        /// Checks to see if a limb is dislocated.
        /// </summary>
        /// <param name="Character">Character to check.</param>
        /// <param name="GivenLimbType">Limb to check.</param>
        /// <param name="IsArm">Manual toggle for arm-locking functionality.</param>
        /// <returns>True if the limb is dislocated, else False. Additionally, returns a MinAmount of 100 if IsArm is True; else MinAmount is 0.</returns>
        public static bool LimbIsDislocated(Character Character, LimbType GivenLimbType, bool IsArm = false)
        {
            GivenLimbType = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);

            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                int slot = NTPerfCache.WellKnownSlots.Dislocation;
                return activeHuman.HasAnyAfflictionInSnap(slot)
                    && activeHuman.HasLimbAfflictionFast(slot, GivenLimbType, "dislocation", IsArm ? 100f : 0f);
            }

            if (IsArm) 
            { 
                return HasAfflictionLimb(Character, "dislocation", GivenLimbType, 100); 
            }

            return HasAfflictionLimb(Character, "dislocation", GivenLimbType);
        }

        /// <summary>
        /// Checks to see if a limb is fractured.
        /// </summary>
        /// <param name="Character">Character to check.</param>
        /// <param name="GivenLimbType">Limb to check.</param>
        /// <param name="IsArm">Manual toggle for arm-locking functionality.</param>
        /// <returns>True if the limb is fractured, else False. Additionally, returns a MinAmount of 100 if IsArm is True; else MinAmount is 0.</returns>
        public static bool LimbIsBroken(Character Character, LimbType GivenLimbType, bool IsArm = false)
        {
            GivenLimbType = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);
            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                int slot = NTPerfCache.WellKnownSlots.FracturedExtremity;
                return activeHuman.HasAnyAfflictionInSnap(slot)
                    && activeHuman.HasLimbAfflictionFast(slot, GivenLimbType, "fracturedextremity", IsArm ? 100f : 0f);
            }

            if (IsArm) 
            { 
                return HasAfflictionLimb(Character, "fracturedextremity", GivenLimbType, 100); 
            }

            return HasAfflictionLimb(Character, "fracturedextremity", GivenLimbType, 0);
        }

        /// <summary>
        /// Checks to see if a limb has an arterial cut.
        /// </summary>
        /// <param name="Character">Character to check.</param>
        /// <param name="GivenLimbType">Limb to check.</param>
        /// <returns>True if the limb has an arterial cut, else False.</returns>
        public static bool LimbIsArterialCut(Character Character, LimbType GivenLimbType)
        {
            GivenLimbType = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);
            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                int slot = NTPerfCache.WellKnownSlots.ArterialCut;
                return activeHuman.HasAnyAfflictionInSnap(slot)
                    && activeHuman.HasLimbAfflictionFast(slot, GivenLimbType, "arterialcut");
            }

            return HasAfflictionLimb(Character, "arterialcut", GivenLimbType);
        }

        /// <summary>
        /// Checks if Surgery can be performed on a character.
        /// </summary>
        /// <param name="Character">The character that gets checked for Surgery Viability.</param>
        /// <returns>'True' if Surgery can be performed; otherwise 'False'.</returns>
        public static bool CanPerformSurgeryOn(Character Character)
        {
            return HasAffliction(Character, "analgesia", 1) || HasAffliction(Character, "unconsciousness", (float).1);
        }

        /// <summary>
        /// Grants a character temporary immunity to traumatic shock when they are created if they have a surgery incision.
        /// </summary>
        /// <param name="character">The character to grant temporary traumatic shock immunity.</param>
        public static void GiveTraumaticShockImmunity(params object[] args)
        {
            var character = args[0] as Character;
            
            LuaCsSetup.Instance.Timer.Wait((params object[] _) =>
            {
                if (HasAffliction(character, "surgeryincision"))
                {
                    SetAffliction(character, "tshocktimeout", 300f);
                }
            }, 5000);
        }


        /// <summary>
        /// Handles fibrillation.
        /// </summary>
        /// <param name="Character">Character to undergo fibrillation.</param>
        /// <param name="Amount">Amount of fibrillation to experience.</param>
        public static void Fibrillate(Character Character, float Amount)
        {
            float Tachycardia = GetAfflictionStrength(Character, "increasedheartrate");
            float Fibrillation = GetAfflictionStrength(Character, "fibrillation");
            float CardiacArrest = GetAfflictionStrength(Character, "cardiacarrest");

            // Already in cardiac arrest? Don't do anything.
            if (CardiacArrest > 0) 
            { 
                return; 
            }

            float PreviousAmount = Tachycardia / 5;
            if (Fibrillation > 0) 
            { 
                PreviousAmount = 20 + Fibrillation; 
            }

            float NewAmount = PreviousAmount + Amount;

            //0 - 20: 0 - 100 % tachycardia
            // 20 - 120: 0 - 100 % fibrillation
            // > 120: cardiac arrest

            if (NewAmount < 20)
            {
                Tachycardia = NewAmount * 5;
                Fibrillation = 0;
            }
            else
            {
                if (NewAmount < 120)
                {
                    Tachycardia = 0;
                    Fibrillation = NewAmount - 20;
                }
                else
                {
                    Tachycardia = 0;
                    Fibrillation = 0;
                    SetAffliction(Character, "cardiacarrest", 10, Character, CardiacArrest);
                }
            }

            SetAffliction(Character, "increasedheartrate", Tachycardia, Character, 0);
            SetAffliction(Character, "fibrillation", Fibrillation, Character, 0);
        }

        /// <summary>
        /// Should the limb of this character be locked?
        /// </summary>
        /// <param name="C">The character to check.</param>
        /// <param name="Limb">The limb to check.</param>
        /// <param name="Key">The stat relevant for this limb.</param>
        /// <returns>True if it should, else False.</returns>
        public static bool LimbLockedInitial(NTHuman C, LimbType Limb, string Key)
        {
            if (C.HasSymptom(Key))
            {
                return true;
            }

            return LimbLockedAfterSymptomCheck(C, Limb);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool LimbLockedInitialFast(NTHuman C, LimbType Limb, NTAfflictions.NTAfflictionPrefab? symptomPrefab, string Key)
        {
            if (C.HasSymptomFast(symptomPrefab, Key))
            {
                return true;
            }

            return LimbLockedAfterSymptomCheck(C, Limb);
        }

        private static bool LimbLockedAfterSymptomCheck(NTHuman C, LimbType Limb)
        {
            LimbType normLimb = NTPerfCache.NormalizeLimbTypeFast(Limb);
            if (C.IsInUpdateCycle)
            {
                if (normLimb != LimbType.Torso && normLimb != LimbType.None)
                {
                    int limbIdx = NTPerfCache.LimbTypeToIndex(normLimb);
                    if (limbIdx >= 0 && C.IsLimbSeveredInCycle(limbIdx))
                    {
                        return true;
                    }
                }
            }
            else
            {
                if (LimbIsAmputated(C.Human, Limb))
                {
                    return true;
                }

                NTPerfCache.WellKnownSlots.EnsureFresh();
            }

            bool isArm = Limb == LimbType.LeftArm || Limb == LimbType.RightArm;

            int dislocationSlot = NTPerfCache.WellKnownSlots.Dislocation;
            if (C.HasAnyAfflictionInSnap(dislocationSlot)
                && C.HasLimbAfflictionFast(dislocationSlot, normLimb, "dislocation", isArm ? 100f : 0f)
                && C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.AfAdrenaline, "afadrenaline") <= 0f
                && C.GetLimbStrengthFast(NTPerfCache.WellKnownSlots.Bandaged, Limb, "bandaged") <= 0f
                && C.GetLimbStrengthFast(NTPerfCache.WellKnownSlots.BandagedDirty, Limb, "bandageddirty") <= 0f)
            {
                return true;
            }

            int fractureSlot = NTPerfCache.WellKnownSlots.FracturedExtremity;
            if (C.HasAnyAfflictionInSnap(fractureSlot)
                && C.HasLimbAfflictionFast(fractureSlot, normLimb, "fracturedextremity", isArm ? 100f : 0f)
                && C.GetGlobalStrengthFast(NTPerfCache.WellKnownSlots.AfAdrenaline, "afadrenaline") <= 0f
                && C.GetLimbStrengthFast(NTPerfCache.WellKnownSlots.PlasterCast, Limb, "plastercast") <= 0f)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Calculates organ damage / regeneration for non-kidney organs.
        /// </summary>
        /// <param name="C">The character whose organs are changed.</param>
        /// <param name="DamageValue">Current organ damage amount.</param>
        /// <param name="NoMaxStrength">Should the maximum amount of damage be uncapped?</param>
        /// <returns>Amended damage value as a double.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float OrganDamageCalc(NTHuman C, float DamageValue, float deltaTime,bool NoMaxStrength = false)
        {
            if (DamageValue >= 99 && !(NoMaxStrength))
            {
                return 100;
            }

            return DamageValue - 0.01f 
                * C.GetFloatStatFast(NTStats.BuiltinFloatSlot.HealingRate)
                * C.GetFloatStatFast(NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier)
                * deltaTime;
        }

        /// <summary>
        /// Calculates organ damage / regeneration for kidneys.
        /// </summary>
        /// <param name="C">The character whose organs are changed.</param>
        /// <param name="DamageValue">Current organ damage amount.</param>
        /// <returns>Amended damage value as a double.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float KidneyDamageCalc(NTHuman C, float DamageValue, float deltaTime)
        {
            if (DamageValue >= 99)
            {
                return 100;
            }

            if (DamageValue >= 50)
            {
                if (DamageValue <= 51)
                { 
                    return DamageValue; 
                }

                return DamageValue - 0.01f * C.GetFloatStatFast(NTStats.BuiltinFloatSlot.HealingRate) * C.GetFloatStatFast(NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier) * deltaTime;
            }
            return DamageValue - 0.02f * C.GetFloatStatFast(NTStats.BuiltinFloatSlot.HealingRate) * C.GetFloatStatFast(NTStats.BuiltinFloatSlot.SpecificOrganDamageHealMultiplier) * deltaTime;
        }

        // ---------------------------------------- Client Related Helper Functions -------------------------------------------------- \\

        public static bool IsWorkshopPackageEnabledByID(ContentPackage Package, string DesiredPackageIdentifier)
        {
            if (Package == null)
            {
                return false;
            }

            string CurrentPackageID = Package.UgcId.ToString();

            if (CurrentPackageID == DesiredPackageIdentifier)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Converts a character to a client.
        /// </summary>
        /// <param name="Character">The character to convert.</param>
        /// <returns>Client object if valid, else null.</returns>
        public static Client ?CharacterToClient(Character Character)
        {
#if SERVER
            foreach (Client client in GameMain.Server.ConnectedClients)
            {
                if (client.Character == Character)
                {
                    return client;
                }
            }
#endif

            return null;
        }

        /// <summary>
        /// Converts a username to a client.
        /// </summary>
        /// <param name="Name">The username to convert.</param>
        /// <returns>Client object if valid, else null.</returns>
        public static Client ?ClientFromName(string Name)
        {
#if SERVER
            foreach (Client client in GameMain.Server.ConnectedClients)
            {
                if (client.Name == Name)
                {
                    return client;
                }
            }
#endif

            return null;
        }

        /// <summary>
        /// Determines which items should be dynamically removed and which should not.
        /// </summary>
        /// <returns>A list of items to use.</returns>
        public static Dictionary<string, bool> DynamicUnavailableItems()
        {
            Dictionary<string, bool> blockedItems = new Dictionary<string, bool>();

            // Hardmode Aortic Rupture; enable/disable stent + balloon
            if (!NTConfig.Get("NT_HardmodeAorticRupture", false))
            {
                blockedItems["medstent"] = true;
                blockedItems["endovascballoon"] = true;
            }

            // Sodium Nitroprusside
            if (!NTConfig.Get("NT_DoNitroprusside", false))
            {
                blockedItems["pressuremeds"] = true;
            }

            // Organ scalpels
            if (!NTConfig.Get("NT_DoOrganScalpels", false))
            {
                blockedItems["organscalpel_liver"] = true;
                blockedItems["organscalpel_kidneys"] = true;
                blockedItems["organscalpel_heart"] = true;
                blockedItems["organscalpel_lungs"] = true;
                blockedItems["organscalpel_brain"] = true;
                blockedItems["surgerytoolboxsetscalpel"] = true;
            }

            return blockedItems;
        }

        // ---------------------------------------- Lua Helper Functions -------------------------------------------------- \\

        // larp
        public static float Lerp(float A, float B, float T)
        {
            return float.Lerp(A, B, T);
        }

        public static float Clamp(float Value, float Minimum, float Maximum)
        {
            return Math.Clamp(Value, Minimum, Maximum);
        }

        public static float Round(float Value, int NumberOfDecimalPlaces = 0)
        {
            return MathF.Round(Value, NumberOfDecimalPlaces);
        }

        public static bool StartsWith(string String, string Start)
        {
            return String.StartsWith(Start);
        }

        public static string[] SplitString(string StringToSplit, string Separator)
        {
            return StringToSplit.Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries);
        }

        public static string ReplaceString(string StringToReplace, string ValueToReplace, string ValueToReplaceWith)
        {
            return StringToReplace.Replace(ValueToReplace, ValueToReplaceWith);
        }

        public static float Distance(Vector2 Pos1, Vector2 Pos2)
        {
            return Vector2.Distance(Pos1, Pos2);
        }

        public static bool TableContains(Table Table, DynValue Value)
        {
            if (Table == null) return false;

            string ?Target = Value.ToObject()?.ToString();

            foreach (var Pair in Table.Pairs)
            {
                if (Pair.Value.ToObject()?.ToString() == Target)
                {
                    return true; 
                }
            }

            return false;
        }

        // ---------------------------------------- NEW AMPUTATION FUNCTIONS ----------------------------------------

        /// <summary>
        /// Checks to see if a limb was amputated.
        /// </summary>
        /// <param name="Character">Character to check.</param>
        /// <param name="GivenLimbType">Limb to check.</param>
        /// <returns>True if the limb was amputated, else False.</returns>
        public static bool LimbIsAmputated(Character Character, LimbType GivenLimbType)
        {
            LimbType Extremity = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);
            if (Extremity == LimbType.Torso || Extremity == LimbType.None)
            {
                return false;
            }

            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                int limbIdx = NTPerfCache.LimbTypeToIndex(Extremity);
                if (limbIdx >= 0)
                {
                    return activeHuman.IsLimbSeveredInCycle(limbIdx);
                }
            }

            var Limbs = Character?.AnimController?.Limbs;
            if (Limbs == null) return false;

            for (int i = 0; i < Limbs.Length; i++)
            {
                Limb? SubLimb = Limbs[i];
                if (SubLimb != null && SubLimb.IsSevered && NTPerfCache.NormalizeLimbTypeFast(SubLimb.type) == Extremity)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Amputates an extremity by applying the amputation_nt affliction; its XML BreakLimb effect does the actual severing.
        /// </summary>
        /// <param name="Character">Character whose limb will be amputated.</param>
        /// <param name="GivenLimbType">The limb to amputate.</param>
        /// <param name="Attacker">A possible attacker that caused the amputation.</param>
        /// <returns>True if the affliction was applied, False if the limb was already gone.</returns>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public static bool AmputateLimb(Character Character, LimbType GivenLimbType, Character? Attacker = null, bool IsTraumatic = false)
        {
            GivenLimbType = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);

            if (!IsAmputatableLimb(GivenLimbType))
            {
                HF.PrintError($"Tried to amputate {GivenLimbType}, which is not a valid limb. Please report this!");
                return false;
            }

            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                if (IsTraumatic)
                {
                    activeHuman.SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.ArterialCut, "arterialcut", GivenLimbType, 100f, null);
                }

                activeHuman.SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.Gangrene, "gangrene", GivenLimbType, 0f, null);
                activeHuman.SetLimbAfflictionFast(NTPerfCache.WellKnownSlots.AmputationNt, "amputation_nt", GivenLimbType, 100f, null);

                return true;
            }

            if (IsTraumatic)
            {
                SetAfflictionLimb(Character, "arterialcut", GivenLimbType, 100f, null);
            }

            SetAfflictionLimb(Character, "gangrene", GivenLimbType, 0f, null);
            SetAfflictionLimb(Character, "amputation_nt", GivenLimbType, 100f, null);

            return true;
        }

        private readonly struct PendingAmputationGuard
        {
            public readonly Character Target;
            public readonly LimbType Limb;
            public readonly double ExpireTime;

            public PendingAmputationGuard(Character target, LimbType limb, double expireTime)
            {
                Target = target;
                Limb = limb;
                ExpireTime = expireTime;
            }
        }

        private static readonly List<PendingAmputationGuard> RecentAmputations = new(4);

        internal static void ClearRecentAmputations()
        {
            if (RecentAmputations.Count > 0)
            {
                RecentAmputations.Clear();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static bool TryRegisterRecentAmputation(Character target, LimbType limb)
        {
            double now = Timing.TotalTime;
            bool found = false;
            for (int i = RecentAmputations.Count - 1; i >= 0; i--)
            {
                PendingAmputationGuard entry = RecentAmputations[i];
                if (now >= entry.ExpireTime || now < entry.ExpireTime - 2.001 || entry.Target.Removed || entry.Target.IdFreed)
                {
                    int last = RecentAmputations.Count - 1;
                    if (i != last)
                    {
                        RecentAmputations[i] = RecentAmputations[last];
                    }
                    RecentAmputations.RemoveAt(last);
                }
                else if (ReferenceEquals(entry.Target, target) && entry.Limb == limb)
                {
                    found = true;
                }
            }

            if (found)
            {
                return false;
            }

            RecentAmputations.Add(new PendingAmputationGuard(target, limb, now + 2.0));
            return true;
        }

        internal static void PreJitAmputationHelpers()
        {
            try
            {
                const BindingFlags InstFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

                MethodInfo? tryReg = typeof(HF).GetMethod(nameof(TryRegisterRecentAmputation), StaticFlags);
                if (tryReg != null) RuntimeHelpers.PrepareMethod(tryReg.MethodHandle);

                Type guardListType = typeof(List<PendingAmputationGuard>);
                RuntimeTypeHandle[] guardInst = [typeof(PendingAmputationGuard).TypeHandle];
                MethodInfo? guardAdd = guardListType.GetMethod(nameof(List<PendingAmputationGuard>.Add), InstFlags);
                if (guardAdd != null) RuntimeHelpers.PrepareMethod(guardAdd.MethodHandle, guardInst);
                MethodInfo? guardRemoveAt = guardListType.GetMethod(nameof(List<PendingAmputationGuard>.RemoveAt), InstFlags);
                if (guardRemoveAt != null) RuntimeHelpers.PrepareMethod(guardRemoveAt.MethodHandle, guardInst);

                Type spawnListType = typeof(List<PendingCharacterItemSpawn>);
                RuntimeTypeHandle[] spawnInst = [typeof(PendingCharacterItemSpawn).TypeHandle];
                MethodInfo? spawnAdd = spawnListType.GetMethod(nameof(List<PendingCharacterItemSpawn>.Add), InstFlags);
                if (spawnAdd != null) RuntimeHelpers.PrepareMethod(spawnAdd.MethodHandle, spawnInst);
            }
            catch
            {
            }
        }

        /// <summary>
        /// Amputates an extremity and gives the surgeon the respective limb item.
        /// </summary>
        /// <param name="UsingCharacter">Character performing the surgery.</param>
        /// <param name="GivenLimbType">The limb to amputate.</param>
        /// <param name="TargetCharacter">Character receiving the surgery.</param>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public static void AmputateLimbAndGenerateItem(Character UsingCharacter, LimbType GivenLimbType, Character TargetCharacter, bool IsTraumatic = false)
        {
            if (TargetCharacter == null || TargetCharacter.Removed) return;

            GivenLimbType = NTPerfCache.NormalizeLimbTypeFast(GivenLimbType);

            if (!IsAmputatableLimb(GivenLimbType))
            {
                HF.PrintError($"Tried to amputate {GivenLimbType}, which is not a valid limb. Please report this!");
                return;
            }

            // If the limb is already considered, move on. This prevents 2 different damage types from simultaneously dropping a limb.
            if (LimbIsAmputated(TargetCharacter, GivenLimbType) || !TryRegisterRecentAmputation(TargetCharacter, GivenLimbType))
            {
                return;
            }

            if (GivenLimbType == LimbType.Head)
            {
                GetItemInHeadWearFast(TargetCharacter)?.Drop(TargetCharacter, true);
            }

            bool hasGangrene = NTHuman.TryGetActiveCycle(TargetCharacter, out NTHuman? activeHuman)
                ? activeHuman.HasLimbAfflictionFast(NTPerfCache.WellKnownSlots.Gangrene, GivenLimbType, "gangrene", 15f)
                : HasAfflictionLimb(TargetCharacter, "gangrene", GivenLimbType, 15);
            bool dropLimb = !hasGangrene;

            // Check whether the limb has an equipped prosthetic.
            InvSlotType ProstheticSlot = LimbToProstheticSlot(GivenLimbType);
            Item? HasProsthetic = ProstheticSlot != InvSlotType.None ? GetItemInProstheticSlotFast(TargetCharacter, ProstheticSlot) : null;

            if (!AmputateLimb(TargetCharacter, GivenLimbType, UsingCharacter, IsTraumatic)) return;

            // Drop prosthetic only on traumatic amputation.
            if (IsTraumatic)
            {
                HasProsthetic?.Drop(TargetCharacter, ignoreStuckInHand: true);
            }

            // Do not generate a limb item if a prosthetic was present or gangrene prevents it.
            if (HasProsthetic != null || !dropLimb) return;

            string? itemIdentifier = GivenLimbType switch
            {
                LimbType.RightLeg => "rleg",
                LimbType.LeftLeg => "lleg",
                LimbType.RightArm => "rarm",
                LimbType.LeftArm => "larm",
                LimbType.Head => IsTraumatic ? "headta" : "headsa",
                _ => null
            };

            if (itemIdentifier == null) return;

            if (IsTraumatic)
            {
                SpawnItemAtCharacter(itemIdentifier, TargetCharacter);
                return;
            }

            GiveItem(UsingCharacter, itemIdentifier);
            GiveSurgerySkill(UsingCharacter, 0.5f);
        }

        /// <summary>
        /// Regenerates a severed extremity (see Amputations.RegenerateLimb).
        /// </summary>
        /// <param name="Character">Character whose limb will be regenerated.</param>
        /// <param name="GivenLimbType">Any limb of the extremity to regenerate.</param>
        /// <returns>True if something was regenerated, else False.</returns>
        public static void RegenerateLimb(Character Character, LimbType GivenLimbType, Character UsingCharacter)
        {
            Amputations.RegenerateLimb(Character, GivenLimbType);
            if (NTHuman.TryGetActiveCycle(Character, out NTHuman? activeHuman))
            {
                activeHuman.RefreshSeveredMask();
            }
        }

        /// <summary>
        /// Returns the people to a given person in the form Dictionary<NTHuman,Double (Float)>
        /// </summary>
        public static Dictionary<NTHuman,Double> GetNTHumansTo(Character Person, Double MaxDistance = 100)
        {
            Dictionary<NTHuman, Double> People = new() { };

            foreach (KeyValuePair<Character,NTHuman> kvp in NTHuman.NTHumans)
            {
                NTHuman Human = kvp.Value;
                Character HumanCharacter = kvp.Key;

                Double Distance = Abs(Person.WorldPosition.Length() - HumanCharacter.WorldPosition.Length());

                if (Distance < MaxDistance)
                {
                    People[Human] = Distance;
                }
            }

            return People;
        }
    }
}