using UnityEngine;

public sealed class WaveStretchWidthBehaviour : WaveBehaviour
{
    private enum StretchAxis
    {
        X,
        Y,
        Z
    }

    [SerializeField] private StretchAxis widthAxis = StretchAxis.Z;
    [SerializeField] private float minWidthMultiplier = 0.65f;
    [SerializeField] private float maxWidthMultiplier = 1.35f;
    [SerializeField] private float stretchFrequency = 0.7f;
    [SerializeField] private bool randomizeFrequencyOnSpawn;
    [SerializeField] private Vector2 stretchFrequencyRange = new Vector2(0.5f, 1f);
    [SerializeField] private bool randomizePhase = true;

    private float _phase;
    private float _runtimeFrequency = 0.7f;
    private Vector3 _scaleMultiplier = Vector3.one;

    protected override void OnWaveInit(Wave.InitData data)
    {
        _phase = randomizePhase ? Random.Range(0f, Mathf.PI * 2f) : 0f;
        _runtimeFrequency = ResolveRuntimeFrequency();
        UpdateScaleMultiplier();
    }

    protected override void OnWaveReset()
    {
        _runtimeFrequency = Mathf.Max(0.01f, stretchFrequency);
        _scaleMultiplier = Vector3.one;
    }

    public override void Tick(float deltaTime)
    {
        UpdateScaleMultiplier();
    }

    public override Vector3 GetVisualScaleMultiplier()
    {
        return _scaleMultiplier;
    }

    private void UpdateScaleMultiplier()
    {
        float age = Wave != null ? Wave.Age : 0f;
        float t = Mathf.Sin((age * _runtimeFrequency * Mathf.PI * 2f) + _phase);
        float widthMultiplier = Mathf.Lerp(
            Mathf.Max(0.01f, minWidthMultiplier),
            Mathf.Max(0.01f, maxWidthMultiplier),
            (t + 1f) * 0.5f);

        _scaleMultiplier = Vector3.one;
        switch (widthAxis)
        {
            case StretchAxis.X:
                _scaleMultiplier.x = widthMultiplier;
                break;

            case StretchAxis.Y:
                _scaleMultiplier.y = widthMultiplier;
                break;

            default:
                _scaleMultiplier.z = widthMultiplier;
                break;
        }
    }

    private float ResolveRuntimeFrequency()
    {
        if (!randomizeFrequencyOnSpawn)
            return Mathf.Max(0.01f, stretchFrequency);

        float min = Mathf.Max(0.01f, Mathf.Min(stretchFrequencyRange.x, stretchFrequencyRange.y));
        float max = Mathf.Max(min, Mathf.Max(stretchFrequencyRange.x, stretchFrequencyRange.y));
        return Random.Range(min, max);
    }
}
