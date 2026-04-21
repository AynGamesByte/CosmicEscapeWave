using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(CharacterController))]
public class PlayerRespawn : MonoBehaviour
{
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private float respawnDelaySeconds = 2f;
    [SerializeField] private float invulnSeconds = 0.25f;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private PlayerDeathShatter deathShatter;
    [SerializeField] private MonoBehaviour[] disableWhileDead;

    [Header("Wave Death SFX")]
    [Tooltip("Addressables key.")]
    [FormerlySerializedAs("waveDeathSfxResourcePath")]
    [SerializeField] private string waveDeathSfxAddressKey = "SFX/WaveDeath";
    [SerializeField] private float waveDeathSfxVolume = 1f;
    [SerializeField] private bool preloadWaveDeathSfx = true;
    [SerializeField] private AudioSource waveDeathAudioSource;
    [Header("Pet Wave Shield")]
    [SerializeField] private bool defaultInHub = true;
    [SerializeField] private float waveShieldGraceSeconds = 1f;
    [SerializeField] private GameObject waveShieldVisual;

    private CharacterController _cc;
    private BrainrotDropOnDeath brDrop;
    private float _invulnUntil;
    private bool _isRespawning;
    private AudioClip _waveDeathClip;
    private bool _waveDeathLoadRequested;
    private readonly AddressableAudioClipLoader _audioLoader = new AddressableAudioClipLoader();
    private bool _inHub;
    private int _waveShieldCharges;
    private PetInventory _petInventory;

    public bool InHub => _inHub;
    public bool HasWaveShieldCharge => _waveShieldCharges > 0;
    public int WaveShieldCharges => _waveShieldCharges;

    public Transform RespawnPoint => respawnPoint;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        brDrop = GetComponent<BrainrotDropOnDeath>();
        if (brDrop == null)
            brDrop = GetComponentInChildren<BrainrotDropOnDeath>(true);

        if (deathShatter == null)
            deathShatter = GetComponentInChildren<PlayerDeathShatter>(true);

