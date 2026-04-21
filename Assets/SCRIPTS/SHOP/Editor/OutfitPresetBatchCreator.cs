using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class OutfitPresetBatchCreator
{
    private const string PresetFolder = "Assets/DATA/SHOPS";
    private static readonly Regex NumberRegex = new Regex(@"\d+", RegexOptions.Compiled);

    [MenuItem("Tools/Shop/Outfits/Create Outfit Presets From Selected Roots")]
    public static void CreateFromSelectedRootsMenu()
    {
        CreateFromSelectedRoots();
    }

    public static void CreateFromSelectedRoots()
    {
        Transform[] roots = CollectSelectedRoots();
        if (roots.Length == 0)
        {
            EditorUtility.DisplayDialog("Outfit Presets", "Select one or more source roots in the Hierarchy.", "OK");
            return;
        }

        EnsureFolderExists(PresetFolder);

        var usedIndices = CollectUsedIndices();
        int nextIndex = GetNextFreeIndex(usedIndices, 0);

        var created = new List<Object>(roots.Length);

        for (int i = 0; i < roots.Length; i++)
        {
            Transform root = roots[i];
            if (root == null) continue;

            int index;
            if (!TryExtractLastNumber(root.name, out index) || usedIndices.Contains(index))
                index = GetNextFreeIndex(usedIndices, nextIndex);

            usedIndices.Add(index);
            nextIndex = index + 1;

            string presetName = $"Outfit Preset {index}";
            string itemId = $"OP_{index}";

            var preset = ScriptableObject.CreateInstance<OutfitPreset>();
            preset.name = presetName;

            SetShopId(preset, itemId);
            OutfitPresetAutoFillUtility.FillFromSource(preset, root, true);

            string path = AssetDatabase.GenerateUniqueAssetPath($"{PresetFolder}/{presetName}.asset");
            AssetDatabase.CreateAsset(preset, path);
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

        Debug.Log($"OutfitPresetBatchCreator: created {created.Count} preset(s) in '{PresetFolder}'.");
    }

    private static Transform[] CollectSelectedRoots()
    {
        var result = new List<Transform>();
        Transform[] selected = Selection.transforms;
        if (selected == null) return result.ToArray();

        for (int i = 0; i < selected.Length; i++)
        {
            Transform t = selected[i];
            if (t == null) continue;
            if (EditorUtility.IsPersistent(t)) continue;

            result.Add(t);
        }

        return result.ToArray();
    }

    private static HashSet<int> CollectUsedIndices()
    {
        var indices = new HashSet<int>();

        string[] guids = AssetDatabase.FindAssets("t:OutfitPreset", new[] { PresetFolder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrWhiteSpace(path)) continue;

            var preset = AssetDatabase.LoadAssetAtPath<OutfitPreset>(path);
            if (preset == null) continue;

            if (TryExtractLastNumber(preset.name, out int fromName))
                indices.Add(fromName);

            if (TryExtractLastNumber(ReadSerializedShopId(preset), out int fromId))
                indices.Add(fromId);
        }

        return indices;
    }

    private static string ReadSerializedShopId(OutfitPreset preset)
    {
        if (preset == null) return string.Empty;

        var so = new SerializedObject(preset);
        var idProp = so.FindProperty("id");
        return idProp != null ? idProp.stringValue : string.Empty;
    }

    private static void SetShopId(OutfitPreset preset, string id)
    {
        if (preset == null) return;

        var so = new SerializedObject(preset);
        var idProp = so.FindProperty("id");
        if (idProp == null) return;

        idProp.stringValue = id;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static int GetNextFreeIndex(HashSet<int> used, int startFrom)
    {
        int idx = Mathf.Max(0, startFrom);
        while (used.Contains(idx))
            idx++;

        return idx;
    }

    private static bool TryExtractLastNumber(string text, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        MatchCollection matches = NumberRegex.Matches(text);
        if (matches.Count == 0) return false;

        string candidate = matches[matches.Count - 1].Value;
        return int.TryParse(candidate, out value);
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
