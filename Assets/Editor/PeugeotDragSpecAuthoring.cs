using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Explicit native-asset bake. Never edits the factory car, existing widebody or physics.
public static class PeugeotDragSpecAuthoring
{
    public const string Output = "Assets/3D Models/Cars/Peugeot Drag Spec";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/PeugeotDragSpec.asset";
    public const int PartCount = 14;
    internal const float FenderMountThickness = .018f, FenderReturnDepth = .180f;
    private const float Bottom = .055f, HalfWidth = .575f, Lip = .623f;
    internal static readonly float[] PipeZ = { -.31f, -.40f, -.49f };
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };

    private static List<Bounds> Cuts() => new List<Bounds> {
        Limits(new Vector3(-3, -3, 1.035f), new Vector3(3, .345f, 3)),
        Limits(new Vector3(-3, -3, -3), new Vector3(3, .345f, -1.115f)),
        Limits(new Vector3(-.36f, .42f, .67f), new Vector3(.36f, .60f, 1.10f))
    };

    private static Mesh FenderMesh(CoupeSurface surface, Vector3 wheel, float radius, int sign, string name)
    {
        const int segments = 40, rows = 5;
        float[] offsets = { .088f, .071f, .036f, .006f, 0 };
        var grid = new Vector3[segments + 1, rows];
        var inner = new Vector3[segments + 1, rows];
        var model = new Model();
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(-22, 202, i / (float)segments) * Mathf.Deg2Rad;
            float sy = Mathf.Sin(a), sz = Mathf.Cos(a), opening = radius + .018f;
            float mountY = wheel.y + sy * (opening + offsets[0]);
            float mountZ = wheel.z + sz * (opening + offsets[0]);
            float drop = 0;
            if (sy > .15f && surface.Ray(new Vector3(sign * .46f, 3, mountZ), Vector3.down, out var shoulder))
                drop = Mathf.Max(0, mountY - Mathf.Max(wheel.y + sy * (opening + .027f), shoulder.y - .004f));
            float stock = surface.Side(sign, mountY - drop, mountZ, HalfWidth);
            float[] widths = { stock + .003f, stock + .013f, Lip - .015f, Lip, Lip - .010f };
            for (int j = 0; j < rows; j++)
            {
                float y = wheel.y + sy * (opening + offsets[j]) - drop * (j < 2 ? 1 : j == 2 ? .45f : 0);
                float z = wheel.z + sz * (opening + offsets[j]);
                float width = widths[j];
                // Fit every row, not just the outer mounting row. Otherwise the
                // original blue quarter panel can poke through the black flare.
                if (surface.Ray(new Vector3(sign * 3, y, z), Vector3.left * sign, out var skin) &&
                    Mathf.Sign(skin.x) == sign && Mathf.Abs(skin.x) > .45f)
                    width = Mathf.Max(width, Mathf.Abs(skin.x) + .008f);
                grid[i, j] = new Vector3(sign * width, y, z);
                // A substantial wheel-well return, not a 6 mm skin. Taper from
                // the body attachment into an 180 mm deep inboard liner so
                // oblique driving views cannot see the blue shell behind it.
                float depth = Mathf.Lerp(FenderMountThickness, FenderReturnDepth, j / (float)(rows - 1));
                float radialInset = j == rows - 1 ? .006f : j == rows - 2 ? .003f : 0;
                inner[i, j] = grid[i, j] - Vector3.right * sign * depth -
                    new Vector3(0, sy, sz) * radialInset;
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows - 1; j++)
            {
                var outward = j == rows - 2 ?
                    new Vector3(0, wheel.y - grid[i, j].y, wheel.z - grid[i, j].z) : Vector3.right * sign;
                model.Quad(grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1], outward);
                model.Quad(inner[i, j], inner[i, j + 1], inner[i + 1, j + 1], inner[i + 1, j], -outward, 1);
            }
            foreach (int j in new[] { 0, rows - 1 })
            {
                var radial = new Vector3(0, grid[i, j].y - wheel.y, grid[i, j].z - wheel.z);
                model.Quad(grid[i, j], inner[i, j], inner[i + 1, j], grid[i + 1, j],
                    radial * (j == 0 ? 1 : -1), 1);
            }
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows - 1; j++)
            {
                float a = (i == 0 ? -22 : 202) * Mathf.Deg2Rad;
                var outward = new Vector3(0, Mathf.Cos(a), -Mathf.Sin(a)) * (i == 0 ? -1 : 1);
                model.Quad(grid[i, j], grid[i, j + 1], inner[i, j + 1], inner[i, j], outward, 1);
            }
        var mesh = model.Mesh(name);
        // Weld the exterior normals without smoothing across the deep inner return.
        var p = mesh.vertices; var n = mesh.normals; var uv = mesh.uv;
        var triangles = mesh.GetTriangles(0);
        var sums = new Dictionary<Vector3Int, Vector3>();
        Vector3Int Key(int i) => Vector3Int.RoundToInt(p[i] * 1000000);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var face = Vector3.Cross(p[triangles[i + 1]] - p[triangles[i]], p[triangles[i + 2]] - p[triangles[i]]);
            foreach (int v in new[] { triangles[i], triangles[i + 1], triangles[i + 2] })
            {
                sums.TryGetValue(Key(v), out var sum); sums[Key(v)] = sum + face;
            }
        }
        foreach (int v in triangles.Distinct())
        {
            n[v] = sums[Key(v)].normalized;
            uv[v] = new Vector2(.315f + (p[v].z - wheel.z) * .025f, .685f + p[v].y * .025f);
        }
        mesh.normals = n; mesh.uv = uv; mesh.RecalculateTangents();
        MakeFenderBlack(mesh);
        return mesh;
    }

    private static void Fender(CoupeSurface surface, Vector3 wheel, float radius, int sign,
        string name, Transform parent, Material[] materials, StringBuilder report)
    {
        var mesh = FenderMesh(surface, wheel, radius, sign, name);
        SaveMesh(mesh, KitFolder, report);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<Renderer>().sharedMaterials = materials;
        var prefab = PrefabUtility.SaveAsPrefabAsset(part, KitFolder + "/Parts/" + name + ".prefab");
        Object.DestroyImmediate(part);
        PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    private static Model FrontBumper(Mesh source)
    {
        var m = new Model();
        var surface = new CoupeSurface(source, HalfWidth);
        // Retain the actual swept nose below the headlights. The previous full-width
        // flat plane bridged 35 cm at the corners and produced the unwanted brick.
        var shoulder = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, .345f, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, 3, 1.035f)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, .285f, 3))
        });
        m.AppendMesh(shoulder); Object.DestroyImmediate(shoulder);
        Vector3 Face(Vector2 p, float depth = 0) => new Vector3(p.x, p.y, FasciaZ(p.x, p.y) + depth);
        void Panel(Vector2[] polygon, int material, float depth = 0)
        {
            var center = polygon.Aggregate(Vector2.zero, (sum, p) => sum + p) / polygon.Length;
            for (int i = 0; i < polygon.Length; i++)
            {
                var a = Face(polygon[i], depth); var b = Face(polygon[(i + 1) % polygon.Length], depth);
                var c = Face(center, depth);
                m.Triangle(c, a, b, Vector3.forward, material);
                m.Triangle(c - Vector3.forward * .012f, b - Vector3.forward * .012f,
                    a - Vector3.forward * .012f, Vector3.back, material);
                var outward = (a + b) * .5f - c; outward.z = 0;
                m.Quad(a, a - Vector3.forward * .012f, b - Vector3.forward * .012f, b, outward, material);
            }
        }
        // A short rounded transition, not a projecting blue shelf.
        for (int i = 0; i < 32; i++)
        {
            float a = Mathf.Lerp(-.565f, .565f, i / 32f), b = Mathf.Lerp(-.565f, .565f, (i + 1) / 32f);
            Vector3 Upper(float x)
            {
                if (!surface.Ray(new Vector3(x, .285f, 3), Vector3.back, out var anchor))
                    throw new InvalidOperationException("Missing front bumper anchor.");
                return anchor;
            }
            Vector3 Lower(float x) => Face(new Vector2(x * (.615f / .565f), .254f));
            m.Quad(Upper(a), Upper(b), Lower(b), Lower(a), new Vector3(0, .4f, 1));
        }
        foreach (int sign in new[] { -1, 1 })
        {
            // Recessed corner pods, slim painted outer edges and splayed graphite
            // intake supports all follow the same curved, close-fitting fascia.
            Panel(new[] { new Vector2(sign * .410f, .252f), new Vector2(sign * .600f, .252f),
                new Vector2(sign * .600f, .082f), new Vector2(sign * .458f, .082f) }, 1, -.008f);
            Panel(new[] { new Vector2(sign * .335f, .252f), new Vector2(sign * .410f, .252f),
                new Vector2(sign * .458f, .082f), new Vector2(sign * .402f, .082f) }, 3);
            Panel(new[] { new Vector2(sign * .600f, .254f), new Vector2(sign * .615f, .254f),
                new Vector2(sign * .615f, .082f), new Vector2(sign * .600f, .082f) }, 0);
            Panel(new[] { new Vector2(sign * .454f, .239f), new Vector2(sign * .573f, .239f),
                new Vector2(sign * .573f, .203f), new Vector2(sign * .454f, .203f) }, 1);
            Panel(new[] { new Vector2(sign * .462f, .233f), new Vector2(sign * .565f, .233f),
                new Vector2(sign * .565f, .210f), new Vector2(sign * .462f, .210f) }, 2, .003f);
            Panel(new[] { new Vector2(sign * .402f, .082f), new Vector2(sign * .615f, .082f),
                new Vector2(sign * .615f, .067f), new Vector2(sign * .402f, .067f) }, 3);
            var upper = Face(new Vector2(sign * .615f, .254f));
            var lower = Face(new Vector2(sign * .615f, .082f));
            m.Quad(new Vector3(sign * .565f, .285f, 1.035f), upper, lower,
                new Vector3(sign * .565f, .082f, 1.035f), Vector3.right * sign);
        }
        Vector2[] opening = { new Vector2(-.402f, .082f), new Vector2(.402f, .082f),
            new Vector2(.335f, .252f), new Vector2(-.335f, .252f) };
        for (int row = 0; row < 8; row++)
            for (int column = 0; column < 24; column++)
            {
                Vector3 Point(int r, int c)
                {
                    float y = Mathf.Lerp(.082f, .252f, r / 8f);
                    float width = Mathf.Lerp(.402f, .335f, r / 8f);
                    return Face(new Vector2(Mathf.Lerp(-width, width, c / 24f), y), -.045f);
                }
                m.Quad(Point(row, column), Point(row, column + 1),
                    Point(row + 1, column + 1), Point(row + 1, column), Vector3.forward, 1);
            }
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 16; j++)
            {
                var a = Face(Vector2.Lerp(opening[i], opening[(i + 1) % 4], j / 16f));
                var b = Face(Vector2.Lerp(opening[i], opening[(i + 1) % 4], (j + 1) / 16f));
                m.Quad(a, b, b - Vector3.forward * .045f, a - Vector3.forward * .045f,
                    Face(new Vector2(0, .167f)) - (a + b) * .5f, 1);
            }
        for (int i = 0; i < 8; i++)
        {
            float y = .091f + i * .021f, width = Mathf.Lerp(.390f, .332f, (y - .082f) / .170f);
            for (int j = 0; j < 24; j++)
            {
                float a = Mathf.Lerp(-width, width, j / 24f), b = Mathf.Lerp(-width, width, (j + 1) / 24f);
                m.Quad(Face(new Vector2(a, y), -.039f), Face(new Vector2(b, y), -.039f),
                    Face(new Vector2(b, y + .004f), -.039f), Face(new Vector2(a, y + .004f), -.039f),
                    Vector3.forward, 3);
            }
        }
        return m;
    }

    internal static float FasciaZ(float x, float y) =>
        1.278f - .205f * Mathf.Pow(Mathf.Abs(x) / .615f, 2.6f) +
        .008f * Mathf.InverseLerp(.26f, .08f, y);

    private static Model FittedSplitter()
    {
        const int segments = 32;
        var outline = new List<Vector2>();
        for (int i = 0; i <= segments; i++)
        {
            float x = Mathf.Lerp(-.631f, .631f, i / (float)segments);
            outline.Add(new Vector2(x, FasciaZ(x, Bottom) + .025f));
        }
        for (int i = segments; i >= 0; i--)
        {
            float x = Mathf.Lerp(-.631f, .631f, i / (float)segments);
            outline.Add(new Vector2(x, FasciaZ(x, Bottom) - .055f));
        }
        var m = new Model();
        m.Prism(outline.ToArray(), new Vector3(0, Bottom - .005f, 0),
            Vector3.right, Vector3.forward, .014f, 3);
        return m;
    }

    private static void MakeFenderBlack(Mesh mesh)
    {
        var triangles = mesh.triangles;
        for (int i = 0; i < mesh.subMeshCount; i++) mesh.SetTriangles(Array.Empty<int>(), i);
        mesh.SetTriangles(triangles, 3);
    }

    private static Material FenderMaterial()
    {
        // Share the actual bumper material, not a darker approximation.
        return AssetDatabase.LoadAssetAtPath<Material>(Output + "/Peugeot Drag Graphite.mat") ??
            throw new InvalidOperationException("Missing bumper graphite material.");
    }

    private static Model Skirt(int sign, float front, float rear)
    {
        var m = new Model();
        m.Prism(new[] { new Vector2(rear, Bottom + .020f), new Vector2(front, Bottom + .020f),
            new Vector2(front, Bottom + .095f), new Vector2(rear, Bottom + .095f) },
            new Vector3(sign * .563f, 0, 0), Vector3.forward, Vector3.up, .060f);
        m.Prism(new[] { new Vector2(rear - .014f, Bottom), new Vector2(front + .014f, Bottom),
            new Vector2(front, Bottom + .031f), new Vector2(rear, Bottom + .031f) },
            new Vector3(sign * .596f, 0, 0), Vector3.forward, Vector3.up, .091f, 3);
        m.Box(new Vector3(sign * .603f, Bottom + .057f, -.40f), new Vector3(.012f, .100f, .306f), 1);
        return m;
    }

    private static Model Pipes(int sign)
    {
        var m = new Model();
        foreach (float z in PipeZ)
        {
            var end = new Vector3(sign * .655f, Bottom + .060f, z);
            var start = end - Vector3.right * sign * .15f + Vector3.forward * .036f;
            var axis = (end - start).normalized;
            m.Tube(start, end, .037f, .028f, 24, 2);
            m.Tube(end - axis * .004f, end + axis * .004f, .039f, .028f, 24, 2);
            m.Tube(start, start + axis * .002f, .0275f, 0, 24, 1);
        }
        return m;
    }

    private static Model RearBumper(CoupeSurface surface)
    {
        var m = new Model();
        Vector3 Lower(float x) => new Vector3(x * (Lip / .55f),
            .255f - .16f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.78f, 1, Mathf.Abs(x) / .55f)),
            -1.349f + .145f * Mathf.Pow(Mathf.Abs(x) / .55f, 4));
        for (int i = 0; i < 32; i++)
        {
            float a = Mathf.Lerp(-.55f, .55f, i / 32f), b = Mathf.Lerp(-.55f, .55f, (i + 1) / 32f);
            Vector3 Upper(float x)
            {
                if (!surface.Ray(new Vector3(x, .345f, -3), Vector3.forward, out var p))
                    throw new InvalidOperationException("Missing rear bumper anchor.");
                return p;
            }
            m.Quad(Upper(a), Upper(b), Lower(b), Lower(a), Vector3.back);
        }
        foreach (int sign in new[] { -1, 1 })
        {
            surface.Ray(new Vector3(sign * .55f, .345f, -3), Vector3.forward, out var anchor);
            m.Quad(anchor, Lower(sign * .55f), new Vector3(sign * .61f, .080f, -1.115f),
                new Vector3(sign * .575f, .345f, -1.115f), Vector3.right * sign);
        }
        return m;
    }

    private static Model Diffuser()
    {
        var m = new Model();
        m.Prism(new[] { new Vector2(-.65f, .065f), new Vector2(-.65f, .122f),
            new Vector2(-.52f, .122f), new Vector2(-.425f, .261f), new Vector2(.425f, .261f),
            new Vector2(.52f, .122f), new Vector2(.65f, .122f), new Vector2(.65f, .065f),
            new Vector2(.481f, .065f), new Vector2(.385f, .207f), new Vector2(-.385f, .207f),
            new Vector2(-.481f, .065f) }, new Vector3(0, 0, -1.365f), Vector3.right, Vector3.up, .047f, 3);
        m.Box(new Vector3(0, .141f, -1.330f), new Vector3(.94f, .146f, .016f), 1);
        m.Prism(new[] { new Vector2(-1.13f, .065f), new Vector2(-1.37f, .087f),
            new Vector2(-1.37f, .115f), new Vector2(-1.13f, .105f) },
            Vector3.zero, Vector3.forward, Vector3.up, .89f, 1);
        foreach (float x in new[] { -.30f, -.12f, .12f, .30f })
            m.Prism(new[] { new Vector2(-1.145f, .094f), new Vector2(-1.389f, .064f),
                new Vector2(-1.374f, .203f), new Vector2(-1.145f, .156f) },
                new Vector3(x, 0, 0), Vector3.forward, Vector3.up, .019f, 3);
        m.Prism(new[] { new Vector2(-.066f, .194f), new Vector2(.066f, .194f), new Vector2(0, .101f) },
            new Vector3(0, 0, -1.378f), Vector3.right, Vector3.up, .010f, 4);
        return m;
    }

    private static Model HatchSpoiler(CoupeSurface surface)
    {
        var m = new Model();
        // Roof-attached hatch lip with dropped end returns: no tall rally/GT wing.
        const float front = -.655f, rear = -.985f, span = .502f;
        const int segments = 16;
        // Sample the roof crown, not the steeply sloping quarter glass outboard.
        float Roof(float x) => surface.Top(Mathf.Clamp(x, -.30f, .30f), front);
        Vector3 Point(int i, int j)
        {
            float x = Mathf.Lerp(-span, span, i / (float)segments), y = Roof(x);
            Vector2[] section = { new Vector2(front + .025f, y - .008f),
                new Vector2(rear, y + .013f), new Vector2(rear - .012f, y + .043f),
                new Vector2(front, y + .029f) };
            return new Vector3(x, section[j].y, section[j].x);
        }
        for (int i = 0; i < segments; i++)
            for (int j = 0; j < 4; j++)
            {
                int k = (j + 1) % 4;
                m.Quad(Point(i, j), Point(i + 1, j), Point(i + 1, k), Point(i, k),
                    j == 0 ? Vector3.down : j == 1 ? Vector3.back : j == 2 ? Vector3.up : Vector3.forward);
            }
        foreach (int i in new[] { 0, segments })
            m.Quad(Point(i, 0), Point(i, 1), Point(i, 2), Point(i, 3), Vector3.right * (i == 0 ? -1 : 1));
        foreach (int sign in new[] { -1, 1 })
        {
            float x = sign * .486f, roof = Roof(x);
            m.Prism(new[] { new Vector2(front + .012f, roof + .012f), new Vector2(rear - .012f, roof + .043f),
                new Vector2(rear + .008f, roof - .062f), new Vector2(rear + .059f, roof - .051f) },
                new Vector3(x, 0, 0), Vector3.forward, Vector3.up, .034f);
        }
        m.Box(new Vector3(0, Roof(0) + .020f, rear - .011f), new Vector3(.275f, .015f, .008f), 4);
        return m;
    }

    [MenuItem("Tools/Chasing Horizon/Peugeot Drag Spec/Refine Saved Reference Fit")]
    public static void RefineSavedReferenceFit() => RefineSavedReferenceFit(false);

    [MenuItem("Tools/Chasing Horizon/Peugeot Drag Spec/Match Bumper Graphite and Deepen Fender Liners")]
    public static void RefitFenderLiners() => RefineSavedReferenceFit(true);

    private static void RefineSavedReferenceFit(bool fendersOnly)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Refine outside Play Mode.");
        var car = PrefabUtility.LoadPrefabContents(KitFolder + "/Peugeot Drag Spec - Inspection.prefab");
        var stock = PrefabUtility.LoadPrefabContents(PeugeotWidebodyAuthoring.Source);
        var renderedMeshes = new List<(string name, Mesh mesh)>();
        Mesh source = null, fit = null;
        try
        {
            stock.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var report = new StringBuilder();
            source = PeugeotWidebodyAuthoring.VehicleMesh(stock);
            fit = PeugeotWidebodyAuthoring.StripStockAero(source, report);
            var kit = car.transform.Find("Car body/Peugeot Reference Drag Spec Kit");
            void Replace(Model model, string name)
            {
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder + "/Meshes/" + name + ".asset");
                if (!saved) throw new InvalidOperationException("Missing baked mesh: " + name);
                var replacement = model.Mesh(name);
                ValidateMesh(replacement, report);
                EditorUtility.CopySerialized(replacement, saved); EditorUtility.SetDirty(saved);
                kit.Find(name).GetComponent<MeshFilter>().sharedMesh = saved;
                renderedMeshes.Add((name, replacement));
            }
            if (!fendersOnly)
            {
                Replace(FrontBumper(fit), "Angular Drag Front Bumper and Recessed Intake");
                Replace(FittedSplitter(), "Graphite Drag Front Splitter");
            }
            var black = FenderMaterial();
            foreach (var filter in kit.GetComponentsInChildren<MeshFilter>().Where(f => f.name.Contains("Fender")))
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder + "/Meshes/" + filter.name + ".asset");
                int sign = filter.name.StartsWith("Left") ? -1 : 1;
                var wheel = stock.transform.Find(filter.name.Contains("Front") ? "FR" : "RR");
                float radius = wheel.GetComponent<Renderer>().bounds.extents.y;
                var replacement = FenderMesh(new CoupeSurface(fit, HalfWidth), wheel.localPosition, radius, sign, filter.name);
                ValidateMesh(replacement, report);
                SycloneDragSpecValidation.ValidateClosedSolid(replacement);
                EditorUtility.CopySerialized(replacement, mesh); EditorUtility.SetDirty(mesh);
                renderedMeshes.Add((filter.name, replacement));
                filter.sharedMesh = mesh;
                var materials = filter.GetComponent<Renderer>().sharedMaterials;
                materials[3] = black; filter.GetComponent<Renderer>().sharedMaterials = materials;
                var part = PrefabUtility.LoadPrefabContents(KitFolder + "/Parts/" + filter.name + ".prefab");
                try
                {
                    part.GetComponent<Renderer>().sharedMaterials = materials;
                    PrefabUtility.SaveAsPrefabAsset(part, KitFolder + "/Parts/" + filter.name + ".prefab");
                }
                finally { PrefabUtility.UnloadPrefabContents(part); }
            }
            var assembly = PrefabUtility.LoadPrefabContents(KitFolder + "/Peugeot Drag Spec Kit.prefab");
            try
            {
                foreach (var renderer in assembly.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.Contains("Fender")))
                {
                    var materials = renderer.sharedMaterials; materials[3] = black; renderer.sharedMaterials = materials;
                }
                PrefabUtility.SaveAsPrefabAsset(assembly, KitFolder + "/Peugeot Drag Spec Kit.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(assembly); }
            ValidateFit(car, kit, report, PartCount);
            PrefabUtility.SaveAsPrefabAsset(car, KitFolder + "/Peugeot Drag Spec - Inspection.prefab");
            AssetDatabase.SaveAssets();
            // Native mesh saves may re-import an old prefab render-buffer snapshot.
            // Render the exact new geometry, not that cached GPU representation.
            foreach (var entry in renderedMeshes)
                kit.Find(entry.name).GetComponent<MeshFilter>().sharedMesh = entry.mesh;
            RenderViews(car, KitFolder + "/Previews/Peugeot Drag Spec", .48f);
            RenderFenderInspection(car);
            File.AppendAllText(KitFolder + "/README.md", "\nFender revision: shared bumper matte-graphite material, 18 mm mounting thickness and 180 mm closed inboard wheel-well returns; tyre opening retained with 12 mm radial clearance:\n" + report);
            AssetDatabase.Refresh();
            PeugeotDragSpecValidation.ValidateSavedKit();
        }
        finally
        {
            foreach (var entry in renderedMeshes) Object.DestroyImmediate(entry.mesh);
            if (source) Object.DestroyImmediate(source);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(stock); PrefabUtility.UnloadPrefabContents(car);
        }
    }

    [MenuItem("Tools/Chasing Horizon/Peugeot Drag Spec/Refresh Inspection Views")]
    public static void RefreshInspectionViews()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder + "/Peugeot Drag Spec - Inspection.prefab");
        try
        {
            var kit = car.transform.Find("Car body/Peugeot Reference Drag Spec Kit");
            foreach (var filter in kit.GetComponentsInChildren<MeshFilter>())
                filter.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder + "/Meshes/" + filter.name + ".asset");
            RenderViews(car, KitFolder + "/Previews/Peugeot Drag Spec", .48f);
            RenderFenderInspection(car);
            AssetDatabase.Refresh();
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    private static void RenderFenderInspection(GameObject car)
    {
        foreach (string view in new[] { "FrontFenderInside", "RearFenderInside", "LowFront", "LowRear" })
        {
            var preview = new PreviewRenderUtility();
            try
            {
                bool inside = view.EndsWith("Inside");
                GameObject visual;
                if (inside)
                {
                    string partName = view.StartsWith("Front") ? "Right Smooth Front Drag Fender" : "Right Smooth Rear Drag Fender";
                    var part = car.transform.Find("Car body/Peugeot Reference Drag Spec Kit/" + partName);
                    visual = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
                    visual.GetComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                    visual.GetComponent<Renderer>().sharedMaterials = part.GetComponent<Renderer>().sharedMaterials;
                }
                else visual = Object.Instantiate(car);
                preview.AddSingleGO(visual);
                var center = inside ? visual.GetComponent<Renderer>().bounds.center : new Vector3(0, .25f, 0);
                preview.camera.nearClipPlane = .01f; preview.camera.farClipPlane = 20;
                preview.camera.orthographic = true;
                preview.camera.orthographicSize = inside ? .36f : 1.12f;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.12f, .15f, .19f);
                preview.ambientColor = new Color(.5f, .5f, .5f);
                preview.lights[0].intensity = 1.5f;
                preview.lights[0].transform.rotation = Quaternion.Euler(-25, 35, 0);
                preview.lights[1].intensity = 1;
                preview.lights[1].transform.rotation = Quaternion.Euler(30, -140, 0);
                preview.camera.transform.position = inside ? center + new Vector3(-.55f, -.18f, -.42f) :
                    view == "LowFront" ? new Vector3(3, .12f, 3.9f) : new Vector3(-3, .12f, -3.9f);
                preview.camera.transform.LookAt(center);
                preview.BeginStaticPreview(new Rect(0, 0, 1280, 960));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes(KitFolder + "/Previews/Peugeot Drag Spec-" + view + ".png", texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            finally { preview.Cleanup(); }
        }
    }

    [MenuItem("Tools/Chasing Horizon/Peugeot Drag Spec/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve existing Drag Spec assets before rebuilding.");
        foreach (string folder in new[] { "Meshes", "Parts", "Previews" })
            Directory.CreateDirectory(KitFolder + "/" + folder);
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(PeugeotWidebodyAuthoring.Source);
        Mesh source = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.name = "Peugeot Drag Spec - Inspection";
            var report = new StringBuilder("# Peugeot — Drag Spec\n\nReference: Puegeot Drag Spec Kit.png.\n");
            source = PeugeotWidebodyAuthoring.VehicleMesh(car);
            fit = PeugeotWidebodyAuthoring.StripStockAero(source, report);
            var surface = new CoupeSurface(fit, HalfWidth);
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            var shell = CutShell(fit, Cuts());
            shell.name = "Peugeot Drag Spec Fitted Shell";
            SaveMesh(shell, KitFolder, report);
            var inkCuts = Cuts();
            inkCuts.Add(Limits(new Vector3(-.42f, .55f, -1.31f), new Vector3(.42f, .83f, -.995f)));
            inkCuts.Add(Limits(new Vector3(-1, -.1f, -1.36f), new Vector3(1, .28f, -1.085f)));
            foreach (var axle in new[] { front, rear })
                foreach (int sign in new[] { -1, 1 })
                    inkCuts.Add(Limits(new Vector3(sign < 0 ? -1 : .45f, -.05f, axle.z - radius - .13f),
                        new Vector3(sign < 0 ? -.45f : 1, .59f, axle.z + radius + .13f)));
            RetainOriginalInk(car, inkCuts, KitFolder, report);
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot, true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.transform.localScale = Vector3.one; body.sharedMesh = shell;
            PeugeotWidebodyAuthoring.VisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var rubber = AssetDatabase.LoadAssetAtPath<Material>(art + "Charcoal rubber.mat");
            Material ColorMaterial(string name, Color color, CarFinish finish = CarFinish.Automatic)
            {
                var mat = GarageAuthoring.PartMaterial(rubber, name, finish);
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_OutlineWidth", .0015f);
                AssetDatabase.CreateAsset(mat, Output + "/" + name + ".mat");
                return mat;
            }
            var graphite = ColorMaterial("Peugeot Drag Graphite", new Color(.235f, .225f, .25f, 1), CarFinish.Graphite);
            var red = ColorMaterial("Peugeot Drag Reflector", new Color(.9f, .018f, .012f, 1));
            var lamp = ColorMaterial("Peugeot Drag Fog Lens", new Color(.91f, .94f, .95f, 1));
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0], rubber,
                AssetDatabase.LoadAssetAtPath<Material>(art + "Cast alloy.mat"), graphite, red };
            var kit = new GameObject("Peugeot Reference Drag Spec Kit");
            kit.transform.SetParent(pivot, false);
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                var fenderMaterials = (Material[])materials.Clone(); fenderMaterials[3] = FenderMaterial();
                Fender(surface, front, radius, sign, side + " Smooth Front Drag Fender", kit.transform, fenderMaterials, report);
                Fender(surface, rear, radius, sign, side + " Smooth Rear Drag Fender", kit.transform, fenderMaterials, report);
                SavePart(Skirt(sign, front.z - radius - .085f, rear.z + radius + .085f),
                    side + " Drag Side Skirt", KitFolder, kit.transform, materials, report);
                SavePart(Pipes(sign), side + " Triple Side Exit Exhaust", KitFolder, kit.transform, materials, report);
            }
            var frontMaterials = (Material[])materials.Clone(); frontMaterials[2] = lamp;
            SavePart(FrontBumper(fit), "Angular Drag Front Bumper and Recessed Intake", KitFolder, kit.transform, frontMaterials, report);
            SavePart(FittedSplitter(), "Graphite Drag Front Splitter", KitFolder, kit.transform, materials, report);
            SavePart(PeugeotWidebodyAuthoring.PeugeotHood(surface), "Twin Louver Drag Hood", KitFolder, kit.transform, materials, report);
            SavePart(RearBumper(surface), "Painted Drag Rear Bumper", KitFolder, kit.transform, materials, report);
            SavePart(Diffuser(), "Stepped Rear Diffuser and Triangle Reflector", KitFolder, kit.transform, materials, report);
            SavePart(HatchSpoiler(surface), "Compact Paintable Hatch Spoiler", KitFolder, kit.transform, materials, report);
            ValidateFit(car, kit.transform, report, PartCount);
            PrefabUtility.SaveAsPrefabAsset(kit, KitFolder + "/Peugeot Drag Spec Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car, KitFolder + "/Peugeot Drag Spec - Inspection.prefab");
            var stock = AssetDatabase.LoadAssetAtPath<GameObject>(PeugeotWidebodyAuthoring.Source);
            var matrix = stock.transform.Find("Car body/Body").worldToLocalMatrix * stock.transform.localToWorldMatrix;
            var runtime = Object.Instantiate(shell);
            runtime.name = "Peugeot Drag Spec Garage Body";
            runtime.vertices = runtime.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            runtime.normals = runtime.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
            runtime.RecalculateBounds(); runtime.RecalculateTangents();
            AssetDatabase.CreateAsset(runtime, Output + "/" + runtime.name + ".asset");
            var definition = ScriptableObject.CreateInstance<PeugeotBodyKitDefinition>();
            definition.body = runtime; definition.bodyInk = ink;
            definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + "/Peugeot Drag Spec Kit.prefab");
            definition.wheelOffsets = new Vector3[4];
            definition.wheelScaleMultipliers = Enumerable.Repeat(Vector3.one, 4).ToArray();
            definition.exhaustOutlets = (from sign in new[] { -1, 1 } from z in PipeZ
                select new Vector3(sign * .655f, Bottom + .060f, z) +
                    new Vector3(sign * .15f, 0, -.036f).normalized * .004f).ToArray();
            definition.exhaustDirections = (from sign in new[] { -1, 1 } from z in PipeZ
                select new Vector3(sign * .15f, 0, -.036f).normalized).ToArray();
            AssetDatabase.CreateAsset(definition, ResourcePath);
            AssetDatabase.SaveAssets();
            RenderViews(car, KitFolder + "/Previews/Peugeot Drag Spec", .48f);
            RenderFenderInspection(car);
            report.AppendLine("\n14 reusable native parts. Bumper-matching matte-graphite flares with 18 mm mounting shells and 180 mm closed wheel-well returns; swept close-fitting front bumper with recessed intake and rectangular fog lamps; curved graphite splitter; twin recessed hood louvers; painted skirts with three hollow side-exit pipes per side; stepped four-fin rear diffuser and red triangle; compact roof-mounted hatch spoiler with brake strip. Factory cabin, roof scoop, glazing, lamps, wheel meshes/rims/materials/stance and physics retained.\n\nGarage > Peugeot > Customize > Body Kit > Drag Spec. Separate Factory/Widebody/Drag Spec save, eight paints, preview/cancel/apply, Track and Alpine Endless. Factory restores exact shell, ink, wheel stance and exhaust directions. No runtime mesh generation.");
            File.WriteAllText(KitFolder + "/README.md", report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            PeugeotDragSpecValidation.ValidateSavedKit();
            Debug.Log("PEUGEOT DRAG SPEC BAKE PASSED");
        }
        finally
        {
            if (source) Object.DestroyImmediate(source);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }
}
