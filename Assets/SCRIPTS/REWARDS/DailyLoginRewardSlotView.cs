using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DailyLoginRewardSlotView : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text dayText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private Button claimButton;
    [SerializeField] private TMP_Text claimButtonText;

    [Header("Optional State Roots")]
    [SerializeField] private GameObject lockedRoot;
    [SerializeField] private GameObject claimableRoot;
    [SerializeField] private GameObject claimedRoot;

    [Header("Fallback Sprites")]
    [SerializeField] private Sprite glassesSprite;
    [SerializeField] private Sprite hatsSprite;
    [SerializeField] private Sprite hairSprite;
    [SerializeField] private Sprite moneySprite;
    [SerializeField] private Sprite gemsSprite;
    [SerializeField] private Sprite shieldPetSprite;
    [SerializeField] private UIRewardFlyAnimator rewardFlyAnimator;

    private readonly AddressableSpriteLoader _iconLoader = new AddressableSpriteLoader();

    private DailyLoginRewardsManager _manager;
    private int _rewardIndex = -1;
    private int _iconRequestVersion;
    private string _currentIconKey = string.Empty;
    private bool _currentIconLoadedFromAddressables;

    private void Awake()
    {
        UiTextUtility.DisableLocalizedOverrides(dayText, titleText, stateText, claimButtonText);
        ApplyFonts();

        if (rewardFlyAnimator == null)
            rewardFlyAnimator = UIRewardFlyAnimator.Instance;
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        ApplyFonts();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
    }

    private void OnDestroy()
    {
        _iconLoader.ReleaseAll();
    }

    public void Bind(DailyLoginRewardsManager manager, int rewardIndex)
    {
        _manager = manager;
        _rewardIndex = rewardIndex;

        if (claimButton != null)
        {
            claimButton.onClick.RemoveAllListeners();
            claimButton.onClick.AddListener(OnClaimClicked);
        }

        Refresh();
    }

    public void Refresh()
    {
        if (_manager == null || _rewardIndex < 0)
            return;

        DailyLoginRewardsManager.RewardSnapshot snapshot = _manager.GetRewardSnapshot(_rewardIndex);
        bool isLocked = !snapshot.IsClaimed && !snapshot.IsClaimable;

        if (dayText != null)
            dayText.text = string.Format(GameLocalization.Tr("daily_rewards.slot.day_format", "Day {0}"), snapshot.DayNumber);

        if (titleText != null)
            titleText.text = FormatRewardTitle(snapshot);

        if (stateText != null)
        {
            if (snapshot.IsClaimed)
                stateText.text = GameLocalization.Tr("daily_rewards.slot.claimed", "Claimed");
            else if (snapshot.IsClaimable)
                stateText.text = string.Empty;
            else if (snapshot.SecondsRemaining > 0)
                stateText.text = DailyLoginRewardsManager.FormatRemainingTime(snapshot.SecondsRemaining);
            else
                stateText.text = string.Empty;
        }

        if (claimButtonText != null)
            claimButtonText.text = GameLocalization.Tr("daily_rewards.slot.claim", "Claim");

        if (claimButton != null)
        {
            claimButton.gameObject.SetActive(snapshot.IsClaimable && !snapshot.IsClaimed);
            claimButton.interactable = snapshot.IsClaimable && !snapshot.IsClaimed;
        }

        if (lockedRoot != null)
            lockedRoot.SetActive(isLocked);

        if (claimableRoot != null)
            claimableRoot.SetActive(snapshot.IsClaimable && !snapshot.IsClaimed);

        if (claimedRoot != null)
            claimedRoot.SetActive(snapshot.IsClaimed);

        RefreshIcon(snapshot);
    }

    private void RefreshIcon(DailyLoginRewardsManager.RewardSnapshot snapshot)
    {
        string iconKey = string.IsNullOrWhiteSpace(snapshot.IconAddressKey)
            ? string.Empty
            : snapshot.IconAddressKey.Trim();

        if (string.Equals(_currentIconKey, iconKey, System.StringComparison.Ordinal) &&
            _currentIconLoadedFromAddressables)
        {
            return;
        }

        _currentIconKey = iconKey;
        _iconRequestVersion++;
        _currentIconLoadedFromAddressables = false;

        if (iconImage != null)
            iconImage.sprite = GetFallbackSprite(snapshot.ResolvedType);

        if (string.IsNullOrWhiteSpace(iconKey))
            return;

        StartCoroutine(LoadIconRoutine(iconKey, _iconRequestVersion, snapshot.ResolvedType));
    }

    private IEnumerator LoadIconRoutine(string iconKey, int requestVersion, DailyLoginRewardsManager.RewardType rewardType)
    {
        Sprite loadedIcon = null;
        yield return _iconLoader.LoadSpriteWithRetry(iconKey, 12, 0.5f, sprite => loadedIcon = sprite);

        if (_iconRequestVersion != requestVersion || iconImage == null)
            yield break;

        _currentIconLoadedFromAddressables = loadedIcon != null;
        iconImage.sprite = loadedIcon != null ? loadedIcon : GetFallbackSprite(rewardType);
    }

    private void OnClaimClicked()
    {
        if (_manager == null || _rewardIndex < 0)
            return;

        DailyLoginRewardsManager.RewardSnapshot snapshot = _manager.GetRewardSnapshot(_rewardIndex);
        if (_manager.TryClaimReward(_rewardIndex))
        {
            TryPlayClaimEffect(snapshot);
            Refresh();
        }
    }

    private string FormatRewardTitle(DailyLoginRewardsManager.RewardSnapshot snapshot)
    {
        return snapshot.ResolvedType switch
        {
            DailyLoginRewardsManager.RewardType.Hair => GameLocalization.Tr("daily_rewards.reward.hair", "Hair"),
            DailyLoginRewardsManager.RewardType.Glasses => GameLocalization.Tr("daily_rewards.reward.glasses", "Glasses"),
            DailyLoginRewardsManager.RewardType.Hats => GameLocalization.Tr("daily_rewards.reward.hat", "Hat"),
            DailyLoginRewardsManager.RewardType.ShieldPet => GameLocalization.Tr("daily_rewards.reward.shield_pet", "Shield Pet"),
            DailyLoginRewardsManager.RewardType.Money => NumberFormatter.FormatCurrency(snapshot.MoneyAmount),
            _ => string.Format(GameLocalization.Tr("daily_rewards.reward.gems_format", "{0} gems"), snapshot.GemsAmount)
        };
    }

    private Sprite GetFallbackSprite(DailyLoginRewardsManager.RewardType rewardType)
    {
        return rewardType switch
        {
            DailyLoginRewardsManager.RewardType.Hair => hairSprite,
            DailyLoginRewardsManager.RewardType.Glasses => glassesSprite,
            DailyLoginRewardsManager.RewardType.Hats => hatsSprite,
            DailyLoginRewardsManager.RewardType.Money => moneySprite,
            DailyLoginRewardsManager.RewardType.ShieldPet => shieldPetSprite,
            _ => gemsSprite
        };
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        Refresh();
    }

    private void TryPlayClaimEffect(DailyLoginRewardsManager.RewardSnapshot snapshot)
    {
        if (rewardFlyAnimator == null)
            rewardFlyAnimator = UIRewardFlyAnimator.Instance;

        if (rewardFlyAnimator == null || iconImage == null || iconImage.sprite == null)
            return;

        RectTransform source = iconImage.rectTransform;
        switch (snapshot.ResolvedType)
        {
            case DailyLoginRewardsManager.RewardType.Hair:
            case DailyLoginRewardsManager.RewardType.Glasses:
            case DailyLoginRewardsManager.RewardType.Hats:
                rewardFlyAnimator.TryPlaySingle(source, UIRewardFlyTargetType.Accessories, iconImage.sprite);
                break;
            case DailyLoginRewardsManager.RewardType.ShieldPet:
                rewardFlyAnimator.TryPlaySingle(source, UIRewardFlyTargetType.Pets, iconImage.sprite);
                break;
            case DailyLoginRewardsManager.RewardType.Money:
                rewardFlyAnimator.TryPlayBurst(source, UIRewardFlyTargetType.Money, iconImage.sprite, 10);
                break;
            default:
                rewardFlyAnimator.TryPlayBurst(source, UIRewardFlyTargetType.Gems, iconImage.sprite, 10);
                break;
        }
    }

    private void ApplyFonts()
    {
        UiTextUtility.ApplyCurrentFonts(dayText, titleText, stateText, claimButtonText);
    }
}
