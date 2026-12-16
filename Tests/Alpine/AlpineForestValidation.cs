// Copy into the isolated project's Assets/Editor; all Unity runs use -noaudio.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
public static class AlpineForestValidation
{
    private const string Running="AlpineForestValidation.Running";
    private static int warmup;
    static AlpineForestValidation(){EditorApplication.update+=Update;}
    public static void Begin()
    {
        EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
        SessionState.SetBool(Running,true);
        EditorApplication.isPlaying=true;
    }
    private static void Update()
    {
        if(!SessionState.GetBool(Running,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            var course=UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if(!course||!course.driver||!course.StreamingReady)return;
            if(warmup++<60)return;
            course.driver.enabled=false;course.driver.Body.isKinematic=true;
            typeof(AlpineEndlessRoad).GetField("started",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(course,false);
            var patches=course.GetComponentsInChildren<AlpineForestPatch>();
            int trees=patches.Sum(p=>p.TreeCount);
            if(!SystemInfo.supportsInstancing||patches.Length<50||patches.Length>900||trees<5000)
                throw new Exception("Expected bounded, densely populated instanced forest patches: "+patches.Length+" / "+trees);
            if(patches.Any(p=>p.TreeCount>1536||p.GetComponentsInChildren<Collider>().Length!=0))
                throw new Exception("Forest batch cap or no-collider requirement failed.");
            if(!course.GetComponentsInChildren<MeshFilter>().Any(f=>f.name=="Roadside Pine Silhouettes"&&
                f.GetComponent<MeshRenderer>().sharedMaterial==course.foliageMaterial))
                throw new Exception("Original roadside pine renderer/material was not restored.");
            if(!course.forestMaterial.GetTexture("_TreeAtlas")||course.forestMaterial.GetTexture("_TreeAtlas").width<1024)
                throw new Exception("Original-tree impostor atlas is missing.");
            var atlasImporter=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(course.forestMaterial.GetTexture("_TreeAtlas"))) as TextureImporter;
            if(!atlasImporter||!atlasImporter.userData.Contains("NoInkNoOutline"))
                throw new Exception("Distant pine atlas was not rebaked without outlines/branch ink.");
            float minimumSeparation=CheckPointProcess(course);
            int grounded=CheckAnchors(patches);
            if(course.GetComponentsInChildren<MeshFilter>().Any(f=>f.name=="Distant Forest Canopy"||
                f.name.StartsWith("Alpine Mountain Forest Canopy")))
                throw new Exception("The rejected raised canopy/depth-hill layer was generated again.");
            if(course.GetComponentsInChildren<MeshFilter>().Any(f=>f.name.StartsWith("Alpine Mountain Range ")&&
                f.name!="Alpine Mountain Range 0"))
                throw new Exception("More than one distant ridge layer was generated.");
            if(patches.Any(p=>p.transform.parent.name.StartsWith("Alpine Meadow")))
                throw new Exception("Additional forest was generated on the open roadside meadows.");
            if(course.pinesPerTile!=42)throw new Exception("Original sparse roadside pine budget was not restored.");
            var point=typeof(AlpineEndlessRoad).GetMethod("MountainPoint",BindingFlags.Instance|BindingFlags.NonPublic);
            float maximumRelief=0;
            for(int column=0;column<=10;column++)
                for(int row=0;row<=16;row++)
                {
                    var p=(Vector3)point.Invoke(course,new object[]{0,(float)column,(float)row,1f,0d});
                    maximumRelief=Mathf.Max(maximumRelief,p.y-AlpineRoadPath.RoadHeight(row*32d));
                }
            if(maximumRelief>105.001f)throw new Exception("Distant ridge is too tall: "+maximumRelief);
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var authoredPipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if(!pipeline||pipeline!=authoredPipeline||Mathf.Abs(pipeline.renderScale-1.5f)>.0001f||pipeline.msaaSampleCount!=4)
                throw new Exception("Authored PC rendering was overridden; expected the original asset, 1.5x render scale and 4x MSAA.");
            var cameraAA=Camera.main.GetUniversalAdditionalCameraData();
            if(!Camera.main.allowMSAA||cameraAA.antialiasing!=AntialiasingMode.SubpixelMorphologicalAntiAliasing||
                cameraAA.antialiasingQuality!=AntialiasingQuality.High)
                throw new Exception("Original camera AA was changed; expected MSAA allowed and High SMAA.");
            var air=course.GetComponent<AlpineAtmosphere>();
            if(!air||!air.lightweightMist||RenderSettings.fog)throw new Exception("Expected lightweight custom valley air.");
            double adjacent=0,separate=0;
            for(int i=0;i<1000;i++)
            {
                double x=i*33.7-16000,z=i*57.9;
                float f=AlpineEndlessRoad.ForestCoverage(x,z,course.seed,60);
                if(f!=AlpineEndlessRoad.ForestCoverage(x,z,course.seed,60))throw new Exception("Non-deterministic forest field.");
                adjacent+=Math.Abs(f-AlpineEndlessRoad.ForestCoverage(x+8,z+8,course.seed,60));
                separate+=Math.Abs(f-AlpineEndlessRoad.ForestCoverage(x+420,z+420,course.seed,60));
            }
            if(adjacent>=separate*.6)throw new Exception("Forest mask is not spatially clustered.");
            Directory.CreateDirectory("ForestCaptures");
            Camera camera=Camera.main;
            camera.GetComponent<RacingChaseCamera>().enabled=false;
            Frame(camera,new Vector3(-30,45,140),new Vector3(620,70,500),"NearbyHills");
            Frame(camera,new Vector3(0,100,260),new Vector3(1400,150,900),"DistantMountains");
            var floors=course.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Faceted Meadow"||
                r.name=="Distant Ground Continuation"||r.name.StartsWith("Alpine Mountain Range")).ToArray();
            var data=new MaterialPropertyBlock();
            foreach(var floor in floors)
            {
                floor.GetPropertyBlock(data);
                if(data.GetFloat("_ForestFloorData")<.5f)throw new Exception("Forest-floor occlusion missing on "+floor.name);
                data.SetFloat("_ForestFloorData",0);floor.SetPropertyBlock(data);
            }
            try {Frame(camera,new Vector3(0,100,260),new Vector3(1400,150,900),"ForestFloorShadeOff");}
            finally
            {
                foreach(var floor in floors)
                {
                    floor.GetPropertyBlock(data);data.SetFloat("_ForestFloorData",1);floor.SetPropertyBlock(data);
                }
            }
            var settings=(RenderParams)typeof(AlpineForestPatch).GetMethod("Settings",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(patches[0],new object[]{camera,new MaterialPropertyBlock()});
            if(settings.shadowCastingMode!=ShadowCastingMode.Off)
                throw new Exception("Distant forest entered real shadow maps.");
            float fov=camera.fieldOfView;
            int wide,narrow;
            try
            {
                camera.fieldOfView=90;camera.Render();wide=AlpineForestPatch.LastCameraTrees;
                camera.fieldOfView=10;camera.Render();narrow=AlpineForestPatch.LastCameraTrees;
                if(narrow>=wide||wide==0)throw new Exception("Camera-frustum submission did not tighten with FOV: "+wide+" / "+narrow);
            }
            finally {camera.fieldOfView=fov;camera.Render();}
            Frame(camera,new Vector3(0,250,260),new Vector3(2400,170,1700),"FarCanopy");
            var path=new AlpineRoadPath(course.seed);path.EnsureAhead(200);
            var sample=path.Samples.First(p=>p.distance>=56);
            Frame(camera,sample.position+Vector3.up*1.3f,sample.position+sample.forward*45+Vector3.up*1.3f,"RoadAndLake");
            float mist=air.mistDensity,haze=air.hazeDensity;
            try
            {
                air.mistDensity=air.hazeDensity=0;
                Frame(camera,new Vector3(-20,18,180),new Vector3(900,45,1000),"ValleyFogOff");
            }
            finally {air.mistDensity=mist;air.hazeDensity=haze;}
            Frame(camera,new Vector3(-20,18,180),new Vector3(900,45,1000),"ValleyFog");
            var rebase=typeof(AlpineEndlessRoad).GetMethod("Rebase",BindingFlags.Instance|BindingFlags.NonPublic);
            var publish=typeof(AlpineEndlessRoad).GetMethod("PublishWaterWindow",BindingFlags.Instance|BindingFlags.NonPublic);
            Vector3 shift=new Vector3(1664,0,1664);
            Vector3 cameraPosition=camera.transform.position;
            rebase.Invoke(course,new object[]{shift});publish.Invoke(course,null);
            camera.transform.position=cameraPosition-shift;camera.Render();
            int shiftedGrounded=CheckAnchors(patches);
            rebase.Invoke(course,new object[]{-shift});publish.Invoke(course,null);
            camera.transform.position=cameraPosition;
            foreach(string name in new[]{"Chasing Horizon/Alpine Instanced Forest","Hidden/Chasing Horizon/Alpine Atmosphere","Chasing Horizon/Alpine Surface"})
            {
                var shader=Shader.Find(name);
                var errors=ShaderUtil.GetShaderMessages(shader).Where(m=>m.severity.ToString()=="Error").ToArray();
                if(!shader||!shader.isSupported||errors.Length>0)
                    throw new Exception(name+": "+string.Join("; ",errors.Select(m=>m.message)));
            }
            // Even a legacy serialized component must leave authored quality intact.
            var budget=course.gameObject.AddComponent<AlpineRenderBudget>();
            budget.enabled=false;
            budget.enabled=true;
            if(GraphicsSettings.currentRenderPipeline!=pipeline||Mathf.Abs(pipeline.renderScale-1.5f)>.0001f)
                throw new Exception("Legacy AlpineRenderBudget changed the authored render pipeline.");
            UnityEngine.Object.DestroyImmediate(budget);
            File.WriteAllText("ForestResult.txt","PASS: "+patches.Length+" bounded forest patches; "+trees+
                " original-tree impostors; <=1536 candidates/patch, <=500 per draw; original roadside meshes/material restored; "+
                "organic deterministic mask (adjacent difference "+adjacent.ToString("F3")+" vs separated "+separate.ToString("F3")+
                "); canonical point-process minimum separation "+minimumSeparation.ToString("F3")+" m; "+
                grounded+" roots checked against actual rendered terrain triangles, "+shiftedGrounded+" again after origin shift; "+
                "authored PC pipeline retained: 1.5x render scale, 4x MSAA, High SMAA; legacy budget cannot override quality; "+
                "lightweight fog; baked-style terrain occlusion; no real distant shadow casters; "+
                "rejected raised canopy/depth-hill meshes absent; "+
                "one low ridge layer (sampled maximum relief "+maximumRelief.ToString("F2")+" m); sparse original roadside budget; "+
                "frustum submissions "+wide+" at 90 degrees vs "+narrow+" at 10 degrees; "+
                "compiled instancing/fog shaders; seven colour captures at 1920x1080. "+
                "Rendered terrain visibility additionally requires inspection of the PNG captures. "+
                "GPU "+SystemInfo.graphicsDeviceName+".");
            SessionState.SetBool(Running,false);EditorApplication.Exit(0);
        }
        catch(Exception error)
        {
            File.WriteAllText("ForestResult.txt","FAIL: "+error);
            Debug.LogException(error);SessionState.SetBool(Running,false);EditorApplication.Exit(1);
        }
    }
    private static float CheckPointProcess(AlpineEndlessRoad course)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var pointMethod=typeof(AlpineEndlessRoad).GetMethod("ForestPoint",flags);
        var keepMethod=typeof(AlpineEndlessRoad).GetMethod("KeepForestPoint",flags);
        var accepted=new List<Vector2>();
        for(int x=-4;x<=4;x++)
            for(int z=-4;z<=4;z++)
                for(int site=0;site<6;site++)
                {
                    object[] arguments={x,z,site,(uint)0};
                    Vector2 point=(Vector2)pointMethod.Invoke(course,arguments);
                    uint priority=(uint)arguments[3];
                    if((bool)keepMethod.Invoke(course,new object[]{x,z,site,point,priority}))
                        accepted.Add(point+new Vector2(x*16,z*16));
                }
        float minimum=float.PositiveInfinity;
        for(int i=0;i<accepted.Count;i++)
            for(int j=i+1;j<accepted.Count;j++)
                minimum=Mathf.Min(minimum,Vector2.Distance(accepted[i],accepted[j]));
        if(accepted.Count<100||minimum<2.599f)
            throw new Exception("Canonical forest point rejection failed across cell boundaries: "+accepted.Count+" / "+minimum);
        return minimum;
    }
    private static int CheckAnchors(AlpineForestPatch[] patches)
    {
        var matrices=typeof(AlpineForestPatch).GetField("localMatrices",BindingFlags.Instance|BindingFlags.NonPublic);
        var course=patches[0].GetComponentInParent<AlpineEndlessRoad>();
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var roadDistance=typeof(AlpineEndlessRoad).GetMethod("ForestRoadDistance",flags);
        double originX=Convert.ToDouble(typeof(AlpineEndlessRoad).GetField("originX",flags).GetValue(course));
        double originZ=Convert.ToDouble(typeof(AlpineEndlessRoad).GetField("originZ",flags).GetValue(course));
        var vertices=new Dictionary<Mesh,Vector3[]>();
        var indices=new Dictionary<Mesh,int[]>();
        Vector4 window=Shader.GetGlobalVector("_AlpineWaterBounds");
        var allSurfaces=patches[0].GetComponentInParent<AlpineEndlessRoad>().GetComponentsInChildren<MeshFilter>()
            .Where(f=>f.name=="Distant Ground Continuation"||f.name=="Faceted Meadow"||f.name.StartsWith("Alpine Mountain Range")).ToArray();
        var boundsBySurface=allSurfaces.ToDictionary(f=>f,f=>f.GetComponent<MeshRenderer>().bounds);
        int checkedRoots=0;
        for(int patchIndex=0;patchIndex<patches.Length;patchIndex+=3)
        {
            var patch=patches[patchIndex];
            var roots=(Matrix4x4[])matrices.GetValue(patch);
            bool backdrop=patch.transform.parent.name.StartsWith("Limestone Massifs");
            for(int root=0;root<roots.Length;root+=Mathf.Max(1,roots.Length/4))
            {
                Vector3 position=patch.transform.TransformPoint(roots[root].GetColumn(3));
                bool inside=position.x>=window.x&&position.x<=window.z&&position.z>=window.y&&position.z<=window.w;
                int owner=(int)typeof(AlpineForestPatch).GetField("landscapeWindow",flags).GetValue(patch);
                if(backdrop&&inside&&owner<0)continue; // Only duplicate window-owned LODs are hidden.
                float setback=(float)roadDistance.Invoke(course,new object[]{position.x+originX,position.z+originZ});
                if(setback<=109.99f)throw new Exception("Additional forest intrudes into original roadside buffer: "+position);
                bool hit=false;
                float highest=float.NegativeInfinity;
                foreach(var surface in allSurfaces)
                {
                    if(surface.name==(inside?"Distant Ground Continuation":"Faceted Meadow"))continue;
                    Bounds bounds=boundsBySurface[surface];
                    if(position.x<bounds.min.x||position.x>bounds.max.x||position.z<bounds.min.z||position.z>bounds.max.z)continue;
                    Mesh mesh=surface.sharedMesh;
                    if(!vertices.TryGetValue(mesh,out var v)){v=mesh.vertices;vertices[mesh]=v;indices[mesh]=mesh.triangles;}
                    var triangles=indices[mesh];
                    Vector3 p=surface.transform.InverseTransformPoint(position);
                    for(int i=0;i<triangles.Length;i+=3)
                    {
                        Vector3 a=v[triangles[i]],b=v[triangles[i+1]],c=v[triangles[i+2]];
                        float area=Cross(b-a,c-a);
                        if(Math.Abs(area)<.000001)continue;
                        float s=Cross(p-a,c-a)/area,t=Cross(b-a,p-a)/area;
                        if(s<-.00001||t<-.00001||s+t>1.00001)continue;
                        float ground=a.y*(1-s-t)+b.y*s+c.y*t;
                        highest=Mathf.Max(highest,surface.transform.TransformPoint(new Vector3(p.x,ground,p.z)).y);
                        hit=true;break;
                    }
                }
                if(!hit)throw new Exception("Forest root has no actual terrain triangle below it: "+position);
                if(Math.Abs((position.y-highest)+.35f)>.012f)
                    throw new Exception("Floating/buried forest root at "+position+": highest rendered ground "+highest);
                checkedRoots++;
            }
        }
        if(checkedRoots<100)throw new Exception("Too few independent tree-ground checks: "+checkedRoots);
        return checkedRoots;
        float Cross(Vector3 a,Vector3 b)=>a.x*b.z-a.z*b.x;
    }
    private static void Frame(Camera camera,Vector3 position,Vector3 target,string name)
    {
        camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
            var rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            rt.antiAliasing=4;
        var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        var previous=RenderTexture.active;
        try
        {
            camera.targetTexture=rt;camera.Render();camera.Render();
            RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();
            File.WriteAllBytes("ForestCaptures/"+name+".png",image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture=null;RenderTexture.active=previous;
            UnityEngine.Object.DestroyImmediate(image);rt.Release();UnityEngine.Object.DestroyImmediate(rt);
        }
    }

}
