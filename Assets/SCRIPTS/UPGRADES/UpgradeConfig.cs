using UnityEngine;

[CreateAssetMenu(menuName = "WaveGame/Upgrades/Upgrade Config", fileName = "Upgrade_")]
public class UpgradeConfig : ScriptableObject
{
    public string id = "speed";
    public string displayName = "Speed";

    [Header("Economy")]
    public string currencyId = "money";

    [Header("Cost")]
    public double baseCost = 25;
    public double costGrowth = 1.35;

    [Header("Effect")]
    public float bonusPerLevel = 1f;

    [Header("Limits")]
    public int maxLevel = -1; // -1 = no limit

    public long GetCostForNextLevel(int currentLevel)
    {
        double cost = baseCost * System.Math.Pow(costGrowth, currentLevel);
        if (cost <= 0) return 0;
        return (long)System.Math.Ceiling(cost);
    }
}
