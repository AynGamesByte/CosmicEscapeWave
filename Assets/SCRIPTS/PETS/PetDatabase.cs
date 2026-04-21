using UnityEngine;

[CreateAssetMenu(menuName = "Pets/Database")]
public class PetDatabase : ScriptableObject
{
    public PetDefinition[] pets;
}