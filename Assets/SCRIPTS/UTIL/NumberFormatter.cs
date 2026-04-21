using System;
using System.Globalization;

public static class NumberFormatter
{
    private static readonly string[] DefaultSuffixes =
    {
        "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc"
    };

    private static readonly string[] SuffixKeys =
    {
        "",
        "money.suffix.k",
        "money.suffix.m",
        "money.suffix.b",
        "money.suffix.t",
        "money.suffix.qa",
        "money.suffix.qi",
        "money.suffix.sx",
        "money.suffix.sp",
        "money.suffix.oc",
        "money.suffix.no",
        "money.suffix.dc"
    };

    private static readonly string[] CachedSuffixes = (string[])DefaultSuffixes.Clone();
    private static bool cacheInitialized;
    private static GameLanguage cachedLanguage;

    public static string FormatCurrency(double value)
    {
        return "$" + FormatCompact(value);
    }

    public static string FormatAmount(double value)
    {
        return FormatCompact(value);
    }

    public static string FormatCompact(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            return "0";

        double abs = Math.Abs(value);
        if (abs < 1000d)
            return TrimDecimals(value, 2);

        int tier = (int)Math.Floor(Math.Log10(abs) / 3d);
        if (tier < 0)
            tier = 0;
        if (tier >= DefaultSuffixes.Length)
            tier = DefaultSuffixes.Length - 1;

        double scaled = value / Math.Pow(1000d, tier);
        return TrimDecimals(scaled, 2) + " " + GetSuffix(tier);
    }

    private static string TrimDecimals(double value, int maxDecimals)
    {
        double abs = Math.Abs(value);
        int decimals;
        if (abs >= 100d)
            decimals = 0;
        else if (abs >= 10d)
            decimals = Math.Min(1, maxDecimals);
        else
            decimals = maxDecimals;

        double rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        string format = "0" + (decimals > 0 ? "." + new string('#', decimals) : "");
        return rounded.ToString(format, CultureInfo.InvariantCulture);
    }

    private static string GetSuffix(int tier)
    {
        if (tier <= 0)
            return string.Empty;

        EnsureSuffixCache();
        return CachedSuffixes[tier];
    }

    private static void EnsureSuffixCache()
    {
        if (GameLocalization.Instance == null)
            return;

        GameLanguage currentLanguage = GameLocalization.Instance.CurrentLanguage;
        if (cacheInitialized && cachedLanguage == currentLanguage)
            return;

        for (int i = 1; i < CachedSuffixes.Length; i++)
            CachedSuffixes[i] = GameLocalization.Tr(SuffixKeys[i], DefaultSuffixes[i]);

        cachedLanguage = currentLanguage;
        cacheInitialized = true;
    }
}
