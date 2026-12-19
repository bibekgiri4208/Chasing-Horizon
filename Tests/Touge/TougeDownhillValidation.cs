using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class TougeDownhillValidation
{
    private static void Require(bool ok, string message) { if (!ok) throw new Exception(message); }
    public static void LayoutOnly()
    {
        try { ValidateLayout(); EditorApplication.Exit(0); }
        catch (Exception e) { File.WriteAllText("TougeLayoutResult.txt", e.ToString()); Debug.LogException(e); EditorApplication.Exit(1); }
    }
    public static void BuildAndValidate()
    {
        try
        {
            ValidateLayout();
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            if (!File.Exists(TougeDownhillBuilder.ScenePath)) TougeDownhillBuilder.Build();
            // Preparation restores project settings on every run, while the
            // generated scene may already exist from an earlier validation.
            if (!EditorBuildSettings.scenes.Any(s => s.path == TougeDownhillBuilder.ScenePath && s.enabled))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes
                    .Where(s => s.path != TougeDownhillBuilder.ScenePath)
                    .Concat(new[] { new EditorBuildSettingsScene(TougeDownhillBuilder.ScenePath, true) }).ToArray();
            var scene = EditorSceneManager.OpenScene(TougeDownhillBuilder.ScenePath);
            TougeDownhillBuilder.Revise();
            var course = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            Require(course.tougeDownhill && !course.desertBiome, "Incorrect course identity.");
            Require(course.GetComponent<TougeDownhillRun>(), "Missing finite run.");
            Require(scene.GetRootGameObjects().SelectMany(g =>
                g.GetComponentsInChildren<ArcadeCarController>(true)).Count() == 11, "Missing garage cars.");
            Require(course.asphaltMaterial.name == "Alpine Asphalt" &&
                course.forestMaterial.name == "Alpine Forest", "Not sharing Alpine assets.");
            Require(Mathf.Abs(course.roadHalfWidth - 2.4f) < .001f, "Road no longer has Alpine's narrow 4.8m width.");
            Require(course.asphaltMaterial == AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Asphalt.mat") &&
                course.waterMaterial == AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Toon Water.mat"),
                "Road/water must use the actual shared Alpine materials.");
            Require(!course.waterMaterial.HasProperty("_TougeVista"), "Touge-specific water shading still exists.");
            foreach (var filter in course.GetComponentsInChildren<MeshFilter>())
                if (filter.name == "Alpine Asphalt")
                    foreach (var c in filter.sharedMesh.colors.Take(16))
                        Require(Mathf.Abs(c.r - .46f) < .001f && Mathf.Abs(c.g - .465f) < .001f &&
                            Mathf.Abs(c.b - .48f) < .001f, "Asphalt vertex tint differs from Alpine.");
            Physics.SyncTransforms();
            int rays = 0;
            for (double d = 4; d < course.CourseLength - 3; d += 4.7)
            {
                var sample = course.SampleAtDistance(d);
                foreach (float offset in new[] { -2.05f, 0, 2.05f })
                {
                    Vector3 p = sample.position + sample.Right * offset;
                    var hits = Physics.RaycastAll(p + Vector3.up * 3, Vector3.down, 6)
                        .Where(h => !h.collider.attachedRigidbody).OrderBy(h => h.distance).ToArray();
                    Require(hits.Length > 0, "Collision gap at " + d + " / " + offset);
                    Require(TireEffectSurface.Resolve(hits[0].collider) == TireEffectSurface.Kind.Road,
                        "Terrain or rail covering asphalt at " + d + " / " + offset);
                    Require(Mathf.Abs(hits[0].point.y - p.y - .13f) < .08f, "Surface height at " + d);
                    rays++;
                }
            }
            foreach (var material in new[] { course.asphaltMaterial, course.meadowMaterial,
                course.mountainMaterial, course.foliageMaterial, course.forestMaterial, course.waterMaterial })
                Require(!ShaderUtil.ShaderHasError(material.shader), "Shader error: " + material.name);
            foreach (var label in course.GetComponentsInChildren<TMPro.TextMeshPro>(true))
            {
                Require(label.fontSharedMaterial && !ShaderUtil.ShaderHasError(label.fontSharedMaterial.shader),
                    "Gate label shader error: " + label.name);
                Require(!string.IsNullOrWhiteSpace(label.text), "Missing gate label.");
            }
            Require(course.LiveSceneryTiles == 28 && course.StreamingReady, "Finite panorama not fully ready.");
            var waterQuery = typeof(AlpineEndlessRoad).GetMethod("TougeWater", BindingFlags.NonPublic | BindingFlags.Instance);
            AlpineLandscape.Water Water(double x, double z) =>
                (AlpineLandscape.Water)waterQuery.Invoke(course, new object[] { x, z });
            Require(Water(-900, 0).shoreDistance > 0 && Water(900, 0).shoreDistance > 0,
                "The road is still on a lake-surrounded island instead of a mainland slope.");
            Require(Water(0, 1300).shoreDistance < -100, "Main lake basin is missing.");
            Require(Vector2.Distance(Water(0, 1300).streamUV, Water(100, 1300).streamUV) > 90,
                "Water stream UVs are constant, so Alpine's surface cannot ripple normally.");
            var heightQuery = typeof(AlpineEndlessRoad).GetMethod("TougeGroundHeight", BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (double x in new[] { -900d, 0, 900 })
            {
                double low = 1500, high = 2800;
                for (int iteration = 0; iteration < 18; iteration++)
                {
                    double middle = (low + high) * .5;
                    if (Water(x, middle).shoreDistance < 0) low = middle; else high = middle;
                }
                float shoreHeight = (float)heightQuery.Invoke(course, new object[] { x, high + 1 });
                Require(shoreHeight < 40, "Far hills form a vertical wall at the lake edge instead of a continuous shore.");
            }
            Require(!course.GetComponentsInChildren<Transform>().Any(t => t.name.Contains("Snow Capped")),
                "Rejected snow-peak background is still being generated.");
            var camera = Camera.main;
            int vistas = 0, probes = 0, vistaPositions = 0, positions = 0;
            var sightlines = new System.Text.StringBuilder();
            for (double d = 7; d < course.FinishDistance; d += 90)
            {
                bool openVista = false;
                positions++;
                var s = course.SampleAtDistance(d);
                course.driver.transform.SetPositionAndRotation(s.position + Vector3.up * .35f,
                    Quaternion.LookRotation(s.forward));
                Physics.SyncTransforms();
                camera.GetComponent<RacingChaseCamera>().SetTarget(course.driver);
                camera.GetComponent<RacingChaseCamera>().SnapToTarget();
                Vector3 eye = camera.transform.position;
                foreach (float x in new[] { -1400f, -900f, -450f, 0, 450f, 900f, 1400f })
                    foreach (float z in new[] { 1000f, 1350f, 1700f, 1950f })
                {
                    if (Water(x, z).shoreDistance > -20) continue;
                    Vector3 lake = new Vector3(x, 35.1f, z);
                    Vector3 viewport = camera.WorldToViewportPoint(lake);
                    if (viewport.z <= 0 || viewport.x < .03f || viewport.x > .97f ||
                        viewport.y < .03f || viewport.y > .97f) continue;
                    probes++;
                    Vector3 ray = lake - eye;
                    var hit = Physics.RaycastAll(eye, ray.normalized, ray.magnitude, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => !h.collider.attachedRigidbody).OrderBy(h => h.distance).FirstOrDefault();
                    if (!hit.collider) { vistas++; openVista = true; }
                    else sightlines.AppendLine(d + " blocked by " + hit.collider.name + " at " + hit.distance + "m.");
                }
                if (openVista) vistaPositions++;
            }
            File.WriteAllText("TougeSightlines.txt", sightlines.ToString());
            Directory.CreateDirectory("Captures");
            foreach (double d in new[] { 7d, 50d, 95d, 160d, 280d, 500d, 900d, course.FinishDistance - 12 })
            {
                var s = course.SampleAtDistance(d);
                course.driver.transform.SetPositionAndRotation(s.position + Vector3.up * .35f,
                    Quaternion.LookRotation(s.forward));
                camera.GetComponent<RacingChaseCamera>().SetTarget(course.driver);
                camera.GetComponent<RacingChaseCamera>().SnapToTarget();
                Capture(camera, "Captures/Touge-" + (int)d + ".png");
            }
            camera.GetComponent<RacingChaseCamera>().enabled = false;
            camera.transform.position = new Vector3(-125, 265, -65);
            camera.transform.LookAt(new Vector3(0, 140, 400));
            Capture(camera, "Captures/Touge-overview.png");
            camera.transform.position = new Vector3(-65, 215, -35);
            camera.transform.LookAt(new Vector3(80, 145, 310));
            Capture(camera, "Captures/Touge-reference-panorama.png");
            // A one-sided mountainside naturally faces uphill in some corners.
            // Count actual close-camera frustum views, not rays from a raised
            // 3.5m observer to points that might not even be on the water.
            Require(vistaPositions >= positions * .4f,
                "Lake not visible often enough from the actual close camera: " + vistaPositions + "/" + positions);
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            Require(menu.tougeButton && menu.tougeButton.onClick.GetPersistentMethodName(0) ==
                "PlayTougeDownhill", "Menu route missing.");
            Require(menu.alpineButton.navigation.selectOnDown == menu.tougeButton &&
                menu.tougeButton.navigation.selectOnDown == menu.desertButton, "Menu navigation missing.");
            File.WriteAllText("TougeAuthoringResult.txt", "PASS: " + rays +
                " centre/left/right collision rays over the entire finite route; no terrain covers asphalt; " +
                "11 garage cars; exact narrow Alpine asphalt/material/water; no snow peaks; " +
                vistaPositions + "/" + positions + " actual close-camera poses with visible lake; " +
                vistas + "/" + probes + " clear in-frustum water probes; captures.");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { File.WriteAllText("TougeAuthoringResult.txt", e.ToString()); Debug.LogException(e); EditorApplication.Exit(1); }
    }

    private static void ValidateLayout()
    {
        var p = new AlpineRoadPath(61423, false, true);
        int count = p.Samples.Count, reversals = 0;
        double length = p.Length;
        p.EnsureAhead(1000000); p.AppendCell(); p.TrimBefore(1000000);
        Require(p.Samples.Count == count && p.Length == length, "Finite path grew or was trimmed.");
        float longest = 0, straight = 0, lowGrade = 1, highGrade = 0, separation = float.MaxValue;
        int direction = 1;
        for (int i = 1; i < count; i++)
        {
            var a = p.Samples[i - 1]; var b = p.Samples[i];
            Vector3 delta = b.position - a.position;
            float horizontal = new Vector2(delta.x, delta.z).magnitude;
            float grade = -delta.y / horizontal;
            lowGrade = Mathf.Min(lowGrade, grade); highGrade = Mathf.Max(highGrade, grade);
            straight = Vector3.Angle(a.forward, b.forward) / horizontal < .2f ? straight + horizontal : 0;
            longest = Mathf.Max(longest, straight);
            if (b.forward.x * direction < -.8f) { direction *= -1; reversals++; }
            if (i % 4 == 0)
                for (int j = 0; j < i - 24; j += 4)
                    separation = Mathf.Min(separation, new Vector2(b.position.x - p.Samples[j].position.x,
                        b.position.z - p.Samples[j].position.z).magnitude);
        }
        Require(lowGrade > .035f && highGrade < .075f, "Not continuously downhill.");
        var majorBends = new System.Collections.Generic.List<(double distance, Vector3 position, float sweep)>();
        float minX = p.Samples.Min(s => s.position.x), maxX = p.Samples.Max(s => s.position.x);
        int runStart = 0, turnSign = 0;
        float turnSum = 0;
        for (int i = 1; i < count; i++)
        {
            float yaw = Vector3.SignedAngle(p.Samples[i - 1].forward, p.Samples[i].forward, Vector3.up);
            int sign = yaw > .015f ? 1 : yaw < -.015f ? -1 : 0;
            if (sign == 0) continue;
            if (turnSign != 0 && sign != turnSign)
            {
                RecordBend(i - 1);
                runStart = i - 1; turnSum = 0;
            }
            turnSign = sign; turnSum += Mathf.Abs(yaw);
        }
        RecordBend(count - 1);
        int centralBends = majorBends.Count(b => b.position.x > Mathf.Lerp(minX, maxX, .20f) &&
            b.position.x < Mathf.Lerp(minX, maxX, .80f));
        double longestBetween = 0;
        for (int i = 1; i < majorBends.Count; i++)
            longestBetween = Math.Max(longestBetween, majorBends[i].distance - majorBends[i - 1].distance);
        Require(majorBends.Count >= 27, "Missing sustained drift corners throughout the route: " + majorBends.Count);
        Require(centralBends >= 16, "Major corners are still concentrated at the outside edges: " + centralBends);
        Require(longestBetween < 95, "Too much travel between sustained drift corners: " + longestBetween);
        Require(longest < 5, "Straight transfer too long: " + longest);
        Require(separation > 11, "Self-intersection or insufficient road clearance: " + separation);
        var endless = new AlpineRoadPath(61423);
        endless.EnsureAhead(1000);
        int before = endless.Samples.Count; endless.EnsureAhead(2200);
        Require(endless.Samples.Count > before && !endless.IsFinite, "Alpine endless regressed.");
        CaptureRoadPlan(p, "Captures/Touge-road-layout.png", false);
        CaptureRoadPlan(p, "Captures/Touge-central-corners.png", true);
        File.WriteAllText("TougeLayoutResult.txt", string.Format(
            "PASS: {0:F1}m fixed route, {1:F1}m descent; grade {2:P1}-{3:P1}; " +
            "longest low-curvature transfer {4:F2}m; non-adjacent centreline clearance {5:F2}m; " +
            "{6} sustained >=150-degree corners, {7} in the central 60% of the course width; " +
            "maximum distance between major-corner apices {8:F1}m. Finite guards; Alpine remains endless.",
            length, p.Samples[0].position.y - p.Samples[count - 1].position.y,
            lowGrade, highGrade, longest, separation, majorBends.Count, centralBends, longestBetween));

        void RecordBend(int end)
        {
            if (turnSum < 150) return;
            int mid = (runStart + end) / 2;
            majorBends.Add((p.Samples[mid].distance, p.Samples[mid].position, turnSum));
        }
    }

    // A geometry-only plan of the ACTUAL sampled road, not a scenery render.
    private static void CaptureRoadPlan(AlpineRoadPath path, string file, bool detail)
    {
        Directory.CreateDirectory("Captures");
        const int width = 900, height = 1400;
        var samples = path.Samples;
        float minX = samples.Min(s => s.position.x) - 10, maxX = samples.Max(s => s.position.x) + 10;
        float minZ = samples.Min(s => s.position.z) - 10;
        float maxZ = detail ? minZ + 190 : samples.Max(s => s.position.z) + 10;
        float scale = Mathf.Min((width - 40) / (maxX - minX), (height - 40) / (maxZ - minZ));
        float left = (width - (maxX - minX) * scale) * .5f;
        float bottom = (height - (maxZ - minZ) * scale) * .5f;
        var pixels = Enumerable.Repeat(new Color32(24, 32, 36, 255), width * height).ToArray();
        foreach (bool outline in new[] { true, false })
            for (int i = 1; i < samples.Count; i++)
            {
                Vector3 a3 = samples[i - 1].position, b3 = samples[i].position;
                if (a3.z > maxZ + 5 && b3.z > maxZ + 5) continue;
                Vector2 a = new Vector2(left + (a3.x - minX) * scale, bottom + (maxZ - a3.z) * scale);
                Vector2 b = new Vector2(left + (b3.x - minX) * scale, bottom + (maxZ - b3.z) * scale);
                float r = (outline ? 2.65f : 2.4f) * scale;
                Vector2 ab = b - a;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r));
                int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r));
                int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new Vector2(x + .5f, y + .5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(.0001f, ab.sqrMagnitude));
                        if ((p - a - ab * t).sqrMagnitude <= r * r)
                            pixels[y * width + x] = outline ? new Color32(225, 225, 207, 255) :
                                new Color32(69, 76, 83, 255);
                    }
            }
        var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
        image.SetPixels32(pixels); image.Apply();
        File.WriteAllBytes(file, image.EncodeToPNG());
        Object.DestroyImmediate(image);
    }

    private static void Capture(Camera camera, string path)
    {
        var rt = new RenderTexture(1440, 810, 24);
        var previous = RenderTexture.active;
        camera.targetTexture = rt;
        camera.Render(); camera.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(1440, 810, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1440, 810), 0, 0); image.Apply();
        Require(image.GetPixels32().Count(p => p.r > 220 && p.g < 30 && p.b > 220) < 16,
            "Error-shader magenta in " + path);
        File.WriteAllBytes(path, image.EncodeToPNG());
        camera.targetTexture = null; RenderTexture.active = previous;
        Object.DestroyImmediate(image); rt.Release(); Object.DestroyImmediate(rt);
    }

    private static int stage, waits, checkpoint;
    private static double deadline;
    private static TougeDownhillRun run;
    public static void Runtime()
    {
        Require(File.ReadAllText("ProjectSettings/AudioManager.asset").Contains("m_DisableAudio: 1"), "Audio must be disabled.");
        PlayerSettings.companyName = "Chasing Horizon Touge Validation";
        PlayerSettings.runInBackground = true;
        GarageChoice.Equip(GarageCar.Skyline);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool("TougeValidation", true);
        EditorApplication.isPlaying = true;
    }
    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool("TougeValidation", false)) return;
        deadline = EditorApplication.timeSinceStartup + 360;
        stage = -1; waits = checkpoint = 0;
        EditorApplication.update += Tick;
    }
    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        AudioListener.pause = true; AudioListener.volume = 0;
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Runtime timeout, stage " + stage +
                ", scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name +
                ", loading=" + TrackSceneLoader.IsLoading + ", run=" + (bool)run);
            if (stage == -1)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                if (!menu || ++waits < 10) return;
                Require(Application.CanStreamedLevelBeLoaded("Touge Downhill"), "Touge scene missing from test build settings.");
                menu.Play(); menu.tougeButton.onClick.Invoke();
                Require(TrackSceneLoader.IsLoading, "Menu did not begin Touge loading.");
                stage = waits = 0; return;
            }
            if (!run) run = Object.FindAnyObjectByType<TougeDownhillRun>();
            if (!run) return;
            var course = run.GetComponent<AlpineEndlessRoad>();
            if (!course.StartupReady || TrackSceneLoader.IsLoading) return;
            if (stage == 0)
            {
                if (++waits < 100) return;
                Require(course.driver.name.Contains("Skyline"), "Selected garage car not active.");
                Require(course.driver.enabled && !course.driver.Body.isKinematic, "Driver still held.");
                Require(course.driver.GroundedFraction >= .5f, "Spawn is not grounded.");
                Require(course.GetComponentsInChildren<Canvas>(true).Length == 0, "Timer/progress HUD exists at spawn.");
                // A finish teleport without the ordered checkpoints must not win.
                Place(course, course.FinishDistance - 1);
                stage = 1; waits = 0; return;
            }
            if (++waits < 3) return;
            waits = 0;
            if (stage == 1) { Place(course, course.FinishDistance + 1); stage = 2; return; }
            if (stage == 2)
            {
                Require(!run.Finished, "Shortcut completed the course.");
                run.RestartRun();
                Place(course, 17); stage = 3; return;
            }
            if (stage == 3) { Place(course, 19); stage = 4; return; }
            if (stage == 4)
            {
                Require(run.Running, "Summit start line did not begin the finite run.");
                double d = 18 + (checkpoint + 1) * 160;
                if (d >= course.FinishDistance - 25) { Place(course, course.FinishDistance - 1); stage = 7; return; }
                Place(course, d - 1); stage = 5; return;
            }
            if (stage == 5) { Place(course, 18 + (checkpoint + 1) * 160 + 1); stage = 6; return; }
            if (stage == 6)
            {
                Require(run.CheckpointsPassed == ++checkpoint, "Ordered checkpoint failed: " + checkpoint);
                stage = 4; return;
            }
            if (stage == 7) { Place(course, course.FinishDistance + 1); stage = 8; return; }
            if (stage == 8)
            {
                Require(run.Finished && !run.Running && course.driver.enabled && !course.driver.Body.isKinematic,
                    "Finish must complete without freezing the driver.");
                Require(course.GetComponentsInChildren<Canvas>(true).Length == 0, "Timer/progress/result HUD still exists.");
                run.RestartRun();
                Require(!run.Finished && !run.Running &&
                    run.CheckpointsPassed == 0 && course.driver.enabled && !course.driver.Body.isKinematic, "Restart failed.");
                Require(Vector3.Distance(course.driver.Body.position, course.SampleAtDistance(7).position) < 2, "Restart spawn wrong.");
                File.WriteAllText("TougeRuntimeResult.txt", "PASS: menu loading/progress, equipped Skyline, grounded summit spawn, " +
                    "shortcut rejection, start crossing, ordered checkpoints, finish without a freeze or timer HUD, restart.");
                SessionState.SetBool("TougeValidation", false);
                EditorApplication.isPlaying = false; EditorApplication.Exit(0);
            }
        }
        catch (Exception e)
        {
            File.WriteAllText("TougeRuntimeResult.txt", e.ToString()); Debug.LogException(e);
            SessionState.SetBool("TougeValidation", false); EditorApplication.isPlaying = false; EditorApplication.Exit(1);
        }
    }
    private static void Place(AlpineEndlessRoad course, double distance)
    {
        var s = course.SampleAtDistance(distance);
        course.driver.SetRecoveryPose(s.position, Quaternion.LookRotation(s.forward));
        course.driver.ResetCar();
        Physics.SyncTransforms();
    }
}
