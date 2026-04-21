using TMPro;
using UnityEngine;

public sealed class WaveWorldUI : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private SpriteRenderer faceSprite;

    [Header("Follow")]
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.25f, 0f);
    [SerializeField] private bool followRendererTop = true;
    [SerializeField] private bool billboardToCamera = true;
    [SerializeField] private bool keepUpright = true;

    private Wave _wave;
    private Camera _cachedCamera;
    private string _sourceLabel;
    private Color _labelColor = Color.white;

    public void Bind(Wave wave, string label, Sprite face, Color labelColor)
    {
        _wave = wave;
        _sourceLabel = label;
        _labelColor = labelColor;

        ApplyLocalizedLabel();

        if (faceSprite != null)
            faceSprite.sprite = face;

        Snap();
    }

    private void OnEnable()
    {
        GameLocalization.LanguageChanged += OnLanguageChanged;
        ApplyLocalizedLabel();
    }

    private void OnDisable()
    {
        GameLocalization.LanguageChanged -= OnLanguageChanged;
    }

    private void LateUpdate()
    {
        if (_wave == null || !_wave.gameObject.activeInHierarchy)
        {
            gameObject.SetActive(false);
            return;
        }

        Snap();
    }

    private void Snap()
    {
        transform.position = _wave.GetWorldUiAnchorPosition(followRendererTop) + worldOffset;

        if (!billboardToCamera)
            return;

        Camera cam = GetCamera();
        if (cam == null)
            return;

        Vector3 toCam = transform.position - cam.transform.position;
        if (toCam.sqrMagnitude <= 0.0001f)
            return;

        Quaternion look = Quaternion.LookRotation(toCam.normalized, Vector3.up);
        if (keepUpright)
        {
            Vector3 e = look.eulerAngles;
            look = Quaternion.Euler(0f, e.y, 0f);
        }

        transform.rotation = look;
    }

    private Camera GetCamera()
    {
        if (_cachedCamera != null)
            return _cachedCamera;

        _cachedCamera = Camera.main;
        return _cachedCamera;
    }

    private void ApplyLocalizedLabel()
    {
        if (labelText == null)
            return;

        labelText.text = GameLocalization.WaveLabel(_sourceLabel);
        labelText.color = _labelColor;
    }

    private void OnLanguageChanged(GameLanguage _)
    {
        ApplyLocalizedLabel();
    }
}
