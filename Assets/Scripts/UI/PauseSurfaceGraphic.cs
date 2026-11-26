using UnityEngine;
using UnityEngine.UI;

// Layered vector surfaces for the pause UI. The bevels stay crisp at any scale.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class PauseSurfaceGraphic : MaskableGraphic
{
    public enum Surface { Panel, Primary, Secondary }
    public Surface style;
    private readonly Vector2[] outline = new Vector2[6];

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (style == Surface.Panel)
        {
            Shape(vh, Shift(r, 8, -13), 31, new Color32(2, 6, 12, 142), new Color32(2, 6, 12, 142));
            Shape(vh, r, 31, new Color32(101, 121, 139, 255), new Color32(38, 51, 65, 255));
            Shape(vh, Inset(r, 2), 30, new Color32(28, 41, 54, 255), new Color32(11, 17, 27, 255));
            Shape(vh, Inset(r, 9), 25, new Color32(39, 53, 67, 255), new Color32(14, 22, 34, 255));
            Shape(vh, Inset(r, 10), 24, new Color32(24, 34, 46, 255), new Color32(13, 20, 31, 255));
            return;
        }

        bool primary = style == Surface.Primary;
        Shape(vh, Shift(r, 0, -4), 14, new Color32(7, 11, 17, 255), new Color32(7, 11, 17, 255));
        Shape(vh, r, 14, primary ? new Color32(255, 113, 130, 255) : new Color32(115, 135, 154, 255),
            primary ? new Color32(164, 30, 53, 255) : new Color32(61, 80, 99, 255));
        Shape(vh, Inset(r, 2), 13, primary ? new Color32(227, 44, 73, 255) : new Color32(49, 64, 80, 255),
            primary ? new Color32(182, 25, 52, 255) : new Color32(27, 39, 53, 255));
    }

    private static Rect Inset(Rect r, float n) => Rect.MinMaxRect(r.xMin + n, r.yMin + n, r.xMax - n, r.yMax - n);
    private static Rect Shift(Rect r, float x, float y) => new Rect(r.position + new Vector2(x, y), r.size);

    private void Shape(VertexHelper vh, Rect r, float cut, Color top, Color bottom)
    {
        outline[0] = new Vector2(r.xMin, r.yMax - cut);
        outline[1] = new Vector2(r.xMin + cut, r.yMax);
        outline[2] = new Vector2(r.xMax, r.yMax);
        outline[3] = new Vector2(r.xMax, r.yMin + cut);
        outline[4] = new Vector2(r.xMax - cut, r.yMin);
        outline[5] = new Vector2(r.xMin, r.yMin);
        float fringe = .8f / Mathf.Max(.1f, canvas ? canvas.scaleFactor : 1f);
        int first = vh.currentVertCount;
        vh.AddVert(r.center, Color.Lerp(bottom, top, .5f) * color, Vector2.zero);
        foreach (Vector2 p in outline)
        {
            Color tint = Color.Lerp(bottom, top, Mathf.InverseLerp(r.yMin, r.yMax, p.y)) * color;
            vh.AddVert(p, tint, Vector2.zero);
            tint.a = 0;
            // Chamfer normals give even coverage along both diagonal cuts.
            Vector2 n = new Vector2(p.x == r.xMin ? -1f : p.x == r.xMax ? 1f : 0f,
                p.y == r.yMin ? -1f : p.y == r.yMax ? 1f : 0f);
            vh.AddVert(p + (n + (p - r.center).normalized).normalized * fringe, tint, Vector2.zero);
        }
        for (int i = 0; i < outline.Length; i++)
        {
            int a = first + 1 + i * 2, b = first + 1 + (i + 1) % outline.Length * 2;
            vh.AddTriangle(first, a, b);
            vh.AddTriangle(a, a + 1, b);
            vh.AddTriangle(b, a + 1, b + 1);
        }
    }
}
