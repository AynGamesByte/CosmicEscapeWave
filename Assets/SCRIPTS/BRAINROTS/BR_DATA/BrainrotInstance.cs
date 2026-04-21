using System;
using UnityEngine;

[Serializable]
public class BrainrotInstance
{
    public string instanceId;    // уникальность конкретного экземпляра
    public string definitionId;  // ссылка на SO через id
    public string modId;         // может быть пустой

    public int level = 1;
    public double storedMoney = 0;

    public BrainrotInstance(string definitionId, string modId)
    {
        this.instanceId = Guid.NewGuid().ToString("N");
        this.definitionId = definitionId;
        this.modId = modId;
        this.level = 1;
        this.storedMoney = 0;
    }
}
