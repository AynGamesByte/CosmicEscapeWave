using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class QuestWindowUI : MonoBehaviour
{
    [Header("Main")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Transform content;
    [SerializeField] private QuestItemView itemPrefab;
    [SerializeField] private Button closeButton;

    [Header("Texts")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text emptyText;

    [Header("Optional")]
    [SerializeField] private QuestManager questManager;
    [SerializeField] private UIRewardFlyAnimator rewardFlyAnimator;

    private readonly List<QuestItemView> itemPool = new();

    private void Awake()
    {
        if (panel == null)
            panel = gameObject;

        if (questManager == null)
            questManager = QuestManager.Instance != null
                ? QuestManager.Instance
                : SceneObjectLookup.FindSceneObjectIncludingInactive<QuestManager>();

        if (rewardFlyAnimator == null)
            rewardFlyAnimator = UIRewardFlyAnimator.Instance;

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
        }
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (questManager == null)
            questManager = QuestManager.Instance != null
                ? QuestManager.Instance
                : SceneObjectLookup.FindSceneObjectIncludingInactive<QuestManager>();

        if (rewardFlyAnimator == null)
            rewardFlyAnimator = UIRewardFlyAnimator.Instance;

        if (questManager != null)
            questManager.Changed += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (questManager != null)
            questManager.Changed -= Refresh;
    }

    public void Open()
    {
        if (panel == null)
            panel = gameObject;

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(panel) && panel != null && !panel.activeSelf)
            panel.SetActive(true);

        Refresh();
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);
    }

    public void Refresh()
    {
        ApplyStaticTexts();

        if (questManager == null)
            questManager = QuestManager.Instance != null
                ? QuestManager.Instance
                : SceneObjectLookup.FindSceneObjectIncludingInactive<QuestManager>();

        if (content == null || itemPrefab == null || questManager == null)
            return;

        IReadOnlyList<QuestDefinition> definitions = questManager.Quests;
        EnsurePool(definitions.Count);

        for (int i = 0; i < itemPool.Count; i++)
        {
            QuestItemView view = itemPool[i];
            bool shouldShow = i < definitions.Count;

            if (view != null)
                view.gameObject.SetActive(shouldShow);

            if (!shouldShow || view == null)
                continue;

            QuestDefinition definition = definitions[i];
            QuestStateSnapshot snapshot = questManager.GetState(definition);
            view.Bind(snapshot, () => OnClaimClicked(definition, view));
        }

        if (emptyText != null)
            emptyText.gameObject.SetActive(definitions.Count == 0);
    }

    private void OnClaimClicked(QuestDefinition definition, QuestItemView view)
    {
        if (questManager == null || definition == null)
            return;

        if (questManager.TryClaim(definition.id))
        {
            TryPlayClaimEffect(definition, view);
            Refresh();
        }
    }

    private void TryPlayClaimEffect(QuestDefinition definition, QuestItemView view)
    {
        if (rewardFlyAnimator == null)
            rewardFlyAnimator = UIRewardFlyAnimator.Instance;

        if (rewardFlyAnimator == null || view == null)
            return;

        UIRewardFlyTargetType targetType = definition.rewardType == QuestRewardType.Money
            ? UIRewardFlyTargetType.Money
            : UIRewardFlyTargetType.Gems;

        RectTransform source = view.GetRewardFlySource();
        Sprite sprite = view.GetRewardFlySprite();

        if (sprite == null)
            return;

        int iconCount = definition.rewardType == QuestRewardType.Money ? 8 : 10;
        rewardFlyAnimator.TryPlayBurst(source, targetType, sprite, iconCount);
    }

    private void EnsurePool(int count)
    {
        while (itemPool.Count < count)
        {
            QuestItemView view = Instantiate(itemPrefab, content);
            itemPool.Add(view);
        }
    }

    private void ApplyStaticTexts()
    {
        if (titleText != null)
        {
            UiTextUtility.ApplyCurrentFonts(titleText);
            titleText.text = GameLocalization.Tr("quests.window.title", "Quests");
        }

        if (emptyText != null)
        {
            UiTextUtility.ApplyCurrentFonts(emptyText);
            emptyText.text = GameLocalization.Tr("quests.window.empty", "No quests yet");
        }
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        Refresh();
    }
}
