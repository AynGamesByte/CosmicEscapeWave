using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class PetIconProvider
{
    private const int MaxLoadAttempts = 12;
    private const float RetryDelaySeconds = 0.5f;

    private static AddressableSpriteLoader _loader = new AddressableSpriteLoader();
    private static readonly HashSet<string> WarnedMissingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static IEnumerator LoadIcon(PetDefinition definition, Action<Sprite> onLoaded)
    {
        if (definition == null)
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        string key = definition.IconAddressKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        Sprite loadedSprite = null;
        for (int attempt = 0; attempt < MaxLoadAttempts; attempt++)
        {
            loadedSprite = null;
            yield return _loader.LoadSprite(key, sprite => loadedSprite = sprite);

            if (loadedSprite != null)
                break;

            if (attempt < MaxLoadAttempts - 1)
                yield return new WaitForSecondsRealtime(RetryDelaySeconds);
        }

        if (loadedSprite == null && WarnedMissingKeys.Add(key))
            Debug.LogWarning($"[PetIconProvider] Sprite not found by key: '{key}'", definition);

        onLoaded?.Invoke(loadedSprite);
    }

    public static IEnumerator PrewarmIcon(PetDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.IconAddressKey))
            yield break;

        yield return _loader.LoadSpriteWithRetry(definition.IconAddressKey, MaxLoadAttempts, RetryDelaySeconds, _ => { });
    }

    public static void ReleaseAll()
    {
        _loader.ReleaseAll();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnSubsystemRegistration()
    {
        _loader.ReleaseAll();
        _loader = new AddressableSpriteLoader();
        WarnedMissingKeys.Clear();
    }
}
