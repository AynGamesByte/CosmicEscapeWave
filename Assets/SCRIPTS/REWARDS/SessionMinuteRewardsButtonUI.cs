using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SessionMinuteRewardsButtonUI : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private Button openButton;
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private SessionMinuteRewardsWindowUI rewardsWindow;
    [SerializeField] private SessionMinuteRewardsManager rewardsManager;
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
        if (rewardsManager == null)
        {
            if (stateText != null)
                stateText.text = string.Empty;
            RefreshAttentionState(false);
            return;
        }

        if (rewardsManager.HasAnyClaimableReward)
        {
            if (stateText != null)
                stateText.text = GameLocalization.Tr("session_rewards.button.claim", "Claim");
            RefreshAttentionState(true);
            return;
        }

        if (rewardsManager.AllRewardsClaimed)
        {
            if (stateText != null)
                stateText.text = GameLocalization.Tr("session_rewards.button.done", "Done");
            RefreshAttentionState(false);
            return;
        }

        int secondsRemaining = rewardsManager.GetSecondsUntilNextReward();
        if (stateText != null)
            stateText.text = SessionMinuteRewardsManager.FormatRemainingTime(secondsRemaining);
        RefreshAttentionState(false);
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

    private SessionMinuteRewardsWindowUI FindSceneWindow()
    {
        return SceneObjectLookup.FindSceneObjectIncludingInactive<SessionMinuteRewardsWindowUI>();
    }

    private SessionMinuteRewardsManager FindSceneManager()
    {
        if (SessionMinuteRewardsManager.Instance != null)
            return SessionMinuteRewardsManager.Instance;

        return SceneObjectLookup.FindSceneObjectIncludingInactive<SessionMinuteRewardsManager>();
    }
}
