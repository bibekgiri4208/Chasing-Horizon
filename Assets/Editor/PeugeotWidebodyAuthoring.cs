using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Explicit editor bake. The imported Peugeot, driving prefab and scenes stay untouched.
public static class PeugeotWidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Peugeot.prefab";
    public const string Output = "Assets/3D Models/Cars/Peugeot Widebody";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/PeugeotWidebody.asset";
    private const float HalfWidth = .575f, Width = .687f, Bottom = .055f;
    private const float FrontCut = 1.035f, RearCut = -1.115f, BumperTop = .345f;
    private const float FrontZ = 1.295f, RearZ = -1.345f;
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };

    internal static Mesh VehicleMesh(GameObject car)
    {
        var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(body.sharedMesh);
        var matrix = car.transform.worldToLocalMatrix * body.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static (int[] roots, Dictionary<int, Bounds> bounds) Islands(Mesh mesh)
    {
        var p = mesh.vertices;
        var weld = new Dictionary<Vector3Int, int>();
        var ids = new int[p.Length];
        for (int i = 0; i < p.Length; i++)
        {
            var key = Vector3Int.RoundToInt(p[i] * 100000);
            if (!weld.TryGetValue(key, out int id)) weld[key] = id = weld.Count;
            ids[i] = id;
        }
        var parents = Enumerable.Range(0, weld.Count).ToArray();
        int Root(int i) { while (parents[i] != i) { parents[i] = parents[parents[i]]; i = parents[i]; } return i; }
        var t = mesh.triangles;
        for (int i = 0; i < t.Length; i += 3)
        {
            parents[Root(ids[t[i+1]])] = Root(ids[t[i]]);
            parents[Root(ids[t[i+2]])] = Root(ids[t[i]]);
        }
        var roots = ids.Select(Root).ToArray();
        var bounds = new Dictionary<int, Bounds>();
        foreach (int i in t)
        {
            int id = roots[i];
            if (!bounds.TryGetValue(id, out var b)) b = new Bounds(p[i], Vector3.zero);
            b.Encapsulate(p[i]); bounds[id] = b;
        }
        return (roots, bounds);
    }

    internal static void VisualOnly(GameObject car)
    {
        foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true).Where(c => !(c is ArcadeCarController)))
            Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<ArcadeCarController>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(c);
    }

    private static void SaveFender(CoupeSurface surface, Vector3 wheel, float radius, int sign, bool rear,
        Transform parent, Material[] materials, StringBuilder report)
    {
        const int segments = 48, rows = 8;
        float opening = radius + .018f, lip = surface.halfWidth + (rear ? .112f : .096f);
        var grid = new Vector3[segments+1, rows];
        var inside = new Vector3[segments+1, rows];
        var model = new Model();
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Lerp(-24, 204, i / (float)segments) * Mathf.Deg2Rad;
            float sy = Mathf.Sin(angle), sz = Mathf.Cos(angle);
            float mountY = wheel.y + sy * (opening+.092f), mountZ = wheel.z + sz * (opening+.092f);
            float drop = 0;
            if (sy > .15f && surface.Ray(new Vector3(sign*surface.halfWidth*.82f, 3, mountZ),
                Vector3.down, out var shoulder))
            {
                float fitted = Mathf.Max(wheel.y+sy*(opening+.025f), Mathf.Min(mountY, shoulder.y-.006f));
                drop = mountY-fitted; mountY = fitted;
            }
            float stock = surface.Side(sign, mountY, mountZ, surface.halfWidth*.97f);
            for (int j = 0; j < rows; j++)
            {
                float t = j / (float)(rows-1), r = Mathf.Lerp(opening+.092f, opening-.003f, t);
                float y = wheel.y+sy*r-drop*(1-t), z = wheel.z+sz*r;
                float x = Mathf.Lerp(stock+.006f, lip, Mathf.Sin(t*Mathf.PI*.5f));
                if (surface.Ray(new Vector3(sign*3, y, z), Vector3.left*sign, out var skin) &&
                    Mathf.Abs(skin.x) > surface.halfWidth*.8f)
                    x = Mathf.Max(x, Mathf.Abs(skin.x)+.006f);
                grid[i,j] = new Vector3(sign*x, y, z);
                inside[i,j] = BodyKitFenderLinerAuthoring.InsidePoint(grid[i,j], wheel, radius, sign, t);
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows-1; j++)
            {
                model.Quad(grid[i,j], grid[i+1,j], grid[i+1,j+1], grid[i,j+1], Vector3.right*sign, j == rows-2 ? 1 : 0);
                model.Quad(inside[i,j], inside[i,j+1], inside[i+1,j+1], inside[i+1,j], Vector3.left*sign, 1);
            }
            foreach (int j in new[] { 0, rows-1 })
            {
                var radial = new Vector3(0, (grid[i,j].y+grid[i+1,j].y)*.5f-wheel.y,
                    (grid[i,j].z+grid[i+1,j].z)*.5f-wheel.z);
                model.Quad(grid[i,j], inside[i,j], inside[i+1,j], grid[i+1,j],
                    radial*(j == 0 ? 1 : -1), j == 0 ? 0 : 1);
            }
            var a = grid[i,0]+Vector3.right*sign*.002f;
            var b = grid[i+1,0]+Vector3.right*sign*.002f;
            var ra = new Vector3(0, a.y-wheel.y, a.z-wheel.z).normalized*.0025f;
            var rb = new Vector3(0, b.y-wheel.y, b.z-wheel.z).normalized*.0025f;
            model.Quad(a, b, b+rb, a+ra, Vector3.right*sign, 1);
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows-1; j++)
                model.Quad(grid[i,j], grid[i,j+1], inside[i,j+1], inside[i,j],
                    BodyKitFenderLinerAuthoring.EndNormal(i == 0 ? -24 : 204, i == 0));
        for (int bolt = 0; bolt <= 10; bolt++)
        {
            int i = Mathf.RoundToInt(segments*bolt/10f);
            var p = Vector3.Lerp(grid[i,0], grid[i,1], .6f)+Vector3.right*sign*.002f;
            model.Tube(p, p+Vector3.right*sign*.0025f, .0063f, 0, 8, 1);
            model.Tube(p+Vector3.right*sign*.002f, p+Vector3.right*sign*.005f, .0038f, 0, 6, 2);
        }
        string name = (sign < 0 ? "Left" : "Right") + (rear ? " Peugeot Rear Riveted Fender" : " Peugeot Front Riveted Fender");
        var mesh = model.Mesh(name);
        var points = mesh.vertices; var uv = mesh.uv; var normals = mesh.normals;
        var triangles = mesh.GetTriangles(0);
        var sums = new Dictionary<Vector3Int, Vector3>();
        var coat = new HashSet<int>();
        Vector3Int Key(int i) => Vector3Int.RoundToInt(points[i]*1000000);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i+1], c = triangles[i+2];
            var face = Vector3.Cross(points[b]-points[a], points[c]-points[a]);
            if (face.normalized.x*sign < .15f) continue;
            foreach (int v in new[] { a, b, c })
            {
                sums.TryGetValue(Key(v), out var sum);
                sums[Key(v)] = sum+face; coat.Add(v);
            }
        }
        // One continuous paint field and welded normals across each rounded flare.
        foreach (int v in triangles.Distinct())
            uv[v] = new Vector2(.315f+(points[v].z-wheel.z)*.025f, .685f+(points[v].y-wheel.y)*.025f);
        foreach (int v in coat) normals[v] = sums[Key(v)].normalized;
        mesh.uv = uv; mesh.normals = normals; mesh.RecalculateTangents();
        SaveMesh(mesh, KitFolder, report);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials = materials;
        var prefab = PrefabUtility.SaveAsPrefabAsset(part, KitFolder+"/Parts/"+name+".prefab");
        Object.DestroyImmediate(part);
        PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    private static List<Bounds> ReplacedPanels() => new List<Bounds> {
        Limits(new Vector3(-3, -3, FrontCut), new Vector3(3, BumperTop, 3)),
        Limits(new Vector3(-3, -3, -3), new Vector3(3, BumperTop, RearCut)),
        Limits(new Vector3(-.36f, .42f, .67f), new Vector3(.36f, .60f, 1.10f))
    };

    private static Model FrontBumper(Mesh source)
    {
        var skin = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, BumperTop, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, 3, FrontCut))
        });
        var p = skin.vertices; var uv = skin.uv;
        float low = skin.bounds.min.y;
        for (int i = 0; i < p.Length; i++)
        {
            float seam = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(FrontCut, 1.24f, p[i].z));
            float t = Mathf.InverseLerp(BumperTop, low, p[i].y)*seam;
            p[i].x += Mathf.Sign(p[i].x)*.103f*t*Mathf.InverseLerp(.25f, .55f, Mathf.Abs(p[i].x));
            p[i].y += (Bottom+.012f-low)*t;
            p[i].z += .022f*t;
        }
        var model = new Model();
        var edges = new Dictionary<string, (Vector3 a, Vector3 b, int count)>();
        var recessed = new HashSet<int>();
        string Key(Vector3 a) => Vector3Int.RoundToInt(a*100000).ToString();
        var triangles = skin.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var indices = new[] { triangles[i], triangles[i+1], triangles[i+2] };
            var center = indices.Select(k => p[k]).Aggregate(Vector3.zero, (sum, v) => sum+v)/3;
            if (center.z < 1.18f || center.y > .30f || Mathf.Abs(center.x) > .48f ||
                !indices.All(k => uv[k].y < .125f && (uv[k].x < .125f || uv[k].x >= .875f))) continue;
            foreach (int k in indices) recessed.Add(k);
            for (int j = 0; j < 3; j++)
            {
                var a = p[indices[j]]; var b = p[indices[(j+1)%3]];
                string ka = Key(a), kb = Key(b), key = string.CompareOrdinal(ka, kb) < 0 ? ka+"|"+kb : kb+"|"+ka;
                if (edges.TryGetValue(key, out var e)) edges[key] = (e.a, e.b, e.count+1);
                else edges[key] = (a, b, 1);
            }
        }
        if (recessed.Count == 0) throw new InvalidOperationException("Peugeot smiling grille was not identified.");
        foreach (int i in recessed) p[i] -= Vector3.forward*.055f;
        skin.vertices = p; skin.RecalculateNormals(); skin.RecalculateBounds();
        // Clipped import vertices can share a chart across a folded crease.
        // Re-split derived faces and repair only inconsistent shading normals.
        var repaired = CutShell(skin, new List<Bounds>());
        model.AppendMesh(repaired);
        Object.DestroyImmediate(repaired); Object.DestroyImmediate(skin);
        foreach (var e in edges.Values.Where(e => e.count == 1))
            model.Quad(e.a, e.b, e.b-Vector3.forward*.055f, e.a-Vector3.forward*.055f,
                new Vector3(0, .20f, 1.27f)-(e.a+e.b)*.5f, 1);
        foreach (int sign in new[] { -1, 1 })
        {
            // The upper tip meets the narrow stock shoulder; the lower foot
            // sweeps outward onto the splitter rather than floating beside it.
            var a = new Vector3(sign*.562f, .255f, 1.115f);
            var b = new Vector3(sign*.675f, Bottom+.013f, 1.30f);
            var c = new Vector3(sign*.638f, Bottom+.013f, 1.10f);
            var offset = Vector3.right*sign*.009f;
            model.Triangle(a, b, c, Vector3.right*sign, 1);
            model.Triangle(a-offset, c-offset, b-offset, Vector3.left*sign, 1);
            model.Quad(a, a-offset, b-offset, b, Vector3.forward, 1);
            model.Quad(b, b-offset, c-offset, c, Vector3.down, 1);
            model.Quad(c, c-offset, a-offset, a, Vector3.back, 1);
        }
        return model;
    }

    private static Model RearBumper(Mesh source)
    {
        var skin = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, BumperTop, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, RearCut), new Vector3(3, 3, 3)),
            Limits(new Vector3(-.55f, -3, -3), new Vector3(.55f, BumperTop+.001f, RearCut))
        });
        var p = skin.vertices;
        for (int i = 0; i < p.Length; i++)
        {
            float seam = Mathf.InverseLerp(RearCut, RearZ, p[i].z);
            float low = Mathf.InverseLerp(BumperTop, .10f, p[i].y)*seam;
            p[i].x += Mathf.Sign(p[i].x)*.09f*low*Mathf.InverseLerp(.25f, .55f, Mathf.Abs(p[i].x));
        }
        skin.vertices = p; skin.RecalculateNormals(); skin.RecalculateBounds();
        var model = new Model(); model.AppendMesh(skin); Object.DestroyImmediate(skin);
        var surface = new CoupeSurface(source, HalfWidth);
        Vector3 Lower(float x)
        {
            float u = Mathf.Abs(x)/.55f;
            return new Vector3(x*(.65f/.55f), .255f-.18f*Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.78f, 1, u)),
                RearZ+.012f+.14f*Mathf.Pow(u, 4));
        }
        for (int i = 0; i < 32; i++)
        {
            float a = Mathf.Lerp(-.55f, .55f, i/32f), b = Mathf.Lerp(-.55f, .55f, (i+1)/32f);
            Vector3 Upper(float x)
            {
                if (!surface.Ray(new Vector3(x, BumperTop, -3), Vector3.forward, out var anchor))
                    throw new InvalidOperationException("Missing Peugeot rear bumper seam.");
                return anchor;
            }
            model.Quad(Upper(a), Upper(b), Lower(b), Lower(a), Vector3.back);
            model.Tube(Lower(a), Lower(b), .009f, 0, 8, 1);
        }
        foreach (int sign in new[] { -1, 1 })
        {
            surface.Ray(new Vector3(sign*.55f, BumperTop, -3), Vector3.forward, out var anchor);
            model.Quad(anchor, Lower(sign*.55f), new Vector3(sign*.675f, Bottom+.02f, RearCut),
                new Vector3(sign*HalfWidth, BumperTop, RearCut), Vector3.right*sign);
        }
        // A near-face black valance with a genuinely open exhaust cutout hides
        // the pipe's root, leaving only its short polished tip visible.
        var backing = new Model();
        backing.Box(new Vector3(0, .16f, RearZ+.02f), new Vector3(1.05f, .18f, .018f), 1);
        var backingMesh = backing.Mesh("Peugeot valance work surface");
        var openBacking = CutShell(backingMesh, new List<Bounds> {
            Limits(new Vector3(-.462f, .079f, -3), new Vector3(-.348f, .193f, 3))
        });
        model.AppendMesh(openBacking, 1);
        Object.DestroyImmediate(backingMesh); Object.DestroyImmediate(openBacking);
        var center = new Vector3(-.405f, Bottom+.081f, RearZ+.0105f);
        for (int i = 0; i < 24; i++)
        {
            Vector3 Direction(int k) => new Vector3(Mathf.Cos(k*Mathf.PI/12), Mathf.Sin(k*Mathf.PI/12), 0);
            var a = Direction(i); var b = Direction(i+1);
            Vector3 Outer(Vector3 d) => center+d*(.057f/Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)));
            model.Quad(Outer(a), Outer(b), center+b*.051f, center+a*.051f, Vector3.back, 1);
        }
        return model;
    }

    private static Model SplitterRods()
    {
        var model = new Model();
        foreach (int sign in new[] { -1, 1 })
        {
            var a = new Vector3(sign*.30f, Bottom+.007f, FrontZ+.083f);
            var b = new Vector3(sign*.26f, .157f, FrontZ-.005f);
            model.Tube(a, b, .0038f, 0, 8, 2);
            model.Box(a, new Vector3(.026f, .008f, .029f), 2);
            model.Tube(b-Vector3.forward*.007f, b+Vector3.forward*.004f, .008f, 0, 8, 2);
        }
        return model;
    }

    private static Model SingleExhaust()
    {
        var model = new Model();
        var end = new Vector3(-.405f, Bottom+.081f, RearZ-.07f);
        var start = end+Vector3.forward*.18f;
        model.Tube(start, end, .048f, .038f, 24, 2);
        model.Tube(end+Vector3.forward*.006f, end-Vector3.forward*.003f, .050f, .038f, 24, 2);
        model.Tube(start, start-Vector3.forward*.003f, .037f, 0, 24, 3);
        return model;
    }

    private static Model PeugeotDiffuser()
    {
        var model = new Model();
        // The hatchback's rear tyres sit close to the bumper. Keep the entire
        // ramp and corner spats aft of them, unlike a long coupe undertray.
        model.Prism(new[] { new Vector2(RearZ+.22f, Bottom+.005f), new Vector2(RearZ-.015f, Bottom+.072f),
            new Vector2(RearZ-.035f, Bottom+.050f), new Vector2(RearZ+.22f, Bottom-.016f) },
            Vector3.zero, Vector3.forward, Vector3.up, Width*1.85f, 1);
        for (int i = -2; i <= 2; i++)
            model.Prism(new[] { new Vector2(RearZ+.20f, Bottom+.001f), new Vector2(RearZ-.02f, Bottom+.067f),
                new Vector2(RearZ-.047f, Bottom-.032f), new Vector2(RearZ+.14f, Bottom-.032f) },
                new Vector3(i*Width*.24f, 0, 0), Vector3.forward, Vector3.up, .012f, 1);
        foreach (int sign in new[] { -1, 1 })
            model.Prism(new[] { new Vector2(RearZ+.22f, Bottom+.035f), new Vector2(RearZ-.01f, Bottom+.055f),
                new Vector2(RearZ-.055f, Bottom+.015f), new Vector2(RearZ+.18f, Bottom-.01f) },
                new Vector3(sign*Width*.89f, 0, 0), Vector3.forward, Vector3.up, Width*.20f, 1);
        return model;
    }

    private static Model RallyWing(CoupeSurface surface)
    {
        var model = new Model();
        const float span = .655f, z = -.995f, y = .955f;
        // Body-colour hatch wing, not the other cars' black GT/swan-neck aero.
        model.Prism(new[] { new Vector2(z-.105f, y-.012f), new Vector2(z-.075f, y+.012f),
            new Vector2(z+.085f, y+.022f), new Vector2(z+.135f, y+.009f),
            new Vector2(z+.10f, y-.015f), new Vector2(z-.05f, y-.023f) },
            Vector3.zero, Vector3.forward, Vector3.up, span*2);
        foreach (int sign in new[] { -1, 1 })
        {
            // Deep swept end caps repeat the rounded Peugeot rally silhouette.
            model.Prism(new[] { new Vector2(z-.15f, y-.12f), new Vector2(z-.17f, y+.025f),
                new Vector2(z-.12f, y+.065f), new Vector2(z+.10f, y+.065f),
                new Vector2(z+.17f, y+.025f), new Vector2(z+.12f, y-.035f),
                new Vector2(z-.055f, y-.145f) },
                new Vector3(sign*span, 0, 0), Vector3.forward, Vector3.up, .026f);
            float x = sign*.275f, anchorZ = -.805f;
            float roof = surface.Top(x, anchorZ);
            model.Prism(new[] { new Vector2(anchorZ+.065f, roof), new Vector2(z+.055f, y-.015f),
                new Vector2(z+.005f, y-.015f), new Vector2(anchorZ-.015f, roof) },
                new Vector3(x, 0, 0), Vector3.forward, Vector3.up, .036f);
            model.Box(new Vector3(x, roof+.006f, anchorZ+.022f), new Vector3(.085f, .016f, .11f), 1);
        }
        return model;
    }

    [MenuItem("Tools/Chasing Horizon/Peugeot Widebody/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve or move the existing Peugeot bake before generating a replacement.");
        foreach (string name in new[] { "Meshes", "Parts", "Previews" }) Directory.CreateDirectory(KitFolder+"/"+name);
        Directory.CreateDirectory(Path.GetDirectoryName(ResourcePath));
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.name = "Peugeot Widebody - Inspection";
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            original = VehicleMesh(car);
            var report = new StringBuilder("# Peugeot — reference widebody\n\n");
            report.AppendLine("Reference: Peugeot Bodykit Reference Sheet.png. Peugeot-specific rounded riveted flares, smiling deep front intake, splitter and alloy stays, twin hood louvers, extended sills, rear diffuser, single left exhaust and body-colour rally hatch wing.\n");
            fit = StripStockAero(original, report);
            var surface = new CoupeSurface(fit, HalfWidth);
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot, true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.transform.localScale = Vector3.one;
            var shell = CutShell(fit, ReplacedPanels());
            shell.name = "Peugeot - fitted widebody base shell";
            SaveMesh(shell, KitFolder, report); body.sharedMesh = shell;
            var cuts = ReplacedPanels();
            cuts.Add(Limits(new Vector3(-.42f, .55f, -1.31f), new Vector3(.42f, .83f, -.995f)));
            cuts.Add(Limits(new Vector3(-1, -.1f, -1.36f), new Vector3(1, .28f, -1.085f)));
            foreach (var wheel in new[] { front, rear })
                foreach (int sign in new[] { -1, 1 })
                    cuts.Add(Limits(new Vector3(sign < 0 ? -1 : .45f, -.05f, wheel.z-radius-.12f),
                        new Vector3(sign < 0 ? -.45f : 1, .58f, wheel.z+radius+.12f)));
            RetainOriginalInk(car, cuts, KitFolder, report);
            VisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0], trim,
                AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat"), trim, trim };
            var kit = new GameObject("Peugeot Reference Widebody Kit");
            kit.transform.SetParent(pivot, false);
            foreach (int sign in new[] { -1, 1 })
            {
                SaveFender(surface, front, radius, sign, false, kit.transform, materials, report);
                SaveFender(surface, rear, radius, sign, true, kit.transform, materials, report);
                SavePart(SideSkirt(surface, sign, front.z-radius-.035f, rear.z+radius+.035f, Bottom),
                    (sign < 0 ? "Left" : "Right")+" Peugeot Extended Side Skirt", KitFolder, kit.transform, materials, report);
            }
            SavePart(FrontBumper(fit), "Peugeot Smiling Intake Front Bumper", KitFolder, kit.transform, materials, report);
            SavePart(FrontSplitter(Width+.018f, FrontZ, Bottom), "Peugeot Front Splitter", KitFolder, kit.transform, materials, report);
            SavePart(SplitterRods(), "Peugeot Alloy Splitter Rods", KitFolder, kit.transform, materials, report);
            SavePart(PeugeotHood(surface),
                "Peugeot Twin Louver Vented Hood", KitFolder, kit.transform, materials, report);
            SavePart(RearBumper(fit), "Peugeot Rear Bumper and Diffuser Surround", KitFolder, kit.transform, materials, report);
            SavePart(PeugeotDiffuser(), "Peugeot Five Fin Rear Diffuser", KitFolder, kit.transform, materials, report);
            SavePart(SingleExhaust(), "Peugeot Single Hollow Exhaust", KitFolder, kit.transform, materials, report);
            SavePart(RallyWing(surface), "Peugeot Rally Style Hatch Wing", KitFolder, kit.transform, materials, report);
            foreach (string name in Wheels)
            {
                var wheel = car.transform.Find(name);
                wheel.localScale = Vector3.Scale(wheel.localScale, new Vector3(1.10f, 1, 1));
                var b = wheel.GetComponent<Renderer>().bounds;
                float sign = Mathf.Sign(wheel.localPosition.x), outer = sign > 0 ? b.max.x : -b.min.x;
                wheel.localPosition += Vector3.right*sign*(HalfWidth+(name[0] == 'F' ? .096f : .112f)-.014f-outer);
            }
            try { ValidateFit(car, kit.transform, report, 14); }
            catch { RenderViews(car, KitFolder+"/Previews/Peugeot Widebody", .48f); throw; }
            PrefabUtility.SaveAsPrefabAsset(kit, KitFolder+"/Peugeot Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car, KitFolder+"/Peugeot Widebody - Inspection.prefab");
            Connect(car, shell);
            RenderViews(car, KitFolder+"/Previews/Peugeot Widebody", .48f);
            report.AppendLine("\n14 separately reusable native parts. Original headlights, brake lenses, cabin/glass, roof scoop and hatch retained. All eight paints work; rubber, ducts and alloy hardware stay fixed. Visual stance only; no source, scene, collision, suspension or handling edits. No runtime mesh generation.\n\nGarage > Peugeot > Customize > Body Kit > Riveted Widebody. Factory restores exact stock body, ink, stance and exhaust outlets.");
            File.WriteAllText(KitFolder+"/README.md", report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            ValidateSavedKit();
            Debug.Log("PEUGEOT WIDEBODY BAKE PASSED");
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    internal static Mesh StripStockAero(Mesh source, StringBuilder report)
    {
        var islands = Islands(source);
        var removed = new HashSet<int>(islands.bounds.Where(p =>
            (p.Value.max.y < .28f && p.Value.max.z < -1.10f && p.Value.size.x < .15f) ||
            (p.Value.min.y > .55f && p.Value.max.z < -.995f && p.Value.size.x > .7f)).Select(p => p.Key));
        if (removed.Count != 5) throw new InvalidOperationException("Expected factory wing, twin tips, exhaust housing and tow loop.");
        var mesh = Object.Instantiate(source);
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var input = source.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
                if (!removed.Contains(islands.roots[input[i]]))
                    kept.AddRange(new[] { input[i], input[i+1], input[i+2] });
            mesh.SetTriangles(kept, s);
        }
        report.AppendLine("- Replaced "+removed.Count+" disconnected factory wing/exhaust/aero islands on derived art only.");
        return mesh;
    }

    internal static Model PeugeotHood(CoupeSurface original)
    {
        // Rebuild only the rectangular replaced skin, fairing out the old central
        // scoop so the new hood has the reference's TWO vents, not three.
        var skin = new Model();
        const int columns = 24, rows = 32;
        Vector3 Point(int i, int j)
        {
            float x = Mathf.Lerp(-.36f, .36f, i/(float)columns), z = Mathf.Lerp(.67f, 1.10f, j/(float)rows);
            float y = original.Top(x, z);
            if (Mathf.Abs(x) < .20f && z > .82f && z < 1.075f)
            {
                float fair = Mathf.Lerp(original.Top(-.22f, z), original.Top(.22f, z), (x+.22f)/.44f);
                y = fair;
            }
            return new Vector3(x, y, z);
        }
        for (int i = 0; i < columns; i++)
            for (int j = 0; j < rows; j++)
                skin.Quad(Point(i,j), Point(i+1,j), Point(i+1,j+1), Point(i,j+1), Vector3.up);
        var mesh = skin.Mesh("Peugeot faired hood work surface");
        try
        {
            var p = mesh.vertices; var n = mesh.normals;
            var sums = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(int i) => Vector3Int.RoundToInt(p[i]*1000000);
            for (int i = 0; i < p.Length; i++)
            {
                sums.TryGetValue(Key(i), out var sum); sums[Key(i)] = sum+n[i];
            }
            for (int i = 0; i < p.Length; i++) n[i] = sums[Key(i)].normalized;
            mesh.normals = n;
            mesh.uv = p.Select(v => new Vector2(.315f+v.x*.025f, .685f+v.z*.025f)).ToArray();
            mesh.RecalculateTangents();
            return VentedHood(new CoupeSurface(mesh, HalfWidth), mesh, .36f, .67f, 1.10f, .42f, .60f, .10f, .82f);
        }
        finally { Object.DestroyImmediate(mesh); }
    }

    private static void Connect(GameObject fitted, Mesh shell)
    {
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var stockBody = stock.transform.Find("Car body/Body");
        var mesh = Object.Instantiate(shell);
        mesh.name = "Peugeot - garage fitted body";
        var matrix = stockBody.worldToLocalMatrix * stock.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh, Output + "/" + mesh.name + ".asset");
        var definition = ScriptableObject.CreateInstance<PeugeotBodyKitDefinition>();
        definition.body = mesh;
        definition.bodyInk = fitted.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + "/Peugeot Widebody Kit.prefab");
        definition.wheelOffsets = new Vector3[4]; definition.wheelScaleMultipliers = new Vector3[4];
        for (int i = 0; i < Wheels.Length; i++)
        {
            var a = stock.transform.Find(Wheels[i]); var b = fitted.transform.Find(Wheels[i]);
            definition.wheelOffsets[i] = b.localPosition - a.localPosition;
            definition.wheelScaleMultipliers[i] = new Vector3(b.localScale.x / a.localScale.x,
                b.localScale.y / a.localScale.y, b.localScale.z / a.localScale.z);
        }
        var exhaust = fitted.transform.Find("Car body/Peugeot Reference Widebody Kit/Peugeot Single Hollow Exhaust")
            .GetComponent<MeshFilter>().sharedMesh;
        var mouth = exhaust.vertices.Where(p => Mathf.Abs(p.z - exhaust.bounds.min.z) < .0001f).ToArray();
        definition.exhaustOutlets = new[] { new Vector3((mouth.Min(p => p.x) + mouth.Max(p => p.x)) * .5f,
            (mouth.Min(p => p.y) + mouth.Max(p => p.y)) * .5f, exhaust.bounds.min.z) };
        AssetDatabase.CreateAsset(definition, ResourcePath);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Chasing Horizon/Peugeot Widebody/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder + "/Peugeot Widebody - Inspection.prefab");
        try
        {
            var kit = car.transform.Find("Car body/Peugeot Reference Widebody Kit");
            if (!kit || car.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                car.GetComponentsInChildren<Collider>(true).Length != 0 || car.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                throw new InvalidOperationException("Inspection assembly must be visual-only.");
            var report = new StringBuilder();
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                ValidateMesh(f.sharedMesh, report);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)) ||
                    !AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + "/Parts/" + f.name + ".prefab") ||
                    f.GetComponent<Renderer>().sharedMaterials.Any(m => !m || !m.shader || m.shader.name.Contains("Error")))
                    throw new InvalidOperationException("Invalid persistent part: " + f.name);
                if (f.name.Contains("Fender")) ValidateFenderSurface(f.sharedMesh, f.name.StartsWith("Left") ? -1 : 1);
            }
            ValidateFit(car, kit, report, 14);
            var definition = AssetDatabase.LoadAssetAtPath<PeugeotBodyKitDefinition>(ResourcePath);
            if (!definition || !definition.body || !definition.bodyInk || !definition.kitPrefab ||
                definition.exhaustOutlets.Length != 1)
                throw new InvalidOperationException("Missing Peugeot garage definition.");
            foreach (string view in new[] { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" })
                if (!File.Exists(KitFolder + "/Previews/Peugeot Widebody-" + view + ".png"))
                    throw new InvalidOperationException("Missing view: " + view);
            File.WriteAllText("Library/PeugeotWidebodyValidation.result",
                "PASS: 14 persistent parts; mesh channels; materials; tyre/road fit; garage definition; six previews.\n" + report);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    private static void ValidateFenderSurface(Mesh mesh, int sign)
    {
        var points = mesh.vertices; var uv = mesh.uv; var normals = mesh.normals;
        var weldUV = new Dictionary<Vector3Int, Vector2>();
        var weldNormal = new Dictionary<Vector3Int, Vector3>();
        var t = mesh.GetTriangles(0);
        for (int i = 0; i < t.Length; i += 3)
        {
            var face = Vector3.Cross(points[t[i+1]]-points[t[i]], points[t[i+2]]-points[t[i]]).normalized;
            for (int k = 0; k < 3; k++)
            {
                int v = t[i+k];
                var key = Vector3Int.RoundToInt(points[v]*1000000);
                if (weldUV.TryGetValue(key, out var coordinate) && Vector2.Distance(coordinate, uv[v]) > .00001f)
                    throw new InvalidOperationException(mesh.name+": discontinuous paint UVs.");
                weldUV[key] = uv[v];
                if (face.x*sign < .15f) continue;
                if (weldNormal.TryGetValue(key, out var normal) && Vector3.Distance(normal, normals[v]) > .00001f)
                    throw new InvalidOperationException(mesh.name+": split rounded-panel normals.");
                weldNormal[key] = normals[v];
            }
        }
    }

    [MenuItem("Tools/Chasing Horizon/Peugeot Widebody/Inspect Source")]
    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh mesh = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var report = new StringBuilder();
            foreach (var f in car.GetComponentsInChildren<MeshFilter>(true))
                report.AppendLine(f.name + " | " + f.GetComponent<Renderer>().bounds);
            foreach (string name in Wheels)
                report.AppendLine(name + " axle: " + car.transform.Find(name).localPosition.ToString("F5"));
            mesh = VehicleMesh(car);
            foreach (var pair in Islands(mesh).bounds)
                report.AppendLine(pair.Key + " | " + pair.Value.min.ToString("F5") + " / " + pair.Value.max.ToString("F5"));
            var surface = new CoupeSurface(mesh, .55f);
            foreach (float z in new[] { -.95f, -.8f, -.65f, .35f, .5f, .65f, .8f, .95f, 1.1f })
                report.AppendLine("Top " + z + ": " + surface.Top(0, z));
            File.WriteAllText("Library/PeugeotSource.txt", report.ToString());
            var obj = new StringBuilder();
            foreach (var p in mesh.vertices) obj.AppendLine(FormattableString.Invariant($"v {p.x:R} {p.y:R} {p.z:R}"));
            var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3) obj.AppendLine($"f {t[i]+1} {t[i+1]+1} {t[i+2]+1}");
            File.WriteAllText("Library/PeugeotSource.obj", obj.ToString());
            VisualOnly(car);
            RenderViews(car, "Library/PeugeotSource", .48f);
        }
        finally
        {
            if (mesh) Object.DestroyImmediate(mesh);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }
}
