using TMPro;
using UnityEngine;

public class BrainrotWorldUI : MonoBehaviour, IWorldUiTimedUpdatable
{
    [Header("UI")]
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text rarityText;
    [SerializeField] private TMP_Text incomeText;
    [SerializeField] private TMP_Text ttlText;
    [SerializeField] private BrainrotRarityColorPalette rarityColors;

    [Header("Update")]
    [SerializeField] private float ttlUpdateInterval = 0.25f;
    [SerializeField] private string perSecondSuffixKey = "unit.per_second_short";
    [SerializeField] private string secondSuffixKey = "unit.second_short";

    private BrainrotDatabase _db;
    private BrainrotSpawnTag _tag;
    private BrainrotAutoDespawn _despawn;

    private int _lastShownTtlSeconds = int.MinValue;
    private string _perSecondSuffix = "/s";
    private string _secondSuffix = "s";

    public float WorldUiRefreshInterval => ttlUpdateInterval;

    private void Awake()
    {
        DisableLocalizedOverride(nameText);
        DisableLocalizedOverride(rarityText);
        DisableLocalizedOverride(incomeText);
        DisableLocalizedOverride(ttlText);
        ApplyFonts();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        WorldUiUpdateSystem.RegisterTimed(this);
        ApplyFonts();
        RefreshLocalizedFragments();
        RefreshStatic();
        RefreshTtl();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
        WorldUiUpdateSystem.UnregisterTimed(this);
    }

    public void WorldUiTimedUpdate()
    {
        RefreshTtl();
    }

    public void Init(BrainrotDatabase db)
    {
        _db = db;

        // ВАЖНО: искать после того как UI уже parent'нут под brainrot
        _tag = GetComponentInParent<BrainrotSpawnTag>(true);
        _despawn = GetComponentInParent<BrainrotAutoDespawn>(true);

        RefreshStatic();
        RefreshTtl();
    }

    private void RefreshStatic()
    {
        if (_db == null || _tag == null) return;

        _db.Warmup();
        var def = _db.GetBrainrot(_tag.DefinitionId);
        if (!def) return;
        BrainrotModDefinition mod = _db.GetMod(_tag.ModId);

        if (nameText) nameText.text = GameLocalization.BrainrotName(def);
        if (rarityText)
        {
            rarityText.text = GameLocalization.Rarity(def.rarity);
            if (rarityColors != null)
                rarityText.color = rarityColors.GetColor(def.rarity);
        }
        if (incomeText)
        {
            double income = BrainrotModRuntime.ApplyIncomeMultiplier(def.GetIncomePerSec(1), mod);
            incomeText.text = NumberFormatter.FormatCurrency(income) + _perSecondSuffix;
        }
    }

    private void RefreshTtl()
    {
        if (ttlText == null || _despawn == null) return;

        int seconds = Mathf.CeilToInt(_despawn.RemainingSeconds);
        if (seconds == _lastShownTtlSeconds)
            return;

        _lastShownTtlSeconds = seconds;
        ttlText.text = $"{seconds}{_secondSuffix}";
    }

    private void RefreshLocalizedFragments()
    {
        _perSecondSuffix = GameLocalization.Tr(perSecondSuffixKey, "/s");
        _secondSuffix = GameLocalization.Tr(secondSuffixKey, "s");
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        _lastShownTtlSeconds = int.MinValue;
        RefreshLocalizedFragments();
        RefreshStatic();
        RefreshTtl();
    }

    private void ApplyFonts()
    {
        GameLocalization.ApplyCurrentFont(nameText);
        GameLocalization.ApplyCurrentFont(rarityText);
        GameLocalization.ApplyCurrentFont(incomeText);
        GameLocalization.ApplyCurrentFont(ttlText);
    }

    private static void DisableLocalizedOverride(TMP_Text text)
    {
        if (text == null)
            return;

        LocalizedText localized = text.GetComponent<LocalizedText>();
        if (localized != null && localized.enabled)
            localized.enabled = false;
    }
}
