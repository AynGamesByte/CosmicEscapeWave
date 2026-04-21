using UnityEngine;

public abstract class WaveBehaviour : MonoBehaviour
{
    protected Wave Wave { get; private set; }

    internal void Bind(Wave wave, Wave.InitData data)
    {
        Wave = wave;
        OnWaveInit(data);
    }

    internal void Unbind()
    {
        OnWaveReset();
        Wave = null;
    }

    public virtual Vector3 ModifyMoveDirection(Vector3 currentDirection)
    {
        return currentDirection;
    }

    public virtual Vector3 GetVisualScaleMultiplier()
    {
        return Vector3.one;
    }

    public virtual void Tick(float deltaTime)
    {
    }

    protected virtual void OnWaveInit(Wave.InitData data)
    {
    }

    protected virtual void OnWaveReset()
    {
    }
}
