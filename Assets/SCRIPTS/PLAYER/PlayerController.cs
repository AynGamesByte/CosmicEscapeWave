using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private CameraController cam;
    [SerializeField] private PlayerStats stats;
    [SerializeField] private PlayerSlowMode slowMode;
    [SerializeField] private bool useMainCameraYawFallback = true;

    [Header("Input Actions")]
    [SerializeField] private InputActionReference move; // Vector2 WASD
    [SerializeField] private InputActionReference jump; // Space

    [Header("Move")]
    [SerializeField] private float baseSpeed = 20f;
    [SerializeField] private float rotationSpeed = 14f;
    [SerializeField] private float maxPetSpeedBonus = 15f;

    [Header("Jump")]
    [SerializeField] private float jumpForce = 10.2f;
    [SerializeField] private float coyoteTime = 0.1f;
    [SerializeField] private float jumpBuffer = 0.14f;

    [Header("Gravity")]
    [SerializeField] private float gravity = -16f;
    [SerializeField] private float fallMultiplier = 1.2f;
    [SerializeField] private float groundedStick = -1.5f;

    [Header("Extra Velocity")]
    [SerializeField] private float externalVelocityDamping = 10f;

    [Header("Moving Platform")]
    [SerializeField] private float platformStickTime = 0.15f;
    [SerializeField] private float platformProbeDistance = 0.35f;
    [SerializeField] private float platformProbeRadiusScale = 0.9f;
    [SerializeField] private float platformHorizontalGrace = 0.1f;
    [SerializeField] private float platformVerticalBelowGrace = 0.2f;
    [SerializeField] private float platformVerticalAboveGrace = 0.5f;

    [Header("Landing Impact")]
    [SerializeField] private float landingImpactMinSpeed = 1.5f;
    [SerializeField] private float landingImpactMaxSpeed = 14f;

    [Header("Mobile Override")]
    [SerializeField] private bool mobileInputOverride;

    private float _airborneStartTime = -999f;
    private bool _wasActuallyAirborne;

    private CharacterController _cc;
    private Vector3 _velocity;
    private Vector3 _moveDirection;
    private Vector3 _externalHorizontalVelocity;

    private GravityPlatformBob _currentGroundPlatform;
    private GravityPlatformBob _platformHitThisFrame;
    private float _currentGroundPlatformUntil;

    private float _lastGroundedTime;
    private float _lastJumpPressedTime;
    private Transform _mainCameraTransform;

    private Vector2 _mobileMoveInput;
    private bool _mobileJumpQueued;
    private bool _mobileJumpHeld;
    private bool _jumpPressedThisFrame;
    private bool _hasExternalVerticalVelocity;
    private float _externalVerticalVelocity;

    private bool _wasGroundedLastFrame;
    private GravityPlatformBob _lastLandingPlatform;
    private float _lastFallSpeedBeforeGrounded;

    // Защелка для повторного импакта на одной и той же платформе
    private bool _landingImpactArmed = true;
    private GravityPlatformBob _armedLandingPlatform;
    private bool _forcedMovementActive;

    public bool IsForcedMovementActive => _forcedMovementActive;
    public bool IsGrounded => _cc != null && _cc.isGrounded;
    public bool IsJumpHeld => _mobileJumpHeld || (jump != null && jump.action != null && jump.action.IsPressed());
    public float VerticalVelocity => _velocity.y;
    public bool CanUseGameplayInput => _cc != null && _cc.enabled && !_forcedMovementActive && !GameplayInputBlocker.IsBlocked;

    public void SetMobileMoveInput(Vector2 input, bool enabled)
    {
        mobileInputOverride = enabled;
        _mobileMoveInput = Vector2.ClampMagnitude(input, 1f);
    }

    public void RequestMobileJump()
    {
        _mobileJumpQueued = true;
    }

    public void SetMobileJumpHeld(bool held)
    {
        _mobileJumpHeld = held;
    }

    public void SetExternalVerticalVelocity(float velocity)
    {
        _externalVerticalVelocity = velocity;
        _hasExternalVerticalVelocity = true;
    }

    public void ClearExternalVerticalVelocity()
    {
        _hasExternalVerticalVelocity = false;
        _externalVerticalVelocity = 0f;
    }

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        if (stats == null) stats = GetComponentInParent<PlayerStats>();
        if (slowMode == null) slowMode = GetComponentInParent<PlayerSlowMode>();
    }

    private void OnEnable()
    {
        move?.action.Enable();
        jump?.action.Enable();
    }

    private void OnDisable()
    {
        move?.action.Disable();
        jump?.action.Disable();
    }

    private void OnValidate()
    {
        jumpForce = Mathf.Max(0.01f, jumpForce);
        coyoteTime = Mathf.Max(0f, coyoteTime);
        jumpBuffer = Mathf.Max(0f, jumpBuffer);
        gravity = -Mathf.Max(0.01f, Mathf.Abs(gravity));
        fallMultiplier = Mathf.Max(0.01f, fallMultiplier);
        groundedStick = -Mathf.Max(0.01f, Mathf.Abs(groundedStick));

        platformStickTime = Mathf.Max(0f, platformStickTime);
        platformProbeDistance = Mathf.Max(0.01f, platformProbeDistance);
        platformProbeRadiusScale = Mathf.Clamp(platformProbeRadiusScale, 0.1f, 1.5f);
        platformHorizontalGrace = Mathf.Max(0f, platformHorizontalGrace);
        platformVerticalBelowGrace = Mathf.Max(0f, platformVerticalBelowGrace);
        platformVerticalAboveGrace = Mathf.Max(0f, platformVerticalAboveGrace);

        landingImpactMinSpeed = Mathf.Max(0f, landingImpactMinSpeed);
        landingImpactMaxSpeed = Mathf.Max(landingImpactMinSpeed + 0.01f, landingImpactMaxSpeed);
    }

    private void Update()
    {
        if (_cc == null || !_cc.enabled)
            return;

        if (_forcedMovementActive)
        {
            ClearBlockedInputState();
            return;
        }

        if (GameplayInputBlocker.IsBlocked)
        {
            ClearBlockedInputState();
            return;
        }

        _jumpPressedThisFrame = ReadJumpPressedThisFrame();

        UpdateGroundedTimers();
        _platformHitThisFrame = null;

        HandleMove();
        HandleJump();

        if (!ApplyExternalVerticalVelocity())
            ApplyGravity();

        UpdateExternalHorizontalVelocity();

        Vector3 carryDelta = GetPlatformCarryDelta();
        if (carryDelta != Vector3.zero)
            _cc.Move(carryDelta);

        _cc.Move((_moveDirection + _velocity + _externalHorizontalVelocity) * Time.deltaTime);
        UpdateCurrentGroundPlatform();

        UpdateLandingImpactArming();
        HandleLandingImpact();
        _wasGroundedLastFrame = _cc.isGrounded;
    }

    private void ClearBlockedInputState()
    {
        _jumpPressedThisFrame = false;
        _mobileJumpQueued = false;
        _mobileJumpHeld = false;
        _moveDirection = Vector3.zero;
        ClearExternalVerticalVelocity();

        _currentGroundPlatform = null;
        _platformHitThisFrame = null;
        _currentGroundPlatformUntil = 0f;

        _landingImpactArmed = true;
        _armedLandingPlatform = null;
    }

    public void BeginForcedMovement()
    {
        _forcedMovementActive = true;
        _jumpPressedThisFrame = false;
        _mobileJumpQueued = false;
        _mobileJumpHeld = false;
        _moveDirection = Vector3.zero;
        _externalHorizontalVelocity = Vector3.zero;
        ClearExternalVerticalVelocity();
        _velocity = Vector3.zero;

        _currentGroundPlatform = null;
        _platformHitThisFrame = null;
        _currentGroundPlatformUntil = 0f;

        _landingImpactArmed = true;
        _armedLandingPlatform = null;
    }

    public void EndForcedMovement()
    {
        _forcedMovementActive = false;
        _jumpPressedThisFrame = false;
        _mobileJumpQueued = false;
        _mobileJumpHeld = false;
        _moveDirection = Vector3.zero;
        _externalHorizontalVelocity = Vector3.zero;
        ClearExternalVerticalVelocity();
        _velocity = Vector3.zero;
        _lastJumpPressedTime = -999f;
    }

    public void MoveForcedTo(Vector3 worldPosition)
    {
        if (_cc == null || !_cc.enabled)
            return;

        Vector3 delta = worldPosition - transform.position;
        if (delta.sqrMagnitude <= 0f)
            return;

        _cc.Move(delta);
    }

    public void SetForcedFacing(Vector3 worldDirection)
    {
        worldDirection.y = 0f;
        if (worldDirection.sqrMagnitude <= 0.0001f)
            return;

        transform.rotation = Quaternion.LookRotation(worldDirection.normalized, Vector3.up);
    }

    private void UpdateGroundedTimers()
    {
        if (!_cc.isGrounded)
        {
            if (!_wasActuallyAirborne)
            {
                _wasActuallyAirborne = true;
                _airborneStartTime = Time.time;
            }

            if (_velocity.y < 0f)
                _lastFallSpeedBeforeGrounded = Mathf.Abs(_velocity.y);
        }
        else
        {
            _lastGroundedTime = Time.time;

            if (_velocity.y < 0f)
                _velocity.y = groundedStick;
        }

        if (_jumpPressedThisFrame)
            _lastJumpPressedTime = Time.time;
    }

    private void HandleMove()
    {
        Vector2 input = ReadMoveInput();
        Vector3 dir = new Vector3(input.x, 0f, input.y);
        dir = Vector3.ClampMagnitude(dir, 1f);

        float yaw = ResolveMovementYaw();
        Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
        dir = yawRot * dir;

        bool isSlowModeEnabled = slowMode != null && slowMode.IsEnabled;

        float speedBonus = 0f;
        if (!isSlowModeEnabled && stats != null)
            speedBonus = stats.SpeedBonus;

        float petSpeedBonus = 0f;
        if (!isSlowModeEnabled)
            petSpeedBonus = Mathf.Clamp(PetInventory.CurrentSpeedBonus, 0f, Mathf.Max(0f, maxPetSpeedBonus));

        float speed = baseSpeed + speedBonus + petSpeedBonus;
        _moveDirection = dir * speed;

        if (dir.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }
    }

    private void HandleJump()
    {
        bool canJump = Time.time - _lastGroundedTime <= coyoteTime;
        bool buffered = Time.time - _lastJumpPressedTime <= jumpBuffer;

        if (canJump && buffered)
        {
            float jumpBonus = stats != null ? Mathf.Max(0f, stats.JumpBonus) : 0f;
            _velocity.y = jumpForce + jumpBonus;
            _lastJumpPressedTime = -999f;

            _currentGroundPlatform = null;
            _currentGroundPlatformUntil = 0f;

            // Новый прыжок — потом можно будет снова триггерить импакт
            _landingImpactArmed = true;
            _armedLandingPlatform = null;
        }
    }

    private void ApplyGravity()
    {
        if (_cc.isGrounded && _velocity.y <= 0f)
        {
            _velocity.y = groundedStick;
            return;
        }

        float g = gravity;
        if (_velocity.y < 0f)
            g *= fallMultiplier;

        _velocity.y += g * Time.deltaTime;
    }

    private bool ApplyExternalVerticalVelocity()
    {
        if (!_hasExternalVerticalVelocity)
            return false;

        _velocity.y = _externalVerticalVelocity;
        _hasExternalVerticalVelocity = false;

        if (_velocity.y > 0f)
        {
            _currentGroundPlatform = null;
            _currentGroundPlatformUntil = 0f;
            _landingImpactArmed = true;
            _armedLandingPlatform = null;
        }

        return true;
    }

    private Vector2 ReadMoveInput()
    {
        if (mobileInputOverride)
            return Vector2.ClampMagnitude(_mobileMoveInput, 1f);

        return move != null ? move.action.ReadValue<Vector2>() : Vector2.zero;
    }

    private bool ReadJumpPressedThisFrame()
    {
        bool mobilePressed = _mobileJumpQueued;
        _mobileJumpQueued = false;

        if (mobilePressed)
            return true;

        return jump != null && jump.action.WasPressedThisFrame();
    }

    private void UpdateExternalHorizontalVelocity()
    {
        if (_externalHorizontalVelocity.sqrMagnitude <= 0.0001f)
        {
            _externalHorizontalVelocity = Vector3.zero;
            return;
        }

        float damp = Mathf.Max(0.01f, externalVelocityDamping);
        _externalHorizontalVelocity = Vector3.Lerp(_externalHorizontalVelocity, Vector3.zero, damp * Time.deltaTime);
    }

    private Vector3 GetPlatformCarryDelta()
    {
        if (_currentGroundPlatform == null)
            return Vector3.zero;

        if (_jumpPressedThisFrame)
            return Vector3.zero;

        if (Time.time > _currentGroundPlatformUntil)
            return Vector3.zero;

        return _currentGroundPlatform.FrameDelta;
    }

    private void UpdateCurrentGroundPlatform()
    {
        if (_cc == null || _jumpPressedThisFrame)
        {
            _currentGroundPlatform = null;
            _currentGroundPlatformUntil = 0f;
            return;
        }

        GravityPlatformBob resolved = ResolveCurrentGroundPlatform();

        if (resolved != null)
        {
            _currentGroundPlatform = resolved;
            _currentGroundPlatformUntil = Time.time + platformStickTime;
            return;
        }

        if (_currentGroundPlatform != null)
        {
            if (Time.time <= _currentGroundPlatformUntil && IsStillCloseToCurrentPlatform(_currentGroundPlatform))
                return;
        }

        _currentGroundPlatform = null;
        _currentGroundPlatformUntil = 0f;
    }

    private GravityPlatformBob ResolveCurrentGroundPlatform()
    {
        if (_platformHitThisFrame != null)
            return _platformHitThisFrame;

        Bounds bounds = _cc.bounds;
        Vector3 origin = bounds.center + Vector3.up * 0.05f;
        float radius = Mathf.Max(0.05f, _cc.radius * platformProbeRadiusScale);
        float distance = bounds.extents.y + platformProbeDistance;

        if (Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return hit.collider != null ? hit.collider.GetComponentInParent<GravityPlatformBob>() : null;

        return null;
    }

    private bool IsStillCloseToCurrentPlatform(GravityPlatformBob platform)
    {
        if (platform == null || _cc == null)
            return false;

        Collider col = platform.GetComponent<Collider>();
        if (col == null)
            return false;

        Bounds playerBounds = _cc.bounds;
        Bounds platformBounds = col.bounds;

        bool overlapsX = playerBounds.max.x >= platformBounds.min.x - platformHorizontalGrace &&
                         playerBounds.min.x <= platformBounds.max.x + platformHorizontalGrace;

        bool overlapsZ = playerBounds.max.z >= platformBounds.min.z - platformHorizontalGrace &&
                         playerBounds.min.z <= platformBounds.max.z + platformHorizontalGrace;

        if (!overlapsX || !overlapsZ)
            return false;

        float verticalGap = playerBounds.min.y - platformBounds.max.y;
        return verticalGap >= -platformVerticalBelowGrace && verticalGap <= platformVerticalAboveGrace;
    }

    private void UpdateLandingImpactArming()
    {
        if (_armedLandingPlatform == null)
        {
            _landingImpactArmed = true;
            return;
        }

        bool stillClose = IsStillCloseToCurrentPlatform(_armedLandingPlatform);

        if (!stillClose)
        {
            _landingImpactArmed = true;
            _armedLandingPlatform = null;
        }
    }

    private void HandleLandingImpact()
    {
        if (_cc == null)
            return;

        GravityPlatformBob currentPlatform = _currentGroundPlatform != null
            ? _currentGroundPlatform
            : ResolveCurrentGroundPlatform();

        if (currentPlatform == null)
        {
            _landingImpactArmed = true;
            _armedLandingPlatform = null;
        }
        else if (_armedLandingPlatform != null && currentPlatform != _armedLandingPlatform)
        {
            _landingImpactArmed = true;
            _armedLandingPlatform = null;
        }

        bool landedThisFrame = !_wasGroundedLastFrame && _cc.isGrounded;
        if (!landedThisFrame)
            return;

        if (currentPlatform == null)
            return;

        if (!_landingImpactArmed && _armedLandingPlatform == currentPlatform)
            return;

        float airborneTime = Time.time - _airborneStartTime;
        bool hadRealAirTime = _wasActuallyAirborne && airborneTime >= 0.08f;
        bool hadRealFallSpeed = _lastFallSpeedBeforeGrounded >= landingImpactMinSpeed;

        if (!hadRealAirTime && !hadRealFallSpeed)
        {
            _wasActuallyAirborne = false;
            _lastFallSpeedBeforeGrounded = 0f;
            return;
        }

        float normalizedImpact = Mathf.InverseLerp(
            landingImpactMinSpeed,
            landingImpactMaxSpeed,
            _lastFallSpeedBeforeGrounded
        );

        if (hadRealAirTime && normalizedImpact <= 0f)
            normalizedImpact = 0.2f;

        currentPlatform.TriggerLandingImpact(normalizedImpact);

        _landingImpactArmed = false;
        _armedLandingPlatform = currentPlatform;
        _lastLandingPlatform = currentPlatform;
        _lastFallSpeedBeforeGrounded = 0f;
        _wasActuallyAirborne = false;
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.collider == null || hit.normal.y < 0.35f)
            return;

        GravityPlatformBob platform = hit.collider.GetComponentInParent<GravityPlatformBob>();
        if (platform != null)
            _platformHitThisFrame = platform;
    }

    private float ResolveMovementYaw()
    {
        if (cam != null && cam.isActiveAndEnabled)
            return cam.Yaw;

        if (!useMainCameraYawFallback)
            return transform.eulerAngles.y;

        if (_mainCameraTransform == null || !_mainCameraTransform.gameObject.activeInHierarchy)
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
                _mainCameraTransform = mainCam.transform;
        }

        if (_mainCameraTransform != null)
            return _mainCameraTransform.eulerAngles.y;

        return transform.eulerAngles.y;
    }
}
