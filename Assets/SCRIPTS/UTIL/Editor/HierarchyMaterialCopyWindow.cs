using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HierarchyMaterialCopyWindow : EditorWindow
{
    [SerializeField] private GameObject sourceRoot;
    [SerializeField] private List<GameObject> targetRoots = new();
    [SerializeField] private bool autoIncludeBots = true;
    [SerializeField] private bool autoIncludeCharacter = true;
    [SerializeField] private bool requireSameRendererType = true;
    [SerializeField] private bool requireSameMaterialSlotCount = true;

    private Vector2 _scroll;
    private string _lastResult = string.Empty;

    [MenuItem("Tools/Characters/Copy Materials By Renderer Name")]
    private static void OpenWindow()
    {
        GetWindow<HierarchyMaterialCopyWindow>("Copy Materials");
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Select a source BOT root with the correct materials, then copy sharedMaterials to target BOTs/Character by matching child renderer paths first and names second.",
            MessageType.Info);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
            sourceRoot = (GameObject)EditorGUILayout.ObjectField("Source Root", sourceRoot, typeof(GameObject), true);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Use Selection"))
                    UseSelection();

                if (GUILayout.Button("Auto Find Targets"))
                    AutoFindTargetsInActiveScene();
            }
        }

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("Target Filter", EditorStyles.boldLabel);
            autoIncludeBots = EditorGUILayout.ToggleLeft("Include objects named BOT*", autoIncludeBots);
            autoIncludeCharacter = EditorGUILayout.ToggleLeft("Include object named Character", autoIncludeCharacter);
            requireSameRendererType = EditorGUILayout.ToggleLeft("Require same renderer type", requireSameRendererType);
            requireSameMaterialSlotCount = EditorGUILayout.ToggleLeft("Require same material slot count", requireSameMaterialSlotCount);
        }

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField($"Targets ({targetRoots.Count})", EditorStyles.boldLabel);
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MinHeight(180f));

            int removeAt = -1;
            for (int i = 0; i < targetRoots.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    targetRoots[i] = (GameObject)EditorGUILayout.ObjectField(targetRoots[i], typeof(GameObject), true);
                    if (GUILayout.Button("X", GUILayout.Width(24f)))
                        removeAt = i;
                }
            }

            if (removeAt >= 0)
                targetRoots.RemoveAt(removeAt);

            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Add Empty Target Slot"))
                targetRoots.Add(null);
        }

        using (new EditorGUI.DisabledScope(sourceRoot == null || targetRoots.Count == 0))
        {
            if (GUILayout.Button("Copy Materials", GUILayout.Height(32f)))
                CopyMaterials();
        }

        if (!string.IsNullOrEmpty(_lastResult))
            EditorGUILayout.HelpBox(_lastResult, MessageType.None);
    }

    private void UseSelection()
    {
        GameObject active = Selection.activeGameObject;
        if (active == null)
        {
            _lastResult = "Selection is empty.";
            return;
        }

        sourceRoot = active;
        targetRoots.Clear();

        foreach (GameObject selected in Selection.gameObjects)
        {
            if (selected == null || selected == sourceRoot)
                continue;

            AddUniqueTarget(selected);
        }

        _lastResult = $"Source: {sourceRoot.name}. Targets: {targetRoots.Count}.";
    }

    private void AutoFindTargetsInActiveScene()
    {
        targetRoots.Clear();

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            _lastResult = "No loaded active scene.";
            return;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
            CollectMatchingObjectsRecursive(root.transform);

        if (sourceRoot != null)
            targetRoots.RemoveAll(t => t == null || t == sourceRoot);

        _lastResult = $"Found {targetRoots.Count} target roots in active scene.";
    }

    private void CollectMatchingObjectsRecursive(Transform current)
    {
        if (current == null)
            return;

        if (MatchesAutoTargetName(current.name))
            AddUniqueTarget(current.gameObject);

        for (int i = 0; i < current.childCount; i++)
            CollectMatchingObjectsRecursive(current.GetChild(i));
    }

    private bool MatchesAutoTargetName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return false;

        if (autoIncludeBots && objectName.StartsWith("BOT", StringComparison.OrdinalIgnoreCase))
            return true;

        if (autoIncludeCharacter && string.Equals(objectName, "Character", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    private void AddUniqueTarget(GameObject target)
    {
        if (target == null)
            return;

        if (!targetRoots.Contains(target))
            targetRoots.Add(target);
    }

    private void CopyMaterials()
    {
        if (sourceRoot == null)
        {
            _lastResult = "Source root is missing.";
            return;
        }

        Renderer[] sourceRenderers = sourceRoot.GetComponentsInChildren<Renderer>(true);
        if (sourceRenderers.Length == 0)
        {
            _lastResult = "Source root has no renderers.";
            return;
        }

        Dictionary<string, Renderer> sourceByPath = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, List<Renderer>> sourceByName = new(StringComparer.OrdinalIgnoreCase);

        foreach (Renderer renderer in sourceRenderers)
        {
            if (renderer == null)
                continue;

            string path = GetRelativePath(sourceRoot.transform, renderer.transform);
            sourceByPath[path] = renderer;

            if (!sourceByName.TryGetValue(renderer.name, out List<Renderer> list))
            {
                list = new List<Renderer>();
                sourceByName.Add(renderer.name, list);
            }

            list.Add(renderer);
        }

        int changedRendererCount = 0;
        int processedTargetCount = 0;
        HashSet<Scene> dirtyScenes = new();

        foreach (GameObject targetRoot in targetRoots)
        {
            if (targetRoot == null || targetRoot == sourceRoot)
                continue;

            Renderer[] targetRenderers = targetRoot.GetComponentsInChildren<Renderer>(true);
            if (targetRenderers.Length == 0)
                continue;

            processedTargetCount++;

            foreach (Renderer targetRenderer in targetRenderers)
            {
                if (targetRenderer == null)
                    continue;

                Renderer sourceRenderer = FindMatchingSourceRenderer(targetRoot.transform, targetRenderer, sourceByPath, sourceByName);
                if (sourceRenderer == null)
                    continue;

                if (requireSameRendererType && sourceRenderer.GetType() != targetRenderer.GetType())
                    continue;

                Material[] sourceMaterials = sourceRenderer.sharedMaterials;
                if (requireSameMaterialSlotCount && sourceMaterials.Length != targetRenderer.sharedMaterials.Length)
                    continue;

                Undo.RecordObject(targetRenderer, "Copy Renderer Materials");
                targetRenderer.sharedMaterials = (Material[])sourceMaterials.Clone();
                PrefabUtility.RecordPrefabInstancePropertyModifications(targetRenderer);
                EditorUtility.SetDirty(targetRenderer);
                changedRendererCount++;

                if (targetRenderer.gameObject.scene.IsValid())
                    dirtyScenes.Add(targetRenderer.gameObject.scene);
            }
        }

        foreach (Scene dirtyScene in dirtyScenes)
            EditorSceneManager.MarkSceneDirty(dirtyScene);

        _lastResult = $"Processed targets: {processedTargetCount}. Updated renderers: {changedRendererCount}.";
    }

    private Renderer FindMatchingSourceRenderer(
        Transform targetRootTransform,
        Renderer targetRenderer,
        Dictionary<string, Renderer> sourceByPath,
        Dictionary<string, List<Renderer>> sourceByName)
    {
        string relativePath = GetRelativePath(targetRootTransform, targetRenderer.transform);
        if (sourceByPath.TryGetValue(relativePath, out Renderer pathMatch))
            return pathMatch;

        if (!sourceByName.TryGetValue(targetRenderer.name, out List<Renderer> candidates) || candidates.Count == 0)
            return null;

        foreach (Renderer candidate in candidates)
        {
            if (candidate == null)
                continue;

            if (requireSameRendererType && candidate.GetType() != targetRenderer.GetType())
                continue;

            if (requireSameMaterialSlotCount && candidate.sharedMaterials.Length != targetRenderer.sharedMaterials.Length)
                continue;

            return candidate;
        }

        return candidates[0];
    }

    private static string GetRelativePath(Transform root, Transform target)
    {
        if (root == null || target == null)
            return string.Empty;

        if (root == target)
            return string.Empty;

        Stack<string> names = new();
        Transform current = target;

        while (current != null)
        {
            if (current == root)
                return string.Join("/", names.ToArray());

            names.Push(current.name);

            current = current.parent;
        }

        return target.name;
    }
}
