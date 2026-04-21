using UnityEngine;

[CreateAssetMenu(menuName = "Economy/Resource", fileName = "Resource_")]
public class ResourceDefinition : ScriptableObject
{
    [SerializeField] private string id = "money";
    [Min(0)] [SerializeField] private long startAmount = 0;
    [SerializeField] private bool allowNegative = false;

    public string Id => id;
    public long StartAmount => startAmount;
    public bool AllowNegative => allowNegative;

#if UNITY_EDITOR
    private void OnValidate()
    {
        id = string.IsNullOrWhiteSpace(id) ? name : id;
        id = id.Trim().ToLowerInvariant();
    }
#endif
}
