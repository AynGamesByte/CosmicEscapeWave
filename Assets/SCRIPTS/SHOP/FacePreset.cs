using UnityEngine;

[CreateAssetMenu(menuName = "Shop/Face Preset")]
public sealed class FacePreset : ShopItemDefinition
{
    [Header("Addressables (Material)")]
    [Tooltip("Addressables key for face material.")]
    public string faceMaterialAddressKey;
}
