using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class BrainrotSpawnVolume : MonoBehaviour
{
    [Header("Refs")]
    public BrainrotDatabase database;

    [Header("Spawn Rules")]
    public int maxAlive = 6;
    public float checkIntervalSec = 5f;

    [Range(0f, 1f)]
    public float modChance = 0.03f;

    [Header("Lifetime (seconds)")]
    public Vector2 lifetimeRange = new Vector2(40f, 120f);

    [Header("Category")]
    public BrainrotRarity spawnRarity = BrainrotRarity.Common;

    [Header("Placement")]
    public LayerMask groundMask = ~0;
    public LayerMask blockMask = ~0;
    public float raycastUp = 30f;
    public float raycastDown = 200f;
    public float groundOffset = 0.05f;
    public float spawnExtraHeight = 0.03f;
    public int maxPlaceAttempts = 10;
    public float placementCheckRadius = 0.6f;

    [Header("Spawn Visual")]
    public float spawnScaleMultiplier = 1.5f;

    [Header("Interact Trigger Spacing")]
    public bool preventInteractTriggerOverlap = true;
    public LayerMask interactTriggerMask = ~0;
    public float interactTriggerRadius = 2f;
    public float interactTriggerPadding = 1f;
    public int triggerCheckBufferSize = 64;

    [Header("World UI")]
    public BrainrotWorldUI worldUiPrefab;
    public Vector3 worldUiLocalPosition = new Vector3(0f, 0f, -10f);

    private BoxCollider _box;

    private readonly List<BrainrotDefinition> _candidates = new();
    private readonly List<VolumeSpawnedObject> _spawnedObjects = new(128);
    private Collider[] _triggerCheckBuffer;
    private int _pendingSpawnRequests;
    public IReadOnlyList<VolumeSpawnedObject> SpawnedObjects => _spawnedObjects;

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();
        _triggerCheckBuffer = new Collider[Mathf.Max(8, triggerCheckBufferSize)];
    }

    private void Start()
    {
        if (database) database.Warmup();

        // 1) На старте заполняем
        SpawnUntilMax();

        // 2) Потом раз в 5 сек проверяем и доспавниваем
        InvokeRepeating(nameof(SpawnUntilMax), checkIntervalSec, checkIntervalSec);
    }

    public void NotifySpawnedDestroyed()
    {
        // Legacy hook for backward compatibility with older spawned objects.
        // Actual tracking is handled by Register/Unregister.
    }

    private void SpawnUntilMax()
    {
        if (!database) return;
        if (maxAlive <= 0) return;

        while ((_spawnedObjects.Count + _pendingSpawnRequests) < maxAlive)
        {
            if (!TryQueueSpawnOne())
                break;
        }
    }

    private bool TryQueueSpawnOne()
    {
        BrainrotDefinition def = PickDefinition();
        if (def == null) return false;

        // мод (редко)
        string modId = null;
        if (database.mods != null && database.mods.Count > 0 && Random.value < modChance)
        {
            BrainrotModDefinition m = database.mods[Random.Range(0, database.mods.Count)];
            if (m)
                modId = string.IsNullOrWhiteSpace(m.id) ? m.name : m.id;
        }

        if (!TryPickPointOnGround(out Vector3 pos, out Quaternion _))
            return false;

        pos += Vector3.up * Mathf.Max(0f, spawnExtraHeight);

        _pendingSpawnRequests++;
        StartCoroutine(SpawnOneRoutine(def, modId, pos));
        return true;
    }

    private IEnumerator SpawnOneRoutine(BrainrotDefinition def, string modId, Vector3 position)
    {
        GameObject visualPrefab = null;
        yield return BrainrotVisualPrefabProvider.LoadPrefab(def, loaded => visualPrefab = loaded);

        _pendingSpawnRequests = Mathf.Max(0, _pendingSpawnRequests - 1);

        if (this == null || !isActiveAndEnabled)
            yield break;

        if (def == null || visualPrefab == null)
            yield break;

        Quaternion rotation = visualPrefab.transform.rotation;
        GameObject go = Instantiate(visualPrefab, position, rotation);
        float clampedScale = Mathf.Max(0.01f, spawnScaleMultiplier);
        go.transform.localScale *= clampedScale;
        BrainrotModDefinition mod = database != null ? database.GetMod(modId) : null;
        BrainrotModRuntime.ApplyVisuals(go, mod);

        if (mod != null)
        {
            GameObject vfxPrefab = null;
            yield return BrainrotModVfxPrefabProvider.LoadPrefab(mod, loaded => vfxPrefab = loaded);
            if (vfxPrefab != null)
            {
                GameObject vfx = Instantiate(vfxPrefab, go.transform, false);
                BrainrotModRuntime.ApplyVisuals(vfx, mod);
            }
        }

        // Минимальные данные (что это за брейнрот)
        BrainrotSpawnTag tag = go.GetComponent<BrainrotSpawnTag>();
        if (!tag) tag = go.AddComponent<BrainrotSpawnTag>();
        tag.Init(def.id, modId);

        if (!go.GetComponent<BrainrotPickable>())
            go.AddComponent<BrainrotPickable>();

        if (!go.GetComponent<IdleTween>())
            go.AddComponent<IdleTween>();

        // Авто-удаление 40–120 сек
        BrainrotAutoDespawn despawn = go.GetComponent<BrainrotAutoDespawn>();
        if (!despawn) despawn = go.AddComponent<BrainrotAutoDespawn>();
        float life = Mathf.Clamp(Random.Range(lifetimeRange.x, lifetimeRange.y), 1f, 999999f);
        despawn.StartTimer(life);

        BrainrotWorldUI spawnedUi = SpawnWorldUI(go);
        SetupDistanceCulling(go, spawnedUi);

        // Alive tracking
        VolumeSpawnedObject hook = go.GetComponent<VolumeSpawnedObject>();
        if (!hook) hook = go.AddComponent<VolumeSpawnedObject>();
        hook.Init(this);
    }

    private BrainrotWorldUI SpawnWorldUI(GameObject brainrotGo)
    {
        if (!worldUiPrefab) return null;

        BrainrotWorldUI ui = Instantiate(worldUiPrefab, brainrotGo.transform, true);
        ui.transform.localPosition = worldUiLocalPosition;

        ui.Init(database);
        return ui;
    }

    private static void SetupDistanceCulling(GameObject brainrotGo, BrainrotWorldUI spawnedUi)
    {
        if (brainrotGo == null)
            return;

        BrainrotDistanceCullingTarget cullingTarget = brainrotGo.GetComponent<BrainrotDistanceCullingTarget>();
        if (cullingTarget == null)
            cullingTarget = brainrotGo.AddComponent<BrainrotDistanceCullingTarget>();

        cullingTarget.Configure(spawnedUi != null ? spawnedUi.gameObject : null);
    }

    private BrainrotDefinition PickDefinition()
    {
        if (database.brainrots == null || database.brainrots.Count == 0) return null;

        _candidates.Clear();
        for (int i = 0; i < database.brainrots.Count; i++)
        {
            BrainrotDefinition b = database.brainrots[i];
            if (b && b.rarity == spawnRarity)
                _candidates.Add(b);
        }

        if (_candidates.Count == 0) return null;
        return _candidates[Random.Range(0, _candidates.Count)];
    }

    private bool TryPickPointOnGround(out Vector3 pos, out Quaternion rot)
    {
        for (int attempt = 0; attempt < maxPlaceAttempts; attempt++)
        {
            Vector3 local = RandomPointInBoxLocal(_box);
            Vector3 world = _box.transform.TransformPoint(local);

            Vector3 origin = world + Vector3.up * raycastUp;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                                raycastUp + raycastDown, groundMask, QueryTriggerInteraction.Ignore))
            {
                pos = hit.point + Vector3.up * groundOffset;
                rot = Quaternion.identity;

                if (IsFree(pos))
                    return true;
            }
        }

        pos = default;
        rot = default;
        return false;
    }

    private bool IsFree(Vector3 position)
    {
        float r = Mathf.Max(0.05f, placementCheckRadius);
        if (Physics.CheckSphere(position, r, blockMask, QueryTriggerInteraction.Ignore))
            return false;

        if (!preventInteractTriggerOverlap)
            return true;

        return IsFarFromOtherInteractTriggers(position);
    }

    private bool IsFarFromOtherInteractTriggers(Vector3 position)
    {
        float checkRadius = Mathf.Max(0.05f, (interactTriggerRadius * 2f) + interactTriggerPadding);
        int count = Physics.OverlapSphereNonAlloc(
            position,
            checkRadius,
            _triggerCheckBuffer,
            interactTriggerMask,
            QueryTriggerInteraction.Collide
        );

        for (int i = 0; i < count; i++)
        {
            Collider c = _triggerCheckBuffer[i];
            if (c == null || !c.isTrigger)
                continue;

            if (c.GetComponentInParent<BrainrotPickable>() != null)
                return false;
        }

        return true;
    }

    private static Vector3 RandomPointInBoxLocal(BoxCollider box)
    {
        Vector3 c = box.center;
        Vector3 s = box.size * 0.5f;

        float x = Random.Range(-s.x, s.x);
        float y = Random.Range(-s.y, s.y);
        float z = Random.Range(-s.z, s.z);

        return c + new Vector3(x, y, z);
    }

    internal void RegisterSpawnedObject(VolumeSpawnedObject obj)
    {
        if (obj == null)
            return;

        _spawnedObjects.Add(obj);
    }

    internal void UnregisterSpawnedObject(VolumeSpawnedObject obj)
    {
        if (obj == null)
            return;

        _spawnedObjects.Remove(obj);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (!box) return;

        Gizmos.matrix = box.transform.localToWorldMatrix;
        Gizmos.color = new Color(0f, 1f, 0f, 0.15f);
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = new Color(0f, 1f, 0f, 0.8f);
        Gizmos.DrawWireCube(box.center, box.size);
    }
#endif
}
