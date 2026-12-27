using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("Chasing Horizon/UI/Menu Icon")]
[ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
public sealed class MenuIconGraphic : MaskableGraphic
{
    public enum Symbol {
        Play, Garage, Settings, Quit, Previous, Next, Wrench, Spray, Exhaust, Hood, Fender, Spoiler, Wheel, Pause, BodyKit,
        RimSix, RimDeep, RimMesh, RimForged, RimSplit, RimEight, RimDish, RimTurbine, Underglow,
        RimRetro, RimCross, RimPetal, RimThreePiece, RimTriangle, RimStar, RimTwelve, RimDoubleThree,
        Restart
    }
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
            case Symbol.Previous:
            case Symbol.Next:
                float tip = symbol == Symbol.Previous ? 18f : 82f;
                float tail = 100f - tip;
                Polygon(vh, new Vector2(tail, 90), new Vector2(tip, 50), new Vector2(tail, 10));
                break;
            case Symbol.Wrench:
                Polygon(vh, new Vector2(9, 21), new Vector2(48, 62), new Vector2(47, 80), new Vector2(59, 94),
                    new Vector2(76, 96), new Vector2(64, 82), new Vector2(76, 70), new Vector2(92, 84),
                    new Vector2(94, 70), new Vector2(83, 53), new Vector2(65, 49), new Vector2(26, 9), new Vector2(14, 7));
                break;
            case Symbol.Spray:
                Polygon(vh, new Vector2(10,14), new Vector2(36,4), new Vector2(63,62), new Vector2(40,73));
                Quad(vh, 45, 72, 12, 12);
                Line(vh, new(62,80), new(84,88), 7);
                Line(vh, new(63,72), new(90,67), 7);
                break;
            case Symbol.Exhaust:
                Polygon(vh, new Vector2(19,35), new Vector2(45,15), new Vector2(81,57), new Vector2(60,77));
                Line(vh, new(10,20), new(28,34), 10);
                Line(vh, new(72,68), new(89,85), 10);
                break;
            case Symbol.Underglow:
                Line(vh, new(18, 50), new(28, 70), 6);
                Line(vh, new(28, 70), new(72, 70), 6);
                Line(vh, new(72, 70), new(82, 50), 6);
                Quad(vh, 12, 38, 76, 15);
                Quad(vh, 18, 30, 12, 12);
                Quad(vh, 70, 30, 12, 12);
                Line(vh, new(23, 23), new(13, 10), 5);
                Line(vh, new(50, 24), new(50, 7), 5);
                Line(vh, new(77, 23), new(87, 10), 5);
                break;
            case Symbol.Hood:
                Polygon(vh, new Vector2(7,25), new Vector2(93,25), new Vector2(78,76), new Vector2(22,76));
                break;
            case Symbol.Fender:
                Polygon(vh, new Vector2(5,22), new Vector2(11,52), new Vector2(32,72), new Vector2(68,72),
                    new Vector2(89,52), new Vector2(95,22), new Vector2(79,22), new Vector2(71,45),
                    new Vector2(59,56), new Vector2(41,56), new Vector2(28,45), new Vector2(21,22));
                break;
            case Symbol.Spoiler:
                Quad(vh, 7, 56, 86, 16);
                Quad(vh, 22, 27, 10, 32);
                Quad(vh, 67, 27, 10, 32);
                break;
            case Symbol.Wheel:
                for (int i = 0; i < 20; i++)
                {
                    float a0 = i * 18f * Mathf.Deg2Rad, a1 = (i + 1) * 18f * Mathf.Deg2Rad;
                    Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                    Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                    Polygon(vh, new Vector2(50, 50) + d0 * 28f, new Vector2(50, 50) + d0 * 38f,
                        new Vector2(50, 50) + d1 * 38f, new Vector2(50, 50) + d1 * 28f);
                }
                for (int i = 0; i < 5; i++)
                {
                    float angle = (18f + i * 72f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector2 perp = new Vector2(-dir.y, dir.x) * 7f;
                    Vector2 inner = new Vector2(50, 50) + dir * 9f;
                    Vector2 outer = new Vector2(50, 50) + dir * 29f;
                    Polygon(vh, inner - perp, outer - perp * .7f, outer + perp * .7f, inner + perp);
                }
                Disc(vh, new Vector2(50, 50), 10, color);
                break;
            case Symbol.BodyKit:
                Polygon(vh, new(5, 20), new(5, 48), new(20, 58), new(30, 80),
                    new(70, 80), new(80, 58), new(95, 48), new(95, 20),
                    new(79, 20), new(79, 35), new(21, 35), new(21, 20));
                Quad(vh, 0, 15, 100, 6);
                Line(vh, new(25, 53), new(75, 53), 6);
                break;
            case Symbol.RimSix:
            case Symbol.RimDeep:
            case Symbol.RimMesh:
            case Symbol.RimForged:
            case Symbol.RimSplit:
            case Symbol.RimEight:
            case Symbol.RimDish:
            case Symbol.RimTurbine:
            case Symbol.RimRetro:
            case Symbol.RimCross:
            case Symbol.RimPetal:
            case Symbol.RimThreePiece:
            case Symbol.RimTriangle:
            case Symbol.RimStar:
            case Symbol.RimTwelve:
            case Symbol.RimDoubleThree:
                Rim(vh);
                break;
            case Symbol.Pause:
                Quad(vh, 27, 16, 17, 68);
                Quad(vh, 56, 16, 17, 68);
                break;
            case Symbol.Restart:
                Vector2 centre = new(52, 50);
                for (int i = 0; i < 20; i++)
                {
                    Vector2 a = Direction(145 - i * 15), b = Direction(130 - i * 15);
                    Polygon(vh, centre + a * 27, centre + a * 40, centre + b * 40, centre + b * 27);
                }
                Polygon(vh, new(5, 94), new(9, 51), new(51, 60));
                break;
        }
    }

    // Flat, single-color menu pictograms. These do not read model meshes,
    // textures or rendered wheel thumbnails.
    private void Rim(VertexHelper vh)
    {
        Ring(vh, 32, 40);
        switch (symbol)
        {
            case Symbol.RimDeep:
                Ring(vh, 27, 29);
                RimSpokes(vh, 5, 10, 29, 7, 90);
                break;
            case Symbol.RimSix:
                RimSpokes(vh, 6, 9, 34, 6, 0);
                break;
            case Symbol.RimEight:
                RimSpokes(vh, 8, 9, 34, 4, 0);
                break;
            case Symbol.RimForged:
                for (int i = 0; i < 6; i++)
                {
                    Vector2 radial = Direction(15 + i * 60), tangent = new Vector2(-radial.y, radial.x);
                    Vector2 a = new Vector2(50, 50) + radial * 9;
                    Vector2 b = new Vector2(50, 50) + radial * 34;
                    Polygon(vh, a - tangent * 5, b - tangent * 3.5f,
                        b + tangent * 3.5f, a + tangent * 5);
                }
                break;
            case Symbol.RimMesh:
                for (int i = 0; i < 10; i++)
                    for (int side = -1; side <= 1; side += 2)
                        Line(vh, new Vector2(50, 50) + Direction(i * 36) * 10,
                            new Vector2(50, 50) + Direction(i * 36 + side * 36) * 34, 2.5f);
                break;
            case Symbol.RimSplit:
                for (int i = 0; i < 6; i++)
                {
                    float a = 90 + i * 60;
                    Vector2 root = new Vector2(50, 50) + Direction(a) * 10;
                    Vector2 split = new Vector2(50, 50) + Direction(a) * 20;
                    Line(vh, root, split, 5);
                    Line(vh, split, new Vector2(50, 50) + Direction(a - 13) * 34, 3);
                    Line(vh, split, new Vector2(50, 50) + Direction(a + 13) * 34, 3);
                }
                break;
            case Symbol.RimDish:
                Ring(vh, 9, 26);
                RimSpokes(vh, 8, 24, 34, 6, 0);
                break;
            case Symbol.RimTurbine:
                for (int i = 0; i < 5; i++)
                {
                    var points = new Vector2[10];
                    for (int j = 0; j < 5; j++)
                    {
                        float t = j / 4f, a = i * 72 + 48 * t * t;
                        Vector2 center = new Vector2(50, 50) + Direction(a) * Mathf.Lerp(9, 34, t);
                        Vector2 tangent = Direction(a + 90) * Mathf.Lerp(3, 5, t);
                        points[j] = center - tangent;
                        points[9 - j] = center + tangent;
                    }
                    Polygon(vh, points);
                }
                break;
            case Symbol.RimRetro:
                for (int i = 0; i < 3; i++)
                {
                    Vector2 radial = Direction(-90 + i * 120), tangent = Direction(i * 120);
                    Vector2 a = new Vector2(50, 50) + radial * 9;
                    Vector2 b = new Vector2(50, 50) + radial * 34;
                    Polygon(vh, a - tangent * 6, b - tangent * 9, b + tangent * 9, a + tangent * 6);
                }
                break;
            case Symbol.RimCross:
            case Symbol.RimThreePiece:
                RimSpokes(vh, 4, 9, 34, 12, 0);
                if (symbol == Symbol.RimThreePiece)
                {
                    Ring(vh, 28, 29);
                    for (int i = 0; i < 20; i++)
                        Disc(vh, new Vector2(50, 50) + Direction(9 + i * 18) * 30.5f, .8f, color);
                }
                break;
            case Symbol.RimPetal:
                Ring(vh, 28, 34);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 radial = Direction(i * 90), tangent = Direction(i * 90 + 90);
                    var points = new Vector2[10];
                    for (int j = 0; j < 5; j++)
                    {
                        float r = Mathf.Lerp(9, 32, j / 4f), width = 4 + .028f * (r - 20) * (r - 20);
                        Vector2 p = new Vector2(50, 50) + radial * r;
                        points[j] = p - tangent * width;
                        points[9 - j] = p + tangent * width;
                    }
                    Polygon(vh, points);
                }
                break;
            case Symbol.RimTriangle:
                for (int i = 0; i < 5; i++)
                {
                    Vector2 radial = Direction(90 + i * 72), tangent = Direction(180 + i * 72);
                    Polygon(vh, new Vector2(50, 50) + radial * 9 - tangent * 5,
                        new Vector2(50, 50) + radial * 34 - tangent * 8,
                        new Vector2(50, 50) + radial * 34 + tangent * 8,
                        new Vector2(50, 50) + radial * 9 + tangent * 5);
                }
                break;
            case Symbol.RimStar:
            case Symbol.RimDoubleThree:
                int count = symbol == Symbol.RimStar ? 5 : 3;
                for (int i = 0; i < count; i++)
                {
                    Vector2 radial = Direction(90 + i * 360f / count), tangent = Direction(180 + i * 360f / count);
                    Vector2 root = new Vector2(50, 50) + radial * 10;
                    Vector2 end = new Vector2(50, 50) + radial * 33;
                    Line(vh, root - tangent * 4, end - tangent * 4, 4);
                    Line(vh, root + tangent * 4, end + tangent * 4, 4);
                    Line(vh, root - tangent * 4, root + tangent * 4, 4);
                    if (count == 5) Line(vh, end - tangent * 4, end + tangent * 4, 4);
                }
                break;
            case Symbol.RimTwelve:
                Ring(vh, 9, 25);
                RimSpokes(vh, 12, 24, 34, 4.5f, 15);
                break;
        }
        Disc(vh, new Vector2(50, 50), 9, color);
    }

    private static Vector2 Direction(float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    private void Ring(VertexHelper vh, float inner, float outer)
    {
        const int count = 40;
        int start = vh.currentVertCount;
        var outside = new Vector2[count];
        var inside = new Vector2[count];
        for (int i = 0; i <= count; i++)
        {
            Vector2 direction = Direction(i * 360f / count), center = new Vector2(50, 50);
            Vector2 a = center + direction * outer, b = center + direction * inner;
            if (i < count) { outside[i] = a; inside[i] = b; }
            vh.AddVert(Point(a), color, Vector2.zero);
            vh.AddVert(Point(b), color, Vector2.zero);
            if (i == 0) continue;
            int previous = start + (i - 1) * 2, current = start + i * 2;
            vh.AddTriangle(previous, current, previous + 1);
            vh.AddTriangle(previous + 1, current, current + 1);
        }
        Feather(vh, outside, true, color);
        Feather(vh, inside, false, color);
    }

    private void RimSpokes(VertexHelper vh, int count, float inner, float outer, float width, float phase)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 radial = Direction(phase + i * 360f / count);
            Line(vh, new Vector2(50, 50) + radial * inner, new Vector2(50, 50) + radial * outer, width);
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
