using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

public sealed class AddressableMaterialLoader
{
    private static readonly string[] MaterialExtensions = { ".mat" };

    private readonly Dictionary<string, AsyncOperationHandle<Material>> _handlesByLogicalKey =
        new Dictionary<string, AsyncOperationHandle<Material>>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, Material> _cacheByLogicalKey =
        new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _knownAddressableMaterialKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, List<Action<Material>>> _pendingByLogicalKey =
        new Dictionary<string, List<Action<Material>>>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _loadingLogicalKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public IEnumerator LoadMaterial(string keyOrPath, Action<Material> onLoaded)
    {
        string logicalKey = string.IsNullOrWhiteSpace(keyOrPath) ? string.Empty : keyOrPath.Trim();
        if (string.IsNullOrEmpty(logicalKey))
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        if (_cacheByLogicalKey.TryGetValue(logicalKey, out Material cachedMaterial))
        {
            onLoaded?.Invoke(cachedMaterial);
            yield break;
        }

        bool completed = false;
        void Complete(Material material)
        {
            if (completed)
                return;

            completed = true;
            onLoaded?.Invoke(material);
        }

        if (!_pendingByLogicalKey.TryGetValue(logicalKey, out List<Action<Material>> pending))
        {
            pending = new List<Action<Material>>(2);
            _pendingByLogicalKey[logicalKey] = pending;
        }
        pending.Add(Complete);

        if (!_loadingLogicalKeys.Contains(logicalKey))
        {
            _loadingLogicalKeys.Add(logicalKey);

            Material loadedMaterial = null;
            yield return LoadFromAddressables(logicalKey, material => loadedMaterial = material);

            _loadingLogicalKeys.Remove(logicalKey);
            if (loadedMaterial != null)
                _cacheByLogicalKey[logicalKey] = loadedMaterial;

            FlushPending(logicalKey, loadedMaterial);
        }

        while (!completed)
            yield return null;
    }

    public void ReleaseAll()
    {
        if (_handlesByLogicalKey.Count > 0)
        {
            foreach (KeyValuePair<string, AsyncOperationHandle<Material>> pair in _handlesByLogicalKey)
            {
                AsyncOperationHandle<Material> handle = pair.Value;
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            _handlesByLogicalKey.Clear();
        }

        _cacheByLogicalKey.Clear();
        _knownAddressableMaterialKeys.Clear();
        _pendingByLogicalKey.Clear();
        _loadingLogicalKeys.Clear();
    }

    private IEnumerator LoadFromAddressables(string logicalKey, Action<Material> onLoaded)
    {
        List<string> candidates = BuildAddressableCandidates(logicalKey);
        for (int i = 0; i < candidates.Count; i++)
        {
            string candidateKey = candidates[i];
            bool hasLocation;
            if (_knownAddressableMaterialKeys.Contains(candidateKey))
            {
                hasLocation = true;
            }
            else
            {
                AsyncOperationHandle<IList<IResourceLocation>> locationsHandle;
                try
                {
                    locationsHandle = Addressables.LoadResourceLocationsAsync(candidateKey, typeof(Material));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[AddressableMaterialLoader] Failed to query material locations for '{candidateKey}'. {ex.Message}");
                    continue;
                }

                yield return locationsHandle;

                hasLocation = locationsHandle.Status == AsyncOperationStatus.Succeeded &&
                              locationsHandle.Result != null &&
                              locationsHandle.Result.Count > 0;

                if (hasLocation)
                    _knownAddressableMaterialKeys.Add(candidateKey);

                if (locationsHandle.IsValid())
                    Addressables.Release(locationsHandle);
            }

            if (!hasLocation)
                continue;

            AsyncOperationHandle<Material> handle;
            try
            {
                handle = Addressables.LoadAssetAsync<Material>(candidateKey);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AddressableMaterialLoader] Failed to start material load for '{candidateKey}'. {ex.Message}");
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

    private void ReplaceHandle(string logicalKey, AsyncOperationHandle<Material> newHandle)
    {
        if (_handlesByLogicalKey.TryGetValue(logicalKey, out AsyncOperationHandle<Material> existingHandle))
        {
            if (existingHandle.IsValid())
                Addressables.Release(existingHandle);
        }

        _handlesByLogicalKey[logicalKey] = newHandle;
    }

    private void FlushPending(string logicalKey, Material material)
    {
        if (!_pendingByLogicalKey.TryGetValue(logicalKey, out List<Action<Material>> pending))
            return;

        _pendingByLogicalKey.Remove(logicalKey);
        for (int i = 0; i < pending.Count; i++)
            pending[i]?.Invoke(material);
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

        for (int i = 0; i < MaterialExtensions.Length; i++)
        {
            string ext = MaterialExtensions[i];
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

