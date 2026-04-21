using UnityEngine;

public sealed class TutorialArrowGuide : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Transform player;
    [SerializeField] private Transform strip;
    [SerializeField] private Renderer materialRenderer;

    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private float rescanInterval = 0.25f;

    [Header("Offsets")]
    [SerializeField] private Vector3 startOffset = new Vector3(0f, 1.2f, 0f);
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1f, 0f);
    [SerializeField] private Vector2 startForwardRange = new Vector2(1f, 2f);

    [Header("Visual")]
    [SerializeField] private float width = 0.35f;
    [SerializeField] private float arrowWorldLength = 1f;
    [SerializeField] private float scrollSpeed = 2f;

    private MaterialPropertyBlock _mpb;
    private int _stId;
    private float _nextScanTime;
    private float _startForwardDistance;
    private Camera _cam;
    private Transform _targetAim;

    public Transform CurrentTarget => target;

    private void Awake()
    {
        _mpb = new MaterialPropertyBlock();
        _cam = Camera.main;

        _stId = Shader.PropertyToID("_BaseMap_ST");
        if (materialRenderer != null && materialRenderer.sharedMaterial != null &&
            !materialRenderer.sharedMaterial.HasProperty(_stId))
        {
            _stId = Shader.PropertyToID("_MainTex_ST");
        }

        ResetForwardDistance();
        _targetAim = ResolveAimTransform(target);
        ApplyRendererState();
    }

    private void OnEnable()
    {
        _nextScanTime = 0f;
        ApplyRendererState();
    }

    private void OnDisable()
    {
        if (materialRenderer != null)
            materialRenderer.enabled = false;
    }

    public void SetPlayer(Transform value)
    {
        player = value;
    }

    public void SetTarget(Transform value)
    {
        if (target == value)
            return;

        target = value;
        _targetAim = ResolveAimTransform(target);
        ResetForwardDistance();
        _nextScanTime = 0f;
        ApplyRendererState();
    }

    public void ClearTarget()
    {
        SetTarget(null);
    }

    private void Update()
    {
        if (player == null || strip == null || materialRenderer == null)
            return;

        if (target == null)
        {
            materialRenderer.enabled = false;
            return;
        }

        if (Time.time >= _nextScanTime || _targetAim == null || !_targetAim.gameObject.activeInHierarchy)
        {
            _targetAim = ResolveAimTransform(target);
            _nextScanTime = Time.time + Mathf.Max(0.05f, rescanInterval);
        }

        if (_targetAim == null)
        {
            materialRenderer.enabled = false;
            return;
        }

        if (_cam == null)
            _cam = Camera.main;

        materialRenderer.enabled = true;

        Vector3 baseStart = player.position + startOffset;
        Vector3 end = _targetAim.position + targetOffset;

        Vector3 baseDir = end - baseStart;
        float baseDist = baseDir.magnitude;
        if (baseDist < 0.01f)
            return;

        Vector3 baseRightAxis = baseDir / baseDist;
        float forward = Mathf.Clamp(_startForwardDistance, 0f, Mathf.Max(0f, baseDist - 0.05f));
        Vector3 start = baseStart + baseRightAxis * forward;

        Vector3 dir = end - start;
        float dist = dir.magnitude;
        if (dist < 0.01f)
            return;

        Vector3 rightAxis = dir / dist;
        Vector3 toCam = (_cam != null) ? (_cam.transform.position - (start + end) * 0.5f) : Vector3.up;
        Vector3 forwardAxis = Vector3.ProjectOnPlane(toCam, rightAxis).normalized;
        if (forwardAxis.sqrMagnitude < 0.0001f)
            forwardAxis = Vector3.ProjectOnPlane(Vector3.up, rightAxis).normalized;

        Vector3 upAxis = Vector3.Cross(forwardAxis, rightAxis).normalized;

        transform.position = start;
        transform.rotation = Quaternion.LookRotation(forwardAxis, upAxis);

        strip.localPosition = new Vector3(dist * 0.5f, 0f, 0f);
        strip.localScale = new Vector3(dist, width, 1f);

        float tilingX = dist / Mathf.Max(0.001f, arrowWorldLength);
        float offsetX = -(Time.time * scrollSpeed) / Mathf.Max(0.001f, arrowWorldLength);

        materialRenderer.GetPropertyBlock(_mpb);
        _mpb.SetVector(_stId, new Vector4(tilingX, 1f, offsetX, 0f));
        materialRenderer.SetPropertyBlock(_mpb);
    }

    private void ResetForwardDistance()
    {
        float min = Mathf.Min(startForwardRange.x, startForwardRange.y);
        float max = Mathf.Max(startForwardRange.x, startForwardRange.y);
        _startForwardDistance = Random.Range(min, max);
    }

    private void ApplyRendererState()
    {
        if (materialRenderer != null)
            materialRenderer.enabled = target != null;
    }

    private static Transform ResolveAimTransform(Transform rootTarget)
    {
        if (rootTarget == null)
            return null;

        Transform direct = rootTarget.Find("Trigger");
        if (direct != null)
            return direct;

        Transform[] all = rootTarget.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t != null && t.name == "Trigger")
                return t;
        }

        return rootTarget;
    }
}
