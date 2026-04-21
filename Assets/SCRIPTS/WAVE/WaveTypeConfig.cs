using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(menuName = "WaveGame/Wave Type Config", fileName = "WaveType_")]
public class WaveTypeConfig : ScriptableObject
{
    [Header("Prefab")]
    public Wave prefabOverride;

    [Header("UI")]
    public string displayName = "Super Slow";
    public string labelText = "SUPER SLOW";
    public Sprite faceSprite;

    [Header("Motion")]
    [FormerlySerializedAs("speedMin")]
    [Min(0f)]
    public float speed = 2f;
    public bool randomizeSpeed;
    public Vector2 speedRange = new Vector2(1.5f, 2.5f);

    [Header("Visual")]
    public Color tint = Color.cyan;
    public Vector3 scaleMultiplier = Vector3.one;

    [Header("Wave Bob")]
    public bool enableBob = true;
    [Range(0f, 0.5f)] public float bobScaleYAmplitude = 0.08f;
    [Min(0.05f)] public float bobFrequency = 1.2f;

    [Header("Spawn")]
    [Min(0f)] public float weight = 1f;

    [Header("Gating")]
    public bool premiumOnly;

    public float GetSpawnSpeed()
    {
        if (!randomizeSpeed)
            return Mathf.Max(0f, speed);

        float min = Mathf.Max(0f, Mathf.Min(speedRange.x, speedRange.y));
        float max = Mathf.Max(min, Mathf.Max(speedRange.x, speedRange.y));
        return Random.Range(min, max);
    }
}
