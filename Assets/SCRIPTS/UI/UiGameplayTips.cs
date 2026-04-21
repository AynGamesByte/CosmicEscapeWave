using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UiGameplayTips : MonoBehaviour
{
    private static readonly string[] DefaultTipKeys =
    {
        "ui.tip.buy_any_gem_pack_disables_timed_ads",
        "ui.tip.place_new_brainrots_to_unlock_index",
        "ui.tip.collect_full_rarity_in_index_for_gems",
        "ui.tip.some_pets_reduce_collect_time",
        "ui.tip.some_pets_increase_profit",
        "ui.tip.some_pets_increase_pickup_radius",
        "ui.tip.some_pets_grant_one_wave_shield",
        "ui.tip.some_pets_increase_base_speed",
        "ui.tip.merge_three_same_pets_same_level",
        "ui.tip.rebirth_increases_profit_but_resets_speed",
        "ui.tip.rewarded_rebirth_without_speed_loss",
        "ui.tip.vip_unlocks_safe_zones",
        "ui.tip.vip_disables_timed_ads",
        "ui.tip.vip_gives_x2_profit",
        "ui.tip.check_multiplier_window",
        "ui.tip.buy_vip_get_50_gems",
        "ui.tip.rewarded_ads_pet_shop_give_5_gems",
        "ui.tip.extra_pet_slots_cost_gems",
        "ui.tip.selling_brainrot_keeps_index_unlock",
        "ui.tip.place_once_to_unlock_index",
        "ui.tip.merge_requires_same_pet_and_level",
        "ui.tip.upgrade_carry_if_no_space",
        "ui.tip.pet_shield_blocks_one_wave",
        "ui.tip.final_profit_from_pets_vip_rebirth",
        "ui.tip.base_upgrade_unlocks_brainrot_slots",
        "ui.tip.higher_brainrot_level_more_profit",
        "ui.tip.some_modified_brainrots_give_more_profit",
        "ui.tip.gems_spent_on_pets_and_slots",
        "ui.tip.one_new_pet_can_boost_income",
        "ui.tip.higher_rarity_higher_collection_reward",
        "ui.tip.index_shows_missing_brainrots",
        "ui.tip.multiplier_window_shows_total_bonus"
    };

    [Header("Timing")]
    [SerializeField] private float initialDelaySeconds = 45f;
    [SerializeField] private Vector2 intervalRangeSeconds = new Vector2(70f, 110f);
    [SerializeField] private float toastLifetimeSeconds = 6.5f;
    [SerializeField] private float hubCheckIntervalSeconds = 1f;
    [SerializeField] private bool useUnscaledTime = true;

    [Header("Behavior")]
    [SerializeField] private bool startOnEnable = true;
    [SerializeField] private bool showOnlyInHub = true;
    [SerializeField] private bool reshuffleAfterCycle = true;
    [SerializeField] private List<string> tipKeys = new();

    private readonly List<string> _queue = new(32);
    private Coroutine _routine;
    private int _nextTipIndex;
    private BrainrotCarrier _carrier;
    private PlayerRespawn _playerRespawn;

    private void OnEnable()
    {
        if (startOnEnable)
            StartTips();
    }

    private void OnDisable()
    {
        StopTips();
    }

    [ContextMenu("Start Tips")]
    public void StartTips()
    {
        if (_routine != null)
            return;

        _routine = StartCoroutine(TipsRoutine());
    }

    [ContextMenu("Stop Tips")]
    public void StopTips()
    {
        if (_routine == null)
            return;

        StopCoroutine(_routine);
        _routine = null;
    }

    [ContextMenu("Show Next Tip")]
    public void ShowNextTipNow()
    {
        string tipKey = GetNextTipKey();
        if (string.IsNullOrWhiteSpace(tipKey))
            return;

        UiToastStack.ShowLocalized(tipKey, tipKey, toastLifetimeSeconds);
    }

    [ContextMenu("Refill Default Tips")]
    public void RefillDefaultTips()
    {
        tipKeys.Clear();
        tipKeys.AddRange(DefaultTipKeys);
    }

    private IEnumerator TipsRoutine()
    {
        if (initialDelaySeconds > 0f)
            yield return CreateWait(initialDelaySeconds);

        while (enabled && gameObject.activeInHierarchy)
        {
            while (enabled && gameObject.activeInHierarchy && !CanShowTipsNow())
                yield return CreateWait(hubCheckIntervalSeconds);

            if (!enabled || !gameObject.activeInHierarchy)
                break;

            ShowNextTipNow();

            float intervalSeconds = GetNextIntervalSeconds();
            if (intervalSeconds <= 0f)
                yield return null;
            else
                yield return CreateWait(intervalSeconds);
        }

        _routine = null;
    }

    private object CreateWait(float seconds)
    {
        float safeSeconds = Mathf.Max(0.05f, seconds);
        return useUnscaledTime
            ? new WaitForSecondsRealtime(safeSeconds)
            : new WaitForSeconds(safeSeconds);
    }

    private float GetNextIntervalSeconds()
    {
        float min = Mathf.Max(0.05f, Mathf.Min(intervalRangeSeconds.x, intervalRangeSeconds.y));
        float max = Mathf.Max(min, Mathf.Max(intervalRangeSeconds.x, intervalRangeSeconds.y));
        return Random.Range(min, max);
    }

    private string GetNextTipKey()
    {
        EnsureQueue();
        if (_queue.Count == 0)
            return null;

        if (_nextTipIndex >= _queue.Count)
        {
            if (!reshuffleAfterCycle)
                _nextTipIndex = 0;
            else
                RebuildQueue();
        }

        if (_queue.Count == 0)
            return null;

        int safeIndex = Mathf.Clamp(_nextTipIndex, 0, _queue.Count - 1);
        string tipKey = _queue[safeIndex];
        _nextTipIndex = safeIndex + 1;
        return tipKey;
    }

    private void EnsureQueue()
    {
        if (_queue.Count > 0)
            return;

        RebuildQueue();
    }

    private void RebuildQueue()
    {
        _queue.Clear();

        List<string> source = tipKeys != null && tipKeys.Count > 0
            ? tipKeys
            : new List<string>(DefaultTipKeys);

        HashSet<string> seen = new HashSet<string>();
        for (int i = 0; i < source.Count; i++)
        {
            string key = source[i];
            if (string.IsNullOrWhiteSpace(key))
                continue;

            key = key.Trim();
            if (!seen.Add(key))
                continue;

            _queue.Add(key);
        }

        ShuffleQueue();
        _nextTipIndex = 0;
    }

    private void ShuffleQueue()
    {
        for (int i = _queue.Count - 1; i > 0; i--)
        {
            int swapIndex = Random.Range(0, i + 1);
            string temp = _queue[i];
            _queue[i] = _queue[swapIndex];
            _queue[swapIndex] = temp;
        }
    }

    private bool CanShowTipsNow()
    {
        if (!showOnlyInHub)
            return true;

        if (TryGetPlayerRespawn(out PlayerRespawn playerRespawn))
            return playerRespawn.InHub;

        if (TryGetBrainrotCarrier(out BrainrotCarrier carrier))
            return carrier.InHub;

        return false;
    }

    private bool TryGetPlayerRespawn(out PlayerRespawn playerRespawn)
    {
        if (_playerRespawn != null && _playerRespawn.gameObject.scene.IsValid())
        {
            playerRespawn = _playerRespawn;
            return true;
        }

        PlayerRespawn[] all = Resources.FindObjectsOfTypeAll<PlayerRespawn>();
        for (int i = 0; i < all.Length; i++)
        {
            PlayerRespawn candidate = all[i];
            if (candidate == null || !candidate.gameObject.scene.IsValid())
                continue;

            _playerRespawn = candidate;
            playerRespawn = candidate;
            return true;
        }

        playerRespawn = null;
        return false;
    }

    private bool TryGetBrainrotCarrier(out BrainrotCarrier carrier)
    {
        if (_carrier != null && _carrier.gameObject.scene.IsValid())
        {
            carrier = _carrier;
            return true;
        }

        BrainrotCarrier[] all = Resources.FindObjectsOfTypeAll<BrainrotCarrier>();
        for (int i = 0; i < all.Length; i++)
        {
            BrainrotCarrier candidate = all[i];
            if (candidate == null || !candidate.gameObject.scene.IsValid())
                continue;

            _carrier = candidate;
            carrier = candidate;
            return true;
        }

        carrier = null;
        return false;
    }
}
