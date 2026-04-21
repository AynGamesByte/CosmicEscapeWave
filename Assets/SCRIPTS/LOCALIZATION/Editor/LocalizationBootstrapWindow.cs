using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LocalizationBootstrapWindow : EditorWindow
{
    [Serializable]
    private struct BuiltinKey
    {
        public string key;
        public string ru;
        public string en;
    }

    private sealed class ScanStats
    {
        public int scanned;
        public int addedLocalized;
        public int updatedLocalized;
        public int addedRows;
        public int updatedRows;
        public int migratedLanguageYg;
        public int changedPrefabs;
        public int changedSceneObjects;
    }

    [SerializeField] private GameLocalizationTable table;
    [SerializeField] private DefaultAsset prefabsRootFolder;
    [SerializeField] private bool includeInactive = true;
    [SerializeField] private bool onlyNonEmptyTexts = true;
    [SerializeField] private bool keepExistingTableValues = true;
    [SerializeField] private bool fillEnFromSource = true;
    [SerializeField] private bool migrateLanguageYg = true;
    [SerializeField] private bool verboseLog;

    private static readonly BuiltinKey[] Builtins = CreateBuiltins();

    private static BuiltinKey[] CreateBuiltins()
    {
        var all = LocalizationBuiltins.All;
        var result = new BuiltinKey[all.Count];
        for (int i = 0; i < all.Count; i++)
        {
            result[i] = new BuiltinKey
            {
                key = all[i].key,
                ru = all[i].ru,
                en = all[i].en
            };
        }

        return result;
    }

    [MenuItem("Tools/Localization/Bootstrap")]
    private static void Open()
    {
        var window = GetWindow<LocalizationBootstrapWindow>("Localization Bootstrap");
        window.minSize = new Vector2(540f, 520f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Localization Bootstrap", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Adds LocalizedText, auto-generates keys, migrates LanguageYG, updates table and supports CSV import/export.", MessageType.Info);

        table = (GameLocalizationTable)EditorGUILayout.ObjectField("Table", table, typeof(GameLocalizationTable), false);
        prefabsRootFolder = (DefaultAsset)EditorGUILayout.ObjectField("Prefabs Root", prefabsRootFolder, typeof(DefaultAsset), false);
        includeInactive = EditorGUILayout.Toggle("Include Inactive", includeInactive);
        onlyNonEmptyTexts = EditorGUILayout.Toggle("Only Non-Empty Texts", onlyNonEmptyTexts);
        keepExistingTableValues = EditorGUILayout.Toggle("Keep Existing Table Values", keepExistingTableValues);
        fillEnFromSource = EditorGUILayout.Toggle("Fill Empty EN From Source", fillEnFromSource);
        migrateLanguageYg = EditorGUILayout.Toggle("Migrate LanguageYG", migrateLanguageYg);
        verboseLog = EditorGUILayout.Toggle("Verbose Log", verboseLog);

        EditorGUILayout.Space(8f);

        using (new EditorGUI.DisabledScope(table == null))
        {
            if (GUILayout.Button("Scan Open Scenes + Prefabs", GUILayout.Height(34f)))
                RunScan();
            if (GUILayout.Button("Collect Dynamic Keys", GUILayout.Height(26f)))
                CollectDynamicKeys();
            if (GUILayout.Button("Remove LocalizedText Without Key", GUILayout.Height(24f)))
                RemoveLocalizedWithoutKey();
            if (GUILayout.Button("Export CSV", GUILayout.Height(24f)))
                ExportCsv();
            if (GUILayout.Button("Import CSV", GUILayout.Height(24f)))
                ImportCsv();
        }

        if (table == null && GUILayout.Button("Create Localization Table Asset"))
            CreateTableAsset();
    }

    private void RunScan()
    {
        if (table == null)
            return;

        var rows = LoadRows();
        var rowIndex = BuildIndex(rows);
        var keyOwners = new Dictionary<string, string>(StringComparer.Ordinal);
        var stats = new ScanStats();

        ScanOpenScenes(rows, rowIndex, keyOwners, stats);
        ScanPrefabs(rows, rowIndex, keyOwners, stats);

        SaveRows(rows);
        Debug.Log(
            $"[LocalizationBootstrap] Done. Scanned={stats.scanned}, AddedLocalized={stats.addedLocalized}, UpdatedLocalized={stats.updatedLocalized}, " +
            $"AddedRows={stats.addedRows}, UpdatedRows={stats.updatedRows}, MigratedLanguageYG={stats.migratedLanguageYg}, " +
            $"ChangedPrefabs={stats.changedPrefabs}, ChangedSceneObjects={stats.changedSceneObjects}");
    }

    private void CollectDynamicKeys()
    {
        if (table == null)
            return;

        var rows = LoadRows();
        var rowIndex = BuildIndex(rows);
        var stats = new ScanStats();

        for (int i = 0; i < Builtins.Length; i++)
            UpsertRow(rows, rowIndex, Builtins[i].key, Builtins[i].ru, Builtins[i].en, stats);

        string[] guids = AssetDatabase.FindAssets("t:BrainrotDefinition");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            BrainrotDefinition def = AssetDatabase.LoadAssetAtPath<BrainrotDefinition>(path);
            if (def == null)
                continue;

            string rawId = string.IsNullOrWhiteSpace(def.id) ? def.name : def.id;
            string normalized = GameLocalization.NormalizeKey(rawId);
            if (string.IsNullOrWhiteSpace(normalized))
                continue;

            string key = "brainrot.name." + normalized;
            string text = string.IsNullOrWhiteSpace(def.displayName) ? def.name : def.displayName;
            UpsertRow(rows, rowIndex, key, text, fillEnFromSource ? text : string.Empty, stats);
        }

        string[] waveTypeGuids = AssetDatabase.FindAssets("t:WaveTypeConfig");
        for (int i = 0; i < waveTypeGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(waveTypeGuids[i]);
            WaveTypeConfig waveType = AssetDatabase.LoadAssetAtPath<WaveTypeConfig>(path);
            if (waveType == null)
                continue;

            string source = string.IsNullOrWhiteSpace(waveType.labelText) ? waveType.displayName : waveType.labelText;
            if (string.IsNullOrWhiteSpace(source))
                continue;

            string normalized = GameLocalization.NormalizeKey(source);
            if (string.IsNullOrWhiteSpace(normalized))
                continue;

            string key = "wave.label." + normalized;
            UpsertRow(rows, rowIndex, key, source, fillEnFromSource ? source : string.Empty, stats);
        }

        SaveRows(rows);
        Debug.Log($"[LocalizationBootstrap] Dynamic keys collected. Added={stats.addedRows}, Updated={stats.updatedRows}");
    }

    private void ExportCsv()
    {
        if (table == null)
            return;

        string filePath = EditorUtility.SaveFilePanel("Export Localization CSV", Application.dataPath, "localization_ru_en", "csv");
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        var rows = LoadRows();
        var sb = new StringBuilder(4096);
        sb.AppendLine("key,ru,en");
        for (int i = 0; i < rows.Count; i++)
            sb.AppendLine($"{EscapeCsv(rows[i].key)},{EscapeCsv(rows[i].ru)},{EscapeCsv(rows[i].en)}");

        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        Debug.Log($"[LocalizationBootstrap] CSV exported: {filePath}");
    }

    private void ImportCsv()
    {
        if (table == null)
            return;

        string filePath = EditorUtility.OpenFilePanel("Import Localization CSV", Application.dataPath, "csv");
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return;

        string csvText = File.ReadAllText(filePath, Encoding.UTF8);
        char delimiter = DetectDelimiter(csvText);
        List<string[]> parsed = ParseCsv(csvText, delimiter);
        if (parsed.Count < 2)
            return;

        int keyIndex = -1;
        int ruIndex = -1;
        int enIndex = -1;
        string[] header = parsed[0];
        for (int i = 0; i < header.Length; i++)
        {
            string col = (header[i] ?? string.Empty).Trim().ToLowerInvariant();
            if (col == "key") keyIndex = i;
            if (col == "ru") ruIndex = i;
            if (col == "en") enIndex = i;
        }

        if (keyIndex < 0 || ruIndex < 0 || enIndex < 0)
        {
            Debug.LogError("[LocalizationBootstrap] CSV header must contain key,ru,en");
            return;
        }

        var rows = LoadRows();
        var rowIndex = BuildIndex(rows);
        var stats = new ScanStats();
        for (int r = 1; r < parsed.Count; r++)
        {
            string[] row = parsed[r];
            string key = GetCell(row, keyIndex);
            if (string.IsNullOrWhiteSpace(key))
                continue;
            UpsertRow(rows, rowIndex, key.Trim(), GetCell(row, ruIndex), GetCell(row, enIndex), stats);
        }

        SaveRows(rows);
        Debug.Log($"[LocalizationBootstrap] CSV imported: {filePath}. Added={stats.addedRows}, Updated={stats.updatedRows}");
    }

    private void RemoveLocalizedWithoutKey()
    {
        if (table == null)
            return;

        var rows = LoadRows();
        var keySet = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < rows.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(rows[i].key))
                continue;
            keySet.Add(rows[i].key.Trim());
        }

        int removedScene = RemoveLocalizedWithoutKeyInOpenScenes(keySet);
        int removedPrefabs = RemoveLocalizedWithoutKeyInPrefabs(keySet);
        Debug.Log($"[LocalizationBootstrap] Removed LocalizedText without key in table. Scene={removedScene}, Prefabs={removedPrefabs}");
    }

    private int RemoveLocalizedWithoutKeyInOpenScenes(HashSet<string> keySet)
    {
        int removed = 0;
        int sceneCount = SceneManager.sceneCount;
        for (int i = 0; i < sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.IsValid() || !scene.isLoaded)
                continue;

            bool sceneChanged = false;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null)
                    continue;

                LocalizedText[] localized = roots[r].GetComponentsInChildren<LocalizedText>(includeInactive);
                for (int j = 0; j < localized.Length; j++)
                {
                    if (localized[j] == null)
                        continue;
                    if (!ShouldRemoveLocalized(localized[j], keySet))
                        continue;

                    Undo.DestroyObjectImmediate(localized[j]);
                    removed++;
                    sceneChanged = true;
                }
            }

            if (sceneChanged)
                EditorSceneManager.MarkSceneDirty(scene);
        }

        return removed;
    }

    private int RemoveLocalizedWithoutKeyInPrefabs(HashSet<string> keySet)
    {
        if (prefabsRootFolder == null)
            return 0;

        string folderPath = AssetDatabase.GetAssetPath(prefabsRootFolder);
        if (string.IsNullOrWhiteSpace(folderPath) || !AssetDatabase.IsValidFolder(folderPath))
            return 0;

        int removed = 0;
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folderPath });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrWhiteSpace(path))
                continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
                continue;

            bool prefabChanged = false;
            try
            {
                LocalizedText[] localized = root.GetComponentsInChildren<LocalizedText>(includeInactive);
                for (int j = 0; j < localized.Length; j++)
                {
                    if (localized[j] == null)
                        continue;
                    if (!ShouldRemoveLocalized(localized[j], keySet))
                        continue;

                    UnityEngine.Object.DestroyImmediate(localized[j]);
                    removed++;
                    prefabChanged = true;
                }

                if (prefabChanged)
                    PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        return removed;
    }

    private static bool ShouldRemoveLocalized(LocalizedText localized, HashSet<string> keySet)
    {
        if (localized == null)
            return false;

        SerializedObject so = new SerializedObject(localized);
        SerializedProperty keyProp = so.FindProperty("key");
        string key = keyProp != null ? keyProp.stringValue : string.Empty;
        if (string.IsNullOrWhiteSpace(key))
            return true;

        return !keySet.Contains(key.Trim());
    }

    private void CreateTableAsset()
    {
        string path = EditorUtility.SaveFilePanelInProject("Create Localization Table", "GameLocalizationTable", "asset", "Select target path");
        if (string.IsNullOrWhiteSpace(path))
            return;

        var asset = CreateInstance<GameLocalizationTable>();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        table = asset;
        EditorGUIUtility.PingObject(table);
    }

    [Serializable]
    private struct TableRow
    {
        public string key;
        public string ru;
        public string en;
    }

    private List<TableRow> LoadRows()
    {
        var rows = new List<TableRow>(512);
        SerializedObject so = new SerializedObject(table);
        SerializedProperty entries = so.FindProperty("entries");
        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty item = entries.GetArrayElementAtIndex(i);
            string key = item.FindPropertyRelative("key").stringValue;
            if (string.IsNullOrWhiteSpace(key))
                continue;

            rows.Add(new TableRow
            {
                key = key.Trim(),
                ru = item.FindPropertyRelative("ru").stringValue ?? string.Empty,
                en = item.FindPropertyRelative("en").stringValue ?? string.Empty
            });
        }

        return rows;
    }

    private void SaveRows(List<TableRow> rows)
    {
        rows.Sort((a, b) => string.CompareOrdinal(a.key, b.key));
        SerializedObject so = new SerializedObject(table);
        SerializedProperty entries = so.FindProperty("entries");
        entries.arraySize = rows.Count;

        for (int i = 0; i < rows.Count; i++)
        {
            SerializedProperty item = entries.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("key").stringValue = rows[i].key ?? string.Empty;
            item.FindPropertyRelative("ru").stringValue = rows[i].ru ?? string.Empty;
            item.FindPropertyRelative("en").stringValue = rows[i].en ?? string.Empty;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
    }

    private static Dictionary<string, int> BuildIndex(List<TableRow> rows)
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < rows.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(rows[i].key))
                continue;
            if (!map.ContainsKey(rows[i].key))
                map.Add(rows[i].key, i);
        }

        return map;
    }

    private void UpsertRow(List<TableRow> rows, Dictionary<string, int> rowIndex, string key, string ru, string en, ScanStats stats)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        if (rowIndex.TryGetValue(key, out int idx))
        {
            TableRow row = rows[idx];
            bool changed = false;

            if (!string.IsNullOrWhiteSpace(ru) && (!keepExistingTableValues || string.IsNullOrWhiteSpace(row.ru)))
            {
                row.ru = ru;
                changed = true;
            }

            if (!string.IsNullOrWhiteSpace(en) && (!keepExistingTableValues || string.IsNullOrWhiteSpace(row.en)))
            {
                row.en = en;
                changed = true;
            }

            if (changed)
            {
                rows[idx] = row;
                stats.updatedRows++;
            }

            return;
        }

        rows.Add(new TableRow { key = key.Trim(), ru = ru ?? string.Empty, en = en ?? string.Empty });
        rowIndex.Add(key.Trim(), rows.Count - 1);
        stats.addedRows++;
    }

    private void ScanOpenScenes(List<TableRow> rows, Dictionary<string, int> rowIndex, Dictionary<string, string> keyOwners, ScanStats stats)
    {
        int sceneCount = SceneManager.sceneCount;
        for (int i = 0; i < sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.IsValid() || !scene.isLoaded)
                continue;

            bool sceneChanged = false;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] == null)
                    continue;

                if (ScanHierarchyObject(
                        roots[r].transform,
                        "scene." + scene.name,
                        rows,
                        rowIndex,
                        keyOwners,
                        stats,
                        out int changedCount))
                {
                    sceneChanged = true;
                    stats.changedSceneObjects += changedCount;
                }
            }

            if (sceneChanged)
                EditorSceneManager.MarkSceneDirty(scene);
        }
    }

    private void ScanPrefabs(List<TableRow> rows, Dictionary<string, int> rowIndex, Dictionary<string, string> keyOwners, ScanStats stats)
    {
        if (prefabsRootFolder == null)
            return;

        string folderPath = AssetDatabase.GetAssetPath(prefabsRootFolder);
        if (string.IsNullOrWhiteSpace(folderPath) || !AssetDatabase.IsValidFolder(folderPath))
            return;

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folderPath });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrWhiteSpace(path))
                continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
                continue;

            bool changed = false;
            try
            {
                changed = ScanHierarchyObject(
                    root.transform,
                    "prefab." + Path.GetFileNameWithoutExtension(path),
                    rows,
                    rowIndex,
                    keyOwners,
                    stats,
                    out _);

                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    stats.changedPrefabs++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private bool ScanHierarchyObject(
        Transform root,
        string ownerPrefix,
        List<TableRow> rows,
        Dictionary<string, int> rowIndex,
        Dictionary<string, string> keyOwners,
        ScanStats stats,
        out int changedCount)
    {
        changedCount = 0;
        if (root == null)
            return false;

        bool anyChanged = false;
        Transform[] all = root.GetComponentsInChildren<Transform>(includeInactive);
        for (int i = 0; i < all.Length; i++)
        {
            Transform tr = all[i];
            if (tr == null)
                continue;

            GameObject go = tr.gameObject;
            if (!includeInactive && !go.activeInHierarchy)
                continue;

            if (ProcessOneTextObject(go, ownerPrefix, rows, rowIndex, keyOwners, stats))
            {
                anyChanged = true;
                changedCount++;
            }
        }

        return anyChanged;
    }

    private bool ProcessOneTextObject(
        GameObject go,
        string ownerPrefix,
        List<TableRow> rows,
        Dictionary<string, int> rowIndex,
        Dictionary<string, string> keyOwners,
        ScanStats stats)
    {
        if (go == null)
            return false;

        TMP_Text tmp = go.GetComponent<TMP_Text>();
        Text legacy = go.GetComponent<Text>();
        bool hasText = tmp != null || legacy != null;
        bool hasLanguageYg = HasLanguageYg(go);
        if (!hasText && !hasLanguageYg)
            return false;

        string sourceText = tmp != null ? tmp.text : legacy != null ? legacy.text : string.Empty;
        sourceText = sourceText ?? string.Empty;
        if (onlyNonEmptyTexts && string.IsNullOrWhiteSpace(sourceText) && !hasLanguageYg)
            return false;

        stats.scanned++;
        bool changed = false;

        string ruFromYg = string.Empty;
        string enFromYg = string.Empty;
        if (migrateLanguageYg && TryMigrateAndRemoveLanguageYg(go, out ruFromYg, out enFromYg))
        {
            stats.migratedLanguageYg++;
            changed = true;
        }

        LocalizedText localized = go.GetComponent<LocalizedText>();
        if (localized == null)
        {
            localized = go.AddComponent<LocalizedText>();
            stats.addedLocalized++;
            changed = true;
        }

        SerializedObject so = new SerializedObject(localized);
        SerializedProperty keyProp = so.FindProperty("key");
        SerializedProperty fallbackProp = so.FindProperty("fallbackText");
        SerializedProperty tmpProp = so.FindProperty("tmpText");
        SerializedProperty legacyProp = so.FindProperty("legacyText");

        string hierarchyPath = GetHierarchyPath(go.transform);
        string owner = ownerPrefix + "/" + hierarchyPath;
        string existingKey = keyProp != null ? keyProp.stringValue : string.Empty;
        string finalKey;
        if (!string.IsNullOrWhiteSpace(existingKey))
        {
            finalKey = existingKey.Trim();
            if (!keyOwners.ContainsKey(finalKey))
                keyOwners[finalKey] = owner;
        }
        else
        {
            string generated = "ui." + GameLocalization.NormalizeKey(ownerPrefix + "." + hierarchyPath);
            finalKey = RegisterKey(generated, owner, keyOwners);
        }

        if (keyProp != null && keyProp.stringValue != finalKey)
        {
            keyProp.stringValue = finalKey;
            changed = true;
        }

        string fallback = sourceText;
        if (string.IsNullOrWhiteSpace(fallback) && fallbackProp != null)
            fallback = fallbackProp.stringValue ?? string.Empty;
        if (fallbackProp != null && fallbackProp.stringValue != fallback)
        {
            fallbackProp.stringValue = fallback;
            changed = true;
        }

        if (tmp != null && tmpProp != null && tmpProp.objectReferenceValue != tmp)
        {
            tmpProp.objectReferenceValue = tmp;
            changed = true;
        }
        if (legacy != null && legacyProp != null && legacyProp.objectReferenceValue != legacy)
        {
            legacyProp.objectReferenceValue = legacy;
            changed = true;
        }

        string ru = !string.IsNullOrWhiteSpace(ruFromYg) ? ruFromYg : fallback;
        string en = !string.IsNullOrWhiteSpace(enFromYg) ? enFromYg : (fillEnFromSource ? fallback : string.Empty);
        UpsertRow(rows, rowIndex, finalKey, ru, en, stats);

        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(localized);
            stats.updatedLocalized++;
        }

        return changed;
    }

    private static string RegisterKey(string rawKey, string owner, Dictionary<string, string> keyOwners)
    {
        string baseKey = string.IsNullOrWhiteSpace(rawKey)
            ? "ui.auto_key"
            : rawKey.Trim();

        if (!keyOwners.TryGetValue(baseKey, out string existingOwner))
        {
            keyOwners[baseKey] = owner;
            return baseKey;
        }

        if (string.Equals(existingOwner, owner, StringComparison.Ordinal))
            return baseKey;

        int suffix = 2;
        while (true)
        {
            string candidate = baseKey + "_" + suffix;
            if (!keyOwners.TryGetValue(candidate, out existingOwner))
            {
                keyOwners[candidate] = owner;
                return candidate;
            }

            if (string.Equals(existingOwner, owner, StringComparison.Ordinal))
                return candidate;

            suffix++;
        }
    }

    private static string GetHierarchyPath(Transform tr)
    {
        if (tr == null)
            return string.Empty;

        var stack = new Stack<string>();
        Transform current = tr;
        while (current != null)
        {
            stack.Push(current.name);
            current = current.parent;
        }

        var sb = new StringBuilder(96);
        bool first = true;
        while (stack.Count > 0)
        {
            if (!first)
                sb.Append('/');
            sb.Append(stack.Pop());
            first = false;
        }

        return sb.ToString();
    }

    private static bool HasLanguageYg(GameObject go)
    {
        if (go == null)
            return false;

        Component[] components = go.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            Component c = components[i];
            if (c == null)
                continue;

            if (string.Equals(c.GetType().Name, "LanguageYG", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool TryMigrateAndRemoveLanguageYg(GameObject go, out string ru, out string en)
    {
        ru = string.Empty;
        en = string.Empty;
        if (go == null)
            return false;

        bool removed = false;
        Component[] components = go.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            Component c = components[i];
            if (c == null)
                continue;

            if (!string.Equals(c.GetType().Name, "LanguageYG", StringComparison.Ordinal))
                continue;

            if (TryReadLanguageYg(c, out string cRu, out string cEn))
            {
                if (string.IsNullOrWhiteSpace(ru) && !string.IsNullOrWhiteSpace(cRu))
                    ru = cRu;
                if (string.IsNullOrWhiteSpace(en) && !string.IsNullOrWhiteSpace(cEn))
                    en = cEn;
            }

            UnityEngine.Object.DestroyImmediate(c);
            removed = true;
        }

        return removed;
    }

    private static bool TryReadLanguageYg(Component languageYgComponent, out string ru, out string en)
    {
        ru = string.Empty;
        en = string.Empty;
        if (languageYgComponent == null)
            return false;

        SerializedObject so = new SerializedObject(languageYgComponent);
        SerializedProperty languages = so.FindProperty("languages");
        if (languages != null && languages.isArray)
        {
            if (languages.arraySize > 0)
                ru = ReadFirstString(languages.GetArrayElementAtIndex(0));
            if (languages.arraySize > 1)
                en = ReadFirstString(languages.GetArrayElementAtIndex(1));
        }

        if (string.IsNullOrWhiteSpace(ru))
            ru = ReadPropertyString(so, "ru", "textRu", "textRU", "russian");
        if (string.IsNullOrWhiteSpace(en))
            en = ReadPropertyString(so, "en", "textEn", "textEN", "english");

        return !string.IsNullOrWhiteSpace(ru) || !string.IsNullOrWhiteSpace(en);
    }

    private static string ReadPropertyString(SerializedObject so, params string[] names)
    {
        if (so == null || names == null)
            return string.Empty;

        for (int i = 0; i < names.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(names[i]))
                continue;

            SerializedProperty prop = so.FindProperty(names[i]);
            if (prop == null)
                continue;

            if (prop.propertyType == SerializedPropertyType.String)
                return prop.stringValue ?? string.Empty;

            string nested = ReadFirstString(prop);
            if (!string.IsNullOrWhiteSpace(nested))
                return nested;
        }

        return string.Empty;
    }

    private static string ReadFirstString(SerializedProperty prop)
    {
        if (prop == null)
            return string.Empty;

        if (prop.propertyType == SerializedPropertyType.String)
            return prop.stringValue ?? string.Empty;

        SerializedProperty iter = prop.Copy();
        SerializedProperty end = iter.GetEndProperty();
        bool enterChildren = true;
        while (iter.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iter, end))
        {
            if (iter.propertyType == SerializedPropertyType.String)
                return iter.stringValue ?? string.Empty;
            enterChildren = false;
        }

        return string.Empty;
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        bool quote = value.IndexOf(',') >= 0 || value.IndexOf('"') >= 0 || value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0;
        if (!quote)
            return value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static string GetCell(string[] row, int index)
    {
        if (row == null || index < 0 || index >= row.Length)
            return string.Empty;
        return row[index] ?? string.Empty;
    }

    private static char DetectDelimiter(string content)
    {
        if (string.IsNullOrEmpty(content))
            return ',';

        int comma = 0;
        int semicolon = 0;
        for (int i = 0; i < content.Length; i++)
        {
            char c = content[i];
            if (c == '\r' || c == '\n')
                break;
            if (c == ',')
                comma++;
            else if (c == ';')
                semicolon++;
        }

        return semicolon > comma ? ';' : ',';
    }

    private static List<string[]> ParseCsv(string content, char delimiter)
    {
        var result = new List<string[]>(256);
        if (string.IsNullOrEmpty(content))
            return result;

        var row = new List<string>(8);
        var cell = new StringBuilder(64);
        bool inQuotes = false;

        for (int i = 0; i < content.Length; i++)
        {
            char c = content[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    cell.Append(c);
                }

                continue;
            }

            if (c == '"')
            {
                inQuotes = true;
                continue;
            }

            if (c == delimiter)
            {
                row.Add(cell.ToString());
                cell.Length = 0;
                continue;
            }

            if (c == '\r')
                continue;

            if (c == '\n')
            {
                row.Add(cell.ToString());
                cell.Length = 0;
                result.Add(row.ToArray());
                row.Clear();
                continue;
            }

            cell.Append(c);
        }

        row.Add(cell.ToString());
        result.Add(row.ToArray());
        return result;
    }
}

