using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Isolated Play Mode acceptance. Renderer triangles are checked independently
// of colliders: this catches the old invisible-to-physics valley-floor roof.
[InitializeOnLoad]
public static class AlpineTougeValidation
{
    private const string Running = "AlpineTouge.Running";
    private const string Review = "AlpineTouge.Review";
    private static readonly int[] Seeds = { 61423, 7, 1021 };
    private static readonly FieldInfo PathField = typeof(AlpineEndlessRoad).GetField("path", BindingFlags.Instance | BindingFlags.NonPublic);
    private static AlpineEndlessRoad course;
    private static int seedIndex, probes, bridgeProbes, frames, physicsEpisodes, animationPixels, shoreEdges;
    private static double nextStep, phaseUntil;
    private static float maxJoin, minHeight = float.MaxValue, maxHeight = float.MinValue;
    private static string phase;
    private static Gamepad pad;
    private static Camera camera;
    private static Color32[] waterFrame;
    private static Vector3 flowTarget;
    private static float waterStart, flowScore;
    private const string CaptureFolder = "RestoredCaptures";
    private static readonly List<string> Errors = new List<string>();
    private static readonly HashSet<Mesh> Consistent = new HashSet<Mesh>();
    private static readonly Dictionary<Mesh, Vector3[]> Vertices = new Dictionary<Mesh, Vector3[]>();
    private static readonly Dictionary<Mesh, int[]> Indices = new Dictionary<Mesh, int[]>();
    private static readonly List<string> Reports = new List<string>();
    private static double nextPhysics = 200;
    private static int lastFrame;
    private static double reviewEnd=6000;

