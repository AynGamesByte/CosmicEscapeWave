using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UpgradeUI : MonoBehaviour
{
    [Serializable]
    private class UpgradeRowUI
    {
        [Min(1)] public int levelsToBuy = 1;
        public UpgradeComponent upgradeOverride;
        public TMP_Text currentLevelText;
        public TMP_Text nextLevelText;
        public TMP_Text costText;
        public Button upgradeButton;
        public GameObject deltaRoot;
        public GameObject arrowRoot;
    }

    [Header("Links")]
    [SerializeField] private UpgradeComponent upgrade;

    [Header("Rows")]
    [SerializeField] private UpgradeRowUI[] rows;

    [Header("Display")]
    [SerializeField] private int displayLevelOffset = 0;
    [SerializeField] private string maxTextKey = "ui.max";
    [SerializeField] private string maxTextFallback = "MAX";

    private string _maxText = "MAX";
    private readonly List<UpgradeComponent> _subscribedUpgrades = new();

    private void Awake()
    {
        if (upgrade == null) upgrade = GetComponentInParent<UpgradeComponent>();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        SubscribeUpgrade(upgrade);
        SubscribeRowOverrideUpgrades();

        if (EconomyBootstrap.I != null)
            EconomyBootstrap.I.OnBalanceChanged += OnBalanceChanged;

        BindButtons();
        ApplyFonts();
        RefreshLocalizedFragments();
        Refresh();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        UnsubscribeUpgrades();

        if (EconomyBootstrap.I != null)
            EconomyBootstrap.I.OnBalanceChanged -= OnBalanceChanged;

        UnbindButtons();
    }

    private void BindButtons()
    {
        if (rows == null) return;

        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            if (row == null || row.upgradeButton == null) continue;

            int index = i;
            row.upgradeButton.onClick.AddListener(() => OnRowClicked(index));
        }
    }

    private void UnbindButtons()
    {
        if (rows == null) return;

        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            if (row == null || row.upgradeButton == null) continue;
            row.upgradeButton.onClick.RemoveAllListeners();
        }
    }

    private void OnBalanceChanged(BalanceChanged _)
    {
        Refresh();
    }

    private void OnRowClicked(int rowIndex)
    {
        if (rows == null || rowIndex < 0 || rowIndex >= rows.Length) return;
        var row = rows[rowIndex];
        if (row == null) return;

        TryBuyLevels(GetRowUpgrade(row), Mathf.Max(1, row.levelsToBuy));
        Refresh();
    }

    private void TryBuyLevels(UpgradeComponent rowUpgrade, int requestedLevels)
    {
        if (rowUpgrade == null || rowUpgrade.Config == null) return;

        int currentLevel = rowUpgrade.Level;
        int buyCount = GetBuyableCount(currentLevel, requestedLevels, rowUpgrade.Config.maxLevel);
        if (buyCount <= 0)
        {
            UiGameFeedback.ShowMaxLevel();
            return;
        }

        long totalCost = GetTotalCost(rowUpgrade, currentLevel, buyCount);
        if (totalCost > 0)
        {
            if (EconomyBootstrap.I == null) return;
            if (!EconomyBootstrap.I.CanAfford(rowUpgrade.Config.currencyId, totalCost))
            {
                UiGameFeedback.ShowInsufficientCurrency(rowUpgrade.Config.currencyId);
                return;
            }
        }

        bool upgradedAny = false;
        for (int i = 0; i < buyCount; i++)
        {
            if (!rowUpgrade.TryUpgrade())
            {
                if (!upgradedAny)
                    UiGameFeedback.ShowInsufficientCurrency(rowUpgrade.Config.currencyId);
                break;
            }

            upgradedAny = true;
        }
    }

    private void Refresh()
    {
        if (rows == null) return;

        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            if (row == null) continue;

            UpgradeComponent rowUpgrade = GetRowUpgrade(row);
            int currentLevel = rowUpgrade != null ? rowUpgrade.Level : 0;
            int maxLevel = (rowUpgrade != null && rowUpgrade.Config != null) ? rowUpgrade.Config.maxLevel : -1;
            int request = Mathf.Max(1, row.levelsToBuy);
            int buyCount = GetBuyableCount(currentLevel, request, maxLevel);
            int nextLevel = currentLevel + buyCount;
            int currentDisplay = Mathf.Max(0, currentLevel + displayLevelOffset);
            int nextDisplay = Mathf.Max(0, nextLevel + displayLevelOffset);

            bool isMaxState = buyCount <= 0;
            SetRowMaxState(row, isMaxState);

            if (!isMaxState)
            {
                if (row.currentLevelText) row.currentLevelText.text = currentDisplay.ToString();
                if (row.nextLevelText) row.nextLevelText.text = nextDisplay.ToString();
            }

            if (rowUpgrade == null || rowUpgrade.Config == null)
            {
                if (row.costText) row.costText.text = "-";
                if (row.upgradeButton) row.upgradeButton.interactable = false;
                continue;
            }

            if (isMaxState)
            {
                if (row.costText) row.costText.text = _maxText;
                if (row.upgradeButton) row.upgradeButton.interactable = rowUpgrade != null && rowUpgrade.Config != null;
                continue;
            }

            long totalCost = GetTotalCost(rowUpgrade, currentLevel, buyCount);
            if (row.costText) row.costText.text = NumberFormatter.FormatCurrency(totalCost);

            if (row.upgradeButton) row.upgradeButton.interactable = true;
        }
    }

    private long GetTotalCost(UpgradeComponent rowUpgrade, int fromLevel, int count)
    {
        if (rowUpgrade == null || rowUpgrade.Config == null || count <= 0) return 0;

        long total = 0;
        for (int i = 0; i < count; i++)
            total += rowUpgrade.Config.GetCostForNextLevel(fromLevel + i);

        return total;
    }

    private static int GetBuyableCount(int currentLevel, int requested, int maxLevel)
    {
        if (requested <= 0) return 0;
        if (maxLevel < 0) return requested;

        int remaining = Mathf.Max(0, maxLevel - currentLevel);
        return Mathf.Min(requested, remaining);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        RefreshLocalizedFragments();
        Refresh();
    }

    private void ApplyFonts()
    {
        if (rows == null)
            return;

        for (int i = 0; i < rows.Length; i++)
        {
            UpgradeRowUI row = rows[i];
            if (row == null)
                continue;

            GameLocalization.ApplyCurrentFont(row.currentLevelText);
            GameLocalization.ApplyCurrentFont(row.nextLevelText);
            GameLocalization.ApplyCurrentFont(row.costText);
        }
    }

    private void RefreshLocalizedFragments()
    {
        _maxText = GameLocalization.Tr(maxTextKey, maxTextFallback);
    }

    private UpgradeComponent GetRowUpgrade(UpgradeRowUI row)
    {
        return row != null && row.upgradeOverride != null ? row.upgradeOverride : upgrade;
    }

    private void SubscribeRowOverrideUpgrades()
    {
        if (rows == null)
            return;

        for (int i = 0; i < rows.Length; i++)
        {
            UpgradeRowUI row = rows[i];
            if (row != null)
                SubscribeUpgrade(row.upgradeOverride);
        }
    }

    private void SubscribeUpgrade(UpgradeComponent rowUpgrade)
    {
        if (rowUpgrade == null || _subscribedUpgrades.Contains(rowUpgrade))
            return;

        rowUpgrade.OnChanged += Refresh;
        _subscribedUpgrades.Add(rowUpgrade);
    }

    private void UnsubscribeUpgrades()
    {
        for (int i = 0; i < _subscribedUpgrades.Count; i++)
        {
            UpgradeComponent rowUpgrade = _subscribedUpgrades[i];
            if (rowUpgrade != null)
                rowUpgrade.OnChanged -= Refresh;
        }

        _subscribedUpgrades.Clear();
    }

    private static void SetRowMaxState(UpgradeRowUI row, bool isMaxState)
    {
        if (row == null)
            return;

        if (row.currentLevelText != null)
            row.currentLevelText.gameObject.SetActive(!isMaxState);

        if (row.nextLevelText != null)
            row.nextLevelText.gameObject.SetActive(!isMaxState);

        if (row.deltaRoot != null)
            row.deltaRoot.SetActive(!isMaxState);

        if (row.arrowRoot != null)
            row.arrowRoot.SetActive(!isMaxState);
    }
}
