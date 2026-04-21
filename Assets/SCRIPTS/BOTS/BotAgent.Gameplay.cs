using UnityEngine;

public sealed partial class BotAgent : MonoBehaviour
{
    private bool TrySelectGameplayZone(BoxCollider preferredZone, out BoxCollider selectedZone, out BrainrotSpawnVolume selectedVolume)
    {
        selectedZone = null;
        selectedVolume = null;

        if (preferredZone != null)
        {
            int preferredIndex = IndexOfZone(gameplayZones, preferredZone);
            if (preferredIndex >= 0)
            {
                BrainrotSpawnVolume preferredVolume = GetGameplayZoneOwner(preferredIndex);
                if (preferredVolume != null)
                {
                    selectedZone = preferredZone;
                    selectedVolume = preferredVolume;
                    return true;
                }
            }
        }

        if (gameplayZones == null || gameplayZones.Length == 0)
            return false;

        int attempts = Mathf.Max(8, gameplayZones.Length * 2);
        while (attempts-- > 0)
        {
            int index = Random.Range(0, gameplayZones.Length);
            if (gameplayZones.Length > 1 && index == _lastGameplayZoneIndex)
                continue;

            BoxCollider zone = gameplayZones[index];
            BrainrotSpawnVolume volume = GetGameplayZoneOwner(index);
            if (zone == null || volume == null)
                continue;

            _lastGameplayZoneIndex = index;
            selectedZone = zone;
            selectedVolume = volume;
            return true;
        }

        for (int i = 0; i < gameplayZones.Length; i++)
        {
            BoxCollider zone = gameplayZones[i];
            BrainrotSpawnVolume volume = GetGameplayZoneOwner(i);
            if (zone == null || volume == null)
                continue;

            _lastGameplayZoneIndex = i;
            selectedZone = zone;
            selectedVolume = volume;
            return true;
        }

        return false;
    }

    private void ApplyGameplaySelection(BoxCollider selectedZone, BrainrotSpawnVolume selectedVolume, bool forceZoneRarity)
    {
        _selectedGameplayZone = selectedZone;
        _selectedSpawnVolume = selectedVolume;
        _selectedRarity = forceZoneRarity
            ? selectedVolume.spawnRarity
            : (debugForceCommonTargets ? BrainrotRarity.Common : selectedVolume.spawnRarity);

        ClearHuntTarget();

        if (selectedVolume.database != null)
            brainrotCarrier?.SetDatabase(selectedVolume.database);

        int zoneIndex = IndexOfZone(gameplayZones, selectedZone);
        if (zoneIndex >= 0)
            _lastGameplayZoneIndex = zoneIndex;
    }

    private void ClearRaidSelection()
    {
        _selectedGameplayZone = null;
        _selectedSpawnVolume = null;
        _selectedRarity = BrainrotRarity.Common;
        ClearHuntTarget();
    }

    private void ClearHuntTarget()
    {
        _targetBrainrot = null;
        _nextBrainrotSearchTime = 0f;
    }

    private bool TryAcquireNearestBrainrotTarget()
    {
        _targetBrainrot = null;
        if (!huntBrainrotsInGameplay)
            return false;

        bool restrictToSelectedVolume = !debugForceCommonTargets && _selectedSpawnVolume != null;
        var candidates = restrictToSelectedVolume
            ? _selectedSpawnVolume.SpawnedObjects
            : VolumeSpawnedObject.ActiveObjects;

        Vector3 origin = transform.position;
        origin.y = 0f;

        float bestSqrDistance = float.MaxValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            VolumeSpawnedObject candidate = candidates[i];
            if (candidate == null)
                continue;

            if (!restrictToSelectedVolume)
            {
                BrainrotSpawnVolume owner = candidate.Owner;
                if (!TryResolveCandidateRarity(candidate, owner, out BrainrotRarity rarity))
                    continue;
                if (rarity != _selectedRarity)
                    continue;
            }

            Vector3 candidatePosition = candidate.transform.position;
            candidatePosition.y = 0f;
            float sqrDistance = (candidatePosition - origin).sqrMagnitude;
            if (sqrDistance >= bestSqrDistance)
                continue;

            bestSqrDistance = sqrDistance;
            _targetBrainrot = candidate;
        }

