using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class GaragePanelGraphic : MaskableGraphic
{
    public enum Profile { Garage = 0, Customize = 1, Recess = 2, Swatch = 4, Dot = 7, Rule = 8, ScrollRail = 9 }
    public Profile profile;
    private Color paint = Color.white;
    private bool pandaPaint;
    private bool offSwatch;

    public void SetUnderglowSwatch(int option)
    {
        paint = GarageUnderglow.ColorFor(option);
        pandaPaint = false;
        offSwatch = option == GarageUnderglow.Off;
        SetVerticesDirty();
    }

    public void SetLiverySwatch(GarageCar car, int option)
    {
        paint = GarageLivery.ColorFor(car, option);
        pandaPaint = option == GarageLivery.Factory && car == GarageCar.Tofu86;
        offSwatch = false;
        SetVerticesDirty();
    }

    // Silhouettes in the menu's design coordinates. Round the joins once,
    // then add pixel-scaled coverage at each nested stroke.
    private static readonly Vector2[] Garage = Rounded(4f,
        83,0, 458,0, 477,5, 491,20, 568,143, 578,165, 578,187, 548,394,
        539,496, 524,511, 504,519, 32,519, 14,515, 4,504, 0,482, 7,443,
        20,376, 23,354, 10,334, 6,316, 10,281, 28,78, 32,47, 44,20, 59,7);
    private static readonly Vector2[] Customize = Rounded(4f,
        83,0, 440,0, 461,5, 476,16, 510,63, 528,76, 611,76, 639,84, 654,105,
        712,238, 722,258, 716,280, 650,523, 643,542, 628,556, 610,562,
        44,562, 24,559, 9,548, 2,531, 0,510, 14,91, 23,52, 38,23, 56,6);
    private static readonly Vector2[] Recess = Rounded(6f,
        20,0, 320,0, 333,3, 340,12, 342,26, 330,168, 326,182, 317,190,
        303,193, 17,193, 6,189, 0,177, 0,163, 9,26, 12,11);
    private static readonly Vector2[] Tile = Rounded(10f, 0,0, 56,0, 56,54, 0,54);
    private static readonly Vector2[] Panda = Rounded(5f, 0,2, 56,2, 56,12, 0,12);
    private static readonly Vector2[] OffSlash = { new(8, 44), new(13, 47), new(48, 10), new(43, 7) };
    private static readonly Vector2[] Square = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };
    private static readonly Vector2[] Circle = MakeCircle();

    // Same inner silhouette used by the painted frame. Useful for verifying
    // labels against the real angular border instead of its rectangular bounds.
    public bool ContainsContentPoint(Vector2 localPoint, float inset = 18f)
    {
        Vector2[] path;
        float width, height;
        if (profile == Profile.Garage) { path = Garage; width = 578; height = 519; }
        else if (profile == Profile.Customize) { path = Customize; width = 722; height = 562; }
        else return rectTransform.rect.Contains(localPoint);
        Rect r = rectTransform.rect;
        float x = (localPoint.x - r.xMin - inset) / (r.width - inset * 2) * width;
        float y = (r.yMax - inset - localPoint.y) / (r.height - inset * 2) * height;
        bool inside = false;
        for (int i = 0, j = path.Length - 1; i < path.Length; j = i++)
        {
            Vector2 a = path[i], b = path[j];
            if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }
        return inside;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        switch (profile)
        {
            case Profile.Garage: Frame(vh, Garage, 578, 519); break;
            case Profile.Customize: Frame(vh, Customize, 722, 562); break;
            case Profile.Recess:
                Layer(vh, Recess, 342, 193, 0f, new Color32(72, 81, 87, 255), new Color32(46, 54, 60, 255));
                Layer(vh, Recess, 342, 193, 2.5f, new Color32(26, 33, 38, 255), new Color32(32, 39, 44, 255));
                break;
            case Profile.Dot:
                Layer(vh, Circle, 2, 2, 0f, color, color);
                break;
            case Profile.Rule:
                Layer(vh, Square, 1, 1, 0f, color, color);
                break;
            case Profile.ScrollRail:
                ScrollRail(vh);
                break;
            default:
                Layer(vh, Tile, 56, 54, 0f, color, color);
                Layer(vh, Tile, 56, 54, 3.5f, paint, paint);
                if (pandaPaint)
                    Layer(vh, Panda, 56, 54, 4.5f, new Color32(45, 49, 53, 255),
                        new Color32(45, 49, 53, 255), true);
                if (offSwatch)
                    Layer(vh, OffSlash, 56, 54, 9f, RallyMenuTheme.Paper, RallyMenuTheme.Paper);
                break;
        }
    }

    private void ScrollRail(VertexHelper vh)
    {
        Rect r = rectTransform.rect;
        float radius = Mathf.Min(r.width, r.height) * .5f;
        var outline = new Vector2[26];
        for (int i = 0; i <= 12; i++)
        {
            float angle = i * Mathf.PI / 12f;
            var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            outline[i] = new Vector2(r.center.x, r.yMax - radius) + offset;
            outline[i + 13] = new Vector2(r.center.x, r.yMin + radius) - offset;
        }
        vh.AddVert(r.center, color, Vector2.zero);
        foreach (Vector2 point in outline) vh.AddVert(point, color, Vector2.zero);
        for (int i = 0; i < outline.Length; i++)
            vh.AddTriangle(0, i + 1, (i + 1) % outline.Length + 1);
        var colors = new Color[outline.Length];
        for (int i = 0; i < colors.Length; i++) colors[i] = color;
        MenuEdge.Fringe(vh, outline, colors, MenuEdge.Coverage(this));
    }

    private void Frame(VertexHelper vh, Vector2[] points, float width, float height)
    {
        Layer(vh, points, width, height, 0f, new Color32(15, 16, 20, 255), new Color32(15, 16, 20, 255));
        Layer(vh, points, width, height, 4f, new Color32(222, 18, 54, 255), new Color32(251, 13, 55, 255));
        Layer(vh, points, width, height, 13f, new Color32(199, 208, 211, 255), new Color32(218, 219, 210, 255));
        Layer(vh, points, width, height, 15f, new Color32(33, 40, 46, 255), new Color32(21, 29, 33, 255));
    }

    private void Layer(VertexHelper vh, Vector2[] points, float width, float height, float inset,
        Color top, Color bottom, bool alignBottom = false)
    {
        Rect r = rectTransform.rect;
        Rect area = Rect.MinMaxRect(r.xMin + inset, r.yMin + inset, r.xMax - inset, r.yMax - inset);
        var outline = new Vector2[points.Length];
        var colors = new Color[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 p = points[i];
            outline[i] = new Vector2(area.xMin + p.x / width * area.width,
                alignBottom ? area.yMin + p.y : area.yMax - p.y / height * area.height);
            colors[i] = Color.Lerp(top, bottom, p.y / height);
        }

        int start = vh.currentVertCount;
        float winding = MenuEdge.Winding(outline);
        var indices = new List<int>(outline.Length);
        for (int i = 0; i < outline.Length; i++)
        {
            vh.AddVert(outline[i], colors[i], Vector2.zero);
            indices.Add(winding > 0 ? i : outline.Length - 1 - i);
        }
        while (indices.Count > 2)
        {
            bool clipped = false;
            for (int i = 0; i < indices.Count; i++)
            {
                int a = indices[(i + indices.Count - 1) % indices.Count], b = indices[i], c = indices[(i + 1) % indices.Count];
                if (Side(outline[a], outline[b], outline[c]) <= .00001f) continue;
                bool contains = false;
                foreach (int p in indices)
                {
                    if (p != a && p != b && p != c && Side(outline[a], outline[b], outline[p]) > .00001f &&
                        Side(outline[b], outline[c], outline[p]) > .00001f &&
                        Side(outline[c], outline[a], outline[p]) > .00001f)
                    {
                        contains = true;
                        break;
                    }
                }
                if (contains) continue;
                vh.AddTriangle(start + a, start + b, start + c);
                indices.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped) break;
        }
        MenuEdge.Fringe(vh, outline, colors, MenuEdge.Coverage(this));
    }

    private static float Side(Vector2 a, Vector2 b, Vector2 p) => MenuEdge.Cross(b - a, p - a);

    private static Vector2[] Rounded(float radius, params float[] values)
    {
        var points = new Vector2[values.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new Vector2(values[2 * i], values[2 * i + 1]);
        var path = new List<Vector2>(points.Length * 5);
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 corner = points[i], back = points[(i + points.Length - 1) % points.Length] - corner,
                next = points[(i + 1) % points.Length] - corner;
            Vector2 start = corner + back.normalized * Mathf.Min(radius, back.magnitude * .4f);
            Vector2 end = corner + next.normalized * Mathf.Min(radius, next.magnitude * .4f);
            for (int j = 0; j <= 4; j++)
            {
                float t = j / 4f;
                path.Add(Vector2.Lerp(Vector2.Lerp(start, corner, t), Vector2.Lerp(corner, end, t), t));
            }
        }
        return path.ToArray();
    }

    private static Vector2[] MakeCircle()
    {
        var points = new Vector2[32];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = 2f * Mathf.PI * i / points.Length;
            points[i] = new Vector2(1f + Mathf.Cos(angle), 1f + Mathf.Sin(angle));
        }
        return points;
    }
}

