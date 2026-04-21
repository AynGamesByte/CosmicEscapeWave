using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public sealed class BrainrotDefinitionBatchCreatorWindow : EditorWindow
{
    private const string DefaultOutputFolder = "Assets/DATA/BRAINROTS/BRAINROTS";
    private const string IdPrefix = "BR_";

    private static readonly Regex NumberRegex = new Regex(@"^BR_(\d+)(?:_|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [SerializeField] private string outputFolder = DefaultOutputFolder;
    [SerializeField] private BrainrotRarity rarity = BrainrotRarity.Common;
    [SerializeField] private double baseIncomePerSec = 100d;
    [SerializeField] private double upgradeCostGrowth = 1.35d;
    [SerializeField] private bool skipIfPrefabAlreadyAssigned = true;
    [SerializeField] private bool addToDatabase = true;
    [SerializeField] private BrainrotDatabase database;

    [MenuItem("Tools/Brainrots/Create Definitions From Selected Prefabs")]
    public static void Open()
    {
        var window = GetWindow<BrainrotDefinitionBatchCreatorWindow>("Brainrot Definitions");
        window.minSize = new Vector2(620f, 320f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "Select prefabs in Project, set rarity, then generate BrainrotDefinition assets.\n" +
            "ID format: BR_X (continued from current max).\n" +
            "Asset name format: BR_X_PrefabName (invalid characters replaced with '_').",
            MessageType.Info);

        DrawFolderField("Output Folder", ref outputFolder);
        rarity = (BrainrotRarity)EditorGUILayout.EnumPopup("Rarity", rarity);
        baseIncomePerSec = EditorGUILayout.DoubleField("Base Income Per Sec", baseIncomePerSec);
        upgradeCostGrowth = EditorGUILayout.DoubleField("Upgrade Cost Growth", upgradeCostGrowth);
        skipIfPrefabAlreadyAssigned = EditorGUILayout.Toggle("Skip Assigned Prefabs", skipIfPrefabAlreadyAssigned);

        EditorGUILayout.Space(6f);
        addToDatabase = EditorGUILayout.Toggle("Add To Database", addToDatabase);
        using (new EditorGUI.DisabledScope(!addToDatabase))
        {
            database = (BrainrotDatabase)EditorGUILayout.ObjectField("Database", database, typeof(BrainrotDatabase), false);
        }

        EditorGUILayout.Space(8f);
        List<GameObject> prefabs = GetSelectedPrefabs();
        EditorGUILayout.LabelField($"Selected Prefabs: {prefabs.Count}");

        using (new EditorGUI.DisabledScope(prefabs.Count == 0 || !IsValidAssetsFolder(outputFolder)))
        {
            if (GUILayout.Button("Create Brainrot Definitions"))
                CreateDefinitions(prefabs);
        }
    }

    private void CreateDefinitions(List<GameObject> prefabs)
    {
        string folder = NormalizeFolder(outputFolder);
        if (!IsValidAssetsFolder(folder))
        {
            EditorUtility.DisplayDialog("Brainrot Definitions", "Output Folder must be inside Assets.", "OK");
            return;
        }

        EnsureFolderExists(folder);

        Dictionary<string, BrainrotDefinition> existingByPrefabPath = CollectExistingByPrefabPath();
        int nextNumber = GetNextNumber();

        var created = new List<UnityEngine.Object>(prefabs.Count);
        int skippedAssigned = 0;

        for (int i = 0; i < prefabs.Count; i++)
        {
            GameObject prefab = prefabs[i];
            if (prefab == null)
                continue;

            string prefabPath = AssetDatabase.GetAssetPath(prefab);
            if (skipIfPrefabAlreadyAssigned &&
                !string.IsNullOrWhiteSpace(prefabPath) &&
                existingByPrefabPath.ContainsKey(prefabPath))
            {
                skippedAssigned++;
                continue;
            }

            string id = $"{IdPrefix}{nextNumber}";
            string safePrefabName = SanitizeNamePart(prefab.name);
            string assetName = $"{id}_{safePrefabName}";

            var definition = ScriptableObject.CreateInstance<BrainrotDefinition>();
            definition.name = assetName;
            definition.id = id;
            definition.displayName = prefab.name;
            definition.rarity = rarity;
            definition.baseIncomePerSec = Math.Max(0d, baseIncomePerSec);
            definition.upgradeCostGrowth = Math.Max(1d, upgradeCostGrowth);
            definition.visualPrefabAddressKey = prefabPath;

            string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{assetName}.asset");
            AssetDatabase.CreateAsset(definition, assetPath);
            EditorUtility.SetDirty(definition);

            created.Add(definition);
            if (!string.IsNullOrWhiteSpace(prefabPath))
                existingByPrefabPath[prefabPath] = definition;

            if (addToDatabase && database != null)
                AddToDatabase(definition);

            nextNumber++;
        }

        if (addToDatabase && database != null)
            EditorUtility.SetDirty(database);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (created.Count > 0)
        {
            Selection.objects = created.ToArray();
            EditorGUIUtility.PingObject(created[0]);
        }

        Debug.Log($"BrainrotDefinitionBatchCreator: created={created.Count}, skippedAssigned={skippedAssigned}, nextId={IdPrefix}{nextNumber}");
    }

    private static Dictionary<string, BrainrotDefinition> CollectExistingByPrefabPath()
    {
        var map = new Dictionary<string, BrainrotDefinition>(StringComparer.OrdinalIgnoreCase);
        string[] guids = AssetDatabase.FindAssets("t:BrainrotDefinition");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            BrainrotDefinition definition = AssetDatabase.LoadAssetAtPath<BrainrotDefinition>(path);
            if (definition == null || string.IsNullOrWhiteSpace(definition.visualPrefabAddressKey))
                continue;

            string key = definition.visualPrefabAddressKey.Trim().Replace('\\', '/');
            map[key] = definition;
        }

        return map;
    }

    private static int GetNextNumber()
    {
        int maxFound = -1;
        string[] guids = AssetDatabase.FindAssets("t:BrainrotDefinition");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            var definition = AssetDatabase.LoadAssetAtPath<BrainrotDefinition>(path);
            if (definition == null)
                continue;

            int fromId = ParseNumber(definition.id);
            int fromName = ParseNumber(definition.name);
            int value = Math.Max(fromId, fromName);
            if (value > maxFound)
                maxFound = value;
        }

        return maxFound + 1;
    }

    private static int ParseNumber(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return -1;

        Match match = NumberRegex.Match(value.Trim());
        if (!match.Success)
            return -1;

        if (int.TryParse(match.Groups[1].Value, out int number))
            return number;

        return -1;
    }

    private void AddToDatabase(BrainrotDefinition definition)
    {
        if (database == null || definition == null)
            return;

        if (database.brainrots == null)
            database.brainrots = new List<BrainrotDefinition>();

        if (!database.brainrots.Contains(definition))
            database.brainrots.Add(definition);
    }

    private static List<GameObject> GetSelectedPrefabs()
    {
        var list = new List<GameObject>();
        var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        UnityEngine.Object[] selected = Selection.objects;
        for (int i = 0; i < selected.Length; i++)
        {
            UnityEngine.Object obj = selected[i];
            if (obj == null)
                continue;

            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!uniquePaths.Add(path))
                continue;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
                list.Add(prefab);
        }

        list.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        return list;
    }

    private static string SanitizeNamePart(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return "Prefab";

        var sb = new StringBuilder(source.Length);
        bool prevUnderscore = false;

        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            bool valid = char.IsLetterOrDigit(c) || c == '_';
            char outChar = valid ? c : '_';

            if (outChar == '_')
            {
                if (prevUnderscore)
                    continue;
                prevUnderscore = true;
            }
            else
            {
                prevUnderscore = false;
            }

            sb.Append(outChar);
        }

        string result = sb.ToString().Trim('_');
        return string.IsNullOrEmpty(result) ? "Prefab" : result;
    }

    private static void DrawFolderField(string label, ref string value)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            value = EditorGUILayout.TextField(label, value);
            if (GUILayout.Button("Use Selected Folder", GUILayout.Width(160f)))
                TryUseSelectedFolder(ref value);
        }

        if (!IsValidAssetsFolder(value))
            EditorGUILayout.HelpBox($"{label} must be inside Assets.", MessageType.Warning);
    }

    private static void TryUseSelectedFolder(ref string value)
    {
        UnityEngine.Object selected = Selection.activeObject;
        if (selected == null)
            return;

        string path = AssetDatabase.GetAssetPath(selected);
        if (string.IsNullOrWhiteSpace(path))
            return;

        if (AssetDatabase.IsValidFolder(path))
        {
            value = path;
            return;
        }

        int slash = path.LastIndexOf('/');
        if (slash > 0)
            value = path.Substring(0, slash);
    }

    private static string NormalizeFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return DefaultOutputFolder;

        string normalized = folder.Replace('\\', '/').Trim();
        while (normalized.EndsWith("/"))
            normalized = normalized.Substring(0, normalized.Length - 1);

        return normalized;
    }

    private static bool IsValidAssetsFolder(string folder)
    {
        return !string.IsNullOrWhiteSpace(folder)
            && (folder == "Assets" || folder.StartsWith("Assets/"));
    }

    private static void EnsureFolderExists(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        string[] parts = folderPath.Split('/');
        if (parts.Length == 0)
            return;

        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);

            current = next;
        }
    }
}
