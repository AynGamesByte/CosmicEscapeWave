using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using PlayerPrefs = RedefineYG.PlayerPrefs;

public class GameSaveManager : MonoBehaviour
{
    [Header("PlayerPrefs")]
    [SerializeField] private string saveKey = "EscapeWave_Save_v1";

    [Header("Links")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private RebirthManager rebirthManager;
    [SerializeField] private BaseUpgrade baseUpgrade;
    [SerializeField] private RandomPlayerBaseSelector playerBaseSelector;
    [SerializeField] private PlayerBaseRuntimeSpawner playerBaseSpawner;
    [SerializeField] private RewardedAds yandexManager;
    [SerializeField] private PlayerEntitlements playerEntitlements;
    [SerializeField] private TrailInventoryService trailInventory;

    [Header("Load Behavior")]
    [SerializeField] private bool movePlayerToSavedBaseOnLoad = true;

    [Header("Auto Save")]
    [SerializeField] private bool autoSaveOnPause = true;
    [SerializeField] private bool autoSaveOnQuit = true;
    [SerializeField] private bool autoSaveByTimer = true;
    [SerializeField] private float autoSaveIntervalSeconds = 5f;

    private bool _loaded;
    private bool _isLoading;
    private Coroutine _autoSaveRoutine;
    private string _lastSavedJson;

    public bool IsLoaded => _loaded;

    private void Start()
    {
        if (playerStats == null) playerStats = FindObjectOfType<PlayerStats>();
        if (rebirthManager == null) rebirthManager = FindObjectOfType<RebirthManager>();
        if (playerBaseSelector == null) playerBaseSelector = FindObjectOfType<RandomPlayerBaseSelector>();
        if (playerBaseSpawner == null) playerBaseSpawner = FindObjectOfType<PlayerBaseRuntimeSpawner>();
        if (baseUpgrade == null) baseUpgrade = FindObjectOfType<BaseUpgrade>();
        if (yandexManager == null) yandexManager = FindObjectOfType<RewardedAds>();
        if (playerEntitlements == null) playerEntitlements = FindObjectOfType<PlayerEntitlements>();
        if (trailInventory == null) trailInventory = FindObjectOfType<TrailInventoryService>();

        Load();

        if (autoSaveByTimer)
            _autoSaveRoutine = StartCoroutine(AutoSaveRoutine());
    }

    private void OnDisable()
    {
        if (_autoSaveRoutine != null)
            StopCoroutine(_autoSaveRoutine);
    }

    private void OnApplicationPause(bool pause)
    {
        if (!autoSaveOnPause) return;
        if (pause) Save();
    }

    private void OnApplicationQuit()
    {
        if (!autoSaveOnQuit) return;
        Save();
    }

    private IEnumerator AutoSaveRoutine()
    {
        var wait = new WaitForSeconds(Mathf.Max(0.5f, autoSaveIntervalSeconds));
        while (true)
        {
            yield return wait;
            Save();
        }
    }

    [ContextMenu("Save Now")]
    public void Save()
    {
        if (EconomyBootstrap.I == null) return;
        var playerBaseUpgrade = ResolvePlayerBaseUpgrade();
        QuestManager questManager = FindObjectOfType<QuestManager>();
        DailyLoginRewardsManager dailyLoginRewardsManager = FindObjectOfType<DailyLoginRewardsManager>();

        var data = new GameSaveData
        {
            economy = EconomyBootstrap.I.ExportState(),
            slots = BuildSlotSaves(playerOwnedOnly: true),
            playerBaseIndex = playerBaseSelector != null ? playerBaseSelector.CurrentPlayerBaseIndex : -1,
            speedLevel = playerStats != null ? playerStats.SpeedLevel : 0,
            jumpLevel = playerStats != null ? playerStats.JumpLevel : 0,
            carryLevel = playerStats != null ? playerStats.CarryLevel : 0,
            rebirthCount = rebirthManager != null ? rebirthManager.RebirthCount : 0,
            baseLevel = playerBaseUpgrade != null ? playerBaseUpgrade.CurrentLevel : 0,
            playTimeSeconds = GetTrackedPlayTimeSeconds(),
            discoveredBrainrots = BrainrotIndexState.ExportDiscovered(),
            claimedBrainrotRarityRewards = BrainrotIndexState.ExportClaimedRarityRewards(),
            ownedShopItems = ShopState.ExportOwned(),
            ownedTrailIds = trailInventory != null ? trailInventory.ExportOwnedIds() : new List<string>(),
            equippedOutfitId = ShopState.EquippedOutfitId,
            equippedFaceId = ShopState.EquippedFaceId,
            equippedHairId = ShopState.EquippedHairId,
            equippedHatId = ShopState.EquippedHatId,
            equippedMustacheId = ShopState.EquippedMustacheId,
            equippedGlassesId = ShopState.EquippedGlassesId,
            equippedTrailId = trailInventory != null ? trailInventory.ExportEquippedId() : string.Empty,
            quests = questManager != null ? questManager.ExportState() : new QuestProgressSaveData(),
            dailyLoginRewards = dailyLoginRewardsManager != null ? dailyLoginRewardsManager.ExportState() : new DailyLoginRewardsSaveData()
        };

        string json = JsonUtility.ToJson(data);
        if (json == _lastSavedJson)
            return;

        PlayerPrefs.SetString(saveKey, json);
        PlayerPrefs.Save();
        _lastSavedJson = json;
    }

    [ContextMenu("Load Now")]
    public void Load()
    {
        if (_loaded || _isLoading) return;
        _isLoading = true;

        if (!PlayerPrefs.HasKey(saveKey))
        {
            BrainrotIndexState.Clear();
            ApplyQuestState(null, clear: false);
            ApplyDailyLoginRewardsState(null, clear: false);
            ApplyTrailState(null, null, clear: true);
            ApplyLoadedPlayTimeSeconds(0d);
            ApplyShopStateToStoreWindows();
            CompleteLoad();
            return;
        }

        string json = PlayerPrefs.GetString(saveKey, "");
        if (string.IsNullOrWhiteSpace(json))
        {
            BrainrotIndexState.Clear();
            ApplyQuestState(null, clear: false);
            ApplyDailyLoginRewardsState(null, clear: false);
            ApplyTrailState(null, null, clear: true);
            ApplyLoadedPlayTimeSeconds(0d);
            ApplyShopStateToStoreWindows();
            CompleteLoad();
            return;
        }
        _lastSavedJson = json;

        var data = JsonUtility.FromJson<GameSaveData>(json);
        if (data == null)
        {
            BrainrotIndexState.Clear();
            ApplyQuestState(null, clear: false);
            ApplyDailyLoginRewardsState(null, clear: false);
            ApplyTrailState(null, null, clear: true);
            ApplyLoadedPlayTimeSeconds(0d);
            ApplyShopStateToStoreWindows();
            CompleteLoad();
            return;
        }

        bool useSavedBaseIndex = playerBaseSpawner == null;
        if (useSavedBaseIndex && playerBaseSelector != null && data.version >= 2 && data.playerBaseIndex >= 0)
            playerBaseSelector.TrySelectPlayerBaseByIndex(data.playerBaseIndex, movePlayerToSavedBaseOnLoad, triggerBotRandomize: true);

        var playerBaseUpgrade = ResolvePlayerBaseUpgrade();

        if (EconomyBootstrap.I != null && data.economy != null)
            EconomyBootstrap.I.ImportState(data.economy, notify: true, reason: "Load");

        BrainrotIndexState.Import(data.discoveredBrainrots, data.claimedBrainrotRarityRewards);

        if (playerStats != null)
        {
            playerStats.SetSpeedLevel(data.speedLevel);
            playerStats.SetJumpLevel(data.jumpLevel);
            playerStats.SetCarryLevel(data.carryLevel);
        }

        if (rebirthManager != null)
            rebirthManager.SetRebirthCount(data.rebirthCount);

        if (playerBaseUpgrade != null)
            playerBaseUpgrade.SetLevel(data.baseLevel);

        ApplyLoadedPlayTimeSeconds(data.playTimeSeconds);

        ApplySlots(data.slots, playerOwnedOnly: true);

        ShopState.Import(
            data.ownedShopItems,
            data.equippedOutfitId,
            data.equippedFaceId,
            data.equippedHairId,
            data.equippedHatId,
            data.equippedMustacheId,
            data.equippedGlassesId);

        ApplyTrailState(data.ownedTrailIds, data.equippedTrailId, clear: false);
        ApplyShopStateToStoreWindows();
        ApplyQuestState(data.quests, clear: false);
        ApplyDailyLoginRewardsState(data.dailyLoginRewards, clear: false);

        BrainrotDatabase brainrotDatabase = ResolveBrainrotDatabase();
        if (BrainrotIndexState.TryGrantPendingRarityRewards(brainrotDatabase))
            Save();

        Save();
        CompleteLoad();
    }

    private void CompleteLoad()
    {
        _loaded = true;
        _isLoading = false;
    }

    private static void ApplyShopStateToStoreWindows()
    {
        var windows = FindObjectsOfType<StoreWindow>(true);
        foreach (var w in windows)
        {
            if (w != null)
                w.ApplyEquippedFromState();
        }
    }

    [ContextMenu("Clear Save")]
    public void ClearSave()
    {
        PlayerPrefs.DeleteKey(saveKey);
        PlayerPrefs.Save();
        _lastSavedJson = null;
        BrainrotIndexState.Clear();
        ShopState.Clear();
        ApplyQuestState(null, clear: false);
        ApplyDailyLoginRewardsState(null, clear: true);
        ApplyTrailState(null, null, clear: true);
        ApplyLoadedPlayTimeSeconds(0d);
    }

    [ContextMenu("Reset Gems And V.I.P Then Restart Scene")]
    public void ResetGemsAndVipThenRestartScene()
    {
        if (playerEntitlements == null)
            playerEntitlements = FindObjectOfType<PlayerEntitlements>();

        if (yandexManager == null)
            yandexManager = FindObjectOfType<RewardedAds>();

        if (playerEntitlements != null)
            playerEntitlements.RevokeVip();

        if (yandexManager != null)
            yandexManager.ClearInterstitialDisableFromGemsPurchase();

        if (EconomyBootstrap.I != null)
            EconomyBootstrap.I.Set(EconomyCurrencyIds.Gems, 0L, "Web Test Reset");

        Save();

        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.IsValid())
        {
            if (activeScene.buildIndex >= 0)
                SceneManager.LoadScene(activeScene.buildIndex);
            else
                SceneManager.LoadScene(activeScene.name);
        }
    }

