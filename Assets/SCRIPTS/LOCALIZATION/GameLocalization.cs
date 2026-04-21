using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YG;

public class GameLocalization : MonoBehaviour
{
    private struct BuiltinEntry
    {
        public string ru;
        public string en;

        public BuiltinEntry(string ruValue, string enValue)
        {
            ru = ruValue;
            en = enValue;
        }

        public string Get(GameLanguage language)
        {
            return language == GameLanguage.Russian ? ru : en;
        }
    }

    private static readonly System.Collections.Generic.Dictionary<string, BuiltinEntry> Builtin = CreateBuiltinDictionary();

    private static System.Collections.Generic.Dictionary<string, BuiltinEntry> CreateBuiltinDictionary()
    {
        var result = new System.Collections.Generic.Dictionary<string, BuiltinEntry>(StringComparer.Ordinal);
        var all = LocalizationBuiltins.All;
        for (int i = 0; i < all.Count; i++)
            result[all[i].key] = new BuiltinEntry(all[i].ru, all[i].en);

        return result;
    }

    public static GameLocalization Instance { get; private set; }
    public static event Action<GameLanguage> LanguageChanged;

    [Header("Source")]
    [SerializeField] private GameLocalizationTable table;

    [Header("Fonts")]
    [SerializeField] private TMP_FontAsset russianTmpFont;
    [SerializeField] private TMP_FontAsset englishTmpFont;
    [SerializeField] private Font russianLegacyFont;
    [SerializeField] private Font englishLegacyFont;

    private bool logMissingKeys;
    private GameLanguage currentLanguage = GameLanguage.Russian;

    public GameLanguage CurrentLanguage => currentLanguage;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        YG2.onSwitchLang += OnYandexLanguageChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;
        InitializeLanguage();
        BroadcastLanguageChanged();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            YG2.onSwitchLang -= OnYandexLanguageChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    public void SetRussian()
    {
        SetLanguage(GameLanguage.Russian);
    }

    public void SetEnglish()
    {
        SetLanguage(GameLanguage.English);
    }

    public void SetLanguageByCode(string code)
    {
        SetLanguage(IsRussianLanguageCode(code) ? GameLanguage.Russian : GameLanguage.English);
    }

    public void SetLanguage(GameLanguage language)
    {
        if (currentLanguage == language)
            return;

        currentLanguage = language;

        BroadcastLanguageChanged();
    }

    public TMP_FontAsset GetCurrentTmpFont()
    {
        return currentLanguage == GameLanguage.Russian ? russianTmpFont : englishTmpFont;
    }

    public Font GetCurrentLegacyFont()
    {
        return currentLanguage == GameLanguage.Russian ? russianLegacyFont : englishLegacyFont;
    }

    public static void ApplyCurrentFont(TMP_Text text)
    {
        if (text == null || Instance == null)
            return;
        if (HasInspectorFontLock(text))
            return;

        TMP_FontAsset target = Instance.GetCurrentTmpFont();
        if (target != null && text.font != target)
            text.font = target;
    }

    public static void ApplyCurrentFont(Text text)
    {
        if (text == null || Instance == null)
            return;
        if (HasInspectorFontLock(text))
            return;

        Font target = Instance.GetCurrentLegacyFont();
        if (target != null && text.font != target)
            text.font = target;
    }

    public static void ApplyCurrentFont(TextMesh textMesh)
    {
        if (textMesh == null || Instance == null)
            return;
        if (HasInspectorFontLock(textMesh))
            return;

        Font target = Instance.GetCurrentLegacyFont();
        if (target != null && textMesh.font != target)
            textMesh.font = target;
    }

    public static void ApplyCurrentFontToAllTextsInScene()
    {
        if (Instance == null)
            return;

        Instance.ApplyCurrentFontToAllTexts();
    }

    public bool TryGet(string key, out string value)
    {
        value = null;
        if (table == null)
            return false;

        return table.TryGet(key, currentLanguage, out value);
    }

    public string Get(string key, string fallback = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            return fallback ?? string.Empty;

        if (table != null && table.TryGet(key, currentLanguage, out string value))
            return value;

        if (Builtin.TryGetValue(key, out BuiltinEntry builtin))
            return builtin.Get(currentLanguage);

        if (logMissingKeys)
            Debug.LogWarning($"[GameLocalization] Missing key '{key}'.");

        return fallback ?? key;
    }

    public string Format(string key, params object[] args)
    {
        string format = Get(key, key);
        if (args == null || args.Length == 0)
            return format;

        try
        {
            return string.Format(format, args);
        }
        catch (Exception)
        {
            return format;
        }
    }

