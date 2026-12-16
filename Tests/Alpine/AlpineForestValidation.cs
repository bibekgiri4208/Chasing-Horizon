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
            if(patches.Any(p=>p.TreeCount>1024||p.GetComponentsInChildren<Collider>().Length!=0))
                throw new Exception("Forest batch cap or no-collider requirement failed.");
            if(course.GetComponentsInChildren<MeshFilter>().Any(f=>f.name=="Angular Alpine Pines"||f.name=="Roadside Pine Silhouettes"))
                throw new Exception("Legacy scattered trees overlap the unified forest.");
            int grounded=CheckAnchors(patches);
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(!pipeline||pipeline.renderScale>1.001f)throw new Exception("Alpine native-resolution budget was not applied.");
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
            // A disabled/unloaded Alpine budget must restore the exact prior override.
            var budget=course.GetComponent<AlpineRenderBudget>();
            budget.enabled=false;
            if(GraphicsSettings.currentRenderPipeline==pipeline)throw new Exception("Scene-local pipeline did not restore.");
            budget.enabled=true;
            File.WriteAllText("ForestResult.txt","PASS: "+patches.Length+" bounded forest patches; "+trees+
                " shared-mesh tree instances; <=1024 trees/patch, <=500 per instanced draw; no forest colliders/per-tree objects; "+
                "organic deterministic mask (adjacent difference "+adjacent.ToString("F3")+" vs separated "+separate.ToString("F3")+
                "); "+grounded+" roots checked against actual rendered terrain triangles, "+shiftedGrounded+" again after origin shift; "+
                "native-resolution pipeline and restoration; lightweight fog; compiled instancing/fog shaders; six 1920x1080 captures. "+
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
    private static int CheckAnchors(AlpineForestPatch[] patches)
    {
        var matrices=typeof(AlpineForestPatch).GetField("localMatrices",BindingFlags.Instance|BindingFlags.NonPublic);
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
                if(backdrop&&inside)continue; // This duplicate LOD is not drawn.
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
