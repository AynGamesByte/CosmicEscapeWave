using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "TrailCatalog", menuName = "Shop/Trail Catalog")]
public class TrailCatalog : ScriptableObject
{
    public List<TrailData> trails = new List<TrailData>();

    public IReadOnlyList<TrailData> Trails => trails;

    public TrailData GetById(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || trails == null)
            return null;

        string normalizedId = id.Trim();
        for (int i = 0; i < trails.Count; i++)
        {
            TrailData trail = trails[i];
            if (trail == null || string.IsNullOrWhiteSpace(trail.id))
                continue;

            if (string.Equals(trail.id.Trim(), normalizedId, StringComparison.Ordinal))
                return trail;
        }

        return null;
    }

    public TrailData GetDefaultTrail()
    {
        if (trails == null)
            return null;

        for (int i = 0; i < trails.Count; i++)
        {
            TrailData trail = trails[i];
            if (trail != null && trail.isDefault)
                return trail;
        }

        return null;
    }
}
