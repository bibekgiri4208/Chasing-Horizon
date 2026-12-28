using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Reference-led replacement surfaces. Holes are cut from the painted skin;
// their inner walls are geometry, not black polygons stuck onto the outside.
public static class SkylineAeroStyleRevision
{
    internal const float FrontBottom = .075f, FrontTop = .310f;
    internal static Vector2[] Rect(float x0,float x1,float y0,float y1) =>
        new[] { new Vector2(x0,y0),new Vector2(x1,y0),new Vector2(x1,y1),new Vector2(x0,y1) };

    internal static Bounds VentBounds(Vector3 front,float radius,int sign)
    {
        return Limits(new Vector3(sign < 0 ? -1 : .43f,.130f,front.z-radius-.160f),
            new Vector3(sign < 0 ? -.43f : 1,.350f,front.z-radius-.080f));
    }

    internal static List<Bounds> VentCuts()
    {
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(SkylineWidebodyAuthoring.Source);
        var wheel = stock.transform.Find("FR");
        float radius = TyreRadius(wheel,stock.transform);
        return new[] { -1,1 }.Select(s=>VentBounds(wheel.localPosition,radius,s)).ToList();
    }

    internal static float TyreRadius(Transform wheel,Transform car)
    {
        // Renderer.bounds on a prefab *asset* can be empty/stale. Compute the
        // vehicle-local tyre extent directly from its mesh and transform.
        var ext = wheel.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
        var matrix = car.worldToLocalMatrix*wheel.localToWorldMatrix;
        return Mathf.Abs(matrix.m10)*ext.x+Mathf.Abs(matrix.m11)*ext.y+Mathf.Abs(matrix.m12)*ext.z;
    }

