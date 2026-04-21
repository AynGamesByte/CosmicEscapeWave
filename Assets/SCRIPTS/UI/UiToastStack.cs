using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UiToastStack : MonoBehaviour
{
    private sealed class ToastEntry
    {
        public RectTransform rectTransform;
        public TMP_Text text;
        public float lifetimeRemaining;
    }

    private static UiToastStack _instance;

    public static UiToastStack Instance
    {
        get
        {
            if (_instance == null)
                _instance = FindAnyInstance();

            return _instance;
        }
    }

    [SerializeField] private RectTransform stackRoot;
    [SerializeField] private TMP_Text styleSourceText;
    [SerializeField] private Vector2 fallbackMessageSize = new(600f, 70f);
    [SerializeField] private float toastLifetime = 1f;
    [SerializeField] private float stackStep = 56f;
    [SerializeField] private int maxVisibleToasts = 8;

    private readonly List<ToastEntry> _activeToasts = new(8);

    public static void Show(string message)
    {
        Show(message, -1f);
    }

    public static void Show(string message, float lifetimeOverrideSeconds)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        UiToastStack instance = Instance;
        if (instance == null)
        {
            Debug.Log(message);
            return;
        }

        instance.ShowInternal(message, lifetimeOverrideSeconds);
    }

    public static void ShowLocalized(string key, string fallback)
    {
        ShowLocalized(key, fallback, -1f);
    }

    public static void ShowLocalized(string key, string fallback, float lifetimeOverrideSeconds)
    {
        Show(GameLocalization.Tr(key, fallback), lifetimeOverrideSeconds);
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;

        if (stackRoot == null)
            stackRoot = transform as RectTransform;

        if (styleSourceText != null)
            styleSourceText.gameObject.SetActive(false);

        BringToFront();
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return;

        for (int i = _activeToasts.Count - 1; i >= 0; i--)
        {
            ToastEntry entry = _activeToasts[i];
            if (entry == null || entry.rectTransform == null || entry.text == null)
            {
                RemoveEntryAt(i);
                continue;
            }

            entry.lifetimeRemaining -= deltaTime;
            if (entry.lifetimeRemaining <= 0f)
                RemoveEntryAt(i);
        }
    }

    private void ShowInternal(string message, float lifetimeOverrideSeconds)
    {
        Cleanup();
        BringToFront();

        if (stackRoot == null)
        {
            Debug.LogWarning($"[UiToastStack] Missing stackRoot. Message: {message}", this);
            return;
        }

        while (maxVisibleToasts > 0 && _activeToasts.Count >= maxVisibleToasts)
            RemoveEntryAt(_activeToasts.Count - 1);

        for (int i = 0; i < _activeToasts.Count; i++)
        {
            ToastEntry entry = _activeToasts[i];
            if (entry?.rectTransform != null)
                entry.rectTransform.anchoredPosition += Vector2.up * stackStep;
        }

        ToastEntry newEntry = CreateEntry(message, lifetimeOverrideSeconds);
        if (newEntry == null)
        {
            Debug.LogWarning($"[UiToastStack] Failed to create toast entry. Message: {message}", this);
            return;
        }

        _activeToasts.Insert(0, newEntry);
    }

    private ToastEntry CreateEntry(string message, float lifetimeOverrideSeconds)
    {
        GameObject go;
        RectTransform rect;
        TMP_Text text;

        if (styleSourceText != null)
        {
            go = Instantiate(styleSourceText.gameObject, stackRoot, false);
            go.name = "ToastMessage";
            go.layer = stackRoot.gameObject.layer;
            go.SetActive(true);

            rect = go.GetComponent<RectTransform>();
            text = go.GetComponent<TMP_Text>();
        }
        else
        {
            go = new GameObject("ToastMessage", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = stackRoot.gameObject.layer;

            rect = go.GetComponent<RectTransform>();
            rect.SetParent(stackRoot, false);

            text = go.GetComponent<TextMeshProUGUI>();
            ApplyTextStyle(text, rect);
        }

        ApplyFont(text);
        text.text = message ?? string.Empty;
        text.enabled = true;

        return new ToastEntry
        {
            rectTransform = rect,
            text = text,
            lifetimeRemaining = ResolveLifetime(lifetimeOverrideSeconds)
        };
    }

    private float ResolveLifetime(float lifetimeOverrideSeconds)
    {
        if (lifetimeOverrideSeconds > 0f)
            return Mathf.Max(0.05f, lifetimeOverrideSeconds);

        return Mathf.Max(0.05f, toastLifetime);
    }

    private void ApplyTextStyle(TMP_Text targetText, RectTransform targetRect)
    {
        if (targetText == null || targetRect == null)
            return;

        if (styleSourceText != null)
        {
            RectTransform sourceRect = styleSourceText.rectTransform;
            targetRect.anchorMin = sourceRect.anchorMin;
            targetRect.anchorMax = sourceRect.anchorMax;
            targetRect.pivot = sourceRect.pivot;
            targetRect.anchoredPosition = sourceRect.anchoredPosition;
            targetRect.sizeDelta = sourceRect.sizeDelta;
            targetRect.localScale = sourceRect.localScale;
            targetRect.localRotation = sourceRect.localRotation;

            targetText.fontSize = styleSourceText.fontSize;
            targetText.fontStyle = styleSourceText.fontStyle;
            targetText.alignment = styleSourceText.alignment;
            targetText.enableAutoSizing = styleSourceText.enableAutoSizing;
            targetText.fontSizeMin = styleSourceText.fontSizeMin;
            targetText.fontSizeMax = styleSourceText.fontSizeMax;
            targetText.color = styleSourceText.color;
            targetText.raycastTarget = false;
            targetText.horizontalAlignment = styleSourceText.horizontalAlignment;
            targetText.verticalAlignment = styleSourceText.verticalAlignment;
            targetText.overflowMode = styleSourceText.overflowMode;
            targetText.enableWordWrapping = styleSourceText.enableWordWrapping;
            targetText.margin = styleSourceText.margin;
            targetText.outlineWidth = styleSourceText.outlineWidth;
            targetText.outlineColor = styleSourceText.outlineColor;
            return;
        }

        targetRect.anchorMin = new Vector2(0.5f, 0.5f);
        targetRect.anchorMax = new Vector2(0.5f, 0.5f);
        targetRect.pivot = new Vector2(0.5f, 0.5f);
        targetRect.anchoredPosition = Vector2.zero;
        targetRect.sizeDelta = fallbackMessageSize;

        targetText.fontSize = 36f;
        targetText.color = Color.white;
        targetText.alignment = TextAlignmentOptions.Center;
        targetText.enableWordWrapping = false;
        targetText.raycastTarget = false;
    }

    private void ApplyFont(TMP_Text targetText)
    {
        if (targetText == null)
            return;

        GameLocalization.ApplyCurrentFont(targetText);

        if (targetText.font == null && styleSourceText != null && styleSourceText.font != null)
            targetText.font = styleSourceText.font;

        if (targetText.font == null && TMP_Settings.defaultFontAsset != null)
            targetText.font = TMP_Settings.defaultFontAsset;
    }

    private void RemoveEntryAt(int index)
    {
        if (index < 0 || index >= _activeToasts.Count)
            return;

        ToastEntry entry = _activeToasts[index];
        _activeToasts.RemoveAt(index);

        if (entry?.text != null)
            Destroy(entry.text.gameObject);
    }

    private void Cleanup()
    {
        for (int i = _activeToasts.Count - 1; i >= 0; i--)
        {
            ToastEntry entry = _activeToasts[i];
            if (entry == null || entry.rectTransform == null || entry.text == null)
                _activeToasts.RemoveAt(i);
        }
    }

    private void BringToFront()
    {
        if (transform is RectTransform rectTransform)
            rectTransform.SetAsLastSibling();
        else
            transform.SetAsLastSibling();
    }

    private static UiToastStack FindAnyInstance()
    {
        UiToastStack[] all = Resources.FindObjectsOfTypeAll<UiToastStack>();
        for (int i = 0; i < all.Length; i++)
        {
            UiToastStack candidate = all[i];
            if (candidate == null)
                continue;

            if (!candidate.gameObject.scene.IsValid())
                continue;

            return candidate;
        }

        return null;
    }
}
