using System;
using System.Collections.Generic;
using UnityEngine;
using PlayerPrefs = RedefineYG.PlayerPrefs;

public sealed class PetInventory : MonoBehaviour
{
    [Serializable]
    private struct PetSaveEntry
    {
        public string id;
        public int level;
        public int instanceId;
    }

    [Serializable]
    private sealed class PetInventorySaveData
    {
        public List<PetSaveEntry> all = new();
        public List<PetSaveEntry> equipped = new();
        public int unlockedSlots = 1;
        public int nextInstanceId = 1;
    }

    public static PetInventory Instance { get; private set; }

    [Header("Database")]
    [SerializeField] private PetDatabase petDB;

    [Header("Equip Slots / Follow Anchors")]
    [SerializeField] private Transform[] equipSlots;

    [Header("Unlock")]
    [SerializeField] private string slotUnlockCurrencyId = EconomyCurrencyIds.Gems;
    [SerializeField] private int startingUnlockedSlots = 1;
    [SerializeField] private long secondSlotPrice = 30;
    [SerializeField] private long thirdSlotPrice = 100;

    [Header("Save")]
    [SerializeField] private string saveKey = "EscapeWave_Pets_v1";

    private readonly List<PetData> allPets = new();
    private readonly List<PetData> equippedPets = new();
    private readonly List<GameObject> spawnedEquippedPets = new();
    private int spawnRequestVersion;
    private int unlockedSlots;
    private int nextInstanceId = 1;

    public IReadOnlyList<PetData> AllPets => allPets;
    public IReadOnlyList<PetData> EquippedPets => equippedPets;
    public PetDatabase Database => petDB;
    public int MaxSlots => Mathf.Clamp(unlockedSlots, 0, TotalSlots);
    public int TotalSlots => equipSlots != null ? equipSlots.Length : 0;
    public event Action Changed;
    public event Action<PetData> PetAdded;
    public event Action<PetData> PetMerged;

