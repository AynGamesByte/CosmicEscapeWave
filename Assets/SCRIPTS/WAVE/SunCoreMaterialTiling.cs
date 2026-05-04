using UnityEngine;

[ExecuteAlways]
public sealed class SunCoreMaterialTiling : MonoBehaviour
{
    private const string SunSurf = "Texture2D_379324D4";
    private const string SunNoise = "Texture2D_428D5D59";
    private const string SunSurfTilingVector = "Vector2_SunSurfTiling";
    private const string SunNoiseTilingVector = "Vector2_SunNoiseTiling";

    [Header("Target")]
    [SerializeField] private Material targetMaterial;
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private int materialIndex;
    [SerializeField] private bool useSharedMaterial = true;

    [Header("Sun Surf")]
    [SerializeField] private Vector2 sunSurfTiling = Vector2.one;
    [SerializeField] private Vector2 sunSurfOffset = Vector2.zero;

    [Header("Sun Noise")]
    [SerializeField] private Vector2 sunNoiseTiling = Vector2.one;
    [SerializeField] private Vector2 sunNoiseOffset = Vector2.zero;

    private void Reset()
    {
        targetRenderer = GetComponent<Renderer>();
        Apply();
    }

    private void OnEnable()
    {
        Apply();
    }

    private void OnValidate()
    {
        Apply();
    }

    [ContextMenu("Apply Tiling")]
    private void Apply()
    {
        Material material = GetTargetMaterial();
        if (material == null)
            return;

        ApplyTextureTiling(material, SunSurf, sunSurfTiling, sunSurfOffset);
        ApplyTextureTiling(material, SunNoise, sunNoiseTiling, sunNoiseOffset);
        ApplyVectorTiling(material, SunSurfTilingVector, sunSurfTiling);
        ApplyVectorTiling(material, SunNoiseTilingVector, sunNoiseTiling);
    }

    private Material GetTargetMaterial()
    {
        if (targetMaterial != null)
            return targetMaterial;

        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (targetRenderer == null)
            return null;

        bool useShared = useSharedMaterial || !Application.isPlaying;
        Material[] materials = useShared ? targetRenderer.sharedMaterials : targetRenderer.materials;
        if (materialIndex < 0 || materialIndex >= materials.Length)
            return null;

        return materials[materialIndex];
    }

    private static void ApplyTextureTiling(Material material, string property, Vector2 tiling, Vector2 offset)
    {
        if (!material.HasProperty(property))
            return;

        material.SetTextureScale(property, tiling);
        material.SetTextureOffset(property, offset);

        string stProperty = property + "_ST";
        if (material.HasProperty(stProperty))
            material.SetVector(stProperty, new Vector4(tiling.x, tiling.y, offset.x, offset.y));
    }

    private static void ApplyVectorTiling(Material material, string property, Vector2 tiling)
    {
        if (material.HasProperty(property))
            material.SetVector(property, new Vector4(tiling.x, tiling.y, 0f, 0f));
    }
}
