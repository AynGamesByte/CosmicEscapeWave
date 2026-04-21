using UnityEngine;

public class ShopZone : MonoBehaviour
{
    [SerializeField] private ShopWindow window;
    [SerializeField] private float triggerRadius = 3f;
    [SerializeField] private bool useLegacyTrigger = true;

    private void Awake()
    {
        if (window == null) window = GetComponentInChildren<ShopWindow>(true);
        EnsureTrigger();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!useLegacyTrigger)
            return;

        if (!IsPlayer(other)) return;
        OpenWindow();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!useLegacyTrigger)
            return;

        if (!IsPlayer(other)) return;
        CloseWindow();
    }

    public void OpenWindow()
    {
        window?.Open();
    }

    public void CloseWindow()
    {
        window?.Close();
    }

    private static bool IsPlayer(Collider other)
    {
        return other.GetComponentInParent<PlayerInteractor>() != null;
    }

    private void EnsureTrigger()
    {
        var child = transform.Find("ShopTrigger");
        if (child == null)
        {
            var go = new GameObject("ShopTrigger");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            child = go.transform;
        }

        var sphere = child.GetComponent<SphereCollider>();
        if (!sphere) sphere = child.gameObject.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = triggerRadius;
    }
}
