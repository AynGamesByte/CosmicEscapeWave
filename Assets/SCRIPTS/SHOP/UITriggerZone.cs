using UnityEngine;
using UnityEngine.Events;

public class UITriggerZone : MonoBehaviour
{
    [Header("Trigger")]
    [SerializeField] private float triggerRadius = 3f;
    [SerializeField] private string triggerChildName = "UITrigger";

    [Header("Events")]
    [SerializeField] private UnityEvent onEnter;
    [SerializeField] private UnityEvent onExit;

    private void Awake()
    {
        EnsureTrigger();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;
        onEnter?.Invoke();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other)) return;
        onExit?.Invoke();
    }

    private static bool IsPlayer(Collider other)
    {
        return other.GetComponentInParent<PlayerInteractor>() != null;
    }

    private void EnsureTrigger()
    {
        var child = transform.Find(triggerChildName);
        if (child == null)
        {
            var go = new GameObject(triggerChildName);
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
