using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class WorldFloatingTextAnimator : MonoBehaviour
{
    public static WorldFloatingTextAnimator Instance { get; private set; }

    [Header("Optional Style Source")]
    [SerializeField] private TMP_Text styleSourceText;

    [Header("Animation")]
    [SerializeField] private float duration = 0.75f;
    [SerializeField] private float riseDistance = 1.25f;
    [SerializeField] private float horizontalDrift = 0.2f;
    [SerializeField] private float startScale = 1f;
    [SerializeField] private float endScale = 1.15f;
    [SerializeField] private bool useUnscaledTime = false;
    [SerializeField] private float defaultFontSize = 6f;

    private readonly Stack<TextMeshPro> pooledTexts = new();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool TryPlay(Vector3 worldPosition, string message, Color color)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        TextMeshPro text = GetOrCreateText();
        if (text == null)
            return false;

        Transform targetTransform = text.transform;
        targetTransform.position = worldPosition;
        targetTransform.localScale = Vector3.one * Mathf.Max(0.01f, startScale);

        text.text = message;
        text.color = color;
        text.alpha = color.a;
        text.gameObject.SetActive(true);

        StartCoroutine(AnimateTextRoutine(text, worldPosition, color));
        return true;
    }

    private TextMeshPro GetOrCreateText()
    {
        while (pooledTexts.Count > 0)
        {
            TextMeshPro pooled = pooledTexts.Pop();
            if (pooled == null)
                continue;

            pooled.transform.SetParent(transform, false);
            ApplyTextStyle(pooled);
            return pooled;
        }

        GameObject textObject = new GameObject("WorldFloatingText", typeof(Transform), typeof(MeshRenderer), typeof(TextMeshPro), typeof(BillboardToCamera));
        textObject.layer = gameObject.layer;

        BillboardToCamera billboard = textObject.GetComponent<BillboardToCamera>();
        if (billboard != null)
        {
            // Keep text upright.
        }

        TextMeshPro text = textObject.GetComponent<TextMeshPro>();
        textObject.transform.SetParent(transform, false);
        ApplyTextStyle(text);
        return text;
    }

    private void ApplyTextStyle(TextMeshPro text)
    {
        if (text == null)
            return;

        if (styleSourceText != null)
        {
            text.font = styleSourceText.font;
            text.fontSharedMaterial = styleSourceText.fontSharedMaterial;
            text.fontSize = styleSourceText.fontSize;
            text.fontStyle = styleSourceText.fontStyle;
            text.alignment = styleSourceText.alignment;
            text.enableAutoSizing = false;
            text.color = styleSourceText.color;
            text.overflowMode = TextOverflowModes.Overflow;
            text.enableWordWrapping = false;
            text.outlineWidth = styleSourceText.outlineWidth;
            text.outlineColor = styleSourceText.outlineColor;
        }
        else
        {
            text.font = GameLocalization.Instance != null ? GameLocalization.Instance.GetCurrentTmpFont() : text.font;
            text.fontSize = defaultFontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = false;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = Color.white;
            text.outlineWidth = 0f;
        }

        UiTextUtility.ApplyCurrentFonts(text);
    }

    private IEnumerator AnimateTextRoutine(TextMeshPro text, Vector3 startPosition, Color baseColor)
    {
        if (text == null)
            yield break;

        Transform targetTransform = text.transform;
        float safeDuration = Mathf.Max(0.05f, duration);
        Vector3 endPosition = startPosition + new Vector3(
            Random.Range(-Mathf.Abs(horizontalDrift), Mathf.Abs(horizontalDrift)),
            Mathf.Max(0f, riseDistance),
            Random.Range(-Mathf.Abs(horizontalDrift), Mathf.Abs(horizontalDrift)));

        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            targetTransform.position = Vector3.LerpUnclamped(startPosition, endPosition, eased);
            float scale = Mathf.LerpUnclamped(startScale, endScale, eased);
            targetTransform.localScale = Vector3.one * Mathf.Max(0.01f, scale);

            Color color = baseColor;
            color.a = Mathf.LerpUnclamped(baseColor.a, 0f, eased);
            text.color = color;
            yield return null;
        }

        ReleaseText(text);
    }

    private void ReleaseText(TextMeshPro text)
    {
        if (text == null)
            return;

        text.gameObject.SetActive(false);
        text.transform.SetParent(transform, false);
        pooledTexts.Push(text);
    }
}
