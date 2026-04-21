using UnityEngine;

public class PlayerJumpUpgradeTarget : MonoBehaviour, IUpgradeTarget
{
    [SerializeField] private PlayerStats stats;
    [SerializeField] private bool applyBonusPerLevelFromConfig = true;

    private void Awake()
    {
        if (stats == null) stats = GetComponentInParent<PlayerStats>();
    }

    public int GetLevel()
    {
        return stats != null ? stats.JumpLevel : 0;
    }

    public void SetLevel(int level)
    {
        if (stats == null) return;
        stats.SetJumpLevel(level);
    }

    public void ApplyConfig(UpgradeConfig config)
    {
        if (stats == null || config == null) return;
        if (applyBonusPerLevelFromConfig)
            stats.SetJumpBonusPerLevel(config.bonusPerLevel);
    }
}
