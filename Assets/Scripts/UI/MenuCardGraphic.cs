using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Resolution-independent, rounded rally-menu cards. No texture stretching.
[AddComponentMenu("Chasing Horizon/UI/Menu Card")]
[ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
public sealed class MenuCardGraphic : MaskableGraphic
{
    public bool primary;
    public bool toonOutline;
    private readonly List<Vector2> outline = new List<Vector2>(48);
    private bool focused;

    internal void SetFocused(bool value)
    {
        if (focused == value) return;
        focused = value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        Draw(vh, r, new Vector2(3f, -10f),
            primary ? new Color32(65, 8, 17, 255) : new Color32(15, 22, 25, 255),
            primary ? new Color32(47, 6, 12, 255) : new Color32(15, 22, 25, 255));
        var ink = new Color32(27, 18, 28, 255);
        if (focused)
        {
            // A dark keyline keeps the warm focus band visible over both the
            // bright countryside and the dim pause overlay.
            Draw(vh, Expand(r, 13f), Vector2.zero, ink, ink);
            Draw(vh, Expand(r, 10f), Vector2.zero, RallyMenuTheme.Focus, RallyMenuTheme.Focus);
        }
        if (toonOutline || focused)
        {
            // Trace the existing silhouette behind its rim. Leave the face,
            // original trim, and clickable rectangle as authored.
            Draw(vh, Expand(r, 4f), Vector2.zero, ink, ink);
        }
        Draw(vh, r, Vector2.zero,
            primary ? new Color32(255, 50, 81, 255) : new Color32(15, 22, 25, 255),
            primary ? new Color32(172, 17, 41, 255) : new Color32(15, 22, 25, 255));
        Rect face = new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f);
        Draw(vh, face, Vector2.zero,
            primary ? new Color32(233, 29, 64, 255) : new Color32(235, 231, 225, 255),
            primary ? new Color32(199, 23, 51, 255) : new Color32(220, 216, 210, 255));
    }

    private static Rect Expand(Rect rect, float width) =>
        Rect.MinMaxRect(rect.xMin - width, rect.yMin - width, rect.xMax + width, rect.yMax + width);

    private void Draw(VertexHelper vh, Rect r, Vector2 offset, Color top, Color bottom)
    {
        MakeOutline(r, offset);
        int start = vh.currentVertCount;
        Vector2 center = r.center + offset;
        vh.AddVert(center, Tint(Color.Lerp(bottom, top, 0.5f)), Vector2.zero);
        foreach (Vector2 p in outline)
            vh.AddVert(p, Tint(Color.Lerp(bottom, top,
                Mathf.InverseLerp(r.yMin + offset.y, r.yMax + offset.y, p.y))), Vector2.zero);
        for (int i = 0; i < outline.Count; i++)
            vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % outline.Count);

        // A one-pixel coverage fringe keeps the silhouette smooth at any scale.
        int fringe = vh.currentVertCount;
        foreach (Vector2 p in outline)
        {
            Color c = Tint(Color.Lerp(bottom, top,
                Mathf.InverseLerp(r.yMin + offset.y, r.yMax + offset.y, p.y)));
            vh.AddVert(p, c, Vector2.zero);
            c.a = 0f;
            vh.AddVert(p + (p - center).normalized * 0.8f, c, Vector2.zero);
        }
        for (int i = 0; i < outline.Count; i++)
        {
            int a = fringe + i * 2;
            int b = fringe + ((i + 1) % outline.Count) * 2;
            vh.AddTriangle(a, a + 1, b);
            vh.AddTriangle(a + 1, b + 1, b);
        }
    }

    private Color Tint(Color value) => value * color;

    private void MakeOutline(Rect r, Vector2 offset)
    {
        outline.Clear();
        // Coordinates use a 560 x 120 design grid, including the swept lower-right corner.
        Vector2 origin = r.position + offset;
        Vector2 scale = new Vector2(r.width / 560f, r.height / 120f);
        Add(new Vector2(57, 120), origin, scale);
        Add(new Vector2(542, 120), origin, scale);
        Curve(new Vector2(542, 120), new Vector2(558, 120), new Vector2(563, 113), new Vector2(558, 97), origin, scale);
        Add(new Vector2(546, 57), origin, scale);
        Curve(new Vector2(546, 57), new Vector2(535, 22), new Vector2(516, 0), new Vector2(486, 0), origin, scale);
        Add(new Vector2(16, 0), origin, scale);
        Curve(new Vector2(16, 0), new Vector2(3, 0), new Vector2(-1, 8), new Vector2(4, 23), origin, scale);
        Add(new Vector2(29, 98), origin, scale);
        Curve(new Vector2(29, 98), new Vector2(34, 114), new Vector2(42, 120), new Vector2(57, 120), origin, scale);
    }

    private void Add(Vector2 p, Vector2 origin, Vector2 scale) =>
        outline.Add(origin + Vector2.Scale(p, scale));

    private void Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 origin, Vector2 scale)
    {
        for (int i = 1; i <= 10; i++)
        {
            float t = i / 10f, s = 1f - t;
            Add(s * s * s * a + 3f * s * s * t * b + 3f * s * t * t * c + t * t * t * d, origin, scale);
        }
    }
}
