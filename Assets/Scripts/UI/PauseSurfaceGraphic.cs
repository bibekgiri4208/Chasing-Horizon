using UnityEngine;
using UnityEngine.UI;

// Layered vector surfaces for the pause UI. The bevels stay crisp at any scale.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class PauseSurfaceGraphic : MaskableGraphic
{
    private readonly Vector2[] outline = new Vector2[6];

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        Color shadow = new Color32(6, 9, 12, 165);
        Shape(vh, new Rect(r.position + new Vector2(6, -11), r.size), 31, shadow, shadow);
        Shape(vh, r, 31, RallyMenuTheme.Control, RallyMenuTheme.Ink);
        Shape(vh, Inset(r, 2), 30, RallyMenuTheme.Panel, RallyMenuTheme.Ink);
    }

    private static Rect Inset(Rect r, float n) => Rect.MinMaxRect(r.xMin + n, r.yMin + n, r.xMax - n, r.yMax - n);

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
