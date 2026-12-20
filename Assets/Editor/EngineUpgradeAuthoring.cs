using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class EngineUpgradeAuthoring
{
    private const string Folder = "Assets/Resources/Garage/Engines";
    private const string Scene = "Assets/Scenes/Main menu.unity";
    private static Material metal, dark, red, rubber, gold;

    [MenuItem("Tools/Chasing Horizon/Author Engine Upgrades")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var stock = BuildModel(false);
        var turbo = BuildModel(true);
        var report = new System.Text.StringBuilder();
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefab/Cars" })
            .Select(AssetDatabase.GUIDToAssetPath))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab.GetComponent<ArcadeCarController>()) continue;
            if (!Enum.TryParse(prefab.name.Replace(" ", "").Replace("_", ""), true, out GarageCar type))
                throw new InvalidOperationException("Unknown car " + path);
            for (int kit = 0; kit < GarageBodyKit.CountFor(type); kit++)
                Bake(prefab, type, kit, stock, turbo, report);
        }
        RefreshMenu();
        AssetDatabase.SaveAssets();
        File.WriteAllText("Library/EngineUpgradeAuthoring.result", report.ToString());
        Debug.Log("Engine upgrade showroom assets and menu authored.\n" + report);
    }

    public static void RefreshMenu()
    {
        EditorSceneManager.OpenScene(Scene);
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        menu.EnsureUpgradeUI();
        EditorUtility.SetDirty(menu);
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        EditorSceneManager.SaveScene(menu.gameObject.scene);
    }

    private static Bounds HoodBox(GarageCar car)
    {
        // Root-local dimensions match each car's authored hood, not its spoiler
        // or a guessed world-space renderer AABB.
        (float half, float rear, float front, float low, float high) p = car switch {
            GarageCar.Tofu86 => (.32f, .61f, 1.10f, .20f, .35f),
            GarageCar.BmwM3 => (.34f, .55f, 1.17f, .39f, .58f),
            GarageCar.Roadster => (.36f, .44f, 1.18f, .25f, .56f),
            GarageCar.LancerEvo => (.35f, .74f, 1.14f, .45f, .59f),
            GarageCar.Skyline => (.35f, .55f, 1.18f, .40f, .61f),
            GarageCar.Syclone => (.34f, .74f, 1.20f, .55f, .70f),
            GarageCar.Peugeot => (.36f, .67f, 1.10f, .42f, .62f),
            GarageCar.Wrangler => (.365f, .385f, .985f, .68f, .85f),
            // A 911's engine is under its rear deck, not its front luggage lid.
            GarageCar.Porsche911 => (.28f, -1.05f, -.64f, .34f, .64f),
            GarageCar.DodgeViper => (.355f, .37f, 1.065f, .39f, .60f),
            _ => (.40f, .568f, 1.098f, .16f, .55f)
        };
        var box = new Bounds();
        box.SetMinMax(new Vector3(-p.half, p.low, p.rear), new Vector3(p.half, p.high, p.front));
        return box;
    }

    private static void Bake(GameObject prefab, GarageCar type, int kit, GameObject stock,
        GameObject turbo, System.Text.StringBuilder report)
    {
        var car = Object.Instantiate(prefab);
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        car.transform.localScale = Vector3.one;
        try
        {
            if (!GarageBodyKit.Apply(car.transform, type, kit))
                throw new InvalidOperationException("Cannot fit kit " + type + "/" + kit);
            string path = $"{Folder}/{type}-{kit}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<EngineBayDefinition>(path);
            if (!definition)
            {
                definition = ScriptableObject.CreateInstance<EngineBayDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }
            // Replace only generated subassets belonging to this definition.
            foreach (var previous in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
                Object.DestroyImmediate(previous, true);
            definition.car = type;
            definition.bodyKit = kit;
            definition.opening = HoodBox(type);
            definition.defaultEngine = stock;
            definition.turboEngine = turbo;
            definition.hoodLiner = dark;
            definition.openAngle = type == GarageCar.Porsche911 ? 68 : -68;
            var parts = new List<EngineBayDefinition.Part>();
            float height = float.MinValue;
            foreach (var filter in car.GetComponentsInChildren<MeshFilter>(false))
            {
                if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                // Wheels, smoke, lights and exhaust effects are never hood panels.
                string hierarchy = AnimationUtility.CalculateTransformPath(filter.transform, car.transform);
                if (new[] { "FL", "FR", "RL", "RR" }.Any(n => hierarchy == n || hierarchy.StartsWith(n + "/"))) continue;
                var matrix = car.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                if (!Partition(filter.sharedMesh, matrix, definition.opening, out var body, out var hood,
                    out float top)) continue;
                height = Mathf.Max(height, top);
                body.name = filter.sharedMesh.name + " - open body";
                hood.name = filter.sharedMesh.name + " - hinged hood";
                AssetDatabase.AddObjectToAsset(body, definition);
                AssetDatabase.AddObjectToAsset(hood, definition);
                var underside = Object.Instantiate(hood);
                underside.name = hood.name + " - lining";
                var p = underside.vertices;
                var n = underside.normals;
                for (int i = 0; i < p.Length; i++) { p[i] -= n[i] * .001f; n[i] = -n[i]; }
                underside.vertices = p; underside.normals = n;
                for (int slot = 0; slot < underside.subMeshCount; slot++)
                {
                    var indices = underside.GetTriangles(slot);
                    for (int i = 0; i < indices.Length; i += 3)
                        (indices[i+1], indices[i+2]) = (indices[i+2], indices[i+1]);
                    underside.SetTriangles(indices, slot);
                }
                underside.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(underside, definition);
                parts.Add(new EngineBayDefinition.Part {
                    source = filter.sharedMesh, openBody = body, hood = hood, underside = underside
                });
            }
            if (parts.Count == 0) throw new InvalidOperationException("No hood geometry found for " + type + "/" + kit);
            // Measure actual sheet metal, not the clipping-box ceiling or the
            // tip of a raised scoop. A grid median rejects isolated hood vents.
            var filters = car.GetComponentsInChildren<MeshFilter>(false)
                .Where(f => !f.name.Contains("Toon") && f.GetComponent<MeshRenderer>() &&
                    f.GetComponent<MeshRenderer>().enabled).ToArray();
            var samples = new List<float>();
            foreach (float x in new[] { -.45f, 0f, .45f })
                foreach (float z in new[] { .15f, .5f, .85f })
                {
                    float? sample = SurfaceHeight(car.transform, filters, definition.opening,
                        x * definition.opening.extents.x, Mathf.Lerp(definition.opening.min.z, definition.opening.max.z, z));
                    if (sample.HasValue) samples.Add(sample.Value);
                }
            samples.Sort();
            float skinHeight = samples.Count > 0 ? samples[samples.Count / 2] : height;
            float hingeZ = type == GarageCar.Porsche911 ? definition.opening.max.z : definition.opening.min.z;
            float? hingeHeight = SurfaceHeight(car.transform, filters, definition.opening, 0,
                Mathf.Lerp(hingeZ, definition.opening.center.z, .015f));
            definition.engineHeight = skinHeight;
            definition.hinge = new Vector3(0, hingeHeight ?? skinHeight, hingeZ);
            definition.parts = parts.ToArray();
            EditorUtility.SetDirty(definition);
            report.AppendLine($"{type}/{kit}: {parts.Count} partitioned render meshes, skin {skinHeight:F3}, " +
                $"opening {definition.opening.min:F3} to {definition.opening.max:F3}.");
        }
        finally { Object.DestroyImmediate(car); }
    }

    private static float? SurfaceHeight(Transform root, MeshFilter[] filters, Bounds box, float x, float z)
    {
        float? highest = null;
        foreach (var filter in filters)
        {
            var mesh = filter.sharedMesh;
            if (!mesh || Enumerable.Range(0, mesh.subMeshCount).Any(i => mesh.GetTopology(i) != MeshTopology.Triangles)) continue;
            var matrix = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var p = mesh.vertices; var indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = matrix.MultiplyPoint3x4(p[indices[i]]);
                var b = matrix.MultiplyPoint3x4(p[indices[i+1]]);
                var c = matrix.MultiplyPoint3x4(p[indices[i+2]]);
                float denominator = (b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);
                if (Mathf.Abs(denominator) < 1e-10f) continue;
                float u = ((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/denominator;
                float v = ((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/denominator;
                if (u < -.00001f || v < -.00001f || u+v > 1.00001f) continue;
                float y = u*a.y+v*b.y+(1-u-v)*c.y;
                if (y < box.min.y || y > box.max.y) continue;
                highest = !highest.HasValue ? y : Mathf.Max(highest.Value, y);
            }
        }
        return highest;
    }

    private struct Vertex : IEquatable<Vertex>
    {
        public Vector3 p, n;
        public Vector2 uv;
        public Vector4 tangent;
        public Color color;
        public bool Equals(Vertex other) => p.Equals(other.p) && n.Equals(other.n) && uv.Equals(other.uv) &&
            tangent.Equals(other.tangent) && color.Equals(other.color);
        public override bool Equals(object obj) => obj is Vertex other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(p, n, uv, tangent, color);
        public static Vertex Lerp(Vertex a, Vertex b, float t) => new Vertex {
            p = Vector3.LerpUnclamped(a.p, b.p, t), n = Vector3.LerpUnclamped(a.n, b.n, t).normalized,
            uv = Vector2.LerpUnclamped(a.uv, b.uv, t), tangent = Vector4.LerpUnclamped(a.tangent, b.tangent, t),
            color = Color.LerpUnclamped(a.color, b.color, t)
        };
    }

    private sealed class Geometry
    {
        private readonly List<Vertex> vertices = new();
        private readonly Dictionary<Vertex, int> indices = new();
        private readonly List<int>[] triangles;
        public int Count => vertices.Count;
        public Geometry(int slots) { triangles = Enumerable.Range(0, slots).Select(_ => new List<int>()).ToArray(); }
        public void Add(List<Vertex> polygon, int slot)
        {
            for (int i = 1; i < polygon.Count - 1; i++)
            {
                if (Vector3.Cross(polygon[i].p - polygon[0].p, polygon[i + 1].p - polygon[0].p).sqrMagnitude < 1e-17f) continue;
                AddVertex(polygon[0], slot);
                AddVertex(polygon[i], slot);
                AddVertex(polygon[i + 1], slot);
            }
        }
        private void AddVertex(Vertex vertex, int slot)
        {
            if (!indices.TryGetValue(vertex, out int index))
            {
                index = vertices.Count;
                vertices.Add(vertex);
                indices.Add(vertex, index);
            }
            triangles[slot].Add(index);
        }
        public Mesh Mesh()
        {
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices.Select(v => v.p).ToList());
            mesh.SetNormals(vertices.Select(v => v.n).ToList());
            mesh.SetUVs(0, vertices.Select(v => v.uv).ToList());
            mesh.SetTangents(vertices.Select(v => v.tangent).ToList());
            mesh.SetColors(vertices.Select(v => v.color).ToList());
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // Exact polygon/box partition. Original UVs, material slots, vertex colors
    // and normals survive at new boundary vertices; no whole-triangle deletion.
    private static bool Partition(Mesh mesh, Matrix4x4 toCar, Bounds box,
        out Mesh openBody, out Mesh hood, out float top)
    {
        openBody = hood = null;
        top = float.MinValue;
        if (Enumerable.Range(0, mesh.subMeshCount).Any(i => mesh.GetTopology(i) != MeshTopology.Triangles)) return false;
        var positions = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
        var tangents = mesh.tangents; var colors = mesh.colors;
        var vertices = positions.Select((p, i) => new Vertex { p = p,
            n = normals.Length == positions.Length ? normals[i] : Vector3.up,
            uv = uv.Length == positions.Length ? uv[i] : Vector2.zero,
            tangent = tangents.Length == positions.Length ? tangents[i] : new Vector4(1, 0, 0, 1),
            color = colors.Length == positions.Length ? colors[i] : Color.white }).ToArray();
        var outside = new Geometry(mesh.subMeshCount); var inside = new Geometry(mesh.subMeshCount);
        var planes = new[] {
            new Vector4(1,0,0,-box.min.x), new Vector4(-1,0,0,box.max.x),
            new Vector4(0,1,0,-box.min.y), new Vector4(0,-1,0,box.max.y),
            new Vector4(0,0,1,-box.min.z), new Vector4(0,0,-1,box.max.z)
        };
        foreach (int slot in Enumerable.Range(0, mesh.subMeshCount))
        {
            var indices = mesh.GetTriangles(slot);
            for (int i = 0; i < indices.Length; i += 3)
            {
                var polygon = new List<Vertex> { vertices[indices[i]], vertices[indices[i+1]], vertices[indices[i+2]] };
                foreach (var plane in planes)
                {
                    if (polygon.Count < 3) break;
                    Split(polygon, toCar, plane, out var keep, out var remove);
                    outside.Add(remove, slot);
                    polygon = keep;
                }
                if (polygon.Count < 3) continue;
                inside.Add(polygon, slot);
                foreach (var vertex in polygon) top = Mathf.Max(top, toCar.MultiplyPoint3x4(vertex.p).y);
            }
        }
        if (inside.Count == 0) return false;
        openBody = outside.Mesh(); hood = inside.Mesh();
        return true;
    }

    private static void Split(List<Vertex> polygon, Matrix4x4 matrix, Vector4 plane,
        out List<Vertex> inside, out List<Vertex> outside)
    {
        inside = new List<Vertex>(); outside = new List<Vertex>();
        float Distance(Vertex v) {
            Vector3 p = matrix.MultiplyPoint3x4(v.p);
            return p.x * plane.x + p.y * plane.y + p.z * plane.z + plane.w;
        }
        for (int i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i]; var b = polygon[(i+1) % polygon.Count];
            float da = Distance(a), db = Distance(b);
            if (da >= 0) inside.Add(a); else outside.Add(a);
            if ((da >= 0) == (db >= 0)) continue;
            var intersection = Vertex.Lerp(a, b, da / (da - db));
            inside.Add(intersection); outside.Add(intersection);
        }
    }

    private static Material Material(string name, Color color)
    {
        string path = $"{Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Chasing Horizon/Matte Facets"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Cull", 0);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject BuildModel(bool boosted)
    {
        metal = Material("Cast alloy", new Color32(156, 171, 177, 255));
        dark = Material("Engine bay graphite", new Color32(36, 43, 48, 255));
        red = Material("Turbo red", new Color32(180, 43, 39, 255));
        rubber = Material("Intake rubber", new Color32(25, 29, 32, 255));
        gold = Material("Exhaust bronze", new Color32(143, 105, 60, 255));
        var root = new GameObject(boosted ? "Turbo Engine" : "Default Engine");
        void Box(string name, Vector3 p, Vector3 size, Material mat) =>
            Primitive(root.transform, name, PrimitiveType.Cube, p, size, Quaternion.identity, mat);
        void Cylinder(string name, Vector3 p, float radius, float length, Vector3 axis, Material mat) =>
            Primitive(root.transform, name, PrimitiveType.Cylinder, p, new Vector3(radius*2, length*.5f, radius*2),
                Quaternion.FromToRotation(Vector3.up, axis), mat);
        // Recessed well with real side walls rather than an engine sitting on
        // top of an uncut hood. All dimensions fit a normalized 1 x 1 opening.
        Box("Bay floor", new Vector3(0, -.43f, 0), new Vector3(.98f, .035f, .98f), dark);
        Box("Left inner wing", new Vector3(-.47f, -.21f, 0), new Vector3(.035f, .43f, 1), dark);
        Box("Right inner wing", new Vector3(.47f, -.21f, 0), new Vector3(.035f, .43f, 1), dark);
        Box("Firewall", new Vector3(0, -.21f, -.47f), new Vector3(.94f, .43f, .035f), dark);
        Box("Radiator", new Vector3(0, -.16f, .42f), new Vector3(.78f, .30f, .065f), dark);
        for (int i = 0; i < 13; i++)
            Box("Radiator fin", new Vector3(-.35f + i*.058f, -.15f, .46f), new Vector3(.018f, .26f, .018f), metal);
        Box("Cylinder block", new Vector3(-.035f, -.25f, -.015f), new Vector3(.44f, .30f, .63f), dark);
        Box("Cylinder head", new Vector3(-.035f, -.075f, -.015f), new Vector3(.46f, .12f, .65f), metal);
        Box("Cam cover", new Vector3(-.035f, -.005f, -.015f), new Vector3(.32f, .07f, .58f), boosted ? red : dark);
        for (int i = 0; i < 6; i++)
        {
            Box("Cast cooling rib", new Vector3(-.035f, .034f, -.25f + .09f*i), new Vector3(.27f, .012f, .017f), metal);
            Cylinder("Cover fastener L", new Vector3(-.17f, .032f, -.25f + .09f*i), .014f, .018f, Vector3.up, metal);
            Cylinder("Cover fastener R", new Vector3(.10f, .032f, -.25f + .09f*i), .014f, .018f, Vector3.up, metal);
        }
        Cylinder("Oil cap", new Vector3(.04f, .055f, -.18f), .038f, .028f, Vector3.up, rubber);
        for (int i = 0; i < 4; i++)
        {
            float z = -.23f + i*.135f;
            Cylinder("Intake runner", new Vector3(-.28f, -.09f, z), .035f, .17f, Vector3.right, metal);
            Cylinder("Exhaust runner", new Vector3(.24f, -.15f, z), .024f, .15f, Vector3.right, gold);
        }
        Box("Intake plenum", new Vector3(-.36f, -.09f, -.03f), new Vector3(.13f, .11f, .58f), metal);
        Cylinder("Front crank pulley", new Vector3(-.035f, -.24f, .32f), .10f, .035f, Vector3.forward, rubber);
        Cylinder("Alternator", new Vector3(-.29f, -.26f, .24f), .075f, .15f, Vector3.forward, metal);
        Box("Battery", new Vector3(-.35f, -.20f, -.34f), new Vector3(.18f, .18f, .16f), rubber);
        Box("Battery positive", new Vector3(-.31f, -.10f, -.34f), new Vector3(.035f, .025f, .035f), red);
        if (boosted)
        {
            // A scroll-shaped compressor housing with a visible intake/throat,
            // bronze turbine, wastegate and alloy charge pipes.
            Torus(root.transform, new Vector3(.31f, -.085f, .12f), .095f, .035f, metal);
            Cylinder("Dark compressor throat", new Vector3(.31f, -.085f, .105f), .063f, .017f, Vector3.forward, rubber);
            Cylinder("Compressor hub", new Vector3(.31f, -.085f, .13f), .018f, .035f, Vector3.forward, metal);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                Primitive(root.transform, "Compressor blade", PrimitiveType.Cube,
                    new Vector3(.31f + Mathf.Cos(a)*.035f, -.085f + Mathf.Sin(a)*.035f, .13f),
                    new Vector3(.05f, .008f, .012f), Quaternion.Euler(0, 0, i*45+25), metal);
            }
            Cylinder("Hot turbine housing", new Vector3(.31f, -.085f, .015f), .085f, .10f, Vector3.forward, gold);
            Cylinder("Wastegate", new Vector3(.34f, -.02f, -.12f), .038f, .08f, Vector3.up, metal);
            Pipe(root.transform, "Charge pipe", new[] { new Vector3(.38f,-.04f,.18f),
                new Vector3(.39f,-.04f,.33f), new Vector3(-.35f,-.04f,.33f), new Vector3(-.36f,-.04f,.16f) }, .027f, metal);
            Cylinder("Blue silicone coupler", new Vector3(-.20f, -.04f, .33f), .034f, .09f, Vector3.right,
                Material("Silicone blue", new Color32(46, 98, 160, 255)));
            Box("Intercooler", new Vector3(0, -.15f, .47f), new Vector3(.65f, .18f, .045f), metal);
            for (int i = 0; i < 5; i++)
                Box("Intercooler channel", new Vector3(0, -.22f+i*.035f, .497f), new Vector3(.62f, .01f, .008f), dark);
        }
        else
        {
            Cylinder("Factory intake hose", new Vector3(-.35f, -.13f, .24f), .06f, .22f, Vector3.forward, rubber);
            Box("Factory airbox", new Vector3(.31f, -.20f, .20f), new Vector3(.24f, .20f, .25f), rubber);
        }
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{root.name}.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void Primitive(Transform parent, string name, PrimitiveType type, Vector3 position,
        Vector3 scale, Quaternion rotation, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.SetLocalPositionAndRotation(position, rotation);
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void Pipe(Transform parent, string name, Vector3[] points, float radius, Material mat)
    {
        for (int i = 1; i < points.Length; i++)
        {
            Vector3 d = points[i]-points[i-1];
            Primitive(parent, name, PrimitiveType.Cylinder, (points[i]+points[i-1])*.5f,
                new Vector3(radius*2, d.magnitude*.5f, radius*2), Quaternion.FromToRotation(Vector3.up, d), mat);
        }
    }

    private static void Torus(Transform parent, Vector3 center, float radius, float tube, Material mat)
    {
        const int rings = 24, sides = 8;
        var p = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= rings; i++)
            for (int j = 0; j <= sides; j++)
            {
                float a = i*2*Mathf.PI/rings, b = j*2*Mathf.PI/sides;
                // Slightly increasing tube radius makes the scroll recognizable.
                float r = tube * Mathf.Lerp(.78f, 1.18f, i/(float)rings);
                p.Add(new Vector3(Mathf.Cos(a)*(radius+r*Mathf.Cos(b)),
                    Mathf.Sin(a)*(radius+r*Mathf.Cos(b)), r*Mathf.Sin(b)));
                if (i == rings || j == sides) continue;
                int k = i*(sides+1)+j;
                t.AddRange(new[] { k, k+sides+1, k+1, k+1, k+sides+1, k+sides+2 });
            }
        var mesh = new Mesh { name = "Turbo compressor scroll" };
        mesh.SetVertices(p); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string path = Folder + "/Turbo compressor scroll.asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved) { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); }
        else { AssetDatabase.CreateAsset(mesh, path); saved = mesh; }
        var go = new GameObject("Turbo compressor scroll", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false); go.transform.localPosition = center;
        go.GetComponent<MeshFilter>().sharedMesh = saved;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }
}
