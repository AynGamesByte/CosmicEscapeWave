using UnityEngine;
using UnityEngine.UI;
using YG;

public sealed class MobileController : MonoBehaviour
{
    public static bool IsMobileControlsActive { get; private set; }

    [Header("Mode")]
    [SerializeField] private bool detectDeviceTypeFromYG = true;
    [SerializeField] private bool forceMobileInEditor = false;

    [Header("UI")]
    [SerializeField] private GameObject mobileRoot;

    [Header("Player")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private Joystick moveJoystick;
    [SerializeField] private float moveDeadZone = 0.05f;
    [SerializeField] private Button jumpButton;

    private UIHoldButtonForwarder _jumpHoldForwarder;
    private bool _jumpHandledOnPointerDown;

    private void OnEnable()
    {
        FindMissingLinks();
        BindButtons();
        ApplyMode();
        SetPlayerMoveInput(Vector2.zero, IsMobileControlsActive);
    }

    private void OnDisable()
    {
        UnbindButtons();
        SetPlayerMoveInput(Vector2.zero, false);
        SetPlayerJumpHeld(false);
        IsMobileControlsActive = false;

        if (mobileRoot != null)
            mobileRoot.SetActive(false);
    }

    private void Update()
    {
        if (!IsMobileControlsActive)
            return;

        if (GameplayInputBlocker.IsBlocked)
        {
            SetPlayerMoveInput(Vector2.zero, true);
            return;
        }

        Vector2 moveInput = ReadMoveInput();
        SetPlayerMoveInput(moveInput, true);
    }

    private void FindMissingLinks()
    {
        if (playerController == null)
            playerController = FindObjectOfType<PlayerController>();

        if (moveJoystick == null)
            moveJoystick = FindObjectOfType<Joystick>();
    }

    private void ApplyMode()
    {
        IsMobileControlsActive = ResolveIsMobile();

        if (mobileRoot != null)
            mobileRoot.SetActive(IsMobileControlsActive);
    }

    private bool ResolveIsMobile()
    {
        bool isMobile = Application.isMobilePlatform;

        if (detectDeviceTypeFromYG)
        {
            string deviceType = SafeGetYandexDeviceType();
            if (!string.IsNullOrWhiteSpace(deviceType))
            {
                string normalized = deviceType.Trim().ToLowerInvariant();
                isMobile = normalized == "mobile" || normalized == "tablet";
            }
        }

#if UNITY_EDITOR
        if (forceMobileInEditor)
            isMobile = true;
#endif

        return isMobile;
    }

    private Vector2 ReadMoveInput()
    {
        if (moveJoystick == null)
            return Vector2.zero;

        Vector2 input = new Vector2(moveJoystick.Horizontal, moveJoystick.Vertical);

        if (input.sqrMagnitude < moveDeadZone * moveDeadZone)
            return Vector2.zero;

        return Vector2.ClampMagnitude(input, 1f);
    }

    private void BindButtons()
    {
        if (jumpButton == null)
            return;

        jumpButton.onClick.RemoveListener(OnJumpClicked);
        jumpButton.onClick.AddListener(OnJumpClicked);

        _jumpHoldForwarder = jumpButton.GetComponent<UIHoldButtonForwarder>();
        if (_jumpHoldForwarder == null)
            _jumpHoldForwarder = jumpButton.gameObject.AddComponent<UIHoldButtonForwarder>();

        _jumpHoldForwarder.Bind(OnJumpPointerDown, OnJumpPointerUp);
    }

    private void UnbindButtons()
    {
        if (_jumpHoldForwarder != null)
            _jumpHoldForwarder.Bind(null, null);

        if (jumpButton != null)
            jumpButton.onClick.RemoveListener(OnJumpClicked);

        _jumpHandledOnPointerDown = false;
    }

    private void OnJumpClicked()
    {
        if (_jumpHandledOnPointerDown)
        {
            _jumpHandledOnPointerDown = false;
            return;
        }

        if (!IsMobileControlsActive || playerController == null || GameplayInputBlocker.IsBlocked)
            return;

        playerController.RequestMobileJump();
    }

    private void OnJumpPointerDown()
    {
        if (!IsMobileControlsActive || playerController == null || GameplayInputBlocker.IsBlocked)
            return;

        _jumpHandledOnPointerDown = true;
        playerController.SetMobileJumpHeld(true);
        playerController.RequestMobileJump();
    }

    private void OnJumpPointerUp()
    {
        SetPlayerJumpHeld(false);
    }

    private void SetPlayerMoveInput(Vector2 input, bool enabled)
    {
        if (playerController == null)
            return;

        playerController.SetMobileMoveInput(input, enabled);
    }

    private void SetPlayerJumpHeld(bool held)
    {
        if (playerController == null)
            return;

        playerController.SetMobileJumpHeld(held);
    }

    private static string SafeGetYandexDeviceType()
    {
        try
        {
            return YG2.envir.deviceType;
        }
        catch
        {
            return null;
        }
    }
}
