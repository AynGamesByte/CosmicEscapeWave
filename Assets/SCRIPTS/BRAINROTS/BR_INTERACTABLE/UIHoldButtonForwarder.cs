using System;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class UIHoldButtonForwarder : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private Action _onDown;
    private Action _onUp;

    public void Bind(Action onDown, Action onUp)
    {
        _onDown = onDown;
        _onUp = onUp;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _onDown?.Invoke();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _onUp?.Invoke();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _onUp?.Invoke();
    }

    private void OnDisable()
    {
        _onUp?.Invoke();
    }
}