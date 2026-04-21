using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class DiamondsShopUI : MonoBehaviour
{
    [Header("Window")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private bool closeOnStart = true;
    [SerializeField] private bool autoOpenWhenObjectEnabled = true;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text timerAdsNoticeText;

    [Header("Localization")]
    [SerializeField] private string titleLocalizationKey = "diamonds.shop.title";
    [SerializeField] private string timerAdsNoticeLocalizationKey = "diamonds.shop.timer_ads_notice";

    [Header("Effect")]
    [SerializeField] private RectTransform effectCanvasRoot;
    [SerializeField] private RectTransform effectSpawnArea;
    [SerializeField] private RectTransform gemsTarget;
    [SerializeField] private Sprite diamondIconSprite;
    [SerializeField] private int burstIconCount = 10;
    [SerializeField] private Vector2 burstIconSize = new(72f, 72f);
    [SerializeField] private float spawnRadius = 140f;
    [SerializeField] private float spreadDuration = 0.15f;
    [SerializeField] private float flyDuration = 0.45f;
    [SerializeField] private float iconStagger = 0.03f;
    [SerializeField] private float flightArcHeight = 90f;

    private Canvas rootCanvas;
    private bool pendingOpenOnEnable;
    private bool skipCloseOnFirstStart;
    private Coroutine deferredOpenRoutine;

    private void Awake()
    {
        ResolveReferences();
    }

    private void Start()
    {
        if (skipCloseOnFirstStart)
        {
            skipCloseOnFirstStart = false;
            return;
        }

        if (!closeOnStart)
            return;

        if (panel == gameObject)
        {
            Debug.LogWarning("[DiamondsShopUI] Assign Panel to the visible window object, not to the controller object itself.", this);
            return;
        }

        SetWindowOpen(false, immediate: true);
    }

    private void OnEnable()
    {
        ResolveReferences();
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (openButton != null)
            openButton.onClick.AddListener(Open);

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        RewardedAds.GemsPurchaseGranted += OnGemsPurchaseGranted;

        RefreshLocalizedTexts();

        if (pendingOpenOnEnable || ShouldAutoOpenOnEnable())
            QueueDeferredOpen();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (openButton != null)
            openButton.onClick.RemoveListener(Open);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);

        RewardedAds.GemsPurchaseGranted -= OnGemsPurchaseGranted;

        if (deferredOpenRoutine != null)
        {
            StopCoroutine(deferredOpenRoutine);
            deferredOpenRoutine = null;
        }
    }

    public void Open()
    {
        ResolveReferences();

        if (panel == null)
            panel = gameObject;

        if (!gameObject.activeSelf)
        {
            pendingOpenOnEnable = true;
            skipCloseOnFirstStart = true;
            gameObject.SetActive(true);
            return;
        }

        RefreshLocalizedTexts();
        OpenInternal();
    }

    public void Close()
    {
        SetWindowOpen(false);
    }

    private void OnGemsPurchaseGranted(long _)
    {
        if (panel == null || !panel.activeInHierarchy)
            return;

        TryPlayDiamondBurst();
    }

    private void SetWindowOpen(bool isOpen, bool immediate = false)
    {
        if (panel == null)
            panel = gameObject;

        if (panel == null)
            return;

        if (isOpen)
        {
            bool managed = TryOpenManagedWindow();
            if (!managed && !panel.activeSelf)
                panel.SetActive(true);

            if (managed && !panel.activeSelf)
                panel.SetActive(true);

            return;
        }

        if (!TryCloseManagedWindow(immediate) && panel.activeSelf)
            panel.SetActive(false);
    }

    private bool ShouldAutoOpenOnEnable()
    {
        if (!autoOpenWhenObjectEnabled)
            return false;

        ResolveReferences();
        return panel != null && !panel.activeSelf;
    }

    private void QueueDeferredOpen()
    {
        pendingOpenOnEnable = false;

        if (deferredOpenRoutine != null)
            StopCoroutine(deferredOpenRoutine);

        deferredOpenRoutine = StartCoroutine(DeferredOpenRoutine());
    }

    private IEnumerator DeferredOpenRoutine()
    {
        yield return null;
        deferredOpenRoutine = null;

        if (!isActiveAndEnabled)
            yield break;

        OpenInternal();
    }

    private void OpenInternal()
    {
        RefreshLocalizedTexts();
        SetWindowOpen(true);
    }

    private bool TryOpenManagedWindow()
    {
        if (panel != null && UIWindowManager.TryOpen(panel))
            return true;

        if (gameObject != panel && UIWindowManager.TryOpen(gameObject))
            return true;

        return false;
    }

    private bool TryCloseManagedWindow(bool immediate)
    {
        if (panel != null && UIWindowManager.TryClose(panel, immediate))
            return true;

        if (gameObject != panel && UIWindowManager.TryClose(gameObject, immediate))
            return true;

        return false;
    }

    private void RefreshLocalizedTexts()
    {
        if (titleText != null)
        {
            titleText.text = GameLocalization.Tr(titleLocalizationKey, "Gems");
            GameLocalization.ApplyCurrentFont(titleText);
        }

        if (timerAdsNoticeText != null)
        {
            timerAdsNoticeText.text = GameLocalization.Tr(
                timerAdsNoticeLocalizationKey,
                "Buying any pack disables timed ads!");
            GameLocalization.ApplyCurrentFont(timerAdsNoticeText);
        }
    }

    private void ResolveReferences()
    {
        if (panel == null)
            panel = FindDefaultPanel();

        if (effectSpawnArea == null && panel != null)
            effectSpawnArea = panel.transform as RectTransform;

        if (gemsTarget == null)
            gemsTarget = FindSceneRectTransform("DiamondText");

        if (effectCanvasRoot == null)
            effectCanvasRoot = FindRootCanvasRectTransform();

        if (rootCanvas == null && effectCanvasRoot != null)
            rootCanvas = effectCanvasRoot.GetComponentInParent<Canvas>();

        if (diamondIconSprite == null)
            diamondIconSprite = ResolveDiamondIconSprite();
    }

    private RectTransform FindRootCanvasRectTransform()
    {
        Transform source = panel != null ? panel.transform : transform;
        Canvas[] canvases = source.GetComponentsInParent<Canvas>(true);
        if (canvases != null && canvases.Length > 0)
        {
            Canvas canvas = canvases[canvases.Length - 1];
            if (canvas != null)
                return canvas.transform as RectTransform;
        }

        Canvas anyCanvas = FindObjectOfType<Canvas>();
        return anyCanvas != null ? anyCanvas.transform as RectTransform : null;
    }

    private RectTransform FindSceneRectTransform(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        RectTransform[] allRects = Resources.FindObjectsOfTypeAll<RectTransform>();
        for (int i = 0; i < allRects.Length; i++)
        {
            RectTransform rect = allRects[i];
            if (rect == null || !rect.gameObject.scene.IsValid())
                continue;

            if (string.Equals(rect.name, objectName, StringComparison.OrdinalIgnoreCase))
                return rect;
        }

        return null;
    }

    private Sprite ResolveDiamondIconSprite()
    {
        if (gemsTarget == null)
            return null;

        Image[] images = gemsTarget.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image == null || image.sprite == null)
                continue;

            if (image.transform != gemsTarget)
                return image.sprite;
        }

        Image rootImage = gemsTarget.GetComponent<Image>();
        return rootImage != null ? rootImage.sprite : null;
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        RefreshLocalizedTexts();
    }

    private void TryPlayDiamondBurst()
    {
        ResolveReferences();

        if (UIRewardFlyAnimator.Instance != null)
        {
            RectTransform source = effectSpawnArea != null ? effectSpawnArea : panel != null ? panel.transform as RectTransform : effectCanvasRoot;
            if (UIRewardFlyAnimator.Instance.TryPlayBurst(source, UIRewardFlyTargetType.Gems, diamondIconSprite, burstIconCount))
            {
                UiGameplayAudioService.PlayGemsPurchase();
                return;
            }
        }

        if (effectCanvasRoot == null || gemsTarget == null || diamondIconSprite == null)
            return;

        UiGameplayAudioService.PlayGemsPurchase();

        int iconCount = Mathf.Max(1, burstIconCount);
        Vector2 startPosition = GetLocalCenter(effectSpawnArea != null ? effectSpawnArea : effectCanvasRoot);
        Vector2 targetPosition = GetLocalCenter(gemsTarget);

        for (int i = 0; i < iconCount; i++)
        {
            Image icon = CreateBurstIcon();
            if (icon == null)
                continue;

            StartCoroutine(AnimateBurstIcon(icon, startPosition, targetPosition, i * Mathf.Max(0f, iconStagger)));
        }
    }

    private Image CreateBurstIcon()
    {
        if (effectCanvasRoot == null || diamondIconSprite == null)
            return null;

        GameObject iconObject = new GameObject("DiamondBurstIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.SetParent(effectCanvasRoot, false);
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = burstIconSize;
        iconRect.localScale = Vector3.one * 0.7f;

        Image iconImage = iconObject.GetComponent<Image>();
        iconImage.sprite = diamondIconSprite;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        return iconImage;
    }

    private IEnumerator AnimateBurstIcon(Image icon, Vector2 startPosition, Vector2 targetPosition, float delay)
    {
        if (icon == null)
            yield break;

        RectTransform iconRect = icon.rectTransform;

        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        Vector2 spreadPosition = startPosition + UnityEngine.Random.insideUnitCircle * Mathf.Max(0f, spawnRadius);
        float safeSpreadDuration = Mathf.Max(0.01f, spreadDuration);
        float safeFlyDuration = Mathf.Max(0.01f, flyDuration);

        float elapsed = 0f;
        while (elapsed < safeSpreadDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeSpreadDuration);
            float eased = EaseOutQuad(t);
            iconRect.anchoredPosition = Vector2.LerpUnclamped(startPosition, spreadPosition, eased);
            iconRect.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1f, eased);
            yield return null;
        }

        Vector2 controlPoint = (spreadPosition + targetPosition) * 0.5f + Vector2.up * flightArcHeight;
        elapsed = 0f;
        while (elapsed < safeFlyDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeFlyDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            iconRect.anchoredPosition = EvaluateQuadraticBezier(spreadPosition, controlPoint, targetPosition, eased);
            iconRect.localScale = Vector3.one * Mathf.LerpUnclamped(1f, 0.35f, eased);

            Color color = icon.color;
            color.a = Mathf.LerpUnclamped(1f, 0.6f, eased);
            icon.color = color;
            yield return null;
        }

        Destroy(iconRect.gameObject);
    }

    private Vector2 GetLocalCenter(RectTransform target)
    {
        if (target == null || effectCanvasRoot == null)
            return Vector2.zero;

        Camera camera = GetUiCamera();
        Vector3 worldCenter = target.TransformPoint(target.rect.center);
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(camera, worldCenter);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(effectCanvasRoot, screenPoint, camera, out Vector2 localPoint);
        return localPoint;
    }

    private Camera GetUiCamera()
    {
        if (rootCanvas == null && effectCanvasRoot != null)
            rootCanvas = effectCanvasRoot.GetComponentInParent<Canvas>();

        if (rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return rootCanvas.worldCamera;
    }

    private static float EaseOutQuad(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    private static Vector2 EvaluateQuadraticBezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float oneMinusT = 1f - t;
        return oneMinusT * oneMinusT * a + 2f * oneMinusT * t * b + t * t * c;
    }

    private GameObject FindDefaultPanel()
    {
        if (transform.childCount > 0)
        {
            Transform firstChild = transform.GetChild(0);
            if (firstChild != null)
                return firstChild.gameObject;
        }

        return gameObject;
    }

    private static T FindSceneObject<T>() where T : UnityEngine.Object
    {
        T[] all = Resources.FindObjectsOfTypeAll<T>();
        for (int i = 0; i < all.Length; i++)
        {
            T candidate = all[i];
            if (candidate is Component component && component.gameObject.scene.IsValid())
                return candidate;
        }

        return null;
    }
}
