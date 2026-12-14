using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private readonly Stack<List<Vector3>> terrainPolygonPool = new Stack<List<Vector3>>(32);

    private List<Vector3> RentTerrainPolygon() =>
        terrainPolygonPool.Count > 0 ? terrainPolygonPool.Pop() : new List<Vector3>(12);

    private void ReturnTerrainPolygon(List<Vector3> polygon)
    {
        polygon.Clear();
        terrainPolygonPool.Push(polygon);
    }

    private readonly struct RoadCollisionCut
    {
        public readonly Vector3 a, b, c, d;
        public readonly float minX, maxX, minZ, maxZ;

        public RoadCollisionCut(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            this.a = a; this.b = b; this.c = c; this.d = d;
            minX = Mathf.Min(a.x, Mathf.Min(b.x, Mathf.Min(c.x, d.x)));
            maxX = Mathf.Max(a.x, Mathf.Max(b.x, Mathf.Max(c.x, d.x)));
            minZ = Mathf.Min(a.z, Mathf.Min(b.z, Mathf.Min(c.z, d.z)));
            maxZ = Mathf.Max(a.z, Mathf.Max(b.z, Mathf.Max(c.z, d.z)));
        }
        public Vector3 Corner(int i) => i == 0 ? a : i == 1 ? b : i == 2 ? c : d;
    }

    private List<RoadCollisionCut> TerrainRoadCuts(Vector2Int tile)
    {
        var result = new List<RoadCollisionCut>();
        Vector3 origin = new Vector3((float)(tile.x * (double)TileSize - originX), 0,
            (float)(tile.y * (double)TileSize - originZ));
        float outer = roadHalfWidth + VergeWidth;
        float margin = outer + AlpineRoadPath.Step * 2;
        int minX = Mathf.FloorToInt((origin.x - margin) / SearchCell);
        int maxX = Mathf.FloorToInt((origin.x + TileSize + margin) / SearchCell);
        int minZ = Mathf.FloorToInt((origin.z - margin) / SearchCell);
        int maxZ = Mathf.FloorToInt((origin.z + TileSize + margin) / SearchCell);
        for (int x = minX; x <= maxX; x++)
            for (int z = minZ; z <= maxZ; z++)
            {
                if (!roadIndex.TryGetValue(new Vector2Int(x, z), out var samples)) continue;
                foreach (int index in samples)
                {
                    var a = path.Samples[index]; var b = path.Samples[index + 1];
                    // Neighboring cuts overlap by millimetres so float clipping
                    // cannot leave collidable hairline slivers at spline joins.
                    Vector3 start = a.position - a.forward * .003f, end = b.position + b.forward * .003f;
                    var cut = new RoadCollisionCut(start - a.Right * outer - origin,
                        end - b.Right * outer - origin, end + b.Right * outer - origin,
                        start + a.Right * outer - origin);
                    if (cut.maxX < 0 || cut.minX > TileSize || cut.maxZ < 0 || cut.minZ > TileSize) continue;
                    result.Add(cut);
                }
            }
        return result;
    }

    private void TerrainCollisionTriangle(AlpineMesh mesh, Vector3 a, Vector3 b, Vector3 c,
        List<RoadCollisionCut> cuts, List<List<Vector3>> fragments)
    {
        float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
        float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
        fragments.Clear();
        bool clipped = false;
        foreach (var cut in cuts)
        {
            if (cut.maxX < minX || cut.minX > maxX || cut.maxZ < minZ || cut.minZ > maxZ) continue;
            if (!clipped)
            {
                var triangle = RentTerrainPolygon();
                triangle.Add(a); triangle.Add(b); triangle.Add(c);
                fragments.Add(triangle); clipped = true;
            }
            // Subtract each convex road strip. Keep its outside pieces, discard
            // the inside. Heights remain on the original terrain triangle.
            for (int polygon = fragments.Count - 1; polygon >= 0; polygon--)
            {
                var inside = fragments[polygon];
                fragments.RemoveAt(polygon);
                for (int edge = 0; edge < 4 && inside.Count >= 3; edge++)
                {
                    SplitTerrainPolygon(inside, cut.Corner(edge), cut.Corner((edge + 1) % 4),
                        out var nextInside, out var outside);
                    ReturnTerrainPolygon(inside);
                    if (outside.Count >= 3) fragments.Add(outside);
                    else ReturnTerrainPolygon(outside);
                    inside = nextInside;
                }
                ReturnTerrainPolygon(inside);
            }
            if (fragments.Count == 0) return;
        }
        if (!clipped) { mesh.Triangle(a, b, c, Color.white); return; }
        foreach (var polygon in fragments)
        {
            for (int i = 1; i + 1 < polygon.Count; i++)
            {
                if (!AlpineMesh.IsStableSurfaceTriangle(polygon[0], polygon[i], polygon[i + 1])) continue;
                mesh.Triangle(polygon[0], polygon[i], polygon[i + 1], Color.white);
            }
            ReturnTerrainPolygon(polygon);
        }
        fragments.Clear();
    }

    private void SplitTerrainPolygon(List<Vector3> source, Vector3 a, Vector3 b,
        out List<Vector3> inside, out List<Vector3> outside)
    {
        inside = RentTerrainPolygon();
        outside = RentTerrainPolygon();
        Vector3 previous = source[source.Count - 1];
        float previousDistance = Distance(previous);
        foreach (Vector3 current in source)
        {
            float distance = Distance(current);
            if ((distance >= 0) != (previousDistance >= 0))
            {
                Vector3 intersection = Vector3.LerpUnclamped(previous, current, previousDistance / (previousDistance - distance));
                inside.Add(intersection); outside.Add(intersection);
            }
            if (distance >= 0) inside.Add(current); else outside.Add(current);
            previous = current; previousDistance = distance;
        }
        float Distance(Vector3 p) => -((b.x - a.x) * (p.z - a.z) - (b.z - a.z) * (p.x - a.x));
    }
}