    static AlpineTougeValidation() { Silence(); EditorApplication.update += Tick; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Silence()
    {
        // Isolated test process only. Never emit engine/audio-device output on
        // the user's shared laptop, even if an editor ignores -noaudio.
        AudioListener.volume = 0;
        AudioListener.pause = true;
    }

    public static void Investigate()
    {
        try
        {
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            var road = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            var path = new AlpineRoadPath(road.seed);
            path.EnsureAhead(9000);
            var floor = road.GetComponentsInChildren<MeshFilter>().First(f => f.name == "Distant Valley Meadow");
            var low = path.Samples.First(s => s.position.y < -12.2f && s.position.z > 0 && s.position.z < 2048);
            File.WriteAllText("TougeRootCause.txt", "REPRODUCED: render-only Distant Valley Meadow is a fixed Y=-12 sheet; road sample " +
                low.distance + " at " + low.position + " is below it. Floor collider present: " + (floor.GetComponent<Collider>() != null) +
                ". Collider-only road probes cannot detect this roof. Bridges are chosen after curved/banked road sampling; water vertex shader has no displacement and no river/lake flow data; mountain heights use repeated alternating cross-profile levels.");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { File.WriteAllText("TougeRootCause.txt", e.ToString()); EditorApplication.Exit(1); }
    }

    public static void Begin()
    {
        try
        {
            Silence();
            AlpineEndlessBuilder.Validate();
            if(!course)
            {
                var asphalt=AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Asphalt.mat");
                if(!asphalt.GetTexture("_AsphaltMap"))throw new Exception("Asphalt detail texture is not bound to its material.");
            }
            var initial = new AlpineRoadPath(61423);
            initial.EnsureAhead(10);
            var spawn = initial.Samples.First(s => s.distance >= 7);
            var rotation = Quaternion.LookRotation(spawn.forward);
            File.WriteAllText("TougeSpawn.txt", string.Join("|", new[] { spawn.position.x, spawn.position.y+.35f,spawn.position.z,
                rotation.x,rotation.y,rotation.z,rotation.w }.Select(v=>v.ToString("R",System.Globalization.CultureInfo.InvariantCulture))));
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }
        catch (Exception e) { Fail(e); }
    }

    public static void BeginReview()
    {
        try
        {
            File.WriteAllText("RestoredReviewResult.txt","RUNNING: latest road/lake/water review has not completed.");
            AlpineOriginalCurveValidation.Validate();
            SessionState.SetBool(Review, true);
            Begin();
        }
        catch(Exception e){File.WriteAllText("OriginalCurvesResult.txt","FAIL: "+e);Fail(e);}
    }

    private static AlpineRoadPath Path => (AlpineRoadPath)PathField.GetValue(course);
    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            if (!course)
            {
                course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                if (!course || !course.driver || PathField.GetValue(course) == null) { course = null; return; }
                Application.logMessageReceived += Log;
                Silence();
                foreach (var source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                { source.mute = true; source.Stop(); source.enabled = false; }
                foreach (var engine in UnityEngine.Object.FindObjectsByType<CarEngineAudio>(FindObjectsInactive.Include))
                    engine.enabled = false;
                foreach (var listener in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include))
                    listener.enabled = false;
                camera = Camera.main;
                camera.GetComponent<RacingChaseCamera>().enabled = false;
                camera.aspect=1.5f;
                pad = InputSystem.AddDevice<Gamepad>("Alpine isolated test driver");
                Directory.CreateDirectory(CaptureFolder);
                Seed();
                return;
            }
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            frames++;
            if (phase == "physics")
            {
                Drive();
                if (Time.time < phaseUntil) return;
                if (course.driver.GroundedFraction < .5f) throw new Exception("Actual wheel contact lost in a physics driving episode.");
                var nearest = Path.Samples.OrderBy(s => new Vector2(s.position.x-course.driver.Body.position.x,
                    s.position.z-course.driver.Body.position.z).sqrMagnitude).First();
                if (new Vector2(nearest.position.x-course.driver.Body.position.x,nearest.position.z-course.driver.Body.position.z).magnitude>2.2f)
                    throw new Exception("The physics test driver left the road.");
                if (seedIndex==0 && physicsEpisodes==0)
                {
                    Vector3 p=course.driver.Body.position;
                    View(p-course.driver.transform.forward*5+Vector3.up*1.8f,p+course.driver.transform.forward*15,"PhysicsDriving");
                }
                physicsEpisodes++;
                InputSystem.QueueStateEvent(pad, new GamepadState());
                course.driver.enabled = false;
                course.driver.Body.isKinematic = true;
                phase = "stream";
                nextStep = EditorApplication.timeSinceStartup + .03;
                return;
            }
            if (phase == "water")
            {
                if (Time.time < phaseUntil) return;
                var second = Frame("AnimatedWaterB");
                for (int i = 0; i < second.Length; i++)
                {
                    var a = waterFrame[i]; var b = second[i];
                    if (a.g > a.r * 1.15f && a.b > a.r * .9f &&
                        Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b) > 15) animationPixels++;
                }
                if (animationPixels < 800) throw new Exception("Water did not visibly animate between Play Mode frames: " + animationPixels);
                CheckFlow(second,Time.time-waterStart);
                phase = "stream";
                return;
            }
            if (EditorApplication.timeSinceStartup < nextStep || !course.StreamingReady) return;
            nextStep = EditorApplication.timeSinceStartup + .015;
            bool review = SessionState.GetBool(Review, false);
            if (course.DistanceTravelled > (review ? reviewEnd : 10000))
            {
                if (course.OriginShifts < 1) throw new Exception("Extended driving did not exercise a rebase.");
                Reports.Add("Seed " + course.seed + ": >" + (review ? "6" : "10") + "km; " + course.OriginShifts + " origin shifts; " +
                    course.LiveRoadChunks + " road chunks; " + course.LiveSceneryTiles + " terrain tiles; " + course.LiveSamples + " samples.");
                seedIndex++;
                if (!review && seedIndex < Seeds.Length) { Seed(); return; }
                if (Errors.Count > 0) throw new Exception(string.Join("\n", Errors));
                if(!Captured.Contains("LakeFromRoad"))throw new Exception("No visible lake verified from a forward-facing road-height camera.");
                foreach (string shader in new[] { "Chasing Horizon/Alpine Surface","Chasing Horizon/Alpine Toon Water","Hidden/Chasing Horizon/Alpine Atmosphere" })
                    if (ShaderUtil.GetShaderMessages(Shader.Find(shader)).Any(m=>m.severity.ToString()=="Error"))
                        throw new Exception("Shader compilation failed: "+shader);
                AlpineRenderedSurfaceValidation.Write();
                AlpineTerrainSeamValidation.Write();
                File.WriteAllText(review ? "RestoredReviewResult.txt" : "RestoredPlayModeResult.txt",
                    (review ? "PASS: original-curve review seed 61423, >6km in Play Mode; " : "PASS: 3 seeds, >30km in Play Mode; ") + probes +
                    " road/visual/collider probes; " + bridgeProbes + " curve-preserving bridge probes; " + physicsEpisodes +
                    " actual dynamic-physics driving episodes; " + shoreEdges + " closed shoreline edges; " + animationPixels + " visibly animated water pixels; road elevations " +
                    minHeight.ToString("F1") + ".." + maxHeight.ToString("F1") + "m; max join delta over 5cm " +
                    maxJoin.ToString("F4") + "m; measured downstream foam correlation "+flowScore.ToString("F3")+".\n" + string.Join("\n", Reports));
                SessionState.SetBool(Running, false);
                SessionState.SetBool(Review, false);
                InputSystem.RemoveDevice(pad);
                EditorApplication.Exit(0);
                return;
            }
            int nextSample=Path.Samples.FindIndex(s=>s.distance>=course.DistanceTravelled+32);
            var sample = Path.SmoothSample(Math.Min(nextSample,Path.Samples.Count-2),0);
            Position(sample);
            Probe(sample);
            if (seedIndex == 0) CaptureScenery(sample);
            if (phase == "water") return;
            if (sample.distance >= nextPhysics)
            {
                nextPhysics += 1800;
                course.driver.Body.isKinematic = false;
                course.driver.enabled = true;
                course.driver.SetRecoveryPose(sample.position, Quaternion.LookRotation(sample.forward));
                course.driver.ResetCar();
                course.driver.Body.linearVelocity = sample.forward * 7;
                phase = "physics";
                phaseUntil = Time.time + 1.1f;
            }
        }
        catch (Exception e) { Fail(e); }
    }

    private static void Seed()
    {
        course.driver.enabled = false;
        course.driver.Body.isKinematic = true;
        course.seed = Seeds[seedIndex];
        course.Rebuild();
        if(seedIndex==0)
        {
            var lake=Enumerable.Range(0,6).Select(i=>AlpineLandscape.Plan(course.seed,i)).First(r=>r.lake);
            var beyond=Path.Samples.FirstOrDefault(s=>s.position.z>lake.lakeZ+100);
            reviewEnd=Math.Max(6000,beyond.distance+100);
        }
        Position(Path.Samples[6]);
        Vertices.Clear(); Indices.Clear(); Consistent.Clear();
        nextPhysics = 200;
        phase = "stream";
        nextStep = EditorApplication.timeSinceStartup + .1;
    }

    private static void Position(AlpineRoadPath.Sample sample)
    {
        var body = course.driver.Body;
        body.position = sample.position + Vector3.up * .35f;
        body.rotation = Quaternion.LookRotation(sample.forward);
        course.driver.transform.SetPositionAndRotation(body.position, body.rotation);
        Physics.SyncTransforms();
    }

    private static void Drive()
    {
        var body = course.driver.Body;
        var target = Path.Samples.First(s => s.distance >= course.DistanceTravelled + 9);
        Vector3 local = course.driver.transform.InverseTransformPoint(target.position);
        float steering = Mathf.Clamp(Mathf.Atan2(5.2f * local.x, Mathf.Max(9, local.x*local.x+local.z*local.z)) * Mathf.Rad2Deg / 34, -1, 1);
        float throttle = course.driver.SpeedKmh < 28 ? .35f : 0;
        InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(steering,0), rightTrigger = throttle });
    }

    private static void Probe(AlpineRoadPath.Sample sample)
    {
        AlpineRenderedSurfaceValidation.Check(course,Path);
        AlpineTerrainSeamValidation.Check(course);
        minHeight = Mathf.Min(minHeight, sample.position.y); maxHeight = Mathf.Max(maxHeight, sample.position.y);
        var meshFilters = course.GetComponentsInChildren<MeshFilter>();
        foreach(var filter in meshFilters.Where(f=>f.name=="Turquoise Alpine Water"))
        {
            if(Consistent.Contains(filter.sharedMesh))continue;
            if(filter.transform.parent.name=="Turquoise Alpine Water")
            {
                // Upload boundaries are not shorelines. Check the original
                // contiguous tile surface across all its unmodified batches.
                var parts=filter.transform.parent.GetComponentsInChildren<MeshFilter>();
                var combined=new Mesh {indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                try
                {
                    combined.CombineMeshes(parts.Select(p=>new CombineInstance {mesh=p.sharedMesh}).ToArray(),true,false);
                    CheckShore(combined);
                    foreach(var part in parts)Consistent.Add(part.sharedMesh);
                }
                finally {UnityEngine.Object.DestroyImmediate(combined);}
            }
            else {Consistent.Add(filter.sharedMesh);CheckShore(filter.sharedMesh);}
        }
        foreach (var filter in meshFilters.Where(f=>f.name=="Wooden Bridge Deck"))
        {
            Mesh mesh=filter.sharedMesh;
            if(!Consistent.Add(mesh)) continue;
            var v=mesh.vertices;
            if(mesh.normals.Any(n=>n.y<.90f))
                throw new Exception("Actual crossing deck has an unstable/downward face.");
            // Every deck quad must retain a flat cross-section at its two
            // endpoints while following the restored curved route.
            for(int i=0;i+5<v.Length;i+=6)
                if(Math.Abs(v[i].y-v[i+5].y)>.001f || Math.Abs(v[i+1].y-v[i+2].y)>.001f)
                    throw new Exception("Actual crossing deck is twisted across its width.");
            float highest=v.Max(p=>filter.transform.TransformPoint(p).y);
            var structure=filter.transform.parent.Find("Timber Bridge Underside Supports");
            if(structure && structure.GetComponentsInChildren<MeshFilter>()
                .Any(part=>part.sharedMesh.vertices.Any(p=>part.transform.TransformPoint(p).y>highest+.02f)))
                throw new Exception("Bridge contains above-deck rails/posts.");
        }
        foreach (float across in new[] { -2.30f, -1.2f, 0, 1.2f, 2.30f })
        {
            Vector3 p = sample.position + sample.Right * across;
            var hit = Hit(p);
            if (hit.collider.name != "Alpine Asphalt" && hit.collider.name != "Wooden Bridge Deck")
                throw new Exception("Terrain collider covers road at seed " + course.seed + " distance " + sample.distance + ": " + hit.collider.name);
            if (Math.Abs(hit.point.y - p.y - .13f) > .015f)
                throw new Exception("Road has a vertical bump: "+(hit.point.y-p.y-.13f)+"m at d="+sample.distance+
                    ", across="+across+", expected="+p+", actual="+hit.point);
            foreach (var filter in meshFilters)
            {
                if (filter.name != "Faceted Meadow" && !filter.name.Contains("Mountain Range") &&
                    !filter.name.Contains("Valley Meadow") && !filter.name.Contains("Distant River Banks") &&
                    filter.name != "Distant Ground Continuation") continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                Bounds bounds = renderer.bounds;
                if (p.x < bounds.min.x || p.x > bounds.max.x || p.z < bounds.min.z || p.z > bounds.max.z) continue;
                if (filter.name == "Faceted Meadow" && Consistent.Add(filter.sharedMesh) &&
                    (!filter.TryGetComponent<MeshCollider>(out var collider) || collider.sharedMesh != filter.sharedMesh))
                    throw new Exception("Visual and collider terrain differ.");
                if (VisualRoof(filter, p, p.y + .145f))
                    throw new Exception("RENDER-ONLY terrain covers road: " + filter.name + ", seed " + course.seed + ", d=" + sample.distance + ", p=" + p);
            }
        }
        bool bridge = Physics.RaycastAll(sample.position + Vector3.up*5,Vector3.down,10)
            .Any(h=>h.collider.name=="Wooden Bridge Deck");
        foreach (float join in bridge ? new[] { 2.4f,2.95f } : new[] { 2.4f,2.95f,4.2f })
            foreach (int side in new[] { -1,1 })
            {
                if (bridge && join > 2.9f) continue; // Intentional deck edge/drop.
                float delta = Math.Abs(Hit(sample.position+sample.Right*(join-.025f)*side).point.y -
                    Hit(sample.position+sample.Right*(join+.025f)*side).point.y);
                maxJoin=Mathf.Max(maxJoin,delta);
                if(delta>.04) throw new Exception("Discontinuous shoulder/verge join: "+delta+" at "+sample.distance);
            }
        if (sample.bridge)
        {
            if (Math.Abs(sample.crossfall)>.0001)
                throw new Exception("Crossing twists across the original curve.");
            bridgeProbes++;
        }
        if (course.LiveRoadChunks>120 || course.LiveSceneryTiles>121 || course.LiveSamples>20000)
            throw new Exception("Unbounded streamed geometry.");
        probes++;
    }

    private static bool VisualRoof(MeshFilter filter, Vector3 world, float roadY)
    {
        var properties = new MaterialPropertyBlock();
        filter.GetComponent<MeshRenderer>().GetPropertyBlock(properties);
        Vector4 window = Shader.GetGlobalVector("_AlpineWaterBounds");
        bool inside = world.x >= window.x && world.x <= window.z && world.z >= window.y && world.z <= window.w;
        if ((properties.GetFloat("_Backdrop") > .5f && inside) ||
            (properties.GetFloat("_DetailedGround") > .5f && !inside)) return false;
        Mesh mesh=filter.sharedMesh;
        if(!Vertices.TryGetValue(mesh,out var v)) { Vertices[mesh]=v=mesh.vertices; Indices[mesh]=mesh.triangles; }
        int[] indices=Indices[mesh];
        Vector3 p=filter.transform.InverseTransformPoint(world);
        for(int i=0;i<indices.Length;i+=3)
        {
            Vector3 a=v[indices[i]],b=v[indices[i+1]],c=v[indices[i+2]];
            float area=Cross(b-a,c-a);
            if(Math.Abs(area)<1e-7f) continue;
            float u=Cross(p-a,c-a)/area,w=Cross(b-a,p-a)/area;
            if(u<-.00001f || w<-.00001f || u+w>1.00001f) continue;
            if(filter.transform.TransformPoint(new Vector3(p.x,a.y*(1-u-w)+b.y*u+c.y*w,p.z)).y>roadY) return true;
        }
        return false;
    }
    private static float Cross(Vector3 a,Vector3 b)=>a.x*b.z-a.z*b.x;
    private static void CheckShore(Mesh mesh)
    {
        var v=mesh.vertices; var color=mesh.colors; var indices=mesh.triangles;
        var edges=new Dictionary<(Vector2Int,Vector2Int),(int count,int a,int b)>();
        for(int i=0;i<indices.Length;i+=3)
            for(int e=0;e<3;e++)
            {
                int a=indices[i+e],b=indices[i+(e+1)%3];
                var pa=new Vector2Int(Mathf.RoundToInt(v[a].x*1000),Mathf.RoundToInt(v[a].z*1000));
                var pb=new Vector2Int(Mathf.RoundToInt(v[b].x*1000),Mathf.RoundToInt(v[b].z*1000));
                if(pa.x>pb.x || (pa.x==pb.x && pa.y>pb.y)) {var temp=pa;pa=pb;pb=temp;}
                var key=(pa,pb);
                edges.TryGetValue(key,out var old);
                edges[key]=(old.count+1,a,b);
            }
        foreach(var edge in edges.Values.Where(e=>e.count==1))
        {
            Vector3 a=v[edge.a],b=v[edge.b];
            if((a-b).sqrMagnitude<.0001f) continue;
            if((Math.Abs(a.x)<.002&&Math.Abs(b.x)<.002)||(Math.Abs(a.z)<.002&&Math.Abs(b.z)<.002)||
                (Math.Abs(a.x-128)<.002&&Math.Abs(b.x-128)<.002)||(Math.Abs(a.z-128)<.002&&Math.Abs(b.z-128)<.002)) continue;
            if(color[edge.a].r*8>.04 || color[edge.b].r*8>.04)
            {
                // Clipping/sliver cleanup can leave collinear T-junctions:
                // one long edge against two shorter edges. Those are internal
                // water edges, not shorelines. Check actual coverage on BOTH sides.
                Vector3 mid=(a+b)*.5f,delta=b-a;
                Vector3 normal=new Vector3(-delta.z,0,delta.x).normalized*.001f;
                if(Covered(mid+normal)&&Covered(mid-normal)) continue;
                throw new Exception("A water shoreline ends above terrain instead of in its basin: "+a+" / "+b+
                    ", depths "+color[edge.a].r*8+" / "+color[edge.b].r*8);
            }
            shoreEdges++;
        }

        bool Covered(Vector3 p)
        {
            for(int i=0;i<indices.Length;i+=3)
            {
                Vector3 a=v[indices[i]],b=v[indices[i+1]],c=v[indices[i+2]];
                float area=Cross(b-a,c-a);
                if(Math.Abs(area)<1e-7f) continue;
                float u=Cross(p-a,c-a)/area,w=Cross(b-a,p-a)/area;
                if(u>=0&&w>=0&&u+w<=1) return true;
            }
            return false;
        }
    }
    private static RaycastHit Hit(Vector3 p)
    {
        var hit=Physics.RaycastAll(p+Vector3.up*5,Vector3.down,20).Where(h=>!h.collider.attachedRigidbody).OrderBy(h=>h.distance).FirstOrDefault();
        if(!hit.collider)
        {
            var nearby=Path.Samples.OrderBy(s=>new Vector2(s.position.x-p.x,s.position.z-p.z).sqrMagnitude).Take(5);
            var report=new System.Text.StringBuilder("Progress "+course.DistanceTravelled+", origin "+course.AtmosphereOrigin(100000)+
                ", point "+p.ToString("F6")+"\n"+
                string.Join("\n",nearby.Select(s=>"d="+s.distance+" p="+s.position.ToString("F6")+" right="+s.Right)));
            foreach(var filter in course.GetComponentsInChildren<MeshFilter>())
            {
                if(filter.name!="Alpine Asphalt"&&filter.name!="Wooden Bridge Deck")continue;
                Bounds bounds=filter.GetComponent<MeshRenderer>().bounds;
                if(p.x<bounds.min.x||p.x>bounds.max.x||p.z<bounds.min.z||p.z>bounds.max.z)continue;
                var mc=filter.GetComponent<MeshCollider>();
                report.AppendLine("\n"+filter.transform.parent.name+" / "+filter.name+" bounds "+bounds+
                    " collider enabled "+mc.enabled+" active "+mc.gameObject.activeInHierarchy);
                var vertices=filter.sharedMesh.vertices;var indices=filter.sharedMesh.triangles;
                Vector3 q=filter.transform.InverseTransformPoint(p);
                for(int i=0;i<indices.Length;i+=3)
                {
                    Vector3 a=vertices[indices[i]],b=vertices[indices[i+1]],c=vertices[indices[i+2]];
                    float area=Cross(b-a,c-a);
                    if(Math.Abs(area)<1e-8f)continue;
                    float u=Cross(q-a,c-a)/area,w=Cross(b-a,q-a)/area;
                    if(u<-.001f||w<-.001f||u+w>1.001f)continue;
                    report.AppendLine("Covering triangle "+filter.transform.TransformPoint(a).ToString("F6")+" / "+
                        filter.transform.TransformPoint(b).ToString("F6")+" / "+filter.transform.TransformPoint(c).ToString("F6")+
                        " normal "+Vector3.Cross(b-a,c-a).normalized+" weights "+u+", "+w);
                }
            }
            File.WriteAllText("RoadProbeFailure.txt",report.ToString());
            throw new Exception("Missing driving surface at "+p);
        }
        return hit;
    }

    private static readonly HashSet<string> Captured = new HashSet<string>();
    private static void CaptureScenery(AlpineRoadPath.Sample s)
    {
        Vector3 p=s.position;
        if(s.distance>180 && Captured.Add("RoadEdgeClose"))
        {
            View(p+s.forward*3-s.Right*1.1f+Vector3.up*1.1f,p+s.forward*15+Vector3.up*.4f,"RoadEdgeLeft");
            View(p+s.forward*3+s.Right*1.1f+Vector3.up*1.1f,p+s.forward*15+Vector3.up*.4f,"RoadEdgeRight");
        }
        if(s.bridge && Captured.Add("Bridge"))
        {
            View(p+new Vector3(18,12,-22),p+Vector3.forward*20,"Bridge");
            View(p-s.forward*4+Vector3.up*2.2f,p+s.forward*7,"BridgePlanks");
        }
        if(s.distance>160 && Captured.Add("OriginalCurvesOverhead"))
        {
            Vector3 eye=camera.transform.position;
            Quaternion rotation=camera.transform.rotation;
            camera.orthographic=true;
            camera.orthographicSize=155;
            View(new Vector3(0,420,140),new Vector3(0,0,140),"OriginalCurvesOverhead");
            camera.orthographic=false;
            camera.transform.SetPositionAndRotation(eye,rotation);
        }
        if(s.distance>750 && Captured.Add("Pass"))
            View(p-s.forward*7+Vector3.up*3,p+s.forward*25,"Pass");
        var water=AlpineLandscape.SampleWater(p.x+course.AtmosphereOrigin(100000).x,p.z+course.AtmosphereOrigin(100000).z,course.seed);
        var region=AlpineLandscape.Plan(course.seed,s.region);
        var offset=course.AtmosphereOrigin(100000);
        var setting=AlpineLandscape.SettingAt(p.z+offset.z,course.seed);
        if(setting.forest>.82f && !s.bridge && Captured.Add("Forest"))
            View(p-s.forward*5+Vector3.up*2,p+s.forward*22,"Forest");
        if(setting.enclosure>.5f && setting.forest<.75f && !s.bridge && Captured.Add("Hillside"))
            View(p-s.forward*6+Vector3.up*2.3f,p+s.forward*24,"Hillside");
        if(s.forward.z<-.8f && Captured.Add("Switchback"))
            View(p-s.forward*5+Vector3.up*2,p+s.forward*18,"Switchback");
        if(s.bridge && Captured.Add("RiverView"))
            View(p-s.forward*8+Vector3.up*2.2f,p+s.forward*20,"RiverView");
        if(region.lake && Math.Abs(p.z+offset.z-region.lakeZ)<18 && Captured.Add("LakeDriving"))
            View(p-s.forward*6+Vector3.up*2.2f,p+s.forward*20,"LakeDriving");
        if(region.lake && System.Math.Abs(p.z+offset.z-region.lakeZ)<30 && Captured.Add("Lake"))
            View(p+new Vector3(0,22,-20),new Vector3(region.lakeX-offset.x,region.lakeLevel,(float)region.lakeZ-offset.z),"Lake");
        if(region.lake && s.distance>80 && Math.Abs(p.z+offset.z-region.lakeAnchorZ)<80 && !Captured.Contains("LakeFromRoad"))
            CheckLakeFromRoad(region,offset);
        if(s.position.y< -15 && Captured.Add("LowValley"))
            View(p-s.forward*6+Vector3.up*2,p+s.forward*22,"LowValley");
        if(s.distance>900 && Captured.Add("Ranges"))
            View(p+Vector3.up*40,p+new Vector3(-1100,180,220),"Ranges");
        if(s.bridge && Captured.Add("Animation"))
        {
            var origin=course.AtmosphereOrigin(100000);
            var plan=AlpineLandscape.Plan(course.seed,s.region);
            Vector3 target=new Vector3(plan.bridgeX+10-origin.x,AlpineRoadPath.RoadHeight(plan.riverZ)-4.5f,(float)plan.RiverCenter(plan.bridgeX+10)-origin.z);
            camera.transform.SetPositionAndRotation(target+new Vector3(5,12,-4),Quaternion.LookRotation(new Vector3(-5,-12,4)));
            waterFrame=Frame("AnimatedWaterA");
            flowTarget=target;
            waterStart=Time.time;
            phase="water"; phaseUntil=Time.time+1.4;
        }
    }
    private static void CheckLakeFromRoad(AlpineLandscape.Region lake,Vector3 origin)
    {
        Vector3 centre=new Vector3(lake.lakeX-origin.x,lake.lakeLevel,(float)lake.lakeZ-origin.z);
        var candidates=Path.Samples.Where(s=>Math.Abs(s.position.z+origin.z-lake.lakeZ)<lake.lakeRadiusZ+90)
            .Where((s,i)=>i%5==0)
            .Where(s=>s.distance<=course.DistanceTravelled+160 && s.distance>=course.DistanceTravelled-40)
            .Where(s=>new Vector2(s.position.x-centre.x,s.position.z-centre.z).magnitude<160)
            .OrderByDescending(s=>Vector2.Dot(new Vector2(s.forward.x,s.forward.z).normalized,
                new Vector2(centre.x-s.position.x,centre.z-s.position.z).normalized)-
                new Vector2(s.position.x-centre.x,s.position.z-centre.z).magnitude*.002f).Take(8).ToArray();
        int best=0,bestIndex=-1;
        for(int c=0;c<candidates.Length;c++)
        {
            var s=candidates[c];
            camera.transform.SetPositionAndRotation(s.position-s.forward*4+Vector3.up*2.2f,
                Quaternion.LookRotation(s.forward*30-Vector3.up*1.5f));
            var pixels=Frame("LakeRoadCandidate"+c);
            int visible=0;
            for(int y=40;y<510;y++)
                for(int x=40;x<1160;x++)
                {
                    var color=pixels[y*1200+x];
                    if(color.g>color.r*1.18f&&color.b>color.r*1.18f&&color.g>color.b*.90f)visible++;
                }
            if(visible>best){best=visible;bestIndex=c;}
        }
        if(best<2500)throw new Exception("Lake is not clearly visible from the road: "+best+" water-colour pixels in forward road-height views.");
        File.Copy(CaptureFolder+"/LakeRoadCandidate"+bestIndex+".png",CaptureFolder+"/LakeFromRoad.png",true);
        File.WriteAllText("LakeVisibilityResult.txt","PASS: "+best+" visible lake-colour pixels from a forward-facing road-height camera. "+
            "Road distance at selected view "+candidates[bestIndex].distance+"m. "+
            "Lake shoreline fitted beside actual original bends; nearest road anchor ("+lake.lakeAnchorX+", "+lake.lakeAnchorZ+
            "), lake level "+lake.lakeLevel+". No overhead/sideways showcase camera used for this check.");
        Captured.Add("LakeFromRoad");
    }
    private static void View(Vector3 eye,Vector3 target,string name)
    {
        camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
        Frame(name);
    }
    private static void CheckFlow(Color32[] second,float seconds)
    {
        const int width=1200,height=800;
        var origin=course.AtmosphereOrigin(100000);
        var water=AlpineLandscape.SampleWater(flowTarget.x+origin.x,flowTarget.z+origin.z,course.seed);
        float metres=course.waterMaterial.GetFloat("_FlowSpeed")*course.waterMaterial.GetFloat("_RippleSpeed")*seconds;
        Vector3 a=camera.WorldToViewportPoint(flowTarget);
        Vector3 b=camera.WorldToViewportPoint(flowTarget+new Vector3(water.flow.x,0,water.flow.y)*metres);
        var shift=new Vector2((b.x-a.x)*width,(b.y-a.y)*height);
        if(shift.magnitude<8)throw new Exception("Configured river motion is too small to demonstrate visible current.");
        var firstMask=Mask(waterFrame);
        var secondMask=Mask(second);
        var tracks=new List<(Vector2 pixel,Vector3 world)>();
        var plane=new Plane(new Vector3(-AlpineLandscape.RiverGrade,1,0).normalized,new Vector3(flowTarget.x,water.level,flowTarget.z));
        var plan=AlpineLandscape.Plan(course.seed,(int)Math.Floor((flowTarget.z+origin.z)/AlpineLandscape.WatershedLength));
        for(int y=170;y<630;y+=3)
            for(int x=230;x<970;x+=3)
            {
                if(!firstMask[y*width+x])continue;
                Ray ray=camera.ViewportPointToRay(new Vector3(x/(float)width,y/(float)height));
                if(plane.Raycast(ray,out float distance))tracks.Add((new Vector2(x,y),ray.GetPoint(distance)));
            }
        float still=Score(0,0),forward=0,backward=0,bestScale=0;
        Vector2 best=Vector2.zero;
        for(float scale=.55f;scale<=1.46f;scale+=.10f)
            for(int offset=-8;offset<=8;offset+=4)
            {
                float score=Score(scale,offset);
                if(score>forward){forward=score;best=shift*scale;bestScale=scale;}
                backward=Mathf.Max(backward,Score(-scale,-offset));
            }
        string report="Expected downstream shift "+shift+" pixels over "+seconds.ToString("F2")+"s; matched shift "+best+
            "; foam correlation downstream "+forward.ToString("F3")+", static "+still.ToString("F3")+
            ", upstream "+backward.ToString("F3")+"; perspective-correct "+tracks.Count+" surface tracks, speed scale "+bestScale.ToString("F2")+".";
        File.WriteAllText("MeasuredRiverFlow.txt",report);
        if(forward<.08f || forward<=still*1.08f || forward<=backward*1.08f)
            throw new Exception("Visible foam did not demonstrably move downstream. "+report);
        flowScore=forward;

        bool[] Mask(Color32[] image)
        {
            var mask=new bool[image.Length];
            for(int y=22;y<height-22;y++)
                for(int x=22;x<width-22;x++)
                {
                    int i=y*width+x;
                    var c=image[i];
                    if(c.r<145 || c.r<c.g*.74f || c.r<c.b*.74f ||
                        c.g<c.r*.93f || c.b<c.r*.93f)continue;
                    // Exclude grey rocks and stationary bank foam: a surface
                    // patch must have blue water around at least three sides.
                    int blue=(Blue(image[i-20])?1:0)+(Blue(image[i+20])?1:0)+
                        (Blue(image[i-width*20])?1:0)+(Blue(image[i+width*20])?1:0);
                    mask[i]=blue>=3;
                }
            return mask;
        }
        bool Blue(Color32 c)=>c.g>c.r*1.22f&&c.b>c.r*1.24f;
        float Score(float scale,int sidePixels)
        {
            int total=0,matches=0;
            Vector2 side=new Vector2(-shift.y,shift.x).normalized*sidePixels;
            foreach(var track in tracks)
                {
                    Vector3 moved=track.world;
                    double oldX=moved.x+origin.x,newX=oldX-metres*scale;
                    moved.x-=metres*scale;
                    moved.z+=(float)(plan.RiverCenter(newX)-plan.RiverCenter(oldX));
                    moved.y-=metres*scale*AlpineLandscape.RiverGrade;
                    Vector3 pixel=camera.WorldToViewportPoint(moved);
                    int xx=Mathf.RoundToInt(pixel.x*width+side.x),yy=Mathf.RoundToInt(pixel.y*height+side.y);
                    if(xx<22||xx>=width-22||yy<22||yy>=height-22)continue;
                    total++;
                    if(secondMask[yy*width+xx])matches++;
                }
            return total<12?0:(float)matches/total;
        }
    }
    private static Color32[] Frame(string name)
    {
        var target=new RenderTexture(1200,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var image=new Texture2D(1200,800,TextureFormat.RGB24,false);
        var previous=RenderTexture.active;
        try
        {
            camera.targetTexture=target; camera.Render();camera.Render();
            RenderTexture.active=target; image.ReadPixels(new Rect(0,0,1200,800),0,0);image.Apply();
            File.WriteAllBytes(CaptureFolder+"/"+name+".png",image.EncodeToPNG());
            return image.GetPixels32();
        }
        finally {camera.targetTexture=null;RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);target.Release();UnityEngine.Object.DestroyImmediate(target);}
    }
    private static void Log(string message,string stack,LogType type)
    {
        if((type==LogType.Error||type==LogType.Exception) && !stack.Contains("UnityEditor.Search") && !message.Contains("Access token")) Errors.Add(message+"\n"+stack);
    }
    private static void Fail(Exception e)
    {
        SessionState.SetBool(Running,false);
        SessionState.SetBool(Review,false);
        File.WriteAllText("RestoredPlayModeResult.txt","FAIL: "+e);
        Debug.LogException(e);
        EditorApplication.Exit(1);
    }
}
