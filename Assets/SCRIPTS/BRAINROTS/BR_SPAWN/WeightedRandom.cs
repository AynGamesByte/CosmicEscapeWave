using System.Collections.Generic;
using UnityEngine;

public static class WeightedRandom
{
    public static int PickIndex(IReadOnlyList<float> weights)
    {
        float sum = 0f;
        for (int i = 0; i < weights.Count; i++)
            sum += Mathf.Max(0f, weights[i]);

        if (sum <= 0f) return -1;

        float r = Random.value * sum;
        float acc = 0f;

        for (int i = 0; i < weights.Count; i++)
        {
            acc += Mathf.Max(0f, weights[i]);
            if (r <= acc) return i;
        }

        return weights.Count - 1;
    }
}
