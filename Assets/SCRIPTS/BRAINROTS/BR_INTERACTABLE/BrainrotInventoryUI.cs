using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class BrainrotInventoryUI : MonoBehaviour
{
    private const int IconLoadAttempts = 12;
    private const float IconRetryDelaySeconds = 0.5f;

    [System.Serializable]
    private class SlotUI
    {
        public GameObject root;
        public Button button;
        public Image icon;
        public GameObject selectedRoot;
    }

    [Header("Links")]
    [SerializeField] private BrainrotCarrier carrier;
    [SerializeField] private BrainrotDatabase database;

    [Header("UI")]
    [SerializeField] private List<SlotUI> slots = new();

    private readonly AddressableSpriteLoader _iconLoader = new AddressableSpriteLoader();
    private readonly List<int> _slotIconRequestVersion = new();
    private readonly List<string> _slotIconKey = new();

    private void Awake()
    {
        if (carrier == null) carrier = FindObjectOfType<BrainrotCarrier>();
        if (database == null) database = FindObjectOfType<BrainrotDatabase>();
    }

    private void OnEnable()
    {
        if (carrier != null)
            carrier.OnChanged += Refresh;

        BindButtons();
        Refresh();
    }

    private void OnDisable()
    {
        if (carrier != null)
            carrier.OnChanged -= Refresh;

        UnbindButtons();
    }

    private void OnDestroy()
    {
        _iconLoader.ReleaseAll();
        _slotIconRequestVersion.Clear();
        _slotIconKey.Clear();
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame) SelectSlot(0);
        if (Keyboard.current.digit2Key.wasPressedThisFrame) SelectSlot(1);
        if (Keyboard.current.digit3Key.wasPressedThisFrame) SelectSlot(2);
        if (Keyboard.current.digit4Key.wasPressedThisFrame) SelectSlot(3);
        if (Keyboard.current.digit5Key.wasPressedThisFrame) SelectSlot(4);
    }

    private void BindButtons()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            SlotUI slot = slots[i];
            if (slot == null || slot.button == null) continue;

            int index = i;
            slot.button.onClick.AddListener(() => SelectSlot(index));
        }
    }

    private void UnbindButtons()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            SlotUI slot = slots[i];
            if (slot == null || slot.button == null) continue;
            slot.button.onClick.RemoveAllListeners();
        }
    }

    private void SelectSlot(int index)
    {
        if (carrier == null) return;
        if (index >= carrier.Capacity) return;
        carrier.SelectSlot(index);
        Refresh();
    }

    private void Refresh()
    {
        if (slots == null || slots.Count == 0) return;

        EnsureSlotStateSize();

        if (database != null)
            database.Warmup();

        int capacity = carrier != null ? carrier.Capacity : 0;

        for (int i = 0; i < slots.Count; i++)
        {
            SlotUI ui = slots[i];
            if (ui == null) continue;
            bool unlocked = i < capacity;

            GameObject slotRoot = ResolveSlotRoot(ui);
            if (slotRoot != null)
                slotRoot.SetActive(unlocked);

            if (!unlocked)
            {
                if (ui.selectedRoot != null)
                    ui.selectedRoot.SetActive(false);

                if (ui.button != null)
                    ui.button.interactable = false;

                ApplyIconForSlot(i, ui, string.Empty);
                continue;
            }

            BrainrotInstance inst = carrier != null ? carrier.GetAt(i) : null;
            BrainrotDefinition def = inst != null && database != null ? database.GetBrainrot(inst.definitionId) : null;
            string iconKey = def != null && !string.IsNullOrWhiteSpace(def.iconAddressKey)
                ? def.iconAddressKey.Trim()
                : string.Empty;

            ApplyIconForSlot(i, ui, iconKey);

            if (ui.selectedRoot != null)
                ui.selectedRoot.SetActive(carrier != null && carrier.ActiveIndex == i);

            if (ui.button != null)
                ui.button.interactable = true;
        }
    }

    private void ApplyIconForSlot(int slotIndex, SlotUI ui, string iconKey)
    {
        if (slotIndex < 0 || slotIndex >= _slotIconKey.Count)
            return;

        string currentKey = _slotIconKey[slotIndex];
        if (string.Equals(currentKey, iconKey, System.StringComparison.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(iconKey))
                SetSlotIcon(ui, null);
            return;
        }

        _slotIconKey[slotIndex] = iconKey;
        int requestVersion = InvalidateSlotIconRequest(slotIndex);

        if (ui == null || ui.icon == null)
            return;

        SetSlotIcon(ui, null);

        if (string.IsNullOrWhiteSpace(iconKey))
            return;

        StartCoroutine(LoadSlotIconRoutine(slotIndex, ui, iconKey, requestVersion));
    }

    private IEnumerator LoadSlotIconRoutine(int slotIndex, SlotUI ui, string iconKey, int requestVersion)
    {
        Sprite sprite = null;
        yield return _iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, loaded => sprite = loaded);

        if (!IsSlotIconRequestCurrent(slotIndex, requestVersion))
            yield break;

        if (ui == null || ui.icon == null)
            yield break;

        SetSlotIcon(ui, sprite);
    }

    private void EnsureSlotStateSize()
    {
        while (_slotIconRequestVersion.Count < slots.Count)
            _slotIconRequestVersion.Add(0);

        while (_slotIconKey.Count < slots.Count)
            _slotIconKey.Add(string.Empty);
    }

    private int InvalidateSlotIconRequest(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slotIconRequestVersion.Count)
            return -1;

        int newVersion = _slotIconRequestVersion[slotIndex] + 1;
        _slotIconRequestVersion[slotIndex] = newVersion;
        return newVersion;
    }

    private bool IsSlotIconRequestCurrent(int slotIndex, int requestVersion)
    {
        if (slotIndex < 0 || slotIndex >= _slotIconRequestVersion.Count)
            return false;

        return _slotIconRequestVersion[slotIndex] == requestVersion;
    }

    private static GameObject ResolveSlotRoot(SlotUI ui)
    {
        if (ui == null) return null;
        if (ui.root != null) return ui.root;
        if (ui.button != null) return ui.button.gameObject;
        if (ui.icon != null) return ui.icon.gameObject;
        return ui.selectedRoot;
    }

    private static void SetSlotIcon(SlotUI ui, Sprite sprite)
    {
        if (ui == null || ui.icon == null)
            return;

        ui.icon.sprite = sprite;
        bool hasIcon = sprite != null;
        ui.icon.enabled = hasIcon;

        if (ui.icon.gameObject.activeSelf != hasIcon)
            ui.icon.gameObject.SetActive(hasIcon);
    }
}
