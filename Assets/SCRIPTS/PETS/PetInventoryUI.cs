using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PetInventoryUI : MonoBehaviour
{
    private const int IconLoadAttempts = 12;
    private const float IconRetryDelaySeconds = 0.5f;

    [Serializable]
    private sealed class SlotButtonView
    {
        public Button button;
        public Image background;
        public Image icon;
        public TMP_Text label;
        public GameObject buyRoot;
        public TMP_Text buyPrice;
        public Sprite defaultSprite;
        public Color defaultColor;
        public Vector3 baseScale;
    }

    public static PetInventoryUI Instance { get; private set; }

    [Header("Main")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text slotsText;
    [SerializeField] private Transform content;
    [SerializeField] private PetUIItem itemPrefab;
    [SerializeField] private TMP_Text counterText;
    [SerializeField] private Button rewardedGemsButton;
    [SerializeField] private TMP_Text rewardedGemsText;
    [SerializeField] private Button closeButton;
    [SerializeField] private RewardedAds rewardedAds;

    [Header("Equip Slots")]
    [SerializeField] private RectTransform slotsRoot;
    [SerializeField] private Color lockedSlotColor = new(0.16f, 0.85f, 0.16f, 1f);
    [SerializeField] private float selectedSlotScale = 1.08f;

    [Header("Details")]
    [SerializeField] private Image rightIcon;
    [SerializeField] private TMP_Text rightRarity;
    [SerializeField] private TMP_Text rightBoost;
    [SerializeField] private Button equipButton;
    [SerializeField] private Button unequipButton;
    [SerializeField] private Button mergeButton;
    [SerializeField] private PetRarityColors rarityColors = default;

    [Header("Localization")]
    [SerializeField] private string titleLocalizationKey = "pets.inventory.title";
    [SerializeField] private string slotsLocalizationKey = "pets.inventory.slots";

    private readonly List<SlotButtonView> slotButtons = new();
    private readonly List<PetData> visiblePets = new();
    private readonly List<int> slotIconRequestVersion = new();
    private readonly AddressableSpriteLoader iconLoader = new AddressableSpriteLoader();
    private PetData selectedPet;
    private PetData pendingSelection;
    private PetUIItem selectedItem;
    private int selectedSlotIndex = -1;
    private int pendingSlotIndex = -1;
    private int rightIconRequestVersion;

    private void Awake()
    {
        Instance = this;
        ResolveRewardedAds();
        EnsureDefaultRarityColors();
        CacheSlotButtons();
        CloseImmediate();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (PetInventory.Instance != null)
            PetInventory.Instance.Changed += Refresh;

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

        Refresh();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (PetInventory.Instance != null)
            PetInventory.Instance.Changed -= Refresh;

        if (closeButton != null)
            closeButton.onClick.RemoveAllListeners();

        if (rewardedGemsButton != null)
            rewardedGemsButton.onClick.RemoveAllListeners();
    }

    private void OnDestroy()
    {
        iconLoader.ReleaseAll();

        if (Instance == this)
            Instance = null;
    }

    public void Refresh()
    {
        PetData targetSelection = pendingSelection != null ? pendingSelection.Clone() : selectedPet != null ? selectedPet.Clone() : null;
        int targetSlotIndex = pendingSelection != null ? pendingSlotIndex : selectedSlotIndex;
        ClearPendingSelection();

        RefreshTitleText();
        RefreshSlotsText();
        CacheSlotButtons();
        ClearContentItems();

        PetInventory inv = PetInventory.Instance;
        if (inv == null)
        {
            ClearSelection();
            return;
        }

        BuildVisiblePets(inv);
        for (int i = 0; i < visiblePets.Count; i++)
        {
            if (content == null || itemPrefab == null)
                break;

            PetUIItem uiItem = Instantiate(itemPrefab, content);
            uiItem.Setup(visiblePets[i], this);
        }

        if (counterText != null)
            counterText.text = $"{inv.EquippedPets.Count}/{inv.MaxSlots}";

        RefreshRewardedButton();

        if (targetSelection != null && inv.ContainsPet(targetSelection))
        {
            if (targetSlotIndex >= 0)
                targetSlotIndex = inv.GetEquippedSlotIndex(targetSelection);

            selectedSlotIndex = targetSlotIndex;
            ApplySelection(targetSelection);
        }
        else
        {
            ClearSelection();
        }

        RefreshContentItems();
        RefreshSlotButtons();
    }

    public void SelectPet(PetData pet)
    {
        selectedSlotIndex = -1;
        ApplySelection(pet);
    }

    public void SelectEquippedSlot(int slotIndex)
    {
        PetInventory inv = PetInventory.Instance;
        if (inv == null)
            return;

        selectedSlotIndex = slotIndex;
        ApplySelection(inv.GetEquippedAtSlot(slotIndex));
    }

    public void ClearSelection()
    {
        selectedPet = null;
        selectedSlotIndex = -1;
        rightIconRequestVersion++;

        if (selectedItem != null)
        {
            selectedItem.SetSelected(false);
            selectedItem = null;
        }

        if (rightIcon != null)
        {
            rightIcon.gameObject.SetActive(false);
            rightIcon.sprite = null;
            rightIcon.enabled = false;
        }
        if (rightRarity != null)
        {
            rightRarity.text = string.Empty;
            rightRarity.color = Color.white;
        }
        if (rightBoost != null)
            rightBoost.text = string.Empty;
        if (equipButton != null)
            equipButton.gameObject.SetActive(false);
        if (unequipButton != null)
            unequipButton.gameObject.SetActive(false);
        if (mergeButton != null)
            mergeButton.gameObject.SetActive(false);

        RefreshSlotButtons();
    }

    public void Open()
    {
        if (panel == null)
            panel = gameObject;

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(panel) && panel != null && !panel.activeSelf)
            panel.SetActive(true);

        ResolveRewardedAds();
        Refresh();
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);
    }

    [ContextMenu("Reset Pet Slots To Default")]
    private void ResetPetSlotsToDefaultFromInspector()
    {
        PetInventory inventory = FindAnyPetInventory();
        if (inventory == null)
        {
            Debug.LogWarning("[PetInventoryUI] PetInventory not found in scene.", this);
            return;
        }

        inventory.ResetUnlockedSlotsForTesting();
    }

    private void ApplySelection(PetData pet)
    {
        if (pet == null || pet.definition == null)
        {
            ClearSelection();
            return;
        }

        selectedPet = pet.Clone();

        if (selectedItem != null)
            selectedItem.SetSelected(false);

        selectedItem = FindItem(selectedPet);
        if (selectedItem != null)
            selectedItem.SetSelected(true);

        PetInventory inv = PetInventory.Instance;
        if (inv == null)
            return;

        PetDefinition def = selectedPet.definition;
        string rightIconKey = GetIconKey(def);
        if (rightIcon != null)
        {
            rightIconRequestVersion++;
            rightIcon.gameObject.SetActive(true);
            rightIcon.sprite = null;
            rightIcon.enabled = false;
            if (!string.IsNullOrWhiteSpace(rightIconKey))
                StartCoroutine(LoadRightIconRoutine(rightIconKey, rightIconRequestVersion));
        }

        if (rightRarity != null)
        {
            rightRarity.text = $"{PetRarityPresentation.GetLocalizedRarity(def.rarity)} | {FormatLevel(selectedPet.Level)}";
            rightRarity.color = rarityColors.GetColor(def.rarity);
        }

        if (rightBoost != null)
            rightBoost.text = PetBonusPresentation.FormatShort(selectedPet);

        bool isEquipped = inv.IsPetEquipped(selectedPet);
        bool hasFreeSlot = inv.HasFreeSlot();
        int mergeCopies = inv.GetCopiesCount(selectedPet);

        if (equipButton != null)
        {
            equipButton.gameObject.SetActive(!isEquipped);
            equipButton.interactable = !isEquipped && hasFreeSlot;
            SetButtonLabel(equipButton, GameLocalization.Tr("shop.action.equip", "Equip"));
            equipButton.onClick.RemoveAllListeners();
            equipButton.onClick.AddListener(() =>
            {
                RememberSelectionAfterAction(selectedPet, selectedSlotIndex);
                if (!inv.Equip(selectedPet))
                    ClearPendingSelection();
            });
        }

        if (unequipButton != null)
        {
            unequipButton.gameObject.SetActive(isEquipped);
            SetButtonLabel(unequipButton, GameLocalization.Tr("shop.action.unequip", "Unequip"));
            unequipButton.onClick.RemoveAllListeners();
            unequipButton.onClick.AddListener(() =>
            {
                RememberSelectionAfterAction(selectedPet, -1);

                bool removed = selectedSlotIndex >= 0
                    ? inv.UnequipAtSlot(selectedSlotIndex)
                    : inv.Unequip(selectedPet);

                if (!removed)
                    ClearPendingSelection();
            });
        }

        if (mergeButton != null)
        {
            mergeButton.gameObject.SetActive(true);
            mergeButton.interactable = mergeCopies >= 3;
            mergeButton.onClick.RemoveAllListeners();

            TMP_Text label = mergeButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.text = string.Format(GameLocalization.Tr("pets.merge.progress", "Merge {0}/3"), mergeCopies);

            mergeButton.onClick.AddListener(() =>
            {
                PetData mergedSelection = selectedPet.Clone();
                mergedSelection.level = selectedPet.Level + 1;
                RememberSelectionAfterAction(mergedSelection, selectedSlotIndex);

                if (inv.TryMerge(selectedPet, out _))
                {
                    UiGameplayAudioService.PlayPetRollWin();
                }
                else
                {
                    ClearPendingSelection();
                }
            });
        }

        RefreshContentItems();
        RefreshSlotButtons();
    }

    private void CloseImmediate()
    {
        if (panel == null)
            panel = gameObject;

        if (!UIWindowManager.TryClose(panel, true) && panel != null)
            panel.SetActive(false);
    }

    private void OnRewardedGemsClicked()
    {
        ResolveRewardedAds();
        if (rewardedAds == null)
            return;

        rewardedAds.ShowPetGemsRewarded();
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
            rewardedGemsButton.interactable = rewardedAds != null;
    }

    private void RefreshSlotButtons()
    {
        PetInventory inv = PetInventory.Instance;
        if (inv == null || slotButtons.Count == 0)
            return;

        for (int i = 0; i < slotButtons.Count; i++)
        {
            SlotButtonView view = slotButtons[i];
            if (view == null || view.button == null)
                continue;

            bool unlocked = inv.IsSlotUnlocked(i);
            bool nextPurchasable = inv.IsNextPurchasableSlot(i);
            bool shouldShow = unlocked || nextPurchasable;

            view.button.gameObject.SetActive(shouldShow);
            if (!shouldShow)
                continue;

            view.button.onClick.RemoveAllListeners();
            view.button.transform.localScale = view.baseScale * (unlocked && selectedSlotIndex == i ? selectedSlotScale : 1f);

            if (unlocked)
                RefreshUnlockedSlot(view, i, inv);
            else
                RefreshLockedSlot(view, i, inv);
        }
    }

    private void RefreshUnlockedSlot(SlotButtonView view, int slotIndex, PetInventory inv)
    {
        PetData equipped = inv.GetEquippedAtSlot(slotIndex);
        PetDefinition def = equipped != null ? equipped.definition : null;
        string iconKey = GetIconKey(def);

        if (view.background != null)
        {
            view.background.sprite = view.defaultSprite;
            view.background.color = view.defaultColor;
            view.background.preserveAspect = false;
        }

        if (view.icon != null)
        {
            view.icon.enabled = false;
            view.icon.sprite = null;
            view.icon.color = Color.white;
            view.icon.preserveAspect = false;

            int requestVersion = InvalidateSlotIconRequest(slotIndex);
            if (!string.IsNullOrWhiteSpace(iconKey))
                StartCoroutine(LoadSlotIconRoutine(slotIndex, view, iconKey, requestVersion));
        }

        if (view.label != null)
        {
            view.label.gameObject.SetActive(false);
            view.label.text = string.Empty;
        }

        if (view.buyRoot != null)
            view.buyRoot.SetActive(false);

        if (view.buyPrice != null)
            view.buyPrice.text = string.Empty;

        view.button.interactable = true;
        view.button.onClick.AddListener(() =>
        {
            if (equipped != null)
                SelectEquippedSlot(slotIndex);
            else
                ClearSelection();
        });
    }

    private void RefreshLockedSlot(SlotButtonView view, int slotIndex, PetInventory inv)
    {
        if (view.background != null)
        {
            view.background.sprite = view.defaultSprite;
            view.background.color = lockedSlotColor;
            view.background.preserveAspect = false;
        }

        if (view.icon != null)
        {
            InvalidateSlotIconRequest(slotIndex);
            view.icon.enabled = false;
            view.icon.sprite = null;
            view.icon.preserveAspect = false;
        }

        if (view.label != null)
        {
            view.label.gameObject.SetActive(true);
            view.label.text = "+";
        }

        if (view.buyRoot != null)
            view.buyRoot.SetActive(true);

        if (view.buyPrice != null)
        {
            view.buyPrice.gameObject.SetActive(true);
            view.buyPrice.text = NumberFormatter.FormatAmount(inv.GetSlotUnlockCost(slotIndex));
        }

        view.button.interactable = true;
        view.button.onClick.AddListener(() =>
        {
            if (inv.TryUnlockNextSlot())
            {
                Refresh();
            }
            else if (!inv.CanAffordNextSlot())
            {
                UiGameFeedback.ShowInsufficientCurrency(EconomyCurrencyIds.Gems);
            }
        });
    }

    private void CacheSlotButtons()
    {
        if (slotButtons.Count > 0)
            return;

        slotButtons.Clear();

        RectTransform root = slotsRoot != null ? slotsRoot : FindSlotsRoot();
        if (root == null)
            return;

        foreach (Transform child in root)
        {
            if (child == null)
                continue;

            Button button = child.GetComponent<Button>();
            if (button == null)
                continue;

            Image background = button.targetGraphic as Image;
            if (background == null)
                background = child.GetComponent<Image>();

            Image icon = FindSlotIconImage(child, background);
            TMP_Text label = FindSlotLabel(child);
            GameObject buyRoot = FindBuyRoot(child);
            TMP_Text buyPrice = FindBuyPrice(child);
            slotButtons.Add(new SlotButtonView
            {
                button = button,
                background = background,
                icon = icon,
                label = label,
                buyRoot = buyRoot,
                buyPrice = buyPrice,
                defaultSprite = background != null ? background.sprite : null,
                defaultColor = background != null ? background.color : Color.white,
                baseScale = child.localScale
            });
        }

        slotButtons.Sort((a, b) =>
        {
            RectTransform aRect = a.button.transform as RectTransform;
            RectTransform bRect = b.button.transform as RectTransform;
            float ax = aRect != null ? aRect.anchoredPosition.x : 0f;
            float bx = bRect != null ? bRect.anchoredPosition.x : 0f;
            return ax.CompareTo(bx);
        });

        EnsureSlotIconStateSize();
    }

    private TMP_Text FindSlotLabel(Transform root)
    {
        if (root == null)
            return null;

        Transform textRoot = root.Find("Text (TMP)");
        if (textRoot == null)
            textRoot = root.Find("Text");

        if (textRoot != null)
            return textRoot.GetComponent<TMP_Text>();

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text candidate = texts[i];
            if (candidate == null || IsChildOfBuy(candidate.transform, root))
                continue;

            return candidate;
        }

        return null;
    }

    private Image FindSlotIconImage(Transform root, Image background)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child == null)
                continue;

            Image image = child.GetComponent<Image>();
            if (image != null && image != background)
                return image;
        }

        Image[] images = root.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image != null && image != background)
                return image;
        }

        return null;
    }

    private GameObject FindBuyRoot(Transform root)
    {
        if (root == null)
            return null;

        Transform buy = root.Find("Buy");
        return buy != null ? buy.gameObject : null;
    }

    private TMP_Text FindBuyPrice(Transform root)
    {
        if (root == null)
            return null;

        Transform buy = root.Find("Buy");
        if (buy == null)
            return null;

        Transform price = buy.Find("Price");
        if (price == null)
            return null;

        return price.GetComponent<TMP_Text>();
    }

    private bool IsChildOfBuy(Transform candidate, Transform slotRoot)
    {
        if (candidate == null || slotRoot == null)
            return false;

        Transform current = candidate;
        while (current != null && current != slotRoot)
        {
            if (string.Equals(current.name, "Buy", StringComparison.OrdinalIgnoreCase))
                return true;

            current = current.parent;
        }

        return false;
    }

    private RectTransform FindSlotsRoot()
    {
        RectTransform[] allRects = GetComponentsInChildren<RectTransform>(true);
        for (int i = 0; i < allRects.Length; i++)
        {
            RectTransform rect = allRects[i];
            if (rect != null && string.Equals(rect.name, "Slots", StringComparison.OrdinalIgnoreCase))
                return rect;
        }

        return null;
    }

    private void ClearContentItems()
    {
        visiblePets.Clear();

        if (content == null)
            return;

        foreach (Transform child in content)
        {
            if (child != null)
                Destroy(child.gameObject);
        }
    }

    private void RefreshContentItems()
    {
        if (content == null)
            return;

        foreach (Transform child in content)
        {
            PetUIItem item = child.GetComponent<PetUIItem>();
            if (item != null)
                item.RefreshVisualState();
        }
    }

    private void BuildVisiblePets(PetInventory inv)
    {
        visiblePets.Clear();
        if (inv == null)
            return;

        IReadOnlyList<PetData> allPets = inv.AllPets;
        for (int i = 0; i < allPets.Count; i++)
        {
            PetData pet = allPets[i];
            if (pet != null && pet.definition != null)
                visiblePets.Add(pet);
        }

        visiblePets.Sort(ComparePets);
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

    private void RefreshTitleText()
    {
        ResolveTitleText();
        if (titleText == null)
            return;

        titleText.text = GameLocalization.Tr(titleLocalizationKey, "Pets");
    }

    private void RefreshSlotsText()
    {
        ResolveSlotsText();
        if (slotsText == null)
            return;

        slotsText.text = GameLocalization.Tr(slotsLocalizationKey, "Slots");
    }

    private static int ComparePets(PetData a, PetData b)
    {
        if (ReferenceEquals(a, b))
            return 0;
        if (a == null || a.definition == null)
            return -1;
        if (b == null || b.definition == null)
            return 1;

        int rarityCompare = a.definition.rarity.CompareTo(b.definition.rarity);
        if (rarityCompare != 0)
            return rarityCompare;

        int nameCompare = string.Compare(a.definition.name, b.definition.name, StringComparison.Ordinal);
        if (nameCompare != 0)
            return nameCompare;

        int levelCompare = a.Level.CompareTo(b.Level);
        if (levelCompare != 0)
            return levelCompare;

        return a.InstanceId.CompareTo(b.InstanceId);
    }

    private void RememberSelectionAfterAction(PetData pet, int slotIndex)
    {
        pendingSelection = pet != null ? pet.Clone() : null;
        pendingSlotIndex = slotIndex;
    }

    private void ClearPendingSelection()
    {
        pendingSelection = null;
        pendingSlotIndex = -1;
    }

    private string FormatLevel(int level)
    {
        return string.Format(GameLocalization.Tr("label.level_short_format", "Lv {0}"), Mathf.Max(1, level));
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        Refresh();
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

    private void ResolveTitleText()
    {
        if (titleText != null)
            return;

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null)
                continue;

            TMP_Text candidate = child.GetComponent<TMP_Text>();
            if (candidate != null)
            {
                titleText = candidate;
                return;
            }
        }
    }

    private void ResolveSlotsText()
    {
        if (slotsText != null)
            return;

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null || !string.Equals(child.name, "Slots", StringComparison.OrdinalIgnoreCase))
                continue;

            TMP_Text candidate = child.GetComponent<TMP_Text>();
            if (candidate != null)
            {
                slotsText = candidate;
                return;
            }
        }
    }

    private PetInventory FindAnyPetInventory()
    {
        if (PetInventory.Instance != null)
            return PetInventory.Instance;

        PetInventory[] all = Resources.FindObjectsOfTypeAll<PetInventory>();
        for (int i = 0; i < all.Length; i++)
        {
            PetInventory candidate = all[i];
            if (candidate == null || !candidate.gameObject.scene.IsValid())
                continue;

            return candidate;
        }

        return null;
    }

    private void SetButtonLabel(Button button, string text)
    {
        if (button == null)
            return;

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            label.text = text;
    }

    private PetUIItem FindItem(PetData pet)
    {
        if (content == null || pet == null)
            return null;

        foreach (Transform child in content)
        {
            PetUIItem item = child.GetComponent<PetUIItem>();
            if (item != null && item.Data != null && item.Data.IsSameInstanceAs(pet))
                return item;
        }

        return null;
    }

    private System.Collections.IEnumerator LoadRightIconRoutine(string iconKey, int requestVersion)
    {
        Sprite loadedSprite = null;
        yield return iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, sprite => loadedSprite = sprite);

        if (requestVersion != rightIconRequestVersion || rightIcon == null)
            yield break;

        rightIcon.sprite = loadedSprite;
        rightIcon.enabled = loadedSprite != null;
        rightIcon.preserveAspect = loadedSprite != null;
    }

    private System.Collections.IEnumerator LoadSlotIconRoutine(
        int slotIndex,
        SlotButtonView view,
        string iconKey,
        int requestVersion)
    {
        Sprite loadedSprite = null;
        yield return iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, sprite => loadedSprite = sprite);

        if (!IsSlotIconRequestCurrent(slotIndex, requestVersion) || view == null || view.icon == null)
            yield break;

        view.icon.sprite = loadedSprite;
        view.icon.enabled = loadedSprite != null;
        view.icon.preserveAspect = loadedSprite != null;
    }

    private void EnsureSlotIconStateSize()
    {
        while (slotIconRequestVersion.Count < slotButtons.Count)
            slotIconRequestVersion.Add(0);
    }

    private int InvalidateSlotIconRequest(int slotIndex)
    {
        EnsureSlotIconStateSize();
        if (slotIndex < 0 || slotIndex >= slotIconRequestVersion.Count)
            return -1;

        int newVersion = slotIconRequestVersion[slotIndex] + 1;
        slotIconRequestVersion[slotIndex] = newVersion;
        return newVersion;
    }

    private bool IsSlotIconRequestCurrent(int slotIndex, int requestVersion)
    {
        return slotIndex >= 0 &&
               slotIndex < slotIconRequestVersion.Count &&
               slotIconRequestVersion[slotIndex] == requestVersion;
    }

    private static string GetIconKey(PetDefinition definition)
    {
        return definition != null && !string.IsNullOrWhiteSpace(definition.IconAddressKey)
            ? definition.IconAddressKey.Trim()
            : string.Empty;
    }
}
