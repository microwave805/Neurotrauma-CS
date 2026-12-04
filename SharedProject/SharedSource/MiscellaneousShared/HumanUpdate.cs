using static Neurotrauma.NTAfflictions;

namespace Neurotrauma;

public class NTHumanUpdate
{
    private static int UpdateIntervalHigh = Math.Max(1, (int)Math.Round(NTConfig.Get("NT_UpdateInterval_High", 120f)));
    private static int UpdateIntervalMedium = UpdateIntervalHigh * 2;
    private static int UpdateIntervalLow = UpdateIntervalHigh * 3;
    private static int UpdateIntervalMonster = UpdateIntervalHigh * 3;

    /// <summary>
    /// Returns the update interval (in ticks) for a given affliction priority.
    /// </summary>
    public static int GetUpdateInterval(NTAfflictions.AfflictionPriority priority)
    {
        return priority switch
        {
            NTAfflictions.AfflictionPriority.HIGH => UpdateIntervalHigh,
            NTAfflictions.AfflictionPriority.MEDIUM => UpdateIntervalMedium,
            NTAfflictions.AfflictionPriority.LOW => UpdateIntervalLow,
            _ => throw new ArgumentOutOfRangeException(nameof(priority), priority, null)
        };
    }

    private static void RefreshIntervals()
    {
        int high = (int)Math.Round(NTConfig.Hot.UpdateIntervalHigh);
        if (high < 1) high = 1;
        UpdateIntervalHigh = high;
        UpdateIntervalMedium = high * 2;
        UpdateIntervalLow = high * 3;
        UpdateIntervalMonster = high * 3;
    }

    // Exact private static field names preserved for external inspection/reset compatibility.
    private static int TickHigh = 0;
    private static int TickMedium = 0;
    private static int TickLow = 0;
    private static int TickMonster = 0;

    private static readonly List<Character> waveCharacters = new(64);
    private static readonly List<AfflictionPriority> cachedEventPriorities = new(3);
    private static int waveCursor = 0;
    private static int waveTotalTicks = 0;
    private static int wavePrioMask = 0;
    private static int nextWorkTick = 0;
    private static int nextIdleStopTick = 0;
    private static bool waveUpdateMonsters = false;
    private static bool waveActive = false;

    private static readonly Identifier BloodlossId = NTPerfCache.GetIdentifier("bloodloss");
    private static readonly Identifier OxygenLowId = NTPerfCache.GetIdentifier("oxygenlow");

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void UpdateNextWorkTick()
    {
        int count = waveCharacters.Count;
        if (count == 0 || waveCursor >= count || !NTConfig.Hot.Calculations)
        {
            nextWorkTick = UpdateIntervalHigh + 1;
            nextIdleStopTick = UpdateIntervalHigh;
        }
        else
        {
            int workTick = (int)(((long)(waveCursor + 1) * waveTotalTicks + count - 1) / count);
            nextWorkTick = workTick;
            nextIdleStopTick = workTick < UpdateIntervalHigh ? workTick : UpdateIntervalHigh;
        }
    }

    private static void ClearWaveState()
    {
        if (waveCharacters.Count > 0)
        {
            waveCharacters.Clear();
        }
        waveCursor = 0;
        waveTotalTicks = 0;
        wavePrioMask = 0;
        nextWorkTick = 0;
        nextIdleStopTick = 0;
        waveUpdateMonsters = false;
        waveActive = false;
    }

    private static void BeginWave()
    {
        NTConfig.RefreshHotCache();
        RefreshIntervals();

        waveCharacters.Clear();
        waveCursor = 0;
        waveTotalTicks = UpdateIntervalHigh;
        wavePrioMask = 0;
        waveUpdateMonsters = false;
        waveActive = true;

        if (!NTConfig.Hot.Calculations)
        {
            UpdateNextWorkTick();
            return;
        }

        NTPerfCache.EnsurePrefabCollectionFresh();
        NTPerfCache.EnsureCachesFreshForCycle();
        NTPerfCache.RefreshWaveHookFlags(LuaCsSetup.Instance?.EventService);

        int remainingTicks = Math.Max(1, UpdateIntervalHigh - TickHigh);
        int prioMask = 1 << (int)AfflictionPriority.HIGH;
        if (TickMedium + remainingTicks >= UpdateIntervalMedium)
        {
            prioMask |= 1 << (int)AfflictionPriority.MEDIUM;
        }
        if (TickLow + remainingTicks >= UpdateIntervalLow)
        {
            prioMask |= 1 << (int)AfflictionPriority.LOW;
        }

        bool updateMonsters = TickMonster + remainingTicks >= UpdateIntervalMonster;
        wavePrioMask = prioMask;
        waveUpdateMonsters = updateMonsters;

        var charList = Character.CharacterList;
        int charCount = charList.Count;
        for (int i = 0; i < charCount; i++)
        {
            Character character = charList[i];
            if (character == null || character.IsDead || character.IdFreed)
            {
                continue;
            }

            if (character.IsHuman || updateMonsters)
            {
                waveCharacters.Add(character);
            }
        }

        UpdateNextWorkTick();
    }

