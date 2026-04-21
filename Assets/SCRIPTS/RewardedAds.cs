using System;
using System.Collections;
using UnityEngine;
using YG;
using YG.Utils.LB;
using PlayerPrefs = RedefineYG.PlayerPrefs;

public class RewardedAds : MonoBehaviour
{
    private const string Vip2MinRewardId = "VIP2MIN";
    private const string SkipReberthRewardId = "SkipReberth";
    private const string PetGemsRewardId = "PET_GEMS_5";
    private const string NoInterstitialAfterGemsPurchaseKey = "EscapeWave_NoInterstitialAfterGemsPurchase_v1";

    [Header("VIP")]
    [SerializeField] private PlayerEntitlements entitlements;
    [SerializeField] private string vipAlwaysPurchaseId = "1";
    [SerializeField] private long vipPurchaseGemsRewardAmount = 50;
    [SerializeField] private RebirthUI reberth;
    [SerializeField] private GameObject timerBeforeAds;

    [Header("Purchases")]
    [SerializeField] private GameSaveManager gameSaveManager;
    [SerializeField] private string gemsPurchasePrefix = "gems_";
    [SerializeField] private string gemsPurchaseReason = "Diamond Purchase";

    [Header("Rewarded Gems")]
    [SerializeField] private string petGemsRewardId = PetGemsRewardId;
    [SerializeField] private string gemsCurrencyId = EconomyCurrencyIds.Gems;
    [SerializeField] private long rewardedPetGemsAmount = 3;

    [Header("Leaderboards")]
    [SerializeField] private float updateIntervalSeconds = 5f;
    [SerializeField] private float minDelayBetweenSetCallsSeconds = 1.1f;
    [SerializeField] private float refreshViewsIntervalSeconds = 20f;
    [SerializeField] private string moneyLeaderboardName = "money";
    [SerializeField] private string playTimeLeaderboardName = "playTime";
    [SerializeField] private string moneyCurrencyId = "money";
    [SerializeField] private LeaderboardYG[] leaderboardViews;

    private Coroutine _loop;
    private Coroutine _pendingPurchasesStartupRoutine;
    private double _totalPlayTimeSeconds;
    private int _moneyBestScore;
    private float _nextViewRefreshTime;
    private bool _interstitialDisabledByGemsPurchase;
    private bool _pendingPurchasesConsumeRequested;

    public static event Action<long> GemsPurchaseGranted;

    public double TotalPlayTimeSeconds => _totalPlayTimeSeconds;
    public long PetGemsRewardAmount => Math.Max(0L, rewardedPetGemsAmount);

    private void Awake()
    {
        if (entitlements == null)
            entitlements = FindObjectOfType<PlayerEntitlements>();

        LoadInterstitialState();
        ResolveTimerBeforeAds();
    }

    private void OnEnable()
    {
        YG2.onRewardAdv += OnReward;
        YG2.onGetPayments += OnGetPayments;
        YG2.onPurchaseSuccess += OnPurchaseSuccess;
        YG2.onGetLeaderboard += OnGetLeaderboard;

        if (entitlements != null)
            entitlements.VipChanged += OnVipChanged;

        RequestMoneyLeaderboardSnapshot();
        TryProcessPendingPurchasesOnce();
        _nextViewRefreshTime = 0f;
        ApplyVipAdState();

        if (_pendingPurchasesStartupRoutine == null)
            _pendingPurchasesStartupRoutine = StartCoroutine(ProcessPendingPurchasesAfterStartupRoutine());

        if (_loop == null)
            _loop = StartCoroutine(LeaderboardsLoop());
    }

    private void OnDisable()
    {
        YG2.onRewardAdv -= OnReward;
        YG2.onGetPayments -= OnGetPayments;
        YG2.onPurchaseSuccess -= OnPurchaseSuccess;
        YG2.onGetLeaderboard -= OnGetLeaderboard;

        if (entitlements != null)
            entitlements.VipChanged -= OnVipChanged;

        if (_loop != null)
        {
            StopCoroutine(_loop);
            _loop = null;
        }

        if (_pendingPurchasesStartupRoutine != null)
        {
            StopCoroutine(_pendingPurchasesStartupRoutine);
            _pendingPurchasesStartupRoutine = null;
        }
    }

