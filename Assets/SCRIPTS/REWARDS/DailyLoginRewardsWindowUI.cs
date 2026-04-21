using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DailyLoginRewardsWindowUI : MonoBehaviour
{
    [Header("Window")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;

    [Header("Content")]
    [SerializeField] private Transform content;
    [SerializeField] private Transform featuredContent;
    [SerializeField] private DailyLoginRewardSlotView itemPrefab;

    [Header("Texts")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text infoText;

    [Header("Links")]
    [SerializeField] private DailyLoginRewardsManager rewardsManager;

    private readonly List<DailyLoginRewardSlotView> _itemPool = new List<DailyLoginRewardSlotView>(8);
    private readonly List<DailyLoginRewardSlotView> _featuredPool = new List<DailyLoginRewardSlotView>(2);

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
        int featuredCount = featuredContent != null && rewardCount > 0 ? 1 : 0;
        int regularCount = Mathf.Max(0, rewardCount - featuredCount);

        EnsurePool(_itemPool, content, regularCount);
        EnsurePool(_featuredPool, featuredContent, featuredCount);

        for (int i = 0; i < _itemPool.Count; i++)
        {
            DailyLoginRewardSlotView view = _itemPool[i];
            bool shouldShow = i < regularCount;
            if (view == null)
                continue;

            view.gameObject.SetActive(shouldShow);
            if (!shouldShow)
                continue;

            view.Bind(rewardsManager, i);
        }

        for (int i = 0; i < _featuredPool.Count; i++)
        {
            DailyLoginRewardSlotView view = _featuredPool[i];
            bool shouldShow = i < featuredCount;
            if (view == null)
                continue;

            view.gameObject.SetActive(shouldShow);
            if (!shouldShow)
                continue;

            view.Bind(rewardsManager, regularCount + i);
        }
    }

    private void EnsurePool(List<DailyLoginRewardSlotView> pool, Transform parent, int requiredCount)
    {
        if (pool == null || parent == null)
            return;

        for (int i = pool.Count; i < requiredCount; i++)
        {
            DailyLoginRewardSlotView instance = Instantiate(itemPrefab, parent);
            pool.Add(instance);
        }
    }

    private void RefreshStaticTexts()
    {
        if (titleText != null)
            titleText.text = GameLocalization.Tr("daily_rewards.window.title", "Daily Rewards");

        if (infoText != null)
            infoText.text = GameLocalization.Tr("daily_rewards.window.reset_notice", "Missing a day resets your progress.");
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

    private DailyLoginRewardsManager FindSceneManager()
    {
        if (DailyLoginRewardsManager.Instance != null)
            return DailyLoginRewardsManager.Instance;

        return SceneObjectLookup.FindSceneObjectIncludingInactive<DailyLoginRewardsManager>();
    }
}
