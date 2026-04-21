using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public sealed class ShopItemView : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private Image clickTargetGraphic;
    [SerializeField] private GameObject lockRoot;
    [SerializeField] private GameObject equippedRoot;
    [FormerlySerializedAs("ownedCheck")]
    [SerializeField] private Image equippedCheckLegacy;
    [SerializeField] private GameObject selectedRoot;

    public bool HasIcon => iconImage != null && iconImage.sprite != null;

    private void Awake()
    {
        EnsureClickTargetGraphic();
    }

    public void Bind(Sprite icon, bool owned, bool equipped, bool selected, Action onClick)
    {
        SetIcon(icon);
        BindState(owned, equipped, selected, onClick);
    }

    public void SetIcon(Sprite icon)
    {
        EnsureClickTargetGraphic();

        if (iconImage)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
        }
    }

    public void BindState(bool owned, bool equipped, bool selected, Action onClick)
    {
        if (lockRoot) lockRoot.SetActive(!owned);
        if (equippedRoot) equippedRoot.SetActive(equipped);
        if (equippedCheckLegacy && equippedRoot == null) equippedCheckLegacy.enabled = equipped;
        if (selectedRoot) selectedRoot.SetActive(selected);

        if (button)
        {
            button.onClick.RemoveAllListeners();
            if (onClick != null)
                button.onClick.AddListener(() => onClick());
        }
    }

    private void EnsureClickTargetGraphic()
    {
        if (button == null)
            return;

        if (clickTargetGraphic == null)
        {
            Transform bgTransform = transform.Find("BG");
            if (bgTransform != null)
                clickTargetGraphic = bgTransform.GetComponent<Image>();
        }

        if (clickTargetGraphic != null)
        {
            clickTargetGraphic.raycastTarget = true;

            if (button.targetGraphic == null || button.targetGraphic == iconImage)
                button.targetGraphic = clickTargetGraphic;
        }
    }
}
