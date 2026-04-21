using UnityEngine;

public sealed class BrainrotDistanceCullingSystem : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Transform playerTarget;
    [SerializeField] private bool autoUseSelfAsPlayer = true;
    [SerializeField] private bool ignoreVerticalDistance = true;
    [SerializeField] private PlayerInteractor playerInteractor;
    [SerializeField] private bool autoFindInteractor = true;
    [SerializeField] private bool keepCurrentInteractableAlwaysVisible = true;

    [Header("Update")]
    [SerializeField] private float tickInterval = 0.1f;
    [SerializeField] private int maxTargetsPerTick = 40;

    [Header("UI Distance")]
    [SerializeField] private float uiShowDistance = 22f;
    [SerializeField] private float uiHideDistance = 28f;

    [Header("Visual Distance")]
    [SerializeField] private float visualShowDistance = 55f;
    [SerializeField] private float visualHideDistance = 70f;

    private float _nextTickTime;
    private int _cursor;
    private float _uiShowSqr;
    private float _uiHideSqr;
    private float _visualShowSqr;
    private float _visualHideSqr;

    private void Awake()
    {
        if (autoUseSelfAsPlayer && playerTarget == null)
            playerTarget = transform;

        if (autoFindInteractor && playerInteractor == null)
            playerInteractor = GetComponent<PlayerInteractor>();

        SanitizeDistances();
    }

    private void Start()
    {
        RefreshAllNow();
    }

    private void Update()
    {
        if (playerTarget == null)
            return;

        if (Time.time < _nextTickTime)
            return;

        _nextTickTime = Time.time + Mathf.Max(0.02f, tickInterval);
        TickPartial();
    }

    [ContextMenu("Refresh All Now")]
    public void RefreshAllNow()
    {
        if (playerTarget == null)
            return;

        var targets = BrainrotDistanceCullingTarget.ActiveTargets;
        for (int i = 0; i < targets.Count; i++)
            EvaluateTarget(targets[i]);
    }

    private void TickPartial()
    {
        var targets = BrainrotDistanceCullingTarget.ActiveTargets;
        int count = targets.Count;
        if (count <= 0)
            return;

        int toProcess = Mathf.Clamp(maxTargetsPerTick, 1, count);

        for (int i = 0; i < toProcess; i++)
        {
            if (_cursor >= count)
                _cursor = 0;

            BrainrotDistanceCullingTarget target = targets[_cursor];
            _cursor++;

            EvaluateTarget(target);
        }
    }

    private void EvaluateTarget(BrainrotDistanceCullingTarget target)
    {
        if (target == null || target.CachedTransform == null)
            return;

        if (keepCurrentInteractableAlwaysVisible && IsCurrentInteractableTarget(target))
        {
            target.SetVisualVisible(true);
            target.SetUiVisible(true);
            return;
        }

        Vector3 delta = target.CachedTransform.position - playerTarget.position;
        if (ignoreVerticalDistance)
            delta.y = 0f;

        float sqrDistance = delta.sqrMagnitude;

        bool shouldShowVisual = target.IsVisualVisible
            ? sqrDistance <= _visualHideSqr
            : sqrDistance <= _visualShowSqr;

        target.SetVisualVisible(shouldShowVisual);

        bool shouldShowUi = shouldShowVisual && (target.IsUiVisible
            ? sqrDistance <= _uiHideSqr
            : sqrDistance <= _uiShowSqr);

        target.SetUiVisible(shouldShowUi);
    }

    private bool IsCurrentInteractableTarget(BrainrotDistanceCullingTarget target)
    {
        if (playerInteractor == null)
            return false;

        Interactable current = playerInteractor.Current;
        if (current == null)
            return false;

        return target.Interactable == current;
    }

    private void SanitizeDistances()
    {
        uiShowDistance = Mathf.Max(0f, uiShowDistance);
        uiHideDistance = Mathf.Max(uiShowDistance, uiHideDistance);

        visualShowDistance = Mathf.Max(0f, visualShowDistance);
        visualHideDistance = Mathf.Max(visualShowDistance, visualHideDistance);

        _uiShowSqr = uiShowDistance * uiShowDistance;
        _uiHideSqr = uiHideDistance * uiHideDistance;
        _visualShowSqr = visualShowDistance * visualShowDistance;
        _visualHideSqr = visualHideDistance * visualHideDistance;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        SanitizeDistances();
    }
#endif
}
