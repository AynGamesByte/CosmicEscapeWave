using System.Collections.Generic;
using UnityEngine;

public sealed class BotPopulationLimiter : MonoBehaviour
{
    [Header("Count Range")]
    [SerializeField, Min(0)] private int minBots = 1;
    [SerializeField, Min(0)] private int maxBots = 4;

    [Header("Selection Source")]
    [Tooltip("Optional explicit list. If empty, script will auto-find BotAgent in scene.")]
    [SerializeField] private BotAgent[] botAgents;
    [SerializeField] private bool includeInactiveWhenAutoFind = false;

    [Header("Apply")]
    [SerializeField] private bool applyOnStart = true;
    [SerializeField] private bool applyOnlyOncePerSession = true;

    private static bool _appliedThisSession;

    private void Start()
    {
        if (!applyOnStart)
            return;

        ApplyRandomPopulation();
    }

    [ContextMenu("Apply Random Bot Population")]
    public void ApplyRandomPopulation()
    {
        if (applyOnlyOncePerSession && _appliedThisSession)
            return;

        List<BotAgent> pool = CollectBots();
        if (pool.Count == 0)
            return;

        int min = Mathf.Clamp(minBots, 0, pool.Count);
        int max = Mathf.Clamp(maxBots, min, pool.Count);
        int targetCount = Random.Range(min, max + 1);

        Shuffle(pool);

        for (int i = 0; i < pool.Count; i++)
        {
            BotAgent bot = pool[i];
            if (bot == null)
                continue;

            bool keep = i < targetCount;
            GameObject go = bot.gameObject;

            if (keep)
            {
                if (!go.activeSelf)
                    go.SetActive(true);
                continue;
            }

            Destroy(go);
        }

        if (applyOnlyOncePerSession)
            _appliedThisSession = true;
    }

    private List<BotAgent> CollectBots()
    {
        List<BotAgent> result = new(16);
        HashSet<BotAgent> unique = new();

        if (botAgents != null && botAgents.Length > 0)
        {
            for (int i = 0; i < botAgents.Length; i++)
            {
                BotAgent bot = botAgents[i];
                if (bot == null || !unique.Add(bot))
                    continue;

                result.Add(bot);
            }

            return result;
        }

        BotAgent[] found = FindObjectsOfType<BotAgent>(includeInactiveWhenAutoFind);
        for (int i = 0; i < found.Length; i++)
        {
            BotAgent bot = found[i];
            if (bot == null || !unique.Add(bot))
                continue;

            result.Add(bot);
        }

        return result;
    }

    private static void Shuffle(List<BotAgent> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        minBots = Mathf.Max(0, minBots);
        maxBots = Mathf.Max(minBots, maxBots);
    }
#endif
}
