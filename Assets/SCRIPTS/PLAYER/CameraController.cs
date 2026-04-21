using UnityEngine;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.7f, 0f);

    [Header("Input Actions")]
    [SerializeField] private InputActionReference look; // Mouse Delta
    [SerializeField] private InputActionReference aim;  // RMB
    [SerializeField] private InputActionReference zoom; // Mouse Scroll (Vector2)

    [Header("Settings")]
    [SerializeField] private float sensitivity = 0.12f;
    [SerializeField] private float minPitch = -70f;
    [SerializeField] private float maxPitch = 70f;

    [SerializeField] private float distance = 7f;
    [SerializeField] private float minDistance = 3f;
    [SerializeField] private float maxDistance = 12f;
    [SerializeField] private float zoomSpeed = 2.0f;

    [Header("Mobile Override")]
    [SerializeField] private bool mobileInputOverride;
    [SerializeField] private float mobileLookSensitivity = 0.14f;

    [Header("Smoothing")]
    [SerializeField] private float positionLerp = 18f;

    [Header("Collision")]
    [SerializeField] private bool useCollision = true;
    [SerializeField] private LayerMask collisionMask = ~0;     // какие слои считаем стенами
    [SerializeField] private float collisionRadius = 0.25f;    // "толщина" камеры
    [SerializeField] private float collisionPadding = 0.05f;   // отступ от стены
    [SerializeField] private float minCollisionDistance = 0.6f; // не подпускать камеру слишком близко к pivot
    [SerializeField] private bool enforceMinDistanceToTarget = true;
    [SerializeField] private bool useSmartSlide = true;
    [SerializeField] private int slideSearchSteps = 10;
    [SerializeField] private float slideAngleStep = 6f;
    [SerializeField] private float slideVerticalFactor = 0.65f;
    [SerializeField] private float slideHistoryWeight = 0.3f;

    [Header("Collision Smoothing")]
    [SerializeField] private float collisionDirectionLerp = 22f;
    [SerializeField] private float collisionDistanceLerp = 26f;

    private float _yaw;
    private float _pitch;
    private bool _collisionResolvedInitialized;
    private Vector3 _collisionResolvedDir = Vector3.back;
    private float _collisionResolvedDist = 7f;
    private bool _hasLastSlideDir;
    private Vector3 _lastSlideDir = Vector3.back;
    private readonly RaycastHit[] _castHits = new RaycastHit[32];
    private Vector2 _mobileLookDelta;
    private float _mobileZoomInput;

    public float Yaw => _yaw;

    public void SetMobileLookDelta(Vector2 lookDelta, bool enabled)
    {
        mobileInputOverride = enabled;
        _mobileLookDelta = lookDelta;
    }

    public void AddMobileZoomInput(float zoomDelta)
    {
        _mobileZoomInput += zoomDelta;
    }

    private void OnEnable()
    {
        look?.action.Enable();
        aim?.action.Enable();
        zoom?.action.Enable();
    }

    private void OnDisable()
    {
        look?.action.Disable();
        aim?.action.Disable();
        zoom?.action.Disable();
        UnlockCursor();
    }

    private void LateUpdate()
    {
        if (!target) return;

        if (GameplayInputBlocker.IsBlocked)
        {
            _mobileLookDelta = Vector2.zero;
            _mobileZoomInput = 0f;
            UnlockCursor();
            return;
        }

        float zoomInputY = ReadZoomInputY();
        if (Mathf.Abs(zoomInputY) > 0.001f)
        {
            distance -= zoomInputY * zoomSpeed * Time.unscaledDeltaTime * 10f;
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
        }

        if (mobileInputOverride)
        {
            UnlockCursor();
            Vector2 delta = _mobileLookDelta * mobileLookSensitivity;
            _yaw += delta.x;
            _pitch -= delta.y;
            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            _mobileLookDelta = Vector2.zero;
        }
        else
        {
            bool aiming = aim != null && aim.action.IsPressed();
            if (aiming)
            {
                LockCursor();

                Vector2 lookDelta = look != null ? look.action.ReadValue<Vector2>() : Vector2.zero;
                Vector2 delta = lookDelta * sensitivity;
                _yaw += delta.x;
                _pitch -= delta.y;
                _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            }
            else
            {
                UnlockCursor();
            }
        }

        Vector3 pivot = target.position + targetOffset;

        Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 desiredPos = pivot + rot * new Vector3(0f, 0f, -distance);

        desiredPos = ApplyCollision(pivot, desiredPos);

        // smooth follow
        transform.position = Vector3.Lerp(transform.position, desiredPos, positionLerp * Time.deltaTime);
        transform.rotation = Quaternion.LookRotation((pivot - transform.position).normalized, Vector3.up);
    }

    private Vector3 ApplyCollision(Vector3 pivot, Vector3 desiredCamPos)
    {
        if (!useCollision)
        {
            Vector3 raw = desiredCamPos - pivot;
            return SmoothResolvedCollision(pivot, raw);
        }

        Vector3 to = desiredCamPos - pivot;
        float desiredLen = to.magnitude;
        if (desiredLen <= 0.001f)
            return desiredCamPos;

        Vector3 desiredDir = to / desiredLen;
        float minDist = Mathf.Max(0.2f, minCollisionDistance);
        float maxDistOnDesiredRay = GetMaxDistanceAlongRay(pivot, desiredDir, desiredLen);

        // Fully clear: keep desired position.
        if (maxDistOnDesiredRay >= desiredLen)
        {
            _hasLastSlideDir = false;
            return SmoothResolvedCollision(pivot, desiredDir * desiredLen);
        }

        // Blocked, but still can keep minimum target distance on the same ray.
        if (!enforceMinDistanceToTarget || maxDistOnDesiredRay >= minDist)
        {
            _hasLastSlideDir = false;
            return SmoothResolvedCollision(pivot, desiredDir * maxDistOnDesiredRay);
        }

        // Try sliding around obstacle to preserve min distance without clipping.
        if (useSmartSlide && TryFindSlidePosition(pivot, desiredDir, desiredLen, minDist, out Vector3 slidePos))
        {
            Vector3 slideDir = slidePos - pivot;
            if (slideDir.sqrMagnitude > 0.0001f)
            {
                _lastSlideDir = slideDir.normalized;
                _hasLastSlideDir = true;
            }

            return SmoothResolvedCollision(pivot, slideDir);
        }

        // Fallback: stay on obstacle-safe distance (no wall peek).
        _hasLastSlideDir = false;
        return SmoothResolvedCollision(pivot, desiredDir * maxDistOnDesiredRay);
    }

    private float GetMaxDistanceAlongRay(Vector3 origin, Vector3 dir, float castDistance)
    {
        float len = Mathf.Max(0.2f, castDistance);
        if (TryGetNearestObstacleHit(origin, dir, len, out RaycastHit hit))
        {
            return Mathf.Max(0.2f, hit.distance - collisionPadding);
        }

        return len;
    }

    private bool TryFindSlidePosition(
        Vector3 pivot,
        Vector3 desiredDir,
        float desiredLen,
        float minDist,
        out Vector3 resultPos)
    {
        resultPos = default;

        int steps = Mathf.Max(1, slideSearchSteps);
        float stepAngle = Mathf.Max(1f, slideAngleStep);
        float verticalFactor = Mathf.Clamp(slideVerticalFactor, 0f, 1.5f);

        Vector3 upAxis = Vector3.up;
        Vector3 rightAxis = Vector3.Cross(upAxis, desiredDir);
        if (rightAxis.sqrMagnitude < 0.0001f)
            rightAxis = transform.right;
        rightAxis.Normalize();

        Vector3 currentDir = transform.position - pivot;
        if (currentDir.sqrMagnitude > 0.0001f)
            currentDir.Normalize();
        else
            currentDir = desiredDir;

        bool found = false;
        float bestScore = float.NegativeInfinity;
        float bestDist = 0f;
        Vector3 bestDir = desiredDir;

        bool TryCandidate(Vector3 candidateDir)
        {
            candidateDir.Normalize();
            float allowed = GetMaxDistanceAlongRay(pivot, candidateDir, desiredLen);
            if (allowed < minDist)
                return false;

            float dist = Mathf.Min(desiredLen, allowed);
            float score =
                Vector3.Dot(candidateDir, desiredDir) * 0.75f +
                Vector3.Dot(candidateDir, currentDir) * 0.20f +
                (dist / Mathf.Max(0.2f, desiredLen)) * 0.05f;
            if (_hasLastSlideDir)
                score += Vector3.Dot(candidateDir, _lastSlideDir) * Mathf.Max(0f, slideHistoryWeight);

            if (!found || score > bestScore)
            {
                found = true;
                bestScore = score;
                bestDist = dist;
                bestDir = candidateDir;
            }

            return true;
        }

        for (int i = 1; i <= steps; i++)
        {
            float yaw = i * stepAngle;
            float pitch = yaw * verticalFactor;

            // Horizontal slide around corners.
            TryCandidate(Quaternion.AngleAxis(yaw, upAxis) * desiredDir);
            TryCandidate(Quaternion.AngleAxis(-yaw, upAxis) * desiredDir);

            // Vertical alternatives for tight indoor geometry.
            TryCandidate(Quaternion.AngleAxis(pitch, rightAxis) * desiredDir);
            TryCandidate(Quaternion.AngleAxis(-pitch, rightAxis) * desiredDir);

            // Diagonals.
            Vector3 yawLeft = Quaternion.AngleAxis(yaw, upAxis) * desiredDir;
            Vector3 yawRight = Quaternion.AngleAxis(-yaw, upAxis) * desiredDir;
            TryCandidate(Quaternion.AngleAxis(pitch, rightAxis) * yawLeft);
            TryCandidate(Quaternion.AngleAxis(-pitch, rightAxis) * yawLeft);
            TryCandidate(Quaternion.AngleAxis(pitch, rightAxis) * yawRight);
            TryCandidate(Quaternion.AngleAxis(-pitch, rightAxis) * yawRight);
        }

        if (!found)
            return false;

        resultPos = pivot + bestDir * bestDist;
        return true;
    }

    private bool TryGetNearestObstacleHit(Vector3 origin, Vector3 dir, float len, out RaycastHit nearestHit)
    {
        nearestHit = default;

        int count = Physics.SphereCastNonAlloc(
            origin,
            collisionRadius,
            dir,
            _castHits,
            len,
            collisionMask,
            QueryTriggerInteraction.Ignore);

        if (count <= 0)
            return false;

        bool found = false;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = _castHits[i];
            Collider col = hit.collider;
            if (col == null)
                continue;
            if (ShouldIgnoreCollision(col))
                continue;
            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                nearestHit = hit;
                found = true;
            }
        }

        return found;
    }

    private bool ShouldIgnoreCollision(Collider col)
    {
        if (target == null || col == null)
            return false;

        Transform colTransform = col.transform;
        return colTransform == target || colTransform.IsChildOf(target) || target.IsChildOf(colTransform);
    }

    private Vector3 SmoothResolvedCollision(Vector3 pivot, Vector3 rawOffset)
    {
        float rawDist = rawOffset.magnitude;
        if (rawDist <= 0.001f)
            return pivot;

        Vector3 rawDir = rawOffset / rawDist;

        if (!_collisionResolvedInitialized)
        {
            _collisionResolvedInitialized = true;
            _collisionResolvedDir = rawDir;
            _collisionResolvedDist = rawDist;
            return pivot + rawOffset;
        }

        float dt = Mathf.Max(0f, Time.deltaTime);
        float dirT = 1f - Mathf.Exp(-Mathf.Max(0f, collisionDirectionLerp) * dt);
        float distT = 1f - Mathf.Exp(-Mathf.Max(0f, collisionDistanceLerp) * dt);

        _collisionResolvedDir = Vector3.Slerp(_collisionResolvedDir, rawDir, dirT);
        _collisionResolvedDist = Mathf.Lerp(_collisionResolvedDist, rawDist, distT);

        return pivot + _collisionResolvedDir * _collisionResolvedDist;
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private static void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (Mouse.current == null)
            return;

        Mouse.current.WarpCursorPosition(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
    }

    private float ReadZoomInputY()
    {
        if (mobileInputOverride)
        {
            float zoomDelta = _mobileZoomInput;
            _mobileZoomInput = 0f;
            return zoomDelta;
        }

        if (zoom == null)
            return 0f;

        return zoom.action.ReadValue<Vector2>().y;
    }
}
