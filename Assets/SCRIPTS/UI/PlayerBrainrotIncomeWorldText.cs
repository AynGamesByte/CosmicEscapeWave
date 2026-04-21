using TMPro;
using UnityEngine;

public class PlayerBrainrotIncomeWorldText : MonoBehaviour, IWorldUiLateUpdatable, IWorldUiTimedUpdatable
{
    [Header("Links")]
    [SerializeField] private TMP_Text incomeText;
    [SerializeField] private Transform followTarget;
    [SerializeField] private BrainrotCarrier carrier;

    [Header("Position")]
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2.4f, 0f);
    [SerializeField] private bool followInLateUpdate = true;

    [Header("Display")]
    [SerializeField] private bool showOnlyInHub = true;
    [SerializeField, Min(0.05f)] private float refreshInterval = 0.25f;
    [SerializeField] private string perSecondSuffixKey = "unit.per_second_short";

    private string _perSecondSuffix = "/s";
    private bool _isVisible = true;
    private string _lastIncomeText = string.Empty;

    public float WorldUiRefreshInterval => refreshInterval;

    private void Awake()
    {
        if (incomeText == null)
            incomeText = GetComponent<TMP_Text>();

        UiTextUtility.DisableLocalizedOverride(incomeText);

        if (followTarget == null)
            followTarget = transform.parent;

        if (carrier == null)
            carrier = GetComponentInParent<BrainrotCarrier>();
        if (carrier == null)
            carrier = FindObjectOfType<BrainrotCarrier>();

        ApplyFonts();
        RefreshLocalizedFragments();
        UpdateVisibilityState(forceRefreshTextWhenVisible: false);
        if (_isVisible)
            RefreshText();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        WorldUiUpdateSystem.RegisterLate(this);
        WorldUiUpdateSystem.RegisterTimed(this);
        ApplyFonts();
        RefreshLocalizedFragments();
        UpdateVisibilityState(forceRefreshTextWhenVisible: false);
        if (_isVisible)
            RefreshText();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
        WorldUiUpdateSystem.UnregisterLate(this);
        WorldUiUpdateSystem.UnregisterTimed(this);
    }

    public void WorldUiTimedUpdate()
    {
        UpdateVisibilityState(forceRefreshTextWhenVisible: true);
        if (!_isVisible)
            return;
        RefreshText();
    }

    public void WorldUiLateUpdate(Camera _)
    {
        if (!followInLateUpdate || followTarget == null)
            return;

        transform.position = followTarget.position + worldOffset;
    }

    private void RefreshText()
    {
        if (incomeText == null)
            return;

        double totalIncomePerSecond = CalculateTotalIncomePerSecond();
        string incomeValue = NumberFormatter.FormatCurrency(totalIncomePerSecond) + _perSecondSuffix;
        if (string.Equals(_lastIncomeText, incomeValue, System.StringComparison.Ordinal))
            return;

        _lastIncomeText = incomeValue;
        incomeText.text = incomeValue;
    }

    private static double CalculateTotalIncomePerSecond()
    {
        var slots = BrainrotSlotRegistry.All;
        double total = 0d;

        for (int i = 0; i < slots.Count; i++)
        {
            BrainrotSlot slot = slots[i];
            if (slot == null || !slot.isActiveAndEnabled || !slot.IsPlayerOwned)
                continue;

            total += slot.GetIncomePerSecond();
        }

        return total > 0d ? total : 0d;
    }

    private void RefreshLocalizedFragments()
    {
        _perSecondSuffix = GameLocalization.Tr(perSecondSuffixKey, "/s");
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        RefreshLocalizedFragments();
        _lastIncomeText = string.Empty;
        if (_isVisible)
            RefreshText();
    }

    private void ApplyFonts()
    {
        UiTextUtility.ApplyCurrentFonts(incomeText);
    }

    private void UpdateVisibilityState(bool forceRefreshTextWhenVisible)
    {
        bool shouldBeVisible = ShouldBeVisible();
        SetTextVisible(shouldBeVisible);

        if (_isVisible == shouldBeVisible)
            return;

        _isVisible = shouldBeVisible;

        if (_isVisible && forceRefreshTextWhenVisible)
        {
            _lastIncomeText = string.Empty;
            RefreshText();
        }
    }

    private bool ShouldBeVisible()
    {
        if (!showOnlyInHub)
            return true;
        if (carrier == null)
            return true;

        return carrier.InHub;
    }

    private void SetTextVisible(bool visible)
    {
        if (incomeText != null)
            incomeText.enabled = visible;
    }

}
