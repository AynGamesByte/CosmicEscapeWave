using System;
using System.Collections.Generic;

public static class BrainrotPickableRegistry
{
    private static readonly List<BrainrotPickable> Pickables = new();
    private static readonly HashSet<BrainrotPickable> PickableSet = new();

    public static IReadOnlyList<BrainrotPickable> All => Pickables;
    public static event Action<BrainrotPickable> Registered;
    public static event Action<BrainrotPickable> Unregistered;

    public static void Register(BrainrotPickable pickable)
    {
        if (pickable == null) return;
        if (!PickableSet.Add(pickable)) return;
        Pickables.Add(pickable);
        Registered?.Invoke(pickable);
    }

    public static void Unregister(BrainrotPickable pickable)
    {
        if (pickable == null) return;
        if (!PickableSet.Remove(pickable)) return;
        Pickables.Remove(pickable);
        Unregistered?.Invoke(pickable);
    }
}
