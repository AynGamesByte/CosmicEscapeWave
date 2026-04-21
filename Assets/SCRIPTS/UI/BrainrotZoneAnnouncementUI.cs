using System.Collections;
using TMPro;
using UnityEngine;

public sealed class BrainrotZoneAnnouncementUI : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private TMP_Text targetText;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private BrainrotRarityColorPalette rarityColors;

    [Header("Text")]
    [SerializeField] private string zoneFormatKey = "brainrot.zone.format";
    [SerializeField] private string zoneFormatFallback = "{0} Zone";

    [Header("Timing")]
    [SerializeField] private float fadeDuration = 0.2f;
    [SerializeField] private bool useUnscaledTime = true;
    [SerializeField] private bool hideOnStart = true;

    private Coroutine _fadeRoutine;
    private BrainrotRarity _currentRarity;
    private bool _hasCurrentRarity;
    private Object _currentOwner;

    public static BrainrotZoneAnnouncementUI Instance { get; private set; }

    private void Awake()
    {
        if (targetText == null)
            targetText = GetComponent<TMP_Text>();

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (Instance == null || Instance == this)
            Instance = this;

        GameLocalization.ApplyCurrentFont(targetText);

        if (hideOnStart)
            SetAlphaImmediate(0f);
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (Instance == this)
            Instance = null;
    }

    public void ShowZone(BrainrotRarity rarity, Object owner = null)
    {
        _currentRarity = rarity;
        _hasCurrentRarity = true;
        _currentOwner = owner;
        RefreshText();

        StartFade(1f);
    }

    public void HideZone(Object owner = null)
    {
        if (owner != null && _currentOwner != null && owner != _currentOwner)
            return;

        if (owner == null || owner == _currentOwner)
            _currentOwner = null;

        StartFade(0f);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        if (_hasCurrentRarity)
            RefreshText();
    }

    private void RefreshText()
    {
        if (targetText == null)
            return;

        string rarityLabel = GameLocalization.Rarity(_currentRarity);
        string format = GameLocalization.Tr(zoneFormatKey, zoneFormatFallback);
        string fallback = string.Format(format, rarityLabel);
        string zoneKey = "brainrot.zone." + _currentRarity.ToString().ToLowerInvariant();
        targetText.text = GameLocalization.Tr(zoneKey, fallback);
        targetText.color = rarityColors != null
            ? rarityColors.GetColor(_currentRarity)
            : Color.white;
        GameLocalization.ApplyCurrentFont(targetText);
    }

    private void StartFade(float targetAlpha)
    {
        if (_fadeRoutine != null)
            StopCoroutine(_fadeRoutine);

        _fadeRoutine = StartCoroutine(FadeTo(targetAlpha, fadeDuration));
    }

    private IEnumerator FadeTo(float targetAlpha, float duration)
    {
        if (canvasGroup == null)
        {
            SetAlphaImmediate(targetAlpha);
            _fadeRoutine = null;
            yield break;
        }

        float time = 0f;
        float startAlpha = canvasGroup.alpha;
        float safeDuration = Mathf.Max(0.0001f, duration);

        while (time < safeDuration)
        {
            time += DeltaTime;
            float t = Mathf.Clamp01(time / safeDuration);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        _fadeRoutine = null;
    }

    private void SetAlphaImmediate(float value)
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = value;
            return;
        }

        if (targetText != null)
        {
            Color color = targetText.color;
            color.a = value;
            targetText.color = color;
        }
    }

    private float DeltaTime => useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
}
