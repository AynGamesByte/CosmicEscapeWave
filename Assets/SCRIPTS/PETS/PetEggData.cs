using UnityEngine;

[CreateAssetMenu(menuName = "Pets/Pet Egg Data")]
public sealed class PetEggData : ScriptableObject
{
    public string eggName;
    public long price;

    [System.Serializable]
    public struct PetChance
    {
        public PetDefinition pet;
        [Range(0f, 100f)] public float chance;
    }

    public PetChance[] pets;

    public PetDefinition Roll(PetInventory inventory = null)
    {
        if (pets == null || pets.Length == 0)
            return null;

        bool blockWaveShieldPet = inventory != null && inventory.HasOwnedWaveShieldPet();
        float totalChance = 0f;
        for (int i = 0; i < pets.Length; i++)
        {
            if (!IsEligibleEntry(pets[i], blockWaveShieldPet))
                continue;

            totalChance += pets[i].chance;
        }

        if (totalChance <= 0f)
            return null;

        float roll = Random.Range(0f, totalChance);
        float current = 0f;

        for (int i = 0; i < pets.Length; i++)
        {
            var entry = pets[i];
            if (!IsEligibleEntry(entry, blockWaveShieldPet))
                continue;

            current += entry.chance;
            if (roll <= current)
                return entry.pet;
        }

        for (int i = pets.Length - 1; i >= 0; i--)
        {
            if (IsEligibleEntry(pets[i], blockWaveShieldPet))
                return pets[i].pet;
        }

        return null;
    }

    public float GetChanceByRarity(PetRarity rarity)
    {
        if (pets == null)
            return 0f;

        float total = 0f;
        for (int i = 0; i < pets.Length; i++)
        {
            var entry = pets[i];
            if (entry.pet == null || entry.pet.rarity != rarity)
                continue;

            total += Mathf.Max(0f, entry.chance);
        }

        return total;
    }

    private static bool IsEligibleEntry(PetChance entry, bool blockWaveShieldPet)
    {
        return entry.pet != null &&
               entry.chance > 0f &&
               (!blockWaveShieldPet || !entry.pet.givesWaveShield);
    }
}
