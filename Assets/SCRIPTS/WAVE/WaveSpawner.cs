using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WaveSpawner : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Transform hub;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Wave wavePrefab;
    [SerializeField] private WaveWorldUI waveUiPrefab;
    [SerializeField] private Transform waveUiRoot;

    [Header("Wave Types")]
    [SerializeField] private List<WaveTypeConfig> waveTypes;

    [Header("Spawn")]
    [SerializeField] private float spawnIntervalMin = 2f;
    [SerializeField] private float spawnIntervalMax = 4f;
    [SerializeField] private int maxAliveWaves = 6;
    [SerializeField] private Transform[] startSpawnPoints;

    [Header("Despawn")]
    [SerializeField] private float despawnDistanceToHub = 20f;

    [Header("Gating source")]
    [SerializeField] private PlayerEntitlements entitlements;

    [Header("Random Pauses")]
    [SerializeField] private bool enablePauses = true;
    [SerializeField] private Vector2 pauseEveryRange = new Vector2(30f, 90f);
    [SerializeField] private Vector2 pauseDurationRange = new Vector2(5f, 10f);

    private readonly Dictionary<Wave, Queue<Wave>> _poolsByPrefab = new();
    private readonly List<Wave> _alive = new();
    private readonly List<WaveTypeConfig> _availableWaveTypes = new(16);
    private bool _warnedInvalidWaveUiRoot;

    private void Start()
    {
        SpawnInitialWaves();
        StartCoroutine(SpawnLoop());
    }

    private IEnumerator SpawnLoop()
    {
        float nextPauseAt = Time.time + GetNextPauseDelay();

        while (true)
        {
            if (enablePauses && Time.time >= nextPauseAt)
            {
                float pause = GetPauseDuration();
                if (pause > 0f)
                    yield return new WaitForSeconds(pause);

                nextPauseAt = Time.time + GetNextPauseDelay();
            }

            if (_alive.Count < maxAliveWaves)
                SpawnOne();

            yield return new WaitForSeconds(Random.Range(spawnIntervalMin, spawnIntervalMax));
        }
    }

    private float GetNextPauseDelay()
    {
        return Mathf.Max(0.1f, Random.Range(pauseEveryRange.x, pauseEveryRange.y));
    }

    private float GetPauseDuration()
    {
        return Mathf.Max(0f, Random.Range(pauseDurationRange.x, pauseDurationRange.y));
    }

    private void SpawnOne()
    {
        SpawnOneAt(spawnPoint);
    }

    private void SpawnInitialWaves()
    {
        if (startSpawnPoints == null || startSpawnPoints.Length == 0)
            return;

        for (int i = 0; i < startSpawnPoints.Length; i++)
        {
            Transform point = startSpawnPoints[i];
            if (point == null)
                continue;

            SpawnOneAt(point);
        }
    }

    private void SpawnOneAt(Transform point)
    {
        if (point == null)
            return;

        WaveTypeConfig type = PickWaveType();
        if (type == null) return;

        Wave prefab = type.prefabOverride != null ? type.prefabOverride : wavePrefab;
        Wave wave = GetFromPool(prefab);
        if (wave == null)
            return;

        wave.transform.position = point.position;
        wave.transform.rotation = point.rotation;
        wave.gameObject.SetActive(true);

        float speed = type.GetSpawnSpeed();

        wave.Init(new Wave.InitData
        {
            hub = hub,
            speed = speed,
            despawnDistanceToHub = despawnDistanceToHub,
            tint = type.tint,
            label = type.labelText,
            faceSprite = type.faceSprite,
            scaleMultiplier = type.scaleMultiplier,
            enableBob = type.enableBob,
            bobScaleYAmplitude = type.bobScaleYAmplitude,
            bobFrequency = type.bobFrequency
        });

        WaveWorldUI uiInstance = null;
        if (waveUiPrefab != null)
        {
            Transform parent = waveUiRoot != null ? waveUiRoot : transform;

            // If inspector reference points to an asset (persistent object), parent it safely to scene object.
            bool parentIsSceneObject = parent != null && parent.gameObject.scene.IsValid();
            if (!parentIsSceneObject)
            {
                parent = transform;
                if (!_warnedInvalidWaveUiRoot)
                {
                    _warnedInvalidWaveUiRoot = true;
                    Debug.LogWarning("[WaveSpawner] Wave UI Root is not a scene object. Falling back to spawner transform.", this);
                }
            }

            uiInstance = Instantiate(waveUiPrefab, parent);
            uiInstance.Bind(wave, type.labelText, type.faceSprite, type.tint);
        }

        wave.OnDespawned = () =>
        {
            _alive.Remove(wave);
            if (uiInstance != null)
                Destroy(uiInstance.gameObject);
            ReturnToPool(prefab, wave);
        };

        _alive.Add(wave);
    }

    private WaveTypeConfig PickWaveType()
    {
        if (waveTypes == null || waveTypes.Count == 0)
            return null;

        _availableWaveTypes.Clear();
        foreach (WaveTypeConfig type in waveTypes)
        {
            if (type == null || type.weight <= 0f)
                continue;

            if (type.premiumOnly)
            {
                bool unlocked = entitlements != null && entitlements.hasPremiumBeastUnlocked;
                if (!unlocked)
                    continue;
            }

            _availableWaveTypes.Add(type);
        }

        if (_availableWaveTypes.Count == 0)
            return null;

        float totalWeight = 0f;
        for (int i = 0; i < _availableWaveTypes.Count; i++)
        {
            WaveTypeConfig type = _availableWaveTypes[i];
            totalWeight += type.weight;
        }

        float r = Random.value * totalWeight;
        float acc = 0f;

        for (int i = 0; i < _availableWaveTypes.Count; i++)
        {
            WaveTypeConfig type = _availableWaveTypes[i];
            acc += type.weight;
            if (r <= acc)
                return type;
        }

        return _availableWaveTypes[_availableWaveTypes.Count - 1];
    }

    private Wave GetFromPool(Wave prefab)
    {
        if (prefab == null)
            return null;

        Queue<Wave> pool = GetPool(prefab);
        if (pool.Count > 0)
            return pool.Dequeue();

        return Instantiate(prefab, transform);
    }

    private void ReturnToPool(Wave prefab, Wave wave)
    {
        if (wave == null || prefab == null)
            return;

        wave.gameObject.SetActive(false);
        wave.transform.SetParent(transform, true);
        GetPool(prefab).Enqueue(wave);
    }

    private Queue<Wave> GetPool(Wave prefab)
    {
        if (!_poolsByPrefab.TryGetValue(prefab, out Queue<Wave> pool))
        {
            pool = new Queue<Wave>();
            _poolsByPrefab.Add(prefab, pool);
        }

        return pool;
    }
}
