using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class BotBaseRandomizer : MonoBehaviour
{
    [Serializable]
    public sealed class BotBaseEntry
    {
        [Tooltip("Base progression controller for this bot base.")]
        public BaseUpgrade baseUpgrade;

        [Tooltip("Optional explicit slots list. If empty, slots will be auto-collected from BaseUpgrade children.")]
        public BrainrotSlot[] slots;
    }

    [Header("Links")]
    [SerializeField] private BrainrotDatabase database;
    [SerializeField] private List<BotBaseEntry> bases = new List<BotBaseEntry>();

    [Header("Runtime")]
    [SerializeField] private bool randomizeOnStart = true;
    [SerializeField] private bool randomizeAfterOneFrame = true;
    [SerializeField] private bool skipPlayerOwnedBases = true;

    [Header("Base Upgrade Level")]
    [Tooltip("Minimum purchased step for each base. Keep >= 1 so every bot base has at least first unlocked slot.")]
    [SerializeField] private int minBaseLevel = 1;
    [Tooltip("If > 0, limits random level to this value (clamped by BaseUpgrade.MaxLevel).")]
    [SerializeField] private int maxBaseLevelOverride = 0;

    [Header("Slot Fill")]
    [Tooltip("Only active slots (unlocked by base level) will be populated.")]
    [SerializeField] private bool fillOnlyUnlockedSlots = true;
    [Range(0f, 1f)]
    [SerializeField] private float slotFillChance = 1f;

    [Header("Brainrot Level")]
    [SerializeField] private int minBrainrotLevel = 1;
    [SerializeField] private int maxBrainrotLevel = 25;

    [Header("Stored Money")]
    [SerializeField] private double minStoredMoney = 0d;
    [SerializeField] private double maxStoredMoney = 0d;

    [Header("Mods (Optional)")]
    [SerializeField] private bool useRandomMods;
    [SerializeField] private bool includeEmptyMod = true;

    private readonly List<BrainrotDefinition> _brainrotPool = new List<BrainrotDefinition>(256);
    private readonly List<BrainrotModDefinition> _modPool = new List<BrainrotModDefinition>(64);

    private void Start()
    {
        if (!randomizeOnStart)
            return;

        if (randomizeAfterOneFrame)
        {
            StartCoroutine(RandomizeNextFrame());
            return;
        }

        RandomizeAll();
    }

    [ContextMenu("Randomize Bot Bases")]
    public void RandomizeAll()
    {
        if (!BuildPools())
            return;

        for (int i = 0; i < bases.Count; i++)
            RandomizeSingleBase(bases[i]);
    }

    public void SetBasesFromBaseUpgrades(IReadOnlyList<BaseUpgrade> baseUpgrades)
    {
        bases.Clear();
        if (baseUpgrades == null)
            return;

        for (int i = 0; i < baseUpgrades.Count; i++)
        {
            BaseUpgrade upgrade = baseUpgrades[i];
            if (upgrade == null)
                continue;

            bases.Add(new BotBaseEntry
            {
                baseUpgrade = upgrade,
                slots = null
            });
        }
    }

    private IEnumerator RandomizeNextFrame()
    {
        yield return null;
        RandomizeAll();
    }

    private bool BuildPools()
    {
        _brainrotPool.Clear();
        _modPool.Clear();

        if (database == null)
        {
            Debug.LogWarning("[BotBaseRandomizer] Database is not assigned.", this);
            return false;
        }

        database.Warmup();

        if (database.brainrots != null)
        {
            for (int i = 0; i < database.brainrots.Count; i++)
            {
                var def = database.brainrots[i];
                if (def == null) continue;
                if (string.IsNullOrWhiteSpace(def.id)) continue;
                _brainrotPool.Add(def);
            }
        }

        if (useRandomMods && database.mods != null)
        {
            for (int i = 0; i < database.mods.Count; i++)
            {
                var mod = database.mods[i];
                if (mod == null) continue;
                if (string.IsNullOrWhiteSpace(mod.id)) continue;
                _modPool.Add(mod);
            }
        }

        if (_brainrotPool.Count <= 0)
        {
            Debug.LogWarning("[BotBaseRandomizer] Brainrot pool is empty. Check BrainrotDatabase.", this);
            return false;
        }

        return true;
    }

    private void RandomizeSingleBase(BotBaseEntry entry)
    {
        if (entry == null || entry.baseUpgrade == null)
            return;

        if (skipPlayerOwnedBases)
        {
            var ownership = entry.baseUpgrade.GetComponentInParent<BaseOwnership>();
            if (ownership != null && ownership.IsPlayerBase)
                return;
        }

        int randomBaseLevel = GetRandomBaseLevel(entry.baseUpgrade);
        entry.baseUpgrade.SetLevel(randomBaseLevel);

        var slots = ResolveSlots(entry);
        if (slots == null || slots.Length == 0)
            return;

        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if (slot == null)
                continue;

            bool isUnlocked = slot.gameObject.activeInHierarchy;
            if (fillOnlyUnlockedSlots && !isUnlocked)
            {
                slot.Clear();
                continue;
            }

            if (slotFillChance < 1f && UnityEngine.Random.value > slotFillChance)
            {
                slot.Clear();
                continue;
            }

            var def = PickRandomBrainrot();
            if (def == null)
            {
                slot.Clear();
                continue;
            }

            int level = UnityEngine.Random.Range(
                Mathf.Max(1, minBrainrotLevel),
                Mathf.Max(Mathf.Max(1, minBrainrotLevel), maxBrainrotLevel) + 1);

            double storedMoney = GetRandomStoredMoney();
            string modId = PickRandomModId();

            slot.ApplySavedInstance(def.id, modId, level, storedMoney);
        }
    }

    private int GetRandomBaseLevel(BaseUpgrade baseUpgrade)
    {
        int max = Mathf.Max(0, baseUpgrade.MaxLevel);
        if (maxBaseLevelOverride > 0)
            max = Mathf.Min(max, maxBaseLevelOverride);

        int min = Mathf.Clamp(minBaseLevel, 0, max);
        if (max < min)
            max = min;

        return UnityEngine.Random.Range(min, max + 1);
    }

    private BrainrotSlot[] ResolveSlots(BotBaseEntry entry)
    {
        if (entry.slots != null && entry.slots.Length > 0)
            return entry.slots;

        return entry.baseUpgrade.GetComponentsInChildren<BrainrotSlot>(true);
    }

    private BrainrotDefinition PickRandomBrainrot()
    {
        if (_brainrotPool.Count <= 0)
            return null;

        int index = UnityEngine.Random.Range(0, _brainrotPool.Count);
        return _brainrotPool[index];
    }

    private string PickRandomModId()
    {
        if (!useRandomMods)
            return string.Empty;

        int modCount = _modPool.Count;
        if (modCount <= 0)
            return string.Empty;

        if (includeEmptyMod)
        {
            int indexWithEmpty = UnityEngine.Random.Range(0, modCount + 1);
            if (indexWithEmpty == modCount)
                return string.Empty;
            return _modPool[indexWithEmpty].id;
        }

        int index = UnityEngine.Random.Range(0, modCount);
        return _modPool[index].id;
    }

    private double GetRandomStoredMoney()
    {
        double min = Math.Min(minStoredMoney, maxStoredMoney);
        double max = Math.Max(minStoredMoney, maxStoredMoney);
        if (Math.Abs(max - min) < 0.0000001d)
            return min;

        return min + ((max - min) * UnityEngine.Random.value);
    }
}
