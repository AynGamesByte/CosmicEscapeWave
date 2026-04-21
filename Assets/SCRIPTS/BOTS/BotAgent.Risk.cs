using UnityEngine;

public sealed partial class BotAgent : MonoBehaviour
{
    private bool TryGetWaveThreat(out float waveDistance, out float waveSpeed)
    {
        waveDistance = 0f;
        waveSpeed = 0f;

        var waves = GetSharedWaveSnapshots();
        if (waves.Count <= 0)
            return false;

        Vector2 origin = Flatten(transform.position);
        float bestSqrDistance = float.MaxValue;
        float bestSpeed = 0f;

        for (int i = 0; i < waves.Count; i++)
        {
            WaveSnapshot snapshot = waves[i];
            float sqrDistance = (snapshot.flatPosition - origin).sqrMagnitude;
            if (sqrDistance >= bestSqrDistance)
                continue;

            bestSqrDistance = sqrDistance;
            bestSpeed = snapshot.speed;
        }

        if (bestSqrDistance == float.MaxValue)
            return false;

        waveDistance = Mathf.Sqrt(bestSqrDistance);
        waveSpeed = bestSpeed;
        return true;
    }

    private bool IsDangerStillHigh()
    {
        var waves = GetSharedWaveSnapshots();
        if (waves.Count <= 0)
            return false;

        Vector2 origin = Flatten(transform.position);
        for (int i = 0; i < waves.Count; i++)
        {
            WaveSnapshot snapshot = waves[i];
            float clearDistance = shelterClearDistance + (snapshot.speed * riskDistanceBoostForFastWaves * 0.25f);
            if ((snapshot.flatPosition - origin).sqrMagnitude < (clearDistance * clearDistance))
                return true;
        }

        return false;
    }

    private bool ShouldKeepWaitingInShelter()
    {
        bool wantsReturnToHub =
            (brainrotCarrier != null && brainrotCarrier.HasBrainrot) ||
            _resumeStateAfterShelter == BotState.ReturnHub;

        if (wantsReturnToHub)
        {
            if (TryFindNearestHubDestination(out Vector3 hubPosition, out _))
            {
                if (!IsHubTravelUnsafe(hubPosition, gameplaySpeed) ||
                    TryFindNextShelterTowardsTarget(hubPosition, out _))
                {
                    return false;
                }

                return true;
            }

            return IsDangerStillHigh();
        }

        if (TryGetActiveGameplayObjective(out Vector3 objectivePosition))
        {
            if (!IsTravelUnsafeToPosition(objectivePosition, gameplaySpeed) ||
                TryFindNextShelterTowardsTarget(objectivePosition, out _))
            {
                return false;
            }

            return true;
        }

        return IsDangerStillHigh();
    }

    private bool TryGetActiveGameplayObjective(out Vector3 position)
    {
        position = default;

        if (IsCurrentBrainrotTargetValid())
        {
            position = _targetBrainrot.transform.position;
            return true;
        }

        return TryGetSelectedGameplayZonePosition(out position);
    }

    private bool IsTravelUnsafeForAnyWave(float travelDistance, float moveSpeed)
    {
        var waves = GetSharedWaveSnapshots();
        if (waves.Count <= 0)
            return false;

        Vector2 origin = Flatten(transform.position);
        for (int i = 0; i < waves.Count; i++)
        {
            WaveSnapshot snapshot = waves[i];
            float waveDistance = Mathf.Sqrt((snapshot.flatPosition - origin).sqrMagnitude);
            if (WouldWaveCatchBeforeDistance(waveDistance, snapshot.speed, travelDistance, moveSpeed))
                return true;
        }

        return false;
    }

    private bool TryGetHubReferencePosition(out Vector3 position)
    {
        if (_hasCachedHubReferencePosition)
        {
            position = _cachedHubReferencePosition;
            return true;
        }

        return TryResolveHubReferencePosition(out position);
    }

    private bool TryResolveHubReferencePosition(out Vector3 position)
    {
        if (homePoint != null)
        {
            position = homePoint.position;
            return true;
        }

        if (hubPoints != null)
        {
            for (int i = 0; i < hubPoints.Length; i++)
            {
                Transform point = hubPoints[i];
                if (point == null)
                    continue;

                position = point.position;
                return true;
            }
        }

        if (hubZones != null)
        {
            for (int i = 0; i < hubZones.Length; i++)
            {
                BoxCollider zone = hubZones[i];
                if (zone == null || !TryGetGroundedZoneCenter(zone, out Vector3 zonePosition))
                    continue;

                position = zonePosition;
                return true;
            }
        }

        position = transform.position;
        return false;
    }

