using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PetFollowController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float followSpeed = 3f;
    [SerializeField] private float rotationSpeed = 5f;
    [SerializeField] private float maxDistance = 2f;
    [SerializeField] private float minDistance = 0.5f;
    [SerializeField] private float elasticity = 0.2f;
    [SerializeField] private float teleportDistance = 5f;

    [Header("Animation")]
    [SerializeField] private float animationStartDistance = 0.65f;
    [SerializeField] private float animationStopDistance = 0.35f;

    private Transform _slotTarget;
    private Animator _animator;
    private Vector3 _velocity = Vector3.zero;
    private bool _isMoving;

    private void Awake()
    {
        _animator = GetComponent<Animator>();

        var colliders = GetComponentsInChildren<Collider>(true);
        foreach (var col in colliders)
            col.enabled = false;
    }

    private void Update()
    {
        if (_slotTarget == null)
            return;

        Vector3 targetPosition = _slotTarget.position;
        Vector3 direction = targetPosition - transform.position;
        float distance = direction.magnitude;

        UpdateAnimation(distance);

        if (distance > teleportDistance)
        {
            TeleportToTarget();
            return;
        }

        if (distance > minDistance)
        {
            float elasticityFactor = Mathf.Clamp01((distance - minDistance) / Mathf.Max(0.001f, maxDistance - minDistance));
            float speedMultiplier = 1f + (elasticity * elasticityFactor);

            Vector3 desiredPosition = Vector3.SmoothDamp(
                transform.position,
                targetPosition,
                ref _velocity,
                0.3f,
                followSpeed * speedMultiplier
            );

            transform.position = desiredPosition;
        }

        if (distance > 0.1f)
        {
            direction.y = 0f;
            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    rotationSpeed * Time.deltaTime
                );
            }
        }
    }

    private void UpdateAnimation(float distance)
    {
        if (_animator == null)
            return;

        float stopDistance = Mathf.Max(minDistance + 0.02f, animationStopDistance);
        float startDistance = Mathf.Max(stopDistance + 0.08f, animationStartDistance);

        bool shouldMove = _isMoving
            ? distance > stopDistance
            : distance > startDistance;

        if (shouldMove == _isMoving)
            return;

        _isMoving = shouldMove;
        _animator.SetBool("Walk", _isMoving);
        _animator.SetBool("Idle", !_isMoving);
    }

    private void TeleportToTarget()
    {
        if (_slotTarget == null)
            return;

        transform.position = _slotTarget.position;
        transform.rotation = _slotTarget.rotation;
        _velocity = Vector3.zero;
        _isMoving = false;
        UpdateAnimation(0f);
    }

    public void SetSlotTarget(Transform target)
    {
        _slotTarget = target;

        if (_slotTarget != null)
            TeleportToTarget();
    }

    public void Configure(float speed = 3f, float rotation = 5f, float elasticityValue = 0.2f)
    {
        followSpeed = Mathf.Max(0.1f, speed);
        rotationSpeed = Mathf.Max(0.1f, rotation);
        elasticity = Mathf.Clamp01(elasticityValue);
    }
}
