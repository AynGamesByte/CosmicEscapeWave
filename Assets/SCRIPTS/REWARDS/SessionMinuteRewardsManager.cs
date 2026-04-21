using System;
using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class SessionMinuteRewardsManager : MonoBehaviour
{
    public static SessionMinuteRewardsManager Instance { get; private set; }

    public enum RewardType
    {
        Glasses = 0,
        Hats = 1,
        Hair = 2,
        Gems = 3,
        Pet = 4
    }

    [Serializable]
    public struct RewardConfig
    {
        public RewardType type;
        [Min(0)] public int unlockMinutes;
        [Min(0)] public long gemsAmount;
    }

    public readonly struct RewardSnapshot
    {
        public readonly int Index;
        public readonly RewardType ConfiguredType;
        public readonly RewardType ResolvedType;
        public readonly bool IsClaimed;
        public readonly bool IsClaimable;
        public readonly int UnlockSeconds;
        public readonly int SecondsRemaining;
        public readonly long GemsAmount;
        public readonly string IconAddressKey;

        public RewardSnapshot(
            int index,
            RewardType configuredType,
            RewardType resolvedType,
            bool isClaimed,
            bool isClaimable,
            int unlockSeconds,
            int secondsRemaining,
            long gemsAmount,
            string iconAddressKey)
        {
            Index = index;
            ConfiguredType = configuredType;
            ResolvedType = resolvedType;
            IsClaimed = isClaimed;
            IsClaimable = isClaimable;
            UnlockSeconds = unlockSeconds;
            SecondsRemaining = secondsRemaining;
            GemsAmount = gemsAmount;
            IconAddressKey = iconAddressKey;
        }
    }

    private sealed class RewardState
    {
        public RewardConfig config;
        public bool claimed;
        public RewardType resolvedType;
        public long resolvedGemsAmount;
        public ShopItemDefinition selectedCustomizationItem;
        public PetDefinition selectedPet;
    }

    [Header("Rewards")]
    [SerializeField] private RewardConfig[] rewards;

    [Header("Links")]
    [SerializeField] private StoreWindow storeWindow;
    [SerializeField] private PetInventory petInventory;
    [SerializeField] private PetEggData basePetEgg;
    [SerializeField] private GameSaveManager gameSaveManager;

    [Header("Fallbacks")]
    [SerializeField] private string gemsCurrencyId = EconomyCurrencyIds.Gems;
    [SerializeField] private long customizationFallbackGems = 5;
    [SerializeField] private long petFallbackGems = 15;

    [Header("Timing")]
    [SerializeField, Min(0.2f)] private float refreshIntervalSeconds = 0.5f;

    private RewardState[] _states;
    private Coroutine _tickRoutine;
    private float _sessionStartedAt;
    private int _lastBroadcastElapsedSeconds = -1;

    public event Action Changed;

    public int RewardCount => _states != null ? _states.Length : 0;
    public bool HasAnyClaimableReward => GetFirstClaimableRewardIndex() >= 0;
    public bool AllRewardsClaimed => RewardCount > 0 && GetNextUnclaimedRewardIndex() < 0;
    public int SessionElapsedSeconds => Mathf.Max(0, Mathf.FloorToInt(Time.realtimeSinceStartup - _sessionStartedAt));

    private void Reset()
    {
        EnsureDefaultRewardConfig();
    }

    private void OnValidate()
    {
        EnsureDefaultRewardConfig();
        refreshIntervalSeconds = Mathf.Max(0.2f, refreshIntervalSeconds);
        customizationFallbackGems = Math.Max(0L, customizationFallbackGems);
        petFallbackGems = Math.Max(0L, petFallbackGems);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[SessionMinuteRewardsManager] Duplicate instance found. Keeping the first one.", this);
            enabled = false;
            return;
        }

        Instance = this;
        ResolveDependencies();
        EnsureDefaultRewardConfig();
        BuildRuntimeState();
        _sessionStartedAt = Time.realtimeSinceStartup;
        RefreshPendingRewardSelections(notify: false);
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
        if (_states == null || index < 0 || index >= _states.Length)
            return default;

        RefreshRewardSelection(_states[index]);

        RewardState state = _states[index];
        int unlockSeconds = Mathf.Max(0, state.config.unlockMinutes * 60);
        int secondsRemaining = Mathf.Max(0, unlockSeconds - SessionElapsedSeconds);
        bool claimable = !state.claimed && secondsRemaining <= 0;

        return new RewardSnapshot(
            index,
            state.config.type,
            state.resolvedType,
            state.claimed,
            claimable,
            unlockSeconds,
            secondsRemaining,
            Math.Max(0L, state.resolvedGemsAmount),
            GetRewardIconKey(state));
    }

    public bool TryClaimReward(int index)
    {
        if (_states == null || index < 0 || index >= _states.Length)
            return false;

        RewardState state = _states[index];
        if (state == null || state.claimed)
            return false;

        RefreshRewardSelection(state);

        int unlockSeconds = Mathf.Max(0, state.config.unlockMinutes * 60);
        if (SessionElapsedSeconds < unlockSeconds)
            return false;

        bool granted = false;
        switch (state.resolvedType)
        {
            case RewardType.Gems:
                granted = GrantGems(Math.Max(0L, state.resolvedGemsAmount), $"Session Minute Reward #{index + 1}");
                break;
            case RewardType.Pet:
                granted = GrantPet(state.selectedPet);
                break;
            case RewardType.Glasses:
            case RewardType.Hats:
            case RewardType.Hair:
                granted = GrantCustomization(state.selectedCustomizationItem);
                break;
        }

        if (!granted)
            return false;

        state.claimed = true;
        SaveIfPossible();
        NotifyChanged();
        return true;
    }

    public int GetSecondsUntilNextReward()
    {
        int nextIndex = GetNextUnclaimedRewardIndex();
        if (nextIndex < 0 || _states == null || nextIndex >= _states.Length)
            return 0;

        RewardState state = _states[nextIndex];
        if (state == null)
            return 0;

        int unlockSeconds = Mathf.Max(0, state.config.unlockMinutes * 60);
        return Mathf.Max(0, unlockSeconds - SessionElapsedSeconds);
    }

    public int GetFirstClaimableRewardIndex()
    {
        if (_states == null)
            return -1;

        int elapsed = SessionElapsedSeconds;
        for (int i = 0; i < _states.Length; i++)
        {
            RewardState state = _states[i];
            if (state == null || state.claimed)
                continue;

            int unlockSeconds = Mathf.Max(0, state.config.unlockMinutes * 60);
            if (elapsed >= unlockSeconds)
                return i;
        }

        return -1;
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

        if (basePetEgg == null)
            basePetEgg = ResolveBasePetEggData();
    }

    private void EnsureDefaultRewardConfig()
    {
        if (rewards != null && rewards.Length > 0)
            return;

        rewards = new[]
        {
            new RewardConfig { type = RewardType.Glasses, unlockMinutes = 5, gemsAmount = 0L },
            new RewardConfig { type = RewardType.Glasses, unlockMinutes = 10, gemsAmount = 0L },
            new RewardConfig { type = RewardType.Hats, unlockMinutes = 15, gemsAmount = 0L },
            new RewardConfig { type = RewardType.Hair, unlockMinutes = 30, gemsAmount = 0L },
            new RewardConfig { type = RewardType.Gems, unlockMinutes = 45, gemsAmount = 15L },
            new RewardConfig { type = RewardType.Pet, unlockMinutes = 60, gemsAmount = 0L }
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
        if (state == null || state.claimed)
            return;

        switch (state.config.type)
        {
            case RewardType.Glasses:
                ResolveAccessoryReward(state, AccessorySlotType.Glasses);
                break;
            case RewardType.Hats:
                ResolveAccessoryReward(state, AccessorySlotType.Hat);
                break;
            case RewardType.Hair:
                ResolveAccessoryReward(state, AccessorySlotType.Hair);
                break;
            case RewardType.Gems:
                state.resolvedType = RewardType.Gems;
                state.resolvedGemsAmount = Math.Max(0L, state.config.gemsAmount);
                state.selectedCustomizationItem = null;
                state.selectedPet = null;
                break;
            case RewardType.Pet:
                ResolvePetReward(state);
                break;
        }
    }

    private void ResolveAccessoryReward(RewardState state, AccessorySlotType slot)
    {
        if (state.selectedCustomizationItem != null &&
            storeWindow != null &&
            storeWindow.IsRewardItemStillClaimable(state.selectedCustomizationItem))
        {
            state.resolvedType = state.config.type;
            state.resolvedGemsAmount = 0L;
            return;
        }

        state.selectedCustomizationItem = null;
        state.selectedPet = null;

        if (storeWindow != null &&
            storeWindow.TryGetRandomUnownedAccessoryReward(slot, out AccessoryPreset accessory))
        {
            state.selectedCustomizationItem = accessory;
            state.resolvedType = state.config.type;
            state.resolvedGemsAmount = 0L;
            return;
        }

        state.resolvedType = RewardType.Gems;
        state.resolvedGemsAmount = Math.Max(0L, customizationFallbackGems);
    }

    private void ResolvePetReward(RewardState state)
    {
        if (IsValidPetReward(state.selectedPet))
        {
            state.resolvedType = RewardType.Pet;
            state.resolvedGemsAmount = 0L;
            state.selectedCustomizationItem = null;
            return;
        }

        state.selectedCustomizationItem = null;
        state.selectedPet = RollBasePetReward();
        if (state.selectedPet != null)
        {
            state.resolvedType = RewardType.Pet;
            state.resolvedGemsAmount = 0L;
            return;
        }

        state.resolvedType = RewardType.Gems;
        state.resolvedGemsAmount = Math.Max(0L, petFallbackGems);
    }

    private bool IsValidPetReward(PetDefinition pet)
    {
        if (pet == null)
            return false;

        if (!pet.givesWaveShield || petInventory == null)
            return true;

        return !petInventory.HasOwnedWaveShieldPet();
    }

    private PetDefinition RollBasePetReward()
    {
        if (basePetEgg == null)
            return null;

        return basePetEgg.Roll(petInventory);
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

    private int GetNextUnclaimedRewardIndex()
    {
        if (_states == null)
            return -1;

        for (int i = 0; i < _states.Length; i++)
        {
            RewardState state = _states[i];
            if (state != null && !state.claimed)
                return i;
        }

        return -1;
    }

    private string GetRewardIconKey(RewardState state)
    {
        if (state == null)
            return string.Empty;

        if (state.resolvedType == RewardType.Pet)
            return state.selectedPet != null ? state.selectedPet.IconAddressKey : string.Empty;

        if (state.selectedCustomizationItem != null)
            return state.selectedCustomizationItem.IconAddressKey;

        return string.Empty;
    }

    private IEnumerator TickRoutine()
    {
        WaitForSecondsRealtime wait = new WaitForSecondsRealtime(Mathf.Max(0.2f, refreshIntervalSeconds));
        while (true)
        {
            int elapsedSeconds = SessionElapsedSeconds;
            if (elapsedSeconds != _lastBroadcastElapsedSeconds)
            {
                _lastBroadcastElapsedSeconds = elapsedSeconds;
                NotifyChanged();
            }

            yield return wait;
        }
    }

    private void NotifyChanged()
    {
        Changed?.Invoke();
    }

    private PetEggData ResolveBasePetEggData()
    {
        PetEggData bestMatch = null;
        long bestPrice = long.MaxValue;

        PetEgg[] eggs = Resources.FindObjectsOfTypeAll<PetEgg>();
        for (int i = 0; i < eggs.Length; i++)
        {
            PetEgg egg = eggs[i];
            if (egg == null || egg.gameObject == null || egg.gameObject.scene.rootCount == 0)
                continue;

            PetEggData data = egg.EggData;
            if (data == null)
                continue;

            if (data.price < bestPrice)
            {
                bestPrice = data.price;
                bestMatch = data;
            }
        }

        return bestMatch;
    }
}
