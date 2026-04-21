using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

[DefaultExecutionOrder(-100)]
public sealed class ThirdPersonCameraTarget : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 targetOffset = new(0f, 1.6f, 0f);

    [Header("Cinemachine")]
    [SerializeField] private CinemachineThirdPersonFollow thirdPersonFollow;

    [Header("Desktop Look")]
    [SerializeField] private bool rotateOnlyWhileRightMouseHeld = true;
    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField] private bool lockAndHideCursorWhileLooking = true;
    [SerializeField] private bool recenterCursorOnLookRelease = true;

    [Header("Mobile Look")]
    [SerializeField] private float touchSensitivity = 0.18f;
    [SerializeField, Range(0.3f, 0.9f)]
    private float mobileLookAreaStartNormalized = 0.5f;
    [SerializeField] private bool simulateMobileLookWithMouseInEditor = true;

    [Header("Zoom")]
    [SerializeField] private float minZoomDistance = 1.5f;
    [SerializeField] private float maxZoomDistance = 5f;
    [SerializeField] private float mouseWheelZoomSpeed = 0.02f;
    [SerializeField] private float mobileZoomStep = 0.35f;

    [Header("Pitch")]
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 70f;
    [SerializeField] private bool invertY = false;

    [SerializeField] private float zoomSmoothSpeed = 8f;
    private float _targetZoomDistance;

    private float _yaw;
    private float _pitch;

    private int _activeTouchId = -1;

    private bool _editorMobileLookActive;
    private Vector2 _lastEditorMousePosition;
    private bool _desktopLookCursorLocked;

    public float Yaw => _yaw;
    public Quaternion YawRotation => Quaternion.Euler(0f, _yaw, 0f);

    private void Awake()
    {
        if (target != null)
            _yaw = target.eulerAngles.y;

        if (thirdPersonFollow == null)
            thirdPersonFollow = FindObjectOfType<CinemachineThirdPersonFollow>();

        SnapToTarget();
        ClampZoom();
        _targetZoomDistance = thirdPersonFollow != null ? thirdPersonFollow.CameraDistance : 0f;
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        if (GameplayInputBlocker.IsBlocked)
        {
            ResetLookInputState();
            return;
        }

        if (UseMobileLook())
            ReadMobileLook();
        else
            ReadDesktopLook();

        ReadDesktopZoom();
        UpdateZoom();
        _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
        SnapToTarget();
    }

    private void OnDisable()
    {
        ResetLookInputState();
    }

    private bool UseMobileLook()
    {
        return MobileController.IsMobileControlsActive || Application.isMobilePlatform;
    }

    private void ReadDesktopLook()
    {
        if (Mouse.current == null)
            return;

        bool isLooking = !rotateOnlyWhileRightMouseHeld || Mouse.current.rightButton.isPressed;
        UpdateDesktopCursorLock(isLooking);

        if (!isLooking)
            return;

        Vector2 delta = Mouse.current.delta.ReadValue();
        ApplyLook(delta, mouseSensitivity);
    }

    private void ReadMobileLook()
    {
        if (TryReadRealTouchDelta(out Vector2 touchDelta))
        {
            ApplyLook(touchDelta, touchSensitivity);
            return;
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        if (simulateMobileLookWithMouseInEditor &&
            TryReadEditorMouseAsMobileDelta(out Vector2 mouseDelta))
        {
            ApplyLook(mouseDelta, touchSensitivity);
        }
#endif
    }

    private void ReadDesktopZoom()
    {
        if (UseMobileLook())
            return;

        if (Mouse.current == null || thirdPersonFollow == null)
            return;

        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) < 0.01f)
            return;

        AddZoom(-scroll * mouseWheelZoomSpeed);
    }

    private bool TryReadRealTouchDelta(out Vector2 delta)
    {
        delta = Vector2.zero;

        if (Touchscreen.current == null)
        {
            _activeTouchId = -1;
            return false;
        }

        var touches = Touchscreen.current.touches;

        if (_activeTouchId == -1)
        {
            foreach (var touch in touches)
            {
                if (!touch.press.isPressed)
                    continue;

                if (touch.phase.ReadValue() != UnityEngine.InputSystem.TouchPhase.Began)
                    continue;

                Vector2 position = touch.position.ReadValue();
                if (!IsInMobileLookArea(position))
                    continue;

                _activeTouchId = touch.touchId.ReadValue();
                return false;
            }

            return false;
        }

        foreach (var touch in touches)
        {
            if (touch.touchId.ReadValue() != _activeTouchId)
                continue;

            if (!touch.press.isPressed)
            {
                _activeTouchId = -1;
                return false;
            }

            var phase = touch.phase.ReadValue();
            if (phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                phase == UnityEngine.InputSystem.TouchPhase.Canceled)
            {
                _activeTouchId = -1;
                return false;
            }

            delta = touch.delta.ReadValue();
            return delta.sqrMagnitude > 0.000001f;
        }

        _activeTouchId = -1;
        return false;
    }

    private bool TryReadEditorMouseAsMobileDelta(out Vector2 delta)
    {
        delta = Vector2.zero;

        if (Mouse.current == null)
            return false;

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (IsInMobileLookArea(mousePosition))
            {
                _editorMobileLookActive = true;
                _lastEditorMousePosition = mousePosition;
            }
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            _editorMobileLookActive = false;
            return false;
        }

        if (!_editorMobileLookActive || !Mouse.current.leftButton.isPressed)
            return false;

        delta = mousePosition - _lastEditorMousePosition;
        _lastEditorMousePosition = mousePosition;

        return delta.sqrMagnitude > 0.000001f;
    }

    private bool IsInMobileLookArea(Vector2 screenPosition)
    {
        return screenPosition.x >= Screen.width * mobileLookAreaStartNormalized;
    }

    private void ApplyLook(Vector2 delta, float sensitivity)
    {
        _yaw += delta.x * sensitivity;

        float y = invertY ? delta.y : -delta.y;
        _pitch += y * sensitivity;
    }

    private void ResetLookInputState()
    {
        _activeTouchId = -1;
        _editorMobileLookActive = false;
        ReleaseDesktopCursorLock();

        if (Mouse.current != null)
            _lastEditorMousePosition = Mouse.current.position.ReadValue();
    }

    private void UpdateDesktopCursorLock(bool shouldLock)
    {
        if (!lockAndHideCursorWhileLooking || UseMobileLook())
            return;

        if (shouldLock)
        {
            if (_desktopLookCursorLocked)
                return;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _desktopLookCursorLocked = true;
            return;
        }

        ReleaseDesktopCursorLock();
    }

    private void ReleaseDesktopCursorLock()
    {
        if (!lockAndHideCursorWhileLooking)
            return;

        if (!_desktopLookCursorLocked && Cursor.lockState == CursorLockMode.None)
            return;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        _desktopLookCursorLocked = false;

        if (!recenterCursorOnLookRelease || Mouse.current == null)
            return;

        Vector2 center = new(Screen.width * 0.5f, Screen.height * 0.5f);
        Mouse.current.WarpCursorPosition(center);
        _lastEditorMousePosition = center;
    }

    private void SnapToTarget()
    {
        Vector3 pivotPosition = target.position + targetOffset;
        Quaternion pivotRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        transform.SetPositionAndRotation(pivotPosition, pivotRotation);
    }

    private void AddZoom(float delta)
    {
        if (thirdPersonFollow == null)
            return;

        _targetZoomDistance += delta;
        _targetZoomDistance = Mathf.Clamp(_targetZoomDistance, minZoomDistance, maxZoomDistance);
    }

    private void ClampZoom()
    {
        if (thirdPersonFollow == null)
            return;

        thirdPersonFollow.CameraDistance = Mathf.Clamp(
            thirdPersonFollow.CameraDistance,
            minZoomDistance,
            maxZoomDistance
        );
    }
    private void UpdateZoom()
    {
        if (thirdPersonFollow == null)
            return;

        float current = thirdPersonFollow.CameraDistance;
        float next = Mathf.MoveTowards(current, _targetZoomDistance, zoomSmoothSpeed * Time.deltaTime);
        thirdPersonFollow.CameraDistance = next;
    }

    public void ZoomIn()
    {
        AddZoom(-mobileZoomStep);
    }

    public void ZoomOut()
    {
        AddZoom(mobileZoomStep);
    }
}
