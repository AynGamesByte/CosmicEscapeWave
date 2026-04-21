using System;
using System.Collections.Generic;
using UnityEngine;

public class BaseUpgrade : MonoBehaviour
{
    [Serializable]
    public class Level
    {
        [Tooltip("Root object of this floor.")]
        public GameObject root;

        [Tooltip("Placeholder/blocker that hides stairs to this floor. Disabled when floor is unlocked.")]
        public GameObject entryBlocker;

        [Tooltip("Slots on this floor that unlock one by one. First upgrade for floor unlocks first slot.")]
        public List<GameObject> slotRoots = new List<GameObject>();

        public int StepCount
        {
            get
            {
                return Mathf.Max(1, slotRoots != null ? slotRoots.Count : 0);
            }
        }
    }

    [SerializeField] private List<Level> levels = new List<Level>();
    [SerializeField] private int currentLevel = 0; // number of purchased base-upgrade steps

    public event Action OnChanged;

    public int CurrentLevel => currentLevel;
    public int MaxLevel => GetTotalStepCount();
    public bool IsMaxed => currentLevel >= MaxLevel;

    private void Awake()
    {
        ApplyState();
    }

    public void SetLevel(int level)
    {
        currentLevel = Mathf.Clamp(level, 0, MaxLevel);
        ApplyState();
        OnChanged?.Invoke();
    }

    public void Upgrade()
    {
        if (IsMaxed) return;
        SetLevel(currentLevel + 1);
    }

    private void ApplyState()
    {
        int remaining = Mathf.Clamp(currentLevel, 0, MaxLevel);

        // Reset all progression-controlled objects to locked state.
        for (int i = 0; i < levels.Count; i++)
        {
            var level = levels[i];
            if (level == null) continue;

            if (level.root != null)
                level.root.SetActive(false);

            if (level.entryBlocker != null)
                level.entryBlocker.SetActive(true);

            if (level.slotRoots != null)
            {
                for (int s = 0; s < level.slotRoots.Count; s++)
                {
                    var slot = level.slotRoots[s];
                    if (slot != null)
                        slot.SetActive(false);
                }
            }
        }

        // Apply purchased steps floor by floor.
        for (int i = 0; i < levels.Count; i++)
        {
            if (remaining <= 0) break;

            var level = levels[i];
            if (level == null) continue;

            int spentOnLevel = Mathf.Min(level.StepCount, remaining);
            remaining -= spentOnLevel;
            if (spentOnLevel <= 0) continue;

            if (level.root != null)
                level.root.SetActive(true);

            if (level.entryBlocker != null)
                level.entryBlocker.SetActive(false);

            if (level.slotRoots != null && level.slotRoots.Count > 0)
            {
                int unlockedSlots = Mathf.Min(level.slotRoots.Count, spentOnLevel);
                for (int s = 0; s < unlockedSlots; s++)
                {
                    var slot = level.slotRoots[s];
                    if (slot != null)
                        slot.SetActive(true);
                }
            }
        }
    }

    private int GetTotalStepCount()
    {
        int total = 0;
        for (int i = 0; i < levels.Count; i++)
        {
            var level = levels[i];
            if (level == null) continue;
            total += Mathf.Max(1, level.StepCount);
        }

        return Mathf.Max(0, total);
    }
}