    private double GetTrackedPlayTimeSeconds()
    {
        if (yandexManager == null)
            yandexManager = FindObjectOfType<RewardedAds>();

        return yandexManager != null ? yandexManager.TotalPlayTimeSeconds : 0d;
    }

    private void ApplyLoadedPlayTimeSeconds(double seconds)
    {
        if (yandexManager == null)
            yandexManager = FindObjectOfType<RewardedAds>();

        if (yandexManager != null)
            yandexManager.SetPersistedPlayTimeSeconds(seconds);
    }

    private BaseUpgrade ResolvePlayerBaseUpgrade()
    {
        if (playerBaseSelector != null)
        {
            var selected = playerBaseSelector.GetCurrentPlayerBaseUpgrade();
            if (selected != null)
                return selected;
        }

        if (playerBaseSpawner != null)
        {
            var spawned = playerBaseSpawner.SpawnedBaseUpgrade;
            if (spawned != null)
                return spawned;
        }

        return baseUpgrade;
    }

    private static BrainrotDatabase ResolveBrainrotDatabase()
    {
        BrainrotSpawnVolume volume = FindObjectOfType<BrainrotSpawnVolume>();
        return volume != null ? volume.database : null;
    }

    private static void ApplyQuestState(QuestProgressSaveData data, bool clear)
    {
        QuestManager questManager = FindObjectOfType<QuestManager>();
        if (questManager == null)
            return;

        if (clear)
            questManager.ClearProgress();
        else
            questManager.ImportState(data);
    }

