using System;
using System.Collections.Generic;

[Serializable]
public sealed class QuestProgressSaveData
{
    public int maxSpeedLevelReached;
    public int maxCarryLevelReached;
    public int maxBaseLevelReached;
    public int totalPetsObtained;
    public int maxEquippedPetsReached;
    public int maxUnlockedPetSlots;
    public int totalPetMerges;
    public int maxRebirthCountReached;
    public long maxMoneyReached;
    public List<string> claimedQuestIds = new();
}
