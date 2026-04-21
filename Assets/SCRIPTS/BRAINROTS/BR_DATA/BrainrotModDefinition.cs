using UnityEngine;

[CreateAssetMenu(menuName = "WaveGame/Brainrots/Brainrot Mod")]
public class BrainrotModDefinition : ScriptableObject
{
    public string id;
    public string displayName;

    [Header("Gameplay")]
    [Min(0.01f)] public float incomeMultiplier = 1f;

    [Header("Mutation VFX")]
    [Tooltip("Addressables key for mutation VFX prefab.")]
    public string vfxPrefabAddressKey;
    [Tooltip("Legacy direct prefab ref. Used only as migration fallback until address key is filled.")]
    public GameObject vfxPrefab;

    [Header("Legacy Visual Overrides")]
    [HideInInspector]
    public bool tintVisuals;
    [HideInInspector]
    public Color tintColor = Color.white;
    [HideInInspector]
    public bool enableEmission;
    [HideInInspector]
    [ColorUsage(true, true)] public Color emissionColor = Color.white;
    [HideInInspector]
    [Min(0f)] public float emissionIntensity = 1f;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(id))
            id = name.Trim();

        incomeMultiplier = Mathf.Max(0.01f, incomeMultiplier);
        emissionIntensity = Mathf.Max(0f, emissionIntensity);

        if (string.IsNullOrWhiteSpace(vfxPrefabAddressKey) && vfxPrefab != null)
        {
            string assetPath = UnityEditor.AssetDatabase.GetAssetPath(vfxPrefab);
            if (!string.IsNullOrWhiteSpace(assetPath))
                vfxPrefabAddressKey = assetPath.Replace('\\', '/');
        }
    }
#endif
}