        EnsureWaveDeathAudioSource();
        _inHub = defaultInHub;
        ResetWaveShield();
    }

    private void OnEnable()
    {
        TrySubscribePetInventory();
    }

    private void OnDisable()
    {
        UnsubscribePetInventory();
    }

    private void Start()
    {
        TrySubscribePetInventory();
        RefreshWaveShieldVisual();

        if (preloadWaveDeathSfx)
            RequestWaveDeathClipLoad();
    }

    private void OnDestroy()
    {
        _audioLoader.ReleaseAll();
    }

    public void DieAndRespawn()
    {
        if (!CanDieNow()) return;
        StartCoroutine(RespawnRoutine());
    }

    public void DieAndRespawnFromWave()
    {
        if (!CanDieNow()) return;
        if (TryConsumeWaveShield())
            return;

        PlayWaveDeathSfx();
        StartCoroutine(RespawnRoutine());
    }

    public void SetInHub(bool inHub)
    {
        if (_inHub == inHub)
            return;

        _inHub = inHub;
        if (_inHub)
        {
            ResetWaveShield();
            return;
        }

        GrantWaveShieldIfAvailable();
    }

    private IEnumerator RespawnRoutine()
    {
        _isRespawning = true;

        if (brDrop != null)
            brDrop.OnDied();

        if (deathShatter != null)
            deathShatter.Explode(transform.position, transform.forward);

        SetAliveState(false);

        float delay = Mathf.Max(0f, respawnDelaySeconds);
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        if (respawnPoint)
            transform.SetPositionAndRotation(respawnPoint.position, respawnPoint.rotation);

        SetAliveState(true);
        _invulnUntil = Time.time + invulnSeconds;
        _isRespawning = false;
    }

    public void SetRespawnPoint(Transform point, bool snapNow = false)
    {
        if (point == null) return;

        respawnPoint = point;

        if (!snapNow) return;
        if (_isRespawning) return;

        transform.SetPositionAndRotation(respawnPoint.position, respawnPoint.rotation);
    }

    private bool CanDieNow()
    {
        if (_isRespawning) return false;
        if (Time.time < _invulnUntil) return false;
        return true;
    }

    private void EnsureWaveDeathAudioSource()
    {
        if (waveDeathAudioSource != null)
            return;

        waveDeathAudioSource = GetComponent<AudioSource>();
        if (waveDeathAudioSource == null)
            waveDeathAudioSource = gameObject.AddComponent<AudioSource>();

        waveDeathAudioSource.playOnAwake = false;
        waveDeathAudioSource.loop = false;
        waveDeathAudioSource.spatialBlend = 0f;
    }

    private void RequestWaveDeathClipLoad()
    {
        if (_waveDeathClip != null) return;
        if (_waveDeathLoadRequested) return;
        if (string.IsNullOrWhiteSpace(waveDeathSfxAddressKey)) return;

        _waveDeathLoadRequested = true;
        StartCoroutine(LoadWaveDeathClipRoutine(waveDeathSfxAddressKey.Trim()));
    }

    private IEnumerator LoadWaveDeathClipRoutine(string path)
    {
        AudioClip clip = null;
        yield return _audioLoader.LoadClip(path, loaded => clip = loaded);

        _waveDeathClip = clip;
        _waveDeathLoadRequested = false;
    }

    private void PlayWaveDeathSfx()
    {
        EnsureWaveDeathAudioSource();
        if (waveDeathAudioSource == null) return;

        if (_waveDeathClip == null)
        {
            RequestWaveDeathClipLoad();
            return;
        }

        if (_waveDeathClip == null) return;

        waveDeathAudioSource.PlayOneShot(_waveDeathClip, Mathf.Clamp01(waveDeathSfxVolume));
    }

    private void SetAliveState(bool alive)
    {
        if (_cc != null)
            _cc.enabled = alive;

        if (deathShatter != null)
            deathShatter.SetSourceVisible(alive);
        else if (visualRoot != null)
            visualRoot.gameObject.SetActive(alive);

        if (disableWhileDead == null)
            return;

        for (int i = 0; i < disableWhileDead.Length; i++)
        {
            MonoBehaviour behaviour = disableWhileDead[i];
            if (behaviour == null) continue;
            behaviour.enabled = alive;
        }
    }

    private void GrantWaveShieldIfAvailable()
    {
        SetWaveShieldCharges(PetInventory.HasEquippedWaveShieldPet ? 1 : 0);
    }

    private bool TryConsumeWaveShield()
    {
        if (_waveShieldCharges <= 0)
            return false;

        SetWaveShieldCharges(_waveShieldCharges - 1);
        _invulnUntil = Mathf.Max(_invulnUntil, Time.time + Mathf.Max(0.05f, waveShieldGraceSeconds));
        return true;
    }

    private void ResetWaveShield()
    {
        SetWaveShieldCharges(0);
    }

    private void SetWaveShieldCharges(int value)
    {
        _waveShieldCharges = Mathf.Max(0, value);
        RefreshWaveShieldVisual();
    }

    private void RefreshWaveShieldVisual()
    {
        if (waveShieldVisual == null)
            return;

        bool shouldShow = _waveShieldCharges > 0 || (_inHub && PetInventory.HasEquippedWaveShieldPet);
        waveShieldVisual.SetActive(shouldShow);
    }

    private void OnPetInventoryChanged()
    {
        RefreshWaveShieldVisual();
    }

    private void TrySubscribePetInventory()
    {
        PetInventory inventory = PetInventory.Instance;
        if (_petInventory == inventory)
            return;

        UnsubscribePetInventory();
        _petInventory = inventory;

        if (_petInventory != null)
            _petInventory.Changed += OnPetInventoryChanged;
    }

    private void UnsubscribePetInventory()
    {
        if (_petInventory == null)
            return;

        _petInventory.Changed -= OnPetInventoryChanged;
        _petInventory = null;
    }
}