        return _targetBrainrot != null;
    }

    private bool IsCurrentBrainrotTargetValid()
    {
        if (_targetBrainrot == null)
            return false;

        if (!huntBrainrotsInGameplay)
            return false;

        BrainrotSpawnVolume owner = _targetBrainrot.Owner;
        if (!debugForceCommonTargets && _selectedSpawnVolume != null && owner != _selectedSpawnVolume)
            return false;

        return TryResolveCandidateRarity(_targetBrainrot, owner, out BrainrotRarity rarity) && rarity == _selectedRarity;
    }

    private bool TryCollectBrainrotTarget()
    {
        if (_targetBrainrot == null)
            return false;

        VolumeSpawnedObject targetObject = _targetBrainrot;
        GameObject targetGo = targetObject.gameObject;
        BrainrotSpawnTag tag = targetGo != null ? targetGo.GetComponent<BrainrotSpawnTag>() : null;
        BrainrotSpawnVolume targetVolume = targetObject != null ? targetObject.Owner : null;
        _targetBrainrot = null;

        if (targetGo == null || tag == null)
            return false;

        EnsureBrainrotCarrier();
        if (targetVolume != null && targetVolume.database != null)
            brainrotCarrier?.SetDatabase(targetVolume.database);
        else if (_selectedSpawnVolume != null && _selectedSpawnVolume.database != null)
            brainrotCarrier?.SetDatabase(_selectedSpawnVolume.database);

        if (brainrotCarrier == null)
            return false;

        BrainrotInstance instance = new BrainrotInstance(tag.DefinitionId, tag.ModId);
        if (!brainrotCarrier.TryPickUp(instance))
            return false;

        if (destroyPickedBrainrot)
            Destroy(targetGo);

        return true;
    }

    private bool TryResolveCandidateRarity(VolumeSpawnedObject candidate, BrainrotSpawnVolume owner, out BrainrotRarity rarity)
    {
        rarity = BrainrotRarity.Common;
        if (candidate == null)
            return false;

        if (owner != null)
        {
            rarity = owner.spawnRarity;
            return true;
        }

        BrainrotSpawnTag tag = candidate.GetComponent<BrainrotSpawnTag>();
        if (tag == null)
            return false;

        BrainrotDatabase db = _selectedSpawnVolume != null ? _selectedSpawnVolume.database : null;
        if (db == null)
            return false;

        BrainrotDefinition definition = db.GetBrainrot(tag.DefinitionId);
        if (definition == null)
            return false;

        rarity = definition.rarity;
        return true;
    }

    private bool TryResolveInitialGameplayStart(out BoxCollider preferredGameplayZone, out bool forceZoneRarity)
    {
        preferredGameplayZone = null;
        forceZoneRarity = false;

        bool botInGameplay = TryFindContainingZone(gameplayZones, transform.position, out BoxCollider botGameplayZone, out int botGameplayZoneIndex);
        bool botInHub = TryFindContainingZone(hubZones, transform.position, out _, out _);

        if (botInGameplay)
        {
            preferredGameplayZone = botGameplayZone;
            forceZoneRarity = forceSpawnZoneRarityOnInitialGameplay;
            _lastGameplayZoneIndex = botGameplayZoneIndex;
            return true;
        }

        if (botInHub)
            return false;

        Transform playerTransform = FindPlayerTransform();
        if (playerTransform == null)
            return false;

        if (TryFindContainingZone(gameplayZones, playerTransform.position, out BoxCollider playerGameplayZone, out int playerGameplayZoneIndex))
        {
            preferredGameplayZone = playerGameplayZone;
            forceZoneRarity = false;
            _lastGameplayZoneIndex = playerGameplayZoneIndex;
            return true;
        }

        return false;
    }

}
