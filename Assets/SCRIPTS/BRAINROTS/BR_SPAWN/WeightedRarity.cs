using System;
using UnityEngine;

[Serializable]
public struct WeightedRarity
{
    public BrainrotRarity rarity;
    [Min(0f)] public float weight;
}
