using System;
using UnityEngine;

public class UpgradeComponent : MonoBehaviour
{
    [SerializeField] private UpgradeConfig config;
    [SerializeField] private MonoBehaviour targetBehaviour;

    private IUpgradeTarget _target;

    public event Action OnChanged;

    public UpgradeConfig Config => config;
    public int Level => _target != null ? _target.GetLevel() : 0;
    public bool IsMaxed => config != null && config.maxLevel >= 0 && Level >= config.maxLevel;
    public float BonusPerLevel => config != null ? config.bonusPerLevel : 0f;
    public float CurrentBonus => Level * BonusPerLevel;

    private void Awake()
    {
        ResolveTarget();
        ApplyConfig();
    }

    public long GetCostForNextLevel()
    {
        if (config == null) return 0;
        return config.GetCostForNextLevel(Level);
    }

    public bool CanUpgrade()
    {
        if (config == null || _target == null) return false;
        if (IsMaxed) return false;

        long cost = GetCostForNextLevel();
        if (cost <= 0) return true;
        return EconomyBootstrap.I != null && EconomyBootstrap.I.CanAfford(config.currencyId, cost);
    }

    public bool TryUpgrade()
    {
        if (config == null || _target == null) return false;
        if (IsMaxed) return false;

        long cost = GetCostForNextLevel();
        if (cost > 0 && (EconomyBootstrap.I == null || !EconomyBootstrap.I.TrySpend(config.currencyId, cost, $"Upgrade {config.id}")))
            return false;

        _target.SetLevel(Level + 1);
        OnChanged?.Invoke();
        return true;
    }

    public void SetConfig(UpgradeConfig newConfig)
    {
        config = newConfig;
        ApplyConfig();
        OnChanged?.Invoke();
    }

    private void ResolveTarget()
    {
        if (targetBehaviour == null)
        {
            var behaviours = GetComponentsInParent<MonoBehaviour>(true);
            foreach (var b in behaviours)
            {
                if (b is IUpgradeTarget)
                {
                    targetBehaviour = b;
                    break;
                }
            }
        }

        _target = targetBehaviour as IUpgradeTarget;
    }

    private void ApplyConfig()
    {
        if (config == null || _target == null) return;

        if (config.maxLevel >= 0 && Level > config.maxLevel)
            _target.SetLevel(config.maxLevel);

        _target.ApplyConfig(config);
    }
}
