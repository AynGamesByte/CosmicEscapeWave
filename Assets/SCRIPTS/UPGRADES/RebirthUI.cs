using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RebirthUI : MonoBehaviour
{
    [Header("Window")]
    [SerializeField] private GameObject panel;

    [Header("Links")]
    [SerializeField] private RebirthManager rebirthManager;

    [Header("Buttons")]
    [SerializeField] private Button rebirthButton;
    [SerializeField] private Button skipRebirthButton;
    
    [Header("Texts")]
    [SerializeField] private TMP_Text currentRebirthText;
    [SerializeField] private TMP_Text nextRebirthText;
    [SerializeField] private TMP_Text currentMultiplierText;
    [SerializeField] private TMP_Text nextMultiplierText;
    [SerializeField] private TMP_Text speedProgressText;
    [SerializeField] private TMP_Text info2Text;

    [Header("Progress")]
    [SerializeField] private Image speedProgressFill;
    [SerializeField] private Slider speedProgressSlider;

    [Header("Formatting")]
    [SerializeField] private string rebirthLabelFormat = "Rebirth {0}";
    [SerializeField] private string rebirthLabelFormatKey = "rebirth.label.format";
    [SerializeField] private string multiplierSuffix = "x Money";
    [SerializeField] private string multiplierSuffixKey = "rebirth.multiplier.suffix";
    [SerializeField] private string speedProgressFormat = "Speed {0}/{1}";
    [SerializeField] private string speedProgressFormatKey = "rebirth.speed.progress";
    [SerializeField] private string speedSingleFormat = "Speed {0}";
    [SerializeField] private string speedSingleFormatKey = "rebirth.speed.single";
    [SerializeField] private bool hideProgressWhenNoRequirement = true;
    [SerializeField] private string maxText = "MAX";
    [SerializeField] private string maxTextKey = "ui.max";
    [SerializeField] private string info2TextKey = "rebirth.info.pets_speed_bonus_ignored";
    [SerializeField] private string info2TextFallback = "Pet speed bonus is not counted!";

    private string _rebirthLabelFormat = "Rebirth {0}";
    private string _multiplierSuffix = "x Money";
    private string _speedProgressFormat = "Speed {0}/{1}";
    private string _speedSingleFormat = "Speed {0}";
    private string _maxText = "MAX";

    private void Awake()
    {
        if (panel == null)
            panel = gameObject;

        if (rebirthManager == null)
            rebirthManager = FindObjectOfType<RebirthManager>();

        ResolveOptionalTextReferences();
        ApplyFonts();
        RefreshLocalizedFragments();
        ApplyStaticLocalizedTexts();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (rebirthManager != null)
            rebirthManager.OnChanged += Refresh;

        if (rebirthButton != null)
            rebirthButton.onClick.AddListener(OnRebirthClicked);

        Refresh();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (rebirthManager != null)
            rebirthManager.OnChanged -= Refresh;

        if (rebirthButton != null)
            rebirthButton.onClick.RemoveListener(OnRebirthClicked);

    }

    private void OnRebirthClicked()
    {
        if (rebirthManager == null) return;
        rebirthManager.TryRebirth(keepSpeed: false);
        Refresh();
    }

    public void OnSkipRebirthClicked()
    {
        if (rebirthManager == null) return;
        rebirthManager.TryRebirth(keepSpeed: true);
        Refresh();
    }

    private void Refresh()
    {
        ApplyStaticLocalizedTexts();

        if (rebirthManager == null)
        {
            SetButtonsInteractable(false);
            return;
        }

        if (currentRebirthText != null)
            currentRebirthText.text = FormatRebirthLabel(rebirthManager.RebirthCount);

        if (nextRebirthText != null)
            nextRebirthText.text = rebirthManager.IsMaxed
                ? _maxText
                : FormatRebirthLabel(rebirthManager.NextRebirthCount);

        if (currentMultiplierText != null)
            currentMultiplierText.text = FormatMultiplier(rebirthManager.CurrentMoneyMultiplier);

        if (nextMultiplierText != null)
            nextMultiplierText.text = rebirthManager.IsMaxed
                ? _maxText
                : FormatMultiplier(rebirthManager.NextMoneyMultiplier);

        int required = rebirthManager.RequiredSpeedLevel;
        bool isMaxed = rebirthManager.IsMaxed;
        bool hasRequirement = required > 0;
        bool canRebirth = rebirthManager.CanRebirth;

        if (speedProgressText != null)
        {
            if (isMaxed)
            {
                speedProgressText.text = _maxText;
            }
            else if (!hasRequirement && hideProgressWhenNoRequirement)
            {
                speedProgressText.text = string.Empty;
            }
            else if (!hasRequirement)
            {
                speedProgressText.text = FormatSpeedSingle(rebirthManager.CurrentSpeedLevel);
            }
            else
            {
                speedProgressText.text = SafeFormat(
                    _speedProgressFormat,
                    rebirthManager.CurrentSpeedLevel,
                    required);
            }
        }

        float progressValue;
        if (isMaxed)
        {
            progressValue = 1f;
        }
        else if (!hasRequirement && hideProgressWhenNoRequirement)
        {
            progressValue = 1f;
        }
        else
        {
            progressValue = rebirthManager.GetRequirementProgress01();
        }

        if (speedProgressFill != null)
            speedProgressFill.fillAmount = progressValue;

        if (speedProgressSlider != null)
        {
            speedProgressSlider.normalizedValue = progressValue;
        }

        SetButtonsInteractable(canRebirth);
    }

    private void SetButtonsInteractable(bool value)
    {
        if (rebirthButton != null)
            rebirthButton.interactable = value;

        if (skipRebirthButton != null)
            skipRebirthButton.interactable = value;
    }

    private string FormatMultiplier(double value)
    {
        string number = value.ToString("0.#", CultureInfo.InvariantCulture);
        return number + _multiplierSuffix;
    }

    private string FormatRebirthLabel(int rebirthCount)
    {
        return SafeFormat(_rebirthLabelFormat, rebirthCount);
    }

    private string FormatSpeedSingle(int speedLevel)
    {
        return SafeFormat(_speedSingleFormat, speedLevel);
    }

    private void RefreshLocalizedFragments()
    {
        _rebirthLabelFormat = GameLocalization.Tr(rebirthLabelFormatKey, rebirthLabelFormat);
        _multiplierSuffix = GameLocalization.Tr(multiplierSuffixKey, multiplierSuffix);
        _speedProgressFormat = GameLocalization.Tr(speedProgressFormatKey, speedProgressFormat);
        _speedSingleFormat = GameLocalization.Tr(speedSingleFormatKey, speedSingleFormat);
        _maxText = GameLocalization.Tr(maxTextKey, maxText);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ResolveOptionalTextReferences();
        ApplyFonts();
        RefreshLocalizedFragments();
        ApplyStaticLocalizedTexts();
        Refresh();
    }

    private void ApplyFonts()
    {
        GameLocalization.ApplyCurrentFont(currentRebirthText);
        GameLocalization.ApplyCurrentFont(nextRebirthText);
        GameLocalization.ApplyCurrentFont(currentMultiplierText);
        GameLocalization.ApplyCurrentFont(nextMultiplierText);
        GameLocalization.ApplyCurrentFont(speedProgressText);
        GameLocalization.ApplyCurrentFont(info2Text);
    }

    private void ApplyStaticLocalizedTexts()
    {
        ResolveOptionalTextReferences();
        ApplyLocalizedText(info2Text, info2TextKey, info2TextFallback);
    }

    private void ResolveOptionalTextReferences()
    {
        if (panel == null)
            panel = gameObject;

        if (info2Text == null && panel != null)
            info2Text = FindNamedChildText(panel.transform, "info2");
    }

    private static TMP_Text FindNamedChildText(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text != null && string.Equals(text.gameObject.name, childName, System.StringComparison.OrdinalIgnoreCase))
                return text;
        }

        return null;
    }

    private static void ApplyLocalizedText(TMP_Text target, string key, string fallback)
    {
        if (target == null)
            return;

        GameLocalization.ApplyCurrentFont(target);
        target.text = GameLocalization.Tr(key, fallback);
    }

    private static string SafeFormat(string format, params object[] args)
    {
        if (string.IsNullOrEmpty(format))
            return string.Empty;

        if (args == null || args.Length == 0)
            return format;

        try
        {
            return string.Format(CultureInfo.InvariantCulture, format, args);
        }
        catch
        {
            return format;
        }
    }

    public void Open()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(panel) && panel != null)
            panel.SetActive(true);

        Refresh();
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);
    }
}
