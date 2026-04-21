using System;
using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UiGameplayAudioService : MonoBehaviour
{
    [Header("Audio Keys")]
    [SerializeField] private string vipPurchaseAddressKey = "SFX/VipPurchase";
    [SerializeField] private string petRollTickAddressKey = "SFX/PetRollTick";
    [SerializeField] private string petRollWinAddressKey = "SFX/PetRollWin";
    [SerializeField] private string gemsPurchaseAddressKey = "SFX/GemsPurchase";
    [SerializeField] private bool preloadOnStart = true;

    [Header("Mix")]
    [SerializeField] [Range(0f, 1f)] private float masterVolume = 1f;
    [SerializeField] [Range(0f, 1f)] private float vipPurchaseVolume = 1f;
    [SerializeField] [Range(0f, 1f)] private float petRollTickVolume = 0.7f;
    [SerializeField] [Range(0f, 1f)] private float petRollWinVolume = 1f;
    [SerializeField] [Range(0f, 1f)] private float gemsPurchaseVolume = 1f;

    private static UiGameplayAudioService _instance;

    private readonly AddressableAudioClipLoader _audioLoader = new AddressableAudioClipLoader();

    private AudioSource _outputSource;

    private AudioClip _vipPurchaseClip;
    private AudioClip _petRollTickClip;
    private AudioClip _petRollWinClip;
    private AudioClip _gemsPurchaseClip;

    private bool _vipPurchaseLoadRequested;
    private bool _petRollTickLoadRequested;
    private bool _petRollWinLoadRequested;
    private bool _gemsPurchaseLoadRequested;

    private bool _vipPurchaseMissing;
    private bool _petRollTickMissing;
    private bool _petRollWinMissing;
    private bool _gemsPurchaseMissing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    public static void PlayVipPurchase(float volumeScale = 1f)
    {
        UiGameplayAudioService service = EnsureInstance();
        if (service == null)
            return;

        service.PlayVipPurchaseInternal(volumeScale);
    }

    public static void PlayPetRollTick(float volumeScale = 1f)
    {
        UiGameplayAudioService service = EnsureInstance();
        if (service == null)
            return;

        service.PlayPetRollTickInternal(volumeScale);
    }

    public static void PlayPetRollWin(float volumeScale = 1f)
    {
        UiGameplayAudioService service = EnsureInstance();
        if (service == null)
            return;

        service.PlayPetRollWinInternal(volumeScale);
    }

    public static void PlayGemsPurchase(float volumeScale = 1f)
    {
        UiGameplayAudioService service = EnsureInstance();
        if (service == null)
            return;

        service.PlayGemsPurchaseInternal(volumeScale);
    }

    private static UiGameplayAudioService EnsureInstance()
    {
        if (!Application.isPlaying)
            return null;

        if (_instance != null)
            return _instance;

        UiGameplayAudioService existing = FindExistingInstance();
        if (existing != null)
        {
            _instance = existing;
            existing.EnsureOutputSource();
            if (existing.preloadOnStart)
                existing.RequestAllClipLoads();

            return existing;
        }

        var go = new GameObject(nameof(UiGameplayAudioService));
        return go.AddComponent<UiGameplayAudioService>();
    }

    private static UiGameplayAudioService FindExistingInstance()
    {
        UiGameplayAudioService[] all = Resources.FindObjectsOfTypeAll<UiGameplayAudioService>();
        for (int i = 0; i < all.Length; i++)
        {
            UiGameplayAudioService candidate = all[i];
            if (candidate == null)
                continue;

            if (candidate.gameObject.scene.IsValid())
                return candidate;
        }

        return null;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureOutputSource();

        if (preloadOnStart)
            RequestAllClipLoads();
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;

        _audioLoader.ReleaseAll();
    }

    private void EnsureOutputSource()
    {
        if (_outputSource == null)
            _outputSource = GetComponent<AudioSource>();

        if (_outputSource == null)
            _outputSource = gameObject.AddComponent<AudioSource>();

        _outputSource.playOnAwake = false;
        _outputSource.loop = false;
        _outputSource.spatialBlend = 0f;
        _outputSource.volume = 1f;
    }

    private void RequestAllClipLoads()
    {
        RequestVipPurchaseClipLoad();
        RequestPetRollTickClipLoad();
        RequestPetRollWinClipLoad();
        RequestGemsPurchaseClipLoad();
    }

    private void PlayVipPurchaseInternal(float volumeScale)
    {
        if (_vipPurchaseClip == null)
        {
            RequestVipPurchaseClipLoad();
            return;
        }

        PlayClip(_vipPurchaseClip, vipPurchaseVolume, volumeScale);
    }

    private void PlayPetRollTickInternal(float volumeScale)
    {
        if (_petRollTickClip == null)
        {
            RequestPetRollTickClipLoad();
            return;
        }

        PlayClip(_petRollTickClip, petRollTickVolume, volumeScale);
    }

    private void PlayPetRollWinInternal(float volumeScale)
    {
        if (_petRollWinClip == null)
        {
            RequestPetRollWinClipLoad();
            return;
        }

        PlayClip(_petRollWinClip, petRollWinVolume, volumeScale);
    }

    private void PlayGemsPurchaseInternal(float volumeScale)
    {
        if (_gemsPurchaseClip == null)
        {
            RequestGemsPurchaseClipLoad();
            return;
        }

        PlayClip(_gemsPurchaseClip, gemsPurchaseVolume, volumeScale);
    }

    private void PlayClip(AudioClip clip, float clipVolume, float volumeScale)
    {
        EnsureOutputSource();
        if (_outputSource == null || clip == null)
            return;

        float volume = Mathf.Clamp01(masterVolume * Mathf.Clamp01(clipVolume) * Mathf.Clamp01(volumeScale));
        _outputSource.PlayOneShot(clip, volume);
    }

    private void RequestVipPurchaseClipLoad()
    {
        if (_vipPurchaseClip != null || _vipPurchaseLoadRequested || _vipPurchaseMissing)
            return;
        if (string.IsNullOrWhiteSpace(vipPurchaseAddressKey))
            return;

        _vipPurchaseLoadRequested = true;
        StartCoroutine(LoadVipPurchaseClipRoutine(vipPurchaseAddressKey.Trim()));
    }

    private void RequestPetRollTickClipLoad()
    {
        if (_petRollTickClip != null || _petRollTickLoadRequested || _petRollTickMissing)
            return;
        if (string.IsNullOrWhiteSpace(petRollTickAddressKey))
            return;

        _petRollTickLoadRequested = true;
        StartCoroutine(LoadPetRollTickClipRoutine(petRollTickAddressKey.Trim()));
    }

    private void RequestPetRollWinClipLoad()
    {
        if (_petRollWinClip != null || _petRollWinLoadRequested || _petRollWinMissing)
            return;
        if (string.IsNullOrWhiteSpace(petRollWinAddressKey))
            return;

        _petRollWinLoadRequested = true;
        StartCoroutine(LoadPetRollWinClipRoutine(petRollWinAddressKey.Trim()));
    }

    private void RequestGemsPurchaseClipLoad()
    {
        if (_gemsPurchaseClip != null || _gemsPurchaseLoadRequested || _gemsPurchaseMissing)
            return;
        if (string.IsNullOrWhiteSpace(gemsPurchaseAddressKey))
            return;

        _gemsPurchaseLoadRequested = true;
        StartCoroutine(LoadGemsPurchaseClipRoutine(gemsPurchaseAddressKey.Trim()));
    }

    private IEnumerator LoadVipPurchaseClipRoutine(string key)
    {
        yield return LoadClipRoutine(key, clip =>
        {
            _vipPurchaseClip = clip;
            _vipPurchaseMissing = clip == null;
            _vipPurchaseLoadRequested = false;
        });
    }

    private IEnumerator LoadPetRollTickClipRoutine(string key)
    {
        yield return LoadClipRoutine(key, clip =>
        {
            _petRollTickClip = clip;
            _petRollTickMissing = clip == null;
            _petRollTickLoadRequested = false;
        });
    }

    private IEnumerator LoadPetRollWinClipRoutine(string key)
    {
        yield return LoadClipRoutine(key, clip =>
        {
            _petRollWinClip = clip;
            _petRollWinMissing = clip == null;
            _petRollWinLoadRequested = false;
        });
    }

    private IEnumerator LoadGemsPurchaseClipRoutine(string key)
    {
        yield return LoadClipRoutine(key, clip =>
        {
            _gemsPurchaseClip = clip;
            _gemsPurchaseMissing = clip == null;
            _gemsPurchaseLoadRequested = false;
        });
    }

    private IEnumerator LoadClipRoutine(string key, Action<AudioClip> onLoaded)
    {
        AudioClip clip = null;
        yield return _audioLoader.LoadClip(key, loaded => clip = loaded);

        if (clip == null)
            Debug.LogWarning($"[UiGameplayAudioService] AudioClip not found by key: '{key}'.", this);

        onLoaded?.Invoke(clip);
    }
}
