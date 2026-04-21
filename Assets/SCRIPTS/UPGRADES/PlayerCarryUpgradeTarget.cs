using UnityEngine;

public class PlayerCarryUpgradeTarget : MonoBehaviour, IUpgradeTarget
{
    [SerializeField] private PlayerStats stats;

    private void Awake()
    {
        if (stats == null) stats = GetComponentInParent<PlayerStats>();
    }

    public int GetLevel()
    {
        return stats != null ? stats.CarryLevel : 0;
    }

    public void SetLevel(int level)
    {
        if (stats == null) return;
        stats.SetCarryLevel(level);
    }

    public void ApplyConfig(UpgradeConfig config)
    {
        // Carry slots are derived from level in PlayerStats.
        // No per-level float effect is needed here.
    }
}
