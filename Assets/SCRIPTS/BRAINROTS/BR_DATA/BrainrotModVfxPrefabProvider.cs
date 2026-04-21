using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class BrainrotModVfxPrefabProvider
{
    private static AddressableGameObjectLoader _loader = new AddressableGameObjectLoader();
    private static readonly HashSet<string> WarnedMissingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static IEnumerator LoadPrefab(BrainrotModDefinition mod, Action<GameObject> onLoaded)
    {
        if (mod == null)
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        string key = string.IsNullOrWhiteSpace(mod.vfxPrefabAddressKey)
            ? string.Empty
            : mod.vfxPrefabAddressKey.Trim();

        if (string.IsNullOrWhiteSpace(key))
        {
            onLoaded?.Invoke(mod.vfxPrefab);
            yield break;
        }

        GameObject loadedPrefab = null;
        yield return _loader.LoadPrefab(key, prefab => loadedPrefab = prefab);

        if (loadedPrefab == null && WarnedMissingKeys.Add(key))
            Debug.LogWarning($"[BrainrotModVfxPrefabProvider] Prefab not found by key: '{key}'");

        onLoaded?.Invoke(loadedPrefab != null ? loadedPrefab : mod.vfxPrefab);
    }

    public static IEnumerator PrewarmPrefab(BrainrotModDefinition mod)
    {
        if (mod == null)
            yield break;

        string key = string.IsNullOrWhiteSpace(mod.vfxPrefabAddressKey)
            ? string.Empty
            : mod.vfxPrefabAddressKey.Trim();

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
