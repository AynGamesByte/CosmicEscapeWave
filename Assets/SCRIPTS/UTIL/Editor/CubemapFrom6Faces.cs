using UnityEngine;
using UnityEditor;
using System.IO;

public class CubemapFrom6Faces : EditorWindow
{
    private Texture2D right;
    private Texture2D left;
    private Texture2D up;
    private Texture2D down;
    private Texture2D front;
    private Texture2D back;

    private string savePath = "Assets/GeneratedCubemap.cubemap";

    [MenuItem("Tools/Create Cubemap From 6 Faces")]
    public static void ShowWindow()
    {
        GetWindow<CubemapFrom6Faces>("Cubemap Builder");
    }

    private void OnGUI()
    {
        GUILayout.Label("Assign 6 square textures", EditorStyles.boldLabel);

        right = (Texture2D)EditorGUILayout.ObjectField("Right (+X)", right, typeof(Texture2D), false);
        left  = (Texture2D)EditorGUILayout.ObjectField("Left (-X)", left, typeof(Texture2D), false);
        up    = (Texture2D)EditorGUILayout.ObjectField("Up (+Y)", up, typeof(Texture2D), false);
        down  = (Texture2D)EditorGUILayout.ObjectField("Down (-Y)", down, typeof(Texture2D), false);
        front = (Texture2D)EditorGUILayout.ObjectField("Front (+Z)", front, typeof(Texture2D), false);
        back  = (Texture2D)EditorGUILayout.ObjectField("Back (-Z)", back, typeof(Texture2D), false);

        savePath = EditorGUILayout.TextField("Save Path", savePath);

        GUILayout.Space(10);

        if (GUILayout.Button("Create Cubemap"))
        {
            CreateCubemap();
        }
    }

    private void CreateCubemap()
    {
        if (right == null || left == null || up == null || down == null || front == null || back == null)
        {
            EditorUtility.DisplayDialog("Error", "Assign all 6 textures.", "OK");
            return;
        }

        int size = right.width;

        if (right.height != size || left.width != size || left.height != size ||
            up.width != size || up.height != size || down.width != size || down.height != size ||
            front.width != size || front.height != size || back.width != size || back.height != size)
        {
            EditorUtility.DisplayDialog("Error", "All textures must be square and the same size.", "OK");
            return;
        }

        EnsureReadable(right);
        EnsureReadable(left);
        EnsureReadable(up);
        EnsureReadable(down);
        EnsureReadable(front);
        EnsureReadable(back);

        Cubemap cubemap = new Cubemap(size, TextureFormat.RGBA32, false);

        cubemap.SetPixels(right.GetPixels(), CubemapFace.PositiveX);
        cubemap.SetPixels(left.GetPixels(), CubemapFace.NegativeX);
        cubemap.SetPixels(up.GetPixels(), CubemapFace.PositiveY);
        cubemap.SetPixels(down.GetPixels(), CubemapFace.NegativeY);
        cubemap.SetPixels(front.GetPixels(), CubemapFace.PositiveZ);
        cubemap.SetPixels(back.GetPixels(), CubemapFace.NegativeZ);

        cubemap.Apply();

        AssetDatabase.CreateAsset(cubemap, savePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Done", $"Cubemap saved to:\n{savePath}", "OK");
    }

    private void EnsureReadable(Texture2D tex)
    {
        string path = AssetDatabase.GetAssetPath(tex);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

        if (importer != null && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}