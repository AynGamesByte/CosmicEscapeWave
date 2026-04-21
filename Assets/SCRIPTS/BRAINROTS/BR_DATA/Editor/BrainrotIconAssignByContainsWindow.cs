using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

public sealed class BrainrotIconAssignByContainsWindow : EditorWindow
{
    private const string DefaultDefinitionsFolder = "Assets/DATA/BRAINROTS/BRAINROTS";
    private const string DefaultIconsFolder = "Assets/Textures/Icons";

    [SerializeField] private string definitionsFolder = DefaultDefinitionsFolder;
    [SerializeField] private string iconsFolder = DefaultIconsFolder;
    [SerializeField] private string iconPrefixToRemove = string.Empty;
    [SerializeField] private bool overwriteExistingIcons = true;

    [MenuItem("Tools/Brainrots/Assign Icons By Contains")]
    public static void Open()
    {
        var window = GetWindow<BrainrotIconAssignByContainsWindow>("Assign Brainrot Icons");
        window.minSize = new Vector2(620f, 240f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "Match rule:\n" +
            "1) Remove prefix from icon name.\n" +
            "2) If resulting icon token is contained in BrainrotDefinition name/displayName/id, assign icon.",
            MessageType.Info);

        DrawFolderField("Brainrot Definitions Folder", ref definitionsFolder);
        DrawFolderField("Icons Folder", ref iconsFolder);
        iconPrefixToRemove = EditorGUILayout.TextField("Icon Prefix To Remove", iconPrefixToRemove);
        overwriteExistingIcons = EditorGUILayout.Toggle("Overwrite Existing Icon", overwriteExistingIcons);

        EditorGUILayout.Space(6f);

        using (new EditorGUI.DisabledScope(!IsValidAssetsFolder(definitionsFolder) || !IsValidAssetsFolder(iconsFolder)))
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
        string normalizedDefinitionsFolder = NormalizeFolder(definitionsFolder);
        string normalizedIconsFolder = NormalizeFolder(iconsFolder);

        if (!IsValidAssetsFolder(normalizedDefinitionsFolder) || !IsValidAssetsFolder(normalizedIconsFolder))
        {
            EditorUtility.DisplayDialog("Assign Brainrot Icons", "Folders must be inside Assets.", "OK");
            return;
        }

        List<IconTokenEntry> iconTokens = CollectIconTokens(normalizedIconsFolder, iconPrefixToRemove, out int duplicateTokenCount);
        if (iconTokens.Count == 0)
        {
            EditorUtility.DisplayDialog("Assign Brainrot Icons", "No valid icon tokens found in Icons Folder.", "OK");
            return;
        }

        string[] definitionGuids = AssetDatabase.FindAssets("t:BrainrotDefinition", new[] { normalizedDefinitionsFolder });
        if (definitionGuids.Length == 0)
        {
            EditorUtility.DisplayDialog("Assign Brainrot Icons", "No BrainrotDefinition assets found.", "OK");
            return;
        }

        int matched = 0;
        int assigned = 0;
        int skippedByExisting = 0;
        int notMatched = 0;

        for (int i = 0; i < definitionGuids.Length; i++)
        {
            string definitionPath = AssetDatabase.GUIDToAssetPath(definitionGuids[i]);
            var definition = AssetDatabase.LoadAssetAtPath<BrainrotDefinition>(definitionPath);
            if (definition == null)
                continue;

            if (!overwriteExistingIcons && !string.IsNullOrWhiteSpace(definition.iconAddressKey))
            {
                skippedByExisting++;
                continue;
            }

            string definitionMatchText = BuildDefinitionMatchText(definition);
            if (string.IsNullOrEmpty(definitionMatchText))
            {
                notMatched++;
                continue;
            }

            Sprite matchedSprite = FindBestMatch(definitionMatchText, iconTokens);
            if (matchedSprite == null)
            {
                notMatched++;
                continue;
            }

            matched++;

            if (AssignIconKey(definition, matchedSprite))
                assigned++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"BrainrotIconAssignByContains: definitions={definitionGuids.Length}, iconTokens={iconTokens.Count}, " +
            $"matched={matched}, assigned={assigned}, skippedExisting={skippedByExisting}, notMatched={notMatched}, " +
            $"duplicateTokens={duplicateTokenCount}.");
    }