    public static float CurrentMoneyMultiplier => Instance != null ? Instance.GetMoneyMultiplier() : 1f;
    public static float CurrentSpeedBonus => Instance != null ? Instance.GetTotalSpeedBonus() : 0f;
    public static float CurrentPickupRadiusBonus => Instance != null ? Instance.GetTotalPickupRadiusBonus() : 0f;
    public static float CurrentPickupHoldTimeReduction => Instance != null ? Instance.GetTotalPickupHoldTimeReduction() : 0f;
    public static bool HasEquippedWaveShieldPet => Instance != null && Instance.HasWaveShieldPet();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        LoadFromSave();
        RebuildEquippedSlots();
    }

    private void OnDestroy()
    {
        ClearSpawnedEquippedPets();

        if (Instance == this)
            Instance = null;
    }

    public void AddPet(PetDefinition def)
    {
        PetData pet = CreatePetData(def, 1);
        if (pet == null)
            return;

        allPets.Add(pet);
        PetAdded?.Invoke(pet.Clone());
        NotifyStateChanged();
    }

    public int GetCopiesCount(PetDefinition def)
    {
        if (def == null)
            return 0;

        int count = 0;
        for (int i = 0; i < allPets.Count; i++)
        {
            if (allPets[i] != null && allPets[i].definition == def)
                count++;
        }

        return count;
    }

    public int GetCopiesCount(PetData pet)
    {
        if (pet == null || pet.definition == null)
            return 0;

        int count = 0;
        for (int i = 0; i < allPets.Count; i++)
        {
            if (allPets[i] != null && allPets[i].IsSameStackAs(pet))
                count++;
        }

        return count;
    }

    public int GetEquippedCount(PetData pet)
    {
        if (pet == null || pet.definition == null)
            return 0;

        int count = 0;
        for (int i = 0; i < equippedPets.Count; i++)
        {
            if (equippedPets[i] != null && equippedPets[i].IsSameStackAs(pet))
                count++;
        }

        return count;
    }

    public bool ContainsPet(PetData pet)
    {
        return FindOwnedPet(pet) != null;
    }

    public bool HasAvailableCopyToEquip(PetData pet)
    {
        return GetCopiesCount(pet) > GetEquippedCount(pet);
    }

    public bool HasEquippedCopy(PetData pet)
    {
        return GetEquippedCount(pet) > 0;
    }

    public bool HasFreeSlot()
    {
        return equippedPets.Count < MaxSlots;
    }

    public bool IsSlotUnlocked(int slotIndex)
    {
        return slotIndex >= 0 && slotIndex < MaxSlots;
    }

    public bool IsNextPurchasableSlot(int slotIndex)
    {
        return slotIndex >= 0 && slotIndex == MaxSlots && slotIndex < TotalSlots;
    }

    public long GetSlotUnlockCost(int slotIndex)
    {
        return slotIndex switch
        {
            1 => Math.Max(0L, secondSlotPrice),
            2 => Math.Max(0L, thirdSlotPrice),
            _ => 0L
        };
    }

    public long GetNextSlotUnlockCost()
    {
        return GetSlotUnlockCost(MaxSlots);
    }

    public bool CanUnlockNextSlot()
    {
        return MaxSlots < TotalSlots;
    }

    public bool CanAffordNextSlot()
    {
        if (!CanUnlockNextSlot() || EconomyBootstrap.I == null)
            return false;

        long cost = GetNextSlotUnlockCost();
        return cost <= 0L || EconomyBootstrap.I.CanAfford(slotUnlockCurrencyId, cost);
    }

    public bool TryUnlockNextSlot()
    {
        if (!CanUnlockNextSlot())
            return false;

        long cost = GetNextSlotUnlockCost();
        if (cost > 0L)
        {
            if (EconomyBootstrap.I == null)
                return false;

            if (!EconomyBootstrap.I.TrySpend(slotUnlockCurrencyId, cost, "Pet Slot Unlock"))
                return false;
        }

        unlockedSlots = Mathf.Clamp(MaxSlots + 1, 0, TotalSlots);
        NotifyStateChanged();
        return true;
    }

    public bool IsPetEquipped(PetData pet)
    {
        return GetEquippedSlotIndex(pet) >= 0;
    }

    public int GetEquippedSlotIndex(PetData pet)
    {
        if (pet == null)
            return -1;

        for (int i = 0; i < equippedPets.Count; i++)
        {
            if (equippedPets[i] != null && equippedPets[i].IsSameInstanceAs(pet))
                return i;
        }

        return -1;
    }

    public bool Equip(PetData pet)
    {
        if (pet == null || !HasFreeSlot())
            return false;

        PetData ownedPet = FindOwnedPet(pet);
        if (ownedPet == null || IsPetEquipped(ownedPet))
            return false;

        equippedPets.Add(ownedPet);
        NotifyStateChanged();
        return true;
    }

    public bool Unequip(PetData pet)
    {
        int slotIndex = GetEquippedSlotIndex(pet);
        if (slotIndex < 0)
            return false;

        equippedPets.RemoveAt(slotIndex);
        NotifyStateChanged();
        return true;
    }

    public bool UnequipAtSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= equippedPets.Count)
            return false;

        equippedPets.RemoveAt(slotIndex);
        NotifyStateChanged();
        return true;
    }

    public PetData GetEquippedAtSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= equippedPets.Count)
            return null;

        return equippedPets[slotIndex];
    }

    public bool TryMerge(PetData pet, out PetData mergedPet)
    {
        mergedPet = null;

        PetData basePet = FindOwnedPet(pet);
        if (basePet == null)
            return false;

        List<PetData> stackPets = CollectStackPets(basePet);
        if (stackPets.Count < 3)
            return false;

        int removedCount = 0;
        for (int i = 0; i < stackPets.Count && removedCount < 2; i++)
        {
            PetData candidate = stackPets[i];
            if (candidate == null || candidate.IsSameInstanceAs(basePet))
                continue;

            RemoveOwnedPet(candidate);
            removedCount++;
        }

        if (removedCount < 2)
            return false;

        basePet.level = basePet.Level + 1;
        mergedPet = basePet.Clone();
        PetMerged?.Invoke(mergedPet.Clone());
        NotifyStateChanged();
        return true;
    }

    public float GetTotalMoneyBonus()
    {
        float total = 0f;
        for (int i = 0; i < equippedPets.Count; i++)
        {
            if (equippedPets[i] == null)
                continue;

            total += equippedPets[i].MoneyBonus;
        }

        return Mathf.Max(0f, total);
    }

    public float GetMoneyMultiplier()
    {
        return Mathf.Max(1f, 1f + GetTotalMoneyBonus());
    }

    public float GetTotalSpeedBonus()
    {
        float total = 0f;
        for (int i = 0; i < equippedPets.Count; i++)
        {
            if (equippedPets[i] == null)
                continue;

            total += equippedPets[i].SpeedBonus;
        }

        return Mathf.Max(0f, total);
    }

    public float GetTotalPickupRadiusBonus()
    {
        float total = 0f;
        for (int i = 0; i < equippedPets.Count; i++)
        {
            if (equippedPets[i] == null)
                continue;

            total += equippedPets[i].PickupRadiusBonus;
        }

        return Mathf.Max(0f, total);
    }

    public float GetTotalPickupHoldTimeReduction()
    {
        float total = 0f;
        for (int i = 0; i < equippedPets.Count; i++)
        {
            if (equippedPets[i] == null)
                continue;

            total += equippedPets[i].PickupHoldTimeReduction;
        }

        return Mathf.Max(0f, total);
    }

    public bool HasWaveShieldPet()
    {
        for (int i = 0; i < equippedPets.Count; i++)
        {
            if (equippedPets[i] != null && equippedPets[i].GivesWaveShield)
                return true;
        }

        return false;
    }

    public bool HasOwnedWaveShieldPet()
    {
        for (int i = 0; i < allPets.Count; i++)
        {
            if (allPets[i] != null && allPets[i].GivesWaveShield)
                return true;
        }

        return false;
    }

    [ContextMenu("Clear Pet Save")]
    public void ClearSavedPets()
    {
        PlayerPrefs.DeleteKey(saveKey);
        PlayerPrefs.Save();
        allPets.Clear();
        equippedPets.Clear();
        unlockedSlots = GetDefaultUnlockedSlots();
        nextInstanceId = 1;
        RebuildEquippedSlots();
        Changed?.Invoke();
    }

    [ContextMenu("Reset Pet Slots To Default")]
    public void ResetUnlockedSlotsForTesting()
    {
        int defaultUnlockedSlots = GetDefaultUnlockedSlots();
        unlockedSlots = defaultUnlockedSlots;

        while (equippedPets.Count > MaxSlots)
            equippedPets.RemoveAt(equippedPets.Count - 1);

        NotifyStateChanged();
    }

    private void LoadFromSave()
    {
        allPets.Clear();
        equippedPets.Clear();
        unlockedSlots = GetDefaultUnlockedSlots();
        nextInstanceId = 1;

        if (!PlayerPrefs.HasKey(saveKey))
            return;

        string json = PlayerPrefs.GetString(saveKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
            return;

        PetInventorySaveData data = JsonUtility.FromJson<PetInventorySaveData>(json);
        if (data == null)
            return;

        unlockedSlots = Mathf.Clamp(data.unlockedSlots > 0 ? data.unlockedSlots : GetDefaultUnlockedSlots(), 0, TotalSlots);

        HashSet<int> usedInstanceIds = new HashSet<int>();
        if (data.all != null)
        {
            for (int i = 0; i < data.all.Count; i++)
            {
                PetSaveEntry entry = data.all[i];
                PetDefinition def = FindDefinition(entry.id);
                if (def == null)
                    continue;

                int instanceId = ResolveLoadedInstanceId(entry.instanceId, usedInstanceIds);
                PetData pet = CreatePetData(def, entry.level, instanceId);
                if (pet != null)
                    allPets.Add(pet);
            }
        }

        nextInstanceId = Mathf.Max(nextInstanceId, data.nextInstanceId > 0 ? data.nextInstanceId : 1);
        while (usedInstanceIds.Contains(nextInstanceId))
            nextInstanceId++;

        if (data.equipped != null)
        {
            for (int i = 0; i < data.equipped.Count; i++)
            {
                if (equippedPets.Count >= MaxSlots)
                    break;

                PetData ownedPet = FindOwnedPetFromSave(data.equipped[i]);
                if (ownedPet == null || IsPetEquipped(ownedPet))
                    continue;

                equippedPets.Add(ownedPet);
            }
        }
    }

    private void Save()
    {
        PetInventorySaveData data = new PetInventorySaveData
        {
            unlockedSlots = MaxSlots,
            nextInstanceId = Mathf.Max(1, nextInstanceId)
        };

        for (int i = 0; i < allPets.Count; i++)
        {
            PetData pet = allPets[i];
            if (pet == null || pet.definition == null)
                continue;

            data.all.Add(BuildSaveEntry(pet));
        }

        for (int i = 0; i < equippedPets.Count; i++)
        {
            PetData pet = equippedPets[i];
            if (pet == null || pet.definition == null)
                continue;

            data.equipped.Add(BuildSaveEntry(pet));
        }

        PlayerPrefs.SetString(saveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private void NotifyStateChanged()
    {
        Save();
        RebuildEquippedSlots();
        Changed?.Invoke();
    }

    private int GetDefaultUnlockedSlots()
    {
        return Mathf.Clamp(startingUnlockedSlots, 0, TotalSlots);
    }

    private PetDefinition FindDefinition(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || petDB == null || petDB.pets == null)
            return null;

        for (int i = 0; i < petDB.pets.Length; i++)
        {
            PetDefinition pet = petDB.pets[i];
            if (pet != null && pet.name == id)
                return pet;
        }

        return null;
    }

    private PetSaveEntry BuildSaveEntry(PetData pet)
    {
        return new PetSaveEntry
        {
            id = pet.definition.name,
            level = pet.Level,
            instanceId = pet.InstanceId
        };
    }

    private PetData CreatePetData(PetDefinition def, int level, int instanceId = 0)
    {
        if (def == null)
            return null;

        return new PetData
        {
            definition = def,
            instanceId = instanceId > 0 ? instanceId : AllocateInstanceId(),
            level = Mathf.Max(1, level)
        };
    }

    private int AllocateInstanceId()
    {
        if (nextInstanceId < 1)
            nextInstanceId = 1;

        return nextInstanceId++;
    }

    private int ResolveLoadedInstanceId(int savedInstanceId, HashSet<int> usedInstanceIds)
    {
        if (savedInstanceId > 0 && (usedInstanceIds == null || usedInstanceIds.Add(savedInstanceId)))
        {
            nextInstanceId = Mathf.Max(nextInstanceId, savedInstanceId + 1);
            return savedInstanceId;
        }

        int generatedId = AllocateInstanceId();
        usedInstanceIds?.Add(generatedId);
        return generatedId;
    }

    private PetData FindOwnedPet(PetData pet)
    {
        if (pet == null)
            return null;

        if (pet.InstanceId > 0)
        {
            for (int i = 0; i < allPets.Count; i++)
            {
                if (allPets[i] != null && allPets[i].InstanceId == pet.InstanceId)
                    return allPets[i];
            }

            return null;
        }

        for (int i = 0; i < allPets.Count; i++)
        {
            if (allPets[i] != null && allPets[i].IsSameStackAs(pet))
                return allPets[i];
        }

        return null;
    }

    private PetData FindOwnedPetFromSave(PetSaveEntry entry)
    {
        if (entry.instanceId > 0)
        {
            for (int i = 0; i < allPets.Count; i++)
            {
                if (allPets[i] != null && allPets[i].InstanceId == entry.instanceId)
                    return allPets[i];
            }
        }

        PetDefinition def = FindDefinition(entry.id);
        if (def == null)
            return null;

        int level = entry.level > 0 ? entry.level : 1;
        for (int i = 0; i < allPets.Count; i++)
        {
            PetData pet = allPets[i];
            if (pet == null || pet.definition != def || IsPetEquipped(pet))
                continue;

            if (pet.Level == level || entry.level <= 0)
                return pet;
        }

        return null;
    }

    private List<PetData> CollectStackPets(PetData pet)
    {
        List<PetData> result = new List<PetData>(4);
        if (pet == null)
            return result;

        for (int i = 0; i < allPets.Count; i++)
        {
            if (allPets[i] != null && allPets[i].IsSameStackAs(pet))
                result.Add(allPets[i]);
        }

        return result;
    }

    private void RemoveOwnedPet(PetData pet)
    {
        if (pet == null)
            return;

        RemoveEquippedReference(pet);
        allPets.Remove(pet);
    }

    private void RemoveEquippedReference(PetData pet)
    {
        if (pet == null)
            return;

        for (int i = equippedPets.Count - 1; i >= 0; i--)
        {
            if (equippedPets[i] != null && equippedPets[i].IsSameInstanceAs(pet))
                equippedPets.RemoveAt(i);
        }
    }

    private void RebuildEquippedSlots()
    {
        if (equipSlots == null)
            return;

        spawnRequestVersion++;
        ClearSpawnedEquippedPets();
        ClearLegacySlotChildren();

        int requestVersion = spawnRequestVersion;
        for (int i = 0; i < equippedPets.Count && i < equipSlots.Length; i++)
            StartCoroutine(SpawnPetInSlotRoutine(equippedPets[i], i, requestVersion));
    }

    private System.Collections.IEnumerator SpawnPetInSlotRoutine(PetData data, int slotIndex, int requestVersion)
    {
        if (equipSlots == null || slotIndex < 0 || slotIndex >= equipSlots.Length)
            yield break;

        Transform slot = equipSlots[slotIndex];
        if (slot == null || data == null || data.definition == null)
            yield break;

        GameObject prefab = null;
        yield return PetVisualPrefabProvider.LoadPrefab(data.definition, loaded => prefab = loaded);

        if (spawnRequestVersion != requestVersion || prefab == null || slot == null)
            yield break;

        GameObject go = Instantiate(prefab, slot.position, slot.rotation);
        spawnedEquippedPets.Add(go);

        PetFollowController follow = go.GetComponent<PetFollowController>();
        if (follow == null)
            follow = go.GetComponentInChildren<PetFollowController>(true);

        if (follow != null)
        {
            follow.SetSlotTarget(slot);
        }
        else
        {
            go.transform.SetParent(slot, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
        }

        PetInstance instance = go.GetComponent<PetInstance>();
        if (instance == null)
            instance = go.GetComponentInChildren<PetInstance>(true);

        if (instance != null)
            instance.Init(data);
    }

    private void ClearSpawnedEquippedPets()
    {
        for (int i = spawnedEquippedPets.Count - 1; i >= 0; i--)
        {
            if (spawnedEquippedPets[i] != null)
                Destroy(spawnedEquippedPets[i]);
        }

        spawnedEquippedPets.Clear();
    }

    private void ClearLegacySlotChildren()
    {
        if (equipSlots == null)
            return;

        for (int i = 0; i < equipSlots.Length; i++)
        {
            Transform slot = equipSlots[i];
            if (slot == null)
                continue;

            for (int c = slot.childCount - 1; c >= 0; c--)
            {
                Transform child = slot.GetChild(c);
                if (child == null)
                    continue;

                if (child.GetComponentInChildren<PetInstance>(true) != null ||
                    child.GetComponentInChildren<PetFollowController>(true) != null)
                {
                    Destroy(child.gameObject);
                }
            }
        }
    }
}
