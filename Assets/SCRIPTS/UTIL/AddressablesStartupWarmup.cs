using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class AddressablesStartupWarmup : MonoBehaviour
{
    private const int SpriteLoadAttempts = 12;
    private const float SpriteRetryDelaySeconds = 0.5f;

    [Header("Sources")]
    [SerializeField] private PetInventory petInventory;
    [SerializeField] private BrainrotSpawnVolume brainrotSpawnVolume;
    [SerializeField] private BrainrotDatabase brainrotDatabase;
    [SerializeField] private StoreWindow[] storeWindows;

    [Header("What To Warm")]
    [SerializeField] private bool warmStoreIcons = true;
    [SerializeField] private bool warmStoreMaterials = true;
    [SerializeField] private bool warmPetIcons = true;
    [SerializeField] private bool warmBrainrotIcons = true;

    [Header("Timing")]
    [SerializeField] private float initialDelaySeconds = 0.5f;
    [SerializeField] private float betweenGroupsDelaySeconds = 0.15f;
    [SerializeField] private int spriteLoadsBeforeYield = 4;
    [SerializeField] private int materialLoadsBeforeYield = 2;
    [SerializeField] private int textureLoadsBeforeYield = 1;

    private readonly AddressableSpriteLoader spriteLoader = new AddressableSpriteLoader();
    private readonly AddressableMaterialLoader materialLoader = new AddressableMaterialLoader();
    private readonly AddressableTextureLoader textureLoader = new AddressableTextureLoader();

    private Coroutine warmupRoutine;

    private void Start()
    {
        ResolveReferences();

        if (warmupRoutine != null)
            StopCoroutine(warmupRoutine);

        warmupRoutine = StartCoroutine(WarmupRoutine());
    }

    private void OnDestroy()
    {
        if (warmupRoutine != null)
            StopCoroutine(warmupRoutine);

        spriteLoader.ReleaseAll();
        materialLoader.ReleaseAll();
        textureLoader.ReleaseAll();
    }

    [ContextMenu("Restart Addressables Warmup")]
    public void RestartWarmup()
    {
        ResolveReferences();

        if (warmupRoutine != null)
            StopCoroutine(warmupRoutine);

        warmupRoutine = StartCoroutine(WarmupRoutine());
    }

    private IEnumerator WarmupRoutine()
    {
        if (initialDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(initialDelaySeconds);

        HashSet<string> spriteKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> materialKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> textureKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        CollectWarmupKeys(spriteKeys, materialKeys, textureKeys);

        yield return WarmSpriteKeysRoutine(spriteKeys);

        if (betweenGroupsDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(betweenGroupsDelaySeconds);

        yield return WarmMaterialKeysRoutine(materialKeys);

        if (betweenGroupsDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(betweenGroupsDelaySeconds);

        yield return WarmTextureKeysRoutine(textureKeys);

        warmupRoutine = null;
    }

    private void CollectWarmupKeys(
        HashSet<string> spriteKeys,
        HashSet<string> materialKeys,
        HashSet<string> textureKeys)
    {
        if ((warmStoreIcons || warmStoreMaterials) && storeWindows != null)
        {
            for (int i = 0; i < storeWindows.Length; i++)
            {
                StoreWindow window = storeWindows[i];
                if (window == null)
                    continue;

                window.CollectStartupWarmupKeys(
                    warmStoreIcons ? spriteKeys : null,
                    warmStoreMaterials ? materialKeys : null,
                    warmStoreMaterials ? textureKeys : null);
            }
        }

        if (warmPetIcons && petInventory != null && petInventory.Database != null && petInventory.Database.pets != null)
        {
            PetDefinition[] pets = petInventory.Database.pets;
            for (int i = 0; i < pets.Length; i++)
            {
                PetDefinition pet = pets[i];
                if (pet == null || string.IsNullOrWhiteSpace(pet.IconAddressKey))
                    continue;

                spriteKeys.Add(pet.IconAddressKey.Trim());
            }
        }

        BrainrotDatabase resolvedBrainrotDatabase = ResolveBrainrotDatabase();
        if (warmBrainrotIcons && resolvedBrainrotDatabase != null && resolvedBrainrotDatabase.brainrots != null)
        {
            for (int i = 0; i < resolvedBrainrotDatabase.brainrots.Count; i++)
            {
                BrainrotDefinition definition = resolvedBrainrotDatabase.brainrots[i];
                if (definition == null || string.IsNullOrWhiteSpace(definition.iconAddressKey))
                    continue;

                spriteKeys.Add(definition.iconAddressKey.Trim());
            }
        }
    }

    private IEnumerator WarmSpriteKeysRoutine(HashSet<string> keys)
    {
        if (keys == null || keys.Count == 0)
            yield break;

        int loadedWithoutYield = 0;
        foreach (string key in keys)
        {
            if (string.IsNullOrWhiteSpace(key))
                continue;

            yield return spriteLoader.LoadSpriteWithRetry(key, SpriteLoadAttempts, SpriteRetryDelaySeconds, _ => { });
            loadedWithoutYield++;

            if (loadedWithoutYield >= Mathf.Max(1, spriteLoadsBeforeYield))
            {
                loadedWithoutYield = 0;
                yield return null;
            }
        }
    }

    private IEnumerator WarmMaterialKeysRoutine(HashSet<string> keys)
    {
        if (keys == null || keys.Count == 0)
            yield break;

        int loadedWithoutYield = 0;
        foreach (string key in keys)
        {
            if (string.IsNullOrWhiteSpace(key))
                continue;

            yield return materialLoader.LoadMaterial(key, _ => { });
            loadedWithoutYield++;

            if (loadedWithoutYield >= Mathf.Max(1, materialLoadsBeforeYield))
            {
                loadedWithoutYield = 0;
                yield return null;
            }
        }
    }

    private IEnumerator WarmTextureKeysRoutine(HashSet<string> keys)
    {
        if (keys == null || keys.Count == 0)
            yield break;

        int loadedWithoutYield = 0;
        foreach (string key in keys)
        {
            if (string.IsNullOrWhiteSpace(key))
                continue;

            yield return textureLoader.LoadTexture(key, _ => { });
            loadedWithoutYield++;

            if (loadedWithoutYield >= Mathf.Max(1, textureLoadsBeforeYield))
            {
                loadedWithoutYield = 0;
                yield return null;
            }
        }
    }

    private BrainrotDatabase ResolveBrainrotDatabase()
    {
        if (brainrotDatabase != null)
            return brainrotDatabase;

        if (brainrotSpawnVolume == null)
            brainrotSpawnVolume = FindSceneObject<BrainrotSpawnVolume>();

        if (brainrotSpawnVolume != null)
            brainrotDatabase = brainrotSpawnVolume.database;

        return brainrotDatabase;
    }

    private void ResolveReferences()
    {
        if (petInventory == null)
            petInventory = FindSceneObject<PetInventory>();

        if (brainrotSpawnVolume == null)
            brainrotSpawnVolume = FindSceneObject<BrainrotSpawnVolume>();

        ResolveBrainrotDatabase();

        if (storeWindows == null || storeWindows.Length == 0)
            storeWindows = FindSceneObjects<StoreWindow>();
    }

    private static T FindSceneObject<T>() where T : Component
    {
        T[] all = Resources.FindObjectsOfTypeAll<T>();
        for (int i = 0; i < all.Length; i++)
        {
            T candidate = all[i];
            if (candidate != null && candidate.gameObject.scene.IsValid())
                return candidate;
        }

        return null;
    }

    private static T[] FindSceneObjects<T>() where T : Component
    {
        T[] all = Resources.FindObjectsOfTypeAll<T>();
        List<T> result = new List<T>(all.Length);
        for (int i = 0; i < all.Length; i++)
        {
            T candidate = all[i];
            if (candidate != null && candidate.gameObject.scene.IsValid())
                result.Add(candidate);
        }

        return result.ToArray();
    }
}
