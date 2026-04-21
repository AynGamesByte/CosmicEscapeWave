using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BrainrotCarrier : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private BrainrotDatabase database;
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private List<Transform> carryAnchors = new();
    [SerializeField] private Transform handAnchor; // hub-only active item

    [Header("Drop placement")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float raycastUp = 2f;
    [SerializeField] private float raycastDown = 10f;
    [SerializeField] private float groundOffset = 0.05f;

    [Header("Dropped Brainrot UI")]
    [SerializeField] private BrainrotWorldUI droppedWorldUiPrefab;
    [SerializeField] private Vector3 droppedWorldUiLocalPosition = new Vector3(0f, 0f, -10f);

    [Header("Dropped Brainrot Lifetime")]
    [SerializeField] private bool addAutoDespawnToDropped = true;
    [SerializeField] private Vector2 droppedLifetimeRange = new Vector2(40f, 120f);

    public event Action OnChanged;

    public bool HasBrainrot => Count > 0;
    public int Capacity
    {
        get
        {
            int anchors = carryAnchors.Count;
            if (anchors <= 0) return 0;

            int unlocked = playerStats != null ? playerStats.CarrySlots : 1;
            return Mathf.Clamp(unlocked, 1, anchors);
        }
    }
    public int Count => _slots.Count;
    public bool HasFreeSlot => _slots.Count < Capacity;
    public int ActiveIndex => _activeIndex;
    public bool InHub => _inHub;
    public BrainrotDatabase Database => database;

    private readonly List<BrainrotInstance> _slots = new();
    private readonly List<GameObject> _visuals = new();
    private readonly List<GameObject> _vfx = new();
    private readonly List<GameObject> _visualSourcePrefabs = new();
    private readonly List<GameObject> _vfxSourcePrefabs = new();

    private int _activeIndex;
    private bool _inHub;
    private GameObject _handVisual;
    private GameObject _handVfx;
    private GameObject _handVisualSourcePrefab;
    private GameObject _handVfxSourcePrefab;
    private int _visualRefreshVersion;

    public void SetDatabase(BrainrotDatabase value)
    {
        if (value == null || database == value)
            return;

        database = value;
        RefreshVisualsForMode();
        OnChanged?.Invoke();
    }

    public void SetSingleCarryAnchor(Transform anchor)
    {
        carryAnchors.Clear();
        if (anchor != null)
            carryAnchors.Add(anchor);

        NormalizeActiveIndex();
        EnsureVisualArrays();
        ApplyAnchorActiveState();
        RefreshVisualsForMode();
        OnChanged?.Invoke();
    }

    private void Awake()
    {
        if (playerStats == null) playerStats = GetComponentInParent<PlayerStats>();
        if (playerStats == null) playerStats = GetComponentInChildren<PlayerStats>(true);

        EnsureVisualArrays();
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

        _visualRefreshVersion++;
    }

    private void Start()
    {
        ApplyAnchorActiveState();
        RefreshVisualsForMode();
    }

    public BrainrotInstance GetAt(int index)
    {
        if (index < 0 || index >= _slots.Count) return null;
        return _slots[index];
    }

    public BrainrotInstance GetActive()
    {
        return GetAt(_activeIndex);
    }

    public void SelectSlot(int index)
    {
        int clamped = Mathf.Clamp(index, 0, Mathf.Max(0, Capacity - 1));
        if (_activeIndex == clamped) return;

        _activeIndex = clamped;
        RefreshVisualsForMode();
        OnChanged?.Invoke();
    }

    public bool TryPickUp(BrainrotInstance instance)
    {
        if (instance == null) return false;
        if (!HasFreeSlot) return false;

        _slots.Add(instance);
        EnsureVisualArrays();
        RefreshVisualsForMode();
        OnChanged?.Invoke();
        return true;
    }

    public BrainrotInstance TakeActive()
    {
        if (_slots.Count == 0) return null;
        NormalizeActiveIndex();

        BrainrotInstance inst = _slots[_activeIndex];
        RemoveAt(_activeIndex);
        return inst;
    }

    public bool DropActiveAsTag(Vector3 nearPosition)
    {
        BrainrotInstance inst = TakeActive();
        if (inst == null) return false;
        DropTag(inst.definitionId, inst.modId, nearPosition);
        return true;
    }

    public void DropTag(string definitionId, string modId, Vector3 nearPosition)
    {
        StartCoroutine(DropTagRoutine(definitionId, modId, nearPosition));
    }

    private IEnumerator DropTagRoutine(string definitionId, string modId, Vector3 nearPosition)
    {
        if (!database)
        {
            Debug.LogError("BrainrotCarrier: database не назначен.");
            yield break;
        }

        database.Warmup();
        BrainrotDefinition def = database.GetBrainrot(definitionId);
        if (def == null)
        {
            Debug.LogError($"BrainrotCarrier: не найден definition для '{definitionId}'.");
            yield break;
        }

        GameObject prefab = null;
        yield return BrainrotVisualPrefabProvider.LoadPrefab(def, loaded => prefab = loaded);
        if (prefab == null)
        {
            Debug.LogError($"BrainrotCarrier: не найден visual prefab для '{definitionId}'.");
            yield break;
        }

        Vector3 pos = PlaceOnGround(nearPosition);
        GameObject go = Instantiate(prefab, pos, prefab.transform.rotation);
        BrainrotModDefinition mod = database != null ? database.GetMod(modId) : null;
        BrainrotModRuntime.ApplyVisuals(go, mod);

        if (mod != null)
        {
            GameObject vfxPrefab = null;
            yield return BrainrotModVfxPrefabProvider.LoadPrefab(mod, loaded => vfxPrefab = loaded);
            if (vfxPrefab != null)
            {
                GameObject vfx = Instantiate(vfxPrefab, go.transform, false);
                BrainrotModRuntime.ApplyVisuals(vfx, mod);
            }
        }

        BrainrotSpawnTag tag = go.GetComponent<BrainrotSpawnTag>() ?? go.AddComponent<BrainrotSpawnTag>();
        tag.Init(definitionId, modId);

        if (!go.GetComponent<BrainrotPickable>())
            go.AddComponent<BrainrotPickable>();

        if (!go.GetComponent<IdleTween>())
            go.AddComponent<IdleTween>();

        SetupDroppedLifetime(go);
        BrainrotWorldUI spawnedUi = SpawnDroppedWorldUi(go);
        RebindDroppedDistanceCulling(go, spawnedUi);
    }

    public void SetInHub(bool inHub)
    {
        if (_inHub == inHub)
        {
            ApplyAnchorActiveState();
            return;
        }

        _inHub = inHub;
        ApplyAnchorActiveState();
        RefreshVisualsForMode();
        OnChanged?.Invoke();
    }

    private Vector3 PlaceOnGround(Vector3 nearPosition)
    {
        Vector3 origin = nearPosition + Vector3.up * raycastUp;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                            raycastUp + raycastDown, groundMask, QueryTriggerInteraction.Ignore))
        {
            return hit.point + Vector3.up * groundOffset;
        }

        return nearPosition;
    }

    private void ApplyAnchorActiveState()
    {
        SetCarryAnchorsActive(!_inHub);
        SetHandAnchorActive(_inHub);
    }

    private void SetCarryAnchorsActive(bool active)
    {
        for (int i = 0; i < carryAnchors.Count; i++)
        {
            Transform a = carryAnchors[i];
            if (a == null) continue;
            a.gameObject.SetActive(active);
        }
    }

    private void SetHandAnchorActive(bool active)
    {
        if (handAnchor != null) handAnchor.gameObject.SetActive(active);
    }

    private void EnsureVisualArrays()
    {
        int cap = Mathf.Max(carryAnchors.Count, _slots.Count);
        while (_visuals.Count < cap) _visuals.Add(null);
        while (_vfx.Count < cap) _vfx.Add(null);
        while (_visualSourcePrefabs.Count < cap) _visualSourcePrefabs.Add(null);
        while (_vfxSourcePrefabs.Count < cap) _vfxSourcePrefabs.Add(null);
    }

    private void RefreshVisualsForMode()
    {
        _visualRefreshVersion++;
        int refreshVersion = _visualRefreshVersion;

        EnsureVisualArrays();
        ClearAllVisuals();
        ClearHandVisual();

        if (_inHub)
        {
            RefreshActiveOnHand(refreshVersion);
            return;
        }

        for (int i = 0; i < _slots.Count; i++)
            RefreshVisualAt(i, refreshVersion);
    }

    private void RefreshActiveOnHand(int refreshVersion)
    {
        if (handAnchor == null) return;
        if (!database) return;

        BrainrotInstance inst = GetActive();
        if (inst == null) return;

        StartCoroutine(RefreshActiveOnHandRoutine(inst, refreshVersion));
    }

    private IEnumerator RefreshActiveOnHandRoutine(BrainrotInstance inst, int refreshVersion)
    {
        if (inst == null || !database || handAnchor == null)
            yield break;

        database.Warmup();
        BrainrotDefinition def = database.GetBrainrot(inst.definitionId);
        if (def == null)
            yield break;

        GameObject prefab = null;
        yield return BrainrotVisualPrefabProvider.LoadPrefab(def, loaded => prefab = loaded);

        if (!IsVisualRefreshCurrent(refreshVersion))
            yield break;

        if (prefab == null || inst != GetActive())
            yield break;

        _handVisual = BrainrotVisualPool.Spawn(prefab, handAnchor);
        _handVisualSourcePrefab = prefab;

        if (!string.IsNullOrWhiteSpace(inst.modId))
        {
            BrainrotModDefinition mod = database.GetMod(inst.modId);
            BrainrotModRuntime.ApplyVisuals(_handVisual, mod);
            if (mod != null)
            {
                GameObject vfxPrefab = null;
                yield return BrainrotModVfxPrefabProvider.LoadPrefab(mod, loaded => vfxPrefab = loaded);

                if (!IsVisualRefreshCurrent(refreshVersion))
                    yield break;

                if (vfxPrefab != null && inst == GetActive() && handAnchor != null)
                {
                    _handVfx = BrainrotVisualPool.Spawn(vfxPrefab, handAnchor, preservePrefabLocalPosition: true);
                    _handVfxSourcePrefab = vfxPrefab;
                    BrainrotModRuntime.ApplyVisuals(_handVfx, mod);
                }
            }
        }
    }

    private void RefreshVisualAt(int index, int refreshVersion)
    {
        if (index < 0 || index >= _slots.Count) return;
        if (index >= carryAnchors.Count) return;
        if (!database) return;

        ClearVisualAt(index);

        Transform anchor = carryAnchors[index];
        if (anchor == null) return;

        BrainrotInstance inst = _slots[index];
        StartCoroutine(RefreshVisualAtRoutine(index, inst, anchor, refreshVersion));
    }

    private IEnumerator RefreshVisualAtRoutine(int index, BrainrotInstance inst, Transform anchor, int refreshVersion)
    {
        if (inst == null || anchor == null || !database)
            yield break;

        database.Warmup();
        BrainrotDefinition def = database.GetBrainrot(inst.definitionId);
        if (def == null)
            yield break;

        GameObject prefab = null;
        yield return BrainrotVisualPrefabProvider.LoadPrefab(def, loaded => prefab = loaded);

        if (!IsVisualRefreshCurrent(refreshVersion))
            yield break;

        if (prefab == null)
            yield break;

        if (index < 0 || index >= _slots.Count || index >= carryAnchors.Count)
            yield break;

        if (!ReferenceEquals(_slots[index], inst))
            yield break;

        if (carryAnchors[index] != anchor || anchor == null)
            yield break;

        _visuals[index] = BrainrotVisualPool.Spawn(prefab, anchor);
        _visualSourcePrefabs[index] = prefab;

        if (!string.IsNullOrWhiteSpace(inst.modId))
        {
            BrainrotModDefinition mod = database.GetMod(inst.modId);
            BrainrotModRuntime.ApplyVisuals(_visuals[index], mod);
            if (mod != null)
            {
                GameObject vfxPrefab = null;
                yield return BrainrotModVfxPrefabProvider.LoadPrefab(mod, loaded => vfxPrefab = loaded);

                if (!IsVisualRefreshCurrent(refreshVersion))
                    yield break;

                if (index < 0 || index >= _slots.Count || index >= carryAnchors.Count)
                    yield break;

                if (!ReferenceEquals(_slots[index], inst))
                    yield break;

                if (carryAnchors[index] != anchor || anchor == null)
                    yield break;

                if (vfxPrefab != null)
                {
                    _vfx[index] = BrainrotVisualPool.Spawn(vfxPrefab, anchor, preservePrefabLocalPosition: true);
                    _vfxSourcePrefabs[index] = vfxPrefab;
                    BrainrotModRuntime.ApplyVisuals(_vfx[index], mod);
                }
            }
        }
    }

    private bool IsVisualRefreshCurrent(int requestVersion)
    {
        return _visualRefreshVersion == requestVersion;
    }

    private void ClearVisualAt(int index)
    {
        if (index < 0 || index >= _visuals.Count) return;
        BrainrotVisualPool.Release(_visualSourcePrefabs[index], _visuals[index]);
        BrainrotVisualPool.Release(_vfxSourcePrefabs[index], _vfx[index]);
        _visuals[index] = null;
        _vfx[index] = null;
        _visualSourcePrefabs[index] = null;
        _vfxSourcePrefabs[index] = null;
    }

    private void ClearAllVisuals()
    {
        for (int i = 0; i < _visuals.Count; i++)
            ClearVisualAt(i);
    }

    private void ClearHandVisual()
    {
        BrainrotVisualPool.Release(_handVisualSourcePrefab, _handVisual);
        BrainrotVisualPool.Release(_handVfxSourcePrefab, _handVfx);
        _handVisual = null;
        _handVfx = null;
        _handVisualSourcePrefab = null;
        _handVfxSourcePrefab = null;
    }

    private void RemoveAt(int index)
    {
        if (index < 0 || index >= _slots.Count) return;
        _slots.RemoveAt(index);

        NormalizeActiveIndex();

        RefreshVisualsForMode();
        OnChanged?.Invoke();
    }

    public void Clear()
    {
        _slots.Clear();
        _activeIndex = 0;
        _visualRefreshVersion++;
        ClearAllVisuals();
        ClearHandVisual();
        OnChanged?.Invoke();
    }

    private void OnPlayerStatsChanged()
    {
        NormalizeActiveIndex();
        RefreshVisualsForMode();
        OnChanged?.Invoke();
    }

    private void NormalizeActiveIndex()
    {
        int maxBySlots = Mathf.Max(0, _slots.Count - 1);
        int maxByCapacity = Mathf.Max(0, Capacity - 1);
        int maxIndex = Mathf.Min(maxBySlots, maxByCapacity);
        _activeIndex = Mathf.Clamp(_activeIndex, 0, maxIndex);
    }

    private BrainrotWorldUI SpawnDroppedWorldUi(GameObject droppedGo)
    {
        if (droppedGo == null || droppedWorldUiPrefab == null)
            return null;

        BrainrotWorldUI ui = Instantiate(droppedWorldUiPrefab, droppedGo.transform, true);
        ui.transform.localPosition = droppedWorldUiLocalPosition;
        ui.Init(database);
        return ui;
    }

    private static void RebindDroppedDistanceCulling(GameObject droppedGo, BrainrotWorldUI spawnedUi)
    {
        if (droppedGo == null)
            return;

        BrainrotDistanceCullingTarget cullingTarget = droppedGo.GetComponent<BrainrotDistanceCullingTarget>();
        if (cullingTarget == null)
            cullingTarget = droppedGo.AddComponent<BrainrotDistanceCullingTarget>();

        cullingTarget.Configure(spawnedUi != null ? spawnedUi.gameObject : null);
    }

    private void SetupDroppedLifetime(GameObject droppedGo)
    {
        if (!addAutoDespawnToDropped || droppedGo == null)
            return;

        BrainrotAutoDespawn despawn = droppedGo.GetComponent<BrainrotAutoDespawn>();
        if (despawn == null)
            despawn = droppedGo.AddComponent<BrainrotAutoDespawn>();

        float min = Mathf.Max(1f, droppedLifetimeRange.x);
        float max = Mathf.Max(min, droppedLifetimeRange.y);
        float lifetime = UnityEngine.Random.Range(min, max);
        despawn.StartTimer(lifetime);
    }
}
