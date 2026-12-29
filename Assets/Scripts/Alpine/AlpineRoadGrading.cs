using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private const float GroundGrid = 4f;
    private const float AsphaltHeight = .13f;
    private const float ShoulderWidth = .55f;
    private const float VergeWidth = 1.8f;
    private readonly Dictionary<Vector2Int, float> gradingHeights = new Dictionary<Vector2Int, float>();
    private readonly Dictionary<Vector2Int, GroundVertex> gradingVertices = new Dictionary<Vector2Int, GroundVertex>();
    private Vector2Int lastGradingCenter = new Vector2Int(int.MinValue, int.MinValue);
    private readonly GradePoint[] gradeClipA = new GradePoint[12], gradeClipB = new GradePoint[12];
    private readonly Vector3[] gradePoints = new Vector3[12], gradeNormals = new Vector3[12];
    private readonly Color[] gradeColors = new Color[12];
    private readonly List<float> gradeBreaks = new List<float>(8);
    private Vector2Int[] gradingSnapshot;

    private struct GroundVertex
    {
        public float height;
        public Vector3 normal;
        public Color color;
    }

    private struct GradePoint
    {
        public Vector3 position;
        public float blend;
        public GradePoint(Vector3 position, float blend = 0f) { this.position = position; this.blend = blend; }
    }

    private float GridHeight(int x, int z)
    {
        var key = new Vector2Int(x, z);
        if (!gradingHeights.TryGetValue(key, out float height))
        {
            height = GroundHeight((double)x * GroundGrid, (double)z * GroundGrid, out _);
            gradingHeights.Add(key, height);
        }
        return height;
    }

    private GroundVertex GridVertex(int x, int z)
    {
        var key = new Vector2Int(x, z);
        if (gradingVertices.TryGetValue(key, out var vertex)) return vertex;
        vertex = new GroundVertex
        {
            height = GridHeight(x, z),
            normal = new Vector3(GridHeight(x - 1, z) - GridHeight(x + 1, z), GroundGrid * 2,
                GridHeight(x, z - 1) - GridHeight(x, z + 1)).normalized,
            color = MeadowColor((double)x * GroundGrid, (double)z * GroundGrid)
        };
        gradingVertices.Add(key, vertex);
        return vertex;
    }

    private Color MeadowColor(double x, double z, bool forestFloor = true)
    {
        float pigment = Mathf.PerlinNoise((float)(x * .018) + 40, (float)(z * .018) + 40);
        float patches = Mathf.PerlinNoise((float)(x * .065) + 117, (float)(z * .065) + 73);
        Color meadow = Color.Lerp(new Color(.40f, .53f, .29f), new Color(.60f, .68f, .40f),
            pigment * .75f + patches * .25f);
        var water = LandscapeWater(x, z);
        float coverage = Mathf.SmoothStep(0, 1, (water.shoreDistance + 1) / 10);
        Color result = Color.Lerp(new Color(.57f, .59f, .45f), meadow, coverage);
        if(UnifiedForestEnabled)
        {
            // Terrain-only vertex payload: soft forest-floor occlusion, baked
            // once per streamed vertex. No distant lights/shadow-map casters.
            result.b=forestFloor?coverage*ForestFloorOcclusion(x,z):0;
        }
        result.a = coverage;
        return result;
    }

    // This samples the triangles actually baked into the meadow, rather than
    // a different analytic height between grid vertices.
    private float TerrainMeshHeight(double x, double z)
    {
        int ix = (int)Math.Floor(x / GroundGrid), iz = (int)Math.Floor(z / GroundGrid);
        float u = (float)(x / GroundGrid - ix), v = (float)(z / GroundGrid - iz);
        return v >= u
            ? GridHeight(ix, iz) * (1 - v) + GridHeight(ix, iz + 1) * (v - u) + GridHeight(ix + 1, iz + 1) * u
            : GridHeight(ix, iz) * (1 - u) + GridHeight(ix + 1, iz + 1) * v + GridHeight(ix + 1, iz) * (u - v);
    }

    private void GradeStrip(AlpineMesh mesh, Vector3 a, Vector3 b, Vector3 ar, Vector3 br,
        float side, float inner, float outer, float innerHeight, float outerHeight,
        Vector3 origin, Color color, bool grass, float cover = .001f, float endInnerHeight = float.NaN)
    {
        Vector3 ai = a + ar * (side * inner) + Vector3.up * innerHeight;
        Vector3 bi = b + br * (side * inner) + Vector3.up * (float.IsNaN(endInnerHeight) ? innerHeight : endInnerHeight);
        Vector3 ao = a + ar * (side * outer) + Vector3.up * outerHeight;
        Vector3 bo = b + br * (side * outer) + Vector3.up * outerHeight;
        if (grass)
        {
            TerrainGradeStrip(mesh, ai, bi, ao, bo, ar, br, side, origin, cover);
            return;
        }
        var p0 = new GradePoint(ai);
        var p1 = new GradePoint(bi);
        var p2 = new GradePoint(bo, grass ? 1 : 0);
        var p3 = new GradePoint(ao, grass ? 1 : 0);
        if (side > 0)
        {
            GradeTriangle(mesh, p0, p1, p2, origin, color, grass, cover);
            GradeTriangle(mesh, p0, p2, p3, origin, color, grass, cover);
        }
        else
        {
            GradeTriangle(mesh, p0, p2, p1, origin, color, grass, cover);
            GradeTriangle(mesh, p0, p3, p2, origin, color, grass, cover);
        }
    }

    private void TerrainGradeStrip(AlpineMesh mesh, Vector3 ai, Vector3 bi, Vector3 ao, Vector3 bo,
        Vector3 ar, Vector3 br, float side, Vector3 origin, float cover)
    {
        double wx = origin.x + originX, wz = origin.z + originZ;
        gradeBreaks.Clear();
        gradeBreaks.Add(0);
        gradeBreaks.Add(1);
        // Only the outer boundary must follow the terrain's piecewise planes.
        // Split it at every X/Z/diagonal grid crossing, then build planar ruled
        // strips. Blending height by blend AGAIN after polygon clipping creates
        // a quadratic surface and near-vertical skinny triangles.
        Crossings(wx + ao.x, wx + bo.x);
        Crossings(wz + ao.z, wz + bo.z);
        Crossings(wx + ao.x - wz - ao.z, wx + bo.x - wz - bo.z);
        gradeBreaks.Sort();
        // Adjacent pieces share the exact outer endpoint. Reuse the three
        // terrain-grid lookups and interpolation at each clipping boundary.
        float previousT = -1;
        GroundVertex previousVertex = default;
        for (int i = 0; i + 1 < gradeBreaks.Count; i++)
        {
            float ta = gradeBreaks[i], tb = gradeBreaks[i + 1];
            if (tb - ta < .00001f) continue;
            Vector3 ia = Vector3.Lerp(ai, bi, ta), ib = Vector3.Lerp(ai, bi, tb);
            Vector3 oa = Vector3.Lerp(ao, bo, ta), ob = Vector3.Lerp(ao, bo, tb);
            GroundVertex ga = ta == previousT ? previousVertex : TerrainMeshVertex(wx + oa.x, wz + oa.z);
            GroundVertex gb = TerrainMeshVertex(wx + ob.x, wz + ob.z);
            previousT = tb;
            previousVertex = gb;
            oa.y = ga.height - origin.y;
            ob.y = gb.height - origin.y;
            ia.y += cover; ib.y += cover;
            Vector3 na = Vector3.Cross(bi - ai, Vector3.Lerp(ar, br, ta)).normalized;
            Vector3 nb = Vector3.Cross(bi - ai, Vector3.Lerp(ar, br, tb)).normalized;
            Color ca = ga.color, cb = gb.color, da = ga.color, db = gb.color;
            ca.a = cb.a = 0;
            da.a = db.a = 1;
            if (side > 0)
            {
                Emit(ia, ib, ob, na, nb, gb.normal, ca, cb, db);
                Emit(ia, ob, oa, na, gb.normal, ga.normal, ca, db, da);
            }
            else
            {
                Emit(ia, ob, ib, na, gb.normal, nb, ca, db, cb);
                Emit(ia, oa, ob, na, ga.normal, gb.normal, ca, da, db);
            }
        }

        void Crossings(double from, double to)
        {
            if (Math.Abs(to - from) < .000001) return;
            int first = (int)Math.Floor(Math.Min(from, to) / GroundGrid) + 1;
            int last = (int)Math.Floor(Math.Max(from, to) / GroundGrid);
            for (int grid = first; grid <= last; grid++)
            {
                float t = (float)((grid * (double)GroundGrid - from) / (to - from));
                if (t > .00001f && t < .99999f) gradeBreaks.Add(t);
            }
        }
        void Emit(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Color ca, Color cb, Color cc)
        {
            if (AlpineMesh.IsStableSurfaceTriangle(a, b, c))
                mesh.SmoothTriangle(a, b, c, na, nb, nc, ca, cb, cc);
        }
    }

    private GroundVertex TerrainMeshVertex(double x, double z)
    {
        int ix = (int)Math.Floor(x / GroundGrid), iz = (int)Math.Floor(z / GroundGrid);
        float u = (float)(x / GroundGrid - ix), v = (float)(z / GroundGrid - iz);
        GroundVertex a = GridVertex(ix, iz), c = GridVertex(ix + 1, iz + 1);
        GroundVertex b = v >= u ? GridVertex(ix, iz + 1) : GridVertex(ix + 1, iz);
        float wa = v >= u ? 1 - v : 1 - u, wb = Mathf.Abs(v - u), wc = Mathf.Min(u, v);
        return new GroundVertex
        {
            height = a.height * wa + b.height * wb + c.height * wc,
            normal = (a.normal * wa + b.normal * wb + c.normal * wc).normalized,
            color = a.color * wa + b.color * wb + c.color * wc
        };
    }

    // Split against the terrain's grid triangles. Matching only at the spline
    // samples leaves cracks wherever an outer edge crosses a terrain diagonal.
    // Clipping inserts the SAME intersection vertices on either side of a join.
    private void GradeTriangle(AlpineMesh mesh, GradePoint a, GradePoint b, GradePoint c,
        Vector3 origin, Color color, bool grass = false, float cover = .001f)
    {
        double wx = origin.x + originX, wz = origin.z + originZ;
        int minX = (int)Math.Floor((Mathf.Min(a.position.x, Mathf.Min(b.position.x, c.position.x)) + wx) / GroundGrid);
        int maxX = (int)Math.Floor((Mathf.Max(a.position.x, Mathf.Max(b.position.x, c.position.x)) + wx) / GroundGrid);
        int minZ = (int)Math.Floor((Mathf.Min(a.position.z, Mathf.Min(b.position.z, c.position.z)) + wz) / GroundGrid);
        int maxZ = (int)Math.Floor((Mathf.Max(a.position.z, Mathf.Max(b.position.z, c.position.z)) + wz) / GroundGrid);
        Vector3 roadNormal = Vector3.Cross(b.position - a.position, c.position - a.position).normalized;
        for (int x = minX; x <= maxX; x++)
            for (int z = minZ; z <= maxZ; z++)
            {
                Vector3 ga = Point(x, z), gb = Point(x, z + 1);
                Vector3 gc = Point(x + 1, z + 1), gd = Point(x + 1, z);
                Emit(ga, gb, gc, GridVertex(x, z), GridVertex(x, z + 1), GridVertex(x + 1, z + 1));
                Emit(ga, gc, gd, GridVertex(x, z), GridVertex(x + 1, z + 1), GridVertex(x + 1, z));
            }

        Vector3 Point(int x, int z) => new Vector3((float)(x * (double)GroundGrid - wx),
            GridHeight(x, z) - origin.y, (float)(z * (double)GroundGrid - wz));

        void Emit(Vector3 ga, Vector3 gb, Vector3 gc, GroundVertex va, GroundVertex vb, GroundVertex vc)
        {
            gradeClipA[0] = a; gradeClipA[1] = b; gradeClipA[2] = c;
            int count = Clip(gradeClipA, 3, gradeClipB, ga, gb);
            count = Clip(gradeClipB, count, gradeClipA, gb, gc);
            count = Clip(gradeClipA, count, gradeClipB, gc, ga);
            if (count < 3) return;
            float area = Cross(gb - ga, gc - ga);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = gradeClipB[i].position;
                float v = Cross(p - ga, gc - ga) / area, w = Cross(gb - ga, p - ga) / area;
                float u = 1 - v - w;
                float height = ga.y * u + gb.y * v + gc.y * w;
                Vector3 normal = va.normal * u + vb.normal * v + vc.normal * w;
                // A millimetre of interior cover is enough for the verge; its
                // outer edge meets the clipped field exactly.
                // The road is never displaced by the meadow. Only the outer
                // verge conforms, and matches every terrain-grid intersection.
                p.y = grass ? Mathf.Lerp(p.y, height, gradeClipB[i].blend) +
                    cover * (1 - gradeClipB[i].blend) : p.y;
                gradePoints[i] = p;
                gradeNormals[i] = Vector3.Lerp(roadNormal, normal, gradeClipB[i].blend);
                gradeColors[i] = grass ? va.color * u + vb.color * v + vc.color * w : color;
                // Only the material coverage changes; the conformed collision
                // vertices and all existing road/terrain joins stay identical.
                if (grass) gradeColors[i].a = gradeClipB[i].blend;
            }
            for (int i = 1; i + 1 < count; i++)
            {
                if (!AlpineMesh.IsStableSurfaceTriangle(gradePoints[0], gradePoints[i], gradePoints[i + 1])) continue;
                mesh.SmoothTriangle(gradePoints[0], gradePoints[i], gradePoints[i + 1], gradeNormals[0], gradeNormals[i], gradeNormals[i + 1],
                    gradeColors[0], gradeColors[i], gradeColors[i + 1]);
            }
        }
    }

    private static int Clip(GradePoint[] source, int count, GradePoint[] result, Vector3 a, Vector3 b)
    {
        int written = 0;
        if (count == 0) return 0;
        GradePoint previous = source[count - 1];
        float previousDistance = -Cross(b - a, previous.position - a);
        for (int i = 0; i < count; i++)
        {
            GradePoint current = source[i];
            float distance = -Cross(b - a, current.position - a);
            // Classify and intersect against the same plane. The old negative
            // epsilon could classify two outside points differently, then
            // extrapolate an intersection beyond the edge into a thin spike.
            bool inside = distance >= 0, wasInside = previousDistance >= 0;
            if (inside != wasInside)
            {
                float t = Mathf.Clamp01(previousDistance / (previousDistance - distance));
                result[written++] = new GradePoint(Vector3.LerpUnclamped(previous.position, current.position, t),
                    Mathf.LerpUnclamped(previous.blend, current.blend, t));
            }
            if (inside) result[written++] = current;
            previous = current; previousDistance = distance;
        }
        return written;
    }

    private static float Cross(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;

    private void ClearGradingCache()
    {
        gradingHeights.Clear(); gradingVertices.Clear();
        backdropWaterCells.Clear(); mountainWaterCells.Clear();
        backdropHeights.Clear(); backdropColors.Clear(); backdropNormals.Clear();
        lastGradingCenter = new Vector2Int(int.MinValue, int.MinValue);
    }

    private void PruneGradingCache(Vector2Int center)
    {
        Drain(PruneGradingSteps(center));
    }

    private IEnumerator PruneGradingSteps(Vector2Int center)
    {
        if (center == lastGradingCenter) yield break;
        lastGradingCenter = center;
        int radius = Mathf.CeilToInt(((sceneryRadius + 2) * TileSize + 16) / GroundGrid);
        int forward = Mathf.Max(radius, Mathf.CeilToInt(roadAhead / GroundGrid));
        int cx = center.x * (int)(TileSize / GroundGrid), cz = center.y * (int)(TileSize / GroundGrid);
        int band=(int)Math.Floor(center.y/4.0);
        int backdropMin=(band-RidgeBehind-1)*(512/(int)GroundGrid)-2;
        int backdropMax=(band+RidgeAhead+2)*(512/(int)GroundGrid)+2;
        int count = gradingHeights.Count;
        if (gradingSnapshot == null || gradingSnapshot.Length < count)
            gradingSnapshot = new Vector2Int[Mathf.NextPowerOfTwo(Mathf.Max(131072, count + 32768))];
        gradingHeights.Keys.CopyTo(gradingSnapshot, 0);
        yield return null;
        // The snapshot stays valid while generation adds more cache entries.
        // Never keep a live dictionary enumerator across frames.
        for (int i = 0; i < count; i++)
        {
            var key = gradingSnapshot[i];
            bool detailed=Mathf.Abs(key.x-cx)<=radius&&key.y>=cz-radius&&key.y<=cz+forward;
            // The retained backdrop's road-graded strip must retain its SAME
            // canonical grid heights until that backdrop retires. Re-evaluating
            // them after a floating-origin shift introduced millimetre LOD gaps.
            bool backdrop=Mathf.Abs(key.x*GroundGrid)<192&&key.y>=backdropMin&&key.y<=backdropMax;
            if (!detailed&&!backdrop)
            {
                gradingHeights.Remove(key); gradingVertices.Remove(key);
            }
            if ((i & 255) == 255) yield return null;
        }
    }
}