    private static List<AfflictionPriority> FillEventPriorities(int prioMask)
    {
        cachedEventPriorities.Clear();
        if ((prioMask & (1 << (int)AfflictionPriority.HIGH)) != 0)
        {
            cachedEventPriorities.Add(AfflictionPriority.HIGH);
        }
        if ((prioMask & (1 << (int)AfflictionPriority.MEDIUM)) != 0)
        {
            cachedEventPriorities.Add(AfflictionPriority.MEDIUM);
        }
        if ((prioMask & (1 << (int)AfflictionPriority.LOW)) != 0)
        {
            cachedEventPriorities.Add(AfflictionPriority.LOW);
        }
        return cachedEventPriorities;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void ThinkUpdate()
    {
        if (!HF.InGame())
        {
            if (waveActive || waveCharacters.Count > 0)
            {
                ClearWaveState();
            }
            HF.ClearRecentAmputations();
            if (HF.HasPendingDeferredWork)
            {
                HF.ClearPendingArmLocks();
                HF.ClearPendingItemSpawns();
            }
            return;
        }

        if (HF.GameIsPaused()) return;

        if (HF.HasPendingDeferredWork)
        {
            HF.FlushPendingArmLocks();
            HF.FlushPendingItemSpawns();
        }

        if (TickHigh == 0 && TickMedium == 0 && TickLow == 0 && TickMonster == 0)
        {
            ClearWaveState();
        }

        if (TickHigh == 0 || (!waveActive && TickHigh + 1 >= UpdateIntervalHigh))
        {
            BeginWave();
        }

        TickHigh++;
        TickMedium++;
        TickLow++;
        TickMonster++;

        if (waveActive && TickHigh < nextIdleStopTick)
        {
            return;
        }

        if (waveActive && waveCursor < waveCharacters.Count && NTConfig.Hot.Calculations)
        {
            int count = waveCharacters.Count;
            int targetCursor = TickHigh >= waveTotalTicks
                ? count
                : (int)((long)TickHigh * count / waveTotalTicks);

            if (waveCursor < targetCursor)
            {
                bool prevUseWaveHookFlags = NTPerfCache.UseWaveHookFlags;
                NTPerfCache.UseWaveHookFlags = true;
                try
                {
                    float deltaTime = (float)UpdateIntervalHigh / 60f;
                    while (waveCursor < targetCursor)
                    {
                        Character character = waveCharacters[waveCursor++];
                        if (character == null || !HF.IsCharacterValid(character) || character.IsDead)
                        {
                            continue;
                        }

                        if (character.IsHuman)
                        {
                            ExecuteHumanUpdate(character, wavePrioMask, deltaTime);
                        }
                        else if (waveUpdateMonsters)
                        {
                            ExecuteMonsterUpdate(character);
                        }
                    }
                }
                finally
                {
                    NTPerfCache.UseWaveHookFlags = prevUseWaveHookFlags;
                }

                UpdateNextWorkTick();
            }
        }

        if (TickHigh >= UpdateIntervalHigh)
        {
            TickHigh = 0;
            if (TickMedium >= UpdateIntervalMedium) TickMedium = 0;
            if (TickLow >= UpdateIntervalLow) TickLow = 0;
            if (TickMonster >= UpdateIntervalMonster) TickMonster = 0;
            ClearWaveState();
            RefreshIntervals();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void ExecuteHumanUpdate(Character character, int prioMask, float deltaTime)
    {
        NTHuman? ntHuman = NTHuman.getNTHumanFromCharacter(character);
        if (ntHuman == null)
        {
            new NTHuman(character);
            return;
        }

        try
        {
            ntHuman.BeginUpdateCycle();

            if (!ntHuman.HasGlobalAfflictionFast(NTPerfCache.WellKnownSlots.Luabotomy, "luabotomy"))
            {
                return;
            }

            ntHuman.PreHook(deltaTime);
            ntHuman.UpdateStats(deltaTime);

            if (ntHuman.HasFetchOrUpdateAfflictionsSubscribersInCycle())
            {
                List<AfflictionPriority> eventPriorities = FillEventPriorities(prioMask);
                List<KeyValuePair<string, LimbType>> aff = ntHuman.FetchAfflictions(eventPriorities);
                ntHuman.UpdateAfflictions(aff, deltaTime);
            }
            else
            {
                ntHuman.FetchAndUpdateAfflictionsFast(prioMask, deltaTime);
            }

            ntHuman.PostHook(deltaTime);
        }
        finally
        {
            ntHuman.EndUpdateCycle();
        }
    }

    private static void ExecuteMonsterUpdate(Character monster)
    {
        CharacterHealth charHealth = monster.CharacterHealth;
        if (charHealth == null) return;

        float bloodLoss = 0f;
        float oxygenLow = 0f;
        bool foundBlood = false;
        bool foundOxygen = false;

        foreach (KeyValuePair<Affliction, CharacterHealth.LimbHealth> kvp in charHealth.afflictions)
        {
            Affliction aff = kvp.Key;
            AfflictionPrefab? prefab = aff.Prefab;
            if (prefab == null) continue;

            Identifier id = prefab.Identifier;
            if (!foundBlood && id == BloodlossId)
            {
                bloodLoss = HF.NormalizeFloat(aff.Strength);
                foundBlood = true;
                if (foundOxygen) break;
            }
            else if (!foundOxygen && id == OxygenLowId)
            {
                oxygenLow = HF.NormalizeFloat(aff.Strength);
                foundOxygen = true;
                if (foundBlood) break;
            }
        }

        if (bloodLoss > 0f)
        {
            HF.AddAffliction(monster, "organdamage", bloodLoss * 2f, monster);
            HF.SetAffliction(monster, "bloodloss", 0f, monster, bloodLoss);
        }
        else if (oxygenLow > 50f)
        {
            HF.AddAffliction(monster, "organdamage", (oxygenLow - 50f) * 2f, monster);
            HF.SetAffliction(monster, "oxygenlow", 50f, monster, oxygenLow);
        }
    }
}