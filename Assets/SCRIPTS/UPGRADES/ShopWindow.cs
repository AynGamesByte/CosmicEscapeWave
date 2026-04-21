using UnityEngine;
using UnityEngine.UI;

public class ShopWindow : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;

    private void Awake()
    {
        if (panel == null) panel = gameObject;
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
    }

    public void Open()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!UIWindowManager.TryOpen(panel) && panel != null)
            panel.SetActive(true);
    }

    public void Close()
    {
        if (!UIWindowManager.TryClose(panel) && panel != null)
            panel.SetActive(false);
    }
}
