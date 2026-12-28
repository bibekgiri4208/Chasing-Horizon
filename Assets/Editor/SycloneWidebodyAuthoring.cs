using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Bake native art once; neither the imported truck nor its driving setup is modified.
public static class SycloneWidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Syclone.prefab";
    public const string Output = "Assets/3D Models/Cars/Syclone Widebody";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/SycloneWidebody.asset";
    private const float HalfWidth = .55f, Width = .662f, Bottom = .055f;
    private const float FrontCut = 1.16f, RearCut = -1.12f, BumperTop = .335f;
    private const float FrontZ = 1.385f, RearZ = -1.415f;
    private const float WingUprightThickness = .060f, WingBraceRadius = .014f;
    private const string WingName = "Syclone Cross Braced Swan Neck GT Wing";
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };

    internal static Mesh VehicleMesh(GameObject car)
    {
        var filter = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(filter.sharedMesh);
        var matrix = car.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds();
        return mesh;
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

    internal static void Views(GameObject car, string prefix, bool supportAngles = false)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var visual = Object.Instantiate(car);
            VisualOnly(visual);
            visual.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            preview.AddSingleGO(visual);
            preview.cameraFieldOfView = 27;
            preview.camera.nearClipPlane = .05f; preview.camera.farClipPlane = 30;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.12f, .15f, .19f);
            preview.ambientColor = new Color(.46f, .48f, .53f);
            preview.lights[0].intensity = 1.4f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40, -35, 0);
            preview.lights[1].intensity = .65f;
            preview.lights[1].transform.rotation = Quaternion.Euler(25, 140, 0);
            var positions = new[] { new Vector3(3.45f, 1.7f, 4.8f), new Vector3(-3.45f, 1.65f, -4.8f),
                new Vector3(5, .43f, 0), new Vector3(0, .43f, 5), new Vector3(0, .43f, -5), new Vector3(0, 6, .001f) };
            string[] names = { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" };
            if (supportAngles)
            {
                positions = positions.Concat(new[] { new Vector3(-3.4f, .82f, -4.8f), new Vector3(3.4f, .82f, -4.8f) }).ToArray();
                names = names.Concat(new[] { "RearLowLeft", "RearLowRight" }).ToArray();
            }
            for (int i = 0; i < positions.Length; i++)
            {
                preview.camera.transform.position = positions[i];
                preview.camera.transform.LookAt(new Vector3(0, .43f, 0));
                preview.camera.orthographic = i >= 2 && i < 6;
                preview.camera.orthographicSize = i == 2 ? 1.25f : i == 5 ? 1.72f : .72f;
                preview.BeginStaticPreview(new Rect(0, 0, 1280, 960));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes(prefix + "-" + names[i] + ".png", texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
        }
        finally { preview.Cleanup(); }
    }

    // Geometric islands identify the factory exhaust without touching adjoining sheet metal.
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
            parents[Root(ids[t[i + 1]])] = Root(ids[t[i]]);
            parents[Root(ids[t[i + 2]])] = Root(ids[t[i]]);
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

    internal static Mesh StripExhaust(Mesh source)
    {
        var islands = Islands(source);
        var removed = new HashSet<int>(islands.bounds.Where(p => p.Value.max.y < .28f &&
            p.Value.min.z < -1.30f && p.Value.max.z < -1 && p.Value.size.x < .05f).Select(p => p.Key));
        if (removed.Count != 2) throw new InvalidOperationException("Expected two factory exhaust islands.");
        var mesh = Object.Instantiate(source);
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var input = source.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
                if (!removed.Contains(islands.roots[input[i]]))
                    kept.AddRange(new[] { input[i], input[i + 1], input[i + 2] });
            mesh.SetTriangles(kept, s);
        }
        return mesh;
    }

    private static List<Bounds> ReplacedPanels() => new List<Bounds> {
        Limits(new Vector3(-3, -3, FrontCut), new Vector3(3, BumperTop, 3)),
        Limits(new Vector3(-3, -3, -3), new Vector3(3, BumperTop, RearCut)),
        Limits(new Vector3(-.34f, .55f, .74f), new Vector3(.34f, .66f, 1.20f))
    };

    internal static Model Bumper(Mesh source, bool rear)
    {
        float cut = rear ? RearCut : FrontCut;
        var skin = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, BumperTop, -3), new Vector3(3, 3, 3)),
            rear ? Limits(new Vector3(-3, -3, cut), new Vector3(3, 3, 3)) :
                Limits(new Vector3(-3, -3, -3), new Vector3(3, 3, cut))
        });
        var points = skin.vertices;
        float low = skin.bounds.min.y;
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i];
            float t = Mathf.InverseLerp(BumperTop, low, p.y);
            float seam = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(cut, rear ? RearZ : FrontZ, p.z));
            p.x += Mathf.Sign(p.x) * .105f * t * seam * Mathf.InverseLerp(.25f, .50f, Mathf.Abs(p.x));
            p.y += (Bottom + .018f - low) * t * seam;
            points[i] = p;
        }
        skin.vertices = points; skin.RecalculateNormals(); skin.RecalculateBounds();
        var model = new Model();
        if (rear)
        {
            var open = CutShell(skin, new List<Bounds> {
                Limits(new Vector3(-Width*.79f, -3, -3), new Vector3(Width*.79f, Bottom+.145f, RearCut))
            });
            model.AppendMesh(open); Object.DestroyImmediate(open);
            model.Box(new Vector3(0, Bottom+.15f, RearZ), new Vector3(Width*1.65f, .028f, .045f), 3);
            foreach (int sign in new[] { -1, 1 })
                model.Prism(new[] { new Vector2(RearZ+.375f, Bottom+.14f), new Vector2(RearZ-.025f, Bottom+.13f),
                    new Vector2(RearZ-.045f, Bottom+.015f), new Vector2(RearZ+.35f, Bottom+.005f) },
                    new Vector3(sign*(Width-.06f), 0, 0), Vector3.forward, Vector3.up, .10f, 3);
        }
        else
        {
            // Retain the Syclone's amber markers and square fog lamps in the derived fascia.
            model.AppendMesh(skin);
            foreach (int sign in new[] { -1, 1 })
                model.Prism(new[] { new Vector2(FrontCut, Bottom), new Vector2(FrontZ+.03f, Bottom),
                    new Vector2(FrontZ-.02f, Bottom+.055f), new Vector2(FrontCut, Bottom+.10f) },
                    new Vector3(sign*(Width-.065f), 0, 0), Vector3.forward, Vector3.up, .11f, 3);
        }
        Object.DestroyImmediate(skin);
        return model;
    }

    internal static Model SplitterRods()
    {
        var model = new Model();
        foreach (int sign in new[] { -1, 1 })
        {
            var a = new Vector3(sign*.285f, Bottom+.012f, FrontZ+.082f);
            var b = new Vector3(sign*.245f, Bottom+.15f, FrontZ-.016f);
            model.Tube(a, b, .0038f, 0, 8, 2);
            model.Box(a, new Vector3(.025f, .009f, .03f), 2);
            model.Tube(b-Vector3.forward*.007f, b+Vector3.forward*.005f, .009f, 0, 8, 2);
        }
        return model;
    }

    private static Model TwinExhaust()
    {
        var model = new Model();
        foreach (float x in new[] { -.39f, -.30f })
        {
            var end = new Vector3(x, Bottom+.082f, RearZ-.065f);
            var start = end+Vector3.forward*.17f;
            model.Tube(start, end, .035f, .028f, 16, 2);
            model.Tube(end+Vector3.forward*.007f, end-Vector3.forward*.003f, .037f, .028f, 16, 2);
            model.Tube(start, start-Vector3.forward*.003f, .027f, 0, 16, 4);
        }
        return model;
    }

    private static Model BedWing(CoupeSurface surface)
    {
        var model = new Model();
        const float span = .715f, z = -1.17f, y = .985f;
        // Cambered blade and forward-facing swept endplates.
        model.Prism(new[] { new Vector2(z-.125f, y-.008f), new Vector2(z-.10f, y+.02f),
            new Vector2(z+.015f, y+.032f), new Vector2(z+.13f, y+.018f),
            new Vector2(z+.105f, y-.012f), new Vector2(z-.07f, y-.02f) },
            Vector3.zero, Vector3.forward, Vector3.up, span*2, 1);
        foreach (int sign in new[] { -1, 1 })
        {
            model.Prism(new[] { new Vector2(z-.16f, y-.06f), new Vector2(z+.12f, y-.09f),
                new Vector2(z+.17f, y+.075f), new Vector2(z+.11f, y+.10f), new Vector2(z-.14f, y+.055f) },
                new Vector3(sign*span, 0, 0), Vector3.forward, Vector3.up, .014f, 1);
            float x = sign*.365f, deck = surface.Top(x, z+.04f);
            // Closed, box-section swan necks: substantial across the car as well
            // as in profile, so rear/oblique views never reduce them to thin plates.
            WingUpright(model, new[] { new Vector2(z+.16f, deck), new Vector2(z+.04f, y+.065f),
                new Vector2(z-.045f, y+.065f), new Vector2(z-.065f, y+.028f),
                new Vector2(z-.025f, y+.028f), new Vector2(z-.015f, y+.04f),
                new Vector2(z+.005f, y+.04f), new Vector2(z+.085f, deck) },
                x);
            model.Box(new Vector3(x, deck+.008f, z+.12f), new Vector3(.10f, .018f, .18f), 1);
            foreach (float dz in new[] { .06f, .18f })
                foreach (float dx in new[] { -.03f, .03f })
                    model.Tube(new Vector3(x+dx, deck+.017f, z+dz),
                        new Vector3(x+dx, deck+.022f, z+dz), .005f, 0, 6, 2);
            foreach (float dz in new[] { -.10f, .10f })
                model.Tube(new Vector3(sign*(span+.008f), y+.03f, z+dz),
                    new Vector3(sign*(span+.011f), y+.03f, z+dz), .005f, 0, 6, 2);
        }
        model.Tube(new Vector3(-.365f, .70f, z+.13f), new Vector3(.365f, .94f, z+.065f), WingBraceRadius, 0, 8, 1);
        model.Tube(new Vector3(.365f, .70f, z+.13f), new Vector3(-.365f, .94f, z+.065f), WingBraceRadius, 0, 8, 1);
        return model;
    }

    private static void WingUpright(Model model, Vector2[] profile, float x)
    {
        // The hooked profile is concave. Use each edge's true outward direction,
        // not a centroid-based normal that can turn the inside hook faces inward.
        float Cross(Vector2 a, Vector2 b) => a.x*b.y-a.y*b.x;
        float area = Enumerable.Range(0, profile.Length).Sum(i => Cross(profile[i], profile[(i+1)%profile.Length]));
        var a = profile.Select(p => new Vector3(x-WingUprightThickness*.5f, p.y, p.x)).ToArray();
        var b = a.Select(p => p+Vector3.right*WingUprightThickness).ToArray();
        var remaining = Enumerable.Range(0, profile.Length).ToList();
        if (area < 0) remaining.Reverse();
        while (remaining.Count > 2)
        {
            bool clipped = false;
            for (int j = 0; j < remaining.Count; j++)
            {
                int previous = remaining[(j+remaining.Count-1)%remaining.Count],
                    current = remaining[j], next = remaining[(j+1)%remaining.Count];
                if (Cross(profile[current]-profile[previous], profile[next]-profile[current]) <= 1e-9f) continue;
                bool Inside(int k) => Cross(profile[current]-profile[previous], profile[k]-profile[previous]) >= -1e-9f &&
                    Cross(profile[next]-profile[current], profile[k]-profile[current]) >= -1e-9f &&
                    Cross(profile[previous]-profile[next], profile[k]-profile[next]) >= -1e-9f;
                if (remaining.Any(k => k != previous && k != current && k != next && Inside(k))) continue;
                model.Triangle(a[previous], a[current], a[next], Vector3.left, 1);
                model.Triangle(b[previous], b[current], b[next], Vector3.right, 1);
                remaining.RemoveAt(j); clipped = true; break;
            }
            if (!clipped) throw new InvalidOperationException("Could not triangulate closed wing upright.");
        }
        for (int i = 0; i < profile.Length; i++)
        {
            int j = (i+1)%profile.Length;
            var edge = profile[j]-profile[i];
            var outward = (Vector3.forward*edge.y-Vector3.up*edge.x)*Mathf.Sign(area);
            model.Quad(a[i], b[i], b[j], a[j], outward, 1);
        }
    }

    internal static void ValidateWingSupports(Mesh mesh)
    {
        var surface = new CoupeSurface(mesh, .715f);
        foreach (int sign in new[] { -1, 1 })
        {
            float x = sign*.365f;
            if (!surface.Ray(new Vector3(x-.15f, .80f, -1.09f), Vector3.right, out var left) ||
                !surface.Ray(new Vector3(x+.15f, .80f, -1.09f), Vector3.left, out var right) ||
                Mathf.Abs(right.x-left.x-WingUprightThickness) > .0001f)
                throw new InvalidOperationException("Wing upright must retain 60 mm of actual closed-section width.");
            if (!surface.Ray(new Vector3(x, .80f, -2), Vector3.forward, out var rear) ||
                !surface.Ray(new Vector3(x, .80f, 0), Vector3.back, out var front) || front.z-rear.z < .05f)
                throw new InvalidOperationException("Wing upright is missing its front/rear depth.");
            // Quarter-span avoids the intersection of the two diagonal tubes.
            if (!surface.Ray(new Vector3(sign*.1825f, .76f, -2), Vector3.forward, out rear) ||
                !surface.Ray(new Vector3(sign*.1825f, .76f, 0), Vector3.back, out front) || front.z-rear.z < .024f)
                throw new InvalidOperationException("Wing cross-braces must remain solid 28 mm tubes.");
        }
        var points = mesh.vertices;
        var triangles = mesh.triangles;
        var edges = new Dictionary<string, (int count, int direction)>();
        string Key(Vector3 p) => Vector3Int.RoundToInt(p*100000).ToString();
        for (int i = 0; i < triangles.Length; i += 3)
            for (int j = 0; j < 3; j++)
            {
                string a = Key(points[triangles[i+j]]), b = Key(points[triangles[i+(j+1)%3]]);
                bool forward = string.CompareOrdinal(a, b) < 0;
                string key = forward ? a+"|"+b : b+"|"+a;
                edges.TryGetValue(key, out var edge);
                edges[key] = (edge.count+1, edge.direction+(forward ? 1 : -1));
            }
        if (edges.Values.Any(e => e.count != 2 || e.direction != 0))
            throw new InvalidOperationException("Wing must have closed, consistently wound solids, not one-sided support faces: "+
                string.Join("; ", edges.Where(e => e.Value.count != 2 || e.Value.direction != 0).Take(4)));
    }

    [MenuItem("Tools/Chasing Horizon/Syclone Widebody/Repair Wing Support Thickness")]
    public static void RepairWingSupports()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Repair outside Play Mode.");
        string path = KitFolder+"/Meshes/"+WingName+".asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!saved) throw new InvalidOperationException("Bake the Syclone kit before repairing its wing.");
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/Syclone Widebody - Inspection.prefab");
        Mesh replacement = null, shell = null;
        try
        {
            shell = VehicleMesh(car);
            replacement = BedWing(new CoupeSurface(shell, HalfWidth)).Mesh(WingName);
            var report = new StringBuilder();
            ValidateMesh(replacement, report);
            ValidateWingSupports(replacement);
            // Update the existing native mesh in place. All part, kit, inspection
            // and Resources references (and the user's saved selection) stay valid.
            EditorUtility.CopySerialized(replacement, saved);
            EditorUtility.SetDirty(saved);
            AssetDatabase.SaveAssets();
            // Already-loaded prefab contents may still hold the old imported
            // mesh object until the next refresh. Render the replacement now.
            car.transform.Find("Car body/Syclone Reference Widebody Kit/"+WingName)
                .GetComponent<MeshFilter>().sharedMesh = saved;
            Views(car, KitFolder+"/Previews/Syclone Widebody", true);
            AssetDatabase.Refresh();
            File.WriteAllText("Library/SycloneWingSupportsValidation.result",
                "PASS: 60 mm closed-section swan-neck uprights; 28 mm solid cross-braces; closed/wound surfaces; original mesh GUID and prefab references retained.\n"+report);
        }
        finally
        {
            if (replacement) Object.DestroyImmediate(replacement);
            if (shell) Object.DestroyImmediate(shell);
            PrefabUtility.UnloadPrefabContents(car);
        }
        ValidateSavedKit();
    }

    private static void FixedPart(Model model, string name, Transform parent, Material[] materials, StringBuilder report)
    {
        // Slot zero remains exclusively paintable hood/coachwork; graphite never changes with paint.
        var mesh = model.Mesh(name);
        mesh.SetTriangles(mesh.GetTriangles(3).Concat(mesh.GetTriangles(0)).ToArray(), 3);
        mesh.SetTriangles(Array.Empty<int>(), 0);
        SaveMesh(mesh, KitFolder, report);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials = materials;
        var prefab = PrefabUtility.SaveAsPrefabAsset(part, KitFolder+"/Parts/"+name+".prefab");
        Object.DestroyImmediate(part);
        PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    private static void RetainInk(GameObject car, List<Bounds> cuts, StringBuilder report)
    {
        var filter = car.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>();
        var source = filter.sharedMesh; var p = source.vertices; var t = source.triangles;
        var matrix = car.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        var kept = new List<int>();
        for (int i = 0; i < t.Length; i += 6)
        {
            var a = matrix.MultiplyPoint3x4(p[t[i]]);
            var b = matrix.MultiplyPoint3x4(p[t[i+2]]);
            if (cuts.Any(box => box.Contains(a) || box.Contains(b) || box.Contains((a+b)*.5f))) continue;
            for (int j = 0; j < 6; j++) kept.Add(t[i+j]);
        }
        var mesh = Object.Instantiate(source);
        mesh.name = "Syclone - retained original panel ink";
        mesh.SetTriangles(kept, 0);
        AssetDatabase.CreateAsset(mesh, KitFolder+"/Meshes/"+mesh.name+".asset");
        filter.sharedMesh = mesh;
        report.AppendLine("- Retained original cab, door, lamp, bed and tailgate ink outside replaced panels.");
    }

    private static void Connect(GameObject fitted, Mesh shell)
    {
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var stockBody = stock.transform.Find("Car body/Body");
        var mesh = Object.Instantiate(shell);
        mesh.name = "Syclone - garage fitted body";
        var matrix = stockBody.worldToLocalMatrix*stock.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh, Output+"/"+mesh.name+".asset");
        var definition = ScriptableObject.CreateInstance<SycloneBodyKitDefinition>();
        definition.body = mesh;
        definition.bodyInk = fitted.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Syclone Widebody Kit.prefab");
        definition.wheelOffsets = new Vector3[4]; definition.wheelScaleMultipliers = new Vector3[4];
        for (int i = 0; i < Wheels.Length; i++)
        {
            var a = stock.transform.Find(Wheels[i]); var b = fitted.transform.Find(Wheels[i]);
            definition.wheelOffsets[i] = b.localPosition-a.localPosition;
            definition.wheelScaleMultipliers[i] = new Vector3(b.localScale.x/a.localScale.x,
                b.localScale.y/a.localScale.y, b.localScale.z/a.localScale.z);
        }
        definition.exhaustOutlets = new[] { -.39f, -.30f }
            .Select(x => new Vector3(x, Bottom+.082f, RearZ-.068f)).ToArray();
        AssetDatabase.CreateAsset(definition, ResourcePath);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Chasing Horizon/Syclone Widebody/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve or move the existing Syclone kit before baking a replacement.");
        foreach (string name in new[] { "Meshes", "Parts", "Previews" }) Directory.CreateDirectory(KitFolder+"/"+name);
        Directory.CreateDirectory(Path.GetDirectoryName(ResourcePath));
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.name = "Syclone Widebody - Inspection";
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            original = VehicleMesh(car);
            fit = StripExhaust(original);
            var surface = new CoupeSurface(fit, HalfWidth);
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            var report = new StringBuilder("# Syclone — reference widebody\n\n");
            report.AppendLine("Reference: Syclone Bodykit Reference Sheet.png. Truck-specific graphite riveted arches, square-lamp fascia, splitter with alloy rods, twin recessed hood louvers, extended sills, five-fin diffuser, dual left exhausts and cross-braced bed-mounted swan-neck GT wing. Original two-tone coachwork, cab, grille, lamps and bed retained.\n");
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot, true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.transform.localScale = Vector3.one;
            var shell = CutShell(fit, ReplacedPanels());
            shell.name = "Syclone - fitted widebody base shell";
            SaveMesh(shell, KitFolder, report);
            body.sharedMesh = shell;
            var cuts = ReplacedPanels();
            foreach (var wheel in new[] { front, rear })
                foreach (int sign in new[] { -1, 1 })
                    cuts.Add(Limits(new Vector3(sign < 0 ? -1 : .44f, -.05f, wheel.z-radius-.12f),
                        new Vector3(sign < 0 ? -.44f : 1, .54f, wheel.z+radius+.12f)));
            RetainInk(car, cuts, report);
            VisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            var graphite = GarageAuthoring.PartMaterial(trim, "Syclone graphite aero", CarFinish.Graphite);
            graphite.SetColor("_BaseColor", new Color(.27f, .255f, .29f, 1));
            graphite.SetFloat("_OutlineWidth", .0025f);
            AssetDatabase.CreateAsset(graphite, Output+"/Syclone graphite aero.mat");
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0], trim,
                AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat"), graphite, trim };
            var kit = new GameObject("Syclone Reference Widebody Kit");
            kit.transform.SetParent(pivot, false);
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                FixedPart(Fender(surface, front, radius, sign, false), side+" Syclone Front Riveted Fender", kit.transform, materials, report);
                FixedPart(Fender(surface, rear, radius, sign, true), side+" Syclone Rear Riveted Fender", kit.transform, materials, report);
                FixedPart(SideSkirt(surface, sign, front.z-radius-.045f, rear.z+radius+.045f, Bottom),
                    side+" Syclone Extended Side Skirt", kit.transform, materials, report);
            }
            SavePart(Bumper(fit, false), "Syclone Square Lamp Front Bumper", KitFolder, kit.transform, materials, report);
            SavePart(FrontSplitter(Width+.018f, FrontZ, Bottom), "Syclone Front Splitter", KitFolder, kit.transform, materials, report);
            SavePart(SplitterRods(), "Syclone Alloy Splitter Rods", KitFolder, kit.transform, materials, report);
            SavePart(VentedHood(surface, fit, .34f, .74f, 1.20f, .55f, .66f, .20f, .78f),
                "Syclone Twin Louver Vented Hood", KitFolder, kit.transform, materials, report);
            SavePart(Bumper(fit, true), "Syclone Rear Bumper and Diffuser Surround", KitFolder, kit.transform, materials, report);
            SavePart(Diffuser(RearZ, Bottom, Width), "Syclone Five Fin Rear Diffuser", KitFolder, kit.transform, materials, report);
            SavePart(TwinExhaust(), "Syclone Dual Hollow Exhaust", KitFolder, kit.transform, materials, report);
            var wing = SavePart(BedWing(surface), WingName, KitFolder, kit.transform, materials, report);
            ValidateWingSupports(wing.GetComponent<MeshFilter>().sharedMesh);
            foreach (string name in Wheels)
            {
                var wheel = car.transform.Find(name);
                wheel.localScale = Vector3.Scale(wheel.localScale, new Vector3(1.08f, 1, 1));
                var b = wheel.GetComponent<Renderer>().bounds;
                float sign = Mathf.Sign(wheel.localPosition.x), outer = sign > 0 ? b.max.x : -b.min.x;
                wheel.localPosition += Vector3.right*sign*(HalfWidth+(name[0] == 'F' ? .096f : .112f)-.014f-outer);
            }
            try { ValidateFit(car, kit.transform, report, 14); }
            catch { Views(car, KitFolder+"/Previews/Syclone Widebody"); throw; }
            PrefabUtility.SaveAsPrefabAsset(kit, KitFolder+"/Syclone Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car, KitFolder+"/Syclone Widebody - Inspection.prefab");
            Connect(car, shell);
            Views(car, KitFolder+"/Previews/Syclone Widebody", true);
            report.AppendLine("\n14 reusable native parts and six inspection views. Graphite, rubber, wing and alloy hardware stay fixed under all eight paints. Garage > Syclone > Customize > Body Kit > Riveted Widebody. Factory restores exact body, panel ink, wheel stance and afterfire outlets. Saved selection works on Track and Alpine Endless. No runtime mesh generation, source-prefab, scene, collision or handling changes.");
            File.WriteAllText(KitFolder+"/README.md", report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            File.WriteAllText("Library/SycloneWidebodyValidation.result", "PASS: baked assets, normals/winding, UV0/UV1, four tyre clearances and road clearance.\n"+report);
            Debug.Log("SYCLONE WIDEBODY BAKE PASSED");
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    [MenuItem("Tools/Chasing Horizon/Syclone Widebody/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/Syclone Widebody - Inspection.prefab");
        try
        {
            var kit = car.transform.Find("Car body/Syclone Reference Widebody Kit");
            if (!kit || car.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                car.GetComponentsInChildren<Collider>(true).Length != 0 || car.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                throw new InvalidOperationException("Inspection assembly must be visual-only.");
            var report = new StringBuilder();
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                ValidateMesh(f.sharedMesh, report);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)) ||
                    !AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Parts/"+f.name+".prefab") ||
                    f.GetComponent<Renderer>().sharedMaterials.Any(m => !m || !m.shader || m.shader.name.Contains("Error")))
                    throw new InvalidOperationException("Invalid persistent part: "+f.name);
            }
            ValidateFit(car, kit, report, 14);
            ValidateWingSupports(kit.Find(WingName).GetComponent<MeshFilter>().sharedMesh);
            var definition = AssetDatabase.LoadAssetAtPath<SycloneBodyKitDefinition>(ResourcePath);
            if (!definition || !definition.body || !definition.bodyInk || !definition.kitPrefab)
                throw new InvalidOperationException("Missing Syclone garage definition.");
            foreach (string view in new[] { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" })
                if (!File.Exists(KitFolder+"/Previews/Syclone Widebody-"+view+".png"))
                    throw new InvalidOperationException("Missing view: "+view);
            File.WriteAllText("Library/SycloneWidebodyValidation.result", "PASS: 14 persistent parts; mesh channels; materials; fit; closed/wound wing supports with 60 mm uprights and 28 mm braces; garage definition; six standard previews.\n"+report);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    [MenuItem("Tools/Chasing Horizon/Syclone Widebody/Refresh Inspection Views")]
    public static void RefreshInspection()
    {
        string path = KitFolder+"/Syclone Widebody - Inspection.prefab";
        var car = PrefabUtility.LoadPrefabContents(path);
        try
        {
            VisualOnly(car);
            PrefabUtility.SaveAsPrefabAsset(car, path);
            Views(car, KitFolder+"/Previews/Syclone Widebody", true);
            AssetDatabase.Refresh();
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    [MenuItem("Tools/Chasing Horizon/Syclone Widebody/Inspect Source")]
    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var report = new StringBuilder();
            foreach (var f in car.GetComponentsInChildren<MeshFilter>(true))
                report.AppendLine(f.name + " | " + f.GetComponent<Renderer>().bounds);
            var mesh = VehicleMesh(car);
            var islands = Islands(mesh);
            foreach (var pair in islands.bounds)
                report.AppendLine(pair.Key + " | " + pair.Value.min.ToString("F5") + " / " + pair.Value.max.ToString("F5"));
            foreach (float z in new[] { .35f, .50f, .65f, .8f, .95f, 1.10f, 1.20f })
                report.AppendLine("Hood " + z + ": " + new CoupeSurface(mesh, .51f).Top(0, z));
            File.WriteAllText("Library/SycloneSource.txt", report.ToString());
            Object.DestroyImmediate(mesh);
            Views(car, "Library/SycloneSource");
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }
}
