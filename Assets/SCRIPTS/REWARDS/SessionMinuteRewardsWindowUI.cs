using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SessionMinuteRewardsWindowUI : MonoBehaviour
{
    [Header("Window")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;

    [Header("Content")]
    [SerializeField] private Transform content;
    [SerializeField] private SessionMinuteRewardSlotView itemPrefab;

    [Header("Texts")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text infoText;

    [Header("Links")]
    [SerializeField] private SessionMinuteRewardsManager rewardsManager;

    private readonly List<SessionMinuteRewardSlotView> _itemPool = new List<SessionMinuteRewardSlotView>(8);

    private void Awake()
    {
        if (panel == null)
            panel = gameObject;

        if (rewardsManager == null)
            rewardsManager = FindSceneManager();

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        UiTextUtility.DisableLocalizedOverrides(titleText, infoText);
        ApplyFonts();
        RefreshStaticTexts();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (rewardsManager == null)
            rewardsManager = FindSceneManager();

        if (rewardsManager != null)
            rewardsManager.Changed += OnRewardsChanged;

        RefreshStaticTexts();
        RefreshViews();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (rewardsManager != null)
            rewardsManager.Changed -= OnRewardsChanged;
    }

    public void Open()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (panel == null)
            panel = gameObject;

        if (!UIWindowManager.TryOpen(panel) && panel != null)
            panel.SetActive(true);

        if (rewardsManager == null)
            rewardsManager = FindSceneManager();

        if (rewardsManager != null)
            rewardsManager.RefreshPendingRewardSelections();

        RefreshStaticTexts();
        RefreshViews();
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);
    }

    private void RefreshViews()
    {
        if (content == null || itemPrefab == null)
            return;

        int rewardCount = rewardsManager != null ? rewardsManager.RewardCount : 0;
        EnsurePool(rewardCount);

        for (int i = 0; i < _itemPool.Count; i++)
        {
            SessionMinuteRewardSlotView view = _itemPool[i];
            bool shouldShow = i < rewardCount;
            if (view == null)
                continue;

            view.gameObject.SetActive(shouldShow);
            if (!shouldShow)
                continue;

            view.Bind(rewardsManager, i);
        }
    }

    private void EnsurePool(int requiredCount)
    {
        for (int i = _itemPool.Count; i < requiredCount; i++)
        {
            SessionMinuteRewardSlotView instance = Instantiate(itemPrefab, content);
            _itemPool.Add(instance);
        }
    }

    private void RefreshStaticTexts()
    {
        if (titleText != null)
            titleText.text = GameLocalization.Tr("session_rewards.window.title", "Gifts");

        if (infoText != null)
            infoText.text = GameLocalization.Tr("session_rewards.window.reset_notice", "Leaving the game resets progress.");
    }

    private void OnRewardsChanged()
    {
        RefreshViews();
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        RefreshStaticTexts();
        RefreshViews();
    }

    private void ApplyFonts()
    {
        UiTextUtility.ApplyCurrentFonts(titleText, infoText);
    }

    private SessionMinuteRewardsManager FindSceneManager()
    {
        if (SessionMinuteRewardsManager.Instance != null)
            return SessionMinuteRewardsManager.Instance;

        return SceneObjectLookup.FindSceneObjectIncludingInactive<SessionMinuteRewardsManager>();
    }
}
