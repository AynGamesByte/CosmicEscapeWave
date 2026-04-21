using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YG;

public sealed class BrainrotInteractionWorldUI : MonoBehaviour
{
    [Header("Context")]
    [SerializeField] private Interactable interactable;
    [SerializeField] private PlayerInteractor player;

    [Header("View")]
    [SerializeField] private CanvasGroup rootCanvasGroup;
    [SerializeField] private GameObject takeRowRoot;
    [SerializeField] private GameObject sellRowRoot;
    [SerializeField] private Image takeHoldFill;
    [SerializeField] private Image sellHoldFill;
    [SerializeField] private TMP_Text takeActionText;
    [SerializeField] private TMP_Text sellActionText;
    [SerializeField] private Button takeButton;
    [SerializeField] private Button sellButton;
    [Header("Mobile Sprite Override")]
    [SerializeField] private Sprite mobileSharedSprite;
    [SerializeField] private Image[] mobileSpriteTargets;

    [Header("Behavior")]
    [SerializeField] private bool requireCanInteract = true;
    [SerializeField] private bool allowTapButtonsOnDesktop = false;

    [Header("Action Texts")]
    [SerializeField] private string pickableTakeText = "Take";
    [SerializeField] private string pickableTakeKey = "action.take";
    [SerializeField] private string pickableReplaceText = "Replace";
    [SerializeField] private string pickableReplaceKey = "action.replace";
    [SerializeField] private string slotTakeText = "Take";
    [SerializeField] private string slotTakeKey = "action.take";
    [SerializeField] private string slotPlaceText = "Place";
    [SerializeField] private string slotPlaceKey = "action.place";
    [SerializeField] private string slotReplaceText = "Replace";
    [SerializeField] private string slotReplaceKey = "action.replace";
    [SerializeField] private string slotSellText = "Sell";
    [SerializeField] private string slotSellKey = "action.sell";
    [SerializeField] private string fallbackTakeText = "Interact";
    [SerializeField] private string fallbackTakeKey = "action.interact";

    private CanvasGroup _takeRowCanvasGroup;
    private CanvasGroup _sellRowCanvasGroup;

    private string _pickableTakeLabel;
    private string _pickableReplaceLabel;
    private string _slotTakeLabel;
    private string _slotPlaceLabel;
    private string _slotReplaceLabel;
    private string _slotSellLabel;
    private string _fallbackTakeLabel;

    private struct RowState
    {
        public bool showTake;
        public bool showSell;
        public bool takeEnabled;
        public bool sellEnabled;
        public string takeLabel;
        public string sellLabel;
    }

    public void SetContext(PlayerInteractor targetPlayer, Interactable targetInteractable)
    {
        player = targetPlayer;
        interactable = targetInteractable;
    }

    public void ForceHide()
    {
        SetVisible(rootCanvasGroup, false);
        SetVisible(_takeRowCanvasGroup, false);
        SetVisible(_sellRowCanvasGroup, false);
        SetFill(takeHoldFill, 0f);
        SetFill(sellHoldFill, 0f);

        if (takeButton != null)
            takeButton.interactable = false;

        if (sellButton != null)
            sellButton.interactable = false;
    }

    private void Awake()
    {
        if (rootCanvasGroup == null)
            rootCanvasGroup = GetComponent<CanvasGroup>();

        if (rootCanvasGroup == null)
            rootCanvasGroup = gameObject.AddComponent<CanvasGroup>();

        _takeRowCanvasGroup = EnsureCanvasGroup(takeRowRoot);
        _sellRowCanvasGroup = EnsureCanvasGroup(sellRowRoot);

        PrepareButton(takeButton);
        PrepareButton(sellButton);

        BindHoldButton(takeButton, OnTakePointerDown, OnTakePointerUp);
        BindHoldButton(sellButton, OnSellPointerDown, OnSellPointerUp);

        RefreshLocalizedLabels();
        ApplyFonts();
        ForceHide();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        RefreshLocalizedLabels();
        ApplyFonts();
        ApplyMobileSpriteOverride();
        ForceHide();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (player != null)
        {
            player.EndInteractHold();
            player.EndQuickSellHold();
        }
    }

