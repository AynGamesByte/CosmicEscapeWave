using System;
using System.Collections.Generic;

public static class BrainrotIndexState
{
    private static readonly HashSet<string> DiscoveredDefinitions = new();
    private static readonly HashSet<BrainrotRarity> ClaimedRarityRewards = new();

    public static event Action OnChanged;

    public static bool MarkDiscovered(string definitionId, string modId)
    {
        string normalizedDefinition = NormalizeDefinition(definitionId);
        if (string.IsNullOrEmpty(normalizedDefinition))
            return false;

        if (!DiscoveredDefinitions.Add(normalizedDefinition))
            return false;

        OnChanged?.Invoke();
        return true;
    }

    public static bool IsDiscovered(string definitionId, string modId)
    {
        string normalizedDefinition = NormalizeDefinition(definitionId);
        return !string.IsNullOrEmpty(normalizedDefinition) &&
               DiscoveredDefinitions.Contains(normalizedDefinition);
    }

    public static bool IsDiscoveredAnyMod(string definitionId)
    {
        string normalizedDefinition = NormalizeDefinition(definitionId);
        return !string.IsNullOrEmpty(normalizedDefinition) &&
               DiscoveredDefinitions.Contains(normalizedDefinition);
    }

    public static List<string> ExportDiscovered()
    {
        List<string> keys = new List<string>(DiscoveredDefinitions);
        keys.Sort(StringComparer.Ordinal);
        return keys;
    }

    public static List<string> ExportClaimedRarityRewards()
    {
        List<string> keys = new List<string>(ClaimedRarityRewards.Count);
        foreach (BrainrotRarity rarity in ClaimedRarityRewards)
            keys.Add(NormalizeRarityKey(rarity));

        keys.Sort(StringComparer.Ordinal);
        return keys;
    }

    public static void Import(List<string> discoveredKeys)
    {
        Import(discoveredKeys, null);
    }

    public static void Import(List<string> discoveredKeys, List<string> claimedRarityRewardKeys)
    {
        DiscoveredDefinitions.Clear();
        ClaimedRarityRewards.Clear();

        if (discoveredKeys != null)
        {
            for (int i = 0; i < discoveredKeys.Count; i++)
            {
                string normalizedDefinition = NormalizeDefinition(discoveredKeys[i]);
                if (string.IsNullOrEmpty(normalizedDefinition))
                    continue;

                DiscoveredDefinitions.Add(normalizedDefinition);
            }
        }

        if (claimedRarityRewardKeys != null)
        {
            for (int i = 0; i < claimedRarityRewardKeys.Count; i++)
            {
                if (!TryParseRarity(claimedRarityRewardKeys[i], out BrainrotRarity rarity))
                    continue;

                ClaimedRarityRewards.Add(rarity);
            }
        }

        OnChanged?.Invoke();
    }

    public static void Clear()
    {
        if (DiscoveredDefinitions.Count == 0 && ClaimedRarityRewards.Count == 0)
            return;

        DiscoveredDefinitions.Clear();
        ClaimedRarityRewards.Clear();
        OnChanged?.Invoke();
    }

    public static int GetRewardAmount(BrainrotRarity rarity)
    {
        switch (rarity)
        {
            case BrainrotRarity.Common: return 1;
            case BrainrotRarity.Uncommon: return 3;
            case BrainrotRarity.Rare: return 5;
            case BrainrotRarity.Epic: return 7;
            case BrainrotRarity.Legendary: return 10;
            case BrainrotRarity.Mythical: return 15;
            case BrainrotRarity.Cosmic: return 30;
            default: return 0;
        }
    }

    public static bool HasClaimedRarityReward(BrainrotRarity rarity)
    {
        return ClaimedRarityRewards.Contains(rarity);
    }

    public static int GetDiscoveredCount(BrainrotDatabase database, BrainrotRarity rarity)
    {
        if (database == null || database.brainrots == null)
            return 0;

        database.Warmup();

        HashSet<string> countedDefinitions = new HashSet<string>(StringComparer.Ordinal);
        int discoveredCount = 0;

        for (int i = 0; i < database.brainrots.Count; i++)
        {
            BrainrotDefinition definition = database.brainrots[i];
            if (definition == null || definition.rarity != rarity)
                continue;

            string normalizedDefinition = NormalizeDefinition(definition.id);
            if (string.IsNullOrEmpty(normalizedDefinition) || !countedDefinitions.Add(normalizedDefinition))
                continue;

            if (DiscoveredDefinitions.Contains(normalizedDefinition))
                discoveredCount++;
        }

        return discoveredCount;
    }

    public static int GetTotalCount(BrainrotDatabase database, BrainrotRarity rarity)
    {
        if (database == null || database.brainrots == null)
            return 0;

        database.Warmup();

        HashSet<string> countedDefinitions = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < database.brainrots.Count; i++)
        {
            BrainrotDefinition definition = database.brainrots[i];
            if (definition == null || definition.rarity != rarity)
                continue;

            string normalizedDefinition = NormalizeDefinition(definition.id);
            if (string.IsNullOrEmpty(normalizedDefinition))
                continue;

            countedDefinitions.Add(normalizedDefinition);
        }

        return countedDefinitions.Count;
    }

    public static bool IsRarityComplete(BrainrotDatabase database, BrainrotRarity rarity)
    {
        int totalCount = GetTotalCount(database, rarity);
        return totalCount > 0 && GetDiscoveredCount(database, rarity) >= totalCount;
    }

    public static bool TryGrantPendingRarityRewards(BrainrotDatabase database)
    {
        if (database == null || EconomyBootstrap.I == null)
            return false;

        bool grantedAny = false;
        Array rarityValues = Enum.GetValues(typeof(BrainrotRarity));
        for (int i = 0; i < rarityValues.Length; i++)
        {
            BrainrotRarity rarity = (BrainrotRarity)rarityValues.GetValue(i);
            if (ClaimedRarityRewards.Contains(rarity))
                continue;

            if (!IsRarityComplete(database, rarity))
                continue;

            int rewardAmount = GetRewardAmount(rarity);
            ClaimedRarityRewards.Add(rarity);
            grantedAny = true;

            if (rewardAmount > 0)
            {
                EconomyBootstrap.I.Add(
                    EconomyCurrencyIds.Gems,
                    rewardAmount,
                    $"Brainrot Index Reward ({rarity})");
            }
        }

        if (grantedAny)
            OnChanged?.Invoke();

        return grantedAny;
    }

    private static bool TryParseRarity(string rawValue, out BrainrotRarity rarity)
    {
        rarity = BrainrotRarity.Common;
        if (string.IsNullOrWhiteSpace(rawValue))
            return false;

        return Enum.TryParse(rawValue.Trim(), true, out rarity);
    }

    private static string NormalizeDefinition(string rawValue)
    {
        string value = ExtractLegacyDefinitionId(rawValue);
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.Trim().ToLowerInvariant();
    }

    private static string ExtractLegacyDefinitionId(string rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return null;

        string value = rawValue.Trim();
        int separatorIndex = value.IndexOf('|');
        return separatorIndex >= 0 ? value.Substring(0, separatorIndex) : value;
    }

    private static string NormalizeRarityKey(BrainrotRarity rarity)
    {
        return rarity.ToString().ToLowerInvariant();
    }
}
