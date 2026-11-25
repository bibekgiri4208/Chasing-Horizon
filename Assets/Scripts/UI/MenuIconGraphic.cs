using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("Chasing Horizon/UI/Menu Icon")]
[ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
public sealed class MenuIconGraphic : MaskableGraphic
{
    public enum Symbol { Play, Garage, Settings, Quit }
    public Symbol symbol;
    private float meshScale;

    private void LateUpdate()
    {
        if (canvas && !Mathf.Approximately(meshScale, canvas.scaleFactor)) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        meshScale = canvas ? canvas.scaleFactor : 1f;
        switch (symbol)
        {
            case Symbol.Play:
                Polygon(vh, new Vector2(21, 13), new Vector2(21, 87), new Vector2(22, 90),
                    new Vector2(25, 91), new Vector2(28, 90), new Vector2(87, 55),
                    new Vector2(90, 52), new Vector2(90, 48), new Vector2(87, 45),
                    new Vector2(28, 10), new Vector2(25, 9), new Vector2(22, 10));
                break;
            case Symbol.Garage:
                Polygon(vh, new Vector2(2, 5), new Vector2(2, 70), new Vector2(50, 94),
                    new Vector2(98, 70), new Vector2(98, 5), new Vector2(84, 5),
                    new Vector2(84, 62), new Vector2(16, 62), new Vector2(16, 5));
                Quad(vh, 26, 5, 10, 22);
                Quad(vh, 66, 5, 10, 22);
                Quad(vh, 24, 16, 54, 18);
                Line(vh, new Vector2(28, 34), new Vector2(36, 51), 5);
                Line(vh, new Vector2(36, 51), new Vector2(65, 51), 5);
                Line(vh, new Vector2(65, 51), new Vector2(74, 34), 5);
                Quad(vh, 21, 32, 59, 6);
                // Cutouts are separate light-coloured headlamps.
                Disc(vh, new Vector2(33, 26), 3, new Color32(228, 224, 218, 255));
                Disc(vh, new Vector2(69, 26), 3, new Color32(228, 224, 218, 255));
                break;
            case Symbol.Settings:
                Gear(vh);
                break;
            case Symbol.Quit:
                Line(vh, new Vector2(22, 79), new Vector2(22, 89), 10);
                Line(vh, new Vector2(22, 89), new Vector2(82, 89), 10);
                Line(vh, new Vector2(82, 89), new Vector2(82, 11), 10);
                Line(vh, new Vector2(82, 11), new Vector2(22, 11), 10);
                Line(vh, new Vector2(22, 11), new Vector2(22, 23), 10);
                foreach (Vector2 corner in new[] { new Vector2(22, 79), new Vector2(22, 89),
                    new Vector2(82, 89), new Vector2(82, 11), new Vector2(22, 11), new Vector2(22, 23) })
                    Disc(vh, corner, 5f, color);
                Quad(vh, 9, 44, 43, 12);
                Polygon(vh, new Vector2(39, 70), new Vector2(62, 50), new Vector2(39, 29),
                    new Vector2(31, 37), new Vector2(45, 50), new Vector2(31, 63));
                break;
        }
    }

    private Vector2 Point(Vector2 p)
    {
        Rect r = rectTransform.rect;
        return r.position + Vector2.Scale(p / 100f, r.size);
    }

    private void Polygon(VertexHelper vh, params Vector2[] points)
    {
        // Ear clipping also handles the concave garage/exit silhouettes.
        var indices = new System.Collections.Generic.List<int>();
        float area = 0f;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i], b = points[(i + 1) % points.Length];
            area += a.x * b.y - b.x * a.y;
        }
        for (int i = 0; i < points.Length; i++)
            indices.Add(area > 0 ? i : points.Length - 1 - i);
        int start = vh.currentVertCount;
        foreach (Vector2 p in points) vh.AddVert(Point(p), color, Vector2.zero);
        int guard = points.Length * points.Length;
        while (indices.Count > 2 && guard-- > 0)
        {
            bool found = false;
            for (int i = 0; i < indices.Count; i++)
            {
                int a = indices[(i + indices.Count - 1) % indices.Count];
                int b = indices[i], c = indices[(i + 1) % indices.Count];
                if (Cross(points[b] - points[a], points[c] - points[b]) <= 0) continue;
                bool contains = false;
                foreach (int p in indices)
                {
                    if (p == a || p == b || p == c) continue;
                    if (Cross(points[b] - points[a], points[p] - points[a]) >= 0 &&
                        Cross(points[c] - points[b], points[p] - points[b]) >= 0 &&
                        Cross(points[a] - points[c], points[p] - points[c]) >= 0)
                    { contains = true; break; }
                }
                if (contains) continue;
                vh.AddTriangle(start + a, start + b, start + c);
                indices.RemoveAt(i);
                found = true;
                break;
            }
            if (!found) break;
        }
        Feather(vh, points, area > 0f, color);
    }

    // Fade only the outline, never internal triangulation edges. A one-screen-
    // pixel fringe also works on overlay canvases that aren't rendered with MSAA.
    private void Feather(VertexHelper vh, Vector2[] points, bool rightSide, Color tint)
    {
        int start = vh.currentVertCount;
        Color clear = tint;
        clear.a = 0;
        float width = .9f / Mathf.Max(.1f, meshScale);
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 p = Point(points[i]);
            Vector2 a = (p - Point(points[(i + points.Length - 1) % points.Length])).normalized;
            Vector2 b = (Point(points[(i + 1) % points.Length]) - p).normalized;
            Vector2 n = (a + b).normalized;
            Vector2 outward = new Vector2(n.y, -n.x) * (rightSide ? 1f : -1f);
            vh.AddVert(p, tint, Vector2.zero);
            vh.AddVert(p + outward * (width / Mathf.Max(.5f, Vector2.Dot(n, b))), clear, Vector2.zero);
        }
        for (int i = 0; i < points.Length; i++)
        {
            int a = start + 2*i, b = start + 2*((i+1) % points.Length);
            vh.AddTriangle(a, b, b+1);
            vh.AddTriangle(a, b+1, a+1);
        }
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private void Quad(VertexHelper vh, float x, float y, float w, float h) =>
        Polygon(vh, new Vector2(x, y), new Vector2(x + w, y),
            new Vector2(x + w, y + h), new Vector2(x, y + h));

    private void Line(VertexHelper vh, Vector2 a, Vector2 b, float width)
    {
        Vector2 d = (b - a).normalized;
        Vector2 n = new Vector2(-d.y, d.x) * width * 0.5f;
        Polygon(vh, a - n, b - n, b + n, a + n);
    }

    private void Disc(VertexHelper vh, Vector2 center, float radius, Color tint)
    {
        int start = vh.currentVertCount;
        var rim = new Vector2[24];
        vh.AddVert(Point(center), tint, Vector2.zero);
        for (int i = 0; i <= 24; i++)
        {
            float angle = i * Mathf.PI * 2f / 24f;
            Vector2 p = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            if (i < rim.Length) rim[i] = p;
            vh.AddVert(Point(p), tint, Vector2.zero);
            if (i > 0) vh.AddTriangle(start, start + i, start + i + 1);
        }
        Feather(vh, rim, true, tint);
    }

    private void Gear(VertexHelper vh)
    {
        int start = vh.currentVertCount;
        const int count = 80;
        var outer = new Vector2[count];
        var inner = new Vector2[count];
        for (int i = 0; i <= count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float radius = i % 8 is >= 2 and <= 5 ? 48f : 38f;
            if (i < count)
            {
                outer[i] = new Vector2(50, 50) + direction * radius;
                inner[i] = new Vector2(50, 50) + direction * 19f;
            }
            vh.AddVert(Point(new Vector2(50, 50) + direction * radius), color, Vector2.zero);
            vh.AddVert(Point(new Vector2(50, 50) + direction * 19f), color, Vector2.zero);
            if (i == 0) continue;
            int a = start + (i - 1) * 2, b = start + i * 2;
            vh.AddTriangle(a, b, a + 1);
            vh.AddTriangle(a + 1, b, b + 1);
        }
        Feather(vh, outer, true, color);
        Feather(vh, inner, false, color);
    }
}
