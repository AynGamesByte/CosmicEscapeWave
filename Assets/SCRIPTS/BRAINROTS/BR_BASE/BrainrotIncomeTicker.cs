using UnityEngine;

[DefaultExecutionOrder(-300)]
public class BrainrotIncomeTicker : MonoBehaviour
{
    [SerializeField, Min(0.05f)] private float tickSeconds = 0.25f;

    private static BrainrotIncomeTicker _instance;
    private float _timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null)
            return;

        GameObject go = new GameObject("~BrainrotIncomeTicker");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<BrainrotIncomeTicker>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        _timer += Time.deltaTime;
        float tick = Mathf.Max(0.05f, tickSeconds);
        if (_timer < tick)
            return;

        float dt = _timer;
        _timer = 0f;
        TickAllSlots(dt);
    }

    private static void TickAllSlots(float dt)
    {
        if (dt <= 0f)
            return;

        var slots = BrainrotSlotRegistry.All;
        int count = slots.Count;
        for (int i = 0; i < count; i++)
        {
            BrainrotSlot slot = slots[i];
            if (slot == null || !slot.isActiveAndEnabled)
                continue;

            slot.TickIncome(dt);
        }
    }
}
