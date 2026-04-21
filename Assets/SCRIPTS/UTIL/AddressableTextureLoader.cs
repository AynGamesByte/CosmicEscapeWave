using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

public sealed class AddressableTextureLoader
{
    private static readonly string[] TextureExtensions = { ".png", ".jpg", ".jpeg", ".tga", ".psd", ".webp" };

    private readonly Dictionary<string, AsyncOperationHandle<Texture2D>> _handlesByLogicalKey =
        new Dictionary<string, AsyncOperationHandle<Texture2D>>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, Texture2D> _cacheByLogicalKey =
        new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _knownAddressableTextureKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, List<Action<Texture2D>>> _pendingByLogicalKey =
        new Dictionary<string, List<Action<Texture2D>>>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _loadingLogicalKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public IEnumerator LoadTexture(string keyOrPath, Action<Texture2D> onLoaded)
    {
        string logicalKey = string.IsNullOrWhiteSpace(keyOrPath) ? string.Empty : keyOrPath.Trim();
        if (string.IsNullOrEmpty(logicalKey))
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        if (_cacheByLogicalKey.TryGetValue(logicalKey, out Texture2D cachedTexture))
        {
            onLoaded?.Invoke(cachedTexture);
            yield break;
        }

        bool completed = false;
        void Complete(Texture2D texture)
        {
            if (completed)
                return;

            completed = true;
            onLoaded?.Invoke(texture);
        }

        if (!_pendingByLogicalKey.TryGetValue(logicalKey, out List<Action<Texture2D>> pending))
        {
            pending = new List<Action<Texture2D>>(2);
            _pendingByLogicalKey[logicalKey] = pending;
        }
        pending.Add(Complete);

        if (!_loadingLogicalKeys.Contains(logicalKey))
        {
            _loadingLogicalKeys.Add(logicalKey);

            Texture2D loadedTexture = null;
            yield return LoadFromAddressables(logicalKey, texture => loadedTexture = texture);

            _loadingLogicalKeys.Remove(logicalKey);
            if (loadedTexture != null)
                _cacheByLogicalKey[logicalKey] = loadedTexture;

            FlushPending(logicalKey, loadedTexture);
        }

        while (!completed)
            yield return null;
    }

    public void ReleaseAll()
    {
        if (_handlesByLogicalKey.Count > 0)
        {
            foreach (KeyValuePair<string, AsyncOperationHandle<Texture2D>> pair in _handlesByLogicalKey)
            {
                AsyncOperationHandle<Texture2D> handle = pair.Value;
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            _handlesByLogicalKey.Clear();
        }

        _cacheByLogicalKey.Clear();
        _knownAddressableTextureKeys.Clear();
        _pendingByLogicalKey.Clear();
        _loadingLogicalKeys.Clear();
    }

    private IEnumerator LoadFromAddressables(string logicalKey, Action<Texture2D> onLoaded)
    {
        List<string> candidates = BuildAddressableCandidates(logicalKey);
        for (int i = 0; i < candidates.Count; i++)
        {
            string candidateKey = candidates[i];
            bool hasLocation;
            if (_knownAddressableTextureKeys.Contains(candidateKey))
            {
                hasLocation = true;
            }
            else
            {
                AsyncOperationHandle<IList<IResourceLocation>> locationsHandle;
                try
                {
                    locationsHandle = Addressables.LoadResourceLocationsAsync(candidateKey, typeof(Texture2D));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[AddressableTextureLoader] Failed to query texture locations for '{candidateKey}'. {ex.Message}");
                    continue;
                }

                yield return locationsHandle;

                hasLocation = locationsHandle.Status == AsyncOperationStatus.Succeeded &&
                              locationsHandle.Result != null &&
                              locationsHandle.Result.Count > 0;

                if (hasLocation)
                    _knownAddressableTextureKeys.Add(candidateKey);

                if (locationsHandle.IsValid())
                    Addressables.Release(locationsHandle);
            }

            if (!hasLocation)
                continue;

            AsyncOperationHandle<Texture2D> handle;
            try
            {
                handle = Addressables.LoadAssetAsync<Texture2D>(candidateKey);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AddressableTextureLoader] Failed to start texture load for '{candidateKey}'. {ex.Message}");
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

    private void ReplaceHandle(string logicalKey, AsyncOperationHandle<Texture2D> newHandle)
    {
        if (_handlesByLogicalKey.TryGetValue(logicalKey, out AsyncOperationHandle<Texture2D> existingHandle))
        {
            if (existingHandle.IsValid())
                Addressables.Release(existingHandle);
        }

        _handlesByLogicalKey[logicalKey] = newHandle;
    }

    private void FlushPending(string logicalKey, Texture2D texture)
    {
        if (!_pendingByLogicalKey.TryGetValue(logicalKey, out List<Action<Texture2D>> pending))
            return;

        _pendingByLogicalKey.Remove(logicalKey);
        for (int i = 0; i < pending.Count; i++)
            pending[i]?.Invoke(texture);
    }

    private static List<string> BuildAddressableCandidates(string rawPath)
    {
        var result = new List<string>(10);
        if (string.IsNullOrWhiteSpace(rawPath))
            return result;

        string path = rawPath.Trim().Replace('\\', '/');
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddCandidate(path, result, used);

        bool hasAssetsPrefix = path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase);
        if (!hasAssetsPrefix)
            AddCandidate("Assets/" + path, result, used);

        for (int i = 0; i < TextureExtensions.Length; i++)
        {
            string ext = TextureExtensions[i];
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

