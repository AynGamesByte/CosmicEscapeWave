using System;
using UnityEngine;

public sealed class BaseOwnership : MonoBehaviour
{
    [Header("State")]
    [SerializeField] private bool isPlayerBase = true;

    [Header("Objects")]
    [SerializeField] private GameObject[] playerOnlyObjects;
    [SerializeField] private GameObject[] botOnlyObjects;

    [Header("Auto Apply")]
    [SerializeField] private bool applyToChildSlots = true;
    [SerializeField] private bool toggleBaseUpgradeButtons = true;
    [SerializeField] private bool toggleCollectTriggers = true;

    public bool IsPlayerBase => isPlayerBase;

    public event Action<bool> PlayerBaseStateChanged;

    private void Awake()
    {
        ApplyState();
    }

    public void SetPlayerBase(bool value)
    {
        if (isPlayerBase == value)
        {
            ApplyState();
            return;
        }

        isPlayerBase = value;
        ApplyState();
    }

    [ContextMenu("Apply Ownership State")]
    public void ApplyState()
    {
        SetObjectsActive(playerOnlyObjects, isPlayerBase);
        SetObjectsActive(botOnlyObjects, !isPlayerBase);

        if (toggleBaseUpgradeButtons)
        {
            var upgradeButtons = GetComponentsInChildren<BaseUpgradeButton>(true);
            for (int i = 0; i < upgradeButtons.Length; i++)
            {
                var btn = upgradeButtons[i];
                if (btn == null) continue;
                btn.ApplyOwnershipVisibility(isPlayerBase);
            }
        }

        if (applyToChildSlots)
        {
            var slots = GetComponentsInChildren<BrainrotSlot>(true);
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;
                slot.SetPlayerOwned(isPlayerBase);
            }
        }

        if (toggleCollectTriggers)
        {
            var collectTriggers = GetComponentsInChildren<BrainrotSlotCollectTrigger>(true);
            for (int i = 0; i < collectTriggers.Length; i++)
            {
                var trigger = collectTriggers[i];
                if (trigger == null) continue;

                trigger.enabled = isPlayerBase;

                var c = trigger.GetComponent<Collider>();
                if (c != null)
                    c.enabled = isPlayerBase;
            }
        }

        PlayerBaseStateChanged?.Invoke(isPlayerBase);
    }

    private static void SetObjectsActive(GameObject[] objects, bool active)
    {
        if (objects == null) return;

        for (int i = 0; i < objects.Length; i++)
        {
            var go = objects[i];
            if (go == null) continue;
            go.SetActive(active);
        }
    }
}
