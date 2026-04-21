using UnityEngine;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(Collider))]
public class GravityPlatformBob : MonoBehaviour
{
    [Header("Idle Bob")]
    [SerializeField] private bool enableBobbing = true;
    [SerializeField] private float bobAmplitude = 0.08f;
    [SerializeField] private float bobSpeed = 1.2f;
    [SerializeField] private bool randomizePhase = true;

    [Header("Cycle Movement")]
    [SerializeField] private bool enableCycleMotion = false;
    [SerializeField] private Vector3 cycleAmplitude = Vector3.zero;
    [SerializeField] private float cycleSpeed = 0.8f;

    [Header("Landing Impact")]
    [SerializeField] private float landingImpact = 0.2f;
    [SerializeField] private float impactDropSpeed = 0.75f;
    [SerializeField] private float landingRetriggerCooldown = 0.1f;
    [SerializeField] private float maxDownOffset = 0.28f;

    [Header("Spring")]
    [SerializeField] private float springStrength = 10f;
    [SerializeField] private float springDamping = 4.5f;

    [Header("Detection")]
    [SerializeField] private CharacterController playerController;
    [SerializeField] private bool autoFindPlayer = true;
    [SerializeField] private float topDetectionTolerance = 0.12f;
    [SerializeField] private float contactReleaseDistance = 1f;
    [SerializeField] private float horizontalPadding = 0.05f;

    public Vector3 FrameDelta { get; private set; }

    private Collider _platformCollider;
    private Vector3 _baseLocalPosition;
    private float _phase;
    private float _impactOffset;
    private float _impactVelocity;
    private float _pendingImpact;
    private float _lastLandingImpactTime = -999f;
    private bool _wasPlayerOnPlatform;
    private Vector3 _lastWorldPosition;

    private void Awake()
    {
        _platformCollider = GetComponent<Collider>();
        _baseLocalPosition = transform.localPosition;
        _phase = randomizePhase ? Random.Range(0f, Mathf.PI * 2f) : 0f;
        _lastWorldPosition = transform.position;
        TryAssignPlayerController();
    }

    private void OnEnable()
    {
        _baseLocalPosition = transform.localPosition;
        _impactOffset = 0f;
        _impactVelocity = 0f;
        _pendingImpact = 0f;
        _wasPlayerOnPlatform = false;
        _lastWorldPosition = transform.position;
        FrameDelta = Vector3.zero;
    }

    private void OnDisable()
    {
        transform.localPosition = _baseLocalPosition;
        _impactOffset = 0f;
        _impactVelocity = 0f;
        _pendingImpact = 0f;
        _wasPlayerOnPlatform = false;
        FrameDelta = Vector3.zero;
    }

    private void OnValidate()
    {
        cycleSpeed = Mathf.Max(0f, cycleSpeed);
        bobAmplitude = Mathf.Max(0f, bobAmplitude);
        bobSpeed = Mathf.Max(0f, bobSpeed);

        landingImpact = Mathf.Max(0f, landingImpact);
        impactDropSpeed = Mathf.Max(0.01f, impactDropSpeed);
        landingRetriggerCooldown = Mathf.Max(0f, landingRetriggerCooldown);
        maxDownOffset = Mathf.Max(0.01f, maxDownOffset);

        springStrength = Mathf.Max(0.01f, springStrength);
        springDamping = Mathf.Max(0f, springDamping);

        topDetectionTolerance = Mathf.Max(0.01f, topDetectionTolerance);
        contactReleaseDistance = Mathf.Max(topDetectionTolerance, contactReleaseDistance);
        horizontalPadding = Mathf.Max(0f, horizontalPadding);
    }

    private void Update()
    {
        TryAssignPlayerController();
        UpdateMotion(Time.deltaTime);

        Vector3 currentWorldPosition = transform.position;
        FrameDelta = currentWorldPosition - _lastWorldPosition;
        _lastWorldPosition = currentWorldPosition;
    }

    private void LateUpdate()
    {
        bool isPlayerOnPlatform = IsPlayerOnPlatform();
        _wasPlayerOnPlatform = isPlayerOnPlatform;
    }

    public void TriggerLandingImpact(float normalizedImpact)
    {
        if (Time.time - _lastLandingImpactTime < landingRetriggerCooldown)
            return;

        normalizedImpact = Mathf.Clamp01(normalizedImpact);

        float impact = Mathf.Lerp(landingImpact * 0.35f, landingImpact, normalizedImpact);
        ApplyImpact(impact);
        _lastLandingImpactTime = Time.time;
    }

