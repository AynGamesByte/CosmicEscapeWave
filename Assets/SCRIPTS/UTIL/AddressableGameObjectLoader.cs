using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

public sealed class AddressableGameObjectLoader
{
    private static readonly string[] PrefabExtensions = { ".prefab" };

    private readonly Dictionary<string, AsyncOperationHandle<GameObject>> _handlesByLogicalKey =
        new Dictionary<string, AsyncOperationHandle<GameObject>>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, GameObject> _cacheByLogicalKey =
        new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _knownAddressablePrefabKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, List<Action<GameObject>>> _pendingByLogicalKey =
        new Dictionary<string, List<Action<GameObject>>>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _loadingLogicalKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public IEnumerator LoadPrefab(string keyOrPath, Action<GameObject> onLoaded)
    {
        string logicalKey = string.IsNullOrWhiteSpace(keyOrPath) ? string.Empty : keyOrPath.Trim();
        if (string.IsNullOrEmpty(logicalKey))
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        if (_cacheByLogicalKey.TryGetValue(logicalKey, out GameObject cachedPrefab))
        {
            onLoaded?.Invoke(cachedPrefab);
            yield break;
        }

        bool completed = false;
        void Complete(GameObject prefab)
        {
            if (completed)
                return;

            completed = true;
            onLoaded?.Invoke(prefab);
        }

        if (!_pendingByLogicalKey.TryGetValue(logicalKey, out List<Action<GameObject>> pending))
        {
            pending = new List<Action<GameObject>>(2);
            _pendingByLogicalKey[logicalKey] = pending;
        }
        pending.Add(Complete);

        if (!_loadingLogicalKeys.Contains(logicalKey))
        {
            _loadingLogicalKeys.Add(logicalKey);

            GameObject loadedPrefab = null;
            yield return LoadFromAddressables(logicalKey, prefab => loadedPrefab = prefab);

            _loadingLogicalKeys.Remove(logicalKey);
            if (loadedPrefab != null)
                _cacheByLogicalKey[logicalKey] = loadedPrefab;

            FlushPending(logicalKey, loadedPrefab);
        }

        while (!completed)
            yield return null;
    }

    public void ReleaseAll()
    {
        if (_handlesByLogicalKey.Count > 0)
        {
            foreach (KeyValuePair<string, AsyncOperationHandle<GameObject>> pair in _handlesByLogicalKey)
            {
                AsyncOperationHandle<GameObject> handle = pair.Value;
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            _handlesByLogicalKey.Clear();
        }

        _cacheByLogicalKey.Clear();
        _knownAddressablePrefabKeys.Clear();
        _pendingByLogicalKey.Clear();
        _loadingLogicalKeys.Clear();
    }

    private IEnumerator LoadFromAddressables(string logicalKey, Action<GameObject> onLoaded)
    {
        List<string> candidates = BuildAddressableCandidates(logicalKey);
        for (int i = 0; i < candidates.Count; i++)
        {
            string candidateKey = candidates[i];
            bool hasLocation;
            if (_knownAddressablePrefabKeys.Contains(candidateKey))
            {
                hasLocation = true;
            }
            else
            {
                AsyncOperationHandle<IList<IResourceLocation>> locationsHandle;
                try
                {
                    locationsHandle = Addressables.LoadResourceLocationsAsync(candidateKey, typeof(GameObject));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[AddressableGameObjectLoader] Failed to query prefab locations for '{candidateKey}'. {ex.Message}");
                    continue;
                }

                yield return locationsHandle;

                bool locationsResolved = locationsHandle.Status == AsyncOperationStatus.Succeeded;
                hasLocation = locationsResolved &&
                              locationsHandle.Result != null &&
                              locationsHandle.Result.Count > 0;

                if (locationsResolved && hasLocation)
                    _knownAddressablePrefabKeys.Add(candidateKey);

                if (locationsHandle.IsValid())
                    Addressables.Release(locationsHandle);
            }

            if (!hasLocation)
                continue;

            AsyncOperationHandle<GameObject> handle;
            try
            {
                handle = Addressables.LoadAssetAsync<GameObject>(candidateKey);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AddressableGameObjectLoader] Failed to start prefab load for '{candidateKey}'. {ex.Message}");
                continue;
            }

            yield return handle;

            if (handle.Status == AsyncOperationStatus.Succeeded && handle.Result != null)
            {
                ReplaceHandle(logicalKey, handle);
                onLoaded?.Invoke(handle.Result);
                yield break;
            }

            if (handle.IsValid())
                Addressables.Release(handle);
        }

        onLoaded?.Invoke(null);
    }

    private void ReplaceHandle(string logicalKey, AsyncOperationHandle<GameObject> newHandle)
    {
        if (_handlesByLogicalKey.TryGetValue(logicalKey, out AsyncOperationHandle<GameObject> existingHandle))
        {
            if (existingHandle.IsValid())
                Addressables.Release(existingHandle);
        }

        _handlesByLogicalKey[logicalKey] = newHandle;
    }

    private void FlushPending(string logicalKey, GameObject prefab)
    {
        if (!_pendingByLogicalKey.TryGetValue(logicalKey, out List<Action<GameObject>> pending))
            return;

        _pendingByLogicalKey.Remove(logicalKey);
        for (int i = 0; i < pending.Count; i++)
            pending[i]?.Invoke(prefab);
    }

    private static List<string> BuildAddressableCandidates(string rawPath)
    {
        var result = new List<string>(8);
        if (string.IsNullOrWhiteSpace(rawPath))
            return result;

        string path = rawPath.Trim().Replace('\\', '/');
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddCandidate(path, result, used);

        bool hasAssetsPrefix = path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase);
        if (!hasAssetsPrefix)
            AddCandidate("Assets/" + path, result, used);

        for (int i = 0; i < PrefabExtensions.Length; i++)
        {
            string ext = PrefabExtensions[i];
            if (path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                continue;

            AddCandidate(path + ext, result, used);
            if (!hasAssetsPrefix)
                AddCandidate("Assets/" + path + ext, result, used);
        }

        return result;
    }

    private static void AddCandidate(string candidate, List<string> result, HashSet<string> used)
    {
        if (string.IsNullOrWhiteSpace(candidate))
            return;

        if (used.Add(candidate))
            result.Add(candidate);
    }
}

