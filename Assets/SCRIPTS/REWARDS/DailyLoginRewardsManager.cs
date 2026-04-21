using System;
using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DailyLoginRewardsManager : MonoBehaviour
{
    public static DailyLoginRewardsManager Instance { get; private set; }

    public enum RewardType
    {
        Hair = 0,
        Money = 1,
        Glasses = 2,
        Gems = 3,
        Hats = 4,
        ShieldPet = 5
    }

    [Serializable]
    public struct RewardConfig
    {
        public RewardType type;
        [Min(0)] public long moneyAmount;
        [Min(0)] public long gemsAmount;
    }

    public readonly struct RewardSnapshot
    {
        public readonly int Index;
        public readonly int DayNumber;
        public readonly RewardType ConfiguredType;
        public readonly RewardType ResolvedType;
        public readonly bool IsClaimed;
        public readonly bool IsClaimable;
        public readonly int SecondsRemaining;
        public readonly long MoneyAmount;
        public readonly long GemsAmount;
        public readonly string IconAddressKey;

        public RewardSnapshot(
            int index,
            int dayNumber,
            RewardType configuredType,
            RewardType resolvedType,
            bool isClaimed,
            bool isClaimable,
            int secondsRemaining,
            long moneyAmount,
            long gemsAmount,
            string iconAddressKey)
        {
            Index = index;
            DayNumber = dayNumber;
            ConfiguredType = configuredType;
            ResolvedType = resolvedType;
            IsClaimed = isClaimed;
            IsClaimable = isClaimable;
            SecondsRemaining = secondsRemaining;
            MoneyAmount = moneyAmount;
            GemsAmount = gemsAmount;
            IconAddressKey = iconAddressKey;
        }
    }

    private sealed class RewardState
    {
        public RewardConfig config;
        public RewardType resolvedType;
        public long resolvedMoneyAmount;
        public long resolvedGemsAmount;
        public ShopItemDefinition selectedCustomizationItem;
        public PetDefinition selectedPet;
    }

    [Header("Rewards")]
    [SerializeField] private RewardConfig[] rewards;

    [Header("Links")]
    [SerializeField] private StoreWindow storeWindow;
    [SerializeField] private PetInventory petInventory;
    [SerializeField] private PetDefinition shieldPetReward;
    [SerializeField] private GameSaveManager gameSaveManager;

    [Header("Fallbacks")]
    [SerializeField] private string moneyCurrencyId = EconomyCurrencyIds.Money;
    [SerializeField] private string gemsCurrencyId = EconomyCurrencyIds.Gems;
    [SerializeField] private long accessoryFallbackGems = 15;
    [SerializeField] private long shieldPetFallbackGems = 50;

    [Header("Timing")]
    [SerializeField, Min(0.5f)] private float refreshIntervalSeconds = 1f;

    private RewardState[] _states;
    private Coroutine _tickRoutine;
    private int _claimedDaysCount;
    private long _lastClaimLocalDateTicks;
    private int _lastBroadcastClaimableIndex = int.MinValue;
    private int _lastBroadcastSecondsRemaining = int.MinValue;
    private bool _lastBroadcastAllClaimed;

    public event Action Changed;

    public int RewardCount => _states != null ? _states.Length : 0;
    public bool HasAnyClaimableReward
    {
        get
        {
            EvaluateCurrentDayState(saveIfChanged: false, notify: false);
            return GetCurrentClaimableIndexInternal(DateTime.Now) >= 0;
        }
    }

    public bool AllRewardsClaimed
    {
        get
        {
            EvaluateCurrentDayState(saveIfChanged: false, notify: false);
            return RewardCount > 0 && _claimedDaysCount >= RewardCount;
        }
    }

    public int ClaimedDaysCount
    {
        get
        {
            EvaluateCurrentDayState(saveIfChanged: false, notify: false);
            return Mathf.Clamp(_claimedDaysCount, 0, RewardCount);
        }
    }

    private void Reset()
    {
        EnsureDefaultRewardConfig();
    }

    private void OnValidate()
    {
        EnsureDefaultRewardConfig();
        refreshIntervalSeconds = Mathf.Max(0.5f, refreshIntervalSeconds);
        accessoryFallbackGems = Math.Max(0L, accessoryFallbackGems);
        shieldPetFallbackGems = Math.Max(0L, shieldPetFallbackGems);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[DailyLoginRewardsManager] Duplicate instance found. Keeping the first one.", this);
            enabled = false;
            return;
        }

        Instance = this;
        ResolveDependencies();
        EnsureDefaultRewardConfig();
        BuildRuntimeState();
        RefreshPendingRewardSelections(notify: false);
        EvaluateCurrentDayState(saveIfChanged: false, notify: false);
    }

    private void OnEnable()
    {
        if (_tickRoutine == null)
            _tickRoutine = StartCoroutine(TickRoutine());

        NotifyChanged();
    }

    private void OnDisable()
    {
        if (_tickRoutine != null)
        {
            StopCoroutine(_tickRoutine);
            _tickRoutine = null;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void RefreshPendingRewardSelections()
    {
        RefreshPendingRewardSelections(notify: true);
    }

    public RewardSnapshot GetRewardSnapshot(int index)
    {
        EvaluateCurrentDayState(saveIfChanged: false, notify: false);

        if (_states == null || index < 0 || index >= _states.Length)
            return default;

        RewardState state = _states[index];
        RefreshRewardSelection(state);

        int claimableIndex = GetCurrentClaimableIndexInternal(DateTime.Now);
        bool claimed = index < _claimedDaysCount;
        bool claimable = index == claimableIndex;
        int secondsRemaining = (!claimed && !claimable && index == Mathf.Clamp(_claimedDaysCount, 0, Mathf.Max(0, RewardCount - 1)))
            ? GetSecondsUntilNextRewardInternal(DateTime.Now)
            : 0;

        return new RewardSnapshot(
            index,
            index + 1,
            state.config.type,
            state.resolvedType,
            claimed,
            claimable,
            secondsRemaining,
            Math.Max(0L, state.resolvedMoneyAmount),
            Math.Max(0L, state.resolvedGemsAmount),
            GetRewardIconKey(state));
    }

    public bool TryClaimReward(int index)
    {
        EvaluateCurrentDayState(saveIfChanged: true, notify: false);

        if (_states == null || index < 0 || index >= _states.Length)
            return false;

        DateTime now = DateTime.Now;
        int claimableIndex = GetCurrentClaimableIndexInternal(now);
        if (claimableIndex < 0 || index != claimableIndex)
            return false;

        RewardState state = _states[index];
        if (state == null)
            return false;

        RefreshRewardSelection(state);

        bool granted = state.resolvedType switch
        {
            RewardType.Money => GrantMoney(Math.Max(0L, state.resolvedMoneyAmount), $"Daily Login Reward Day {index + 1}"),
            RewardType.Gems => GrantGems(Math.Max(0L, state.resolvedGemsAmount), $"Daily Login Reward Day {index + 1}"),
            RewardType.ShieldPet => GrantPet(state.selectedPet),
            RewardType.Glasses or RewardType.Hair or RewardType.Hats => GrantCustomization(state.selectedCustomizationItem),
            _ => false
        };

        if (!granted)
            return false;

        _claimedDaysCount = Mathf.Clamp(_claimedDaysCount + 1, 0, RewardCount);
        _lastClaimLocalDateTicks = now.Date.Ticks;
        SaveIfPossible();
        NotifyChanged();
        return true;
    }

    public int GetSecondsUntilNextReward()
    {
        EvaluateCurrentDayState(saveIfChanged: false, notify: false);
        return GetSecondsUntilNextRewardInternal(DateTime.Now);
    }

    public int GetCurrentClaimableIndex()
    {
        EvaluateCurrentDayState(saveIfChanged: false, notify: false);
        return GetCurrentClaimableIndexInternal(DateTime.Now);
    }

    public DailyLoginRewardsSaveData ExportState()
    {
        EvaluateCurrentDayState(saveIfChanged: false, notify: false);
        return new DailyLoginRewardsSaveData
        {
            claimedDaysCount = Mathf.Clamp(_claimedDaysCount, 0, RewardCount),
            lastClaimLocalDateTicks = _lastClaimLocalDateTicks
        };
    }

    public void ImportState(DailyLoginRewardsSaveData data)
    {
        _claimedDaysCount = data != null ? Mathf.Max(0, data.claimedDaysCount) : 0;
        _lastClaimLocalDateTicks = data != null ? data.lastClaimLocalDateTicks : 0L;
        RefreshPendingRewardSelections(notify: false);
        EvaluateCurrentDayState(saveIfChanged: false, notify: false);
        NotifyChanged();
    }

    public void ClearProgress()
    {
        _claimedDaysCount = 0;
        _lastClaimLocalDateTicks = 0L;
        RefreshPendingRewardSelections(notify: false);
        NotifyChanged();
    }

    [ContextMenu("Reset Daily Rewards Progress")]
    private void ResetDailyRewardsProgressForTesting()
    {
        ClearProgress();
        SaveIfPossible();
    }

    public static string FormatRemainingTime(int totalSeconds)
    {
        return UiTimeFormatUtility.FormatCountdown(totalSeconds);
    }

    private void ResolveDependencies()
    {
        if (petInventory == null)
            petInventory = PetInventory.Instance != null ? PetInventory.Instance : FindObjectOfType<PetInventory>();

        if (gameSaveManager == null)
            gameSaveManager = FindObjectOfType<GameSaveManager>();

        if (storeWindow == null)
            storeWindow = SceneObjectLookup.FindSceneObjectIncludingInactive<StoreWindow>();

        if (shieldPetReward == null)
            shieldPetReward = ResolveDefaultShieldPetReward();
    }

    private void EnsureDefaultRewardConfig()
    {
        if (rewards != null && rewards.Length > 0)
            return;

        rewards = new[]
        {
            new RewardConfig { type = RewardType.Hair, moneyAmount = 0L, gemsAmount = 0L },
            new RewardConfig { type = RewardType.Money, moneyAmount = 50_000_000L, gemsAmount = 0L },
            new RewardConfig { type = RewardType.Glasses, moneyAmount = 0L, gemsAmount = 0L },
            new RewardConfig { type = RewardType.Gems, moneyAmount = 0L, gemsAmount = 15L },
            new RewardConfig { type = RewardType.Hats, moneyAmount = 0L, gemsAmount = 0L },
            new RewardConfig { type = RewardType.Gems, moneyAmount = 0L, gemsAmount = 30L },
            new RewardConfig { type = RewardType.ShieldPet, moneyAmount = 0L, gemsAmount = 0L }
        };
    }

    private void BuildRuntimeState()
    {
        if (rewards == null)
        {
            _states = Array.Empty<RewardState>();
            return;
        }

        _states = new RewardState[rewards.Length];
        for (int i = 0; i < rewards.Length; i++)
        {
            RewardConfig config = rewards[i];
            _states[i] = new RewardState
            {
                config = config,
                resolvedType = config.type,
                resolvedMoneyAmount = Math.Max(0L, config.moneyAmount),
                resolvedGemsAmount = Math.Max(0L, config.gemsAmount)
            };
        }
    }

    private void RefreshPendingRewardSelections(bool notify)
    {
        if (_states == null)
            return;

        for (int i = 0; i < _states.Length; i++)
            RefreshRewardSelection(_states[i]);

        if (notify)
            NotifyChanged();
    }

    private void RefreshRewardSelection(RewardState state)
    {
        if (state == null)
            return;

        switch (state.config.type)
        {
            case RewardType.Hair:
                ResolveAccessoryReward(state, AccessorySlotType.Hair, RewardType.Hair);
                break;
            case RewardType.Glasses:
                ResolveAccessoryReward(state, AccessorySlotType.Glasses, RewardType.Glasses);
                break;
            case RewardType.Hats:
                ResolveAccessoryReward(state, AccessorySlotType.Hat, RewardType.Hats);
                break;
            case RewardType.Money:
                state.resolvedType = RewardType.Money;
                state.resolvedMoneyAmount = Math.Max(0L, state.config.moneyAmount);
                state.resolvedGemsAmount = 0L;
                state.selectedCustomizationItem = null;
                state.selectedPet = null;
                break;
            case RewardType.Gems:
                state.resolvedType = RewardType.Gems;
                state.resolvedMoneyAmount = 0L;
                state.resolvedGemsAmount = Math.Max(0L, state.config.gemsAmount);
                state.selectedCustomizationItem = null;
                state.selectedPet = null;
                break;
            case RewardType.ShieldPet:
                ResolveShieldPetReward(state);
                break;
        }
    }

    private void ResolveAccessoryReward(RewardState state, AccessorySlotType slot, RewardType resolvedType)
    {
        if (state.selectedCustomizationItem != null &&
            storeWindow != null &&
            storeWindow.IsRewardItemStillClaimable(state.selectedCustomizationItem))
        {
            state.resolvedType = resolvedType;
            state.resolvedMoneyAmount = 0L;
            state.resolvedGemsAmount = 0L;
            return;
        }

        state.selectedCustomizationItem = null;
        state.selectedPet = null;

        if (storeWindow != null &&
            storeWindow.TryGetRandomUnownedAccessoryReward(slot, out AccessoryPreset accessory))
        {
            state.selectedCustomizationItem = accessory;
            state.resolvedType = resolvedType;
            state.resolvedMoneyAmount = 0L;
            state.resolvedGemsAmount = 0L;
            return;
        }

        state.resolvedType = RewardType.Gems;
        state.resolvedMoneyAmount = 0L;
        state.resolvedGemsAmount = Math.Max(0L, accessoryFallbackGems);
    }

    private void ResolveShieldPetReward(RewardState state)
    {
        PetDefinition targetPet = IsWaveShieldPet(shieldPetReward)
            ? shieldPetReward
            : ResolveDefaultShieldPetReward();

        if (IsValidShieldPetReward(targetPet))
        {
            state.selectedCustomizationItem = null;
            state.selectedPet = targetPet;
            state.resolvedType = RewardType.ShieldPet;
            state.resolvedMoneyAmount = 0L;
            state.resolvedGemsAmount = 0L;
            return;
        }

        state.selectedCustomizationItem = null;
        state.selectedPet = null;
        state.resolvedType = RewardType.Gems;
        state.resolvedMoneyAmount = 0L;
        state.resolvedGemsAmount = Math.Max(0L, shieldPetFallbackGems);
    }

    private bool IsValidShieldPetReward(PetDefinition pet)
    {
        if (!IsWaveShieldPet(pet))
            return false;

        if (petInventory == null)
            return true;

        return !petInventory.HasOwnedWaveShieldPet();
    }

    private static bool IsWaveShieldPet(PetDefinition pet)
    {
        return pet != null && pet.givesWaveShield;
    }

    private int GetCurrentClaimableIndexInternal(DateTime now)
    {
        if (RewardCount == 0 || _claimedDaysCount >= RewardCount)
            return -1;

        if (_claimedDaysCount <= 0 || _lastClaimLocalDateTicks <= 0L)
            return 0;

        DateTime today = now.Date;
        DateTime lastClaimDate = new DateTime(_lastClaimLocalDateTicks).Date;
        int diffDays = (today - lastClaimDate).Days;

        return diffDays >= 1 ? Mathf.Clamp(_claimedDaysCount, 0, RewardCount - 1) : -1;
    }

    private int GetSecondsUntilNextRewardInternal(DateTime now)
    {
        if (RewardCount == 0 || _claimedDaysCount >= RewardCount)
            return 0;

        if (GetCurrentClaimableIndexInternal(now) >= 0)
            return 0;

        DateTime nextDay = now.Date.AddDays(1);
        return Mathf.Max(0, Mathf.CeilToInt((float)(nextDay - now).TotalSeconds));
    }

    private bool EvaluateCurrentDayState(bool saveIfChanged, bool notify)
    {
        int maxRewardCount = RewardCount;
        bool changed = false;

        if (_claimedDaysCount < 0)
        {
            _claimedDaysCount = 0;
            changed = true;
        }

        if (maxRewardCount >= 0 && _claimedDaysCount > maxRewardCount)
        {
            _claimedDaysCount = maxRewardCount;
            changed = true;
        }

        if (_claimedDaysCount > 0 && _claimedDaysCount < maxRewardCount && _lastClaimLocalDateTicks > 0L)
        {
            DateTime today = DateTime.Now.Date;
            DateTime lastClaimDate = new DateTime(_lastClaimLocalDateTicks).Date;
            int diffDays = (today - lastClaimDate).Days;

            if (diffDays > 1)
            {
                _claimedDaysCount = 0;
                _lastClaimLocalDateTicks = 0L;
                changed = true;
            }
        }
        else if (_claimedDaysCount == 0 && _lastClaimLocalDateTicks != 0L)
        {
            _lastClaimLocalDateTicks = 0L;
            changed = true;
        }

        if (!changed)
            return false;

        RefreshPendingRewardSelections(notify: false);

        if (saveIfChanged)
            SaveIfPossible();

        if (notify)
            NotifyChanged();

        return true;
    }

    private bool GrantCustomization(ShopItemDefinition item)
    {
        if (item == null || storeWindow == null || storeWindow.IsRewardItemOwned(item))
            return false;

        storeWindow.GrantRewardOwnership(item);
        return true;
    }

    private bool GrantPet(PetDefinition pet)
    {
        if (pet == null || petInventory == null)
            return false;

        petInventory.AddPet(pet);
        return true;
    }

    private bool GrantMoney(long amount, string reason)
    {
        if (amount <= 0L || EconomyBootstrap.I == null)
            return false;

        EconomyBootstrap.I.Add(moneyCurrencyId, amount, reason);
        return true;
    }

    private bool GrantGems(long amount, string reason)
    {
        if (amount <= 0L || EconomyBootstrap.I == null)
            return false;

        EconomyBootstrap.I.Add(gemsCurrencyId, amount, reason);
        return true;
    }

    private void SaveIfPossible()
    {
        if (gameSaveManager == null)
            gameSaveManager = FindObjectOfType<GameSaveManager>();

        if (gameSaveManager != null)
            gameSaveManager.Save();
    }

    private string GetRewardIconKey(RewardState state)
    {
        if (state == null)
            return string.Empty;

        if (state.selectedCustomizationItem != null)
            return state.selectedCustomizationItem.IconAddressKey;

        if (state.selectedPet != null)
            return state.selectedPet.IconAddressKey;

        return string.Empty;
    }

    private IEnumerator TickRoutine()
    {
        WaitForSecondsRealtime wait = new WaitForSecondsRealtime(Mathf.Max(0.5f, refreshIntervalSeconds));
        while (true)
        {
            bool changed = EvaluateCurrentDayState(saveIfChanged: true, notify: false);
            DateTime now = DateTime.Now;
            int claimableIndex = GetCurrentClaimableIndexInternal(now);
            bool allClaimed = RewardCount > 0 && _claimedDaysCount >= RewardCount;
            int secondsRemaining = allClaimed || claimableIndex >= 0 ? 0 : GetSecondsUntilNextRewardInternal(now);

            if (changed ||
                claimableIndex != _lastBroadcastClaimableIndex ||
                allClaimed != _lastBroadcastAllClaimed ||
                secondsRemaining != _lastBroadcastSecondsRemaining)
            {
                _lastBroadcastClaimableIndex = claimableIndex;
                _lastBroadcastAllClaimed = allClaimed;
                _lastBroadcastSecondsRemaining = secondsRemaining;
                NotifyChanged();
            }

            yield return wait;
        }
    }

    private void NotifyChanged()
    {
        Changed?.Invoke();
    }

    private PetDefinition ResolveDefaultShieldPetReward()
    {
        PetDatabase database = petInventory != null ? petInventory.Database : null;
        if (database == null || database.pets == null)
            return null;

        for (int i = 0; i < database.pets.Length; i++)
        {
            PetDefinition pet = database.pets[i];
            if (pet != null && pet.givesWaveShield)
                return pet;
        }

        return null;
    }
}
