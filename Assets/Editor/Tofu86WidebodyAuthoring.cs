using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Bakes persistent, vehicle-specific visual art without modifying the source car.
public static class Tofu86WidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Tofu86.prefab";
    public const string Output = "Assets/3D Models/Cars/Tofu86 Widebody";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/Tofu86Widebody.asset";

    private static Mesh VehicleMesh(GameObject car)
    {
        var filter = car.transform.Find("Car body").GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(filter.sharedMesh);
        var matrix = car.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void MakeVisualOnly(GameObject car)
    {
        foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true).Where(c => !(c is ArcadeCarController))) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<ArcadeCarController>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
    }

    internal static Bounds WheelBounds(Transform wheel)
    {
        var renderers = wheel.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) throw new InvalidOperationException("Missing Tofu86 wheel geometry.");
        var bounds = renderers[0].bounds;
        foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    internal static void ValidateTofuFit(GameObject car, Transform kit, StringBuilder report)
    {
        if (kit.childCount != 13) throw new InvalidOperationException("Expected thirteen Tofu86 kit parts.");
        float lowestTyre = float.MaxValue, lowestPart = float.MaxValue, clearance = float.MaxValue;
        foreach (string name in new[] { "FL", "FR", "RL", "RR" })
        {
            var bounds = WheelBounds(car.transform.Find(name));
            lowestTyre = Mathf.Min(lowestTyre, bounds.min.y);
            // Cambered nested tyre meshes: use a conservative world-space cylinder.
            float radius = Mathf.Max(bounds.extents.y, bounds.extents.z);
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>())
            {
                var points = f.sharedMesh.vertices; var triangles = f.sharedMesh.triangles;
                var matrix = f.transform.localToWorldMatrix;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var polygon = new List<Vector3> { matrix.MultiplyPoint3x4(points[triangles[i]]),
                        matrix.MultiplyPoint3x4(points[triangles[i+1]]), matrix.MultiplyPoint3x4(points[triangles[i+2]]) };
                    foreach (var p in polygon) lowestPart = Mathf.Min(lowestPart, p.y);
                    for (int side = 0; side < 2 && polygon.Count >= 3; side++)
                    {
                        float plane = side == 0 ? bounds.min.x+.001f : bounds.max.x-.001f;
                        float sign = side == 0 ? 1 : -1;
                        var clipped = new List<Vector3>();
                        for (int k = 0; k < polygon.Count; k++)
                        {
                            var a = polygon[k]; var b = polygon[(k+1)%polygon.Count];
                            float da = (a.x-plane)*sign, db = (b.x-plane)*sign;
                            if (da >= 0) clipped.Add(a);
                            if ((da >= 0) != (db >= 0)) clipped.Add(Vector3.LerpUnclamped(a,b,da/(da-db)));
                        }
                        polygon = clipped;
                    }
                    if (polygon.Count < 3) continue;
                    var q = polygon.Select(p => new Vector2(p.z-bounds.center.z,p.y-bounds.center.y)).ToArray();
                    float nearest = float.MaxValue;
                    double area = 0; bool positive = false, negative = false;
                    for (int k = 0; k < q.Length; k++)
                    {
                        var a = q[k]; var b = q[(k+1)%q.Length]; var edge = b-a;
                        // Use double precision for nearly edge-on flare/bolt faces:
                        // float cancellation can misclassify a radial line as a
                        // polygon containing the axle.
                        double cross = (double)a.x*b.y-(double)a.y*b.x;
                        area += cross; positive |= cross > 1e-12; negative |= cross < -1e-12;
                        float t = edge.sqrMagnitude > 1e-15f ? Mathf.Clamp01(-Vector2.Dot(a,edge)/edge.sqrMagnitude) : 0;
                        nearest = Mathf.Min(nearest,(a+edge*t).magnitude);
                    }
                    if (positive != negative && Math.Abs(area) > 1e-12) nearest = 0;
                    clearance = Mathf.Min(clearance,nearest-radius);
                    if (nearest < radius-.002f)
                        throw new InvalidOperationException(f.name+" intersects "+name+" tyre cylinder by "+
                            (radius-nearest).ToString("F5")+"; bounds "+bounds.min.ToString("F6")+" / "+
                            bounds.max.ToString("F6")+"; triangle "+i/3+"; clipped "+
                            string.Join(" / ",polygon.Select(p => p.ToString("F6"))));
                }
            }
        }
        if (lowestPart-lowestTyre < .012f) throw new InvalidOperationException("Insufficient Tofu86 road clearance.");
        report.AppendLine($"- Four conservative cambered tyre cylinders clear; radial margin {clearance:F5}; road clearance {lowestPart-lowestTyre:F5}.");
    }

    private static void RenderKitViews(GameObject source)
    {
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
            var positions = new[] { new Vector3(3.45f,1.20f,4.485f),new Vector3(-3.45f,1.14f,-4.485f),
                new Vector3(5,.25f,0),new Vector3(0,.25f,5),new Vector3(0,.25f,-5),new Vector3(0,6,.001f) };
            string[] names = { "FrontQuarter","RearQuarter","Side","Front","Rear","Top" };
            for (int i = 0; i < positions.Length; i++)
            {
                preview.camera.transform.position = positions[i];
                preview.camera.transform.LookAt(new Vector3(0,.25f,0));
                preview.camera.orthographic = i >= 2;
                preview.camera.orthographicSize = i == 2 ? 1.22f : i == 5 ? 1.63f : .69f;
                preview.BeginStaticPreview(new Rect(0,0,1280,960));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes(KitFolder+"/Previews/Tofu86 Widebody-"+names[i]+".png",texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
        }
        finally { preview.Cleanup(); }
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
        mesh.name = "Tofu86 - retained original panel ink";
        mesh.SetTriangles(kept,0);
        AssetDatabase.CreateAsset(mesh,KitFolder+"/Meshes/"+mesh.name+".asset");
        filter.sharedMesh = mesh;
        report.AppendLine("- Original cabin/door/glass panel ink streams retained; original brake-lamp mesh and ink untouched.");
    }

    private static void Connect(GameObject fitted, Mesh shell, float width, float bottom, float rearZ)
    {
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var stockBody = stock.transform.Find("Car body");
        var mesh = Object.Instantiate(shell);
        mesh.name = "Tofu86 - garage fitted body";
        var matrix = stockBody.worldToLocalMatrix * stock.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh,Output+"/Tofu86 - garage fitted body.asset");
        var definition = ScriptableObject.CreateInstance<Tofu86BodyKitDefinition>();
        definition.body = mesh;
        definition.bodyInk = fitted.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Tofu86 Widebody Kit.prefab");
        string[] names = { "FL", "FR", "RL", "RR" };
        definition.wheelOffsets = new Vector3[4]; definition.wheelScaleMultipliers = new Vector3[4];
        for (int i = 0; i < names.Length; i++)
        {
            var a = stock.transform.Find(names[i]); var b = fitted.transform.Find(names[i]);
            definition.wheelOffsets[i] = b.localPosition-a.localPosition;
            definition.wheelScaleMultipliers[i] = new Vector3(b.localScale.x/a.localScale.x,
                b.localScale.y/a.localScale.y,b.localScale.z/a.localScale.z);
        }
        definition.exhaustOutlets = new[] { -width*.67f, -width*.54f, width*.54f, width*.67f }
            .Select(x => new Vector3(x,bottom+.045f,rearZ-.062f)).ToArray();
        AssetDatabase.CreateAsset(definition,ResourcePath);
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssets();
    }

    private static Mesh StripStockAero(Mesh source, StringBuilder report)
    {
        var points = source.vertices;
        var weld = new Dictionary<Vector3Int,int>();
        var ids = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var key = Vector3Int.RoundToInt(points[i]*100000);
            if (!weld.TryGetValue(key,out int id)) weld[key] = id = weld.Count;
            ids[i] = id;
        }
        var parents = Enumerable.Range(0,weld.Count).ToArray();
        int Root(int i) { while (parents[i] != i) { parents[i] = parents[parents[i]]; i = parents[i]; } return i; }
        var triangles = source.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            parents[Root(ids[triangles[i+1]])] = Root(ids[triangles[i]]);
            parents[Root(ids[triangles[i+2]])] = Root(ids[triangles[i]]);
        }
        var groups = new Dictionary<int,Bounds>();
        foreach (int i in triangles)
        {
            int id = Root(ids[i]);
            if (!groups.TryGetValue(id,out var b)) b = new Bounds(points[i],Vector3.zero);
            b.Encapsulate(points[i]); groups[id] = b;
        }
        // The stock "overfenders" also contain the entire underlying quarter
        // panels. Narrow those panels into a fitted backing shell, rather than
        // deleting them and leaving daylight around the new bolt-on flares.
        var backing = new HashSet<int>(groups.Where(p =>
            p.Value.size.x > 1.15f && p.Value.max.x < .61f &&
            p.Value.max.y < .26f && p.Value.min.y < -.15f).Select(p => p.Key));
        var removed = new HashSet<int>(groups.Where(p =>
            (p.Value.max.z < -1.0f && p.Value.min.y > .28f) ||
            (p.Value.min.z < -1.30f && p.Value.max.z < -.45f && p.Value.max.y < -.009f) ||
            (p.Value.max.z < -.85f && p.Value.max.y < -.05f))
            .Select(p => p.Key));
        if (removed.Count != 7 || backing.Count != 2)
            throw new InvalidOperationException("Expected seven stock aero/hardware islands and two quarter-panel backing islands.");
        var mesh = Object.Instantiate(source);
        var normals = source.normals;
        const float narrow = .5275f/.5901f;
        for (int i = 0; i < points.Length; i++)
            if (backing.Contains(Root(ids[i])))
            {
                points[i].x *= narrow;
                normals[i] = new Vector3(normals[i].x/narrow,normals[i].y,normals[i].z).normalized;
            }
        mesh.vertices = points; mesh.normals = normals;
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var input = source.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
                if (!removed.Contains(Root(ids[input[i]]))) kept.AddRange(new[] { input[i],input[i+1],input[i+2] });
            mesh.SetTriangles(kept,s);
        }
        report.AppendLine("- Removed seven stock wing/exhaust/undertray islands; narrowed two original quarter-panel islands into fitted backing for the new flares. Source art unchanged.");
        return mesh;
    }

    private static Model Bumper(Mesh source, bool rear, float bottom, float top, float cutZ, float endZ, float width)
    {
        var cuts = new List<Bounds> {
            Limits(new Vector3(-3,top,-3),new Vector3(3,3,3)),
            rear ? Limits(new Vector3(-3,-3,cutZ),new Vector3(3,3,3)) :
                Limits(new Vector3(-3,-3,-3),new Vector3(3,3,cutZ))
        };
        var skin = CutShell(source,cuts);
        float originalBottom = skin.bounds.min.y;
        var points = skin.vertices;
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i];
            float seam = Mathf.InverseLerp(cutZ,endZ,p.z);
            float low = Mathf.InverseLerp(top,originalBottom,p.y)*seam;
            p.x += Mathf.Sign(p.x)*.075f*low*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.24f,.49f,Mathf.Abs(p.x)));
            p.y += (bottom+.014f-originalBottom)*Mathf.InverseLerp(top-.06f,originalBottom,p.y)*seam;
            p.z += (rear ? -.020f : .020f)*low;
            points[i] = p;
        }
        skin.vertices = points; skin.RecalculateNormals(); skin.RecalculateBounds();
        var model = new Model();
        var holes = new List<Bounds>();
        if (rear)
        {
            foreach (int sign in new[] { -1,1 })
                holes.Add(Limits(new Vector3(sign < 0 ? -width*.82f : width*.40f,-2,-3),
                    new Vector3(sign < 0 ? -width*.40f : width*.82f,bottom+.112f,cutZ)));
            model.Box(new Vector3(0,bottom+.132f,endZ-.025f),new Vector3(width*1.76f,.035f,.030f),1);
            // Tapered valance joins the stock upper fascia to the diffuser rail.
            // A constant-width box reads like a separate crash bar on this hatch.
            float[] stations = { -1,-.78f,0,.78f,1 };
            Vector3 Valance(float s,float t) => new Vector3(Mathf.Lerp(.50f,width*.94f,t)*s,
                Mathf.Lerp(bottom+.22f,bottom+.116f,t),
                Mathf.Lerp(endZ+.027f,endZ-.026f,t)+.055f*Mathf.Pow(Mathf.Abs(s),4));
            for (int i = 0; i < stations.Length-1; i++)
            {
                var a = Valance(stations[i],0); var b = Valance(stations[i+1],0);
                var c = Valance(stations[i+1],1); var d = Valance(stations[i],1);
                var inset = Vector3.forward*.024f;
                model.Quad(a,b,c,d,Vector3.back);
                model.Quad(a+inset,d+inset,c+inset,b+inset,Vector3.forward);
                model.Quad(a,a+inset,b+inset,b,Vector3.up);
                model.Quad(d,c,c+inset,d+inset,Vector3.down);
            }
            foreach (float s in new[] { -1f,1f })
            {
                var a = Valance(s,0); var b = Valance(s,1);
                model.Quad(a,b,b+Vector3.forward*.024f,a+Vector3.forward*.024f,Vector3.right*s);
            }
            model.Box(new Vector3(0,bottom+.063f,endZ-.025f),new Vector3(width*.80f,.105f,.030f),1);
            foreach (int sign in new[] { -1,1 })
            {
                float inner = width*.40f, outer = width*.82f;
                model.Box(new Vector3(sign*outer,bottom+.054f,endZ-.025f),new Vector3(.025f,.126f,.03f),1);
                model.Box(new Vector3(sign*(inner+outer)*.5f,bottom-.009f,endZ-.025f),
                    new Vector3(outer-inner,.018f,.03f),1);
                model.Prism(new[] { new Vector2(cutZ-.015f,bottom+.25f),
                    new Vector2(endZ+.035f,bottom+.23f),new Vector2(endZ-.035f,bottom+.11f),
                    new Vector2(endZ+.02f,bottom),new Vector2(cutZ-.015f,bottom+.035f) },
                    new Vector3(sign*(width-.065f),0,0),Vector3.forward,Vector3.up,.10f);
            }
        }
        else
        {
            var fascia = new CoupeSurface(skin,width-.09f);
            // Retain the source's small rectangular marker slots. The lower
            // center mouth is recessed, not the Skyline's full-height opening.
            foreach (var hole in new[] { new Vector4(-.28f,.28f,bottom+.045f,bottom+.15f) })
            {
                holes.Add(Limits(new Vector3(hole.x,hole.z,cutZ),new Vector3(hole.y,hole.w,3)));
                Vector3 Face(float x,float y)
                {
                    if (fascia.Ray(new Vector3(x,y,3),Vector3.back,out var p)) return p;
                    foreach (float dy in new[] { .025f,-.025f,.05f,-.05f })
                        if (fascia.Ray(new Vector3(x,y+dy,3),Vector3.back,out p)) return new Vector3(x,y,p.z);
                    return new Vector3(x,y,endZ-.10f-.10f*x*x);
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
            }
            foreach (int sign in new[] { -1,1 })
            {
                var anchor = new Vector3(sign*.30f,top-.07f,endZ+.01f);
                if (fascia.Ray(new Vector3(sign*.30f,top-.07f,3),Vector3.back,out var p)) anchor = p;
                var foot = new Vector3(sign*.34f,bottom+.005f,endZ+.084f);
                model.Tube(foot,anchor,.003f,0,10,2);
                model.Tube(foot,foot+Vector3.up*.005f,.007f,0,8,2);
            }
        }
        var open = CutShell(skin,holes);
        // Intersections through the imported bevels can leave sub-micron slivers.
        // Remove these before the UV unwrapper welds their float-identical corners.
        var skinPoints = open.vertices;
        for (int s = 0; s < open.subMeshCount; s++)
        {
            var input = open.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
                if (Vector3.Cross(skinPoints[input[i+1]]-skinPoints[input[i]],
                    skinPoints[input[i+2]]-skinPoints[input[i]]).sqrMagnitude > 1e-12f)
                    kept.AddRange(new[] { input[i],input[i+1],input[i+2] });
            open.SetTriangles(kept,s);
        }
        model.AppendMesh(open);
        Object.DestroyImmediate(open); Object.DestroyImmediate(skin);
        return model;
    }

    [MenuItem("Tools/Chasing Horizon/Tofu86 Widebody/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve or move the existing Tofu86 kit before generating a replacement.");
        foreach (string name in new[] { "Meshes", "Parts", "Previews" }) Directory.CreateDirectory(KitFolder+"/"+name);
        Directory.CreateDirectory("Assets/Resources/Garage");
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            car.name = "Tofu86 Widebody - Inspection";
            var pivot = car.transform.Find("Car body");
            var body = pivot.GetComponent<MeshFilter>();
            original = VehicleMesh(car);
            var report = new StringBuilder("# Tofu86 — reference widebody\n\n");
            report.AppendLine("Reference: White Widebody Tofu86 Design Sheet.png. Period-correct boxy AE86/panda coachwork, riveted overfenders, two-stay splitter, recessed twin hood louvers, extended skirts, quad exhaust/diffuser and a black GT wing.\n");
            fit = StripStockAero(original,report);
            var surface = new CoupeSurface(fit,.5275f);
            var frontBounds = WheelBounds(car.transform.Find("FR"));
            var rearBounds = WheelBounds(car.transform.Find("RR"));
            var front = frontBounds.center; var rear = rearBounds.center;
            float radius = Mathf.Max(frontBounds.extents.y,frontBounds.extents.z);
            const float bottom = -.14f, width = .6395f, frontZ = 1.349f, rearZ = -1.29f;
            const float frontTop = .15f, rearTop = .16f, frontCut = 1.12f, rearCut = -1.07f;
            const float hoodHalf = .32f, hoodRear = .61f, hoodFront = 1.10f, hoodLow = .20f, hoodHigh = .33f;
            var removals = new List<Bounds> {
                Limits(new Vector3(-3,-3,frontCut),new Vector3(3,frontTop,3)),
                Limits(new Vector3(-3,-3,-3),new Vector3(3,rearTop,rearCut)),
                Limits(new Vector3(-hoodHalf,hoodLow,hoodRear),new Vector3(hoodHalf,hoodHigh,hoodFront))
            };
            var shell = CutShell(fit,removals);
            shell.name = "Tofu86 - fitted widebody base shell";
            SaveMesh(shell,KitFolder,report);
            body.sharedMesh = shell;
            var inkCuts = new List<Bounds>(removals) {
                Limits(new Vector3(-1,.28f,-1.55f),new Vector3(1,1,-1.0f)),
                Limits(new Vector3(-.61f,-.17f,.45f),new Vector3(.61f,.245f,1.172f)),
                Limits(new Vector3(-.61f,-.17f,-1.104f),new Vector3(.61f,.25f,-.282f))
            };
            RetainBodyInk(car,inkCuts,report);
            MakeVisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0],trim,
                AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat"),trim,trim };
            var kit = new GameObject("Tofu86 Reference Widebody Kit");
            kit.transform.SetParent(pivot,false);
            foreach (int sign in new[] { -1,1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                SavePart(Fender(surface,front,radius,sign,false),"Front "+side+" Tofu86 Riveted Fender",
                    KitFolder,kit.transform,materials,report);
                SavePart(Fender(surface,rear,radius,sign,true),"Rear "+side+" Tofu86 Riveted Fender",
                    KitFolder,kit.transform,materials,report);
                SavePart(SideSkirt(surface,sign,front.z-radius-.025f,rear.z+radius+.025f,bottom),
                    side+" Tofu86 Extended Side Skirt",KitFolder,kit.transform,materials,report);
            }
            SavePart(Bumper(fit,false,bottom,frontTop,frontCut,frontZ,width),
                "Tofu86 Box Front Bumper and Splitter Stays",KitFolder,kit.transform,materials,report);
            SavePart(FrontSplitter(width+.012f,frontZ,bottom),"Tofu86 Front Splitter",KitFolder,kit.transform,materials,report);
            SavePart(VentedHood(surface,fit,hoodHalf,hoodRear,hoodFront,hoodLow,hoodHigh),
                "Tofu86 Twin Louver Vented Hood",KitFolder,kit.transform,materials,report);
            SavePart(Bumper(fit,true,bottom,rearTop,rearCut,rearZ,width),
                "Tofu86 Rear Bumper and Quad Exhaust Surround",KitFolder,kit.transform,materials,report);
            SavePart(Diffuser(rearZ,bottom,width),"Tofu86 Five Fin Rear Diffuser",KitFolder,kit.transform,materials,report);
            SaveBlackWing(RacingWing(width+.012f,-1.15f,x => surface.TopBelow(x,-1.09f,.55f),.58f),
                kit.transform,materials,report);
            SavePart(QuadExhaust(width,bottom+.045f,rearZ),"Tofu86 Quad Hollow Exhaust",KitFolder,kit.transform,materials,report);
            foreach (string name in new[] { "FL", "FR", "RL", "RR" })
            {
                var wheel = car.transform.Find(name);
                // Its nested, cambered tyres are already wide. Preserve their
                // original shape and rotation; fit only the visual lateral stance.
                var b = WheelBounds(wheel);
                float sign = Mathf.Sign(wheel.localPosition.x), outer = sign > 0 ? b.max.x : -b.min.x;
                wheel.localPosition += Vector3.right*sign*(surface.halfWidth+(name[0] == 'F' ? .096f : .112f)-.014f-outer);
            }
            try { ValidateTofuFit(car,kit.transform,report); }
            catch { RenderKitViews(car); throw; }
            PrefabUtility.SaveAsPrefabAsset(kit,KitFolder+"/Tofu86 Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car,KitFolder+"/Tofu86 Widebody - Inspection.prefab");
            Connect(car,shell,width,bottom,rearZ);
            RenderKitViews(car);
            report.AppendLine("\n13 separately reusable native mesh/part assets; six inspection views. Original cabin, glass, doors, grille, headlamps, amber corners and functioning brake lamps retained. Fixed black GT aero and metal fasteners; original panda paint scheme retained.");
            report.AppendLine("\nGarage > Tofu86 > Customize > Body Kit > Riveted Widebody. Factory restores exact original body, panel ink, stance/camber and afterfire outlets. All eight garage paints supported. No source prefab, scene, collision or handling edits; no runtime mesh generation.");
            File.WriteAllText(KitFolder+"/README.md",report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            ValidateSavedKit();
            Debug.Log("TOFU86 WIDEBODY BAKE PASSED");
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    private static void SaveBlackWing(Model model, Transform parent, Material[] materials, StringBuilder report)
    {
        const string name = "Tofu86 Black GT Wing";
        var mesh = model.Mesh(name);
        // Black blade AND endplates, even when the garage paint changes.
        mesh.SetTriangles(mesh.GetTriangles(0).Concat(mesh.GetTriangles(1)).ToArray(),1);
        mesh.SetTriangles(Array.Empty<int>(),0);
        SaveMesh(mesh,KitFolder,report);
        var part = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        part.transform.SetParent(parent,false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials = materials;
        var prefab = PrefabUtility.SaveAsPrefabAsset(part,KitFolder+"/Parts/"+name+".prefab");
        Object.DestroyImmediate(part);
        PrefabUtility.InstantiatePrefab(prefab,parent);
    }

    [MenuItem("Tools/Chasing Horizon/Tofu86 Widebody/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/Tofu86 Widebody - Inspection.prefab");
        try
        {
            var kit = car.transform.Find("Car body/Tofu86 Reference Widebody Kit");
            if (!kit || car.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                car.GetComponentsInChildren<Collider>(true).Length != 0 || car.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                throw new InvalidOperationException("Inspection assembly must be visual-only.");
            var report = new StringBuilder();
            foreach (var filter in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                ValidateMesh(filter.sharedMesh,report);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(filter.sharedMesh)) ||
                    !AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Parts/"+filter.name+".prefab") ||
                    filter.GetComponent<Renderer>().sharedMaterials.Any(m => !m || !m.shader || m.shader.name.Contains("Error")))
                    throw new InvalidOperationException("Invalid persistent part: "+filter.name);
            }
            ValidateTofuFit(car,kit,report);
            foreach (string view in new[] { "FrontQuarter", "RearQuarter", "Front", "Rear", "Side", "Top" })
                if (!File.Exists(KitFolder+"/Previews/Tofu86 Widebody-"+view+".png"))
                    throw new InvalidOperationException("Missing inspection view: "+view);
            File.WriteAllText("Library/Tofu86WidebodyValidation.result",
                "PASS: 13 persistent native parts; finite mesh data; normals/winding; UV0/UV1; four cambered tyre clearances; road clearance; six previews.\n"+report);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    [MenuItem("Tools/Chasing Horizon/Tofu86 Widebody/Inspect Source")]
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
            foreach (var uv in mesh.uv) obj.AppendLine(FormattableString.Invariant($"vt {uv.x:R} {uv.y:R}"));
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                obj.AppendLine("g submesh_" + s);
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3) obj.AppendLine($"f {t[i]+1} {t[i+1]+1} {t[i+2]+1}");
            }
            File.WriteAllText("Library/Tofu86Source.obj", obj.ToString());
            File.WriteAllText("Library/Tofu86Source.txt", report.ToString());
            Object.DestroyImmediate(mesh);
            MakeVisualOnly(car);
            RenderViews(car, "Library/Tofu86Source", .25f);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }
}
