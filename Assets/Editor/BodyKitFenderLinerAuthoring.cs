using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Editor-only migration of existing inner shells. Exterior panels, hardware,
// materials, prefab GUIDs, wheel stance and all non-fender art are preserved.
public static class BodyKitFenderLinerAuthoring
{
    public const float MountThickness = .018f, ReturnDepth = .180f;
    private const string Records = "Library/BodyKitFenderLiners";
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };

    private sealed class Kit
    {
        public string name, folder, inspection, prefix;
        public GarageCar car;
        public int option;
    }

    [Serializable]
    private sealed class Baseline
    {
        public string guid, path;
        public Vector3[] positions, normals;
        public Vector2[] uv, uv2;
        public int[] triangles, moved, changedNormals;
    }

    private static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 1000000);

    public static Vector3 EndNormal(float angleDegrees, bool first)
    {
        float angle = angleDegrees * Mathf.Deg2Rad;
        return new Vector3(0, Mathf.Cos(angle), -Mathf.Sin(angle)) * (first ? -1 : 1);
    }

    public static Vector3 InsidePoint(Vector3 outside, Vector3 wheel, float radius, int sign, float blend)
    {
        var inside = outside - Vector3.right * sign * Mathf.Lerp(MountThickness, ReturnDepth, Mathf.Clamp01(blend));
        var radial = new Vector2(outside.y - wheel.y, outside.z - wheel.z);
        if (radial.magnitude < radius + .012f)
        {
            radial = radial.normalized * (radius + .012f);
            inside.y = wheel.y + radial.x;
            inside.z = wheel.z + radial.y;
        }
        return inside;
    }

    private static IEnumerable<Kit> Kits()
    {
        foreach (string path in Directory.GetFiles("Assets/Resources/Garage", "*.asset").OrderBy(p => p))
        {
            var definition = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (!definition) continue;
            var property = new SerializedObject(definition).FindProperty("kitPrefab");
            if (property == null || !property.objectReferenceValue) continue;
            string name = Path.GetFileNameWithoutExtension(path);
            string carName = name.Replace("Widebody", "").Replace("DragSpec", "");
            if (!Enum.TryParse(carName, out GarageCar car) || !GarageBodyKit.Supports(car)) continue;
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(property.objectReferenceValue)).Replace('\\', '/');
            string inspection = Directory.GetFiles(folder, "*- Inspection.prefab").Single().Replace('\\', '/');
            string prefix = Path.GetFileNameWithoutExtension(inspection).Replace(" - Inspection", "");
            yield return new Kit { name = name, folder = folder, inspection = inspection, prefix = prefix,
                car = car, option = name.EndsWith("DragSpec") ? GarageBodyKit.DragSpec : GarageBodyKit.Widebody };
        }
    }

    private static string Source(GarageCar car)
    {
        string name = car == GarageCar.RedCoupe ? "Red Coupe" : car == GarageCar.BmwM3 ? "BMW M3" :
            car == GarageCar.LancerEvo ? "Lancer_Evo" : car == GarageCar.DodgeViper ? "Dodge Viper" : car.ToString();
        return "Assets/Prefab/Cars/" + name + ".prefab";
    }

    private static MeshFilter[] Fenders(GameObject car) => car.GetComponentsInChildren<MeshFilter>(true)
        .Where(f => f.name.Contains("Fender")).OrderBy(f => f.name).ToArray();

    private static Transform Wheel(GameObject car, string part) =>
        car.transform.Find((part.Contains("Front") ? "F" : "R") + (part.Contains("Left") ? "L" : "R"));

    private static Bounds WheelBounds(Transform wheel) => Tofu86WidebodyAuthoring.WheelBounds(wheel);

    private static float WheelRadius(Bounds bounds, Transform part, GarageCar car)
    {
        float radius = car == GarageCar.Tofu86 ? Mathf.Max(bounds.extents.y, bounds.extents.z) : bounds.extents.y;
        return part.InverseTransformVector(Vector3.up * radius).magnitude;
    }

    private static void Fit(GameObject car, Transform root, Kit kit, StringBuilder report)
    {
        if (kit.car == GarageCar.Tofu86) Tofu86WidebodyAuthoring.ValidateTofuFit(car, root, report);
        else ValidateFit(car, root, report, root.childCount);
    }

    // Find the original paired 4/6 mm shell positions, not decorative bolts or
    // gasket strips. Moving every UV/normal duplicate keeps the original shell closed.
    private static Dictionary<Vector3Int, Vector3> ThinPairs(Mesh mesh, int sign)
    {
        var points = mesh.vertices;
        string path = AssetDatabase.GetAssetPath(mesh);
        float expectedThickness = path.Contains("BMW M3 Widebody") || path.Contains("Lancer Evo Widebody") ||
            path.Contains("Roadster Widebody") || path.Contains("Peugeot Widebody") ? .004f : .006f;
        var groups = points.Distinct().GroupBy(p => new Vector2Int(
            Mathf.RoundToInt(p.y * 1000000), Mathf.RoundToInt(p.z * 1000000)));
        var pairs = new Dictionary<Vector3Int, Vector3>();
        foreach (var group in groups)
        {
            var ordered = group.OrderBy(p => sign * p.x).ToArray();
            for (int i = 0; i < ordered.Length; i++)
                for (int j = i + 1; j < ordered.Length; j++)
                {
                    float thickness = sign * (ordered[j].x - ordered[i].x);
                    if (Mathf.Abs(thickness - expectedThickness) > .00002f) continue;
                    var inner = Key(ordered[i]);
                    if (pairs.TryGetValue(inner, out var previous) && Vector3.Distance(previous, ordered[j]) > .00003f)
                        throw new InvalidOperationException(mesh.name + ": ambiguous inner shell pair at " +
                            ordered[i].ToString("F6") + " / " + previous.ToString("F6") + " / " + ordered[j].ToString("F6"));
                    pairs[inner] = ordered[j];
                }
        }
        return pairs;
    }

    private static Mesh Shell(Mesh source, HashSet<Vector3Int> shellPoints)
    {
        var p = source.vertices; var input = source.triangles; var triangles = new List<int>();
        for (int i = 0; i < input.Length; i += 3)
            if (shellPoints.Contains(Key(p[input[i]])) && shellPoints.Contains(Key(p[input[i + 1]])) &&
                shellPoints.Contains(Key(p[input[i + 2]])))
                triangles.AddRange(new[] { input[i], input[i + 1], input[i + 2] });
        var shell = Object.Instantiate(source);
        shell.subMeshCount = 1;
        shell.SetTriangles(triangles, 0);
        return shell;
    }

    private static bool Deepen(Mesh mesh, Vector3 wheel, float radius, int sign, string record, StringBuilder report)
    {
        var pairs = ThinPairs(mesh, sign);
        if (pairs.Count < 40)
        {
            ValidateCoverage(mesh, wheel, radius, sign);
            report.AppendLine("- " + mesh.name + ": existing deep liner retained.");
            return false;
        }
        var original = Object.Instantiate(mesh);
        var before = new Baseline { guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mesh)),
            path = AssetDatabase.GetAssetPath(mesh), positions = mesh.vertices, normals = mesh.normals,
            uv = mesh.uv, uv2 = mesh.uv2, triangles = mesh.triangles };
        var points = mesh.vertices;
        string assetPath = AssetDatabase.GetAssetPath(mesh);
        bool rounded = assetPath.Contains("BMW M3 Widebody") || assetPath.Contains("Lancer Evo Widebody") ||
            assetPath.Contains("Roadster Widebody") || assetPath.Contains("Peugeot Widebody");
        float rolledLip = rounded ? 0 : assetPath.Contains("Syclone Drag Spec") ? .010f : .012f;
        float lip = pairs.Values.Max(p => sign * p.x);
        float Angle(Vector3 p)
        {
            float a = Mathf.Atan2(p.y - wheel.y, p.z - wheel.z) * Mathf.Rad2Deg;
            return a < -40 ? a + 360 : a;
        }
        var openings = pairs.Values.Where(p => Mathf.Abs(sign * p.x - (lip - rolledLip)) < .00003f)
            .Select(p => (angle: Angle(p), radius: new Vector2(p.y - wheel.y, p.z - wheel.z).magnitude))
            .OrderBy(p => p.angle).ToArray();
        Require(openings.Length >= 16, mesh.name + ": could not identify the original inner lip.");
        float Blend(Vector3 outside)
        {
            float a = Angle(outside), opening = openings[0].radius;
            if (a >= openings[openings.Length - 1].angle) opening = openings[openings.Length - 1].radius;
            else
                for (int i = 0; i < openings.Length - 1; i++)
                    if (a >= openings[i].angle && a <= openings[i + 1].angle)
                    {
                        opening = Mathf.Lerp(openings[i].radius, openings[i + 1].radius,
                            Mathf.InverseLerp(openings[i].angle, openings[i + 1].angle, a));
                        break;
                    }
            float radial = new Vector2(outside.y - wheel.y, outside.z - wheel.z).magnitude;
            return 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(opening + .010f, opening + .080f, radial));
        }
        var moved = new List<int>();
        for (int i = 0; i < points.Length; i++)
        {
            if (!pairs.TryGetValue(Key(points[i]), out var outside)) continue;
            points[i] = InsidePoint(outside, wheel, radius, sign, Blend(outside));
            moved.Add(i);
        }
        var movedSet = new HashSet<int>(moved);
        var affected = new HashSet<int>(); var trianglesAll = mesh.triangles;
        for (int i = 0; i < trianglesAll.Length; i += 3)
            if (movedSet.Contains(trianglesAll[i]) || movedSet.Contains(trianglesAll[i + 1]) || movedSet.Contains(trianglesAll[i + 2]))
                for (int j = 0; j < 3; j++) affected.Add(trianglesAll[i + j]);
        var sums = new Vector3[points.Length]; var normals = mesh.normals;
        for (int i = 0; i < trianglesAll.Length; i += 3)
        {
            int a = trianglesAll[i], b = trianglesAll[i + 1], c = trianglesAll[i + 2];
            var face = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
            sums[a] += face; sums[b] += face; sums[c] += face;
        }
        foreach (int i in affected) normals[i] = sums[i].normalized;
        mesh.vertices = points; mesh.normals = normals;
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        var newKeys = new HashSet<Vector3Int>();
        foreach (var pair in pairs)
        {
            newKeys.Add(Key(pair.Value));
            newKeys.Add(Key(InsidePoint(pair.Value, wheel, radius, sign, Blend(pair.Value))));
        }
        var windingVertices = FixShellWinding(mesh, newKeys, report);
        if (windingVertices.Count > 0)
        {
            affected.UnionWith(windingVertices);
            sums = new Vector3[points.Length]; trianglesAll = mesh.triangles;
            for (int i = 0; i < trianglesAll.Length; i += 3)
            {
                int a = trianglesAll[i], b = trianglesAll[i + 1], c = trianglesAll[i + 2];
                var face = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                sums[a] += face; sums[b] += face; sums[c] += face;
            }
            foreach (int i in affected) normals[i] = sums[i].normalized;
            mesh.normals = normals; mesh.RecalculateTangents();
        }
        var shellAfter = Shell(mesh, newKeys);
        try { SycloneDragSpecValidation.ValidateClosedSolid(shellAfter); }
        finally { Object.DestroyImmediate(shellAfter); }
        ValidateMesh(mesh, report);
        ValidateCoverage(mesh, wheel, radius, sign);
        before.moved = moved.ToArray(); before.changedNormals = affected.ToArray();
        CheckPreserved(mesh, before);
        File.WriteAllText(record, JsonUtility.ToJson(before));
        EditorUtility.SetDirty(mesh);
        Object.DestroyImmediate(original);
        report.AppendLine($"- Preserved all exterior points, rivets, gasket geometry, UV0/UV1, triangle topology and material slots; deepened {pairs.Count} inner-shell positions.");
        return true;
    }

    private static HashSet<int> FixShellWinding(Mesh mesh, HashSet<Vector3Int> shellPoints, StringBuilder report)
    {
        var p = mesh.vertices; var t = mesh.triangles;
        var edges = new Dictionary<string, List<(int triangle, bool direction)>>();
        var shell = new HashSet<int>();
        for (int i = 0; i < t.Length; i += 3)
        {
            if (!shellPoints.Contains(Key(p[t[i]])) || !shellPoints.Contains(Key(p[t[i + 1]])) ||
                !shellPoints.Contains(Key(p[t[i + 2]]))) continue;
            int triangle = i / 3; shell.Add(triangle);
            for (int j = 0; j < 3; j++)
            {
                string a = Key(p[t[i + j]]).ToString(), b = Key(p[t[i + (j + 1) % 3]]).ToString();
                bool direction = string.CompareOrdinal(a, b) < 0;
                string key = direction ? a + "|" + b : b + "|" + a;
                if (!edges.TryGetValue(key, out var list)) edges[key] = list = new List<(int, bool)>();
                list.Add((triangle, direction));
            }
        }
        Require(edges.All(e => e.Value.Count == 2), mesh.name + ": shell has open/non-manifold edges: " +
            string.Join("; ", edges.Where(e => e.Value.Count != 2).Take(3).Select(e => e.Key + " count=" + e.Value.Count)));
        var links = shell.ToDictionary(i => i, i => new List<(int other, bool toggle)>());
        foreach (var edge in edges.Values)
        {
            bool toggle = edge[0].direction == edge[1].direction;
            links[edge[0].triangle].Add((edge[1].triangle, toggle));
            links[edge[1].triangle].Add((edge[0].triangle, toggle));
        }
        var flip = new Dictionary<int, bool>();
        foreach (int first in shell)
        {
            if (flip.ContainsKey(first)) continue;
            var queue = new Queue<int>(); var component = new List<int>();
            flip[first] = false; queue.Enqueue(first);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue(); component.Add(current);
                foreach (var link in links[current])
                {
                    bool expected = flip[current] ^ link.toggle;
                    if (flip.TryGetValue(link.other, out bool existing))
                        Require(existing == expected, mesh.name + ": non-orientable inner shell.");
                    else { flip[link.other] = expected; queue.Enqueue(link.other); }
                }
            }
            double volume = 0;
            foreach (int i in component)
                volume += Vector3.Dot(p[t[i * 3]], Vector3.Cross(p[t[i * 3 + 1]], p[t[i * 3 + 2]])) *
                    (flip[i] ? -1 : 1) / 6.0;
            if (volume < 0) foreach (int i in component) flip[i] = !flip[i];
        }
        var affected = new HashSet<int>(); int offset = 0, count = 0;
        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            var indices = mesh.GetTriangles(submesh);
            for (int i = 0; i < indices.Length; i += 3)
                if (flip.TryGetValue(offset + i / 3, out bool reverse) && reverse)
                {
                    affected.Add(indices[i]); affected.Add(indices[i + 1]); affected.Add(indices[i + 2]);
                    int swap = indices[i + 1]; indices[i + 1] = indices[i + 2]; indices[i + 2] = swap; count++;
                }
            offset += indices.Length / 3;
            mesh.SetTriangles(indices, submesh, false);
        }
        if (count > 0) report.AppendLine("- Corrected " + count + " inward cap/return triangles without altering their geometry/material slots.");
        return affected;
    }

    private static void CheckPreserved(Mesh mesh, Baseline before)
    {
        var p = mesh.vertices; var n = mesh.normals; var moved = new HashSet<int>(before.moved);
        var changedNormals = new HashSet<int>(before.changedNormals);
        Require(AssetDatabase.AssetPathToGUID(before.path) == before.guid, mesh.name + ": GUID changed.");
        var triangles = mesh.triangles;
        Require(triangles.Length == before.triangles.Length, mesh.name + ": triangle count changed.");
        for (int i = 0; i < triangles.Length; i += 3)
            Require(triangles[i] == before.triangles[i] &&
                ((triangles[i + 1] == before.triangles[i + 1] && triangles[i + 2] == before.triangles[i + 2]) ||
                 (triangles[i + 1] == before.triangles[i + 2] && triangles[i + 2] == before.triangles[i + 1])),
                mesh.name + ": topology changed beyond winding correction.");
        Require(mesh.uv.SequenceEqual(before.uv) && mesh.uv2.SequenceEqual(before.uv2), mesh.name + ": UVs changed.");
        for (int i = 0; i < p.Length; i++)
        {
            Require(moved.Contains(i) || p[i] == before.positions[i], mesh.name + ": exterior/hardware position changed.");
            Require(changedNormals.Contains(i) || n[i] == before.normals[i], mesh.name + ": exterior shading normal changed.");
        }
    }

    internal static void ValidateCoverage(Mesh mesh, Vector3 wheel, float radius, int sign)
    {
        float lip = mesh.vertices.Max(p => sign * p.x);
        var surface = new CoupeSurface(mesh, lip);
        foreach (float depth in new[] { .055f, .100f, .145f })
            foreach (float angle in new[] { 20f, 55f, 90f, 125f, 160f })
            {
                float a = angle * Mathf.Deg2Rad;
                var origin = new Vector3(sign * (lip - depth), wheel.y, wheel.z);
                Require(surface.Ray(origin, new Vector3(0, Mathf.Sin(a), Mathf.Cos(a)), out var hit),
                    mesh.name + ": uncovered inner well at depth " + depth + ", angle " + angle);
                float gap = Vector3.Distance(origin, hit) - radius;
                Require(gap >= -.0021f && gap < .080f, mesh.name + ": liner opening/tyre margin " + gap +
                    " at depth " + depth + ", angle " + angle);
            }
    }

    [MenuItem("Tools/Chasing Horizon/All Body Kits/Repair Thin Fender Liners")]
    public static void RepairAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Repair outside Play Mode.");
        Directory.CreateDirectory(Records);
        var report = new StringBuilder("# All body-kit wheel-well liners\n\n");
        int count = 0, changed = 0, kits = 0;
        foreach (var kit in Kits())
        {
            var car = PrefabUtility.LoadPrefabContents(kit.inspection);
            try
            {
                car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var fenders = Fenders(car); Require(fenders.Length == 4, kit.name + ": four fenders required.");
                report.AppendLine("\n## " + kit.name);
                foreach (var f in fenders)
                {
                    var wheel = Wheel(car, f.name); var bounds = WheelBounds(wheel);
                    var center = f.transform.InverseTransformPoint(bounds.center);
                    float radius = WheelRadius(bounds, f.transform, kit.car);
                    int sign = f.sharedMesh.bounds.center.x < 0 ? -1 : 1;
                    string record = Records + "/" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(f.sharedMesh)) + ".json";
                    if (Deepen(f.sharedMesh, center, radius, sign, record, report)) changed++;
                    count++;
                }
                var root = Fenders(car)[0].transform.parent;
                Fit(car, root, kit, report);
                kits++;
            }
            finally { PrefabUtility.UnloadPrefabContents(car); }
        }
        Require(kits == 10 && count == 40, "Expected all 10 existing kits and 40 fenders.");
        AssetDatabase.SaveAssets();
        File.WriteAllText("Library/BodyKitFenderLinerRepair.result",
            $"PASS: {kits} kits, {count} fenders; {changed} repaired, {count - changed} already deep. Materials, visible panels, original wheel stance, non-fender art and GUIDs preserved.\n" + report);
        Debug.Log("BODY KIT FENDER LINERS: " + changed + " REPAIRED, " + (count - changed) + " ALREADY DEEP");
    }

    [MenuItem("Tools/Chasing Horizon/All Body Kits/Validate Fender Liners")]
    public static void ValidateAll()
    {
        var report = new StringBuilder(); int kits = 0, count = 0;
        foreach (var kit in Kits())
        {
            var car = PrefabUtility.LoadPrefabContents(kit.inspection);
            try
            {
                car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var f in Fenders(car))
                {
                    ValidateMesh(f.sharedMesh, report);
                    var wheel = Wheel(car, f.name); var bounds = WheelBounds(wheel);
                    ValidateCoverage(f.sharedMesh, f.transform.InverseTransformPoint(bounds.center),
                        WheelRadius(bounds, f.transform, kit.car),
                        f.sharedMesh.bounds.center.x < 0 ? -1 : 1);
                    string record = Records + "/" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(f.sharedMesh)) + ".json";
                    if (File.Exists(record)) CheckPreserved(f.sharedMesh, JsonUtility.FromJson<Baseline>(File.ReadAllText(record)));
                    Require(f.GetComponent<Renderer>().sharedMaterials.All(m => m && m.shader && !m.shader.name.Contains("Error")),
                        f.name + ": invalid material.");
                    count++;
                }
                var root = Fenders(car)[0].transform.parent;
                Fit(car, root, kit, report);
                RoundTrip(kit, report);
                kits++;
            }
            finally { PrefabUtility.UnloadPrefabContents(car); }
        }
        Require(kits == 10 && count == 40, "Expected all 10 kits / 40 fenders.");
        File.WriteAllText("Library/BodyKitFenderLinerValidation.result",
            "PASS: all 10 kits / 40 fenders; deep continuous wheel-well returns; normals/UVs/winding; four tyre cylinders and road clearance per kit; preserved exterior/hardware/materials/GUIDs; all paints; Factory restoration on all eight cars.\n" + report);
        Debug.Log("ALL 10 BODY KIT FENDER LINERS VALIDATED");
    }

    private static void RoundTrip(Kit kit, StringBuilder report)
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Source(kit.car)));
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var filters = car.GetComponentsInChildren<MeshFilter>(true);
            var meshes = filters.Select(f => f.sharedMesh).ToArray();
            var renderers = car.GetComponentsInChildren<Renderer>(true);
            var materials = renderers.Select(r => r.sharedMaterials).ToArray();
            var wheels = WheelNames.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray();
            var afterfire = car.GetComponent<ExhaustAfterfire>();
            var outlets = afterfire.GetOutletPositions(); var directions = afterfire.GetOutletDirections();
            string handling = EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>());
            int colliders = car.GetComponentsInChildren<Collider>(true).Length;
            Require(GarageBodyKit.Apply(car.transform, kit.car, kit.option), kit.name + ": garage fit failed.");
            Require(Fenders(car).Count(f => f.gameObject.activeInHierarchy) == 4, kit.name + ": active kit fenders.");
            for (int paint = 0; paint < GarageLivery.Count; paint++)
            {
                GarageLivery.Apply(car.transform, kit.car, paint);
                var block = new MaterialPropertyBlock();
                foreach (var renderer in GarageBodyKit.PaintRenderers(car.transform, kit.car))
                    for (int slot = 1; slot < renderer.sharedMaterials.Length; slot++)
                    {
                        renderer.GetPropertyBlock(block, slot);
                        Require(block.GetFloat(GarageLivery.Enabled) == 0, kit.name + ": inner trim must not recolor.");
                    }
            }
            Require(GarageBodyKit.Apply(car.transform, kit.car, GarageBodyKit.Factory), kit.name + ": Factory switch.");
            for (int i = 0; i < filters.Length; i++) Require(filters[i].sharedMesh == meshes[i], kit.name + ": Factory mesh restoration.");
            for (int i = 0; i < renderers.Length; i++)
                Require(renderers[i].sharedMaterials.SequenceEqual(materials[i]), kit.name + ": original materials.");
            for (int i = 0; i < wheels.Length; i++)
                Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i], kit.name + ": original stance.");
            Require(afterfire.GetOutletPositions().SequenceEqual(outlets) && afterfire.GetOutletDirections().SequenceEqual(directions),
                kit.name + ": original afterfire outlets.");
            Require(car.GetComponentsInChildren<Collider>(true).Length == colliders &&
                EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>()) == handling, kit.name + ": original physics.");
            report.AppendLine("- " + kit.name + ": garage/eight paints/Factory round trip passed.");
        }
        finally { Object.DestroyImmediate(car); }
    }

    [MenuItem("Tools/Chasing Horizon/All Body Kits/Refresh Liner Inspection Views")]
    public static void RefreshAllViews()
    {
        foreach (var kit in Kits())
        {
            var car = PrefabUtility.LoadPrefabContents(kit.inspection);
            try
            {
                foreach (var f in Fenders(car))
                    f.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GetAssetPath(f.sharedMesh));
                float height = kit.car == GarageCar.RedCoupe ? .27f : kit.car == GarageCar.Tofu86 ? .25f :
                    kit.car == GarageCar.Roadster ? .43f : kit.car == GarageCar.Skyline ? .425f :
                    kit.car == GarageCar.Peugeot || kit.car == GarageCar.Syclone ? .48f : .40f;
                RenderViews(car, kit.folder + "/Previews/" + kit.prefix, height);
                foreach (string axle in new[] { "Front", "Rear" })
                    RenderInside(car, kit, axle);
            }
            finally { PrefabUtility.UnloadPrefabContents(car); }
        }
        AssetDatabase.Refresh();
    }

    private static void RenderInside(GameObject car, Kit kit, string axle)
    {
        var part = Fenders(car).Single(f => f.name.Contains(axle) && f.name.Contains("Right"));
        var preview = new PreviewRenderUtility();
        try
        {
            var visual = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer));
            visual.GetComponent<MeshFilter>().sharedMesh = part.sharedMesh;
            visual.GetComponent<Renderer>().sharedMaterials = part.GetComponent<Renderer>().sharedMaterials;
            preview.AddSingleGO(visual);
            var bounds = visual.GetComponent<Renderer>().bounds;
            preview.camera.nearClipPlane = .01f; preview.camera.farClipPlane = 10;
            preview.camera.orthographic = true; preview.camera.orthographicSize = Mathf.Max(.36f, bounds.size.z * .7f);
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.12f, .15f, .19f);
            preview.ambientColor = new Color(.5f, .5f, .5f);
            preview.lights[0].intensity = 1.5f; preview.lights[0].transform.rotation = Quaternion.Euler(-25, 35, 0);
            preview.lights[1].intensity = 1; preview.lights[1].transform.rotation = Quaternion.Euler(30, -140, 0);
            preview.camera.transform.position = bounds.center + new Vector3(-.55f, -.18f, -.42f);
            preview.camera.transform.LookAt(bounds.center);
            preview.BeginStaticPreview(new Rect(0, 0, 1280, 960)); preview.Render(true);
            var texture = preview.EndStaticPreview();
            File.WriteAllBytes(kit.folder + "/Previews/" + kit.prefix + "-" + axle + "FenderInside.png", texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }
        finally { preview.Cleanup(); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
