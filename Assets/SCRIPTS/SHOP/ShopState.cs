using System.Collections.Generic;

public static class ShopState
{
    private static readonly HashSet<string> OwnedSet = new();

    private static string _equippedOutfitId;
    private static string _equippedFaceId;
    private static string _equippedHairId;
    private static string _equippedHatId;
    private static string _equippedMustacheId;
    private static string _equippedGlassesId;

    public static string EquippedOutfitId
    {
        get => _equippedOutfitId;
        set => _equippedOutfitId = Normalize(value);
    }

    public static string EquippedFaceId
    {
        get => _equippedFaceId;
        set => _equippedFaceId = Normalize(value);
    }

    public static string EquippedHairId
    {
        get => _equippedHairId;
        set => _equippedHairId = Normalize(value);
    }

    public static string EquippedHatId
    {
        get => _equippedHatId;
        set => _equippedHatId = Normalize(value);
    }

    public static string EquippedMustacheId
    {
        get => _equippedMustacheId;
        set => _equippedMustacheId = Normalize(value);
    }

    public static string EquippedGlassesId
    {
        get => _equippedGlassesId;
        set => _equippedGlassesId = Normalize(value);
    }

    public static bool IsOwned(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        return OwnedSet.Contains(id);
    }

    public static void SetOwned(string id, bool owned)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        if (owned) OwnedSet.Add(id);
        else OwnedSet.Remove(id);
    }

    public static List<string> ExportOwned()
    {
        return new List<string>(OwnedSet);
    }

    public static string GetEquippedAccessoryId(AccessorySlotType slot)
    {
        return slot switch
        {
            AccessorySlotType.Hair => EquippedHairId,
            AccessorySlotType.Hat => EquippedHatId,
            AccessorySlotType.Mustache => EquippedMustacheId,
            AccessorySlotType.Glasses => EquippedGlassesId,
            _ => null
        };
    }

    public static void SetEquippedAccessoryId(AccessorySlotType slot, string id)
    {
        string normalized = Normalize(id);

        switch (slot)
        {
            case AccessorySlotType.Hair:
                EquippedHairId = normalized;
                if (!string.IsNullOrWhiteSpace(normalized))
                    EquippedHatId = null;
                break;
            case AccessorySlotType.Hat:
                EquippedHatId = normalized;
                if (!string.IsNullOrWhiteSpace(normalized))
                    EquippedHairId = null;
                break;
            case AccessorySlotType.Mustache:
                EquippedMustacheId = normalized;
                break;
            case AccessorySlotType.Glasses:
                EquippedGlassesId = normalized;
                break;
        }
    }

    public static void Import(
        List<string> ownedIds,
        string equippedOutfitId,
        string equippedFaceId,
        string equippedHairId = null,
        string equippedHatId = null,
        string equippedMustacheId = null,
        string equippedGlassesId = null)
    {
        OwnedSet.Clear();
        if (ownedIds != null)
        {
            for (int i = 0; i < ownedIds.Count; i++)
            {
                var id = ownedIds[i];
                if (string.IsNullOrWhiteSpace(id)) continue;
                OwnedSet.Add(id);
            }
        }

        EquippedOutfitId = equippedOutfitId;
        EquippedFaceId = equippedFaceId;
        EquippedHairId = equippedHairId;
        EquippedHatId = equippedHatId;
        EquippedMustacheId = equippedMustacheId;
        EquippedGlassesId = equippedGlassesId;

        // Legacy saves may contain both hair and hat. Keep hat as winner to enforce mutual exclusivity.
        if (!string.IsNullOrWhiteSpace(EquippedHairId) && !string.IsNullOrWhiteSpace(EquippedHatId))
            EquippedHairId = null;
    }

    public static void Clear()
    {
        OwnedSet.Clear();

        _equippedOutfitId = null;
        _equippedFaceId = null;
        _equippedHairId = null;
        _equippedHatId = null;
        _equippedMustacheId = null;
        _equippedGlassesId = null;
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
