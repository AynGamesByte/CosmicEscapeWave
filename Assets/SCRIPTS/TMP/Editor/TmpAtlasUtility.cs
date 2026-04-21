using System.IO;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class TmpAtlasUtility
{
    [MenuItem("Tools/TMP/Export Atlas (Selected Font)")]
    private static void ExportAtlasFromSelectedFont()
    {
        TMP_FontAsset font = Selection.activeObject as TMP_FontAsset;
        if (font == null)
        {
            EditorUtility.DisplayDialog("TMP Atlas Export", "Select TMP Font Asset first.", "OK");
            return;
        }

        Texture2D atlas = GetFirstAtlas(font);
        if (atlas == null)
        {
            EditorUtility.DisplayDialog("TMP Atlas Export", "Selected font has no atlas texture.", "OK");
            return;
        }

        string defaultName = font.name + " Atlas.png";
        string savePath = EditorUtility.SaveFilePanelInProject(
            "Export TMP Atlas",
            defaultName,
            "png",
            "Choose where to save atlas PNG.");

        if (string.IsNullOrEmpty(savePath))
            return;

        Texture2D readableCopy = CreateReadableCopy(atlas);
        try
        {
            File.WriteAllBytes(savePath, readableCopy.EncodeToPNG());
            AssetDatabase.ImportAsset(savePath, ImportAssetOptions.ForceUpdate);
            ConfigureImportedAtlas(savePath);
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("TMP Atlas Export", "Atlas exported:\n" + savePath, "OK");
        }
        finally
        {
            if (readableCopy != null)
                Object.DestroyImmediate(readableCopy);
        }
    }

    [MenuItem("Tools/TMP/Replace Atlas (Select Font + Texture)")]
    private static void ReplaceAtlasForSelectedFont()
    {
        TMP_FontAsset font = null;
        Texture2D texture = null;

        Object[] selected = Selection.objects;
        for (int i = 0; i < selected.Length; i++)
        {
            if (selected[i] is TMP_FontAsset selectedFont)
                font = selectedFont;
            else if (selected[i] is Texture2D selectedTexture)
                texture = selectedTexture;
        }

        if (font == null || texture == null)
        {
            EditorUtility.DisplayDialog(
                "TMP Atlas Replace",
                "Select 2 assets together:\n1) TMP Font Asset\n2) Texture2D atlas PNG",
                "OK");
            return;
        }

        Texture2D oldAtlas = GetFirstAtlas(font);

        SerializedObject so = new SerializedObject(font);
        SerializedProperty atlases = so.FindProperty("m_AtlasTextures");
        if (atlases == null)
        {
            EditorUtility.DisplayDialog("TMP Atlas Replace", "Could not find m_AtlasTextures in font asset.", "OK");
            return;
        }

        if (atlases.arraySize == 0)
            atlases.arraySize = 1;

        atlases.GetArrayElementAtIndex(0).objectReferenceValue = texture;
        so.ApplyModifiedPropertiesWithoutUndo();

        int updatedMaterials = UpdateRelatedTmpMaterials(font, oldAtlas, texture);

        EditorUtility.SetDirty(font);
        TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, font);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "TMP Atlas Replace",
            $"Atlas replaced for font:\n{font.name}\nUpdated TMP materials: {updatedMaterials}",
            "OK");
    }

    [MenuItem("Tools/TMP/Export Atlas (Selected Font)", true)]
    private static bool ValidateExportAtlasFromSelectedFont()
    {
        return Selection.activeObject is TMP_FontAsset;
    }

    private static Texture2D GetFirstAtlas(TMP_FontAsset font)
    {
        if (font == null)
            return null;

        Texture2D[] atlases = font.atlasTextures;
        if (atlases != null && atlases.Length > 0)
            return atlases[0];

        return font.atlasTexture;
    }

    private static Texture2D CreateReadableCopy(Texture2D source)
    {
        int width = Mathf.Max(1, source.width);
        int height = Mathf.Max(1, source.height);

        RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        RenderTexture previous = RenderTexture.active;

        Graphics.Blit(source, rt);
        RenderTexture.active = rt;

        Texture2D readable = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        readable.Apply(false, false);

        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        return readable;
    }

    private static void ConfigureImportedAtlas(string assetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
            return;

        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = false;
        importer.alphaIsTransparency = false;
        importer.mipmapEnabled = false;
        importer.isReadable = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.filterMode = FilterMode.Bilinear;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
    }

    private static int UpdateRelatedTmpMaterials(TMP_FontAsset font, Texture2D oldAtlas, Texture2D newAtlas)
    {
        if (font == null || newAtlas == null)
            return 0;

        var materials = new HashSet<Material>();

        if (font.material != null)
            materials.Add(font.material);

        string fontPath = AssetDatabase.GetAssetPath(font);
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fontPath);
        for (int i = 0; i < subAssets.Length; i++)
        {
            if (subAssets[i] is Material subMaterial)
                materials.Add(subMaterial);
        }

        string[] materialGuids = AssetDatabase.FindAssets("t:Material");
        for (int i = 0; i < materialGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(materialGuids[i]);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == null)
                continue;

            // Limit to TMP materials only.
            string shaderName = mat.shader.name;
            if (string.IsNullOrWhiteSpace(shaderName) || shaderName.IndexOf("TextMeshPro", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            bool referencesOldAtlas =
                (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") == oldAtlas) ||
                (mat.HasProperty("_FaceTex") && mat.GetTexture("_FaceTex") == oldAtlas) ||
                (mat.HasProperty("_OutlineTex") && mat.GetTexture("_OutlineTex") == oldAtlas);

            if (referencesOldAtlas)
                materials.Add(mat);
        }

        int changedCount = 0;
        foreach (Material mat in materials)
        {
            if (mat == null)
                continue;

            bool changed = false;
            changed |= SetTextureIfDifferent(mat, "_MainTex", newAtlas);
            changed |= SetTextureIfDifferent(mat, "_FaceTex", newAtlas);
            changed |= SetTextureIfDifferent(mat, "_OutlineTex", newAtlas);

            if (!changed)
                continue;

            EditorUtility.SetDirty(mat);
            changedCount++;
        }

        return changedCount;
    }

    private static bool SetTextureIfDifferent(Material material, string propertyName, Texture texture)
    {
        if (material == null || string.IsNullOrWhiteSpace(propertyName) || !material.HasProperty(propertyName))
            return false;

        if (material.GetTexture(propertyName) == texture)
            return false;

        material.SetTexture(propertyName, texture);
        return true;
    }
}
