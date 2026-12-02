using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Two-tone UI mesh outline: a white comic band framed by a dark ink line.
// The copies are drawn behind the target graphic so its face stays untouched.
[AddComponentMenu("Chasing Horizon/UI/Comic Outline")]
[RequireComponent(typeof(Graphic))]
public sealed class MenuComicOutline : BaseMeshEffect
{
    [SerializeField] private Color insideColor = Color.white;
    [SerializeField] private Color outsideColor = new Color32(15, 22, 25, 255);
    [SerializeField, Min(0f)] private float insideDistance = 6f;
    [SerializeField, Min(0f)] private float outsideDistance = 9f;
    [SerializeField, Range(0f, 1f)] private float intensity;

    private readonly List<UIVertex> source = new List<UIVertex>(64);
    private readonly List<UIVertex> combined = new List<UIVertex>(64);

    public Color InsideColor => insideColor;
    public Color OutsideColor => outsideColor;
    public float Intensity => intensity;

    public void SetInsideColor(Color value)
    {
        if (insideColor == value) return;
        insideColor = value;
        if (graphic) graphic.SetVerticesDirty();
    }

    public void SetIntensity(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Approximately(intensity, value)) return;
        intensity = value;
        if (graphic) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || intensity <= 0f || vh.currentVertCount == 0) return;

        source.Clear();
        vh.GetUIVertexStream(source);
        Rect bounds = Bounds(source);
        combined.Clear();
        AppendLayer(bounds, outsideColor, outsideDistance);
        AppendLayer(bounds, insideColor, insideDistance);
        combined.AddRange(source);
        vh.Clear();
        vh.AddUIVertexTriangleStream(combined);
    }

    private void AppendLayer(Rect bounds, Color tint, float distance)
    {
        if (distance <= 0f) return;
        tint.a *= intensity;
        float scaleX = 1f + 2f * distance / Mathf.Max(1f, bounds.width);
        float scaleY = 1f + 2f * distance / Mathf.Max(1f, bounds.height);
        Vector2 center = bounds.center;
        for (int i = 0; i < source.Count; i++)
        {
            UIVertex vertex = source[i];
            Vector2 position = vertex.position;
            position.x = center.x + (position.x - center.x) * scaleX;
            position.y = center.y + (position.y - center.y) * scaleY;
            vertex.position = position;
            // Use the outline tint directly instead of multiplying the
            // graphic's own color into it, so the ring stays pure white/ink.
            vertex.color = new Color(tint.r, tint.g, tint.b, vertex.color.a * tint.a);
            combined.Add(vertex);
        }
    }

    private static Rect Bounds(List<UIVertex> vertices)
    {
        Vector2 min = vertices[0].position;
        Vector2 max = min;
        for (int i = 1; i < vertices.Count; i++)
        {
            Vector2 position = vertices[i].position;
            min = Vector2.Min(min, position);
            max = Vector2.Max(max, position);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
