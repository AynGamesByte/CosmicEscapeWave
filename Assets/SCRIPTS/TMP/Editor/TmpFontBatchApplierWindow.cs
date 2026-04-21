using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class TmpFontBatchApplierWindow : EditorWindow
{
    private TMP_FontAsset targetFont;
    private DefaultAsset searchFolder;
    private bool syncFontMaterial = true;

    [MenuItem("Tools/TMP/Batch Apply TMP Font")]
    private static void OpenWindow()
    {
        GetWindow<TmpFontBatchApplierWindow>("TMP Font Apply");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Batch Apply TMP Font", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        targetFont = (TMP_FontAsset)EditorGUILayout.ObjectField("Target Font", targetFont, typeof(TMP_FontAsset), false);
        searchFolder = (DefaultAsset)EditorGUILayout.ObjectField("Search Folder", searchFolder, typeof(DefaultAsset), false);
        syncFontMaterial = EditorGUILayout.ToggleLeft("Sync Material With Font", syncFontMaterial);

        EditorGUILayout.HelpBox(
            "Applies the selected TMP font to all TMP_Text components in open scenes and/or prefab assets.",
            MessageType.Info);

        using (new EditorGUI.DisabledScope(targetFont == null))
        {
            if (GUILayout.Button("Apply To Open Scenes"))
                ApplyToOpenScenes();

            if (GUILayout.Button("Apply To Prefabs In Folder"))
                ApplyToPrefabsInFolder();

            if (GUILayout.Button("Apply To Open Scenes And Prefabs"))
            {
                ApplyToOpenScenes();
                ApplyToPrefabsInFolder();
            }
        }
    }

    private void ApplyToOpenScenes()
    {
        int updatedCount = 0;
        TMP_Text[] texts = Resources.FindObjectsOfTypeAll<TMP_Text>();
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null || !text.gameObject.scene.IsValid())
                continue;

            if (ApplyFont(text))
            {
                updatedCount++;
                EditorUtility.SetDirty(text);
                EditorSceneManager.MarkSceneDirty(text.gameObject.scene);
            }
        }

        Debug.Log($"[TMP Font Apply] Updated {updatedCount} TMP components in open scenes.", this);
    }

    private void ApplyToPrefabsInFolder()
    {
        string[] folders = ResolveSearchFolders();
        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", folders);
        int updatedPrefabCount = 0;
        int updatedTextCount = 0;

        for (int i = 0; i < prefabGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
            if (string.IsNullOrWhiteSpace(path))
                continue;

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(path);
            if (prefabRoot == null)
                continue;

            bool prefabChanged = false;
            TMP_Text[] texts = prefabRoot.GetComponentsInChildren<TMP_Text>(true);
            for (int t = 0; t < texts.Length; t++)
            {
                if (!ApplyFont(texts[t]))
                    continue;

                prefabChanged = true;
                updatedTextCount++;
                EditorUtility.SetDirty(texts[t]);
            }

            if (prefabChanged)
            {
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, path);
                updatedPrefabCount++;
            }

            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[TMP Font Apply] Updated {updatedTextCount} TMP components in {updatedPrefabCount} prefabs.", this);
    }

    private bool ApplyFont(TMP_Text text)
    {
        if (text == null || targetFont == null)
            return false;

        bool changed = false;

        if (text.font != targetFont)
        {
            Undo.RecordObject(text, "Apply TMP Font");
            text.font = targetFont;
            changed = true;
        }

        if (syncFontMaterial && targetFont.material != null && text.fontSharedMaterial != targetFont.material)
        {
            if (!changed)
                Undo.RecordObject(text, "Apply TMP Font Material");

            text.fontSharedMaterial = targetFont.material;
            changed = true;
        }

        return changed;
    }

    private string[] ResolveSearchFolders()
    {
        if (searchFolder == null)
            return new[] { "Assets" };

        string path = AssetDatabase.GetAssetPath(searchFolder);
        if (string.IsNullOrWhiteSpace(path) || !AssetDatabase.IsValidFolder(path))
            return new[] { "Assets" };

        return new[] { path };
    }
}
