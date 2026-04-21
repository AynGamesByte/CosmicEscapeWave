using System.Collections.Generic;
using UnityEngine;

public interface IWorldUiLateUpdatable
{
    void WorldUiLateUpdate(Camera camera);
}

public interface IWorldUiTimedUpdatable
{
    float WorldUiRefreshInterval { get; }
    void WorldUiTimedUpdate();
}

[DefaultExecutionOrder(10000)]
public sealed class WorldUiUpdateSystem : MonoBehaviour
{
    private static WorldUiUpdateSystem _instance;

    private readonly List<IWorldUiLateUpdatable> _lateUpdatables = new();
    private readonly HashSet<IWorldUiLateUpdatable> _lateUpdatableSet = new();
    private readonly List<IWorldUiTimedUpdatable> _timedUpdatables = new();
    private readonly HashSet<IWorldUiTimedUpdatable> _timedUpdatableSet = new();
    private readonly Dictionary<IWorldUiTimedUpdatable, float> _nextTimedUpdateTime = new();

    private Camera _cachedCamera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    public static void RegisterLate(IWorldUiLateUpdatable updatable)
    {
        if (updatable == null)
            return;

        WorldUiUpdateSystem instance = EnsureInstance();
        if (!instance._lateUpdatableSet.Add(updatable))
            return;

        instance._lateUpdatables.Add(updatable);
    }

    public static void UnregisterLate(IWorldUiLateUpdatable updatable)
    {
        if (updatable == null || _instance == null)
            return;

        if (!_instance._lateUpdatableSet.Remove(updatable))
            return;

        _instance._lateUpdatables.Remove(updatable);
    }

    public static void RegisterTimed(IWorldUiTimedUpdatable updatable)
    {
        if (updatable == null)
            return;

        WorldUiUpdateSystem instance = EnsureInstance();
        if (!instance._timedUpdatableSet.Add(updatable))
            return;

        instance._timedUpdatables.Add(updatable);
        float interval = Mathf.Max(0.05f, updatable.WorldUiRefreshInterval);
        instance._nextTimedUpdateTime[updatable] = Time.time + Random.Range(0f, interval);
    }

    public static void UnregisterTimed(IWorldUiTimedUpdatable updatable)
    {
        if (updatable == null || _instance == null)
            return;

        if (!_instance._timedUpdatableSet.Remove(updatable))
            return;

        _instance._timedUpdatables.Remove(updatable);
        _instance._nextTimedUpdateTime.Remove(updatable);
    }

    private static WorldUiUpdateSystem EnsureInstance()
    {
        if (_instance != null)
            return _instance;

        GameObject go = new GameObject("~WorldUiUpdateSystem");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<WorldUiUpdateSystem>();
        return _instance;
    }

    private void Update()
    {
        if (_timedUpdatables.Count <= 0)
            return;

        float now = Time.time;
        for (int i = _timedUpdatables.Count - 1; i >= 0; i--)
        {
            IWorldUiTimedUpdatable updatable = _timedUpdatables[i];
            if (updatable == null)
                continue;

            if (_nextTimedUpdateTime.TryGetValue(updatable, out float nextUpdateTime) && now < nextUpdateTime)
                continue;

            float interval = Mathf.Max(0.05f, updatable.WorldUiRefreshInterval);
            _nextTimedUpdateTime[updatable] = now + interval;
            updatable.WorldUiTimedUpdate();
        }
    }

    private void LateUpdate()
    {
        if (_lateUpdatables.Count <= 0)
            return;

        Camera camera = ResolveCamera();
        for (int i = _lateUpdatables.Count - 1; i >= 0; i--)
        {
            IWorldUiLateUpdatable updatable = _lateUpdatables[i];
            if (updatable == null)
                continue;

            updatable.WorldUiLateUpdate(camera);
        }
    }

    private Camera ResolveCamera()
    {
        if (_cachedCamera != null && _cachedCamera.isActiveAndEnabled)
            return _cachedCamera;

        _cachedCamera = Camera.main;
        return _cachedCamera;
    }
}
