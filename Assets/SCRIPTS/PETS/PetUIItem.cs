using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PetUIItem : MonoBehaviour
{
    private const int IconLoadAttempts = 12;
    private const float IconRetryDelaySeconds = 0.5f;

    [Header("UI")]
    [SerializeField] private Image icon;
    [SerializeField] private Image bg;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text bonusText;
    [SerializeField] private Button button;

    [Header("Colors")]
    [SerializeField] private Color normalColor = new(0.18f, 0.18f, 0.18f);
    [SerializeField] private Color equippedColor = new(0.25f, 0.45f, 0.25f);
    [SerializeField] private Color selectedColor = new(0.40f, 0.40f, 0.60f);

    private PetData data;
    private PetInventoryUI ui;
    private bool isSelected;
    private int iconRequestVersion;
    private readonly AddressableSpriteLoader iconLoader = new AddressableSpriteLoader();

    public PetData Data => data;

    public void Setup(PetData petData, PetInventoryUI uiRef)
    {
        StopAllCoroutines();
        iconRequestVersion++;
        data = petData != null ? petData.Clone() : null;
        ui = uiRef;
        isSelected = false;

        if (icon != null)
        {
            icon.sprite = null;
            icon.enabled = false;
            icon.preserveAspect = true;
        }

        string iconKey = GetIconKey(data != null ? data.definition : null);
        if (!string.IsNullOrWhiteSpace(iconKey))
            StartCoroutine(LoadIconRoutine(iconKey, iconRequestVersion));

        if (levelText != null)
        {
            levelText.text = data != null
                ? string.Format(GameLocalization.Tr("label.level_short_format", "Lv {0}"), data.Level)
                : string.Empty;
        }

        if (bonusText != null)
        {
            string localizedBonus = data != null ? PetBonusPresentation.FormatShort(data) : string.Empty;
            bonusText.text = localizedBonus;
            bonusText.gameObject.SetActive(!string.IsNullOrWhiteSpace(localizedBonus));
        }

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(OnClick);
        }

        UpdateBg();
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;
        UpdateBg();
    }

    public void RefreshVisualState()
    {
        UpdateBg();
    }

    private void OnDestroy()
    {
        iconLoader.ReleaseAll();
    }

    private void OnClick()
    {
        if (ui != null)
            ui.SelectPet(data);
    }

    private void UpdateBg()
    {
        PetInventory inv = PetInventory.Instance;
        if (bg == null || inv == null)
            return;

        if (isSelected)
            bg.color = selectedColor;
        else if (inv.IsPetEquipped(data))
            bg.color = equippedColor;
        else
            bg.color = normalColor;
    }

    private System.Collections.IEnumerator LoadIconRoutine(string iconKey, int requestVersion)
    {
        Sprite loadedSprite = null;
        yield return iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, sprite => loadedSprite = sprite);

        if (requestVersion != iconRequestVersion || icon == null)
            yield break;

        icon.sprite = loadedSprite;
        icon.enabled = loadedSprite != null;
        icon.preserveAspect = loadedSprite != null;
    }

    private static string GetIconKey(PetDefinition definition)
    {
        return definition != null && !string.IsNullOrWhiteSpace(definition.IconAddressKey)
            ? definition.IconAddressKey.Trim()
            : string.Empty;
    }
}
