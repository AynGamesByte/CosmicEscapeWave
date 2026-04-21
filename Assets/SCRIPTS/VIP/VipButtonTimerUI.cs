using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class VipButtonTimerUI : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private PlayerEntitlements entitlements;
    [SerializeField] private TMP_Text timerText;

    [Header("Behavior")]
    [SerializeField, Min(0.05f)] private float refreshInterval = 0.2f;
    [SerializeField] private bool hideWhenNoTimedVip = true;
    [SerializeField] private bool clearTextWhenHidden = true;

    private Coroutine _refreshRoutine;

    private void Awake()
    {
        if (entitlements == null)
            entitlements = PlayerEntitlements.Instance != null
                ? PlayerEntitlements.Instance
                : FindObjectOfType<PlayerEntitlements>();

        if (timerText == null)
            timerText = FindTimerTextFallback();

        UiTextUtility.DisableLocalizedOverride(timerText);
        ApplyFonts();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (entitlements == null)
            entitlements = PlayerEntitlements.Instance != null
                ? PlayerEntitlements.Instance
                : FindObjectOfType<PlayerEntitlements>();

        if (timerText == null)
            timerText = FindTimerTextFallback();

        if (entitlements != null)
            entitlements.VipChanged += OnVipChanged;

        if (_refreshRoutine == null)
            _refreshRoutine = StartCoroutine(RefreshLoop());

        Refresh(true);
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (entitlements != null)
            entitlements.VipChanged -= OnVipChanged;

        if (_refreshRoutine != null)
        {
            StopCoroutine(_refreshRoutine);
            _refreshRoutine = null;
        }
    }

    private System.Collections.IEnumerator RefreshLoop()
    {
        WaitForSecondsRealtime wait = new WaitForSecondsRealtime(Mathf.Max(0.05f, refreshInterval));
        while (true)
        {
            Refresh(false);
            yield return wait;
        }
    }

    private void Refresh(bool force)
    {
        if (timerText == null)
            return;

        bool hasTimedVip = entitlements != null && entitlements.IsVip && !entitlements.IsVipPermanent;
        if (!hasTimedVip)
        {
            if (hideWhenNoTimedVip && timerText.gameObject.activeSelf)
                timerText.gameObject.SetActive(false);

            if (clearTextWhenHidden && !timerText.gameObject.activeSelf)
                timerText.text = string.Empty;

            return;
        }

        long remainingSeconds = entitlements != null ? entitlements.GetRemainingVipSeconds() : 0;
        if (remainingSeconds <= 0)
        {
            if (hideWhenNoTimedVip && timerText.gameObject.activeSelf)
                timerText.gameObject.SetActive(false);

            if (clearTextWhenHidden && !timerText.gameObject.activeSelf)
                timerText.text = string.Empty;

            return;
        }

        if (!timerText.gameObject.activeSelf)
            timerText.gameObject.SetActive(true);

        string formatted = UiTimeFormatUtility.FormatCountdown(remainingSeconds);
        if (force || !string.Equals(timerText.text, formatted, System.StringComparison.Ordinal))
            timerText.text = formatted;
    }

    private void OnVipChanged(bool _)
    {
        Refresh(true);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
    }

    private void ApplyFonts()
    {
        UiTextUtility.ApplyCurrentFonts(timerText);
    }

    private TMP_Text FindTimerTextFallback()
    {
        TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text current = texts[i];
            if (current == null)
                continue;

            if (current.transform == transform)
                continue;

            string lowerName = current.name.ToLowerInvariant();
            if (lowerName.Contains("timer"))
                return current;
        }

        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text current = texts[i];
            if (current == null || current.transform == transform)
                continue;
            return current;
        }

        return null;
    }

}
