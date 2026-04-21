using UnityEngine;

[System.Serializable]
public sealed class PetData
{
    public PetDefinition definition;
    public int instanceId;
    public int level = 1;

    public int InstanceId => Mathf.Max(0, instanceId);
    public int Level => Mathf.Max(1, level);

    public PetRarity Rarity => definition != null ? definition.rarity : PetRarity.Common;
    public PetBonusType BonusType => definition != null ? definition.bonusType : PetBonusType.None;

    public float MoneyBonus
    {
        get
        {
            if (definition == null)
                return 0f;

            return Mathf.Max(0f, definition.MoneyBonus * Level);
        }
    }

    public float SpeedBonus => definition != null ? Mathf.Max(0f, definition.SpeedBonus * Level) : 0f;
    public float PickupRadiusBonus => definition != null ? Mathf.Max(0f, definition.PickupRadiusBonus * Level) : 0f;
    public float PickupHoldTimeReduction => definition != null ? Mathf.Max(0f, definition.PickupHoldTimeReduction * Level) : 0f;
    public bool GivesWaveShield => definition != null && definition.givesWaveShield;

    public float MoneyMultiplierFactor => 1f + MoneyBonus;

    public bool IsSameInstanceAs(PetData other)
    {
        return other != null && InstanceId > 0 && InstanceId == other.InstanceId;
    }

    public bool IsSameStackAs(PetData other)
    {
        return other != null && definition == other.definition && Level == other.Level;
    }

    public PetData Clone()
    {
        return new PetData
        {
            definition = definition,
            instanceId = InstanceId,
            level = Level
        };
    }
}
