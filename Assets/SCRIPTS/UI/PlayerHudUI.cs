using TMPro;
using UnityEngine;

public class PlayerHudUI : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text gemsText;
    [SerializeField] private TMP_Text speedLevelText;

    [Header("Economy")]
    [SerializeField] private string moneyId = EconomyCurrencyIds.Money;
    [SerializeField] private string gemsId = EconomyCurrencyIds.Gems;

    [Header("Links")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private PetInventory petInventory;

    private bool _subscribedEconomy;

    private void Awake()
    {
        if (playerStats == null) playerStats = FindObjectOfType<PlayerStats>();
        if (petInventory == null) petInventory = PetInventory.Instance != null ? PetInventory.Instance : FindObjectOfType<PetInventory>();
    }

    private void OnEnable()
    {
        EconomyBootstrap.OnInitialized += OnEconomyInitialized;
        TrySubscribeEconomy();

        if (playerStats != null)
            playerStats.OnChanged += OnPlayerStatsChanged;

        if (petInventory != null)
            petInventory.Changed += OnPetInventoryChanged;

        RefreshAll();
    }

    private void OnDisable()
    {
        EconomyBootstrap.OnInitialized -= OnEconomyInitialized;

        if (_subscribedEconomy && EconomyBootstrap.I != null)
            EconomyBootstrap.I.OnBalanceChanged -= OnBalanceChanged;
        _subscribedEconomy = false;

        if (playerStats != null)
            playerStats.OnChanged -= OnPlayerStatsChanged;

        if (petInventory != null)
            petInventory.Changed -= OnPetInventoryChanged;
    }

    private void TrySubscribeEconomy()
    {
        if (_subscribedEconomy) return;
        if (EconomyBootstrap.I == null) return;

        EconomyBootstrap.I.OnBalanceChanged += OnBalanceChanged;
        _subscribedEconomy = true;
        RefreshMoney();
    }

    private void OnEconomyInitialized(EconomyService _)
    {
        TrySubscribeEconomy();
    }

    private void OnBalanceChanged(BalanceChanged change)
    {
        if (change.Id == moneyId)
        {
            RefreshMoney();
            return;
        }

        if (change.Id == gemsId)
            RefreshGems();
    }

    private void OnPlayerStatsChanged()
    {
        RefreshSpeedLevel();
    }

    private void OnPetInventoryChanged()
    {
        RefreshSpeedLevel();
    }

    private void RefreshAll()
    {
        RefreshMoney();
        RefreshGems();
        RefreshSpeedLevel();
    }

    private void RefreshMoney()
    {
        if (moneyText == null) return;
        long amount = EconomyBootstrap.I != null ? EconomyBootstrap.I.Get(moneyId) : 0;
        moneyText.text = NumberFormatter.FormatCurrency(amount);
    }

    private void RefreshGems()
    {
        if (gemsText == null) return;
        long amount = EconomyBootstrap.I != null ? EconomyBootstrap.I.Get(gemsId) : 0;
        gemsText.text = NumberFormatter.FormatAmount(amount);
    }

    private void RefreshSpeedLevel()
    {
        if (speedLevelText == null) return;

        float upgradeSpeedBonus = playerStats != null ? Mathf.Max(0f, playerStats.SpeedBonus) : 0f;
        float petSpeedBonus = Mathf.Max(0f, PetInventory.CurrentSpeedBonus);
        float displayedSpeedBonus = upgradeSpeedBonus + petSpeedBonus;

        speedLevelText.text = displayedSpeedBonus.ToString(displayedSpeedBonus % 1f == 0f ? "0" : "0.#");
    }
}
