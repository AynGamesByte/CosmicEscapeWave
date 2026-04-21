using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YG;

[DisallowMultipleComponent]
public sealed class UIOpenUrlButton : MonoBehaviour
{
    public enum LinkTargetType
    {
        DeveloperPage = 0,
        CustomUrl = 1,
        GameById = 2
    }

    [Header("Links")]
    [SerializeField] private Button targetButton;
    [SerializeField] private TMP_Text labelText;

    [Header("Behavior")]
    [SerializeField] private LinkTargetType targetType = LinkTargetType.CustomUrl;
    [SerializeField] private string customUrl = string.Empty;
    [SerializeField] private int gameId;

    [Header("Localization")]
    [SerializeField] private string localizationKeyOverride = string.Empty;

    private void Awake()
    {
        if (targetButton == null)
            targetButton = GetComponent<Button>();

        if (labelText == null)
            labelText = GetComponentInChildren<TMP_Text>(true);

        UiTextUtility.DisableLocalizedOverride(labelText);
        BindButton();
        RefreshLabel();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        BindButton();
        RefreshLabel();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
        UnbindButton();
    }

    public void OpenConfigured()
    {
        switch (targetType)
        {
            case LinkTargetType.DeveloperPage:
                OpenDeveloperPage();
                break;

            case LinkTargetType.GameById:
                OpenGameById();
                break;

            default:
                OpenCustomUrl();
                break;
        }
    }

    public void OpenDeveloperPage()
    {
        YG2.OnDeveloperURL();
    }

    public void OpenGameById()
    {
        if (gameId <= 0)
        {
            Debug.LogWarning("[UIOpenUrlButton] Game ID is not set.", this);
            return;
        }

        YG2.OnGameURL(gameId);
    }

    public void OpenCustomUrl()
    {
        string url = string.IsNullOrWhiteSpace(customUrl) ? string.Empty : customUrl.Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            Debug.LogWarning("[UIOpenUrlButton] Custom URL is empty.", this);
            return;
        }

        YG2.OnURL(url);
    }

    private void BindButton()
    {
        if (targetButton == null)
            return;

        targetButton.onClick.RemoveListener(OpenConfigured);
        targetButton.onClick.AddListener(OpenConfigured);
    }

    private void UnbindButton()
    {
        if (targetButton == null)
            return;

        targetButton.onClick.RemoveListener(OpenConfigured);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (labelText == null)
            return;

        UiTextUtility.ApplyCurrentFonts(labelText);

        string key = ResolveLocalizationKey();
        if (string.IsNullOrWhiteSpace(key))
            return;

        labelText.text = GameLocalization.Tr(key, ResolveEnglishFallback());
    }

    private string ResolveLocalizationKey()
    {
        if (!string.IsNullOrWhiteSpace(localizationKeyOverride))
            return localizationKeyOverride.Trim();

        return targetType switch
        {
            LinkTargetType.DeveloperPage => "links.our_games",
            LinkTargetType.CustomUrl => "links.community",
            LinkTargetType.GameById => "links.game",
            _ => string.Empty
        };
    }

    private string ResolveEnglishFallback()
    {
        return targetType switch
        {
            LinkTargetType.DeveloperPage => "Our Games",
            LinkTargetType.CustomUrl => "Community",
            LinkTargetType.GameById => "Game",
            _ => string.Empty
        };
    }
}