    internal static void CleanClippedShell(Mesh mesh)
    {
        // Unity's secondary-UV unwrapper can collapse minute clipping slivers.
        // Remove only zero/tiny-area faces, never complete visible shell polygons.
        var p = mesh.vertices;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var input = mesh.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
            {
                if (Vector3.Cross(p[input[i+1]]-p[input[i]],p[input[i+2]]-p[input[i]]).sqrMagnitude < 1e-16f) continue;
                kept.Add(input[i]); kept.Add(input[i+1]); kept.Add(input[i+2]);
            }
            mesh.SetTriangles(kept,s);
        }
        mesh.RecalculateBounds();
    }

    internal static void SmoothPaint(Mesh mesh)
    {
        var p = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var t = mesh.GetTriangles(0);
        var sums = new Dictionary<Vector3Int,Vector3>();
        var positions = new Dictionary<Vector3Int,Vector3>();
        Vector3Int Key(int v) => Vector3Int.RoundToInt(p[v]*1000000);
        for (int i = 0; i < t.Length; i += 3)
        {
            var face = Vector3.Cross(p[t[i+1]]-p[t[i]],p[t[i+2]]-p[t[i]]);
            foreach (int v in new[] { t[i],t[i+1],t[i+2] })
            {
                var key = Key(v); sums.TryGetValue(key,out var sum); sums[key] = sum+face; positions[key] = p[v];
            }
        }
        var keys = sums.Keys.ToArray();
        Vector3 Unit(Vector3 v) => v.sqrMagnitude > 1e-30f ? v/Mathf.Sqrt(v.sqrMagnitude) : Vector3.forward;
        var samples = keys.Select(k=>(positions[k],Unit(sums[k]))).ToArray();
        var smooth = new Dictionary<Vector3Int,Vector3>();
        foreach (var key in keys)
        {
            var normal = Unit(sums[key]); var sum = normal;
            foreach (var sample in samples)
            {
                float d = (positions[key]-sample.Item1).sqrMagnitude;
                if (d < .0004f && Vector3.Dot(normal,sample.Item2) > .75f)
                    sum += sample.Item2*(1-d/.0004f);
            }
            smooth[key] = Unit(sum);
        }
        foreach (int v in t.Distinct())
        {
            var candidate = smooth[Key(v)];
            if (Vector3.Dot(candidate,n[v]) > .80f) n[v] = candidate;
            // Model's per-triangle palette UVs produce repeated blue gradients
            // on a finely tessellated patch. Give paint a coherent vehicle-space
            // sample while preserving any source lamp/marker atlas islands.
            if (uv[v].x >= .28f && uv[v].x <= .36f && uv[v].y >= .63f && uv[v].y <= .73f)
                uv[v] = new Vector2(.315f+p[v].z*.008f,.685f+p[v].y*.012f);
        }
        mesh.normals = n; mesh.uv = uv; mesh.RecalculateTangents();
    }

    private static float FrontWidth(float y) =>
        Mathf.Lerp(.609f,.450f,Mathf.InverseLerp(FrontBottom,FrontTop,y));

    internal static Vector3 FrontFace(CoupeSurface source,Vector2 p)
    {
        float u = p.x/FrontWidth(p.y);
        if (!source.Ray(new Vector3(u*.450f,FrontTop,3),Vector3.back,out var anchor) || anchor.z < 1.075f)
            throw new InvalidOperationException("Missing front bumper upper attachment seam.");
        float front = 1.383f-.128f*u*u+.006f*Mathf.InverseLerp(.190f,.075f,p.y);
        float blend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(FrontTop,.190f,p.y));
        return new Vector3(p.x,p.y,Mathf.Lerp(anchor.z,front,blend));
    }

    internal static Model FrontBumper(Mesh original)
    {
        var m = new Model();
        var source = new CoupeSurface(original,.53082f);
        var shoulder = CutShell(original,new List<Bounds> {
            Limits(new Vector3(-3,.350f,-3),new Vector3(3,3,3)),
            Limits(new Vector3(-3,-3,-3),new Vector3(3,3,1.080f)),
            Limits(new Vector3(-3,-3,-3),new Vector3(3,FrontTop,3))
        });
        m.AppendMesh(shoulder); Object.DestroyImmediate(shoulder);
        Vector3 Face(Vector2 p) => FrontFace(source,p);
        var holes = new List<Vector2[]> {
            Rounded(-.282f,.282f,.105f,.268f,.020f)
        };
        foreach (int sign in new[] { -1,1 })
        {
            holes.Add(Rounded(sign > 0 ? .415f : -.505f,sign > 0 ? .505f : -.415f,.115f,.179f,.014f));
            holes.Add(Rounded(sign > 0 ? .333f : -.389f,sign > 0 ? .389f : -.333f,.112f,.176f,.009f));
        }
        Skin(m,new[] { new Vector2(-.609f,FrontBottom),new Vector2(.609f,FrontBottom),
            new Vector2(.450f,FrontTop),new Vector2(-.450f,FrontTop) },holes.ToArray(),Face,Vector3.forward,.072f);
        foreach (int sign in new[] { -1,1 })
        {
            // Rectangular amber markers have their own material, not painted black plates.
            var marker = Rounded(sign > 0 ? .409f : -.475f,sign > 0 ? .475f : -.409f,.215f,.244f,.004f);
            var center = marker.Aggregate(Vector2.zero,(sum,p)=>sum+p)/marker.Length;
            for (int j = 0; j < marker.Length; j++)
                m.Triangle(FrontFace(source,center)+Vector3.forward*.002f,
                    FrontFace(source,marker[j])+Vector3.forward*.002f,
                    FrontFace(source,marker[(j+1)%marker.Length])+Vector3.forward*.002f,Vector3.forward,4);
            Vector3 Side(Vector2 p)
            {
                float y = p.y, width = FrontWidth(y);
                var front = FrontFace(source,new Vector2(sign*width,y));
                float z = Mathf.Lerp(1.080f,front.z,p.x);
                float upperX = source.Side(sign,FrontTop,z,.494f);
                float target = Mathf.Lerp(source.Side(sign,y,1.080f,.51f),width,p.x);
                float blend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(FrontTop,.190f,y));
                float x = Mathf.Lerp(upperX,target,blend);
                float frontX = Mathf.Lerp(source.Side(sign,FrontTop,front.z,.494f),width,blend);
                x += p.x*(width-frontX);
                return new Vector3(sign*x,y,z);
            }
            // One true duct with a painted divider. Both slots are recessed into
            // the side cheek; there are no projecting black fins/canards.
            var gills = new[] {
                new[] { new Vector2(.32f,.124f),new Vector2(.43f,.124f),new Vector2(.36f,.237f),new Vector2(.23f,.237f) },
                new[] { new Vector2(.53f,.124f),new Vector2(.65f,.124f),new Vector2(.58f,.237f),new Vector2(.45f,.237f) }
            };
            Skin(m,Rect(0,1,FrontBottom,FrontTop),gills,Side,Vector3.right*sign,.050f);
        }
        return m;
    }

    internal static Model Splitter()
    {
        var m = new Model();
        // A narrow rounded lip, following the nose in plan, not a snowplough.
        var outline = new List<Vector2> {
            new Vector2(-.585f,1.050f),new Vector2(-.628f,1.210f)
        };
        for (int i = 0; i <= 24; i++)
        {
            float u = Mathf.Lerp(-1,1,i/24f);
            outline.Add(new Vector2(u*.637f,1.417f-.128f*u*u));
        }
        outline.Add(new Vector2(.628f,1.210f)); outline.Add(new Vector2(.585f,1.050f));
        m.Prism(outline.ToArray(),new Vector3(0,.064f,0),Vector3.right,Vector3.forward,.013f);
        // Continuous dark lower edge only; no tall triangular corner fences.
        var edge = outline.Select(p=>new Vector2(p.x*1.003f,p.y+.001f)).ToArray();
        m.Prism(edge,new Vector3(0,.054f,0),Vector3.right,Vector3.forward,.006f,1);
        return m;
    }

    internal static Model FenderDucts(CoupeSurface source,Vector3 front,float radius)
    {
        var m = new Model();
        foreach (int sign in new[] { -1,1 })
        {
            var bounds = VentBounds(front,radius,sign);
            float z0 = bounds.min.z, z1 = bounds.max.z;
            Vector3 Face(Vector2 p)
            {
                float z = Mathf.Lerp(z0,z1,p.x);
                float stock = source.Side(sign,p.y,z,.515f);
                float swell = .020f*Mathf.Sin(p.x*Mathf.PI)*Mathf.Sin(Mathf.InverseLerp(.130f,.350f,p.y)*Mathf.PI);
                return new Vector3(sign*(stock+swell),p.y,z);
            }
            var openings = new[] {
                new[] { new Vector2(.16f,.152f),new Vector2(.40f,.152f),new Vector2(.52f,.326f),new Vector2(.23f,.326f) },
                new[] { new Vector2(.51f,.152f),new Vector2(.70f,.152f),new Vector2(.83f,.326f),new Vector2(.63f,.326f) }
            };
            Skin(m,Rect(0,1,.130f,.350f),openings,Face,Vector3.right*sign,.065f);
        }
        return m;
    }

    private static float RearLower(float x)
    {
        float ax = Mathf.Abs(x);
        if (ax <= .435f) return .190f;
        if (ax >= .540f) return .085f;
        return Mathf.Lerp(.190f,.085f,(ax-.435f)/.105f);
    }

    internal static Model RearBumper(Mesh original)
    {
        var m = new Model();
        var source = new CoupeSurface(original,.53082f);
        var upper = CutShell(original,new List<Bounds> {
            Limits(new Vector3(-3,.365f,-3),new Vector3(3,3,3)),
            Limits(new Vector3(-3,-3,-1.100f),new Vector3(3,3,3)),
            Limits(new Vector3(-3,-3,-3),new Vector3(3,.245f,3))
        });
        m.AppendMesh(upper); Object.DestroyImmediate(upper);
        Vector3 Upper(float x)
        {
            if (!source.Ray(new Vector3(x,.245f,-3),Vector3.forward,out var p))
                throw new InvalidOperationException("Missing rear fascia seam.");
            return p;
        }
        Vector3 Lower(float u) => new Vector3(u*.607f,RearLower(u*.607f),
            -1.403f+.064f*Mathf.Pow(Mathf.Abs(u),4));
        var stations = new SortedSet<float>(Enumerable.Range(0,41).Select(i=>Mathf.Lerp(-1,1,i/40f)));
        foreach (float x in new[] { -.540f,-.435f,.435f,.540f }) stations.Add(x/.607f);
        var steps = stations.ToArray();
        for (int i = 0; i < steps.Length-1; i++)
        {
            float a = steps[i], b = steps[i+1];
            var u = Upper(a*.520f); var v = Upper(b*.520f); var p = Lower(a); var q = Lower(b);
            m.Quad(u,v,q,p,Vector3.back);
            m.Quad(u+Vector3.forward*.012f,p+Vector3.forward*.012f,q+Vector3.forward*.012f,v+Vector3.forward*.012f,Vector3.forward,1);
            m.Quad(p,q,q+Vector3.forward*.018f,p+Vector3.forward*.018f,Vector3.down);
        }
        foreach (int sign in new[] { -1,1 })
        {
            Vector3 Side(Vector2 p)
            {
                float z = Mathf.Lerp(-1.100f,Upper(sign*.520f).z,p.x);
                float x = source.Side(sign,.245f,z,.52f);
                float lowX = Mathf.Lerp(source.Side(sign,.100f,-1.100f,.52f),.607f,p.x);
                float width = Mathf.Lerp(lowX,x,Mathf.InverseLerp(.085f,.245f,p.y));
                float frontZ = Mathf.Lerp(-1.100f,Lower(sign).z,p.x);
                z = Mathf.Lerp(frontZ,z,Mathf.InverseLerp(.085f,.245f,p.y));
                return new Vector3(sign*width,p.y,z);
            }
            var vents = new[] {
                new[] { new Vector2(.20f,.140f),new Vector2(.30f,.140f),new Vector2(.37f,.218f),new Vector2(.26f,.218f) },
                new[] { new Vector2(.40f,.140f),new Vector2(.51f,.140f),new Vector2(.57f,.218f),new Vector2(.46f,.218f) }
            };
            Skin(m,Rect(0,1,.085f,.245f),vents,Side,Vector3.right*sign,.045f);
        }
        return m;
    }

    internal static Model Diffuser()
    {
        var m = new Model();
        var opening = Enumerable.Range(0,32).Select(i=> {
            float a = i*Mathf.PI*2/32;
            return new Vector2(-.395f+Mathf.Cos(a)*.064f,.108f+Mathf.Sin(a)*.064f);
        }).ToArray();
        var surround = new[] { new Vector2(-.505f,.115f),new Vector2(.505f,.115f),
            new Vector2(.455f,.194f),new Vector2(-.455f,.194f) };
        Skin(m,surround,new[] { opening },p=>new Vector3(p.x,p.y,-1.407f),Vector3.back,.026f,false,3);
        // Short undertray sections are hidden by the bumper, not exposed side bars.
        var ramp = new[] { new Vector2(-1.175f,.070f),new Vector2(-1.408f,.137f),
            new Vector2(-1.408f,.124f),new Vector2(-1.175f,.057f) };
        m.Prism(ramp,new Vector3(.075f,0,0),Vector3.forward,Vector3.up,.790f,3);
        // Reference has two restrained vertical strakes, not four diagonal teeth.
        foreach (float x in new[] { -.180f,.180f })
            m.Prism(new[] { new Vector2(-1.215f,.088f),new Vector2(-1.417f,.161f),
                new Vector2(-1.426f,.066f),new Vector2(-1.390f,.064f),new Vector2(-1.215f,.068f) },
                new Vector3(x,0,0),Vector3.forward,Vector3.up,.015f,3);
        m.Prism(new[] { new Vector2(-.096f,.170f),new Vector2(.096f,.170f),
            new Vector2(.076f,.145f),new Vector2(-.076f,.145f) },
            new Vector3(0,0,-1.426f),Vector3.right,Vector3.up,.007f,4);
        return m;
    }

    internal static void ConfigureMaterials()
    {
        string output = SkylineAeroStyleAuthoring.Output;
        var rubber = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/MainMenu/Countryside/Faceted/Charcoal rubber.mat");
        Material Material(string name,Color color,CarFinish finish = CarFinish.Automatic)
        {
            string path = output+"/"+name+".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = GarageAuthoring.PartMaterial(rubber, name, finish);
                AssetDatabase.CreateAsset(mat,path);
            }
            mat.SetColor("_BaseColor",color);
            mat.SetFloat("_OutlineWidth",.0008f); mat.SetFloat("_OutlinePixels",.65f);
            EditorUtility.SetDirty(mat); return mat;
        }
        var interior = Material("Aero Recessed Duct Interior",new Color(.027f,.032f,.043f,1));
        var amber = Material("Aero Amber Marker",new Color(1f,.64f,.008f,1));
        var graphite = Material("Aero Diffuser Graphite",new Color(.21f,.205f,.24f,1),CarFinish.Graphite);
        foreach (string name in new[] { "Aero Front Bumper - Deep Intakes and Amber Markers",
            "Recessed Side Ducts and Bumper Gills","Aero Rear Bumper - Raised Diffuser Surround","V2 Rear Diffuser and Red Reflector" })
        {
            string path = SkylineAeroStyleAuthoring.KitFolder+"/Parts/"+name+".prefab";
            var part = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var renderer = part.GetComponent<MeshRenderer>();
                var materials = renderer.sharedMaterials;
                materials[1] = interior;
                if (name.StartsWith("Aero Front")) materials[4] = amber;
                if (name.StartsWith("V2 Rear Diffuser")) materials[3] = graphite;
                renderer.sharedMaterials = materials;
                PrefabUtility.SaveAsPrefabAsset(part,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(part); }
        }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Chasing Horizon/Skyline Aero Style/Rebuild Reference Bumpers Vents and Diffuser")]
    public static void Rebuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Rebuild outside Play Mode.");
        var car = PrefabUtility.LoadPrefabContents(SkylineWidebodyAuthoring.Source);
        Mesh original = null, fit = null;
        var report = new StringBuilder("# Aero Style — corrected fascia, real ducts and integrated diffuser\n\n");
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            original = SkylineWidebodyAuthoring.VehicleMesh(car);
            fit = SkylineWidebodyAuthoring.StripStockAero(original,report);
            var surface = new CoupeSurface(fit,.53082f);
            var front = car.transform.Find("FR");
            float radius = front.GetComponent<Renderer>().bounds.extents.y;
            void Replace(Mesh mesh,string path,bool vehicleUnits = true)
            {
                try
                {
                    // Imported Body coordinates are 100x smaller. Validate the
                    // vehicle-space shell, not an absolute-area threshold after conversion.
                    if (vehicleUnits) ValidateMesh(mesh,report);
                    var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (!existing) throw new InvalidOperationException("Missing persistent mesh: "+path);
                    EditorUtility.CopySerialized(mesh,existing);
                    // Force the native mesh/GPU buffers dirty, not only its serialized data.
                    existing.vertices = mesh.vertices; existing.normals = mesh.normals;
                    for (int s = 0; s < mesh.subMeshCount; s++) existing.SetTriangles(mesh.GetTriangles(s),s);
                    existing.RecalculateBounds();
                    EditorUtility.SetDirty(existing);
                }
                finally { Object.DestroyImmediate(mesh); }
            }
            void Part(Model model,string name)
            {
                var mesh = model.Mesh(name);
                if (!name.StartsWith("V2 Rear Diffuser") && !name.StartsWith("Painted Aero")) SmoothPaint(mesh);
                Replace(mesh,SkylineAeroStyleAuthoring.KitFolder+"/Meshes/"+name+".asset");
            }
            Part(FrontBumper(fit),"Aero Front Bumper - Deep Intakes and Amber Markers");
            Part(Splitter(),"Painted Aero Front Splitter");
            Part(FenderDucts(surface,front.localPosition,radius),"Recessed Side Ducts and Bumper Gills");
            Part(RearBumper(fit),"Aero Rear Bumper - Raised Diffuser Surround");
            Part(Diffuser(),"V2 Rear Diffuser and Red Reflector");
            foreach (int sign in new[] { -1,1 })
                Part(SkylineAeroStyleAuthoring.Fender(surface,front.localPosition,radius,sign,false),
                    (sign < 0 ? "Left" : "Right")+" Smooth Front Aero Fender");
            var shell = CutShell(fit,SkylineAeroStyleAuthoring.Cuts());
            CleanClippedShell(shell);
            shell.name = "Skyline Aero Style Fitted Shell";
            var definition = AssetDatabase.LoadAssetAtPath<SkylineBodyKitDefinition>(SkylineAeroStyleAuthoring.ResourcePath);
            var runtime = Object.Instantiate(shell); runtime.name = definition.body.name;
            var body = car.transform.Find("Car body/Body");
            var matrix = body.worldToLocalMatrix*car.transform.localToWorldMatrix;
            runtime.vertices = runtime.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            runtime.normals = runtime.normals.Select(n=>matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
            runtime.RecalculateBounds(); runtime.RecalculateTangents();
            Replace(runtime,AssetDatabase.GetAssetPath(definition.body),false);
            Replace(shell,SkylineAeroStyleAuthoring.KitFolder+"/Meshes/Skyline Aero Style Fitted Shell.asset");

            // Clip old shader-expanded ink only in the new side-panel apertures.
            var inkTransform = body.Find("Toon Panel Lines");
            var ink = Object.Instantiate(inkTransform.GetComponent<MeshFilter>().sharedMesh);
            var points = ink.vertices; var input = ink.triangles; var kept = new List<int>();
            var inkMatrix = car.transform.worldToLocalMatrix*inkTransform.localToWorldMatrix;
            var cuts = SkylineAeroStyleAuthoring.Cuts();
            cuts.Add(Limits(new Vector3(-1,.591f,-1.45f),new Vector3(1,.85f,-1.10f)));
            foreach (var axle in new[] { front.localPosition,car.transform.Find("RR").localPosition })
                foreach (int sign in new[] { -1,1 })
                    cuts.Add(Limits(new Vector3(sign < 0 ? -1 : .45f,-.05f,axle.z-radius-.13f),
                        new Vector3(sign < 0 ? -.45f : 1,.59f,axle.z+radius+.13f)));
            for (int i = 0; i < input.Length; i += 6)
            {
                var a = inkMatrix.MultiplyPoint3x4(points[input[i]]);
                var b = inkMatrix.MultiplyPoint3x4(points[input[i+2]]);
                if (cuts.Any(c=>c.Contains(a) || c.Contains(b) || c.Contains((a+b)*.5f))) continue;
                for (int j = 0; j < 6; j++) kept.Add(input[i+j]);
            }
            ink.SetTriangles(kept,0); ink.name = definition.bodyInk.name;
            EditorUtility.CopySerialized(ink,definition.bodyInk); EditorUtility.SetDirty(definition.bodyInk);
            Object.DestroyImmediate(ink);
            ConfigureMaterials();
            AssetDatabase.SaveAssets();
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
        car = PrefabUtility.LoadPrefabContents(SkylineAeroStyleAuthoring.KitFolder+"/Skyline Aero Style - Inspection.prefab");
        try { ValidateFit(car,car.transform.Find("Car body/Skyline Reference Aero Style Kit"),report,SkylineAeroStyleAuthoring.PartCount); }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        File.WriteAllText("Library/SkylineAeroStyleRevision.result",report.ToString());
        Debug.Log("SKYLINE AERO REFERENCE SURFACE REBUILD PASSED");
    }

    public static void RenderInspection()
    {
        SkylineAeroStyleAuthoring.RefreshViews();
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SkylineAeroStyleAuthoring.KitFolder+"/Skyline Aero Style - Inspection.prefab");
        var shots = new[] {
            ("GameplayRear",new Vector3(0,.72f,-3.9f),new Vector3(0,.32f,-.25f),.73f),
            ("LowRear",new Vector3(2,.55f,-3.4f),new Vector3(0,.28f,-.40f),1.05f),
            ("LowFront",new Vector3(2,.65f,3.3f),new Vector3(0,.28f,.30f),1.05f),
            ("FenderVent",new Vector3(2,.32f,.44f),new Vector3(.51f,.24f,.44f),.235f),
            ("BumperVent",new Vector3(2,.40f,2.1f),new Vector3(.52f,.205f,1.20f),.32f),
            ("FenderDuctOnly",new Vector3(2,.32f,.44f),new Vector3(.51f,.24f,.44f),.235f),
            ("FrontBumperOnly",new Vector3(2,.40f,2.1f),new Vector3(.52f,.205f,1.20f),.32f)
        };
        foreach (var shot in shots)
        {
            var preview = new PreviewRenderUtility();
            try
            {
                var car = Object.Instantiate(source);
                car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                if (shot.Item1.EndsWith("Only"))
                    foreach (var renderer in car.GetComponentsInChildren<MeshRenderer>(true))
                        renderer.enabled = shot.Item1.StartsWith("Fender") ?
                            renderer.name == "Recessed Side Ducts and Bumper Gills" :
                            renderer.name == "Aero Front Bumper - Deep Intakes and Amber Markers";
                preview.AddSingleGO(car);
                preview.ambientColor = new Color(.48f,.48f,.52f);
                preview.lights[0].intensity = 1.4f;
                preview.lights[0].transform.rotation = Quaternion.Euler(35,-35,0);
                preview.lights[1].intensity = .7f;
                preview.lights[1].transform.rotation = Quaternion.Euler(25,140,0);
                preview.camera.orthographic = true; preview.camera.orthographicSize = shot.Item4;
                preview.camera.nearClipPlane = .03f; preview.camera.farClipPlane = 20;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.12f,.15f,.19f);
                preview.camera.transform.position = shot.Item2;
                preview.camera.transform.LookAt(shot.Item3);
                preview.BeginStaticPreview(new Rect(0,0,1280,960)); preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes(SkylineAeroStyleAuthoring.KitFolder+"/Previews/Skyline Aero Style-"+shot.Item1+".png",texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            finally { preview.Cleanup(); }
        }
        AssetDatabase.Refresh();
    }

    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(SkylineWidebodyAuthoring.Source);
        Mesh mesh = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            mesh = SkylineWidebodyAuthoring.VehicleMesh(car);
            var surface = new CoupeSurface(mesh,.53082f);
            var report = new StringBuilder();
            foreach (string name in new[] { "FL","FR","RL","RR" })
                report.AppendLine(name+" "+car.transform.Find(name).localPosition.ToString("F5")+" "+car.transform.Find(name).GetComponent<Renderer>().bounds);
            for (float z = .20f; z < .76f; z += .04f)
                report.AppendLine("Side z="+z.ToString("F3")+" x(y=.13/.22/.33) "+
                    string.Join(" / ",new[] { .13f,.22f,.33f }.Select(y=>surface.Side(1,y,z,0).ToString("F5"))));
            foreach (float y in new[] { .285f,.300f,.350f })
                foreach (float x in new[] { 0f,.30f,.45f,.50f,.52f,.53f })
                    report.AppendLine("Front "+x+","+y+" "+(surface.Ray(new Vector3(x,y,3),Vector3.back,out var p) ? p.ToString("F5") : "none"));
            File.WriteAllText("Library/SkylineAeroRevisionSource.txt",report.ToString());
        }
        finally
        {
            if (mesh) Object.DestroyImmediate(mesh);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    private static float Cross(Vector2 a,Vector2 b) => a.x*b.y-a.y*b.x;

    // Convex hole subtraction in the surface's 2D parameter space.
    private static void Subtract(List<Vector2> polygon,Vector2[] hole,List<List<Vector2>> output)
    {
        var remaining = polygon;
        for (int edge = 0; edge < hole.Length && remaining.Count >= 3; edge++)
        {
            var a = hole[edge]; var d = hole[(edge+1)%hole.Length]-a;
            var inside = new List<Vector2>(); var outside = new List<Vector2>();
            for (int i = 0; i < remaining.Count; i++)
            {
                var p = remaining[i]; var q = remaining[(i+1)%remaining.Count];
                float dp = Cross(d,p-a), dq = Cross(d,q-a);
                if (dp >= 0) inside.Add(p); else outside.Add(p);
                if ((dp >= 0) != (dq >= 0))
                {
                    var intersection = Vector2.LerpUnclamped(p,q,dp/(dp-dq));
                    inside.Add(intersection); outside.Add(intersection);
                }
            }
            if (outside.Count >= 3) output.Add(outside);
            remaining = inside;
        }
    }

    internal static Vector2[] Rounded(float x0,float x1,float y0,float y1,float r)
    {
        var p = new List<Vector2>();
        foreach (var corner in new[] { new Vector3(x1-r,y1-r,0),new Vector3(x0+r,y1-r,90),
            new Vector3(x0+r,y0+r,180),new Vector3(x1-r,y0+r,270) })
            for (int j = 0; j <= 3; j++)
            {
                float angle = (corner.z+j*30)*Mathf.Deg2Rad;
                p.Add(new Vector2(corner.x+Mathf.Cos(angle)*r,corner.y+Mathf.Sin(angle)*r));
            }
        return p.ToArray();
    }

    private static bool Contains(Vector2 p,Vector2[] polygon) =>
        Enumerable.Range(0,polygon.Length).All(i=>Cross(polygon[(i+1)%polygon.Length]-polygon[i],p-polygon[i]) >= -.000001f);

    internal static void Skin(Model model,Vector2[] boundary,Vector2[][] holes,
        Func<Vector2,Vector3> face,Vector3 normal,float depth = .055f,bool backing = true,int paint = 0)
    {
        float x0 = boundary.Min(p=>p.x), x1 = boundary.Max(p=>p.x);
        float y0 = boundary.Min(p=>p.y), y1 = boundary.Max(p=>p.y);
        const int columns = 24, rows = 8;
        // Clip against the outer convex boundary as well as the openings.
        List<Vector2> Intersection(List<Vector2> poly)
        {
            for (int e = 0; e < boundary.Length && poly.Count >= 3; e++)
            {
                var a = boundary[e]; var d = boundary[(e+1)%boundary.Length]-a;
                var next = new List<Vector2>();
                for (int i = 0; i < poly.Count; i++)
                {
                    var p = poly[i]; var q = poly[(i+1)%poly.Count];
                    float dp = Cross(d,p-a), dq = Cross(d,q-a);
                    if (dp >= 0) next.Add(p);
                    if ((dp >= 0) != (dq >= 0)) next.Add(Vector2.LerpUnclamped(p,q,dp/(dp-dq)));
                }
                poly = next;
            }
            return poly;
        }
        void Triangle(Vector2 a,Vector2 b,Vector2 c)
        {
            var fragments = new List<List<Vector2>> { Intersection(new List<Vector2> { a,b,c }) };
            foreach (var hole in holes)
            {
                var next = new List<List<Vector2>>();
                foreach (var poly in fragments) if (poly.Count >= 3) Subtract(poly,hole,next);
                fragments = next;
            }
            foreach (var poly in fragments)
                for (int i = 1; i < poly.Count-1; i++)
                {
                    if (Mathf.Abs(Cross(poly[i]-poly[0],poly[i+1]-poly[0])) < 1e-10f) continue;
                    var p = face(poly[0]); var q = face(poly[i]); var r = face(poly[i+1]);
                    if (Vector3.Cross(q-p,r-p).sqrMagnitude < 1e-16f) continue;
                    model.Triangle(p,q,r,normal,paint);
                    model.Triangle(p-normal*.010f,r-normal*.010f,q-normal*.010f,-normal,1);
                }
        }
        for (int i = 0; i < columns; i++)
            for (int j = 0; j < rows; j++)
            {
                var a = new Vector2(Mathf.Lerp(x0,x1,i/(float)columns),Mathf.Lerp(y0,y1,j/(float)rows));
                var b = new Vector2(Mathf.Lerp(x0,x1,(i+1)/(float)columns),a.y);
                var c = new Vector2(b.x,Mathf.Lerp(y0,y1,(j+1)/(float)rows));
                var d = new Vector2(a.x,c.y);
                Triangle(a,b,c); Triangle(a,c,d);
            }
        foreach (var hole in holes)
        {
            var center = hole.Aggregate(Vector2.zero,(sum,p)=>sum+p)/hole.Length;
            for (int edge = 0; edge < hole.Length; edge++)
                for (int j = 0; j < 4; j++)
                {
                    var a = Vector2.Lerp(hole[edge],hole[(edge+1)%hole.Length],j/4f);
                    var b = Vector2.Lerp(hole[edge],hole[(edge+1)%hole.Length],(j+1)/4f);
                    if (!Contains((a+b)*.5f,boundary)) continue;
                    var p = face(a); var q = face(b);
                    var inward = face(center)-(p+q)*.5f;
                    model.Quad(p,q,q-normal*depth,p-normal*depth,inward,1);
                }
            if (backing)
                for (int i = 1; i < hole.Length-1; i++)
                    model.Triangle(face(hole[0])-normal*depth,face(hole[i])-normal*depth,
                        face(hole[i+1])-normal*depth,normal,1);
        }
        for (int edge = 0; edge < boundary.Length; edge++)
            for (int j = 0; j < 24; j++)
            {
                var a = Vector2.Lerp(boundary[edge],boundary[(edge+1)%boundary.Length],j/24f);
                var b = Vector2.Lerp(boundary[edge],boundary[(edge+1)%boundary.Length],(j+1)/24f);
                if (holes.Any(h=>Contains((a+b)*.5f,h))) continue;
                var p = face(a); var q = face(b);
                if (Vector3.Distance(p,q) < .000001f) continue;
                model.Quad(p,p-normal*.010f,q-normal*.010f,q,Vector3.Cross(q-p,normal),paint);
            }
    }
}
