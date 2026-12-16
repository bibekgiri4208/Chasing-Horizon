// Test-only runtime script. PrepareValidation copies it into the ISOLATED
// project's runtime assembly; it is not part of the production Assets tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class AlpineForestPlayerBenchmark : MonoBehaviour
{
    private static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static readonly FieldInfo Started=typeof(AlpineEndlessRoad).GetField("started",Private);
    private static readonly FieldInfo Path=typeof(AlpineEndlessRoad).GetField("path",Private);
    private static readonly FieldInfo End=typeof(AlpineEndlessRoad).GetField("nextRoadDistance",Private);
    private static readonly MethodInfo Tick=typeof(AlpineEndlessRoad).GetMethod("Update",Private);
    private readonly List<double> frames=new List<double>(16000),settled=new List<double>(240);
    private readonly List<double> forestOff=new List<double>(600),forestOn=new List<double>(600);
    private readonly List<double> gpu=new List<double>(16000);
    private readonly FrameTiming[] timing=new FrameTiming[1];
    private AlpineEndlessRoad course;
    private AlpineForestPatch[] patches;
    private MeshRenderer[] crowns;
    private int warmup=120,phase,phaseFrames,waits;
    private string reportPath;
    private bool completed;
    private double deadline;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        string[] args=Environment.GetCommandLineArgs();
        Debug.Log("Alpine benchmark bootstrap: "+string.Join(" | ",args));
        if(!args.Contains("--alpine-benchmark"))return;
        var runner=new GameObject("Isolated Alpine player benchmark").AddComponent<AlpineForestPlayerBenchmark>();
        int index=Array.IndexOf(args,"--alpine-report");
        runner.reportPath=index>=0&&index+1<args.Length?args[index+1]:Application.persistentDataPath+"/AlpinePlayerPerformance.txt";
        runner.deadline=Time.realtimeSinceStartupAsDouble+240;
        File.WriteAllText(runner.reportPath,"RUNNING: benchmark installed; "+DateTime.UtcNow.ToString("O")+
            "\nArguments: "+string.Join(" | ",args));
        Debug.Log("Alpine benchmark report: "+runner.reportPath);
        QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;Application.runInBackground=true;
    }

    private void Update()
    {
        try
        {
            if(Time.realtimeSinceStartupAsDouble>deadline)throw new Exception("Benchmark exceeded 240 seconds; phase "+phase+
                "; measured frames "+frames.Count+"; course "+(course?course.StreamingTimingReport():"not ready"));
            if(!course)
            {
                course=FindAnyObjectByType<AlpineEndlessRoad>();
                if(!course||!(bool)Started.GetValue(course)||!course.driver){course=null;return;}
                course.driver.enabled=false;course.driver.Body.isKinematic=true;
                Started.SetValue(course,false);
            }
            if(warmup-->0)return;
            if(phase==0)
            {
                if(frames.Count<1200)
                {
                    var path=(AlpineRoadPath)Path.GetValue(course);
                    double end=(double)End.GetValue(course);
                    double target=course.DistanceTravelled+(end-course.DistanceTravelled>220?3:0);
                    if(target==course.DistanceTravelled)waits++;
                    int low=0,high=path.Samples.Count-1;
                    while(low<high){int middle=(low+high)/2;if(path.Samples[middle].distance<target)low=middle+1;else high=middle;}
                    var sample=path.Samples[low];
                    course.driver.Body.position=sample.position+Vector3.up*.7f;
                    course.driver.Body.rotation=Quaternion.LookRotation(sample.forward);
                    course.driver.transform.SetPositionAndRotation(course.driver.Body.position,course.driver.Body.rotation);
                }
                Started.SetValue(course,true);Tick.Invoke(course,null);Started.SetValue(course,false);
                frames.Add(Time.unscaledDeltaTime*1000);
                FrameTimingManager.CaptureFrameTimings();
                if(FrameTimingManager.GetLatestTimings(1,timing)>0&&timing[0].gpuFrameTime>0)gpu.Add(timing[0].gpuFrameTime);
                if(frames.Count<2400)return;
                if(!course.StreamingReady)
                {
                    settled.Clear();
                    if(frames.Count>16000)throw new Exception("Streaming backlog did not drain: "+course.StreamingTimingReport());
                    return;
                }
                settled.Add(Time.unscaledDeltaTime*1000);
                if(settled.Count<240)return;
                patches=course.GetComponentsInChildren<AlpineForestPatch>();
                crowns=course.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Alpine Mountain Forest Canopy")).ToArray();
                ToggleForests(false);phase=1;warmup=120;return;
            }
            if(phase==1)
            {
                forestOff.Add(Time.unscaledDeltaTime*1000);
                if(++phaseFrames<600)return;
                ToggleForests(true);phase=2;phaseFrames=0;warmup=120;return;
            }
            forestOn.Add(Time.unscaledDeltaTime*1000);
            if(++phaseFrames<600)return;
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var cameraAA=Camera.main?Camera.main.GetUniversalAdditionalCameraData():null;
            bool consistent120=frames.All(t=>t<1000.0/120)&&forestOn.All(t=>t<1000.0/120);
            string report="Standalone Windows player; "+Screen.width+"x"+Screen.height+
                "; "+SystemInfo.graphicsDeviceName+"; "+SystemInfo.processorType+
                "; render scale "+(pipeline?pipeline.renderScale:0)+"; MSAA "+(pipeline?pipeline.msaaSampleCount:0)+
                "; camera AA "+(cameraAA?cameraAA.antialiasing.ToString():"unavailable")+
                " / "+(cameraAA?cameraAA.antialiasingQuality.ToString():"unavailable")+
                "; vsync off/uncapped in benchmark only; audio muted by launch argument.\n"+
                "Drive + complete background drain: "+Stats(frames)+"\nSettled complete scene: "+Stats(settled)+
                "\nGPU timings: "+(gpu.Count>0?Stats(gpu):"unavailable")+
                "\nSame-pose additional forest OFF (original roadside retained): "+Stats(forestOff)+
                "\nSame-pose additional forest ON: "+Stats(forestOn)+
                "\nFrames below 8.333 ms in drive/drain: "+frames.Count(t=>t<1000.0/120)+"/"+frames.Count+
                "\nFrames below 8.333 ms with settled forests: "+forestOn.Count(t=>t<1000.0/120)+"/"+forestOn.Count+
                "\nStrict every-measured-frame >120 FPS target: "+(consistent120?"PASS":"NOT MET")+
                "\nRoad coverage waits: "+waits+"; forest patches "+patches.Length+
                "; instances "+patches.Sum(p=>p.TreeCount)+"; last camera instanced forest draws "+AlpineForestPatch.LastCameraDraws+
                "; last forest cull/submit CPU "+AlpineForestPatch.LastCameraCpuMilliseconds.ToString("F3")+" ms"+
                "\nCold mesh builders: "+course.StreamingMeshPoolMisses+"\n"+course.StreamingTimingReport();
            File.WriteAllText(reportPath,report);
            completed=true;
            Debug.Log("Alpine benchmark complete: "+reportPath);
            Application.Quit(waits==0&&course.StreamingMeshPoolMisses==0?0:1);enabled=false;
        }
        catch(Exception error)
        {
            completed=true;
            File.WriteAllText(reportPath,"FAIL: "+error);Debug.LogException(error);Application.Quit(1);enabled=false;
        }
    }
    private void OnApplicationQuit()
    {
        if(completed||string.IsNullOrEmpty(reportPath))return;
        File.AppendAllText(reportPath,"\nFAIL: application quit before timing report; phase "+phase+
            "; drive frames "+frames.Count+"; forest-on frames "+forestOn.Count);
        Debug.LogError("Alpine benchmark interrupted before report completion.");
    }
    private void ToggleForests(bool visible)
    {
        foreach(var patch in patches)patch.enabled=visible;
        foreach(var crown in crowns)crown.enabled=visible;
    }
    private static string Stats(List<double> values)
    {
        var sorted=values.OrderBy(t=>t).ToArray();
        return sorted.Length+" frames; median "+sorted[sorted.Length/2].ToString("F3")+
            " ms; p95 "+sorted[(sorted.Length-1)*95/100].ToString("F3")+
            " ms; p99 "+sorted[(sorted.Length-1)*99/100].ToString("F3")+
            " ms; max "+sorted[sorted.Length-1].ToString("F3")+" ms";
    }
}
