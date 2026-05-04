using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
public sealed class WaveRectIonProminenceParticles : WaveBehaviour
{
    private const string DefaultMaterialPath = "Assets/MATERIALS/WaveIonProminenceParticle.mat";
    private const string DefaultParticlePrefabPath = "Assets/PREFABS/VFX/WaveIonProminenceParticles.prefab";
    private const string FallbackShaderName = "Wave/WaveIonProminenceParticleUnlit";

    [Header("Links")]
    [SerializeField] private Renderer sourceRenderer;
    [SerializeField] private ParticleSystem particleSystemInstance;
    [SerializeField] private GameObject particlePrefab;
    [SerializeField] private Material particleMaterial;
    [SerializeField] private bool createRuntimeFallbackIfMissing = true;
    [SerializeField] private bool applyRuntimeDefaults;

    [Header("Emission")]
    [SerializeField] private int maxParticles = 80;
    [SerializeField] private float emissionRate = 36f;
    [SerializeField] private float refreshInterval = 0.05f;

    [Header("Shape")]
    [SerializeField] private float frontOffset = 0.06f;
    [SerializeField] private float edgeScatter = 0.12f;
    [SerializeField] private float forwardPush = 0.55f;
    [SerializeField] private float edgePush = 1.15f;
    [SerializeField] private float tangentPush = 0.45f;

    [Header("Particle")]
    [SerializeField] private Vector2 lifetime = new Vector2(0.35f, 0.85f);
    [SerializeField] private Vector2 speed = new Vector2(0.65f, 1.55f);
    [SerializeField] private Vector2 size = new Vector2(0.18f, 0.55f);
    [SerializeField] private Color colorA = new Color(1f, 0.48f, 0.08f, 0.9f);
    [SerializeField] private Color colorB = new Color(0.28f, 0.56f, 1f, 0.75f);

    [Header("Texture Sheet")]
    [SerializeField] private bool useTextureSheetAnimation = true;
    [SerializeField] private int textureColumns = 4;
    [SerializeField] private int textureRows = 1;

    [Header("Trails")]
    [SerializeField] private bool enableTrails = true;
    [SerializeField] private float trailLifetime = 0.22f;
    [SerializeField] private float trailMinVertexDistance = 0.08f;

    private ParticleSystem _particles;
    private ParticleSystemRenderer _particleRenderer;
    private Transform _particleTransform;
    private Transform _sourceTransform;
    private ParticleSystem.EmitParams _emitParams;
    private Wave _ownerWave;
    private Material _runtimeMaterial;

    private Bounds _localBounds;
    private float _emitAccumulator;
    private float _nextRefreshTime;
    private int _depthAxis = 2;
    private int _wideAxis = 0;
    private float _frontSign = 1f;
    private bool _layoutReady;
    private bool _createdRuntimeFallback;

    private void OnEnable()
    {
        if (!Application.isPlaying)
            return;

        StartEffect(clear: true);
    }

    private void OnDisable()
    {
        StopEffect();
    }

    private void OnDestroy()
    {
        if (_runtimeMaterial == null)
            return;

        if (Application.isPlaying)
            Destroy(_runtimeMaterial);
        else
            DestroyImmediate(_runtimeMaterial);
    }

    private void Update()
    {
        if (!Application.isPlaying || Wave != null)
            return;

        Tick(Time.deltaTime);
    }

    protected override void OnWaveInit(Wave.InitData data)
    {
        if (!isActiveAndEnabled)
            return;

        _ownerWave = Wave;
        StartEffect(clear: true);
    }

    protected override void OnWaveReset()
    {
        StopEffect();
    }

    public override void Tick(float deltaTime)
    {
        if (deltaTime <= 0f)
            return;

        if (_particles == null || sourceRenderer == null)
        {
            ResolveRenderer();
            EnsureParticleSystem();
            ConfigureParticleSystem();
        }

        RefreshLayout(force: false);
        Emit(deltaTime);
    }

    private void StartEffect(bool clear)
    {
        _ownerWave = GetOwnerWave();

        ResolveRenderer();
        EnsureParticleSystem();

        if (clear && _particles != null)
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ConfigureParticleSystem();
        RefreshLayout(force: true);

        _emitAccumulator = 0f;
        if (_particles == null)
            return;

        if (clear)
            _particles.Clear(true);

        if (!_particles.isPlaying)
            _particles.Play(true);
    }

