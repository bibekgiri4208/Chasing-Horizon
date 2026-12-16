using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// A separate, visual-only bake; never modifies the playable Skyline or its source art.
public static class SkylineWidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Skyline.prefab";
    public const string Output = "Assets/3D Models/Cars/Skyline Widebody";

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

    [MenuItem("Tools/Chasing Horizon/Skyline Widebody/Inspect Source")]
    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var report = new StringBuilder();
            foreach (var f in car.GetComponentsInChildren<MeshFilter>(true))
            {
                var matrix = car.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var points = f.sharedMesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
                var b = new Bounds(points[0], Vector3.zero);
                foreach (var p in points) b.Encapsulate(p);
                report.AppendLine(f.name + " | " + points.Length + " vertices | " + b.min.ToString("F5") + " / " + b.max.ToString("F5"));
            }
            var mesh = VehicleMesh(car);
            var obj = new StringBuilder();
            foreach (var p in mesh.vertices) obj.AppendLine(FormattableString.Invariant($"v {p.x:R} {p.y:R} {p.z:R}"));
            foreach (var p in mesh.uv) obj.AppendLine(FormattableString.Invariant($"vt {p.x:R} {p.y:R}"));
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                obj.AppendLine("g submesh_" + s);
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3) obj.AppendLine($"f {t[i]+1} {t[i+1]+1} {t[i+2]+1}");
            }
            File.WriteAllText("Library/SkylineSource.obj", obj.ToString());
            File.WriteAllText("Library/SkylineSource.txt", report.ToString());
            Object.DestroyImmediate(mesh);
            RenderViews(car, "Library/SkylineSource", .40f);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    private static Model FittedBumper(Mesh original, bool rear, float bottom, StringBuilder report)
    {
        float top = rear ? .365f : .350f;
        var cuts = new List<Bounds> {
            Limits(new Vector3(-3,top,-3),new Vector3(3,3,3)),
            rear ? Limits(new Vector3(-3,-3,-1.100f),new Vector3(3,3,3)) :
                Limits(new Vector3(-3,-3,-3),new Vector3(3,3,1.080f))
        };
        if (rear)
            foreach (int sign in new[] { -1,1 })
                cuts.Add(Limits(new Vector3(sign < 0 ? -.515f : .250f,-1,-1.6f),
                    new Vector3(sign < 0 ? -.250f : .515f,.170f,-1.17f)));
        var skin = CutShell(original,cuts);
        var points = skin.vertices;
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i];
            float seam = rear ? Mathf.InverseLerp(-1.100f,-1.200f,p.z) : Mathf.InverseLerp(1.080f,1.170f,p.z);
            float low = Mathf.InverseLerp(top,.140f,p.y)*seam;
            float side = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,.525f,Mathf.Abs(p.x)));
            // Zero displacement at the upper seam. Preserve the Skyline's curved
            // nose, rectangular vents, amber atlas lamps and rear license recess.
            p.x += Mathf.Sign(p.x)*side*low*(rear ? .104f : .092f);
            p.y -= Mathf.InverseLerp(.22f,.08679f,p.y)*(.08679f-bottom)*seam;
            p.z += (rear ? -.012f : .016f)*low;
            points[i] = p;
        }
        skin.vertices = points;
        skin.RecalculateNormals();
        skin.RecalculateBounds();
        var m = new Model();
        m.AppendMesh(skin);
        if (!rear)
        {
            var fascia = new CoupeSurface(skin,.53f);
            foreach (int sign in new[] { -1,1 })
            {
                foreach (float x in new[] { .20f,.46f })
                {
                    float y = x > .3f ? .245f : .180f;
                    if (!fascia.Ray(new Vector3(sign*x,y,3),Vector3.back,out var anchor))
                        throw new InvalidOperationException("No Skyline fascia under splitter stay.");
                    var foot = new Vector3(sign*x,bottom+.004f,x > .3f ? 1.430f : 1.440f);
                    m.Tube(foot,anchor+Vector3.back*.003f,.0028f,0,8,2);
                    m.Tube(anchor,anchor+Vector3.forward*.006f,.006f,0,8,2);
                }
            }
        }
        else
        {
            // Continuous surround joins the blue bumper to the ramp. Open banks
            // leave the four exhaust mouths unobstructed rather than floating.
            m.Box(new Vector3(0,.183f,-1.395f),new Vector3(1.04f,.036f,.025f),1);
            m.Box(new Vector3(0,.055f,-1.397f),new Vector3(1.04f,.018f,.025f),1);
            m.Box(new Vector3(0,.115f,-1.395f),new Vector3(.46f,.120f,.025f),1);
            foreach (int sign in new[] { -1,1 })
            {
                m.Box(new Vector3(sign*.515f,.116f,-1.395f),new Vector3(.026f,.135f,.025f),1);
                var spat = new[] { new Vector2(-1.140f,.145f),new Vector2(-1.350f,.172f),
                    new Vector2(-1.414f,.105f),new Vector2(-1.425f,.072f),
                    new Vector2(-1.260f,.055f),new Vector2(-1.140f,.090f) };
                m.Prism(spat,new Vector3(sign*.588f,0,0),Vector3.forward,Vector3.up,.050f);
            }
        }
        Object.DestroyImmediate(skin);
        report.AppendLine("- "+(rear ? "Rear" : "Front")+" bumper: source-contoured fascia, tapered widening, retained atlas detail and an undisturbed upper seam.");
        return m;
    }

    internal static Mesh StripStockAero(Mesh source, StringBuilder report)
    {
        var points = source.vertices;
        var weld = new Dictionary<Vector3Int,int>();
        var ids = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var key = Vector3Int.RoundToInt(points[i]*100000);
            if (!weld.TryGetValue(key, out int id)) weld[key] = id = weld.Count;
            ids[i] = id;
        }
        var parent = Enumerable.Range(0,weld.Count).ToArray();
        int Root(int i) { while (parent[i]!=i) { parent[i]=parent[parent[i]]; i=parent[i]; } return i; }
        var triangles = source.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            parent[Root(ids[triangles[i+1]])] = Root(ids[triangles[i]]);
            parent[Root(ids[triangles[i+2]])] = Root(ids[triangles[i]]);
        }
        var groups = new Dictionary<int,Bounds>();
        for (int i = 0; i < triangles.Length; i++)
        {
            int id = Root(ids[triangles[i]]);
            if (!groups.TryGetValue(id,out var b)) b = new Bounds(points[triangles[i]],Vector3.zero);
            b.Encapsulate(points[triangles[i]]); groups[id]=b;
        }
        var removed = new HashSet<int>(groups.Where(pair =>
            pair.Value.max.z < -1.10f && (pair.Value.min.y > .59f || pair.Value.max.y < .24f ||
                (pair.Value.min.y > .30f && pair.Value.max.y < .37f && pair.Value.max.z < -1.30f))).Select(pair => pair.Key));
        var mesh = Object.Instantiate(source);
        int count = 0;
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var input = source.GetTriangles(s);
            var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
            {
                if (removed.Contains(Root(ids[input[i]]))) { count++; continue; }
                kept.Add(input[i]); kept.Add(input[i+1]); kept.Add(input[i+2]);
            }
            mesh.SetTriangles(kept,s);
        }
        report.AppendLine($"- Removed {removed.Count} stock wing/stand/exhaust/low-reflector islands ({count} triangles) by connectivity; no trunk cuts or stand stumps.");
        return mesh;
    }

    [MenuItem("Tools/Chasing Horizon/Skyline Widebody/Generate Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        string folder = AssetDatabase.GenerateUniqueAssetPath(Output + "/Reference Kit");
        foreach (string child in new[] { "Meshes", "Parts", "Previews" }) Directory.CreateDirectory(folder + "/" + child);
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            car.name = "Skyline Widebody - Inspection";
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            original = VehicleMesh(car);
            var report = new StringBuilder("# Skyline — reference widebody bake\n\n");
            report.AppendLine("Reference: Blue Widebody Skyline Kit Reference Sheet.png. A Skyline-specific baked visual assembly; stock prefab, source art and physics are unchanged.");
            report.AppendLine("\n## Mesh checks\n");
            fit = StripStockAero(original,report);
            var surface = new CoupeSurface(fit,.53082f);
            var frontWheel = car.transform.Find("FR").localPosition;
            var rearWheel = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            const float bottom = .055f, top = .350f, width = .61882f;
            const float frontZ = 1.365f, rearZ = -1.378f;
            const float hoodHalf = .350f, hoodRear = .550f, hoodFront = 1.180f;
            var removals = new List<Bounds> {
                Limits(new Vector3(-3,-3,1.080f),new Vector3(3,top,3)),
                Limits(new Vector3(-3,-3,-3),new Vector3(3,.365f,-1.100f)),
                Limits(new Vector3(-hoodHalf,.400f,hoodRear),new Vector3(hoodHalf,.590f,hoodFront))
            };
            // Imported body is 100x scaled. Normalize only this copy; keep original
            // ink transforms in world space so its shader expansion streams survive.
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot,true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            body.transform.localScale = Vector3.one;
            var shell = CutShell(fit,removals);
            shell.name = "Skyline - fitted widebody base shell";
            SaveMesh(shell,folder,report);
            body.sharedMesh = shell;
            var inkCuts = new List<Bounds>(removals) {
                Limits(new Vector3(-1,.591f,-1.45f),new Vector3(1,.85f,-1.10f))
            };
            RetainOriginalInk(car,inkCuts,folder,report);
            var brakes = pivot.Find("Brake Lights").GetComponent<MeshFilter>();
            var lenses = CutShell(brakes.sharedMesh,new List<Bounds> { removals[1] });
            lenses.name = "Skyline - retained round tail lamps";
            SaveMesh(lenses,folder,report);
            brakes.sharedMesh = lenses;
            // Remove dependent scripts before their required components.
            foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true).Where(c => !(c is ArcadeCarController))) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<ArcadeCarController>(true)) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var paint = body.GetComponent<Renderer>().sharedMaterials[0];
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            var alloy = AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat");
            var materials = new[] { paint,trim,alloy,trim,trim };
            var kit = new GameObject("Skyline Reference Widebody Kit");
            kit.transform.SetParent(pivot,false);
            foreach (int sign in new[] { -1,1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                SavePart(Fender(surface,frontWheel,radius,sign,false),"Front "+side+" Riveted Fender",folder,kit.transform,materials,report);
                SavePart(Fender(surface,rearWheel,radius,sign,true),"Rear "+side+" Riveted Fender",folder,kit.transform,materials,report);
                SavePart(SideSkirt(surface,sign,frontWheel.z-radius*.99f,rearWheel.z+radius*.99f,bottom),
                    side+" Skyline Side Skirt",folder,kit.transform,materials,report);
            }
            SavePart(FittedBumper(fit,false,bottom,report),"Skyline Front Bumper - Deep Intakes and Amber Markers",folder,kit.transform,materials,report);
            SavePart(FrontSplitter(width+.032f,frontZ,bottom),"Skyline Front Splitter",folder,kit.transform,materials,report);
            SavePart(VentedHood(surface,fit,hoodHalf,hoodRear,hoodFront,.400f,.590f),"Skyline Twin Louver Vented Hood",folder,kit.transform,materials,report);
            SavePart(FittedBumper(fit,true,bottom,report),"Skyline Rear Bumper - Quad Exhaust Cutouts",folder,kit.transform,materials,report);
            SavePart(Diffuser(rearZ,bottom,width),"Skyline Five Fin Rear Diffuser",folder,kit.transform,materials,report);
            const float deckZ = -1.215f;
            SavePart(RacingWing(width+.025f,deckZ,x => surface.TopBelow(x,deckZ+.06f,.625f),.825f),
                "Skyline GT Wing - Cobalt Endplates",folder,kit.transform,materials,report);
            SavePart(QuadExhaust(width,bottom+.042f,rearZ),"Skyline Quad Hollow Exhaust",folder,kit.transform,materials,report);
            foreach (string name in new[] { "FL","FR","RL","RR" })
            {
                var wheel = car.transform.Find(name);
                wheel.localScale = Vector3.Scale(wheel.localScale,new Vector3(1.08f,1,1));
                var b = wheel.GetComponent<Renderer>().bounds;
                var p = wheel.localPosition;
                float sign = Mathf.Sign(p.x), outer = sign > 0 ? b.max.x : -b.min.x;
                float target = surface.halfWidth + (name[0]=='F' ? .096f : .112f) - .012f;
                p.x += sign*(target-outer); wheel.localPosition = p;
            }
            ValidateFit(car,kit.transform,report);
            PrefabUtility.SaveAsPrefabAsset(kit,folder+"/Skyline Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car,folder+"/Skyline Widebody - Inspection.prefab");
            RenderViews(car,folder+"/Previews/Skyline Widebody",.425f);
            report.AppendLine("\n## Inspection\n");
            report.AppendLine("Open `Skyline Widebody - Inspection.prefab` in Prefab Mode. `Skyline Widebody Kit.prefab` contains 13 separately reusable part prefabs. Six native Unity renders are in `Previews/`.");
            report.AppendLine($"Front/rear axle: {frontWheel:F5} / {rearWheel:F5}; tyre radius {radius:F5}. Front flares +0.096; rear flares +0.112. Widened visual stance only; unchanged wheel meshes.");
            report.AppendLine("Cobalt coachwork, faceted bolt-on arches with dark gaskets and metal fasteners, rectangular amber markers and deep intakes, splitter stays, twin recessed louver vents, extended skirts, five-fin diffuser, four bored exhaust tips and a cambered GT wing with blue endplates.");
            report.AppendLine("Original cabin, glazing, door creases, upper grille, headlights and round rear lamps retained. Original wing and single pipe removed only from the derived shell. UV0 uses existing palettes; UV1 is an unwrapped secondary atlas. No runtime mesh generation.");
            report.AppendLine("Garage connection is authored separately via Tools > Chasing Horizon > Connect Skyline Body Kit. Refresh it after baking a replacement kit.");
            File.WriteAllText(folder+"/README.md",report.ToString());
            File.WriteAllText("Library/SkylineWidebody.output",folder);
            AssetDatabase.Refresh();
            AssetDatabase.SaveAssets();
            ValidateSavedKit(folder);
            Debug.Log("SKYLINE WIDEBODY BAKE PASSED: "+folder);
        }
        finally
        {
            if (fit) Object.DestroyImmediate(fit);
            if (original) Object.DestroyImmediate(original);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    [MenuItem("Tools/Chasing Horizon/Skyline Widebody/Validate Saved Kit")]
    public static void ValidateSavedKit() => ValidateSavedKit(Output + "/Reference Kit");

    private static void ValidateSavedKit(string folder)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Skyline Widebody - Inspection.prefab");
        if (!prefab) throw new InvalidOperationException("Generate the Skyline kit first.");
        var car = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(prefab));
        try
        {
            var kit = car.transform.Find("Car body/Skyline Reference Widebody Kit");
            if (!kit || kit.childCount != 13) throw new InvalidOperationException("Expected 13 separately baked parts.");
            if (car.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                car.GetComponentsInChildren<Collider>(true).Length != 0 ||
                car.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                throw new InvalidOperationException("The inspection assembly must remain visual-only.");
            var report = new StringBuilder();
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)))
                    throw new InvalidOperationException("Transient mesh in saved kit: "+f.name);
                if (f.GetComponent<Renderer>().sharedMaterials.Any(m => !m || !m.shader || m.shader.name.Contains("Error")))
                    throw new InvalidOperationException("Missing material or shader on "+f.name);
                if (!AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Parts/"+f.name+".prefab"))
                    throw new InvalidOperationException("Missing reusable part prefab: "+f.name);
            }
            ValidateFit(car,kit,report);
            foreach (string name in new[] { "FrontQuarter","RearQuarter","Front","Rear","Side","Top" })
                if (!File.Exists(folder+"/Previews/Skyline Widebody-"+name+".png"))
                    throw new InvalidOperationException("Missing inspection view: "+name);
            File.WriteAllText("Library/SkylineWidebodyValidation.result",
                "PASS: 13 persistent part prefabs; materials/shaders; tyre/road clearances; six previews; visual-only assembly.\n"+report);
            Debug.Log("SKYLINE SAVED KIT VALIDATION PASSED");
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }
}
