using UnityEngine;

public sealed partial class BotAgent : MonoBehaviour
{
    private bool ShouldEvaluateRisk()
    {
        if (misjudgeChance > 0f && Random.value < misjudgeChance)
        {
            _nextRiskCheck = Time.time + Random.Range(misjudgeDelayRange.x, misjudgeDelayRange.y);
            return false;
        }

        return Time.time >= _nextRiskCheck;
    }

    private void ScheduleNextRiskCheck(float minOffset = 0f)
    {
        _nextRiskCheck = Time.time + Mathf.Max(minOffset, riskCheckInterval);
    }

    private void TickPatrol(System.Action pickNextTarget)
    {
        if (Time.time < _pauseUntil)
            return;

        if (!_hasTarget)
        {
            pickNextTarget?.Invoke();
            return;
        }

        if (!IsArrivedTo(_targetPosition))
            return;

        _pauseUntil = Time.time + Random.Range(pauseAtPointRange.x, pauseAtPointRange.y);
        ClearTarget();
    }

    private void PickHubRoamTargetOrClear()
    {
        if (TryPickHubTarget(out Vector3 position))
            SetTarget(position);
        else
            ClearTarget();
    }

    private void SetGameplayTargetOrClear()
    {
        if (_selectedGameplayZone != null && TrySamplePointInZone(_selectedGameplayZone, out Vector3 pointInZone))
        {
            SetTarget(pointInZone);
            return;
        }

        if (_selectedSpawnVolume != null)
        {
            SetTarget(_selectedSpawnVolume.transform.position);
            return;
        }

        if (TryPickGameplayTarget(out Vector3 fallbackPosition))
        {
            SetTarget(fallbackPosition);
            return;
        }

        ClearTarget();
    }

    private bool TrySetNearestHubTarget()
    {
        if (!TryFindNearestHubDestination(out Vector3 position, out _))
        {
            ClearTarget();
            return false;
        }

        SetTarget(position);
        return true;
    }

    private bool TryFindNearestHubDestination(out Vector3 position, out float distance)
    {
        if (TryFindContainingZone(hubZones, transform.position, out _, out _))
        {
            position = transform.position;
            distance = 0f;
            return true;
        }

        if (_cachedHubDestinations == null || _cachedHubDestinations.Length == 0)
            RefreshNavigationCaches();

        Vector3 bestPosition = transform.position;
        float bestDistanceSqr = float.MaxValue;
        bool found = false;
        Vector3 origin = transform.position;
        origin.y = 0f;

        for (int i = 0; i < _cachedHubDestinations.Length; i++)
        {
            Vector3 candidatePosition = _cachedHubDestinations[i].position;
            float candidateDistanceSqr = HorizontalDistanceSqr(origin, candidatePosition);
            if (candidateDistanceSqr >= bestDistanceSqr)
                continue;

            bestDistanceSqr = candidateDistanceSqr;
            bestPosition = candidatePosition;
            found = true;
        }

        position = bestPosition;
        distance = found ? Mathf.Sqrt(bestDistanceSqr) : 0f;

        return found;
    }

    private bool TryFindNearestShelter(out Vector3 position, out float distance)
    {
        if (TryFindContainingZone(shelterZones, transform.position, out _, out _))
        {
            position = transform.position;
            distance = 0f;
            return true;
        }

        if (_cachedShelterDestinations == null || _cachedShelterDestinations.Length == 0)
            RefreshNavigationCaches();

        Vector3 bestPosition = transform.position;
        float bestDistanceSqr = float.MaxValue;
        bool found = false;
        Vector3 origin = transform.position;
        origin.y = 0f;

        for (int i = 0; i < _cachedShelterDestinations.Length; i++)
        {
            Vector3 candidatePosition = _cachedShelterDestinations[i].position;
            float candidateDistanceSqr = HorizontalDistanceSqr(origin, candidatePosition);
            if (candidateDistanceSqr >= bestDistanceSqr)
                continue;

            bestDistanceSqr = candidateDistanceSqr;
            bestPosition = candidatePosition;
            found = true;
        }

        position = bestPosition;
        distance = found ? Mathf.Sqrt(bestDistanceSqr) : 0f;

        return found;
    }

