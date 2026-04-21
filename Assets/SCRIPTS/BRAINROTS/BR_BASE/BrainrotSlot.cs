using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class BrainrotSlot : Interactable
{
    [Header("Links")]
    [SerializeField] private BrainrotDatabase database;
    [SerializeField] private Transform slotAnchor;
    [SerializeField] private BrainrotSlotUI ui;

    [Header("Auto UI")]
    [SerializeField] private BrainrotSlotUI uiPrefab;
    [SerializeField] private Vector3 uiLocalPosition = Vector3.zero;
    [SerializeField] private bool preserveUiPrefabRotation = true;

    [Header("Save")]
    [SerializeField] private string slotId;

    [Header("Economy")]
    [SerializeField] private string incomeCurrencyId = "money";

    [Header("VIP Bonus")]
    [SerializeField] private float vipIncomeMultiplier = 2f;
    [SerializeField] private PlayerEntitlements entitlements;

    [Header("Ownership")]
    [SerializeField] private bool playerOwned = true;

    [Header("Collect Feedback")]
    [SerializeField] private float collectAnimationDuration = 0.45f;
    [SerializeField] private float collectJumpHeight = 5f;
    [SerializeField] private float collectScaleMultiplier = 3;
    [SerializeField] private float collectRotationTurns = 1f;

    public override string Prompt => playerOwned ? "Hold E - установить/забрать | F - продать" : "Просмотр";

    public event Action OnChanged;

    public BrainrotInstance Current => _current;
    public bool HasBrainrot => _current != null;
    public string SlotId => slotId;
    public bool IsPlayerOwned => playerOwned;
    public string IncomeCurrencyId => incomeCurrencyId;
    public float ConfiguredVipIncomeMultiplier => Mathf.Max(1f, vipIncomeMultiplier);

    private BrainrotInstance _current;
    private GameObject _visual;
    private GameObject _vfx;
    private GameObject _visualSourcePrefab;
    private GameObject _vfxSourcePrefab;
    private int _visualRefreshVersion;
    private BrainrotDistanceCullingTarget _distanceCullingTarget;
    private BrainrotDatabase _cachedDefinitionDatabase;
    private string _cachedDefinitionId;
    private string _cachedModId;
    private BrainrotDefinition _cachedDefinition;
    private BrainrotModDefinition _cachedMod;
    private bool _hasDefinitionCache;
    private BoxCollider _interactionTrigger;
    private Coroutine _collectAnimationRoutine;
    private Transform[] _collectAnimationTargets = Array.Empty<Transform>();
    private Vector3[] _collectAnimationStartPositions = Array.Empty<Vector3>();
    private Quaternion[] _collectAnimationStartRotations = Array.Empty<Quaternion>();
    private Vector3[] _collectAnimationStartScales = Array.Empty<Vector3>();

    private void Awake()
    {
        if (string.IsNullOrWhiteSpace(slotId))
            slotId = Guid.NewGuid().ToString("N");

        if (ui == null) ui = GetComponentInChildren<BrainrotSlotUI>(true);
        if (ui != null) ui.Bind(this);
        if (entitlements == null) entitlements = PlayerEntitlements.Instance;

        EnsureTrigger();
        EnsureDistanceCullingTarget();
        RefreshDistanceCullingBinding();
        ApplyOwnershipState();
    }

    private void OnEnable()
    {
        BrainrotSlotRegistry.Register(this);
    }

    private void OnDisable()
    {
        StopCollectVisualFeedbackAnimation(restoreState: true);
        _visualRefreshVersion++;
        BrainrotSlotRegistry.Unregister(this);
    }

    public void TickIncome(float dtSeconds)
    {
        if (_current == null) return;
        if (database == null) return;
        if (dtSeconds <= 0f) return;

        BrainrotDefinition def = GetDefinition();
        if (def == null) return;

        double income = GetModdedIncomePerSecond() * dtSeconds * GetVipIncomeMultiplier() * GetPetIncomeMultiplier();
        if (income <= 0) return;

        _current.storedMoney += income;
    }

    public override bool CanInteract(PlayerInteractor player)
    {
        if (!playerOwned) return false;
        if (player == null || player.Carrier == null) return false;
        return true;
    }

    public override void Interact(PlayerInteractor player)
    {
        if (!CanInteract(player)) return;

        BrainrotCarrier carrier = player.Carrier;

        if (carrier.HasBrainrot)
        {
            if (_current == null)
            {
                BrainrotInstance inst = carrier.TakeActive();
                if (inst != null)
                    Place(inst);
                return;
            }

            // swap
            BrainrotInstance fromCarrier = carrier.TakeActive();
            if (fromCarrier == null) return;
            BrainrotInstance fromSlot = Take();
            Place(fromCarrier);

            if (!carrier.TryPickUp(fromSlot))
            {
                // Fallback: drop near player if something went wrong
                carrier.DropTag(fromSlot.definitionId, fromSlot.modId, player.transform.position);
            }
            return;
        }

        // carrier empty -> take from slot
        if (_current != null)
        {
            BrainrotInstance inst = Take();
            carrier.TryPickUp(inst);
        }
    }

    public void Place(BrainrotInstance instance)
    {
        PlaceInternal(instance, persistDiscoveryChanges: true);
    }

    public BrainrotInstance Take()
    {
        BrainrotInstance inst = _current;
        _current = null;
        InvalidateDefinitionCache();
        _visualRefreshVersion++;
        ClearVisual();
        ClearUi();
        OnChanged?.Invoke();
        return inst;
    }

    public void Clear()
    {
        _current = null;
        InvalidateDefinitionCache();
        _visualRefreshVersion++;
        ClearVisual();
        ClearUi();
        OnChanged?.Invoke();
    }

    private void EnsureTrigger()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (!box) box = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        _interactionTrigger = box;
    }

    private void ApplyOwnershipState()
    {
        if (_interactionTrigger != null)
            _interactionTrigger.enabled = playerOwned; // чужая база -> false
    }

    public void SetPlayerOwned(bool isPlayerOwned)
    {
        if (playerOwned == isPlayerOwned) return;
        playerOwned = isPlayerOwned;
        ApplyOwnershipState();
        OnChanged?.Invoke();
    }

    public long CollectStored()
    {
        if (!playerOwned) return 0;
        if (_current == null) return 0;
        if (EconomyBootstrap.I == null) return 0;

        long baseAmount = GetCollectableAmount();
        if (baseAmount <= 0) return 0;

        long finalAmount = baseAmount;
        if (RebirthManager.I != null)
            finalAmount = RebirthManager.I.ApplyMoneyMultiplier(baseAmount);

        _current.storedMoney -= baseAmount;
        EconomyBootstrap.I.Add(incomeCurrencyId, finalAmount, "Brainrot Collect");
        OnChanged?.Invoke();
        return finalAmount;
    }

    public Vector3 GetCollectFeedbackWorldPosition()
    {
        return slotAnchor != null ? slotAnchor.position : transform.position;
    }

    public void PlayCollectVisualFeedback()
    {
        Transform[] targets = CollectAnimationTransforms();
        if (targets.Length == 0)
            return;

        StopCollectVisualFeedbackAnimation(restoreState: true);
        CaptureCollectAnimationState(targets);

        if (collectAnimationDuration <= 0f)
        {
            RestoreCollectAnimationState();
            return;
        }

        _collectAnimationRoutine = StartCoroutine(PlayCollectVisualFeedbackRoutine());
    }

    public long GetCollectableAmount()
    {
        if (_current == null) return 0;
        return (long)Math.Floor(_current.storedMoney);
    }

    public bool CanUpgrade()
    {
        if (!playerOwned) return false;
        if (_current == null) return false;
        if (EconomyBootstrap.I == null) return false;

        long cost = GetUpgradeCost();
        if (cost <= 0) return true;
        return EconomyBootstrap.I.CanAfford(incomeCurrencyId, cost);
    }

    public bool TryUpgrade()
    {
        if (!playerOwned) return false;
        if (_current == null) return false;
        if (EconomyBootstrap.I == null) return false;

        long cost = GetUpgradeCost();
        if (cost > 0 && !EconomyBootstrap.I.TrySpend(incomeCurrencyId, cost, "Brainrot Upgrade"))
            return false;

        _current.level += 1;
        OnChanged?.Invoke();
        return true;
    }

    public long GetSellPrice()
    {
        if (_current == null) return 0;
        BrainrotDefinition def = GetDefinition();
        if (def == null) return 0;
        return BrainrotSellPricing.GetSellPrice(def, GetMod(), _current.level);
    }

    public bool TrySellInPlace()
    {
        if (!playerOwned) return false;
        if (_current == null) return false;
        if (EconomyBootstrap.I == null) return false;

        long sellPrice = GetSellPrice();
        Clear();

        if (sellPrice > 0)
            EconomyBootstrap.I.Add(incomeCurrencyId, sellPrice, "Brainrot Sell (Slot)");

        return true;
    }

    public BrainrotDefinition GetDefinition()
    {
        if (_current == null || database == null) return null;
        EnsureDefinitionCache();
        return _cachedDefinition;
    }

    public double GetIncomePerSecond()
    {
        BrainrotDefinition def = GetDefinition();
        if (def == null || _current == null)
            return 0d;

        double income = GetModdedIncomePerSecond();
        if (income <= 0d)
            return 0d;

        return income * GetVipIncomeMultiplier() * GetPetIncomeMultiplier();
    }

    public BrainrotModDefinition GetMod()
    {
        if (_current == null || database == null) return null;
        EnsureDefinitionCache();
        return _cachedMod;
    }

    public long GetUpgradeCost()
    {
        BrainrotDefinition def = GetDefinition();
        if (def == null) return 0;
        double cost = def.GetUpgradeCostForNextLevel(_current.level);
        if (cost <= 0) return 0;
        return (long)Math.Ceiling(cost);
    }

    public void ApplySavedInstance(string definitionId, string modId, int level, double storedMoney)
    {
        var inst = new BrainrotInstance(definitionId, modId)
        {
            level = Mathf.Max(1, level),
            storedMoney = Math.Max(0d, storedMoney)
        };

        PlaceInternal(inst, persistDiscoveryChanges: false);
    }

    private void PlaceInternal(BrainrotInstance instance, bool persistDiscoveryChanges)
    {
        if (instance == null) return;

        _current = instance;
        InvalidateDefinitionCache();
        RefreshVisual();
        EnsureUi();

        HandleDiscoveryProgress(instance, persistDiscoveryChanges);
        OnChanged?.Invoke();
    }

    private void HandleDiscoveryProgress(BrainrotInstance instance, bool persistDiscoveryChanges)
    {
        if (!playerOwned || instance == null)
            return;

        bool discoveredNow = BrainrotIndexState.MarkDiscovered(instance.definitionId, instance.modId);
        bool rewardGranted = persistDiscoveryChanges &&
                            BrainrotIndexState.TryGrantPendingRarityRewards(database);

        if (!persistDiscoveryChanges || (!discoveredNow && !rewardGranted))
            return;

        GameSaveManager saveManager = FindObjectOfType<GameSaveManager>();
        if (saveManager != null)
            saveManager.Save();
    }

    public void SetSlotId(string newId)
    {
        if (string.IsNullOrWhiteSpace(newId)) return;
        slotId = newId.Trim();
    }


    public bool CanQuickSellInPlace()
    {
        return playerOwned && _current != null;
    }

    private void RefreshVisual()
    {
        int requestVersion = ++_visualRefreshVersion;
        ClearVisual();

        if (slotAnchor == null) return;
        if (database == null || _current == null) return;

        BrainrotDefinition def = GetDefinition();
        if (def == null) return;

        BrainrotInstance instanceSnapshot = _current;
        string modIdSnapshot = _current.modId;
        StartCoroutine(RefreshVisualRoutine(def, instanceSnapshot, modIdSnapshot, requestVersion));
    }

    private IEnumerator RefreshVisualRoutine(
        BrainrotDefinition def,
        BrainrotInstance instanceSnapshot,
        string modIdSnapshot,
        int requestVersion)
    {
        GameObject prefab = null;
        yield return BrainrotVisualPrefabProvider.LoadPrefab(def, loaded => prefab = loaded);

        if (!IsVisualRefreshCurrent(requestVersion))
            yield break;

        if (_current == null || !ReferenceEquals(_current, instanceSnapshot))
            yield break;

        if (slotAnchor == null || database == null || prefab == null)
            yield break;

        _visual = BrainrotVisualPool.Spawn(prefab, slotAnchor);
        _visualSourcePrefab = prefab;

        if (!string.IsNullOrWhiteSpace(modIdSnapshot))
        {
            BrainrotModDefinition mod = database.GetMod(modIdSnapshot);
            BrainrotModRuntime.ApplyVisuals(_visual, mod);
            if (mod != null)
            {
                GameObject vfxPrefab = null;
                yield return BrainrotModVfxPrefabProvider.LoadPrefab(mod, loaded => vfxPrefab = loaded);

                if (!IsVisualRefreshCurrent(requestVersion))
                    yield break;

                if (_current == null || !ReferenceEquals(_current, instanceSnapshot))
                    yield break;

                if (slotAnchor == null || vfxPrefab == null)
                    yield break;

                _vfx = BrainrotVisualPool.Spawn(vfxPrefab, slotAnchor, preservePrefabLocalPosition: true);
                _vfxSourcePrefab = vfxPrefab;
                BrainrotModRuntime.ApplyVisuals(_vfx, mod);
            }
        }

        RefreshDistanceCullingBinding();
    }

    private bool IsVisualRefreshCurrent(int requestVersion)
    {
        return _visualRefreshVersion == requestVersion;
    }

    private void ClearVisual()
    {
        StopCollectVisualFeedbackAnimation(restoreState: true);
        BrainrotVisualPool.Release(_visualSourcePrefab, _visual);
        BrainrotVisualPool.Release(_vfxSourcePrefab, _vfx);
        _visual = null;
        _vfx = null;
        _visualSourcePrefab = null;
        _vfxSourcePrefab = null;
        RefreshDistanceCullingBinding();
    }

    private void EnsureUi()
    {
        if (ui != null) return;
        if (uiPrefab == null) return;

        BrainrotSlotUI uiInstance = Instantiate(uiPrefab, transform, true);
        uiInstance.transform.localPosition = uiLocalPosition;

        if (preserveUiPrefabRotation)
            uiInstance.transform.localRotation = uiPrefab.transform.localRotation;

        ui = uiInstance;
        ui.Bind(this);
        RefreshDistanceCullingBinding();
    }

    private void ClearUi()
    {
        if (ui == null) return;
        Destroy(ui.gameObject);
        ui = null;
        RefreshDistanceCullingBinding();
    }


    private void EnsureDistanceCullingTarget()
    {
        if (_distanceCullingTarget != null)
            return;

        _distanceCullingTarget = GetComponent<BrainrotDistanceCullingTarget>();
        if (_distanceCullingTarget == null)
            _distanceCullingTarget = gameObject.AddComponent<BrainrotDistanceCullingTarget>();
    }

    private void RefreshDistanceCullingBinding()
    {
        EnsureDistanceCullingTarget();
        if (_distanceCullingTarget == null)
            return;

        Renderer[] visualRenderers = CollectCurrentVisualRenderers();
        GameObject uiRoot = ui != null ? ui.gameObject : null;
        _distanceCullingTarget.Configure(uiRoot, visualRenderers, null, this);
    }

    private Renderer[] CollectCurrentVisualRenderers()
    {
        List<Renderer> result = new(16);

        if (_visual != null)
            result.AddRange(_visual.GetComponentsInChildren<Renderer>(true));

        if (_vfx != null)
            result.AddRange(_vfx.GetComponentsInChildren<Renderer>(true));

        return result.ToArray();
    }

    private double GetModdedIncomePerSecond()
    {
        BrainrotDefinition def = GetDefinition();
        if (def == null || _current == null)
            return 0d;

        return BrainrotModRuntime.ApplyIncomeMultiplier(def.GetIncomePerSec(_current.level), GetMod());
    }

    private void EnsureDefinitionCache()
    {
        if (_current == null || database == null)
        {
            InvalidateDefinitionCache();
            return;
        }

        if (_hasDefinitionCache &&
            _cachedDefinitionDatabase == database &&
            _cachedDefinitionId == _current.definitionId &&
            _cachedModId == _current.modId)
        {
            return;
        }

        database.Warmup();
        _cachedDefinition = database.GetBrainrot(_current.definitionId);
        _cachedMod = database.GetMod(_current.modId);
        _cachedDefinitionDatabase = database;
        _cachedDefinitionId = _current.definitionId;
        _cachedModId = _current.modId;
        _hasDefinitionCache = true;
    }

    private void InvalidateDefinitionCache()
    {
        _cachedDefinitionDatabase = null;
        _cachedDefinitionId = null;
        _cachedModId = null;
        _cachedDefinition = null;
        _cachedMod = null;
        _hasDefinitionCache = false;
    }

    private double GetVipIncomeMultiplier()
    {
        if (!playerOwned)
            return 1d;

        if (entitlements == null)
            entitlements = PlayerEntitlements.Instance;

        if (entitlements == null || !entitlements.IsVip)
            return 1d;

        return Math.Max(1f, vipIncomeMultiplier);
    }

    private double GetPetIncomeMultiplier()
    {
        if (!playerOwned)
            return 1d;

        return Math.Max(1d, PetInventory.CurrentMoneyMultiplier);
    }

    private Transform[] CollectAnimationTransforms()
    {
        List<Transform> result = new(2);

        if (_visual != null)
            result.Add(_visual.transform);

        if (_vfx != null)
            result.Add(_vfx.transform);

        return result.ToArray();
    }

    private void CaptureCollectAnimationState(Transform[] targets)
    {
        _collectAnimationTargets = targets ?? Array.Empty<Transform>();
        _collectAnimationStartPositions = new Vector3[_collectAnimationTargets.Length];
        _collectAnimationStartRotations = new Quaternion[_collectAnimationTargets.Length];
        _collectAnimationStartScales = new Vector3[_collectAnimationTargets.Length];

        for (int i = 0; i < _collectAnimationTargets.Length; i++)
        {
            Transform target = _collectAnimationTargets[i];
            if (target == null)
                continue;

            _collectAnimationStartPositions[i] = target.localPosition;
            _collectAnimationStartRotations[i] = target.localRotation;
            _collectAnimationStartScales[i] = target.localScale;
        }
    }

    private void StopCollectVisualFeedbackAnimation(bool restoreState)
    {
        if (_collectAnimationRoutine != null)
        {
            StopCoroutine(_collectAnimationRoutine);
            _collectAnimationRoutine = null;
        }

        if (restoreState)
            RestoreCollectAnimationState();
    }

    private void RestoreCollectAnimationState()
    {
        for (int i = 0; i < _collectAnimationTargets.Length; i++)
        {
            Transform target = _collectAnimationTargets[i];
            if (target == null)
                continue;

            target.localPosition = _collectAnimationStartPositions[i];
            target.localRotation = _collectAnimationStartRotations[i];
            target.localScale = _collectAnimationStartScales[i];
        }

        _collectAnimationTargets = Array.Empty<Transform>();
        _collectAnimationStartPositions = Array.Empty<Vector3>();
        _collectAnimationStartRotations = Array.Empty<Quaternion>();
        _collectAnimationStartScales = Array.Empty<Vector3>();
    }

    private IEnumerator PlayCollectVisualFeedbackRoutine()
    {
        float safeDuration = Mathf.Max(0.05f, collectAnimationDuration);
        float safeScaleMultiplier = Mathf.Max(1f, collectScaleMultiplier);
        float rotationDegrees = 360f * Mathf.Max(0f, collectRotationTurns);

        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float wave = Mathf.Sin(t * Mathf.PI);
            float jumpOffset = Mathf.Max(0f, collectJumpHeight) * wave;
            float scaleFactor = Mathf.LerpUnclamped(1f, safeScaleMultiplier, wave);
            Quaternion rotationOffset = Quaternion.Euler(0f, rotationDegrees * t, 0f);

            for (int i = 0; i < _collectAnimationTargets.Length; i++)
            {
                Transform target = _collectAnimationTargets[i];
                if (target == null)
                    continue;

                target.localPosition = _collectAnimationStartPositions[i] + Vector3.up * jumpOffset;
                target.localRotation = _collectAnimationStartRotations[i] * rotationOffset;
                target.localScale = _collectAnimationStartScales[i] * scaleFactor;
            }

            yield return null;
        }

        RestoreCollectAnimationState();
        _collectAnimationRoutine = null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(slotId))
            slotId = Guid.NewGuid().ToString("N");
    }

    [ContextMenu("Generate New Slot Id")]
    private void GenerateNewSlotId()
    {
        slotId = Guid.NewGuid().ToString("N");
    }
#endif
}
