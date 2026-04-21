using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class BrainrotHubZone : MonoBehaviour
{
    [SerializeField] private BrainrotCarrier carrier;
    [SerializeField] private PlayerRespawn playerRespawn;
    private BoxCollider _box;

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();
        _box.isTrigger = true;

        if (carrier == null)
            carrier = GetComponentInParent<BrainrotCarrier>();

        if (playerRespawn == null && carrier != null)
            playerRespawn = carrier.GetComponentInParent<PlayerRespawn>();
    }

    private void Start()
    {
        bool inside = IsRootInsideBounds();

        if (carrier != null)
            carrier.SetInHub(inside);

        if (playerRespawn != null)
            playerRespawn.SetInHub(inside);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayerCollider(other)) return;

        if (carrier != null)
            carrier.SetInHub(true);

        if (playerRespawn != null)
            playerRespawn.SetInHub(true);
    }

    private void OnTriggerStay(Collider other)
    {
        if (!IsPlayerCollider(other)) return;

        if (carrier != null)
            carrier.SetInHub(true);

        if (playerRespawn != null)
            playerRespawn.SetInHub(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayerCollider(other)) return;

        if (!IsRootInsideBounds())
        {
            if (carrier != null)
                carrier.SetInHub(false);

            if (playerRespawn != null)
                playerRespawn.SetInHub(false);
        }
    }

    private bool IsPlayerCollider(Collider other)
    {
        Transform root = ResolveRoot();
        if (root == null || other == null) return false;
        return other.transform.root == root;
    }

    private bool IsRootInsideBounds()
    {
        Transform root = ResolveRoot();
        if (root == null) return false;
        return _box.bounds.Contains(root.position);
    }

    private Transform ResolveRoot()
    {
        if (playerRespawn != null)
            return playerRespawn.transform.root;

        if (carrier != null)
            return carrier.transform.root;

        return null;
    }
}
