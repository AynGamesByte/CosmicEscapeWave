using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class JetpackPurchaseButton : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private PlayerJetpackController jetpack;
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text priceText;

    [Header("Price")]
    [SerializeField] private string currencyId = EconomyCurrencyIds.Money;
    [SerializeField, Min(0)] private long price = 1000000L;
    [SerializeField] private string unlockedText = "OWNED";

    private EconomyService _economy;

    private void OnEnable()
    {
        ResolveLinks();
        TryBindEconomy();

        if (button != null)
            button.onClick.AddListener(TryPurchase);

        Refresh();
    }

    private void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(TryPurchase);

        UnbindEconomy();
    }

    private void Start()
    {
        ResolveLinks();
        TryBindEconomy();
        Refresh();
    }

    public void TryPurchase()
    {
        ResolveLinks();

        if (jetpack == null || jetpack.IsUnlocked)
        {
            Refresh();
            return;
        }

        if (price > 0)
        {
            EconomyService economy = EconomyBootstrap.I;
            if (economy == null)
                return;

            if (!economy.TrySpend(currencyId, price, "Jetpack Purchase"))
            {
                UiGameFeedback.ShowInsufficientCurrency(currencyId);
                return;
            }
        }

        jetpack.UnlockJetpack();
        Refresh();
    }

    private void Refresh()
    {
        bool unlocked = jetpack != null && jetpack.IsUnlocked;

        if (priceText != null)
            priceText.text = unlocked ? unlockedText : NumberFormatter.FormatCurrency(price);

        if (button != null)
            button.interactable = jetpack != null && !unlocked;
    }

    private void OnBalanceChanged(BalanceChanged _)
    {
        Refresh();
    }

    private void TryBindEconomy()
    {
        EconomyService economy = EconomyBootstrap.I;
        if (economy == null || _economy == economy)
            return;

        UnbindEconomy();
        _economy = economy;
        _economy.OnBalanceChanged += OnBalanceChanged;
    }

    private void UnbindEconomy()
    {
        if (_economy == null)
            return;

        _economy.OnBalanceChanged -= OnBalanceChanged;
        _economy = null;
    }

    private void ResolveLinks()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (jetpack == null)
            jetpack = FindObjectOfType<PlayerJetpackController>();
    }
}