    private bool TryFindNearestSafeShelter(out Vector3 position, out float distance)
    {
        position = default;
        distance = 0f;

        if (TryFindContainingZone(shelterZones, transform.position, out _, out _))
        {
            position = transform.position;
            return true;
        }

        if (_cachedShelterDestinations == null || _cachedShelterDestinations.Length == 0)
            RefreshNavigationCaches();

        Vector3 bestPosition = default;
        float bestDistanceSqr = float.MaxValue;
        bool found = false;
        Vector3 origin = transform.position;
        origin.y = 0f;

        for (int i = 0; i < _cachedShelterDestinations.Length; i++)
        {
            Vector3 candidatePosition = _cachedShelterDestinations[i].position;
            float candidateDistanceSqr = HorizontalDistanceSqr(origin, candidatePosition);
            if (candidateDistanceSqr >= bestDistanceSqr)
                continue;

            if (IsTravelUnsafeToPosition(candidatePosition, fleeSpeed))
                continue;

            bestDistanceSqr = candidateDistanceSqr;
            bestPosition = candidatePosition;
            found = true;
        }

        if (!found)
            return false;

        position = bestPosition;
        distance = Mathf.Sqrt(bestDistanceSqr);
        return true;
    }

    private bool TryGetShelterStandPoint(BoxCollider zone, Vector3 referencePosition, out Vector3 position)
    {
        position = default;
        if (zone == null)
            return false;

        int seed = gameObject.GetInstanceID() ^ zone.GetInstanceID() ^ 6151;
        return TryGetCachedZoneStandPoint(zone, seed, out position) ||
               TryGetGroundedZoneCenter(zone, out position);
    }

    private bool TryGetCachedZoneStandPoint(BoxCollider zone, int seed, out Vector3 position)
    {
        position = default;
        if (zone == null)
            return false;

        int zoneId = zone.GetInstanceID();
        if (_cachedZoneStandPoints.TryGetValue(zoneId, out position))
        {
            if (IsPointInsideZone(zone, position))
                return true;

            _cachedZoneStandPoints.Remove(zoneId);
        }

        if (!TrySampleStablePointInZone(zone, seed, out position))
            return false;

        _cachedZoneStandPoints[zoneId] = position;
        return true;
    }

    private bool TryGetCachedZoneWanderPoint(BoxCollider zone, out Vector3 position)
    {
        position = default;
        if (zone == null)
            return false;

        int zoneId = zone.GetInstanceID();
        if (!_cachedZoneWanderPoints.TryGetValue(zoneId, out Vector3[] points) || points == null || points.Length == 0)
        {
            points = BuildCachedZoneWanderPoints(zone);
            _cachedZoneWanderPoints[zoneId] = points;
        }

        if (points == null || points.Length == 0)
            return false;

        position = points[Random.Range(0, points.Length)];
        return true;
    }