    private void StopEffect()
    {
        _emitAccumulator = 0f;
        _layoutReady = false;

        if (_particles == null)
            return;

        _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void ResolveRenderer()
    {
        if (sourceRenderer != null && !(sourceRenderer is ParticleSystemRenderer))
        {
            _sourceTransform = sourceRenderer.transform;
            return;
        }

        Wave ownerWave = GetOwnerWave();
        if (ownerWave != null && ownerWave.TargetRenderer != null && !(ownerWave.TargetRenderer is ParticleSystemRenderer))
        {
            sourceRenderer = ownerWave.TargetRenderer;
            _sourceTransform = sourceRenderer.transform;
            return;
        }

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        Renderer best = null;
        float bestVolume = -1f;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer candidate = renderers[i];
            if (candidate == null || candidate is ParticleSystemRenderer || candidate is SpriteRenderer)
                continue;

            Vector3 sizeWorld = candidate.bounds.size;
            float volume = sizeWorld.x * sizeWorld.y * sizeWorld.z;
            if (volume <= bestVolume)
                continue;

            bestVolume = volume;
            best = candidate;
        }

        sourceRenderer = best;
        _sourceTransform = sourceRenderer != null ? sourceRenderer.transform : null;
    }

    private void EnsureParticleSystem()
    {
        if (_particles != null)
            return;

        ResolvePrefab();

        if (particleSystemInstance != null)
        {
            _particles = particleSystemInstance;
        }

        Transform existing = transform.Find("Wave Ion Prominence Particles");
        if (_particles == null && existing != null)
        {
            _particles = existing.GetComponent<ParticleSystem>();
        }

        if (_particles == null && particlePrefab != null)
        {
            GameObject child = Instantiate(particlePrefab, transform);
            child.name = "Wave Ion Prominence Particles";
            _particles = child.GetComponentInChildren<ParticleSystem>(true);
        }

        if (_particles == null && createRuntimeFallbackIfMissing)
        {
            GameObject child = new GameObject("Wave Ion Prominence Particles");
            child.transform.SetParent(transform, false);
            _particles = child.AddComponent<ParticleSystem>();
            _createdRuntimeFallback = true;
        }

        if (_particles == null)
            return;

        particleSystemInstance = _particles;
        _particleTransform = _particles.transform;
        _particleRenderer = _particles.GetComponent<ParticleSystemRenderer>();
    }

    private void ConfigureParticleSystem()
    {
        if (_particles == null)
            return;

        ResolveMaterial();

        maxParticles = Mathf.Clamp(maxParticles, 8, 240);
        emissionRate = Mathf.Max(0f, emissionRate);
        textureColumns = Mathf.Max(1, textureColumns);
        textureRows = Mathf.Max(1, textureRows);
        trailLifetime = Mathf.Max(0.01f, trailLifetime);
        trailMinVertexDistance = Mathf.Max(0.01f, trailMinVertexDistance);

        ParticleSystem.MainModule main = _particles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Local;

        ParticleSystem.EmissionModule emission = _particles.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = _particles.shape;
        shape.enabled = false;

        if (applyRuntimeDefaults || _createdRuntimeFallback)
        {
            main.maxParticles = maxParticles;
            main.duration = 1f;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = 1f;

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = _particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(CreateFadeGradient());

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = _particles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, CreateSizeCurve());

            ParticleSystem.TextureSheetAnimationModule sheet = _particles.textureSheetAnimation;
            sheet.enabled = useTextureSheetAnimation;
            if (useTextureSheetAnimation)
            {
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = textureColumns;
                sheet.numTilesY = textureRows;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                sheet.cycleCount = 1;
            }

            ParticleSystem.TrailModule trails = _particles.trails;
            trails.enabled = enableTrails;
            if (enableTrails)
            {
                trails.ratio = 0.7f;
                trails.lifetime = new ParticleSystem.MinMaxCurve(trailLifetime);
                trails.minVertexDistance = trailMinVertexDistance;
                trails.dieWithParticles = true;
                trails.sizeAffectsWidth = true;
                trails.inheritParticleColor = true;
            }
        }

        if (_particleRenderer == null)
            _particleRenderer = _particles.GetComponent<ParticleSystemRenderer>();

        if (_particleRenderer == null)
            return;

        _particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        if (_particleRenderer.sharedMaterial == null)
        {
            Material rendererMaterial = particleMaterial != null ? particleMaterial : _runtimeMaterial;
            _particleRenderer.sharedMaterial = rendererMaterial;
            _particleRenderer.trailMaterial = rendererMaterial;
        }