    private void UpdateMotion(float deltaTime)
    {
        float safeDeltaTime = Mathf.Max(0.0001f, deltaTime);

        if (_pendingImpact > 0f)
        {
            _impactVelocity = 0f;
            float downStep = Mathf.Min(_pendingImpact, impactDropSpeed * safeDeltaTime);
            _pendingImpact -= downStep;
            _impactOffset = Mathf.Max(_impactOffset - downStep, -maxDownOffset);
        }
        else
        {
            float springAcceleration = (-_impactOffset * springStrength) - (_impactVelocity * springDamping);
            _impactVelocity += springAcceleration * safeDeltaTime;
            _impactOffset += _impactVelocity * safeDeltaTime;
        }

        _impactOffset = Mathf.Clamp(_impactOffset, -maxDownOffset, maxDownOffset * 0.35f);

        float bobOffset = 0f;
        if (enableBobbing && bobAmplitude > 0f && bobSpeed > 0f)
            bobOffset = Mathf.Sin((Time.time * bobSpeed) + _phase) * bobAmplitude;

        Vector3 cycleOffset = Vector3.zero;
        if (enableCycleMotion && cycleSpeed > 0f)
        {
            float cycleT = Mathf.Sin(Time.time * cycleSpeed);
            cycleOffset = cycleAmplitude * cycleT;
        }

        Vector3 localPosition = _baseLocalPosition;
        localPosition += cycleOffset;
        localPosition.y += bobOffset + _impactOffset;
        transform.localPosition = localPosition;
    }

    private void ApplyImpact(float impact)
    {
        if (impact <= 0f)
            return;

        float currentDownOffset = Mathf.Max(0f, -_impactOffset);
        float remainingDownCapacity = Mathf.Max(0f, maxDownOffset - currentDownOffset - _pendingImpact);
        _pendingImpact += Mathf.Min(impact, remainingDownCapacity);
    }

    private void TryAssignPlayerController()
    {
        if (playerController != null || !autoFindPlayer)
            return;

        PlayerController player = FindObjectOfType<PlayerController>();
        if (player != null)
        {
            playerController = player.GetComponent<CharacterController>();
            return;
        }

        playerController = FindObjectOfType<CharacterController>();
    }

    private bool IsPlayerOnPlatform()
    {
        if (_platformCollider == null || playerController == null || !playerController.enabled)
            return false;

        Bounds playerBounds = playerController.bounds;
        Bounds platformBounds = _platformCollider.bounds;

        bool overlapsX = playerBounds.max.x >= platformBounds.min.x - horizontalPadding &&
                         playerBounds.min.x <= platformBounds.max.x + horizontalPadding;
        bool overlapsZ = playerBounds.max.z >= platformBounds.min.z - horizontalPadding &&
                         playerBounds.min.z <= platformBounds.max.z + horizontalPadding;
        if (!overlapsX || !overlapsZ)
            return false;

        float verticalGap = playerBounds.min.y - platformBounds.max.y;
        float maxGap = _wasPlayerOnPlatform ? contactReleaseDistance : topDetectionTolerance;

        return verticalGap >= -topDetectionTolerance && verticalGap <= maxGap;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 baseLocalPosition = Application.isPlaying ? _baseLocalPosition : transform.localPosition;
        Vector3 cycleExtents = new Vector3(Mathf.Abs(cycleAmplitude.x), Mathf.Abs(cycleAmplitude.y), Mathf.Abs(cycleAmplitude.z));
        float maxRange = Mathf.Max(Mathf.Max(cycleExtents.x, cycleExtents.y), Mathf.Max(cycleExtents.z, Mathf.Max(bobAmplitude, maxDownOffset)));
        float markerSize = Mathf.Max(0.04f, maxRange * 0.08f);

        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.parent != null ? transform.parent.localToWorldMatrix : Matrix4x4.identity;

        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(baseLocalPosition, markerSize);

        if (enableCycleMotion && cycleExtents.sqrMagnitude > 0f)
        {
            Gizmos.color = new Color(1f, 0.82f, 0.25f, 0.95f);
            Gizmos.DrawLine(baseLocalPosition - cycleAmplitude, baseLocalPosition + cycleAmplitude);
            Gizmos.DrawWireCube(baseLocalPosition, cycleExtents * 2f);
        }

        if (enableBobbing && bobAmplitude > 0f)
        {
            Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.95f);
            Vector3 bobMin = baseLocalPosition + (Vector3.down * bobAmplitude);
            Vector3 bobMax = baseLocalPosition + (Vector3.up * bobAmplitude);
            Gizmos.DrawLine(bobMin, bobMax);
            Gizmos.DrawWireSphere(bobMin, markerSize * 0.65f);
            Gizmos.DrawWireSphere(bobMax, markerSize * 0.65f);
        }

        if (maxDownOffset > 0f)
        {
            Gizmos.color = new Color(1f, 0.4f, 0.4f, 0.9f);
            Gizmos.DrawLine(baseLocalPosition, baseLocalPosition + (Vector3.down * maxDownOffset));
        }

        Gizmos.matrix = previousMatrix;
    }
}
