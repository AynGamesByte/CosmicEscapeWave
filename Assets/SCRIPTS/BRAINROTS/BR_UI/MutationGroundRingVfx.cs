using UnityEngine;

[DisallowMultipleComponent]
public sealed class MutationGroundRingVfx : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Transform ringRoot;
    [SerializeField] private SpriteRenderer[] sprites;

    [Header("Pulse")]
    [SerializeField] private Vector2 scaleRange = new Vector2(0.85f, 1.1f);
    [SerializeField] private Vector2 alphaRange = new Vector2(0.18f, 0.32f);
    [SerializeField] private Vector2 pulseSpeedRange = new Vector2(1f, 1.6f);
    [SerializeField] private bool randomizePhase = true;

    [Header("Spin")]
    [SerializeField] private Vector2 spinSpeedRange = new Vector2(-18f, 18f);

    private Vector3 _baseLocalScale;
    private Vector3 _baseEuler;
    private float _pulseSpeed;
    private float _spinSpeed;
    private float _phase;

    private void Awake()
    {
        if (ringRoot == null)
            ringRoot = transform;

        if (sprites == null || sprites.Length == 0)
            sprites = GetComponentsInChildren<SpriteRenderer>(true);

        _baseLocalScale = ringRoot.localScale;
        _baseEuler = ringRoot.localEulerAngles;
        _pulseSpeed = Random.Range(Mathf.Min(pulseSpeedRange.x, pulseSpeedRange.y), Mathf.Max(pulseSpeedRange.x, pulseSpeedRange.y));
        _spinSpeed = Random.Range(Mathf.Min(spinSpeedRange.x, spinSpeedRange.y), Mathf.Max(spinSpeedRange.x, spinSpeedRange.y));
        _phase = randomizePhase ? Random.Range(0f, Mathf.PI * 2f) : 0f;
    }

    private void LateUpdate()
    {
        if (ringRoot == null)
            return;

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * _pulseSpeed + _phase);
        float scaleMultiplier = Mathf.Lerp(scaleRange.x, scaleRange.y, pulse);
        float alpha = Mathf.Lerp(alphaRange.x, alphaRange.y, pulse);

        ringRoot.localScale = _baseLocalScale * scaleMultiplier;
        ringRoot.localRotation = Quaternion.Euler(_baseEuler + new Vector3(0f, 0f, Time.time * _spinSpeed));

        for (int i = 0; i < sprites.Length; i++)
        {
            SpriteRenderer sprite = sprites[i];
            if (sprite == null)
                continue;

            Color color = sprite.color;
            color.a = alpha;
            sprite.color = color;
        }
    }
}
