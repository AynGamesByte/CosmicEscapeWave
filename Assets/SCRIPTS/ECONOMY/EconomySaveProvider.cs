public interface IEconomySaveProvider
{
    bool TryLoadEconomy(out EconomyState state);
    void SaveEconomy(EconomyState state);
}

public sealed class EconomySaveProvider : IEconomySaveProvider
{
    public bool TryLoadEconomy(out EconomyState state)
    {
        state = null;
        return false;
    }

    public void SaveEconomy(EconomyState state)
    {
        // ничего
    }
}
