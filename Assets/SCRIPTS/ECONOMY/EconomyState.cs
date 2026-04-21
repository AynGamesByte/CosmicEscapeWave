using System;
using System.Collections.Generic;

[Serializable]
public class EconomyState
{
    [Serializable]
    public struct Entry
    {
        public string id;
        public long amount;
    }

    public List<Entry> entries = new();
}
