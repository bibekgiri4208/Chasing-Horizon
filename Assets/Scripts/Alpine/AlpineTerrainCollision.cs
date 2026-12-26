using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private readonly Stack<List<Vector3>> terrainPolygonPool = new Stack<List<Vector3>>(32);
    private readonly List<RoadCollisionCut>[] terrainCutGrid = new List<RoadCollisionCut>[TerrainResolution * TerrainResolution];
    private static readonly List<RoadCollisionCut> NoTerrainCuts = new List<RoadCollisionCut>(0);
    private readonly List<RoadCollisionCut> meadowRoadCuts = new List<RoadCollisionCut>(4096);
    private readonly List<int> terrainCutCandidates = new List<int>(1024);

    private IEnumerator IndexTerrainCuts(List<RoadCollisionCut> cuts)
    {
        for (int i = 0; i < terrainCutGrid.Length; i++) terrainCutGrid[i]?.Clear();
        int processed = 0;
        foreach (var cut in cuts)
        {
            int minX = Mathf.Clamp(Mathf.FloorToInt(cut.minX / GroundGrid), 0, TerrainResolution - 1);
            int maxX = Mathf.Clamp(Mathf.FloorToInt(cut.maxX / GroundGrid), 0, TerrainResolution - 1);
            int minZ = Mathf.Clamp(Mathf.FloorToInt(cut.minZ / GroundGrid), 0, TerrainResolution - 1);
            int maxZ = Mathf.Clamp(Mathf.FloorToInt(cut.maxZ / GroundGrid), 0, TerrainResolution - 1);
            for (int x = minX; x <= maxX; x++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    int index = x * TerrainResolution + z;
                    if (terrainCutGrid[index] == null) terrainCutGrid[index] = new List<RoadCollisionCut>(32);
                    terrainCutGrid[index].Add(cut);
                }
            if ((++processed & 63) == 0) yield return null;
        }
    }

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
        public readonly Vector3 normal;
        public readonly bool elevated;
        public readonly float minX, maxX, minZ, maxZ;

        public RoadCollisionCut(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool elevated = false)
        {
            this.a = a; this.b = b; this.c = c; this.d = d;
            this.elevated = elevated;
            normal = Vector3.Cross(b - a, c - a).normalized;
            minX = Mathf.Min(a.x, Mathf.Min(b.x, Mathf.Min(c.x, d.x)));
            maxX = Mathf.Max(a.x, Mathf.Max(b.x, Mathf.Max(c.x, d.x)));
            minZ = Mathf.Min(a.z, Mathf.Min(b.z, Mathf.Min(c.z, d.z)));
            maxZ = Mathf.Max(a.z, Mathf.Max(b.z, Mathf.Max(c.z, d.z)));
        }
        public Vector3 Corner(int i) => i == 0 ? a : i == 1 ? b : i == 2 ? c : d;
    }

    private IEnumerator TerrainRoadCuts(Vector2Int tile, List<RoadCollisionCut> result)
    {
        result.Clear();
        terrainCutCandidates.Clear();
        Vector3 origin = new Vector3((float)(tile.x * (double)TileSize - originX), 0,
            (float)(tile.y * (double)TileSize - originZ));
        float outer = roadHalfWidth + VergeWidth;
        float margin = (sakuraPass ? SpringPadWidth + VergeWidth :
            tougeDownhill ? GateHalfWidth + VergeWidth : outer) + AlpineRoadPath.Step * 2;
        int minX = Mathf.FloorToInt((origin.x - margin) / SearchCell);
        int maxX = Mathf.FloorToInt((origin.x + TileSize + margin) / SearchCell);
        int minZ = Mathf.FloorToInt((origin.z - margin) / SearchCell);
        int maxZ = Mathf.FloorToInt((origin.z + TileSize + margin) / SearchCell);
        for (int x = minX; x <= maxX; x++)
            for (int z = minZ; z <= maxZ; z++)
            {
                if (!roadIndex.TryGetValue(new Vector2Int(x, z), out var samples)) continue;
                terrainCutCandidates.AddRange(samples);
            }
        // Never retain a roadIndex bucket enumerator across yields: path
        // extension can reindex while scenery generation is in progress.
        int processed = 0;
        foreach (int index in terrainCutCandidates)
                {
                    streamingOperation = "Terrain road cuts";
                    for(int part=0;part<AlpineRoadPath.SurfaceSubdivisions;part++)
                    {
                        float t=part/(float)AlpineRoadPath.SurfaceSubdivisions;
                        var a = path.SmoothSample(index,t);
                        var b = path.SmoothSample(index,t+1f/AlpineRoadPath.SurfaceSubdivisions);
                        bool apron = tougeDownhill && !sakuraPass && index >= finishApproachIndex && a.distance < FinishDistance;
                        if (apron)
                        {
                            a = FinishSection(a);
                            b = FinishSection(b);
                        }
                        bool elevated = IsBridge(a, b);
                        float width = apron ? FinishApproachWidth(a.distance) + VergeWidth :
                            elevated ? roadHalfWidth + ShoulderWidth : LaneHalfWidth(a.distance) + VergeWidth;
                        float endWidth = apron ? FinishApproachWidth(b.distance) + VergeWidth :
                            sakuraPass ? LaneHalfWidth(b.distance) + VergeWidth : width;
                        // Neighboring cuts overlap by millimetres so float clipping
                        // cannot leave collidable hairline slivers at spline joins.
                        bool afterBridge = !elevated && part == 0 && index > 0 &&
                            IsBridge(path.Samples[index - 1], path.Samples[index]);
                        bool beforeBridge = !elevated && part == AlpineRoadPath.SurfaceSubdivisions - 1 &&
                            index + 2 < path.Samples.Count && IsBridge(path.Samples[index + 1], path.Samples[index + 2]);
                        // A wide land-verge cut must stop AT the abutment. Its
                        // overlap otherwise bites a 3 mm open slot in the
                        // narrower bridge-side terrain on both shoulders.
                        Vector3 start = a.position - a.forward * (afterBridge ? 0 : .003f);
                        Vector3 end = b.position + b.forward * (beforeBridge ? 0 : .003f);
                        var cut = new RoadCollisionCut(start - a.Right * width - origin,
                             end - b.Right * endWidth - origin, end + b.Right * endWidth - origin,
                            start + a.Right * width - origin, elevated);
                        if (cut.maxX < 0 || cut.minX > TileSize || cut.maxZ < 0 || cut.minZ > TileSize) continue;
                        result.Add(cut);
                    }
                    if ((++processed & 15) == 0) yield return null;
                }
    }

    private IEnumerator TerrainCollisionTriangle(AlpineMesh mesh, Vector3 a, Vector3 b, Vector3 c,
        List<RoadCollisionCut> cuts, List<List<Vector3>> fragments,
        bool background, Vector3 na = default, Vector3 nb = default, Vector3 nc = default,
        Color ca = default, Color cb = default, Color cc = default)
    {
        bool smooth = na.sqrMagnitude > .1f;
        float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
        float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
        fragments.Clear();
        bool clipped = false;
        try
        {
        foreach (var cut in cuts)
        {
            streamingOperation = "Terrain clipping";
            if (cut.maxX < minX || cut.minX > maxX || cut.maxZ < minZ || cut.minZ > maxZ) continue;
            if (cut.elevated && Vector3.Dot(a - cut.a, cut.normal) < -.15f &&
                Vector3.Dot(b - cut.a, cut.normal) < -.15f && Vector3.Dot(c - cut.a, cut.normal) < -.15f) continue;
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
                // A cut can overlap the original 4 m triangle but miss most
                // fragments left by previous cuts. Splitting those disjoint
                // polygons by four infinite planes only creates extra slivers.
                float left=float.MaxValue,right=float.MinValue,back=float.MaxValue,front=float.MinValue;
                foreach(var point in inside)
                {
                    left=Mathf.Min(left,point.x);right=Mathf.Max(right,point.x);
                    back=Mathf.Min(back,point.z);front=Mathf.Max(front,point.z);
                }
                if(right<cut.minX||left>cut.maxX||front<cut.minZ||back>cut.maxZ)continue;
                fragments.RemoveAt(polygon);
                for (int edge = 0; edge < (cut.elevated ? 5 : 4) && inside.Count >= 3; edge++)
                {
                    // For bridges, subtract only terrain above the underside.
                    // Keep the complete bed below it, but never allow coarse
                    // meadow triangles to poke through a dry bridge abutment.
                    SplitTerrainPolygon(inside, cut.Corner(edge % 4), cut.Corner((edge + 1) % 4),
                        out var nextInside, out var outside, edge == 4, cut);
                    ReturnTerrainPolygon(inside);
                    if (outside.Count >= 3) fragments.Add(outside);
                    else ReturnTerrainPolygon(outside);
                    inside = nextInside;
                }
                ReturnTerrainPolygon(inside);
                if (background && StreamingSliceExpired) yield return null;
            }
            if (fragments.Count == 0) yield break;
        }
        if (!clipped) { Emit(a, b, c); yield break; }
        foreach (var polygon in fragments)
        {
            for (int i = 1; i + 1 < polygon.Count; i++)
            {
                if (!AlpineMesh.IsStableSurfaceTriangle(polygon[0], polygon[i], polygon[i + 1])) continue;
                Emit(polygon[0], polygon[i], polygon[i + 1]);
            }
        }
        }
        finally
        {
            foreach (var polygon in fragments) ReturnTerrainPolygon(polygon);
            fragments.Clear();
        }

        void Emit(Vector3 p, Vector3 q, Vector3 r)
        {
            if (!smooth) { mesh.Triangle(p, q, r, Color.white); return; }
            Attributes(p, out Vector3 pn, out Color pc);
            Attributes(q, out Vector3 qn, out Color qc);
            Attributes(r, out Vector3 rn, out Color rc);
            mesh.SmoothTriangle(p, q, r, pn, qn, rn, pc, qc, rc);
        }

        void Attributes(Vector3 p, out Vector3 normal, out Color color)
        {
            float area = Cross(b - a, c - a);
            float v = Cross(p - a, c - a) / area, w = Cross(b - a, p - a) / area, u = 1 - v - w;
            normal = (na * u + nb * v + nc * w).normalized;
            color = ca * u + cb * v + cc * w;
        }
    }

    private void SplitTerrainPolygon(List<Vector3> source, Vector3 a, Vector3 b,
        out List<Vector3> inside, out List<Vector3> outside, bool heightPlane = false, RoadCollisionCut cut = default)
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
        float Distance(Vector3 p) => heightPlane ? Vector3.Dot(p - cut.a, cut.normal) + .15f :
            -((b.x - a.x) * (p.z - a.z) - (b.z - a.z) * (p.x - a.x));
    }
}
