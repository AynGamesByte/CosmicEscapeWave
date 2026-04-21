using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class OutfitPresetAutoFillUtility
{
    private static readonly string[] BodyTokens = { "_m_body_", "body_" };
    private static readonly string[] ArmLeftTokens = { "_m_arm_l_", "_arm_l_" };
    private static readonly string[] LegLeftTokens = { "_m_leg_l", "leg_l_" };

    public static void FillFromSource(OutfitPreset preset, Transform sourceRoot, bool logWarnings = true)
    {
        if (preset == null || sourceRoot == null) return;

        Transform bodyNode = FindDirectChildByNameContainsAny(sourceRoot, BodyTokens);
        Transform armLeftNode = FindDirectChildByNameContainsAny(sourceRoot, ArmLeftTokens);
        Transform legLeftNode = FindDirectChildByNameContainsAny(sourceRoot, LegLeftTokens);

        if (TryGetSharedMaterials(bodyNode, out var bodyMats))
            preset.bodyMaterialAddressKey = ToAddressKey(FirstNonNull(bodyMats));
        else if (logWarnings)
            Debug.LogWarning($"OutfitPresetAutoFill: body renderer not found under '{sourceRoot.name}'.", preset);

        if (TryGetSharedMaterials(armLeftNode, out var armMats))
        {
            preset.armExtraMaterialAddressKeys = BuildAddressArray(GetMaterialOrNull(armMats, 0));
            preset.armMaterialAddressKeys = BuildAddressArray(GetMaterialOrNull(armMats, 1), GetMaterialOrNull(armMats, 2));
        }
        else if (logWarnings)
        {
            Debug.LogWarning($"OutfitPresetAutoFill: arm_l renderer not found under '{sourceRoot.name}'.", preset);
        }

        if (TryGetSharedMaterials(legLeftNode, out var legMats))
            preset.legMaterialAddressKey = ToAddressKey(FirstNonNull(legMats));
        else if (logWarnings)
            Debug.LogWarning($"OutfitPresetAutoFill: leg_l renderer not found under '{sourceRoot.name}'.", preset);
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

    private static Material GetMaterialOrNull(Material[] mats, int index)
    {
        if (mats == null) return null;
        if (index < 0 || index >= mats.Length) return null;
        return mats[index];
    }

    private static string[] BuildAddressArray(params Material[] values)
    {
        if (values == null || values.Length == 0) return new string[0];

        var result = new List<string>(values.Length);
        for (int i = 0; i < values.Length; i++)
        {
            string key = ToAddressKey(values[i]);
            if (!string.IsNullOrWhiteSpace(key))
                result.Add(key);
        }

        return result.ToArray();
    }

    private static string ToAddressKey(Material material)
    {
        if (material == null)
            return string.Empty;

        string path = AssetDatabase.GetAssetPath(material);
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        return path.Replace('\\', '/').Trim();
    }
}
