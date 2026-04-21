using UnityEngine;

[CreateAssetMenu(menuName = "WaveGame/Brainrots/Rarity Color Palette", fileName = "BrainrotRarityColorPalette")]
public class BrainrotRarityColorPalette : ScriptableObject
{
    [Header("Fallback")]
    [SerializeField] private Color defaultColor = Color.white;

    [Header("Rarity Colors")]
    [SerializeField] private Color common = new Color(0.85f, 0.85f, 0.85f);
    [SerializeField] private Color uncommon = new Color(0.45f, 1f, 0.45f);
    [SerializeField] private Color rare = new Color(0.35f, 0.65f, 1f);
    [SerializeField] private Color epic = new Color(0.8f, 0.45f, 1f);
    [SerializeField] private Color legendary = new Color(1f, 0.7f, 0.25f);
    [SerializeField] private Color mythical = new Color(1f, 0.3f, 0.45f);
    [SerializeField] private Color cosmic = new Color(0.35f, 1f, 0.95f);

    public Color DefaultColor => defaultColor;

    public Color GetColor(BrainrotRarity rarity)
    {
        switch (rarity)
        {
            case BrainrotRarity.Common: return common;
            case BrainrotRarity.Uncommon: return uncommon;
            case BrainrotRarity.Rare: return rare;
            case BrainrotRarity.Epic: return epic;
            case BrainrotRarity.Legendary: return legendary;
            case BrainrotRarity.Mythical: return mythical;
            case BrainrotRarity.Cosmic: return cosmic;
            default: return defaultColor;
        }
    }
}
