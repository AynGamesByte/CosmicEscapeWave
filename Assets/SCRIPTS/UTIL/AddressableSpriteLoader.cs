using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

public sealed class AddressableSpriteLoader
{
    private static readonly string[] SpriteExtensions = { ".png", ".jpg", ".jpeg", ".tga", ".psd", ".webp" };

    private readonly Dictionary<string, AsyncOperationHandle<Sprite>> _handlesByLogicalKey =
        new Dictionary<string, AsyncOperationHandle<Sprite>>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, Sprite> _cacheByLogicalKey =
        new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _knownAddressableSpriteKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, List<Action<Sprite>>> _pendingByLogicalKey =
        new Dictionary<string, List<Action<Sprite>>>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _loadingLogicalKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public IEnumerator LoadSprite(string keyOrPath, Action<Sprite> onLoaded)
    {
        string logicalKey = string.IsNullOrWhiteSpace(keyOrPath) ? string.Empty : keyOrPath.Trim();
        if (string.IsNullOrEmpty(logicalKey))
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        if (_cacheByLogicalKey.TryGetValue(logicalKey, out Sprite cachedSprite))
        {
            onLoaded?.Invoke(cachedSprite);
            yield break;
        }

        bool completed = false;
        void Complete(Sprite sprite)
        {
            if (completed)
                return;

            completed = true;
            onLoaded?.Invoke(sprite);
        }

        if (!_pendingByLogicalKey.TryGetValue(logicalKey, out List<Action<Sprite>> pending))
        {
            pending = new List<Action<Sprite>>(2);
            _pendingByLogicalKey[logicalKey] = pending;
        }
        pending.Add(Complete);

        if (!_loadingLogicalKeys.Contains(logicalKey))
        {
            _loadingLogicalKeys.Add(logicalKey);

            Sprite loadedSprite = null;
            yield return LoadFromAddressables(logicalKey, sprite => loadedSprite = sprite);

            _loadingLogicalKeys.Remove(logicalKey);
            if (loadedSprite != null)
                _cacheByLogicalKey[logicalKey] = loadedSprite;

            FlushPending(logicalKey, loadedSprite);
        }

        while (!completed)
            yield return null;
    }

    public IEnumerator LoadSpriteWithRetry(string keyOrPath, int maxAttempts, float retryDelaySeconds, Action<Sprite> onLoaded)
    {
        int attempts = Mathf.Max(1, maxAttempts);
        float retryDelay = Mathf.Max(0f, retryDelaySeconds);

        Sprite loadedSprite = null;
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            loadedSprite = null;
            yield return LoadSprite(keyOrPath, sprite => loadedSprite = sprite);

            if (loadedSprite != null)
                break;

            if (attempt < attempts - 1)
            {
                if (retryDelay > 0f)
                    yield return new WaitForSecondsRealtime(retryDelay);
                else
                    yield return null;
            }
        }

        onLoaded?.Invoke(loadedSprite);
    }

    public void ReleaseAll()
    {
        if (_handlesByLogicalKey.Count > 0)
        {
            foreach (KeyValuePair<string, AsyncOperationHandle<Sprite>> pair in _handlesByLogicalKey)
            {
                AsyncOperationHandle<Sprite> handle = pair.Value;
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            _handlesByLogicalKey.Clear();
        }

        _cacheByLogicalKey.Clear();
        _knownAddressableSpriteKeys.Clear();
        _pendingByLogicalKey.Clear();
        _loadingLogicalKeys.Clear();
    }

    private IEnumerator LoadFromAddressables(string logicalKey, Action<Sprite> onLoaded)
    {
        List<string> candidates = BuildAddressableCandidates(logicalKey);
        for (int i = 0; i < candidates.Count; i++)
        {
            string candidateKey = candidates[i];
            bool hasLocation;
            if (_knownAddressableSpriteKeys.Contains(candidateKey))
            {
                hasLocation = true;
            }
            else
            {
                AsyncOperationHandle<IList<IResourceLocation>> locationsHandle;
                try
                {
                    locationsHandle = Addressables.LoadResourceLocationsAsync(candidateKey, typeof(Sprite));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[AddressableSpriteLoader] Failed to query sprite locations for '{candidateKey}'. {ex.Message}");
                    continue;
                }

                yield return locationsHandle;

                bool typedLocationsResolved = locationsHandle.Status == AsyncOperationStatus.Succeeded;
                hasLocation = typedLocationsResolved &&
                              locationsHandle.Result != null &&
                              locationsHandle.Result.Count > 0;

                bool anyLocationsResolved = false;
                if (!hasLocation)
                {
                    AsyncOperationHandle<IList<IResourceLocation>> anyLocationsHandle;
                    try
                    {
                        anyLocationsHandle = Addressables.LoadResourceLocationsAsync(candidateKey);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[AddressableSpriteLoader] Failed to query generic locations for '{candidateKey}'. {ex.Message}");
                        if (locationsHandle.IsValid())
                            Addressables.Release(locationsHandle);
                        continue;
                    }

                    yield return anyLocationsHandle;

                    anyLocationsResolved = anyLocationsHandle.Status == AsyncOperationStatus.Succeeded;
                    hasLocation = anyLocationsResolved &&
                                  anyLocationsHandle.Result != null &&
                                  anyLocationsHandle.Result.Count > 0;

                    if (anyLocationsHandle.IsValid())
                        Addressables.Release(anyLocationsHandle);
                }

                // Cache only successful location hits.
                // Missing sprite locations are intentionally retried on future requests,
                // because Addressables initialization/order can make early requests flaky.
                if (hasLocation)
                    _knownAddressableSpriteKeys.Add(candidateKey);

                if (locationsHandle.IsValid())
                    Addressables.Release(locationsHandle);
            }

            if (!hasLocation)
                continue;

            AsyncOperationHandle<Sprite> handle;
            try
            {
                handle = Addressables.LoadAssetAsync<Sprite>(candidateKey);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AddressableSpriteLoader] Failed to start sprite load for '{candidateKey}'. {ex.Message}");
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

    private void ReplaceHandle(string logicalKey, AsyncOperationHandle<Sprite> newHandle)
    {
        if (_handlesByLogicalKey.TryGetValue(logicalKey, out AsyncOperationHandle<Sprite> existingHandle))
        {
            if (existingHandle.IsValid())
                Addressables.Release(existingHandle);
        }

        _handlesByLogicalKey[logicalKey] = newHandle;
    }

    private void FlushPending(string logicalKey, Sprite sprite)
    {
        if (!_pendingByLogicalKey.TryGetValue(logicalKey, out List<Action<Sprite>> pending))
            return;

        _pendingByLogicalKey.Remove(logicalKey);
        for (int i = 0; i < pending.Count; i++)
            pending[i]?.Invoke(sprite);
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

        for (int i = 0; i < SpriteExtensions.Length; i++)
        {
            string ext = SpriteExtensions[i];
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