    private void Update()
    {
        if (ShouldHideOnTouchPlatforms())
        {
            ForceHide();
            return;
        }

        if (player == null || interactable == null || player.Current != interactable)
        {
            ForceHide();
            return;
        }

        bool canInteract = true;
        RowState rows = BuildRowsState();

        bool visible = rows.showTake || rows.showSell;

        SetVisible(rootCanvasGroup, visible);
        SetVisible(_takeRowCanvasGroup, visible && rows.showTake);
        SetVisible(_sellRowCanvasGroup, visible && rows.showSell);

        if (!visible)
        {
            SetFill(takeHoldFill, 0f);
            SetFill(sellHoldFill, 0f);
            return;
        }

        if (takeActionText != null)
            takeActionText.text = rows.takeLabel;

        if (sellActionText != null)
            sellActionText.text = rows.sellLabel;

        bool canUseMobileButtons = CanUseTapButtons();

        if (takeButton != null)
            takeButton.interactable = canUseMobileButtons && canInteract && rows.showTake && rows.takeEnabled;

        if (sellButton != null)
            sellButton.interactable = canUseMobileButtons && canInteract && rows.showSell && rows.sellEnabled;

        float takeProgress = player.HoldTarget == interactable ? player.HoldProgress01 : 0f;
        SetFill(takeHoldFill, rows.showTake ? takeProgress : 0f);

        BrainrotSlot slot = interactable as BrainrotSlot;
        float sellProgress = (slot != null && player.QuickSellHoldTarget == slot)
            ? player.QuickSellHoldProgress01
            : 0f;
        SetFill(sellHoldFill, rows.showSell ? sellProgress : 0f);
    }
    private static bool IsTouchPlatform()
    {
        string deviceStr = YG2.envir.deviceType;
        return deviceStr == "mobile" || deviceStr == "tablet";
    }

    private static bool ShouldHideOnTouchPlatforms()
    {
        return MobileController.IsMobileControlsActive || Application.isMobilePlatform || IsTouchPlatform();
    }

    private void ApplyMobileSpriteOverride()
    {
        if (!IsTouchPlatform())
            return;

        if (mobileSharedSprite == null || mobileSpriteTargets == null)
            return;

        for (int i = 0; i < mobileSpriteTargets.Length; i++)
        {
            Image image = mobileSpriteTargets[i];
            if (image == null)
                continue;

            image.sprite = mobileSharedSprite;
        }
    }


    private RowState BuildRowsState()
    {
        RowState state = new RowState
        {
            showTake = false,
            showSell = false,
            takeEnabled = false,
            sellEnabled = false,
            takeLabel = string.Empty,
            sellLabel = _slotSellLabel
        };

        BrainrotCarrier carrier = player != null ? player.Carrier : null;
        bool carrierHasBrainrot = carrier != null && carrier.HasBrainrot;

        if (interactable is BrainrotPickable)
        {
            bool hasFreeSlot = carrier != null && carrier.HasFreeSlot;

            state.showTake = true;
            state.takeEnabled = true;
            state.takeLabel = hasFreeSlot ? _pickableTakeLabel : _pickableReplaceLabel;
            return state;
        }

    BrainrotSlot slot = interactable as BrainrotSlot;
    if (slot != null)
    {
        bool slotHasBrainrot = slot.Current != null;

        state.sellLabel = _slotSellLabel;

        if (!slotHasBrainrot && !carrierHasBrainrot)
        {
            state.showTake = false;
            state.showSell = false;
            return state;
        }

        if (!slotHasBrainrot && carrierHasBrainrot)
        {
            state.showTake = true;
            state.showSell = false;
            state.takeEnabled = true;
            state.takeLabel = _slotPlaceLabel;
            return state;
        }

        if (slotHasBrainrot && carrierHasBrainrot)
        {
            state.showTake = true;
            state.showSell = true;
            state.takeEnabled = true;
            state.sellEnabled = slot.CanQuickSellInPlace();
            state.takeLabel = _slotReplaceLabel;
            return state;
        }

        state.showTake = true;
        state.showSell = true;
        state.takeEnabled = true;
        state.sellEnabled = slot.CanQuickSellInPlace();
        state.takeLabel = _slotTakeLabel;
        return state;
    }

        state.showTake = true;
        state.takeEnabled = true;
        state.takeLabel = _fallbackTakeLabel;
        return state;
    }

