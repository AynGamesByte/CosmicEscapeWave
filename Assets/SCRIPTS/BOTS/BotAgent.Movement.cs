using UnityEngine;

public sealed partial class BotAgent : MonoBehaviour
{
    private void TickGrounding()
    {
        if (controller.isGrounded && _velocity.y < 0f)
            _velocity.y = groundedStick;

        _velocity.y += gravity * Time.deltaTime;
    }

    private void TickMovement()
    {
        float speed = GetCurrentSpeed();
        Vector3 horizontal = Vector3.zero;
        float preDistanceSqr = float.MaxValue;

        bool paused = Time.time < _pauseUntil;
        if (!paused && _hasTarget)
        {
            Vector3 toTarget = _targetPosition - transform.position;
            toTarget.y = 0f;
            preDistanceSqr = toTarget.sqrMagnitude;
            if (preDistanceSqr > _arriveDistanceSqr && preDistanceSqr > 0.0001f)
                horizontal = toTarget * (1f / Mathf.Sqrt(preDistanceSqr));
        }

        if (horizontal.sqrMagnitude > 0.0001f)
        {
            Quaternion desiredRotation = Quaternion.LookRotation(horizontal, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotationSpeed * Time.deltaTime);
        }

        TryJump(horizontal);

        Vector3 move = (horizontal * speed) + Vector3.up * _velocity.y;
        controller.Move(move * Time.deltaTime);
        TickTargetProgress(paused, preDistanceSqr);

        float targetAnim = horizontal.sqrMagnitude > 0.001f ? Mathf.Clamp01(speed / Mathf.Max(0.01f, fleeSpeed)) : 0f;
        _animSpeed = Mathf.Lerp(_animSpeed, targetAnim, animSpeedDamp * Time.deltaTime);
    }

    private void TickTargetProgress(bool paused, float preDistanceSqr)
    {
        if (!_hasTarget || paused)
        {
            _lastProgressTime = Time.time;
            _lastTargetDistanceSqr = float.MaxValue;
            return;
        }

        Vector3 toTarget = _targetPosition - transform.position;
        toTarget.y = 0f;
        float postDistanceSqr = toTarget.sqrMagnitude;
        float minProgress = Mathf.Max(0.01f, stuckMinProgressDistance);
        float minProgressSqr = minProgress * minProgress;

        if (preDistanceSqr == float.MaxValue ||
            postDistanceSqr + minProgressSqr < _lastTargetDistanceSqr ||
            preDistanceSqr - postDistanceSqr > minProgressSqr)
        {
            _lastProgressTime = Time.time;
            _lastTargetDistanceSqr = postDistanceSqr;
            return;
        }

        if (Time.time - _lastProgressTime >= stuckTimeout)
            HandleStuckTarget();
    }

    private void HandleStuckTarget()
    {
        _lastProgressTime = Time.time;
        _lastTargetDistanceSqr = float.MaxValue;

        if (TryFindContainingZone(shelterZones, transform.position, out BoxCollider shelterZone, out _))
        {
            if (_state == BotState.FleeShelter)
            {
                EnterShelterWait();
                return;
            }

            if (_hasTarget && !IsPointInsideZone(shelterZone, _targetPosition))
            {
                ForceJump();
                ScheduleNextRiskCheck(0f);
                _pauseUntil = 0f;
                return;
            }

            if (_state == BotState.ShelterWait)
            {
                ClearTarget();
                _pauseUntil = Mathf.Max(_pauseUntil, Time.time + 0.1f);
                return;
            }
        }

        ClearTarget();
        ScheduleNextRiskCheck(0f);
        _pauseUntil = Time.time + 0.1f;
    }

    private void TickAnimator()
    {
        if (animator == null || string.IsNullOrEmpty(speedParam))
            return;

        animator.SetFloat(speedParam, _animSpeed);
    }

    private float GetCurrentSpeed()
    {
        return _state switch
        {
            BotState.HubRoam => hubSpeed,
            BotState.GameplayRoam => gameplaySpeed,
            BotState.FleeShelter => fleeSpeed,
            BotState.ShelterWait => 0f,
            BotState.ReturnHub => gameplaySpeed,
            _ => hubSpeed
        };
    }

    private void TryJump(Vector3 horizontalDirection)
    {
        if (!controller.isGrounded)
            return;

        if (Time.time < _nextJumpTime)
            return;

        if (!_hasTarget)
            return;

        if (horizontalDirection.sqrMagnitude < 0.0001f)
            return;

        float feetY = controller != null ? controller.bounds.min.y : transform.position.y;
        float targetDeltaY = _targetPosition.y - feetY;
        bool tryingToExitShelter = IsTryingToExitCurrentShelter();
        if (targetDeltaY < minTargetHeightToJump && !tryingToExitShelter)
            return;

        Vector3 probeOrigin = new Vector3(transform.position.x, feetY + jumpProbeHeight, transform.position.z);
        bool obstacleAhead = Physics.Raycast(
            probeOrigin,
            horizontalDirection,
            jumpProbeDistance,
            jumpObstacleMask,
            QueryTriggerInteraction.Ignore);

        if (!obstacleAhead && !tryingToExitShelter)
            return;

        ForceJump();
    }

    private bool IsTryingToExitCurrentShelter()
    {
        return _hasTarget &&
               TryFindContainingZone(shelterZones, transform.position, out BoxCollider shelterZone, out _) &&
               !IsPointInsideZone(shelterZone, _targetPosition);
    }

    private void ForceJump()
    {
        if (Time.time < _nextJumpTime)
            return;

        _velocity.y = Mathf.Sqrt(Mathf.Max(0.01f, jumpHeight) * -2f * gravity);
        _nextJumpTime = Time.time + jumpCooldown;
    }

}
