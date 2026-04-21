using System;

public static class PetBonusPresentation
{
    public static string FormatShort(PetData petData)
    {
        if (petData == null || petData.definition == null)
            return string.Empty;

        if (petData.GivesWaveShield && petData.BonusType == PetBonusType.None)
            return GameLocalization.Tr("pets.bonus.wave_shield", "Wave Shield");

        switch (petData.BonusType)
        {
            case PetBonusType.MoneyMultiplier:
                return Format("pets.bonus.money", "Income +{0}%", (petData.MoneyBonus * 100f).ToString("0.#"));

            case PetBonusType.SpeedFlat:
                return Format("pets.bonus.speed", "Speed +{0}", petData.SpeedBonus.ToString("0.#"));

            case PetBonusType.PickupRadius:
                return Format("pets.bonus.pickup_radius", "Pickup +{0}", petData.PickupRadiusBonus.ToString("0.#"));

            case PetBonusType.PickupHoldTimeReduction:
                return Format("pets.bonus.pickup_hold", "Pickup -{0}s", petData.PickupHoldTimeReduction.ToString("0.#"));

            case PetBonusType.None:
            default:
                return petData.GivesWaveShield
                    ? GameLocalization.Tr("pets.bonus.wave_shield", "Wave Shield")
                    : string.Empty;
        }
    }

    public static string FormatShort(PetDefinition pet)
    {
        if (pet == null)
            return string.Empty;

        if (pet.givesWaveShield && pet.bonusType == PetBonusType.None)
            return GameLocalization.Tr("pets.bonus.wave_shield", "Wave Shield");

        float value = pet.ResolvedBonusValue;
        switch (pet.bonusType)
        {
            case PetBonusType.MoneyMultiplier:
                return Format("pets.bonus.money", "Income +{0}%", (value * 100f).ToString("0.#"));

            case PetBonusType.SpeedFlat:
                return Format("pets.bonus.speed", "Speed +{0}", value.ToString("0.#"));

            case PetBonusType.PickupRadius:
                return Format("pets.bonus.pickup_radius", "Pickup +{0}", value.ToString("0.#"));

            case PetBonusType.PickupHoldTimeReduction:
                return Format("pets.bonus.pickup_hold", "Pickup -{0}s", value.ToString("0.#"));

            case PetBonusType.None:
            default:
                return pet.givesWaveShield
                    ? GameLocalization.Tr("pets.bonus.wave_shield", "Wave Shield")
                    : string.Empty;
        }
    }

    private static string Format(string key, string fallback, params object[] args)
    {
        string format = GameLocalization.Tr(key, fallback);
        if (args == null || args.Length == 0)
            return format;

        try
        {
            return string.Format(format, args);
        }
        catch (FormatException)
        {
            return format;
        }
    }
}
