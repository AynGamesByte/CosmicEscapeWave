using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

public static class BrainrotModVfxAddressablesTools
{
    private const string VfxRootFolder = "Assets/PREFABS/VFX";
    private const string GroupName = "BRAINROT_MOD_VFX";

    [MenuItem("Tools/Brainrots/Addressables/Sync Mutation VFX")]
    public static void SyncMutationVfx()
    {
        AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
        if (settings == null)
        {
            Debug.LogError("[BrainrotModVfxAddressablesTools] Addressables settings not found.");
            return;
        }

        AddressableAssetGroup group = GetOrCreateGroup(settings);
        if (group == null)
        {
            Debug.LogError("[BrainrotModVfxAddressablesTools] Failed to get or create addressables group.");
            return;
        }

        int registeredPrefabCount = RegisterAllVfxPrefabs(settings, group);
        int updatedModCount = SyncModAssets(settings, group);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[BrainrotModVfxAddressablesTools] Synced VFX prefabs: {registeredPrefabCount}, updated mods: {updatedModCount}.");
    }

    private static AddressableAssetGroup GetOrCreateGroup(AddressableAssetSettings settings)
    {
        AddressableAssetGroup group = settings.FindGroup(GroupName);
        if (group != null)
            return group;

        return settings.CreateGroup(
            GroupName,
            false,
            false,
            false,
            null,
            typeof(BundledAssetGroupSchema),
            typeof(ContentUpdateGroupSchema));
    }

    private static int RegisterAllVfxPrefabs(AddressableAssetSettings settings, AddressableAssetGroup group)
    {
        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { VfxRootFolder });
        int count = 0;
        for (int i = 0; i < prefabGuids.Length; i++)
        {
            string guid = prefabGuids[i];
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrWhiteSpace(assetPath))
                continue;

            RegisterPrefabPath(settings, group, assetPath);
            count++;
        }

        return count;
    }

    private static int SyncModAssets(AddressableAssetSettings settings, AddressableAssetGroup group)
    {
        string[] modGuids = AssetDatabase.FindAssets("t:BrainrotModDefinition");
        int updated = 0;

        for (int i = 0; i < modGuids.Length; i++)
        {
            string modPath = AssetDatabase.GUIDToAssetPath(modGuids[i]);
            BrainrotModDefinition mod = AssetDatabase.LoadAssetAtPath<BrainrotModDefinition>(modPath);
            if (mod == null)
                continue;

            bool dirty = false;

            if (mod.vfxPrefab != null)
            {
                string prefabPath = AssetDatabase.GetAssetPath(mod.vfxPrefab);
                if (!string.IsNullOrWhiteSpace(prefabPath))
                {
                    prefabPath = prefabPath.Replace('\\', '/');
                    RegisterPrefabPath(settings, group, prefabPath);

                    if (!string.Equals(mod.vfxPrefabAddressKey, prefabPath, System.StringComparison.Ordinal))
                    {
                        mod.vfxPrefabAddressKey = prefabPath;
                        dirty = true;
                    }

                    mod.vfxPrefab = null;
                    dirty = true;
                }
            }
            else if (!string.IsNullOrWhiteSpace(mod.vfxPrefabAddressKey))
            {
                RegisterPrefabPath(settings, group, mod.vfxPrefabAddressKey.Trim().Replace('\\', '/'));
            }

            if (!dirty)
                continue;

            EditorUtility.SetDirty(mod);
            updated++;
        }

        return updated;
    }

    private static void RegisterPrefabPath(AddressableAssetSettings settings, AddressableAssetGroup group, string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return;

        assetPath = assetPath.Replace('\\', '/');
        string guid = AssetDatabase.AssetPathToGUID(assetPath);
        if (string.IsNullOrWhiteSpace(guid))
            return;

        AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, group, false, false);
        if (entry == null)
            return;

        entry.address = assetPath;
        entry.SetLabel("brainrot_mod_vfx", true, true);
        EditorUtility.SetDirty(settings);
    }
}
