using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BrainrotIndexWindow : MonoBehaviour
{
    private const int IconLoadAttempts = 12;
    private const float IconRetryDelaySeconds = 0.5f;

    [Serializable]
    private class CategoryUI
    {
        public string title = "Category";
        [Tooltip("Show all rarities in this category.")]
        public bool allRarities;
        [Tooltip("Used only when All Rarities is disabled.")]
        public BrainrotRarity rarity = BrainrotRarity.Common;
        public Button button;
    }

    [Header("Window")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;

    [Header("Data")]
    [SerializeField] private BrainrotDatabase database;

    [Header("Categories")]
    [SerializeField] private List<CategoryUI> categories = new();
    [SerializeField] private int defaultCategoryIndex;

    [Header("Grid")]
    [SerializeField] private Transform gridRoot;
    [SerializeField] private ScrollRect itemsScrollRect;
    [SerializeField] private BrainrotIndexItemView itemPrefab;

    [Header("Texts (Optional)")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private TMP_Text collectedLabelText;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text rewardLabelText;
    [SerializeField] private TMP_Text rewardText;
    [SerializeField] private string progressFormat = "{0}/{1}";
    [SerializeField] private string rewardFormat = "{0}";
    [SerializeField] private string defaultSubtitle = "All Brainrots";
    [SerializeField] private string titleLocalizationKey = "brainrot.index.title";
    [SerializeField] private string titleFallback = "Index";
    [SerializeField] private string collectedLabelLocalizationKey = "brainrot.index.collected";
    [SerializeField] private string collectedLabelFallback = "Collected";
    [SerializeField] private string rewardLabelLocalizationKey = "brainrot.index.reward";
    [SerializeField] private string rewardLabelFallback = "Reward";

    private readonly List<BrainrotDefinition> _definitions = new(128);
    private readonly List<BrainrotIndexItemView> _viewPool = new(128);
    private readonly Dictionary<BrainrotIndexItemView, int> _viewIconRequestVersion = new(128);
    private readonly Dictionary<BrainrotIndexItemView, string> _viewIconKey = new(128);
    private readonly AddressableSpriteLoader _iconLoader = new AddressableSpriteLoader();

    private int _activeCategoryIndex = -1;
    private int _nextIconRequestVersion;
    private bool _grantingPendingRewards;

    private void Awake()
    {
        if (panel == null)
            panel = gameObject;

        ResolveOptionalTextReferences();

        if (database == null)
        {
            BrainrotSpawnVolume volume = FindObjectOfType<BrainrotSpawnVolume>();
            if (volume != null)
                database = volume.database;
        }

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        BindCategoryButtons();
    }

    private void OnEnable()
    {
        BrainrotIndexState.OnChanged += OnIndexStateChanged;
        GameLocalization.LanguageChanged += OnLanguageChanged;
        ApplyFonts();
        Refresh();
    }

    private void OnDisable()
    {
        BrainrotIndexState.OnChanged -= OnIndexStateChanged;
        GameLocalization.LanguageChanged -= OnLanguageChanged;
    }

    private void OnDestroy()
    {
        _iconLoader.ReleaseAll();
        _viewIconRequestVersion.Clear();
        _viewIconKey.Clear();
    }

    public void Open()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(panel) && panel != null)
            panel.SetActive(true);

        if (_activeCategoryIndex < 0)
            ShowCategory(defaultCategoryIndex, force: true);
        else
            Refresh();
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);
    }

    public void ShowCategoryByIndex(int index)
    {
        ShowCategory(index, force: false);
    }

    private void ShowCategory(int index, bool force)
    {
        int safeIndex = categories.Count == 0
            ? -1
            : Mathf.Clamp(index, 0, categories.Count - 1);

        if (!force && _activeCategoryIndex == safeIndex)
            return;

        _activeCategoryIndex = safeIndex;
        Refresh();
        RefreshCategoryButtons();
        ResetScrollToTop();
    }

    private void Refresh()
    {
        if (TryGrantPendingRewardsIfNeeded())
            return;

        BuildDefinitions();
        RefreshGrid();
        RefreshTexts();
    }

    private void BuildDefinitions()
    {
        _definitions.Clear();
        if (database == null || database.brainrots == null)
            return;

        database.Warmup();
        CategoryUI category = GetActiveCategory();

        for (int i = 0; i < database.brainrots.Count; i++)
        {
            BrainrotDefinition definition = database.brainrots[i];
            if (definition == null || string.IsNullOrWhiteSpace(definition.id))
                continue;

            if (!PassesCategory(definition, category))
                continue;

            _definitions.Add(definition);
        }
    }

    private void RefreshGrid()
    {
        if (gridRoot == null || itemPrefab == null)
            return;

        EnsureViewPool(_definitions.Count);

        for (int i = 0; i < _viewPool.Count; i++)
        {
            BrainrotIndexItemView view = _viewPool[i];
            if (view == null)
                continue;

            if (i >= _definitions.Count)
            {
                MarkViewIconRequestVersion(view);
                _viewIconKey.Remove(view);
                view.gameObject.SetActive(false);
                continue;
            }

            BrainrotDefinition definition = _definitions[i];
            view.gameObject.SetActive(true);

            string iconKey = definition != null ? definition.iconAddressKey : null;
            iconKey = string.IsNullOrWhiteSpace(iconKey) ? string.Empty : iconKey.Trim();
            bool discovered = IsDiscovered(definition);

            if (_viewIconKey.TryGetValue(view, out string currentKey) &&
                string.Equals(currentKey, iconKey, StringComparison.Ordinal))
            {
                view.SetDiscovered(discovered);
                continue;
            }

            _viewIconKey[view] = iconKey;
            int requestVersion = MarkViewIconRequestVersion(view);

            view.Bind(null, discovered);
            if (!string.IsNullOrWhiteSpace(iconKey))
                StartCoroutine(LoadIconForViewRoutine(view, requestVersion, iconKey, definition));
        }
    }

    private IEnumerator LoadIconForViewRoutine(
        BrainrotIndexItemView view,
        int requestVersion,
        string iconKey,
        BrainrotDefinition definition)
    {
        Sprite icon = null;
        yield return _iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, loaded => icon = loaded);

        if (!IsViewIconRequestCurrent(view, requestVersion))
            yield break;

        if (view == null)
            yield break;

        bool discovered = IsDiscovered(definition);
        view.Bind(icon, discovered);
    }

    private int MarkViewIconRequestVersion(BrainrotIndexItemView view)
    {
        if (view == null)
            return -1;

        int version = ++_nextIconRequestVersion;
        _viewIconRequestVersion[view] = version;
        return version;
    }

    private bool IsViewIconRequestCurrent(BrainrotIndexItemView view, int requestVersion)
    {
        if (view == null)
            return false;

        return _viewIconRequestVersion.TryGetValue(view, out int currentVersion) &&
               currentVersion == requestVersion;
    }

    private static bool PassesCategory(BrainrotDefinition definition, CategoryUI category)
    {
        if (definition == null)
            return false;

        if (category == null || category.allRarities)
            return true;

        return definition.rarity == category.rarity;
    }

    private static bool IsDiscovered(BrainrotDefinition definition)
    {
        if (definition == null)
            return false;

        return BrainrotIndexState.IsDiscoveredAnyMod(definition.id);
    }

    private void RefreshTexts()
    {
        CategoryUI category = GetActiveCategory();

        if (titleText != null)
            titleText.text = GameLocalization.Tr(titleLocalizationKey, titleFallback);

        if (subtitleText != null)
        {
            if (category == null || string.IsNullOrWhiteSpace(category.title))
                subtitleText.text = defaultSubtitle;
            else
                subtitleText.text = category.title;
        }

        if (collectedLabelText != null)
            collectedLabelText.text = GameLocalization.Tr(collectedLabelLocalizationKey, collectedLabelFallback);

        if (progressText != null)
        {
            int openedCount = GetOpenedCountForActiveCategory();
            int totalCount = GetTotalCountForActiveCategory();
            progressText.text = string.Format(progressFormat, openedCount, totalCount);
        }

        if (rewardLabelText != null)
            rewardLabelText.text = GameLocalization.Tr(rewardLabelLocalizationKey, rewardLabelFallback);

        if (rewardText != null)
        {
            if (category == null || category.allRarities)
            {
                rewardText.text = string.Empty;
            }
            else
            {
                int rewardAmount = BrainrotIndexState.GetRewardAmount(category.rarity);
                rewardText.text = string.Format(rewardFormat, rewardAmount);
            }
        }
    }

    private CategoryUI GetActiveCategory()
    {
        if (categories == null || categories.Count == 0)
            return null;

        if (_activeCategoryIndex < 0 || _activeCategoryIndex >= categories.Count)
            return null;

        return categories[_activeCategoryIndex];
    }

    private void BindCategoryButtons()
    {
        if (categories == null)
            return;

        for (int i = 0; i < categories.Count; i++)
        {
            CategoryUI category = categories[i];
            if (category == null || category.button == null)
                continue;

            int capturedIndex = i;
            category.button.onClick.RemoveAllListeners();
            category.button.onClick.AddListener(() => ShowCategory(capturedIndex, force: false));
        }
    }

    private void RefreshCategoryButtons()
    {
        if (categories == null)
            return;

        for (int i = 0; i < categories.Count; i++)
        {
            CategoryUI category = categories[i];
            if (category == null || category.button == null)
                continue;

            category.button.interactable = i != _activeCategoryIndex;
        }
    }

    private void EnsureViewPool(int requiredCount)
    {
        for (int i = _viewPool.Count; i < requiredCount; i++)
        {
            BrainrotIndexItemView view = Instantiate(itemPrefab, gridRoot);
            _viewPool.Add(view);
        }
    }

    private void OnIndexStateChanged()
    {
        if (panel != null && !panel.activeInHierarchy)
            return;

        Refresh();
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        Refresh();
    }

    private void ApplyFonts()
    {
        GameLocalization.ApplyCurrentFont(titleText);
        GameLocalization.ApplyCurrentFont(subtitleText);
        GameLocalization.ApplyCurrentFont(collectedLabelText);
        GameLocalization.ApplyCurrentFont(progressText);
        GameLocalization.ApplyCurrentFont(rewardLabelText);
        GameLocalization.ApplyCurrentFont(rewardText);
    }

    private void ResetScrollToTop()
    {
        if (itemsScrollRect == null)
            return;

        itemsScrollRect.StopMovement();
        itemsScrollRect.velocity = Vector2.zero;
        itemsScrollRect.verticalNormalizedPosition = 1f;
    }

    private int GetOpenedCountForActiveCategory()
    {
        CategoryUI category = GetActiveCategory();
        if (database == null || category == null || category.allRarities)
        {
            int openedCount = 0;
            for (int i = 0; i < _definitions.Count; i++)
            {
                if (IsDiscovered(_definitions[i]))
                    openedCount++;
            }

            return openedCount;
        }

        return BrainrotIndexState.GetDiscoveredCount(database, category.rarity);
    }

    private int GetTotalCountForActiveCategory()
    {
        CategoryUI category = GetActiveCategory();
        if (database == null || category == null || category.allRarities)
            return _definitions.Count;

        return BrainrotIndexState.GetTotalCount(database, category.rarity);
    }

    private bool TryGrantPendingRewardsIfNeeded()
    {
        if (_grantingPendingRewards || database == null)
            return false;

        _grantingPendingRewards = true;
        bool granted = BrainrotIndexState.TryGrantPendingRarityRewards(database);
        _grantingPendingRewards = false;

        if (granted)
        {
            GameSaveManager saveManager = FindObjectOfType<GameSaveManager>();
            if (saveManager != null)
                saveManager.Save();
        }

        return granted;
    }

    private void ResolveOptionalTextReferences()
    {
        if (panel == null)
            return;

        if (titleText == null)
            titleText = FindTextByName("Title", "Text (TMP)");

        if (collectedLabelText == null)
            collectedLabelText = FindTextByName("CollectText");

        if (rewardLabelText == null)
            rewardLabelText = FindTextByName("CountText", "RewardLabelText");
    }

    private TMP_Text FindTextByName(params string[] names)
    {
        if (panel == null || names == null || names.Length == 0)
            return null;

        TMP_Text[] texts = panel.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            for (int j = 0; j < names.Length; j++)
            {
                string targetName = names[j];
                if (string.IsNullOrWhiteSpace(targetName))
                    continue;

                if (string.Equals(text.gameObject.name, targetName, StringComparison.OrdinalIgnoreCase))
                    return text;
            }
        }

        return null;
    }
}
