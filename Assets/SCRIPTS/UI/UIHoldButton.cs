using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class UIHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private float holdSeconds = 1f;
    [SerializeField] private bool useUnscaledTime = true;

    public event Action OnHoldCompleted;

    public float HoldSeconds
    {
        get => holdSeconds;
        set => holdSeconds = Mathf.Max(0.05f, value);
    }

    public bool IsHolding => _holding;
    public float Progress01 => _holding ? Mathf.Clamp01(_timer / Mathf.Max(0.05f, holdSeconds)) : 0f;

    private Button _button;
    private bool _holding;
    private float _timer;

    private void Awake()
    {
        _button = GetComponent<Button>();
        holdSeconds = Mathf.Max(0.05f, holdSeconds);
    }

    private void OnDisable()
    {
        CancelHold();
    }

    private void Update()
    {
        if (!_holding) return;
        if (_button != null && !_button.interactable)
        {
            CancelHold();
            return;
        }

        _timer += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        if (_timer < holdSeconds) return;

        _holding = false;
        _timer = 0f;
        OnHoldCompleted?.Invoke();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!isActiveAndEnabled) return;
        if (_button != null && !_button.interactable) return;

        _holding = true;
        _timer = 0f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        CancelHold();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        CancelHold();
    }

    private void CancelHold()
    {
        _holding = false;
        _timer = 0f;
    }
}
