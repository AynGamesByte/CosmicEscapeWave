using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class LadderZone : MonoBehaviour
{
    [Header("Climb")]
    [SerializeField] private float climbSpeed = 6f;

    [Header("Jump Off")]
    [SerializeField] private Transform jumpOffDirectionRef;
    [SerializeField] private bool invertJumpOffDirection = true;

    [Header("Optional Facing")]
    [SerializeField] private bool alignPlayerToLadder = true;
    [SerializeField] private Vector3 playerFacingLocalDirection = Vector3.forward;

    public float ClimbSpeed => Mathf.Max(0.1f, climbSpeed);
    public bool AlignPlayerToLadder => alignPlayerToLadder;

    public Quaternion GetDesiredPlayerRotation()
    {
        Vector3 dir = transform.TransformDirection(playerFacingLocalDirection);
        dir.y = 0f;

        if (dir.sqrMagnitude <= 0.0001f)
            return transform.rotation;

        return Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    public Vector3 GetJumpOffDirection(Transform player)
    {
        Transform source = jumpOffDirectionRef != null ? jumpOffDirectionRef : transform;
        Vector3 dir = source.forward;
        if (invertJumpOffDirection)
            dir = -dir;

        dir.y = 0f;
        if (dir.sqrMagnitude <= 0.0001f)
            dir = player != null ? -player.forward : Vector3.back;

        return dir.normalized;
    }

    private void Reset()
    {
        var c = GetComponent<Collider>();
        c.isTrigger = true;
    }
}
