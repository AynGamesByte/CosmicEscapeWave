using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Economy/Config", fileName = "EconomyConfig")]
public class EconomyConfig : ScriptableObject
{
    [SerializeField] private List<ResourceDefinition> resources = new();

    public IReadOnlyList<ResourceDefinition> Resources => resources;

    public ResourceDefinition Find(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        id = id.Trim().ToLowerInvariant();

        for (int i = 0; i < resources.Count; i++)
        {
            var r = resources[i];
            if (r != null && r.Id == id)
                return r;
        }
        return null;
    }
}
