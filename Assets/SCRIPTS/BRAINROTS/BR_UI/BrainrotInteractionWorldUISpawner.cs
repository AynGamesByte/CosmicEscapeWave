using UnityEngine;

public sealed class BrainrotInteractionWorldUISpawner : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private PlayerInteractor player;
    [SerializeField] private BrainrotInteractionWorldUI worldUiPrefab;

    [Header("Placement")]
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.15f, 0f);
    [SerializeField] private bool preservePrefabRotation = true;
    [SerializeField] private bool preservePrefabScale = true;
    [SerializeField] private Vector3 manualLocalScale = Vector3.one;

    private BrainrotInteractionWorldUI _instance;

    private void Awake()
    {
        ResolvePlayer();

        if (worldUiPrefab == null)
        {
            Debug.LogError("BrainrotInteractionWorldUISpawner: worldUiPrefab is not assigned.", this);
            return;
        }

        _instance = Instantiate(worldUiPrefab, transform);
        _instance.transform.localPosition = Vector3.zero;
        _instance.transform.localRotation = preservePrefabRotation
            ? worldUiPrefab.transform.localRotation
            : Quaternion.identity;
        _instance.transform.localScale = preservePrefabScale
            ? worldUiPrefab.transform.localScale
            : manualLocalScale;

        _instance.SetContext(player, null);
        _instance.ForceHide();
    }

    private void LateUpdate()
    {
        if (_instance == null)
            return;

        if (player == null)
            ResolvePlayer();

        if (player == null)
        {
            _instance.SetContext(null, null);
            _instance.ForceHide();
            return;
        }

        Interactable current = player.Current;
        _instance.SetContext(player, current);

        if (current != null)
            _instance.transform.position = current.transform.position + worldOffset;
    }

    private void ResolvePlayer()
    {
        if (player != null)
            return;

        player = GetComponent<PlayerInteractor>();
        if (player != null)
            return;

        player = GetComponentInParent<PlayerInteractor>();
        if (player != null)
            return;

        player = GetComponentInChildren<PlayerInteractor>(true);
    }
}
