using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UIHideTargetsOnEnable : MonoBehaviour
{
    [Header("Hide On Open")]
    [SerializeField] private GameObject[] targets;
    [SerializeField] private bool restoreWhenDisabled = true;

    [Header("Scale Animation")]
    [SerializeField] private Transform scaleTarget;
    [SerializeField] private bool animateOnEnable = true;
    [SerializeField] private bool animateOnClose = true;
    [SerializeField] private float openDuration = 0.18f;
    [SerializeField] private float closeDuration = 0.14f;
    [SerializeField] private bool useUnscaledTime = true;

    private static readonly Dictionary<GameObject, HideEntry> HideEntries = new Dictionary<GameObject, HideEntry>(64);

    private readonly List<GameObject> _appliedTargets = new List<GameObject>(16);
    private bool _isApplied;
    private bool _scaleInitialized;
    private Vector3 _shownScale;
    private Coroutine _scaleRoutine;

    private sealed class HideEntry
    {
        public int count;
        public bool wasActiveBeforeHide;
    }

    private void Awake()
    {
        EnsureScaleInitialized();
    }

    private void OnEnable()
    {
        ApplyHideRequests();

        if (!Application.isPlaying)
            return;

        PlayOpenAnimation();
    }

    private void OnDisable()
    {
        StopScaleAnimation();

        if (_scaleInitialized && scaleTarget != null)
            scaleTarget.localScale = _shownScale;

        if (!restoreWhenDisabled)
            return;

        ReleaseHideRequests();
    }

    public void ShowAnimated()
    {
        EnsureScaleInitialized();

        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
            return;
        }

        PlayOpenAnimation();
    }

    public void CloseAnimated()
    {
        EnsureScaleInitialized();

        if (!gameObject.activeInHierarchy)
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);

            return;
        }

        if (!animateOnClose || closeDuration <= 0f || scaleTarget == null)
        {
            gameObject.SetActive(false);
            return;
        }

        StopScaleAnimation();
        _scaleRoutine = StartCoroutine(AnimateScaleRoutine(
            scaleTarget.localScale,
            Vector3.zero,
            closeDuration,
            () => gameObject.SetActive(false)));
    }

    public void ApplyHideRequests()
    {
        if (_isApplied)
            return;

        _appliedTargets.Clear();

        if (targets != null)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                GameObject target = targets[i];
                if (!IsTargetValid(target))
                    continue;

                RequestHide(target);
                _appliedTargets.Add(target);
            }
        }

        _isApplied = true;
    }

    public void ReleaseHideRequests()
    {
        if (!_isApplied)
            return;

        for (int i = 0; i < _appliedTargets.Count; i++)
        {
            GameObject target = _appliedTargets[i];
            ReleaseHide(target);
        }

        _appliedTargets.Clear();
        _isApplied = false;
    }

    private bool IsTargetValid(GameObject target)
    {
        if (target == null)
            return false;

        if (target == gameObject)
        {
            Debug.LogWarning("UIHideTargetsOnEnable: target equals current object, skipped.", this);
            return false;
        }

        return true;
    }

    private static void RequestHide(GameObject target)
    {
        if (target == null)
            return;

        if (!HideEntries.TryGetValue(target, out HideEntry entry))
        {
            entry = new HideEntry
            {
                count = 0,
                wasActiveBeforeHide = target.activeSelf
            };

            HideEntries.Add(target, entry);
        }

        entry.count++;

        if (entry.count == 1 && entry.wasActiveBeforeHide)
            target.SetActive(false);
    }

    private static void ReleaseHide(GameObject target)
    {
        if (target == null)
            return;

        if (!HideEntries.TryGetValue(target, out HideEntry entry))
            return;

        entry.count--;
        if (entry.count > 0)
            return;

        HideEntries.Remove(target);
        if (entry.wasActiveBeforeHide)
            target.SetActive(true);
    }

    private void EnsureScaleInitialized()
    {
        if (_scaleInitialized)
            return;

        if (scaleTarget == null)
            scaleTarget = transform;

        _shownScale = scaleTarget != null ? scaleTarget.localScale : Vector3.one;
        _scaleInitialized = true;
    }

    private void PlayOpenAnimation()
    {
        EnsureScaleInitialized();

        if (!animateOnEnable || openDuration <= 0f || scaleTarget == null)
        {
            if (scaleTarget != null)
                scaleTarget.localScale = _shownScale;

            return;
        }

        StopScaleAnimation();
        scaleTarget.localScale = Vector3.zero;
        _scaleRoutine = StartCoroutine(AnimateScaleRoutine(Vector3.zero, _shownScale, openDuration, null));
    }

    private void StopScaleAnimation()
    {
        if (_scaleRoutine == null)
            return;

        StopCoroutine(_scaleRoutine);
        _scaleRoutine = null;
    }

    private System.Collections.IEnumerator AnimateScaleRoutine(
        Vector3 from,
        Vector3 to,
        float duration,
        System.Action onCompleted)
    {
        if (scaleTarget == null)
        {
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
        _scaleRoutine = null;
        onCompleted?.Invoke();
    }
}
