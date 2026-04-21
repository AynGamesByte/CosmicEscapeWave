using UnityEngine;

public class GameLanguageSwitcher : MonoBehaviour
{
    [SerializeField] private GameLocalization localization;
    [SerializeField] private bool allowManualSwitch = false;
    [SerializeField] private bool logActions = true;

    private void Awake()
    {
        ResolveLocalization();
    }

    public void SetRussian()
    {
        SetLanguageByCode("ru");
    }

    public void SetEnglish()
    {
        SetLanguageByCode("en");
    }

    public void SetLanguageByCode(string code)
    {
        if (!allowManualSwitch)
        {
            if (logActions)
                Debug.Log("[GameLanguageSwitcher] Manual language switch is disabled.");
            return;
        }

        GameLocalization loc = ResolveLocalization();
        if (loc == null)
        {
            Debug.LogWarning("[GameLanguageSwitcher] GameLocalization not found in scene.");
            return;
        }

        GameLanguage before = loc.CurrentLanguage;
        loc.SetLanguageByCode(code);

        if (logActions)
            Debug.Log($"[GameLanguageSwitcher] Language request '{code}', before={before}, after={loc.CurrentLanguage}");
    }

    private GameLocalization ResolveLocalization()
    {
        if (localization != null)
            return localization;

        if (GameLocalization.Instance != null)
        {
            localization = GameLocalization.Instance;
            return localization;
        }

        localization = FindFirstObjectByType<GameLocalization>(FindObjectsInactive.Include);
        if (localization != null)
            return localization;

        GameLocalization[] all = Resources.FindObjectsOfTypeAll<GameLocalization>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null)
                continue;
            if (!all[i].gameObject.scene.IsValid())
                continue;

            localization = all[i];
            return localization;
        }

        return null;
    }
}
