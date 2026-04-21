using System;
using UnityEngine;

public class EconomyBootstrap : MonoBehaviour
{
    public static EconomyService I { get; private set; }
    public static event Action<EconomyService> OnInitialized;

    [SerializeField] private EconomyConfig config;
    [SerializeField] private bool dontDestroyOnLoad = true;

    [Header("Optional: save provider (MonoBehaviour implementing IEconomySaveProvider)")]
    [SerializeField] private MonoBehaviour saveProviderBehaviour;

    private IEconomySaveProvider _saveProvider;

    private void Awake()
    {
        if (I != null) { Destroy(gameObject); return; }

        if (dontDestroyOnLoad)
            DontDestroyOnLoad(gameObject);

        _saveProvider = saveProviderBehaviour as IEconomySaveProvider;
        if (_saveProvider == null)
            _saveProvider = new EconomySaveProvider();

        I = new EconomyService(config);
        I.InitializeFromConfig();

        if (_saveProvider.TryLoadEconomy(out var state) && state != null)
            I.ImportState(state, notify: true, reason: "Load");

        OnInitialized?.Invoke(I);
    }

    // Ручной вызов, если захочешь сохранять по событию/по кнопке/раз в N секунд в своём SaveManager
    public void SaveNow()
    {
        if (I == null) return;
        _saveProvider.SaveEconomy(I.ExportState());
    }
}
