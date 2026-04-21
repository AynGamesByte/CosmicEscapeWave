using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PetRollRevealUI : MonoBehaviour
{
    private const int IconLoadAttempts = 12;
    private const float IconRetryDelaySeconds = 0.5f;

    [Header("Root")]
    [SerializeField] private GameObject overlayRoot;

    [Header("Visuals")]
    [SerializeField] private Image spinIcon;
    [SerializeField] private GameObject resultGlow;
    [SerializeField] private TMP_Text rarityText;
    [SerializeField] private TMP_Text bonusText;
    [SerializeField] private Button collectButton;
    [SerializeField] private TMP_Text collectButtonText;

    [Header("Timing")]
    [SerializeField] private float minSpinDuration = 3f;
    [SerializeField] private float maxSpinDuration = 5f;
    [SerializeField] private float startInterval = 0.04f;
    [SerializeField] private float endInterval = 0.17f;
    [SerializeField] private float resultAutoHideFallback = 0.9f;

    [Header("Scale")]
    [SerializeField] private float spinScale = 1f;
    [SerializeField] private float resultScale = 1.12f;

    [Header("Colors")]
    [SerializeField] private PetRarityColors rarityColors = default;

    [Header("Localization")]
    [SerializeField] private string collectButtonLocalizationKey = "pets.shop.collect";

    private readonly List<Sprite> _spinSprites = new List<Sprite>(8);
    private readonly AddressableSpriteLoader iconLoader = new AddressableSpriteLoader();
    private Coroutine _playRoutine;
    private bool _collectRequested;

    public bool IsPlaying => _playRoutine != null;

    private void Awake()
    {
        if (overlayRoot == null)
            overlayRoot = gameObject;

        EnsureDefaultRarityColors();

        ResolveCollectButtonText();
        HideImmediate();
    }

    private void OnEnable()
    {
        if (collectButton != null)
        {
            collectButton.onClick.RemoveAllListeners();
            collectButton.onClick.AddListener(OnCollectClicked);
        }
    }

    private void OnDisable()
    {
        if (collectButton != null)
            collectButton.onClick.RemoveAllListeners();

        if (_playRoutine != null)
        {
            StopCoroutine(_playRoutine);
            _playRoutine = null;
        }

        _collectRequested = false;
        HideImmediate();
    }

    private void OnDestroy()
    {
        iconLoader.ReleaseAll();
    }

    public void Play(PetEggData eggData, PetDefinition resultPet, Action onFinished = null)
    {
        if (resultPet == null)
        {
            onFinished?.Invoke();
            return;
        }

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!enabled)
            enabled = true;

        if (_playRoutine != null)
            StopCoroutine(_playRoutine);

        _collectRequested = false;
        _playRoutine = StartCoroutine(PlayRoutine(eggData, resultPet, onFinished));
    }

    private IEnumerator PlayRoutine(PetEggData eggData, PetDefinition resultPet, Action onFinished)
    {
        yield return CollectSpinSpritesRoutine(eggData, resultPet);
        PrepareForSpin();

        if (overlayRoot != null && !overlayRoot.activeSelf)
            overlayRoot.SetActive(true);

        int spriteIndex = UnityEngine.Random.Range(0, Mathf.Max(1, _spinSprites.Count));
        float elapsed = 0f;
        float nextSwitchIn = 0f;
        float spinDuration = Mathf.Max(minSpinDuration, maxSpinDuration);
        if (maxSpinDuration > minSpinDuration)
            spinDuration = UnityEngine.Random.Range(minSpinDuration, maxSpinDuration);

        while (elapsed < spinDuration)
        {
            elapsed += Time.deltaTime;
            nextSwitchIn -= Time.deltaTime;

            if (nextSwitchIn <= 0f)
            {
                spriteIndex = (spriteIndex + 1) % _spinSprites.Count;
                SetSpinSprite(_spinSprites[spriteIndex], Color.black, spinScale);
                UiGameplayAudioService.PlayPetRollTick();

                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, spinDuration));
                float slowT = t * t;
                nextSwitchIn = Mathf.Lerp(startInterval, endInterval, slowT);
            }

            yield return null;
        }

        yield return ShowResultRoutine(resultPet);

        if (collectButton != null)
        {
            collectButton.gameObject.SetActive(true);
            while (!_collectRequested)
                yield return null;
        }
        else
        {
            float holdTimer = resultAutoHideFallback;
            while (holdTimer > 0f)
            {
                holdTimer -= Time.deltaTime;
                yield return null;
            }
        }

        FinishReveal(onFinished);
    }

    private void PrepareForSpin()
    {
        ResolveCollectButtonText();

        SetSpinIconVisible(true);

        if (resultGlow != null)
            resultGlow.SetActive(false);

        if (rarityText != null)
            rarityText.gameObject.SetActive(false);

        if (bonusText != null)
            bonusText.gameObject.SetActive(false);

        if (collectButton != null)
        {
            collectButton.gameObject.SetActive(false);
            collectButton.interactable = true;
        }

        if (collectButtonText != null)
        {
            collectButtonText.text = GameLocalization.Tr(collectButtonLocalizationKey, "Collect");
            GameLocalization.ApplyCurrentFont(collectButtonText);
        }

        if (_spinSprites.Count > 0)
            SetSpinSprite(_spinSprites[0], Color.black, spinScale);
    }

    private IEnumerator ShowResultRoutine(PetDefinition resultPet)
    {
        Sprite resultSprite = null;
        if (resultPet != null)
            yield return LoadIconRoutine(resultPet, sprite => resultSprite = sprite);

        SetSpinSprite(resultSprite, Color.white, resultScale);
        UiGameplayAudioService.PlayPetRollWin();

        if (resultPet == null)
            yield break;

        Color rarityColor = rarityColors.GetColor(resultPet.rarity);
        ApplyGlowColor(rarityColor);

        if (resultGlow != null)
            resultGlow.SetActive(true);

        if (rarityText != null)
        {
            rarityText.gameObject.SetActive(true);
            rarityText.text = PetRarityPresentation.GetLocalizedRarity(resultPet.rarity);
            rarityText.color = rarityColor;
        }

        if (bonusText != null)
        {
            bonusText.gameObject.SetActive(true);
            bonusText.text = PetBonusPresentation.FormatShort(resultPet);
        }
    }

    private void SetSpinSprite(Sprite sprite, Color color, float scale)
    {
        if (spinIcon == null)
            return;

        spinIcon.sprite = sprite;
        spinIcon.color = color;
        spinIcon.transform.localScale = Vector3.one * scale;
    }

    private void SetSpinIconVisible(bool value)
    {
        if (spinIcon != null)
            spinIcon.gameObject.SetActive(value);
    }

    private void ApplyGlowColor(Color targetColor)
    {
        if (resultGlow == null)
            return;

        ParticleSystem[] systems = resultGlow.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem particleSystem = systems[i];
            if (particleSystem == null)
                continue;

            ParticleSystem.MainModule main = particleSystem.main;
            main.startColor = BuildStartColor(main.startColor, targetColor);
        }
    }

    private ParticleSystem.MinMaxGradient BuildStartColor(ParticleSystem.MinMaxGradient source, Color targetColor)
    {
        switch (source.mode)
        {
            case ParticleSystemGradientMode.Color:
            {
                Color tinted = PreserveAlpha(source.color, targetColor);
                return new ParticleSystem.MinMaxGradient(tinted);
            }
            case ParticleSystemGradientMode.TwoColors:
            {
                Color min = PreserveAlpha(source.colorMin, targetColor);
                Color max = PreserveAlpha(source.colorMax, targetColor);
                return new ParticleSystem.MinMaxGradient(min, max);
            }
            default:
            {
                Color fallback = PreserveAlpha(source.color, targetColor);
                return new ParticleSystem.MinMaxGradient(fallback);
            }
        }
    }

    private Color PreserveAlpha(Color source, Color target)
    {
        target.a = source.a;
        return target;
    }

    private IEnumerator CollectSpinSpritesRoutine(PetEggData eggData, PetDefinition fallbackResult)
    {
        _spinSprites.Clear();
        HashSet<Sprite> uniqueSprites = new HashSet<Sprite>();

        if (eggData != null && eggData.pets != null)
        {
            for (int i = 0; i < eggData.pets.Length; i++)
            {
                PetDefinition pet = eggData.pets[i].pet;
                if (pet == null)
                    continue;

                Sprite loadedSprite = null;
                yield return LoadIconRoutine(pet, sprite => loadedSprite = sprite);

                if (loadedSprite != null && uniqueSprites.Add(loadedSprite))
                    _spinSprites.Add(loadedSprite);
            }
        }

        if (_spinSprites.Count == 0 && fallbackResult != null)
        {
            Sprite fallbackSprite = null;
            yield return LoadIconRoutine(fallbackResult, sprite => fallbackSprite = sprite);

            if (fallbackSprite != null)
                _spinSprites.Add(fallbackSprite);
        }

        if (_spinSprites.Count == 0)
            _spinSprites.Add(null);
    }

    private void EnsureDefaultRarityColors()
    {
        if (rarityColors.common.a > 0f ||
            rarityColors.uncommon.a > 0f ||
            rarityColors.rare.a > 0f ||
            rarityColors.epic.a > 0f ||
            rarityColors.legendary.a > 0f)
        {
            return;
        }

        rarityColors = PetRarityColors.CreateDefault();
    }

    private IEnumerator LoadIconRoutine(PetDefinition definition, Action<Sprite> onLoaded)
    {
        string iconKey = GetIconKey(definition);
        if (string.IsNullOrWhiteSpace(iconKey))
        {
            onLoaded?.Invoke(null);
            yield break;
        }

        Sprite loadedSprite = null;
        yield return iconLoader.LoadSpriteWithRetry(iconKey, IconLoadAttempts, IconRetryDelaySeconds, sprite => loadedSprite = sprite);
        onLoaded?.Invoke(loadedSprite);
    }

    private static string GetIconKey(PetDefinition definition)
    {
        return definition != null && !string.IsNullOrWhiteSpace(definition.IconAddressKey)
            ? definition.IconAddressKey.Trim()
            : string.Empty;
    }

    private void HideImmediate()
    {
        if (overlayRoot != null)
            overlayRoot.SetActive(false);

        SetSpinIconVisible(false);

        if (resultGlow != null)
            resultGlow.SetActive(false);

        if (rarityText != null)
            rarityText.gameObject.SetActive(false);

        if (bonusText != null)
            bonusText.gameObject.SetActive(false);

        if (collectButton != null)
            collectButton.gameObject.SetActive(false);
    }

    private void OnCollectClicked()
    {
        _collectRequested = true;
    }

    private void FinishReveal(Action onFinished)
    {
        HideImmediate();

        if (!TryCloseManagedWindow(immediate: true))
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        _collectRequested = false;
        _playRoutine = null;
        onFinished?.Invoke();
    }

    private bool TryCloseManagedWindow(bool immediate)
    {
        if (overlayRoot != null && UIWindowManager.TryClose(overlayRoot, immediate))
            return true;

        if (gameObject != overlayRoot && UIWindowManager.TryClose(gameObject, immediate))
            return true;

        return false;
    }

    private void ResolveCollectButtonText()
    {
        if (collectButtonText != null || collectButton == null)
            return;

        collectButtonText = collectButton.GetComponentInChildren<TMP_Text>(true);
    }
}
