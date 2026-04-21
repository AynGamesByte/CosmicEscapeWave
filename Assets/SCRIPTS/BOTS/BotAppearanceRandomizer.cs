using System.Collections.Generic;
using UnityEngine;

public sealed class BotAppearanceRandomizer : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private CharacterOutfitApplier target;

    [Header("Presets")]
    [SerializeField] private OutfitPreset[] outfitPresets;
    [SerializeField] private FacePreset[] facePresets;
    [SerializeField] private AccessoryPreset[] accessoryPresets;

    [Header("Chances")]
    [Range(0f, 1f)]
    [SerializeField] private float useHairOrHatChance = 0.95f;
    [Range(0f, 1f)]
    [SerializeField] private float useMustacheChance = 0.35f;
    [Range(0f, 1f)]
    [SerializeField] private float useGlassesChance = 0.45f;

    [Header("Runtime")]
    [SerializeField] private bool randomizeOnEnable = true;
    [SerializeField] private bool clearAccessoriesBeforeApply = true;

    private readonly List<AccessoryPreset> _hair = new();
    private readonly List<AccessoryPreset> _hat = new();
    private readonly List<AccessoryPreset> _mustache = new();
    private readonly List<AccessoryPreset> _glasses = new();
    private bool _cacheBuilt;

    private void Awake()
    {
        if (target == null)
            target = GetComponent<CharacterOutfitApplier>();
    }

    private void OnEnable()
    {
        if (randomizeOnEnable)
            ApplyRandomAppearance();
    }

    [ContextMenu("Apply Random Appearance")]
    public void ApplyRandomAppearance()
    {
        if (target == null)
            return;

        BuildAccessoryCacheIfNeeded();

        OutfitPreset outfit = PickRandom(outfitPresets);
        if (outfit != null)
            target.ApplyOutfit(outfit);

        FacePreset face = PickRandom(facePresets);
        if (face != null)
            target.ApplyFace(face);

        if (clearAccessoriesBeforeApply)
            target.ClearAllAccessories();

        if (Random.value < useHairOrHatChance)
        {
            bool chooseHair = Random.value < 0.5f;
            if (chooseHair)
            {
                AccessoryPreset hair = PickRandom(_hair);
                if (hair != null)
                    target.ApplyAccessory(hair);
            }
            else
            {
                AccessoryPreset hat = PickRandom(_hat);
                if (hat != null)
                    target.ApplyAccessory(hat);
            }
        }

        if (Random.value < useMustacheChance)
        {
            AccessoryPreset mustache = PickRandom(_mustache);
            if (mustache != null)
                target.ApplyAccessory(mustache);
        }

        if (Random.value < useGlassesChance)
        {
            AccessoryPreset glasses = PickRandom(_glasses);
            if (glasses != null)
                target.ApplyAccessory(glasses);
        }
    }

    private void BuildAccessoryCacheIfNeeded()
    {
        if (_cacheBuilt)
            return;

        _hair.Clear();
        _hat.Clear();
        _mustache.Clear();
        _glasses.Clear();

        if (accessoryPresets == null)
        {
            _cacheBuilt = true;
            return;
        }

        for (int i = 0; i < accessoryPresets.Length; i++)
        {
            AccessoryPreset preset = accessoryPresets[i];
            if (preset == null || !preset.HasVisual)
                continue;

            switch (preset.Slot)
            {
                case AccessorySlotType.Hair:
                    _hair.Add(preset);
                    break;

                case AccessorySlotType.Hat:
                    _hat.Add(preset);
                    break;

                case AccessorySlotType.Mustache:
                    _mustache.Add(preset);
                    break;

                case AccessorySlotType.Glasses:
                    _glasses.Add(preset);
                    break;
            }
        }

        _cacheBuilt = true;
    }

    private static T PickRandom<T>(T[] array) where T : Object
    {
        if (array == null || array.Length == 0)
            return null;

        int attempts = 12;
        while (attempts-- > 0)
        {
            T value = array[Random.Range(0, array.Length)];
            if (value != null)
                return value;
        }

        for (int i = 0; i < array.Length; i++)
        {
            if (array[i] != null)
                return array[i];
        }

        return null;
    }

    private static T PickRandom<T>(List<T> list) where T : Object
    {
        if (list == null || list.Count == 0)
            return null;

        int index = Random.Range(0, list.Count);
        return list[index];
    }
}