    private void Update()
    {
        _totalPlayTimeSeconds += Time.unscaledDeltaTime;
    }

    public void SetPersistedPlayTimeSeconds(double seconds)
    {
        _totalPlayTimeSeconds = Math.Max(0d, seconds);
    }

    public void ShowRewarded(string rewardId)
    {
        if (string.IsNullOrWhiteSpace(rewardId))
            return;

        YG2.RewardedAdvShow(rewardId.Trim());
    }

    public void ShowVip2MinRewarded()
    {
        YG2.RewardedAdvShow(Vip2MinRewardId);
    }

    public void ShowSkipReberthRewarded()
    {
        YG2.RewardedAdvShow(SkipReberthRewardId);
    }

    public void ShowPetGemsRewarded()
    {
        ShowRewarded(petGemsRewardId);
    }

    private IEnumerator LeaderboardsLoop()
    {
        var wait = new WaitForSecondsRealtime(Mathf.Max(1f, updateIntervalSeconds));
        while (true)
        {
            yield return UpdateLeaderboardsOnceRoutine();
            yield return wait;
        }
    }

    private IEnumerator UpdateLeaderboardsOnceRoutine()
    {
        // 1) Money: set only when current money is higher than known best.
        int moneyNow = GetCurrentMoney();
        bool moneySubmitted = false;
        if (moneyNow > 0 && moneyNow > _moneyBestScore)
        {
            YG2.SetLeaderboard(moneyLeaderboardName, moneyNow);
            _moneyBestScore = moneyNow;
            moneySubmitted = true;
        }

        if (moneySubmitted)
            yield return new WaitForSecondsRealtime(Mathf.Max(1f, minDelayBetweenSetCallsSeconds));

        // 2) Play time: set every tick (but skip 0 to avoid SDK error).
        float playTimeSeconds = (float)_totalPlayTimeSeconds;
        if (playTimeSeconds > 0f)
            YG2.SetLBTimeConvert(playTimeLeaderboardName, playTimeSeconds);

        // 3) Update LB views in scene with separate throttle.
        if (leaderboardViews != null && Time.unscaledTime >= _nextViewRefreshTime)
        {
            _nextViewRefreshTime = Time.unscaledTime + Mathf.Max(5f, refreshViewsIntervalSeconds);
            for (int i = 0; i < leaderboardViews.Length; i++)
            {
                LeaderboardYG view = leaderboardViews[i];
                if (view != null)
                    view.UpdateLB();
            }
        }
    }

    private void RequestMoneyLeaderboardSnapshot()
    {
        if (string.IsNullOrWhiteSpace(moneyLeaderboardName))
            return;

        YG2.GetLeaderboard(moneyLeaderboardName);
    }

    private void OnGetLeaderboard(LBData data)
    {
        if (data == null)
            return;
        if (!string.Equals(data.technoName, moneyLeaderboardName, StringComparison.Ordinal))
            return;

        if (data.currentPlayer != null)
        {
            if (data.currentPlayer.score > _moneyBestScore)
                _moneyBestScore = data.currentPlayer.score;
            return;
        }

        if (data.players == null || string.IsNullOrWhiteSpace(YG2.player.id))
            return;

        for (int i = 0; i < data.players.Length; i++)
        {
            LBPlayerData p = data.players[i];
            if (p == null)
                continue;
            if (!string.Equals(p.uniqueID, YG2.player.id, StringComparison.Ordinal))
                continue;

            if (p.score > _moneyBestScore)
                _moneyBestScore = p.score;
            break;
        }
    }

    private void OnReward(string id)
    {
        if (id == Vip2MinRewardId)
        {
            entitlements.GrantVipForTwoMinutes();
            return;
        }

        if (id == SkipReberthRewardId)
        {
            reberth.OnSkipRebirthClicked();
            return;
        }

        if (id == petGemsRewardId)
        {
            GrantPetGemsReward();
        }
    }