    public string GetBrainrotName(BrainrotDefinition definition)
    {
        if (definition == null)
            return string.Empty;

        string fallback = string.IsNullOrWhiteSpace(definition.displayName)
            ? definition.name
            : definition.displayName;

        string rawId = string.IsNullOrWhiteSpace(definition.id)
            ? definition.name
            : definition.id;

        string key = "brainrot.name." + NormalizeKey(rawId);
        return Get(key, fallback);
    }

    public string GetRarity(BrainrotRarity rarity)
    {
        string key = "rarity." + rarity.ToString().ToLowerInvariant();
        return Get(key, rarity.ToString());
    }

    public string GetWaveLabel(string rawLabel)
    {
        if (string.IsNullOrWhiteSpace(rawLabel))
            return string.Empty;

        string key = "wave.label." + NormalizeKey(rawLabel);
        return Get(key, rawLabel);
    }

    public static string Tr(string key, string fallback = null)
    {
        if (Instance == null)
            return fallback ?? key ?? string.Empty;

        return Instance.Get(key, fallback);
    }

    public static string TrFormat(string key, params object[] args)
    {
        if (Instance == null)
            return key ?? string.Empty;

        return Instance.Format(key, args);
    }

    public static string BrainrotName(BrainrotDefinition definition)
    {
        if (Instance == null)
            return definition != null ? definition.displayName : string.Empty;

        return Instance.GetBrainrotName(definition);
    }

    public static string Rarity(BrainrotRarity rarity)
    {
        if (Instance == null)
            return rarity.ToString();

        return Instance.GetRarity(rarity);
    }

    public static string WaveLabel(string rawLabel)
    {
        if (Instance == null)
            return rawLabel ?? string.Empty;

        return Instance.GetWaveLabel(rawLabel);
    }

    public static string NormalizeKey(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        StringBuilder sb = new StringBuilder(raw.Length);
        bool lastUnderscore = false;

        for (int i = 0; i < raw.Length; i++)
        {
            char c = char.ToLowerInvariant(raw[i]);
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
            {
                sb.Append(c);
                lastUnderscore = false;
                continue;
            }

            if (!lastUnderscore)
            {
                sb.Append('_');
                lastUnderscore = true;
            }
        }

        string key = sb.ToString().Trim('_');
        return key;
    }

    private void InitializeLanguage()
    {
        string yandexCode = YG2.lang;
        currentLanguage = IsRussianLanguageCode(yandexCode)
            ? GameLanguage.Russian
            : GameLanguage.English;
    }

    private void BroadcastLanguageChanged()
    {
        LanguageChanged?.Invoke(currentLanguage);
        ApplyCurrentFontToAllTexts();
    }

    private static bool IsRussianLanguageCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return false;

        return code.Trim().ToLowerInvariant().StartsWith("ru");
    }

    private void OnYandexLanguageChanged(string code)
    {
        SetLanguage(IsRussianLanguageCode(code) ? GameLanguage.Russian : GameLanguage.English);
    }

    private void OnSceneLoaded(Scene _, LoadSceneMode __)
    {
        ApplyCurrentFontToAllTexts();
    }

    private void ApplyCurrentFontToAllTexts()
    {
        TMP_FontAsset targetTmp = GetCurrentTmpFont();
        Font targetLegacy = GetCurrentLegacyFont();
        if (targetTmp == null && targetLegacy == null)
            return;

        if (targetTmp != null)
        {
            TMP_Text[] tmpTexts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < tmpTexts.Length; i++)
            {
                TMP_Text text = tmpTexts[i];
                if (text == null)
                    continue;
                if (!text.gameObject.scene.IsValid())
                    continue;
                if (HasInspectorFontLock(text))
                    continue;
                if (text.font == targetTmp)
                    continue;

                text.font = targetTmp;
            }
        }

        if (targetLegacy != null)
        {
            Text[] legacyTexts = FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < legacyTexts.Length; i++)
            {
                Text text = legacyTexts[i];
                if (text == null)
                    continue;
                if (!text.gameObject.scene.IsValid())
                    continue;
                if (HasInspectorFontLock(text))
                    continue;
                if (text.font == targetLegacy)
                    continue;

                text.font = targetLegacy;
            }

            TextMesh[] textMeshes = FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < textMeshes.Length; i++)
            {
                TextMesh textMesh = textMeshes[i];
                if (textMesh == null)
                    continue;
                if (!textMesh.gameObject.scene.IsValid())
                    continue;
                if (HasInspectorFontLock(textMesh))
                    continue;
                if (textMesh.font == targetLegacy)
                    continue;

                textMesh.font = targetLegacy;
            }
        }
    }

    private static bool HasInspectorFontLock(Component component)
    {
        return component != null && component.GetComponent<LocalizationKeepFont>() != null;
    }
}

