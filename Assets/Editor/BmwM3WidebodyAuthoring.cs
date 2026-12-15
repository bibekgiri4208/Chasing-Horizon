using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Vehicle-specific, persistent art. Never edits source meshes or driving physics.
public static class BmwM3WidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/BMW M3.prefab";
    public const string Output = "Assets/3D Models/Cars/BMW M3 Widebody";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/BmwM3Widebody.asset";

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

    private static void SaveFender(CoupeSurface surface, Vector3 wheel, float radius, int sign, bool rear,
        Transform parent, Material[] materials, StringBuilder report)
    {
        // A continuous rounded E36 overfender, not the Skyline's faceted shoulder.
        const int segments = 48, rows = 8;
        float opening = radius + .018f, lip = surface.halfWidth + (rear ? .112f : .096f);
        var grid = new Vector3[segments + 1, rows];
        var inside = new Vector3[segments + 1, rows];
        var model = new Model();
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Lerp(-24, 204, i / (float)segments) * Mathf.Deg2Rad;
            float sy = Mathf.Sin(angle), sz = Mathf.Cos(angle);
            float mountY = wheel.y + sy * (opening + .092f), mountZ = wheel.z + sz * (opening + .092f);
            float drop = 0;
            if (sy > .15f && surface.Ray(new Vector3(sign * surface.halfWidth * .82f, 3, mountZ),
                Vector3.down, out var shoulder))
            {
                float fitted = Mathf.Max(wheel.y + sy * (opening + .025f), Mathf.Min(mountY, shoulder.y - .006f));
                drop = mountY - fitted;
                mountY = fitted;
            }
            float stock = surface.Side(sign, mountY, mountZ, surface.halfWidth * .97f);
            for (int j = 0; j < rows; j++)
            {
                float t = j / (float)(rows - 1), r = Mathf.Lerp(opening + .092f, opening - .003f, t);
                float y = wheel.y + sy * r - drop * (1 - t), z = wheel.z + sz * r;
                float x = Mathf.Lerp(stock + .006f, lip, Mathf.Sin(t * Mathf.PI * .5f));
                if (surface.Ray(new Vector3(sign * 3, y, z), Vector3.left * sign, out var skin) &&
                    Mathf.Abs(skin.x) > surface.halfWidth * .8f)
                    x = Mathf.Max(x, Mathf.Abs(skin.x) + .006f);
                grid[i, j] = new Vector3(sign * x, y, z);
                inside[i, j] = BodyKitFenderLinerAuthoring.InsidePoint(grid[i, j], wheel, radius, sign, t);
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows - 1; j++)
            {
                model.Quad(grid[i,j], grid[i+1,j], grid[i+1,j+1], grid[i,j+1], Vector3.right * sign, j == rows-2 ? 1 : 0);
                model.Quad(inside[i,j], inside[i,j+1], inside[i+1,j+1], inside[i+1,j], Vector3.left * sign, 1);
            }
            foreach (int j in new[] { 0, rows - 1 })
            {
                var radial = new Vector3(0, (grid[i,j].y+grid[i+1,j].y)*.5f-wheel.y,
                    (grid[i,j].z+grid[i+1,j].z)*.5f-wheel.z);
                model.Quad(grid[i,j], inside[i,j], inside[i+1,j], grid[i+1,j],
                    radial * (j == 0 ? 1 : -1), j == 0 ? 0 : 1);
            }
            var a = grid[i,0] + Vector3.right * sign * .002f;
            var b = grid[i+1,0] + Vector3.right * sign * .002f;
            var ra = new Vector3(0, a.y-wheel.y, a.z-wheel.z).normalized * .0025f;
            var rb = new Vector3(0, b.y-wheel.y, b.z-wheel.z).normalized * .0025f;
            model.Quad(a, b, b+rb, a+ra, Vector3.right * sign, 1);
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows - 1; j++)
                model.Quad(grid[i,j], grid[i,j+1], inside[i,j+1], inside[i,j],
                    BodyKitFenderLinerAuthoring.EndNormal(i == 0 ? -24 : 204, i == 0));
        for (int bolt = 0; bolt <= 10; bolt++)
        {
            int i = Mathf.RoundToInt(segments * bolt / 10f);
            var p = Vector3.Lerp(grid[i,0], grid[i,1], .6f) + Vector3.right * sign * .002f;
            model.Tube(p, p+Vector3.right*sign*.0025f, .0063f, 0, 8, 1);
            model.Tube(p+Vector3.right*sign*.002f, p+Vector3.right*sign*.005f, .0038f, 0, 6, 2);
        }
        string name = (rear ? "Rear " : "Front ") + (sign < 0 ? "Left" : "Right") + " BMW M3 Riveted Fender";
        var mesh = model.Mesh(name);
        var points = mesh.vertices; var uv = mesh.uv; var normals = mesh.normals;
        var triangles = mesh.GetTriangles(0);
        var sums = new Dictionary<Vector3Int, Vector3>();
        var coat = new HashSet<int>();
        Vector3Int Key(int i) => Vector3Int.RoundToInt(points[i] * 1000000);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i+1], c = triangles[i+2];
            var face = Vector3.Cross(points[b]-points[a], points[c]-points[a]);
            if (face.normalized.x * sign < .15f) continue;
            foreach (int v in new[] { a, b, c })
            {
                sums.TryGetValue(Key(v), out var sum);
                sums[Key(v)] = sum + face;
                coat.Add(v);
            }
        }
        foreach (int v in triangles.Distinct())
            uv[v] = new Vector2(.315f+(points[v].z-wheel.z)*.025f, .685f+(points[v].y-wheel.y)*.025f);
        foreach (int v in coat) normals[v] = sums[Key(v)].normalized;
        mesh.uv = uv; mesh.normals = normals;
        mesh.RecalculateTangents();
        SaveMesh(mesh, KitFolder, report);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials = materials;
        var prefab = PrefabUtility.SaveAsPrefabAsset(part, KitFolder+"/Parts/"+name+".prefab");
        Object.DestroyImmediate(part);
        PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    private static Model SwanNeckWing(CoupeSurface surface, float halfSpan, float deckZ, float wingY)
    {
        var model = new Model();
        var foil = new[] { new Vector2(-.135f,-.005f), new Vector2(-.10f,.018f),
            new Vector2(.015f,.031f), new Vector2(.125f,.020f),
            new Vector2(.102f,-.006f), new Vector2(-.06f,-.016f) };
        float[] spans = { -halfSpan, -halfSpan*.7f, 0, halfSpan*.7f, halfSpan };
        Vector3 Point(int i, int j) => new Vector3(spans[i],
            wingY+foil[j].y+.012f*Mathf.Abs(spans[i]/halfSpan),
            deckZ+foil[j].x-.022f*Mathf.Abs(spans[i]/halfSpan));
        for (int i = 0; i < spans.Length-1; i++)
            for (int j = 0; j < foil.Length; j++)
            {
                int k = (j+1)%foil.Length;
                model.Quad(Point(i,j), Point(i+1,j), Point(i+1,k), Point(i,k),
                    new Vector3(0,(foil[j].y+foil[k].y)*.5f-.004f,(foil[j].x+foil[k].x)*.5f), j == 0 ? 0 : 1);
            }
        foreach (int i in new[] { 0, spans.Length-1 })
        {
            var center = Enumerable.Range(0,foil.Length).Select(j => Point(i,j)).Aggregate(Vector3.zero,(a,b) => a+b)/foil.Length;
            for (int j = 0; j < foil.Length; j++)
                model.Triangle(center, Point(i,j), Point(i,(j+1)%foil.Length), Vector3.right*(i == 0 ? -1 : 1), 1);
        }
        foreach (int sign in new[] { -1, 1 })
        {
            // Reverse the endplate profile only; keep the swan necks and foil fitted.
            model.Prism(new[] { new Vector2(.17f,-.065f),new Vector2(-.12f,-.045f),
                new Vector2(-.16f,.085f),new Vector2(-.10f,.105f),new Vector2(.12f,.055f) },
                new Vector3(sign*halfSpan,wingY,deckZ), Vector3.forward, Vector3.up, .016f);
            float x = sign*halfSpan*.54f, deckY = surface.TopBelow(x,deckZ+.11f,.70f);
            // Hook wraps above the foil: no conventional underside-mounted strut.
            var neck = new[] { new Vector2(.15f,deckY),new Vector2(.09f,deckY+.08f),
                new Vector2(-.045f,wingY+.075f),new Vector2(-.005f,wingY+.102f),
                new Vector2(.090f,wingY+.066f),new Vector2(.080f,wingY+.027f),
                new Vector2(.045f,wingY+.027f),new Vector2(.045f,wingY+.050f),
                new Vector2(.005f,wingY+.062f),new Vector2(.135f,deckY+.070f),
                new Vector2(.205f,deckY) };
            model.Prism(neck,new Vector3(x,0,deckZ),Vector3.forward,Vector3.up,.024f,1);
            model.Box(new Vector3(x,deckY+.006f,deckZ+.16f),new Vector3(.082f,.016f,.135f),1);
            foreach (float z in new[] { deckZ+.115f,deckZ+.20f })
                model.Tube(new Vector3(x,deckY+.014f,z),new Vector3(x,deckY+.020f,z),.0055f,0,8,2);
            model.Tube(new Vector3(x-.015f,wingY+.05f,deckZ+.057f),
                new Vector3(x+.015f,wingY+.05f,deckZ+.057f),.005f,0,8,2);
        }
        return model;
    }

    internal static Mesh StripStockAero(Mesh source, StringBuilder report)
    {
        var points = source.vertices;
        var weld = new Dictionary<Vector3Int, int>();
        var ids = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var key = Vector3Int.RoundToInt(points[i] * 100000);
            if (!weld.TryGetValue(key, out int id)) weld[key] = id = weld.Count;
            ids[i] = id;
        }
        var parent = Enumerable.Range(0, weld.Count).ToArray();
        int Root(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
        var triangles = source.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            parent[Root(ids[triangles[i+1]])] = Root(ids[triangles[i]]);
            parent[Root(ids[triangles[i+2]])] = Root(ids[triangles[i]]);
        }
        var groups = new Dictionary<int, Bounds>();
        foreach (int i in triangles)
        {
            int id = Root(ids[i]);
            if (!groups.TryGetValue(id, out var b)) b = new Bounds(points[i], Vector3.zero);
            b.Encapsulate(points[i]); groups[id] = b;
        }
        var removed = new HashSet<int>(groups.Where(p =>
            (p.Value.min.y > .55f && p.Value.max.y < .65f && p.Value.max.z < -1.29f) ||
            (p.Value.max.y < .21f && p.Value.max.z < -1.25f) ||
            (p.Value.max.y < .17f && p.Value.min.z > 1.26f && p.Value.size.x < .12f))
            .Select(p => p.Key));
        if (removed.Count != 7) throw new InvalidOperationException("Expected BMW stock spoiler, four tips and two fog inserts.");
        var mesh = Object.Instantiate(source);
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var input = source.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
                if (!removed.Contains(Root(ids[input[i]]))) kept.AddRange(new[] { input[i], input[i+1], input[i+2] });
            mesh.SetTriangles(kept, s);
        }
        report.AppendLine("- Removed seven disconnected stock spoiler/exhaust/fog-insert islands from the derived shell only.");
        return mesh;
    }

    private static Model Bumper(Mesh source, bool rear, float bottom)
    {
        float top = rear ? .315f : .270f;
        var cuts = new List<Bounds> {
            Limits(new Vector3(-3,top,-3), new Vector3(3,3,3)),
            rear ? Limits(new Vector3(-3,-3,-1.12f), new Vector3(3,3,3)) :
                Limits(new Vector3(-3,-3,-3), new Vector3(3,3,1.15f))
        };
        var skin = CutShell(source, cuts);
        var points = skin.vertices;
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i];
            float seam = rear ? Mathf.InverseLerp(-1.12f,-1.25f,p.z) : Mathf.InverseLerp(1.15f,1.25f,p.z);
            float low = Mathf.InverseLerp(top,.07f,p.y) * seam;
            p.x += Mathf.Sign(p.x) * (rear ? .100f : .095f) * low *
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,.50f,Mathf.Abs(p.x)));
            p.y += (bottom+.014f-.05172f) * Mathf.InverseLerp(.20f,.05172f,p.y) * seam;
            p.z += (rear ? -.024f : .023f) * low;
            points[i] = p;
        }
        skin.vertices = points; skin.RecalculateNormals(); skin.RecalculateBounds();
        var model = new Model();
        if (rear)
        {
            var holes = new List<Bounds>();
            foreach (int sign in new[] { -1, 1 })
                holes.Add(Limits(new Vector3(sign < 0 ? -.51f : .30f,-1,-2),
                    new Vector3(sign < 0 ? -.30f : .51f,.174f,-1.12f)));
            var open = CutShell(skin, holes);
            model.AppendMesh(open);
            Object.DestroyImmediate(open);
            model.Box(new Vector3(0,.190f,-1.416f),new Vector3(1.08f,.034f,.030f),1);
            model.Box(new Vector3(0,.112f,-1.416f),new Vector3(.56f,.122f,.030f),1);
            foreach (int sign in new[] { -1, 1 })
            {
                model.Box(new Vector3(sign*.527f,.118f,-1.416f),new Vector3(.032f,.15f,.030f),1);
                model.Box(new Vector3(sign*.405f,.052f,-1.416f),new Vector3(.25f,.018f,.030f),1);
                model.Prism(new[] { new Vector2(-1.13f,.16f),new Vector2(-1.35f,.195f),
                    new Vector2(-1.465f,.104f),new Vector2(-1.43f,bottom+.003f),new Vector2(-1.15f,.09f) },
                    new Vector3(sign*.616f,0,0),Vector3.forward,Vector3.up,.065f);
            }
        }
        else
        {
            // Actual cut-through apertures with recessed walls, not black decals.
            var fascia = new CoupeSurface(skin, .5754f);
            var holes = new List<Bounds>();
            foreach (var hole in new[] { new Vector4(-.275f,.275f,.095f,.220f),
                new Vector4(-.505f,-.355f,.103f,.197f),new Vector4(.355f,.505f,.103f,.197f) })
            {
                holes.Add(Limits(new Vector3(hole.x,hole.z,1.15f),new Vector3(hole.y,hole.w,2)));
                Vector3 Face(float x, float y)
                {
                    if (fascia.Ray(new Vector3(x,y,3), Vector3.back, out var p)) return p;
                    return new Vector3(x,y,1.385f-.33f*x*x);
                }
                var rim = new[] { Face(hole.x,hole.z),Face(hole.y,hole.z),Face(hole.y,hole.w),Face(hole.x,hole.w) };
                var center = rim.Aggregate(Vector3.zero,(a,b) => a+b)*.25f;
                var back = rim.Select(p => p-Vector3.forward*.065f).ToArray();
                for (int i = 0; i < 4; i++)
                {
                    int j = (i+1)%4;
                    model.Quad(rim[i],rim[j],back[j],back[i],center-(rim[i]+rim[j])*.5f,1);
                }
                model.Quad(back[0],back[1],back[2],back[3],Vector3.forward,1);
                for (int bar = 1; bar <= (hole.y-hole.x > .3f ? 11 : 3); bar++)
                {
                    float x = Mathf.Lerp(hole.x,hole.y,bar/(hole.y-hole.x > .3f ? 12f : 4f));
                    var a = Face(x,hole.z)-Vector3.forward*.035f;
                    var b = Face(x,hole.w)-Vector3.forward*.035f;
                    model.Tube(a,b,.0017f,0,6,1);
                }
            }
            var open = CutShell(skin, holes);
            model.AppendMesh(open);
            Object.DestroyImmediate(open);
            foreach (int sign in new[] { -1, 1 })
            {
                var anchor = new Vector3(sign*.235f,.195f,1.365f);
                if (fascia.Ray(new Vector3(sign*.235f,.235f,3),Vector3.back,out var p)) anchor = p;
                var foot = new Vector3(sign*.265f,bottom+.005f,1.464f);
                model.Tube(foot,anchor,.0030f,0,10,2);
                model.Tube(foot,foot+Vector3.up*.005f,.007f,0,8,2);
                model.Prism(new[] { new Vector2(1.12f,.14f),new Vector2(1.28f,.13f),
                    new Vector2(1.345f,.072f),new Vector2(1.21f,.065f) },
                    new Vector3(sign*.618f,0,0),Vector3.forward,Vector3.up,.055f);
            }
        }
        Object.DestroyImmediate(skin);
        return model;
    }

    [MenuItem("Tools/Chasing Horizon/BMW M3 Widebody/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve or move the existing BMW kit before generating a replacement.");
        foreach (string name in new[] { "Meshes", "Parts", "Previews" }) Directory.CreateDirectory(KitFolder+"/"+name);
        Directory.CreateDirectory("Assets/Resources/Garage");
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            car.name = "BMW M3 Widebody - Inspection";
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            original = VehicleMesh(car);
            var report = new StringBuilder("# BMW M3 — reference widebody\n\n");
            report.AppendLine("Reference: BMW M3 Widebody Kit.png. E36-specific rounded bolt-on arches, deep rectangular intakes, twin hood louvers and swan-neck GT aero. Stock prefab, source art, scenes and physics unchanged.\n");
            fit = StripStockAero(original,report);
            var surface = new CoupeSurface(fit,.5754f);
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            const float bottom = .055f, width = .6874f, rearZ = -1.414f;
            const float hoodHalf = .34f, hoodRear = .55f, hoodFront = 1.17f;
            var removals = new List<Bounds> {
                Limits(new Vector3(-3,-3,1.15f),new Vector3(3,.270f,3)),
                Limits(new Vector3(-3,-3,-3),new Vector3(3,.315f,-1.12f)),
                Limits(new Vector3(-hoodHalf,.39f,hoodRear),new Vector3(hoodHalf,.56f,hoodFront))
            };
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot,true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            body.transform.localScale = Vector3.one;
            var shell = CutShell(fit,removals);
            shell.name = "BMW M3 - fitted widebody base shell";
            SaveMesh(shell,KitFolder,report);
            body.sharedMesh = shell;
            var inkCuts = new List<Bounds>(removals) {
                Limits(new Vector3(-.44f,.55f,-1.42f),new Vector3(.44f,.66f,-1.29f))
            };
            RetainBodyInk(car,inkCuts,report);
            MakeVisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0],trim,
                AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat"),trim,trim };
            var kit = new GameObject("BMW M3 Reference Widebody Kit");
            kit.transform.SetParent(pivot,false);
            foreach (int sign in new[] { -1, 1 })
            {
                SaveFender(surface,front,radius,sign,false,kit.transform,materials,report);
                SaveFender(surface,rear,radius,sign,true,kit.transform,materials,report);
                SavePart(SideSkirt(surface,sign,front.z-radius-.025f,rear.z+radius+.025f,bottom),
                    (sign < 0 ? "Left" : "Right")+" BMW M3 Extended Side Skirt",KitFolder,kit.transform,materials,report);
            }
            SavePart(Bumper(fit,false,bottom),"BMW M3 Front Bumper - Recessed Intakes and Splitter Stays",KitFolder,kit.transform,materials,report);
            SavePart(FrontSplitter(width+.012f,1.386f,bottom),"BMW M3 Front Splitter",KitFolder,kit.transform,materials,report);
            SavePart(VentedHood(surface,fit,hoodHalf,hoodRear,hoodFront,.39f,.56f),
                "BMW M3 Twin Louver Vented Hood",KitFolder,kit.transform,materials,report);
            SavePart(Bumper(fit,true,bottom),"BMW M3 Rear Bumper - Quad Exhaust Surround",KitFolder,kit.transform,materials,report);
            SavePart(Diffuser(rearZ,bottom,width),"BMW M3 Five Fin Rear Diffuser",KitFolder,kit.transform,materials,report);
            SavePart(SwanNeckWing(surface,width+.012f,-1.25f,.875f),"BMW M3 Swan Neck GT Wing",KitFolder,kit.transform,materials,report);
            SavePart(QuadExhaust(width,bottom+.045f,rearZ),"BMW M3 Quad Hollow Exhaust",KitFolder,kit.transform,materials,report);
            foreach (string name in new[] { "FL", "FR", "RL", "RR" })
            {
                var wheel = car.transform.Find(name);
                wheel.localScale = Vector3.Scale(wheel.localScale,new Vector3(1.09f,1,1));
                var b = wheel.GetComponent<Renderer>().bounds;
                float sign = Mathf.Sign(wheel.localPosition.x), outer = sign > 0 ? b.max.x : -b.min.x;
                wheel.localPosition += Vector3.right*sign*(surface.halfWidth+(name[0] == 'F' ? .096f : .112f)-.013f-outer);
            }
            ValidateFit(car,kit.transform,report);
            PrefabUtility.SaveAsPrefabAsset(kit,KitFolder+"/BMW M3 Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car,KitFolder+"/BMW M3 Widebody - Inspection.prefab");
            Connect(car,shell,width,bottom,rearZ);
            RenderKitViews(car);
            report.AppendLine("\n13 separately reusable native part prefabs. Original kidney grille, headlamps/amber corners, cabin/glazing, doors and functioning rear lamps retained. Rounded smooth-normal, continuous-palette riveted flares; dark gaskets; alloy fasteners; deep front intakes; splitter with two stays; twin recessed hood louvers; extended sills; five-fin diffuser; four hollow tips; fixed swan-neck GT wing with painted endplates.");
            report.AppendLine("\nGarage > BMW M3 > Customize > Body Kit > Riveted Widebody. Factory restores exact original meshes, ink, stance and exhaust outlets. All eight garage paints work; rubber, metal and black ducts remain fixed. No runtime mesh generation; no source, scene or handling changes.");
            File.WriteAllText(KitFolder+"/README.md",report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            File.WriteAllText("Library/BmwM3WidebodyValidation.result","PASS: 13 persistent parts; finite mesh data; normals/winding; UV0/UV1; four tyre clearances; road clearance; six previews.\n"+report);
            Debug.Log("BMW M3 WIDEBODY BAKE PASSED");
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    private static void RetainBodyInk(GameObject car, List<Bounds> cuts, StringBuilder report)
    {
        var filter = car.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>();
        var source = filter.sharedMesh; var points = source.vertices; var triangles = source.triangles;
        var matrix = car.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var kept = new List<int>();
        for (int i = 0; i < triangles.Length; i += 6)
        {
            var a = matrix.MultiplyPoint3x4(points[triangles[i]]);
            var b = matrix.MultiplyPoint3x4(points[triangles[i+2]]);
            if (cuts.Any(box => box.Contains(a) || box.Contains(b) || box.Contains((a+b)*.5f))) continue;
            for (int j = 0; j < 6; j++) kept.Add(triangles[i+j]);
        }
        var mesh = Object.Instantiate(source);
        mesh.name = "BMW M3 - retained original panel ink";
        mesh.SetTriangles(kept, 0);
        AssetDatabase.CreateAsset(mesh, KitFolder+"/Meshes/"+mesh.name+".asset");
        filter.sharedMesh = mesh;
        report.AppendLine("- Original door/glass/grille panel-ink streams retained outside replaced panels; brake-lamp ink untouched.");
    }

    private static void Connect(GameObject fitted, Mesh shell, float width, float bottom, float rearZ)
    {
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var stockBody = stock.transform.Find("Car body/Body");
        var mesh = Object.Instantiate(shell);
        mesh.name = "BMW M3 - garage fitted body";
        // Preserve the live FBX Body's 100x scale, rotation, child glass and ink.
        var matrix = stockBody.worldToLocalMatrix * stock.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh, Output+"/BMW M3 - garage fitted body.asset");
        var definition = ScriptableObject.CreateInstance<BmwM3BodyKitDefinition>();
        definition.body = mesh;
        definition.bodyInk = fitted.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/BMW M3 Widebody Kit.prefab");
        string[] names = { "FL", "FR", "RL", "RR" };
        definition.wheelOffsets = new Vector3[4]; definition.wheelScaleMultipliers = new Vector3[4];
        for (int i = 0; i < names.Length; i++)
        {
            var a = stock.transform.Find(names[i]); var b = fitted.transform.Find(names[i]);
            definition.wheelOffsets[i] = b.localPosition - a.localPosition;
            definition.wheelScaleMultipliers[i] = new Vector3(b.localScale.x/a.localScale.x,
                b.localScale.y/a.localScale.y, b.localScale.z/a.localScale.z);
        }
        definition.exhaustOutlets = new[] { -width*.67f, -width*.54f, width*.54f, width*.67f }
            .Select(x => new Vector3(x, bottom+.045f, rearZ-.062f)).ToArray();
        AssetDatabase.CreateAsset(definition, ResourcePath);
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssets();
    }

    internal static void MakeVisualOnly(GameObject car)
    {
        // Destroy dependents before their required controller/rigidbody.
        foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true).Where(c => !(c is ArcadeCarController))) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<ArcadeCarController>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
    }

    [MenuItem("Tools/Chasing Horizon/BMW M3 Widebody/Refresh Inspection Views")]
    public static void RefreshViews()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/BMW M3 Widebody - Inspection.prefab");
        try { RenderKitViews(car); }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        AssetDatabase.Refresh();
    }

    private static void RenderKitViews(GameObject source)
    {
        // The wide splitter and tall swan neck need more framing than stock cars.
        var preview = new PreviewRenderUtility();
        try
        {
            var visual = Object.Instantiate(source);
            MakeVisualOnly(visual);
            foreach (var light in visual.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(light);
            visual.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            preview.AddSingleGO(visual);
            preview.cameraFieldOfView = 27;
            preview.camera.nearClipPlane = .05f; preview.camera.farClipPlane = 30;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.12f,.15f,.19f);
            preview.ambientColor = new Color(.46f,.48f,.53f);
            preview.lights[0].intensity = 1.4f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40,-35,0);
            preview.lights[1].intensity = .65f;
            preview.lights[1].transform.rotation = Quaternion.Euler(25,140,0);
            var positions = new[] { new Vector3(3.45f,1.47f,4.485f),new Vector3(-3.45f,1.41f,-4.485f),
                new Vector3(5,.43f,0),new Vector3(0,.43f,5),new Vector3(0,.43f,-5),new Vector3(0,6,.001f) };
            string[] names = { "FrontQuarter","RearQuarter","Side","Front","Rear","Top" };
            for (int i = 0; i < positions.Length; i++)
            {
                preview.camera.transform.position = positions[i];
                preview.camera.transform.LookAt(new Vector3(0,.43f,0));
                preview.camera.orthographic = i >= 2;
                preview.camera.orthographicSize = i == 2 ? 1.22f : i == 5 ? 1.63f : .67f;
                preview.BeginStaticPreview(new Rect(0,0,1280,960));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes(KitFolder+"/Previews/BMW M3 Widebody-"+names[i]+".png",texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
        }
        finally { preview.Cleanup(); }
    }

    [MenuItem("Tools/Chasing Horizon/BMW M3 Widebody/Inspect Source")]
    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var report = new StringBuilder();
            foreach (var filter in car.GetComponentsInChildren<MeshFilter>(true))
            {
                var matrix = car.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var points = filter.sharedMesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var point in points) bounds.Encapsulate(point);
                report.AppendLine(filter.name + " | " + bounds.min.ToString("F5") + " / " + bounds.max.ToString("F5"));
            }
            var mesh = VehicleMesh(car);
            var obj = new StringBuilder();
            foreach (var p in mesh.vertices) obj.AppendLine(FormattableString.Invariant($"v {p.x:R} {p.y:R} {p.z:R}"));
            foreach (var uv in mesh.uv) obj.AppendLine(FormattableString.Invariant($"vt {uv.x:R} {uv.y:R}"));
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
                obj.AppendLine($"f {triangles[i]+1} {triangles[i+1]+1} {triangles[i+2]+1}");
            File.WriteAllText("Library/BmwM3Source.obj", obj.ToString());
            File.WriteAllText("Library/BmwM3Source.txt", report.ToString());
            Object.DestroyImmediate(mesh);
            MakeVisualOnly(car);
            RenderViews(car, "Library/BmwM3Source", .40f);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }
}
