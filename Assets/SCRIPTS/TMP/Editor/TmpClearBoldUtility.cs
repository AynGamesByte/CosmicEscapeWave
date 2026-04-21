using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TmpClearBoldUtility
{
    [MenuItem("Tools/TMP/Clear Bold/In Open Scenes")]
    private static void ClearBoldInOpenScenes()
    {
        int changedTexts = 0;
        int changedScenes = 0;

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.IsValid() || !scene.isLoaded)
                continue;

            bool sceneChanged = false;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                TMP_Text[] texts = roots[r].GetComponentsInChildren<TMP_Text>(true);
                for (int t = 0; t < texts.Length; t++)
                {
                    if (!TryClearBold(texts[t]))
                        continue;

                    changedTexts++;
                    sceneChanged = true;
                }
            }

            if (sceneChanged)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                changedScenes++;
            }
        }

        Debug.Log($"[TMP] Clear Bold in open scenes: texts changed = {changedTexts}, scenes changed = {changedScenes}");
        EditorUtility.DisplayDialog("TMP Clear Bold", $"Done.\n\nChanged texts: {changedTexts}\nChanged scenes: {changedScenes}", "OK");
    }

    [MenuItem("Tools/TMP/Clear Bold/In Selected Prefabs")]
    private static void ClearBoldInSelectedPrefabs()
    {
        List<string> prefabPaths = CollectSelectedPrefabPaths();
        if (prefabPaths.Count == 0)
        {
            EditorUtility.DisplayDialog("TMP Clear Bold", "Select a prefab or a folder with prefabs in the Project window.", "OK");
            return;
        }

        int changedPrefabs = 0;
        int changedTexts = 0;

        for (int i = 0; i < prefabPaths.Count; i++)
        {
            string path = prefabPaths[i];
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            bool prefabChanged = false;

            try
            {
                TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
                for (int t = 0; t < texts.Length; t++)
                {
                    if (!TryClearBold(texts[t]))
                        continue;

                    changedTexts++;
                    prefabChanged = true;
                }

                if (prefabChanged)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    changedPrefabs++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[TMP] Clear Bold in selected prefabs: texts changed = {changedTexts}, prefabs changed = {changedPrefabs}");
        EditorUtility.DisplayDialog("TMP Clear Bold", $"Done.\n\nChanged texts: {changedTexts}\nChanged prefabs: {changedPrefabs}", "OK");
    }

    [MenuItem("Tools/TMP/Clear Bold/In Selected Prefabs", true)]
    private static bool ValidateClearBoldInSelectedPrefabs()
    {
        return Selection.objects != null && Selection.objects.Length > 0;
    }

    private static bool TryClearBold(TMP_Text text)
    {
        if (text == null)
            return false;

        FontStyles current = text.fontStyle;
        if ((current & FontStyles.Bold) == 0)
            return false;

        Undo.RecordObject(text, "Clear TMP Bold");
        text.fontStyle = current & ~FontStyles.Bold;
        EditorUtility.SetDirty(text);
        return true;
    }

    private static List<string> CollectSelectedPrefabPaths()
    {
        HashSet<string> result = new HashSet<string>();
        Object[] selection = Selection.objects;
        for (int i = 0; i < selection.Length; i++)
        {
            Object current = selection[i];
            if (current == null)
                continue;

            string path = AssetDatabase.GetAssetPath(current);
            if (string.IsNullOrWhiteSpace(path))
                continue;

            if (AssetDatabase.IsValidFolder(path))
            {
                string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { path });
                for (int g = 0; g < guids.Length; g++)
                {
                    string prefabPath = AssetDatabase.GUIDToAssetPath(guids[g]);
                    if (!string.IsNullOrWhiteSpace(prefabPath))
                        result.Add(prefabPath);
                }

                continue;
            }

            if (path.EndsWith(".prefab"))
                result.Add(path);
        }

        return new List<string>(result);
    }
}
