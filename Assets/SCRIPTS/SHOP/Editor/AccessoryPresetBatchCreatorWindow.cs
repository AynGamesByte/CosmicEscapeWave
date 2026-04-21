using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class AccessoryPresetBatchCreatorWindow : EditorWindow
{
    private const string DefaultOutputFolder = "Assets/DATA/SHOPS";

    private AccessorySlotType _slot = AccessorySlotType.Glasses;
    private string _idPrefix = "GL";
    private string _outputFolder = DefaultOutputFolder;

    [MenuItem("Tools/Shop/Accessories/Create Presets From Selected Prefabs")]
    public static void Open()
    {
        var window = GetWindow<AccessoryPresetBatchCreatorWindow>("Accessory Presets");
        window.minSize = new Vector2(420f, 240f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "Select accessory prefabs in Project, choose slot type + id prefix, then create AccessoryPreset assets.",
            MessageType.Info);

        _slot = (AccessorySlotType)EditorGUILayout.EnumPopup("Slot Type", _slot);
        _idPrefix = EditorGUILayout.TextField("ID Prefix", _idPrefix);

        using (new EditorGUILayout.HorizontalScope())
        {
            _outputFolder = EditorGUILayout.TextField("Output Folder", _outputFolder);
            if (GUILayout.Button("Use Selected Folder", GUILayout.Width(150f)))
                TryUseSelectedFolder();
        }

        var prefabs = GetSelectedPrefabs();
        EditorGUILayout.LabelField($"Selected Prefabs: {prefabs.Count}");

        using (new EditorGUI.DisabledScope(prefabs.Count == 0))
        {
            if (GUILayout.Button("Create Accessory Presets"))
                CreatePresets(prefabs);
        }
    }

    private void TryUseSelectedFolder()
    {
        var selected = Selection.activeObject;
        if (selected == null) return;

        string path = AssetDatabase.GetAssetPath(selected);
        if (string.IsNullOrWhiteSpace(path)) return;

        if (AssetDatabase.IsValidFolder(path))
        {
            _outputFolder = path;
            return;
        }

        int slash = path.LastIndexOf('/');
        if (slash > 0)
            _outputFolder = path.Substring(0, slash);
    }

    private void CreatePresets(List<GameObject> prefabs)
    {
        string folder = NormalizeFolder(_outputFolder);
        if (!IsValidAssetsFolder(folder))
        {
            EditorUtility.DisplayDialog("Accessory Presets", "Output Folder must be inside Assets.", "OK");
            return;
        }

        EnsureFolderExists(folder);

        string prefix = NormalizePrefix(_idPrefix);
        var created = new List<Object>(prefabs.Count);

        for (int i = 0; i < prefabs.Count; i++)
        {
            var prefab = prefabs[i];
            if (prefab == null) continue;

            string id = string.IsNullOrEmpty(prefix) ? i.ToString() : $"{prefix}_{i}";
            string presetName = $"Accessory Preset {prefab.name}";

            var preset = ScriptableObject.CreateInstance<AccessoryPreset>();
            preset.name = presetName;

            var so = new SerializedObject(preset);

            var slotProp = so.FindProperty("slot");
            if (slotProp != null)
                slotProp.enumValueIndex = (int)_slot;

            var prefabKeyProp = so.FindProperty("prefabAddressKey");
            if (prefabKeyProp != null)
                prefabKeyProp.stringValue = AssetDatabase.GetAssetPath(prefab);

            var idProp = so.FindProperty("id");
            if (idProp != null)
                idProp.stringValue = id;

            so.ApplyModifiedPropertiesWithoutUndo();

            string filePath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{presetName}.asset");
            AssetDatabase.CreateAsset(preset, filePath);
            EditorUtility.SetDirty(preset);
            created.Add(preset);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (created.Count > 0)
        {
            Selection.objects = created.ToArray();
            EditorGUIUtility.PingObject(created[0]);
        }

        Debug.Log($"AccessoryPresetBatchCreator: created {created.Count} preset(s), slot={_slot}, prefix='{prefix}'.");
    }

    private static List<GameObject> GetSelectedPrefabs()
    {
        var list = new List<GameObject>();
        var uniquePaths = new HashSet<string>();

        Object[] selected = Selection.objects;
        for (int i = 0; i < selected.Length; i++)
        {
            var obj = selected[i];
            if (obj == null) continue;

            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrWhiteSpace(path)) continue;
            if (!path.EndsWith(".prefab")) continue;
            if (!uniquePaths.Add(path)) continue;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            list.Add(prefab);
        }

        list.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase));
        return list;
    }

    private static string NormalizePrefix(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;

        string prefix = value.Trim();
        while (prefix.EndsWith("_"))
            prefix = prefix.Substring(0, prefix.Length - 1);

        return prefix;
    }

    private static string NormalizeFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return DefaultOutputFolder;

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
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string[] parts = folderPath.Split('/');
        if (parts.Length == 0) return;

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

