using UnityEngine;

public class BrainrotPickable : Interactable
{
    [Header("Interaction")]
    [SerializeField] private float triggerRadius = 5.0f;

    [Header("Physics")]
    [SerializeField] private bool requireRigidbody = false;

    public override string Prompt => "Hold E - подобрать";

    private BrainrotSpawnTag _tag;

    private void Awake()
    {
        _tag = GetComponent<BrainrotSpawnTag>();

        EnsureTrigger();
        EnsureDistanceCullingTarget();
        if (requireRigidbody)
            EnsureRigidbody();
    }

    private void OnEnable()
    {
        BrainrotPickableRegistry.Register(this);
    }

    private void OnDisable()
    {
        BrainrotPickableRegistry.Unregister(this);
    }

    public override bool CanInteract(PlayerInteractor player)
    {
        if (player == null || player.Carrier == null) return false;
        return _tag != null;
    }

    public override void Interact(PlayerInteractor player)
    {
        if (!CanInteract(player)) return;

        if (!player.Carrier.HasFreeSlot)
        {
            var dropPos = player.transform.position + player.transform.forward * 1.2f;
            player.Carrier.DropActiveAsTag(dropPos);
        }

        var newInst = new BrainrotInstance(_tag.DefinitionId, _tag.ModId);
        if (player.Carrier.TryPickUp(newInst))
        {
            BrainrotPickupAudioService.PlayPickup(_tag.DefinitionId);
            Destroy(gameObject);
        }
    }

    private void EnsureTrigger()
    {
        var child = transform.Find("InteractTrigger");
        if (child == null)
        {
            var go = new GameObject("InteractTrigger");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            child = go.transform;
        }

        var sphere = child.GetComponent<SphereCollider>();
        if (!sphere) sphere = child.gameObject.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = triggerRadius;
    }

    private void EnsureRigidbody()
    {
        var rb = GetComponent<Rigidbody>();
        if (!rb) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    private void EnsureDistanceCullingTarget()
    {
        var cullingTarget = GetComponent<BrainrotDistanceCullingTarget>();
        if (cullingTarget == null)
            cullingTarget = gameObject.AddComponent<BrainrotDistanceCullingTarget>();

        BrainrotWorldUI worldUi = GetComponentInChildren<BrainrotWorldUI>(true);
        cullingTarget.Configure(worldUi != null ? worldUi.gameObject : null);
    }
}
