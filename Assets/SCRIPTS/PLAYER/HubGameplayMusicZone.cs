using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(BoxCollider))]
public sealed class HubGameplayMusicZone : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Transform playerRoot;
    [SerializeField] private bool autoFindPlayer = true;

    [Header("Audio Keys")]
    [Tooltip("Addressables key.")]
    [FormerlySerializedAs("hubMusicResourcePath")]
    [SerializeField] private string hubMusicAddressKey = "Music/Hub";
    [Tooltip("Addressables key.")]
    [FormerlySerializedAs("gameplayMusicResourcePath")]
    [SerializeField] private string gameplayMusicAddressKey = "Music/Gameplay";

    [Header("Audio Sources")]
    [SerializeField] private AudioSource hubSource;
    [SerializeField] private AudioSource gameplaySource;
    [SerializeField] private bool createSourcesIfMissing = true;

    [Header("Mix")]
    [SerializeField] private float hubVolume = 0.8f;
    [SerializeField] private float gameplayVolume = 0.8f;
    [SerializeField] private float crossfadeSeconds = 1.5f;
    [SerializeField] private bool useUnscaledTime = false;

    [Header("State")]
    [SerializeField] private bool defaultInHub = true;
    [SerializeField] private bool setInitialStateByPosition = true;

    private BoxCollider _zone;
    private bool _loaded;
    private bool _targetInHub;
    private readonly AddressableAudioClipLoader _audioLoader = new AddressableAudioClipLoader();

    private void Awake()
    {
        _zone = GetComponent<BoxCollider>();
        _zone.isTrigger = true;

        if (autoFindPlayer && playerRoot == null)
        {
            PlayerController player = FindObjectOfType<PlayerController>();
            if (player != null)
                playerRoot = player.transform.root;
        }

        EnsureAudioSources();
    }

    private void Start()
    {
        _targetInHub = ResolveInitialInHub();
        ApplyImmediateVolumes(_targetInHub);
        StartCoroutine(LoadMusicRoutine());
    }

    private void Update()
    {
        if (!_loaded)
            return;

        UpdateCrossfade();
    }

    private void OnDestroy()
    {
        _audioLoader.ReleaseAll();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayerCollider(other))
            return;

        _targetInHub = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayerCollider(other))
            return;

        if (!IsPlayerInsideZone())
            _targetInHub = false;
    }

    private IEnumerator LoadMusicRoutine()
    {
        yield return LoadClipToSource(hubMusicAddressKey, hubSource);
        yield return LoadClipToSource(gameplayMusicAddressKey, gameplaySource);

        _loaded = true;
        PlaySourcesIfReady();
        ApplyImmediateVolumes(_targetInHub);
    }

    private IEnumerator LoadClipToSource(string addressKey, AudioSource source)
    {
        if (source == null)
            yield break;
        if (string.IsNullOrWhiteSpace(addressKey))
            yield break;

        AudioClip clip = null;
        yield return _audioLoader.LoadClip(addressKey.Trim(), loaded => clip = loaded);

        if (clip == null)
        {
            Debug.LogWarning($"[HubGameplayMusicZone] AudioClip not found by key: '{addressKey}'.", this);
            yield break;
        }

        source.clip = clip;
    }

    private void PlaySourcesIfReady()
    {
        if (hubSource != null && hubSource.clip != null && !hubSource.isPlaying)
            hubSource.Play();

        if (gameplaySource != null && gameplaySource.clip != null && !gameplaySource.isPlaying)
            gameplaySource.Play();
    }

    private void UpdateCrossfade()
    {
        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        float duration = Mathf.Max(0.01f, crossfadeSeconds);

        float targetHub = _targetInHub ? hubVolume : 0f;
        float targetGameplay = _targetInHub ? 0f : gameplayVolume;

        if (hubSource != null)
        {
            float maxDelta = Mathf.Max(0.0001f, hubVolume) * (dt / duration);
            hubSource.volume = Mathf.MoveTowards(hubSource.volume, targetHub, maxDelta);
        }

        if (gameplaySource != null)
        {
            float maxDelta = Mathf.Max(0.0001f, gameplayVolume) * (dt / duration);
            gameplaySource.volume = Mathf.MoveTowards(gameplaySource.volume, targetGameplay, maxDelta);
        }
    }

    private bool ResolveInitialInHub()
    {
        if (!setInitialStateByPosition || playerRoot == null || _zone == null)
            return defaultInHub;

        return _zone.bounds.Contains(playerRoot.position);
    }

    private bool IsPlayerInsideZone()
    {
        if (playerRoot == null || _zone == null)
            return false;

        return _zone.bounds.Contains(playerRoot.position);
    }

    private bool IsPlayerCollider(Collider other)
    {
        if (other == null || playerRoot == null)
            return false;

        return other.transform.root == playerRoot;
    }

    private void EnsureAudioSources()
    {
        if (hubSource == null)
            hubSource = FindOrCreateSource("HubMusicSource");

        if (gameplaySource == null)
            gameplaySource = FindOrCreateSource("GameplayMusicSource");

        ConfigureSource(hubSource);
        ConfigureSource(gameplaySource);
    }

    private AudioSource FindOrCreateSource(string sourceObjectName)
    {
        if (!createSourcesIfMissing)
            return null;

        Transform child = transform.Find(sourceObjectName);
        if (child == null)
        {
            var go = new GameObject(sourceObjectName);
            go.transform.SetParent(transform, false);
            child = go.transform;
        }

        var source = child.GetComponent<AudioSource>();
        if (source == null)
            source = child.gameObject.AddComponent<AudioSource>();

        return source;
    }

    private static void ConfigureSource(AudioSource source)
    {
        if (source == null)
            return;

        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;
    }

    private void ApplyImmediateVolumes(bool inHub)
    {
        if (hubSource != null)
            hubSource.volume = inHub ? hubVolume : 0f;

        if (gameplaySource != null)
            gameplaySource.volume = inHub ? 0f : gameplayVolume;
    }
}

