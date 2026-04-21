using System;
using UnityEngine;

public static class BrainrotSellPricing
{
    public static long GetSellPrice(BrainrotDefinition definition, int level)
    {
        return GetSellPrice(definition, null, level);
    }

    public static long GetSellPrice(BrainrotDefinition definition, BrainrotModDefinition mod, int level)
    {
        if (definition == null)
            return 0;

        double incomePerSec = BrainrotModRuntime.ApplyIncomeMultiplier(
            definition.GetIncomePerSec(Mathf.Max(1, level)),
            mod);

        if (incomePerSec <= 0d)
            return 0;

        return (long)Math.Floor(incomePerSec * 0.5d);
    }

    public static long GetSellPrice(BrainrotDatabase database, BrainrotInstance instance)
    {
        if (database == null || instance == null || string.IsNullOrWhiteSpace(instance.definitionId))
            return 0;

        database.Warmup();
        BrainrotDefinition definition = database.GetBrainrot(instance.definitionId);
        if (definition == null)
            return 0;

        BrainrotModDefinition mod = database.GetMod(instance.modId);
        return GetSellPrice(definition, mod, instance.level);
    }
}
