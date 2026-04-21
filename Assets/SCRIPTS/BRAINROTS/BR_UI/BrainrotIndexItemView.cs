using UnityEngine;
using UnityEngine.UI;

public sealed class BrainrotIndexItemView : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;

    [Header("Icon Colors")]
    [SerializeField] private Color discoveredColor = Color.white;
    [SerializeField] private Color hiddenColor = Color.black;

    public void Bind(Sprite icon, bool discovered)
    {
        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
            SetDiscovered(discovered);
        }

        if (button != null)
            button.onClick.RemoveAllListeners();
    }

    public void SetDiscovered(bool discovered)
    {
        if (iconImage == null)
            return;

        iconImage.color = discovered ? discoveredColor : hiddenColor;
    }
}
