using System;
using UnityEngine;

public class RebirthManager : MonoBehaviour
{
    public static RebirthManager I { get; private set; }

    [Header("Links")]
    [SerializeField] private PlayerStats playerStats;

    [Header("Balance")]
    [SerializeField, Min(0f)] private float multiplierPerRebirth = 0.2f;
    [SerializeField, Min(1)] private int maxRebirths = 20;
    [SerializeField, Min(0)] private int requiredSpeedBase = 20;
    [SerializeField, Min(0)] private int requiredSpeedStep = 5;
    [SerializeField, Min(0)] private int speedResetLevel = 1;
    [SerializeField, Min(0)] private int jumpResetLevel = 0;

    [Header("State")]
    [SerializeField, Min(0)] private int rebirthCount;

    public event Action OnChanged;

    public int RebirthCount => Mathf.Clamp(rebirthCount, 0, MaxRebirths);
    public int MaxRebirths => Mathf.Max(1, maxRebirths);
    public int NextRebirthCount => Mathf.Min(RebirthCount + 1, MaxRebirths);
    public bool IsMaxed => RebirthCount >= MaxRebirths;
    public float MultiplierPerRebirth => Mathf.Max(0f, multiplierPerRebirth);
    public double CurrentMoneyMultiplier => 1d + RebirthCount * MultiplierPerRebirth;
    public double NextMoneyMultiplier => 1d + NextRebirthCount * MultiplierPerRebirth;
    public int RequiredSpeedBase => Mathf.Max(0, requiredSpeedBase);
    public int RequiredSpeedStep => Mathf.Max(0, requiredSpeedStep);
    public int RequiredSpeedLevel => GetRequiredSpeedForNextRebirth();
    public int SpeedResetLevel => Mathf.Max(0, speedResetLevel);
    public int JumpResetLevel => Mathf.Max(0, jumpResetLevel);
    public int CurrentSpeedLevel => playerStats != null ? playerStats.SpeedLevel : 0;
    public bool CanRebirth => !IsMaxed && CurrentSpeedLevel >= RequiredSpeedLevel;

    private void Awake()
    {
        if (I != null && I != this)
        {
            Debug.LogWarning("Multiple RebirthManager instances found. Keeping the latest enabled one.");
        }

        I = this;

        if (playerStats == null)
            playerStats = FindObjectOfType<PlayerStats>();
    }

    private void OnEnable()
    {
        if (playerStats != null)
            playerStats.OnChanged += OnPlayerStatsChanged;
    }

    private void OnDisable()
    {
        if (playerStats != null)
            playerStats.OnChanged -= OnPlayerStatsChanged;
    }

    private void OnDestroy()
    {
        if (I == this)
            I = null;
    }

    public bool TryRebirth(bool keepSpeed)
    {
        if (!CanRebirth)
            return false;

        rebirthCount = Mathf.Clamp(rebirthCount + 1, 0, MaxRebirths);

        if (!keepSpeed && playerStats != null)
        {
            playerStats.SetSpeedLevel(SpeedResetLevel);
            playerStats.SetJumpLevel(JumpResetLevel);
        }

        OnChanged?.Invoke();
        return true;
    }

    public void SetRebirthCount(int count)
    {
        int clamped = Mathf.Clamp(count, 0, MaxRebirths);
        if (rebirthCount == clamped)
            return;

        rebirthCount = clamped;
        OnChanged?.Invoke();
    }

    public long ApplyMoneyMultiplier(long baseAmount)
    {
        if (baseAmount <= 0)
            return 0;

        double scaled = baseAmount * CurrentMoneyMultiplier;
        if (scaled <= 0d)
            return 0;

        return (long)Math.Floor(scaled);
    }

    public float GetRequirementProgress01()
    {
        int required = RequiredSpeedLevel;
        if (required <= 0 || IsMaxed)
            return 1f;

        return Mathf.Clamp01((float)CurrentSpeedLevel / required);
    }

    public int GetRequiredSpeedForNextRebirth()
    {
        if (IsMaxed)
            return 0;

        return RequiredSpeedBase + (RebirthCount * RequiredSpeedStep);
    }

    private void OnPlayerStatsChanged()
    {
        OnChanged?.Invoke();
    }
}
