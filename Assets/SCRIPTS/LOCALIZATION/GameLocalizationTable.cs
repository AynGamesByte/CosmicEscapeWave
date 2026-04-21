using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "WaveGame/Localization/Table", fileName = "GameLocalizationTable")]
public class GameLocalizationTable : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string key;
        [TextArea] public string ru;
        [TextArea] public string en;
    }

    [SerializeField] private Entry[] entries = Array.Empty<Entry>();

    private Dictionary<string, int> _indexByKey;

    public bool TryGet(string key, GameLanguage language, out string value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(key))
            return false;

        EnsureIndex();
        if (_indexByKey == null || !_indexByKey.TryGetValue(key, out int index))
            return false;

        Entry entry = entries[index];
        string localized = language == GameLanguage.Russian ? entry.ru : entry.en;
        if (string.IsNullOrEmpty(localized))
            return false;

        value = localized;
        return true;
    }

    public bool HasKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        EnsureIndex();
        return _indexByKey != null && _indexByKey.ContainsKey(key);
    }

    private void EnsureIndex()
    {
        if (_indexByKey != null)
            return;

        _indexByKey = new Dictionary<string, int>(StringComparer.Ordinal);
        if (entries == null)
            return;

        for (int i = 0; i < entries.Length; i++)
        {
            string key = entries[i].key;
            if (string.IsNullOrWhiteSpace(key))
                continue;
            if (_indexByKey.ContainsKey(key))
                continue;

            _indexByKey.Add(key, i);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        _indexByKey = null;
    }
#endif
}