    private bool WanderInsideCurrentShelterIfAny()
    {
        if (!TryFindContainingZone(shelterZones, transform.position, out BoxCollider shelterZone, out _))
        {
            ClearTarget();
            return false;
        }

        if (_hasTarget && !IsArrivedTo(_targetPosition))
            return true;

        if (_hasTarget && IsArrivedTo(_targetPosition))
        {
            ClearTarget();
            _pauseUntil = Mathf.Max(_pauseUntil, Time.time + Random.Range(0.25f, 0.75f));
            return true;
        }

        if (Time.time < _pauseUntil)
            return true;

        if (!TryGetCachedZoneWanderPoint(shelterZone, out Vector3 position) &&
            !TrySamplePointInZone(shelterZone, out position))
            return false;

        SetTarget(position);
        return true;
    }

    private bool TryGetSelectedGameplayZonePosition(out Vector3 position)
    {
        if (_selectedGameplayZone != null &&
            TryGetCachedZoneStandPoint(_selectedGameplayZone, gameObject.GetInstanceID() ^ _selectedGameplayZone.GetInstanceID() ^ 9157, out position))
            return true;

        if (_selectedSpawnVolume != null)
        {
            position = _selectedSpawnVolume.transform.position;
            return true;
        }

        position = default;
        return false;
    }

    private bool TryGetGameplayEntryPosition(BoxCollider selectedZone, BrainrotSpawnVolume selectedVolume, out Vector3 position)
    {
        if (selectedZone != null &&
            TryGetCachedZoneStandPoint(selectedZone, gameObject.GetInstanceID() ^ selectedZone.GetInstanceID() ^ 9157, out position))
            return true;

        if (selectedVolume != null)
        {
            position = selectedVolume.transform.position;
            return true;
        }

        position = default;
        return false;
    }

    private bool TryFindNextShelterTowardsTarget(Vector3 targetPosition, out Vector3 position)
    {
        position = default;
        Vector3 bestPosition = default;

        if (_cachedShelterDestinations == null || _cachedShelterDestinations.Length == 0)
            RefreshNavigationCaches();

        Vector3 currentFlat = transform.position;
        currentFlat.y = 0f;
        Vector3 targetFlat = targetPosition;
        targetFlat.y = 0f;

        Vector3 toTarget = targetFlat - currentFlat;
        float currentTargetDistance = toTarget.magnitude;
        if (currentTargetDistance <= arriveDistance)
            return false;

        Vector3 targetDirection = toTarget / currentTargetDistance;
        float bestScore = float.MaxValue;
        bool found = false;

        bool hasCurrentShelter = TryFindContainingZone(shelterZones, transform.position, out BoxCollider currentShelterZone, out _);
        bool hasHubReference = TryGetHubReferencePosition(out Vector3 hubReference);
        float currentDepth = hasHubReference ? GetDepthToHub(hubReference, transform.position) : 0f;
        float targetDepth = hasHubReference ? GetDepthToHub(hubReference, targetPosition) : 0f;
        bool movingDeeper = hasHubReference && targetDepth > currentDepth + 0.25f;
        bool movingTowardHub = hasHubReference && targetDepth + 0.25f < currentDepth;

        bool TryConsiderCandidate(CachedNavigationPoint candidate)
        {
            Vector3 candidatePosition = candidate.position;
            Vector3 candidateFlat = candidatePosition;
            candidateFlat.y = 0f;
            Vector3 toCandidate = candidateFlat - currentFlat;
            float candidateDistance = toCandidate.magnitude;
            if (candidateDistance <= arriveDistance)
                return false;

            float forward = Vector3.Dot(toCandidate / Mathf.Max(0.01f, candidateDistance), targetDirection);
            if (forward <= 0.15f)
                return false;

            if (IsTravelUnsafeToPosition(candidatePosition, fleeSpeed))
                return false;

            float candidateTargetDistance = HorizontalDistance(candidatePosition, targetPosition);
            if (candidateTargetDistance >= currentTargetDistance - 0.2f)
                return false;

            float score = candidateDistance + (candidateTargetDistance * 0.2f);

            if (hasHubReference)
            {
                float candidateDepth = _hasCachedHubReferencePosition
                    ? candidate.hubDepth
                    : GetDepthToHub(hubReference, candidatePosition);
                if (movingDeeper)
                {
                    if (candidateDepth <= currentDepth + shelterHopMinProgress)
                        return false;

                    if (candidateDepth > targetDepth + shelterSafetyMargin)
                        return false;
                }
                else if (movingTowardHub)
                {
                    if (candidateDepth >= currentDepth - 0.15f)
                        return false;
                }

                score += Mathf.Abs(candidateDepth - targetDepth) * 0.12f;
            }

            if (score >= bestScore)
                return false;

            bestScore = score;
            bestPosition = candidatePosition;
            found = true;
            return true;
        }

        for (int i = 0; i < _cachedShelterDestinations.Length; i++)
        {
            CachedNavigationPoint candidate = _cachedShelterDestinations[i];
            if (hasCurrentShelter && currentShelterZone != null)
            {
                if (candidate.zone == currentShelterZone)
                    continue;

                if (candidate.zone == null && IsPointInsideZone(currentShelterZone, candidate.position))
                    continue;
            }

            TryConsiderCandidate(candidate);
        }

        if (found)
            position = bestPosition;

        return found;
    }

