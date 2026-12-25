using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run with -executeMethod TougeWeatherValidation.Run in the isolated
// PrepareValidation.ps1 project, with graphics enabled.
public static class TougeWeatherValidation
{
    private const string Key = "TougeWeatherValidation";
    private static double deadline;
    private static int stage;
    private static float initialSun, initialMist, initialShadow;
    private static Color ambient;
    private static int frame;
    private static float sprayStart;
    private static int slideFrames;
    private static bool error;

    public static void Run()
    {
        PlayerSettings.companyName = "Chasing Horizon Touge Validation";
        PlayerSettings.runInBackground = true;
        EditorSceneManager.OpenScene(TougeDownhillBuilder.ScenePath);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Key, false)) return;
        deadline = EditorApplication.timeSinceStartup + 300;
        EditorApplication.update += Tick;
        Application.logMessageReceived += (_, stack, type) =>
        {
            // Same Unity 6000.7 batch-mode indexing issue as the garage tests.
            if (type == LogType.Exception && stack.Contains("UnityEditor.Search.SearchDatabase")) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) error = true;
        };
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static bool Slide(ArcadeCarController car)
    {
        if (slideFrames == 0 && car.GroundedFraction < 1) return false;
        if (slideFrames++ < 7)
        {
            car.Body.linearVelocity = car.transform.forward * 13 + car.transform.right * 6;
            return false;
        }
        slideFrames = 0;
        return true;
    }

    private static int SmokeParticles(ArcadeCarController car)
    {
        var root = GameObject.Find("Tire Smoke - " + car.name);
        if (!root) return 0;
        return root.GetComponentsInChildren<ParticleSystem>()
            .Where(p => p.name == "Rolling plume" || p.name == "Fresh tire smoke")
            .Sum(p => p.particleCount);
    }

    private static void ToggleRain(bool value)
    {
        var pause = Object.FindAnyObjectByType<TrackPauseMenu>();
        pause.SendMessage("Pause");
        pause.SendMessage("ShowOptions", true);
        var toggle = pause.GetComponentsInChildren<Toggle>().Single(t => t.name == "Rainy Weather");
        Check(toggle.navigation.selectOnUp.name == "Fullscreen" && toggle.navigation.selectOnDown.name == "BACK",
            "Weather navigation");
        Check(toggle.isOn != value && Time.timeScale == 0, "Option does not reflect the active weather");
        toggle.isOn = value;
        Canvas.ForceUpdateCanvases();
        var label = toggle.GetComponentsInChildren<TMP_Text>().Single(t => t.name.EndsWith("value"));
        Check(label.text == (value ? "ON" : "OFF") && pause.weather.Rainy == value, "Weather option failed");
        Check(!toggle.GetComponentsInChildren<TMP_Text>().Any(t => t.isTextTruncated), "Clipped weather label");
        pause.SendMessage("Resume");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        try
        {
            Check(EditorApplication.timeSinceStartup < deadline, "Timeout in stage " + stage);
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            var course = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if (!course || !course.StartupReady) return;
            var manager = course.GetComponent<WeatherManager>();
            var air = course.GetComponent<AlpineAtmosphere>();
            var sun = RenderSettings.sun;
            var state = Shader.GetGlobalVector("_CHWeather");
            switch (stage)
            {
                case 0:
                    Check(manager && !manager.Rainy && state == Vector4.zero, "Touge should start clear");
                    initialSun = sun.intensity;
                    initialShadow = sun.shadowStrength;
                    initialMist = air.mistDensity;
                    ambient = RenderSettings.ambientEquatorColor;
                    manager.transitionSeconds = 1.5f;
                    manager.soakSeconds = 2;
                    manager.dryingSeconds = 4;
                    Capture(manager.drivingCamera, "Clear");
                    ToggleRain(true);
                    stage++;
                    break;
                case 1:
                    if (state.x <= 0) return;
                    Check(state.x < 1 && sun.intensity < initialSun, "Missing gradual transition");
                    stage++;
                    break;
                case 2:
                    if (state.z < 1) return;
                    Check(air.mistDensity > initialMist && sun.shadowStrength < initialShadow &&
                        RenderSettings.ambientEquatorColor != ambient, "Atmosphere did not change");
                    Check(manager.transform.Find("Camera rain").GetComponent<ParticleSystem>().particleCount > 0,
                        "No rain particles");
                    Capture(manager.drivingCamera, "Rain");
                    // Isolate wheel spray from the short-lived ground splashes.
                    manager.splashesPerSecond = 0;
                    manager.transform.Find("Rain impacts and wheel spray").GetComponent<ParticleSystem>().Clear();
                    Time.captureDeltaTime = .025f;
                    sprayStart = Time.time;
                    course.driver.Body.linearVelocity = course.driver.transform.forward * 14;
                    stage++;
                    break;
                case 3:
                    if (Time.time - sprayStart < .35f) return;
                    Check(manager.transform.Find("Rain impacts and wheel spray").GetComponent<ParticleSystem>().particleCount > 0,
                        "No spray from moving wheels");
                    manager.drivingCamera.GetComponent<RacingChaseCamera>().SnapToTarget();
                    Capture(manager.drivingCamera, "Spray");
                    course.GetComponent<TougeDownhillRun>().RestartRun();
                    stage++;
                    break;
                case 4:
                    if (!Slide(course.driver)) return;
                    var mist = manager.transform.Find("Wet drift mist");
                    Check(mist && mist.GetComponent<ParticleSystem>().particleCount > 0, "No wet drift mist");
                    Check(SmokeParticles(course.driver) == 0, "Dry smoke appeared during a wet drift");
                    Capture(manager.drivingCamera, "WetDrift");
                    course.GetComponent<TougeDownhillRun>().RestartRun();
                    Time.captureDeltaTime = 0;
                    ToggleRain(false);
                    stage++;
                    break;
                case 5:
                    if (state.x > 0) return;
                    Check(state.y == 0 && state.z > 0 && state.z < 1, "Expected a drying interval");
                    Check(sun.intensity == initialSun && sun.shadowStrength == initialShadow &&
                        air.mistDensity == initialMist && RenderSettings.ambientEquatorColor == ambient,
                        "Clear daylight not restored");
                    Capture(manager.drivingCamera, "Drying");
                    stage++;
                    break;
                case 6:
                    if (state.z > 0 || manager.transform.Find("Camera rain")) return;
                    Check(state == Vector4.zero, "Weather left stale globals");
                    Check(!manager.transform.Find("Wet drift mist"), "Mist not released after drying");
                    Time.captureDeltaTime = .025f;
                    stage++;
                    break;
                case 7:
                    if (!Slide(course.driver)) return;
                    Check(SmokeParticles(course.driver) > 0, "Drift smoke did not return after drying");
                    Capture(manager.drivingCamera, "DryDrift");
                    Check(!error, "Unity reported errors");
                    Debug.Log("Touge weather validation passed");
                    Finish(0);
                    break;
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Finish(1);
        }
    }

    private static void Capture(Camera camera, string name)
    {
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var previous = RenderTexture.active;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        Directory.CreateDirectory("Captures");
        File.WriteAllBytes("Captures/Weather-" + name + ".png", image.EncodeToPNG());
        camera.targetTexture = null;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);
        var pixels = image.GetPixels32();
        Object.DestroyImmediate(image);
        Check(!pixels.Any(p => p.r > 230 && p.g < 20 && p.b > 230), "Error shader in " + name);
    }

    private static void Finish(int code)
    {
        Time.captureDeltaTime = 0;
        EditorApplication.update -= Tick;
        SessionState.SetBool(Key, false);
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}
