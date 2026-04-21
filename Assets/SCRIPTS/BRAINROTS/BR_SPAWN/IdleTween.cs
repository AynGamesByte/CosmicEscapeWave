using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class IdleTween : MonoBehaviour
{
    private enum RotationAxis
    {
        X,
        Y,
        Z
    }

    private enum PulseTargetMode
    {
        Self,
        ChildrenOnly
    }

    [Header("Rotation")]
    [SerializeField] private float rotateDuration = 6f;
    [SerializeField] private RotationAxis rotationAxis = RotationAxis.Y;
    [SerializeField] private bool startRotationAtZero = false;

    [Header("Scale Pulse")]
    [SerializeField] private PulseTargetMode pulseTargetMode = PulseTargetMode.Self;
    [SerializeField] private float pulseScale = 0.15f;
    [SerializeField] private float pulseDuration = 0.8f;
    [SerializeField] private bool excludeInteractTriggerFromPulse = true;
    [SerializeField] private string interactTriggerChildName = "InteractTrigger";

    private Tween _rotTween;
    private Tween _scaleTween;

    private readonly List<Transform> _pulseTargets = new();
    private readonly List<Vector3> _pulseBaseScales = new();
    private Vector3 _selfBaseScale;
    private bool _useChildPulseTargets;
    private float _currentPulseFactor = 1f;

    private void OnEnable()
    {
        if (startRotationAtZero)
        {
            transform.localRotation = Quaternion.identity;
        }
        else
        {
            float randomAngle = Random.Range(0f, 360f);
            transform.rotation = Quaternion.AngleAxis(randomAngle, GetAxisVector()) * transform.rotation;
        }

        _rotTween = transform
            .DORotate(GetRotationEuler(), rotateDuration, RotateMode.WorldAxisAdd)
            .SetEase(Ease.Linear)
            .SetLoops(-1, LoopType.Restart);

        _currentPulseFactor = 1f;
        CachePulseTargets();
        ApplyPulseScale(_currentPulseFactor);

        _scaleTween = DOTween.To(() => _currentPulseFactor, OnPulseFactorChanged, 1f + pulseScale, pulseDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);
    }

    private void OnDisable()
    {
        _rotTween?.Kill();
        _scaleTween?.Kill();
        _currentPulseFactor = 1f;
        ApplyPulseScale(_currentPulseFactor);
    }

    private void OnTransformChildrenChanged()
    {
        if (!isActiveAndEnabled)
            return;

        RefreshNow();
    }

    public void RefreshNow()
    {
        float pulseFactor = Mathf.Max(1f, _currentPulseFactor);

        // Bring current targets back to their clean base scale before recaching.
        ApplyPulseScale(1f);
        CachePulseTargets();

        _currentPulseFactor = pulseFactor;
        ApplyPulseScale(_currentPulseFactor);
    }

    private void CachePulseTargets()
    {
        _pulseTargets.Clear();
        _pulseBaseScales.Clear();
        _selfBaseScale = transform.localScale;

        if (pulseTargetMode == PulseTargetMode.Self)
        {
            _useChildPulseTargets = false;
            return;
        }

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (!ShouldPulseChild(child))
                continue;

            _pulseTargets.Add(child);
            _pulseBaseScales.Add(child.localScale);
        }

        _useChildPulseTargets = _pulseTargets.Count > 0;
    }

    private bool ShouldPulseChild(Transform child)
    {
        if (child == null)
            return false;

        if (excludeInteractTriggerFromPulse && !string.IsNullOrWhiteSpace(interactTriggerChildName))
        {
            if (string.Equals(child.name, interactTriggerChildName, System.StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private void OnPulseFactorChanged(float factor)
    {
        _currentPulseFactor = factor;
        ApplyPulseScale(factor);
    }

    private void ApplyPulseScale(float factor)
    {
        if (_useChildPulseTargets)
        {
            for (int i = 0; i < _pulseTargets.Count; i++)
            {
                Transform target = _pulseTargets[i];
                if (target == null) continue;
                target.localScale = _pulseBaseScales[i] * factor;
            }
            return;
        }

        transform.localScale = _selfBaseScale * factor;
    }

    private Vector3 GetAxisVector()
    {
        return rotationAxis switch
        {
            RotationAxis.X => Vector3.right,
            RotationAxis.Z => Vector3.forward,
            _ => Vector3.up
        };
    }

    private Vector3 GetRotationEuler()
    {
        return rotationAxis switch
        {
            RotationAxis.X => new Vector3(360f, 0f, 0f),
            RotationAxis.Z => new Vector3(0f, 0f, 360f),
            _ => new Vector3(0f, 360f, 0f)
        };
    }
}
