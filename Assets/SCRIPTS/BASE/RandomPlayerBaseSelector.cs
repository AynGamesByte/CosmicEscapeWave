using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class RandomPlayerBaseSelector : MonoBehaviour
{
    [Serializable]
    public sealed class BaseEntry
    {
        public BaseOwnership baseOwnership;
        public Transform playerSpawnPoint;
    }

    [Header("Links")]
    [SerializeField] private List<BaseEntry> bases = new List<BaseEntry>();
    [SerializeField] private PlayerRespawn playerRespawn;
    [SerializeField] private Transform playerRoot;
    [SerializeField] private BotBaseRandomizer botBaseRandomizer;

    [Header("Behavior")]
    [SerializeField] private bool selectOnStart = true;
    [SerializeField] private bool movePlayerToSpawnOnStart = true;
    [SerializeField] private bool disableIfRuntimeSpawnerPresent = true;
    [Tooltip("For testing. -1 means true random.")]
    [SerializeField] private int forcedBaseIndex = -1;

    [Header("Bot Bases")]
    [SerializeField] private bool randomizeBotBasesAfterSelect = true;
    [SerializeField] private bool randomizeBotBasesNextFrame = true;

    [Header("Player Base Name (Optional)")]
    [SerializeField] private GameObject playerNamePrefab;
    [SerializeField] private Vector3 playerNameLocalOffset = new Vector3(0f, 8f, 12f);
    [SerializeField] private Vector3 playerNameLocalEulerAngles;
    [SerializeField] private Vector3 playerNameLocalScale = Vector3.one;

    public BaseOwnership CurrentPlayerBase => _currentPlayerBase;
    public int CurrentPlayerBaseIndex => _currentPlayerBaseIndex;

    private BaseOwnership _currentPlayerBase;
    private int _currentPlayerBaseIndex = -1;
    private Coroutine _botRandomizeRoutine;
    private GameObject _spawnedPlayerNameMarker;

    private void Awake()
    {
        if (!selectOnStart)
            return;

        if (disableIfRuntimeSpawnerPresent)
        {
            var runtimeSpawner = FindObjectOfType<PlayerBaseRuntimeSpawner>();
            if (runtimeSpawner != null && runtimeSpawner.isActiveAndEnabled)
                return;
        }

        SelectPlayerBase();
    }

    [ContextMenu("Select Player Base")]
    public void SelectPlayerBase()
    {
        var validEntries = BuildValidEntries();
        if (validEntries.Count == 0)
            return;

        int pickedValidIndex = ResolvePreferredValidIndex(validEntries);
        SelectFromValidEntries(validEntries, pickedValidIndex, movePlayerToSpawnOnStart, triggerBotRandomize: true);
    }

    public bool TrySelectPlayerBaseByIndex(int baseIndex, bool movePlayerToSpawn, bool triggerBotRandomize = true)
    {
        var validEntries = BuildValidEntries();
        if (validEntries.Count == 0)
            return false;

        for (int i = 0; i < validEntries.Count; i++)
        {
            if (validEntries[i].index != baseIndex)
                continue;

            SelectFromValidEntries(validEntries, i, movePlayerToSpawn, triggerBotRandomize);
            return true;
        }

        return false;
    }

    public BaseUpgrade GetCurrentPlayerBaseUpgrade()
    {
        if (_currentPlayerBase == null)
            return null;

        return _currentPlayerBase.GetComponentInChildren<BaseUpgrade>(true);
    }

    private List<(int index, BaseEntry entry)> BuildValidEntries()
    {
        var validEntries = new List<(int index, BaseEntry entry)>(bases.Count);

        for (int i = 0; i < bases.Count; i++)
        {
            var entry = bases[i];
            if (entry == null || entry.baseOwnership == null)
                continue;
            validEntries.Add((i, entry));
        }

        if (validEntries.Count == 0)
            Debug.LogWarning("[RandomPlayerBaseSelector] No valid base entries configured.", this);

        return validEntries;
    }

    private int ResolvePreferredValidIndex(List<(int index, BaseEntry entry)> validEntries)
    {
        if (forcedBaseIndex >= 0)
        {
            for (int i = 0; i < validEntries.Count; i++)
            {
                if (validEntries[i].index == forcedBaseIndex)
                    return i;
            }
        }

        return UnityEngine.Random.Range(0, validEntries.Count);
    }

    private void SelectFromValidEntries(
        List<(int index, BaseEntry entry)> validEntries,
        int pickedValidIndex,
        bool movePlayerToSpawn,
        bool triggerBotRandomize)
    {
        if (pickedValidIndex < 0 || pickedValidIndex >= validEntries.Count)
            return;

        var chosen = validEntries[pickedValidIndex];
        _currentPlayerBase = chosen.entry.baseOwnership;
        _currentPlayerBaseIndex = chosen.index;

        for (int i = 0; i < validEntries.Count; i++)
        {
            bool isPlayer = i == pickedValidIndex;
            validEntries[i].entry.baseOwnership.SetPlayerBase(isPlayer);
        }

        ApplyPlayerSpawn(chosen.entry, movePlayerToSpawn);
        AttachPlayerNameMarker(chosen.entry.baseOwnership != null ? chosen.entry.baseOwnership.transform : null);

        if (triggerBotRandomize)
            ScheduleBotBaseRandomize();
    }

    private void ApplyPlayerSpawn(BaseEntry entry, bool movePlayerToSpawn)
    {
        Transform spawn = entry.playerSpawnPoint != null
            ? entry.playerSpawnPoint
            : entry.baseOwnership.transform;

        if (playerRespawn == null)
            playerRespawn = FindObjectOfType<PlayerRespawn>();

        if (playerRespawn != null)
        {
            playerRespawn.SetRespawnPoint(spawn, movePlayerToSpawn);
            return;
        }

        if (!movePlayerToSpawn)
            return;

        if (playerRoot == null)
            playerRoot = FindObjectOfType<PlayerController>()?.transform;

        if (playerRoot == null || spawn == null)
            return;

        playerRoot.SetPositionAndRotation(spawn.position, spawn.rotation);
    }

    private void ScheduleBotBaseRandomize()
    {
        if (!randomizeBotBasesAfterSelect || botBaseRandomizer == null)
            return;

        if (_botRandomizeRoutine != null)
        {
            StopCoroutine(_botRandomizeRoutine);
            _botRandomizeRoutine = null;
        }

        if (randomizeBotBasesNextFrame)
            _botRandomizeRoutine = StartCoroutine(RandomizeBotBasesNextFrame());
        else
            botBaseRandomizer.RandomizeAll();
    }

    private IEnumerator RandomizeBotBasesNextFrame()
    {
        yield return null;
        botBaseRandomizer.RandomizeAll();
        _botRandomizeRoutine = null;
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

    private void OnDestroy()
    {
        if (_spawnedPlayerNameMarker != null)
            Destroy(_spawnedPlayerNameMarker);
    }
}
