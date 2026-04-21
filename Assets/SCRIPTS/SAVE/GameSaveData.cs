using System;
using System.Collections.Generic;

[Serializable]
public class GameSaveData
{
    public int version = 8;
    public EconomyState economy;
    public List<BrainrotSlotSave> slots = new();
    public int playerBaseIndex = -1;
    public int speedLevel;
    public int jumpLevel;
    public int carryLevel;
    public int rebirthCount;
    public int baseLevel;
    public double playTimeSeconds;
    public List<string> discoveredBrainrots = new();
    public List<string> claimedBrainrotRarityRewards = new();
    public List<string> ownedShopItems = new();
    public List<string> ownedTrailIds = new();
    public string equippedOutfitId;
    public string equippedFaceId;
    public string equippedHairId;
    public string equippedHatId;
    public string equippedMustacheId;
    public string equippedGlassesId;
    public string equippedTrailId;
    public QuestProgressSaveData quests = new();
    public DailyLoginRewardsSaveData dailyLoginRewards = new();
}

[Serializable]
public class BrainrotSlotSave
{
    public string slotId;
    public string definitionId;
    public string modId;
    public int level;
    public double storedMoney;
}
