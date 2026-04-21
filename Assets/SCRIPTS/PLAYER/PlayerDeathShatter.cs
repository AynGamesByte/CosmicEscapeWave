using System.Collections.Generic;
using UnityEngine;

public sealed class PlayerDeathShatter : MonoBehaviour
{
    [Header("Source")]
    [SerializeField] private Transform sourceRoot;
    [SerializeField] private Renderer[] sourceRenderers;
    [SerializeField] private bool autoCollectFromSourceRoot = true;
    [SerializeField] private bool includeInactiveRenderers = false;

    [Header("Piece Lifetime")]
    [SerializeField] private float pieceLifetimeSeconds = 2.2f;

    [Header("Explosion")]
    [SerializeField] private bool useDirectionalLaunch = true;
    [SerializeField] private float forwardLaunchSpeed = 8f;
    [SerializeField] private float forwardLaunchJitter = 2f;
    [SerializeField] private float sideSpread = 0.55f;
    [SerializeField] private Vector2 upLaunchRange = new Vector2(0.4f, 1.2f);
    [SerializeField] private float explosionForce = 7f;
    [SerializeField] private float explosionRadius = 3f;
    [SerializeField] private float explosionUpward = 0.5f;
    [SerializeField] private bool useRearPush = true;
    [SerializeField] private float rearOriginOffset = 1.25f;
    [SerializeField] private float rearPushImpulse = 1.5f;
    [SerializeField] private float randomLinearVelocity = 1.25f;
    [SerializeField] private float randomAngularVelocity = 6f;
    [SerializeField] private float maxInitialUpwardVelocity = 1.2f;

    [Header("Rigidbody Tuning")]
    [SerializeField] private float pieceMass = 3f;
    [SerializeField] private float pieceDrag = 0.02f;
    [SerializeField] private float pieceAngularDrag = 0.15f;
    [SerializeField] private bool useExtraGravity = true;
    [SerializeField] private float extraGravityMultiplier = 2.5f;
    [SerializeField] private float maxFallSpeed = 40f;

    [Header("Collider")]
    [SerializeField] private bool addBoxCollider = true;
    [SerializeField] private float minColliderSize = 0.03f;
    [SerializeField] private PhysicsMaterial piecePhysicsMaterial;

    private readonly List<Renderer> _runtimeSources = new();

    public void Explode(Vector3 origin)
    {
        Explode(origin, transform.forward);
    }

    public void Explode(Vector3 origin, Vector3 forwardDirection)
    {
        List<Renderer> renderers = CollectSourceRenderers();
        if (renderers.Count == 0) return;

        Vector3 forward = forwardDirection;
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        forward.Normalize();

        Vector3 explosionOrigin = origin;
        if (useRearPush)
            explosionOrigin = origin - forward * Mathf.Max(0f, rearOriginOffset);

        for (int i = 0; i < renderers.Count; i++)
            SpawnPiece(renderers[i], explosionOrigin, forward);
    }

    public void SetSourceVisible(bool visible)
    {
        if (sourceRoot != null)
            sourceRoot.gameObject.SetActive(visible);
    }

    private List<Renderer> CollectSourceRenderers()
    {
        _runtimeSources.Clear();

        if (sourceRenderers != null && sourceRenderers.Length > 0)
        {
            for (int i = 0; i < sourceRenderers.Length; i++)
            {
                Renderer r = sourceRenderers[i];
                if (r == null) continue;
                if (!includeInactiveRenderers && !r.enabled) continue;
                _runtimeSources.Add(r);
            }
            return _runtimeSources;
        }

        if (!autoCollectFromSourceRoot || sourceRoot == null)
            return _runtimeSources;

        Renderer[] found = sourceRoot.GetComponentsInChildren<Renderer>(includeInactiveRenderers);
        for (int i = 0; i < found.Length; i++)
        {
            Renderer r = found[i];
            if (r == null) continue;
            if (!includeInactiveRenderers && !r.enabled) continue;
            _runtimeSources.Add(r);
        }

        return _runtimeSources;
    }

