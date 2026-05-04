using TMPro;
using UnityEngine;

public class Wave : MonoBehaviour
{
    private static readonly System.Collections.Generic.List<Wave> ActiveWavesInternal = new();
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    public static System.Collections.Generic.IReadOnlyList<Wave> ActiveWaves => ActiveWavesInternal;

    public struct InitData
    {
        public Transform hub;
        public float speed;
        public float despawnDistanceToHub;
        public Color tint;
        public string label;
        public Sprite faceSprite;
        public Vector3 scaleMultiplier;
        public bool enableBob;
        public float bobScaleYAmplitude;
        public float bobFrequency;
    }

    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private SpriteRenderer faceSprite;
    [SerializeField] private TextMeshProUGUI labelTmp;
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private Transform visualRoot;
    [SerializeField] private float visualRefreshInterval = 0.05f;

    private Transform _hub;
    private float _speed;
    private float _despawnDist;
    private float _despawnDistSqr;
    private bool _inited;
    private Vector3 _spawnFlatPosition;
    private Vector3 _hubFlatPosition;
    private Vector3 _despawnAxis;
    private bool _hasDespawnAxis;

    private MaterialPropertyBlock _mpb;
    private Vector3 _initialScale;
    private Vector3 _baseScale;

    private bool _enableBob;
    private float _bobScaleAmp;
    private float _bobFrequency;
    private float _bobPhase;

    private float _lockedBottomY;
    private bool _hasLockedBottom;
    private bool _registeredInActiveList;
    private string _sourceLabel;
    private WaveBehaviour[] _behaviours = System.Array.Empty<WaveBehaviour>();
    private Renderer[] _visualRenderers = System.Array.Empty<Renderer>();
    private float _age;
    private float _nextVisualRefreshTime;
    private Vector3 _cachedWorldUiAnchorOffset = Vector3.up;
    private float _cachedHorizontalThickness = 0.5f;
    private bool _hasCachedWorldUiAnchorOffset;
    private Vector3 _lastAppliedVisualScale;
    private bool _hasLastAppliedVisualScale;

    public System.Action OnDespawned;
    public float CurrentSpeed => _speed;
    public bool IsInitialized => _inited;
    public Renderer TargetRenderer => targetRenderer;
    public float Age => _age;
    public Transform Hub => _hub;
    public float DespawnDistanceToHub => _despawnDist;
    public Transform VisualRoot => visualRoot != null ? visualRoot : transform;
    public float HorizontalThickness => _cachedHorizontalThickness;

    public static bool TryGetClosestWave(Vector3 position, out Wave closest, bool onlyInitialized = true)
    {
        closest = null;
        float bestSqr = float.MaxValue;

        for (int i = 0; i < ActiveWavesInternal.Count; i++)
        {
            Wave wave = ActiveWavesInternal[i];
            if (wave == null)
                continue;

            if (onlyInitialized && !wave._inited)
                continue;

            Vector3 delta = wave.transform.position - position;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;
            if (sqr >= bestSqr)
                continue;

            bestSqr = sqr;
            closest = wave;
        }

        return closest != null;
    }

    public void Init(InitData data)
    {
        _hub = data.hub;
        _speed = data.speed;
        _despawnDist = data.despawnDistanceToHub;
        _despawnDistSqr = _despawnDist * _despawnDist;
        _inited = true;
        _age = 0f;
        _nextVisualRefreshTime = 0f;
        _hasLastAppliedVisualScale = false;
        _spawnFlatPosition = Flatten(transform.position);
        _hubFlatPosition = data.hub != null ? Flatten(data.hub.position) : _spawnFlatPosition;

        Vector3 spawnToHub = _hubFlatPosition - _spawnFlatPosition;
        if (spawnToHub.sqrMagnitude > 0.0001f)
        {
            _despawnAxis = spawnToHub.normalized;
            _hasDespawnAxis = true;
        }
        else
        {
            _despawnAxis = Vector3.zero;
            _hasDespawnAxis = false;
        }

        Transform target = visualRoot != null ? visualRoot : transform;
        if (target == null)
            target = transform;

        // Capture floor baseline at default scale first.
        target.localScale = _initialScale;
        CacheBottomLock();

        Vector3 scaleMul = new Vector3(
            Mathf.Max(0.01f, data.scaleMultiplier.x),
            Mathf.Max(0.01f, data.scaleMultiplier.y),
            Mathf.Max(0.01f, data.scaleMultiplier.z)
        );
        target.localScale = Vector3.Scale(_initialScale, scaleMul);
        _baseScale = target.localScale;

        _enableBob = data.enableBob;
        _bobScaleAmp = Mathf.Clamp(data.bobScaleYAmplitude, 0f, 0.5f);
        _bobFrequency = Mathf.Max(0.01f, data.bobFrequency);
        _bobPhase = Random.Range(0f, Mathf.PI * 2f);

        BindBehaviours(data);
        TickBehaviours(0f);
        RefreshVisualState(force: true);
        ApplyTint(data.tint);

        _sourceLabel = data.label;
        ApplyLocalizedLabel();
        if (faceSprite) faceSprite.sprite = data.faceSprite;
    }