    private void OnPurchaseSuccess(string purchaseId)
    {
        TryGrantPurchaseReward(purchaseId, playEffect: true);
    }

    private void OnGetPayments()
    {
        TryProcessPendingPurchasesOnce();
    }

    private void OnVipChanged(bool _)
    {
        ApplyVipAdState();
    }

    public void DisableInterstitialAdsAfterGemsPurchase()
    {
        if (_interstitialDisabledByGemsPurchase)
            return;

        _interstitialDisabledByGemsPurchase = true;
        SaveInterstitialState();
        ApplyVipAdState();
    }

    [ContextMenu("Clear Gem Purchase Interstitial Disable")]
    public void ClearInterstitialDisableFromGemsPurchase()
    {
        if (!_interstitialDisabledByGemsPurchase)
            return;

        _interstitialDisabledByGemsPurchase = false;
        SaveInterstitialState();
        ApplyVipAdState();
    }

    private void ApplyVipAdState()
    {
        ResolveTimerBeforeAds();

        bool isVip = entitlements != null && entitlements.IsVipPermanent;
        bool disableInterstitialAds = isVip || _interstitialDisabledByGemsPurchase;

        if (timerBeforeAds != null && timerBeforeAds.activeSelf == disableInterstitialAds)
            timerBeforeAds.SetActive(!disableInterstitialAds);

        YG2.StickyAdActivity(!isVip);
    }

    private void ResolveTimerBeforeAds()
    {
        if (timerBeforeAds != null)
            return;

        GameObject found = GameObject.Find("Timer Before Ads");
        if (found != null)
            timerBeforeAds = found;
    }

    private bool TryGrantPurchaseReward(string purchaseId, bool playEffect)
    {
        if (TryGrantVipPurchaseReward(purchaseId, playEffect))
            return true;

        if (TryGrantGemsPurchaseReward(purchaseId, playEffect))
            return true;

        return false;
    }

    private bool TryGrantVipPurchaseReward(string purchaseId, bool playEffect)
    {
        if (!string.Equals(purchaseId, vipAlwaysPurchaseId, StringComparison.Ordinal))
            return false;

        if (entitlements == null)
            entitlements = FindObjectOfType<PlayerEntitlements>();

        if (entitlements == null)
        {
            Debug.LogWarning($"[RewardedAds] PlayerEntitlements not found for purchase '{purchaseId}'.", this);
            return false;
        }

        if (!entitlements.IsVipPermanent)
            entitlements.GrantVipForever();

        GrantVipPurchaseGemsReward();
        SaveGrantedPurchase();

        if (playEffect)
            UiGameplayAudioService.PlayVipPurchase();

        return true;
    }

    private bool TryGrantGemsPurchaseReward(string purchaseId, bool playEffect)
    {
        if (!TryGetGemsPurchaseRewardAmount(purchaseId, out long rewardAmount))
            return false;

        if (EconomyBootstrap.I == null)
        {
            Debug.LogWarning($"[RewardedAds] EconomyBootstrap is not ready for purchase '{purchaseId}'.", this);
            return false;
        }

        string reason = string.IsNullOrWhiteSpace(gemsPurchaseReason)
            ? "Diamond Purchase"
            : gemsPurchaseReason.Trim();

        EconomyBootstrap.I.Add(gemsCurrencyId, rewardAmount, reason);
        SaveGrantedPurchase();
        DisableInterstitialAdsAfterGemsPurchase();

        if (playEffect)
            GemsPurchaseGranted?.Invoke(rewardAmount);

        return true;
    }

