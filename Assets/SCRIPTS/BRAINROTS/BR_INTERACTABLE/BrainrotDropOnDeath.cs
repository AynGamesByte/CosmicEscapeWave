using UnityEngine;

public class BrainrotDropOnDeath : MonoBehaviour
{
    [SerializeField] private BrainrotCarrier carrier;
    [Header("Drop")]
    [SerializeField] private bool dropOnDeath = true;
    [SerializeField] private bool dropAllCarried = true;
    [SerializeField] private float dropRadius = 1.2f;

    private void Awake()
    {
        TryResolveCarrier();
    }

    private void Reset()
    {
        TryResolveCarrier();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        TryResolveCarrier();
    }
#endif

    private void TryResolveCarrier()
    {
        if (carrier != null) return;

        carrier = GetComponent<BrainrotCarrier>();
        if (carrier != null) return;

        carrier = GetComponentInChildren<BrainrotCarrier>(true);
        if (carrier != null) return;

        carrier = GetComponentInParent<BrainrotCarrier>();
    }

    public void OnDied()
    {
        if (carrier == null)
            TryResolveCarrier();

        if (carrier == null || !carrier.HasBrainrot) return;

        if (!dropOnDeath)
        {
            carrier.Clear();
            return;
        }

        int maxDrops = dropAllCarried ? Mathf.Max(1, carrier.Count) : 1;
        float radius = Mathf.Max(0f, dropRadius);

        for (int i = 0; i < maxDrops; i++)
        {
            if (!carrier.HasBrainrot)
                break;

            Vector3 offset = Vector3.zero;
            if (radius > 0.01f)
            {
                float angle = (Mathf.PI * 2f * i) / Mathf.Max(1, maxDrops);
                offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            }

            carrier.DropActiveAsTag(transform.position + offset);
        }
    }
}
