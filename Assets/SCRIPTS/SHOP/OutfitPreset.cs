using UnityEngine;

[CreateAssetMenu(menuName = "Shop/Outfit Preset")]
public sealed class OutfitPreset : ShopItemDefinition
{
    [Header("Addressables (Materials)")]
    [Tooltip("Addressables key for body material.")]
    public string bodyMaterialAddressKey;
    [Tooltip("Addressables keys for arms materials by slot index.")]
    public string[] armMaterialAddressKeys;
    [Tooltip("Addressables keys for extra arms materials by slot index.")]
    public string[] armExtraMaterialAddressKeys;
    [Tooltip("Addressables key for legs material.")]
    public string legMaterialAddressKey;
}