    private void OnTakePointerDown()
    {
        if (takeButton == null || !takeButton.interactable)
            return;

        if (player == null || interactable == null || player.Current != interactable)
            return;

        player.BeginInteractHold();
    }

    private void OnTakePointerUp()
    {
        if (player != null)
            player.EndInteractHold();
    }

    private void OnSellPointerDown()
    {
        if (sellButton == null || !sellButton.interactable)
            return;

        if (player == null || interactable == null || player.Current != interactable)
            return;

        player.BeginQuickSellHold();
    }

    private void OnSellPointerUp()
    {
        if (player != null)
            player.EndQuickSellHold();
    }

    private bool CanUseTapButtons()
    {
        if (allowTapButtonsOnDesktop)
            return true;

        return MobileController.IsMobileControlsActive || Application.isMobilePlatform;
    }

    private static CanvasGroup EnsureCanvasGroup(GameObject target)
    {
        if (target == null)
            return null;

        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null)
            group = target.AddComponent<CanvasGroup>();

        return group;
    }

    private static void SetVisible(CanvasGroup group, bool visible)
    {
        if (group == null)
            return;

        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    private static void SetFill(Image image, float value01)
    {
        if (image == null)
            return;

        image.fillAmount = Mathf.Clamp01(value01);
    }

    private static void PrepareButton(Button button)
    {
        if (button == null)
            return;

        Graphic graphic = button.targetGraphic;
        if (graphic == null)
            graphic = button.GetComponent<Graphic>();

        if (graphic == null)
        {
            Image image = button.GetComponent<Image>();
            if (image == null)
                image = button.gameObject.AddComponent<Image>();

            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            graphic = image;
        }

        graphic.raycastTarget = true;
        button.targetGraphic = graphic;
    }

    private static void BindHoldButton(Button button, System.Action onDown, System.Action onUp)
    {
        if (button == null)
            return;

        UIHoldButtonForwarder forwarder = button.GetComponent<UIHoldButtonForwarder>();
        if (forwarder == null)
            forwarder = button.gameObject.AddComponent<UIHoldButtonForwarder>();

        forwarder.Bind(onDown, onUp);
    }

    private void RefreshLocalizedLabels()
    {
        _pickableTakeLabel = GameLocalization.Tr(pickableTakeKey, pickableTakeText);
        _pickableReplaceLabel = GameLocalization.Tr(pickableReplaceKey, pickableReplaceText);
        _slotTakeLabel = GameLocalization.Tr(slotTakeKey, slotTakeText);
        _slotPlaceLabel = GameLocalization.Tr(slotPlaceKey, slotPlaceText);
        _slotReplaceLabel = GameLocalization.Tr(slotReplaceKey, slotReplaceText);
        _slotSellLabel = GameLocalization.Tr(slotSellKey, slotSellText);
        _fallbackTakeLabel = GameLocalization.Tr(fallbackTakeKey, fallbackTakeText);
    }

    private void ApplyFonts()
    {
        GameLocalization.ApplyCurrentFont(takeActionText);
        GameLocalization.ApplyCurrentFont(sellActionText);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        RefreshLocalizedLabels();
        ApplyFonts();
    }
}
