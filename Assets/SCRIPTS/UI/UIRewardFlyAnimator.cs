using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum UIRewardFlyTargetType
{
    Money,
    Gems,
    Accessories,
    Pets,
    Custom
}

[DisallowMultipleComponent]
public sealed class UIRewardFlyAnimator : MonoBehaviour
{
    public static UIRewardFlyAnimator Instance { get; private set; }

    [Header("Canvas")]
    [SerializeField] private RectTransform effectCanvasRoot;
    [SerializeField] private RectTransform defaultSpawnRoot;

    [Header("Targets")]
    [SerializeField] private RectTransform moneyTarget;
    [SerializeField] private RectTransform gemsTarget;
    [SerializeField] private RectTransform accessoriesTarget;
    [SerializeField] private RectTransform petsTarget;

    [Header("Default Sprites")]
    [SerializeField] private Sprite defaultMoneySprite;
    [SerializeField] private Sprite defaultGemsSprite;
    [SerializeField] private Sprite defaultAccessoriesSprite;
    [SerializeField] private Sprite defaultPetsSprite;

    [Header("Burst")]
    [SerializeField] private int defaultBurstIconCount = 10;
    [SerializeField] private Vector2 burstIconSize = new(72f, 72f);
    [SerializeField] private float spawnRadius = 140f;
    [SerializeField] private float spreadDuration = 0.15f;
    [SerializeField] private float flyDuration = 0.45f;
    [SerializeField] private float iconStagger = 0.03f;
    [SerializeField] private float flightArcHeight = 90f;

    [Header("Single")]
    [SerializeField] private Vector2 singleIconSize = new(96f, 96f);
    [SerializeField] private float singleFlyDuration = 0.45f;
    [SerializeField] private float singleFlightArcHeight = 70f;

