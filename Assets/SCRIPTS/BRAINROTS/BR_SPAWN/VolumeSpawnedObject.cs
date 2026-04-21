using System.Collections.Generic;
using UnityEngine;

// Чтобы volume знал, что объект исчез (самоуничтожился или его потом подберут).
public class VolumeSpawnedObject : MonoBehaviour
{
    private static readonly List<VolumeSpawnedObject> Active = new List<VolumeSpawnedObject>(256);
    private BrainrotSpawnVolume _owner;
    private bool _registeredInActiveList;

    public static IReadOnlyList<VolumeSpawnedObject> ActiveObjects => Active;
    public BrainrotSpawnVolume Owner => _owner;

    private void OnEnable()
    {
        if (!_registeredInActiveList)
        {
            Active.Add(this);
            _registeredInActiveList = true;
        }

        _owner?.RegisterSpawnedObject(this);
    }

    private void OnDisable()
    {
        if (_registeredInActiveList)
        {
            Active.Remove(this);
            _registeredInActiveList = false;
        }

        _owner?.UnregisterSpawnedObject(this);
    }

    public void Init(BrainrotSpawnVolume owner)
    {
        if (_owner == owner)
            return;

        if (_owner != null)
            _owner.UnregisterSpawnedObject(this);

        _owner = owner;

        if (isActiveAndEnabled)
            _owner?.RegisterSpawnedObject(this);
    }

    private void OnDestroy()
    {
        if (!Application.isPlaying) return;
        _owner?.NotifySpawnedDestroyed();
    }
}
