using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public sealed class OutfitIconAssignByNumberWindow : EditorWindow
{
    private const string DefaultPresetsFolder = "Assets/DATA/SHOPS";
    private const string DefaultIconsFolder = "Assets/Textures/Icons";
    private static readonly Regex NumberRegex = new Regex(@"\d+", RegexOptions.Compiled);

    [SerializeField] private string presetsFolder = DefaultPresetsFolder;
    [SerializeField] private string iconsFolder = DefaultIconsFolder;
    [SerializeField] private bool overwriteExistingIcons = true;

    [MenuItem("Tools/Shop/Outfits/Assign Icons By Number")]
    public static void Open()
    {
        var window = GetWindow<OutfitIconAssignByNumberWindow>("Assign Outfit Icons");
        window.minSize = new Vector2(560f, 210f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "Assigns icon to OutfitPreset by matching number in names.\n" +
            "Example: icon 'OP_12_Icon' -> 'Outfit Preset 12'.",
            MessageType.Info);

        DrawFolderField("Presets Folder", ref presetsFolder);
        DrawFolderField("Icons Folder", ref iconsFolder);
        overwriteExistingIcons = EditorGUILayout.Toggle("Overwrite Existing Icon", overwriteExistingIcons);

        EditorGUILayout.Space(6f);

        using (new EditorGUI.DisabledScope(!IsValidAssetsFolder(presetsFolder) || !IsValidAssetsFolder(iconsFolder)))
        {
            if (GUILayout.Button("Assign Icons"))
                AssignIcons();
        }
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

    private void AssignIcons()
    {
        string normalizedPresetsFolder = NormalizeFolder(presetsFolder);
        string normalizedIconsFolder = NormalizeFolder(iconsFolder);

        if (!IsValidAssetsFolder(normalizedPresetsFolder) || !IsValidAssetsFolder(normalizedIconsFolder))
        {
            EditorUtility.DisplayDialog("Assign Outfit Icons", "Folders must be inside Assets.", "OK");
            return;
        }

        Dictionary<int, Sprite> spriteByNumber = CollectSpritesByNumber(normalizedIconsFolder, out int duplicateSpriteNumbers);
        if (spriteByNumber.Count == 0)
        {
            EditorUtility.DisplayDialog("Assign Outfit Icons", "No icon sprites with numbers found.", "OK");
            return;
        }

        string[] presetGuids = AssetDatabase.FindAssets("t:OutfitPreset", new[] { normalizedPresetsFolder });
        if (presetGuids.Length == 0)
        {
            EditorUtility.DisplayDialog("Assign Outfit Icons", "No OutfitPreset assets found.", "OK");
            return;
        }

        int matched = 0;
        int assigned = 0;
        int notMatched = 0;
        int noNumberInPresetName = 0;
        int skippedByExisting = 0;

        for (int i = 0; i < presetGuids.Length; i++)
        {
            string presetPath = AssetDatabase.GUIDToAssetPath(presetGuids[i]);
            var preset = AssetDatabase.LoadAssetAtPath<OutfitPreset>(presetPath);
            if (preset == null)
                continue;

            if (!TryExtractLastNumber(preset.name, out int number))
            {
                noNumberInPresetName++;
                continue;
            }

            if (!spriteByNumber.TryGetValue(number, out Sprite sprite))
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
            $"OutfitIconAssignByNumber: presets={presetGuids.Length}, sprites={spriteByNumber.Count}, " +
            $"matched={matched}, assigned={assigned}, skippedExisting={skippedByExisting}, " +
            $"notMatched={notMatched}, noNumberInPresetName={noNumberInPresetName}, " +
            $"duplicateSpriteNumbers={duplicateSpriteNumbers}.");
    }

    private static Dictionary<int, Sprite> CollectSpritesByNumber(string folder, out int duplicateNumbers)
    {
        var result = new Dictionary<int, Sprite>();
        duplicateNumbers = 0;

        string[] spriteGuids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
        for (int i = 0; i < spriteGuids.Length; i++)
        {
            string spritePath = AssetDatabase.GUIDToAssetPath(spriteGuids[i]);
            if (string.IsNullOrWhiteSpace(spritePath))
                continue;

            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(spritePath);
            for (int j = 0; j < assets.Length; j++)
            {
                var sprite = assets[j] as Sprite;
                if (sprite == null)
                    continue;

                if (!TryExtractLastNumber(sprite.name, out int number))
                    continue;

                if (result.ContainsKey(number))
                {
                    duplicateNumbers++;
                    continue;
                }

                result.Add(number, sprite);
            }
        }

        return result;
    }

    private static bool AssignIconKeyToPreset(OutfitPreset preset, Sprite sprite)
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

        if (string.Equals(iconKeyProp.stringValue, iconPath, System.StringComparison.Ordinal))
            return false;

        iconKeyProp.stringValue = iconPath;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(preset);
        return true;
    }

    private static bool TryExtractLastNumber(string text, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        MatchCollection matches = NumberRegex.Matches(text);
        if (matches.Count == 0)
            return false;

        return int.TryParse(matches[matches.Count - 1].Value, out value);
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
