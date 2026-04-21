using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public sealed class BrainrotIncomeProgressionWindow : EditorWindow
{
    private const string DefaultDefinitionsFolder = "Assets/DATA/BRAINROTS/BRAINROTS";

    private static readonly Regex IdNumberRegex = new Regex(@"BR_(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [SerializeField] private string definitionsFolder = DefaultDefinitionsFolder;
    [SerializeField] private double firstIncome = 100d;
    [SerializeField] private double randomStepMin = 80d;
    [SerializeField] private double randomStepMax = 120d;
    [SerializeField] private double upgradeCostMultiplier = 5d;
    [SerializeField] private bool logDetailed = true;

    private Vector2 _reportScroll;
    private string _lastReport = "No run yet.";

    [MenuItem("Tools/Brainrots/Apply Income Progression")]
    public static void Open()
    {
        var window = GetWindow<BrainrotIncomeProgressionWindow>("Income Progression");
        window.minSize = new Vector2(760f, 420f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "Sort BrainrotDefinition assets by numeric part of ID (BR_X), then apply:\n" +
            "First item gets FirstIncome.\n" +
            "Each next item gets previous income + random value in [Min Step, Max Step].\n" +
            "Every income value is rounded down to tens (467 -> 460).\n" +
            "BaseUpgradeCost = BaseIncomePerSec * UpgradeCostMultiplier",
            MessageType.Info);

        DrawFolderField("Definitions Folder", ref definitionsFolder);

        firstIncome = EditorGUILayout.DoubleField("First Income", firstIncome);
        randomStepMin = EditorGUILayout.DoubleField("Random Step Min", randomStepMin);
        randomStepMax = EditorGUILayout.DoubleField("Random Step Max", randomStepMax);
        upgradeCostMultiplier = EditorGUILayout.DoubleField("Upgrade Cost Multiplier", upgradeCostMultiplier);
        logDetailed = EditorGUILayout.Toggle("Log Detailed", logDetailed);

        EditorGUILayout.Space(8f);
        using (new EditorGUI.DisabledScope(!IsValidAssetsFolder(definitionsFolder)))
        {
            if (GUILayout.Button("Apply Progression"))
                ApplyProgression();
        }

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Last Report", EditorStyles.boldLabel);
        _reportScroll = EditorGUILayout.BeginScrollView(_reportScroll);
        EditorGUILayout.TextArea(_lastReport, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private void ApplyProgression()
    {
        string folder = NormalizeFolder(definitionsFolder);
        if (!IsValidAssetsFolder(folder))
        {
            EditorUtility.DisplayDialog("Income Progression", "Definitions Folder must be inside Assets.", "OK");
            return;
        }

        var definitions = CollectDefinitions(folder);
        var sorted = new List<DefinitionEntry>(definitions.Count);
        var skipped = new List<BrainrotDefinition>();

        for (int i = 0; i < definitions.Count; i++)
        {
            BrainrotDefinition def = definitions[i];
            if (def == null)
                continue;

            if (!TryParseIdNumber(def.id, out int number))
            {
                skipped.Add(def);
                continue;
            }

            sorted.Add(new DefinitionEntry(def, number));
        }

        sorted.Sort((a, b) =>
        {
            int byNumber = a.number.CompareTo(b.number);
            if (byNumber != 0) return byNumber;
            return string.Compare(a.definition.name, b.definition.name, StringComparison.OrdinalIgnoreCase);
        });

        double startIncome = RoundDownToTens(Math.Max(0d, firstIncome));
        double stepMin = Math.Max(0d, Math.Min(randomStepMin, randomStepMax));
        double stepMax = Math.Max(0d, Math.Max(randomStepMin, randomStepMax));
        double upgradeMult = Math.Max(0d, upgradeCostMultiplier);

        int changed = 0;
        var changedLines = new List<string>(sorted.Count);
        double currentIncome = startIncome;

        for (int i = 0; i < sorted.Count; i++)
        {
            BrainrotDefinition def = sorted[i].definition;
            double stepApplied = 0d;
            if (i > 0)
            {
                stepApplied = UnityEngine.Random.Range((float)stepMin, (float)stepMax);
                currentIncome = RoundDownToTens(currentIncome + stepApplied);
            }

            double income = currentIncome;
            double upgradeCost = RoundDownToTens(income * upgradeMult);

            bool isChanged = !NearlyEqual(def.baseIncomePerSec, income) || !NearlyEqual(def.baseUpgradeCost, upgradeCost);
            if (!isChanged)
                continue;

            def.baseIncomePerSec = income;
            def.baseUpgradeCost = upgradeCost;
            EditorUtility.SetDirty(def);

            changed++;
            changedLines.Add(
                i == 0
                    ? $"- {def.name} | id={def.id} | income={income:0} | upgradeBase={upgradeCost:0}"
                    : $"- {def.name} | id={def.id} | step+={stepApplied:0.##} | income={income:0} | upgradeBase={upgradeCost:0}");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        _lastReport = BuildReport(definitions.Count, sorted.Count, changed, skipped, changedLines);

        if (logDetailed)
            Debug.Log(_lastReport);
        else
            Debug.Log($"Income progression applied. changed={changed}, sorted={sorted.Count}, skipped={skipped.Count}");
    }

    private static List<BrainrotDefinition> CollectDefinitions(string folder)
    {
        var result = new List<BrainrotDefinition>(128);
        string[] guids = AssetDatabase.FindAssets("t:BrainrotDefinition", new[] { folder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            var def = AssetDatabase.LoadAssetAtPath<BrainrotDefinition>(path);
            if (def != null)
                result.Add(def);
        }

        return result;
    }

    private static string BuildReport(
        int totalDefinitions,
        int sortedById,
        int changed,
        List<BrainrotDefinition> skipped,
        List<string> changedLines)
    {
        var sb = new StringBuilder(4096);
        sb.AppendLine("=== Brainrot Income Progression Report ===");
        sb.AppendLine($"Definitions total: {totalDefinitions}");
        sb.AppendLine($"Definitions with valid BR_X id: {sortedById}");
        sb.AppendLine($"Changed: {changed}");
        sb.AppendLine($"Skipped (invalid id): {skipped.Count}");
        sb.AppendLine();

        if (skipped.Count > 0)
        {
            sb.AppendLine("[Skipped: Invalid ID]");
            for (int i = 0; i < skipped.Count; i++)
            {
                BrainrotDefinition def = skipped[i];
                sb.AppendLine($"- {def.name} | id='{def.id}'");
            }
            sb.AppendLine();
        }

        if (changedLines.Count > 0)
        {
            sb.AppendLine("[Changed]");
            for (int i = 0; i < changedLines.Count; i++)
                sb.AppendLine(changedLines[i]);
        }

        return sb.ToString();
    }

    private static bool TryParseIdNumber(string id, out int number)
    {
        number = -1;
        if (string.IsNullOrWhiteSpace(id))
            return false;

        Match match = IdNumberRegex.Match(id.Trim());
        if (!match.Success)
            return false;

        return int.TryParse(match.Groups[1].Value, out number);
    }

    private static bool NearlyEqual(double a, double b)
    {
        return Math.Abs(a - b) <= 0.0000001d;
    }

    private static double RoundDownToTens(double value)
    {
        if (value <= 0d)
            return 0d;

        return Math.Floor(value / 10d) * 10d;
    }

    private static void DrawFolderField(string label, ref string value)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            value = EditorGUILayout.TextField(label, value);
            if (GUILayout.Button("Use Selected Folder", GUILayout.Width(160f)))
                TryUseSelectedFolder(ref value);
        }

        if (!IsValidAssetsFolder(value))
            EditorGUILayout.HelpBox($"{label} must be inside Assets.", MessageType.Warning);
    }

    private static void TryUseSelectedFolder(ref string value)
    {
        UnityEngine.Object selected = Selection.activeObject;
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

        int slash = path.LastIndexOf('/');
        if (slash > 0)
            value = path.Substring(0, slash);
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

    private readonly struct DefinitionEntry
    {
        public readonly BrainrotDefinition definition;
        public readonly int number;

        public DefinitionEntry(BrainrotDefinition definition, int number)
        {
            this.definition = definition;
            this.number = number;
        }
    }
}