    private Vector3[] BuildCachedZoneWanderPoints(BoxCollider zone)
    {
        int count = Mathf.Max(1, cachedZoneWanderPointCount);
        System.Collections.Generic.List<Vector3> points = new(count);
        int seed = gameObject.GetInstanceID() ^ zone.GetInstanceID() ^ 2741;

        for (int i = 0; i < count; i++)
        {
            if (!TrySampleStablePointInZone(zone, seed + (i * 193), out Vector3 candidate))
                continue;

            bool duplicate = false;
            for (int j = 0; j < points.Count; j++)
            {
                if (HorizontalDistanceSqr(points[j], candidate) <= 0.25f)
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
                points.Add(candidate);
        }

        return points.ToArray();
    }

    private bool TrySampleStablePointInZone(BoxCollider zone, int seed, out Vector3 position)
    {
        position = default;
        if (zone == null)
            return false;

        int attempts = Mathf.Max(1, zoneSampleAttempts);
        for (int i = 0; i < attempts; i++)
        {
            int sampleSeed = HashSeed(seed + (i * 193));
            float x01 = Hash01(sampleSeed);
            float z01 = Hash01(sampleSeed ^ 92821);
            if (TrySampleZoneSurfacePoint(zone, Mathf.Lerp(x01, 0.5f, zoneSampleCenterBias), Mathf.Lerp(z01, 0.5f, zoneSampleCenterBias), out position))
                return true;
        }

        return TryGetGroundedZoneCenter(zone, out position);
    }

    private static int HashSeed(int value)
    {
        unchecked
        {
            value ^= value >> 16;
            value *= 2146121005;
            value ^= value >> 15;
            value *= unchecked((int)0x846ca68b);
            value ^= value >> 16;
            return value;
        }
    }

    private static float Hash01(int value)
    {
        int hashed = HashSeed(value) & 0x7fffffff;
        return hashed / (float)int.MaxValue;
    }

    private void EnsureBrainrotCarrier()
    {
        if (brainrotCarrier == null)
            brainrotCarrier = GetComponent<BrainrotCarrier>();

        if (brainrotCarrier == null)
            brainrotCarrier = gameObject.AddComponent<BrainrotCarrier>();

        if (brainrotCarryAnchor == null)
        {
            Transform existing = transform.Find("BotBrainrotAnchor");
            if (existing != null)
                brainrotCarryAnchor = existing;
        }

        if (brainrotCarryAnchor == null)
        {
            GameObject anchorGo = new GameObject("BotBrainrotAnchor");
            anchorGo.transform.SetParent(transform, false);
            anchorGo.transform.localPosition = fallbackCarryAnchorLocalPosition;
            brainrotCarryAnchor = anchorGo.transform;
        }

        brainrotCarrier.SetSingleCarryAnchor(brainrotCarryAnchor);
        brainrotCarrier.SetInHub(false);
    }

    private void ApplySpawnMoveSpeed()
    {
        if (!randomizeMoveSpeedOnSpawn)
            return;

        float minSpeed = Mathf.Max(0f, spawnMoveSpeedMin);
        float maxSpeed = Mathf.Max(minSpeed, spawnMoveSpeedMax);
        float randomizedSpeed = Random.Range(minSpeed, maxSpeed);

        hubSpeed = randomizedSpeed;
        gameplaySpeed = randomizedSpeed;
        fleeSpeed = randomizedSpeed;
    }

    private void RefreshNavigationCaches()
    {
        RefreshHubReferenceCache();
        RefreshHubDestinationCache();
        RefreshShelterDestinationCache();
    }

    private void RefreshHubReferenceCache()
    {
        _hasCachedHubReferencePosition = TryResolveHubReferencePosition(out _cachedHubReferencePosition);
    }

    private void RefreshHubDestinationCache()
    {
        var destinations = new System.Collections.Generic.List<CachedNavigationPoint>(8);

        if (homePoint != null)
            AddCachedNavigationPoint(destinations, homePoint.position, null);

        if (hubPoints != null)
        {
            for (int i = 0; i < hubPoints.Length; i++)
            {
                Transform point = hubPoints[i];
                if (point == null)
                    continue;

                AddCachedNavigationPoint(destinations, point.position, null);
            }
        }

        if (hubZones != null)
        {
            for (int i = 0; i < hubZones.Length; i++)
            {
                BoxCollider zone = hubZones[i];
                if (zone == null ||
                    !TryGetCachedZoneStandPoint(zone, gameObject.GetInstanceID() ^ zone.GetInstanceID() ^ 18731, out Vector3 zonePosition))
                    continue;

                AddCachedNavigationPoint(destinations, zonePosition, zone);
            }
        }

        _cachedHubDestinations = destinations.Count > 0
            ? destinations.ToArray()
            : System.Array.Empty<CachedNavigationPoint>();
    }

    private void RefreshShelterDestinationCache()
    {
        var destinations = new System.Collections.Generic.List<CachedNavigationPoint>(8);
        bool useShelterZoneFallback = !HasAnyValid(shelterPoints);

        if (shelterPoints != null)
        {
            for (int i = 0; i < shelterPoints.Length; i++)
            {
                Transform point = shelterPoints[i];
                if (point == null)
                    continue;

                AddCachedNavigationPoint(destinations, point.position, null);
            }
        }

        if (useShelterZoneFallback && shelterZones != null)
        {
            for (int i = 0; i < shelterZones.Length; i++)
            {
                BoxCollider zone = shelterZones[i];
                if (zone == null || !TryGetShelterStandPoint(zone, transform.position, out Vector3 zonePosition))
                    continue;

                AddCachedNavigationPoint(destinations, zonePosition, zone);
            }
        }

        _cachedShelterDestinations = destinations.Count > 0
            ? destinations.ToArray()
            : System.Array.Empty<CachedNavigationPoint>();
    }

    private void AddCachedNavigationPoint(System.Collections.Generic.List<CachedNavigationPoint> destinations, Vector3 position, BoxCollider zone)
    {
        destinations.Add(new CachedNavigationPoint
        {
            position = position,
            zone = zone,
            hubDepth = _hasCachedHubReferencePosition ? GetDepthToHub(_cachedHubReferencePosition, position) : 0f
        });
    }

    private void CacheGameplayZoneOwners()
    {
        if (gameplayZones == null || gameplayZones.Length == 0)
        {
            _gameplayZoneOwners = System.Array.Empty<BrainrotSpawnVolume>();
            return;
        }

        if (_gameplayZoneOwners == null || _gameplayZoneOwners.Length != gameplayZones.Length)
            _gameplayZoneOwners = new BrainrotSpawnVolume[gameplayZones.Length];

        for (int i = 0; i < gameplayZones.Length; i++)
        {
            BoxCollider zone = gameplayZones[i];
            _gameplayZoneOwners[i] = zone != null ? zone.GetComponentInParent<BrainrotSpawnVolume>() : null;
        }
    }

    private BrainrotSpawnVolume GetGameplayZoneOwner(int index)
    {
        if (_gameplayZoneOwners == null || index < 0 || index >= _gameplayZoneOwners.Length)
            return null;

        return _gameplayZoneOwners[index];
    }

    private bool TryPickHubTarget(out Vector3 position)
    {
        bool canUseHome = homePoint != null;
        bool hasPointTargets = HasAnyValid(hubPoints);
        bool hasZoneTargets = HasAnyValid(hubZones);

        if (!canUseHome && !hasPointTargets && !hasZoneTargets)
        {
            position = default;
            return false;
        }

        if (canUseHome && Random.value < preferHomePointChance)
        {
            position = homePoint.position;
            return true;
        }

        bool chooseZone = hasZoneTargets && (!hasPointTargets || Random.value < 0.65f);
        if (chooseZone && TryPickRandomPointInZoneArray(hubZones, ref _lastHubZoneIndex, out position))
            return true;

        int pointIndex = PickRandomIndex(hubPoints, _lastHubIndex);
        if (pointIndex >= 0)
        {
            _lastHubIndex = pointIndex;
            position = hubPoints[pointIndex].position;
            return true;
        }

        if (canUseHome)
        {
            position = homePoint.position;
            return true;
        }

        position = default;
        return false;
    }

    private bool TryPickGameplayTarget(out Vector3 position)
    {
        if (_selectedGameplayZone != null && TrySamplePointInZone(_selectedGameplayZone, out position))
            return true;

        if (_selectedSpawnVolume != null)
        {
            position = _selectedSpawnVolume.transform.position;
            return true;
        }

        bool hasPointTargets = HasAnyValid(gameplayPoints);
        bool hasZoneTargets = HasAnyValid(gameplayZones);
        if (!hasPointTargets && !hasZoneTargets)
        {
            position = default;
            return false;
        }

        bool chooseZone = hasZoneTargets && (!hasPointTargets || Random.value < 0.75f);
        if (chooseZone && TryPickRandomPointInZoneArray(gameplayZones, ref _lastGameplayZoneIndex, out position))
            return true;

        int pointIndex = PickRandomIndex(gameplayPoints, _lastGameplayIndex);
        if (pointIndex >= 0)
        {
            _lastGameplayIndex = pointIndex;
            position = gameplayPoints[pointIndex].position;
            return true;
        }

        position = default;
        return false;
    }

    private bool TryPickRandomPointInZoneArray(BoxCollider[] zones, ref int lastIndex, out Vector3 position)
    {
        if (zones == null || zones.Length == 0)
        {
            position = default;
            return false;
        }

        int index = PickRandomIndex(zones, lastIndex);
        if (index < 0)
        {
            position = default;
            return false;
        }

        lastIndex = index;
        return TrySamplePointInZone(zones[index], out position);
    }

    private bool TrySamplePointInZone(BoxCollider zone, out Vector3 position)
    {
        position = default;
        if (zone == null)
            return false;

        int attempts = Mathf.Max(1, zoneSampleAttempts);
        for (int i = 0; i < attempts; i++)
        {
            if (TrySampleZoneSurfacePoint(zone, Mathf.Lerp(Random.value, 0.5f, zoneSampleCenterBias), Mathf.Lerp(Random.value, 0.5f, zoneSampleCenterBias), out position))
                return true;
        }

        return TryGetGroundedZoneCenter(zone, out position);
    }

    private bool TryGetGroundedZoneCenter(BoxCollider zone, out Vector3 position)
    {
        position = default;
        if (zone == null)
            return false;

        Vector3 center = zone.center;
        Vector3 extents = zone.size * 0.5f;
        Vector3 topWorld = zone.transform.TransformPoint(new Vector3(center.x, center.y + extents.y, center.z));
        Vector3 sample = new Vector3(topWorld.x, topWorld.y + groundRaycastUp, topWorld.z);
        if (Physics.Raycast(sample, Vector3.down, out RaycastHit hit, groundRaycastUp + groundRaycastDown, groundMask, QueryTriggerInteraction.Ignore))
        {
            if (IsPointInsideZone(zone, hit.point))
            {
                position = hit.point;
                return true;
            }
        }

        position = zone.transform.TransformPoint(center);
        return true;
    }

    private bool TrySampleZoneSurfacePoint(BoxCollider zone, float x01, float z01, out Vector3 position)
    {
        position = default;
        if (zone == null)
            return false;

        Vector3 center = zone.center;
        Vector3 extents = zone.size * 0.5f;
        Vector3 lossyScale = zone.transform.lossyScale;

        float localPadX = zoneEdgePadding / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.x));
        float localPadZ = zoneEdgePadding / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.z));

        float minX = center.x - extents.x + localPadX;
        float maxX = center.x + extents.x - localPadX;
        float minZ = center.z - extents.z + localPadZ;
        float maxZ = center.z + extents.z - localPadZ;

        if (minX >= maxX)
        {
            minX = center.x - extents.x;
            maxX = center.x + extents.x;
        }

        if (minZ >= maxZ)
        {
            minZ = center.z - extents.z;
            maxZ = center.z + extents.z;
        }

        Vector3 localTop = new Vector3(
            Mathf.Lerp(minX, maxX, x01),
            center.y + extents.y,
            Mathf.Lerp(minZ, maxZ, z01));

        Vector3 worldTop = zone.transform.TransformPoint(localTop);
        Vector3 sample = new Vector3(worldTop.x, worldTop.y + groundRaycastUp, worldTop.z);
        if (!Physics.Raycast(sample, Vector3.down, out RaycastHit hit, groundRaycastUp + groundRaycastDown, groundMask, QueryTriggerInteraction.Ignore))
            return false;

        if (!IsPointInsideZone(zone, hit.point))
            return false;

        position = hit.point;
        return true;
    }

    private bool TryFindContainingZone(BoxCollider[] zones, Vector3 worldPosition, out BoxCollider selectedZone, out int selectedZoneIndex)
    {
        selectedZone = null;
        selectedZoneIndex = -1;
        if (zones == null || zones.Length == 0)
            return false;

        for (int i = 0; i < zones.Length; i++)
        {
            BoxCollider zone = zones[i];
            if (zone == null)
                continue;

            if (!IsPointInsideZone(zone, worldPosition))
                continue;

            selectedZone = zone;
            selectedZoneIndex = i;
            return true;
        }

        return false;
    }

    private bool IsArrivedTo(Vector3 targetPosition)
    {
        return HorizontalDistanceSqr(transform.position, targetPosition) <= _arriveDistanceSqr;
    }

    private void SetTarget(Vector3 position)
    {
        _targetPosition = position;
        _hasTarget = true;
        _lastTargetDistanceSqr = HorizontalDistanceSqr(transform.position, position);
        _lastProgressTime = Time.time;
    }

    private void ClearTarget()
    {
        _hasTarget = false;
        _targetPosition = transform.position;
        _lastTargetDistanceSqr = float.MaxValue;
        _lastProgressTime = Time.time;
    }

    private static bool IsPointInsideZone(BoxCollider zone, Vector3 worldPosition)
    {
        if (zone == null)
            return false;

        Vector3 local = zone.transform.InverseTransformPoint(worldPosition) - zone.center;
        Vector3 extents = zone.size * 0.5f;
        const float epsilonXZ = 0.02f;
        const float epsilonY = 0.5f;
        return Mathf.Abs(local.x) <= extents.x + epsilonXZ &&
               Mathf.Abs(local.y) <= extents.y + epsilonY &&
               Mathf.Abs(local.z) <= extents.z + epsilonXZ;
    }

    private static Transform FindPlayerTransform()
    {
        PlayerController playerController = FindObjectOfType<PlayerController>();
        if (playerController != null)
            return playerController.transform;

        PlayerRespawn playerRespawn = FindObjectOfType<PlayerRespawn>();
        return playerRespawn != null ? playerRespawn.transform : null;
    }

    private static bool HasAnyValid(Transform[] points)
    {
        if (points == null || points.Length == 0)
            return false;

        for (int i = 0; i < points.Length; i++)
        {
            if (points[i] != null)
                return true;
        }

        return false;
    }

    private static bool HasAnyValid(BoxCollider[] zones)
    {
        if (zones == null || zones.Length == 0)
            return false;

        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] != null)
                return true;
        }

        return false;
    }

    private static int PickRandomIndex(Transform[] points, int excludeIndex)
    {
        if (points == null || points.Length == 0)
            return -1;

        int validCount = 0;
        for (int i = 0; i < points.Length; i++)
        {
            if (points[i] != null)
                validCount++;
        }

        if (validCount == 0)
            return -1;

        if (validCount == 1)
        {
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i] != null)
                    return i;
            }
        }

        int attempts = 8;
        while (attempts-- > 0)
        {
            int index = Random.Range(0, points.Length);
            if (index == excludeIndex || points[index] == null)
                continue;

            return index;
        }

        for (int i = 0; i < points.Length; i++)
        {
            if (i != excludeIndex && points[i] != null)
                return i;
        }

        return -1;
    }

    private static int PickRandomIndex(BoxCollider[] zones, int excludeIndex)
    {
        if (zones == null || zones.Length == 0)
            return -1;

        int validCount = 0;
        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] != null)
                validCount++;
        }

        if (validCount == 0)
            return -1;

        if (validCount == 1)
        {
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] != null)
                    return i;
            }
        }

        int attempts = 8;
        while (attempts-- > 0)
        {
            int index = Random.Range(0, zones.Length);
            if (index == excludeIndex || zones[index] == null)
                continue;

            return index;
        }

        for (int i = 0; i < zones.Length; i++)
        {
            if (i != excludeIndex && zones[i] != null)
                return i;
        }

        return -1;
    }

    private static int IndexOfZone(BoxCollider[] zones, BoxCollider zone)
    {
        if (zones == null || zone == null)
            return -1;

        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] == zone)
                return i;
        }

        return -1;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private static float HorizontalDistanceToZone(BoxCollider zone, Vector3 worldPosition)
    {
        if (zone == null)
            return float.MaxValue;

        Vector3 local = zone.transform.InverseTransformPoint(worldPosition) - zone.center;
        Vector3 extents = zone.size * 0.5f;
        float clampedX = Mathf.Clamp(local.x, -extents.x, extents.x);
        float clampedZ = Mathf.Clamp(local.z, -extents.z, extents.z);
        Vector3 nearestLocal = zone.center + new Vector3(clampedX, local.y, clampedZ);
        Vector3 nearestWorld = zone.transform.TransformPoint(nearestLocal);
        return HorizontalDistance(worldPosition, nearestWorld);
    }

    private static float HorizontalDistanceSqr(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return (a - b).sqrMagnitude;
    }

    private static Vector2 Flatten(Vector3 value)
    {
        return new Vector2(value.x, value.z);
    }

    private static System.Collections.Generic.List<WaveSnapshot> GetSharedWaveSnapshots()
    {
        int frame = Time.frameCount;
        if (_sharedWaveSnapshotFrame == frame)
            return SharedWaveSnapshots;

        _sharedWaveSnapshotFrame = frame;
        SharedWaveSnapshots.Clear();

        var waves = Wave.ActiveWaves;
        for (int i = 0; i < waves.Count; i++)
        {
            Wave wave = waves[i];
            if (wave == null || !wave.IsInitialized)
                continue;

            Vector3 wavePosition = wave.transform.position;
            SharedWaveSnapshots.Add(new WaveSnapshot
            {
                flatPosition = new Vector2(wavePosition.x, wavePosition.z),
                speed = Mathf.Max(0.01f, wave.CurrentSpeed),
                horizontalThickness = GetWaveHorizontalThickness(wave)
            });
        }

        return SharedWaveSnapshots;
    }

    private static float GetWaveHorizontalThickness(Wave wave)
    {
        if (wave == null)
            return 0.5f;

        return Mathf.Max(0.5f, wave.HorizontalThickness);
    }

    private void RefreshDerivedThresholds()
    {
        float arrive = Mathf.Max(0f, arriveDistance);
        float pickup = Mathf.Max(0f, brainrotPickupDistance);
        _arriveDistanceSqr = arrive * arrive;
        _brainrotPickupDistanceSqr = pickup * pickup;
    }
}
