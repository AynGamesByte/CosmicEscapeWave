using UnityEngine;
using DG.Tweening;

public class WaveTween : MonoBehaviour
{
    [SerializeField] private Transform visualRoot;
    [SerializeField] private float bobAmplitude = 0.15f;
    [SerializeField] private float bobDuration = 0.6f;
    [SerializeField] private float rollAmplitude = 2f;

    private Tween _scaleTween;
    private Tween _rollTween;
    private Vector3 _baseScale;
    private Vector3 _baseEuler;

    private void OnEnable()
    {
        if (!visualRoot) visualRoot = transform;

        _baseScale = visualRoot.localScale;
        _baseEuler = visualRoot.localEulerAngles;

        KillTweens();

        _scaleTween = DOTween.To(
                () => 0f,
                value =>
                {
                    float wave = Mathf.Sin(value);
                    Vector3 s = _baseScale;
                    s.y = _baseScale.y * (1f + (wave * bobAmplitude));
                    visualRoot.localScale = s;
                },
                Mathf.PI * 2f,
                Mathf.Max(0.05f, bobDuration))
            .SetEase(Ease.Linear)
            .SetLoops(-1, LoopType.Restart);

        _rollTween = DOTween.To(
                () => -rollAmplitude,
                value =>
                {
                    Vector3 e = _baseEuler;
                    e.z += value;
                    visualRoot.localRotation = Quaternion.Euler(e);
                },
                rollAmplitude,
                Mathf.Max(0.05f, bobDuration))
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);
    }

    private void OnDisable()
    {
        KillTweens();
        if (visualRoot != null)
        {
            visualRoot.localScale = _baseScale;
            visualRoot.localRotation = Quaternion.Euler(_baseEuler);
        }
    }

    private void KillTweens()
    {
        _scaleTween?.Kill();
        _rollTween?.Kill();
        _scaleTween = null;
        _rollTween = null;
    }
}