internal static class MenuEdge
{
    internal static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    internal static float Winding(IReadOnlyList<Vector2> path)
    {
        float area = 0f;
        for (int i = 0; i < path.Count; i++) area += Cross(path[i], path[(i + 1) % path.Count]);
        return area >= 0f ? 1f : -1f;
    }

    internal static float Coverage(Graphic graphic) => 1.05f / Mathf.Max(.25f, graphic.canvas ? graphic.canvas.scaleFactor : 1f);

    internal static void Fringe(VertexHelper vh, IReadOnlyList<Vector2> path, IReadOnlyList<Color> colors, float width)
    {
        int start = vh.currentVertCount;
        float winding = Winding(path);
        for (int i = 0; i < path.Count; i++)
        {
            Vector2 p = path[i];
            Vector2 before = (p - path[(i + path.Count - 1) % path.Count]).normalized;
            Vector2 after = (path[(i + 1) % path.Count] - p).normalized;
            Vector2 a = winding * new Vector2(before.y, -before.x);
            Vector2 b = winding * new Vector2(after.y, -after.x);
            Vector2 offset = (a + b) * (width / Mathf.Max(.5f, 1f + Vector2.Dot(a, b)));
            Color color = colors[i];
            vh.AddVert(p, color, Vector2.zero);
            color.a = 0f;
            vh.AddVert(p + offset, color, Vector2.zero);
        }
        for (int i = 0; i < path.Count; i++)
        {
            int a = start + i * 2, b = start + ((i + 1) % path.Count) * 2;
            vh.AddTriangle(a, a + 1, b);
            vh.AddTriangle(a + 1, b + 1, b);
        }
    }
}