        if (applyRuntimeDefaults || _createdRuntimeFallback)
        {
            _particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _particleRenderer.receiveShadows = false;
            _particleRenderer.lightProbeUsage = LightProbeUsage.Off;
            _particleRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _particleRenderer.sortingFudge = 1.5f;
        }
    }

    private void RefreshLayout(bool force)
    {
        if (!force && Time.time < _nextRefreshTime)
            return;

        _nextRefreshTime = Time.time + Mathf.Max(0.02f, refreshInterval);
        _layoutReady = false;

        if (sourceRenderer == null)
            return;

        _sourceTransform = sourceRenderer.transform;
        if (!TryGetLocalBounds(out _localBounds))
            return;

        Vector3 frontWorld = ResolveFrontDirectionWorld();
        Vector3 frontLocal = _sourceTransform.InverseTransformDirection(frontWorld);
        frontLocal.y = 0f;

        if (Mathf.Abs(frontLocal.x) > Mathf.Abs(frontLocal.z))
        {
            _depthAxis = 0;
            _wideAxis = 2;
            _frontSign = frontLocal.x >= 0f ? 1f : -1f;
        }
        else
        {
            _depthAxis = 2;
            _wideAxis = 0;
            _frontSign = frontLocal.z >= 0f ? 1f : -1f;
        }

        _layoutReady = true;
    }

    private void Emit(float deltaTime)
    {
        if (!_layoutReady || _particles == null || _sourceTransform == null || _particleTransform == null)
            return;

        _emitAccumulator += emissionRate * deltaTime;
        int count = Mathf.FloorToInt(_emitAccumulator);
        if (count <= 0)
            return;

        int emitCount = Mathf.Min(count, 8);
        _emitAccumulator -= count;

        for (int i = 0; i < emitCount; i++)
            EmitOne();
    }

    private void EmitOne()
    {
        Vector3 localPoint = PickLocalEdgePoint(out Vector3 localEdgeOut, out Vector3 localTangent);
        Vector3 worldPoint = _sourceTransform.TransformPoint(localPoint);

        Vector3 worldFront = _sourceTransform.TransformDirection(GetAxisVector(_depthAxis) * _frontSign).normalized;
        Vector3 worldEdgeOut = _sourceTransform.TransformDirection(localEdgeOut).normalized;
        Vector3 worldTangent = _sourceTransform.TransformDirection(localTangent).normalized;

        worldPoint += worldFront * frontOffset;
        worldPoint += worldEdgeOut * Random.Range(-edgeScatter, edgeScatter);
        worldPoint += worldFront * Random.Range(-edgeScatter * 0.4f, edgeScatter * 0.4f);

        Vector3 worldVelocity = (worldFront * forwardPush) + (worldEdgeOut * edgePush) + (worldTangent * Random.Range(-tangentPush, tangentPush));
        if (worldVelocity.sqrMagnitude <= 0.0001f)
            worldVelocity = worldFront;

        Color startColor = Color.Lerp(colorA, colorB, Random.value);
        startColor.a *= Random.Range(0.75f, 1f);

        _emitParams.position = _particleTransform.InverseTransformPoint(worldPoint);
        _emitParams.velocity = _particleTransform.InverseTransformDirection(worldVelocity.normalized) * RandomRange(speed);
        _emitParams.startLifetime = RandomRange(lifetime);
        _emitParams.startSize = RandomRange(size);
        _emitParams.startColor = startColor;
        _emitParams.rotation = Random.value * Mathf.PI * 2f;

        _particles.Emit(_emitParams, 1);
    }

    private Vector3 PickLocalEdgePoint(out Vector3 edgeOut, out Vector3 tangent)
    {
        float halfWide = Mathf.Max(0.001f, GetAxis(_localBounds.extents, _wideAxis));
        float halfHeight = Mathf.Max(0.001f, _localBounds.extents.y);
        float wideLength = halfWide * 2f;
        float heightLength = halfHeight * 2f;
        float d = Random.value * ((wideLength + heightLength) * 2f);

        Vector3 point = _localBounds.center;
        SetAxis(ref point, _depthAxis, GetAxis(_localBounds.center, _depthAxis) + (GetAxis(_localBounds.extents, _depthAxis) * _frontSign));

        Vector3 wideAxis = GetAxisVector(_wideAxis);
        Vector3 upAxis = Vector3.up;

        if (d < wideLength)
        {
            float t = d / wideLength;
            SetAxis(ref point, _wideAxis, Mathf.Lerp(-halfWide, halfWide, t) + GetAxis(_localBounds.center, _wideAxis));
            point.y = _localBounds.center.y + halfHeight;
            edgeOut = upAxis;
            tangent = wideAxis;
            return point;
        }

        d -= wideLength;
        if (d < heightLength)
        {
            float t = d / heightLength;
            SetAxis(ref point, _wideAxis, GetAxis(_localBounds.center, _wideAxis) + halfWide);
            point.y = Mathf.Lerp(halfHeight, -halfHeight, t) + _localBounds.center.y;
            edgeOut = wideAxis;
            tangent = -upAxis;
            return point;
        }

        d -= heightLength;
        if (d < wideLength)
        {
            float t = d / wideLength;
            SetAxis(ref point, _wideAxis, Mathf.Lerp(halfWide, -halfWide, t) + GetAxis(_localBounds.center, _wideAxis));
            point.y = _localBounds.center.y - halfHeight;
            edgeOut = -upAxis;
            tangent = -wideAxis;
            return point;
        }

        d -= wideLength;
        float leftT = d / heightLength;
        SetAxis(ref point, _wideAxis, GetAxis(_localBounds.center, _wideAxis) - halfWide);
        point.y = Mathf.Lerp(-halfHeight, halfHeight, leftT) + _localBounds.center.y;
        edgeOut = -wideAxis;
        tangent = upAxis;
        return point;
    }

    private bool TryGetLocalBounds(out Bounds bounds)
    {
        MeshFilter meshFilter = sourceRenderer != null ? sourceRenderer.GetComponent<MeshFilter>() : null;
        if (meshFilter != null && meshFilter.sharedMesh != null)
        {
            bounds = meshFilter.sharedMesh.bounds;
            return true;
        }

        if (sourceRenderer != null)
        {
            bounds = sourceRenderer.localBounds;
            return bounds.size.sqrMagnitude > 0.0001f;
        }

        bounds = default;
        return false;
    }

    private Vector3 ResolveFrontDirectionWorld()
    {
        Wave ownerWave = GetOwnerWave();
        if (ownerWave != null && ownerWave.Hub != null)
        {
            Vector3 toHub = ownerWave.Hub.position - ownerWave.transform.position;
            toHub.y = 0f;
            if (toHub.sqrMagnitude > 0.0001f)
                return toHub.normalized;
        }

        Vector3 forward = transform.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
    }

    private Wave GetOwnerWave()
    {
        if (Wave != null)
            return Wave;

        if (_ownerWave == null)
            _ownerWave = GetComponentInParent<Wave>();

        return _ownerWave;
    }

    private void ResolveMaterial()
    {
#if UNITY_EDITOR
        if (particleMaterial == null)
            particleMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
#endif

        if (particleMaterial != null || _runtimeMaterial != null)
            return;

        Shader shader = Shader.Find(FallbackShaderName);
        if (shader == null)
            return;

        _runtimeMaterial = new Material(shader)
        {
            name = "Wave Ion Prominence Runtime Material"
        };
        _runtimeMaterial.SetColor("_TintColor", new Color(1.2f, 0.5f, 0.12f, 1f));
        _runtimeMaterial.SetFloat("_Intensity", 1.5f);
    }

    private void ResolvePrefab()
    {
#if UNITY_EDITOR
        if (particlePrefab == null)
            particlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultParticlePrefabPath);
