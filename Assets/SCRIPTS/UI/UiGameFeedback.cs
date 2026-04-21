public static class UiGameFeedback
{
    public static void ShowInsufficientCurrency(string currencyId)
    {
        string normalized = Normalize(currencyId);
        switch (normalized)
        {
            case EconomyCurrencyIds.Money:
                UiToastStack.ShowLocalized("ui.toast.not_enough_money", "Not enough money");
                return;
            case EconomyCurrencyIds.Gems:
                UiToastStack.ShowLocalized("ui.toast.not_enough_gems", "Not enough gems");
                return;
            default:
                UiToastStack.ShowLocalized("ui.toast.not_enough_resource", "Not enough resources");
                return;
        }
    }

    public static void ShowInsufficientCosts(Cost[] costs)
    {
        if (costs == null || costs.Length == 0)
        {
            ShowInsufficientCurrency(null);
            return;
        }

        EconomyService economy = EconomyBootstrap.I;
        if (economy != null)
        {
            for (int i = 0; i < costs.Length; i++)
            {
                Cost cost = costs[i];
                if (string.IsNullOrWhiteSpace(cost.id) || cost.amount <= 0)
                    continue;

                if (!economy.CanAfford(cost.id, cost.amount))
                {
                    ShowInsufficientCurrency(cost.id);
                    return;
                }
            }
        }

        ShowInsufficientCurrency(costs[0].id);
    }

    public static void ShowMaxLevel()
    {
        UiToastStack.ShowLocalized("ui.toast.max_level", "Maximum upgrade level");
    }

    private static string Normalize(string currencyId)
    {
        return string.IsNullOrWhiteSpace(currencyId)
            ? string.Empty
            : currencyId.Trim().ToLowerInvariant();
    }
}
