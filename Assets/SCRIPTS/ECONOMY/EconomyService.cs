using System;
using System.Collections.Generic;

public readonly struct BalanceChanged
{
    public readonly string Id;
    public readonly long OldValue;
    public readonly long NewValue;
    public readonly long Delta;
    public readonly string Reason;

    public BalanceChanged(string id, long oldValue, long newValue, long delta, string reason)
    {
        Id = id;
        OldValue = oldValue;
        NewValue = newValue;
        Delta = delta;
        Reason = reason;
    }
}

[Serializable]
public struct Cost
{
    public string id;
    public long amount;
}

public sealed class EconomyService
{
    private readonly EconomyConfig _config;
    private readonly Dictionary<string, long> _balances = new(32);

    public event Action<BalanceChanged> OnBalanceChanged;

    public EconomyService(EconomyConfig config)
    {
        _config = config;
    }

    public void InitializeFromConfig()
    {
        _balances.Clear();

        if (_config != null)
        {
            foreach (var res in _config.Resources)
            {
                if (res == null) continue;
                var id = Normalize(res.Id);
                if (string.IsNullOrEmpty(id)) continue;

                _balances[id] = res.StartAmount;
            }
        }
    }

    // --- State export/import (для твоей сейв-системы) ---
    public EconomyState ExportState()
    {
        var state = new EconomyState();
        foreach (var kv in _balances)
        {
            state.entries.Add(new EconomyState.Entry
            {
                id = kv.Key,
                amount = kv.Value
            });
        }
        return state;
    }

    public void ImportState(EconomyState state, bool notify = true, string reason = "Load")
    {
        if (state?.entries == null) return;

        foreach (var e in state.entries)
        {
            var id = Normalize(e.id);
            if (string.IsNullOrEmpty(id)) continue;

            long oldValue = Get(id);
            _balances[id] = e.amount;

            if (notify && oldValue != e.amount)
                OnBalanceChanged?.Invoke(new BalanceChanged(id, oldValue, e.amount, e.amount - oldValue, reason));
        }
    }

    // --- API ---
    public long Get(string id)
    {
        id = Normalize(id);
        return _balances.TryGetValue(id, out var v) ? v : 0;
    }

    public bool Has(string id) => _balances.ContainsKey(Normalize(id));

    public bool CanAfford(string id, long amount)
    {
        if (amount < 0) amount = -amount;
        return Get(id) >= amount;
    }

    public bool CanAfford(Cost[] costs)
    {
        if (costs == null) return true;

        for (int i = 0; i < costs.Length; i++)
        {
            var c = costs[i];
            if (string.IsNullOrWhiteSpace(c.id)) continue;
            if (c.amount <= 0) continue;
            if (!CanAfford(c.id, c.amount))
                return false;
        }
        return true;
    }

    public void Add(string id, long amount, string reason = null)
    {
        if (amount == 0) return;
        if (amount < 0) { TrySpend(id, -amount, reason); return; }

        id = Normalize(id);
        EnsureExists(id);

        long oldValue = _balances[id];
        long newValue = oldValue + amount;

        _balances[id] = newValue;
        OnBalanceChanged?.Invoke(new BalanceChanged(id, oldValue, newValue, amount, reason));
    }

    public bool TrySpend(string id, long amount, string reason = null)
    {
        if (amount == 0) return true;
        if (amount < 0) { Add(id, -amount, reason); return true; }

        id = Normalize(id);
        EnsureExists(id);

        long oldValue = _balances[id];

        bool allowNegative = _config?.Find(id)?.AllowNegative ?? false;
        if (!allowNegative && oldValue < amount)
            return false;

        long newValue = oldValue - amount;
        _balances[id] = newValue;

        OnBalanceChanged?.Invoke(new BalanceChanged(id, oldValue, newValue, -amount, reason));
        return true;
    }

    public bool TrySpend(Cost[] costs, string reason = null)
    {
        if (costs == null || costs.Length == 0) return true;
        if (!CanAfford(costs)) return false;

        for (int i = 0; i < costs.Length; i++)
        {
            var c = costs[i];
            if (string.IsNullOrWhiteSpace(c.id) || c.amount <= 0) continue;
            TrySpend(c.id, c.amount, reason);
        }
        return true;
    }

    public void Set(string id, long value, string reason = null)
    {
        id = Normalize(id);
        EnsureExists(id);

        long oldValue = _balances[id];
        _balances[id] = value;

        OnBalanceChanged?.Invoke(new BalanceChanged(id, oldValue, value, value - oldValue, reason));
    }

    private void EnsureExists(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (!_balances.ContainsKey(id))
            _balances[id] = 0;
    }

    private static string Normalize(string id)
    {
        return string.IsNullOrWhiteSpace(id) ? "" : id.Trim().ToLowerInvariant();
    }
}
