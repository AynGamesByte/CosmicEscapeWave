using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(OutfitPreset))]
public sealed class OutfitPresetEditor : Editor
{
    private Transform _sourceRoot;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(12f);
        EditorGUILayout.LabelField("Auto Fill", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Scans only direct children of Source Root (depth 1).\n" +
            "_m_body_: Body material (slot 0)\n" +
            "_m_arm_l_: Arm extra material (slot 0), arm materials (slots 1 and 2)\n" +
            "_m_leg_l: Leg material (slot 0)",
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
                    var preset = (OutfitPreset)target;
                    Undo.RecordObject(preset, "Auto Fill Outfit Preset");
                    OutfitPresetAutoFillUtility.FillFromSource(preset, _sourceRoot, true);
                    EditorUtility.SetDirty(preset);
                }
            }
        }

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Batch Create", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Select one or more source roots in the Hierarchy and create OutfitPreset assets in one click.",
            MessageType.None);

        if (GUILayout.Button("Create Presets From Selected Roots"))
            OutfitPresetBatchCreator.CreateFromSelectedRoots();
    }
}
