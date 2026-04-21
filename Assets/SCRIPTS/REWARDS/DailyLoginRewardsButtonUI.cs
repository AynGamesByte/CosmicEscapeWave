using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DailyLoginRewardsButtonUI : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private Button openButton;
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private DailyLoginRewardsWindowUI rewardsWindow;
    [SerializeField] private DailyLoginRewardsManager rewardsManager;
    [SerializeField] private UIFxSpinPulse attentionFx;

    private void Awake()
    {
        if (openButton == null)
            openButton = GetComponent<Button>();

        if (rewardsManager == null)
            rewardsManager = FindSceneManager();

        if (rewardsWindow == null)
            rewardsWindow = FindSceneWindow();

        if (attentionFx == null)
            attentionFx = GetComponent<UIFxSpinPulse>();

        if (openButton != null)
        {
            openButton.onClick.RemoveListener(OpenWindow);
            openButton.onClick.AddListener(OpenWindow);
        }

        UiTextUtility.DisableLocalizedOverride(stateText);
        ApplyFonts();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (rewardsManager == null)
            rewardsManager = FindSceneManager();

        if (rewardsWindow == null)
            rewardsWindow = FindSceneWindow();

        if (attentionFx == null)
            attentionFx = GetComponent<UIFxSpinPulse>();

        if (rewardsManager != null)
            rewardsManager.Changed += OnRewardsChanged;

        Refresh();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (rewardsManager != null)
            rewardsManager.Changed -= OnRewardsChanged;
    }

    public void Refresh()
    {
        if (stateText != null)
            stateText.text = GameLocalization.Tr("daily_rewards.button.label", "Daily");

        bool hasClaimableReward = rewardsManager != null && rewardsManager.HasAnyClaimableReward;
        RefreshAttentionState(hasClaimableReward);
    }

    public void OpenWindow()
    {
        if (rewardsWindow == null)
            rewardsWindow = FindSceneWindow();

        if (rewardsWindow != null)
            rewardsWindow.Open();
    }

    private void OnRewardsChanged()
    {
        Refresh();
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        Refresh();
    }

    private void ApplyFonts()
    {
        UiTextUtility.ApplyCurrentFonts(stateText);
    }

    private void RefreshAttentionState(bool hasClaimableReward)
    {
        if (attentionFx == null)
            return;

        attentionFx.SetPlaying(hasClaimableReward);
    }

    private DailyLoginRewardsWindowUI FindSceneWindow()
    {
        return SceneObjectLookup.FindSceneObjectIncludingInactive<DailyLoginRewardsWindowUI>();
    }

    private DailyLoginRewardsManager FindSceneManager()
    {
        if (DailyLoginRewardsManager.Instance != null)
            return DailyLoginRewardsManager.Instance;

        return SceneObjectLookup.FindSceneObjectIncludingInactive<DailyLoginRewardsManager>();
    }
}
