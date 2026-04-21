using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class TrailShopUI : MonoBehaviour
{
    [Header("Window")]
    [SerializeField] private GameObject root;

    [Header("Data")]
    [SerializeField] private TrailCatalog catalog;
    [SerializeField] private TrailInventoryService inventory;
    [SerializeField] private Transform slotsContainer;
    [SerializeField] private TrailSlotUI slotPrefab;

    [Header("Action Buttons")]
    [SerializeField] private Button buyButton;
    [SerializeField] private Button equipButton;
    [SerializeField] private Button unequipButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text buyButtonText;
    [SerializeField] private TMP_Text equipButtonText;
    [SerializeField] private TMP_Text unequipButtonText;

    [Header("Audio")]
    [SerializeField] private AudioClip buySound;
    [SerializeField] private AudioClip equipSound;
    [SerializeField] private AudioClip selectSound;

    private readonly List<TrailSlotUI> slots = new List<TrailSlotUI>(32);

    private TrailSlotUI selectedSlot;
    private AudioSource audioSource;

    private void Awake()
    {
        if (root == null)
            root = gameObject;

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        ResolveDependencies();
        ResolveTexts();
        BindButtons();
        RebuildSlots();
        ApplyFonts();
        RefreshLocalizedTexts();
    }

    private void OnEnable()
    {
        ResolveDependencies();
        if (inventory != null)
            inventory.Changed += OnInventoryChanged;

        GameLocalization.LanguageChanged += OnLanguageChanged;
        ApplyFonts();
        RefreshLocalizedTexts();
        RefreshAllSlots();
        UpdateButtonStates();
    }

    private void OnDisable()
    {
        if (inventory != null)
            inventory.Changed -= OnInventoryChanged;

        GameLocalization.LanguageChanged -= OnLanguageChanged;
    }

    public void Open()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(root) && root != null)
            root.SetActive(true);

        ResolveDependencies();
        if (slots.Count == 0)
            RebuildSlots();

        RefreshAllSlots();
        SelectInitialSlot();
        UpdateButtonStates();
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(root) && root != null)
            root.SetActive(false);
    }

    private void ResolveDependencies()
    {
        if (inventory == null)
            inventory = TrailInventoryService.Instance != null ? TrailInventoryService.Instance : FindObjectOfType<TrailInventoryService>();

        if (catalog == null && inventory != null)
            catalog = inventory.Catalog;

        if (!IsValidSlotsContainer(slotsContainer))
            slotsContainer = FindSlotsContainer();
    }

    private void ResolveTexts()
    {
        if (buyButtonText == null && buyButton != null)
            buyButtonText = buyButton.GetComponentInChildren<TMP_Text>(true);

        if (equipButtonText == null && equipButton != null)
            equipButtonText = equipButton.GetComponentInChildren<TMP_Text>(true);

        if (unequipButtonText == null && unequipButton != null)
            unequipButtonText = unequipButton.GetComponentInChildren<TMP_Text>(true);
    }

    private void BindButtons()
    {
        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(OnBuyClicked);
        }

        if (equipButton != null)
        {
            equipButton.onClick.RemoveAllListeners();
            equipButton.onClick.AddListener(OnEquipClicked);
        }

        if (unequipButton != null)
        {
            unequipButton.onClick.RemoveAllListeners();
            unequipButton.onClick.AddListener(OnUnequipClicked);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(Close);
        }
    }

    private void RebuildSlots()
    {
        if (catalog == null || slotPrefab == null || slotsContainer == null)
            return;

        TrailSlotUI template = slotPrefab;
        bool templateInsideContainer = template != null && template.transform.IsChildOf(slotsContainer);
        GameObject templateObject = templateInsideContainer ? template.gameObject : null;

        selectedSlot = null;
        for (int i = slotsContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = slotsContainer.GetChild(i);
            if (templateObject != null && child.gameObject == templateObject)
                continue;

            Destroy(child.gameObject);
        }

        slots.Clear();
        if (templateObject != null)
            templateObject.SetActive(false);

        IReadOnlyList<TrailData> trailItems = catalog.Trails;
        for (int i = 0; i < trailItems.Count; i++)
        {
            TrailData trail = trailItems[i];
            if (trail == null)
                continue;

            TrailSlotUI slot = Instantiate(slotPrefab, slotsContainer);
            slot.gameObject.SetActive(true);
            slot.Setup(
                trail,
                inventory != null && inventory.IsEquipped(trail.id),
                inventory != null && inventory.IsOwned(trail.id),
                OnSlotClicked);
            slots.Add(slot);
        }
    }

    private void SelectInitialSlot()
    {
        if (inventory == null)
            return;

        string equippedId = inventory.GetEquippedId();
        if (!string.IsNullOrEmpty(equippedId))
        {
            for (int i = 0; i < slots.Count; i++)
            {
                TrailSlotUI slot = slots[i];
                if (slot != null && slot.Data != null && string.Equals(slot.Data.id, equippedId, System.StringComparison.Ordinal))
                {
                    SelectSlot(slot);
                    return;
                }
            }
        }

        if (selectedSlot == null && slots.Count > 0)
            SelectSlot(slots[0]);
    }

    private void OnSlotClicked(TrailSlotUI slot)
    {
        if (slot == null)
            return;

        PlaySound(selectSound);
        SelectSlot(slot);
    }

    private void SelectSlot(TrailSlotUI slot)
    {
        if (selectedSlot == slot)
        {
            UpdateButtonStates();
            return;
        }

        if (selectedSlot != null)
            selectedSlot.SetSelected(false);

        selectedSlot = slot;
        if (selectedSlot != null)
            selectedSlot.SetSelected(true);

        UpdateButtonStates();
    }

    private void UpdateButtonStates()
    {
        bool hasSelection = selectedSlot != null && selectedSlot.Data != null && inventory != null;
        if (!hasSelection)
        {
            SetButtonVisible(buyButton, false);
            SetButtonVisible(equipButton, false);
            SetButtonVisible(unequipButton, false);
            return;
        }

        TrailData trail = selectedSlot.Data;
        bool isOwned = inventory.IsOwned(trail.id);
        bool isEquipped = inventory.IsEquipped(trail.id);

        SetButtonVisible(buyButton, !isOwned);
        SetButtonVisible(equipButton, isOwned && !isEquipped);
        SetButtonVisible(unequipButton, isOwned && isEquipped);

        if (buyButton != null)
            buyButton.interactable = inventory.CanAfford(trail);

        if (equipButton != null)
            equipButton.interactable = true;

        if (unequipButton != null)
            unequipButton.interactable = true;
    }

    private static void SetButtonVisible(Button button, bool visible)
    {
        if (button != null)
            button.gameObject.SetActive(visible);
    }

    private void OnBuyClicked()
    {
        if (selectedSlot == null || selectedSlot.Data == null || inventory == null)
            return;

        if (!inventory.TryBuyAndEquip(selectedSlot.Data))
            return;

        PlaySound(buySound);
    }

    private void OnEquipClicked()
    {
        if (selectedSlot == null || selectedSlot.Data == null || inventory == null)
            return;

        if (inventory.Equip(selectedSlot.Data.id))
            PlaySound(equipSound);
    }

    private void OnUnequipClicked()
    {
        if (inventory == null)
            return;

        if (inventory.Unequip())
            PlaySound(equipSound);
    }

    private void OnInventoryChanged()
    {
        if (slots.Count == 0)
            RebuildSlots();

        RefreshAllSlots();

        if (selectedSlot == null || selectedSlot.Data == null)
        {
            SelectInitialSlot();
            return;
        }

        UpdateButtonStates();
    }

    private void RefreshAllSlots()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            TrailSlotUI slot = slots[i];
            if (slot == null || slot.Data == null || inventory == null)
                continue;

            slot.UpdateVisuals(
                inventory.IsEquipped(slot.Data.id),
                inventory.IsOwned(slot.Data.id));
        }
    }

    private void RefreshLocalizedTexts()
    {
        if (buyButtonText != null)
            buyButtonText.text = GameLocalization.Tr("shop.action.buy", "Buy");

        if (equipButtonText != null)
            equipButtonText.text = GameLocalization.Tr("shop.action.equip", "Equip");

        if (unequipButtonText != null)
            unequipButtonText.text = GameLocalization.Tr("shop.action.unequip", "Unequip");
    }

    private void ApplyFonts()
    {
        GameLocalization.ApplyCurrentFont(buyButtonText);
        GameLocalization.ApplyCurrentFont(equipButtonText);
        GameLocalization.ApplyCurrentFont(unequipButtonText);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        RefreshLocalizedTexts();
        RefreshAllSlots();
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    private bool IsValidSlotsContainer(Transform candidate)
    {
        if (candidate == null)
            return false;

        if (candidate.GetComponent<RectTransform>() == null)
            return false;

        Transform searchRoot = root != null ? root.transform : transform;
        return candidate == searchRoot || candidate.IsChildOf(searchRoot);
    }

    private Transform FindSlotsContainer()
    {
        Transform searchRoot = root != null ? root.transform : transform;
        if (searchRoot == null)
            return null;

        RectTransform[] rects = searchRoot.GetComponentsInChildren<RectTransform>(true);
        for (int i = 0; i < rects.Length; i++)
        {
            RectTransform rect = rects[i];
            if (rect != null && string.Equals(rect.name, "Content", System.StringComparison.OrdinalIgnoreCase))
                return rect;
        }

        return null;
    }
}
