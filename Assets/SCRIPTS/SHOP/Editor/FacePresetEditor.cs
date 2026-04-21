using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(FacePreset))]
public sealed class FacePresetEditor : Editor
{
    private Transform _sourceRoot;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(12f);
        EditorGUILayout.LabelField("Auto Fill", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Scans only direct children of Source Root (depth 1).\n" +
            "_m_head_: Face material (first material slot)",
            MessageType.Info);

        _sourceRoot = (Transform)EditorGUILayout.ObjectField(
            "Source Root",
            _sourceRoot,
            typeof(Transform),
            true);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Use Selected") && Selection.activeTransform != null)
                _sourceRoot = Selection.activeTransform;

            using (new EditorGUI.DisabledScope(_sourceRoot == null))
            {
                if (GUILayout.Button("Fill From Character"))
                {
                    var preset = (FacePreset)target;
                    Undo.RecordObject(preset, "Auto Fill Face Preset");
                    FacePresetAutoFillUtility.FillFromSource(preset, _sourceRoot, true);
                    EditorUtility.SetDirty(preset);
                }
            }
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Batch Create", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Select one or more source roots in Hierarchy and create unique FacePreset assets by head material.",
            MessageType.None);

        if (GUILayout.Button("Create Unique Face Presets From Selected Roots"))
            FacePresetBatchCreator.CreateUniqueFromSelectedRoots();
    }
}
