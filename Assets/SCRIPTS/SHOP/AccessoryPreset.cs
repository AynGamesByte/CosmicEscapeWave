using UnityEngine;

public enum AccessorySlotType
{
    Hair = 0,
    Hat = 1,
    Mustache = 2,
    Glasses = 3
}

[CreateAssetMenu(menuName = "Shop/Accessory Preset")]
public sealed class AccessoryPreset : ShopItemDefinition
{
    [SerializeField] private AccessorySlotType slot = AccessorySlotType.Hair;
    [Tooltip("Addressables key for accessory prefab.")]
    [SerializeField] private string prefabAddressKey;

    public AccessorySlotType Slot => slot;
    public string PrefabAddressKey => prefabAddressKey;
    public bool HasVisual => !string.IsNullOrWhiteSpace(prefabAddressKey);
}
