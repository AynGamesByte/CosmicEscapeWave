using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class StoreWindow : MonoBehaviour
{
    private const int IconLoadAttempts = 12;
    private const float IconRetryDelaySeconds = 0.5f;

    private enum Category
    {
        Outfits,
        Faces,
        Glasses,
        Hairs,
        Hats,
        Mustaches
    }

    [Header("Window")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;

    [Header("Categories")]
    [SerializeField] private Button outfitsCategoryButton;
    [SerializeField] private Button facesCategoryButton;
    [SerializeField] private Button glassesCategoryButton;
    [SerializeField] private Button hairsCategoryButton;
    [SerializeField] private Button hatsCategoryButton;
    [SerializeField] private Button mustachesCategoryButton;
    [SerializeField] private Category defaultCategory = Category.Outfits;

    [Header("Items List")]
    [SerializeField] private Transform gridRoot;
    [SerializeField] private ScrollRect itemsScrollRect;
    [SerializeField] private ShopItemView itemPrefab;

    [Header("Details")]
    [SerializeField] private Button actionButton;
    [SerializeField] private TMP_Text actionButtonText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private bool useCurrencySymbol = true;
    [SerializeField] private bool previewOnSelect = true;
    [FormerlySerializedAs("buyButton")]
    [SerializeField, HideInInspector] private Button buyButtonLegacy;
    [FormerlySerializedAs("equipButton")]
    [SerializeField, HideInInspector] private Button equipButtonLegacy;
    [FormerlySerializedAs("buyButtonText")]
    [SerializeField, HideInInspector] private TMP_Text buyButtonTextLegacy;
    [FormerlySerializedAs("equipButtonText")]
    [SerializeField, HideInInspector] private TMP_Text equipButtonTextLegacy;

    [Header("Target")]
    [SerializeField] private CharacterOutfitApplier target;

    [Header("Catalog")]
    [SerializeField] private OutfitPreset[] outfitPresets;
    [SerializeField] private FacePreset[] facePresets;
    [SerializeField] private AccessoryPreset[] accessoryPresets;

    [Header("Save")]
    [SerializeField] private string purchaseKeyPrefix = "shop.item.";
    
    [Header("Localization")]
    [SerializeField] private string equipActionKey = "shop.action.equip";
    [SerializeField] private string equipActionFallback = "Equip";
    [SerializeField] private string equippedActionKey = "shop.action.equipped";
    [SerializeField] private string equippedActionFallback = "Equipped";

    private readonly List<ShopItemDefinition> _visibleItems = new List<ShopItemDefinition>(64);
    private readonly List<ShopItemView> _viewPool = new List<ShopItemView>(64);
    private readonly Dictionary<ShopItemView, int> _viewIconRequestVersion = new Dictionary<ShopItemView, int>(64);
    private readonly Dictionary<ShopItemView, string> _viewIconKey = new Dictionary<ShopItemView, string>(64);
    private readonly AddressableSpriteLoader _iconLoader = new AddressableSpriteLoader();

    private Category _category;
    private ShopItemDefinition _selected;
    private int _nextIconRequestVersion;
    private Coroutine _visualPrewarmRoutine;
    private string _equipActionText = "Equip";
    private string _equippedActionText = "Equipped";

    private void Awake()
    {
        MigrateLegacyDetailRefs();

        if (panel == null)
            panel = gameObject;

        _category = defaultCategory;

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        if (actionButton != null)
            actionButton.onClick.AddListener(OnActionButtonClick);

        BindCategoryButton(outfitsCategoryButton, Category.Outfits);
        BindCategoryButton(facesCategoryButton, Category.Faces);
        BindCategoryButton(glassesCategoryButton, Category.Glasses);
        BindCategoryButton(hairsCategoryButton, Category.Hairs);
        BindCategoryButton(hatsCategoryButton, Category.Hats);
        BindCategoryButton(mustachesCategoryButton, Category.Mustaches);

        ClearGridChildren();
        ApplyFonts();
        RefreshLocalizedFragments();
    }

    private void Start()
    {
        EnsureDefaultOwnedAndEquipped();
        ApplyEquipped();
        RestartVisualPrewarm();
    }
    
    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        ApplyFonts();
        RefreshLocalizedFragments();
        RefreshDetails();
    }
    
    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
    }

    private void OnDestroy()
    {
        if (_visualPrewarmRoutine != null)
            StopCoroutine(_visualPrewarmRoutine);

        _iconLoader.ReleaseAll();
        _viewIconRequestVersion.Clear();
        _viewIconKey.Clear();
    }

    public void ApplyEquippedFromState()
    {
        ApplyEquipped();
        RestartVisualPrewarm();
    }

    public void Open()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(panel) && panel != null)
            panel.SetActive(true);

        EnsureDefaultOwnedAndEquipped();
        ApplyEquipped();

        if (!HasItems(_category))
            _category = GetFirstAvailableCategory();

        ShowCategory(_category, true);
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);

        if (previewOnSelect)
            ApplyEquipped();
    }

    private void BindCategoryButton(Button button, Category category)
    {
        if (button == null)
            return;

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => ShowCategory(category));
    }

    private void ShowCategory(Category category, bool force)
    {
        if (!force && _category == category)
            return;

        _category = category;

        BuildVisibleItems(_category);
        ResolveSelection();
        RefreshGridViews();
        ForceRebuildItemsLayout();
        RefreshDetails();
        RefreshCategoryButtons();
        ResetScrollToTop();

        if (previewOnSelect && _selected != null)
            ApplyPreview(_selected);
    }

    private void ShowCategory(Category category)
    {
        ShowCategory(category, false);
    }

    private void BuildVisibleItems(Category category)
    {
        _visibleItems.Clear();

        switch (category)
        {
            case Category.Outfits:
                AddItems(outfitPresets);
                break;
            case Category.Faces:
                AddItems(facePresets);
                break;
            case Category.Glasses:
                AddAccessories(AccessorySlotType.Glasses);
                break;
            case Category.Hairs:
                AddAccessories(AccessorySlotType.Hair);
                break;
            case Category.Hats:
                AddAccessories(AccessorySlotType.Hat);
                break;
            case Category.Mustaches:
                AddAccessories(AccessorySlotType.Mustache);
                break;
        }
    }

    private void AddItems<T>(T[] source) where T : ShopItemDefinition
    {
        if (source == null)
            return;

        for (int i = 0; i < source.Length; i++)
        {
            T item = source[i];
            if (item == null)
                continue;

            _visibleItems.Add(item);
        }
    }

    private void AddAccessories(AccessorySlotType slot)
    {
        if (accessoryPresets == null)
            return;

        for (int i = 0; i < accessoryPresets.Length; i++)
        {
            AccessoryPreset accessory = accessoryPresets[i];
            if (accessory == null || accessory.Slot != slot)
                continue;

            _visibleItems.Add(accessory);
        }
    }

    private void ResolveSelection()
    {
        if (_visibleItems.Count == 0)
        {
            _selected = null;
            return;
        }

        if (_selected != null && _visibleItems.Contains(_selected))
            return;

        ShopItemDefinition equipped = GetEquippedItemForCategory(_category);
        if (equipped != null && _visibleItems.Contains(equipped))
        {
            _selected = equipped;
            return;
        }

        _selected = _visibleItems[0];
    }

    private void RefreshGridViews()
    {
        if (gridRoot == null || itemPrefab == null)
            return;

        EnsureViewPool(_visibleItems.Count);

        for (int i = 0; i < _viewPool.Count; i++)
        {
            ShopItemView view = _viewPool[i];
            if (view == null)
                continue;

            if (i >= _visibleItems.Count)
            {
                MarkViewIconRequestVersion(view);
                _viewIconKey.Remove(view);
                view.gameObject.SetActive(false);
                continue;
            }

            ShopItemDefinition item = _visibleItems[i];
            bool owned = IsOwned(item);
            bool equipped = IsEquipped(item);
            bool selected = item == _selected;
            int capturedIndex = i;

            view.gameObject.SetActive(true);
            view.BindState(owned, equipped, selected, () => SelectItemByIndex(capturedIndex));

            string iconKey = item != null ? item.IconAddressKey : null;
            iconKey = string.IsNullOrWhiteSpace(iconKey) ? string.Empty : iconKey.Trim();

            if (_viewIconKey.TryGetValue(view, out string currentKey) &&
                string.Equals(currentKey, iconKey, StringComparison.Ordinal) &&
                (string.IsNullOrWhiteSpace(iconKey) || view.HasIcon))
            {
                continue;
            }

            _viewIconKey[view] = iconKey;
            int requestVersion = MarkViewIconRequestVersion(view);
            view.SetIcon(null);

            if (!string.IsNullOrWhiteSpace(iconKey))
                StartCoroutine(LoadIconForViewRoutine(view, requestVersion, iconKey));
        }
    }

    private IEnumerator LoadIconForViewRoutine(ShopItemView view, int requestVersion, string iconKey)
    {
        Sprite icon = null;
        yield return _iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, loaded => icon = loaded);

        if (!IsViewIconRequestCurrent(view, requestVersion))
            yield break;

        if (view == null)
            yield break;

        view.SetIcon(icon);
    }

    private int MarkViewIconRequestVersion(ShopItemView view)
    {
        if (view == null)
            return -1;

        int version = ++_nextIconRequestVersion;
        _viewIconRequestVersion[view] = version;
        return version;
    }

    private bool IsViewIconRequestCurrent(ShopItemView view, int requestVersion)
    {
        if (view == null)
            return false;

        return _viewIconRequestVersion.TryGetValue(view, out int currentVersion) &&
               currentVersion == requestVersion;
    }

    private void EnsureViewPool(int requiredCount)
    {
        for (int i = _viewPool.Count; i < requiredCount; i++)
        {
            ShopItemView view = Instantiate(itemPrefab, gridRoot);
            _viewPool.Add(view);
        }
    }

    private void SelectItemByIndex(int index)
    {
        if (index < 0 || index >= _visibleItems.Count)
            return;

        _selected = _visibleItems[index];
        RefreshGridViews();
        RefreshDetails();

        if (previewOnSelect)
            ApplyPreview(_selected);
    }

    private void RefreshDetails()
    {
        if (_selected == null)
        {
            if (actionButton != null) actionButton.gameObject.SetActive(false);
            SetDetailTexts(string.Empty);
            return;
        }

        bool owned = IsOwned(_selected);
        string price = FormatPrice(_selected.Cost);

        if (actionButton != null)
            actionButton.gameObject.SetActive(true);

        if (!owned)
        {
            if (actionButton != null) actionButton.interactable = true;
            SetDetailTexts(price);
            return;
        }

        bool equipped = IsEquipped(_selected);
        string stateText = equipped ? _equippedActionText : _equipActionText;

        if (actionButton != null)
            actionButton.interactable = !equipped;

        SetDetailTexts(stateText);
    }

    private void OnActionButtonClick()
    {
        if (_selected == null)
            return;

        if (IsOwned(_selected))
            EquipSelected();
        else
            TryBuySelected();
    }

    private bool IsEquipped(ShopItemDefinition item)
    {
        if (item == null)
            return false;

        string key = BuildKey(item);

        if (item is OutfitPreset)
            return ShopState.EquippedOutfitId == key;

        if (item is FacePreset)
            return ShopState.EquippedFaceId == key;

        if (item is AccessoryPreset accessory)
            return ShopState.GetEquippedAccessoryId(accessory.Slot) == key;

        return false;
    }

    private void TryBuySelected()
    {
        if (_selected == null || IsOwned(_selected))
            return;

        Cost[] cost = _selected.Cost;
        if (cost != null && cost.Length > 0 && EconomyBootstrap.I != null)
        {
            if (!EconomyBootstrap.I.TrySpend(cost, "Shop Purchase"))
            {
                UiGameFeedback.ShowInsufficientCosts(cost);
                return;
            }
        }

        ShopState.SetOwned(BuildKey(_selected), true);
        EquipSelected();
    }

    private void EquipSelected()
    {
        if (_selected == null || !IsOwned(_selected))
            return;

        if (_selected is OutfitPreset outfit)
        {
            ShopState.EquippedOutfitId = BuildKey(outfit);
            if (target != null)
                target.ApplyOutfit(outfit);
        }
        else if (_selected is FacePreset face)
        {
            ShopState.EquippedFaceId = BuildKey(face);
            if (target != null)
                target.ApplyFace(face);
        }
        else if (_selected is AccessoryPreset accessory)
        {
            if (accessory.Slot == AccessorySlotType.Hat && !accessory.HasVisual)
            {
                ShopState.SetEquippedAccessoryId(AccessorySlotType.Hat, null);
                if (target != null)
                    target.ClearAccessory(AccessorySlotType.Hat);
                EquipDefaultHair(applyNow: true);
            }
            else
            {
                string accessoryKey = BuildKey(accessory);
                ShopState.SetEquippedAccessoryId(accessory.Slot, accessoryKey);
                if (target != null)
                    ApplyAccessoryWithMutualExclusion(accessory, persistToState: false);
            }
        }

        RefreshGridViews();
        RefreshDetails();
    }

    private bool IsOwned(ShopItemDefinition item)
    {
        return item != null && ShopState.IsOwned(BuildKey(item));
    }

    public bool IsRewardItemOwned(ShopItemDefinition item)
    {
        return IsOwned(item);
    }

    public bool IsRewardItemStillClaimable(ShopItemDefinition item)
    {
        if (item == null)
            return false;

        if (IsOwned(item))
            return false;

        if (item is AccessoryPreset accessory)
            return IsRewardEligibleAccessory(accessory);

        return true;
    }

    public bool TryGetRandomUnownedAccessoryReward(AccessorySlotType slot, out AccessoryPreset result)
    {
        result = null;
        if (accessoryPresets == null || accessoryPresets.Length == 0)
            return false;

        List<AccessoryPreset> candidates = null;
        for (int i = 0; i < accessoryPresets.Length; i++)
        {
            AccessoryPreset accessory = accessoryPresets[i];
            if (accessory == null || accessory.Slot != slot)
                continue;

            if (!IsRewardEligibleAccessory(accessory) || IsOwned(accessory))
                continue;

            candidates ??= new List<AccessoryPreset>(16);
            candidates.Add(accessory);
        }

        if (candidates == null || candidates.Count == 0)
            return false;

        result = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        return result != null;
    }

    public void GrantRewardOwnership(ShopItemDefinition item)
    {
        if (item == null)
            return;

        ShopState.SetOwned(BuildKey(item), true);

        if (panel != null && panel.activeInHierarchy)
        {
            RefreshGridViews();
            RefreshDetails();
        }
    }

    private string BuildKey(ShopItemDefinition item)
    {
        if (item == null)
            return purchaseKeyPrefix;

        return purchaseKeyPrefix + item.Id;
    }

    private string FormatPrice(Cost[] costs)
    {
        if (costs == null || costs.Length == 0)
            return useCurrencySymbol ? "$0" : "0";

        long amount = costs[0].amount;
        if (useCurrencySymbol)
            return NumberFormatter.FormatCurrency(amount);

        return NumberFormatter.FormatCompact(amount);
    }

    private void RefreshCategoryButtons()
    {
        SetCategoryButtonState(outfitsCategoryButton, _category == Category.Outfits);
        SetCategoryButtonState(facesCategoryButton, _category == Category.Faces);
        SetCategoryButtonState(glassesCategoryButton, _category == Category.Glasses);
        SetCategoryButtonState(hairsCategoryButton, _category == Category.Hairs);
        SetCategoryButtonState(hatsCategoryButton, _category == Category.Hats);
        SetCategoryButtonState(mustachesCategoryButton, _category == Category.Mustaches);
    }

    private static void SetCategoryButtonState(Button button, bool selected)
    {
        if (button == null)
            return;

        button.interactable = !selected;
    }

    private Category GetFirstAvailableCategory()
    {
        if (HasItems(Category.Outfits)) return Category.Outfits;
        if (HasItems(Category.Faces)) return Category.Faces;
        if (HasItems(Category.Glasses)) return Category.Glasses;
        if (HasItems(Category.Hairs)) return Category.Hairs;
        if (HasItems(Category.Hats)) return Category.Hats;
        if (HasItems(Category.Mustaches)) return Category.Mustaches;
        return defaultCategory;
    }

    private bool HasItems(Category category)
    {
        switch (category)
        {
            case Category.Outfits:
                return HasAny(outfitPresets);
            case Category.Faces:
                return HasAny(facePresets);
            case Category.Glasses:
                return HasAnyAccessory(AccessorySlotType.Glasses);
            case Category.Hairs:
                return HasAnyAccessory(AccessorySlotType.Hair);
            case Category.Hats:
                return HasAnyAccessory(AccessorySlotType.Hat);
            case Category.Mustaches:
                return HasAnyAccessory(AccessorySlotType.Mustache);
            default:
                return false;
        }
    }

    private static bool HasAny<T>(T[] array) where T : class
    {
        if (array == null)
            return false;

        for (int i = 0; i < array.Length; i++)
        {
            if (array[i] != null)
                return true;
        }

        return false;
    }

    private bool HasAnyAccessory(AccessorySlotType slot)
    {
        if (accessoryPresets == null)
            return false;

        for (int i = 0; i < accessoryPresets.Length; i++)
        {
            AccessoryPreset accessory = accessoryPresets[i];
            if (accessory != null && accessory.Slot == slot)
                return true;
        }

        return false;
    }

    private void ApplyPreview(ShopItemDefinition item)
    {
        if (target == null || item == null)
            return;

        if (item is OutfitPreset outfit)
            target.ApplyOutfit(outfit);
        else if (item is FacePreset face)
            target.ApplyFace(face);
        else if (item is AccessoryPreset accessory)
            ApplyAccessoryWithMutualExclusion(accessory, persistToState: false);
    }

    private void ApplyEquipped()
    {
        if (target == null)
            return;

        EnsureDefaultOwnedAndEquipped();
        target.ClearAllAccessories();

        string outfitId = ShopState.EquippedOutfitId;
        string faceId = ShopState.EquippedFaceId;

        if (!string.IsNullOrWhiteSpace(outfitId))
        {
            OutfitPreset outfit = FindOutfit(outfitId);
            if (outfit != null)
                target.ApplyOutfit(outfit);
        }

        if (!string.IsNullOrWhiteSpace(faceId))
        {
            FacePreset face = FindFace(faceId);
            if (face != null)
                target.ApplyFace(face);
        }

        ApplyAccessoryFromState(AccessorySlotType.Hair, ShopState.EquippedHairId);
        ApplyAccessoryFromState(AccessorySlotType.Hat, ShopState.EquippedHatId);
        ApplyAccessoryFromState(AccessorySlotType.Mustache, ShopState.EquippedMustacheId);
        ApplyAccessoryFromState(AccessorySlotType.Glasses, ShopState.EquippedGlassesId);
    }

    private void EquipDefaultHair(bool applyNow)
    {
        AccessoryPreset defaultHair = FindFirstAccessoryBySlot(AccessorySlotType.Hair, requirePrefab: true);
        if (defaultHair == null)
        {
            ShopState.SetEquippedAccessoryId(AccessorySlotType.Hair, null);
            if (applyNow && target != null)
                target.ClearAccessory(AccessorySlotType.Hair);
            return;
        }

        string hairKey = BuildKey(defaultHair);
        ShopState.SetOwned(hairKey, true);
        ShopState.SetEquippedAccessoryId(AccessorySlotType.Hair, hairKey);

        if (applyNow && target != null)
            ApplyAccessoryWithMutualExclusion(defaultHair, persistToState: false);
    }

    private ShopItemDefinition GetEquippedItemForCategory(Category category)
    {
        switch (category)
        {
            case Category.Outfits:
                return FindOutfit(ShopState.EquippedOutfitId);
            case Category.Faces:
                return FindFace(ShopState.EquippedFaceId);
            case Category.Glasses:
                return FindAccessory(ShopState.GetEquippedAccessoryId(AccessorySlotType.Glasses));
            case Category.Hairs:
                return FindAccessory(ShopState.GetEquippedAccessoryId(AccessorySlotType.Hair));
            case Category.Hats:
                return FindAccessory(ShopState.GetEquippedAccessoryId(AccessorySlotType.Hat));
            case Category.Mustaches:
                return FindAccessory(ShopState.GetEquippedAccessoryId(AccessorySlotType.Mustache));
            default:
                return null;
        }
    }

    private void EnsureDefaultOwnedAndEquipped()
    {
        OutfitPreset defaultOutfit = FindFirstNonNull(outfitPresets);
        if (defaultOutfit != null)
        {
            string key = BuildKey(defaultOutfit);
            ShopState.SetOwned(key, true);
            if (string.IsNullOrWhiteSpace(ShopState.EquippedOutfitId) || FindOutfit(ShopState.EquippedOutfitId) == null)
                ShopState.EquippedOutfitId = key;
        }

        FacePreset defaultFace = FindFirstNonNull(facePresets);
        if (defaultFace != null)
        {
            string key = BuildKey(defaultFace);
            ShopState.SetOwned(key, true);
            if (string.IsNullOrWhiteSpace(ShopState.EquippedFaceId) || FindFace(ShopState.EquippedFaceId) == null)
                ShopState.EquippedFaceId = key;
        }

        if (!string.IsNullOrWhiteSpace(ShopState.EquippedHatId) && FindAccessory(ShopState.EquippedHatId) == null)
            ShopState.SetEquippedAccessoryId(AccessorySlotType.Hat, null);

        if (!string.IsNullOrWhiteSpace(ShopState.EquippedGlassesId) && FindAccessory(ShopState.EquippedGlassesId) == null)
            ShopState.SetEquippedAccessoryId(AccessorySlotType.Glasses, null);

        AccessoryPreset defaultHair = FindFirstAccessoryBySlot(AccessorySlotType.Hair, requirePrefab: true);
        if (defaultHair != null)
        {
            string key = BuildKey(defaultHair);
            ShopState.SetOwned(key, true);
            bool hasValidHair = !string.IsNullOrWhiteSpace(ShopState.EquippedHairId) && FindAccessory(ShopState.EquippedHairId) != null;
            if (!hasValidHair && string.IsNullOrWhiteSpace(ShopState.EquippedHatId))
                ShopState.SetEquippedAccessoryId(AccessorySlotType.Hair, key);
        }

        if (string.IsNullOrWhiteSpace(ShopState.EquippedHatId) && string.IsNullOrWhiteSpace(ShopState.EquippedHairId))
            EquipDefaultHair(applyNow: false);

        AccessoryPreset defaultGlasses = FindFirstAccessoryBySlot(AccessorySlotType.Glasses, requirePrefab: false);
        if (defaultGlasses != null)
        {
            string key = BuildKey(defaultGlasses);
            ShopState.SetOwned(key, true);

            bool hasValidGlasses = !string.IsNullOrWhiteSpace(ShopState.EquippedGlassesId) &&
                                   FindAccessory(ShopState.EquippedGlassesId) != null;
            if (!hasValidGlasses)
                ShopState.SetEquippedAccessoryId(AccessorySlotType.Glasses, key);
        }
    }

    private static T FindFirstNonNull<T>(T[] items) where T : ShopItemDefinition
    {
        if (items == null)
            return null;

        for (int i = 0; i < items.Length; i++)
        {
            T item = items[i];
            if (item != null)
                return item;
        }

        return null;
    }

    private static bool IsRewardEligibleAccessory(AccessoryPreset accessory)
    {
        return accessory != null &&
               accessory.HasVisual &&
               !string.IsNullOrWhiteSpace(accessory.IconAddressKey);
    }

    private AccessoryPreset FindFirstAccessoryBySlot(AccessorySlotType slot, bool requirePrefab)
    {
        if (accessoryPresets == null)
            return null;

        for (int i = 0; i < accessoryPresets.Length; i++)
        {
            AccessoryPreset preset = accessoryPresets[i];
            if (preset == null || preset.Slot != slot)
                continue;

            if (requirePrefab && !preset.HasVisual)
                continue;

            return preset;
        }

        return null;
    }

    private void ApplyAccessoryFromState(AccessorySlotType slot, string equippedKey)
    {
        if (target == null)
            return;

        if (string.IsNullOrWhiteSpace(equippedKey))
        {
            target.ClearAccessory(slot);
            return;
        }

        AccessoryPreset accessory = FindAccessory(equippedKey);
        if (accessory != null)
            ApplyAccessoryWithMutualExclusion(accessory, persistToState: false);
        else
            target.ClearAccessory(slot);
    }

    private void ApplyAccessoryWithMutualExclusion(AccessoryPreset accessory, bool persistToState)
    {
        if (target == null || accessory == null)
            return;

        if (accessory.Slot == AccessorySlotType.Hair)
        {
            target.ClearAccessory(AccessorySlotType.Hat);
            if (persistToState)
                ShopState.SetEquippedAccessoryId(AccessorySlotType.Hat, null);
        }
        else if (accessory.Slot == AccessorySlotType.Hat)
        {
            target.ClearAccessory(AccessorySlotType.Hair);
            if (persistToState)
                ShopState.SetEquippedAccessoryId(AccessorySlotType.Hair, null);
        }

        target.ApplyAccessory(accessory);
    }

    private OutfitPreset FindOutfit(string id)
    {
        if (outfitPresets == null)
            return null;

        for (int i = 0; i < outfitPresets.Length; i++)
        {
            OutfitPreset preset = outfitPresets[i];
            if (preset == null)
                continue;

            if (BuildKey(preset) == id)
                return preset;
        }

        return null;
    }

    private FacePreset FindFace(string id)
    {
        if (facePresets == null)
            return null;

        for (int i = 0; i < facePresets.Length; i++)
        {
            FacePreset preset = facePresets[i];
            if (preset == null)
                continue;

            if (BuildKey(preset) == id)
                return preset;
        }

        return null;
    }

    private AccessoryPreset FindAccessory(string id)
    {
        if (accessoryPresets == null)
            return null;

        for (int i = 0; i < accessoryPresets.Length; i++)
        {
            AccessoryPreset preset = accessoryPresets[i];
            if (preset == null)
                continue;

            if (BuildKey(preset) == id)
                return preset;
        }

        return null;
    }

    private void RestartVisualPrewarm()
    {
        if (target == null)
            return;

        if (_visualPrewarmRoutine != null)
            StopCoroutine(_visualPrewarmRoutine);

        // Can be called by save load while window object is inactive.
        // Inactive MonoBehaviour cannot start coroutines.
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            _visualPrewarmRoutine = null;
            return;
        }

        _visualPrewarmRoutine = StartCoroutine(PrewarmVisualsRoutine());
    }

    public void CollectStartupWarmupKeys(HashSet<string> spriteKeys, HashSet<string> materialKeys, HashSet<string> textureKeys)
    {
        CollectItemIconKeys(outfitPresets, spriteKeys);
        CollectItemIconKeys(facePresets, spriteKeys);
        CollectItemIconKeys(accessoryPresets, spriteKeys);

        CollectOutfitMaterialKeys(materialKeys);
        CollectFaceMaterialKeys(materialKeys);

        if (target != null)
            target.CollectStartupWarmupKeys(materialKeys, textureKeys);
    }

    private IEnumerator PrewarmVisualsRoutine()
    {
        if (target == null)
            yield break;

        OutfitPreset equippedOutfit = FindOutfit(ShopState.EquippedOutfitId);
        if (equippedOutfit == null)
            equippedOutfit = FindFirstNonNull(outfitPresets);

        FacePreset equippedFace = FindFace(ShopState.EquippedFaceId);
        if (equippedFace == null)
            equippedFace = FindFirstNonNull(facePresets);

        if (equippedOutfit != null)
            target.PrewarmOutfitMaterials(equippedOutfit);

        if (equippedFace != null)
            target.PrewarmFaceMaterial(equippedFace);

        target.PrewarmAccessorySharedVisual();

        // Give equipped requests one frame head start before background warmup.
        yield return null;

        if (outfitPresets != null)
        {
            int warmed = 0;
            for (int i = 0; i < outfitPresets.Length; i++)
            {
                OutfitPreset preset = outfitPresets[i];
                if (preset == null)
                    continue;

                target.PrewarmOutfitMaterials(preset);
                warmed++;

                if (warmed >= 6)
                {
                    warmed = 0;
                    yield return null;
                }
            }
        }

        if (facePresets != null)
        {
            int warmed = 0;
            for (int i = 0; i < facePresets.Length; i++)
            {
                FacePreset preset = facePresets[i];
                if (preset == null)
                    continue;

                target.PrewarmFaceMaterial(preset);
                warmed++;

                if (warmed >= 8)
                {
                    warmed = 0;
                    yield return null;
                }
            }
        }

        _visualPrewarmRoutine = null;
    }

    private static void CollectItemIconKeys<T>(T[] items, HashSet<string> spriteKeys) where T : ShopItemDefinition
    {
        if (items == null || spriteKeys == null)
            return;

        for (int i = 0; i < items.Length; i++)
        {
            T item = items[i];
            if (item == null || string.IsNullOrWhiteSpace(item.IconAddressKey))
                continue;

            spriteKeys.Add(item.IconAddressKey.Trim());
        }
    }

    private void CollectOutfitMaterialKeys(HashSet<string> materialKeys)
    {
        if (outfitPresets == null || materialKeys == null)
            return;

        for (int i = 0; i < outfitPresets.Length; i++)
        {
            OutfitPreset preset = outfitPresets[i];
            if (preset == null)
                continue;

            AddKey(materialKeys, preset.bodyMaterialAddressKey);
            AddKey(materialKeys, preset.legMaterialAddressKey);
            AddKeys(materialKeys, preset.armMaterialAddressKeys);
            AddKeys(materialKeys, preset.armExtraMaterialAddressKeys);
        }
    }

    private void CollectFaceMaterialKeys(HashSet<string> materialKeys)
    {
        if (facePresets == null || materialKeys == null)
            return;

        for (int i = 0; i < facePresets.Length; i++)
        {
            FacePreset preset = facePresets[i];
            if (preset == null)
                continue;

            AddKey(materialKeys, preset.faceMaterialAddressKey);
        }
    }

    private static void AddKeys(HashSet<string> targetKeys, string[] values)
    {
        if (targetKeys == null || values == null)
            return;

        for (int i = 0; i < values.Length; i++)
            AddKey(targetKeys, values[i]);
    }

    private static void AddKey(HashSet<string> targetKeys, string value)
    {
        if (targetKeys == null || string.IsNullOrWhiteSpace(value))
            return;

        targetKeys.Add(value.Trim());
    }

    private void ClearGridChildren()
    {
        if (gridRoot == null)
            return;

        for (int i = gridRoot.childCount - 1; i >= 0; i--)
            Destroy(gridRoot.GetChild(i).gameObject);

        _viewPool.Clear();
        _viewIconRequestVersion.Clear();
        _viewIconKey.Clear();
    }

    private void MigrateLegacyDetailRefs()
    {
        if (actionButton == null)
            actionButton = buyButtonLegacy != null ? buyButtonLegacy : equipButtonLegacy;

        if (actionButtonText == null)
            actionButtonText = buyButtonTextLegacy != null ? buyButtonTextLegacy : equipButtonTextLegacy;
    }

    private void SetDetailTexts(string value)
    {
        string text = value ?? string.Empty;
        if (actionButtonText != null) actionButtonText.text = text;
        if (priceText != null) priceText.text = text;
    }

    private void RefreshLocalizedFragments()
    {
        _equipActionText = GameLocalization.Tr(equipActionKey, equipActionFallback);
        _equippedActionText = GameLocalization.Tr(equippedActionKey, equippedActionFallback);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        RefreshLocalizedFragments();
        RefreshDetails();
    }

    private void ApplyFonts()
    {
        GameLocalization.ApplyCurrentFont(actionButtonText);
        GameLocalization.ApplyCurrentFont(priceText);
    }

    private void ResetScrollToTop()
    {
        if (itemsScrollRect == null)
            return;

        itemsScrollRect.StopMovement();
        itemsScrollRect.velocity = Vector2.zero;
        itemsScrollRect.verticalNormalizedPosition = 1f;
    }

    private void ForceRebuildItemsLayout()
    {
        RectTransform contentRect = gridRoot as RectTransform;
        if (contentRect == null)
            return;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        Canvas.ForceUpdateCanvases();
    }
}
