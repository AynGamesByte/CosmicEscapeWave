using UnityEditor;
using UnityEngine;

public static class FacePresetAutoFillUtility
{
    private static readonly string[] HeadTokens = { "_m_head_" };

    public static void FillFromSource(FacePreset preset, Transform sourceRoot, bool logWarnings = true)
    {
        if (preset == null || sourceRoot == null) return;

        if (!TryGetFaceMaterialFromSource(sourceRoot, out var faceMaterial))
        {
            if (logWarnings)
                Debug.LogWarning($"FacePresetAutoFill: head renderer not found under '{sourceRoot.name}'.", preset);
            return;
        }

        string materialPath = AssetDatabase.GetAssetPath(faceMaterial);
        if (string.IsNullOrWhiteSpace(materialPath))
        {
            if (logWarnings)
                Debug.LogWarning($"FacePresetAutoFill: material path is empty for '{faceMaterial.name}'.", preset);
            return;
        }

        preset.faceMaterialAddressKey = materialPath;
    }

    public static bool TryGetFaceMaterialFromSource(Transform sourceRoot, out Material faceMaterial)
    {
        faceMaterial = null;
        if (sourceRoot == null) return false;

        Transform headNode = FindDirectChildByNameContainsAny(sourceRoot, HeadTokens);
        if (!TryGetSharedMaterials(headNode, out var mats))
            return false;

        faceMaterial = FirstNonNull(mats);
        return faceMaterial != null;
    }

    private static Transform FindDirectChildByNameContainsAny(Transform root, string[] tokens)
    {
        if (root == null || tokens == null || tokens.Length == 0) return null;

        for (int t = 0; t < tokens.Length; t++)
        {
            var found = FindDirectChildByNameContains(root, tokens[t]);
            if (found != null) return found;
        }

        return null;
    }

    private static Transform FindDirectChildByNameContains(Transform root, string tokenLower)
    {
        if (root == null || string.IsNullOrWhiteSpace(tokenLower)) return null;

        tokenLower = tokenLower.ToLowerInvariant();
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i);
            if (child == null) continue;

            if (child.name.ToLowerInvariant().Contains(tokenLower))
                return child;
        }

        return null;
    }

    private static bool TryGetSharedMaterials(Transform node, out Material[] mats)
    {
        mats = null;
        if (node == null) return false;

        var skinned = node.GetComponent<SkinnedMeshRenderer>();
        if (skinned != null)
        {
            mats = skinned.sharedMaterials;
            return mats != null && mats.Length > 0;
        }

        var mesh = node.GetComponent<MeshRenderer>();
        if (mesh != null)
        {
            mats = mesh.sharedMaterials;
            return mats != null && mats.Length > 0;
        }

        return false;
    }

    private static Material FirstNonNull(Material[] mats)
    {
        if (mats == null) return null;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null) return mats[i];
        }

        return null;
    }
}
