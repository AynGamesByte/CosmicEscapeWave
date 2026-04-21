using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MultiplierWindowUI : MonoBehaviour
{
    private const int IconLoadAttempts = 12;
    private const float IconRetryDelaySeconds = 0.5f;

    [Serializable]
    private sealed class MultiplierSourceView
    {
        public GameObject root;
        public TMP_Text multiplierText;
        public Image icon;
        public GameObject lockedOverlay;

        [NonSerialized] public Sprite defaultIconSprite;
        [NonSerialized] public bool defaultIconCached;
    }

    [Header("Window")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private bool closeOnStart = true;

    [Header("Sources")]
    [SerializeField] private MultiplierSourceView rebirthView = new();
    [SerializeField] private MultiplierSourceView petsView = new();
    [SerializeField] private MultiplierSourceView vipView = new();

    [Header("Results")]
    [SerializeField] private TMP_Text totalMultiplierText;
    [SerializeField] private TMP_Text withVipMultiplierText;
    [SerializeField] private GameObject getVipRoot;
    [SerializeField] private Button getVipButton;

    [Header("Localization Texts")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text rebirthLabelText;
    [SerializeField] private TMP_Text petsLabelText;
    [SerializeField] private TMP_Text vipLabelText;
    [SerializeField] private TMP_Text totalLabelText;
    [SerializeField] private TMP_Text withVipLabelText;
    [SerializeField] private TMP_Text getVipHintText;
    [SerializeField] private TMP_Text getVipButtonText;

    [Header("Localization Keys")]
    [SerializeField] private string titleLocalizationKey = "multiplier.window.title";
    [SerializeField] private string rebirthLocalizationKey = "multiplier.window.rebirth";
    [SerializeField] private string petsLocalizationKey = "multiplier.window.pets";
    [SerializeField] private string vipLocalizationKey = "multiplier.window.vip";
    [SerializeField] private string totalLocalizationKey = "multiplier.window.total";
    [SerializeField] private string withVipLocalizationKey = "multiplier.window.with_vip";
    [SerializeField] private string vipHintLocalizationKey = "multiplier.window.vip_hint";
    [SerializeField] private string getVipLocalizationKey = "multiplier.window.get_vip";

    [Header("Links")]
    [SerializeField] private RebirthManager rebirthManager;
    [SerializeField] private PetInventory petInventory;
    [SerializeField] private PlayerEntitlements entitlements;
    [SerializeField] private VipWindow vipWindow;

    [Header("Balance")]
    [SerializeField, Min(1f)] private float vipMultiplierFallback = 2f;

    private int petsIconRequestVersion;
    private readonly AddressableSpriteLoader iconLoader = new AddressableSpriteLoader();

    private void Awake()
    {
        ResolveReferences();
        BindButtons();
        CacheDefaultIcons();

        if (panel == null)
            panel = gameObject;

        if (closeOnStart && panel != null)
        {
            if (!UIWindowManager.TryClose(panel, true))
                panel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        ResolveReferences();
        BindButtons();
        GameLocalization.LanguageChanged += OnLanguageChanged;
        SubscribeState();
        Refresh();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
        UnsubscribeState();
        UnbindButtons();
    }

    private void OnDestroy()
    {
        iconLoader.ReleaseAll();
    }

    public void Open()
    {
        ResolveReferences();

        if (panel == null)
            panel = gameObject;

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(panel) && panel != null && !panel.activeSelf)
            panel.SetActive(true);

        Refresh();
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);
    }

    public void Refresh()
    {
        ResolveReferences();
        ResolveViews();
        CacheDefaultIcons();
        RefreshLocalizedTexts();

        double rebirthMultiplier = rebirthManager != null ? rebirthManager.CurrentMoneyMultiplier : 1d;
        double petsMultiplier = petInventory != null ? Math.Max(1d, petInventory.GetMoneyMultiplier()) : 1d;
        double vipMultiplier = ResolveVipMultiplier();
        bool hasVip = entitlements != null && entitlements.IsVip;

        PetData bestMoneyPet = FindBestMoneyPet();
        bool hasPetMoneyBonus = bestMoneyPet != null && petsMultiplier > 1.0001d;

        double actualTotalMultiplier = rebirthMultiplier * petsMultiplier * (hasVip ? vipMultiplier : 1d);
        double withVipMultiplier = rebirthMultiplier * petsMultiplier * vipMultiplier;

        ApplyMultiplierText(rebirthView.multiplierText, rebirthMultiplier);
        ApplyMultiplierText(petsView.multiplierText, petsMultiplier);
        ApplyMultiplierText(vipView.multiplierText, vipMultiplier);
        ApplyMultiplierText(totalMultiplierText, actualTotalMultiplier);
        ApplyMultiplierText(withVipMultiplierText, withVipMultiplier);

        ApplyLockedState(rebirthView, false);
        ApplyLockedState(petsView, !hasPetMoneyBonus);
        ApplyLockedState(vipView, !hasVip);
        ApplyPetIcon(bestMoneyPet);

        if (getVipRoot != null)
            getVipRoot.SetActive(!hasVip);
    }

    private void OpenVipWindow()
    {
        ResolveReferences();
        if (vipWindow != null)
            vipWindow.Open();
    }

    private void OnVipChanged(bool _)
    {
        Refresh();
    }

    private void OnStateChanged()
    {
        Refresh();
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        RefreshLocalizedTexts();
    }

    private void BindButtons()
    {
        if (openButton != null)
        {
            openButton.onClick.RemoveListener(Open);
            openButton.onClick.AddListener(Open);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
        }

        if (getVipButton != null)
        {
            getVipButton.onClick.RemoveListener(OpenVipWindow);
            getVipButton.onClick.AddListener(OpenVipWindow);
        }
    }

    private void UnbindButtons()
    {
        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);

        if (getVipButton != null)
            getVipButton.onClick.RemoveListener(OpenVipWindow);
    }

    private void SubscribeState()
    {
        if (rebirthManager != null)
            rebirthManager.OnChanged += OnStateChanged;

        if (petInventory != null)
            petInventory.Changed += OnStateChanged;

        if (entitlements != null)
            entitlements.VipChanged += OnVipChanged;
    }

    private void UnsubscribeState()
    {
        if (rebirthManager != null)
            rebirthManager.OnChanged -= OnStateChanged;

        if (petInventory != null)
            petInventory.Changed -= OnStateChanged;

        if (entitlements != null)
            entitlements.VipChanged -= OnVipChanged;
    }

    private void ResolveReferences()
    {
        if (panel == null)
            panel = gameObject;

        Transform root = panel != null ? panel.transform : transform;

        if (openButton == null)
            openButton = FindSceneButton("Multiplier");

        if (closeButton == null)
            closeButton = FindButtonByName(root, "Close");

        if (rebirthManager == null)
            rebirthManager = RebirthManager.I != null ? RebirthManager.I : FindFirstObjectByType<RebirthManager>();

        if (petInventory == null)
            petInventory = PetInventory.Instance != null ? PetInventory.Instance : FindFirstObjectByType<PetInventory>();

        if (entitlements == null)
            entitlements = PlayerEntitlements.Instance != null ? PlayerEntitlements.Instance : FindFirstObjectByType<PlayerEntitlements>();

        if (vipWindow == null)
            vipWindow = FindFirstObjectByType<VipWindow>();

        if (rebirthView.root == null)
            rebirthView.root = FindChildGameObject(root, "ReberthMultiplyer");

        if (petsView.root == null)
            petsView.root = FindChildGameObject(root, "PetsMultiplyer");

        if (vipView.root == null)
            vipView.root = FindChildGameObject(root, "VipMultiplyer");

        if (getVipRoot == null)
            getVipRoot = FindChildGameObject(root, "GetVIP");

        if (getVipButton == null && getVipRoot != null)
            getVipButton = getVipRoot.GetComponentInChildren<Button>(true);

        if (totalMultiplierText == null)
            totalMultiplierText = FindNamedChildText(root, "WithoutVIP", "ResultValue");

        if (withVipMultiplierText == null)
            withVipMultiplierText = FindNamedChildText(root, "GetVIP", "ResultValue");

        if (titleText == null)
            titleText = FindTextByValue(root, "Multyplier", "Multiplier");

        if (rebirthLabelText == null && rebirthView.root != null)
            rebirthLabelText = FindNamedChildText(rebirthView.root.transform, "Reberth", "Text (TMP)");

        if (petsLabelText == null && petsView.root != null)
            petsLabelText = FindNamedChildText(petsView.root.transform, "Pets", "Text (TMP)");

        if (vipLabelText == null && vipView.root != null)
            vipLabelText = FindNamedChildText(vipView.root.transform, "VIP", "Text (TMP)");

        if (totalLabelText == null)
            totalLabelText = FindNamedChildText(root, "WithoutVIP", "Result");

        if (withVipLabelText == null)
            withVipLabelText = FindNamedChildText(root, "GetVIP", "Result");

        if (getVipHintText == null && getVipRoot != null)
            getVipHintText = FindTextByValue(getVipRoot.transform, "Get x2 more rewards");

        if (getVipButtonText == null && getVipButton != null)
            getVipButtonText = getVipButton.GetComponentInChildren<TMP_Text>(true);
    }

    private void ResolveViews()
    {
        ResolveSourceView(rebirthView);
        ResolveSourceView(petsView);
        ResolveSourceView(vipView);
    }

    private static void ResolveSourceView(MultiplierSourceView view)
    {
        if (view == null || view.root == null)
            return;

        Transform root = view.root.transform;

        if (view.multiplierText == null)
            view.multiplierText = FindDirectText(root);

        if (view.icon == null)
            view.icon = FindDirectImage(root, "Icon");

        if (view.lockedOverlay == null)
            view.lockedOverlay = FindChildGameObject(root, "BG_Locked");
    }

    private void CacheDefaultIcons()
    {
        CacheDefaultIcon(rebirthView);
        CacheDefaultIcon(petsView);
        CacheDefaultIcon(vipView);
    }

    private static void CacheDefaultIcon(MultiplierSourceView view)
    {
        if (view == null || view.icon == null || view.defaultIconCached)
            return;

        view.defaultIconSprite = view.icon.sprite;
        view.defaultIconCached = true;
    }

    private double ResolveVipMultiplier()
    {
        var slots = BrainrotSlotRegistry.All;
        for (int i = 0; i < slots.Count; i++)
        {
            BrainrotSlot slot = slots[i];
            if (slot == null || !slot.IsPlayerOwned)
                continue;

            return Math.Max(1d, slot.ConfiguredVipIncomeMultiplier);
        }

        return Math.Max(1d, vipMultiplierFallback);
    }

    private PetData FindBestMoneyPet()
    {
        if (petInventory == null)
            return null;

        IReadOnlyList<PetData> equipped = petInventory.EquippedPets;
        PetData bestPet = null;
        float bestBonus = 0f;

        for (int i = 0; i < equipped.Count; i++)
        {
            PetData pet = equipped[i];
            if (pet == null || pet.definition == null)
                continue;

            float moneyBonus = pet.MoneyBonus;
            if (moneyBonus <= bestBonus)
                continue;

            bestBonus = moneyBonus;
            bestPet = pet;
        }

        return bestPet;
    }

    private void ApplyPetIcon(PetData bestMoneyPet)
    {
        if (petsView.icon == null)
            return;

        petsIconRequestVersion++;
        petsView.icon.sprite = petsView.defaultIconSprite;
        petsView.icon.enabled = petsView.defaultIconSprite != null;

        if (bestMoneyPet != null && bestMoneyPet.definition != null)
            StartCoroutine(LoadPetsIconRoutine(bestMoneyPet.definition, petsIconRequestVersion));
    }

    private static void ApplyLockedState(MultiplierSourceView view, bool locked)
    {
        if (view == null || view.lockedOverlay == null)
            return;

        view.lockedOverlay.SetActive(locked);
    }

    private void RefreshLocalizedTexts()
    {
        ApplyLocalizedText(titleText, titleLocalizationKey, "Statistics");
        ApplyLocalizedText(rebirthLabelText, rebirthLocalizationKey, "Reberth");
        ApplyLocalizedText(petsLabelText, petsLocalizationKey, "Pets");
        ApplyLocalizedText(vipLabelText, vipLocalizationKey, "V.I.P");
        ApplyLocalizedText(totalLabelText, totalLocalizationKey, "Your Total");
        ApplyLocalizedText(withVipLabelText, withVipLocalizationKey, "With V.I.P");
        ApplyLocalizedText(getVipHintText, vipHintLocalizationKey, "Get x2 more rewards");
        ApplyLocalizedText(getVipButtonText, getVipLocalizationKey, "Get V.I.P");
    }

    private static void ApplyLocalizedText(TMP_Text target, string key, string fallback)
    {
        if (target == null)
            return;

        target.text = GameLocalization.Tr(key, fallback);
        GameLocalization.ApplyCurrentFont(target);
    }

    private static void ApplyMultiplierText(TMP_Text target, double value)
    {
        if (target == null)
            return;

        GameLocalization.ApplyCurrentFont(target);
        target.text = "x" + value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static GameObject FindChildGameObject(Transform root, string childName)
    {
        Transform child = FindChildRecursive(root, childName);
        return child != null ? child.gameObject : null;
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        if (string.Equals(root.name, childName, StringComparison.OrdinalIgnoreCase))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            Transform found = FindChildRecursive(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static TMP_Text FindDirectText(Transform root)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            TMP_Text text = root.GetChild(i).GetComponent<TMP_Text>();
            if (text != null)
                return text;
        }

        return null;
    }

    private static Image FindDirectImage(Transform root, string childName)
    {
        Transform child = FindChildRecursive(root, childName);
        return child != null ? child.GetComponent<Image>() : null;
    }

    private static TMP_Text FindNamedChildText(Transform root, string containerName, string childName)
    {
        Transform container = FindChildRecursive(root, containerName);
        if (container == null)
            return null;

        Transform child = FindChildRecursive(container, childName);
        return child != null ? child.GetComponentInChildren<TMP_Text>(true) : null;
    }

    private static TMP_Text FindTextByValue(Transform root, params string[] values)
    {
        if (root == null || values == null || values.Length == 0)
            return null;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            string current = text.text != null ? text.text.Trim() : string.Empty;
            for (int j = 0; j < values.Length; j++)
            {
                string candidate = values[j];
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                if (string.Equals(current, candidate.Trim(), StringComparison.OrdinalIgnoreCase))
                    return text;
            }
        }

        return null;
    }

    private static Button FindButtonByName(Transform root, string buttonName)
    {
        Transform child = FindChildRecursive(root, buttonName);
        return child != null ? child.GetComponent<Button>() : null;
    }

    private static Button FindSceneButton(string objectName)
    {
        Button[] allButtons = Resources.FindObjectsOfTypeAll<Button>();
        for (int i = 0; i < allButtons.Length; i++)
        {
            Button button = allButtons[i];
            if (button == null || !button.gameObject.scene.IsValid())
                continue;

            if (string.Equals(button.name, objectName, StringComparison.OrdinalIgnoreCase))
                return button;
        }

        return null;
    }

    private System.Collections.IEnumerator LoadPetsIconRoutine(PetDefinition definition, int requestVersion)
    {
        string iconKey = GetIconKey(definition);
        Sprite loadedSprite = null;
        yield return iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, sprite => loadedSprite = sprite);

        if (requestVersion != petsIconRequestVersion || petsView.icon == null || loadedSprite == null)
            yield break;

        petsView.icon.sprite = loadedSprite;
        petsView.icon.enabled = true;
        petsView.icon.preserveAspect = true;
    }

    private static string GetIconKey(PetDefinition definition)
    {
        return definition != null && !string.IsNullOrWhiteSpace(definition.IconAddressKey)
            ? definition.IconAddressKey.Trim()
            : string.Empty;
    }
}
