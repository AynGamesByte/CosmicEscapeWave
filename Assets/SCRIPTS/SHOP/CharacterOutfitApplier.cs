using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class CharacterOutfitApplier : MonoBehaviour
{
    [Header("Renderers")]
    [SerializeField] private SkinnedMeshRenderer bodyRenderer;
    [SerializeField] private SkinnedMeshRenderer[] bodyRenderers;
    [SerializeField] private SkinnedMeshRenderer[] armsRenderers;
    [SerializeField] private SkinnedMeshRenderer[] armsExtraRenderers;
    [SerializeField] private SkinnedMeshRenderer[] legsRenderers;
    [SerializeField] private SkinnedMeshRenderer faceRenderer;
    [SerializeField] private SkinnedMeshRenderer[] faceRenderers;

    [Header("Slot Indices")]
    [SerializeField] private int bodyMaterialIndex = 0;
    [SerializeField] private int faceMaterialIndex = 0;

    [Header("Accessory Anchors")]
    [SerializeField] private Transform hairsAnchor;
    [SerializeField] private Transform hatsAnchor;
    [SerializeField] private Transform mustachesAnchor;
    [SerializeField] private Transform glassesAnchor;

    [Header("Accessory Shared Visual (Addressables)")]
    [Tooltip("Optional shared material key for Hair/Hat/Glasses accessories.")]
    [SerializeField] private string accessorySharedMaterialAddressKey;
    [Tooltip("Optional shared texture key for Hair/Hat/Glasses accessories.")]
    [SerializeField] private string accessorySharedTextureAddressKey;

    private readonly GameObject[] _accessoryInstances = new GameObject[4];
    private readonly string[] _equippedAccessoryIds = new string[4];
    private readonly int[] _accessoryRequestVersion = new int[4];

    private readonly AddressableMaterialLoader _materialLoader = new AddressableMaterialLoader();
    private readonly AddressableTextureLoader _textureLoader = new AddressableTextureLoader();
    private readonly AddressableGameObjectLoader _gameObjectLoader = new AddressableGameObjectLoader();

    private Material _resolvedAccessorySharedMaterial;
    private Material _accessoryRuntimeMaterial;
    private bool _accessoryVisualLoading;
    private bool _accessoryVisualLoadAttempted;
    private int _outfitRequestVersion;
    private int _faceRequestVersion;

    public void ApplyOutfit(OutfitPreset preset)
    {
        if (preset == null)
            return;

        int requestVersion = ++_outfitRequestVersion;
        StartCoroutine(ApplyOutfitRoutine(preset, requestVersion));
    }

    public void ApplyFace(FacePreset preset)
    {
        if (preset == null)
            return;

        int requestVersion = ++_faceRequestVersion;
        StartCoroutine(ApplyFaceRoutine(preset, requestVersion));
    }

    public void ApplyAccessory(AccessoryPreset preset)
    {
        if (preset == null)
            return;

        AccessorySlotType slot = preset.Slot;
        int index = SlotToIndex(slot);
        int requestVersion = ++_accessoryRequestVersion[index];

        string prefabKey = NormalizeKey(preset.PrefabAddressKey);

        if (string.IsNullOrWhiteSpace(prefabKey))
        {
            ClearAccessory(slot);
            return;
        }

        StartCoroutine(ApplyAccessoryRoutine(slot, prefabKey, preset.Id, requestVersion));
    }

    public void ClearAccessory(AccessorySlotType slot)
    {
        int index = SlotToIndex(slot);
        _accessoryRequestVersion[index]++;
        _equippedAccessoryIds[index] = null;
        SafeDestroy(_accessoryInstances[index]);
        _accessoryInstances[index] = null;
    }

    public void ClearAllAccessories()
    {
        ClearAccessory(AccessorySlotType.Hair);
        ClearAccessory(AccessorySlotType.Hat);
        ClearAccessory(AccessorySlotType.Mustache);
        ClearAccessory(AccessorySlotType.Glasses);
    }

    public void PrewarmOutfitMaterials(OutfitPreset preset)
    {
        if (preset == null)
            return;

        StartCoroutine(PrewarmOutfitMaterialsRoutine(preset));
    }

    public void PrewarmFaceMaterial(FacePreset preset)
    {
        if (preset == null)
            return;

        StartCoroutine(PrewarmFaceMaterialRoutine(preset));
    }

    public void PrewarmAccessorySharedVisual()
    {
        EnsureAccessorySharedVisualLoaded();
    }

    public void CollectStartupWarmupKeys(ICollection<string> materialKeys, ICollection<string> textureKeys)
    {
        AddKey(materialKeys, accessorySharedMaterialAddressKey);
        AddKey(textureKeys, accessorySharedTextureAddressKey);
    }

    private void OnDestroy()
    {
        _materialLoader.ReleaseAll();
        _textureLoader.ReleaseAll();
        _gameObjectLoader.ReleaseAll();
        ReleaseAccessoryRuntimeMaterial();
    }

    private IEnumerator ApplyAccessoryRoutine(
        AccessorySlotType slot,
        string prefabKey,
        string itemId,
        int requestVersion)
    {
        GameObject resolvedPrefab = null;
        yield return _gameObjectLoader.LoadPrefab(prefabKey, loaded => resolvedPrefab = loaded);

        if (!IsAccessoryRequestCurrent(slot, requestVersion))
            yield break;

        if (resolvedPrefab == null)
        {
            ClearAccessory(slot);
            yield break;
        }

        ApplyAccessoryInternal(slot, resolvedPrefab, itemId);
    }

    private IEnumerator ApplyOutfitRoutine(OutfitPreset preset, int requestVersion)
    {
        Material body = null;
        Material[] arms = null;
        Material[] armsExtra = null;
        Material legs = null;

        yield return ResolveMaterial(preset.bodyMaterialAddressKey, resolved => body = resolved);
        yield return ResolveMaterialArray(
            preset.armMaterialAddressKeys,
            resolved => arms = resolved);
        yield return ResolveMaterialArray(
            preset.armExtraMaterialAddressKeys,
            resolved => armsExtra = resolved);
        yield return ResolveMaterial(preset.legMaterialAddressKey, resolved => legs = resolved);

        if (_outfitRequestVersion != requestVersion)
            yield break;

        SetSingleMaterial(bodyRenderer, bodyMaterialIndex, body);
        SetSingleMaterial(bodyRenderers, bodyMaterialIndex, body);
        SetMaterials(armsRenderers, arms, "arms");
        SetMaterials(armsExtraRenderers, armsExtra, "arms extra");
        SetAllMaterials(legsRenderers, legs);
    }

    private IEnumerator ApplyFaceRoutine(FacePreset preset, int requestVersion)
    {
        Material face = null;
        yield return ResolveMaterial(preset.faceMaterialAddressKey, resolved => face = resolved);

        if (_faceRequestVersion != requestVersion)
            yield break;

        SetSingleMaterial(faceRenderer, faceMaterialIndex, face);
        SetSingleMaterial(faceRenderers, faceMaterialIndex, face);
    }

    private IEnumerator PrewarmOutfitMaterialsRoutine(OutfitPreset preset)
    {
        if (preset == null)
            yield break;

        if (!string.IsNullOrWhiteSpace(preset.bodyMaterialAddressKey))
            yield return _materialLoader.LoadMaterial(preset.bodyMaterialAddressKey, _ => { });

        if (!string.IsNullOrWhiteSpace(preset.legMaterialAddressKey))
            yield return _materialLoader.LoadMaterial(preset.legMaterialAddressKey, _ => { });

        yield return PrewarmMaterialArray(preset.armMaterialAddressKeys);
        yield return PrewarmMaterialArray(preset.armExtraMaterialAddressKeys);
    }

    private IEnumerator PrewarmFaceMaterialRoutine(FacePreset preset)
    {
        if (preset == null || string.IsNullOrWhiteSpace(preset.faceMaterialAddressKey))
            yield break;

        yield return _materialLoader.LoadMaterial(preset.faceMaterialAddressKey, _ => { });
    }

    private IEnumerator PrewarmMaterialArray(string[] keys)
    {
        if (keys == null || keys.Length == 0)
            yield break;

        for (int i = 0; i < keys.Length; i++)
        {
            string key = NormalizeKey(keys[i]);
            if (string.IsNullOrWhiteSpace(key))
                continue;

            yield return _materialLoader.LoadMaterial(key, _ => { });
        }
    }

    private IEnumerator ResolveMaterial(string keyOrPath, System.Action<Material> onResolved)
    {
        string key = NormalizeKey(keyOrPath);
        if (string.IsNullOrWhiteSpace(key))
        {
            onResolved?.Invoke(null);
            yield break;
        }

        Material loaded = null;
        yield return _materialLoader.LoadMaterial(key, m => loaded = m);
        onResolved?.Invoke(loaded);
    }

    private IEnumerator ResolveTexture(string keyOrPath, System.Action<Texture2D> onResolved)
    {
        string key = NormalizeKey(keyOrPath);
        if (string.IsNullOrWhiteSpace(key))
        {
            onResolved?.Invoke(null);
            yield break;
        }

        Texture2D loaded = null;
        yield return _textureLoader.LoadTexture(key, t => loaded = t);
        onResolved?.Invoke(loaded);
    }

    private IEnumerator ResolveMaterialArray(string[] keys, System.Action<Material[]> onResolved)
    {
        int keyCount = keys != null ? keys.Length : 0;
        int count = keyCount;

        if (count <= 0)
        {
            onResolved?.Invoke(null);
            yield break;
        }

        Material[] result = new Material[count];
        for (int i = 0; i < count; i++)
        {
            string key = NormalizeKey(keys[i]);

            if (string.IsNullOrWhiteSpace(key))
            {
                result[i] = null;
                continue;
            }

            Material loaded = null;
            yield return _materialLoader.LoadMaterial(key, m => loaded = m);
            result[i] = loaded;
        }

        onResolved?.Invoke(result);
    }

    private void ApplyAccessoryInternal(AccessorySlotType slot, GameObject prefab, string itemId)
    {
        Transform anchor = GetAnchor(slot);
        if (anchor == null)
        {
            Debug.LogWarning($"CharacterOutfitApplier: anchor for {slot} is not assigned.", this);
            return;
        }

        int index = SlotToIndex(slot);
        if (_accessoryInstances[index] != null && _equippedAccessoryIds[index] == itemId)
            return;

        SafeDestroy(_accessoryInstances[index]);

        GameObject instance = Instantiate(prefab, anchor, false);
        Transform prefabTransform = prefab.transform;

        instance.transform.localPosition = prefabTransform.localPosition;
        instance.transform.localRotation = prefabTransform.localRotation;
        instance.transform.localScale = prefabTransform.localScale;

        _accessoryInstances[index] = instance;
        _equippedAccessoryIds[index] = itemId;

        if (UsesSharedAccessoryVisual(slot))
        {
            ApplyAccessorySharedMaterial(instance);
            EnsureAccessorySharedVisualLoaded();
        }
    }

    private void EnsureAccessorySharedVisualLoaded()
    {
        if (_resolvedAccessorySharedMaterial != null)
            return;

        if (_accessoryVisualLoadAttempted)
            return;

        if (_accessoryVisualLoading)
            return;

        _accessoryVisualLoadAttempted = true;
        StartCoroutine(LoadAccessorySharedVisualRoutine());
    }

    private IEnumerator LoadAccessorySharedVisualRoutine()
    {
        _accessoryVisualLoading = true;

        Material material = null;
        Texture2D texture = null;

        yield return ResolveMaterial(
            accessorySharedMaterialAddressKey,
            resolved => material = resolved);

        yield return ResolveTexture(
            accessorySharedTextureAddressKey,
            resolved => texture = resolved);

        _resolvedAccessorySharedMaterial = BuildAccessorySharedMaterial(material, texture);
        _accessoryVisualLoading = false;

        ApplyAccessorySharedMaterialToAll();
    }

    private Material BuildAccessorySharedMaterial(Material material, Texture2D texture)
    {
        ReleaseAccessoryRuntimeMaterial();

        if (material == null)
            return null;

        if (texture == null)
            return material;

        _accessoryRuntimeMaterial = new Material(material);
        _accessoryRuntimeMaterial.mainTexture = texture;
        return _accessoryRuntimeMaterial;
    }

    private void ApplyAccessorySharedMaterialToAll()
    {
        for (int i = 0; i < _accessoryInstances.Length; i++)
        {
            if (_accessoryInstances[i] == null)
                continue;

            if (!UsesSharedAccessoryVisual(IndexToSlot(i)))
                continue;

            ApplyAccessorySharedMaterial(_accessoryInstances[i]);
        }
    }

    private void ApplyAccessorySharedMaterial(GameObject instance)
    {
        if (instance == null || _resolvedAccessorySharedMaterial == null)
            return;

        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;

            Material[] mats = renderer.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
                mats[m] = _resolvedAccessorySharedMaterial;

            renderer.sharedMaterials = mats;
        }
    }

    private void ReleaseAccessoryRuntimeMaterial()
    {
        if (_accessoryRuntimeMaterial == null)
            return;

        if (Application.isPlaying)
            Destroy(_accessoryRuntimeMaterial);
        else
            DestroyImmediate(_accessoryRuntimeMaterial);

        _accessoryRuntimeMaterial = null;
    }

    private Transform GetAnchor(AccessorySlotType slot)
    {
        return slot switch
        {
            AccessorySlotType.Hair => hairsAnchor,
            AccessorySlotType.Hat => hatsAnchor,
            AccessorySlotType.Mustache => mustachesAnchor,
            AccessorySlotType.Glasses => glassesAnchor,
            _ => null
        };
    }

    private static int SlotToIndex(AccessorySlotType slot)
    {
        return slot switch
        {
            AccessorySlotType.Hair => 0,
            AccessorySlotType.Hat => 1,
            AccessorySlotType.Mustache => 2,
            AccessorySlotType.Glasses => 3,
            _ => 0
        };
    }

    private bool IsAccessoryRequestCurrent(AccessorySlotType slot, int requestVersion)
    {
        int index = SlotToIndex(slot);
        if (index < 0 || index >= _accessoryRequestVersion.Length)
            return false;

        return _accessoryRequestVersion[index] == requestVersion;
    }

    private static AccessorySlotType IndexToSlot(int index)
    {
        return index switch
        {
            0 => AccessorySlotType.Hair,
            1 => AccessorySlotType.Hat,
            2 => AccessorySlotType.Mustache,
            3 => AccessorySlotType.Glasses,
            _ => AccessorySlotType.Hair
        };
    }

    private static bool UsesSharedAccessoryVisual(AccessorySlotType slot)
    {
        return slot == AccessorySlotType.Hair ||
               slot == AccessorySlotType.Hat ||
               slot == AccessorySlotType.Glasses;
    }

    private static void SafeDestroy(Object target)
    {
        if (target == null) return;

        if (Application.isPlaying)
            Destroy(target);
        else
            DestroyImmediate(target);
    }

    private static string NormalizeKey(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static void AddKey(ICollection<string> target, string value)
    {
        if (target == null || string.IsNullOrWhiteSpace(value))
            return;

        target.Add(value.Trim());
    }

    private static void SetSingleMaterial(SkinnedMeshRenderer renderer, int index, Material material)
    {
        if (renderer == null || material == null) return;

        Material[] mats = renderer.sharedMaterials;
        if (index < 0 || index >= mats.Length)
        {
            Debug.LogWarning($"CharacterOutfitApplier: slot index {index} is out of range on {renderer.name}.");
            return;
        }

        mats[index] = material;
        renderer.sharedMaterials = mats;
    }

    private static void SetMaterials(SkinnedMeshRenderer renderer, Material[] source, string label)
    {
        if (renderer == null || source == null || source.Length == 0) return;

        Material[] mats = renderer.sharedMaterials;
        int count = Mathf.Min(mats.Length, source.Length);

        for (int i = 0; i < count; i++)
        {
            if (source[i] != null)
                mats[i] = source[i];
        }

        renderer.sharedMaterials = mats;

        if (mats.Length != source.Length)
            Debug.LogWarning($"CharacterOutfitApplier: {renderer.name} {label} expects {mats.Length} materials, preset has {source.Length}.");
    }

    private static void SetSingleMaterial(SkinnedMeshRenderer[] renderers, int index, Material material)
    {
        if (renderers == null || renderers.Length == 0) return;
        for (int i = 0; i < renderers.Length; i++)
            SetSingleMaterial(renderers[i], index, material);
    }

    private static void SetAllMaterials(SkinnedMeshRenderer[] renderers, Material material)
    {
        if (renderers == null || renderers.Length == 0 || material == null) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            SkinnedMeshRenderer renderer = renderers[i];
            if (renderer == null) continue;

            Material[] mats = renderer.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
                mats[m] = material;

            renderer.sharedMaterials = mats;
        }
    }

    private static void SetMaterials(SkinnedMeshRenderer[] renderers, Material[] source, string label)
    {
        if (renderers == null || renderers.Length == 0) return;
        for (int i = 0; i < renderers.Length; i++)
            SetMaterials(renderers[i], source, label);
    }
}
