// Installed only in the disposable validation project.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class TougePlayerBenchmark : MonoBehaviour
{
    private static readonly int[] Distances = { 7, 24, 50, 140, 160, 280, 332, 500, 544, 734,
        900, 936, 1142, 1182, 1350, 1594 };
    private readonly FrameTiming[] timing = new FrameTiming[1];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (Environment.GetCommandLineArgs().Contains("--touge-benchmark"))
            new GameObject("Touge render benchmark").AddComponent<TougePlayerBenchmark>();
    }

    private IEnumerator Start()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Application.runInBackground = true;
        var course = FindAnyObjectByType<AlpineEndlessRoad>();
        var camera = Camera.main;
        var chase = camera.GetComponent<RacingChaseCamera>();
        var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        var data = camera.GetUniversalAdditionalCameraData();
        var report = new List<string> {
            $"{SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, {SystemInfo.graphicsDeviceType}",
            $"{Screen.width}x{Screen.height}, scale {pipeline.renderScale}, MSAA {pipeline.msaaSampleCount}, " +
            $"{data.antialiasing} {data.antialiasingQuality}, opaque copy requested: {data.requiresColorTexture}",
            "Static chase views; uncapped; 60 warmup + 180 measured frames per view. Times in ms."
        };
        while (!course.StartupReady) yield return null;
        // Isolate rendering from player input and car movement.
        Time.timeScale = 0;
        var body = course.driver.Body;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        var ink = course.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.sharedMaterial == course.tougeMapleInk).ToArray();
        var frames = new List<double>(Distances.Length * 180);
        var gpu = new List<double>(frames.Capacity);
        foreach (int distance in Distances)
        {
            var sample = course.SampleAtDistance(distance);
            body.transform.SetPositionAndRotation(sample.position + Vector3.up * .35f,
                Quaternion.LookRotation(sample.forward));
            Physics.SyncTransforms();
            chase.SnapToTarget();
            for (int i = 0; i < 60; i++) yield return null;
            int first = frames.Count, firstGpu = gpu.Count;
            for (int i = 0; i < 180; i++)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000);
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0)
                    gpu.Add(timing[0].gpuFrameTime);
            }
            var visible = ink.Where(r => r.isVisible).ToArray();
            long triangles = visible.Sum(r => (long)r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3);
            report.Add($"{distance}m: frame {Stats(frames.Skip(first))}, GPU {Stats(gpu.Skip(firstGpu))}, " +
                $"visible ink {visible.Length}/{ink.Length} ({triangles} triangles)");
            ScreenCapture.CaptureScreenshot($"View-{distance}.png");
            yield return null;
        }
        report.Add($"All views: frame {Stats(frames)}, GPU {Stats(gpu)}");
        File.WriteAllLines("TougeBenchmark.txt", report);
        Application.Quit();
    }

    private static string Stats(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        if (sorted.Length == 0) return "unavailable";
        return $"median {sorted[sorted.Length / 2]:F3} p95 {sorted[(sorted.Length - 1) * 95 / 100]:F3}";
    }

#if UNITY_EDITOR
    public static void Build()
    {
        UnityEditor.PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,
            UnityEditor.ScriptingImplementation.Mono2x);
        UnityEditor.PlayerSettings.enableFrameTimingStats = true;
        var report = UnityEditor.BuildPipeline.BuildPlayer(new UnityEditor.BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/Touge Downhill.unity" },
            locationPathName = "TougePlayer/Touge.exe",
            target = UnityEditor.BuildTarget.StandaloneWindows64
        });
        UnityEditor.EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
#endif
}
