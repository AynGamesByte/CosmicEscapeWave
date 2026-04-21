using UnityEngine;

[DisallowMultipleComponent]
public sealed class MoneyCollectFeedbackService : MonoBehaviour
{
    private static readonly Color DefaultTextColor = new(0.47f, 1f, 0.47f, 1f);
    private static readonly Vector3 DefaultWorldTextOffset = new(0f, 3f, 0f);

    private static MoneyCollectFeedbackService _instance;

    [Header("Links")]
    [SerializeField] private WorldFloatingTextAnimator floatingTextAnimator;
    [SerializeField] private UIRewardFlyAnimator rewardFlyAnimator;

    [Header("Feedback")]
    [SerializeField] private Color amountTextColor = new(0.47f, 1f, 0.47f, 1f);
    [SerializeField] private Vector3 worldTextOffset = new(0f, 3f, 0f);
    [SerializeField] private int burstIconCount = 10;
    [SerializeField] private bool spawnFlyFromScreenCenter = true;

    public static void Play(BrainrotSlot slot, PlayerInteractor player, long amount)
    {
        if (amount <= 0)
            return;

        MoneyCollectFeedbackService service = _instance != null
            ? _instance
            : SceneObjectLookup.FindSceneObjectIncludingInactive<MoneyCollectFeedbackService>();

        if (service != null)
        {
            service.PlayInternal(slot, player, amount);
            return;
        }

        PlayFallback(slot, player, amount);
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            enabled = false;
            return;
        }

        _instance = this;
        ResolveReferences();
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void PlayInternal(BrainrotSlot slot, PlayerInteractor player, long amount)
    {
        ResolveReferences();
        PlayFeedback(slot, player, amount, floatingTextAnimator, rewardFlyAnimator, amountTextColor, worldTextOffset, burstIconCount, spawnFlyFromScreenCenter);
    }

    private void ResolveReferences()
    {
        if (floatingTextAnimator == null)
            floatingTextAnimator = WorldFloatingTextAnimator.Instance != null
                ? WorldFloatingTextAnimator.Instance
                : SceneObjectLookup.FindSceneObjectIncludingInactive<WorldFloatingTextAnimator>();

        if (rewardFlyAnimator == null)
            rewardFlyAnimator = UIRewardFlyAnimator.Instance != null
                ? UIRewardFlyAnimator.Instance
                : SceneObjectLookup.FindSceneObjectIncludingInactive<UIRewardFlyAnimator>();
    }

    private static void PlayFallback(BrainrotSlot slot, PlayerInteractor player, long amount)
    {
        WorldFloatingTextAnimator floating = WorldFloatingTextAnimator.Instance != null
            ? WorldFloatingTextAnimator.Instance
            : SceneObjectLookup.FindSceneObjectIncludingInactive<WorldFloatingTextAnimator>();
        UIRewardFlyAnimator rewardFly = UIRewardFlyAnimator.Instance != null
            ? UIRewardFlyAnimator.Instance
            : SceneObjectLookup.FindSceneObjectIncludingInactive<UIRewardFlyAnimator>();

        PlayFeedback(slot, player, amount, floating, rewardFly, DefaultTextColor, DefaultWorldTextOffset, 10, true);
    }

    private static void PlayFeedback(
        BrainrotSlot slot,
        PlayerInteractor player,
        long amount,
        WorldFloatingTextAnimator floating,
        UIRewardFlyAnimator rewardFly,
        Color textColor,
        Vector3 textOffset,
        int burstCount,
        bool spawnFlyFromScreenCenter)
    {
        string amountText = "+" + NumberFormatter.FormatAmount(amount);
        if (floating != null)
            floating.TryPlay(ResolveWorldPosition(slot, player) + textOffset, amountText, textColor);

        if (rewardFly != null)
        {
            if (spawnFlyFromScreenCenter)
                rewardFly.TryPlayBurstDefaultFromCanvasCenter(UIRewardFlyTargetType.Money, burstCount);
            else
                rewardFly.TryPlayBurstDefault(null, UIRewardFlyTargetType.Money, burstCount);
        }

        if (slot != null)
            slot.PlayCollectVisualFeedback();
    }

    private static Vector3 ResolveWorldPosition(BrainrotSlot slot, PlayerInteractor player)
    {
        if (player != null)
            return player.transform.position;

        return slot != null ? slot.GetCollectFeedbackWorldPosition() : Vector3.zero;
    }
}
