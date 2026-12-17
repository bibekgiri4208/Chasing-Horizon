// Copied into an isolated project's Assets/Editor by PrepareValidation.ps1.
// Never drives or changes the user's open Unity editor.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class AlpineBatchValidation
{
    private const string Running = "AlpineValidation.Running";
    private static double nextStep;
    private static int steps;
    private static AlpineEndlessRoad course;
    private static bool frozen;
    private static double settleUntil;
    private static float maximumJoinStep;
    private static readonly System.Collections.Generic.Queue<string> recentStreaming = new System.Collections.Generic.Queue<string>();
    private static double previousProgress = -1;
    private static readonly FieldInfo PathField = typeof(AlpineEndlessRoad).GetField("path", BindingFlags.Instance | BindingFlags.NonPublic);

    static AlpineBatchValidation() { EditorApplication.update += Tick; }

    public static void ReviseAndCapture()
    {
        try
        {
            AlpineEndlessBuilder.Validate();
            AlpineEndlessBuilder.RefreshPresentation();
            CaptureBatch();
        }
        catch (Exception error) { Fail(error); }
    }

    public static void RefreshAndBegin()
    {
        try
        {
            AlpineEndlessBuilder.RefreshPresentation();
            Begin();
        }
        catch (Exception error) { Fail(error); }
    }

    public static void LayoutOnly()
    {
        try
        {
            var path = new AlpineRoadPath(61423);
            path.AppendCell(); path.AppendCell();
            var text = new System.Text.StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"-110 -10 240 500\"><rect x=\"-110\" y=\"-10\" width=\"240\" height=\"500\" fill=\"#435e3b\"/><g transform=\"translate(0,480) scale(1,-1)\">");
            string points = string.Join(" ", path.Samples.Select(s => s.position.x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," + s.position.z.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)));
            text.Append("<polyline fill=\"none\" stroke=\"#e2ddbd\" stroke-width=\"5.9\" points=\"" + points + "\"/><polyline fill=\"none\" stroke=\"#66676b\" stroke-width=\"4.8\" points=\"" + points + "\"/></g></svg>");
            File.WriteAllText("CoursePlan.svg", text.ToString());
            AlpineEndlessBuilder.Validate();
            File.WriteAllText("LayoutResult.txt", "PASS: revised course geometry and maximum near-straight length.");
            EditorApplication.Exit(0);
        }
        catch (Exception error) { File.WriteAllText("LayoutResult.txt", error.ToString()); Fail(error); }
    }
    public static void CaptureBatch()
    {
        try
        {
            AlpineEndlessBuilder.Capture(Path.GetFullPath("AlpinePreview.png"));
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    public static void Begin()
    {
        try
        {
            AlpineEndlessBuilder.Validate();
            var current = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(current.path))
                EditorSceneManager.SaveScene(current, "Assets/Validation Startup.unity");
            if (!File.Exists(AlpineEndlessBuilder.ScenePath)) AlpineEndlessBuilder.Build();
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }
        catch (Exception error) { Fail(error); }
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying ||
            EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        try
        {
            if (!course)
            {
                course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                if (!course || !course.driver || !course.StartupReady) { course = null; return; }
                settleUntil = EditorApplication.timeSinceStartup + 1.5;
                if (UnityEngine.Object.FindObjectsByType<ArcadeCarController>(FindObjectsSortMode.None).Length != 1)
                    throw new Exception("Garage selection did not enable exactly one car.");
                var selection = UnityEngine.Object.FindAnyObjectByType<TrackCarSelection>();
                float carWidth = selection.redCoupe.GetComponent<BoxCollider>().size.x * selection.redCoupe.transform.lossyScale.x;
                if (course.roadHalfWidth < 2.3f || course.roadHalfWidth > 2.5f || course.roadHalfWidth * 2 / carWidth > 4.1f)
                    throw new Exception("Expected a modest 4.8-unit road width.");
                foreach (var filter in course.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.name == "Concrete Safety Walls" || filter.name == "Wall Panel Joints")
                        throw new Exception("Side barriers are still being generated.");
                    if (filter.name != "Alpine Asphalt" && filter.name != "Gravel Shoulders" && filter.name != "Graded Grass Verge") continue;
                    if (filter.sharedMesh.normals.Any(n => Mathf.Abs(n.y) > .5f && n.y < 0f))
                        throw new Exception("Downward-facing road or terrain transition.");
                }
                return;
            }
            if (!frozen)
            {
                if (EditorApplication.timeSinceStartup < settleUntil) return;
                if (course.driver.GroundedFraction < .5f)
                    throw new Exception("The car has not settled onto the generated road.");
                course.driver.enabled = false;
                course.driver.Body.isKinematic = true;
                frozen = true;
                nextStep = EditorApplication.timeSinceStartup + .1;
            }
            if (EditorApplication.timeSinceStartup < nextStep) return;
            if (course.DistanceTravelled != previousProgress)
            {
                previousProgress = course.DistanceTravelled;
                recentStreaming.Enqueue("progress=" + course.DistanceTravelled.ToString("F2") + " car=" + course.driver.transform.position +
                    " body=" + course.driver.Body.position + " ready=" + course.StreamingReady + " shifts=" + course.OriginShifts);
                while (recentStreaming.Count > 40) recentStreaming.Dequeue();
            }
            if (!course.StreamingReady) return; // Artificial teleports must not outrun budgeted generation.
            nextStep = EditorApplication.timeSinceStartup + .16;
            var path = (AlpineRoadPath)PathField.GetValue(course);
            var sample = path.Samples.First(s => s.distance >= course.DistanceTravelled + 45);
            var car = course.driver;
            car.Body.position = sample.position + Vector3.up * .7f;
            car.Body.rotation = Quaternion.LookRotation(sample.forward);
            car.transform.SetPositionAndRotation(car.Body.position, car.Body.rotation);
            Physics.SyncTransforms();
            var surfaceHits = Physics.RaycastAll(sample.position + Vector3.up * 5, Vector3.down, 10)
                .Where(h => !h.collider.attachedRigidbody).OrderBy(h => h.distance).ToArray();
            var hit = surfaceHits.FirstOrDefault();
            // At an exact abutment both neighbouring colliders share the same
            // row. PhysX may return asphalt first, but the bridge-side drop is
            // still intentional; test the continuous driving edge there.
            bool onBridge = surfaceHits.Any(h => h.collider.name == "Wooden Bridge Deck");
            if (!hit.collider || (hit.collider.name != "Alpine Asphalt" && hit.collider.name != "Wooden Bridge Deck"))
            {
                DescribeCollision(sample.position, sample.distance);
                throw new Exception("Asphalt collision missing at " + sample.distance + ", hit " + (hit.collider ? hit.collider.name : "nothing"));
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 edge = sample.position + sample.Right * (course.roadHalfWidth - .22f) * side;
                var edgeHit = Physics.RaycastAll(edge + Vector3.up * 5, Vector3.down, 10)
                    .Where(h => !h.collider.attachedRigidbody).OrderBy(h => h.distance).FirstOrDefault();
                if (!edgeHit.collider || (edgeHit.collider.name != "Alpine Asphalt" && edgeHit.collider.name != "Wooden Bridge Deck"))
                    throw new Exception("Terrain clips a driving edge at distance " + sample.distance);
                foreach (float join in onBridge ? new[] { course.roadHalfWidth } :
                    new[] { course.roadHalfWidth, course.roadHalfWidth + .55f, course.roadHalfWidth + 1.8f })
                {
                    Vector3 inside = sample.position + sample.Right * (join - .025f) * side;
                    Vector3 outside = sample.position + sample.Right * (join + .025f) * side;
                    float insideHeight = StaticHeight(inside), outsideHeight = StaticHeight(outside);
                    float step = Mathf.Abs(insideHeight - outsideHeight);
                    maximumJoinStep = Mathf.Max(maximumJoinStep, step);
                    if (step > .025f)
                        throw new Exception("Discontinuous road/terrain join at " + sample.distance + ", offset " + join + ": " + step + "m");
                }
            }
            if (course.LiveRoadChunks > 25 || course.LiveSceneryTiles > 121 || course.LiveSamples > 6000)
                throw new Exception("Streaming retention is unbounded.");
            steps++;
            if (steps < 170) return;
            if (course.OriginShifts < 2) throw new Exception("Floating origin was not exercised.");
            Vector3 checkpoint = path.Samples.First(s => s.distance >= course.DistanceTravelled).position;
            car.Body.isKinematic = false;
            car.ResetCar();
            if (Vector3.Distance(car.transform.position, checkpoint) > 15)
                throw new Exception("Recovery returned to a retired starting chunk.");
            string result = "PASS: 7.6km streaming; " + course.OriginShifts + " origin shifts; " +
                course.LiveRoadChunks + " road chunks; " + course.LiveSceneryTiles + " scenery tiles; " +
                course.LiveSamples + " retained samples; barrier-free; maximum join height difference across 5cm: " +
                maximumJoinStep.ToString("F4") + "m; tire contact, edge collisions and recovery checked.";
            File.WriteAllText("ValidationResult.txt", result);
            Debug.Log(result);
            SessionState.SetBool(Running, false);
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    private static float StaticHeight(Vector3 p)
    {
        var hit = Physics.RaycastAll(p + Vector3.up * 5, Vector3.down, 10)
            .Where(h => !h.collider.attachedRigidbody).OrderBy(h => h.distance).FirstOrDefault();
        if (!hit.collider) throw new Exception("Missing collidable surface at a road/terrain join: " + p +
            ", progress " + course.DistanceTravelled + ", shifts " + course.OriginShifts);
        return hit.point.y;
    }

    private static void DescribeCollision(Vector3 p, double distance)
    {
        var report = new System.Text.StringBuilder();
        foreach (var line in recentStreaming) report.AppendLine(line);
        report.AppendLine("At " + p + ", distance " + distance + ", origin shifts " + course.OriginShifts);
        foreach (var hit in Physics.RaycastAll(p + Vector3.up * 5, Vector3.down, 10).OrderBy(h => h.distance))
            report.AppendLine(hit.collider.name + " hit y=" + hit.point.y.ToString("F6") + ", triangle " + hit.triangleIndex);
        foreach (var filter in course.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name != "Alpine Asphalt") continue;
            Vector3 q = filter.transform.InverseTransformPoint(p);
            Bounds bounds = filter.sharedMesh.bounds;
            if (double.TryParse(filter.transform.parent.name.Replace("Drift Road ", ""), out double start) && Math.Abs(start - distance) < 180)
                report.AppendLine("Nearby " + filter.transform.parent.name + " active=" + filter.gameObject.activeInHierarchy +
                    " root=" + filter.transform.position + " local bounds=" + bounds);
            if (q.x < bounds.min.x || q.x > bounds.max.x || q.z < bounds.min.z || q.z > bounds.max.z) continue;
            var vertices = filter.sharedMesh.vertices;
            var indices = filter.sharedMesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                float area = Cross(b - a, c - a);
                if (Mathf.Abs(area) < .0000001f) continue;
                float v = Cross(q - a, c - a) / area, w = Cross(b - a, q - a) / area, u = 1 - v - w;
                if (u < -.0001f || v < -.0001f || w < -.0001f) continue;
                report.AppendLine(filter.transform.parent.name + " rendered triangle " + i / 3 + ", y=" +
                    (filter.transform.position.y + a.y * u + b.y * v + c.y * w).ToString("F6"));
            }
        }
        File.WriteAllText("CollisionDiagnostic.txt", report.ToString());
    }

    private static float Cross(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;

    private static void Fail(Exception error)
    {
        SessionState.SetBool(Running, false);
        if (course && course.driver) DescribeCollision(course.driver.Body.position, course.DistanceTravelled);
        File.WriteAllText("ValidationResult.txt", "FAIL: " + error);
        Debug.LogException(error);
        EditorApplication.Exit(1);
    }
}
