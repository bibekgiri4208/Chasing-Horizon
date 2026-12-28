using UnityEngine;
using UnityEngine.UI;

// Tangent circular arcs around a sheared rectangle. Parallel contours keep the
// stroke the same width even on the diagonal. The outer fringe is one screen pixel.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class SettingsShape : MaskableGraphic
{
    public float radius, slope, stroke;
    public Color edge;
    public Color bottom;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        if (!canvas || r.width <= 0 || r.height <= 0) return;
        float half = Mathf.Min(radius, Mathf.Min(r.height, r.width) * .5f);
        float tilt = Mathf.Atan(slope);
        float dy = r.height * .5f - half;
        float dx = r.width * .5f - half - dy * slope;
        float aa = .55f / Mathf.Max(.1f, canvas.scaleFactor);
        int segments = Mathf.Clamp(Mathf.CeilToInt(half * .7f), 4, 24);
        int stride = stroke > 0 ? 4 : 2;
        var outer = stroke > 0 ? edge : color;
        Color Fill(float t) => bottom.a > 0 ? Color.Lerp(color, bottom, t) : color;
        var transparent = outer;
        transparent.a = 0;
        mesh.AddVert(r.center, Fill(.5f), Vector2.zero);
        for (int corner = 0; corner < 4; corner++)
        {
            bool top = corner < 2;
            bool right = corner == 0 || corner == 3;
            Vector2 center = r.center + new Vector2((right ? dx : -dx) + (top ? dy : -dy) * slope, top ? dy : -dy);
            float start = corner * Mathf.PI / 2 - (right == top ? tilt : 0);
            float end = (corner + 1) * Mathf.PI / 2 - (right == top ? 0 : tilt);
            for (int j = 0; j <= segments; j++)
            {
                float angle = Mathf.Lerp(start, end, (float)j / segments);
                Vector2 normal = new(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 p = center + normal * half;
                Color fill = Fill((r.yMax - p.y) / r.height);
                if (stroke > 0)
                {
                    mesh.AddVert(p - normal * (stroke + aa), fill, Vector2.zero);
                    mesh.AddVert(p - normal * (stroke - aa), edge, Vector2.zero);
                }
                mesh.AddVert(p - normal * aa, stroke > 0 ? outer : fill, Vector2.zero);
                mesh.AddVert(p + normal * aa, transparent, Vector2.zero);
            }
        }
        for (int i = 1; i < mesh.currentVertCount; i += stride)
        {
            int next = i + stride == mesh.currentVertCount ? 1 : i + stride;
            mesh.AddTriangle(0, next, i);
            for (int j = 0; j < stride - 1; j++)
            {
                mesh.AddTriangle(i + j, next + j, next + j + 1);
                mesh.AddTriangle(i + j, next + j + 1, i + j + 1);
            }
        }
    }
}
