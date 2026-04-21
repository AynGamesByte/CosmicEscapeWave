using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MobileLookTouchArea : MonoBehaviour // , IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [SerializeField] private MobileController controller;
    [SerializeField] private RectTransform touchRect;

    private bool _dragging;
    private int _activePointerId = int.MinValue;
    private Graphic[] _graphics;

    private void Awake()
    {
        if (touchRect == null)
            touchRect = transform as RectTransform;
    }

    public void SetController(MobileController targetController)
    {
        controller = targetController;
    }

    public bool ContainsScreenPoint(Vector2 screenPoint)
    {
        RectTransform rect = touchRect != null ? touchRect : transform as RectTransform;
        if (rect == null)
            return screenPoint.x >= (Screen.width * 0.5f);

        return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, null);
    }

    public void SetRaycastTargets(bool enabled)
    {
        if (_graphics == null || _graphics.Length == 0)
            _graphics = GetComponentsInChildren<Graphic>(true);

        for (int i = 0; i < _graphics.Length; i++)
        {
            Graphic graphic = _graphics[i];
            if (graphic == null)
                continue;

            graphic.raycastTarget = enabled;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _dragging = true;
        _activePointerId = eventData.pointerId;
    }
    /*
    public void OnDrag(PointerEventData eventData)
    {
        if (!_dragging || eventData.pointerId != _activePointerId)
            return;

        if (controller != null)
            controller.AddLookDelta(eventData.delta);
    }
    */

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != _activePointerId)
            return;

        _dragging = false;
        _activePointerId = int.MinValue;
    }

    private void OnDisable()
    {
        _dragging = false;
        _activePointerId = int.MinValue;
    }
}