    private bool HasWaveBetweenPoints(Vector3 from, Vector3 to)
    {
        if (TryGetHubReferencePosition(out Vector3 hubReference))
        {
            float depthFrom = GetDepthToHub(hubReference, from);
            float depthTo = GetDepthToHub(hubReference, to);
            if (HasWaveBetweenDepths(hubReference, depthFrom, depthTo))
                return true;
        }

        Vector2 start = Flatten(from);
        Vector2 end = Flatten(to);
        Vector2 segment = end - start;
        float length = segment.magnitude;
        if (length <= 0.05f)
            return false;

        Vector2 direction = segment / length;
        var waves = GetSharedWaveSnapshots();
        for (int i = 0; i < waves.Count; i++)
        {
            WaveSnapshot snapshot = waves[i];
            float along = Vector2.Dot(snapshot.flatPosition - start, direction);
            if (along < -shelterSafetyMargin || along > length + shelterSafetyMargin)
                continue;

            Vector2 closest = start + (direction * Mathf.Clamp(along, 0f, length));
            float blockRadius = GetWaveBlockRadius(snapshot.horizontalThickness);
            if ((snapshot.flatPosition - closest).sqrMagnitude <= (blockRadius * blockRadius))
                return true;
        }

        return false;
    }

    private float GetWaveBlockRadius(float horizontalThickness)
    {
        float radius = Mathf.Max(1.5f, shelterSafetyMargin * 4f);
        return Mathf.Max(radius, horizontalThickness + shelterSafetyMargin);
    }

    private bool IsPointDirectlyReachable(Vector3 point)
    {
        float height = controller != null ? Mathf.Max(controller.height * 0.5f, 0.8f) : 0.9f;
        float radius = controller != null ? Mathf.Max(controller.radius * 0.8f, 0.15f) : 0.2f;

        Vector3 from = transform.position + Vector3.up * height;
        Vector3 to = point + Vector3.up * height;
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance <= 0.05f)
            return true;

