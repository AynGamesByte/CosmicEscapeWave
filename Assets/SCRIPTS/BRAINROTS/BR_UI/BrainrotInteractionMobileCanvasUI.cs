using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class BrainrotInteractionMobileCanvasUI : MonoBehaviour
{
    private const float ResolveRetryInterval = 1f;

    [Header("Auto Find")]
    [SerializeField] private string takeButtonName = "ImageTake";
    [SerializeField] private string sellButtonName = "ImageSell";

    [Header("Links")]
    [SerializeField] private PlayerInteractor player;
    [SerializeField] private Button takeButton;
    [SerializeField] private Button sellButton;
    [SerializeField] private TMP_Text takeActionText;
    [SerializeField] private TMP_Text sellActionText;
    [SerializeField] private Image takeHoldFill;
    [SerializeField] private Image sellHoldFill;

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

    private CanvasGroup _takeCanvasGroup;
    private CanvasGroup _sellCanvasGroup;
    private float _nextResolveTime;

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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<BrainrotInteractionMobileCanvasUI>(true) != null)
            return;

        GameObject host = new GameObject(nameof(BrainrotInteractionMobileCanvasUI));
        host.AddComponent<BrainrotInteractionMobileCanvasUI>();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        RefreshLocalizedLabels();
        TryResolveReferences(force: true);
        ApplyFonts();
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
        if (!CanUseMobileButtons())
        {
            ForceHide();
            return;
        }

        if (!TryResolveReferences(force: false))
        {
            ForceHide();
            return;
        }

        Interactable current = player != null ? player.Current : null;
        if (current == null)
        {
            ForceHide();
            return;
        }

        RowState rows = BuildRowsState(current);
        bool visible = rows.showTake || rows.showSell;

        SetVisible(_takeCanvasGroup, visible && rows.showTake);
        SetVisible(_sellCanvasGroup, visible && rows.showSell);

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

        if (takeButton != null)
            takeButton.interactable = rows.showTake && rows.takeEnabled;

        if (sellButton != null)
            sellButton.interactable = rows.showSell && rows.sellEnabled;

        float takeProgress = player.HoldTarget == current ? player.HoldProgress01 : 0f;
        SetFill(takeHoldFill, rows.showTake ? takeProgress : 0f);

        BrainrotSlot slot = current as BrainrotSlot;
        float sellProgress = (slot != null && player.QuickSellHoldTarget == slot)
            ? player.QuickSellHoldProgress01
            : 0f;
        SetFill(sellHoldFill, rows.showSell ? sellProgress : 0f);
    }

    private void ForceHide()
    {
        SetVisible(_takeCanvasGroup, false);
        SetVisible(_sellCanvasGroup, false);
        SetFill(takeHoldFill, 0f);
        SetFill(sellHoldFill, 0f);

        if (takeButton != null)
            takeButton.interactable = false;

        if (sellButton != null)
            sellButton.interactable = false;
    }

    private bool TryResolveReferences(bool force)
    {
        if (!force && Time.unscaledTime < _nextResolveTime)
            return HasRequiredReferences();

        _nextResolveTime = Time.unscaledTime + ResolveRetryInterval;

        if (player == null)
            player = FindObjectOfType<PlayerInteractor>();

        if (takeButton == null)
            takeButton = FindNamedButton(takeButtonName);

        if (sellButton == null)
            sellButton = FindNamedButton(sellButtonName);

        if (takeButton != null && takeActionText == null)
            takeActionText = takeButton.GetComponentInChildren<TMP_Text>(true);

        if (sellButton != null && sellActionText == null)
            sellActionText = sellButton.GetComponentInChildren<TMP_Text>(true);

        if (takeButton != null && takeHoldFill == null)
            takeHoldFill = FindHoldFill(takeButton);

        if (sellButton != null && sellHoldFill == null)
            sellHoldFill = FindHoldFill(sellButton);

        if (takeButton != null && _takeCanvasGroup == null)
            _takeCanvasGroup = EnsureCanvasGroup(takeButton.gameObject);

        if (sellButton != null && _sellCanvasGroup == null)
            _sellCanvasGroup = EnsureCanvasGroup(sellButton.gameObject);

        PrepareButtons();
        ApplyFonts();

        return HasRequiredReferences();
    }

    private bool HasRequiredReferences()
    {
        return player != null && (takeButton != null || sellButton != null);
    }

    private void PrepareButtons()
    {
        if (takeButton != null)
        {
            PrepareButton(takeButton);
            BindHoldButton(takeButton, OnTakePointerDown, OnTakePointerUp);
        }

        if (sellButton != null)
        {
            PrepareButton(sellButton);
            BindHoldButton(sellButton, OnSellPointerDown, OnSellPointerUp);
        }

    }

    private RowState BuildRowsState(Interactable current)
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

        if (current is BrainrotPickable)
        {
            bool hasFreeSlot = carrier != null && carrier.HasFreeSlot;

            state.showTake = true;
            state.takeEnabled = true;
            state.takeLabel = hasFreeSlot ? _pickableTakeLabel : _pickableReplaceLabel;
            return state;
        }

        BrainrotSlot slot = current as BrainrotSlot;
        if (slot != null)
        {
            bool slotHasBrainrot = slot.Current != null;

            if (!slotHasBrainrot && !carrierHasBrainrot)
                return state;

            if (!slotHasBrainrot && carrierHasBrainrot)
            {
                state.showTake = true;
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

        if (player == null || player.Current == null)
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

        if (player == null || player.Current == null)
            return;

        player.BeginQuickSellHold();
    }

    private void OnSellPointerUp()
    {
        if (player != null)
            player.EndQuickSellHold();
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

    private static bool CanUseMobileButtons()
    {
        return MobileController.IsMobileControlsActive || Application.isMobilePlatform;
    }

    private static Button FindNamedButton(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        Canvas[] canvases = FindObjectsOfType<Canvas>(true);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || canvas.renderMode == RenderMode.WorldSpace)
                continue;

            Transform found = FindChildRecursive(canvas.transform, objectName);
            if (found == null)
                continue;

            Button button = found.GetComponent<Button>();
            if (button != null)
                return button;
        }

        return null;
    }

    private static Transform FindChildRecursive(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static Image FindHoldFill(Button button)
    {
        if (button == null)
            return null;

        Image preferred = null;
        Image[] images = button.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image == null || image.type != Image.Type.Filled)
                continue;

            if (image.gameObject != button.gameObject)
                return image;

            preferred = image;
        }

        return preferred;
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
}
