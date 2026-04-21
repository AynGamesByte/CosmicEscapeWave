using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "WaveGame/Brainrots/Brainrot Database")]
public class BrainrotDatabase : ScriptableObject
{
    public List<BrainrotDefinition> brainrots = new();
    public List<BrainrotModDefinition> mods = new();

    private Dictionary<string, BrainrotDefinition> _brainrotById;
    private Dictionary<string, BrainrotModDefinition> _modById;
    private bool _cacheDirty = true;

    public void Warmup()
    {
        _brainrotById ??= new Dictionary<string, BrainrotDefinition>(256);
        _modById ??= new Dictionary<string, BrainrotModDefinition>(256);
        if (!_cacheDirty)
            return;

        _brainrotById.Clear();
        _modById.Clear();

        foreach (var b in brainrots)
        {
            if (!b) continue;

            string key = NormalizeKey(b.id);
            if (string.IsNullOrEmpty(key)) continue;

            _brainrotById[key] = b;
        }

        foreach (var m in mods)
        {
            if (!m) continue;

            string key = NormalizeKey(m.id);
            if (string.IsNullOrEmpty(key))
                key = NormalizeKey(m.name);

            if (string.IsNullOrEmpty(key)) continue;

            _modById[key] = m;
        }

        _cacheDirty = false;
    }

    public BrainrotDefinition GetBrainrot(string id)
    {
        if (_brainrotById == null || _cacheDirty) Warmup();

        string key = NormalizeKey(id);
        return (key != null && _brainrotById.TryGetValue(key, out var d)) ? d : null;
    }

    public BrainrotModDefinition GetMod(string id)
    {
        if (_modById == null || _cacheDirty) Warmup();

        string key = NormalizeKey(id);
        return (key != null && _modById.TryGetValue(key, out var d)) ? d : null;
    }

    public void GetByRarity(BrainrotRarity rarity, List<BrainrotDefinition> result)
    {
        result.Clear();
        foreach (var b in brainrots)
            if (b && b.rarity == rarity)
                result.Add(b);
    }

    private static string NormalizeKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.Trim().ToLowerInvariant();
    }

    private void OnEnable()
    {
        _cacheDirty = true;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        _cacheDirty = true;
    }
#endif
}
