using System;
using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    [Header("Speed")]
    [SerializeField] private int speedLevel = 0;
    [SerializeField] private float speedBonusPerLevel = 1f;

    [Header("Jump")]
    [SerializeField] private int jumpLevel = 0;
    [SerializeField] private float jumpBonusPerLevel = 1f;

    [Header("Carry")]
    [SerializeField] private int carryLevel = 0; // upgrade level: 0..4
    [SerializeField] private int minCarrySlots = 1;
    [SerializeField] private int maxCarrySlots = 5;

    public event Action OnChanged;

    public int SpeedLevel => speedLevel;
    public float SpeedBonusPerLevel => speedBonusPerLevel;
    public float SpeedBonus => speedLevel * speedBonusPerLevel;
    public float GetSpeedBonusForLevel(int level) => Mathf.Max(0, level) * speedBonusPerLevel;
    public int JumpLevel => jumpLevel;
    public float JumpBonusPerLevel => jumpBonusPerLevel;
    public float JumpBonus => jumpLevel * jumpBonusPerLevel;
    public float GetJumpBonusForLevel(int level) => Mathf.Max(0, level) * jumpBonusPerLevel;
    public int CarryLevel => Mathf.Max(0, carryLevel);
    public int CarrySlots => Mathf.Clamp(CarryLevel + 1, Mathf.Max(1, minCarrySlots), Mathf.Max(minCarrySlots, maxCarrySlots));

    public void SetSpeedLevel(int level)
    {
        speedLevel = Mathf.Max(0, level);
        OnChanged?.Invoke();
    }

    public void IncreaseSpeedLevel(int delta)
    {
        if (delta == 0) return;
        speedLevel = Mathf.Max(0, speedLevel + delta);
        OnChanged?.Invoke();
    }

    public void SetSpeedBonusPerLevel(float value)
    {
        speedBonusPerLevel = Mathf.Max(0f, value);
        OnChanged?.Invoke();
    }

    public void SetJumpLevel(int level)
    {
        jumpLevel = Mathf.Max(0, level);
        OnChanged?.Invoke();
    }

    public void IncreaseJumpLevel(int delta)
    {
        if (delta == 0) return;
        jumpLevel = Mathf.Max(0, jumpLevel + delta);
        OnChanged?.Invoke();
    }

    public void SetJumpBonusPerLevel(float value)
    {
        jumpBonusPerLevel = Mathf.Max(0f, value);
        OnChanged?.Invoke();
    }

    public void SetCarryLevel(int level)
    {
        carryLevel = Mathf.Max(0, level);
        OnChanged?.Invoke();
    }

    public void IncreaseCarryLevel(int delta)
    {
        if (delta == 0) return;
        carryLevel = Mathf.Max(0, carryLevel + delta);
        OnChanged?.Invoke();
    }
}
