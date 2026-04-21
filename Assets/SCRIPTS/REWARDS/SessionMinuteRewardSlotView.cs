using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SessionMinuteRewardSlotView : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text timerText;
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
    [SerializeField] private Sprite gemsSprite;
    [SerializeField] private Sprite petSprite;
    [SerializeField] private UIRewardFlyAnimator rewardFlyAnimator;

    private readonly AddressableSpriteLoader _iconLoader = new AddressableSpriteLoader();

    private SessionMinuteRewardsManager _manager;
    private int _rewardIndex = -1;
    private int _iconRequestVersion;
    private string _currentIconKey = string.Empty;
    private bool _currentIconLoadedFromAddressables;

    private void Awake()
    {
        UiTextUtility.DisableLocalizedOverrides(titleText, timerText, claimButtonText);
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

    public void Bind(SessionMinuteRewardsManager manager, int rewardIndex)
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

        SessionMinuteRewardsManager.RewardSnapshot snapshot = _manager.GetRewardSnapshot(_rewardIndex);
        bool isLocked = !snapshot.IsClaimed && !snapshot.IsClaimable;

        if (titleText != null)
            titleText.text = FormatRewardTitle(snapshot);

        if (timerText != null)
        {
            if (snapshot.IsClaimed)
                timerText.text = GameLocalization.Tr("session_rewards.slot.claimed", "Claimed");
            else if (snapshot.IsClaimable)
                timerText.text = string.Empty;
            else
                timerText.text = SessionMinuteRewardsManager.FormatRemainingTime(snapshot.SecondsRemaining);
        }

        if (claimButtonText != null)
            claimButtonText.text = GameLocalization.Tr("session_rewards.slot.claim", "Claim");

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

    private void RefreshIcon(SessionMinuteRewardsManager.RewardSnapshot snapshot)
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

    private IEnumerator LoadIconRoutine(string iconKey, int requestVersion, SessionMinuteRewardsManager.RewardType rewardType)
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

        SessionMinuteRewardsManager.RewardSnapshot snapshot = _manager.GetRewardSnapshot(_rewardIndex);
        if (_manager.TryClaimReward(_rewardIndex))
        {
            TryPlayClaimEffect(snapshot);
            Refresh();
        }
    }

    private string FormatRewardTitle(SessionMinuteRewardsManager.RewardSnapshot snapshot)
    {
        switch (snapshot.ResolvedType)
        {
            case SessionMinuteRewardsManager.RewardType.Glasses:
                return GameLocalization.Tr("session_rewards.reward.glasses", "Glasses");
            case SessionMinuteRewardsManager.RewardType.Hats:
                return GameLocalization.Tr("session_rewards.reward.hat", "Hat");
            case SessionMinuteRewardsManager.RewardType.Hair:
                return GameLocalization.Tr("session_rewards.reward.hair", "Hair");
            case SessionMinuteRewardsManager.RewardType.Pet:
                return GameLocalization.Tr("session_rewards.reward.pet", "Pet");
            default:
                string format = GameLocalization.Tr("session_rewards.reward.gems_format", "{0} gems");
                return string.Format(format, snapshot.GemsAmount);
        }
    }

    private Sprite GetFallbackSprite(SessionMinuteRewardsManager.RewardType rewardType)
    {
        return rewardType switch
        {
            SessionMinuteRewardsManager.RewardType.Glasses => glassesSprite,
            SessionMinuteRewardsManager.RewardType.Hats => hatsSprite,
            SessionMinuteRewardsManager.RewardType.Hair => hairSprite,
            SessionMinuteRewardsManager.RewardType.Pet => petSprite,
            _ => gemsSprite
        };
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        Refresh();
    }

    private void TryPlayClaimEffect(SessionMinuteRewardsManager.RewardSnapshot snapshot)
    {
        if (rewardFlyAnimator == null)
            rewardFlyAnimator = UIRewardFlyAnimator.Instance;

        if (rewardFlyAnimator == null || iconImage == null || iconImage.sprite == null)
            return;

        RectTransform source = iconImage.rectTransform;
        switch (snapshot.ResolvedType)
        {
            case SessionMinuteRewardsManager.RewardType.Glasses:
            case SessionMinuteRewardsManager.RewardType.Hats:
            case SessionMinuteRewardsManager.RewardType.Hair:
                rewardFlyAnimator.TryPlaySingle(source, UIRewardFlyTargetType.Accessories, iconImage.sprite);
                break;
            case SessionMinuteRewardsManager.RewardType.Pet:
                rewardFlyAnimator.TryPlaySingle(source, UIRewardFlyTargetType.Pets, iconImage.sprite);
                break;
            default:
                rewardFlyAnimator.TryPlayBurst(source, UIRewardFlyTargetType.Gems, iconImage.sprite, 10);
                break;
        }
    }

    private void ApplyFonts()
    {
        UiTextUtility.ApplyCurrentFonts(titleText, timerText, claimButtonText);
    }
}
