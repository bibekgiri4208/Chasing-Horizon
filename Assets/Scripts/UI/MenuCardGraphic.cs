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
    private readonly List<Color> fringeColors = new List<Color>(48);
    private float focus;
    private bool hovered;
    private bool PrimaryLook => primary || hovered;

    internal void SetFocused(bool value) => SetFocus(value ? 1f : 0f);

    internal void SetHovered(bool value)
    {
        if (hovered == value) return;
        hovered = value;
        SetVerticesDirty();
    }

    internal void SetFocus(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Approximately(focus, value)) return;
        focus = value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        Draw(vh, r, new Vector2(3f, -10f),
            PrimaryLook ? new Color32(65, 8, 17, 255) : new Color32(15, 22, 25, 255),
            PrimaryLook ? new Color32(47, 6, 12, 255) : new Color32(15, 22, 25, 255));
        var ink = new Color32(27, 18, 28, 255);
        if (focus > .001f)
        {
            // Fade the keyline and white comic band with the damped focus
            // value so gamepad, keyboard, and pointer focus all arrive softly.
            Color keyline = ink;
            Color band = RallyMenuTheme.FocusOutline;
            keyline.a *= focus;
            band.a *= focus;
            Draw(vh, Expand(r, 13f), Vector2.zero, keyline, keyline);
            Draw(vh, Expand(r, 10f), Vector2.zero, band, band);
        }
        if (toonOutline || focus > .001f)
        {
            // Trace the existing silhouette behind its rim. Leave the face,
            // original trim, and clickable rectangle as authored.
            Draw(vh, Expand(r, 4f), Vector2.zero, ink, ink);
        }
        Draw(vh, r, Vector2.zero,
            PrimaryLook ? new Color32(255, 50, 81, 255) : new Color32(15, 22, 25, 255),
            PrimaryLook ? new Color32(172, 17, 41, 255) : new Color32(15, 22, 25, 255));
        Rect face = new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f);
        Draw(vh, face, Vector2.zero,
            PrimaryLook ? new Color32(233, 29, 64, 255) : new Color32(235, 231, 225, 255),
            PrimaryLook ? new Color32(199, 23, 51, 255) : new Color32(220, 216, 210, 255));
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

        fringeColors.Clear();
        foreach (Vector2 p in outline)
            fringeColors.Add(Tint(Color.Lerp(bottom, top,
                Mathf.InverseLerp(r.yMin + offset.y, r.yMax + offset.y, p.y))));
        MenuEdge.Fringe(vh, outline, fringeColors, MenuEdge.Coverage(this));
    }

    private Color Tint(Color value) => value * color;

    private void MakeOutline(Rect r, Vector2 offset)
    {
        outline.Clear();
        // Coordinates use a 560 x 120 design grid, including the swept lower-right corner.
        Vector2 origin = r.position + offset;
        Vector2 scale = new Vector2(r.width / 560f, r.height / 120f);
        // Straight chamfers keep the button silhouette crisp; the lower-right
        // sweep stays rounded so it keeps the rally-card signature.
        Add(new Vector2(52, 120), origin, scale);
        Add(new Vector2(545, 120), origin, scale);
        Add(new Vector2(559, 101), origin, scale);
        Add(new Vector2(546, 57), origin, scale);
        Curve(new Vector2(546, 57), new Vector2(539, 28), new Vector2(522, 7), new Vector2(500, 0), origin, scale);
        Add(new Vector2(16, 0), origin, scale);
        Add(new Vector2(6, 20), origin, scale);
        Add(new Vector2(29, 98), origin, scale);
    }

    private void Add(Vector2 p, Vector2 origin, Vector2 scale) =>
        outline.Add(origin + Vector2.Scale(p, scale));

    private void Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 origin, Vector2 scale)
    {
        // Fewer segments keep the corners lightly faceted so the comic
        // silhouette reads sharper at menu scale.
        const int segments = 6;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments, s = 1f - t;
            Add(s * s * s * a + 3f * s * s * t * b + 3f * s * t * t * c + t * t * t * d, origin, scale);
        }
    }
}
