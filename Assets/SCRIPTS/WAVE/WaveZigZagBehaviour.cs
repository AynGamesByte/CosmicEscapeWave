using UnityEngine;

public sealed class WaveZigZagBehaviour : WaveBehaviour
{
    [Header("Path")]
    [SerializeField] private float zigZagWidth = 18f;
    [SerializeField] private float zigZagFrequency = 0.5f;
    [SerializeField] private float forwardLookAhead = 4f;

    [Header("Start Side")]
    [SerializeField] private bool randomizeStartSide = true;
    [SerializeField] private bool startFromLeftWall = true;

    private Vector3 _startPosition;
    private Vector3 _forwardAxis;
    private Vector3 _lateralAxis;
    private float _pathLength;
    private float _phase = -Mathf.PI * 0.5f;

    protected override void OnWaveInit(Wave.InitData data)
    {
        if (Wave == null || data.hub == null)
        {
            _pathLength = 0f;
            return;
        }

        _startPosition = Flatten(Wave.transform.position);

        Vector3 hubPosition = Flatten(data.hub.position);
        Vector3 toHub = hubPosition - _startPosition;
        _pathLength = toHub.magnitude;

        if (_pathLength <= 0.001f)
        {
            _pathLength = 0f;
            _forwardAxis = Vector3.forward;
            _lateralAxis = Vector3.right;
        }
        else
        {
            _forwardAxis = toHub / _pathLength;
            _lateralAxis = Vector3.Cross(Vector3.up, _forwardAxis).normalized;
        }

        if (randomizeStartSide)
            _phase = Random.value < 0.5f ? -Mathf.PI * 0.5f : Mathf.PI * 0.5f;
        else
            _phase = startFromLeftWall ? -Mathf.PI * 0.5f : Mathf.PI * 0.5f;
    }

    protected override void OnWaveReset()
    {
        _pathLength = 0f;
        _forwardAxis = Vector3.zero;
        _lateralAxis = Vector3.zero;
    }

    public override Vector3 ModifyMoveDirection(Vector3 currentDirection)
    {
        currentDirection.y = 0f;
        if (_pathLength <= 0.001f || currentDirection.sqrMagnitude <= 0.0001f)
            return currentDirection.sqrMagnitude > 0.0001f ? currentDirection.normalized : Vector3.forward;

        Vector3 currentPosition = Flatten(Wave.transform.position);
        float traveled = Mathf.Clamp(Vector3.Dot(currentPosition - _startPosition, _forwardAxis), 0f, _pathLength);
        float targetTravel = Mathf.Min(_pathLength, traveled + Mathf.Max(0.1f, forwardLookAhead));

        float offset = EvaluateLateralOffset();
        Vector3 desiredPoint = _startPosition + (_forwardAxis * targetTravel) + (_lateralAxis * offset);
        Vector3 desiredDirection = desiredPoint - currentPosition;
        desiredDirection.y = 0f;

        if (desiredDirection.sqrMagnitude <= 0.0001f)
            return _forwardAxis;

        return desiredDirection.normalized;
    }

    private float EvaluateLateralOffset()
    {
        float age = Wave != null ? Wave.Age : 0f;
        float phase = (age * Mathf.Max(0.01f, zigZagFrequency) * Mathf.PI * 2f) + _phase;
        float halfWidth = Mathf.Max(0f, zigZagWidth) * 0.5f;
        return Mathf.Sin(phase) * halfWidth;
    }

    private static Vector3 Flatten(Vector3 value)
    {
        value.y = 0f;
        return value;
    }
}