    private void SpawnPiece(Renderer sourceRenderer, Vector3 explosionOrigin, Vector3 forward)
    {
        if (sourceRenderer == null) return;

        if (!TryBuildMeshData(sourceRenderer, out Mesh mesh, out bool ownsMesh))
            return;

        if (mesh == null || mesh.vertexCount == 0)
        {
            if (ownsMesh) Destroy(mesh);
            return;
        }

        var piece = new GameObject(sourceRenderer.name + "_DeathPiece");
        piece.transform.SetPositionAndRotation(sourceRenderer.transform.position, sourceRenderer.transform.rotation);
        piece.transform.localScale = Vector3.one;

        var filter = piece.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        var renderer = piece.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = sourceRenderer.sharedMaterials;

        if (addBoxCollider)
            AddApproximateBoxCollider(piece, sourceRenderer.bounds);

        var rb = piece.AddComponent<Rigidbody>();
        rb.mass = Mathf.Max(0.01f, pieceMass);
        rb.linearDamping = Mathf.Max(0f, pieceDrag);
        rb.angularDamping = Mathf.Max(0f, pieceAngularDrag);
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.angularVelocity = Random.insideUnitSphere * Mathf.Max(0f, randomAngularVelocity);
        rb.linearVelocity = BuildLaunchVelocity(forward);

        if (!useDirectionalLaunch)
        {
            rb.linearVelocity += Random.insideUnitSphere * Mathf.Max(0f, randomLinearVelocity);

            rb.AddExplosionForce(
                Mathf.Max(0f, explosionForce),
                explosionOrigin,
                Mathf.Max(0.01f, explosionRadius),
                explosionUpward,
                ForceMode.Impulse
            );

            if (useRearPush)
                rb.AddForce(forward * Mathf.Max(0f, rearPushImpulse), ForceMode.Impulse);
        }

        if (useExtraGravity && extraGravityMultiplier > 1f)
        {
            var extraPhysics = piece.AddComponent<PlayerDeathPiecePhysics>();
            extraPhysics.Setup(rb, extraGravityMultiplier, maxFallSpeed);
        }

        float life = Mathf.Max(0.1f, pieceLifetimeSeconds);
        Destroy(piece, life);
        if (ownsMesh)
            Destroy(mesh, life);
    }

    private Vector3 BuildLaunchVelocity(Vector3 forward)
    {
        Vector3 fwd = forward;
        if (fwd.sqrMagnitude < 0.0001f)
            fwd = Vector3.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.0001f)
            fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        float side = Random.Range(-Mathf.Abs(sideSpread), Mathf.Abs(sideSpread));
        Vector3 planarDir = (fwd + right * side).normalized;

        float launchSpeed = Mathf.Max(0f, forwardLaunchSpeed + Random.Range(-Mathf.Abs(forwardLaunchJitter), Mathf.Abs(forwardLaunchJitter)));
        float upMin = Mathf.Min(upLaunchRange.x, upLaunchRange.y);
        float upMax = Mathf.Max(upLaunchRange.x, upLaunchRange.y);
        float up = Random.Range(upMin, upMax);

        Vector3 velocity = planarDir * launchSpeed;
        velocity.y = Mathf.Min(up, Mathf.Max(0f, maxInitialUpwardVelocity));

        return velocity;
    }

    private bool TryBuildMeshData(Renderer renderer, out Mesh mesh, out bool ownsMesh)
    {
        mesh = null;
        ownsMesh = false;

        if (renderer is SkinnedMeshRenderer skinned)
        {
            mesh = new Mesh();
            skinned.BakeMesh(mesh);
            ownsMesh = true;
            return true;
        }

        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null)
        {
            mesh = filter.sharedMesh;
            ownsMesh = false;
            return true;
        }

        return false;
    }

    private void AddApproximateBoxCollider(GameObject piece, Bounds worldBounds)
    {
        if (piece == null) return;

        var box = piece.AddComponent<BoxCollider>();

        Transform t = piece.transform;
        Vector3 worldCenter = worldBounds.center;
        Vector3 localCenter = t.InverseTransformPoint(worldCenter);
        Vector3 scale = t.lossyScale;

        float sx = Mathf.Max(0.0001f, Mathf.Abs(scale.x));
        float sy = Mathf.Max(0.0001f, Mathf.Abs(scale.y));
        float sz = Mathf.Max(0.0001f, Mathf.Abs(scale.z));

        Vector3 localSize = new Vector3(
            Mathf.Max(minColliderSize, worldBounds.size.x / sx),
            Mathf.Max(minColliderSize, worldBounds.size.y / sy),
            Mathf.Max(minColliderSize, worldBounds.size.z / sz)
        );

        box.center = localCenter;
        box.size = localSize;
        if (piecePhysicsMaterial != null)
            box.material = piecePhysicsMaterial;
    }
}
