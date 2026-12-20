using System.Collections.Generic;
using UnityEngine;

public static partial class EngineUpgradeAuthoring
{
    private static Mesh BuildCompartment(Transform car, MeshFilter[] filters, EngineBayDefinition definition)
    {
        var box = definition.opening;
        float floor = Mathf.Min(box.min.y - .055f, definition.engineHeight - .29f);
        const float overlap = .018f;
        var positions = new List<Vector3>();
        var triangles = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int start = positions.Count;
            positions.AddRange(new[] { a, b, c, d });
            triangles.AddRange(new[] { start, start+1, start+2, start, start+2, start+3 });
        }
        var corners = new[] {
            new Vector2(box.min.x, box.min.z), new Vector2(box.max.x, box.min.z),
            new Vector2(box.max.x, box.max.z), new Vector2(box.min.x, box.max.z)
        };
        var sampleBox = box;
        sampleBox.Expand(new Vector3(.08f, .08f, .08f));
        Vector3 Top(Vector2 point)
        {
            float? height = SurfaceHeight(car, filters, sampleBox, point.x, point.y);
            return new Vector3(point.x, Mathf.Min(height ?? box.max.y, box.max.y) + .002f, point.y);
        }
        Vector2 Outer(Vector2 point) => new Vector2(
            point.x + Mathf.Sign(point.x - box.center.x) * overlap,
            point.y + Mathf.Sign(point.y - box.center.z) * overlap);
        // Each edge has a continuous wall all the way to the same closed sump.
        // An overlapping, body-sampled top flange hides the cut seam even on
        // sloped/curved hoods, without stretching the engine model to seal it.
        const int spans = 10;
        for (int edge = 0; edge < 4; edge++)
            for (int i = 0; i < spans; i++)
            {
                var a = Vector2.Lerp(corners[edge], corners[(edge+1)%4], i/(float)spans);
                var b = Vector2.Lerp(corners[edge], corners[(edge+1)%4], (i+1)/(float)spans);
                var oa = Outer(a); var ob = Outer(b);
                var innerA = Top(a); var innerB = Top(b);
                var outerA = Top(oa); var outerB = Top(ob);
                Quad(innerA, innerB, outerB, outerA);
                Quad(outerA, outerB, new Vector3(ob.x, floor, ob.y), new Vector3(oa.x, floor, oa.y));
            }
        Quad(new Vector3(box.min.x-overlap, floor, box.min.z-overlap),
            new Vector3(box.min.x-overlap, floor, box.max.z+overlap),
            new Vector3(box.max.x+overlap, floor, box.max.z+overlap),
            new Vector3(box.max.x+overlap, floor, box.min.z-overlap));
        var mesh = new Mesh { name = definition.car + " fitted sealed engine compartment" };
        mesh.SetVertices(positions);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