    private void Awake()
    {
        if (!visualRoot) visualRoot = transform;

        CacheVisualRenderers();
        if (!targetRenderer)
            targetRenderer = PickPrimaryRenderer();

        Transform target = visualRoot != null ? visualRoot : transform;
        _initialScale = target.localScale;
        _baseScale = _initialScale;

        _mpb = new MaterialPropertyBlock();
        _behaviours = GetComponents<WaveBehaviour>();
    }

    private void OnEnable()
    {
        if (!_registeredInActiveList)
        {
            ActiveWavesInternal.Add(this);
            _registeredInActiveList = true;
        }

        GameLocalization.LanguageChanged += OnLanguageChanged;
        ApplyLocalizedLabel();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
        ReleaseBehaviours();

        if (!_registeredInActiveList)
            return;

        ActiveWavesInternal.Remove(this);
        _registeredInActiveList = false;
    }

    private void Update()
    {
        if (!_inited || !_hub) return;

        float deltaTime = Time.deltaTime;
        _age += deltaTime;

        Vector3 toHub = _hub.position - transform.position;
        toHub.y = 0f;
        float depthToHub = GetDepthToHubForDespawn();

        if (depthToHub > _despawnDist && toHub.sqrMagnitude > 0.0001f)
        {
            float invDistance = 1f / Mathf.Sqrt(toHub.sqrMagnitude);
            Vector3 moveDirection = ModifyMoveDirection(toHub * invDistance);
            if (moveDirection.sqrMagnitude > 0.0001f)
                transform.position += moveDirection * (_speed * deltaTime);
        }

        TickBehaviours(deltaTime);
        RefreshVisualState(force: false);

        if (GetDepthToHubForDespawn() <= _despawnDist)
            Despawn();
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerRespawn respawn = other.GetComponentInParent<PlayerRespawn>();
        if (respawn != null)
        {
            respawn.DieAndRespawnFromWave();
            return;
        }

        if (!other.CompareTag(playerTag))
            return;

        respawn = other.GetComponentInParent<PlayerRespawn>();
        if (respawn != null)
            respawn.DieAndRespawnFromWave();
    }

    private void Despawn()
    {
        _inited = false;
        OnDespawned?.Invoke();
        OnDespawned = null;
    }

    private void ApplyTint(Color color)
    {
        if (_visualRenderers == null || _visualRenderers.Length == 0)
        {
            CacheVisualRenderers();
            if (!targetRenderer)
                targetRenderer = PickPrimaryRenderer();
        }

        for (int i = 0; i < _visualRenderers.Length; i++)
        {
            Renderer renderer = _visualRenderers[i];
            if (renderer == null)
                continue;

            renderer.GetPropertyBlock(_mpb);

            if (renderer.sharedMaterial && renderer.sharedMaterial.HasProperty(BaseColorId))
                _mpb.SetColor(BaseColorId, color);
            if (renderer.sharedMaterial && renderer.sharedMaterial.HasProperty(ColorId))
                _mpb.SetColor(ColorId, color);
            if (renderer.sharedMaterial && renderer.sharedMaterial.HasProperty(EmissionColorId))
                _mpb.SetColor(EmissionColorId, color);

            renderer.SetPropertyBlock(_mpb);
        }

        if (labelTmp) labelTmp.color = color;
    }

    private Vector3 ModifyMoveDirection(Vector3 defaultDirection)
    {
        Vector3 direction = defaultDirection;

        for (int i = 0; i < _behaviours.Length; i++)
        {
            WaveBehaviour behaviour = _behaviours[i];
            if (behaviour == null || !behaviour.enabled)
                continue;

            direction = behaviour.ModifyMoveDirection(direction);
        }

        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
            return defaultDirection;

        return direction.normalized;
    }

    private void TickBehaviours(float deltaTime)
    {
        for (int i = 0; i < _behaviours.Length; i++)
        {
            WaveBehaviour behaviour = _behaviours[i];
            if (behaviour == null || !behaviour.enabled)
                continue;

            behaviour.Tick(deltaTime);
        }
    }

    private void BindBehaviours(InitData data)
    {
        for (int i = 0; i < _behaviours.Length; i++)
        {
            WaveBehaviour behaviour = _behaviours[i];
            if (behaviour == null)
                continue;

            behaviour.Bind(this, data);
        }
    }

    private void ReleaseBehaviours()
    {
        for (int i = 0; i < _behaviours.Length; i++)
        {
            WaveBehaviour behaviour = _behaviours[i];
            if (behaviour == null)
                continue;

            behaviour.Unbind();
        }
    }

    public Vector3 GetWorldUiAnchorPosition(bool followRendererTop)
    {
        if (!followRendererTop || !_hasCachedWorldUiAnchorOffset)
            return transform.position;

        return transform.position + _cachedWorldUiAnchorOffset;
    }

