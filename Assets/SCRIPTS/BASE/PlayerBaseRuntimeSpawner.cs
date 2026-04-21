using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class PlayerBaseRuntimeSpawner : MonoBehaviour
{
    [Serializable]
    public sealed class SpawnPoint
    {
        [Tooltip("Where the player base prefab will be placed.")]
        public Transform basePoint;

        [Tooltip("Optional player spawn point for this base location. If empty, basePoint is used.")]
        public Transform playerSpawnPoint;
    }

    [Header("Player Base")]
    [SerializeField] private GameObject playerBasePrefab;
    [SerializeField] private bool spawnOnAwake = true;
    [SerializeField] private int forcedSpawnIndex = -1;
    [SerializeField] private bool keepPlayerBaseName = true;

    [Header("Locations")]
    [SerializeField] private List<SpawnPoint> spawnPoints = new List<SpawnPoint>();

    [Header("Bot Bases")]
    [SerializeField] private GameObject[] botBasePrefabs;
    [Tooltip("If true, all remaining spawn points become bot bases. If false, uses botBaseCount.")]
    [SerializeField] private bool useAllRemainingPointsForBots = true;
    [Tooltip("Used only when useAllRemainingPointsForBots = false.")]
    [SerializeField] private int botBaseCount = 5;
    [SerializeField] private bool keepBotBaseName = true;

    [Header("Scene Cleanup (Optional)")]
    [SerializeField] private GameObject[] disableOnSpawn;
    [SerializeField] private bool markAllOtherBasesAsBots = true;

    [Header("Player Respawn")]
    [SerializeField] private PlayerRespawn playerRespawn;
    [SerializeField] private bool movePlayerToSpawnOnStart = true;

    [Header("Bots (Optional)")]
    [SerializeField] private BotBaseRandomizer botBaseRandomizer;
    [SerializeField] private bool randomizeBotsAfterSpawn = true;

    [Header("Player Base Name (Optional)")]
    [SerializeField] private GameObject playerNamePrefab;
    [SerializeField] private Vector3 playerNameLocalOffset = new Vector3(0f, 8f, 12f);
    [SerializeField] private Vector3 playerNameLocalEulerAngles;
    [SerializeField] private Vector3 playerNameLocalScale = Vector3.one;

    public GameObject SpawnedBase => _spawnedBase;
    public BaseUpgrade SpawnedBaseUpgrade => _spawnedBaseUpgrade;
    public BaseOwnership SpawnedBaseOwnership => _spawnedBaseOwnership;
    public int CurrentSpawnIndex => _currentSpawnIndex;
    public IReadOnlyList<GameObject> SpawnedBotBases => _spawnedBotBases;

    private GameObject _spawnedBase;
    private BaseUpgrade _spawnedBaseUpgrade;
    private BaseOwnership _spawnedBaseOwnership;
    private readonly List<GameObject> _spawnedBotBases = new List<GameObject>();
    private readonly List<BaseUpgrade> _spawnedBotUpgrades = new List<BaseUpgrade>();
    private int _currentSpawnIndex = -1;
    private GameObject _spawnedPlayerNameMarker;

    private void Awake()
    {
        if (!spawnOnAwake)
            return;

        SpawnPlayerBase();
    }

    [ContextMenu("Spawn Player Base")]
    public void SpawnPlayerBase()
    {
        if (playerBasePrefab == null)
        {
            Debug.LogWarning("[PlayerBaseRuntimeSpawner] Player base prefab is not assigned.", this);
            return;
        }

        int pickedIndex = ResolveSpawnIndex();
        if (pickedIndex < 0)
        {
            Debug.LogWarning("[PlayerBaseRuntimeSpawner] No valid spawn points configured.", this);
            return;
        }

        SpawnPoint spawn = spawnPoints[pickedIndex];
        Transform point = spawn.basePoint;
        if (point == null)
        {
            Debug.LogWarning($"[PlayerBaseRuntimeSpawner] Spawn point at index {pickedIndex} has no basePoint.", this);
            return;
        }

        DisableConfiguredSceneObjects();
        ClearSpawnedBotBases();

        if (_spawnedBase == null)
        {
            _spawnedBase = Instantiate(playerBasePrefab, point.position, point.rotation);
            if (keepPlayerBaseName)
                _spawnedBase.name = playerBasePrefab.name;
        }
        else
        {
            _spawnedBase.transform.SetPositionAndRotation(point.position, point.rotation);
        }

        _currentSpawnIndex = pickedIndex;

        _spawnedBaseUpgrade = _spawnedBase.GetComponentInChildren<BaseUpgrade>(true);
        _spawnedBaseOwnership = _spawnedBase.GetComponentInChildren<BaseOwnership>(true);

        if (_spawnedBaseOwnership != null)
        {
            _spawnedBaseOwnership.SetPlayerBase(true);
        }
        else
        {
            var slots = _spawnedBase.GetComponentsInChildren<BrainrotSlot>(true);
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;
                slot.SetPlayerOwned(true);
            }
        }

        if (markAllOtherBasesAsBots)
            MarkOtherBasesAsBots();

        SpawnBotBases(pickedIndex);

        ApplyPlayerRespawn(spawn);
        AttachPlayerNameMarker(_spawnedBase != null ? _spawnedBase.transform : null);

        if (randomizeBotsAfterSpawn && botBaseRandomizer != null)
        {
            botBaseRandomizer.SetBasesFromBaseUpgrades(_spawnedBotUpgrades);
            botBaseRandomizer.RandomizeAll();
        }
    }

    private int ResolveSpawnIndex()
    {
        var validIndices = new List<int>(spawnPoints.Count);
        for (int i = 0; i < spawnPoints.Count; i++)
        {
            var entry = spawnPoints[i];
            if (entry == null || entry.basePoint == null)
                continue;
            validIndices.Add(i);
        }

        if (validIndices.Count == 0)
            return -1;

        if (forcedSpawnIndex >= 0)
        {
            for (int i = 0; i < validIndices.Count; i++)
            {
                if (validIndices[i] == forcedSpawnIndex)
                    return forcedSpawnIndex;
            }
        }

        int randomIdx = UnityEngine.Random.Range(0, validIndices.Count);
        return validIndices[randomIdx];
    }

    private void DisableConfiguredSceneObjects()
    {
        if (disableOnSpawn == null)
            return;

        for (int i = 0; i < disableOnSpawn.Length; i++)
        {
            var go = disableOnSpawn[i];
            if (go == null) continue;
            go.SetActive(false);
        }
    }

    private void SpawnBotBases(int playerSpawnIndex)
    {
        _spawnedBotUpgrades.Clear();

        var candidateIndices = new List<int>(spawnPoints.Count);
        for (int i = 0; i < spawnPoints.Count; i++)
        {
            if (i == playerSpawnIndex)
                continue;

            var sp = spawnPoints[i];
            if (sp == null || sp.basePoint == null)
                continue;

            candidateIndices.Add(i);
        }

        if (candidateIndices.Count == 0)
            return;

        Shuffle(candidateIndices);

        int targetCount = useAllRemainingPointsForBots
            ? candidateIndices.Count
            : Mathf.Clamp(botBaseCount, 0, candidateIndices.Count);

        for (int i = 0; i < targetCount; i++)
        {
            int index = candidateIndices[i];
            var spawn = spawnPoints[index];
            var prefab = PickBotBasePrefab();
            if (prefab == null)
                continue;

            GameObject botBase = Instantiate(prefab, spawn.basePoint.position, spawn.basePoint.rotation);
            if (keepBotBaseName)
                botBase.name = prefab.name + "_BOT_" + i;

            _spawnedBotBases.Add(botBase);

            var ownership = botBase.GetComponentInChildren<BaseOwnership>(true);
            if (ownership != null)
            {
                ownership.SetPlayerBase(false);
            }
            else
            {
                var slots = botBase.GetComponentsInChildren<BrainrotSlot>(true);
                for (int s = 0; s < slots.Length; s++)
                {
                    var slot = slots[s];
                    if (slot == null) continue;
                    slot.SetPlayerOwned(false);
                }
            }

            var upgrade = botBase.GetComponentInChildren<BaseUpgrade>(true);
            if (upgrade != null)
                _spawnedBotUpgrades.Add(upgrade);
        }
    }

    private void ClearSpawnedBotBases()
    {
        for (int i = 0; i < _spawnedBotBases.Count; i++)
        {
            var go = _spawnedBotBases[i];
            if (go == null) continue;
            Destroy(go);
        }

        _spawnedBotBases.Clear();
        _spawnedBotUpgrades.Clear();
    }

    private GameObject PickBotBasePrefab()
    {
        if (botBasePrefabs != null && botBasePrefabs.Length > 0)
        {
            int attempts = 0;
            while (attempts < 8)
            {
                attempts++;
                int index = UnityEngine.Random.Range(0, botBasePrefabs.Length);
                var prefab = botBasePrefabs[index];
                if (prefab != null)
                    return prefab;
            }

            for (int i = 0; i < botBasePrefabs.Length; i++)
            {
                if (botBasePrefabs[i] != null)
                    return botBasePrefabs[i];
            }
        }

        return playerBasePrefab;
    }

    private static void Shuffle(List<int> values)
    {
        if (values == null || values.Count <= 1)
            return;

        for (int i = values.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (values[i], values[j]) = (values[j], values[i]);
        }
    }

    private void MarkOtherBasesAsBots()
    {
        var all = FindObjectsOfType<BaseOwnership>(true);
        for (int i = 0; i < all.Length; i++)
        {
            var ownership = all[i];
            if (ownership == null) continue;
            if (_spawnedBaseOwnership != null && ownership == _spawnedBaseOwnership) continue;

            ownership.SetPlayerBase(false);
        }
    }

    private void ApplyPlayerRespawn(SpawnPoint spawn)
    {
        if (playerRespawn == null)
            playerRespawn = FindObjectOfType<PlayerRespawn>();

        if (playerRespawn == null)
            return;

        Transform respawnPoint = spawn.playerSpawnPoint != null
            ? spawn.playerSpawnPoint
            : spawn.basePoint;

        playerRespawn.SetRespawnPoint(respawnPoint, movePlayerToSpawnOnStart);
    }

    private void OnDestroy()
    {
        if (_spawnedPlayerNameMarker != null)
            Destroy(_spawnedPlayerNameMarker);

        ClearSpawnedBotBases();
    }

    private void AttachPlayerNameMarker(Transform baseRoot)
    {
        if (playerNamePrefab == null || baseRoot == null)
            return;

        if (_spawnedPlayerNameMarker == null)
        {
            _spawnedPlayerNameMarker = Instantiate(playerNamePrefab);
            _spawnedPlayerNameMarker.name = playerNamePrefab.name;
        }

        Transform markerTransform = _spawnedPlayerNameMarker.transform;
        markerTransform.SetParent(baseRoot, false);
        markerTransform.localPosition = playerNameLocalOffset;
        markerTransform.localRotation = Quaternion.Euler(playerNameLocalEulerAngles);
        markerTransform.localScale = playerNameLocalScale;

        if (!_spawnedPlayerNameMarker.activeSelf)
            _spawnedPlayerNameMarker.SetActive(true);
    }
}
