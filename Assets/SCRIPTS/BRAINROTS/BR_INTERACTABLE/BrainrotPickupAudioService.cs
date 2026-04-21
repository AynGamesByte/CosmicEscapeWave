using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BrainrotPickupAudioService : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private BrainrotDatabase database;
    [SerializeField] private AudioSource outputSource;

    [Header("Preload")]
    [SerializeField] private bool preloadOnStart = true;
    [SerializeField] private bool dontDestroyOnLoad = false;
    [SerializeField] private int preloadsPerFrame = 2;

    [Header("Mix")]
    [SerializeField] [Range(0f, 1f)] private float masterVolume = 1f;

    private static BrainrotPickupAudioService _instance;

    private readonly Dictionary<string, AudioClip> _clipByKey = new Dictionary<string, AudioClip>(128);
    private readonly Dictionary<string, List<float>> _pendingVolumesByKey = new Dictionary<string, List<float>>(64);
    private readonly HashSet<string> _loadingKeys = new HashSet<string>();
    private readonly HashSet<string> _missingKeys = new HashSet<string>();
    private readonly AddressableAudioClipLoader _audioLoader = new AddressableAudioClipLoader();

    public static void PlayPickup(string definitionId)
    {
        if (string.IsNullOrWhiteSpace(definitionId)) return;

        var service = _instance != null ? _instance : FindObjectOfType<BrainrotPickupAudioService>();
        if (service == null) return;

        service.PlayPickupInternal(definitionId);
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        if (dontDestroyOnLoad)
            DontDestroyOnLoad(gameObject);

        EnsureAudioSource();
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;

        _audioLoader.ReleaseAll();
    }

    private void Start()
    {
        if (!preloadOnStart) return;
        if (database == null)
        {
            Debug.LogWarning("BrainrotPickupAudioService: BrainrotDatabase is not assigned.");
            return;
        }

        StartCoroutine(PreloadAllRoutine());
    }

    private void EnsureAudioSource()
    {
        if (outputSource == null)
            outputSource = GetComponent<AudioSource>();
        if (outputSource == null)
            outputSource = gameObject.AddComponent<AudioSource>();

        outputSource.playOnAwake = false;
        outputSource.loop = false;
        outputSource.spatialBlend = 0f;
    }

    private void PlayPickupInternal(string definitionId)
    {
        if (database == null) return;

        database.Warmup();
        var definition = database.GetBrainrot(definitionId);
        if (definition == null) return;

        var key = definition.pickupSfxAddressKey;
        if (string.IsNullOrWhiteSpace(key)) return;

        float volume = Mathf.Clamp01(definition.pickupSfxVolume);
        TryPlayByKey(key, volume);
    }

    private void TryPlayByKey(string key, float volume)
    {
        if (_clipByKey.TryGetValue(key, out var clip) && clip != null)
        {
            PlayClip(clip, volume);
            return;
        }

        if (_missingKeys.Contains(key)) return;

        if (!_pendingVolumesByKey.TryGetValue(key, out var pending))
        {
            pending = new List<float>(2);
            _pendingVolumesByKey[key] = pending;
        }
        pending.Add(volume);

        if (_loadingKeys.Contains(key)) return;

        _loadingKeys.Add(key);
        StartCoroutine(LoadClipRoutine(key));
    }

    private IEnumerator PreloadAllRoutine()
    {
        database.Warmup();

        int loadedThisFrame = 0;
        int batchSize = Mathf.Max(1, preloadsPerFrame);

        for (int i = 0; i < database.brainrots.Count; i++)
        {
            var definition = database.brainrots[i];
            if (definition == null) continue;

            var key = definition.pickupSfxAddressKey;
            if (string.IsNullOrWhiteSpace(key)) continue;
            if (_clipByKey.ContainsKey(key) || _missingKeys.Contains(key) || _loadingKeys.Contains(key))
                continue;

            _loadingKeys.Add(key);
            yield return LoadClipRoutine(key);

            loadedThisFrame++;
            if (loadedThisFrame >= batchSize)
            {
                loadedThisFrame = 0;
                yield return null;
            }
        }
    }

    private IEnumerator LoadClipRoutine(string key)
    {
        AudioClip clip = null;
        yield return _audioLoader.LoadClip(key, loaded => clip = loaded);

        if (clip != null)
            _clipByKey[key] = clip;
        else
            _missingKeys.Add(key);

        _loadingKeys.Remove(key);
        FlushPending(key, clip);
    }

    private void FlushPending(string key, AudioClip clip)
    {
        if (!_pendingVolumesByKey.TryGetValue(key, out var pending)) return;
        _pendingVolumesByKey.Remove(key);
        if (clip == null) return;

        for (int i = 0; i < pending.Count; i++)
            PlayClip(clip, pending[i]);
    }

    private void PlayClip(AudioClip clip, float volume)
    {
        if (clip == null || outputSource == null) return;
        outputSource.PlayOneShot(clip, Mathf.Clamp01(volume * masterVolume));
    }
}
