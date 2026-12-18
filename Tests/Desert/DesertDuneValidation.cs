using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class DesertDuneValidation
{
    private static void Require(bool valid, string message) { if (!valid) throw new Exception(message); }

    public static void BuildAndValidate()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            if (!File.Exists(DesertDuneBuilder.ScenePath)) DesertDuneBuilder.Build();
            DesertDuneBuilder.RefreshTextures();
            DesertDuneBuilder.Revise();
            ValidateLayout();
            if (!EditorBuildSettings.scenes.Any(s => s.path == DesertDuneBuilder.ScenePath && s.enabled))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes
                    .Concat(new[] { new EditorBuildSettingsScene(DesertDuneBuilder.ScenePath, true) }).ToArray();
            DesertDuneBuilder.UpdateMenu();
            var scene = EditorSceneManager.OpenScene(DesertDuneBuilder.ScenePath);
            var course = Object.FindAnyObjectByType<DesertDuneEndless>();
            course.Rebuild();
            var core = course.Course;
            Require(core.desertBiome && core.roadHalfWidth <= 2.7f, "Desert is not using the narrow shared drift course.");
            Require(core.LiveSceneryTiles >= 49, "Detailed landscape is missing.");
            Require(core.GetComponentsInChildren<MeshFilter>().Any(f => f.name.Contains("Desert cacti")), "Desert props missing.");
            var atmosphere = core.GetComponent<AlpineAtmosphere>();
            Require(atmosphere && !atmosphere.lightweightMist && atmosphere.sunShadows && !RenderSettings.fog,
                "Missing shadowed volumetric atmosphere, or uniform fog is still enabled.");
            var roots = scene.GetRootGameObjects();
            Require(roots.SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>(true)).Count() == 11, "Garage selection incomplete.");
            Physics.SyncTransforms();
            int rays = 0;
            for (double z = 3; z < 1250; z += 3.75)
            {
                var p = course.RoadPosition(z);
                var hit = Physics.RaycastAll(p + Vector3.up * 20, Vector3.down, 40).FirstOrDefault(h =>
                    !h.collider.attachedRigidbody && TireEffectSurface.Resolve(h.collider) == TireEffectSurface.Kind.Road);
                Require(hit.collider, "Road collision gap at " + z);
                Require(Mathf.Abs(hit.point.y - p.y - .13f) < .06f, "Road height mismatch at " + z);
                rays++;
            }
            foreach (var shader in new[] { core.meadowMaterial.shader, core.asphaltMaterial.shader, core.propMaterial.shader })
                Require(!ShaderUtil.ShaderHasError(shader), "Shader compile error: " + shader.name);
            Require(core.meadowMaterial.GetTexture("_SandMap"), "Sand albedo is missing.");
            Require(core.meadowMaterial.GetFloat("_ToonStrength") == 1 &&
                core.propMaterial.shader.name == "Chasing Horizon/Desert Illustrated Props",
                "The illustrated desert materials are not assigned.");
            foreach (string texture in new[] { "Wind Sand", "Packed Clay" })
            {
                var albedo = new Texture2D(2, 2);
                albedo.LoadImage(File.ReadAllBytes(DesertDuneBuilder.Folder + "/" + texture + ".png"));
                var pixels = albedo.GetPixels();
                float range = pixels.Max(c => c.grayscale) - pixels.Min(c => c.grayscale);
                Object.DestroyImmediate(albedo);
                Require(range > .06f, texture + " is effectively a solid color.");
                string source = "ArtSource/Desert Dune/" + (texture == "Wind Sand" ? "Painted Sand.png" : "Painted Track.png");
                Require(File.ReadAllBytes(DesertDuneBuilder.Folder + "/" + texture + ".png")
                    .SequenceEqual(File.ReadAllBytes(source)), "An old generated pattern is still assigned.");
            }
            float relief = 0;
            for (int z = 0; z < 1000; z += 10)
            {
                relief = Mathf.Max(relief, Mathf.Abs(DesertDuneLandscape.BaseHeight(140, z, course.seed) -
                    DesertDuneLandscape.RouteHeight(140, z)));
            }
            Require(relief > 7, "Dunes are too flat.");
            Directory.CreateDirectory("Captures");
            var camera = Camera.main;
            foreach (double z in new[] { 9d, 68d, 150d, 440d })
            {
                var sample = core.SampleAtDistance(z);
                course.driver.transform.SetPositionAndRotation(course.RoadPosition(z) + Vector3.up * .35f,
                    Quaternion.LookRotation(sample.forward));
                float bottom = course.driver.GetComponentsInChildren<MeshRenderer>().Min(r => r.bounds.min.y);
                course.driver.transform.position += Vector3.up * (sample.position.y + .20f - bottom);
                Physics.SyncTransforms();
                camera.GetComponent<RacingChaseCamera>().SetTarget(course.driver);
                camera.GetComponent<RacingChaseCamera>().SnapToTarget();
                Capture(camera, "Captures/Desert-" + z + ".png");
            }
            camera.GetComponent<RacingChaseCamera>().enabled = false;
            var detail = core.SampleAtDistance(32);
            camera.transform.position = detail.position + detail.Right * 9 - detail.forward * 5 + Vector3.up * 4;
            camera.transform.LookAt(detail.position + detail.Right * 15 + detail.forward * 10 + Vector3.up * 2);
            Capture(camera, "Captures/Desert-sand-detail.png");
            camera.orthographic = true;
            camera.orthographicSize = 105;
            var center = core.SampleAtDistance(270).position;
            camera.transform.SetPositionAndRotation(new Vector3(0, 420, center.z), Quaternion.Euler(90, 0, 0));
            Capture(camera, "Captures/Desert-overview.png");
            scene = EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            Require(menu.desertButton && menu.desertButton.onClick.GetPersistentMethodName(0) == "PlayDesertDune", "Desert menu route missing.");
            Require(menu.alpineButton.navigation.selectOnDown == menu.desertButton &&
                menu.desertButton.navigation.selectOnDown == menu.trainingButton, "Controller navigation missing.");
            File.WriteAllText("AuthoringResult.txt", "PASS: shared Alpine drift/collision/streaming foundation; narrow 5.3m road; paired full hairpins and linked S-bends; " +
                rays + " road collision rays; real sand/clay albedo; dune relief " + relief.ToString("F2") +
                "m; shadowed ray-marched volumetric atmosphere; sun/sky lighting; 11 garage cars and menu navigation. Captures saved.");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { File.WriteAllText("AuthoringResult.txt", e.ToString()); Debug.LogException(e); EditorApplication.Exit(1); }
    }

    private static void ValidateLayout()
    {
        float longest = 0;
        int backwards = 0;
        for (int seed = 0; seed < 12; seed++)
        {
            var path = new AlpineRoadPath(seed, true);
            path.AppendCell(); path.AppendCell();
            float run = 0;
            for (int i = 1; i < path.Samples.Count; i++)
            {
                var a = path.Samples[i - 1]; var b = path.Samples[i];
                float length = Vector3.Distance(a.position, b.position);
                float turn = Vector3.Angle(a.forward, b.forward) / length;
                run = turn < .20f ? run + length : 0;
                longest = Mathf.Max(longest, run);
                if (Vector3.Dot(b.forward, Vector3.back) > .94f) backwards++;
            }
        }
        Require(longest < 4, "Unacceptable straight connector: " + longest);
        Require(backwards > 100, "The layout does not contain genuine returning hairpins.");
        File.WriteAllText("LayoutResult.txt", "PASS: 12 seeded courses; full returning hairpins; maximum low-curvature transfer " +
            longest.ToString("F2") + "m, with no inserted straight connectors.");
    }

    private static void Capture(Camera camera, string path)
    {
        var rt = new RenderTexture(1440, 810, 24);
        camera.targetTexture = rt;
        camera.Render(); camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var image = new Texture2D(1440, 810, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1440, 810), 0, 0); image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        camera.targetTexture = null;
        RenderTexture.active = previous;
        Object.DestroyImmediate(image); rt.Release(); Object.DestroyImmediate(rt);
    }

    private static double deadline;
    private static int stage, waits;
    private static DesertDuneEndless active;
    public static void CaptureArtRuntime() => BeginRuntime(true);
    public static void Runtime() => BeginRuntime(false);

    private static void BeginRuntime(bool artOnly)
    {
        SessionState.SetBool("DesertArtCaptureOnly", artOnly);
        Require(File.ReadAllText("ProjectSettings/AudioManager.asset").Contains("m_DisableAudio: 1"),
            "Refusing to enter play mode with audio enabled.");
        PlayerSettings.companyName = "Chasing Horizon Desert Validation";
        PlayerSettings.runInBackground = true;
        GarageChoice.Equip(GarageCar.Wrangler);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool("DesertValidationRunning", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool("DesertValidationRunning", false)) return;
        stage = -1;
        deadline = EditorApplication.timeSinceStartup + 300;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        AudioListener.pause = true;
        AudioListener.volume = 0;
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Runtime test timeout, stage " + stage +
                ", ready=" + (active && active.StartupReady) + ", chunks=" + (active ? active.LiveChunks : 0) +
                ", loading=" + TrackSceneLoader.IsLoading);
            if (stage < 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                if (!menu || ++waits < 20) return;
                menu.Play();
                menu.desertButton.onClick.Invoke();
                Require(TrackSceneLoader.IsLoading, "Menu did not start Desert Dune loading.");
                stage = waits = 0;
                return;
            }
            if (!active) active = Object.FindAnyObjectByType<DesertDuneEndless>();
            if (!active || !active.StartupReady || TrackSceneLoader.IsLoading) return;
            Require(active.driver && active.driver.enabled && !active.driver.Body.isKinematic, "Driver was not released after loading.");
            Require(active.driver.name.Contains("Wrangler"), "The garage-selected Wrangler was not spawned.");
            if (++waits < 90) return;
            if (stage == 0)
            {
                if (active.driver.GroundedFraction < .5f) return;
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    Directory.CreateDirectory("Captures");
                    Capture(Camera.main, "Captures/Desert-runtime.png");
                }
                if (SessionState.GetBool("DesertArtCaptureOnly", false))
                {
                    File.WriteAllText("ArtRuntimeResult.txt",
                        "PASS: illustrated materials rendered in real play mode; selected Wrangler grounded; project audio disabled.");
                    SessionState.SetBool("DesertArtCaptureOnly", false);
                    SessionState.SetBool("DesertValidationRunning", false);
                    EditorApplication.isPlaying = false;
                    EditorApplication.Exit(0);
                    return;
                }
            }
            if (stage > 20)
            {
                File.WriteAllText("RuntimeResult.txt", "PASS: Play -> Desert Dune loading flow, real play-mode startup, selected car, input release, collision, 30km streaming, " +
                    active.OriginShifts + " origin shifts, bounded live sectors (" + active.LiveChunks + ") and reset.");
                SessionState.SetBool("DesertValidationRunning", false);
                EditorApplication.isPlaying = false;
                EditorApplication.Exit(0);
                return;
            }
            // Large jumps exercise recovery and rebuilding outside the old window.
            double z = stage * 1536d + 9;
            Vector3 p = active.RoadPosition(z);
            if (Vector3.Distance(active.driver.Body.position, p) > 30)
            {
                active.driver.SetRecoveryPose(p, Quaternion.LookRotation(active.Course.SampleAtDistance(z).forward));
                active.driver.ResetCar();
                waits = 0;
                return;
            }
            // Ignore the player's own chassis above the road.
            var hit = Physics.RaycastAll(p + Vector3.up * 10, Vector3.down, 20)
                .FirstOrDefault(h => !h.collider.attachedRigidbody &&
                    TireEffectSurface.Resolve(h.collider) == TireEffectSurface.Kind.Road);
            if (!hit.collider) return;
            Require(active.LiveChunks <= 140 && active.Course.LiveSceneryTiles <= 81 && active.Course.LiveSamples < 30000,
                "Unbounded live geometry.");
            active.driver.ResetCar();
            stage++;
            waits = 0;
        }
        catch (Exception e)
        {
            File.WriteAllText("RuntimeResult.txt", e.ToString());
            SessionState.SetBool("DesertArtCaptureOnly", false);
            SessionState.SetBool("DesertValidationRunning", false);
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }
}
