using UnityEngine;

public sealed class WorldUIDistanceScaler : MonoBehaviour, IWorldUiLateUpdatable
{
    [Header("Links")]
    [SerializeField] private Camera targetCamera;

    [Header("Scale")]
    [SerializeField] private float referenceDistance = 6f;
    [SerializeField] private float minMultiplier = 1f;
    [SerializeField] private float maxMultiplier = 2.25f;

    private Vector3 _baseScale;

    private void Awake()
    {
        _baseScale = transform.localScale;

        if (targetCamera == null)
            targetCamera = Camera.main;
    }

    private void OnEnable()
    {
        WorldUiUpdateSystem.RegisterLate(this);
    }

    private void OnDisable()
    {
        WorldUiUpdateSystem.UnregisterLate(this);
    }

    public void WorldUiLateUpdate(Camera camera)
    {
        Camera activeCamera = targetCamera != null ? targetCamera : camera;
        if (activeCamera == null)
            return;

        float distance = Vector3.Distance(activeCamera.transform.position, transform.position);
        float multiplier = distance / Mathf.Max(0.01f, referenceDistance);
        multiplier = Mathf.Clamp(multiplier, minMultiplier, maxMultiplier);

        transform.localScale = _baseScale * multiplier;
    }
}
