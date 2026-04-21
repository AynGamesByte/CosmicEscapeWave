using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class BrainrotVisualPrefabProvider
{
    private static AddressableGameObjectLoader _loader = new AddressableGameObjectLoader();
    private static readonly HashSet<string> WarnedMissingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static IEnumerator LoadPrefab(BrainrotDefinition definition, Action<GameObject> onLoaded)
    {
        if (definition == null)
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        string key = string.IsNullOrWhiteSpace(definition.visualPrefabAddressKey)
            ? string.Empty
            : definition.visualPrefabAddressKey.Trim();

        if (string.IsNullOrWhiteSpace(key))
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        GameObject loadedPrefab = null;
        yield return _loader.LoadPrefab(key, prefab => loadedPrefab = prefab);

        if (loadedPrefab == null && WarnedMissingKeys.Add(key))
            Debug.LogWarning($"[BrainrotVisualPrefabProvider] Prefab not found by key: '{key}'");

        onLoaded?.Invoke(loadedPrefab);
    }

    public static IEnumerator PrewarmPrefab(BrainrotDefinition definition)
    {
        if (definition == null)
            yield break;

        string key = string.IsNullOrWhiteSpace(definition.visualPrefabAddressKey)
            ? string.Empty
            : definition.visualPrefabAddressKey.Trim();

        if (string.IsNullOrWhiteSpace(key))
            yield break;

        yield return _loader.LoadPrefab(key, _ => { });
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
