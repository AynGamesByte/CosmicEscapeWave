using System.Collections;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BrainrotSellWindow : MonoBehaviour
{
    private const int IconLoadAttempts = 12;
    private const float IconRetryDelaySeconds = 0.5f;

    [Header("Window")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;

    [Header("Links")]
    [SerializeField] private BrainrotDatabase database;
    [SerializeField] private BrainrotCarrier carrier;

    [Header("Economy")]
    [SerializeField] private string currencyId = "money";

    [Header("UI")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text incomePerSecText;
    [SerializeField] private TMP_Text sellPriceText;
    [SerializeField] private Button sellButton;

    [Header("Text Defaults")]
    [SerializeField] private string emptyNameText = "-";
    [SerializeField] private string emptyIncomeText = "$0/s";
    [SerializeField] private string emptySellPriceText = "$0";
    [SerializeField] private string perSecondSuffixKey = "unit.per_second_short";

    private readonly AddressableSpriteLoader _iconLoader = new AddressableSpriteLoader();
    private int _iconRequestVersion;
    private string _currentIconKey;
    private string _perSecondSuffix = "/s";

    private void Awake()
    {
        if (panel == null) panel = gameObject;
        if (database == null) database = FindObjectOfType<BrainrotSpawnVolume>()?.database;
        if (carrier == null) carrier = FindObjectOfType<BrainrotCarrier>();
        ApplyFonts();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        ApplyFonts();
        RefreshLocalizedFragments();

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        if (sellButton != null)
            sellButton.onClick.AddListener(OnSellClicked);

        if (carrier != null)
            carrier.OnChanged += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);

        if (sellButton != null)
            sellButton.onClick.RemoveListener(OnSellClicked);

        if (carrier != null)
            carrier.OnChanged -= Refresh;
    }

    private void OnDestroy()
    {
        _iconLoader.ReleaseAll();
    }

    public void Open()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(panel) && panel != null)
            panel.SetActive(true);

        Refresh();
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);
    }

    private void OnSellClicked()
    {
        if (carrier == null) return;
        if (database == null) return;
        if (EconomyBootstrap.I == null) return;

        var instance = carrier.GetActive();
        if (instance == null) return;

        database.Warmup();
        var def = database.GetBrainrot(instance.definitionId);
        if (def == null) return;
        BrainrotModDefinition mod = database.GetMod(instance.modId);

        long sellPrice = BrainrotSellPricing.GetSellPrice(def, mod, instance.level);
        var sold = carrier.TakeActive();
        if (sold == null) return;

        if (sellPrice > 0)
            EconomyBootstrap.I.Add(currencyId, sellPrice, "Brainrot Sell");

        Refresh();
    }

    private void Refresh()
    {
        if (database != null)
            database.Warmup();

        BrainrotInstance instance = carrier != null ? carrier.GetActive() : null;
        BrainrotDefinition def = null;
        long sellPrice = 0;
        string incomeText = emptyIncomeText;

        if (instance != null && database != null)
        {
            def = database.GetBrainrot(instance.definitionId);
            if (def != null)
            {
                BrainrotModDefinition mod = database.GetMod(instance.modId);
                double income = BrainrotModRuntime.ApplyIncomeMultiplier(def.GetIncomePerSec(instance.level), mod);
                incomeText = NumberFormatter.FormatCurrency(income) + _perSecondSuffix;
                sellPrice = BrainrotSellPricing.GetSellPrice(def, mod, instance.level);
            }
        }

        if (iconImage != null)
        {
            string iconKey = def != null ? def.iconAddressKey : null;
            iconKey = string.IsNullOrWhiteSpace(iconKey) ? string.Empty : iconKey.Trim();
            bool iconKeyChanged = !string.Equals(_currentIconKey, iconKey, StringComparison.Ordinal);

            if (iconKeyChanged)
            {
                _currentIconKey = iconKey;
                _iconRequestVersion++;
            }

            if (string.IsNullOrWhiteSpace(iconKey))
            {
                SetSellIcon(null);
            }
            else if (iconKeyChanged)
            {
                int requestVersion = _iconRequestVersion;
                SetSellIcon(null);
                StartCoroutine(LoadSellIconRoutine(iconKey, requestVersion));
            }
        }

        if (nameText != null)
            nameText.text = def != null ? GameLocalization.BrainrotName(def) : emptyNameText;

        if (incomePerSecText != null)
            incomePerSecText.text = incomeText;

        if (sellPriceText != null)
            sellPriceText.text = NumberFormatter.FormatCurrency(sellPrice);

        if (sellButton != null)
            sellButton.interactable = def != null;
    }

    private IEnumerator LoadSellIconRoutine(string iconKey, int requestVersion)
    {
        Sprite icon = null;
        yield return _iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, loaded => icon = loaded);

        if (_iconRequestVersion != requestVersion)
            yield break;

        if (iconImage == null)
            yield break;

        SetSellIcon(icon);
    }

    private void SetSellIcon(Sprite icon)
    {
        if (iconImage == null)
            return;

        iconImage.sprite = icon;
        bool hasIcon = icon != null;
        iconImage.enabled = hasIcon;

        if (iconImage.gameObject.activeSelf != hasIcon)
            iconImage.gameObject.SetActive(hasIcon);
    }

    private void RefreshLocalizedFragments()
    {
        _perSecondSuffix = GameLocalization.Tr(perSecondSuffixKey, "/s");
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        RefreshLocalizedFragments();
        Refresh();
    }

    private void ApplyFonts()
    {
        GameLocalization.ApplyCurrentFont(nameText);
        GameLocalization.ApplyCurrentFont(incomePerSecText);
        GameLocalization.ApplyCurrentFont(sellPriceText);
    }
}
