// Runs only in the isolated validation project, never in the open editor.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class AlpineStreamingPerformance
{
    private const string Running = "AlpineStreamingPerformance.Running";
    private static readonly FieldInfo Started = typeof(AlpineEndlessRoad).GetField("started", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo PathField = typeof(AlpineEndlessRoad).GetField("path", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo RoadEnd = typeof(AlpineEndlessRoad).GetField("nextRoadDistance", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo Tick = typeof(AlpineEndlessRoad).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly List<double> Times = new List<double>(9000);
    private static AlpineEndlessRoad course;
    private static long allocations;
    private static int lastFrame = -1, gcStart, waits;
    private static readonly List<double> FrameTimes = new List<double>(9000), GpuTimes = new List<double>(9000);
    private static readonly List<double> SettledFrameTimes = new List<double>(240);
    private static readonly FrameTiming[] LatestFrame = new FrameTiming[1];
    private static RenderTexture graphicsTarget;
    private static int warmup;

    static AlpineStreamingPerformance() { EditorApplication.update += Update; }

    public static void Begin()
    {
        EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
        SessionState.SetBool(Running, true);
        EditorApplication.isPlaying = true;
    }

    public static void BeginGraphics()
    {
        // Isolated validation project only: never changes the user's quality,
        // frame-rate or audio settings in the main project.
        SessionState.SetBool("AlpineStreamingPerformance.Graphics",true);
        PlayerSettings.enableFrameTimingStats=true;
        Begin();
    }

    public static void BeginGraphics1080()
    {
        SessionState.SetInt("AlpineStreamingPerformance.Width",1920);
        SessionState.SetInt("AlpineStreamingPerformance.Height",1080);
        BeginGraphics();
    }

    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            if (!course)
            {
                course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                if (!course || !(bool)Started.GetValue(course) || !course.driver) { course = null; return; }
                course.driver.enabled = false;
                course.driver.Body.isKinematic = true;
                Started.SetValue(course, false); // The test explicitly ticks streaming once per frame.
                if(SessionState.GetBool("AlpineStreamingPerformance.Graphics",false))
                {
                    QualitySettings.vSyncCount=0;
                    Application.targetFrameRate=-1;
                    Application.runInBackground=true;
                    graphicsTarget=new RenderTexture(SessionState.GetInt("AlpineStreamingPerformance.Width",1200),
                        SessionState.GetInt("AlpineStreamingPerformance.Height",800),24,RenderTextureFormat.ARGB32);
                    Camera.main.targetTexture=graphicsTarget;
                    warmup=60;
                }
                gcStart = GC.CollectionCount(0);
            }
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            var path = (AlpineRoadPath)PathField.GetValue(course);
            double end = (double)RoadEnd.GetValue(course);
            bool advancing=!graphicsTarget||Times.Count<1200;
            double target = course.DistanceTravelled + (advancing&&end - course.DistanceTravelled > 220 ? 3 : 0);
            if (advancing&&target == course.DistanceTravelled) waits++;
            if(advancing)
            {
                int low=0,high=path.Samples.Count-1;
                while(low<high){int middle=(low+high)/2;if(path.Samples[middle].distance<target)low=middle+1;else high=middle;}
                var sample=path.Samples[low];
                course.driver.Body.position = sample.position + Vector3.up * .7f;
                course.driver.Body.rotation=Quaternion.LookRotation(sample.forward);
                course.driver.transform.SetPositionAndRotation(course.driver.Body.position,course.driver.Body.rotation);
            }
            // During the hold, leave the physical pose alone (also across
            // rebases). Moving it back onto the nearest OLD control each tick
            // can walk backwards along an approximating spline indefinitely.
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            Started.SetValue(course, true);
            Tick.Invoke(course, null);
            Started.SetValue(course, false);
            double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            if(graphicsTarget)
            {
                FrameTimingManager.CaptureFrameTimings();
                if(warmup-->0)return;
                FrameTimes.Add(Time.unscaledDeltaTime*1000.0);
                if(FrameTimingManager.GetLatestTimings(1,LatestFrame)>0&&LatestFrame[0].gpuFrameTime>0)
                    GpuTimes.Add(LatestFrame[0].gpuFrameTime);
            }
            allocations += GC.GetAllocatedBytesForCurrentThread() - before;
            Times.Add(ms);
            int minimum=graphicsTarget?2400:1200;
            if (Times.Count < minimum) return;
            if(graphicsTarget)
            {
                if(!course.StreamingReady)
                {
                    SettledFrameTimes.Clear();
                    if(Times.Count>=9000)throw new Exception("Scenery/ridge streaming never drained during the hold phase. Progress "+
                        course.DistanceTravelled+", tiles "+course.LiveSceneryTiles+", shifts "+course.OriginShifts);
                    return;
                }
                SettledFrameTimes.Add(Time.unscaledDeltaTime*1000.0);
                if(SettledFrameTimes.Count<240)return;
            }
            var sorted = Times.OrderBy(v => v).ToArray();
            string report = string.Format(CultureInfo.InvariantCulture,
                sorted.Length+" explicit streaming ticks; distance {0:F0}m; median {1:F3}ms; p95 {2:F3}ms; p99 {3:F3}ms; max {4:F3}ms; allocation byte counter {5}; Gen0 collections {6}; accelerated-drive waits {7}.",
                course.DistanceTravelled, sorted[sorted.Length/2], sorted[(sorted.Length-1)*95/100],
                sorted[(sorted.Length-1)*99/100], sorted[sorted.Length-1],
                allocations == 0 ? "unavailable" : (allocations / (1024.0 * 1024)).ToString("F2", CultureInfo.InvariantCulture) + "MB",
                GC.CollectionCount(0) - gcStart, waits);
            File.WriteAllText("StreamingPerformance.txt", report);
            File.AppendAllText("StreamingPerformance.txt", "\nLargest indivisible streaming step: " +
                course.MaxStreamingStepMilliseconds.ToString("F3", CultureInfo.InvariantCulture) + "ms: " + course.SlowestStreamingOperation+
                "\nCold mesh-builder allocations during measured streaming: "+course.StreamingMeshPoolMisses+
                "\n"+course.StreamingTimingReport());
            Debug.Log(report);
            SessionState.SetBool(Running, false);
            bool passed=course.MaxStreamingStepMilliseconds<8 && sorted[(sorted.Length-1)*99/100]<5 &&
                sorted[sorted.Length-1]<12 && waits==0 && course.StreamingMeshPoolMisses==0;
            File.AppendAllText("StreamingPerformance.txt","\n"+(passed?"PASS":"FAIL")+
                ": maximum streaming step <8ms, p99 <5ms, maximum tick <12ms, zero coverage waits.");
            if(graphicsTarget)
            {
                string frames=Percentiles(FrameTimes);
                string gpu=GpuTimes.Count>0?Percentiles(GpuTimes):"unavailable from this editor/graphics driver";
                var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                File.WriteAllText("GraphicsPerformance.txt",Times.Count+" live rendered Play Mode frames at "+
                    graphicsTarget.width+"x"+graphicsTarget.height+" after 60 warm-up frames, "+
                    "uncapped/vsync off in isolated test only; 1200 accelerated drive frames then holding until all terrain/ridges finish; "+
                    "no screenshot/readback/probe work.\n"+
                    "Whole editor Play Mode frame time: "+frames+"\nGPU timings: "+gpu+
                    "\nSettled complete-scene frame time (240 frames after all terrain/ridges are ready): "+Percentiles(SettledFrameTimes)+
                    "\nStreaming acceptance: "+(passed?"PASS":"FAIL")+
                    "\nFrames below the 120 FPS budget (8.333 ms): "+FrameTimes.Count(t=>t<1000.0/120)+"/"+FrameTimes.Count+
                    "\nGPU: "+SystemInfo.graphicsDeviceName+"; CPU: "+SystemInfo.processorType+
                    "; render scale "+(pipeline?pipeline.renderScale:0)+"; MSAA "+(pipeline?pipeline.msaaSampleCount:0)+
                    "\nActive instanced forest patches: "+AlpineForestPatch.LivePatches+
                    "; last camera forest draws "+AlpineForestPatch.LastCameraDraws+
                    "; last camera tree instances submitted "+AlpineForestPatch.LastCameraTrees+
                    "; last forest cull/submit CPU "+AlpineForestPatch.LastCameraCpuMilliseconds.ToString("F3")+" ms"+
                    "\n"+report+"\nNot a standalone-build benchmark or a guaranteed minimum FPS.");
                Camera.main.targetTexture=null;
                graphicsTarget.Release();
                UnityEngine.Object.DestroyImmediate(graphicsTarget);
                SessionState.SetBool("AlpineStreamingPerformance.Graphics",false);
            }
            EditorApplication.Exit(passed?0:1);
        }
        catch (Exception error)
        {
            File.WriteAllText("StreamingPerformance.txt", error+"\n"+(course?course.StreamingTimingReport():""));
            if(graphicsTarget&&FrameTimes.Count>0)
                File.WriteAllText("GraphicsPerformance.txt","FAIL: "+error+"\nFrame timings: "+Percentiles(FrameTimes)+
                    "\nGPU: "+(GpuTimes.Count>0?Percentiles(GpuTimes):"unavailable"));
            Debug.LogException(error);
            SessionState.SetBool(Running, false);
            EditorApplication.Exit(1);
        }
    }

    private static string Percentiles(List<double> values)
    {
        var sorted=values.OrderBy(v=>v).ToArray();
        return string.Format(CultureInfo.InvariantCulture,"{0} samples, median {1:F3}ms, p95 {2:F3}ms, p99 {3:F3}ms, max {4:F3}ms.",
            sorted.Length,sorted[sorted.Length/2],sorted[(sorted.Length-1)*95/100],
            sorted[(sorted.Length-1)*99/100],sorted[sorted.Length-1]);
    }
}
