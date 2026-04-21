using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerSlowMode : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference toggleAction; // bind to T

    [Header("UI")]
    [SerializeField] private Button toggleButton;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Color slowModeButtonColor = Color.gray;
    [SerializeField] private string slowModeOnTextKey = "ui.slow_mode_on";
    [SerializeField] private string slowModeOffTextKey = "ui.slow_mode_off";

    [Header("State")]
    [SerializeField] private bool slowModeEnabled;

    public bool IsEnabled => slowModeEnabled;
    private Image _toggleButtonImage;
    private Color _buttonDefaultColor;
    private bool _hasButtonDefaultColor;

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (toggleAction?.action != null)
        {
            toggleAction.action.Enable();
            toggleAction.action.started += OnToggleStarted;
        }

        if (toggleButton != null)
            toggleButton.onClick.AddListener(Toggle);

        CacheButtonColorIfNeeded();
        RefreshVisuals();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (toggleAction?.action != null)
        {
            toggleAction.action.started -= OnToggleStarted;
            toggleAction.action.Disable();
        }

        if (toggleButton != null)
            toggleButton.onClick.RemoveListener(Toggle);
    }

    private void OnToggleStarted(InputAction.CallbackContext _)
    {
        Toggle();
    }

    public void Toggle()
    {
        slowModeEnabled = !slowModeEnabled;
        RefreshVisuals();
    }

    private void CacheButtonColorIfNeeded()
    {
        if (toggleButton == null)
            return;

        _toggleButtonImage = toggleButton.targetGraphic as Image;
        if (_toggleButtonImage == null)
            _toggleButtonImage = toggleButton.GetComponent<Image>();

        if (_toggleButtonImage != null && !_hasButtonDefaultColor)
        {
            _buttonDefaultColor = _toggleButtonImage.color;
            _hasButtonDefaultColor = true;
        }
    }

    private void RefreshVisuals()
    {
        RefreshText();
        RefreshButtonColor();
    }

    private void RefreshText()
    {
        if (statusText == null) return;
        statusText.text = slowModeEnabled
            ? GameLocalization.Tr(slowModeOffTextKey, "[T] Slow: OFF")
            : GameLocalization.Tr(slowModeOnTextKey, "[T] Slow: ON");
    }

    private void RefreshButtonColor()
    {
        if (toggleButton == null)
            return;

        if (_toggleButtonImage == null)
            CacheButtonColorIfNeeded();

        if (_toggleButtonImage == null)
            return;

        _toggleButtonImage.color = slowModeEnabled && _hasButtonDefaultColor
            ? slowModeButtonColor
            : (_hasButtonDefaultColor ? _buttonDefaultColor : _toggleButtonImage.color);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        RefreshText();
    }
}
