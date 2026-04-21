using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class VipWindow : MonoBehaviour
{
    [Header("Window")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;

    [Header("Actions")]
    [SerializeField] private Button vip2MinButton;
    [SerializeField] private Button vipForeverButton;

    [Header("Links")]
    [SerializeField] private PlayerEntitlements entitlements;

    [Header("Status UI")]
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private string noVipText = "V.I.P status is not active";
    [SerializeField] private string noVipTextKey = "vip.status.inactive";
    [SerializeField] private string vipForeverText = "V.I.P status is active!";
    [SerializeField] private string vipForeverTextKey = "vip.status.active";
    [SerializeField] private string vipTimedTextPrefix = "V.I.P time left: ";
    [SerializeField] private string vipTimedTextPrefixKey = "vip.status.time_left";
    [SerializeField] private bool disableBuyButtonsForPermanentVip = true;

    [Header("Localized Static UI")]
    [SerializeField] private TMP_Text diamondsBenefitText;
    [SerializeField] private string diamondsBenefitTextKey = "vip.window.benefit.diamonds_50";
    [SerializeField] private string diamondsBenefitTextFallback = "50 Diamonds";
    [SerializeField] private TMP_Text vip2MinButtonText;
    [SerializeField] private string vip2MinButtonTextKey = "vip.window.button.timed_2min";
    [SerializeField] private string vip2MinButtonTextFallback = "V.I.P 2 Min";

    private Coroutine _statusTicker;

    private void Awake()
    {
        if (panel == null)
            panel = gameObject;

        if (entitlements == null)
            entitlements = FindObjectOfType<PlayerEntitlements>();

        DisableAutoLocalizationForForeverButton();
        ResolveStaticTextReferences();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        if (entitlements != null)
            entitlements.VipChanged += OnVipChanged;

        RefreshUi();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;

        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);

        if (entitlements != null)
            entitlements.VipChanged -= OnVipChanged;

        StopStatusTicker();
    }

    public void Open()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(panel) && panel != null)
            panel.SetActive(true);

        RefreshUi();
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);

        StopStatusTicker();
    }

    public void BuyVip2Min()
    {
        if (entitlements == null)
            return;

        entitlements.GrantVipForTwoMinutes();
        RefreshUi();
    }

    public void BuyVipForever()
    {
        if (entitlements == null)
            return;

        entitlements.GrantVipForever();
        RefreshUi();
    }

    private void OnVipChanged(bool _)
    {
        RefreshUi();
    }

    private void RefreshUi()
    {
        ApplyStaticLocalizedTexts();
        RefreshButtons();
        RefreshStatusText();
        UpdateStatusTickerState();
    }

    private void RefreshButtons()
    {
        bool permanentVip = entitlements != null && entitlements.IsVipPermanent;

        if (vip2MinButton != null)
        {
            vip2MinButton.gameObject.SetActive(!permanentVip);

            vip2MinButton.interactable = !permanentVip;
        }

        if (vipForeverButton != null)
        {
            vipForeverButton.gameObject.SetActive(!permanentVip);

            vipForeverButton.interactable = !permanentVip;
        }
    }

    private void RefreshStatusText()
    {
        if (statusText == null)
            return;

        bool permanentVip = entitlements != null && entitlements.IsVipPermanent;
        statusText.gameObject.SetActive(permanentVip);

        if (!permanentVip)
        {
            return;
        }

        statusText.text = GameLocalization.Tr(vipForeverTextKey, vipForeverText);
    }

    private bool ShouldTickStatus()
    {
        return false;
    }

    private void UpdateStatusTickerState()
    {
        if (ShouldTickStatus())
        {
            if (_statusTicker == null)
                _statusTicker = StartCoroutine(StatusTickerRoutine());
            return;
        }

        StopStatusTicker();
    }

    private IEnumerator StatusTickerRoutine()
    {
        while (ShouldTickStatus())
        {
            RefreshStatusText();
            yield return new WaitForSecondsRealtime(0.2f);
        }

        _statusTicker = null;
        RefreshStatusText();
    }

    private void StopStatusTicker()
    {
        if (_statusTicker == null)
            return;

        StopCoroutine(_statusTicker);
        _statusTicker = null;
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyStaticLocalizedTexts();
        RefreshStatusText();
    }

    private void ResolveStaticTextReferences()
    {
        Transform root = panel != null ? panel.transform : transform;

        if (diamondsBenefitText == null)
            diamondsBenefitText = FindNamedChildText(root, "DiamondsText");

        if (vip2MinButtonText == null && vip2MinButton != null)
            vip2MinButtonText = FindNamedChildText(vip2MinButton.transform, "Text (TMP)");
    }

    private void ApplyStaticLocalizedTexts()
    {
        ResolveStaticTextReferences();
        ApplyLocalizedText(diamondsBenefitText, diamondsBenefitTextKey, diamondsBenefitTextFallback);
        ApplyLocalizedText(vip2MinButtonText, vip2MinButtonTextKey, vip2MinButtonTextFallback);
    }

    private void DisableAutoLocalizationForForeverButton()
    {
        if (vipForeverButton == null)
            return;

        LocalizedText[] localizedTexts = vipForeverButton.GetComponentsInChildren<LocalizedText>(true);
        for (int i = 0; i < localizedTexts.Length; i++)
        {
            if (localizedTexts[i] != null)
                localizedTexts[i].enabled = false;
        }
    }

    private static TMP_Text FindNamedChildText(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text != null && string.Equals(text.gameObject.name, childName, System.StringComparison.Ordinal))
                return text;
        }

        return null;
    }

    private static void ApplyLocalizedText(TMP_Text target, string key, string fallback)
    {
        if (target == null)
            return;

        GameLocalization.ApplyCurrentFont(target);
        target.text = GameLocalization.Tr(key, fallback);
    }
}
