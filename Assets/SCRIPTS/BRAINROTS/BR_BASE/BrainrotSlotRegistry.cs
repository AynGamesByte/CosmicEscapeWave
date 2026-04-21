using System;
using System.Collections.Generic;

public static class BrainrotSlotRegistry
{
    private static readonly List<BrainrotSlot> Slots = new();
    private static readonly HashSet<BrainrotSlot> SlotSet = new();

    public static IReadOnlyList<BrainrotSlot> All => Slots;
    public static event Action<BrainrotSlot> Registered;
    public static event Action<BrainrotSlot> Unregistered;

    public static void Register(BrainrotSlot slot)
    {
        if (slot == null) return;
        if (!SlotSet.Add(slot)) return;
        Slots.Add(slot);
        Registered?.Invoke(slot);
    }

    public static void Unregister(BrainrotSlot slot)
    {
        if (slot == null) return;
        if (!SlotSet.Remove(slot)) return;
        Slots.Remove(slot);
        Unregistered?.Invoke(slot);
    }
}