    private static void ApplyDailyLoginRewardsState(DailyLoginRewardsSaveData data, bool clear)
    {
        DailyLoginRewardsManager rewardsManager = FindObjectOfType<DailyLoginRewardsManager>();
        if (rewardsManager == null)
            return;

        if (clear)
            rewardsManager.ClearProgress();
        else
            rewardsManager.ImportState(data);
    }

    private static void ApplyTrailState(List<string> ownedTrailIds, string equippedTrailId, bool clear)
    {
        TrailInventoryService trailService = FindObjectOfType<TrailInventoryService>();
        if (trailService == null)
            return;

        if (clear)
            trailService.ClearProgress();
        else
            trailService.ImportState(ownedTrailIds, equippedTrailId);
    }

    private static List<BrainrotSlotSave> BuildSlotSaves(bool playerOwnedOnly)
    {
        var list = new List<BrainrotSlotSave>(BrainrotSlotRegistry.All.Count);

        foreach (var slot in BrainrotSlotRegistry.All)
        {
            if (slot == null) continue;
            if (playerOwnedOnly && !slot.IsPlayerOwned) continue;
            if (string.IsNullOrWhiteSpace(slot.SlotId)) continue;
            if (slot.Current == null) continue;

            list.Add(new BrainrotSlotSave
            {
                slotId = slot.SlotId,
                definitionId = slot.Current.definitionId,
                modId = slot.Current.modId,
                level = slot.Current.level,
                storedMoney = slot.Current.storedMoney
            });
        }

        return list;
    }

    private static void ApplySlots(List<BrainrotSlotSave> saves, bool playerOwnedOnly)
    {
        var slotsById = new Dictionary<string, BrainrotSlot>();
        foreach (var slot in BrainrotSlotRegistry.All)
        {
            if (slot == null) continue;
            if (playerOwnedOnly && !slot.IsPlayerOwned) continue;
            if (string.IsNullOrWhiteSpace(slot.SlotId)) continue;

            if (slotsById.ContainsKey(slot.SlotId))
            {
                Debug.LogWarning($"Duplicate SlotId detected among loaded slots: '{slot.SlotId}'.", slot);
                continue;
            }

            slotsById.Add(slot.SlotId, slot);
        }

        // clear all target slots first
        foreach (var slot in slotsById.Values)
            slot.Clear();

        if (saves == null) return;

        foreach (var s in saves)
        {
            if (s == null || string.IsNullOrWhiteSpace(s.slotId)) continue;
            if (!slotsById.TryGetValue(s.slotId, out var slot)) continue;
            if (string.IsNullOrWhiteSpace(s.definitionId)) continue;

            slot.ApplySavedInstance(s.definitionId, s.modId, s.level, s.storedMoney);
        }
    }
}
