using System;
using UnityEngine;

[Serializable]
public struct PetRarityColors
{
    public Color common;
    public Color uncommon;
    public Color rare;
    public Color epic;
    public Color legendary;

    public static PetRarityColors CreateDefault()
    {
        return new PetRarityColors
        {
            common = new Color(1f, 1f, 1f, 1f),
            uncommon = new Color(0.45f, 1f, 0.45f, 1f),
            rare = new Color(0.35f, 0.65f, 1f, 1f),
            epic = new Color(0.8f, 0.4f, 1f, 1f),
            legendary = new Color(1f, 0.72f, 0.2f, 1f)
        };
    }

    public Color GetColor(PetRarity rarity)
    {
        switch (rarity)
        {
            case PetRarity.Common:
                return common;
            case PetRarity.Uncommon:
                return uncommon;
            case PetRarity.Rare:
                return rare;
            case PetRarity.Epic:
                return epic;
            case PetRarity.Legendary:
                return legendary;
            default:
                return Color.white;
        }
    }
}

public static class PetRarityPresentation
{
    public static string GetLocalizedRarity(PetRarity rarity)
    {
        string key = "rarity." + rarity.ToString().ToLowerInvariant();
        return GameLocalization.Tr(key, rarity.ToString());
    }
}
