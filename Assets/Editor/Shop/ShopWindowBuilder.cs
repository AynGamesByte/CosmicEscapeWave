using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class ShopWindowBuilder
{
    private const string PrefabFolder = "Assets/PREFABS/Shop";
    private const string ItemPrefabPath = "Assets/PREFABS/Shop/ShopItem.prefab";
    private const string WindowPrefabPath = "Assets/PREFABS/Shop/StoreWindow.prefab";

    [MenuItem("Tools/Shop/Create Shop UI Prefab")]
    public static void CreateShopUI()
    {
        EnsureFolder("Assets/PREFABS");
        EnsureFolder(PrefabFolder);

        var itemPrefab = CreateItemPrefab();
        var canvas = FindOrCreateCanvas();
        var windowRoot = CreateWindowRoot(canvas.transform, itemPrefab);

        PrefabUtility.SaveAsPrefabAssetAndConnect(windowRoot, WindowPrefabPath, InteractionMode.UserAction);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(WindowPrefabPath);
    }

    private static GameObject CreateItemPrefab()
    {
        var root = new GameObject("ShopItem", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopItemView));
        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(100f, 100f);

        var bg = root.GetComponent<Image>();
        bg.color = new Color(1f, 1f, 1f, 0.08f);

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        icon.transform.SetParent(root.transform, false);
        Stretch(icon.rectTransform, new Vector4(6f, 6f, 6f, 6f));

        var selected = new GameObject("Selected", typeof(RectTransform), typeof(Image));
        selected.transform.SetParent(root.transform, false);
        var selectedImg = selected.GetComponent<Image>();
        selectedImg.color = new Color(0.3f, 0.8f, 1f, 0.35f);
        Stretch(selected.GetComponent<RectTransform>(), Vector4.zero);
        selected.SetActive(false);

        var owned = new GameObject("OwnedCheck", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        owned.transform.SetParent(root.transform, false);
        owned.color = new Color(0.2f, 1f, 0.2f, 0.9f);
        owned.rectTransform.anchorMin = new Vector2(1f, 1f);
        owned.rectTransform.anchorMax = new Vector2(1f, 1f);
        owned.rectTransform.pivot = new Vector2(1f, 1f);
        owned.rectTransform.sizeDelta = new Vector2(22f, 22f);
        owned.rectTransform.anchoredPosition = new Vector2(-6f, -6f);

        var view = root.GetComponent<ShopItemView>();
        SetField(view, "button", root.GetComponent<Button>());
        SetField(view, "iconImage", icon);
        SetField(view, "ownedCheck", owned);
        SetField(view, "selectedRoot", selected);

        PrefabUtility.SaveAsPrefabAsset(root, ItemPrefabPath);
        Object.DestroyImmediate(root);

        return AssetDatabase.LoadAssetAtPath<GameObject>(ItemPrefabPath);
    }

    private static GameObject CreateWindowRoot(Transform parent, GameObject itemPrefab)
    {
        var root = new GameObject("StoreWindow", typeof(RectTransform), typeof(Image), typeof(StoreWindow));
        root.transform.SetParent(parent, false);
        var rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(900f, 520f);

        var bg = root.GetComponent<Image>();
        bg.color = new Color(0.1f, 0.12f, 0.14f, 0.95f);

        var tabBar = new GameObject("TabBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        tabBar.transform.SetParent(root.transform, false);
        var tabRt = tabBar.GetComponent<RectTransform>();
        tabRt.anchorMin = new Vector2(0f, 1f);
        tabRt.anchorMax = new Vector2(0f, 1f);
        tabRt.pivot = new Vector2(0f, 1f);
        tabRt.anchoredPosition = new Vector2(16f, -12f);
        tabRt.sizeDelta = new Vector2(300f, 44f);
        var hlg = tabBar.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8f;
        hlg.childAlignment = TextAnchor.UpperLeft;

        var bodyBtn = CreateButton(tabBar.transform, "BodyTab", "Body", new Vector2(140f, 40f), out var bodyButton, out _);
        var faceBtn = CreateButton(tabBar.transform, "FaceTab", "Face", new Vector2(140f, 40f), out var faceButton, out _);

        var closeBtnGo = CreateButton(root.transform, "CloseButton", "X", new Vector2(36f, 36f), out var closeButton, out _);
        var closeRt = closeBtnGo.GetComponent<RectTransform>();
        closeRt.anchorMin = new Vector2(1f, 1f);
        closeRt.anchorMax = new Vector2(1f, 1f);
        closeRt.pivot = new Vector2(1f, 1f);
        closeRt.anchoredPosition = new Vector2(-12f, -12f);

        var gridRoot = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup));
        gridRoot.transform.SetParent(root.transform, false);
        var gridRt = gridRoot.GetComponent<RectTransform>();
        gridRt.anchorMin = new Vector2(0f, 0.5f);
        gridRt.anchorMax = new Vector2(0f, 0.5f);
        gridRt.pivot = new Vector2(0f, 0.5f);
        gridRt.anchoredPosition = new Vector2(16f, 0f);
        gridRt.sizeDelta = new Vector2(520f, 440f);

        var grid = gridRoot.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(100f, 100f);
        grid.spacing = new Vector2(10f, 10f);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;

        var details = new GameObject("Details", typeof(RectTransform), typeof(VerticalLayoutGroup));
        details.transform.SetParent(root.transform, false);
        var detailsRt = details.GetComponent<RectTransform>();
        detailsRt.anchorMin = new Vector2(1f, 0.5f);
        detailsRt.anchorMax = new Vector2(1f, 0.5f);
        detailsRt.pivot = new Vector2(1f, 0.5f);
        detailsRt.anchoredPosition = new Vector2(-16f, 0f);
        detailsRt.sizeDelta = new Vector2(260f, 440f);

        var vlg = details.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 12f;
        vlg.childAlignment = TextAnchor.UpperCenter;

        var priceTextGo = CreateText(details.transform, "PriceText", "0", 24);
        var priceText = priceTextGo.GetComponent<TMP_Text>();

        var buyBtnGo = CreateButton(details.transform, "BuyButton", "0", new Vector2(220f, 48f), out var buyButton, out var buyText);
        var equipBtnGo = CreateButton(details.transform, "EquipButton", "Equip", new Vector2(220f, 48f), out var equipButton, out _);

        var shopWindow = root.GetComponent<StoreWindow>();
        SetField(shopWindow, "panel", root);
        SetField(shopWindow, "closeButton", closeButton);
        SetField(shopWindow, "bodyTabButton", bodyButton);
        SetField(shopWindow, "faceTabButton", faceButton);
        SetField(shopWindow, "gridRoot", gridRoot.transform);
        SetField(shopWindow, "itemPrefab", itemPrefab != null ? itemPrefab.GetComponent<ShopItemView>() : null);
        SetField(shopWindow, "buyButton", buyButton);
        SetField(shopWindow, "buyButtonText", buyText);
        SetField(shopWindow, "equipButton", equipButton);
        SetField(shopWindow, "priceText", priceText);
        SetField(shopWindow, "useCurrencySymbol", true);

        return root;
    }

    private static GameObject CreateButton(Transform parent, string name, string label, Vector2 size, out Button button, out TMP_Text text)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        root.transform.SetParent(parent, false);
        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = size;

        var img = root.GetComponent<Image>();
        img.color = new Color(0.2f, 0.22f, 0.25f, 0.95f);

        var textGo = CreateText(root.transform, "Label", label, 20);
        text = textGo.GetComponent<TMP_Text>();
        text.alignment = TextAlignmentOptions.Center;

        button = root.GetComponent<Button>();
        return root;
    }

    private static GameObject CreateText(Transform parent, string name, string content, int fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        Stretch(rt, Vector4.zero);

        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.color = Color.white;

        return go;
    }

    private static Canvas FindOrCreateCanvas()
    {
        var canvas = Object.FindObjectOfType<Canvas>();
        if (canvas != null) return canvas;

        var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        return canvas;
    }

    private static void Stretch(RectTransform rt, Vector4 padding)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padding.x, padding.y);
        rt.offsetMax = new Vector2(-padding.z, -padding.w);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
        var name = System.IO.Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static void SetField(Object target, string fieldName, Object value)
    {
        if (target == null) return;
        var so = new SerializedObject(target);
        var prop = so.FindProperty(fieldName);
        if (prop != null)
        {
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void SetField(Object target, string fieldName, bool value)
    {
        if (target == null) return;
        var so = new SerializedObject(target);
        var prop = so.FindProperty(fieldName);
        if (prop != null)
        {
            prop.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
