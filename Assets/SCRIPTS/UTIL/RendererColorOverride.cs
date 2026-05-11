using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class RendererColorOverride : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private Color color = Color.white;
    [SerializeField] private bool affectBaseColor = true;
    [SerializeField] private bool affectColor = true;
    [SerializeField] private bool affectTintColor = true;
    [SerializeField] private bool affectEmissionColor;

    private MaterialPropertyBlock _block;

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

    [ContextMenu("Apply Color")]
    public void Apply()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (targetRenderer == null)
            return;

        _block ??= new MaterialPropertyBlock();
        _block.Clear();

        TrySetColor(BaseColorId, affectBaseColor);
        TrySetColor(ColorId, affectColor);
        TrySetColor(TintColorId, affectTintColor);
        TrySetColor(EmissionColorId, affectEmissionColor);

        targetRenderer.SetPropertyBlock(_block);
    }

    [ContextMenu("Clear Override")]
    public void Clear()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (targetRenderer == null)
            return;

        _block ??= new MaterialPropertyBlock();
        _block.Clear();
        targetRenderer.SetPropertyBlock(_block);
    }

    private void TrySetColor(int propertyId, bool enabled)
    {
        if (!enabled || !RendererHasProperty(propertyId))
            return;

        _block.SetColor(propertyId, color);
    }

    private bool RendererHasProperty(int propertyId)
    {
        Material[] materials = targetRenderer.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];
            if (material != null && material.HasProperty(propertyId))
                return true;
        }

        return false;
    }
}
