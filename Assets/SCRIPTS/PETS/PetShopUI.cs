using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PetShopUI : MonoBehaviour
{
    private const int IconLoadAttempts = 12;
    private const float IconRetryDelaySeconds = 0.5f;

    private static PetShopUI _instance;

    public static PetShopUI Instance
    {
        get
        {
            if (_instance == null)
                _instance = FindAnyInstance();

            return _instance;
        }
        private set => _instance = value;
    }

    [Header("Main")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI balanceText;
    [SerializeField] private TextMeshProUGUI priceText;
    [SerializeField] private Button rollButton;
    [SerializeField] private Button rewardedGemsButton;
    [SerializeField] private TextMeshProUGUI rewardedGemsText;
    [SerializeField] private Button closeButton;
    [SerializeField] private RewardedAds rewardedAds;
    [SerializeField] private PetRollRevealUI rollRevealUI;
    [SerializeField] private string priceCurrencyId = EconomyCurrencyIds.Gems;

    [Header("Localization")]
    [SerializeField] private string titleDefaultLocalizationKey = "pets.shop.title.default";
    [SerializeField] private string balanceFormatLocalizationKey = "pets.shop.balance.format";
    [SerializeField] private string chanceFormatLocalizationKey = "pets.shop.chance.format";

    [Header("Rarity UI")]
    [SerializeField] private TextMeshProUGUI[] rarityLabels;
    [SerializeField] private TextMeshProUGUI[] chanceTexts;
    [SerializeField] private TextMeshProUGUI[] bonusTexts;
    [SerializeField] private Image[] rarityIcons;
    [SerializeField] private PetRarityColors rarityColors = default;

    private PetEggData currentData;
    private EconomyService _economy;
    private bool _isRollingVisual;
    private readonly List<int> _rarityIconRequestVersion = new();
    private readonly AddressableSpriteLoader iconLoader = new AddressableSpriteLoader();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResolveRewardedAds();
        ResolveRollRevealUI();
        EnsureDefaultRarityColors();
        CloseImmediate();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        EconomyBootstrap.OnInitialized += OnEconomyInitialized;

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(Close);
        }

        if (rewardedGemsButton != null)
        {
            rewardedGemsButton.onClick.RemoveAllListeners();
            rewardedGemsButton.onClick.AddListener(OnRewardedGemsClicked);
        }

        TryBindEconomy(EconomyBootstrap.I);
        RefreshStaticTexts();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
        EconomyBootstrap.OnInitialized -= OnEconomyInitialized;

        if (closeButton != null)
            closeButton.onClick.RemoveAllListeners();

        if (rollButton != null)
            rollButton.onClick.RemoveAllListeners();

        if (rewardedGemsButton != null)
            rewardedGemsButton.onClick.RemoveAllListeners();

        UnbindEconomy();
    }

    private void OnDestroy()
    {
        iconLoader.ReleaseAll();
    }

    public void Open(PetEggData data)
    {
        if (data == null)
            return;

        if (panel == null)
            panel = gameObject;

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        currentData = data;

        if (!UIWindowManager.TryOpen(panel) && panel != null)
            panel.SetActive(true);

        ResolveRewardedAds();
        ResolveRollRevealUI();
        SetInteractive(!_isRollingVisual);
        RefreshStaticTexts();

        if (rollButton != null)
        {
            rollButton.onClick.RemoveAllListeners();
            rollButton.onClick.AddListener(DoRoll);
        }
    }

    public void Close()
    {
        if (_isRollingVisual)
            return;

        if (panel == null)
            panel = gameObject;

        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);
    }

    private void DoRoll()
    {
        if (_isRollingVisual)
            return;

        if (currentData == null || EconomyBootstrap.I == null || PetInventory.Instance == null)
            return;

        PetDefinition pet = currentData.Roll(PetInventory.Instance);
        if (pet == null)
            return;

        if (!EconomyBootstrap.I.TrySpend(priceCurrencyId, currentData.price, "Pet Egg Roll"))
        {
            UiGameFeedback.ShowInsufficientCurrency(priceCurrencyId);
            return;
        }

        PetInventory.Instance.AddPet(pet);

        ResolveRollRevealUI();
        if (rollRevealUI != null)
        {
            SetInteractive(false);
            _isRollingVisual = true;
            rollRevealUI.Play(currentData, pet, OnRollRevealFinished);
            return;
        }

        Close();
    }

    private void OnRewardedGemsClicked()
    {
        if (_isRollingVisual)
            return;

        ResolveRewardedAds();
        if (rewardedAds == null)
            return;

        rewardedAds.ShowPetGemsRewarded();
    }

    private void CloseImmediate()
    {
        if (panel == null)
            panel = gameObject;

        if (!UIWindowManager.TryClose(panel, true) && panel != null)
            panel.SetActive(false);
    }

    private void RefreshStaticTexts()
    {
        RefreshHeader();
        RefreshPrice();
        RefreshRewardedButton();
        RefreshRarityBlocks();
    }

    private void RefreshHeader()
    {
        if (titleText != null)
        {
            titleText.text = string.IsNullOrWhiteSpace(currentData != null ? currentData.eggName : null)
                ? GameLocalization.Tr(titleDefaultLocalizationKey, "Pet Egg")
                : currentData.eggName;
        }

        if (balanceText != null)
        {
            long balance = _economy != null ? _economy.Get(priceCurrencyId) : 0L;
            string formattedBalance = NumberFormatter.FormatAmount(balance);
            balanceText.text = FormatLocalized(balanceFormatLocalizationKey, "Gems: {0}", formattedBalance);
        }
    }

    private void RefreshPrice()
    {
        if (priceText == null)
            return;

        priceText.text = currentData != null
            ? NumberFormatter.FormatAmount(currentData.price)
            : string.Empty;
    }

    private void RefreshRewardedButton()
    {
        ResolveRewardedAds();

        if (rewardedGemsText != null)
        {
            long rewardAmount = rewardedAds != null ? rewardedAds.PetGemsRewardAmount : 3L;
            rewardedGemsText.text = $"+{Mathf.Max(0L, rewardAmount)}";
        }

        if (rewardedGemsButton != null)
            rewardedGemsButton.interactable = rewardedAds != null && !_isRollingVisual;
    }

    private void RefreshRarityBlocks()
    {
        int maxCount = 0;
        maxCount = Mathf.Max(maxCount, rarityLabels != null ? rarityLabels.Length : 0);
        maxCount = Mathf.Max(maxCount, chanceTexts != null ? chanceTexts.Length : 0);
        maxCount = Mathf.Max(maxCount, bonusTexts != null ? bonusTexts.Length : 0);
        maxCount = Mathf.Max(maxCount, rarityIcons != null ? rarityIcons.Length : 0);
        EnsureRarityIconStateSize(maxCount);

        for (int i = 0; i < maxCount; i++)
        {
            bool hasEntry = currentData != null && currentData.pets != null && i < currentData.pets.Length && currentData.pets[i].pet != null;
            PetDefinition pet = hasEntry ? currentData.pets[i].pet : null;
            string rarityText = hasEntry ? PetRarityPresentation.GetLocalizedRarity(pet.rarity) : string.Empty;
            string chanceValueText = hasEntry ? $"{currentData.pets[i].chance:0.#}%" : string.Empty;
            string chanceText = hasEntry
                ? FormatLocalized(chanceFormatLocalizationKey, "Chance: {0}", chanceValueText)
                : string.Empty;
            string bonusText = hasEntry ? FormatBonus(pet) : string.Empty;

            if (rarityLabels != null && i < rarityLabels.Length && rarityLabels[i] != null)
            {
                rarityLabels[i].color = hasEntry ? rarityColors.GetColor(pet.rarity) : Color.white;

                if (chanceTexts == null || i >= chanceTexts.Length || chanceTexts[i] == null)
                    rarityLabels[i].text = hasEntry ? $"{rarityText}\n<size=75%>{chanceText}</size>" : string.Empty;
                else
                    rarityLabels[i].text = rarityText;
            }

            if (chanceTexts != null && i < chanceTexts.Length && chanceTexts[i] != null)
                chanceTexts[i].text = chanceText;

            if (bonusTexts != null && i < bonusTexts.Length && bonusTexts[i] != null)
                bonusTexts[i].text = bonusText;

            if (rarityIcons != null && i < rarityIcons.Length && rarityIcons[i] != null)
            {
                Image rarityIcon = rarityIcons[i];
                rarityIcon.sprite = null;
                rarityIcon.enabled = false;
                rarityIcon.preserveAspect = false;

                int requestVersion = InvalidateRarityIconRequest(i);
                if (hasEntry)
                    StartCoroutine(LoadRarityIconRoutine(i, rarityIcon, pet, requestVersion));
            }
        }
    }

    private string FormatBonus(PetDefinition pet)
    {
        return PetBonusPresentation.FormatShort(pet);
    }

    private string FormatLocalized(string key, string fallbackFormat, params object[] args)
    {
        string format = GameLocalization.Tr(key, fallbackFormat);
        if (args == null || args.Length == 0)
            return format;

        try
        {
            return string.Format(format, args);
        }
        catch
        {
            return format;
        }
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        RefreshStaticTexts();
    }

    private void OnEconomyInitialized(EconomyService economy)
    {
        TryBindEconomy(economy);
        RefreshHeader();
    }

    private void OnBalanceChanged(BalanceChanged change)
    {
        if (!string.Equals(change.Id, priceCurrencyId, System.StringComparison.OrdinalIgnoreCase))
            return;

        RefreshHeader();
    }

    private void TryBindEconomy(EconomyService economy)
    {
        if (ReferenceEquals(_economy, economy))
            return;

        UnbindEconomy();
        _economy = economy;

        if (_economy != null)
            _economy.OnBalanceChanged += OnBalanceChanged;
    }

    private void UnbindEconomy()
    {
        if (_economy == null)
            return;

        _economy.OnBalanceChanged -= OnBalanceChanged;
        _economy = null;
    }

    private void ResolveRewardedAds()
    {
        if (rewardedAds != null)
            return;

        RewardedAds[] all = Resources.FindObjectsOfTypeAll<RewardedAds>();
        for (int i = 0; i < all.Length; i++)
        {
            RewardedAds candidate = all[i];
            if (candidate == null || !candidate.gameObject.scene.IsValid())
                continue;

            rewardedAds = candidate;
            return;
        }
    }

    private void ResolveRollRevealUI()
    {
        if (rollRevealUI != null)
            return;

        PetRollRevealUI[] all = Resources.FindObjectsOfTypeAll<PetRollRevealUI>();
        for (int i = 0; i < all.Length; i++)
        {
            PetRollRevealUI candidate = all[i];
            if (candidate == null || !candidate.gameObject.scene.IsValid())
                continue;

            rollRevealUI = candidate;
            return;
        }
    }

    private void OnRollRevealFinished()
    {
        _isRollingVisual = false;
        SetInteractive(true);
        RefreshStaticTexts();
    }

    private void SetInteractive(bool value)
    {
        if (rollButton != null)
            rollButton.interactable = value;

        if (closeButton != null)
            closeButton.interactable = value;

        if (rewardedGemsButton != null)
            rewardedGemsButton.interactable = value && rewardedAds != null;
    }

    private static PetShopUI FindAnyInstance()
    {
        PetShopUI[] all = Resources.FindObjectsOfTypeAll<PetShopUI>();
        for (int i = 0; i < all.Length; i++)
        {
            PetShopUI candidate = all[i];
            if (candidate == null)
                continue;

            if (!candidate.gameObject.scene.IsValid())
                continue;

            return candidate;
        }

        return null;
    }

    private System.Collections.IEnumerator LoadRarityIconRoutine(
        int index,
        Image target,
        PetDefinition definition,
        int requestVersion)
    {
        string iconKey = GetIconKey(definition);
        Sprite loadedSprite = null;
        yield return iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, sprite => loadedSprite = sprite);

        if (!IsRarityIconRequestCurrent(index, requestVersion) || target == null)
            yield break;

        target.sprite = loadedSprite;
        target.enabled = loadedSprite != null;
        target.preserveAspect = loadedSprite != null;
    }

    private void EnsureRarityIconStateSize(int size)
    {
        while (_rarityIconRequestVersion.Count < size)
            _rarityIconRequestVersion.Add(0);
    }

    private void EnsureDefaultRarityColors()
    {
        if (rarityColors.common.a > 0f ||
            rarityColors.uncommon.a > 0f ||
            rarityColors.rare.a > 0f ||
            rarityColors.epic.a > 0f ||
            rarityColors.legendary.a > 0f)
        {
            return;
        }

        rarityColors = PetRarityColors.CreateDefault();
    }

    private int InvalidateRarityIconRequest(int index)
    {
        if (index < 0 || index >= _rarityIconRequestVersion.Count)
            return -1;

        int newVersion = _rarityIconRequestVersion[index] + 1;
        _rarityIconRequestVersion[index] = newVersion;
        return newVersion;
    }

    private bool IsRarityIconRequestCurrent(int index, int requestVersion)
    {
        return index >= 0 &&
               index < _rarityIconRequestVersion.Count &&
               _rarityIconRequestVersion[index] == requestVersion;
    }

    private static string GetIconKey(PetDefinition definition)
    {
        return definition != null && !string.IsNullOrWhiteSpace(definition.IconAddressKey)
            ? definition.IconAddressKey.Trim()
            : string.Empty;
    }
}
