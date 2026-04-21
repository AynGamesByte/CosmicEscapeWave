using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class PetVisualPrefabProvider
{
    private static AddressableGameObjectLoader _loader = new AddressableGameObjectLoader();
    private static readonly HashSet<string> WarnedMissingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static IEnumerator LoadPrefab(PetDefinition definition, Action<GameObject> onLoaded)
    {
        if (definition == null)
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        string key = definition.PrefabAddressKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        GameObject loadedPrefab = null;
        yield return _loader.LoadPrefab(key, prefab => loadedPrefab = prefab);

        if (loadedPrefab == null && WarnedMissingKeys.Add(key))
            Debug.LogWarning($"[PetVisualPrefabProvider] Prefab not found by key: '{key}'", definition);

        onLoaded?.Invoke(loadedPrefab);
    }

    public static IEnumerator PrewarmPrefab(PetDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.PrefabAddressKey))
            yield break;

        yield return _loader.LoadPrefab(definition.PrefabAddressKey, _ => { });
    }

    public static void ReleaseAll()
    {
        _loader.ReleaseAll();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnSubsystemRegistration()
    {
        _loader.ReleaseAll();
        _loader = new AddressableGameObjectLoader();
        WarnedMissingKeys.Clear();
    }
}
