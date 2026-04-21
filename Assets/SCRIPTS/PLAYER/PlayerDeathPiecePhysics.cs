using UnityEngine;

public sealed class PlayerDeathPiecePhysics : MonoBehaviour
{
    [SerializeField] private Rigidbody rb;
    [SerializeField] private float gravityMultiplier = 2.5f;
    [SerializeField] private float maxFallSpeed = 40f;

    public void Setup(Rigidbody targetRb, float extraGravityMultiplier, float maxDownSpeed)
    {
        rb = targetRb;
        gravityMultiplier = Mathf.Max(1f, extraGravityMultiplier);
        maxFallSpeed = Mathf.Max(1f, maxDownSpeed);
    }

    private void Awake()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        if (rb == null)
            return;

        if (gravityMultiplier > 1f)
        {
            Vector3 extraGravity = Physics.gravity * (gravityMultiplier - 1f);
            rb.AddForce(extraGravity, ForceMode.Acceleration);
        }

        Vector3 v = rb.linearVelocity;
        if (v.y < -maxFallSpeed)
        {
            v.y = -maxFallSpeed;
            rb.linearVelocity = v;
        }
    }
}
