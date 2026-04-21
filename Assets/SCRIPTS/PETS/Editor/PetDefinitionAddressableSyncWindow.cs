using UnityEditor;
using UnityEngine;

public sealed class PetDefinitionAddressableSyncWindow : EditorWindow
{
    private const string DefaultDefinitionsFolder = "Assets/DATA/PETS";

    [SerializeField] private string definitionsFolder = DefaultDefinitionsFolder;
    [SerializeField] private bool overwriteExistingKeys;
    [SerializeField] private bool clearLegacyReferencesAfterSync = true;

    [MenuItem("Tools/Pets/Sync Addressable Keys")]
    public static void Open()
    {
        PetDefinitionAddressableSyncWindow window = GetWindow<PetDefinitionAddressableSyncWindow>("Pet Addressables");
        window.minSize = new Vector2(520f, 190f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "Copies icon/prefab paths from old direct references into pet address keys.\n" +
            "Use this once after you assign the assets in PetDefinition.",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            definitionsFolder = EditorGUILayout.TextField("Definitions Folder", definitionsFolder);
            if (GUILayout.Button("Use Selected Folder", GUILayout.Width(160f)))
                TryUseSelectedFolder(ref definitionsFolder);
        }

        overwriteExistingKeys = EditorGUILayout.Toggle("Overwrite Existing Keys", overwriteExistingKeys);
        clearLegacyReferencesAfterSync = EditorGUILayout.Toggle("Clear Legacy Refs", clearLegacyReferencesAfterSync);

        EditorGUILayout.Space(8f);

        using (new EditorGUI.DisabledScope(!IsValidAssetsFolder(definitionsFolder)))
        {
            if (GUILayout.Button("Sync Pet Addressable Keys"))
                Sync();
        }
    }

    private void Sync()
    {
        string folder = NormalizeFolder(definitionsFolder);
        if (!IsValidAssetsFolder(folder))
        {
            EditorUtility.DisplayDialog("Pet Addressables", "Folder must be inside Assets.", "OK");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:PetDefinition", new[] { folder });
        if (guids.Length == 0)
        {
            EditorUtility.DisplayDialog("Pet Addressables", "No PetDefinition assets found.", "OK");
            return;
        }

        int changedCount = 0;

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            PetDefinition definition = AssetDatabase.LoadAssetAtPath<PetDefinition>(path);
            if (definition == null)
                continue;

            bool changed = false;
            string currentIconKey = definition.IconAddressKey;
            string currentPrefabKey = definition.PrefabAddressKey;

            if ((overwriteExistingKeys || string.IsNullOrWhiteSpace(currentIconKey)) && definition.EditorLegacyIcon != null)
            {
                string iconPath = AssetDatabase.GetAssetPath(definition.EditorLegacyIcon);
                if (!string.IsNullOrWhiteSpace(iconPath) && !string.Equals(currentIconKey, iconPath))
                {
                    definition.EditorSetIconAddressKey(iconPath);
                    changed = true;
                }
            }

            if ((overwriteExistingKeys || string.IsNullOrWhiteSpace(currentPrefabKey)) && definition.EditorLegacyPrefab != null)
            {
                string prefabPath = AssetDatabase.GetAssetPath(definition.EditorLegacyPrefab);
                if (!string.IsNullOrWhiteSpace(prefabPath) && !string.Equals(currentPrefabKey, prefabPath))
                {
                    definition.EditorSetPrefabAddressKey(prefabPath);
                    changed = true;
                }
            }

            if (clearLegacyReferencesAfterSync &&
                (definition.EditorLegacyIcon != null || definition.EditorLegacyPrefab != null))
            {
                definition.EditorClearLegacyReferences();
                changed = true;
            }

            if (!changed)
                continue;

            EditorUtility.SetDirty(definition);
            changedCount++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Pet Addressables",
            $"Processed: {guids.Length}\nChanged: {changedCount}",
            "OK");
    }

    private static void TryUseSelectedFolder(ref string value)
    {
        Object selected = Selection.activeObject;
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

        int slashIndex = path.LastIndexOf('/');
        if (slashIndex > 0)
            value = path.Substring(0, slashIndex);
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
}
