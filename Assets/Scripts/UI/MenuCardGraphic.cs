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
    public bool navigationCard;
    private readonly List<Vector2> outline = new List<Vector2>(48);
    private readonly List<Vector2> insetOutline = new List<Vector2>(48);
    private readonly List<Color> fringeColors = new List<Color>(48);
    private float focus;
    private bool hovered;
    // The authored red Play card previews initial focus in the editor.
    // In game, the red face follows selection down the stack.
    internal bool PrimaryLook => hovered || (primary && !(navigationCard && Application.isPlaying));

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
        if (navigationCard)
        {
            DrawNavigation(vh, r);
            return;
        }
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

    private void DrawNavigation(VertexHelper vh, Rect r)
    {
        var ink = new Color32(16, 20, 29, 255);
        var shadow = new Color32(9, 12, 19, 210);
        Draw(vh, Expand(r, 4f), new Vector2(1f, -7f), shadow, shadow);
        Draw(vh, Expand(r, 4f), Vector2.zero, ink, ink);
        if (PrimaryLook)
        {
            // A bright inset keyline around a darker red face, not an outer
            // focus halo. The geometric inset keeps the sloping edges parallel.
            Draw(vh, r, Vector2.zero, new Color32(255, 65, 88, 255), new Color32(244, 27, 61, 255));
            Draw(vh, r, Vector2.zero, new Color32(235, 13, 48, 255), new Color32(157, 4, 30, 255), 5.5f);
            DrawMountain(vh, r);
        }
        else
        {
            Draw(vh, r, Vector2.zero, new Color32(251, 251, 252, 255), new Color32(182, 184, 196, 255));
            Draw(vh, r, Vector2.zero, new Color32(243, 243, 246, 255), new Color32(208, 209, 219, 255), 1.5f);
        }
    }

    private void DrawMountain(VertexHelper vh, Rect r)
    {
        // Quiet, faceted mountain watermark in the lower-right of the red face.
        // Separate shards leave the dark face visible between the ridgelines.
        Color ridge = new Color32(255, 80, 100, 125);
        Color facet = new Color32(250, 58, 83, 100);
        MountainTriangle(vh, r, new Vector2(342, 18), new Vector2(397, 45), new Vector2(407, 38), facet);
        MountainTriangle(vh, r, new Vector2(342, 18), new Vector2(407, 38), new Vector2(393, 34), facet);
        MountainTriangle(vh, r, new Vector2(397, 35), new Vector2(454, 76), new Vector2(433, 43), ridge);
        MountainTriangle(vh, r, new Vector2(404, 19), new Vector2(433, 43), new Vector2(454, 76), facet);
        MountainTriangle(vh, r, new Vector2(404, 19), new Vector2(431, 30), new Vector2(443, 48), ridge);
        MountainTriangle(vh, r, new Vector2(454, 76), new Vector2(492, 40), new Vector2(471, 49), ridge);
        MountainTriangle(vh, r, new Vector2(454, 76), new Vector2(471, 49), new Vector2(462, 48), facet);
        MountainTriangle(vh, r, new Vector2(486, 46), new Vector2(497, 54), new Vector2(523, 32), facet);
        MountainTriangle(vh, r, new Vector2(486, 46), new Vector2(523, 32), new Vector2(500, 41), facet);
    }

    private void MountainTriangle(VertexHelper vh, Rect r, Vector2 a, Vector2 b, Vector2 c, Color tint)
    {
        Vector2 scale = new Vector2(r.width / 560f, r.height / 120f);
        int start = vh.currentVertCount;
        vh.AddVert(r.position + Vector2.Scale(a, scale), Tint(tint), Vector2.zero);
        vh.AddVert(r.position + Vector2.Scale(b, scale), Tint(tint), Vector2.zero);
        vh.AddVert(r.position + Vector2.Scale(c, scale), Tint(tint), Vector2.zero);
        vh.AddTriangle(start, start + 1, start + 2);
    }

    private void Draw(VertexHelper vh, Rect r, Vector2 offset, Color top, Color bottom, float inset = 0f)
    {
        MakeOutline(r, offset);
        if (inset > 0f) InsetOutline(inset);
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

    private void InsetOutline(float distance)
    {
        insetOutline.Clear();
        for (int i = 0; i < outline.Count; i++)
        {
            Vector2 point = outline[i];
            Vector2 incoming = (point - outline[(i + outline.Count - 1) % outline.Count]).normalized;
            Vector2 outgoing = (outline[(i + 1) % outline.Count] - point).normalized;
            // Clockwise boundary: the right-hand normals point into the card.
            Vector2 a = new Vector2(incoming.y, -incoming.x);
            Vector2 b = new Vector2(outgoing.y, -outgoing.x);
            insetOutline.Add(point + (a + b) * (distance / Mathf.Max(.1f, 1f + Vector2.Dot(a, b))));
        }
        outline.Clear();
        outline.AddRange(insetOutline);
    }

    private void MakeOutline(Rect r, Vector2 offset)
    {
        outline.Clear();
        // Coordinates use a 560 x 120 design grid, including the swept lower-right corner.
        Vector2 origin = r.position + offset;
        Vector2 scale = new Vector2(r.width / 560f, r.height / 120f);
        if (navigationCard)
        {
            // Swept sides with short, softly faceted chamfers, as on the
            // reference's stacked rally buttons (no deep lower-right scoop).
            Add(new Vector2(53, 120), origin, scale);
            Add(new Vector2(539, 120), origin, scale);
            Add(new Vector2(545, 118), origin, scale);
            Add(new Vector2(558, 104), origin, scale);
            Add(new Vector2(560, 98), origin, scale);
            Add(new Vector2(527, 15), origin, scale);
            Add(new Vector2(520, 5), origin, scale);
            Add(new Vector2(510, 0), origin, scale);
            Add(new Vector2(18, 0), origin, scale);
            Add(new Vector2(12, 2), origin, scale);
            Add(new Vector2(1, 15), origin, scale);
            Add(new Vector2(0, 21), origin, scale);
            Add(new Vector2(36, 105), origin, scale);
            Add(new Vector2(44, 116), origin, scale);
            return;
        }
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
