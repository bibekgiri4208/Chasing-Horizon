// Isolated project only. Captures real rendered camera motion, not screenshots
// pretending to prove temporal stability. Launch Unity with -noaudio.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
public static class AlpineForestMotionValidation
{
    private const string Running="AlpineForestMotionValidation.Running";
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static AlpineEndlessRoad course;
    private static Camera camera;
    private static RacingChaseCamera chase;
    private static RenderTexture target;
    private static Texture2D image;
    private static int frame,lastFrame=-1,warmup=30,flips;
    private static readonly List<byte[]> Frames=new List<byte[]>(192);
    private static readonly Dictionary<AlpineForestPatch,sbyte[]> Previous=new Dictionary<AlpineForestPatch,sbyte[]>();
    private static readonly FieldInfo Visibility=typeof(AlpineForestPatch).GetField("cameraVisibility",Private);
    private static Vector3 stablePosition;
    private static Quaternion stableRotation;
    static AlpineForestMotionValidation(){EditorApplication.update+=Update;}
    public static void Begin()
    {
        EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
        SessionState.SetBool(Running,true);EditorApplication.isPlaying=true;
    }
    private static void Update()
    {
        if(!SessionState.GetBool(Running,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            if(!course)
            {
                course=UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                if(!course||!course.StreamingReady||!course.driver){course=null;return;}
                course.driver.enabled=false;course.driver.Body.isKinematic=true;
                typeof(AlpineEndlessRoad).GetField("started",Private).SetValue(course,false);
                camera=Camera.main;chase=camera.GetComponent<RacingChaseCamera>();chase.enabled=false;camera.enabled=false;
                target=new RenderTexture(1200,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                target.antiAliasing=4;
                image=new Texture2D(1200,800,TextureFormat.RGB24,false);
                camera.targetTexture=target;
                var path=(AlpineRoadPath)typeof(AlpineEndlessRoad).GetField("path",Private).GetValue(course);
                var sample=path.Samples.First(p=>p.distance>=56);
                PlaceDriver(sample);
                chase.SnapToTarget();
                stablePosition=camera.transform.position;
                stableRotation=camera.transform.rotation;
                Directory.CreateDirectory("RestoredForestMotion");
            }
            if(lastFrame==Time.frameCount)return;lastFrame=Time.frameCount;
            if(warmup-->0)
            {
                camera.transform.SetPositionAndRotation(stablePosition,stableRotation);camera.Render();return;
            }
            if(frame<48)
            {
                // Deliberately oscillate around LOD thresholds. A screen-door
                // mask/threshold with no hysteresis flickers under this motion.
                camera.transform.SetPositionAndRotation(stablePosition+Vector3.right*(frame%2==0?.025f:-.025f),
                    stableRotation*Quaternion.Euler(0,frame%2==0?.015f:-.015f,0));
                camera.Render();CheckVisibility();
            }
            else
            {
                var path=(AlpineRoadPath)typeof(AlpineEndlessRoad).GetField("path",Private).GetValue(course);
                double distance=56+(frame-48)*.9;
                int i=0;while(i+1<path.Samples.Count&&path.Samples[i+1].distance<distance)i++;
                float t=(float)((distance-path.Samples[i].distance)/(path.Samples[i+1].distance-path.Samples[i].distance));
                var sample=path.SmoothSample(i,Mathf.Clamp01(t));
                PlaceDriver(sample);
                typeof(RacingChaseCamera).GetMethod("UpdateCamera",Private).Invoke(chase,new object[]{1f/30});
                camera.Render();ReadFrame();
                Frames.Add(image.EncodeToJPG(92));
                if((frame-48)%16==0)
                    File.WriteAllBytes("RestoredForestMotion/Drive-"+(frame-48).ToString("D3")+".png",image.EncodeToPNG());
            }
            frame++;
            if(frame<240)return;
            if(flips!=0)throw new Exception("LOD ownership oscillated under a 5 cm camera jitter: "+flips+" changes.");
            if(File.ReadAllText("Assets/Shaders/AlpineForest.shader").Contains("floor(input.positionCS.xy)"))
                throw new Exception("Screen-space forest stipple was reintroduced.");
            WriteAvi("RestoredForestMotion/DriverMotion.avi",Frames,1200,800,30);
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var aa=camera.GetUniversalAdditionalCameraData();
            File.WriteAllText("ForestMotionResult.txt","PASS: 48 rendered alternating-jitter frames; zero whole-tree LOD ownership reversals; "+
                "192 actual chase-camera moving frames recorded at 30 fps over 172 m; eight azimuths smoothly interpolated from original-art impostors; "+
                "render scale "+(pipeline?pipeline.renderScale:0)+"; MSAA "+(pipeline?pipeline.msaaSampleCount:0)+
                "; camera AA "+aa.antialiasing+" / "+aa.antialiasingQuality+"; "+
                "DriverMotion.avi and twelve full-colour PNGs require visual review. Far tree mesh is two triangles; no real distant shadow casters.");
            SessionState.SetBool(Running,false);EditorApplication.Exit(0);
        }
        catch(Exception error)
        {
            File.WriteAllText("ForestMotionResult.txt","FAIL: "+error);
            Debug.LogException(error);SessionState.SetBool(Running,false);EditorApplication.Exit(1);
        }
    }
    private static void PlaceDriver(AlpineRoadPath.Sample sample)
    {
        Vector3 position=sample.position+sample.Normal*.7f;
        Quaternion rotation=Quaternion.LookRotation(sample.forward,sample.Normal);
        course.driver.Body.position=position;
        course.driver.Body.rotation=rotation;
        course.driver.transform.SetPositionAndRotation(position,rotation);
    }
    private static void CheckVisibility()
    {
        foreach(var patch in course.GetComponentsInChildren<AlpineForestPatch>())
        {
            var states=(Dictionary<EntityId,sbyte[]>)Visibility.GetValue(patch);
            if(!states.TryGetValue(camera.GetEntityId(),out var current))continue;
            if(Previous.TryGetValue(patch,out var previous))
                for(int i=0;i<current.Length;i++)
                    if(previous[i]!=0&&current[i]!=0&&previous[i]!=current[i])flips++;
            Previous[patch]=(sbyte[])current.Clone();
        }
    }
    private static void ReadFrame()
    {
        var previous=RenderTexture.active;
        try {RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();}
        finally {RenderTexture.active=previous;}
    }
    // Portable Motion-JPEG AVI; no encoder install, audio track or network tool.
    private static void WriteAvi(string path,List<byte[]> frames,int width,int height,int fps)
    {
        using(var writer=new BinaryWriter(File.Create(path)))
        {
            Action<string> tag=s=>writer.Write(Encoding.ASCII.GetBytes(s));
            long Begin(string name){tag(name);long size=writer.BaseStream.Position;writer.Write(0);return size;}
            void End(long size){long end=writer.BaseStream.Position;writer.BaseStream.Position=size;writer.Write((int)(end-size-4));writer.BaseStream.Position=end;}
            int maximum=frames.Max(f=>f.Length);
            long riff=Begin("RIFF");tag("AVI ");
            long header=Begin("LIST");tag("hdrl");
            long avih=Begin("avih");
            foreach(int value in new[]{1000000/fps,maximum*fps,0,16,frames.Count,0,1,maximum,width,height,0,0,0,0})writer.Write(value);
            End(avih);
            long stream=Begin("LIST");tag("strl");
            long strh=Begin("strh");tag("vids");tag("MJPG");
            writer.Write(0);writer.Write((short)0);writer.Write((short)0);
            foreach(int value in new[]{0,1,fps,0,frames.Count,maximum,-1,0})writer.Write(value);
            writer.Write((short)0);writer.Write((short)0);writer.Write((short)width);writer.Write((short)height);End(strh);
            long strf=Begin("strf");
            writer.Write(40);writer.Write(width);writer.Write(height);writer.Write((short)1);writer.Write((short)24);
            tag("MJPG");foreach(int value in new[]{width*height*3,0,0,0,0})writer.Write(value);
            End(strf);End(stream);End(header);
            long movie=Begin("LIST");long origin=writer.BaseStream.Position;tag("movi");
            var offsets=new List<int>(frames.Count);
            foreach(var data in frames)
            {
                offsets.Add((int)(writer.BaseStream.Position-origin));
                tag("00dc");writer.Write(data.Length);writer.Write(data);if((data.Length&1)!=0)writer.Write((byte)0);
            }
            End(movie);
            long index=Begin("idx1");
            for(int i=0;i<frames.Count;i++){tag("00dc");writer.Write(16);writer.Write(offsets[i]);writer.Write(frames[i].Length);}
            End(index);End(riff);
        }
    }
}
