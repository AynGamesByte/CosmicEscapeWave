using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class ShopPresetPriceRandomizerWindow : EditorWindow
{
    private const string DefaultFolder = "Assets/DATA/SHOPS";

    private string _searchFolder = DefaultFolder;
    private bool _includeOutfits = true;
    private bool _includeFaces = true;
    private bool _includeAccessories = true;
    private string _currencyId = "money";
    private long _minPrice = 100;
    private long _maxPrice = 1000;
    private bool _overwriteExisting = true;

    [MenuItem("Tools/Shop/Pricing/Randomize Preset Prices")]
    public static void Open()
    {
        var window = GetWindow<ShopPresetPriceRandomizerWindow>("Preset Pricing");
        window.minSize = new Vector2(440f, 280f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "Assign random prices to OutfitPreset / FacePreset / AccessoryPreset in the selected folder.",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            _searchFolder = EditorGUILayout.TextField("Search Folder", _searchFolder);
            if (GUILayout.Button("Use Selected Folder", GUILayout.Width(160f)))
                TryUseSelectedFolder();
        }

        EditorGUILayout.Space(6f);
        _includeOutfits = EditorGUILayout.ToggleLeft("Include Outfit Presets", _includeOutfits);
        _includeFaces = EditorGUILayout.ToggleLeft("Include Face Presets", _includeFaces);
        _includeAccessories = EditorGUILayout.ToggleLeft("Include Accessory Presets", _includeAccessories);

        EditorGUILayout.Space(6f);
        _currencyId = EditorGUILayout.TextField("Currency Id", _currencyId);
        _minPrice = EditorGUILayout.LongField("Min Price", _minPrice);
        _maxPrice = EditorGUILayout.LongField("Max Price", _maxPrice);
        _overwriteExisting = EditorGUILayout.ToggleLeft("Overwrite Existing Price", _overwriteExisting);

        EditorGUILayout.Space(10f);
        using (new EditorGUI.DisabledScope(!CanApply()))
        {
            if (GUILayout.Button("Apply Random Prices", GUILayout.Height(34f)))
                ApplyRandomPrices();
        }
    }

    private bool CanApply()
    {
        if (!_includeOutfits && !_includeFaces && !_includeAccessories)
            return false;

        if (string.IsNullOrWhiteSpace(_searchFolder))
            return false;

        return true;
    }

    private void TryUseSelectedFolder()
    {
        Object selected = Selection.activeObject;
        if (selected == null) return;

        string path = AssetDatabase.GetAssetPath(selected);
        if (string.IsNullOrWhiteSpace(path)) return;

        if (AssetDatabase.IsValidFolder(path))
        {
            _searchFolder = path;
            return;
        }

        int slash = path.LastIndexOf('/');
        if (slash > 0)
            _searchFolder = path.Substring(0, slash);
    }

    private void ApplyRandomPrices()
    {
        string folder = NormalizeFolder(_searchFolder);
        if (!IsAssetsFolder(folder))
        {
            EditorUtility.DisplayDialog("Preset Pricing", "Search Folder must be inside Assets.", "OK");
            return;
        }

        string currency = string.IsNullOrWhiteSpace(_currencyId) ? "money" : _currencyId.Trim();
        long min = _minPrice;
        long max = _maxPrice;
        if (min > max)
            (min, max) = (max, min);
        if (min < 0) min = 0;
        if (max < 0) max = 0;

        int processed = 0;
        int changed = 0;
        int outfits = 0;
        int faces = 0;
        int accessories = 0;

        if (_includeOutfits)
            ProcessType<OutfitPreset>(folder, currency, min, max, ref processed, ref changed, ref outfits);
        if (_includeFaces)
            ProcessType<FacePreset>(folder, currency, min, max, ref processed, ref changed, ref faces);
        if (_includeAccessories)
            ProcessType<AccessoryPreset>(folder, currency, min, max, ref processed, ref changed, ref accessories);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"PresetPricing: processed={processed}, changed={changed} | outfits={outfits}, faces={faces}, accessories={accessories} | folder={folder} | range=[{min}..{max}] {currency}");
    }

    private void ProcessType<T>(
        string folder,
        string currencyId,
        long min,
        long max,
        ref int processed,
        ref int changed,
        ref int changedTypeCount) where T : ShopItemDefinition
    {
        List<T> assets = LoadAssetsInFolder<T>(folder);
        for (int i = 0; i < assets.Count; i++)
        {
            T asset = assets[i];
            if (asset == null) continue;
            processed++;

            var so = new SerializedObject(asset);
            SerializedProperty costProp = so.FindProperty("cost");
            if (costProp == null) continue;

            if (!_overwriteExisting && costProp.arraySize > 0)
                continue;

            long price = RandomRangeLongInclusive(min, max);
            costProp.arraySize = 1;
            SerializedProperty costEntry = costProp.GetArrayElementAtIndex(0);
            costEntry.FindPropertyRelative("id").stringValue = currencyId;
            costEntry.FindPropertyRelative("amount").longValue = price;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            changed++;
            changedTypeCount++;
        }
    }

    private static List<T> LoadAssetsInFolder<T>(string folder) where T : Object
    {
        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder });
        var list = new List<T>(guids.Length);

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                list.Add(asset);
        }

        return list;
    }

    private static long RandomRangeLongInclusive(long min, long max)
    {
        if (max <= min)
            return min;

        double t = Random.value;
        double value = min + ((max - min + 1d) * t);
        long result = (long)value;
        if (result > max) result = max;
        if (result < min) result = min;
        return result;
    }

    private static string NormalizeFolder(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return DefaultFolder;

        string normalized = path.Replace('\\', '/').Trim();
        while (normalized.EndsWith("/"))
            normalized = normalized.Substring(0, normalized.Length - 1);
        return normalized;
    }

    private static bool IsAssetsFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return false;
        return folder == "Assets" || folder.StartsWith("Assets/");
    }
}
