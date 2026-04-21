using UnityEngine;

[DisallowMultipleComponent]
public sealed class MutationAuraSoftVfx : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Transform scaleRoot;
    [SerializeField] private SpriteRenderer[] sprites;

    [Header("Pulse")]
    [SerializeField] private Vector2 scaleRange = new Vector2(0.9f, 1.15f);
    [SerializeField] private Vector2 alphaRange = new Vector2(0.14f, 0.3f);
    [SerializeField] private Vector2 pulseSpeedRange = new Vector2(1.3f, 1.9f);
    [SerializeField] private bool randomizePhase = true;

    [Header("Motion")]
    [SerializeField] private float verticalBobAmount = 0.03f;
    [SerializeField] private Vector2 verticalBobSpeedRange = new Vector2(0.8f, 1.2f);

    private Vector3 _baseLocalScale;
    private Vector3 _baseLocalPosition;
    private float _pulseSpeed;
    private float _bobSpeed;
    private float _pulsePhase;
    private float _bobPhase;

    private void Awake()
    {
        if (scaleRoot == null)
            scaleRoot = transform;

        if (sprites == null || sprites.Length == 0)
            sprites = GetComponentsInChildren<SpriteRenderer>(true);

        _baseLocalScale = scaleRoot.localScale;
        _baseLocalPosition = scaleRoot.localPosition;
        _pulseSpeed = Random.Range(Mathf.Min(pulseSpeedRange.x, pulseSpeedRange.y), Mathf.Max(pulseSpeedRange.x, pulseSpeedRange.y));
        _bobSpeed = Random.Range(Mathf.Min(verticalBobSpeedRange.x, verticalBobSpeedRange.y), Mathf.Max(verticalBobSpeedRange.x, verticalBobSpeedRange.y));

        if (randomizePhase)
        {
            _pulsePhase = Random.Range(0f, Mathf.PI * 2f);
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);
        }
    }

    private void LateUpdate()
    {
        if (scaleRoot == null)
            return;

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * _pulseSpeed + _pulsePhase);
        float scaleMultiplier = Mathf.Lerp(scaleRange.x, scaleRange.y, pulse);
        float alpha = Mathf.Lerp(alphaRange.x, alphaRange.y, pulse);

        scaleRoot.localScale = _baseLocalScale * scaleMultiplier;

        if (verticalBobAmount > 0.0001f)
        {
            float bob = Mathf.Sin(Time.time * _bobSpeed + _bobPhase) * verticalBobAmount;
            Vector3 localPosition = _baseLocalPosition;
            localPosition.y += bob;
            scaleRoot.localPosition = localPosition;
        }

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
