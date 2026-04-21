using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
[RequireComponent(typeof(Graphic))]
[AddComponentMenu("UI/Effects/Image Vertex Gradient")]
public sealed class UIImageVertexGradient : BaseMeshEffect
{
    [Header("Corner Colors")]
    [SerializeField] private Color topLeft = Color.white;
    [SerializeField] private Color topRight = Color.white;
    [SerializeField] private Color bottomLeft = Color.white;
    [SerializeField] private Color bottomRight = Color.white;

    [Header("Blend")]
    [SerializeField] private bool multiplyByGraphicColor = true;

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0)
            return;

        Rect rect = graphic.rectTransform.rect;
        if (rect.width <= 0f || rect.height <= 0f)
            return;

        UIVertex vertex = default;

        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref vertex, i);

            float tX = Mathf.InverseLerp(rect.xMin, rect.xMax, vertex.position.x);
            float tY = Mathf.InverseLerp(rect.yMin, rect.yMax, vertex.position.y);

            Color bottom = Color.Lerp(bottomLeft, bottomRight, tX);
            Color top = Color.Lerp(topLeft, topRight, tX);
            Color gradientColor = Color.Lerp(bottom, top, tY);

            if (multiplyByGraphicColor)
            {
                Color original = vertex.color;
                gradientColor = new Color(
                    original.r * gradientColor.r,
                    original.g * gradientColor.g,
                    original.b * gradientColor.b,
                    original.a * gradientColor.a
                );
            }

            vertex.color = gradientColor;
            vh.SetUIVertex(vertex, i);
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        SetDirty();
    }

    protected override void OnDisable()
    {
        SetDirty();
        base.OnDisable();
    }

#if UNITY_EDITOR
    protected void OnValidate()
    {
        SetDirty();
    }
#endif

    private void SetDirty()
    {
        if (graphic != null)
            graphic.SetVerticesDirty();
    }
}
