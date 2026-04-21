using System;
using UnityEngine;
using PlayerPrefs = RedefineYG.PlayerPrefs;

public class PlayerEntitlements : MonoBehaviour
{
    public static PlayerEntitlements Instance { get; private set; }

    private const string VipPermanentKey = "EscapeWave_VIP_Permanent_v1";
    // Legacy key left for cleanup only. Timed VIP is session-only and is not persisted.
    private const string VipUntilUnixKey = "EscapeWave_VIP_UntilUnix_v1";

    [Header("State")]
    [SerializeField] private bool isVip;
    [SerializeField] private bool vipPermanent;
    [SerializeField] private long vipUntilUnixSeconds;

    [Header("Other Entitlements")]
    public bool hasPremiumBeastUnlocked;

    public bool IsVip => isVip;
    public bool IsVipPermanent => vipPermanent;
    public long VipUntilUnixSeconds => vipUntilUnixSeconds;

    public event Action<bool> VipChanged;
    private Coroutine _vipExpiryRoutine;

    private void Awake()
    {
        if (Instance == null || Instance == this)
            Instance = this;

        LoadVipState();
    }

    private void OnEnable()
    {
        RefreshVipFromTime(notify: false);
        RescheduleVipExpiryTimer();
    }

    private void OnDisable()
    {
        StopVipExpiryTimer();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    [ContextMenu("Grant VIP For 2 Minutes")]
    public void GrantVipForTwoMinutes()
    {
        GrantVipForSeconds(120);
    }

    public void GrantVipForMinutes(float minutes)
    {
        int seconds = Mathf.Max(0, Mathf.RoundToInt(minutes * 60f));
        GrantVipForSeconds(seconds);
    }

    public void GrantVipForSeconds(int seconds)
    {
        if (seconds <= 0)
            return;

        if (!vipPermanent)
        {
            long now = GetNowUnix();
            long start = Math.Max(now, vipUntilUnixSeconds);
            vipUntilUnixSeconds = start + seconds;
        }

        RefreshVipFromTime(notify: true);
        RescheduleVipExpiryTimer();
        // Timed VIP is intentionally not persisted.
    }

    [ContextMenu("Grant VIP Forever")]
    public void GrantVipForever()
    {
        bool wasVip = isVip;
        bool wasPermanent = vipPermanent;

        vipPermanent = true;
        vipUntilUnixSeconds = 0;
        RefreshVipFromTime(notify: true);
        RescheduleVipExpiryTimer();
        SaveVipState();

        // If player already had timed VIP, IsVip may remain true and default notify path won't fire.
        if (wasVip == isVip && wasPermanent != vipPermanent)
            VipChanged?.Invoke(isVip);
    }

    [ContextMenu("Revoke VIP")]
    public void RevokeVip()
    {
        vipPermanent = false;
        vipUntilUnixSeconds = 0;
        RefreshVipFromTime(notify: true);
        RescheduleVipExpiryTimer();
        SaveVipState();
    }

    [ContextMenu("Clear Permanent VIP")]
    public void ClearPermanentVip()
    {
        bool wasVip = isVip;
        bool wasPermanent = vipPermanent;

        vipPermanent = false;

        PlayerPrefs.DeleteKey(VipPermanentKey);
        PlayerPrefs.DeleteKey(VipUntilUnixKey);
        PlayerPrefs.Save();

        RefreshVipFromTime(notify: true);
        RescheduleVipExpiryTimer();

        if (wasVip == isVip && wasPermanent != vipPermanent)
            VipChanged?.Invoke(isVip);
    }

    [ContextMenu("Clear Saved VIP")]
    public void ClearSavedVip()
    {
        ClearPermanentVip();
    }

    public long GetRemainingVipSeconds()
    {
        if (vipPermanent)
            return long.MaxValue;

        return Math.Max(0, vipUntilUnixSeconds - GetNowUnix());
    }

    private void LoadVipState()
    {
        vipPermanent = PlayerPrefs.GetInt(VipPermanentKey, 0) != 0;
        vipUntilUnixSeconds = 0;

        RefreshVipFromTime(notify: false);
    }

    private void SaveVipState()
    {
        PlayerPrefs.SetInt(VipPermanentKey, vipPermanent ? 1 : 0);
        // Timed VIP is not saved between sessions.
        PlayerPrefs.DeleteKey(VipUntilUnixKey);
        PlayerPrefs.Save();
    }

    private void RefreshVipFromTime(bool notify)
    {
        bool wasVip = isVip;
        bool newVip = vipPermanent || !IsVipExpired();
        isVip = newVip;

        if (wasVip != isVip && notify)
            VipChanged?.Invoke(isVip);
    }

    private void RescheduleVipExpiryTimer()
    {
        StopVipExpiryTimer();

        if (vipPermanent)
            return;
        if (!isVip)
            return;

        long now = GetNowUnix();
        long secondsLeft = Math.Max(0, vipUntilUnixSeconds - now);
        if (secondsLeft <= 0)
        {
            HandleVipExpired();
            return;
        }

        _vipExpiryRoutine = StartCoroutine(VipExpiryCountdown(secondsLeft));
    }

    private System.Collections.IEnumerator VipExpiryCountdown(long secondsLeft)
    {
        yield return new WaitForSecondsRealtime(secondsLeft);
        HandleVipExpired();
    }

    private void HandleVipExpired()
    {
        if (vipPermanent)
            return;

        if (!IsVipExpired())
        {
            RescheduleVipExpiryTimer();
            return;
        }

        RefreshVipFromTime(notify: true);
    }

    private void StopVipExpiryTimer()
    {
        if (_vipExpiryRoutine == null)
            return;

        StopCoroutine(_vipExpiryRoutine);
        _vipExpiryRoutine = null;
    }

    private bool IsVipExpired()
    {
        return vipUntilUnixSeconds <= GetNowUnix();
    }

    private static long GetNowUnix()
    {
        return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }
}