    private void RefreshVisualState(bool force)
    {
        ApplyVisualScale();

        if (!force && Time.time < _nextVisualRefreshTime)
            return;

        _nextVisualRefreshTime = Time.time + Mathf.Max(0.02f, visualRefreshInterval);
        RefreshCachedVisualMetrics();
    }

    private void ApplyVisualScale()
    {
        Transform target = visualRoot != null ? visualRoot : transform;
        if (target == null)
            return;

        Vector3 scale = _baseScale;

        for (int i = 0; i < _behaviours.Length; i++)
        {
            WaveBehaviour behaviour = _behaviours[i];
            if (behaviour == null || !behaviour.enabled)
                continue;

            scale = Vector3.Scale(scale, behaviour.GetVisualScaleMultiplier());
        }

        if (_enableBob)
        {
            float bobWave = Mathf.Sin((Time.time * _bobFrequency * Mathf.PI * 2f) + _bobPhase);
            scale.y *= 1f + (bobWave * _bobScaleAmp);
        }

        bool needsBottomLock = !_hasLastAppliedVisualScale || Mathf.Abs(scale.y - _lastAppliedVisualScale.y) > 0.0001f;
        target.localScale = scale;
        _lastAppliedVisualScale = scale;
        _hasLastAppliedVisualScale = true;

        if (needsBottomLock)
            ApplyBottomLock();
    }

    private void ApplyLocalizedLabel()
    {
        if (!labelTmp)
            return;

        labelTmp.text = GameLocalization.WaveLabel(_sourceLabel);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyLocalizedLabel();
    }

    private void CacheBottomLock()
    {
        if (!TryGetVisualBounds(out Bounds bounds))
        {
            _hasLockedBottom = false;
            return;
        }

        _lockedBottomY = bounds.min.y;
        _hasLockedBottom = true;
    }

    private void ApplyBottomLock()
    {
        if (!_hasLockedBottom)
            return;

        if (!TryGetVisualBounds(out Bounds bounds))
            return;

        float currentBottom = bounds.min.y;
        float delta = _lockedBottomY - currentBottom;
        if (Mathf.Abs(delta) <= 0.0001f)
            return;

        Transform target = visualRoot != null ? visualRoot : transform;
        target.position += Vector3.up * delta;
    }

    private void RefreshCachedVisualMetrics()
    {
        _cachedHorizontalThickness = 0.5f;
        _cachedWorldUiAnchorOffset = Vector3.up;
        _hasCachedWorldUiAnchorOffset = false;

        if (!TryGetVisualBounds(out Bounds bounds))
            return;

        _cachedHorizontalThickness = Mathf.Min(
            Mathf.Max(bounds.extents.x, 0.5f),
            Mathf.Max(bounds.extents.z, 0.5f));
        _cachedWorldUiAnchorOffset = (bounds.center + (Vector3.up * bounds.extents.y)) - transform.position;
        _hasCachedWorldUiAnchorOffset = true;
    }

    private void CacheVisualRenderers()
    {
        Transform root = visualRoot != null ? visualRoot : transform;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
        {
            _visualRenderers = System.Array.Empty<Renderer>();
            return;
        }

        var filtered = new System.Collections.Generic.List<Renderer>(renderers.Length);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;
            if (faceSprite != null && renderer == faceSprite)
                continue;

            filtered.Add(renderer);
        }

        _visualRenderers = filtered.ToArray();
    }

    private Renderer PickPrimaryRenderer()
    {
        if (_visualRenderers == null || _visualRenderers.Length == 0)
            return null;

        Renderer best = null;
        float bestScore = float.MinValue;

        for (int i = 0; i < _visualRenderers.Length; i++)
        {
            Renderer renderer = _visualRenderers[i];
            if (renderer == null)
                continue;

            Bounds bounds = renderer.bounds;
            Vector3 size = bounds.size;
            float score = size.x * size.y * size.z;
            if (score <= bestScore)
                continue;

            bestScore = score;
            best = renderer;
        }

        return best;
    }

    private bool TryGetVisualBounds(out Bounds bounds)
    {
        if (_visualRenderers == null || _visualRenderers.Length == 0)
        {
            bounds = default;
            return false;
        }

        bool hasBounds = false;
        bounds = default;

        for (int i = 0; i < _visualRenderers.Length; i++)
        {
            Renderer renderer = _visualRenderers[i];
            if (renderer == null)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    private float GetDepthToHubForDespawn()
    {
        if (_hub == null)
            return float.MaxValue;

        if (_hasDespawnAxis)
        {
            Vector3 currentFlat = Flatten(transform.position);
            return Vector3.Dot(_hubFlatPosition - currentFlat, _despawnAxis);
        }

        Vector3 toHub = _hub.position - transform.position;
        toHub.y = 0f;
        return Mathf.Sqrt(toHub.sqrMagnitude);
    }

    private static Vector3 Flatten(Vector3 value)
    {
        value.y = 0f;
        return value;
    }
}
