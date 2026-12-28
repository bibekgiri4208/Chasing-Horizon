using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

public static class RoadsterWidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Roadster.prefab";
    public const string Output = "Assets/3D Models/Cars/Roadster Widebody";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/RoadsterWidebody.asset";

    private static Mesh VehicleMesh(GameObject car)
    {
        var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(body.sharedMesh);
        var matrix = car.transform.worldToLocalMatrix * body.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    [MenuItem("Tools/Chasing Horizon/Roadster Widebody/Inspect Source")]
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
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var p in points) bounds.Encapsulate(p);
                report.AppendLine(f.name + " | " + bounds.min.ToString("F5") + " / " + bounds.max.ToString("F5"));
            }
            var mesh = VehicleMesh(car);
            var obj = new StringBuilder();
            foreach (var p in mesh.vertices) obj.AppendLine(FormattableString.Invariant($"v {p.x:R} {p.y:R} {p.z:R}"));
            foreach (var p in mesh.uv) obj.AppendLine(FormattableString.Invariant($"vt {p.x:R} {p.y:R}"));
            var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3) obj.AppendLine($"f {t[i]+1} {t[i+1]+1} {t[i+2]+1}");
            File.WriteAllText("Library/RoadsterSource.obj", obj.ToString());
            File.WriteAllText("Library/RoadsterSource.txt", report.ToString());
            Object.DestroyImmediate(mesh);
            RenderViews(car, "Library/RoadsterSource", .43f);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    [MenuItem("Tools/Chasing Horizon/Roadster Widebody/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(KitFolder))
            throw new InvalidOperationException("Kit already exists. Preserve or move the existing bake before generating a replacement.");
        foreach (string name in new[] { "Meshes", "Parts", "Previews", "Materials" })
            Directory.CreateDirectory(KitFolder + "/" + name);
        Directory.CreateDirectory("Assets/Resources/Garage");
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null, originalLouvers = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.name = "Roadster Widebody - Inspection";
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            original = VehicleMesh(car);
            var report = new StringBuilder("# Roadster — reference widebody\n\n");
            report.AppendLine("Reference: Roadster Widebody Reference Sheet.png. Roadster-specific baked art; stock prefab, source meshes, scenes and physics are not edited.\n");
            fit = StripAero(original, report, out originalLouvers);
            var surface = new CoupeSurface(fit, .660f);
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            const float bottom = .058f, width = .772f, rearZ = -1.275f;
            var removals = new List<Bounds> {
                Limits(new Vector3(-3,-3,1.085f), new Vector3(3,.345f,3)),
                Limits(new Vector3(-3,-3,-3), new Vector3(3,.350f,-1.075f))
            };
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot, true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.transform.localScale = Vector3.one;
            var shell = CutShell(fit, removals);
            shell.name = "Roadster - fitted widebody base shell";
            SaveMesh(shell, KitFolder, report);
            body.sharedMesh = shell;
            var inkCuts = new List<Bounds>(removals) {
                Limits(new Vector3(-1,-1,-1.45f), new Vector3(1,.28f,-.65f)),
                Limits(new Vector3(-.57f,.445f,-1.29f), new Vector3(.57f,.64f,-1.04f)),
                Limits(new Vector3(-.32f,.31f,1.19f), new Vector3(.32f,.50f,1.42f))
            };
            RetainBodyInk(car, inkCuts, report);
            foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true).Where(c => !(c is ArcadeCarController))) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<ArcadeCarController>(true)) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art + "Charcoal rubber.mat");
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0], trim,
                AssetDatabase.LoadAssetAtPath<Material>(art + "Cast alloy.mat"),
                Solid(trim, "Roadster Signal Yellow", new Color32(245,194,35,255)),
                Solid(trim, "Roadster Rally Lamp Ivory", new Color32(224,232,234,255)) };
            var kit = new GameObject("Roadster Reference Widebody Kit");
            kit.transform.SetParent(pivot, false);
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                SaveFender(surface, front, radius, sign, false, "Front " + side + " Riveted Fender",
                    KitFolder, kit.transform, materials, report);
                SaveFender(surface, rear, radius, sign, true, "Rear " + side + " Riveted Fender",
                    KitFolder, kit.transform, materials, report);
                var skirt = SideSkirt(surface, sign, front.z - radius - .035f, rear.z + radius + .035f, bottom);
                skirt.Tube(new Vector3(sign*(surface.halfWidth+.077f),bottom+.016f,rear.z+radius+.035f),
                    new Vector3(sign*(surface.halfWidth+.077f),bottom+.016f,front.z-radius-.035f),.006f,0,6,3);
                for (int i=0;i<12;i++)
                {
                    float a=Mathf.Lerp(rear.z+radius+.045f,front.z-radius-.045f,i/12f);
                    float b=Mathf.Lerp(rear.z+radius+.045f,front.z-radius-.045f,(i+1)/12f);
                    skirt.Tube(new Vector3(sign*(surface.Side(sign,.345f,a,.58f)+.003f),.345f,a),
                        new Vector3(sign*(surface.Side(sign,.345f,b,.58f)+.003f),.345f,b),.0017f,0,6,3);
                }
                SavePart(skirt, side + " Yellow Edge Side Skirt", KitFolder, kit.transform, materials, report);
            }
            SavePart(Bumper(fit, false, bottom), "Roadster Front Bumper", KitFolder, kit.transform, materials, report);
            var splitter = RoadsterSplitter(bottom);
            SavePart(splitter, "Roadster Yellow Edge Front Splitter", KitFolder, kit.transform, materials, report);
            SavePart(Bumper(fit, true, bottom), "Roadster Rear Bumper and Yellow Surround", KitFolder, kit.transform, materials, report);
            SavePart(RearDiffuser(rearZ,bottom,width), "Roadster Five Fin Rear Diffuser", KitFolder, kit.transform, materials, report);
            SavePart(RacingWing(width,-1.11f,x => surface.TopBelow(x,-1.05f,.66f),.835f),
                "Roadster Adjustable GT Wing", KitFolder, kit.transform, materials, report);
            SavePart(Exhaust(width,bottom+.045f,rearZ), "Roadster Quad Hollow Exhaust", KitFolder, kit.transform, materials, report);
            var rearLouvers = new Model();
            var lp=originalLouvers.vertices; var lt=originalLouvers.triangles;
            for(int i=0;i<lt.Length;i+=3)
                rearLouvers.Triangle(lp[lt[i]],lp[lt[i+1]],lp[lt[i+2]],
                    Vector3.Cross(lp[lt[i+1]]-lp[lt[i]],lp[lt[i+2]]-lp[lt[i]]),1);
            SavePart(rearLouvers, "Roadster Rear Window Louvers", KitFolder, kit.transform, materials, report);
            SavePart(HoodLouvers(surface), "Roadster Optional Hood Louvers", KitFolder, kit.transform, materials, report);
            SavePart(LampPod(surface), "Roadster Four Lamp Rally Pod", KitFolder, kit.transform, materials, report);
            foreach (string name in new[] { "FL","FR","RL","RR" })
            {
                var wheel = car.transform.Find(name);
                wheel.localScale = Vector3.Scale(wheel.localScale,new Vector3(1.10f,1,1));
                var b = wheel.GetComponent<Renderer>().bounds;
                float sign = Mathf.Sign(wheel.localPosition.x);
                float outer = sign > 0 ? b.max.x : -b.min.x;
                wheel.localPosition += Vector3.right*sign*(surface.halfWidth+(name[0]=='F' ? .096f : .112f)-.013f-outer);
            }
            ValidateFit(car,kit.transform,report,15);
            PrefabUtility.SaveAsPrefabAsset(kit,KitFolder+"/Roadster Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car,KitFolder+"/Roadster Widebody - Inspection.prefab");
            Connect(car, shell, width, bottom, rearZ);
            RenderViews(car,KitFolder+"/Previews/Roadster Widebody",.43f);
            report.AppendLine("\n15 separately reusable native part prefabs. Blue coachwork, riveted overfenders, fixed yellow aero edges, " +
                "four auxiliary lamps, rear-window louvers, optional hood-louver part, five-fin diffuser, hollow quad tips and adjustable-style GT wing. " +
                "Original pop-up lamps, cabin/glass, plates, rear louvers and functioning rear lamps retained; louvers are isolated as a reusable kit part. Visual stance only; no physics changes. " +
                "UV0 palette mapping and unwrapped UV1. Garage > Roadster > Customize > Body Kit > Riveted Widebody; Factory restores stock.");
            File.WriteAllText(KitFolder+"/README.md",report.ToString());
            AssetDatabase.Refresh();
            AssetDatabase.SaveAssets();
            File.WriteAllText("Library/RoadsterWidebodyValidation.result","PASS: persistent meshes; finite data; normals/winding; UV0/UV1; 15 prefabs; four tyre clearances; road clearance; six previews.\n"+report);
            Debug.Log("ROADSTER WIDEBODY BAKE PASSED");
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            if (originalLouvers) Object.DestroyImmediate(originalLouvers);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    private static Material Solid(Material template, string name, Color color)
    {
        var material = GarageAuthoring.PartMaterial(template, name);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_OutlineWidth", .002f);
        AssetDatabase.CreateAsset(material, KitFolder+"/Materials/"+name+".mat");
        return material;
    }

    private static void SaveFender(CoupeSurface surface,Vector3 wheel,float radius,int sign,bool rear,
        string name,string folder,Transform parent,Material[] materials,StringBuilder report)
    {
        var mesh=FenderMesh(surface,wheel,radius,sign,rear,name);
        SaveMesh(mesh,folder,report);
        var part=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        part.transform.SetParent(parent,false);
        part.GetComponent<MeshFilter>().sharedMesh=mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials=materials;
        var prefab=PrefabUtility.SaveAsPrefabAsset(part,folder+"/Parts/"+name+".prefab");
        Object.DestroyImmediate(part);
        PrefabUtility.InstantiatePrefab(prefab,parent);
    }

    private static Mesh FenderMesh(CoupeSurface surface,Vector3 wheel,float radius,int sign,bool rear,string name)
    {
        var mesh=RoundedFender(surface,wheel,radius,sign,rear).Mesh(name);
        var points=mesh.vertices; var uv=mesh.uv; var normals=mesh.normals;
        var triangles=mesh.GetTriangles(0);
        var sums=new Dictionary<Vector3Int,Vector3>();
        var coat=new HashSet<int>();
        Vector3Int Key(int i) => Vector3Int.RoundToInt(points[i]*1000000);
        for(int i=0;i<triangles.Length;i+=3)
        {
            int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
            var face=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
            if(face.normalized.x*sign<.15f) continue; // Keep the mounting returns sharp.
            foreach(int vertex in new[] {a,b,c})
            {
                var key=Key(vertex);
                sums.TryGetValue(key,out var sum);
                sums[key]=sum+face;
                coat.Add(vertex);
            }
        }
        // Model.Quad's reusable palette patch deliberately restarts on each quad.
        // An overfender is ONE continuous panel, so project a single UV field
        // across it instead, including all UV1/unwrapping vertex duplicates.
        foreach(int vertex in triangles.Distinct())
            uv[vertex]=new Vector2(.315f+(points[vertex].z-wheel.z)*.025f,
                .685f+(points[vertex].y-wheel.y)*.025f);
        foreach(int vertex in coat) normals[vertex]=sums[Key(vertex)].normalized;
        mesh.uv=uv; mesh.normals=normals;
        mesh.RecalculateTangents();
        return mesh;
    }

    private static Model RoundedFender(CoupeSurface body,Vector3 wheel,float tyreRadius,int sign,bool rear)
    {
        const int segments=48,rows=8;
        float opening=tyreRadius+.018f,lip=body.halfWidth+(rear ? .112f : .096f);
        var grid=new Vector3[segments+1,rows];
        var inside=new Vector3[segments+1,rows];
        var model=new Model();
        for(int i=0;i<=segments;i++)
        {
            float angle=Mathf.Lerp(-24,204,i/(float)segments)*Mathf.Deg2Rad;
            float sy=Mathf.Sin(angle),sz=Mathf.Cos(angle);
            float mountY=wheel.y+sy*(opening+.092f),mountZ=wheel.z+sz*(opening+.092f);
            float drop=0;
            if(sy>.15f && body.Ray(new Vector3(sign*body.halfWidth*.82f,3,mountZ),Vector3.down,out var shoulder))
            {
                float fitted=Mathf.Max(wheel.y+sy*(opening+.025f),Mathf.Min(mountY,shoulder.y-.006f));
                drop=mountY-fitted; mountY=fitted;
            }
            float stock=body.Side(sign,mountY,mountZ,body.halfWidth*.97f);
            for(int j=0;j<rows;j++)
            {
                float t=j/(float)(rows-1);
                float r=Mathf.Lerp(opening+.092f,opening-.003f,t);
                float y=wheel.y+sy*r-drop*(1-t),z=wheel.z+sz*r;
                float x=Mathf.Lerp(stock+.006f,lip,Mathf.Sin(t*Mathf.PI*.5f));
                // Keep the stock quarter panel from breaking through the flare.
                if(body.Ray(new Vector3(sign*3,y,z),Vector3.left*sign,out var skin) &&
                    Mathf.Abs(skin.x)>body.halfWidth*.8f)
                    x=Mathf.Max(x,Mathf.Abs(skin.x)+.006f);
                grid[i,j]=new Vector3(sign*x,y,z);
                inside[i,j]=BodyKitFenderLinerAuthoring.InsidePoint(grid[i,j],wheel,tyreRadius,sign,t);
            }
        }
        for(int i=0;i<segments;i++)
        {
            for(int j=0;j<rows-1;j++)
            {
                model.Quad(grid[i,j],grid[i+1,j],grid[i+1,j+1],grid[i,j+1],Vector3.right*sign,j==rows-2 ? 1 : 0);
                model.Quad(inside[i,j],inside[i,j+1],inside[i+1,j+1],inside[i+1,j],Vector3.left*sign,1);
            }
            foreach(int j in new[] {0,rows-1})
            {
                var radial=new Vector3(0,(grid[i,j].y+grid[i+1,j].y)*.5f-wheel.y,
                    (grid[i,j].z+grid[i+1,j].z)*.5f-wheel.z);
                model.Quad(grid[i,j],inside[i,j],inside[i+1,j],grid[i+1,j],
                    radial*(j==0 ? 1 : -1),j==0 ? 0 : 1);
            }
            var a=grid[i,0]+Vector3.right*sign*.002f;
            var b=grid[i+1,0]+Vector3.right*sign*.002f;
            var ra=new Vector3(0,a.y-wheel.y,a.z-wheel.z).normalized*.0025f;
            var rb=new Vector3(0,b.y-wheel.y,b.z-wheel.z).normalized*.0025f;
            model.Quad(a,b,b+rb,a+ra,Vector3.right*sign,1);
        }
        foreach(int i in new[] {0,segments})
            for(int j=0;j<rows-1;j++)
                model.Quad(grid[i,j],grid[i,j+1],inside[i,j+1],inside[i,j],
                    BodyKitFenderLinerAuthoring.EndNormal(i==0 ? -24 : 204,i==0));
        for(int bolt=0;bolt<=10;bolt++)
        {
            int i=Mathf.RoundToInt(segments*bolt/10f);
            var p=Vector3.Lerp(grid[i,0],grid[i,1],.6f)+Vector3.right*sign*.002f;
            model.Tube(p,p+Vector3.right*sign*.0025f,.0063f,0,8,1);
            model.Tube(p+Vector3.right*sign*.002f,p+Vector3.right*sign*.005f,.0038f,0,6,2);
        }
        return model;
    }

    [MenuItem("Tools/Chasing Horizon/Roadster Widebody/Repair Headlights and Fender Surfaces")]
    public static void RepairVisuals()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Repair outside Play Mode.");
        var source=PrefabUtility.LoadPrefabContents(Source);
        Mesh original=null,fit=null,louvers=null;
        try
        {
            source.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            original=VehicleMesh(source);
            var report=new StringBuilder("# Roadster headlight and fender surface repair\n\n");
            fit=StripAero(original,report,out louvers);
            var surface=new CoupeSurface(fit,.660f);
            float radius=source.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            foreach(int sign in new[] {-1,1})
                foreach(bool rear in new[] {false,true})
                {
                    string name=(rear ? "Rear " : "Front ")+(sign<0 ? "Left" : "Right")+" Riveted Fender";
                    var wheel=source.transform.Find(rear ? "RR" : "FR").localPosition;
                    UpdateMesh(FenderMesh(surface,wheel,radius,sign,rear,name));
                }
            UpdateMesh(LampPod(surface).Mesh("Roadster Four Lamp Rally Pod"));
            AssetDatabase.SaveAssets();
            ValidateSurfaceRepairs();
            var car=PrefabUtility.LoadPrefabContents(KitFolder+"/Roadster Widebody - Inspection.prefab");
            try
            {
                var kit=car.transform.Find("Car body/Roadster Reference Widebody Kit");
                ValidateFit(car,kit,report,15);
                RenderViews(car,KitFolder+"/Previews/Roadster Widebody",.43f);
                RenderSurfaceInspection(car);
            }
            finally { PrefabUtility.UnloadPrefabContents(car); }
            report.AppendLine("PASS: four 48-segment arches; continuous UV0 and welded coat normals; sharp trim/bolt edges retained. " +
                "Four open lamp housings with separated convex lenses, no coincident housing/lens caps. " +
                "Existing mesh GUIDs, prefabs, garage definition and Factory restoration remain unchanged.");
            File.WriteAllText(KitFolder+"/Surface repair.md",report.ToString());
            File.WriteAllText("Library/RoadsterSurfaceRepair.result",report.ToString());
            AssetDatabase.Refresh();
            AssetDatabase.SaveAssets();
            Debug.Log("ROADSTER SURFACE REPAIR PASSED");
        }
        finally
        {
            if(original) Object.DestroyImmediate(original);
            if(fit) Object.DestroyImmediate(fit);
            if(louvers) Object.DestroyImmediate(louvers);
            PrefabUtility.UnloadPrefabContents(source);
        }
    }

    private static void UpdateMesh(Mesh mesh)
    {
        ValidateMesh(mesh,new StringBuilder());
        string path=KitFolder+"/Meshes/"+mesh.name+".asset";
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!existing) throw new InvalidOperationException("Missing original kit mesh: "+path);
        // Updating the contents, not replacing the asset, preserves every prefab/resource reference.
        EditorUtility.CopySerialized(mesh,existing);
        EditorUtility.SetDirty(existing);
        existing.UploadMeshData(false); // Refresh native GPU streams after changing vertex/submesh layouts.
        Object.DestroyImmediate(mesh);
    }

    public static void ValidateSurfaceRepairs()
    {
        foreach(string axle in new[] {"Front","Rear"})
            foreach(string side in new[] {"Left","Right"})
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/"+axle+" "+side+" Riveted Fender.asset");
                var points=mesh.vertices; var uv=mesh.uv; var normals=mesh.normals;
                var weld=new Dictionary<Vector3Int,Vector2>();
                var smooth=new Dictionary<Vector3Int,Vector3>();
                int sign=side=="Left" ? -1 : 1;
                var triangles=mesh.GetTriangles(0);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var face=Vector3.Cross(points[triangles[i+1]]-points[triangles[i]],points[triangles[i+2]]-points[triangles[i]]).normalized;
                    for(int k=0;k<3;k++)
                    {
                        int vertex=triangles[i+k];
                        var key=Vector3Int.RoundToInt(points[vertex]*1000000);
                        if(weld.TryGetValue(key,out var coordinate) && Vector2.Distance(coordinate,uv[vertex])>.00001f)
                            throw new InvalidOperationException(mesh.name+": discontinuous paint UV seam.");
                        weld[key]=uv[vertex];
                        if(face.x*sign<.15f) continue;
                        if(smooth.TryGetValue(key,out var normal) && Vector3.Distance(normal,normals[vertex])>.00001f)
                            throw new InvalidOperationException(mesh.name+": split coat shading normal.");
                        smooth[key]=normals[vertex];
                    }
                }
            }
        var lamps=AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/Roadster Four Lamp Rally Pod.asset");
        var p=lamps.vertices;
        float bezelFront=lamps.GetTriangles(2).Max(i=>p[i].z);
        float lensFront=lamps.GetTriangles(4).Max(i=>p[i].z);
        float lensBack=lamps.GetTriangles(4).Min(i=>p[i].z);
        if(lensBack<=bezelFront+.001f || lensFront<bezelFront+.015f)
            throw new InvalidOperationException("Lamp lenses must clear the bezel and have a convex front, not coplanar caps.");
    }

    [MenuItem("Tools/Chasing Horizon/Roadster Widebody/Inspect Repaired Surfaces")]
    public static void RenderSurfaceInspection()
    {
        var car=PrefabUtility.LoadPrefabContents(KitFolder+"/Roadster Widebody - Inspection.prefab");
        try
        {
            RenderViews(car,KitFolder+"/Previews/Roadster Widebody",.43f);
            RenderSurfaceInspection(car);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        AssetDatabase.Refresh();
    }

    private static void RenderSurfaceInspection(GameObject car)
    {
        var preview=new PreviewRenderUtility();
        try
        {
            var visual=Object.Instantiate(car);
            visual.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            preview.AddSingleGO(visual);
            preview.ambientColor=new Color(.46f,.48f,.53f);
            preview.lights[0].intensity=1.4f;
            preview.lights[0].transform.rotation=Quaternion.Euler(40,-35,0);
            preview.lights[1].intensity=.65f;
            preview.lights[1].transform.rotation=Quaternion.Euler(25,140,0);
            preview.cameraFieldOfView=30;
            preview.camera.nearClipPlane=.025f;
            preview.camera.farClipPlane=20;
            preview.camera.clearFlags=CameraClearFlags.SolidColor;
            preview.camera.backgroundColor=new Color(.12f,.15f,.19f);
            void Render(string name,Vector3 position,Vector3 target)
            {
                preview.camera.transform.position=position;
                preview.camera.transform.LookAt(target);
                preview.BeginStaticPreview(new Rect(0,0,1280,960));
                preview.Render(true);
                var texture=preview.EndStaticPreview();
                File.WriteAllBytes(KitFolder+"/Previews/Surface-"+name+".png",texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            for(int i=-1;i<=1;i++)
                Render("Headlights-"+(i+1),new Vector3(i*.055f,.465f,2.83f),new Vector3(0,.40f,1.37f));
            foreach(string wheel in new[] {"FL","FR","RL","RR"})
            {
                var p=visual.transform.Find(wheel).localPosition;
                Render("Fender-"+wheel,new Vector3(Mathf.Sign(p.x)*2.1f,.59f,p.z+.16f),
                    new Vector3(Mathf.Sign(p.x)*.68f,.29f,p.z));
            }
        }
        finally { preview.Cleanup(); }
    }

    private static Mesh StripAero(Mesh source, StringBuilder report, out Mesh originalLouvers)
    {
        // Identify disconnected modeled exhausts/spoiler without clipping the hatch.
        var points = source.vertices;
        var weld = new Dictionary<Vector3Int,int>();
        var ids = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var key = Vector3Int.RoundToInt(points[i]*100000);
            if (!weld.TryGetValue(key,out int id)) weld[key] = id = weld.Count;
            ids[i] = id;
        }
        var parent = Enumerable.Range(0,weld.Count).ToArray();
        int Root(int i) { while(parent[i]!=i) { parent[i]=parent[parent[i]]; i=parent[i]; } return i; }
        var triangles = source.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            parent[Root(ids[triangles[i+1]])] = Root(ids[triangles[i]]);
            parent[Root(ids[triangles[i+2]])] = Root(ids[triangles[i]]);
        }
        var bounds = new Dictionary<int,Bounds>();
        foreach (int i in triangles)
        {
            int id = Root(ids[i]);
            if (!bounds.TryGetValue(id,out var b)) b = new Bounds(points[i],Vector3.zero);
            b.Encapsulate(points[i]); bounds[id] = b;
        }
        var louverIds = new HashSet<int>(bounds.Where(p => p.Value.min.y > .62f && p.Value.max.y < .78f &&
            p.Value.min.z < -.75f && p.Value.max.z < -.42f).Select(p => p.Key));
        if (louverIds.Count != 1) throw new InvalidOperationException("Expected the Roadster's original rear-louver island.");
        originalLouvers = Object.Instantiate(source);
        var removed = new HashSet<int>(bounds.Where(p =>
            (p.Value.min.z < -1.12f && p.Value.max.y < .28f) ||
            (p.Value.max.z < -1.04f && p.Value.min.y > .44f && p.Value.max.y < .64f) ||
            (p.Value.min.z > 1.19f && p.Value.max.z > 1.39f &&
             p.Value.min.x > -.32f && p.Value.max.x < .32f &&
             p.Value.min.y > .31f && p.Value.max.y < .49f)).Select(p => p.Key));
        removed.UnionWith(louverIds);
        var mesh = Object.Instantiate(source);
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var input = source.GetTriangles(s); var kept = new List<int>(); var louvers = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
            {
                if (!removed.Contains(Root(ids[input[i]]))) kept.AddRange(new[] { input[i],input[i+1],input[i+2] });
                if (louverIds.Contains(Root(ids[input[i]]))) louvers.AddRange(new[] { input[i],input[i+1],input[i+2] });
            }
            mesh.SetTriangles(kept,s);
            originalLouvers.SetTriangles(louvers,s);
        }
        originalLouvers.RecalculateBounds();
        report.AppendLine("- Removed "+removed.Count+" disconnected stock exhaust/wing/central auxiliary-lamp islands from derived shell only; no doubled wing or lamp cluster.");
        return mesh;
    }

    private static void RetainBodyInk(GameObject car,List<Bounds> cuts,StringBuilder report)
    {
        var filter=car.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>();
        var source=filter.sharedMesh; var points=source.vertices; var triangles=source.triangles;
        var matrix=car.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
        var kept=new List<int>();
        for(int i=0;i<triangles.Length;i+=6)
        {
            var a=matrix.MultiplyPoint3x4(points[triangles[i]]);
            var b=matrix.MultiplyPoint3x4(points[triangles[i+2]]);
            if(cuts.Any(box=>box.Contains(a)||box.Contains(b)||box.Contains((a+b)*.5f))) continue;
            for(int j=0;j<6;j++) kept.Add(triangles[i+j]);
        }
        var mesh=Object.Instantiate(source);
        mesh.name="Roadster - retained original panel ink";
        mesh.SetTriangles(kept,0);
        AssetDatabase.CreateAsset(mesh,KitFolder+"/Meshes/"+mesh.name+".asset");
        filter.sharedMesh=mesh;
        report.AppendLine("- Original body panel-ink expansion streams retained outside replaced panels; original brake-lamp ink is untouched.");
    }

    private static Model Bumper(Mesh source, bool rear, float bottom)
    {
        float top = rear ? .350f : .345f;
        var cuts = new List<Bounds> {
            Limits(new Vector3(-3,top,-3),new Vector3(3,3,3)),
            rear ? Limits(new Vector3(-3,-3,-1.075f),new Vector3(3,3,3)) :
                Limits(new Vector3(-3,-3,-3),new Vector3(3,3,1.085f))
        };
        // Two real exhaust openings, rather than pipes pushed through solid paint.
        if (rear)
            foreach (int sign in new[] {-1,1})
                cuts.Add(Limits(new Vector3(sign<0 ? -.57f : .34f,-1,-1.6f),
                    new Vector3(sign<0 ? -.34f : .57f,.158f,-1.08f)));
        var skin = CutShell(source,cuts);
        var p = skin.vertices; var uv=skin.uv;
        for (int i = 0; i < p.Length; i++)
        {
            // Keep the little BG plates rigid and readable while extending the fascia.
            if(uv[i].x>.78f && uv[i].y<.11f && Mathf.Abs(p[i].x)<.17f) continue;
            float seam=rear ? Mathf.InverseLerp(-1.075f,-1.18f,p[i].z) : Mathf.InverseLerp(1.085f,1.20f,p[i].z);
            float low = Mathf.InverseLerp(top,.10f,p[i].y)*seam;
            p[i].x += Mathf.Sign(p[i].x)*.087f*low*Mathf.SmoothStep(0,1,Mathf.Abs(p[i].x)/.60f);
            p[i].y -= (rear ? .025f : .075f)*low;
            p[i].z += (rear ? -.020f : .020f)*low;
        }
        skin.vertices=p; skin.RecalculateNormals(); skin.RecalculateBounds();
        var model = new Model(); model.AppendMesh(skin);
        AddValance(model,new CoupeSurface(skin,.66f),rear,bottom);
        Object.DestroyImmediate(skin);
        if (rear)
        {
            foreach (int sign in new[] {-1,1})
            {
                var path = new[] { new Vector3(sign*.68f,bottom+.006f,-1.265f),
                    new Vector3(sign*.54f,bottom+.045f,-1.275f),
                    new Vector3(sign*.48f,.202f,-1.270f),new Vector3(sign*.25f,.202f,-1.270f) };
                for (int i=0;i<path.Length-1;i++) model.Tube(path[i],path[i+1],.006f,0,6,3);
            }
        }
        return model;
    }

    private static void AddValance(Model model,CoupeSurface fascia,bool rear,float bottom)
    {
        const int count=16;
        var upper=new Vector3[count+1]; var lower=new Vector3[count+1];
        for(int i=0;i<=count;i++)
        {
            float u=Mathf.Lerp(-1,1,i/(float)count);
            float x=u*(rear ? .52f : .55f);
            bool found=false;
            for(float y=rear ? .21f : .14f;y<=.34f;y+=.01f)
                if(fascia.Ray(new Vector3(x,y,rear ? -3 : 3),rear ? Vector3.forward : Vector3.back,out var anchor))
                {
                    upper[i]=anchor+Vector3.forward*(rear ? .002f : -.002f);
                    found=true; break;
                }
            if(!found) throw new InvalidOperationException("No Roadster bumper anchor at "+x);
            if(rear) lower[i]=new Vector3(u*.68f,.18f,-1.245f+.020f*Mathf.Pow(Mathf.Abs(u),4));
            else
            {
                float z=1.395f-.20f*u*u;
                // Leave the original BG plate unobstructed in front of the apron.
                z=Mathf.Lerp(1.315f,z,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.65f,Mathf.Abs(u))));
                lower[i]=new Vector3(u*.70f,bottom+.008f,z);
            }
        }
        for(int i=0;i<count;i++)
            model.Quad(upper[i],upper[i+1],lower[i+1],lower[i],rear ? Vector3.back : Vector3.forward,1);
        if(!rear) return;
        // Solid lower surround with two open banks for the four modeled tips.
        model.Box(new Vector3(0,.145f,-1.240f),new Vector3(.68f,.09f,.025f),1);
        foreach(int sign in new[] {-1,1})
        {
            model.Box(new Vector3(sign*.628f,.122f,-1.235f),new Vector3(.105f,.128f,.065f),1);
            var spat=new[] {new Vector2(-1.08f,.23f),new Vector2(-1.22f,.26f),
                new Vector2(-1.285f,.16f),new Vector2(-1.265f,bottom+.01f),
                new Vector2(-1.10f,bottom+.025f)};
            model.Prism(spat,new Vector3(sign*.66f,0,0),Vector3.forward,Vector3.up,.045f);
        }
    }

    private static Model RoadsterSplitter(float bottom)
    {
        var model=new Model();
        var outline=new[] {new Vector2(-.66f,1.075f),new Vector2(-.76f,1.145f),
            new Vector2(-.70f,1.245f),new Vector2(-.52f,1.35f),new Vector2(-.27f,1.415f),
            new Vector2(0,1.42f),new Vector2(.27f,1.415f),new Vector2(.52f,1.35f),
            new Vector2(.70f,1.245f),new Vector2(.76f,1.145f),new Vector2(.66f,1.075f)};
        model.Prism(outline,new Vector3(0,bottom-.002f,0),Vector3.right,Vector3.forward,.016f,1);
        foreach(int sign in new[] {-1,1})
        {
            var edge=new[] {new Vector3(sign*.27f,bottom+.007f,1.415f),
                new Vector3(sign*.52f,bottom+.007f,1.35f),new Vector3(sign*.70f,bottom+.007f,1.245f),
                new Vector3(sign*.755f,bottom+.007f,1.145f)};
            for(int i=0;i<edge.Length-1;i++) model.Tube(edge[i],edge[i+1],.006f,0,6,3);
        }
        return model;
    }

    private static Model Exhaust(float width,float y,float z)
    {
        var model = new Model();
        foreach (int sign in new[] {-1,1})
            foreach (float x in new[] {width*.54f,width*.67f})
            {
                var end = new Vector3(sign*x,y,z-.062f);
                model.Tube(end+Vector3.forward*.16f,end,.035f,.0285f,16,2);
                model.Tube(end+Vector3.forward*.005f,end-Vector3.forward*.002f,.037f,.0285f,16,2);
                model.Tube(end+Vector3.forward*.15f,end+Vector3.forward*.148f,.028f,0,16,1);
            }
        return model;
    }

    private static Model RearDiffuser(float z,float y,float width)
    {
        // The Roadster's rear axle sits closer to the tail than the coupe's.
        // Keep the ramp and corner spats behind its wider rear tyres.
        var model=new Model();
        model.Prism(new[] { new Vector2(z+.22f,y+.005f),new Vector2(z-.015f,y+.072f),
            new Vector2(z-.035f,y+.050f),new Vector2(z+.22f,y-.016f) },
            Vector3.zero,Vector3.forward,Vector3.up,width*1.85f,1);
        for(int i=-2;i<=2;i++)
            model.Prism(new[] { new Vector2(z+.20f,y+.001f),new Vector2(z-.02f,y+.067f),
                new Vector2(z-.047f,y-.032f),new Vector2(z+.14f,y-.032f) },
                new Vector3(i*width*.24f,0,0),Vector3.forward,Vector3.up,.012f,1);
        foreach(int sign in new[] {-1,1})
            model.Prism(new[] { new Vector2(z+.22f,y+.035f),new Vector2(z-.01f,y+.055f),
                new Vector2(z-.055f,y+.015f),new Vector2(z+.18f,y-.01f) },
                new Vector3(sign*width*.89f,0,0),Vector3.forward,Vector3.up,width*.20f,1);
        return model;
    }

    private static Model HoodLouvers(CoupeSurface surface)
    {
        var model = new Model();
        const int count = 5;
        const float half = .16f, start = .65f, step = .047f;
        // A surface-fitted dark recess behind the slats, not blue gaps or a
        // rectangular box floating above the curved engine cover.
        for (int i=0;i<count-1;i++)
            for (int j=0;j<8;j++)
            {
                float a=Mathf.Lerp(-half,half,j/8f),b=Mathf.Lerp(-half,half,(j+1)/8f);
                float z=start+i*step,next=z+step;
                model.Quad(new Vector3(a,surface.Top(a,z)+.004f,z),
                    new Vector3(b,surface.Top(b,z)+.004f,z),
                    new Vector3(b,surface.Top(b,next)+.004f,next),
                    new Vector3(a,surface.Top(a,next)+.004f,next),Vector3.up,1);
            }
        for (int i=0;i<count;i++)
        {
            float z=start+i*step;
            for (int j=0;j<8;j++)
            {
                float a=Mathf.Lerp(-half,half,j/8f), b=Mathf.Lerp(-half,half,(j+1)/8f);
                var p=new Vector3(a,surface.Top(a,z)+.012f,z-.019f);
                var q=new Vector3(b,surface.Top(b,z)+.012f,z-.019f);
                var r=new Vector3(b,surface.Top(b,z)+.026f,z+.019f);
                var s=new Vector3(a,surface.Top(a,z)+.026f,z+.019f);
                model.Quad(p,q,r,s,Vector3.up,1);
                model.Quad(p-Vector3.up*.007f,s-Vector3.up*.007f,r-Vector3.up*.007f,q-Vector3.up*.007f,Vector3.down,1);
                model.Quad(p,p-Vector3.up*.007f,q-Vector3.up*.007f,q,Vector3.back,1);
                model.Quad(s,r,r-Vector3.up*.007f,s-Vector3.up*.007f,Vector3.forward,1);
                if(j==0) model.Quad(p,s,s-Vector3.up*.007f,p-Vector3.up*.007f,Vector3.left,1);
                if(j==7) model.Quad(q,q-Vector3.up*.007f,r-Vector3.up*.007f,r,Vector3.right,1);
            }
        }
        foreach (int sign in new[] {-1,1})
            for (int i=0;i<count-1;i++)
            {
                float a=start+i*step,b=a+step;
                model.Tube(new Vector3(sign*half,surface.Top(sign*half,a)+.010f,a),
                    new Vector3(sign*half,surface.Top(sign*half,b)+.010f,b),.006f,0,6,1);
            }
        return model;
    }

    private static Model LampPod(CoupeSurface surface)
    {
        var model = new Model();
        const float z=1.34f, y=.405f;
        model.Box(new Vector3(0,y-.058f,z),new Vector3(.65f,.025f,.13f),1);
        foreach (float x in new[] {-.24f,-.08f,.08f,.24f})
        {
            var center=new Vector3(x,y,z+.060f);
            // A bored housing has no hidden front disk competing with the lens.
            model.Tube(center-Vector3.forward*.12f,center-Vector3.forward*.008f,.073f,.063f,32,1);
            model.Tube(center-Vector3.forward*.006f,center+Vector3.forward*.006f,.070f,.062f,32,2);
            LampLens(model,center);
            model.Tube(new Vector3(x,surface.Top(x,z),z),new Vector3(x,y-.06f,z),.014f,0,8,1);
        }
        return model;
    }

    private static void LampLens(Model model,Vector3 center)
    {
        const int segments=32,rows=3;
        const float radius=.061f;
        Vector3 Point(int ring,int i)
        {
            float r=radius*ring/rows,angle=i*Mathf.PI*2/segments;
            return center+new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,
                .016f+.012f*(1-r*r/(radius*radius)));
        }
        for(int i=0;i<segments;i++)
        {
            int next=(i+1)%segments;
            model.Triangle(Point(0,0),Point(1,i),Point(1,next),Vector3.forward,4);
            for(int ring=1;ring<rows;ring++)
                model.Quad(Point(ring,i),Point(ring+1,i),Point(ring+1,next),Point(ring,next),Vector3.forward,4);
            var a=Point(rows,i); var b=Point(rows,next);
            model.Quad(a,b,new Vector3(b.x,b.y,center.z+.009f),new Vector3(a.x,a.y,center.z+.009f),
                (a+b)*.5f-center,4);
        }
    }

    private static void Connect(GameObject fitted,Mesh shell,float width,float bottom,float rearZ)
    {
        var stock=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var stockBody=stock.transform.Find("Car body/Body");
        var mesh=Object.Instantiate(shell);
        mesh.name="Roadster - garage fitted body";
        var matrix=stockBody.worldToLocalMatrix*stock.transform.localToWorldMatrix;
        mesh.vertices=mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals=mesh.normals.Select(n=>matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh,Output+"/Roadster - garage fitted body.asset");
        var definition=ScriptableObject.CreateInstance<RoadsterBodyKitDefinition>();
        definition.body=mesh;
        definition.bodyInk=fitted.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        definition.kitPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Roadster Widebody Kit.prefab");
        string[] names={"FL","FR","RL","RR"};
        definition.wheelOffsets=new Vector3[4]; definition.wheelScaleMultipliers=new Vector3[4];
        for(int i=0;i<names.Length;i++)
        {
            var a=stock.transform.Find(names[i]); var b=fitted.transform.Find(names[i]);
            definition.wheelOffsets[i]=b.localPosition-a.localPosition;
            definition.wheelScaleMultipliers[i]=new Vector3(b.localScale.x/a.localScale.x,
                b.localScale.y/a.localScale.y,b.localScale.z/a.localScale.z);
        }
        definition.exhaustOutlets=new[] {-width*.67f,-width*.54f,width*.54f,width*.67f}
            .Select(x=>new Vector3(x,bottom+.045f,rearZ-.064f)).ToArray();
        AssetDatabase.CreateAsset(definition,ResourcePath);
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssets();
    }
}
