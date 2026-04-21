using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed class PlayerOnboardingTutorial : MonoBehaviour
{
    private enum TutorialStep
    {
        PickupBrainrot = 0,
        PlaceBrainrot = 1,
        EarnMoney = 2,
        UpgradeSpeed = 3,
        Completed = 4
    }

    [Header("Links")]
    [SerializeField] private Transform player;
    [SerializeField] private BrainrotCarrier carrier;
    [SerializeField] private TutorialArrowGuide arrowGuide;
    [SerializeField] private TMP_Text questText;
    [SerializeField] private GameObject questRoot;
    [SerializeField] private UpgradeComponent speedUpgrade;
    [SerializeField] private Transform upgradeShopTarget;

    [Header("Economy")]
    [SerializeField] private string moneyCurrencyId = "money";
    [SerializeField] private long moneyGoal = 250;

    [Header("Localization Keys")]
    [SerializeField] private string questPickupKey = "tutorial.quest.pickup";
    [SerializeField] private string questPlaceKey = "tutorial.quest.place";
    [SerializeField] private string questMoneyKey = "tutorial.quest.money";
    [SerializeField] private string questUpgradeSpeedKey = "tutorial.quest.upgrade_speed";

    private TutorialStep _step = TutorialStep.PickupBrainrot;
    private bool _active;
    private BrainrotSlot _trackedMoneySlot;
    private int _speedLevelAtUpgradeStepStart;
    private readonly HashSet<BrainrotSlot> _observedSlots = new();
    private EconomyService _economy;

    private void Awake()
    {
        if (player == null)
            player = transform;

        if (carrier == null)
            carrier = GetComponentInParent<BrainrotCarrier>();

        if (carrier == null)
            carrier = GetComponentInChildren<BrainrotCarrier>(true);

        if (arrowGuide != null && player != null)
            arrowGuide.SetPlayer(player);
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        EconomyBootstrap.OnInitialized += OnEconomyInitialized;
        BrainrotSlotRegistry.Registered += OnSlotRegistered;
        BrainrotSlotRegistry.Unregistered += OnSlotUnregistered;
        BrainrotPickableRegistry.Registered += OnPickableRegistryChanged;
        BrainrotPickableRegistry.Unregistered += OnPickableRegistryChanged;

        if (carrier != null)
            carrier.OnChanged += OnCarrierChanged;

        if (speedUpgrade != null)
            speedUpgrade.OnChanged += OnSpeedUpgradeChanged;

        SubscribeExistingSlots();
        BindEconomy(EconomyBootstrap.I);
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
        EconomyBootstrap.OnInitialized -= OnEconomyInitialized;
        BrainrotSlotRegistry.Registered -= OnSlotRegistered;
        BrainrotSlotRegistry.Unregistered -= OnSlotUnregistered;
        BrainrotPickableRegistry.Registered -= OnPickableRegistryChanged;
        BrainrotPickableRegistry.Unregistered -= OnPickableRegistryChanged;

        if (carrier != null)
            carrier.OnChanged -= OnCarrierChanged;

        if (speedUpgrade != null)
            speedUpgrade.OnChanged -= OnSpeedUpgradeChanged;

        UnsubscribeAllSlots();
        UnbindEconomy();
    }

    private IEnumerator Start()
    {
        yield return null; // Wait one frame so SaveManager can apply loaded economy.
        InitializeTutorial();
    }

    [ContextMenu("Tutorial/Reset Progress")]
    public void ResetProgress()
    {
        if (Application.isPlaying)
            RestartNow();
    }

    [ContextMenu("Tutorial/Mark Completed")]
    public void CompleteNow()
    {
        _step = TutorialStep.Completed;
        DisableTutorialVisuals();
        _active = false;
    }

    private void InitializeTutorial()
    {
        if (HasPlayerProgress())
        {
            DisableTutorialVisuals();
            return;
        }

        _step = TutorialStep.PickupBrainrot;
        _trackedMoneySlot = null;
        _speedLevelAtUpgradeStepStart = 0;
        _active = true;

        if (arrowGuide != null)
            arrowGuide.gameObject.SetActive(true);

        SetQuestVisible(true);
        RefreshQuestText();
        AdvanceByGameState();
        RefreshArrowTarget();
    }

    private void AdvanceByGameState()
    {
        switch (_step)
        {
            case TutorialStep.PickupBrainrot:
                if (carrier != null && carrier.HasBrainrot)
                    SetStep(TutorialStep.PlaceBrainrot);
                break;

            case TutorialStep.PlaceBrainrot:
                if (TryFindNearestPlayerOwnedSlotWithBrainrot(out BrainrotSlot filledSlot))
                {
                    _trackedMoneySlot = filledSlot;
                    SetStep(TutorialStep.EarnMoney);
                }
                break;

            case TutorialStep.EarnMoney:
                if (_trackedMoneySlot == null)
                    TryFindNearestPlayerOwnedSlotWithBrainrot(out _trackedMoneySlot);

                if (EconomyBootstrap.I != null && EconomyBootstrap.I.Get(moneyCurrencyId) >= moneyGoal)
                    SetStep(TutorialStep.UpgradeSpeed);
                break;

            case TutorialStep.UpgradeSpeed:
                ResolveSpeedUpgrade();
                if (speedUpgrade != null && speedUpgrade.Level > _speedLevelAtUpgradeStepStart)
                    CompleteTutorial();
                break;
        }
    }

    private void SetStep(TutorialStep nextStep)
    {
        if (_step == nextStep)
            return;

        _step = nextStep;

        if (_step == TutorialStep.UpgradeSpeed)
        {
            _speedLevelAtUpgradeStepStart = GetSpeedLevel();
            ResolveSpeedUpgrade();
        }

        RefreshQuestText();
        RefreshArrowTarget();
    }

    private void CompleteTutorial()
    {
        _step = TutorialStep.Completed;
        _active = false;
        DisableTutorialVisuals();
    }

    private void RefreshQuestText()
    {
        if (questText == null)
            return;

        GameLocalization.ApplyCurrentFont(questText);

        string text = BuildQuestText();
        questText.text = text;
    }

    private string BuildQuestText()
    {
        switch (_step)
        {
            case TutorialStep.PickupBrainrot:
                return GameLocalization.Tr(questPickupKey, "Pick up a brainrot");

            case TutorialStep.PlaceBrainrot:
                return GameLocalization.Tr(questPlaceKey, "Place brainrot");

            case TutorialStep.EarnMoney:
            {
                string goalText = NumberFormatter.FormatCurrency(moneyGoal);
                string format = GameLocalization.Tr(questMoneyKey, "Collect {0}");
                return SafeFormat(format, goalText);
            }

            case TutorialStep.UpgradeSpeed:
                return GameLocalization.Tr(questUpgradeSpeedKey, "Upgrade speed");
        }

        return string.Empty;
    }

    private static string SafeFormat(string format, object arg0)
    {
        if (string.IsNullOrWhiteSpace(format))
            return string.Empty;

        try
        {
            return string.Format(format, arg0);
        }
        catch
        {
            return format;
        }
    }

    private void RefreshArrowTarget()
    {
        if (arrowGuide == null)
            return;

        arrowGuide.SetTarget(ResolveArrowTarget());
    }

    private Transform ResolveArrowTarget()
    {
        switch (_step)
        {
            case TutorialStep.PickupBrainrot:
                return FindNearestPickableTransform();

            case TutorialStep.PlaceBrainrot:
            {
                BrainrotSlot slot = FindNearestPlayerOwnedSlot(preferEmpty: true, preferWithBrainrot: false);
                return slot != null ? slot.transform : null;
            }

            case TutorialStep.EarnMoney:
                if (_trackedMoneySlot != null)
                    return _trackedMoneySlot.transform;
                return null;

            case TutorialStep.UpgradeSpeed:
                return ResolveUpgradeShopTarget();
        }

        return null;
    }

    private Transform FindNearestPickableTransform()
    {
        var pickables = BrainrotPickableRegistry.All;
        if (pickables == null || pickables.Count == 0)
            return null;

        Vector3 from = GetPlayerPosition();
        BrainrotPickable best = null;
        float bestSqr = float.MaxValue;

        for (int i = 0; i < pickables.Count; i++)
        {
            BrainrotPickable pickable = pickables[i];
            if (pickable == null || !pickable.gameObject.activeInHierarchy)
                continue;

            float sqr = (pickable.transform.position - from).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = pickable;
            }
        }

        return best != null ? best.transform : null;
    }

    private BrainrotSlot FindNearestPlayerOwnedSlot(bool preferEmpty, bool preferWithBrainrot)
    {
        Vector3 from = GetPlayerPosition();

        BrainrotSlot bestPreferred = null;
        float bestPreferredSqr = float.MaxValue;

        BrainrotSlot bestAny = null;
        float bestAnySqr = float.MaxValue;

        var allSlots = BrainrotSlotRegistry.All;
        for (int i = 0; i < allSlots.Count; i++)
        {
            BrainrotSlot slot = allSlots[i];
            if (slot == null || !slot.IsPlayerOwned || !slot.gameObject.activeInHierarchy)
                continue;

            float sqr = (slot.transform.position - from).sqrMagnitude;
            if (sqr < bestAnySqr)
            {
                bestAnySqr = sqr;
                bestAny = slot;
            }

            bool preferred = true;
            if (preferEmpty)
                preferred = !slot.HasBrainrot;
            else if (preferWithBrainrot)
                preferred = slot.HasBrainrot;

            if (!preferred)
                continue;

            if (sqr < bestPreferredSqr)
            {
                bestPreferredSqr = sqr;
                bestPreferred = slot;
            }
        }

        return bestPreferred != null ? bestPreferred : bestAny;
    }

    private bool TryFindNearestPlayerOwnedSlotWithBrainrot(out BrainrotSlot slot)
    {
        slot = FindNearestPlayerOwnedSlot(preferEmpty: false, preferWithBrainrot: true);
        return slot != null && slot.HasBrainrot;
    }

    private Transform ResolveUpgradeShopTarget()
    {
        if (upgradeShopTarget != null)
            return upgradeShopTarget;

        if (upgradeShopTarget == null && speedUpgrade != null)
            upgradeShopTarget = speedUpgrade.transform;

        return upgradeShopTarget;
    }

    private void ResolveSpeedUpgrade()
    {
        // Assigned manually in inspector.
    }

    private int GetSpeedLevel()
    {
        return speedUpgrade != null ? speedUpgrade.Level : 0;
    }

    private bool HasPlayerProgress()
    {
        if (EconomyBootstrap.I == null)
            return false;

        return EconomyBootstrap.I.Get(moneyCurrencyId) > 0;
    }

    private Vector3 GetPlayerPosition()
    {
        return player != null ? player.position : transform.position;
    }

    private void DisableTutorialVisuals()
    {
        SetQuestVisible(false);
        if (arrowGuide != null)
        {
            arrowGuide.ClearTarget();
            arrowGuide.gameObject.SetActive(false);
        }
    }

    private void SetQuestVisible(bool visible)
    {
        if (questRoot != null)
        {
            questRoot.SetActive(visible);

            CanvasGroup canvasGroup = questRoot.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = visible ? 1f : 0f;
                canvasGroup.interactable = visible;
                canvasGroup.blocksRaycasts = visible;
            }

            return;
        }

        if (questText != null)
            questText.gameObject.SetActive(visible);
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        if (!_active)
            return;

        RefreshQuestText();
    }

    private void OnCarrierChanged()
    {
        if (!_active)
            return;

        AdvanceByGameState();

        if (_active && (_step == TutorialStep.PickupBrainrot || _step == TutorialStep.PlaceBrainrot))
            RefreshArrowTarget();
    }

    private void OnSpeedUpgradeChanged()
    {
        if (!_active || _step != TutorialStep.UpgradeSpeed)
            return;

        ResolveSpeedUpgrade();
        AdvanceByGameState();
    }

    private void OnEconomyInitialized(EconomyService economy)
    {
        BindEconomy(economy);
    }

    private void OnBalanceChanged(BalanceChanged change)
    {
        if (!_active)
            return;

        if (!string.Equals(change.Id, moneyCurrencyId, System.StringComparison.OrdinalIgnoreCase))
            return;

        if (_step == TutorialStep.EarnMoney || _step == TutorialStep.UpgradeSpeed)
            AdvanceByGameState();
    }

    private void OnSlotRegistered(BrainrotSlot slot)
    {
        SubscribeSlot(slot);
        HandleSlotStateChanged(slot);
    }

    private void OnSlotUnregistered(BrainrotSlot slot)
    {
        UnsubscribeSlot(slot);
        HandleSlotStateChanged(slot);
    }

    private void OnSlotChanged()
    {
        HandleSlotStateChanged(null);
    }

    private void HandleSlotStateChanged(BrainrotSlot changedSlot)
    {
        if (!_active)
            return;

        if (changedSlot == _trackedMoneySlot && !IsValidTrackedMoneySlot(_trackedMoneySlot))
            _trackedMoneySlot = null;

        if (_trackedMoneySlot != null && !IsValidTrackedMoneySlot(_trackedMoneySlot))
            _trackedMoneySlot = null;

        if (_step == TutorialStep.PlaceBrainrot || _step == TutorialStep.EarnMoney)
        {
            AdvanceByGameState();

            if (_active && (_step == TutorialStep.PlaceBrainrot || _step == TutorialStep.EarnMoney))
                RefreshArrowTarget();
        }
    }

    private void OnPickableRegistryChanged(BrainrotPickable _)
    {
        if (!_active || _step != TutorialStep.PickupBrainrot)
            return;

        RefreshArrowTarget();
    }

    private void BindEconomy(EconomyService economy)
    {
        if (ReferenceEquals(_economy, economy))
            return;

        UnbindEconomy();
        _economy = economy;

        if (_economy != null)
            _economy.OnBalanceChanged += OnBalanceChanged;
    }

    private void UnbindEconomy()
    {
        if (_economy == null)
            return;

        _economy.OnBalanceChanged -= OnBalanceChanged;
        _economy = null;
    }

    private void SubscribeExistingSlots()
    {
        var allSlots = BrainrotSlotRegistry.All;
        for (int i = 0; i < allSlots.Count; i++)
            SubscribeSlot(allSlots[i]);
    }

    private void SubscribeSlot(BrainrotSlot slot)
    {
        if (slot == null || !_observedSlots.Add(slot))
            return;

        slot.OnChanged += OnSlotChanged;
    }

    private void UnsubscribeSlot(BrainrotSlot slot)
    {
        if (slot == null || !_observedSlots.Remove(slot))
            return;

        slot.OnChanged -= OnSlotChanged;
    }

    private void UnsubscribeAllSlots()
    {
        foreach (BrainrotSlot slot in _observedSlots)
        {
            if (slot != null)
                slot.OnChanged -= OnSlotChanged;
        }

        _observedSlots.Clear();
    }

    private static bool IsValidTrackedMoneySlot(BrainrotSlot slot)
    {
        return slot != null &&
               slot.IsPlayerOwned &&
               slot.HasBrainrot &&
               slot.gameObject.activeInHierarchy;
    }

    private void RestartNow()
    {
        _step = TutorialStep.PickupBrainrot;
        _active = false;
        _trackedMoneySlot = null;
        _speedLevelAtUpgradeStepStart = 0;
        InitializeTutorial();
    }
}
