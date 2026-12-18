using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Explicit editor bake: source vehicle, scenes and driving physics are never edited.
public static class DodgeViperWidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Dodge Viper.prefab";
    public const string Output = "Assets/3D Models/Cars/Dodge Viper Widebody";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/DodgeViperWidebody.asset";
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };
    private const float HalfWidth = .565f, Width = .69f, Bottom = .063f;
    private const float FrontCut = 1.035f, RearCut = -1.065f, FrontZ = 1.30f, RearZ = -1.355f;

    private static List<Bounds> ReplacedPanels() => new List<Bounds> {
        Limits(new Vector3(-3, -3, FrontCut), new Vector3(3, .32f, 3)),
        Limits(new Vector3(-3, -3, -3), new Vector3(3, .285f, RearCut)),
        Limits(new Vector3(-.355f, .39f, .37f), new Vector3(.355f, .57f, 1.065f))
    };

    private static Mesh StripAero(Mesh source, StringBuilder report)
    {
        var islands = Islands(source);
        var removed = new HashSet<int>(islands.bounds.Where(p =>
            (p.Value.min.y > .50f && p.Value.max.z < -1.18f && p.Value.size.x > .8f) ||
            (p.Value.max.y < .25f && p.Value.max.z < -.99f)).Select(p => p.Key));
        if (removed.Count < 5) throw new InvalidOperationException("Viper stock aero was not identified.");
        var mesh = Object.Instantiate(source);
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var input = source.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
                if (!removed.Contains(islands.roots[input[i]]))
                    kept.AddRange(new[] { input[i], input[i+1], input[i+2] });
            mesh.SetTriangles(kept, s);
        }
        report.AppendLine("- Removed " + removed.Count + " factory wing and rear undertray islands on derived art only.");
        return mesh;
    }

    private static void SaveFender(CoupeSurface surface, Vector3 wheel, float radius, int sign, bool rear,
        Transform parent, Material[] materials, StringBuilder report)
    {
        const int segments = 48, rows = 8;
        float opening = radius + .022f, lip = HalfWidth + (rear ? .125f : .110f);
        var grid = new Vector3[segments+1, rows];
        var inside = new Vector3[segments+1, rows];
        var model = new Model();
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Lerp(-24, 204, i/(float)segments)*Mathf.Deg2Rad;
            float sy = Mathf.Sin(angle), sz = Mathf.Cos(angle);
            float mountY = wheel.y+sy*(opening+.10f), mountZ = wheel.z+sz*(opening+.10f);
            float drop = 0;
            if (sy > .15f && surface.Ray(new Vector3(sign*HalfWidth*.82f, 3, mountZ), Vector3.down, out var shoulder))
            {
                float fitted = Mathf.Max(wheel.y+sy*(opening+.025f), Mathf.Min(mountY, shoulder.y-.006f));
                drop = mountY-fitted; mountY = fitted;
            }
            float stock = surface.Side(sign, mountY, mountZ, HalfWidth*.97f);
            for (int j = 0; j < rows; j++)
            {
                float t = j/(float)(rows-1), r = Mathf.Lerp(opening+.10f, opening-.003f, t);
                float y = wheel.y+sy*r-drop*(1-t), z = wheel.z+sz*r;
                float x = Mathf.Lerp(stock+.006f, lip, Mathf.Sin(t*Mathf.PI*.5f));
                if (surface.Ray(new Vector3(sign*3, y, z), Vector3.left*sign, out var skin) && Mathf.Abs(skin.x) > HalfWidth*.8f)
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
                var radial = new Vector3(0, (grid[i,j].y+grid[i+1,j].y)*.5f-wheel.y, (grid[i,j].z+grid[i+1,j].z)*.5f-wheel.z);
                model.Quad(grid[i,j], inside[i,j], inside[i+1,j], grid[i+1,j], radial*(j == 0 ? 1 : -1), j == 0 ? 0 : 1);
            }
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows-1; j++)
                model.Quad(grid[i,j], grid[i,j+1], inside[i,j+1], inside[i,j],
                    BodyKitFenderLinerAuthoring.EndNormal(i == 0 ? -24 : 204, i == 0));
        for (int bolt = 0; bolt <= 10; bolt++)
        {
            int i = Mathf.RoundToInt(segments*bolt/10f);
            var p = Vector3.Lerp(grid[i,0], grid[i,1], .6f)+Vector3.right*sign*.002f;
            model.Tube(p, p+Vector3.right*sign*.003f, .0055f, 0, 8, 1);
            model.Tube(p+Vector3.right*sign*.0025f, p+Vector3.right*sign*.005f, .0028f, 0, 6, 2);
        }
        string name = (sign < 0 ? "Left" : "Right") + (rear ? " Viper Rear Riveted Fender" : " Viper Front Riveted Fender");
        var mesh = model.Mesh(name);
        var points = mesh.vertices; var uv = mesh.uv; var normals = mesh.normals;
        var triangles = mesh.GetTriangles(0);
        var sums = new Dictionary<Vector3Int, Vector3>(); var coat = new HashSet<int>();
        Vector3Int Key(int i) => Vector3Int.RoundToInt(points[i]*1000000);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i+1], c = triangles[i+2];
            var face = Vector3.Cross(points[b]-points[a], points[c]-points[a]);
            if (face.normalized.x*sign < .15f) continue;
            foreach (int v in new[] { a, b, c })
            {
                sums.TryGetValue(Key(v), out var sum); sums[Key(v)] = sum+face; coat.Add(v);
            }
        }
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

    private static Model FrontBumper(Mesh source)
    {
        var skin = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, .32f, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, 3, FrontCut))
        });
        var p = skin.vertices; var uv = skin.uv;
        for (int i = 0; i < p.Length; i++)
        {
            float blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(FrontCut, 1.24f, p[i].z));
            float low = Mathf.InverseLerp(.32f, .09f, p[i].y)*blend;
            p[i].x += Mathf.Sign(p[i].x)*.10f*low*Mathf.InverseLerp(.28f, .54f, Mathf.Abs(p[i].x));
            p[i].y += (Bottom+.018f-.1016f)*low;
            // Preserve the Viper's signature split grille, recess its dark surfaces.
            if (uv[i].y < .125f && uv[i].x < .125f && p[i].y > .15f) p[i].z -= .025f*blend;
        }
        skin.vertices = p; skin.RecalculateNormals(); skin.RecalculateBounds();
        var repaired = CutShell(skin, new List<Bounds>());
        var model = new Model(); model.AppendMesh(repaired);
        Object.DestroyImmediate(repaired); Object.DestroyImmediate(skin);
        foreach (int sign in new[] { -1, 1 })
            model.Prism(new[] { new Vector2(1.07f, Bottom+.01f), new Vector2(1.35f, Bottom+.01f),
                new Vector2(1.25f, .16f), new Vector2(1.10f, .19f) },
                new Vector3(sign*.642f, 0, 0), Vector3.forward, Vector3.up, .018f, 1);
        return model;
    }

    private static Model SplitterRods()
    {
        var model = new Model();
        foreach (int sign in new[] { -1, 1 })
        {
            var a = new Vector3(sign*.34f, Bottom+.003f, FrontZ+.077f);
            var b = new Vector3(sign*.30f, .218f, FrontZ-.067f);
            model.Tube(a, b, .0036f, 0, 8, 2);
            model.Box(a, new Vector3(.025f, .009f, .028f), 2);
            model.Tube(b-Vector3.forward*.007f, b+Vector3.forward*.007f, .007f, 0, 8, 2);
        }
        return model;
    }

    private static Model RearBumper(Mesh source, CoupeSurface surface)
    {
        var skin = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, .285f, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, RearCut), new Vector3(3, 3, 3)),
            Limits(new Vector3(-.49f, -3, -3), new Vector3(.49f, .286f, RearCut))
        });
        var model = new Model(); model.AppendMesh(skin); Object.DestroyImmediate(skin);
        Vector3 Lower(float x) => new Vector3(x*1.27f,
            .223f-.13f*Mathf.Pow(Mathf.Abs(x)/.49f, 6), RearZ+.018f+.10f*Mathf.Pow(Mathf.Abs(x)/.49f, 4));
        for (int i = 0; i < 32; i++)
        {
            float a = Mathf.Lerp(-.49f, .49f, i/32f), b = Mathf.Lerp(-.49f, .49f, (i+1)/32f);
            Vector3 Upper(float x)
            {
                if (!surface.Ray(new Vector3(x, .285f, -3), Vector3.forward, out var anchor))
                    throw new InvalidOperationException("Missing Viper rear seam.");
                return anchor;
            }
            model.Quad(Upper(a), Upper(b), Lower(b), Lower(a), Vector3.back);
            model.Tube(Lower(a), Lower(b), .008f, 0, 8, 1);
        }
        // Recessed dark valance behind the hollow twin centre tips.
        model.Box(new Vector3(0, .146f, RearZ+.045f), new Vector3(.96f, .15f, .018f), 1);
        return model;
    }

    private static Model TwinExhaust()
    {
        var model = new Model();
        foreach (int sign in new[] { -1, 1 })
        {
            var end = new Vector3(sign*.072f, .161f, RearZ-.073f);
            model.Tube(end+Vector3.forward*.14f, end, .049f, .038f, 28, 2);
            model.Tube(end+Vector3.forward*.008f, end-Vector3.forward*.002f, .051f, .038f, 28, 2);
            model.Tube(end+Vector3.forward*.025f, end+Vector3.forward*.023f, .037f, 0, 28, 1);
        }
        return model;
    }

    private static Model RearLouvers(CoupeSurface surface)
    {
        var model = new Model();
        // Follow the sloped rear glass without replacing or cutting any glazing.
        for (int i = 0; i < 7; i++)
        {
            float z = Mathf.Lerp(-1.075f, -.64f, i/6f);
            float half = Mathf.Lerp(.36f, .277f, i/6f);
            Vector3 Point(float x, float dz, float lift) => new Vector3(x, surface.Top(x, z+dz)+lift, z+dz);
            // Crown each blade across the convex glass, not just between its edges.
            for (int j = 0; j < 20; j++)
            {
                float x0 = Mathf.Lerp(-half, half, j/20f), x1 = Mathf.Lerp(-half, half, (j+1)/20f);
                var a = Point(x0, -.022f, .015f); var b = Point(x1, -.022f, .015f);
                var c = Point(x1, .022f, .025f); var d = Point(x0, .022f, .025f);
                model.Quad(a, b, c, d, Vector3.up, 1);
                model.Quad(a-Vector3.up*.005f, d-Vector3.up*.005f, c-Vector3.up*.005f, b-Vector3.up*.005f, Vector3.down, 1);
                model.Quad(a, a-Vector3.up*.005f, b-Vector3.up*.005f, b, Vector3.back, 1);
                model.Quad(d, c, c-Vector3.up*.005f, d-Vector3.up*.005f, Vector3.forward, 1);
            }
            foreach (int sign in new[] { -1, 1 })
            {
                var p = Point(sign*half, -.03f, .012f); var q = Point(sign*half, .03f, .026f);
                model.Tube(p, q, .009f, 0, 8, 1);
            }
        }
        return model;
    }

    private static Mesh WingMesh(CoupeSurface surface)
    {
        var mesh = RacingWing(.715f, -1.235f, x => surface.TopBelow(x, -1.175f, .58f), .82f).Mesh("Viper GT Wing V2");
        mesh.SetTriangles(mesh.GetTriangles(1).Concat(mesh.GetTriangles(0)).ToArray(), 1);
        mesh.SetTriangles(Array.Empty<int>(), 0);
        return mesh;
    }

    private static void SaveWing(CoupeSurface surface, Transform parent, Material[] materials, StringBuilder report)
    {
        var mesh = WingMesh(surface);
        SaveMesh(mesh, KitFolder, report);
        var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials = materials;
        var prefab = PrefabUtility.SaveAsPrefabAsset(part, KitFolder+"/Parts/"+mesh.name+".prefab");
        Object.DestroyImmediate(part);
        PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    [MenuItem("Tools/Chasing Horizon/Dodge Viper Widebody/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve the existing Viper bake before generating a replacement.");
        foreach (string name in new[] { "Meshes", "Parts", "Previews" }) Directory.CreateDirectory(KitFolder+"/"+name);
        Directory.CreateDirectory(Path.GetDirectoryName(ResourcePath));
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.name = "Dodge Viper Widebody - Inspection";
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            original = PeugeotWidebodyAuthoring.VehicleMesh(car);
            var report = new StringBuilder("# Dodge Viper — reference widebody\n\n");
            report.AppendLine("Reference: Dodge Viper Widebody Component Infographic.png. Riveted rounded flares, deep split-grille aero bumper, alloy splitter stays, twin recessed hood louvers, extended sills, diffuser, twin centre exhausts, large GT wing and rear-window louvers.\n");
            fit = StripAero(original, report);
            var surface = new CoupeSurface(fit, HalfWidth);
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            var shell = CutShell(fit, ReplacedPanels());
            shell.name = "Dodge Viper - fitted widebody base shell";
            SaveMesh(shell, KitFolder, report); body.sharedMesh = shell;
            var cuts = ReplacedPanels();
            cuts.Add(Limits(new Vector3(-.5f, .50f, -1.39f), new Vector3(.5f, .65f, -1.18f)));
            foreach (var wheel in new[] { front, rear })
                foreach (int sign in new[] { -1, 1 })
                    cuts.Add(Limits(new Vector3(sign < 0 ? -1 : .44f, -.05f, wheel.z-radius-.13f),
                        new Vector3(sign < 0 ? -.44f : 1, .58f, wheel.z+radius+.13f)));
            RetainOriginalInk(car, cuts, KitFolder, report);
            PeugeotWidebodyAuthoring.VisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0], trim,
                AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat"), trim, trim };
            var kit = new GameObject("Dodge Viper Reference Widebody Kit");
            kit.transform.SetParent(pivot, false);
            foreach (int sign in new[] { -1, 1 })
            {
                SaveFender(surface, front, radius, sign, false, kit.transform, materials, report);
                SaveFender(surface, rear, radius, sign, true, kit.transform, materials, report);
                SavePart(SideSkirt(surface, sign, front.z-radius-.035f, rear.z+radius+.035f, Bottom),
                    (sign < 0 ? "Left" : "Right")+" Viper Aero Side Skirt", KitFolder, kit.transform, materials, report);
            }
            SavePart(FrontBumper(fit), "Viper Split Grille Aero Front Bumper", KitFolder, kit.transform, materials, report);
            SavePart(FrontSplitter(Width+.015f, FrontZ, Bottom), "Viper Front Splitter", KitFolder, kit.transform, materials, report);
            SavePart(SplitterRods(), "Viper Alloy Splitter Stays", KitFolder, kit.transform, materials, report);
            SavePart(VentedHood(surface, fit, .355f, .37f, 1.065f, .39f, .57f, .20f, .77f),
                "Viper Twin Louver Vented Hood", KitFolder, kit.transform, materials, report);
            SavePart(RearBumper(fit, surface), "Viper Rear Aero Bumper", KitFolder, kit.transform, materials, report);
            SavePart(Diffuser(RearZ, Bottom, Width), "Viper Five Fin Rear Diffuser V2", KitFolder, kit.transform, materials, report);
            SavePart(TwinExhaust(), "Viper Twin Centre Hollow Exhausts", KitFolder, kit.transform, materials, report);
            SaveWing(surface, kit.transform, materials, report);
            SavePart(RearLouvers(surface), "Viper Rear Window Louvers", KitFolder, kit.transform, materials, report);
            foreach (string name in Wheels)
            {
                var wheel = car.transform.Find(name);
                wheel.localScale = Vector3.Scale(wheel.localScale, new Vector3(1.10f, 1, 1));
                var bounds = wheel.GetComponent<Renderer>().bounds;
                float sign = Mathf.Sign(wheel.localPosition.x), outer = sign > 0 ? bounds.max.x : -bounds.min.x;
                wheel.localPosition += Vector3.right*sign*(HalfWidth+(name[0] == 'F' ? .110f : .125f)-.016f-outer);
            }
            SycloneWidebodyAuthoring.Views(car, KitFolder+"/Previews/Dodge Viper Widebody");
            ValidateFit(car, kit.transform, report, 15);
            PrefabUtility.SaveAsPrefabAsset(kit, KitFolder+"/Dodge Viper Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car, KitFolder+"/Dodge Viper Widebody - Inspection.prefab");
            Connect(car, shell);
            report.AppendLine("\n15 persistent reusable parts. Original cabin, lamps, glass and wheel meshes retained. Eight garage paints; fixed rubber/alloy/ducts. Visual stance only, unchanged physics. Factory restores exact original meshes, panel ink, wheel transforms and exhausts. No runtime mesh generation.\n\nGarage > Dodge Viper > Customize > Body Kit > Riveted Widebody.");
            File.WriteAllText(KitFolder+"/README.md", report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            ValidateSavedKit();
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    [MenuItem("Tools/Chasing Horizon/Dodge Viper Widebody/Refresh Reference Details")]
    public static void RefreshReferenceDetails()
    {
        var source = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            original = PeugeotWidebodyAuthoring.VehicleMesh(source);
            fit = StripAero(original, new StringBuilder());
            var surface = new CoupeSurface(fit, HalfWidth);
            foreach (var mesh in new[] { WingMesh(surface), RearLouvers(surface).Mesh("Viper Rear Window Louvers") })
            {
                ValidateMesh(mesh, new StringBuilder());
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/"+mesh.name+".asset");
                if (!saved) throw new InvalidOperationException("Bake the complete kit first.");
                EditorUtility.CopySerialized(mesh, saved); saved.UploadMeshData(false); EditorUtility.SetDirty(saved);
                Object.DestroyImmediate(mesh);
            }
            AssetDatabase.SaveAssets();
            var car = PrefabUtility.LoadPrefabContents(KitFolder+"/Dodge Viper Widebody - Inspection.prefab");
            try { SycloneWidebodyAuthoring.Views(car, KitFolder+"/Previews/Dodge Viper Widebody"); }
            finally { PrefabUtility.UnloadPrefabContents(car); }
            AssetDatabase.Refresh(); ValidateSavedKit();
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(source);
        }
    }

    private static void Connect(GameObject fitted, Mesh shell)
    {
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var definition = ScriptableObject.CreateInstance<DodgeViperBodyKitDefinition>();
        definition.body = shell;
        definition.bodyInk = fitted.transform.Find("Car body/Body/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Dodge Viper Widebody Kit.prefab");
        definition.wheelOffsets = new Vector3[4]; definition.wheelScaleMultipliers = new Vector3[4];
        for (int i = 0; i < Wheels.Length; i++)
        {
            var a = stock.transform.Find(Wheels[i]); var b = fitted.transform.Find(Wheels[i]);
            definition.wheelOffsets[i] = b.localPosition-a.localPosition;
            definition.wheelScaleMultipliers[i] = new Vector3(b.localScale.x/a.localScale.x, b.localScale.y/a.localScale.y, b.localScale.z/a.localScale.z);
        }
        definition.exhaustOutlets = new[] { new Vector3(-.072f, .161f, RearZ-.075f), new Vector3(.072f, .161f, RearZ-.075f) };
        AssetDatabase.CreateAsset(definition, ResourcePath);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Chasing Horizon/Dodge Viper Widebody/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/Dodge Viper Widebody - Inspection.prefab");
        try
        {
            var kit = car.transform.Find("Car body/Dodge Viper Reference Widebody Kit");
            if (!kit || car.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                car.GetComponentsInChildren<Collider>(true).Length != 0 || car.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                throw new InvalidOperationException("Inspection assembly must be visual only.");
            var report = new StringBuilder();
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                ValidateMesh(f.sharedMesh, report);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)) ||
                    !AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Parts/"+f.name+".prefab") ||
                    f.GetComponent<Renderer>().sharedMaterials.Any(m => !m || !m.shader || m.shader.name.Contains("Error")))
                    throw new InvalidOperationException("Invalid persistent part: "+f.name);
                if (f.name.Contains("Fender"))
                {
                    var wheel = car.transform.Find((f.name.Contains("Front") ? "F" : "R") + (f.name.StartsWith("Left") ? "L" : "R"));
                    var bounds = wheel.GetComponent<Renderer>().bounds;
                    BodyKitFenderLinerAuthoring.ValidateCoverage(f.sharedMesh, f.transform.InverseTransformPoint(bounds.center),
                        bounds.extents.y, f.name.StartsWith("Left") ? -1 : 1);
                }
            }
            ValidateFit(car, kit, report, 15);
            var definition = AssetDatabase.LoadAssetAtPath<DodgeViperBodyKitDefinition>(ResourcePath);
            if (!definition || !definition.body || !definition.bodyInk || !definition.kitPrefab || definition.exhaustOutlets.Length != 2)
                throw new InvalidOperationException("Missing Viper garage definition.");
            foreach (string view in new[] { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" })
                if (!File.Exists(KitFolder+"/Previews/Dodge Viper Widebody-"+view+".png"))
                    throw new InvalidOperationException("Missing inspection view: "+view);
            File.WriteAllText("Library/DodgeViperWidebodyValidation.result",
                "PASS: 15 persistent parts; mesh channels/normals/winding; deep continuous wheel-well returns; materials; four tyre cylinders; road clearance; garage definition; six previews.\n"+report);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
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

    [MenuItem("Tools/Chasing Horizon/Dodge Viper Widebody/Inspect Source")]
    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh mesh = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh = PeugeotWidebodyAuthoring.VehicleMesh(car);
            var report = new StringBuilder();
            foreach (var f in car.GetComponentsInChildren<MeshFilter>(true))
                report.AppendLine(f.name + ": " + f.GetComponent<Renderer>().bounds);
            foreach (string wheel in Wheels)
                report.AppendLine(wheel + ": " + car.transform.Find(wheel).localPosition.ToString("F5"));
            foreach (var pair in Islands(mesh).bounds)
                report.AppendLine(pair.Key + ": " + pair.Value.min.ToString("F5") + " / " + pair.Value.max.ToString("F5"));
            var surface = new CoupeSurface(mesh, .57f);
            foreach (float z in new[] { -1.25f, -1.1f, -.95f, -.8f, -.65f, -.5f, .3f, .5f, .7f, .9f, 1.1f, 1.25f })
            {
                report.Append("Top " + z + ": ");
                foreach (float x in new[] { 0, .2f, .4f })
                    report.Append(surface.Ray(new Vector3(x, 3, z), Vector3.down, out var point) ? point.y.ToString("F5") + " " : "none ");
                report.AppendLine();
            }
            File.WriteAllText("Library/DodgeViperSource.txt", report.ToString());
            PeugeotWidebodyAuthoring.VisualOnly(car);
            RenderViews(car, "Library/DodgeViperSource", .42f);
        }
        finally
        {
            if (mesh) Object.DestroyImmediate(mesh);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }
}
