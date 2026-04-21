using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class LocalizedText : MonoBehaviour
{
    [SerializeField] private string key;
    [SerializeField] private string fallbackText;
    [SerializeField] private TMP_Text tmpText;
    [SerializeField] private Text legacyText;

    public string Key => key;

    private void Awake()
    {
        if (tmpText == null)
            tmpText = GetComponent<TMP_Text>();
        if (legacyText == null)
            legacyText = GetComponent<Text>();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        Apply();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
    }

    public void SetKey(string value, bool applyNow = true)
    {
        key = value;
        if (applyNow)
            Apply();
    }

    public void Apply()
    {
        string translated = GameLocalization.Tr(key, fallbackText);

        GameLocalization.ApplyCurrentFont(tmpText);
        GameLocalization.ApplyCurrentFont(legacyText);

        if (tmpText != null)
            tmpText.text = translated;
        if (legacyText != null)
            legacyText.text = translated;
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        Apply();
    }
}
