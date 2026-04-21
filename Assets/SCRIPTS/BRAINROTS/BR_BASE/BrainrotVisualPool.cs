using System.Collections.Generic;
using UnityEngine;

public static class BrainrotVisualPool
{
    private static readonly Dictionary<int, Stack<GameObject>> Pools = new(64);
    private static Transform _poolRoot;

    public static GameObject Spawn(GameObject prefab, Transform parent)
    {
        return Spawn(prefab, parent, preservePrefabLocalPosition: false);
    }

    public static GameObject Spawn(GameObject prefab, Transform parent, bool preservePrefabLocalPosition)
    {
        if (prefab == null)
            return null;

        Stack<GameObject> pool = GetPool(prefab);
        GameObject instance = null;
        while (pool.Count > 0 && instance == null)
            instance = pool.Pop();

        if (instance == null)
            instance = Object.Instantiate(prefab);

        Transform tr = instance.transform;
        tr.SetParent(parent, false);
        tr.localPosition = preservePrefabLocalPosition ? prefab.transform.localPosition : Vector3.zero;
        tr.localRotation = prefab.transform.localRotation;
        tr.localScale = prefab.transform.localScale;
        instance.SetActive(true);
        BrainrotPooledVisualState pooledState = instance.GetComponent<BrainrotPooledVisualState>();
        if (pooledState == null)
            pooledState = instance.AddComponent<BrainrotPooledVisualState>();
        pooledState.Restore();
        return instance;
    }

    public static void Release(GameObject sourcePrefab, GameObject instance)
    {
        if (instance == null)
            return;

        if (sourcePrefab == null)
        {
            Object.Destroy(instance);
            return;
        }

        Stack<GameObject> pool = GetPool(sourcePrefab);
        instance.SetActive(false);
        instance.transform.SetParent(GetPoolRoot(), false);
        pool.Push(instance);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnDomainReload()
    {
        Pools.Clear();
        _poolRoot = null;
    }

    private static Stack<GameObject> GetPool(GameObject prefab)
    {
        int key = prefab.GetInstanceID();
        if (!Pools.TryGetValue(key, out Stack<GameObject> pool))
        {
            pool = new Stack<GameObject>(16);
            Pools[key] = pool;
        }

        return pool;
    }

    private static Transform GetPoolRoot()
    {
        if (_poolRoot != null)
            return _poolRoot;

        GameObject root = new GameObject("~BrainrotVisualPool");
        root.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(root);
        _poolRoot = root.transform;
        return _poolRoot;
    }
}
