using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(menuName = "WaveGame/Brainrots/Brainrot Definition")]
public class BrainrotDefinition : ScriptableObject
{
    [Header("Id")]
    public string id;

    [Header("UI")]
    public string displayName;
    public BrainrotRarity rarity;
    [Tooltip("Addressables key for brainrot icon sprite.")]
    public string iconAddressKey;

    [Header("Income")]
    [Min(0)] public double baseIncomePerSec = 1;
    [Min(1)] public double incomeGrowth = 1.15; // income = base * growth^(level-1)

    [Header("Upgrade Cost")]
    [Min(0)] public double baseUpgradeCost = 10;
    [Min(1)] public double upgradeCostGrowth = 1.25;

    [Header("Visual")]
    [Tooltip("Addressables key for brainrot visual prefab.")]
    public string visualPrefabAddressKey;

    [Header("Audio")]
    [Tooltip("Addressables key.")]
    [FormerlySerializedAs("pickupSfxResourcePath")]
    public string pickupSfxAddressKey;
    [Range(0f, 1f)] public float pickupSfxVolume = 1f;

    public double GetIncomePerSec(int level)
    {
        level = Mathf.Max(1, level);
        return baseIncomePerSec * System.Math.Pow(incomeGrowth, level - 1);
    }

    public double GetUpgradeCostForNextLevel(int currentLevel)
    {
        currentLevel = Mathf.Max(1, currentLevel);
        // Cost to upgrade from current level to next level.
        return baseUpgradeCost * System.Math.Pow(upgradeCostGrowth, currentLevel - 1);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // Keep id non-empty for save/load lookups.
        if (string.IsNullOrWhiteSpace(id))
            id = name.Trim();
    }
#endif
}

