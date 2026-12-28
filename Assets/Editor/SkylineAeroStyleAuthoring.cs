using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// A separate editor bake. Original FBX, Factory/Widebody art and vehicle physics stay intact.
public static class SkylineAeroStyleAuthoring
{
    public const string Output = "Assets/3D Models/Cars/Skyline Aero Style";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/SkylineAeroStyle.asset";
    public const int PartCount = 15;
    public static readonly Vector3 Outlet = new Vector3(-.395f, .108f, -1.455f);
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };

    internal static List<Bounds> Cuts() => new List<Bounds> {
        Limits(new Vector3(-3,-3,1.080f), new Vector3(3,.350f,3)),
        Limits(new Vector3(-3,-3,-3), new Vector3(3,.365f,-1.100f)),
        Limits(new Vector3(-.350f,.400f,.550f), new Vector3(.350f,.590f,1.180f))
    }.Concat(SkylineAeroStyleRevision.VentCuts()).ToList();

    internal static Model Fender(CoupeSurface surface, Vector3 wheel, float radius, int sign, bool rear)
    {
        const int segments = 40, rows = 5;
        var grid = new Vector3[segments + 1, rows];
        var inner = new Vector3[segments + 1, rows];
        float[] offsets = { .092f, .070f, .035f, .006f, 0 };
        float lip = rear ? .643f : .627f;
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Lerp(-24, 204, i / (float)segments) * Mathf.Deg2Rad;
            float sy = Mathf.Sin(angle), sz = Mathf.Cos(angle), opening = radius + .020f;
            // Narrow the rear mounting flange of the front fender so it blends
            // into the adjacent duct frame instead of covering the vent mouth.
            float taper = rear ? 0 : Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.45f,-1,sz));
            float[] rowOffsets = (float[])offsets.Clone();
            rowOffsets[0] -= taper*.032f; rowOffsets[1] -= taper*.020f; rowOffsets[2] -= taper*.005f;
            float y = wheel.y + sy * (opening + rowOffsets[0]), z = wheel.z + sz * (opening + rowOffsets[0]);
            float drop = 0;
            if (sy > .15f && surface.Ray(new Vector3(sign * .44f, 3, z), Vector3.down, out var shoulder))
                drop = Mathf.Max(0, y - Mathf.Max(wheel.y + sy * (opening + .025f), shoulder.y - .004f));
            float stock = surface.Side(sign, y - drop, z, .531f);
            float[] widths = { stock + .002f, stock + .015f, Mathf.Lerp(stock, lip, .82f), lip, lip - .010f };
            for (int j = 0; j < rows; j++)
            {
                var p = new Vector3(sign * widths[j],
                    wheel.y + sy * (opening + rowOffsets[j]) - drop * (j < 2 ? 1 : j == 2 ? .45f : 0),
                    wheel.z + sz * (opening + rowOffsets[j]));
                if (surface.Ray(new Vector3(sign * 3, p.y, p.z), Vector3.left * sign, out var skin) &&
                    Mathf.Abs(skin.x) > .45f)
                    p.x = sign * Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(skin.x) + .004f);
                grid[i, j] = p;
                inner[i, j] = BodyKitFenderLinerAuthoring.InsidePoint(p, wheel, radius, sign, j / 4f);
            }
        }
        var m = new Model();
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows - 1; j++)
            {
                var normal = j == 3 ? new Vector3(0, wheel.y - grid[i, j].y, wheel.z - grid[i, j].z) : Vector3.right * sign;
                m.Quad(grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1], normal);
                m.Quad(inner[i, j], inner[i, j + 1], inner[i + 1, j + 1], inner[i + 1, j], -normal, 1);
            }
            foreach (int j in new[] { 0, rows - 1 })
            {
                var radial = new Vector3(0, grid[i, j].y - wheel.y, grid[i, j].z - wheel.z);
                m.Quad(grid[i, j], inner[i, j], inner[i + 1, j], grid[i + 1, j], radial * (j == 0 ? 1 : -1), j == 0 ? 0 : 1);
            }
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows - 1; j++)
                m.Quad(grid[i, j], grid[i, j + 1], inner[i, j + 1], inner[i, j],
                    BodyKitFenderLinerAuthoring.EndNormal(i == 0 ? -24 : 204, i == 0));
        return m;
    }

    private static void SmoothPaint(Mesh mesh)
    {
        // Smooth welded exterior only; retain hard seams against the dark wheel-well.
        var p = mesh.vertices; var n = mesh.normals; var t = mesh.GetTriangles(0);
        var sums = new Dictionary<Vector3Int, Vector3>();
        Vector3Int Key(int i) => Vector3Int.RoundToInt(p[i] * 1000000);
        for (int i = 0; i < t.Length; i += 3)
        {
            var face = Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]);
            foreach (int v in new[] { t[i], t[i + 1], t[i + 2] })
            {
                sums.TryGetValue(Key(v), out var sum); sums[Key(v)] = sum + face;
            }
        }
        foreach (int v in t.Distinct()) n[v] = sums[Key(v)].normalized;
        mesh.normals = n; mesh.RecalculateTangents();
    }

    private static Model Bumper(Mesh source, bool rear)
    {
        return rear ? SkylineAeroStyleRevision.RearBumper(source) : SkylineAeroStyleRevision.FrontBumper(source);
    }

    private static Model Splitter()
    {
        return SkylineAeroStyleRevision.Splitter();
    }

    private static Model Skirt(CoupeSurface surface, int sign, float front, float rear)
    {
        var m = new Model();
        float[] stations = { rear,Mathf.Lerp(rear,front,.13f),Mathf.Lerp(rear,front,.87f),front };
        var grid = new Vector3[4][];
        for (int i = 0; i < 4; i++)
        {
            float z = stations[i], stock = surface.Side(sign,.13f,z,.52f), lip = i == 0 || i == 3 ? .636f : .618f;
            grid[i] = new[] {
                new Vector3(sign*(stock-.008f),.145f,z),new Vector3(sign*lip,.119f,z),
                new Vector3(sign*(lip-.045f),.086f,z),new Vector3(sign*(lip+.008f),.061f,z),
                new Vector3(sign*(lip+.008f),.046f,z),new Vector3(sign*(stock-.015f),.046f,z)
            };
        }
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 6; j++)
            {
                int k = (j+1)%6;
                var center = new Vector3(sign*.55f,.095f,stations[i]);
                m.Quad(grid[i][j],grid[i+1][j],grid[i+1][k],grid[i][k],
                    (grid[i][j]+grid[i][k])*.5f-center, j == 1 ? 1 : 0);
            }
        foreach (int i in new[] { 0,3 })
            for (int j = 1; j < 5; j++)
                m.Triangle(grid[i][0],grid[i][j],grid[i][j+1],Vector3.forward*(i == 0 ? -1 : 1));
        return m;
    }

    private static Model SideDucts(CoupeSurface surface, Vector3 front, float radius)
    {
        return SkylineAeroStyleRevision.FenderDucts(surface,front,radius);
    }

    private static Model Hood(CoupeSurface surface, Mesh source)
    {
        var m = new Model();
        var limits = new List<Bounds> {
            Limits(new Vector3(-3,-3,-3),new Vector3(-.350f,3,3)),
            Limits(new Vector3(.350f,-3,-3),new Vector3(3,3,3)),
            Limits(new Vector3(-3,-3,-3),new Vector3(3,.400f,3)),
            Limits(new Vector3(-3,.590f,-3),new Vector3(3,3,3)),
            Limits(new Vector3(-3,-3,-3),new Vector3(3,3,.550f)),
            Limits(new Vector3(-3,-3,1.180f),new Vector3(3,3,3))
        };
        var openings = new List<(float x0,float x1,float z0,float z1,int blades)> {
            (-.160f,.160f,.790f,.970f,0),(-.285f,-.245f,.790f,1.055f,5),(.245f,.285f,.790f,1.055f,5)
        };
        foreach (var vent in openings)
            limits.Add(Limits(new Vector3(vent.x0,.39f,vent.z0),new Vector3(vent.x1,.60f,vent.z1)));
        var skin = CutShell(source,limits);
        m.AppendThinSkin(skin,.008f); Object.DestroyImmediate(skin);
        foreach (var vent in openings)
        {
            Vector3 P(float x,float z) => new Vector3(x,surface.Top(x,z),z);
            var rim = new[] { P(vent.x0,vent.z0),P(vent.x1,vent.z0),P(vent.x1,vent.z1),P(vent.x0,vent.z1) };
            float floor = rim.Min(p=>p.y)-.047f;
            var center = rim.Aggregate(Vector3.zero,(sum,p)=>sum+p)/4;
            for (int i = 0; i < 4; i++)
            {
                int j = (i+1)%4;
                var a = rim[i]-Vector3.up*.008f; var b = rim[j]-Vector3.up*.008f;
                m.Quad(a,b,new Vector3(b.x,floor,b.z),new Vector3(a.x,floor,a.z),center-(a+b)*.5f,1);
            }
            m.Box(new Vector3((vent.x0+vent.x1)*.5f,floor-.003f,(vent.z0+vent.z1)*.5f),
                new Vector3(vent.x1-vent.x0,.006f,vent.z1-vent.z0),1);
            if (vent.blades == 0)
            {
                // Central V2 extractor: a raised rear bridge, with an open dark throat.
                var a = rim[0]+Vector3.up*.025f; var b = rim[1]+Vector3.up*.025f;
                var c = P(vent.x1,vent.z0-.065f); var d = P(vent.x0,vent.z0-.065f);
                m.Quad(a,b,c,d,Vector3.up);
                m.Quad(a,d,rim[0],rim[0]+Vector3.forward*.045f,Vector3.left);
                m.Quad(b,rim[1]+Vector3.forward*.045f,rim[1],c,Vector3.right);
                m.Quad(a,b,b-Vector3.up*.008f,a-Vector3.up*.008f,Vector3.forward,1);
            }
            else
                for (int i = 0; i < vent.blades; i++)
                {
                    float z = Mathf.Lerp(vent.z0,vent.z1,(i+.35f)/vent.blades);
                    float y = Mathf.Min(surface.Top(vent.x0,z),surface.Top(vent.x1,z))-.007f;
                    m.Prism(new[] { new Vector2(z,y),new Vector2(z+.025f,y-.012f),
                        new Vector2(z+.025f,y-.018f),new Vector2(z,y-.006f) },
                        new Vector3((vent.x0+vent.x1)*.5f,0,0),Vector3.forward,Vector3.up,vent.x1-vent.x0,1);
                }
        }
        return m;
    }

    private static Model Wing(CoupeSurface surface)
    {
        var m = new Model();
        const float span = .655f, z = -1.205f, y = .810f;
        var foil = new[] { new Vector2(-.105f,-.004f),new Vector2(-.075f,.016f),
            new Vector2(.070f,.022f),new Vector2(.112f,.009f),new Vector2(.075f,-.010f),new Vector2(-.065f,-.014f) };
        m.Prism(foil,new Vector3(0,y,z),Vector3.forward,Vector3.up,span*2);
        foreach (int sign in new[] { -1,1 })
        {
            m.Prism(new[] { new Vector2(-.140f,-.065f),new Vector2(.115f,-.050f),
                new Vector2(.125f,.052f),new Vector2(.095f,.065f),new Vector2(-.135f,.035f) },
                new Vector3(sign*span,y,z),Vector3.forward,Vector3.up,.018f);
            float x = sign*.365f, baseY = surface.TopBelow(x,z+.045f,.625f);
            m.Prism(new[] { new Vector2(z+.075f,baseY),new Vector2(z-.025f,y-.011f),
                new Vector2(z-.080f,y-.011f),new Vector2(z+.015f,baseY) },
                new Vector3(x,0,0),Vector3.forward,Vector3.up,.027f,1);
            m.Box(new Vector3(x,baseY+.005f,z+.044f),new Vector3(.066f,.014f,.130f),1);
        }
        return m;
    }

    private static Model Louvers(CoupeSurface surface)
    {
        var m = new Model();
        // Each blade is individually fitted to the sloped original rear glass.
        float[] z = { -.985f,-.928f,-.871f,-.814f,-.757f,-.700f,-.643f };
        for (int i = 0; i < z.Length; i++)
        {
            float half = Mathf.Lerp(.397f,.343f,i/6f);
            float a = z[i], b = a+.052f;
            Vector3 P(float x,float zz,float lift) => new Vector3(x,surface.Top(x,zz)+lift,zz);
            const int spans = 20;
            for (int j = 0; j < spans; j++)
            {
                float u = j/(float)spans, v = (j+1)/(float)spans;
                var p0 = P(Mathf.Lerp(-half,half,u),a,.050f);
                var p1 = P(Mathf.Lerp(-half,half,v),a,.050f);
                var p2 = P(Mathf.Lerp(-half+.009f,half-.009f,v),b,.023f);
                var p3 = P(Mathf.Lerp(-half+.009f,half-.009f,u),b,.023f);
                m.Quad(p0,p1,p2,p3,Vector3.up,3);
                m.Quad(p0-Vector3.up*.008f,p3-Vector3.up*.008f,p2-Vector3.up*.008f,p1-Vector3.up*.008f,Vector3.down,1);
                m.Quad(p0,p0-Vector3.up*.008f,p1-Vector3.up*.008f,p1,Vector3.back,1);
                m.Quad(p3,p2,p2-Vector3.up*.008f,p3-Vector3.up*.008f,Vector3.forward,1);
                if (j == 0) m.Quad(p0,p3,p3-Vector3.up*.008f,p0-Vector3.up*.008f,Vector3.left,3);
                if (j == spans-1) m.Quad(p1,p1-Vector3.up*.008f,p2-Vector3.up*.008f,p2,Vector3.right,3);
            }
        }
        foreach (int sign in new[] { -1,1 })
        {
            var a = new Vector3(sign*.394f,surface.Top(sign*.394f,-.985f)+.010f,-.985f);
            var b = new Vector3(sign*.341f,surface.Top(sign*.341f,-.576f)+.012f,-.576f);
            m.Tube(a,b,.010f,0,8,1);
        }
        return m;
    }

    // Refinements keep existing asset identities and all prefab references.
    [MenuItem("Tools/Chasing Horizon/Skyline Aero Style/Refine Fitted Surfaces")]
    public static void RefineSurfaces()
    {
        SkylineAeroStyleRevision.Rebuild();
    }

    public static void RefreshViews()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/Skyline Aero Style - Inspection.prefab");
        try
        {
            ValidateFit(car,car.transform.Find("Car body/Skyline Reference Aero Style Kit"),new StringBuilder(),PartCount);
            RenderViews(car,KitFolder+"/Previews/Skyline Aero Style",.425f);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
    }

    private static Model RearDiffuser()
    {
        return SkylineAeroStyleRevision.Diffuser();
    }

    private static Model Exhaust()
    {
        var m = new Model();
        m.Tube(Outlet+Vector3.forward*.235f,Outlet,.056f,.0445f,32,2);
        m.Tube(Outlet+Vector3.forward*.008f,Outlet-Vector3.forward*.003f,.058f,.0445f,32,2);
        m.Tube(Outlet+Vector3.forward*.215f,Outlet+Vector3.forward*.212f,.044f,0,32,1);
        return m;
    }

    [MenuItem("Tools/Chasing Horizon/Skyline Aero Style/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Aero Style already exists. Preserve its assets before rebuilding.");
        foreach (string folder in new[] { "Meshes","Parts","Previews" }) Directory.CreateDirectory(KitFolder+"/"+folder);
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(SkylineWidebodyAuthoring.Source);
        Mesh source = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            car.name = "Skyline Aero Style - Inspection";
            var report = new StringBuilder("# Skyline — Aero Style\n\nReference: Blue Skyline Aero Style Kit.png.\n");
            source = SkylineWidebodyAuthoring.VehicleMesh(car);
            fit = SkylineWidebodyAuthoring.StripStockAero(source,report);
            var surface = new CoupeSurface(fit,.53082f);
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            var shell = CutShell(fit,Cuts()); shell.name = "Skyline Aero Style Fitted Shell";
            SkylineAeroStyleRevision.CleanClippedShell(shell);
            SaveMesh(shell,KitFolder,report);
            var inkCuts = Cuts();
            inkCuts.Add(Limits(new Vector3(-1,.591f,-1.45f),new Vector3(1,.85f,-1.10f)));
            foreach (var axle in new[] { front,rear })
                foreach (int sign in new[] { -1,1 })
                    inkCuts.Add(Limits(new Vector3(sign < 0 ? -1 : .45f,-.05f,axle.z-radius-.13f),
                        new Vector3(sign < 0 ? -.45f : 1,.59f,axle.z+radius+.13f)));
            RetainOriginalInk(car,inkCuts,KitFolder,report);
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
            var lamps = pivot.Find("Brake Lights").GetComponent<MeshFilter>();
            var lenses = CutShell(lamps.sharedMesh,new List<Bounds> { Cuts()[1] });
            lenses.name = "Skyline Aero Style Round Tail Lamps"; SaveMesh(lenses,KitFolder,report);
            lamps.sharedMesh = lenses;
            var brakeInk = lamps.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot,true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            body.transform.localScale = Vector3.one; body.sharedMesh = shell;
            foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true).Where(c=>!(c is ArcadeCarController))) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<ArcadeCarController>(true)) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            Material ColorMaterial(string name,Color color,CarFinish finish = CarFinish.Automatic)
            {
                var mat = GarageAuthoring.PartMaterial(trim, name, finish);
                mat.SetColor("_BaseColor",color); mat.SetFloat("_OutlineWidth",.001f);
                AssetDatabase.CreateAsset(mat,Output+"/"+name+".mat"); return mat;
            }
            var graphite = ColorMaterial("Aero Graphite",new Color(.17f,.15f,.205f,1),CarFinish.Graphite);
            var reflector = ColorMaterial("Aero Red Reflector",new Color(.95f,.008f,.018f,1));
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0],trim,
                AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat"),graphite,reflector };
            var kit = new GameObject("Skyline Reference Aero Style Kit"); kit.transform.SetParent(pivot,false);
            foreach (int sign in new[] { -1,1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                foreach (bool back in new[] { false,true })
                {
                    string name = side+" Smooth "+(back ? "Rear" : "Front")+" Aero Fender";
                    var part = SavePart(Fender(surface,back ? rear : front,radius,sign,back),name,KitFolder,kit.transform,materials,report);
                    var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                    SmoothPaint(mesh); ValidateMesh(mesh,report); EditorUtility.SetDirty(mesh);
                }
                SavePart(Skirt(surface,sign,front.z-radius-.040f,rear.z+radius+.040f),
                    side+" Sculpted V2 Side Skirt",KitFolder,kit.transform,materials,report);
            }
            SavePart(Bumper(fit,false),"Aero Front Bumper - Deep Intakes and Amber Markers",KitFolder,kit.transform,materials,report);
            SavePart(Splitter(),"Painted Aero Front Splitter",KitFolder,kit.transform,materials,report);
            SavePart(Hood(surface,fit),"V2 Central Extractor and Twin Louver Hood",KitFolder,kit.transform,materials,report);
            SavePart(Bumper(fit,true),"Aero Rear Bumper - Raised Diffuser Surround",KitFolder,kit.transform,materials,report);
            SavePart(RearDiffuser(),"V2 Rear Diffuser and Red Reflector",KitFolder,kit.transform,materials,report);
            SavePart(Wing(surface),"V2 Blue Airfoil Rear Wing",KitFolder,kit.transform,materials,report);
            SavePart(Louvers(surface),"Seven Blade Rear Window Louvers",KitFolder,kit.transform,materials,report);
            SavePart(Exhaust(),"Single Large Bore Left Exhaust",KitFolder,kit.transform,materials,report);
            SavePart(SideDucts(surface,front,radius),"Recessed Side Ducts and Bumper Gills",KitFolder,kit.transform,materials,report);
            foreach (var filter in kit.GetComponentsInChildren<MeshFilter>().Where(f=>
                f.name.Contains("Bumper") || f.name.Contains("Side Ducts")))
            {
                SkylineAeroStyleRevision.SmoothPaint(filter.sharedMesh);
                ValidateMesh(filter.sharedMesh,report); EditorUtility.SetDirty(filter.sharedMesh);
            }
            SkylineAeroStyleRevision.ConfigureMaterials();
            // Four fenders + two skirts + nine assemblies = fifteen separately reusable pieces.
            foreach (string name in Wheels)
            {
                var wheel = car.transform.Find(name);
                wheel.localScale = Vector3.Scale(wheel.localScale,new Vector3(1.06f,1,1));
                var b = wheel.GetComponent<Renderer>().bounds; var p = wheel.localPosition;
                float sign = Mathf.Sign(p.x), outer = sign > 0 ? b.max.x : -b.min.x;
                float target = (name[0] == 'F' ? .627f : .643f)-.018f;
                p.x += sign*(target-outer); wheel.localPosition = p;
            }
            ValidateFit(car,kit.transform,report,PartCount);
            PrefabUtility.SaveAsPrefabAsset(kit,KitFolder+"/Skyline Aero Style Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car,KitFolder+"/Skyline Aero Style - Inspection.prefab");
            var stock = AssetDatabase.LoadAssetAtPath<GameObject>(SkylineWidebodyAuthoring.Source);
            var matrix = stock.transform.Find("Car body/Body").worldToLocalMatrix*stock.transform.localToWorldMatrix;
            var runtime = Object.Instantiate(shell); runtime.name = "Skyline Aero Style Garage Body";
            runtime.vertices = runtime.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            runtime.normals = runtime.normals.Select(n=>matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
            runtime.RecalculateBounds(); runtime.RecalculateTangents();
            AssetDatabase.CreateAsset(runtime,Output+"/"+runtime.name+".asset");
            var definition = ScriptableObject.CreateInstance<SkylineBodyKitDefinition>();
            definition.body = runtime; definition.bodyInk = ink; definition.brakeLenses = lenses; definition.brakeInk = brakeInk;
            definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Skyline Aero Style Kit.prefab");
            definition.wheelOffsets = Wheels.Select(n=>car.transform.Find(n).localPosition-stock.transform.Find(n).localPosition).ToArray();
            definition.wheelScaleMultipliers = Wheels.Select(n=> {
                var a = stock.transform.Find(n).localScale; var b = car.transform.Find(n).localScale;
                return new Vector3(b.x/a.x,b.y/a.y,b.z/a.z);
            }).ToArray();
            definition.exhaustOutlets = new[] { Outlet-Vector3.forward*.003f };
            AssetDatabase.CreateAsset(definition,ResourcePath);
            AssetDatabase.SaveAssets();
            RenderViews(car,KitFolder+"/Previews/Skyline Aero Style",.425f);
            report.AppendLine("\nSeparate visual-only Aero Style: smooth deep-return fenders with genuinely recessed twin ducts, short contoured front lip without corner fins, shaped fascia with deep intakes, central extractor and narrow hood louvers, sculpted blue skirts, raised rear bumper, integrated twin-strake graphite diffuser with reflector and exhaust cutout, single hollow left pipe, blue airfoil/two black stands, seven rear-window louvers. Cabin, glass, wheels, headlights, round rear lamps, controller, suspension and colliders retained. No runtime mesh generation. Garage > Skyline > Customize > Body Kit > AERO STYLE.");
            File.WriteAllText(KitFolder+"/README.md",report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            Debug.Log("SKYLINE AERO STYLE BAKE PASSED");
        }
        finally
        {
            if (source) Object.DestroyImmediate(source);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }
}