    private bool TryGetGemsPurchaseRewardAmount(string purchaseId, out long rewardAmount)
    {
        rewardAmount = 0L;

        if (string.IsNullOrWhiteSpace(purchaseId))
            return false;

        string trimmedId = purchaseId.Trim();
        if (!string.IsNullOrWhiteSpace(gemsPurchasePrefix) &&
            !trimmedId.StartsWith(gemsPurchasePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        int digitEnd = -1;
        for (int i = trimmedId.Length - 1; i >= 0; i--)
        {
            if (char.IsDigit(trimmedId[i]))
            {
                digitEnd = i;
                break;
            }
        }

        if (digitEnd < 0)
            return false;

        int digitStart = digitEnd;
        while (digitStart >= 0 && char.IsDigit(trimmedId[digitStart]))
            digitStart--;

        string amountPart = trimmedId.Substring(digitStart + 1, digitEnd - digitStart);
        return long.TryParse(amountPart, out rewardAmount) && rewardAmount > 0L;
    }

    private IEnumerator ProcessPendingPurchasesAfterStartupRoutine()
    {
        var wait = new WaitForSecondsRealtime(0.25f);
        float deadline = Time.realtimeSinceStartup + 20f;

        while (!_pendingPurchasesConsumeRequested && Time.realtimeSinceStartup < deadline)
        {
            TryProcessPendingPurchasesOnce();

            if (_pendingPurchasesConsumeRequested)
                break;

            yield return wait;
        }

        _pendingPurchasesStartupRoutine = null;
    }

    private bool CanProcessPendingPurchases()
    {
        if (gameSaveManager == null)
            gameSaveManager = FindObjectOfType<GameSaveManager>();

        if (gameSaveManager != null && !gameSaveManager.IsLoaded)
            return false;

        return EconomyBootstrap.I != null;
    }

    private void TryProcessPendingPurchasesOnce()
    {
        if (_pendingPurchasesConsumeRequested)
            return;

        if (!CanProcessPendingPurchases())
            return;

        YG.Utils.Pay.Purchase[] purchases = YG2.purchases;
        if (purchases == null || purchases.Length == 0)
            return;

        _pendingPurchasesConsumeRequested = true;

        for (int i = 0; i < purchases.Length; i++)
        {
            YG.Utils.Pay.Purchase purchase = purchases[i];
            if (purchase == null || string.IsNullOrWhiteSpace(purchase.id))
                continue;

            // In the YG payments module, "consumed == false" means that
            // there is an unprocessed purchase token for this catalog item.
            if (purchase.consumed)
                continue;

            if (!string.Equals(purchase.id, vipAlwaysPurchaseId, StringComparison.Ordinal) &&
                !TryGetGemsPurchaseRewardAmount(purchase.id, out _))
            {
                continue;
            }

            YG2.ConsumePurchaseByID(purchase.id, true);
        }
    }

    private void GrantPetGemsReward()
    {
        if (EconomyBootstrap.I == null || PetGemsRewardAmount <= 0L)
            return;

        EconomyBootstrap.I.Add(gemsCurrencyId, PetGemsRewardAmount, "Rewarded Ad Gems");
    }

    private void GrantVipPurchaseGemsReward()
    {
        long rewardAmount = Math.Max(0L, vipPurchaseGemsRewardAmount);
        if (EconomyBootstrap.I == null || rewardAmount <= 0L)
            return;

        EconomyBootstrap.I.Add(gemsCurrencyId, rewardAmount, "VIP Purchase Gems");
    }

    private void SaveGrantedPurchase()
    {
        if (gameSaveManager == null)
            gameSaveManager = FindObjectOfType<GameSaveManager>();

        if (gameSaveManager != null)
            gameSaveManager.Save();
    }

    private void LoadInterstitialState()
    {
        _interstitialDisabledByGemsPurchase = PlayerPrefs.GetInt(NoInterstitialAfterGemsPurchaseKey, 0) != 0;
    }

    private void SaveInterstitialState()
    {
        PlayerPrefs.SetInt(NoInterstitialAfterGemsPurchaseKey, _interstitialDisabledByGemsPurchase ? 1 : 0);
        PlayerPrefs.Save();
    }

    private int GetCurrentMoney()
    {
        long value = EconomyBootstrap.I != null ? EconomyBootstrap.I.Get(moneyCurrencyId) : 0L;
        if (value <= 0L) return 0;
        if (value >= int.MaxValue) return int.MaxValue;
        return (int)value;
    }
}
