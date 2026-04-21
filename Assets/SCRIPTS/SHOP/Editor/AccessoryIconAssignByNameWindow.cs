using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

public sealed class AccessoryIconAssignByNameWindow : EditorWindow
{
    private const string DefaultPresetsFolder = "Assets/DATA/SHOPS";
    private const string DefaultIconsFolder = "Assets/Textures/Icons";

    [SerializeField] private string presetsFolder = DefaultPresetsFolder;
    [SerializeField] private string iconsFolder = DefaultIconsFolder;
    [SerializeField] private string presetPrefixToTrim = "Accessory Preset ";
    [SerializeField] private string iconPrefixToTrim = string.Empty;
    [SerializeField] private bool overwriteExistingIcons = true;

    [MenuItem("Tools/Shop/Accessories/Assign Icons By Name")]
    public static void Open()
    {
        var window = GetWindow<AccessoryIconAssignByNameWindow>("Assign Accessory Icons");
        window.minSize = new Vector2(560f, 260f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "Matches AccessoryPreset <-> Sprite by normalized names.\n" +
            "Rule: remove configured prefix, then compare names (case-insensitive, symbols ignored).",
            MessageType.Info);

        DrawFolderField("Presets Folder", ref presetsFolder);
        DrawFolderField("Icons Folder", ref iconsFolder);

        presetPrefixToTrim = EditorGUILayout.TextField("Preset Prefix To Remove", presetPrefixToTrim);
        iconPrefixToTrim = EditorGUILayout.TextField("Icon Prefix To Remove", iconPrefixToTrim);
        overwriteExistingIcons = EditorGUILayout.Toggle("Overwrite Existing Icon", overwriteExistingIcons);

        EditorGUILayout.Space(6f);

        using (new EditorGUI.DisabledScope(!IsValidAssetsFolder(presetsFolder) || !IsValidAssetsFolder(iconsFolder)))
        {
            if (GUILayout.Button("Assign Icons"))
                AssignIcons();
        }
    }

    private void DrawFolderField(string label, ref string value)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            value = EditorGUILayout.TextField(label, value);
            if (GUILayout.Button("Use Selected Folder", GUILayout.Width(160f)))
            {
                TryUseSelectedFolder(ref value);
            }
        }

        if (!IsValidAssetsFolder(value))
        {
            EditorGUILayout.HelpBox($"{label} must be inside Assets.", MessageType.Warning);
        }
    }

    private void AssignIcons()
    {
        string normalizedPresetsFolder = NormalizeFolder(presetsFolder);
        string normalizedIconsFolder = NormalizeFolder(iconsFolder);

        if (!IsValidAssetsFolder(normalizedPresetsFolder) || !IsValidAssetsFolder(normalizedIconsFolder))
        {
            EditorUtility.DisplayDialog("Assign Accessory Icons", "Folders must be inside Assets.", "OK");
            return;
        }

        Dictionary<string, Sprite> spriteByKey = CollectSprites(normalizedIconsFolder, iconPrefixToTrim, out int duplicateSpriteKeys);
        if (spriteByKey.Count == 0)
        {
            EditorUtility.DisplayDialog("Assign Accessory Icons", "No sprites found in Icons Folder.", "OK");
            return;
        }

        string[] presetGuids = AssetDatabase.FindAssets("t:AccessoryPreset", new[] { normalizedPresetsFolder });
        if (presetGuids.Length == 0)
        {
            EditorUtility.DisplayDialog("Assign Accessory Icons", "No AccessoryPreset assets found in Presets Folder.", "OK");
            return;
        }

        int matched = 0;
        int assigned = 0;
        int skippedByExisting = 0;
        int notMatched = 0;

        for (int i = 0; i < presetGuids.Length; i++)
        {
            string presetPath = AssetDatabase.GUIDToAssetPath(presetGuids[i]);
            var preset = AssetDatabase.LoadAssetAtPath<AccessoryPreset>(presetPath);
            if (preset == null)
                continue;

            string key = BuildMatchKey(preset.name, presetPrefixToTrim);
            if (string.IsNullOrEmpty(key))
            {
                notMatched++;
                continue;
            }

            if (!spriteByKey.TryGetValue(key, out Sprite sprite))
            {
                notMatched++;
                continue;
            }

            matched++;

            if (!overwriteExistingIcons && !string.IsNullOrWhiteSpace(preset.IconAddressKey))
            {
                skippedByExisting++;
                continue;
            }

            if (AssignIconKeyToPreset(preset, sprite))
                assigned++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"AccessoryIconAssignByName: presets={presetGuids.Length}, sprites={spriteByKey.Count}, " +
            $"matched={matched}, assigned={assigned}, skippedExisting={skippedByExisting}, " +
            $"notMatched={notMatched}, duplicateSpriteKeys={duplicateSpriteKeys}.");
    }

    private static Dictionary<string, Sprite> CollectSprites(string folder, string prefixToTrim, out int duplicateKeys)
    {
        var result = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        duplicateKeys = 0;

        string[] spriteGuids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
        for (int i = 0; i < spriteGuids.Length; i++)
        {
            string spritePath = AssetDatabase.GUIDToAssetPath(spriteGuids[i]);
            if (string.IsNullOrWhiteSpace(spritePath))
                continue;

            UnityEngine.Object[] assetsAtPath = AssetDatabase.LoadAllAssetsAtPath(spritePath);
            for (int j = 0; j < assetsAtPath.Length; j++)
            {
                var sprite = assetsAtPath[j] as Sprite;
                if (sprite == null)
                    continue;

                string key = BuildMatchKey(sprite.name, prefixToTrim);
                if (string.IsNullOrEmpty(key))
                    continue;

                if (result.ContainsKey(key))
                {
                    duplicateKeys++;
                    continue;
                }

                result.Add(key, sprite);
            }
        }

        return result;
    }

    private static bool AssignIconKeyToPreset(AccessoryPreset preset, Sprite sprite)
    {
        if (preset == null || sprite == null)
            return false;

        string iconPath = AssetDatabase.GetAssetPath(sprite);
        if (string.IsNullOrWhiteSpace(iconPath))
            return false;

        var so = new SerializedObject(preset);
        var iconKeyProp = so.FindProperty("iconAddressKey");
        if (iconKeyProp == null)
            return false;

        if (string.Equals(iconKeyProp.stringValue, iconPath, StringComparison.Ordinal))
            return false;

        iconKeyProp.stringValue = iconPath;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(preset);
        return true;
    }

    private static string BuildMatchKey(string rawName, string prefixToTrim)
    {
        if (string.IsNullOrWhiteSpace(rawName))
            return string.Empty;

        string name = rawName.Trim();
        if (!string.IsNullOrWhiteSpace(prefixToTrim) &&
            name.StartsWith(prefixToTrim, StringComparison.OrdinalIgnoreCase))
        {
            name = name.Substring(prefixToTrim.Length);
        }

        name = name.Trim();
        if (name.Length == 0)
            return string.Empty;

        var sb = new StringBuilder(name.Length);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsLetterOrDigit(c))
                sb.Append(char.ToLowerInvariant(c));
        }

        return sb.ToString();
    }

    private static void TryUseSelectedFolder(ref string value)
    {
        var selected = Selection.activeObject;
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

    private static string NormalizeFolder(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "Assets";

        string normalized = path.Replace('\\', '/').Trim();
        while (normalized.EndsWith("/"))
            normalized = normalized.Substring(0, normalized.Length - 1);

        return normalized;
    }

    private static bool IsValidAssetsFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return false;

        return folder == "Assets" || folder.StartsWith("Assets/");
    }
}
