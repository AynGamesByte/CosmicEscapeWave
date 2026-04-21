using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

public sealed class MoneyCollectAudioService : MonoBehaviour
{
    [Header("Audio Key")]
    [Tooltip("Addressables key.")]
    [FormerlySerializedAs("collectSfxResourcePath")]
    [SerializeField] private string collectSfxAddressKey = "SFX/MoneyCollect";
    [SerializeField] private bool preloadOnStart = true;

    [Header("Output")]
    [SerializeField] private AudioSource outputSource;
    [SerializeField] [Range(0f, 1f)] private float masterVolume = 1f;
    [SerializeField] private bool createSourceIfMissing = true;

    private static MoneyCollectAudioService _instance;

    private AudioClip _clip;
    private bool _loadRequested;
    private readonly AddressableAudioClipLoader _audioLoader = new AddressableAudioClipLoader();

    public static void PlayCollect(float volumeScale = 1f)
    {
        MoneyCollectAudioService service = _instance != null ? _instance : FindObjectOfType<MoneyCollectAudioService>();
        if (service == null)
            return;

        service.PlayInternal(volumeScale);
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        EnsureOutputSource();
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;

        _audioLoader.ReleaseAll();
    }

    private void Start()
    {
        if (preloadOnStart)
            RequestClipLoad();
    }

    private void EnsureOutputSource()
    {
        if (outputSource == null)
            outputSource = GetComponent<AudioSource>();

        if (outputSource == null && createSourceIfMissing)
            outputSource = gameObject.AddComponent<AudioSource>();

        if (outputSource == null)
            return;

        outputSource.playOnAwake = false;
        outputSource.loop = false;
        outputSource.spatialBlend = 0f;
    }

    private void PlayInternal(float volumeScale)
    {
        if (outputSource == null)
            return;

        if (_clip == null)
        {
            RequestClipLoad();
            return;
        }

        float volume = Mathf.Clamp01(masterVolume * Mathf.Clamp01(volumeScale));
        outputSource.PlayOneShot(_clip, volume);
    }

    private void RequestClipLoad()
    {
        if (_clip != null)
            return;
        if (_loadRequested)
            return;
        if (string.IsNullOrWhiteSpace(collectSfxAddressKey))
            return;

        _loadRequested = true;
        StartCoroutine(LoadClipRoutine(collectSfxAddressKey.Trim()));
    }

    private IEnumerator LoadClipRoutine(string path)
    {
        AudioClip clip = null;
        yield return _audioLoader.LoadClip(path, loaded => clip = loaded);

        _clip = clip;
        _loadRequested = false;
    }
}

