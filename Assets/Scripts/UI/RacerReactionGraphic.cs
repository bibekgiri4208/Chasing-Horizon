using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class RacerReactionGraphic : MaskableGraphic
{
    private static readonly Color32 Ink = new Color32(28, 20, 34, 255);
    private readonly List<Vector2> contour = new List<Vector2>(37);
    private bool burst, mirror;

    public void SetStyle(bool burst, bool mirror)
    {
        if (this.burst == burst && this.mirror == mirror) return;
        this.burst = burst;
        this.mirror = mirror;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        contour.Clear();
        // Trace a speech balloon or a shallow comic burst. Build the tail into
        // the contour so there is no ink seam across the base of the tail.
        int count = burst ? 32 : 36;
        int tailStart = burst ? 19 : 21;
        float flip = mirror ? -1f : 1f;
        var radii = rectTransform.rect.size * .5f;
        for (int i = 0; i < count; i++)
        {
            float a = i * (2f * Mathf.PI / count);
            float edge = !burst || i % 2 == 0 ? 1f : .88f;
            var p = new Vector2(Mathf.Cos(a) * edge, Mathf.Sin(a) * edge);
            contour.Add(Vector2.Scale(radii, new Vector2(flip * p.x, p.y)));
            if (i != tailStart) continue;
            contour.Add(Vector2.Scale(radii, new Vector2(-.99f * flip, -1.82f)));
            i += 2;
        }

        Draw(mesh, new Vector2(3f, -4f), Vector2.one, new Color32(28, 20, 34, 150));
        Draw(mesh, Vector2.zero, Vector2.one, Ink);
        Draw(mesh, Vector2.zero, new Vector2(.961f, .905f),
            burst ? new Color32(255, 233, 183, 255) : new Color32(255, 246, 232, 255));
    }

    private void Draw(VertexHelper mesh, Vector2 offset, Vector2 scale, Color32 tint)
    {
        int center = mesh.currentVertCount;
        mesh.AddVert(offset, tint, Vector2.zero);
        foreach (var point in contour)
            mesh.AddVert(Vector2.Scale(point, scale) + offset, tint, Vector2.zero);
        for (int i = 0; i < contour.Count; i++)
        {
            int a = center + 1 + i, b = center + 1 + (i + 1) % contour.Count;
            mesh.AddTriangle(center, mirror ? b : a, mirror ? a : b);
        }
    }
}
