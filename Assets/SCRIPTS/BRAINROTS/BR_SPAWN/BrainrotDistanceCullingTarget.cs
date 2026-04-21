using System.Collections.Generic;
using UnityEngine;

public sealed class BrainrotDistanceCullingTarget : MonoBehaviour
{
    private static readonly List<BrainrotDistanceCullingTarget> ActiveTargetsInternal = new();
    public static IReadOnlyList<BrainrotDistanceCullingTarget> ActiveTargets => ActiveTargetsInternal;

    [Header("Links")]
    [SerializeField] private Interactable interactable;
    [SerializeField] private IdleTween idleTween;
    [SerializeField] private GameObject worldUiRoot;

    [Header("Visual")]
    [SerializeField] private Renderer[] visualRenderers;

    private bool _visualVisible = true;
    private bool _uiVisible = true;
    private bool _stateInitialized;
    private bool _registeredInActiveList;

    public Transform CachedTransform { get; private set; }
    public bool IsVisualVisible => _visualVisible;
    public bool IsUiVisible => _uiVisible;
    public Interactable Interactable => interactable;

    private void Awake()
    {
        CachedTransform = transform;
        AutoWireIfNeeded();
        RefreshInitialVisibilityFlags();
        _stateInitialized = true;
    }

    private void OnEnable()
    {
        if (!_registeredInActiveList)
        {
            ActiveTargetsInternal.Add(this);
            _registeredInActiveList = true;
        }
    }

    private void OnDisable()
    {
        if (!_registeredInActiveList)
            return;

        ActiveTargetsInternal.Remove(this);
        _registeredInActiveList = false;
    }

    public void Configure(GameObject uiRoot)
    {
        worldUiRoot = uiRoot;
        AutoWireIfNeeded();
        idleTween?.RefreshNow();
        if (!_stateInitialized)
        {
            RefreshInitialVisibilityFlags();
            _stateInitialized = true;
        }
        ApplyCurrentStateToBoundObjects();
    }

    public void Configure(GameObject uiRoot, Renderer[] customVisualRenderers, IdleTween customIdleTween = null, Interactable customInteractable = null)
    {
        worldUiRoot = uiRoot;
        visualRenderers = customVisualRenderers ?? System.Array.Empty<Renderer>();

        if (customIdleTween != null)
            idleTween = customIdleTween;

        if (customInteractable != null)
            interactable = customInteractable;

        AutoWireIfNeeded();
        idleTween?.RefreshNow();
        if (!_stateInitialized)
        {
            RefreshInitialVisibilityFlags();
            _stateInitialized = true;
        }
        ApplyCurrentStateToBoundObjects();
    }

    public void SetVisualVisible(bool visible)
    {
        if (_visualVisible == visible)
            return;

        _visualVisible = visible;

        if (idleTween != null)
        {
            if (visible)
                idleTween.RefreshNow();

            idleTween.enabled = visible;
        }

        if (visualRenderers == null)
            return;

        for (int i = 0; i < visualRenderers.Length; i++)
        {
            Renderer r = visualRenderers[i];
            if (r == null)
                continue;

            r.enabled = visible;
        }
    }

    public void SetUiVisible(bool visible)
    {
        if (_uiVisible == visible)
            return;

        _uiVisible = visible;

        if (worldUiRoot == null)
            return;

        if (worldUiRoot.activeSelf != visible)
            worldUiRoot.SetActive(visible);
    }

    public void RebindUiRoot(GameObject uiRoot)
    {
        worldUiRoot = uiRoot;
        ApplyCurrentStateToBoundObjects();
    }

    public void RebindVisualRenderers(Renderer[] customVisualRenderers)
    {
        visualRenderers = customVisualRenderers ?? System.Array.Empty<Renderer>();
        ApplyCurrentStateToBoundObjects();
    }

    private void AutoWireIfNeeded()
    {
        if (interactable == null)
            interactable = GetComponent<Interactable>();

        if (idleTween == null)
            idleTween = GetComponentInChildren<IdleTween>(true);

        if (visualRenderers == null || visualRenderers.Length == 0)
            CollectVisualRenderersExcludingUi();
    }

    private void CollectVisualRenderersExcludingUi()
    {
        Renderer[] all = GetComponentsInChildren<Renderer>(true);
        if (all == null || all.Length == 0)
        {
            visualRenderers = System.Array.Empty<Renderer>();
            return;
        }

        if (worldUiRoot == null)
        {
            visualRenderers = all;
            return;
        }

        Transform uiTransform = worldUiRoot.transform;
        List<Renderer> filtered = new(all.Length);

        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null)
                continue;

            if (r.transform.IsChildOf(uiTransform))
                continue;

            filtered.Add(r);
        }

        visualRenderers = filtered.ToArray();
    }

    private void RefreshInitialVisibilityFlags()
    {
        _visualVisible = AreAnyVisualRenderersEnabled();
        _uiVisible = worldUiRoot == null || worldUiRoot.activeSelf;
    }

    private void ApplyCurrentStateToBoundObjects()
    {
        if (worldUiRoot != null && worldUiRoot.activeSelf != _uiVisible)
            worldUiRoot.SetActive(_uiVisible);

        if (idleTween != null)
        {
            idleTween.RefreshNow();
            idleTween.enabled = _visualVisible;
        }

        if (visualRenderers == null)
            return;

        for (int i = 0; i < visualRenderers.Length; i++)
        {
            Renderer r = visualRenderers[i];
            if (r == null)
                continue;

            r.enabled = _visualVisible;
        }
    }

    private bool AreAnyVisualRenderersEnabled()
    {
        if (visualRenderers == null || visualRenderers.Length == 0)
            return true;

        for (int i = 0; i < visualRenderers.Length; i++)
        {
            Renderer r = visualRenderers[i];
            if (r != null && r.enabled)
                return true;
        }

        return false;
    }
}
