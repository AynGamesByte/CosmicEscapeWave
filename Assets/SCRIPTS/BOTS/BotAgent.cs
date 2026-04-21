using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed partial class BotAgent : MonoBehaviour
{
    private struct WaveSnapshot
    {
        public Vector2 flatPosition;
        public float speed;
        public float horizontalThickness;
    }

    private struct CachedNavigationPoint
    {
        public Vector3 position;
        public BoxCollider zone;
        public float hubDepth;
    }

    private static readonly System.Collections.Generic.List<WaveSnapshot> SharedWaveSnapshots = new(32);
    private static int _sharedWaveSnapshotFrame = -1;

    private enum BotState
    {
        HubRoam = 0,
        GameplayRoam = 1,
        FleeShelter = 2,
        ShelterWait = 3,
        ReturnHub = 4
    }

    [Header("Refs")]
    [SerializeField] private CharacterController controller;
    [SerializeField] private Animator animator;
    [SerializeField] private BrainrotCarrier brainrotCarrier;
    [SerializeField] private Transform brainrotCarryAnchor;

    [Header("Navigation Points")]
    [SerializeField] private Transform homePoint;
    [SerializeField] private Transform[] hubPoints;
    [SerializeField] private Transform[] gameplayPoints;
    [SerializeField] private Transform[] shelterPoints;
    [SerializeField] private BoxCollider[] hubZones;
    [SerializeField] private BoxCollider[] gameplayZones;
    [SerializeField] private BoxCollider[] shelterZones;

    [Header("Zone Sampling")]
    [SerializeField] private float zoneEdgePadding = 0.5f;
    [SerializeField] private int zoneSampleAttempts = 8;
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float groundRaycastUp = 4f;
    [SerializeField] private float groundRaycastDown = 12f;
    [Range(0f, 1f)]
    [SerializeField] private float zoneSampleCenterBias = 0.65f;
    [SerializeField] private int cachedZoneWanderPointCount = 4;

    [Header("Movement")]
    [SerializeField] private float hubSpeed = 6.5f;
    [SerializeField] private float gameplaySpeed = 8f;
    [SerializeField] private float fleeSpeed = 10f;
    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float gravity = -32f;
    [SerializeField] private float groundedStick = -2f;
    [SerializeField] private float arriveDistance = 1.1f;

    [Header("Spawn Speed Randomization")]
    [SerializeField] private bool randomizeMoveSpeedOnSpawn = true;
    [SerializeField] private float spawnMoveSpeedMin = 24f;
    [SerializeField] private float spawnMoveSpeedMax = 274f;
    [SerializeField] private Vector3 fallbackCarryAnchorLocalPosition = new Vector3(0f, 1.2f, 0.45f);

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float minTargetHeightToJump = 0.35f;
    [SerializeField] private float jumpProbeDistance = 1.2f;
    [SerializeField] private float jumpProbeHeight = 0.7f;
    [SerializeField] private float jumpCooldown = 0.45f;
    [SerializeField] private LayerMask jumpObstacleMask = ~0;

    [Header("Timing")]
    [SerializeField] private Vector2 pauseAtPointRange = new Vector2(0.2f, 1.2f);
    [SerializeField] private Vector2 hubRoamDurationBeforeRaid = new Vector2(8f, 18f);
    [SerializeField] private Vector2 gameplayRoamDuration = new Vector2(10f, 24f);
    [SerializeField] private Vector2 hubExitRetryDelayRange = new Vector2(0.45f, 1.1f);
    [SerializeField] private float decisionTickInterval = 0.08f;
    [SerializeField] private bool randomizeDecisionTickOffset = true;

    [Header("Startup Context")]
    [SerializeField] private bool chooseInitialStateFromSpawnAndPlayer = true;
    [SerializeField] private bool forceSpawnZoneRarityOnInitialGameplay = true;

    [Header("Gameplay Hunt")]
    [SerializeField] private bool huntBrainrotsInGameplay = true;
    [SerializeField] private bool debugForceCommonTargets = false;
    [SerializeField] private float brainrotSearchInterval = 0.35f;
    [SerializeField] private float brainrotPickupDistance = 1.35f;
    [SerializeField] private bool destroyPickedBrainrot = true;

    [Header("Risk Evaluation")]
    [SerializeField] private float riskCheckInterval = 0.35f;
    [SerializeField] private float reactionSeconds = 0.35f;
    [SerializeField] private float shelterSafetyMargin = 0.45f;
    [SerializeField] private float noShelterDangerDistance = 26f;
    [SerializeField] private float shelterClearDistance = 35f;
    [SerializeField] private float minShelterStay = 1.5f;
    [SerializeField] private float riskDistanceBoostForFastWaves = 0.8f;
    [SerializeField] private float riskEvaluationMaxFleeSpeed = 10f;
    [SerializeField] private Vector2 misjudgeDelayRange = new Vector2(1.2f, 2.2f);
    [Range(0f, 1f)]
    [SerializeField] private float misjudgeChance = 0.2f;
    [SerializeField] private float shelterHopMinProgress = 1.25f;

    [Header("Recovery")]
    [SerializeField] private float stuckTimeout = 0.9f;
    [SerializeField] private float stuckMinProgressDistance = 0.2f;
    [SerializeField] private float recentShelterReturnWindow = 1.5f;

    [Header("Hub Preference")]
    [Range(0f, 1f)]
    [SerializeField] private float preferHomePointChance = 0.55f;

    [Header("Animator")]
    [SerializeField] private string speedParam = "Speed";
    [SerializeField] private float animSpeedDamp = 10f;

    private BotState _state;
    private BotState _resumeStateAfterShelter;
    private Vector3 _targetPosition;
    private Vector3 _velocity;
    private bool _hasTarget;
    private float _stateUntil;
    private float _pauseUntil;
    private float _nextRiskCheck;
    private float _nextJumpTime;
    private float _shelterEnterTime;
    private float _nextBrainrotSearchTime;
    private float _nextDecisionTickTime;
    private float _animSpeed;
    private float _arriveDistanceSqr;
    private float _brainrotPickupDistanceSqr;
    private float _lastTargetDistanceSqr;
    private float _lastProgressTime;
    private int _lastHubIndex = -1;
    private int _lastGameplayIndex = -1;
    private int _lastHubZoneIndex = -1;
    private int _lastGameplayZoneIndex = -1;
    private BoxCollider _selectedGameplayZone;
    private BoxCollider _lastShelterZone;
    private BrainrotSpawnVolume _selectedSpawnVolume;
    private BrainrotRarity _selectedRarity = BrainrotRarity.Common;
    private VolumeSpawnedObject _targetBrainrot;
    private Vector3 _lastShelterPosition;
    private float _recentShelterExitUntil;
    private BrainrotSpawnVolume[] _gameplayZoneOwners = System.Array.Empty<BrainrotSpawnVolume>();
    private readonly System.Collections.Generic.Dictionary<int, Vector3> _cachedZoneStandPoints = new(16);
    private readonly System.Collections.Generic.Dictionary<int, Vector3[]> _cachedZoneWanderPoints = new(16);
    private CachedNavigationPoint[] _cachedHubDestinations = System.Array.Empty<CachedNavigationPoint>();
    private CachedNavigationPoint[] _cachedShelterDestinations = System.Array.Empty<CachedNavigationPoint>();
    private Vector3 _cachedHubReferencePosition;
    private bool _hasCachedHubReferencePosition;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedCaches()
    {
        SharedWaveSnapshots.Clear();
        _sharedWaveSnapshotFrame = -1;
    }

    private void Awake()
    {
        if (controller == null)
            controller = GetComponent<CharacterController>();

        EnsureBrainrotCarrier();
        CacheGameplayZoneOwners();
    }

    private void OnEnable()
    {
        _cachedZoneStandPoints.Clear();
        _cachedZoneWanderPoints.Clear();
        RefreshDerivedThresholds();
        CacheGameplayZoneOwners();
        RefreshNavigationCaches();
        ApplySpawnMoveSpeed();
        InitializeRuntimeState();
    }

    private void OnValidate()
    {
        spawnMoveSpeedMin = Mathf.Max(0f, spawnMoveSpeedMin);
        spawnMoveSpeedMax = Mathf.Max(spawnMoveSpeedMin, spawnMoveSpeedMax);
        zoneSampleAttempts = Mathf.Max(1, zoneSampleAttempts);
        decisionTickInterval = Mathf.Max(0.02f, decisionTickInterval);
        hubExitRetryDelayRange.x = Mathf.Max(0.05f, hubExitRetryDelayRange.x);
        hubExitRetryDelayRange.y = Mathf.Max(hubExitRetryDelayRange.x, hubExitRetryDelayRange.y);
        brainrotSearchInterval = Mathf.Max(0.05f, brainrotSearchInterval);
        brainrotPickupDistance = Mathf.Max(0.1f, brainrotPickupDistance);
        riskCheckInterval = Mathf.Max(0.05f, riskCheckInterval);
        riskEvaluationMaxFleeSpeed = Mathf.Max(0.1f, riskEvaluationMaxFleeSpeed);
        cachedZoneWanderPointCount = Mathf.Max(1, cachedZoneWanderPointCount);
        shelterHopMinProgress = Mathf.Max(0.1f, shelterHopMinProgress);
        stuckTimeout = Mathf.Max(0.1f, stuckTimeout);
        stuckMinProgressDistance = Mathf.Max(0.01f, stuckMinProgressDistance);
        recentShelterReturnWindow = Mathf.Max(0f, recentShelterReturnWindow);
        _cachedZoneStandPoints.Clear();
        _cachedZoneWanderPoints.Clear();
        RefreshDerivedThresholds();
        CacheGameplayZoneOwners();
        RefreshNavigationCaches();
    }

    private void Update()
    {
        if (controller == null || !controller.enabled)
            return;

        TickGrounding();
        TickDecision();
        TickMovement();
        TickAnimator();
    }

    private void InitializeRuntimeState()
    {
        _resumeStateAfterShelter = BotState.GameplayRoam;
        _pauseUntil = 0f;
        _nextJumpTime = 0f;
        _shelterEnterTime = 0f;
        ResetDecisionTickTimer();
        _velocity = Vector3.zero;
        _animSpeed = 0f;
        _lastTargetDistanceSqr = float.MaxValue;
        _lastProgressTime = Time.time;
        _recentShelterExitUntil = 0f;
        _lastShelterZone = null;
        _lastShelterPosition = transform.position;
        ClearTarget();
        ClearRaidSelection();
        ScheduleNextRiskCheck(0.1f);

        if (chooseInitialStateFromSpawnAndPlayer &&
            TryResolveInitialGameplayStart(out BoxCollider preferredGameplayZone, out bool forceZoneRarity) &&
            TryEnterGameplayRoam(preferredGameplayZone, forceZoneRarity, refreshTimer: true))
        {
            return;
        }

        if (brainrotCarrier != null && brainrotCarrier.HasBrainrot)
        {
            EnterReturnHub();
            return;
        }

        EnterHubRoam(depositCargo: false);
    }

    private void TickDecision()
    {
        if (Time.time < _nextDecisionTickTime)
            return;

        _nextDecisionTickTime = Time.time + GetDecisionTickInterval();
        TickState();
    }

    private void ResetDecisionTickTimer()
    {
        float now = Time.time;
        float interval = GetDecisionTickInterval();
        _nextDecisionTickTime = randomizeDecisionTickOffset
            ? now + Random.Range(0f, interval)
            : now;
    }

    private float GetDecisionTickInterval()
    {
        return Mathf.Max(0.02f, decisionTickInterval);
    }

    private void TickState()
    {
        switch (_state)
        {
            case BotState.HubRoam:
                UpdateHubRoam();
                break;

            case BotState.GameplayRoam:
                UpdateGameplayRoam();
                break;

            case BotState.FleeShelter:
                UpdateFleeShelter();
                break;

            case BotState.ShelterWait:
                UpdateShelterWait();
                break;

            case BotState.ReturnHub:
                UpdateReturnHub();
                break;
        }
    }

    private void EnterHubRoam(bool depositCargo)
    {
        _state = BotState.HubRoam;
        _stateUntil = Time.time + Random.Range(hubRoamDurationBeforeRaid.x, hubRoamDurationBeforeRaid.y);
        _pauseUntil = 0f;
        _resumeStateAfterShelter = BotState.GameplayRoam;
        ClearRaidSelection();
        brainrotCarrier?.SetInHub(true);

        if (depositCargo)
            brainrotCarrier?.Clear();

        PickHubRoamTargetOrClear();
    }

    private void UpdateHubRoam()
    {
        if (brainrotCarrier != null && brainrotCarrier.HasBrainrot)
        {
            EnterHubRoam(depositCargo: true);
            return;
        }

        if (Time.time >= _stateUntil)
        {
            if (!TryEnterGameplayRoam(preferredZone: null, forceZoneRarity: false, refreshTimer: true, requireSafeExitFromHub: true))
                _stateUntil = Time.time + Random.Range(hubExitRetryDelayRange.x, hubExitRetryDelayRange.y);
            return;
        }

        TickPatrol(PickHubRoamTargetOrClear);
    }

    private bool TryEnterGameplayRoam(BoxCollider preferredZone, bool forceZoneRarity, bool refreshTimer, bool requireSafeExitFromHub = false)
    {
        if (!TrySelectGameplayZone(preferredZone, out BoxCollider selectedZone, out BrainrotSpawnVolume selectedVolume))
            return false;

        Vector3 gameplayEntryPosition = default;
        if (requireSafeExitFromHub)
        {
            if (!TryGetGameplayEntryPosition(selectedZone, selectedVolume, out gameplayEntryPosition))
                return false;

            if (IsDangerStillHigh() || IsTravelUnsafeToPosition(gameplayEntryPosition, gameplaySpeed))
                return false;
        }

        _state = BotState.GameplayRoam;
        _resumeStateAfterShelter = BotState.GameplayRoam;
        _pauseUntil = 0f;
        brainrotCarrier?.SetInHub(false);
        if (refreshTimer)
            _stateUntil = Time.time + Random.Range(gameplayRoamDuration.x, gameplayRoamDuration.y);

        ApplyGameplaySelection(selectedZone, selectedVolume, forceZoneRarity);
        ScheduleNextRiskCheck(0.05f);
        if (requireSafeExitFromHub)
            SetTarget(gameplayEntryPosition);
        else
            SetGameplayTargetOrClear();
        return true;
    }

    private void UpdateGameplayRoam()
    {
        if (brainrotCarrier != null && brainrotCarrier.HasBrainrot)
        {
            EnterReturnHub();
            return;
        }

        if (Time.time >= _stateUntil)
        {
            EnterReturnHub();
            return;
        }

        if (_selectedGameplayZone == null || _selectedSpawnVolume == null)
        {
            if (!TryEnterGameplayRoam(preferredZone: null, forceZoneRarity: false, refreshTimer: true))
                EnterReturnHub();
            return;
        }

        if (!IsInsideSelectedGameplayZone())
        {
            UpdateGameplayApproach();
            return;
        }

        if (TryEnterSafetyFromGameplay())
            return;

        if (TryHandleGameplayTarget())
            return;

        TickPatrol(SetGameplayTargetOrClear);
    }

    private bool TryHandleGameplayTarget()
    {
        if (!huntBrainrotsInGameplay)
            return false;

        if (!IsCurrentBrainrotTargetValid())
        {
            if (Time.time < _nextBrainrotSearchTime)
                return false;

            _nextBrainrotSearchTime = Time.time + brainrotSearchInterval;
            if (!TryAcquireNearestBrainrotTarget())
                return false;
        }

        Vector3 targetPosition = _targetBrainrot.transform.position;
        bool directUnsafe = IsTravelUnsafeToPosition(targetPosition, gameplaySpeed);

        if (directUnsafe)
        {
            if (TryGetRecentShelterReturnTarget(out Vector3 routedShelterPosition))
            {
                EnterFleeShelter(routedShelterPosition, BotState.GameplayRoam);
                return true;
            }

            if (TryFindNextShelterTowardsTarget(targetPosition, out routedShelterPosition))
            {
                EnterFleeShelter(routedShelterPosition, BotState.GameplayRoam);
                return true;
            }

            if (TryFindNearestSafeShelter(out Vector3 fallbackShelterPosition, out _))
            {
                EnterFleeShelter(fallbackShelterPosition, BotState.GameplayRoam);
                return true;
            }

            if (TryFindContainingZone(shelterZones, transform.position, out _, out _))
            {
                WanderInsideCurrentShelterIfAny();
                return true;
            }

            ClearTarget();
            return true;
        }

        SetTarget(targetPosition);
        if (HorizontalDistanceSqr(transform.position, targetPosition) > _brainrotPickupDistanceSqr)
            return true;

        if (TryCollectBrainrotTarget())
        {
            EnterReturnHub();
            return true;
        }

        return true;
    }

    private bool IsInsideSelectedGameplayZone()
    {
        return _selectedGameplayZone != null &&
               IsPointInsideZone(_selectedGameplayZone, transform.position);
    }

    private void UpdateGameplayApproach()
    {
        if (!TryGetSelectedGameplayZonePosition(out Vector3 zonePosition))
        {
            EnterReturnHub();
            return;
        }

        bool inShelter = TryFindContainingZone(shelterZones, transform.position, out _, out _);

        if (TryFindNextShelterTowardsTarget(zonePosition, out Vector3 nextShelterPosition))
        {
            if (HasWaveBetweenPoints(transform.position, nextShelterPosition))
            {
                if (inShelter)
                {
                    WanderInsideCurrentShelterIfAny();
                    return;
                }

                if (TryGetRecentShelterReturnTarget(out Vector3 recentShelterPosition))
                {
                    EnterFleeShelter(recentShelterPosition, BotState.GameplayRoam);
                    return;
                }

                if (TryFindNearestSafeShelter(out Vector3 fallbackShelterPosition, out _))
                {
                    EnterFleeShelter(fallbackShelterPosition, BotState.GameplayRoam);
                    return;
                }

                ClearTarget();
                return;
            }

            SetTarget(nextShelterPosition);
            return;
        }

        if (HasWaveBetweenPoints(transform.position, zonePosition))
        {
            if (inShelter)
            {
                WanderInsideCurrentShelterIfAny();
                return;
            }

            if (TryGetRecentShelterReturnTarget(out Vector3 recentShelterPosition))
            {
                EnterFleeShelter(recentShelterPosition, BotState.GameplayRoam);
                return;
            }

            if (TryFindNearestSafeShelter(out Vector3 fallbackShelterPosition, out _))
            {
                EnterFleeShelter(fallbackShelterPosition, BotState.GameplayRoam);
                return;
            }

            ClearTarget();
            return;
        }

        SetTarget(zonePosition);
    }

    private void EnterReturnHub()
    {
        _state = BotState.ReturnHub;
        _resumeStateAfterShelter = BotState.ReturnHub;
        _pauseUntil = 0f;
        brainrotCarrier?.SetInHub(false);
        ClearRaidSelection();
        ScheduleNextRiskCheck(0.05f);
        TrySetNearestHubTarget();
    }

    private void UpdateReturnHub()
    {
        if (brainrotCarrier == null || !brainrotCarrier.HasBrainrot)
        {
            EnterHubRoam(depositCargo: false);
            return;
        }

        if (TryEnterShelterFromReturn())
            return;

        if (!_hasTarget)
            TrySetNearestHubTarget();

        if (!_hasTarget)
        {
            EnterHubRoam(depositCargo: true);
            return;
        }

        if (!IsArrivedTo(_targetPosition))
            return;

        EnterHubRoam(depositCargo: true);
        _pauseUntil = Time.time + Random.Range(pauseAtPointRange.x, pauseAtPointRange.y);
    }

    private bool TryEnterSafetyFromGameplay()
    {
        if (!ShouldEvaluateRisk())
            return false;

        ScheduleNextRiskCheck();

        bool immediateDanger = IsDangerStillHigh();
        bool hasObjective = TryGetActiveGameplayObjective(out Vector3 objectivePosition);
        bool objectiveUnsafe = hasObjective && IsTravelUnsafeToPosition(objectivePosition, gameplaySpeed);
        if (!immediateDanger && !objectiveUnsafe)
            return false;

        if (TryGetRecentShelterReturnTarget(out Vector3 recentShelterPosition))
        {
            EnterFleeShelter(recentShelterPosition, BotState.GameplayRoam);
            return true;
        }

        if (hasObjective &&
            TryFindNextShelterTowardsTarget(objectivePosition, out Vector3 routedShelterPosition))
        {
            EnterFleeShelter(routedShelterPosition, BotState.GameplayRoam);
            return true;
        }

        bool hasShelter = TryFindNearestSafeShelter(out Vector3 shelterPosition, out float shelterDistance);
        bool shelterUnsafe = !hasShelter;

        bool hasHub = TryFindNearestHubDestination(out Vector3 hubPosition, out float hubDistance);
        bool hubUnsafe = !hasHub || IsHubTravelUnsafe(hubPosition, gameplaySpeed);

        if (hasShelter && !shelterUnsafe)
        {
            EnterFleeShelter(shelterPosition, BotState.GameplayRoam);
            return true;
        }

        if (hasHub && !hubUnsafe)
        {
            EnterReturnHub();
            return true;
        }

        if (hasShelter && (!hasHub || shelterDistance <= hubDistance))
        {
            EnterFleeShelter(shelterPosition, BotState.GameplayRoam);
            return true;
        }

        if (hasHub)
        {
            EnterReturnHub();
            return true;
        }

        return false;
    }

    private bool TryEnterShelterFromReturn()
    {
        if (!ShouldEvaluateRisk())
            return false;

        ScheduleNextRiskCheck();

        bool hasHub = TryFindNearestHubDestination(out Vector3 hubPosition, out _);
        bool hubUnsafe = !hasHub || IsHubTravelUnsafe(hubPosition, gameplaySpeed);
        if (hasHub && !hubUnsafe)
            return false;

        if (!hasHub && !IsDangerStillHigh())
            return false;

        if (TryGetRecentShelterReturnTarget(out Vector3 recentShelterPosition))
        {
            EnterFleeShelter(recentShelterPosition, BotState.ReturnHub);
            return true;
        }

        if (hasHub &&
            TryFindNextShelterTowardsTarget(hubPosition, out Vector3 routedShelterPosition))
        {
            EnterFleeShelter(routedShelterPosition, BotState.ReturnHub);
            return true;
        }

        bool hasShelter = TryFindNearestSafeShelter(out Vector3 shelterPosition, out float shelterDistance);
        if (!hasShelter)
            return false;

        if (!hasHub)
        {
            EnterFleeShelter(shelterPosition, BotState.ReturnHub);
            return true;
        }

        if (!hubUnsafe)
            return false;

        EnterFleeShelter(shelterPosition, BotState.ReturnHub);
        return true;
    }

    private void EnterFleeShelter(Vector3 shelterPosition, BotState resumeState)
    {
        _state = BotState.FleeShelter;
        _resumeStateAfterShelter = resumeState;
        _pauseUntil = 0f;
        brainrotCarrier?.SetInHub(false);
        ClearHuntTarget();
        _recentShelterExitUntil = 0f;
        SetTarget(shelterPosition);
    }

    private void UpdateFleeShelter()
    {
        if (_resumeStateAfterShelter == BotState.ReturnHub &&
            TryFindNearestHubDestination(out Vector3 returnHubPosition, out _) &&
            !IsHubTravelUnsafe(returnHubPosition, gameplaySpeed))
        {
            EnterReturnHub();
            return;
        }

        if (TryFindContainingZone(shelterZones, transform.position, out _, out _))
        {
            EnterShelterWait();
            return;
        }

        if (_hasTarget && IsTravelUnsafeToPosition(_targetPosition, fleeSpeed))
        {
            if (_resumeStateAfterShelter == BotState.ReturnHub &&
                TryFindNearestHubDestination(out Vector3 immediateHubPosition, out _) &&
                !IsHubTravelUnsafe(immediateHubPosition, gameplaySpeed))
            {
                EnterReturnHub();
                return;
            }

            if (TryGetRecentShelterReturnTarget(out Vector3 recentShelterPosition))
            {
                SetTarget(recentShelterPosition);
                return;
            }

            ClearTarget();
        }

        if (!_hasTarget)
        {
            Vector3 shelterPosition = default;
            bool hasShelterTarget = false;

            if (TryGetRecentShelterReturnTarget(out shelterPosition))
            {
                hasShelterTarget = true;
            }
            else if (_resumeStateAfterShelter == BotState.ReturnHub &&
                TryFindNearestHubDestination(out Vector3 hubPosition, out _) &&
                TryFindNextShelterTowardsTarget(hubPosition, out shelterPosition))
            {
                hasShelterTarget = true;
            }
            else if (TryGetActiveGameplayObjective(out Vector3 gameplayObjective) &&
                     TryFindNextShelterTowardsTarget(gameplayObjective, out shelterPosition))
            {
                hasShelterTarget = true;
            }
            else if (TryFindNearestSafeShelter(out shelterPosition, out _))
            {
                hasShelterTarget = true;
            }

            if (!hasShelterTarget)
            {
                ResumeAfterShelter();
                return;
            }

            SetTarget(shelterPosition);
        }

        if (!IsArrivedTo(_targetPosition))
            return;

        EnterShelterWait();
    }

    private void UpdateShelterWait()
    {
        bool wantsReturnToHub =
            (brainrotCarrier != null && brainrotCarrier.HasBrainrot) ||
            _resumeStateAfterShelter == BotState.ReturnHub;

        if (wantsReturnToHub &&
            TryFindNearestHubDestination(out Vector3 hubPosition, out _) &&
            !IsHubTravelUnsafe(hubPosition, gameplaySpeed))
        {
            ResumeAfterShelter();
            return;
        }

        if (Time.time - _shelterEnterTime < minShelterStay)
            return;

        if (ShouldKeepWaitingInShelter())
        {
            if (_hasTarget)
                ClearTarget();
            return;
        }

        ResumeAfterShelter();
    }

    private void EnterShelterWait()
    {
        _state = BotState.ShelterWait;
        _shelterEnterTime = Time.time;
        _pauseUntil = Time.time + 0.1f;
        CaptureCurrentShelter();
        ClearTarget();
    }

    private void CaptureCurrentShelter()
    {
        if (TryFindContainingZone(shelterZones, transform.position, out BoxCollider shelterZone, out _))
        {
            _lastShelterZone = shelterZone;
            _lastShelterPosition = transform.position;
            _recentShelterExitUntil = 0f;
        }
    }

    private void MarkShelterExit()
    {
        if (_lastShelterZone == null)
            return;

        _recentShelterExitUntil = Time.time + recentShelterReturnWindow;
    }

    private bool TryGetRecentShelterReturnTarget(out Vector3 position)
    {
        position = default;
        if (_lastShelterZone == null)
            return false;

        float extendedReturnDistance = Mathf.Max(noShelterDangerDistance, shelterClearDistance);
        bool allowExtendedReturn =
            HorizontalDistance(transform.position, _lastShelterPosition) <= extendedReturnDistance &&
            (_state == BotState.FleeShelter ||
             _state == BotState.ReturnHub ||
             _state == BotState.GameplayRoam);

        if (Time.time > _recentShelterExitUntil && !allowExtendedReturn)
            return false;

        if (TryFindContainingZone(shelterZones, transform.position, out BoxCollider currentShelterZone, out _) &&
            currentShelterZone == _lastShelterZone)
        {
            position = transform.position;
            return true;
        }

        position = _lastShelterPosition;
        if (!IsPointInsideZone(_lastShelterZone, position) &&
            !TryGetShelterStandPoint(_lastShelterZone, transform.position, out position))
            return false;

        float returnDistance = HorizontalDistance(transform.position, position);
        if (returnDistance <= arriveDistance)
            return true;

        return !IsTravelUnsafeToPosition(position, fleeSpeed);
    }

    private void ResumeAfterShelter()
    {
        MarkShelterExit();

        if (brainrotCarrier != null && brainrotCarrier.HasBrainrot)
        {
            EnterReturnHub();
            return;
        }

        if (_resumeStateAfterShelter == BotState.ReturnHub)
        {
            EnterReturnHub();
            return;
        }

        if (_selectedGameplayZone != null && Time.time < _stateUntil &&
            TryEnterGameplayRoam(_selectedGameplayZone, forceZoneRarity: true, refreshTimer: false))
        {
            return;
        }

        EnterHubRoam(depositCargo: false);
    }

}
