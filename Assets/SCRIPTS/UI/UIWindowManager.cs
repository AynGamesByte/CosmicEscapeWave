using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UIWindowManager : MonoBehaviour
{
    [Serializable]
    private sealed class ManagedWindow
    {
        public GameObject root;
        public Transform scaleTarget;

        [NonSerialized] public bool shownScaleCached;
        [NonSerialized] public Vector3 shownScale;
    }

    [Serializable]
    private sealed class DefaultPanel
    {
        public GameObject root;
        public Transform scaleTarget;
        [NonSerialized] public bool cachedInitialState;
        [NonSerialized] public bool initiallyActive;
        [NonSerialized] public bool shownScaleCached;
        [NonSerialized] public Vector3 shownScale;
    }

    public static UIWindowManager Instance { get; private set; }

    [Header("Managed Windows")]
    [SerializeField] private ManagedWindow[] windows;

    [Header("Panels Visible Only When No Window Is Open")]
    [SerializeField] private DefaultPanel[] defaultPanels;

    [Header("Scale Animation")]
    [SerializeField] private bool animateOnOpen = true;
    [SerializeField] private bool animateOnClose = true;
    [SerializeField] private float openDuration = 0.18f;
    [SerializeField] private float closeDuration = 0.14f;
    [SerializeField] private bool useUnscaledTime = true;

    private readonly Dictionary<GameObject, Coroutine> runningAnimations = new Dictionary<GameObject, Coroutine>(32);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[UIWindowManager] Duplicate instance found. Keeping the first one.", this);
            enabled = false;
            return;
        }

        Instance = this;
        CacheShownScales();
        CacheDefaultPanelsState();
        RefreshDefaultPanelsVisibility(immediate: true);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public static bool TryOpen(GameObject windowRoot)
    {
        return Instance != null && Instance.OpenWindow(windowRoot);
    }

    public static bool TryClose(GameObject windowRoot, bool immediate = false)
    {
        return Instance != null && Instance.CloseWindow(windowRoot, immediate);
    }

    public bool OpenWindow(GameObject windowRoot)
    {
        ManagedWindow entry = FindEntry(windowRoot);
        if (entry == null || entry.root == null)
            return false;

        CacheShownScale(entry);

        for (int i = 0; i < windows.Length; i++)
        {
            ManagedWindow other = windows[i];
            if (other == null || other.root == null || other.root == entry.root)
                continue;

            CloseEntry(other, immediate: false);
        }

        OpenEntry(entry);
        RefreshDefaultPanelsVisibility();
        return true;
    }

    public bool CloseWindow(GameObject windowRoot, bool immediate)
    {
        ManagedWindow entry = FindEntry(windowRoot);
        if (entry == null || entry.root == null)
            return false;

        CacheShownScale(entry);
        CloseEntry(entry, immediate);
        return true;
    }

    private ManagedWindow FindEntry(GameObject windowRoot)
    {
        if (windowRoot == null || windows == null)
            return null;

        for (int i = 0; i < windows.Length; i++)
        {
            ManagedWindow entry = windows[i];
            if (entry != null && IsMatchingWindowRoot(entry.root, windowRoot))
                return entry;
        }

        return null;
    }

    private static bool IsMatchingWindowRoot(GameObject registeredRoot, GameObject requestedRoot)
    {
        if (registeredRoot == null || requestedRoot == null)
            return false;

        if (registeredRoot == requestedRoot)
            return true;

        Transform registeredTransform = registeredRoot.transform;
        Transform requestedTransform = requestedRoot.transform;

        // Allow either the controller/root object or its inner panel object to address
        // the same managed window. This keeps scene wiring simple across different UI setups.
        return registeredTransform.IsChildOf(requestedTransform) ||
               requestedTransform.IsChildOf(registeredTransform);
    }

    private void CacheShownScales()
    {
        if (windows == null)
            return;

        for (int i = 0; i < windows.Length; i++)
            CacheShownScale(windows[i]);
    }

    private void CacheDefaultPanelsState()
    {
        if (defaultPanels == null)
            return;

        for (int i = 0; i < defaultPanels.Length; i++)
        {
            DefaultPanel entry = defaultPanels[i];
            if (entry == null || entry.cachedInitialState || entry.root == null)
                continue;

            entry.initiallyActive = entry.root.activeSelf;
            entry.cachedInitialState = true;
        }
    }

    private void CacheShownScale(ManagedWindow entry)
    {
        if (entry == null || entry.shownScaleCached)
            return;

        Transform scaleTarget = ResolveScaleTarget(entry);
        entry.shownScale = scaleTarget != null ? scaleTarget.localScale : Vector3.one;
        entry.shownScaleCached = true;
    }

    private Transform ResolveScaleTarget(ManagedWindow entry)
    {
        if (entry == null)
            return null;

        return entry.scaleTarget != null ? entry.scaleTarget : entry.root != null ? entry.root.transform : null;
    }

    private void OpenEntry(ManagedWindow entry)
    {
        GameObject windowRoot = entry.root;
        Transform scaleTarget = ResolveScaleTarget(entry);

        StopAnimation(windowRoot);

        bool wasActive = windowRoot.activeSelf;
        if (!wasActive)
            windowRoot.SetActive(true);

        if (!animateOnOpen || openDuration <= 0f || scaleTarget == null)
        {
            if (scaleTarget != null)
                scaleTarget.localScale = entry.shownScale;

            return;
        }

        if (wasActive && scaleTarget.localScale.sqrMagnitude > 0.0001f)
        {
            scaleTarget.localScale = entry.shownScale;
            return;
        }

        scaleTarget.localScale = Vector3.zero;
        runningAnimations[windowRoot] = StartCoroutine(AnimateScaleRoutine(
            windowRoot,
            scaleTarget,
            Vector3.zero,
            entry.shownScale,
            openDuration,
            null));
    }

    private void CloseEntry(ManagedWindow entry, bool immediate)
    {
        GameObject windowRoot = entry.root;
        Transform scaleTarget = ResolveScaleTarget(entry);

        StopAnimation(windowRoot);

        if (immediate || !windowRoot.activeInHierarchy || !animateOnClose || closeDuration <= 0f || scaleTarget == null)
        {
            windowRoot.SetActive(false);
            if (scaleTarget != null)
                scaleTarget.localScale = entry.shownScale;

            RefreshDefaultPanelsVisibility();

            return;
        }

        Vector3 fromScale = scaleTarget.localScale;
        runningAnimations[windowRoot] = StartCoroutine(AnimateScaleRoutine(
            windowRoot,
            scaleTarget,
            fromScale,
            Vector3.zero,
            closeDuration,
            () =>
            {
                if (windowRoot != null)
                    windowRoot.SetActive(false);

                if (scaleTarget != null)
                    scaleTarget.localScale = entry.shownScale;

                RefreshDefaultPanelsVisibility();
            }));
    }

    private void RefreshDefaultPanelsVisibility(bool immediate = false)
    {
        CacheDefaultPanelsState();

        if (defaultPanels == null)
            return;

        bool hasOpenManagedWindow = HasAnyManagedWindowOpen();
        for (int i = 0; i < defaultPanels.Length; i++)
        {
            DefaultPanel entry = defaultPanels[i];
            if (entry == null || entry.root == null)
                continue;

            bool shouldBeActive = !hasOpenManagedWindow && (!entry.cachedInitialState || entry.initiallyActive);
            SetDefaultPanelVisible(entry, shouldBeActive, immediate);
        }
    }

    private bool HasAnyManagedWindowOpen()
    {
        if (windows == null)
            return false;

        for (int i = 0; i < windows.Length; i++)
        {
            ManagedWindow entry = windows[i];
            if (entry != null && entry.root != null && entry.root.activeSelf)
                return true;
        }

        return false;
    }

    private void SetDefaultPanelVisible(DefaultPanel entry, bool visible, bool immediate)
    {
        if (entry == null || entry.root == null)
            return;

        CacheDefaultPanelScale(entry);

        GameObject panelRoot = entry.root;
        Transform scaleTarget = ResolveScaleTarget(entry);

        if (visible)
        {
            StopAnimation(panelRoot);

            bool wasActive = panelRoot.activeSelf;
            if (!wasActive)
                panelRoot.SetActive(true);

            if (immediate || !animateOnOpen || openDuration <= 0f || scaleTarget == null)
            {
                if (scaleTarget != null)
                    scaleTarget.localScale = entry.shownScale;

                return;
            }

            if (wasActive && scaleTarget.localScale.sqrMagnitude > 0.0001f)
            {
                scaleTarget.localScale = entry.shownScale;
                return;
            }

            scaleTarget.localScale = Vector3.zero;
            runningAnimations[panelRoot] = StartCoroutine(AnimateScaleRoutine(
                panelRoot,
                scaleTarget,
                Vector3.zero,
                entry.shownScale,
                openDuration,
                null));
            return;
        }

        StopAnimation(panelRoot);

        if (immediate || !panelRoot.activeInHierarchy || !animateOnClose || closeDuration <= 0f || scaleTarget == null)
        {
            panelRoot.SetActive(false);
            if (scaleTarget != null)
                scaleTarget.localScale = entry.shownScale;

            return;
        }

        Vector3 fromScale = scaleTarget.localScale;
        runningAnimations[panelRoot] = StartCoroutine(AnimateScaleRoutine(
            panelRoot,
            scaleTarget,
            fromScale,
            Vector3.zero,
            closeDuration,
            () =>
            {
                if (panelRoot != null)
                    panelRoot.SetActive(false);

                if (scaleTarget != null)
                    scaleTarget.localScale = entry.shownScale;
            }));
    }

    private void CacheDefaultPanelScale(DefaultPanel entry)
    {
        if (entry == null || entry.shownScaleCached)
            return;

        Transform scaleTarget = ResolveScaleTarget(entry);
        entry.shownScale = scaleTarget != null ? scaleTarget.localScale : Vector3.one;
        entry.shownScaleCached = true;
    }

    private Transform ResolveScaleTarget(DefaultPanel entry)
    {
        if (entry == null)
            return null;

        return entry.scaleTarget != null ? entry.scaleTarget : entry.root != null ? entry.root.transform : null;
    }

    private void StopAnimation(GameObject windowRoot)
    {
        if (windowRoot == null)
            return;

        if (!runningAnimations.TryGetValue(windowRoot, out Coroutine routine) || routine == null)
            return;

        StopCoroutine(routine);
        runningAnimations.Remove(windowRoot);
    }

    private IEnumerator AnimateScaleRoutine(
        GameObject windowRoot,
        Transform scaleTarget,
        Vector3 from,
        Vector3 to,
        float duration,
        Action onCompleted)
    {
        if (scaleTarget == null)
        {
            runningAnimations.Remove(windowRoot);
            onCompleted?.Invoke();
            yield break;
        }

        float safeDuration = Mathf.Max(0.0001f, duration);
        float elapsed = 0f;

        while (elapsed < safeDuration)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float easedT = Mathf.SmoothStep(0f, 1f, t);
            scaleTarget.localScale = Vector3.LerpUnclamped(from, to, easedT);
            yield return null;
        }

        scaleTarget.localScale = to;
        runningAnimations.Remove(windowRoot);
        onCompleted?.Invoke();
    }
}
