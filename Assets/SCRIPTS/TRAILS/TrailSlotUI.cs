using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class TrailSlotUI : MonoBehaviour
{
    [SerializeField] private Image bg;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private Image currencyIcon;
    [SerializeField] private GameObject selectedIcon;
    [SerializeField] private Button button;

    [Header("Settings")]
    [SerializeField] private Color normalBgColor = new Color(0.3f, 0.5f, 1f);
    [SerializeField] private Sprite moneyIcon;
    [FormerlySerializedAs("goldIcon")]
    [SerializeField] private Sprite gemsIcon;
    [SerializeField] private GameObject equippedPanel;

    private TrailData data;
    private System.Action<TrailSlotUI> onClicked;

    public TrailData Data => data;

    public void Setup(TrailData trailData, bool isEquipped, bool isOwned, System.Action<TrailSlotUI> clickHandler)
    {
        data = trailData;
        onClicked = clickHandler;

        if (icon != null)
            icon.color = data != null ? data.trailColor : Color.white;

        if (bg != null)
            bg.color = normalBgColor;

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClicked?.Invoke(this));
        }

        GameLocalization.ApplyCurrentFont(priceText);
        SetSelected(false);
        UpdateVisuals(isEquipped, isOwned);
    }

    public void SetSelected(bool selected)
    {
        if (selectedIcon != null)
            selectedIcon.SetActive(selected);
    }

    public void UpdateVisuals(bool isEquipped, bool isOwned)
    {
        GameLocalization.ApplyCurrentFont(priceText);

        if (equippedPanel != null)
            equippedPanel.SetActive(isEquipped);

        if (priceText != null)
        {
            priceText.gameObject.SetActive(!isOwned);
            if (!isOwned && data != null)
                priceText.text = FormatPrice(data);
        }

        if (currencyIcon != null)
        {
            currencyIcon.gameObject.SetActive(!isOwned);
            if (!isOwned && data != null)
                currencyIcon.sprite = data.isGemsCurrency ? gemsIcon : moneyIcon;
        }
    }

    private static string FormatPrice(TrailData trail)
    {
        if (trail == null)
            return string.Empty;

        if (trail.isGemsCurrency)
            return Math.Max(0L, trail.price).ToString(CultureInfo.InvariantCulture);

        return NumberFormatter.FormatCurrency(trail.price);
    }
}
