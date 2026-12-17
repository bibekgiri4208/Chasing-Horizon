// Copied to Assets/Editor in an isolated validation project only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class AlpineStartupValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Running = "AlpineStartupValidation.Running";
    private static readonly MethodInfo Initialize = typeof(AlpineEndlessRoad).GetMethod("Initialize", Private);
    private static readonly MethodInfo Service = typeof(AlpineEndlessRoad).GetMethod("ServiceStreaming", Private);
    private static readonly MethodInfo Water = typeof(AlpineEndlessRoad).GetMethod("PublishWaterWindow", Private);
    private static readonly FieldInfo Ridges = typeof(AlpineEndlessRoad).GetField("ridges", Private);
    private static readonly FieldInfo Forests = typeof(AlpineEndlessRoad).GetField("forestRidges", Private);
    private static readonly FieldInfo Path = typeof(AlpineEndlessRoad).GetField("path", Private);
    private static int runtimeFrames;
    private static int bootstrapFrames, progressChanges;
    private static float previousProgress;
    private static bool loadStarted;
    private static double loadingDeadline;
    private static AlpineEndlessRoad course;

    static AlpineStartupValidation() { EditorApplication.update += Update; }

    public static void Begin()
    {
        try
        {
            var timer = Stopwatch.StartNew();
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            double open = timer.Elapsed.TotalMilliseconds;
            course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            CheckBootstrap();
            timer.Restart();
            course.Rebuild(); // Explicit full preview retains the old complete layout.
            double full = timer.Elapsed.TotalMilliseconds;
            Require(course.LiveSceneryTiles == 81 && RidgeCount() == 17 && ForestCount() == 17,
                "Explicit full preview lost geometry.");
            int fullTreeCount = course.GetComponentsInChildren<AlpineForestPatch>().Sum(p => p.TreeCount);
            int fullVertexCount = course.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.vertexCount);
            timer.Restart();
            Initialize.Invoke(course, new object[] { false });
            double fast = timer.Elapsed.TotalMilliseconds;
            CheckBootstrap();
            Require(fast < full * .65, "Startup did not remove at least 35% of the synchronous rebuild time.");
            File.WriteAllText("StartupValidation.txt",
                $"Scene open {open:F1}ms; full rebuild {full:F1}ms; nearby-only rebuild {fast:F1}ms; " +
                $"reduction {100 * (1 - fast / full):F1}%.\n");

            // Simulate budgeted editor ticks without waiting for real-time frames.
            int ticks = DrainStreaming();
            Require(course.LiveSceneryTiles == 81 && RidgeCount() == 17 && ForestCount() == 17,
                "Deferred streaming did not restore the full scene.");
            Require(AlpineForestPatch.LivePatches > 0, "Deferred forests never appeared.");
            Require(course.GetComponentsInChildren<AlpineForestPatch>().Sum(p => p.TreeCount) == fullTreeCount &&
                course.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.vertexCount) == fullVertexCount,
                "Deferred world differs from the full preview's tree/mesh population.");
            Vector4 bounds = Shader.GetGlobalVector("_AlpineWaterBounds");
            Require(Mathf.Abs(bounds.x + 512) < .01f && Mathf.Abs(bounds.z - 640) < .01f,
                "Completed detailed window did not expand to the authored radius.");
            File.AppendAllText("StartupValidation.txt", $"Full preview streamed in {ticks} budgeted ticks.\n");

            // Cancel partway through generation, then restart; no stale jobs or
            // coroutine state may survive a rebuild/unload.
            Initialize.Invoke(course, new object[] { false });
            for (int i = 0; i < 20; i++) Tick();
            course.enabled = false;
            Require(course.LiveRoadChunks == 0 && course.LiveSceneryTiles == 0 && RidgeCount() == 0,
                "Disable failed to release the partial preview.");
            course.enabled = true;
            CheckBootstrap();
            // Exercise the actual persistent canvas/loader across a scene
            // activation, rather than merely testing the progress properties.
            var loadingScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Loading test camera", typeof(Camera));
            EditorSceneManager.SaveScene(loadingScene, "Assets/Alpine Loading Test.unity");
            EditorBuildSettings.scenes = new[] {
                new EditorBuildSettingsScene("Assets/Alpine Loading Test.unity", true),
                new EditorBuildSettingsScene(AlpineEndlessBuilder.ScenePath, true)
            };
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }
        catch (Exception error) { Fail(error); }
    }

    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            if (!loadStarted)
            {
                loadingDeadline = EditorApplication.timeSinceStartup + 120;
                var type = typeof(TrackSceneLoader).Assembly.GetType("TrackLoadingScreen");
                object screen = Activator.CreateInstance(type, new object[] { null, null, null });
                type.GetMethod("LoadScene").Invoke(screen, new object[] { "Alpine Endless" });
                loadStarted = true;
                return;
            }
            Require(EditorApplication.timeSinceStartup < loadingDeadline,
                "Timed out loading/initializing Alpine with the persistent progress screen.");
            course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if (!course) return;
            var canvas = GameObject.Find("Track Loading Screen");
            if (!course.StartupReady)
            {
                Require(canvas && TrackSceneLoader.IsLoading, "Loading overlay vanished during scene activation.");
                var label = canvas.GetComponentsInChildren<Text>().First(t => t.name == "Percentage");
                Require(label.text != "100%", "Loading screen reported 100% before the road/spawn were ready.");
                Require(course.StartupProgress >= previousProgress, "Startup progress moved backwards.");
                if (course.StartupProgress > previousProgress) progressChanges++;
                previousProgress = course.StartupProgress;
                if (course.StartupProgress > 0)
                {
                    Require(!course.driver.enabled && course.driver.Body.isKinematic,
                        "Driving physics ran before startup collision was ready.");
                    bootstrapFrames++;
                }
                return;
            }
            if (runtimeFrames++ == 0)
            {
                Require(bootstrapFrames > 1 && progressChanges > 2,
                    "Startup did not yield frames with real progress updates.");
                Require(course.LiveSceneryTiles <= 10 && RidgeCount() == 3 && ForestCount() == 0,
                    "Play Mode startup rebuilt the whole world.");
                Require(!course.StreamingReady, "Startup should leave distant work for streaming.");
                CheckRoadCollision();
            }
            if (runtimeFrames < 90) return;
            Require(!canvas && !TrackSceneLoader.IsLoading, "Completed loading screen was not cleaned up.");
            Require(course.driver.GroundedFraction >= .5f, "Spawn car did not settle on the generated road.");
            File.AppendAllText("StartupValidation.txt",
                "PASS: nearby terrain/skyline and road collision ready at startup; deferred world completes; " +
                "LOD bounds expand only over complete rings; partial rebuild/disable safe; persistent loading canvas " +
                "reports real multi-frame progress, never 100% early; Play Mode car grounded.\n");
            SessionState.SetBool(Running, false);
            Debug.Log(File.ReadAllText("StartupValidation.txt"));
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    private static int DrainStreaming()
    {
        for (int tick = 0; tick < 100000; tick++)
        {
            if (course.StreamingReady) return tick;
            Tick();
        }
        throw new Exception("Deferred scene never completed.\n" + course.StreamingTimingReport());
    }

    private static void Tick()
    {
        Service.Invoke(course, new object[] { Vector3.zero, Stopwatch.GetTimestamp(), false });
        Water.Invoke(course, null);
    }

    private static void CheckBootstrap()
    {
        Require(course.LiveSceneryTiles == 9 && RidgeCount() == 3 && ForestCount() == 0,
            "Expected nine nearby tiles, three visible backdrop bands, and deferred forest placement.");
        Require(course.LiveRoadChunks > 0, "No startup road.");
        Require(!course.StreamingReady, "Full streaming readiness was reported too early.");
        Vector4 bounds = Shader.GetGlobalVector("_AlpineWaterBounds");
        Require(Mathf.Abs(bounds.x + 128) < .01f && Mathf.Abs(bounds.z - 256) < .01f,
            "Startup backdrop was clipped under missing detailed tiles.");
        CheckRoadCollision();
    }

    private static void CheckRoadCollision()
    {
        var path = (AlpineRoadPath)Path.GetValue(course);
        var sample = path.Samples.First(s => s.distance >= 7);
        Physics.SyncTransforms();
        Require(Physics.RaycastAll(sample.position + Vector3.up * 8, Vector3.down, 16)
            .Any(h => h.collider.name == "Alpine Asphalt"), "Spawn road collider is missing.");
    }

    private static int RidgeCount() => ((Dictionary<int, GameObject>)Ridges.GetValue(course)).Count;
    private static int ForestCount() => ((HashSet<int>)Forests.GetValue(course)).Count;
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Fail(Exception error)
    {
        SessionState.SetBool(Running, false);
        File.AppendAllText("StartupValidation.txt", "FAIL: " + error);
        Debug.LogException(error);
        EditorApplication.Exit(1);
    }
}
