using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

public sealed class PlayerWaveProximityAudio : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Transform playerTarget;
    [SerializeField] private bool autoUseSelfAsPlayer = true;
    [SerializeField] private bool ignoreVerticalDistance = true;

    [Header("Audio Key")]
    [Tooltip("Addressables key.")]
    [FormerlySerializedAs("waveNearLoopResourcePath")]
    [SerializeField] private string waveNearLoopAddressKey = "SFX/WaveNear";
    [SerializeField] private bool preloadOnStart = true;

    [Header("Audio Source")]
    [SerializeField] private AudioSource outputSource;
    [SerializeField] private bool createSourceIfMissing = true;
    [SerializeField] [Range(0f, 1f)] private float maxVolume = 0.8f;

    [Header("Distance (Enter Trigger)")]
    [SerializeField] private float fullVolumeDistance = 10f;
    [SerializeField] private float maxDistance = 30f;
    [SerializeField] private float checkInterval = 0.1f;

    [Header("State")]
    [SerializeField] private bool debugLogTriggers;

    private AudioClip _waveNearClip;
    private bool _loadRequested;
    private readonly AddressableAudioClipLoader _audioLoader = new AddressableAudioClipLoader();
    private float _nextCheckTime;
    private readonly System.Collections.Generic.Dictionary<int, bool> _insideByWaveId = new();
    private readonly System.Collections.Generic.List<int> _cleanupIds = new();
    private readonly System.Collections.Generic.HashSet<int> _activeWaveIds = new();

    private void Awake()
    {
        if (autoUseSelfAsPlayer && playerTarget == null)
            playerTarget = transform;

        EnsureAudioSource();
    }

    private void Start()
    {
        if (preloadOnStart)
            RequestClipLoad();
    }

    private void OnDestroy()
    {
        _audioLoader.ReleaseAll();
    }

    private void Update()
    {
        if (outputSource == null || playerTarget == null)
            return;

        if (Time.time >= _nextCheckTime)
        {
            _nextCheckTime = Time.time + Mathf.Max(0.02f, checkInterval);
            ProcessWaveTriggers();
        }
    }

    private void ProcessWaveTriggers()
    {
        if (_waveNearClip == null)
        {
            RequestClipLoad();
            return;
        }

        float triggerDistance = Mathf.Max(0.01f, maxDistance);
        float fullDistance = Mathf.Clamp(fullVolumeDistance, 0f, triggerDistance);
        float triggerDistanceSqr = triggerDistance * triggerDistance;

        var active = Wave.ActiveWaves;
        _cleanupIds.Clear();
        _activeWaveIds.Clear();

        for (int i = 0; i < active.Count; i++)
        {
            Wave wave = active[i];
            if (wave == null || !wave.IsInitialized)
                continue;

            int id = wave.GetInstanceID();
            _activeWaveIds.Add(id);

            Vector3 delta = wave.transform.position - playerTarget.position;
            if (ignoreVerticalDistance)
                delta.y = 0f;

            float sqrDistance = delta.sqrMagnitude;
            bool isInside = sqrDistance <= triggerDistanceSqr;
            bool wasInside = _insideByWaveId.TryGetValue(id, out bool prevInside) && prevInside;

            if (isInside && !wasInside)
            {
                float distance = Mathf.Sqrt(sqrDistance);
                float volume = EvaluateVolume(distance, fullDistance, triggerDistance);
                if (volume > 0f)
                {
                    outputSource.PlayOneShot(_waveNearClip, volume);
                    if (debugLogTriggers)
                        Debug.Log($"[PlayerWaveProximityAudio] Trigger wave SFX (waveId={id}, dist={distance:0.00}, vol={volume:0.00})", this);
                }
            }

            _insideByWaveId[id] = isInside;
        }

        foreach (var pair in _insideByWaveId)
            _cleanupIds.Add(pair.Key);

        for (int i = 0; i < _cleanupIds.Count; i++)
        {
            int id = _cleanupIds[i];
            if (!_activeWaveIds.Contains(id))
                _insideByWaveId.Remove(id);
        }
    }

    private float EvaluateVolume(float distance, float fullDistance, float triggerDistance)
    {
        float clampedMaxVolume = Mathf.Clamp01(maxVolume);
        if (distance <= fullDistance)
            return clampedMaxVolume;

        float t = Mathf.InverseLerp(triggerDistance, fullDistance, distance);
        return Mathf.Clamp01(t) * clampedMaxVolume;
    }

    private void EnsureAudioSource()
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
        outputSource.volume = 1f;
    }

    private void RequestClipLoad()
    {
        if (_waveNearClip != null)
            return;
        if (_loadRequested)
            return;
        if (string.IsNullOrWhiteSpace(waveNearLoopAddressKey))
            return;

        _loadRequested = true;
        StartCoroutine(LoadClipRoutine(waveNearLoopAddressKey.Trim()));
    }

    private IEnumerator LoadClipRoutine(string path)
    {
        AudioClip clip = null;
        yield return _audioLoader.LoadClip(path, loaded => clip = loaded);

        _waveNearClip = clip;
        _loadRequested = false;
    }
}

