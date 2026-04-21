using System;

public enum QuestConditionType
{
    MaxSpeedLevel = 0,
    MaxCarryLevel = 1,
    MaxBaseLevel = 2,
    TotalPetsObtained = 3,
    MaxUnlockedPetSlots = 4,
    TotalPetMerges = 5,
    MaxRebirthCount = 6,
    MaxMoney = 7,
    MaxEquippedPets = 8
}

public enum QuestRewardType
{
    Money = 0,
    Gems = 1
}

public enum QuestClaimState
{
    InProgress = 0,
    Claimable = 1,
    Claimed = 2
}

[Serializable]
public sealed class QuestDefinition
{
    public string id;
    public string titleKey;
    public string fallbackTitle;
    public QuestRewardType rewardType;
    public long rewardAmount;
    public QuestConditionType conditionType;
    public long targetValue;
}

public readonly struct QuestStateSnapshot
{
    public readonly QuestDefinition Definition;
    public readonly long CurrentValue;
    public readonly QuestClaimState ClaimState;

    public bool IsCompleted => ClaimState != QuestClaimState.InProgress;
    public bool IsClaimable => ClaimState == QuestClaimState.Claimable;
    public bool IsClaimed => ClaimState == QuestClaimState.Claimed;

    public QuestStateSnapshot(QuestDefinition definition, long currentValue, QuestClaimState claimState)
    {
        Definition = definition;
        CurrentValue = currentValue;
        ClaimState = claimState;
    }
}
