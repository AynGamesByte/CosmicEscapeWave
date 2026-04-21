using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RebirthLevelLabelUI : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private TMP_Text targetText;
    [SerializeField] private RebirthManager rebirthManager;

    [Header("Localization")]
    [SerializeField] private string labelFormatKey = "rebirth.leftpanel.format";
    [SerializeField] private string labelFormatFallback = "Rebirth [{0}]";

    private void Awake()
    {
        if (targetText == null)
            targetText = GetComponent<TMP_Text>();

        if (rebirthManager == null)
            rebirthManager = FindObjectOfType<RebirthManager>();

        DisableLocalizedOverride(targetText);
        ApplyFonts();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (rebirthManager == null)
            rebirthManager = FindObjectOfType<RebirthManager>();

        if (rebirthManager != null)
            rebirthManager.OnChanged += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (rebirthManager != null)
            rebirthManager.OnChanged -= Refresh;
    }

    private void Refresh()
    {
        if (targetText == null)
            return;

        int rebirthLevel = rebirthManager != null ? rebirthManager.RebirthCount : 0;
        string format = GameLocalization.Tr(labelFormatKey, labelFormatFallback);

        targetText.text = SafeFormat(format, rebirthLevel);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        Refresh();
    }

    private void ApplyFonts()
    {
        GameLocalization.ApplyCurrentFont(targetText);
    }

    private static string SafeFormat(string format, params object[] args)
    {
        if (string.IsNullOrWhiteSpace(format))
            return string.Empty;

        try
        {
            return string.Format(format, args);
        }
        catch
        {
            return format;
        }
    }

    private static void DisableLocalizedOverride(TMP_Text text)
    {
        if (text == null)
            return;

        LocalizedText localized = text.GetComponent<LocalizedText>();
        if (localized != null && localized.enabled)
            localized.enabled = false;
    }
}
