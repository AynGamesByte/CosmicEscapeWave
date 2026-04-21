using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

public sealed class AddressableAudioClipLoader
{
    private static readonly string[] AddressableAudioExtensions = { ".mp3", ".wav", ".ogg", ".aiff", ".aif", ".flac" };

    private readonly Dictionary<string, AsyncOperationHandle<AudioClip>> _handlesByLogicalKey =
        new Dictionary<string, AsyncOperationHandle<AudioClip>>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _knownAddressableAudioKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _missingAddressableAudioKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public IEnumerator LoadClip(string keyOrPath, Action<AudioClip> onLoaded)
    {
        string key = string.IsNullOrWhiteSpace(keyOrPath) ? string.Empty : keyOrPath.Trim();
        if (string.IsNullOrEmpty(key))
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        yield return LoadFromAddressables(key, onLoaded);
    }

    public void Release(string logicalKey)
    {
        if (string.IsNullOrWhiteSpace(logicalKey))
            return;

        if (!_handlesByLogicalKey.TryGetValue(logicalKey, out AsyncOperationHandle<AudioClip> handle))
            return;

        if (handle.IsValid())
            Addressables.Release(handle);

        _handlesByLogicalKey.Remove(logicalKey);
    }

    public void ReleaseAll()
    {
        if (_handlesByLogicalKey.Count <= 0)
            return;

        foreach (KeyValuePair<string, AsyncOperationHandle<AudioClip>> pair in _handlesByLogicalKey)
        {
            AsyncOperationHandle<AudioClip> handle = pair.Value;
            if (handle.IsValid())
                Addressables.Release(handle);
        }

        _handlesByLogicalKey.Clear();
    }

    private IEnumerator LoadFromAddressables(string logicalKey, Action<AudioClip> onLoaded)
    {
        List<string> candidates = BuildAddressableCandidates(logicalKey);
        for (int i = 0; i < candidates.Count; i++)
        {
            string candidateKey = candidates[i];
            bool hasLocation;
            if (_knownAddressableAudioKeys.Contains(candidateKey))
            {
                hasLocation = true;
            }
            else if (_missingAddressableAudioKeys.Contains(candidateKey))
            {
                hasLocation = false;
            }
            else
            {
                AsyncOperationHandle<IList<IResourceLocation>> locationsHandle =
                    Addressables.LoadResourceLocationsAsync(candidateKey, typeof(AudioClip));
                yield return locationsHandle;

                hasLocation = locationsHandle.Status == AsyncOperationStatus.Succeeded &&
                              locationsHandle.Result != null &&
                              locationsHandle.Result.Count > 0;

                if (hasLocation)
                    _knownAddressableAudioKeys.Add(candidateKey);
                else
                    _missingAddressableAudioKeys.Add(candidateKey);

                if (locationsHandle.IsValid())
                    Addressables.Release(locationsHandle);
            }

            if (!hasLocation)
                continue;

            AsyncOperationHandle<AudioClip> handle = Addressables.LoadAssetAsync<AudioClip>(candidateKey);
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

    private void ReplaceHandle(string logicalKey, AsyncOperationHandle<AudioClip> newHandle)
    {
        if (_handlesByLogicalKey.TryGetValue(logicalKey, out AsyncOperationHandle<AudioClip> existingHandle))
        {
            if (existingHandle.IsValid())
                Addressables.Release(existingHandle);
        }

        _handlesByLogicalKey[logicalKey] = newHandle;
    }

    private static List<string> BuildAddressableCandidates(string rawPath)
    {
        var result = new List<string>(12);
        if (string.IsNullOrWhiteSpace(rawPath))
            return result;

        string path = rawPath.Trim().Replace('\\', '/');
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddCandidate(path, result, used);

        bool hasAssetsPrefix = path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase);
        if (!hasAssetsPrefix)
            AddCandidate("Assets/" + path, result, used);

        for (int i = 0; i < AddressableAudioExtensions.Length; i++)
        {
            string ext = AddressableAudioExtensions[i];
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

