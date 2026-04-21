using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class TrailInventoryService : MonoBehaviour
{
    public static TrailInventoryService Instance { get; private set; }

    [Header("Catalog")]
    [SerializeField] private TrailCatalog catalog;

    [Header("Save")]
    [SerializeField] private GameSaveManager gameSaveManager;

    public event Action Changed;

    private readonly HashSet<string> ownedIds = new HashSet<string>(StringComparer.Ordinal);
    private string equippedId = string.Empty;
    private bool initialized;

    public TrailCatalog Catalog => catalog;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[TrailInventoryService] Duplicate instance found. Keeping the first one.", this);
            enabled = false;
            return;
        }

        Instance = this;
        ResolveDependencies();
        EnsureInitialized();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool IsOwned(string id)
    {
        EnsureInitialized();
        string normalizedId = NormalizeId(id);
        return !string.IsNullOrEmpty(normalizedId) && ownedIds.Contains(normalizedId);
    }

    public bool IsEquipped(string id)
    {
        EnsureInitialized();
        return string.Equals(equippedId, NormalizeId(id), StringComparison.Ordinal);
    }

    public string GetEquippedId()
    {
        EnsureInitialized();
        return equippedId;
    }

    public TrailData GetEquippedTrail()
    {
        EnsureInitialized();
        return string.IsNullOrEmpty(equippedId) ? null : catalog != null ? catalog.GetById(equippedId) : null;
    }

    public bool CanAfford(TrailData trail)
    {
        EnsureInitialized();
        if (trail == null || trail.price <= 0)
            return true;

        EconomyService economy = EconomyBootstrap.I;
        return economy != null && economy.CanAfford(trail.CurrencyId, trail.price);
    }

    public bool TryBuy(TrailData trail)
    {
        return TryBuyInternal(trail, autoEquip: false);
    }

    public bool TryBuyAndEquip(TrailData trail)
    {
        return TryBuyInternal(trail, autoEquip: true);
    }

    private bool TryBuyInternal(TrailData trail, bool autoEquip)
    {
        EnsureInitialized();
        if (trail == null)
            return false;

        string trailId = NormalizeId(trail.id);
        if (string.IsNullOrEmpty(trailId) || IsOwned(trailId))
            return false;

        if (trail.price > 0)
        {
            EconomyService economy = EconomyBootstrap.I;
            if (economy == null)
                return false;

            if (!economy.TrySpend(trail.CurrencyId, trail.price, $"Trail Purchase: {trailId}"))
            {
                UiGameFeedback.ShowInsufficientCurrency(trail.CurrencyId);
                return false;
            }
        }

        ownedIds.Add(trailId);
        if (autoEquip)
            equippedId = trailId;

        NotifyStateChanged(save: true);
        return true;
    }

    public bool Equip(string id)
    {
        EnsureInitialized();
        string normalizedId = NormalizeId(id);
        if (string.IsNullOrEmpty(normalizedId) || !ownedIds.Contains(normalizedId))
            return false;

        if (catalog != null && catalog.GetById(normalizedId) == null)
            return false;

        if (string.Equals(equippedId, normalizedId, StringComparison.Ordinal))
            return true;

        equippedId = normalizedId;
        NotifyStateChanged(save: true);
        return true;
    }

    public bool Unequip()
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(equippedId))
            return false;

        equippedId = string.Empty;
        NotifyStateChanged(save: true);
        return true;
    }

    public bool GiveTrail(string id, bool autoEquip = false)
    {
        EnsureInitialized();
        string normalizedId = NormalizeId(id);
        if (string.IsNullOrEmpty(normalizedId) || IsOwned(normalizedId))
            return false;

        TrailData trail = catalog != null ? catalog.GetById(normalizedId) : null;
        if (trail == null)
            return false;

        ownedIds.Add(normalizedId);
        if (autoEquip)
            equippedId = normalizedId;

        NotifyStateChanged(save: true);
        return true;
    }

    public bool GiveTrail(TrailData trail, bool autoEquip = false)
    {
        return trail != null && GiveTrail(trail.id, autoEquip);
    }

    public TrailData GiveRandomTrail(bool onlyMoneyCurrency = true, bool autoEquip = false)
    {
        EnsureInitialized();
        if (!TryGetRandomUnownedTrail(!onlyMoneyCurrency, out TrailData trail))
            return null;

        return GiveTrail(trail, autoEquip) ? trail : null;
    }

    public bool TryGetRandomUnownedTrail(bool allowGemsCurrency, out TrailData result)
    {
        EnsureInitialized();
        result = null;

        if (catalog == null || catalog.Trails == null)
            return false;

        int candidateCount = 0;
        IReadOnlyList<TrailData> trails = catalog.Trails;
        for (int i = 0; i < trails.Count; i++)
        {
            TrailData trail = trails[i];
            if (!IsEligibleRandomReward(trail, allowGemsCurrency))
                continue;

            candidateCount++;
            if (UnityEngine.Random.Range(0, candidateCount) == 0)
                result = trail;
        }

        return result != null;
    }

    public List<string> ExportOwnedIds()
    {
        EnsureInitialized();
        List<string> result = new List<string>(ownedIds.Count);

        if (catalog != null && catalog.Trails != null)
        {
            IReadOnlyList<TrailData> trails = catalog.Trails;
            for (int i = 0; i < trails.Count; i++)
            {
                TrailData trail = trails[i];
                if (trail == null)
                    continue;

                string trailId = NormalizeId(trail.id);
                if (!string.IsNullOrEmpty(trailId) && ownedIds.Contains(trailId))
                    result.Add(trailId);
            }
        }

        if (result.Count < ownedIds.Count)
        {
            List<string> extras = new List<string>();
            foreach (string trailId in ownedIds)
            {
                if (!string.IsNullOrEmpty(trailId) && !result.Contains(trailId))
                    extras.Add(trailId);
            }

            extras.Sort(StringComparer.Ordinal);
            result.AddRange(extras);
        }

        return result;
    }

    public string ExportEquippedId()
    {
        EnsureInitialized();
        return equippedId;
    }

    public void ImportState(List<string> owned, string equipped)
    {
        ownedIds.Clear();

        if (owned != null)
        {
            for (int i = 0; i < owned.Count; i++)
            {
                string trailId = NormalizeId(owned[i]);
                if (!string.IsNullOrEmpty(trailId))
                    ownedIds.Add(trailId);
            }
        }

        initialized = true;
        EnsureDefaultOwned();
        equippedId = NormalizeId(equipped);
        ValidateEquippedSelection();
        Changed?.Invoke();
    }

    public void ClearProgress()
    {
        ownedIds.Clear();
        equippedId = string.Empty;
        initialized = false;
        EnsureInitialized();
        Changed?.Invoke();
    }

    private void ResolveDependencies()
    {
        if (gameSaveManager == null)
            gameSaveManager = FindObjectOfType<GameSaveManager>();
    }

    private void EnsureInitialized()
    {
        if (initialized)
            return;

        initialized = true;
        EnsureDefaultOwned();
        ValidateEquippedSelection();
    }

    private void EnsureDefaultOwned()
    {
        if (catalog == null || catalog.Trails == null)
            return;

        IReadOnlyList<TrailData> trails = catalog.Trails;
        for (int i = 0; i < trails.Count; i++)
        {
            TrailData trail = trails[i];
            if (trail == null || !trail.isDefault)
                continue;

            string trailId = NormalizeId(trail.id);
            if (!string.IsNullOrEmpty(trailId))
                ownedIds.Add(trailId);
        }
    }

    private void ValidateEquippedSelection()
    {
        if (!string.IsNullOrEmpty(equippedId) && ownedIds.Contains(equippedId) && catalog != null && catalog.GetById(equippedId) != null)
            return;

        equippedId = string.Empty;
    }

    private bool IsEligibleRandomReward(TrailData trail, bool allowGemsCurrency)
    {
        if (trail == null || trail.isDefault)
            return false;

        string trailId = NormalizeId(trail.id);
        if (string.IsNullOrEmpty(trailId) || ownedIds.Contains(trailId))
            return false;

        return allowGemsCurrency || !trail.isGemsCurrency;
    }

    private void NotifyStateChanged(bool save)
    {
        Changed?.Invoke();

        if (!save)
            return;

        if (gameSaveManager == null)
            gameSaveManager = FindObjectOfType<GameSaveManager>();

        if (gameSaveManager != null)
            gameSaveManager.Save();
    }

    private static string NormalizeId(string id)
    {
        return string.IsNullOrWhiteSpace(id) ? string.Empty : id.Trim();
    }
}
