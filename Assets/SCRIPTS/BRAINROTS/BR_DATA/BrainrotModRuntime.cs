using UnityEngine;

public static class BrainrotModRuntime
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    public static BrainrotModDefinition ResolveMod(BrainrotDatabase database, string modId)
    {
        if (database == null || string.IsNullOrWhiteSpace(modId))
            return null;

        database.Warmup();
        return database.GetMod(modId);
    }

    public static float GetIncomeMultiplier(BrainrotModDefinition mod)
    {
        return mod != null ? Mathf.Max(0.01f, mod.incomeMultiplier) : 1f;
    }

    public static double ApplyIncomeMultiplier(double value, BrainrotModDefinition mod)
    {
        if (value <= 0d)
            return value;

        return value * GetIncomeMultiplier(mod);
    }

    public static double ApplyIncomeMultiplier(double value, BrainrotDatabase database, string modId)
    {
        return ApplyIncomeMultiplier(value, ResolveMod(database, modId));
    }

    public static void ApplyVisuals(GameObject visualRoot, BrainrotModDefinition mod)
    {
        if (visualRoot == null || mod == null)
            return;

        ApplyVisuals(visualRoot.GetComponentsInChildren<Renderer>(true), mod);
    }

    public static void ApplyVisuals(Renderer[] renderers, BrainrotModDefinition mod)
    {
        if (renderers == null || renderers.Length == 0 || mod == null)
            return;

        bool applyTint = mod.tintVisuals;
        bool applyEmission = mod.enableEmission;
        if (!applyTint && !applyEmission)
            return;

        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        Color tintColor = mod.tintColor;
        Color emissionColor = mod.emissionColor * Mathf.Max(0f, mod.emissionIntensity);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;

            bool hasBaseColor = RendererHasProperty(renderer, BaseColorId);
            bool hasColor = RendererHasProperty(renderer, ColorId);
            bool hasEmission = RendererHasProperty(renderer, EmissionColorId);
            if ((!applyTint || (!hasBaseColor && !hasColor)) &&
                (!applyEmission || !hasEmission))
            {
                continue;
            }

            mpb.Clear();
            renderer.GetPropertyBlock(mpb);

            if (applyTint)
            {
                if (hasBaseColor)
                    mpb.SetColor(BaseColorId, tintColor);
                if (hasColor)
                    mpb.SetColor(ColorId, tintColor);
            }

            if (applyEmission && hasEmission)
                mpb.SetColor(EmissionColorId, emissionColor);

            renderer.SetPropertyBlock(mpb);
        }
    }

    private static bool RendererHasProperty(Renderer renderer, int propertyId)
    {
        Material[] materials = renderer.sharedMaterials;
        if (materials == null || materials.Length == 0)
            return false;

        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];
            if (material != null && material.HasProperty(propertyId))
                return true;
        }

        return false;
    }
}