    private static List<IconTokenEntry> CollectIconTokens(string iconsFolderPath, string prefixToRemove, out int duplicateTokenCount)
    {
        var result = new List<IconTokenEntry>(128);
        var seenTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        duplicateTokenCount = 0;

        string[] spriteGuids = AssetDatabase.FindAssets("t:Sprite", new[] { iconsFolderPath });
        for (int i = 0; i < spriteGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(spriteGuids[i]);
            if (string.IsNullOrWhiteSpace(path))
                continue;

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int j = 0; j < assets.Length; j++)
            {
                var sprite = assets[j] as Sprite;
                if (sprite == null)
                    continue;

                string token = BuildIconToken(sprite.name, prefixToRemove);
                if (string.IsNullOrWhiteSpace(token))
                    continue;

                if (!seenTokens.Add(token))
                {
                    duplicateTokenCount++;
                    continue;
                }

                result.Add(new IconTokenEntry(token, sprite));
            }
        }

        return result;
    }

    private static Sprite FindBestMatch(string definitionMatchText, List<IconTokenEntry> tokens)
    {
        Sprite best = null;
        int bestLength = -1;

        for (int i = 0; i < tokens.Count; i++)
        {
            IconTokenEntry entry = tokens[i];
            if (string.IsNullOrEmpty(entry.token))
                continue;

            if (!definitionMatchText.Contains(entry.token))
                continue;

            int length = entry.token.Length;
            if (length <= bestLength)
                continue;

            best = entry.sprite;
            bestLength = length;
        }

        return best;
    }

    private static string BuildDefinitionMatchText(BrainrotDefinition definition)
    {
        if (definition == null)
            return string.Empty;

        string raw = $"{definition.name} {definition.displayName} {definition.id}";
        return NormalizeToken(raw);
    }

    private static string BuildIconToken(string iconName, string prefixToRemove)
    {
        if (string.IsNullOrWhiteSpace(iconName))
            return string.Empty;

        string value = iconName.Trim();
        if (!string.IsNullOrWhiteSpace(prefixToRemove) &&
            value.StartsWith(prefixToRemove, StringComparison.OrdinalIgnoreCase))
        {
            value = value.Substring(prefixToRemove.Length);
        }

        return NormalizeToken(value);
    }

    private static string NormalizeToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var sb = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (char.IsLetterOrDigit(c))
                sb.Append(char.ToLowerInvariant(c));
        }

        return sb.ToString();
    }

    private static bool AssignIconKey(BrainrotDefinition definition, Sprite sprite)
    {
        if (definition == null || sprite == null)
            return false;

        string iconPath = AssetDatabase.GetAssetPath(sprite);
        if (string.IsNullOrWhiteSpace(iconPath))
            return false;

        var so = new SerializedObject(definition);
        SerializedProperty keyProp = so.FindProperty("iconAddressKey");
        if (keyProp == null)
            return false;

        if (string.Equals(keyProp.stringValue, iconPath, StringComparison.Ordinal))
            return false;

        keyProp.stringValue = iconPath;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(definition);
        return true;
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

    private static string NormalizeFolder(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "Assets";

        string normalized = path.Replace('\\', '/').Trim();
        while (normalized.EndsWith("/"))
            normalized = normalized.Substring(0, normalized.Length - 1);

        return normalized;
    }

    private static bool IsValidAssetsFolder(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        return path == "Assets" || path.StartsWith("Assets/");
    }

    private readonly struct IconTokenEntry
    {
        public readonly string token;
        public readonly Sprite sprite;

        public IconTokenEntry(string token, Sprite sprite)
        {
            this.token = token;
            this.sprite = sprite;
        }
    }
}
