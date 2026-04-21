using UnityEngine;

// Минимальные данные "что это за брейнрот" в мире.
// Никаких апгрейдов/накоплений здесь нет.
public class BrainrotSpawnTag : MonoBehaviour
{
    [field: SerializeField] public string DefinitionId { get; private set; }
    [field: SerializeField] public string ModId { get; private set; }

    public void Init(string definitionId, string modId)
    {
        DefinitionId = definitionId;
        ModId = modId;
    }
}