    private readonly Stack<Image> pooledIcons = new();
    private Canvas rootCanvas;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }

        Instance = this;
        ResolveReferences();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool TryPlayBurst(RectTransform source, UIRewardFlyTargetType targetType, Sprite sprite, int iconCount = -1)
    {
        ResolveReferences();

        RectTransform target = ResolveTarget(targetType, null);
        if (effectCanvasRoot == null || target == null || sprite == null)
            return false;

        int count = iconCount > 0 ? iconCount : Mathf.Max(1, defaultBurstIconCount);
        Vector2 startPosition = GetLocalCenter(source != null ? source : defaultSpawnRoot != null ? defaultSpawnRoot : effectCanvasRoot);
        Vector2 targetPosition = GetLocalCenter(target);

        for (int i = 0; i < count; i++)
        {
            Image icon = GetOrCreateIcon();
            if (icon == null)
                continue;

            RectTransform iconRect = icon.rectTransform;
            icon.sprite = sprite;
            iconRect.sizeDelta = burstIconSize;
            iconRect.anchoredPosition = startPosition;
            iconRect.localScale = Vector3.one * 0.7f;
            icon.color = Color.white;
            icon.gameObject.SetActive(true);

            StartCoroutine(AnimateBurstIcon(icon, startPosition, targetPosition, i * Mathf.Max(0f, iconStagger)));
        }

        return true;
    }

    public bool TryPlayBurstDefault(RectTransform source, UIRewardFlyTargetType targetType, int iconCount = -1)
    {
        return TryPlayBurst(source, targetType, ResolveDefaultSprite(targetType), iconCount);
    }

    public bool TryPlayBurstDefaultFromCanvasCenter(UIRewardFlyTargetType targetType, int iconCount = -1)
    {
        ResolveReferences();

        Sprite sprite = ResolveDefaultSprite(targetType);
        RectTransform target = ResolveTarget(targetType, null);
        if (effectCanvasRoot == null || target == null || sprite == null)
            return false;

        int count = iconCount > 0 ? iconCount : Mathf.Max(1, defaultBurstIconCount);
        Vector2 startPosition = GetEffectCanvasCenterLocalPoint();
        Vector2 targetPosition = GetLocalCenter(target);

        for (int i = 0; i < count; i++)
        {
            Image icon = GetOrCreateIcon();
            if (icon == null)
                continue;

            RectTransform iconRect = icon.rectTransform;
            icon.sprite = sprite;
            iconRect.sizeDelta = burstIconSize;
            iconRect.anchoredPosition = startPosition;
            iconRect.localScale = Vector3.one * 0.7f;
            icon.color = Color.white;
            icon.gameObject.SetActive(true);

            StartCoroutine(AnimateBurstIcon(icon, startPosition, targetPosition, i * Mathf.Max(0f, iconStagger)));
        }

        return true;
    }

    public bool TryPlaySingle(RectTransform source, UIRewardFlyTargetType targetType, Sprite sprite)
    {
        return TryPlaySingle(source, targetType, sprite, null);
    }

    public bool TryPlaySingleDefault(RectTransform source, UIRewardFlyTargetType targetType)
    {
        return TryPlaySingle(source, targetType, ResolveDefaultSprite(targetType), null);
    }

    public bool TryPlaySingle(RectTransform source, UIRewardFlyTargetType targetType, Sprite sprite, RectTransform customTarget)
    {
        ResolveReferences();

        RectTransform target = ResolveTarget(targetType, customTarget);
        if (effectCanvasRoot == null || target == null || sprite == null)
            return false;

        Vector2 startPosition = GetLocalCenter(source != null ? source : defaultSpawnRoot != null ? defaultSpawnRoot : effectCanvasRoot);
        Vector2 targetPosition = GetLocalCenter(target);

        Image icon = GetOrCreateIcon();
        if (icon == null)
            return false;

        RectTransform iconRect = icon.rectTransform;
        icon.sprite = sprite;
        iconRect.sizeDelta = singleIconSize;
        iconRect.anchoredPosition = startPosition;
        iconRect.localScale = Vector3.one;
        icon.color = Color.white;
        icon.gameObject.SetActive(true);

        StartCoroutine(AnimateSingleIcon(icon, startPosition, targetPosition));
        return true;
    }

    private Sprite ResolveDefaultSprite(UIRewardFlyTargetType targetType)
    {
        return targetType switch
        {
            UIRewardFlyTargetType.Money => defaultMoneySprite,
            UIRewardFlyTargetType.Gems => defaultGemsSprite,
            UIRewardFlyTargetType.Accessories => defaultAccessoriesSprite,
            UIRewardFlyTargetType.Pets => defaultPetsSprite,
            _ => null
        };
    }

    private RectTransform ResolveTarget(UIRewardFlyTargetType targetType, RectTransform customTarget)
    {
        if (targetType == UIRewardFlyTargetType.Custom)
            return customTarget;

        return targetType switch
        {
            UIRewardFlyTargetType.Money => moneyTarget,
            UIRewardFlyTargetType.Gems => gemsTarget,
            UIRewardFlyTargetType.Accessories => accessoriesTarget,
            UIRewardFlyTargetType.Pets => petsTarget,
            _ => null
        };
    }

    private void ResolveReferences()
    {
        if (effectCanvasRoot == null)
            effectCanvasRoot = FindRootCanvasRectTransform();

        if (rootCanvas == null && effectCanvasRoot != null)
            rootCanvas = effectCanvasRoot.GetComponentInParent<Canvas>();
    }

    private RectTransform FindRootCanvasRectTransform()
    {
        Canvas[] canvases = GetComponentsInParent<Canvas>(true);
        if (canvases != null && canvases.Length > 0)
        {
            Canvas canvas = canvases[canvases.Length - 1];
            if (canvas != null)
                return canvas.transform as RectTransform;
        }

        Canvas anyCanvas = FindObjectOfType<Canvas>();
        return anyCanvas != null ? anyCanvas.transform as RectTransform : null;
    }

    private Image GetOrCreateIcon()
    {
        while (pooledIcons.Count > 0)
        {
            Image pooled = pooledIcons.Pop();
            if (pooled == null)
                continue;

            pooled.transform.SetParent(effectCanvasRoot, false);
            return pooled;
        }

        if (effectCanvasRoot == null)
            return null;

        GameObject iconObject = new GameObject("UIRewardFlyIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.SetParent(effectCanvasRoot, false);
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);

        Image iconImage = iconObject.GetComponent<Image>();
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

        Vector2 spreadPosition = startPosition + Random.insideUnitCircle * Mathf.Max(0f, spawnRadius);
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

        ReleaseIcon(icon);
    }

    private IEnumerator AnimateSingleIcon(Image icon, Vector2 startPosition, Vector2 targetPosition)
    {
        if (icon == null)
            yield break;

        RectTransform iconRect = icon.rectTransform;
        float safeDuration = Mathf.Max(0.01f, singleFlyDuration);
        Vector2 controlPoint = (startPosition + targetPosition) * 0.5f + Vector2.up * singleFlightArcHeight;

        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            iconRect.anchoredPosition = EvaluateQuadraticBezier(startPosition, controlPoint, targetPosition, eased);
            iconRect.localScale = Vector3.one * Mathf.LerpUnclamped(1f, 0.35f, eased);

            Color color = icon.color;
            color.a = Mathf.LerpUnclamped(1f, 0.6f, eased);
            icon.color = color;
            yield return null;
        }

        ReleaseIcon(icon);
    }

    private void ReleaseIcon(Image icon)
    {
        if (icon == null)
            return;

        icon.gameObject.SetActive(false);
        icon.transform.SetParent(transform, false);
        pooledIcons.Push(icon);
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

    private Vector2 GetEffectCanvasCenterLocalPoint()
    {
        if (effectCanvasRoot == null)
            return Vector2.zero;

        Rect rect = effectCanvasRoot.rect;
        return new Vector2(
            rect.width * (0.5f - effectCanvasRoot.pivot.x),
            rect.height * (0.5f - effectCanvasRoot.pivot.y));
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
}