#endif
    }

    private static Gradient CreateFadeGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.18f),
                new GradientAlphaKey(0f, 1f)
            });
        return gradient;
    }

    private static AnimationCurve CreateSizeCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0.25f),
            new Keyframe(0.35f, 1f),
            new Keyframe(1f, 0.3f));
    }

    private static float RandomRange(Vector2 range)
    {
        float min = Mathf.Min(range.x, range.y);
        float max = Mathf.Max(range.x, range.y);
        return Random.Range(min, max);
    }

    private static Vector3 GetAxisVector(int axis)
    {
        if (axis == 0)
            return Vector3.right;
        if (axis == 1)
            return Vector3.up;
        return Vector3.forward;
    }

    private static float GetAxis(Vector3 value, int axis)
    {
        if (axis == 0)
            return value.x;
        if (axis == 1)
            return value.y;
        return value.z;
    }

    private static void SetAxis(ref Vector3 value, int axis, float axisValue)
    {
        if (axis == 0)
            value.x = axisValue;
        else if (axis == 1)
            value.y = axisValue;
        else
            value.z = axisValue;
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        if (particleMaterial == null)
            particleMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
        if (particlePrefab == null)
            particlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultParticlePrefabPath);
#endif

        maxParticles = Mathf.Clamp(maxParticles, 8, 240);
        emissionRate = Mathf.Max(0f, emissionRate);
        refreshInterval = Mathf.Max(0.02f, refreshInterval);
        frontOffset = Mathf.Max(0f, frontOffset);
        edgeScatter = Mathf.Max(0f, edgeScatter);
        lifetime = ClampRange(lifetime, 0.01f);
        speed = ClampRange(speed, 0f);
        size = ClampRange(size, 0.01f);
        textureColumns = Mathf.Max(1, textureColumns);
        textureRows = Mathf.Max(1, textureRows);
        trailLifetime = Mathf.Max(0.01f, trailLifetime);
        trailMinVertexDistance = Mathf.Max(0.01f, trailMinVertexDistance);
    }

    private static Vector2 ClampRange(Vector2 range, float minValue)
    {
        range.x = Mathf.Max(minValue, range.x);
        range.y = Mathf.Max(minValue, range.y);
        return range;
    }

#if UNITY_EDITOR
    private void Reset()
    {
        particleMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
        particlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultParticlePrefabPath);
        ResolveRenderer();
    }
#endif
}