        return !Physics.SphereCast(
            from,
            radius,
            delta / distance,
            out _,
            distance,
            jumpObstacleMask,
            QueryTriggerInteraction.Ignore);
    }

    private float GetDepthToHub(Vector3 hubReference, Vector3 worldPosition)
    {
        return HorizontalDistance(hubReference, worldPosition);
    }

    private bool HasWaveBetweenDepths(Vector3 hubReference, float depthA, float depthB)
    {
        float minDepth = Mathf.Min(depthA, depthB);
        float maxDepth = Mathf.Max(depthA, depthB);
        var waves = GetSharedWaveSnapshots();
        Vector2 hubFlat = Flatten(hubReference);

        for (int i = 0; i < waves.Count; i++)
        {
            WaveSnapshot snapshot = waves[i];
            float waveDepth = Vector2.Distance(hubFlat, snapshot.flatPosition);
            float waveRadius = GetWaveBlockRadius(snapshot.horizontalThickness);
            if ((waveDepth + waveRadius + shelterSafetyMargin) >= minDepth &&
                (waveDepth - waveRadius - shelterSafetyMargin) <= maxDepth)
                return true;
        }

        return false;
    }

    private bool IsTravelUnsafeToPosition(Vector3 destination, float moveSpeed)
    {
        if (TryGetHubReferencePosition(out Vector3 hubReference))
        {
            float originDepth = GetDepthToHub(hubReference, transform.position);
            float destinationDepth = GetDepthToHub(hubReference, destination);

            if (destinationDepth + 0.15f < originDepth)
                return IsRetreatUnsafeToDestination(hubReference, destination, moveSpeed);

            return HasWaveBetweenPoints(transform.position, destination);
        }

        float travelDistance = HorizontalDistance(transform.position, destination);
        return HasWaveBetweenPoints(transform.position, destination) ||
               IsTravelUnsafeForAnyWave(travelDistance, moveSpeed);
    }

    private bool IsRetreatUnsafeToDestination(Vector3 hubReference, Vector3 destination, float moveSpeed)
    {
        float originDepth = GetDepthToHub(hubReference, transform.position);
        float destinationDepth = GetDepthToHub(hubReference, destination);
        float minDepth = Mathf.Min(originDepth, destinationDepth);
        float maxDepth = Mathf.Max(originDepth, destinationDepth);
        float travelDistance = HorizontalDistance(transform.position, destination);
        if (travelDistance <= 0.01f)
            return false;

        var waves = GetSharedWaveSnapshots();
        for (int i = 0; i < waves.Count; i++)
        {
            WaveSnapshot snapshot = waves[i];
            Vector3 waveWorldPosition = new Vector3(snapshot.flatPosition.x, transform.position.y, snapshot.flatPosition.y);
            float waveDepth = GetDepthToHub(hubReference, waveWorldPosition);
            float waveRadius = GetWaveBlockRadius(snapshot.horizontalThickness);
            float leadingEdgeDepth = Mathf.Max(0f, waveDepth - waveRadius);
            float trailingEdgeDepth = waveDepth + waveRadius;

            if (leadingEdgeDepth <= maxDepth + shelterSafetyMargin &&
                trailingEdgeDepth >= minDepth - shelterSafetyMargin)
                return true;

            if (leadingEdgeDepth > originDepth + shelterSafetyMargin &&
                WouldTrailingWaveCatchBeforeDestination(originDepth, leadingEdgeDepth, travelDistance, moveSpeed, snapshot.speed))
                return true;
        }

        return false;
    }

    private bool TryFindNextShelterTowardsDepth(Vector3 hubReference, float currentDepth, float targetDepth, out Vector3 position, out float depth)
    {
        position = default;
        depth = 0f;
        float bestDepth = float.MaxValue;
        bool found = false;
        float minDepth = currentDepth + 0.2f;
        float maxDepth = targetDepth - 0.2f;

        if (maxDepth <= minDepth)
            return false;

        if (_cachedShelterDestinations == null || _cachedShelterDestinations.Length == 0)
            RefreshNavigationCaches();

        for (int i = 0; i < _cachedShelterDestinations.Length; i++)
        {
            CachedNavigationPoint candidate = _cachedShelterDestinations[i];
            float candidateDepth = _hasCachedHubReferencePosition
                ? candidate.hubDepth
                : GetDepthToHub(hubReference, candidate.position);
            if (candidateDepth < minDepth || candidateDepth > maxDepth || candidateDepth >= bestDepth)
                continue;

            bestDepth = candidateDepth;
            position = candidate.position;
            found = true;
        }

        depth = found ? bestDepth : 0f;
        return found;
    }

    private bool TryFindShelterAtOrBeforeDepth(Vector3 hubReference, float currentDepth, out Vector3 position, out float depth)
    {
        position = default;
        depth = 0f;
        float bestDepth = float.MinValue;
        bool found = false;
        float maxDepth = currentDepth + 0.2f;

        if (_cachedShelterDestinations == null || _cachedShelterDestinations.Length == 0)
            RefreshNavigationCaches();

        for (int i = 0; i < _cachedShelterDestinations.Length; i++)
        {
            CachedNavigationPoint candidate = _cachedShelterDestinations[i];
            float candidateDepth = _hasCachedHubReferencePosition
                ? candidate.hubDepth
                : GetDepthToHub(hubReference, candidate.position);
            if (candidateDepth > maxDepth || candidateDepth <= bestDepth)
                continue;

            bestDepth = candidateDepth;
            position = candidate.position;
            found = true;
        }

        depth = found ? bestDepth : 0f;
        return found;
    }

    private bool IsHubTravelUnsafe(Vector3 hubPosition, float moveSpeed)
    {
        Vector2 botFlat = Flatten(transform.position);
        float botToHubDistance = GetHubTravelDistanceToSafety(transform.position, hubPosition);
        if (botToHubDistance <= 0.01f)
            return false;

        var waves = GetSharedWaveSnapshots();
        for (int i = 0; i < waves.Count; i++)
        {
            WaveSnapshot snapshot = waves[i];
            Vector3 waveWorldPosition = new Vector3(snapshot.flatPosition.x, transform.position.y, snapshot.flatPosition.y);
            float waveToHubDistance = GetHubTravelDistanceToSafety(waveWorldPosition, hubPosition);
            float waveRadius = GetWaveBlockRadius(snapshot.horizontalThickness);

            if (waveToHubDistance <= botToHubDistance - waveRadius)
            {
                if (WouldCatchAheadWaveBeforeHub(botToHubDistance, waveToHubDistance, waveRadius, moveSpeed, snapshot.speed))
                    return true;

                continue;
            }

            if (WouldTrailingWaveCatchBeforeHub(botToHubDistance, waveToHubDistance, waveRadius, moveSpeed, snapshot.speed))
                return true;
        }

        return false;
    }

    private float GetHubTravelDistanceToSafety(Vector3 worldPosition, Vector3 fallbackHubPosition)
    {
        float bestDistance = float.MaxValue;

        if (hubZones != null)
        {
            for (int i = 0; i < hubZones.Length; i++)
            {
                BoxCollider zone = hubZones[i];
                if (zone == null)
                    continue;

                float distance = HorizontalDistanceToZone(zone, worldPosition);
                if (distance < bestDistance)
                    bestDistance = distance;
            }
        }

        if (homePoint != null)
            bestDistance = Mathf.Min(bestDistance, HorizontalDistance(worldPosition, homePoint.position));

        if (hubPoints != null)
        {
            for (int i = 0; i < hubPoints.Length; i++)
            {
                Transform point = hubPoints[i];
                if (point == null)
                    continue;

                bestDistance = Mathf.Min(bestDistance, HorizontalDistance(worldPosition, point.position));
            }
        }

        if (bestDistance < float.MaxValue)
            return bestDistance;

        return HorizontalDistance(worldPosition, fallbackHubPosition);
    }

    private bool WouldCatchAheadWaveBeforeHub(float botToHubDistance, float waveToHubDistance, float waveRadius, float moveSpeed, float waveSpeed)
    {
        float botSpeed = Mathf.Max(0.01f, moveSpeed);
        float safeWaveSpeed = Mathf.Max(0.01f, waveSpeed);
        float trailingEdgeDepth = waveToHubDistance + waveRadius;
        if (trailingEdgeDepth + shelterSafetyMargin >= botToHubDistance)
            return true;

        if (botSpeed <= safeWaveSpeed)
            return false;

        float separation = Mathf.Max(0f, botToHubDistance - trailingEdgeDepth);
        float catchTime = separation / Mathf.Max(0.01f, botSpeed - safeWaveSpeed);
        float waveDisappearTime = Mathf.Max(0f, waveToHubDistance - waveRadius) / safeWaveSpeed;
        return catchTime + shelterSafetyMargin < waveDisappearTime;
    }

    private bool WouldTrailingWaveCatchBeforeHub(float botToHubDistance, float waveToHubDistance, float waveRadius, float moveSpeed, float waveSpeed)
    {
        float botSpeed = Mathf.Max(0.01f, moveSpeed);
        float safeWaveSpeed = Mathf.Max(0.01f, waveSpeed);
        float leadingEdgeDepth = Mathf.Max(0f, waveToHubDistance - waveRadius);
        if (leadingEdgeDepth <= botToHubDistance + shelterSafetyMargin)
            return true;

        if (safeWaveSpeed <= botSpeed)
            return false;

        float separation = leadingEdgeDepth - botToHubDistance;
        float catchTime = separation / Mathf.Max(0.01f, safeWaveSpeed - botSpeed);
        float botArrivalTime = botToHubDistance / botSpeed;
        return catchTime + shelterSafetyMargin < botArrivalTime;
    }

    private bool WouldTrailingWaveCatchBeforeDestination(float originDepth, float waveLeadingDepth, float travelDistance, float moveSpeed, float waveSpeed)
    {
        float botSpeed = Mathf.Max(0.01f, moveSpeed);
        float safeWaveSpeed = Mathf.Max(0.01f, waveSpeed);
        if (safeWaveSpeed <= botSpeed)
            return false;

        float separation = Mathf.Max(0f, waveLeadingDepth - originDepth);
        float catchTime = separation / Mathf.Max(0.01f, safeWaveSpeed - botSpeed);
        float botArrivalTime = travelDistance / botSpeed;
        return catchTime + shelterSafetyMargin < botArrivalTime;
    }

    private bool WouldWaveCatchBeforeDistance(float waveDistance, float waveSpeed, float travelDistance, float moveSpeed)
    {
        float effectiveWaveSpeed = Mathf.Max(0.01f, waveSpeed);
        float effectiveMoveSpeed = Mathf.Max(0.01f, moveSpeed);
        float travelTime = travelDistance / effectiveMoveSpeed;
        float waveArrivalTime = waveDistance / effectiveWaveSpeed;
        return waveArrivalTime <= (travelTime + reactionSeconds + shelterSafetyMargin);
    }

}
