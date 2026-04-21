using UnityEngine;

public abstract class ShopItemDefinition : ScriptableObject
{
    [SerializeField] private string id;
    [Tooltip("Addressables key for preset icon sprite.")]
    [SerializeField] private string iconAddressKey;
    [SerializeField] private Cost[] cost;

    public string Id => string.IsNullOrWhiteSpace(id) ? name : id;
    public string IconAddressKey => iconAddressKey;
    public Cost[] Cost => cost;
}
