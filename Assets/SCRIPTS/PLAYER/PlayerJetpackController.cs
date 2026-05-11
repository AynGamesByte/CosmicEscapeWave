using UnityEngine;
using PlayerPrefs = RedefineYG.PlayerPrefs;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-20)]
public sealed class PlayerJetpackController : MonoBehaviour
{
    private const string SaveKey = "EscapeWave_Jetpack_Unlocked_v1";

    [Header("Refs")]
    [SerializeField] private PlayerController player;
    [SerializeField] private Transform jetpackAnchor;
    [SerializeField] private GameObject jetpackPrefab;
    [SerializeField] private GameObject existingJetpackObject;
    [SerializeField] private ParticleSystem[] thrustParticles;
    [SerializeField] private bool autoFindThrustParticles = true;

    [Header("Unlock")]
    [SerializeField] private bool startUnlocked;
    [SerializeField] private bool saveUnlock = true;
    [SerializeField] private bool hideVisualWhenLocked = true;

    [Header("Flight")]
    [SerializeField, Min(0f)] private float holdToFlyTime = 0.18f;
    [SerializeField, Min(0.1f)] private float hoverHeight = 4f;
    [SerializeField, Min(0.1f)] private float groundProbeDistance = 12f;
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField, Min(0.1f)] private float liftResponse = 7f;
    [SerializeField, Min(0.1f)] private float ascendSpeed = 12f;
    [SerializeField, Min(0.1f)] private float descendSpeed = 8f;
    [SerializeField, Min(0f)] private float hoverDeadZone = 0.08f;

    [Header("Visual Transform")]
    [SerializeField] private Vector3 localPosition;
    [SerializeField] private Vector3 localEulerAngles;
    [SerializeField] private Vector3 localScale = Vector3.one;

    private bool _unlocked;
    private bool _isFlying;
    private bool _thrustPlaying;
    private float _jumpHoldStartTime = -1f;
    private float _targetY;
    private GameObject _spawnedJetpack;
    private ParticleSystem[] _runtimeThrustParticles;

    public bool IsUnlocked => _unlocked;
    public bool IsFlying => _isFlying;

    private void Awake()
    {
        ResolveLinks();
        SetUnlocked(startUnlocked || LoadSavedUnlock(), save: false);
    }

    private void OnEnable()
    {
        RefreshVisual();
    }

    private void OnDisable()
    {
        StopFlying();
    }

    private void Update()
    {
        if (player == null)
            ResolveLinks();

        if (!_unlocked || player == null || !player.CanUseGameplayInput)
        {
            ResetFlightInput();
            return;
        }

        if (!player.IsJumpHeld)
        {
            ResetFlightInput();
            return;
        }

        if (_jumpHoldStartTime < 0f)
            _jumpHoldStartTime = Time.time;

        if (!_isFlying && Time.time - _jumpHoldStartTime >= holdToFlyTime)
            StartFlying();

        if (_isFlying)
            UpdateFlying();
    }

    [ContextMenu("Unlock Jetpack")]
    public void UnlockJetpack()
    {
        SetUnlocked(true, save: true);
    }

    [ContextMenu("Lock Jetpack")]
    public void LockJetpack()
    {
        SetUnlocked(false, save: true);
    }

    [ContextMenu("Clear Jetpack Save")]
    public void ClearSavedUnlock()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }

    public void SetUnlocked(bool unlocked)
    {
        SetUnlocked(unlocked, save: true);
    }

    private void SetUnlocked(bool unlocked, bool save)
    {
        _unlocked = unlocked;

        if (!_unlocked)
            StopFlying();

        RefreshVisual();

        if (!save || !saveUnlock)
            return;

        PlayerPrefs.SetInt(SaveKey, _unlocked ? 1 : 0);
        PlayerPrefs.Save();
    }

    private bool LoadSavedUnlock()
    {
        return saveUnlock && PlayerPrefs.GetInt(SaveKey, 0) != 0;
    }

    private void StartFlying()
    {
        _isFlying = true;
        _targetY = ResolveTargetY();
        SetThrustPlaying(true);
    }

    private void UpdateFlying()
    {
        float error = _targetY - transform.position.y;
        float velocity = Mathf.Abs(error) <= hoverDeadZone
            ? 0f
            : Mathf.Clamp(error * liftResponse, -descendSpeed, ascendSpeed);

        player.SetExternalVerticalVelocity(velocity);
    }

    private void StopFlying()
    {
        if (!_isFlying && !_thrustPlaying)
            return;

        _isFlying = false;
        player?.ClearExternalVerticalVelocity();
        SetThrustPlaying(false);
    }

    private void ResetFlightInput()
    {
        _jumpHoldStartTime = -1f;
        StopFlying();
    }

    private float ResolveTargetY()
    {
        float currentY = transform.position.y;

        if (TryFindGroundY(out float groundY))
            return Mathf.Max(currentY, groundY + hoverHeight);

        return currentY + hoverHeight;
    }

    private bool TryFindGroundY(out float groundY)
    {
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        float distance = groundProbeDistance + 0.5f;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, distance, groundMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform != transform && !hit.transform.IsChildOf(transform))
            {
                groundY = hit.point.y;
                return true;
            }
        }

        groundY = transform.position.y;
        return false;
    }

    private void RefreshVisual()
    {
        GameObject root = GetVisualRoot();

        if (!_unlocked)
        {
            if (hideVisualWhenLocked && root != null)
                root.SetActive(false);

            SetThrustPlaying(false);
            return;
        }

        if (root == null && jetpackPrefab != null)
        {
            Transform anchor = jetpackAnchor != null ? jetpackAnchor : transform;
            _spawnedJetpack = Instantiate(jetpackPrefab, anchor);
            root = _spawnedJetpack;
        }

        if (root == null)
            return;

        root.SetActive(true);
        ApplyVisualTransform(root.transform);
        CacheThrustParticles(root);
    }

    private GameObject GetVisualRoot()
    {
        if (existingJetpackObject != null)
            return existingJetpackObject;

        return _spawnedJetpack;
    }

    private void ApplyVisualTransform(Transform visual)
    {
        if (visual == null)
            return;

        visual.localPosition = localPosition;
        visual.localRotation = Quaternion.Euler(localEulerAngles);
        visual.localScale = localScale;
    }

    private void CacheThrustParticles(GameObject root)
    {
        if (thrustParticles != null && thrustParticles.Length > 0)
        {
            _runtimeThrustParticles = thrustParticles;
            return;
        }

        if (autoFindThrustParticles && root != null)
            _runtimeThrustParticles = root.GetComponentsInChildren<ParticleSystem>(true);
    }

    private void SetThrustPlaying(bool playing)
    {
        if (_thrustPlaying == playing)
            return;

        _thrustPlaying = playing;

        if (_runtimeThrustParticles == null)
            return;

        for (int i = 0; i < _runtimeThrustParticles.Length; i++)
        {
            ParticleSystem ps = _runtimeThrustParticles[i];
            if (ps == null)
                continue;

            if (playing)
                ps.Play(true);
            else
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void ResolveLinks()
    {
        if (player == null)
            player = GetComponent<PlayerController>();
    }

    private void OnValidate()
    {
        hoverHeight = Mathf.Max(0.1f, hoverHeight);
        groundProbeDistance = Mathf.Max(0.1f, groundProbeDistance);
        liftResponse = Mathf.Max(0.1f, liftResponse);
        ascendSpeed = Mathf.Max(0.1f, ascendSpeed);
        descendSpeed = Mathf.Max(0.1f, descendSpeed);
        hoverDeadZone = Mathf.Max(0f, hoverDeadZone);

        if (localScale.x == 0f) localScale.x = 1f;
        if (localScale.y == 0f) localScale.y = 1f;
        if (localScale.z == 0f) localScale.z = 1f;
    }
}
