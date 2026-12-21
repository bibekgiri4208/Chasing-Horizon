using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Editor-only finishing of existing kit meshes. Does not regenerate a body kit.
public static class FenderFinishAuthoring
{
    private const string FinishLabel = "CH.FenderMountFinish.v1";
    internal const string MaterialFolder = "Assets/Effects/Car Body Details";
    private const float CollarWidth = .055f;
    internal static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo",
        "Skyline", "Syclone", "Peugeot", "Wrangler", "Porsche 911", "Dodge Viper" };
    private static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 1000000);
    private static Vector3 Unit(Vector3 p) => p / Mathf.Max(p.magnitude, 1e-20f);

    internal sealed class Part
    {
        internal string car, path;
        internal int option, sign;
        internal Mesh mesh;
        internal Vector3 wheel;
        internal MeshFilter filter;
        internal Vector3[] body;
        internal int[] bodyTriangles;
        internal Dictionary<Vector2Int, List<int>> bodyCells;
    }

    internal sealed class Face
    {
        internal int a, b, c, sub, island;
        internal Vector3 normal;
    }

    internal sealed class Shape
    {
        internal Vector3[] points;
        internal int[] ids;
        internal List<Vector3> unique = new List<Vector3>();
        internal List<Face> faces = new List<Face>(), skin;
        internal Dictionary<int, Bounds> bounds = new Dictionary<int, Bounds>();
        internal Dictionary<int, List<Face>> islands;
        internal List<int> mount;
        internal HashSet<int> gaskets = new HashSet<int>();
        internal int shell;
        internal string diagnostic;

        internal Shape(Part part)
        {
            var mesh = part.mesh;
            points = mesh.vertices;
            var welded = new Dictionary<Vector3Int, int>();
            ids = new int[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                var key = Key(points[i]);
                if (!welded.TryGetValue(key, out int id))
                { welded[key] = id = unique.Count; unique.Add(points[i]); }
                ids[i] = id;
            }
            var parents = Enumerable.Range(0, unique.Count).ToArray();
            int Root(int i) { while (parents[i] != i) { parents[i] = parents[parents[i]]; i = parents[i]; } return i; }
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var t = mesh.GetTriangles(sub);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var face = new Face { a = t[i], b = t[i + 1], c = t[i + 2], sub = sub };
                    var cross = Vector3.Cross(points[face.b] - points[face.a], points[face.c] - points[face.a]);
                    face.normal = cross / Mathf.Max(cross.magnitude, 1e-20f);
                    faces.Add(face);
                    parents[Root(ids[face.b])] = Root(ids[face.a]);
                    parents[Root(ids[face.c])] = Root(ids[face.a]);
                }
            }
            foreach (var face in faces) face.island = Root(ids[face.a]);
            islands = faces.GroupBy(f => f.island).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var pair in islands)
            {
                var p = pair.Value.SelectMany(f => new[] { f.a, f.b, f.c }).Select(i => points[i]).ToArray();
                var b = new Bounds(p[0], Vector3.zero);
                foreach (var v in p) b.Encapsulate(v);
                bounds[pair.Key] = b;
            }
            shell = islands.OrderByDescending(p => p.Value.Count).First().Key;
            // Wrangler front aprons deliberately bridge inward beneath the
            // hood. They are not side-facing flare skin and must stay put.
            skin = islands[shell].Where(f => f.normal.x * part.sign > .03f &&
                !(part.car == "Wrangler" && part.filter.name.Contains("Front") &&
                    new[] { f.a,f.b,f.c }.Max(i => points[i].x * part.sign) < .51f)).ToList();
            var edges = new Dictionary<ulong, (int a, int b, int count)>();
            foreach (var face in skin)
            { Add(ids[face.a], ids[face.b]); Add(ids[face.b], ids[face.c]); Add(ids[face.c], ids[face.a]); }
            void Add(int a, int b)
            {
                ulong key = ((ulong)(uint)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
                if (edges.TryGetValue(key, out var edge)) edges[key] = (edge.a, edge.b, edge.count + 1);
                else edges[key] = (a, b, 1);
            }
            var links = new Dictionary<int, List<int>>();
            foreach (var edge in edges.Values.Where(e => e.count == 1))
            { Link(edge.a, edge.b); Link(edge.b, edge.a); }
            void Link(int a, int b) { if (!links.ContainsKey(a)) links[a] = new List<int>(); links[a].Add(b); }
            var loops = new List<List<int>>();
            var seen = new HashSet<int>();
            foreach (int start in links.Keys)
            {
                if (seen.Contains(start) || links[start].Count != 2) continue;
                int at = start, previous = -1;
                var loop = new List<int>();
                while (!seen.Contains(at) && links[at].Count == 2)
                {
                    seen.Add(at); loop.Add(at);
                    int next = links[at][0] == previous ? links[at][1] : links[at][0];
                    previous = at; at = next;
                }
                if (at == start && loop.Count > 10) loops.Add(loop);
            }
            float Angle(int i)
            {
                var p = unique[i] - part.wheel;
                float a = Mathf.Atan2(p.y, p.z);
                return a < -Mathf.PI / 3 ? a + Mathf.PI * 2 : a;
            }
            float Radius(int i) { var p = unique[i] - part.wheel; return new Vector2(p.y, p.z).magnitude; }
            if (loops.Count > 0)
            {
                var loop = loops.OrderByDescending(l => l.Count).First();
                int first = loop.OrderBy(Angle).ThenByDescending(Radius).First();
                int last = loop.OrderByDescending(Angle).ThenByDescending(Radius).First();
                int a0 = loop.IndexOf(first), a1 = loop.IndexOf(last);
                var forward = new List<int>(); var backward = new List<int>();
                for (int i = a0; ; i = (i + 1) % loop.Count) { forward.Add(loop[i]); if (i == a1) break; }
                for (int i = a0; ; i = (i + loop.Count - 1) % loop.Count) { backward.Add(loop[i]); if (i == a1) break; }
                mount = forward.Average(Radius) > backward.Average(Radius) ? forward : backward;
            }
            // Existing gasket strips are an exact record of the mounting row.
            // Prefer those to the shell perimeter, which also includes end caps.
            var skinIds = new HashSet<int>(skin.SelectMany(f => new[] { ids[f.a], ids[f.b], ids[f.c] }));
            var skinLookup = skinIds.ToDictionary(i => Key(unique[i]), i => i);
            var exactMount = new HashSet<int>();
            foreach (var pair in islands.Where(p => p.Key != shell && bounds[p.Key].size.y > .2f &&
                bounds[p.Key].size.z > .3f && p.Value.All(f => f.sub == 1)))
            {
                var matched = new HashSet<int>();
                foreach (int v in pair.Value.SelectMany(f => new[] { f.a, f.b, f.c }).Distinct())
                    foreach (float offset in new[] { .001f, .002f })
                        if (skinLookup.TryGetValue(Key(points[v] - Vector3.right * part.sign * offset), out int id)) matched.Add(id);
                if (matched.Count < 15) continue;
                gaskets.Add(pair.Key); exactMount.UnionWith(matched);
            }
            if (exactMount.Count >= 15)
            {
                var guide = exactMount.OrderBy(Angle).Select(i => unique[i]).ToArray();
                mount = links.Keys.Where(i => Distance3D(unique[i], guide) < .000003f).OrderBy(Angle).ToList();
            }
            else if (mount != null)
                mount = mount.GroupBy(i => Mathf.RoundToInt(Angle(i) * 10000))
                    .Select(g => g.OrderByDescending(Radius).First()).OrderBy(Angle).ToList();
            diagnostic = $"islands={islands.Count}, shell={islands[shell].Count}, skin={skin.Count}, " +
                $"boundary={links.Count}, junctions={links.Count(p => p.Value.Count != 2)}, loops={loops.Count}, mount={mount?.Count ?? 0}, " +
                $"heads={Heads().Count}";
        }

        internal List<int> Heads() => islands.Where(pair => pair.Key != shell && pair.Value.Any(f => f.sub == 2) &&
            bounds[pair.Key].size.magnitude < .04f).Select(pair => pair.Key).ToList();
    }

    internal static void Visit(Action<GameObject, Part> action)
    {
        for (int i = 0; i < Cars.Length; i++)
        {
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + Cars[i] + ".prefab"));
            try
            {
                var pivot = car.transform.Find("Car body");
                var body = (pivot.Find("Body") ?? pivot).GetComponent<MeshFilter>();
                for (int option = 1; option < GarageBodyKit.CountFor((GarageCar)i); option++)
                {
                    if (!GarageBodyKit.Apply(car.transform, (GarageCar)i, option)) throw new InvalidOperationException("Kit does not fit: " + Cars[i]);
                    foreach (var filter in car.GetComponentsInChildren<MeshFilter>().Where(f => f.name.Contains("Fender")))
                    {
                        var wheel = car.transform.Find((filter.name.Contains("Front") ? "F" : "R") + (filter.name.Contains("Left") ? "L" : "R"));
                        action(car, new Part { car = Cars[i], option = option, filter = filter, mesh = filter.sharedMesh,
                            path = AssetDatabase.GetAssetPath(filter.sharedMesh), sign = filter.name.Contains("Left") ? -1 : 1,
                            wheel = filter.transform.InverseTransformPoint(wheel.position),
                            body = body.sharedMesh.vertices.Select((filter.transform.worldToLocalMatrix * body.transform.localToWorldMatrix).MultiplyPoint3x4).ToArray(),
                            bodyTriangles = body.sharedMesh.triangles });
                    }
                }
            }
            finally { Object.DestroyImmediate(car); }
        }
    }

    public static void Analyze()
    {
        try
        {
            var report = new StringBuilder();
            Visit((car, part) => report.AppendLine(part.path + ": " + new Shape(part).diagnostic));
            File.WriteAllText("Library/FenderFinishAnalysis.txt", report.ToString());
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    private static float DistanceToMount(Vector3 p, Vector3[] mount)
    {
        float best = float.MaxValue;
        var point = new Vector2(p.y, p.z);
        for (int i = 0; i < mount.Length - 1; i++)
        {
            var a = new Vector2(mount[i].y, mount[i].z);
            var d = new Vector2(mount[i + 1].y, mount[i + 1].z) - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, d) / Mathf.Max(d.sqrMagnitude, 1e-15f));
            best = Mathf.Min(best, Vector2.Distance(point, a + d * t));
        }
        return best;
    }

    private static float Distance3D(Vector3 p, Vector3[] path)
    {
        float best = float.MaxValue;
        for (int i = 0; i < path.Length - 1; i++)
        {
            var d = path[i+1]-path[i];
            float t = Mathf.Clamp01(Vector3.Dot(p-path[i],d)/Mathf.Max(d.sqrMagnitude,1e-20f));
            best = Mathf.Min(best,Vector3.Distance(p,path[i]+d*t));
        }
        return best;
    }

    private static int Nearest(Vector3 p, Vector3[] mount)
    {
        int nearest = 0; float distance = float.MaxValue;
        for (int i = 0; i < mount.Length; i++)
        {
            float d = new Vector2(p.y - mount[i].y, p.z - mount[i].z).sqrMagnitude;
            if (d < distance) { distance = d; nearest = i; }
        }
        return nearest;
    }

    private static bool IntersectYZ(Vector3 point, Vector3 a, Vector3 b, Vector3 c, out Vector3 hit, out Vector3 bary)
    {
        var ab = b - a; var ac = c - a; var ap = point - a;
        float det = ab.y * ac.z - ab.z * ac.y;
        if (Mathf.Abs(det) < 1e-12f) { hit = bary = default; return false; }
        float u = (ap.y * ac.z - ap.z * ac.y) / det;
        float v = (ab.y * ap.z - ab.z * ap.y) / det;
        bary = new Vector3(1 - u - v, u, v);
        hit = a + ab * u + ac * v;
        return u >= -.00001f && v >= -.00001f && u + v <= 1.00001f;
    }

    private static float BodySide(Part part, Vector3 point, float maximum = float.PositiveInfinity)
    {
        if (part.bodyCells == null)
        {
            part.bodyCells = new Dictionary<Vector2Int, List<int>>();
            for (int i = 0; i < part.bodyTriangles.Length; i += 3)
            {
                var a = part.body[part.bodyTriangles[i]]; var b = part.body[part.bodyTriangles[i + 1]]; var c = part.body[part.bodyTriangles[i + 2]];
                int y0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) * 16);
                int y1 = Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) * 16);
                int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) * 16);
                int z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) * 16);
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                    {
                        var key = new Vector2Int(y, z);
                        if (!part.bodyCells.TryGetValue(key, out var list)) part.bodyCells[key] = list = new List<int>();
                        list.Add(i);
                    }
            }
        }
        float best = float.NegativeInfinity;
        var cell = new Vector2Int(Mathf.FloorToInt(point.y * 16), Mathf.FloorToInt(point.z * 16));
        if (!part.bodyCells.TryGetValue(cell, out var candidates)) return best;
        foreach (int i in candidates)
        {
            var t = part.bodyTriangles;
            if (IntersectYZ(point, part.body[t[i]], part.body[t[i + 1]], part.body[t[i + 2]], out var hit, out _) &&
                hit.x * part.sign <= maximum)
                best = Mathf.Max(best, hit.x * part.sign);
        }
        return best;
    }

    private static Material DetailMaterial(string name, Color color, bool vertexTint)
    {
        Directory.CreateDirectory(MaterialFolder);
        AssetDatabase.Refresh();
        string path = MaterialFolder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Chasing Horizon/Matte Facets Ink")) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_CarToon", 1);
            material.SetFloat("_VertexTint", vertexTint ? 1 : 0);
            material.SetFloat("_OutlineWidth", 0);
            material.SetFloat("_BodyShadingStrength", .25f);
            material.SetFloat("_BodyDetailMask", 0);
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }

    private static List<Vector3> CoveredBody(Part part, Vector3 a, Vector3 b, Vector3 c)
    {
        BodySide(part, a); // Build the spatial lookup once.
        var candidates = new HashSet<int>();
        int y0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) * 16);
        int y1 = Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) * 16);
        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) * 16);
        int z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) * 16);
        for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
                if (part.bodyCells.TryGetValue(new Vector2Int(y,z), out var list)) candidates.UnionWith(list);
        float direction = Mathf.Sign((b.y-a.y)*(c.z-a.z)-(b.z-a.z)*(c.y-a.y));
        var edges = new[] { a,b,c };
        var result = new List<Vector3>();
        foreach (int triangle in candidates)
        {
            var t = part.bodyTriangles;
            var polygon = new List<Vector3> { part.body[t[triangle]], part.body[t[triangle+1]], part.body[t[triangle+2]] };
            for (int edge = 0; edge < 3 && polygon.Count > 0; edge++)
            {
                var origin = edges[edge]; var vector = edges[(edge+1)%3]-origin;
                float Distance(Vector3 p) => direction*(vector.y*(p.z-origin.z)-vector.z*(p.y-origin.y));
                var clipped = new List<Vector3>();
                for (int i = 0; i < polygon.Count; i++)
                {
                    var p = polygon[i]; var q = polygon[(i+1)%polygon.Count];
                    float dp = Distance(p), dq = Distance(q);
                    if (dp >= 0) clipped.Add(p);
                    if ((dp >= 0) != (dq >= 0)) clipped.Add(Vector3.LerpUnclamped(p,q,dp/(dp-dq)));
                }
                polygon = clipped;
            }
            result.AddRange(polygon);
        }
        return result;
    }

    internal static float MaximumBodyOverlap(Part part)
    {
        var shape = new Shape(part);
        float overlap = 0, width = shape.points.Max(p => p.x * part.sign) + .004f;
        foreach (var face in shape.skin)
            foreach (var point in CoveredBody(part, shape.points[face.a], shape.points[face.b], shape.points[face.c]))
                if (point.x*part.sign <= width &&
                    IntersectYZ(point, shape.points[face.a], shape.points[face.b], shape.points[face.c], out var surface, out _))
                    overlap = Mathf.Max(overlap, (point.x-surface.x)*part.sign);
        return overlap;
    }

    internal static Mesh Finish(Part part, out int bolts, out float maximumMove)
    {
        var original = part.mesh;
        var refined = RefineMountingSkin(part);
        part.mesh = refined;
        try { return FinishRefined(part, out bolts, out maximumMove); }
        finally { part.mesh = original; Object.DestroyImmediate(refined); }
    }

    private static Mesh FinishRefined(Part part, out int bolts, out float maximumMove)
    {
        var shape = new Shape(part);
        if (shape.mount == null || shape.mount.Count < 15) throw new InvalidOperationException(part.path + ": missing mounting curve.");
        var mount = shape.mount.Select(i => shape.unique[i]).ToArray();
        var fair = (Vector3[])mount.Clone();
        float maximumWidth = shape.islands[shape.shell].SelectMany(f => new[] { f.a, f.b, f.c })
            .Max(i => shape.points[i].x * part.sign) + .004f;
        var floors = mount.Select(p => BodySide(part, p, maximumWidth) + .0035f).ToArray();
        // Fair only the transverse stand-off, never the opening radius, ground
        // clearance, squared Wrangler profile, or the deep inner return.
        for (int iteration = 0; iteration < 3; iteration++)
        {
            var previous = (Vector3[])fair.Clone();
            for (int i = 1; i < fair.Length - 1; i++)
            {
                float sum = 0, weight = 0;
                for (int k = -2; k <= 2; k++)
                {
                    int index = Mathf.Clamp(i + k, 0, fair.Length - 1);
                    float w = k == 0 ? 6 : Mathf.Abs(k) == 1 ? 4 : 1;
                    sum += previous[index].x * w; weight += w;
                }
                float x = Mathf.Max(sum / weight * part.sign, floors[i]);
                fair[i].x = part.sign * Mathf.Clamp(x, mount[i].x * part.sign - .002f, mount[i].x * part.sign + .008f);
            }
        }
        maximumMove = 0;
        var positions = (Vector3[])shape.points.Clone();
        for (int i = 0; i < positions.Length; i++)
        {
            float distance = DistanceToMount(positions[i], mount);
            if (distance >= CollarWidth) continue;
            int station = Nearest(positions[i], mount);
            float weight = 1 - Mathf.SmoothStep(0, 1, distance / CollarWidth);
            float change = (fair[station].x - mount[station].x) * weight;
            positions[i].x += change;
            maximumMove = Mathf.Max(maximumMove, Mathf.Abs(change));
        }
        var apron = part.car == "Wrangler" && part.filter.name.Contains("Front")
            ? shape.islands[shape.shell].Where(f => f.normal.x * part.sign > .03f &&
                new[] { f.a,f.b,f.c }.Max(i => shape.points[i].x * part.sign) < .51f).ToArray()
            : Array.Empty<Face>();
        if (apron.Length > 0)
        {
            var anchors = apron.SelectMany(f => new[] { f.a,f.b,f.c }).Distinct()
                .Where(i => Mathf.Abs(shape.points[i].x * part.sign - .405f) < .00001f).GroupBy(i => Key(shape.points[i]))
                .Select(g => g.First()).OrderBy(i => shape.points[i].z).ToArray();
            var target = anchors.Select(i => shape.points[i].y).ToArray();
            for (int pass = 0; pass < 3; pass++)
            {
                var previous = (float[])target.Clone();
                for (int i = 1; i < anchors.Length - 1; i++)
                {
                    float y = (previous[Mathf.Max(0,i-2)] + previous[i-1]*4 + previous[i]*6 +
                        previous[i+1]*4 + previous[Mathf.Min(anchors.Length-1,i+2)]) / 16;
                    target[i] = Mathf.Clamp(y, shape.points[anchors[i]].y - .012f, shape.points[anchors[i]].y);
                }
            }
            var anchorY = anchors.Select((index,i) => (key:Key(shape.points[index]),y:target[i])).ToDictionary(p => p.key,p => p.y);
            for (int i = 0; i < positions.Length; i++)
                if (anchorY.TryGetValue(Key(shape.points[i]), out float y)) positions[i].y = y;
        }
        // Some older flares fit only their outer row; a chassis belt-line
        // therefore cuts through the panel between rows. Fit complete skin
        // triangles (including their interiors), not just mounting vertices.
        var shellX = shape.skin.SelectMany(f => new[] { f.a, f.b, f.c }).Distinct()
            .GroupBy(i => shape.ids[i]).ToDictionary(g => g.Key, g => positions[g.First()].x * part.sign);
        var baseX = new Dictionary<int,float>(shellX);
        foreach (var face in shape.skin)
        {
            float clearance = 0, peak = float.NegativeInfinity;
            foreach (var point in CoveredBody(part, positions[face.a], positions[face.b], positions[face.c]))
            {
                float bodyX = point.x * part.sign;
                if (bodyX > maximumWidth || !IntersectYZ(point, positions[face.a], positions[face.b], positions[face.c], out _, out var bary)) continue;
                float current = shellX[shape.ids[face.a]] * bary.x + shellX[shape.ids[face.b]] * bary.y + shellX[shape.ids[face.c]] * bary.z;
                clearance = Mathf.Max(clearance, bodyX + .0035f - current);
                peak = Mathf.Max(peak, bodyX + .0035f);
            }
            if (clearance <= .000001f) continue;
            var corners = new[] { face.a, face.b, face.c };
            bool limited = corners.Any(i => shellX[shape.ids[i]] + clearance > maximumWidth + .0035f);
            foreach (int index in corners)
                shellX[shape.ids[index]] = limited ? Mathf.Max(shellX[shape.ids[index]], peak) : shellX[shape.ids[index]] + clearance;
        }
        var requiredX = new Dictionary<int,float>(shellX);
        var neighbours = shellX.Keys.ToDictionary(i=>i,i=>new HashSet<int>());
        foreach (var face in shape.skin)
        {
            int[] ids = { shape.ids[face.a],shape.ids[face.b],shape.ids[face.c] };
            foreach (int a in ids) foreach (int b in ids) if(a!=b) neighbours[a].Add(b);
        }
        for(int pass=0;pass<8;pass++)
        {
            var previous = new Dictionary<int,float>(shellX);
            foreach(int id in shellX.Keys.ToArray())
            {
                float average = neighbours[id].Count>0 ? neighbours[id].Average(i=>previous[i]-baseX[i]) : 0;
                shellX[id] = Mathf.Max(previous[id],Mathf.Min(baseX[id]+average,requiredX[id]+.0035f));
            }
        }
        for (int i = 0; i < positions.Length; i++)
            if (shellX.TryGetValue(shape.ids[i], out float x))
            {
                positions[i].x = x * part.sign;
                maximumMove = Mathf.Max(maximumMove, Mathf.Abs(positions[i].x - shape.points[i].x));
            }
        var normals = part.mesh.normals;
        var sums = new Dictionary<Vector3Int, Vector3>();
        foreach (var face in shape.skin)
        {
            // Retain the designed smooth flare form in the shading normals;
            // the fitted clearance envelope must not reveal tiny body facets.
            var cross = Vector3.Cross(shape.points[face.b] - shape.points[face.a], shape.points[face.c] - shape.points[face.a]);
            foreach (int index in new[] { face.a, face.b, face.c })
            {
                var key = Key(positions[index]); sums.TryGetValue(key, out var n); sums[key] = n + cross;
            }
        }
        foreach (int index in shape.skin.SelectMany(f => new[] { f.a, f.b, f.c }).Distinct())
        {
            float distance = DistanceToMount(positions[index], mount);
            float adjustment = Mathf.Abs(positions[index].x - shape.points[index].x);
            if (distance < CollarWidth || adjustment > .0005f)
                normals[index] = Vector3.Slerp(normals[index], Unit(sums[Key(positions[index])]),
                    Mathf.Max(1 - Mathf.SmoothStep(0, 1, distance / CollarWidth), Mathf.Clamp01(adjustment / .012f))).normalized;
        }
        if (apron.Length > 0)
        {
            var apronNormals = new Dictionary<Vector3Int, Vector3>();
            foreach (var face in apron)
            {
                var n = Vector3.Cross(positions[face.b]-positions[face.a],positions[face.c]-positions[face.a]);
                foreach (int i in new[] { face.a,face.b,face.c })
                { var key = Key(positions[i]); apronNormals.TryGetValue(key,out var sum); apronNormals[key] = sum+n; }
            }
            foreach (int i in apron.SelectMany(f => new[] { f.a,f.b,f.c }).Distinct())
                normals[i] = Unit(apronNormals[Key(positions[i])]);
        }
        var removed = new HashSet<int>(shape.gaskets);
        var heads = shape.Heads();
        foreach (int head in heads)
        {
            removed.Add(head);
            foreach (var pair in shape.bounds)
                if (pair.Key != shape.shell && pair.Key != head && pair.Value.size.magnitude < .04f &&
                    Vector3.Distance(pair.Value.center, shape.bounds[head].center) < .008f)
                    removed.Add(pair.Key);
        }
        var writer = new Geometry(part.mesh.subMeshCount + 1);
        var uv = part.mesh.uv;
        var colors = part.mesh.colors;
        var skinFaces = new HashSet<Face>(shape.skin);
        foreach (var face in shape.faces.Where(f => !removed.Contains(f.island)))
        {
            var triangle = new int[3]; int corner = 0;
            var cross = Vector3.Cross(positions[face.b] - positions[face.a], positions[face.c] - positions[face.a]);
            var geometric = cross / Mathf.Max(cross.magnitude, 1e-20f);
            bool adjusted = new[] { face.a, face.b, face.c }.Any(i => Mathf.Abs(positions[i].x - shape.points[i].x) > .00001f);
            bool flat = !skinFaces.Contains(face) && ((adjusted && !apron.Contains(face)) ||
                Vector3.Dot(geometric, normals[face.a] + normals[face.b] + normals[face.c]) <= .01f);
            // The return under the mounting lip is a contact/shadow surface,
            // not another brightly lit sliver of paint between every segment.
            bool mountingReturn = face.island == shape.shell && !skinFaces.Contains(face) && !apron.Contains(face) &&
                new[] { face.a,face.b,face.c }.All(i => DistanceToMount(positions[i], mount) < .007f);
            foreach (int old in new[] { face.a, face.b, face.c })
            {
                // One continuous paint sample across the mounting collar,
                // instead of restarting the palette on every little quad.
                Vector2 coord = uv.Length == positions.Length ? uv[old] : Vector2.zero;
                if (face.island == shape.shell && face.sub == 0)
                    coord = new Vector2(.315f + (positions[old].z - part.wheel.z) * .025f,
                        .685f + (positions[old].y - part.wheel.y) * .025f);
                var shading = flat ? geometric : normals[old];
                if (skinFaces.Contains(face))
                    shading = Unit(shading + geometric * Mathf.Max(0,.05f - Vector3.Dot(shading,geometric)));
                triangle[corner++] = writer.Vertex(positions[old], shading, coord,
                    colors.Length == positions.Length ? colors[old] : Color.white);
            }
            writer.indices[mountingReturn ? part.mesh.subMeshCount : face.sub].AddRange(triangle);
        }
        // The existing closed mounting return supplies the contact contour.
        // Do not overlay a second ribbon: it doubles the edge and can cut
        // across the flush hardware on steep parts of the flare.
        int contact = part.mesh.subMeshCount;
        var mountingSurfaces = shape.islands[shape.shell].Where(f => f.normal.x * part.sign > .0001f).ToArray();
        foreach (int head in heads)
        {
            var point = shape.bounds[head].center;
            Vector3 surface = default, normal = Vector3.right * part.sign;
            float best = float.NegativeInfinity;
            foreach (var face in mountingSurfaces)
                if (IntersectYZ(point, positions[face.a], positions[face.b], positions[face.c], out var hit, out _) &&
                    hit.x * part.sign > best)
                {
                    best = hit.x * part.sign; surface = hit;
                    normal = Unit(normals[face.a] + normals[face.b] + normals[face.c]);
                }
            if (!float.IsFinite(best)) throw new InvalidOperationException(part.path + ": fastener has no mounting surface.");
            // A small stand-off keeps the washer clear across a local bend.
            writer.Fastener(surface + normal * .0035f, normal, contact);
        }
        bolts = heads.Count;
        return writer.Mesh(part.mesh.name);
    }

    private struct Sample
    {
        internal Vector3 p,n;
        internal Vector2 uv;
        internal Color color;
        internal static Sample Mid(Sample a,Sample b) => new Sample { p=(a.p+b.p)*.5f,
            n=Unit(a.n+b.n), uv=(a.uv+b.uv)*.5f, color=(a.color+b.color)*.5f };
    }

    private static Mesh RefineMountingSkin(Part part)
    {
        var shape = new Shape(part);
        var mesh = part.mesh;
        var normals = mesh.normals; var coords = mesh.uv; var colors = mesh.colors;
        var writer = new Geometry(mesh.subMeshCount);
        int levels = shape.islands[shape.shell].Count < 700 ? 2 : 1;
        Sample At(int i) => new Sample { p=shape.points[i], n=normals[i], uv=coords[i],
            color=colors.Length==shape.points.Length?colors[i]:Color.white };
        foreach (var face in shape.faces)
            Split(At(face.a),At(face.b),At(face.c),face.sub,face.island==shape.shell?levels:0);
        void Split(Sample a,Sample b,Sample c,int sub,int remaining)
        {
            if (remaining > 0)
            {
                var ab=Sample.Mid(a,b);var bc=Sample.Mid(b,c);var ca=Sample.Mid(c,a);
                Split(a,ab,ca,sub,remaining-1);Split(ab,b,bc,sub,remaining-1);
                Split(ca,bc,c,sub,remaining-1);Split(ab,bc,ca,sub,remaining-1);
                return;
            }
            writer.indices[sub].Add(writer.Vertex(a.p,a.n,a.uv,a.color));
            writer.indices[sub].Add(writer.Vertex(b.p,b.n,b.uv,b.color));
            writer.indices[sub].Add(writer.Vertex(c.p,c.n,c.uv,c.color));
        }
        return writer.Mesh(mesh.name, false);
    }

    [MenuItem("Tools/Chasing Horizon/Bodywork/Clean Fender Mounts and Fasteners")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Finish fenders in Edit Mode.");
        var metal = DetailMaterial("Bevelled Steel Fasteners", new Color(.78f,.82f,.88f,1), false);
        var contact = DetailMaterial("Fitted Fender Contact Shade", new Color(.026f,.034f,.042f,1), false);
        var meshes = new Dictionary<string, bool>();
        var report = new StringBuilder();
        Visit((car, part) =>
        {
            if (meshes.ContainsKey(part.path)) return;
            if (AssetDatabase.GetLabels(part.mesh).Contains(FinishLabel) && part.mesh.subMeshCount == 6)
            {
                meshes[part.path] = new Shape(part).Heads().Count > 0;
                report.AppendLine(part.path + ": already finished; unchanged.");
                return;
            }
            var finished = Finish(part, out int bolts, out float move);
            Validate(finished);
            Write(finished, part.mesh);
            Object.DestroyImmediate(finished);
            AssetDatabase.SetLabels(part.mesh, AssetDatabase.GetLabels(part.mesh).Concat(new[] { FinishLabel }).Distinct().ToArray());
            meshes[part.path] = bolts > 0;
            report.AppendLine(part.path + $": fair mounting collar, continuous paint UVs, fitted contact seam; {bolts} bevelled socket heads; max move {move * 1000:F2} mm.");
        });
        AssetDatabase.SaveAssets();
        var prefabs = new List<string>();
        // Edit just the material references, rather than reserializing complete
        // car/inspection prefabs and changing unrelated physics/effect fields.
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/3D Models/Cars" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            string yaml = File.ReadAllText(path), original = yaml;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                string meshPath = AssetDatabase.GetAssetPath(filter.sharedMesh);
                if (!meshes.TryGetValue(meshPath, out bool hasBolts) || !filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer, out _, out long local)) continue;
                string pattern = @"(?ms)(^--- !u!23 &" + local + @"\r?\nMeshRenderer:\r?\n(?:(?!^--- !u!).)*?^  m_Materials:\r?\n)(?:^  - [^\r\n]*\r?\n)+";
                var old = renderer.sharedMaterials;
                var materials = new Material[filter.sharedMesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = i < old.Length ? old[i] : old.LastOrDefault();
                if (hasBolts) materials[2] = metal;
                materials[materials.Length - 1] = contact;
                string newline = yaml.Contains("\r\n") ? "\r\n" : "\n";
                string references = string.Concat(materials.Select(m => m
                    ? "  - {fileID: 2100000, guid: " + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m)) + ", type: 2}" + newline
                    : "  - {fileID: 0}" + newline));
                yaml = Regex.Replace(yaml, pattern, m => m.Groups[1].Value + references);
            }
            if (yaml == original) continue;
            File.WriteAllText(path, yaml);
            prefabs.Add(path);
        }
        foreach (string path in prefabs) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        File.WriteAllLines("Library/FenderFinishMeshes.txt", meshes.Keys);
        if (prefabs.Count > 0 || !File.Exists("Library/FenderFinishPrefabs.txt"))
            File.WriteAllLines("Library/FenderFinishPrefabs.txt", prefabs);
        File.WriteAllText("Library/FenderFinishResult.txt", report.ToString());
        Debug.Log("Finished " + meshes.Count + " existing fenders; " + prefabs.Count + " targeted material bindings. Factory geometry/physics untouched.");
    }

    private static void Write(Mesh source, Mesh destination)
    {
        destination.Clear();
        destination.name = source.name; destination.indexFormat = source.indexFormat;
        destination.vertices = source.vertices; destination.normals = source.normals;
        destination.uv = source.uv; destination.uv2 = source.uv2; destination.colors = source.colors;
        destination.subMeshCount = source.subMeshCount;
        for (int i = 0; i < source.subMeshCount; i++) destination.SetTriangles(source.GetTriangles(i), i, false);
        destination.RecalculateBounds(); destination.RecalculateTangents();
        EditorUtility.SetDirty(destination);
    }

    internal static void Validate(Mesh mesh)
    {
        var points = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
        if (points.Length == 0 || normals.Length != points.Length || uv.Length != points.Length || mesh.uv2.Length != points.Length)
            throw new InvalidOperationException(mesh.name + ": incomplete vertex data.");
        for (int i = 0; i < points.Length; i++)
            if (!float.IsFinite(points[i].x + points[i].y + points[i].z + uv[i].x + uv[i].y) || Mathf.Abs(normals[i].sqrMagnitude - 1) > .02f)
                throw new InvalidOperationException(mesh.name + ": invalid vertex/normal.");
        var triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            var cross = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
            if (cross.sqrMagnitude < 1e-20f || Vector3.Dot(cross.normalized, normals[a] + normals[b] + normals[c]) < -.01f)
                throw new InvalidOperationException(mesh.name + ": invalid or reversed face " + i / 3 +
                    ", area2=" + cross.magnitude + ", facing=" + Vector3.Dot(cross.normalized, normals[a] + normals[b] + normals[c]));
        }
    }

    private sealed class Geometry
    {
        private readonly List<Vector3> p = new List<Vector3>(), n = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<Color> color = new List<Color>();
        private readonly Dictionary<(Vector3,Vector3,Vector2,Color),int> vertices =
            new Dictionary<(Vector3,Vector3,Vector2,Color),int>();
        internal readonly List<int>[] indices;
        internal Geometry(int slots) => indices = Enumerable.Range(0, slots).Select(_ => new List<int>()).ToArray();
        internal int Vertex(Vector3 point, Vector3 normal, Vector2 coord, Color tint)
        {
            var key = (point,normal,coord,tint);
            if (vertices.TryGetValue(key,out int existing)) return existing;
            int i = p.Count; p.Add(point); n.Add(normal); uv.Add(coord); color.Add(tint);
            vertices[key] = i; return i;
        }
        private void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int material)
        {
            var normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-20f) return;
            if (Vector3.Dot(normal, outward) < 0) { var swap = b; b = c; c = swap; normal = -normal; }
            normal /= normal.magnitude;
            indices[material].Add(Vertex(a, normal, Vector2.zero, Color.white));
            indices[material].Add(Vertex(b, normal, Vector2.right, Color.white));
            indices[material].Add(Vertex(c, normal, Vector2.up, Color.white));
        }
        internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int material)
        { Triangle(a, b, c, normal, material); Triangle(a, c, d, normal, material); }
        internal void Fastener(Vector3 origin, Vector3 axis, int dark)
        {
            var u = Vector3.Cross(axis, Vector3.up).normalized;
            if (u.sqrMagnitude < .5f) u = Vector3.Cross(axis, Vector3.forward).normalized;
            var v = Vector3.Cross(axis, u);
            Vector3 At(float angle, float radius, float height) => origin + axis * height +
                (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8, b = (i + 1) * Mathf.PI / 8;
                Quad(At(a,.0085f,0), At(b,.0085f,0), At(b,.0085f,.0013f), At(a,.0085f,.0013f),
                    At((a+b)*.5f,1,0)-origin, dark);
                Triangle(origin, At(b,.0085f,0), At(a,.0085f,0), -axis, dark);
                Triangle(origin+axis*.0013f, At(a,.0085f,.0013f), At(b,.0085f,.0013f), axis, dark);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3, b = (i + 1) * Mathf.PI / 3;
                var side = At((a+b)*.5f,1,0)-origin;
                Quad(At(a,.0065f,.0013f), At(b,.0065f,.0013f), At(b,.0065f,.0047f), At(a,.0065f,.0047f), side, 2);
                Quad(At(a,.0065f,.0047f), At(b,.0065f,.0047f), At(b,.0055f,.0058f), At(a,.0055f,.0058f), side+axis, 2);
                Quad(At(a,.0055f,.0058f), At(b,.0055f,.0058f), At(b,.0022f,.0058f), At(a,.0022f,.0058f), axis, 2);
                Quad(At(a,.0022f,.0058f), At(b,.0022f,.0058f), At(b,.0022f,.0045f), At(a,.0022f,.0045f), -side, dark);
                Triangle(origin+axis*.0045f, At(a,.0022f,.0045f), At(b,.0022f,.0045f), axis, dark);
                Triangle(origin+axis*.0013f, At(b,.0065f,.0013f), At(a,.0065f,.0013f), -axis, 2);
            }
        }
        internal Mesh Mesh(string name, bool secondaryUVs = true)
        {
            var mesh = new Mesh { name = name, indexFormat = p.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(p); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(color);
            mesh.subMeshCount = indices.Length;
            for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i, false);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            if (secondaryUVs) Unwrapping.GenerateSecondaryUVSet(mesh);
            return mesh;
        }
    }
}
