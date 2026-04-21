using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class PlayerLiftTube : MonoBehaviour
{
    [Header("Path")]
    [SerializeField] private Transform liftTarget;
    [SerializeField] private Transform exitPoint;

    [Header("Move")]
    [SerializeField] private float pullUpSpeed = 10f;
    [SerializeField] private float launchDuration = 0.35f;
    [SerializeField] private float launchArcHeight = 1.5f;
    [SerializeField] private float arrivalDistance = 0.05f;
    [SerializeField] private bool faceMovementDirection = true;
    [SerializeField] private float retriggerCooldown = 0.2f;

    private bool _busy;
    private float _nextUseTime;

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;
    }

    private void OnValidate()
    {
        pullUpSpeed = Mathf.Max(0.01f, pullUpSpeed);
        launchDuration = Mathf.Max(0.01f, launchDuration);
        launchArcHeight = Mathf.Max(0f, launchArcHeight);
        arrivalDistance = Mathf.Max(0.01f, arrivalDistance);
        retriggerCooldown = Mathf.Max(0f, retriggerCooldown);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_busy || Time.time < _nextUseTime)
            return;

        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsForcedMovementActive)
            return;

        if (liftTarget == null || exitPoint == null)
            return;

        StartCoroutine(RunLift(player));
    }

    private IEnumerator RunLift(PlayerController player)
    {
        _busy = true;
        _nextUseTime = Time.time + retriggerCooldown;

        player.BeginForcedMovement();

        yield return MovePlayerTowards(player, liftTarget.position, pullUpSpeed);
        yield return LaunchPlayerToExit(player, exitPoint.position);

        player.EndForcedMovement();

        _busy = false;
        _nextUseTime = Time.time + retriggerCooldown;
    }

    private IEnumerator MovePlayerTowards(PlayerController player, Vector3 targetPosition, float speed)
    {
        float arrivalDistanceSqr = arrivalDistance * arrivalDistance;

        while (player != null)
        {
            Vector3 currentPosition = player.transform.position;
            Vector3 toTarget = targetPosition - currentPosition;
            if (toTarget.sqrMagnitude <= arrivalDistanceSqr)
                break;

            Vector3 nextPosition = Vector3.MoveTowards(currentPosition, targetPosition, speed * Time.deltaTime);

            if (faceMovementDirection)
                player.SetForcedFacing(nextPosition - currentPosition);

            player.MoveForcedTo(nextPosition);
            yield return null;
        }

        if (player != null)
            player.MoveForcedTo(targetPosition);
    }

    private IEnumerator LaunchPlayerToExit(PlayerController player, Vector3 targetPosition)
    {
        if (player == null)
            yield break;

        Vector3 startPosition = player.transform.position;
        float elapsed = 0f;

        while (player != null && elapsed < launchDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / launchDuration);

            Vector3 nextPosition = Vector3.Lerp(startPosition, targetPosition, t);
            nextPosition.y += Mathf.Sin(t * Mathf.PI) * launchArcHeight;

            if (faceMovementDirection)
                player.SetForcedFacing(targetPosition - player.transform.position);

            player.MoveForcedTo(nextPosition);
            yield return null;
        }

        if (player != null)
            player.MoveForcedTo(targetPosition);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 start = transform.position;

        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(start, 0.15f);

        if (liftTarget != null)
        {
            Gizmos.color = new Color(0.35f, 0.85f, 1f, 0.95f);
            Gizmos.DrawLine(start, liftTarget.position);
            Gizmos.DrawWireSphere(liftTarget.position, 0.15f);
        }

        if (liftTarget != null && exitPoint != null)
        {
            Gizmos.color = new Color(1f, 0.75f, 0.25f, 0.95f);
            Vector3 previous = liftTarget.position;
            const int segments = 16;

            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 point = Vector3.Lerp(liftTarget.position, exitPoint.position, t);
                point.y += Mathf.Sin(t * Mathf.PI) * launchArcHeight;
                Gizmos.DrawLine(previous, point);
                previous = point;
            }

            Gizmos.DrawWireSphere(exitPoint.position, 0.15f);
        }
        else if (exitPoint != null)
        {
            Gizmos.color = new Color(1f, 0.75f, 0.25f, 0.95f);
            Gizmos.DrawWireSphere(exitPoint.position, 0.15f);
        }
    }
}
