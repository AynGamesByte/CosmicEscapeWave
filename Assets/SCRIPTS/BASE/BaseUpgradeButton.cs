using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BaseUpgradeButton : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private BaseUpgrade baseUpgrade;
    [SerializeField] private BaseOwnership baseOwnership;
    [SerializeField] private Button button;

    [Header("Ownership")]
    [SerializeField] private bool playerBaseOnly = true;
    [Tooltip("Root of the visible world UI. If empty, only this object is toggled.")]
    [SerializeField] private GameObject visibilityRoot;

    [Header("Economy")]
    [SerializeField] private string currencyId = "money";

    [Header("Cost")]
    [SerializeField] private double baseCost = 250;
    [SerializeField] private double costGrowth = 1.6;

    [Header("UI")]
    [SerializeField] private TMP_Text costText;

    private EconomyService _economy;

    private void Awake()
    {
        ResolveLinks();
        RefreshOwnershipVisibility();
        RefreshUI();
    }

    private void OnEnable()
    {
        ResolveLinks();
        if (baseOwnership != null)
            baseOwnership.PlayerBaseStateChanged += ApplyOwnershipVisibility;

        RefreshOwnershipVisibility();

        if (baseUpgrade != null)
            baseUpgrade.OnChanged += RefreshUI;

        TryBindEconomy();

        if (button != null)
            button.onClick.AddListener(TryUpgrade);

        RefreshUI();
    }

    private void OnDisable()
    {
        if (baseOwnership != null)
            baseOwnership.PlayerBaseStateChanged -= ApplyOwnershipVisibility;

        if (baseUpgrade != null)
            baseUpgrade.OnChanged -= RefreshUI;

        UnbindEconomy();

        if (button != null)
            button.onClick.RemoveListener(TryUpgrade);
    }

    private void Start()
    {
        // Ensures binding after all scene Awakes (EconomyBootstrap may initialize later than this component).
        ResolveLinks();
        RefreshOwnershipVisibility();
        TryBindEconomy();
        RefreshUI();
    }

    public void ApplyOwnershipVisibility(bool isPlayerBase)
    {
        if (!playerBaseOnly)
            return;

        SetVisibility(isPlayerBase);
        RefreshUI();
    }

    private void TryUpgrade()
    {
        if (baseUpgrade == null) return;
        if (!CanUseOnCurrentBase()) return;

        if (baseUpgrade.IsMaxed)
        {
            UiGameFeedback.ShowMaxLevel();
            return;
        }

        long cost = GetCostForNextLevel();
        if (cost > 0)
        {
            if (EconomyBootstrap.I == null)
                return;
            if (!EconomyBootstrap.I.TrySpend(currencyId, cost, "Base Upgrade"))
            {
                UiGameFeedback.ShowInsufficientCurrency(currencyId);
                return;
            }
        }

        baseUpgrade.Upgrade();
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (costText)
        {
            if (baseUpgrade != null && baseUpgrade.IsMaxed)
                costText.text = "MAX";
            else
                costText.text = NumberFormatter.FormatCurrency(GetCostForNextLevel());
        }

        if (button != null)
            button.interactable = baseUpgrade != null && CanUseOnCurrentBase();
    }

    private void OnBalanceChanged(BalanceChanged _)
    {
        RefreshUI();
    }

    private void TryBindEconomy()
    {
        var economy = EconomyBootstrap.I;
        if (economy == null) return;
        if (_economy == economy) return;

        UnbindEconomy();
        _economy = economy;
        _economy.OnBalanceChanged += OnBalanceChanged;
    }

    private void UnbindEconomy()
    {
        if (_economy == null) return;
        _economy.OnBalanceChanged -= OnBalanceChanged;
        _economy = null;
    }

    private bool CanAfford()
    {
        long cost = GetCostForNextLevel();
        if (cost <= 0) return true;
        if (EconomyBootstrap.I == null) return false;
        return EconomyBootstrap.I.CanAfford(currencyId, cost);
    }

    private void ResolveLinks()
    {
        if (baseUpgrade == null) baseUpgrade = GetComponentInParent<BaseUpgrade>();
        if (baseOwnership == null) baseOwnership = GetComponentInParent<BaseOwnership>(true);
        if (baseOwnership == null && baseUpgrade != null)
            baseOwnership = baseUpgrade.GetComponentInParent<BaseOwnership>(true);
        if (button == null) button = GetComponent<Button>();
    }

    private bool CanUseOnCurrentBase()
    {
        if (!playerBaseOnly)
            return true;

        ResolveLinks();
        return baseOwnership != null && baseOwnership.IsPlayerBase;
    }

    private void RefreshOwnershipVisibility()
    {
        if (!playerBaseOnly)
            return;

        SetVisibility(CanUseOnCurrentBase());
    }

    private void SetVisibility(bool visible)
    {
        GameObject root = visibilityRoot != null ? visibilityRoot : gameObject;
        if (root != null && root.activeSelf != visible)
            root.SetActive(visible);
    }

    private long GetCostForNextLevel()
    {
        int level = baseUpgrade != null ? baseUpgrade.CurrentLevel : 0;
        double cost = baseCost * System.Math.Pow(costGrowth, level);
        if (cost <= 0) return 0;
        return (long)System.Math.Ceiling(cost);
    }
}
