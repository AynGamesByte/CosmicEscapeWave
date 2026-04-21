using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "TrailData", menuName = "Shop/Trail Data")]
public class TrailData : ScriptableObject
{
    [Header("Identification")]
    public string id;

    [Header("Visual")]
    public Color trailColor = Color.white;

    [Header("Price")]
    [Min(0)] public long price;
    [FormerlySerializedAs("isGoldCurrency")]
    public bool isGemsCurrency;

    [Header("Default")]
    public bool isDefault;

    public string CurrencyId => isGemsCurrency ? EconomyCurrencyIds.Gems : EconomyCurrencyIds.Money;
}
