using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BrainrotSlotUI : MonoBehaviour, IWorldUiTimedUpdatable
{
    [Header("Links")]
    [SerializeField] private BrainrotSlot slot;

    [Header("UI")]
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text rarityText;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text incomeText;
    [SerializeField] private TMP_Text storedText;
    [SerializeField] private TMP_Text upgradeCostText;
    [SerializeField] private Button upgradeButton;
    [SerializeField] private BrainrotRarityColorPalette rarityColors;

    [Header("Update")]
    [SerializeField] private float refreshInterval = 0.25f;
    [SerializeField] private string levelFormatKey = "label.level_short_format";
    [SerializeField] private string perSecondSuffixKey = "unit.per_second_short";

    private long _lastStoredShown = long.MinValue;
    private long _lastUpgradeCostShown = long.MinValue;
    private bool _lastUpgradeInteractable;
    private bool _hasUpgradeInteractableState;
    private string _levelFormat = "Lv {0}";
    private string _perSecondSuffix = "/s";

    public float WorldUiRefreshInterval => refreshInterval;

    private void Awake()
    {
        DisableLocalizedOverride(nameText);
        DisableLocalizedOverride(rarityText);
        DisableLocalizedOverride(levelText);
        DisableLocalizedOverride(incomeText);
        DisableLocalizedOverride(storedText);
        DisableLocalizedOverride(upgradeCostText);
        ApplyFonts();
    }

    public void Bind(BrainrotSlot targetSlot)
    {
        slot = targetSlot;
        RefreshAll();
    }

    private void OnEnable()
    {
        if (slot == null) slot = GetComponentInParent<BrainrotSlot>();
        if (slot != null) slot.OnChanged += RefreshAll;
        GameLocalization.LanguageChanged += OnLanguageChanged;
        WorldUiUpdateSystem.RegisterTimed(this);
        ApplyFonts();

        if (upgradeButton != null)
            upgradeButton.onClick.AddListener(OnUpgradeClicked);

        RefreshLocalizedFragments();
        RefreshAll();
    }

    private void OnDisable()
    {
        if (slot != null) slot.OnChanged -= RefreshAll;
        GameLocalization.LanguageChanged -= OnLanguageChanged;
        WorldUiUpdateSystem.UnregisterTimed(this);

        if (upgradeButton != null)
            upgradeButton.onClick.RemoveListener(OnUpgradeClicked);
    }

    public void WorldUiTimedUpdate()
    {
        RefreshDynamic();
    }

    private void RefreshAll()
    {
        RefreshOwnershipControls();
        RefreshStatic();
        RefreshDynamic();
    }

    private void RefreshOwnershipControls()
    {
        bool canControl = slot != null && slot.IsPlayerOwned;

        if (upgradeButton != null)
            upgradeButton.gameObject.SetActive(canControl);

        if (upgradeCostText != null)
            upgradeCostText.gameObject.SetActive(canControl);
    }

    private void RefreshStatic()
    {
        if (slot == null || slot.Current == null)
        {
            if (nameText) nameText.text = "-";
            if (rarityText)
            {
                rarityText.text = "-";
                if (rarityColors != null)
                    rarityText.color = rarityColors.DefaultColor;
            }
            if (levelText) levelText.text = FormatLevel(0);
            if (incomeText) incomeText.text = "$0" + _perSecondSuffix;
            return;
        }

        var def = slot.GetDefinition();
        if (def == null) return;

        if (nameText) nameText.text = GameLocalization.BrainrotName(def);
        if (rarityText)
        {
            rarityText.text = GameLocalization.Rarity(def.rarity);
            if (rarityColors != null)
                rarityText.color = rarityColors.GetColor(def.rarity);
        }
        if (levelText) levelText.text = FormatLevel(slot.Current.level);
        if (incomeText)
        {
            double income = slot.GetIncomePerSecond();
            incomeText.text = NumberFormatter.FormatCurrency(income) + _perSecondSuffix;
        }
    }

    private void RefreshDynamic()
    {
        bool canControl = slot != null && slot.IsPlayerOwned;

        if (slot == null || slot.Current == null)
        {
            if (storedText && _lastStoredShown != 0)
            {
                storedText.text = "$0";
                _lastStoredShown = 0;
            }

            if (canControl && upgradeCostText && _lastUpgradeCostShown != -1)
            {
                upgradeCostText.text = "-";
                _lastUpgradeCostShown = -1;
            }

            if (canControl && upgradeButton && (!_hasUpgradeInteractableState || _lastUpgradeInteractable))
            {
                upgradeButton.interactable = false;
                _lastUpgradeInteractable = false;
                _hasUpgradeInteractableState = true;
            }

            return;
        }

        long storedAmount = slot.GetCollectableAmount();
        if (storedText && _lastStoredShown != storedAmount)
        {
            storedText.text = NumberFormatter.FormatCurrency(storedAmount);
            _lastStoredShown = storedAmount;
        }

        if (canControl)
        {
            long cost = slot.GetUpgradeCost();
            if (upgradeCostText && _lastUpgradeCostShown != cost)
            {
                upgradeCostText.text = NumberFormatter.FormatCurrency(cost);
                _lastUpgradeCostShown = cost;
            }
        }

        if (canControl && upgradeButton)
        {
            bool canUpgrade = slot.Current != null;
            if (!_hasUpgradeInteractableState || _lastUpgradeInteractable != canUpgrade)
            {
                upgradeButton.interactable = canUpgrade;
                _lastUpgradeInteractable = canUpgrade;
                _hasUpgradeInteractableState = true;
            }
        }
    }

    private void OnUpgradeClicked()
    {
        if (slot == null) return;
        if (slot.TryUpgrade())
        {
            RefreshAll();
            return;
        }

        UiGameFeedback.ShowInsufficientCurrency(slot.IncomeCurrencyId);
    }

    private void RefreshLocalizedFragments()
    {
        _levelFormat = GameLocalization.Tr(levelFormatKey, "Lv {0}");
        _perSecondSuffix = GameLocalization.Tr(perSecondSuffixKey, "/s");
    }

    private string FormatLevel(int level)
    {
        try
        {
            return string.Format(_levelFormat, level);
        }
        catch
        {
            return "Lv " + level;
        }
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        RefreshLocalizedFragments();
        RefreshStatic();
    }

    private void ApplyFonts()
    {
        GameLocalization.ApplyCurrentFont(nameText);
        GameLocalization.ApplyCurrentFont(rarityText);
        GameLocalization.ApplyCurrentFont(levelText);
        GameLocalization.ApplyCurrentFont(incomeText);
        GameLocalization.ApplyCurrentFont(storedText);
        GameLocalization.ApplyCurrentFont(upgradeCostText);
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
