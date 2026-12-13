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
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class AlpineStreamingPerformance
{
    private const string Running = "AlpineStreamingPerformance.Running";
    private static readonly FieldInfo Started = typeof(AlpineEndlessRoad).GetField("started", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo PathField = typeof(AlpineEndlessRoad).GetField("path", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo RoadEnd = typeof(AlpineEndlessRoad).GetField("nextRoadDistance", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo Tick = typeof(AlpineEndlessRoad).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly List<double> Times = new List<double>(1200);
    private static AlpineEndlessRoad course;
    private static long allocations;
    private static int lastFrame = -1, gcStart, waits;

    static AlpineStreamingPerformance() { EditorApplication.update += Update; }

    public static void Begin()
    {
        EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
        SessionState.SetBool(Running, true);
        EditorApplication.isPlaying = true;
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
                gcStart = GC.CollectionCount(0);
            }
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            var path = (AlpineRoadPath)PathField.GetValue(course);
            double end = (double)RoadEnd.GetValue(course);
            double target = course.DistanceTravelled + (end - course.DistanceTravelled > 220 ? 3 : 0);
            if (target == course.DistanceTravelled) waits++;
            var sample = path.Samples.First(s => s.distance >= target);
            course.driver.Body.position = sample.position + Vector3.up * .7f;
            course.driver.transform.position = course.driver.Body.position;
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            Started.SetValue(course, true);
            Tick.Invoke(course, null);
            Started.SetValue(course, false);
            double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            allocations += GC.GetAllocatedBytesForCurrentThread() - before;
            Times.Add(ms);
            if (Times.Count < 1200) return;
            var sorted = Times.OrderBy(v => v).ToArray();
            string report = string.Format(CultureInfo.InvariantCulture,
                "1200 explicit streaming ticks; distance {0:F0}m; median {1:F3}ms; p95 {2:F3}ms; p99 {3:F3}ms; max {4:F3}ms; allocation byte counter {5}; Gen0 collections {6}; accelerated-drive waits {7}.",
                course.DistanceTravelled, sorted[600], sorted[1140], sorted[1188], sorted[1199],
                allocations == 0 ? "unavailable" : (allocations / (1024.0 * 1024)).ToString("F2", CultureInfo.InvariantCulture) + "MB",
                GC.CollectionCount(0) - gcStart, waits);
            File.WriteAllText("StreamingPerformance.txt", report);
            File.AppendAllText("StreamingPerformance.txt", "\nLargest indivisible streaming step: " +
                course.MaxStreamingStepMilliseconds.ToString("F3", CultureInfo.InvariantCulture) + "ms.");
            Debug.Log(report);
            SessionState.SetBool(Running, false);
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.WriteAllText("StreamingPerformance.txt", error.ToString());
            Debug.LogException(error);
            SessionState.SetBool(Running, false);
            EditorApplication.Exit(1);
        }
    }
}
