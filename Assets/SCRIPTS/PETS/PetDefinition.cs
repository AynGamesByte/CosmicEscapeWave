using UnityEngine;
using UnityEngine.Serialization;
#if UNITY_EDITOR
using UnityEditor;
#endif

[CreateAssetMenu(menuName = "Pets/Pet Definition")]
public sealed class PetDefinition : ScriptableObject
{
    [Header("UI")]
    [Tooltip("Addressables key for pet icon sprite.")]
    [SerializeField] private string iconAddressKey;

    [Header("Visual")]
    [Tooltip("Addressables key for pet visual prefab.")]
    [SerializeField] private string prefabAddressKey;

    [FormerlySerializedAs("icon")]
    [SerializeField]
    [HideInInspector]
    private Sprite legacyIcon;

    [FormerlySerializedAs("prefab")]
    [SerializeField]
    [HideInInspector]
    private GameObject legacyPrefab;

    public PetRarity rarity;

    [Header("Bonus")]
    public PetBonusType bonusType = PetBonusType.MoneyMultiplier;

    [Min(0f)]
    public float bonusValue = 0.4f;

    [Header("Special")]
    public bool givesWaveShield;

    [SerializeField]
    [FormerlySerializedAs("moneyBonus")]
    [FormerlySerializedAs("energyMultiplier")]
    [HideInInspector]
    private float legacyMoneyBonus = 0.4f;

    public string IconAddressKey => NormalizeKey(iconAddressKey);
    public string PrefabAddressKey => NormalizeKey(prefabAddressKey);

    public float ResolvedBonusValue
    {
        get
        {
            float value = Mathf.Max(0f, bonusValue);
            if (value > 0f)
                return value;

            if (bonusType == PetBonusType.MoneyMultiplier)
                return Mathf.Max(0f, legacyMoneyBonus);

            return 0f;
        }
    }

    public float MoneyBonus => bonusType == PetBonusType.MoneyMultiplier ? ResolvedBonusValue : 0f;
    public float SpeedBonus => bonusType == PetBonusType.SpeedFlat ? ResolvedBonusValue : 0f;
    public float PickupRadiusBonus => bonusType == PetBonusType.PickupRadius ? ResolvedBonusValue : 0f;
    public float PickupHoldTimeReduction => bonusType == PetBonusType.PickupHoldTimeReduction ? ResolvedBonusValue : 0f;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (bonusType == PetBonusType.MoneyMultiplier && bonusValue <= 0f && legacyMoneyBonus > 0f)
            bonusValue = legacyMoneyBonus;

        if (string.IsNullOrWhiteSpace(iconAddressKey) && legacyIcon != null)
            iconAddressKey = NormalizeAssetPath(AssetDatabase.GetAssetPath(legacyIcon));

        if (string.IsNullOrWhiteSpace(prefabAddressKey) && legacyPrefab != null)
            prefabAddressKey = NormalizeAssetPath(AssetDatabase.GetAssetPath(legacyPrefab));
    }

    public Sprite EditorLegacyIcon => legacyIcon;
    public GameObject EditorLegacyPrefab => legacyPrefab;
#endif

    private static string NormalizeKey(string key)
    {
        return string.IsNullOrWhiteSpace(key) ? string.Empty : key.Trim().Replace('\\', '/');
    }

    private static string NormalizeAssetPath(string assetPath)
    {
        return string.IsNullOrWhiteSpace(assetPath) ? string.Empty : assetPath.Trim().Replace('\\', '/');
    }

#if UNITY_EDITOR
    public void EditorSetIconAddressKey(string value)
    {
        iconAddressKey = NormalizeAssetPath(value);
    }

    public void EditorSetPrefabAddressKey(string value)
    {
        prefabAddressKey = NormalizeAssetPath(value);
    }

    public void EditorClearLegacyReferences()
    {
        legacyIcon = null;
        legacyPrefab = null;
    }
#endif
}

public enum PetBonusType
{
    None,
    MoneyMultiplier,
    SpeedFlat,
    PickupRadius,
    PickupHoldTimeReduction
}

public enum PetRarity
{
    Common,
    Uncommon,
    Rare,
    Epic,
    Legendary
}

public static class PetRarityUtility
{
    public static bool TryGetNextRarity(PetRarity rarity, out PetRarity nextRarity)
    {
        switch (rarity)
        {
            case PetRarity.Common:
                nextRarity = PetRarity.Uncommon;
                return true;
            case PetRarity.Uncommon:
                nextRarity = PetRarity.Rare;
                return true;
            case PetRarity.Rare:
                nextRarity = PetRarity.Epic;
                return true;
            case PetRarity.Epic:
                nextRarity = PetRarity.Legendary;
                return true;
            default:
                nextRarity = PetRarity.Legendary;
                return false;
        }
    }
}
