using UnityEngine;

[RequireComponent(typeof(TrailRenderer))]
public class TrailApplier : MonoBehaviour
{
    [SerializeField] private TrailInventoryService inventory;

    private TrailRenderer trailRenderer;
    private Material runtimeMaterial;

    private void Awake()
    {
        trailRenderer = GetComponent<TrailRenderer>();
        ResolveInventory();
        CreateRuntimeMaterialIfNeeded();
    }

    private void OnEnable()
    {
        ResolveInventory();
        if (inventory != null)
            inventory.Changed += ApplyEquippedTrail;

        ApplyEquippedTrail();
    }

    private void OnDisable()
    {
        if (inventory != null)
            inventory.Changed -= ApplyEquippedTrail;
    }

    private void OnDestroy()
    {
        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

    private void ResolveInventory()
    {
        if (inventory == null)
            inventory = TrailInventoryService.Instance != null ? TrailInventoryService.Instance : FindObjectOfType<TrailInventoryService>();
    }

    private void CreateRuntimeMaterialIfNeeded()
    {
        if (trailRenderer == null || runtimeMaterial != null)
            return;

        Material sourceMaterial = trailRenderer.sharedMaterial;
        if (sourceMaterial == null)
            return;

        runtimeMaterial = new Material(sourceMaterial);
        trailRenderer.sharedMaterial = runtimeMaterial;
    }

    private void ApplyEquippedTrail()
    {
        ResolveInventory();
        if (trailRenderer == null)
            return;

        TrailData equippedTrail = inventory != null ? inventory.GetEquippedTrail() : null;
        if (equippedTrail == null)
        {
            trailRenderer.Clear();
            trailRenderer.enabled = false;
            return;
        }

        ApplyColor(equippedTrail.trailColor);
        trailRenderer.enabled = true;
        trailRenderer.Clear();
    }

    private void ApplyColor(Color trailColor)
    {
        if (runtimeMaterial != null)
        {
            if (runtimeMaterial.HasProperty("_BaseColor"))
                runtimeMaterial.SetColor("_BaseColor", trailColor);

            if (runtimeMaterial.HasProperty("_Color"))
                runtimeMaterial.SetColor("_Color", trailColor);
        }

        Color startColor = trailRenderer.startColor;
        Color endColor = trailRenderer.endColor;

        startColor.r = trailColor.r;
        startColor.g = trailColor.g;
        startColor.b = trailColor.b;
        endColor.r = trailColor.r;
        endColor.g = trailColor.g;
        endColor.b = trailColor.b;

        trailRenderer.startColor = startColor;
        trailRenderer.endColor = endColor;
    }
}
