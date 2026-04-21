using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class QuestItemView : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text rewardText;
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private TMP_Text claimedText;
    [SerializeField] private TMP_Text inProgressText;
    [SerializeField] private Image rewardIcon;
    [SerializeField] private Sprite moneyRewardSprite;
    [SerializeField] private Sprite gemsRewardSprite;
    [SerializeField] private Button claimButton;
    [SerializeField] private TMP_Text claimButtonText;
    [SerializeField] private GameObject claimButtonRoot;
    [SerializeField] private GameObject claimedRoot;
    [SerializeField] private GameObject inProgressRoot;

    public void Bind(QuestStateSnapshot snapshot, Action onClaim)
    {
        QuestDefinition definition = snapshot.Definition;
        if (definition == null)
            return;

        if (titleText != null)
        {
            UiTextUtility.ApplyCurrentFonts(titleText);
            titleText.text = GameLocalization.Tr(definition.titleKey, definition.fallbackTitle);
        }

        if (rewardText != null)
        {
            UiTextUtility.ApplyCurrentFonts(rewardText);
            rewardText.text = FormatReward(definition);
        }

        RefreshRewardIcon(definition);

        if (claimButtonText != null)
        {
            UiTextUtility.ApplyCurrentFonts(claimButtonText);
            claimButtonText.text = GameLocalization.Tr("quests.window.claim", "Claim");
        }

        RefreshStateTexts(snapshot);

        bool showClaimButton = snapshot.IsClaimable;
        if (claimButtonRoot != null)
            claimButtonRoot.SetActive(showClaimButton);
        else if (claimButton != null)
            claimButton.gameObject.SetActive(showClaimButton);

        if (claimedRoot != null)
            claimedRoot.SetActive(snapshot.IsClaimed);

        if (inProgressRoot != null)
            inProgressRoot.SetActive(snapshot.ClaimState == QuestClaimState.InProgress);

        if (stateText != null)
        {
            UiTextUtility.ApplyCurrentFonts(stateText);
            stateText.text = snapshot.ClaimState switch
            {
                QuestClaimState.Claimed => GameLocalization.Tr("quests.window.claimed", "Claimed"),
                QuestClaimState.Claimable => string.Empty,
                _ => GameLocalization.Tr("quests.window.in_progress", "In progress")
            };
        }

        if (claimButton != null)
        {
            claimButton.onClick.RemoveAllListeners();
            claimButton.interactable = snapshot.IsClaimable;
            if (snapshot.IsClaimable && onClaim != null)
                claimButton.onClick.AddListener(() => onClaim());
        }
    }

    private void RefreshStateTexts(QuestStateSnapshot snapshot)
    {
        TMP_Text resolvedClaimedText = claimedText != null
            ? claimedText
            : FindStateText(claimedRoot);

        if (resolvedClaimedText != null)
        {
            UiTextUtility.ApplyCurrentFonts(resolvedClaimedText);
            resolvedClaimedText.text = GameLocalization.Tr("quests.window.claimed", "Claimed");
        }

        TMP_Text resolvedInProgressText = inProgressText != null
            ? inProgressText
            : FindStateText(inProgressRoot);

        if (resolvedInProgressText != null)
        {
            UiTextUtility.ApplyCurrentFonts(resolvedInProgressText);
            resolvedInProgressText.text = GameLocalization.Tr("quests.window.in_progress", "In progress");
        }
    }

    private static string FormatReward(QuestDefinition definition)
    {
        if (definition == null)
            return string.Empty;

        if (definition.rewardType == QuestRewardType.Money)
            return NumberFormatter.FormatCurrency(definition.rewardAmount);

        return definition.rewardAmount.ToString();
    }

    private void RefreshRewardIcon(QuestDefinition definition)
    {
        if (rewardIcon == null || definition == null)
            return;

        Sprite targetSprite = definition.rewardType == QuestRewardType.Money
            ? moneyRewardSprite
            : gemsRewardSprite;

        if (targetSprite != null)
            rewardIcon.sprite = targetSprite;
    }

    private static TMP_Text FindStateText(GameObject root)
    {
        return UiTextUtility.FindFirstTextInRoot(root);
    }

    public RectTransform GetRewardFlySource()
    {
        if (rewardIcon != null)
            return rewardIcon.rectTransform;

        return transform as RectTransform;
    }

    public Sprite GetRewardFlySprite()
    {
        return rewardIcon != null ? rewardIcon.sprite : null;
    }
}
