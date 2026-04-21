using TMPro;

public static class UiTextUtility
{
    public static void ApplyCurrentFonts(params TMP_Text[] texts)
    {
        if (texts == null)
            return;

        for (int i = 0; i < texts.Length; i++)
            GameLocalization.ApplyCurrentFont(texts[i]);
    }

    public static void DisableLocalizedOverrides(params TMP_Text[] texts)
    {
        if (texts == null)
            return;

        for (int i = 0; i < texts.Length; i++)
            DisableLocalizedOverride(texts[i]);
    }

    public static void DisableLocalizedOverride(TMP_Text text)
    {
        if (text == null)
            return;

        LocalizedText localized = text.GetComponent<LocalizedText>();
        if (localized != null && localized.enabled)
            localized.enabled = false;
    }

    public static TMP_Text FindFirstTextInRoot(UnityEngine.GameObject root)
    {
        if (root == null)
            return null;

        return root.GetComponentInChildren<TMP_Text>(true);
    }
}
