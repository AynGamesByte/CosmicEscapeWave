using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class QuestManager : MonoBehaviour
{
    public static QuestManager Instance { get; private set; }

    [Header("Links")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private RebirthManager rebirthManager;
    [SerializeField] private RandomPlayerBaseSelector playerBaseSelector;
    [SerializeField] private PlayerBaseRuntimeSpawner playerBaseSpawner;
    [SerializeField] private BaseUpgrade baseUpgrade;
    [SerializeField] private PetInventory petInventory;
    [SerializeField] private GameSaveManager saveManager;

    [Header("Economy")]
    [SerializeField] private string moneyCurrencyId = EconomyCurrencyIds.Money;
    [SerializeField] private string rewardCurrencyId = EconomyCurrencyIds.Gems;

    private readonly HashSet<string> claimedQuestIds = new(StringComparer.Ordinal);
    private BaseUpgrade trackedBaseUpgrade;
    private EconomyService economy;

    [SerializeField, Min(0)] private int maxSpeedLevelReached;
    [SerializeField, Min(0)] private int maxCarryLevelReached;
    [SerializeField, Min(0)] private int maxBaseLevelReached;
    [SerializeField, Min(0)] private int totalPetsObtained;
    [SerializeField, Min(0)] private int maxEquippedPetsReached;
    [SerializeField, Min(0)] private int maxUnlockedPetSlots;
    [SerializeField, Min(0)] private int totalPetMerges;
    [SerializeField, Min(0)] private int maxRebirthCountReached;
    [SerializeField, Min(0)] private long maxMoneyReached;

    public event Action Changed;

    public IReadOnlyList<QuestDefinition> Quests => QuestCatalog.All;
    public bool HasAnyClaimableQuest
    {
        get
        {
            IReadOnlyList<QuestDefinition> definitions = QuestCatalog.All;
            for (int i = 0; i < definitions.Count; i++)
            {
                if (IsClaimable(definitions[i]))
                    return true;
            }

            return false;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[QuestManager] Duplicate instance found. Keeping the first one.", this);
            enabled = false;
            return;
        }

        Instance = this;
        ResolveReferences();
    }

    private void OnEnable()
    {
        EconomyBootstrap.OnInitialized += OnEconomyInitialized;
        BindEconomy(EconomyBootstrap.I);
        BindRuntimeSources();
    }

    private void Start()
    {
        ResolveReferences();
        RebindBaseUpgrade();
        RefreshProgressFromRuntime();
    }

    private void OnDisable()
    {
        EconomyBootstrap.OnInitialized -= OnEconomyInitialized;
        UnbindEconomy();
        UnbindRuntimeSources();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public QuestProgressSaveData ExportState()
    {
        RebindBaseUpgrade();
        RefreshProgressFromRuntime();

        QuestProgressSaveData data = new QuestProgressSaveData
        {
            maxSpeedLevelReached = maxSpeedLevelReached,
            maxCarryLevelReached = maxCarryLevelReached,
            maxBaseLevelReached = maxBaseLevelReached,
            totalPetsObtained = totalPetsObtained,
            maxEquippedPetsReached = maxEquippedPetsReached,
            maxUnlockedPetSlots = maxUnlockedPetSlots,
            totalPetMerges = totalPetMerges,
            maxRebirthCountReached = maxRebirthCountReached,
            maxMoneyReached = maxMoneyReached
        };

        foreach (string questId in claimedQuestIds)
        {
            if (!string.IsNullOrWhiteSpace(questId))
                data.claimedQuestIds.Add(questId);
        }

        return data;
    }

    public void ImportState(QuestProgressSaveData data)
    {
        claimedQuestIds.Clear();

        maxSpeedLevelReached = Mathf.Max(0, data != null ? data.maxSpeedLevelReached : 0);
        maxCarryLevelReached = Mathf.Max(0, data != null ? data.maxCarryLevelReached : 0);
        maxBaseLevelReached = Mathf.Max(0, data != null ? data.maxBaseLevelReached : 0);
        totalPetsObtained = Mathf.Max(0, data != null ? data.totalPetsObtained : 0);
        maxEquippedPetsReached = Mathf.Max(0, data != null ? data.maxEquippedPetsReached : 0);
        maxUnlockedPetSlots = Mathf.Max(0, data != null ? data.maxUnlockedPetSlots : 0);
        totalPetMerges = Mathf.Max(0, data != null ? data.totalPetMerges : 0);
        maxRebirthCountReached = Mathf.Max(0, data != null ? data.maxRebirthCountReached : 0);
        maxMoneyReached = Math.Max(0L, data != null ? data.maxMoneyReached : 0L);

        if (data != null && data.claimedQuestIds != null)
        {
            for (int i = 0; i < data.claimedQuestIds.Count; i++)
            {
                string questId = NormalizeQuestId(data.claimedQuestIds[i]);
                if (string.IsNullOrWhiteSpace(questId))
                    continue;

                if (QuestCatalog.TryGet(questId, out _))
                    claimedQuestIds.Add(questId);
            }
        }

        RebindBaseUpgrade();
        RefreshProgressFromRuntime();
        Changed?.Invoke();
    }

    public void ClearProgress()
    {
        claimedQuestIds.Clear();
        maxSpeedLevelReached = 0;
        maxCarryLevelReached = 0;
        maxBaseLevelReached = 0;
        totalPetsObtained = 0;
        maxEquippedPetsReached = 0;
        maxUnlockedPetSlots = 0;
        totalPetMerges = 0;
        maxRebirthCountReached = 0;
        maxMoneyReached = 0L;
        Changed?.Invoke();
    }

    public bool TryClaim(string questId)
    {
        questId = NormalizeQuestId(questId);
        if (!QuestCatalog.TryGet(questId, out QuestDefinition definition))
            return false;

        if (economy == null)
            BindEconomy(EconomyBootstrap.I);

        if (economy == null || !IsClaimable(definition))
            return false;

        claimedQuestIds.Add(definition.id);

        string rewardCurrency = definition.rewardType == QuestRewardType.Money
            ? moneyCurrencyId
            : rewardCurrencyId;

        economy.Add(rewardCurrency, definition.rewardAmount, $"Quest Reward: {definition.id}");
        Changed?.Invoke();

        if (saveManager == null)
            saveManager = FindObjectOfType<GameSaveManager>();

        if (saveManager != null)
            saveManager.Save();

        return true;
    }

    public QuestStateSnapshot GetState(string questId)
    {
        return QuestCatalog.TryGet(questId, out QuestDefinition definition)
            ? GetState(definition)
            : default;
    }

    public QuestStateSnapshot GetState(QuestDefinition definition)
    {
        if (definition == null)
            return default;

        long currentValue = GetProgressValue(definition.conditionType);
        QuestClaimState claimState = claimedQuestIds.Contains(definition.id)
            ? QuestClaimState.Claimed
            : currentValue >= definition.targetValue
                ? QuestClaimState.Claimable
                : QuestClaimState.InProgress;

        return new QuestStateSnapshot(definition, currentValue, claimState);
    }

    private bool IsClaimable(QuestDefinition definition)
    {
        if (definition == null || claimedQuestIds.Contains(definition.id))
            return false;

        return GetProgressValue(definition.conditionType) >= definition.targetValue;
    }

    private void ResolveReferences()
    {
        if (playerStats == null)
            playerStats = FindObjectOfType<PlayerStats>();

        if (rebirthManager == null)
            rebirthManager = FindObjectOfType<RebirthManager>();

        if (petInventory == null)
            petInventory = FindObjectOfType<PetInventory>();

        if (playerBaseSelector == null)
            playerBaseSelector = FindObjectOfType<RandomPlayerBaseSelector>();

        if (playerBaseSpawner == null)
            playerBaseSpawner = FindObjectOfType<PlayerBaseRuntimeSpawner>();

        if (baseUpgrade == null)
            baseUpgrade = FindObjectOfType<BaseUpgrade>();

        if (saveManager == null)
            saveManager = FindObjectOfType<GameSaveManager>();
    }

    private void BindRuntimeSources()
    {
        ResolveReferences();

        if (playerStats != null)
            playerStats.OnChanged += OnPlayerStatsChanged;

        if (rebirthManager != null)
            rebirthManager.OnChanged += OnRebirthChanged;

        if (petInventory != null)
        {
            petInventory.Changed += OnPetInventoryChanged;
            petInventory.PetAdded += OnPetAdded;
            petInventory.PetMerged += OnPetMerged;
        }

        RebindBaseUpgrade();
    }

    private void UnbindRuntimeSources()
    {
        if (playerStats != null)
            playerStats.OnChanged -= OnPlayerStatsChanged;

        if (rebirthManager != null)
            rebirthManager.OnChanged -= OnRebirthChanged;

        if (petInventory != null)
        {
            petInventory.Changed -= OnPetInventoryChanged;
            petInventory.PetAdded -= OnPetAdded;
            petInventory.PetMerged -= OnPetMerged;
        }

        if (trackedBaseUpgrade != null)
            trackedBaseUpgrade.OnChanged -= OnBaseUpgradeChanged;

        trackedBaseUpgrade = null;
    }

    private void RebindBaseUpgrade()
    {
        BaseUpgrade resolved = ResolvePlayerBaseUpgrade();
        if (trackedBaseUpgrade == resolved)
            return;

        if (trackedBaseUpgrade != null)
            trackedBaseUpgrade.OnChanged -= OnBaseUpgradeChanged;

        trackedBaseUpgrade = resolved;

        if (trackedBaseUpgrade != null)
            trackedBaseUpgrade.OnChanged += OnBaseUpgradeChanged;
    }

    private BaseUpgrade ResolvePlayerBaseUpgrade()
    {
        if (playerBaseSelector != null)
        {
            BaseUpgrade selected = playerBaseSelector.GetCurrentPlayerBaseUpgrade();
            if (selected != null)
                return selected;
        }

        if (playerBaseSpawner != null && playerBaseSpawner.SpawnedBaseUpgrade != null)
            return playerBaseSpawner.SpawnedBaseUpgrade;

        return baseUpgrade;
    }

    private void BindEconomy(EconomyService service)
    {
        if (economy == service)
            return;

        UnbindEconomy();
        economy = service;

        if (economy != null)
        {
            economy.OnBalanceChanged += OnBalanceChanged;
            TrackMoney(economy.Get(moneyCurrencyId), notify: false);
        }
    }

    private void UnbindEconomy()
    {
        if (economy == null)
            return;

        economy.OnBalanceChanged -= OnBalanceChanged;
        economy = null;
    }

    private void OnEconomyInitialized(EconomyService service)
    {
        BindEconomy(service);
        RefreshProgressFromRuntime();
    }

    private void OnPlayerStatsChanged()
    {
        bool changed = false;
        changed |= SetMax(ref maxSpeedLevelReached, playerStats != null ? playerStats.SpeedLevel : 0);
        changed |= SetMax(ref maxCarryLevelReached, playerStats != null ? playerStats.CarryLevel : 0);
        NotifyIfChanged(changed);
    }

    private void OnBaseUpgradeChanged()
    {
        bool changed = SetMax(ref maxBaseLevelReached, trackedBaseUpgrade != null ? trackedBaseUpgrade.CurrentLevel : 0);
        NotifyIfChanged(changed);
    }

    private void OnRebirthChanged()
    {
        bool changed = SetMax(ref maxRebirthCountReached, rebirthManager != null ? rebirthManager.RebirthCount : 0);
        NotifyIfChanged(changed);
    }

    private void OnPetAdded(PetData _)
    {
        bool changed = false;
        changed |= Increment(ref totalPetsObtained, 1);
        changed |= SetMax(ref maxEquippedPetsReached, petInventory != null ? petInventory.EquippedPets.Count : 0);
        changed |= SetMax(ref maxUnlockedPetSlots, petInventory != null ? petInventory.MaxSlots : 0);
        NotifyIfChanged(changed);
    }

    private void OnPetMerged(PetData _)
    {
        bool changed = false;
        changed |= Increment(ref totalPetMerges, 1);
        changed |= SetMax(ref maxEquippedPetsReached, petInventory != null ? petInventory.EquippedPets.Count : 0);
        changed |= SetMax(ref maxUnlockedPetSlots, petInventory != null ? petInventory.MaxSlots : 0);
        NotifyIfChanged(changed);
    }

    private void OnPetInventoryChanged()
    {
        bool changed = false;
        changed |= SetMax(ref maxEquippedPetsReached, petInventory != null ? petInventory.EquippedPets.Count : 0);
        changed |= SetMax(ref maxUnlockedPetSlots, petInventory != null ? petInventory.MaxSlots : 0);
        NotifyIfChanged(changed);
    }

    private void OnBalanceChanged(BalanceChanged change)
    {
        if (!string.Equals(change.Id, moneyCurrencyId, StringComparison.OrdinalIgnoreCase))
            return;

        TrackMoney(change.NewValue, notify: true);
    }

    private void TrackMoney(long currentMoney, bool notify)
    {
        bool changed = SetMax(ref maxMoneyReached, currentMoney);
        if (notify)
            NotifyIfChanged(changed);
    }

    private void RefreshProgressFromRuntime()
    {
        bool changed = false;

        ResolveReferences();
        RebindBaseUpgrade();

        changed |= SetMax(ref maxSpeedLevelReached, playerStats != null ? playerStats.SpeedLevel : 0);
        changed |= SetMax(ref maxCarryLevelReached, playerStats != null ? playerStats.CarryLevel : 0);
        changed |= SetMax(ref maxBaseLevelReached, trackedBaseUpgrade != null ? trackedBaseUpgrade.CurrentLevel : 0);
        changed |= SetMax(ref maxRebirthCountReached, rebirthManager != null ? rebirthManager.RebirthCount : 0);
        changed |= SetMax(ref maxEquippedPetsReached, petInventory != null ? petInventory.EquippedPets.Count : 0);
        changed |= SetMax(ref maxUnlockedPetSlots, petInventory != null ? petInventory.MaxSlots : 0);

        if (economy != null)
            changed |= SetMax(ref maxMoneyReached, economy.Get(moneyCurrencyId));
        else if (EconomyBootstrap.I != null)
            changed |= SetMax(ref maxMoneyReached, EconomyBootstrap.I.Get(moneyCurrencyId));

        if (petInventory != null)
        {
            int estimatedMerges = EstimateCompletedMergesFromCurrentPets();
            int estimatedPetsObtained = petInventory.AllPets.Count + (estimatedMerges * 2);

            changed |= SetMax(ref totalPetMerges, estimatedMerges);
            changed |= SetMax(ref totalPetsObtained, estimatedPetsObtained);
        }

        NotifyIfChanged(changed);
    }

    private int EstimateCompletedMergesFromCurrentPets()
    {
        if (petInventory == null || petInventory.AllPets == null)
            return 0;

        int total = 0;
        IReadOnlyList<PetData> pets = petInventory.AllPets;
        for (int i = 0; i < pets.Count; i++)
        {
            PetData pet = pets[i];
            if (pet == null)
                continue;

            total += Mathf.Max(0, pet.Level - 1);
        }

        return Mathf.Max(0, total);
    }

    private long GetProgressValue(QuestConditionType conditionType)
    {
        return conditionType switch
        {
            QuestConditionType.MaxSpeedLevel => maxSpeedLevelReached,
            QuestConditionType.MaxCarryLevel => maxCarryLevelReached,
            QuestConditionType.MaxBaseLevel => maxBaseLevelReached,
            QuestConditionType.TotalPetsObtained => totalPetsObtained,
            QuestConditionType.MaxEquippedPets => maxEquippedPetsReached,
            QuestConditionType.MaxUnlockedPetSlots => maxUnlockedPetSlots,
            QuestConditionType.TotalPetMerges => totalPetMerges,
            QuestConditionType.MaxRebirthCount => maxRebirthCountReached,
            QuestConditionType.MaxMoney => maxMoneyReached,
            _ => 0L
        };
    }

    private static bool SetMax(ref int field, int value)
    {
        int safeValue = Mathf.Max(0, value);
        if (safeValue <= field)
            return false;

        field = safeValue;
        return true;
    }

    private static bool SetMax(ref long field, long value)
    {
        long safeValue = Math.Max(0L, value);
        if (safeValue <= field)
            return false;

        field = safeValue;
        return true;
    }

    private static bool Increment(ref int field, int amount)
    {
        if (amount <= 0)
            return false;

        field += amount;
        if (field < 0)
            field = 0;

        return true;
    }

    private void NotifyIfChanged(bool changed)
    {
        if (changed)
            Changed?.Invoke();
    }

    private static string NormalizeQuestId(string questId)
    {
        return string.IsNullOrWhiteSpace(questId) ? string.Empty : questId.Trim();
    }
}
