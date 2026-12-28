using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run with -executeMethod TougeWeatherValidation.Run in the isolated
// PrepareValidation.ps1 project, with graphics enabled.
public static class TougeWeatherValidation
{
    private const string SessionKey = "TougeWeatherValidation";
    private static double deadline;
    private static int stage;
    private static float initialSun, initialMist, initialShadow;
    private static Color ambient;
    private static Quaternion sunRotation;
    private static int frame;
    private static float sprayStart;
    private static float rearRate;
    private static readonly ParticleSystem.Particle[] drops = new ParticleSystem.Particle[7500];
    private static uint trackedDrop;
    private static Vector3 previousDrop, previousEye;
    private static float peakSpeed, peakParallax;
    private static Keyboard keyboard;
    private static KeyboardState keys;
    private static int turnFrames, driftFrames;
    private static bool error;

    public static void Run()
    {
        PlayerSettings.companyName = "Chasing Horizon Touge Validation";
        PlayerSettings.runInBackground = true;
        EditorSceneManager.OpenScene(TougeDownhillBuilder.ScenePath);
        SessionState.SetBool(SessionKey, true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(SessionKey, false)) return;
        ShaderUtil.allowAsyncCompilation = false;
        InputSystem.settings = Object.Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.onBeforeUpdate += FeedInput;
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

    private static void FeedInput()
    {
        if (Application.isPlaying && InputState.currentUpdateType == InputUpdateType.Dynamic)
            InputSystem.QueueStateEvent(keyboard, keys);
    }

    private static bool Slide(ArcadeCarController car, WeatherManager manager)
    {
        if (turnFrames == 0)
        {
            if (car.GroundedFraction < 1) return false;
            car.Body.linearVelocity = car.transform.forward * 12;
            keys = new KeyboardState(Key.W, Key.A);
        }
        // Turn at full lock first, then tap the handbrake to enter a real drift.
        if (++turnFrames <= 11)
        {
            var mist = manager.transform.Find("Wet drift mist");
            Check(!mist || mist.GetComponent<ParticleSystem>().particleCount == 0,
                "Mist appeared in a normal turn");
            if (turnFrames == 11)
            {
                Check(car.SteeringInput < -.9f && !car.IsArcadeDrifting, "Failed to exercise normal steering");
                keys = new KeyboardState(Key.W, Key.A, Key.Space);
            }
            return false;
        }
        if (turnFrames == 14) keys = new KeyboardState(Key.W, Key.A);
        Check(turnFrames < 55, $"Drift entry failed: angle {car.SlipAngle:F1}, speed {car.SpeedKmh:F1}");
        if (!car.IsArcadeDrifting || ++driftFrames < 9) return false;
        Debug.Log($"Turn and drift: angle {car.SlipAngle:F1}, speed {car.SpeedKmh:F1} km/h");
        turnFrames = driftFrames = 0;
        keys = default;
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

    private static void TrackRain(WeatherManager manager, bool start)
    {
        // Track a long-lived streak relative to the rendered camera. A fast
        // launch should not displace it by the full distance driven per frame.
        var rain = manager.transform.Find("Camera rain").GetComponent<ParticleSystem>();
        Vector3 eye = manager.drivingCamera.transform.position;
        int count = rain.GetParticles(drops);
        int index = Array.FindIndex(drops, 0, count, p =>
            start ? p.remainingLifetime > .56f : p.randomSeed == trackedDrop);
        Check(index >= 0, "Lost a live rain streak during acceleration");
        var drop = drops[index];
        Vector3 position = rain.main.simulationSpace == ParticleSystemSimulationSpace.World
            ? drop.position : rain.transform.TransformPoint(drop.position);
        Vector3 relative = position - eye;
        if (!start)
        {
            float speed = Vector3.Distance(eye, previousEye) / Time.deltaTime;
            float parallax = Vector3.ProjectOnPlane(relative - previousDrop, Vector3.up).magnitude / Time.deltaTime;
            peakSpeed = Mathf.Max(peakSpeed, speed);
            peakParallax = Mathf.Max(peakParallax, parallax);
        }
        trackedDrop = drop.randomSeed;
        previousDrop = relative;
        previousEye = eye;
    }

    private static void CheckFrontMist(WeatherManager manager, Transform car)
    {
        var mist = manager.transform.Find("Wet drift mist");
        Check(mist, "Front tires did not emit mist");
        int count = mist.GetComponent<ParticleSystem>().GetParticles(drops);
        float leftAge = float.MaxValue, rightAge = float.MaxValue;
        float freshZ = 0, oldZ = 0;
        int fresh = 0, old = 0;
        for (int i = 0; i < count; i++)
        {
            Vector3 local = car.InverseTransformDirection(drops[i].position - car.position);
            float age = drops[i].startLifetime - drops[i].remainingLifetime;
            if (local.x < -.4f) leftAge = Mathf.Min(leftAge, age);
            if (local.x > .4f) rightAge = Mathf.Min(rightAge, age);
            if (age < .06f) { freshZ += local.z; fresh++; }
            if (age > .14f) { oldZ += local.z; old++; }
        }
        Check(leftAge < .1f && rightAge < .1f, "Missing fresh front mist on one side");
        Check(fresh > 0 && old > 0, "Front mist did not form a continuous trail");
        float trail = freshZ / fresh - oldZ / old;
        Debug.Log($"Front mist: older wisps trail fresh ones by {trail:F2} m");
        Check(trail > .55f, "Front mist stays pinned to the wheels");
        // Ground impacts are disabled and rear spray travels backwards.
        var spray = manager.transform.Find("Rain impacts and wheel spray").GetComponent<ParticleSystem>();
        count = spray.GetParticles(drops);
        for (int i = 0; i < count; i++)
            Check(car.InverseTransformPoint(drops[i].position).z < 0, "Droplet emitted at the front axle");
        var camera = manager.drivingCamera;
        var position = camera.transform.position;
        var rotation = camera.transform.rotation;
        camera.transform.position = car.position - car.right * 3.4f + Vector3.up * 1.65f - car.forward * 1.4f;
        camera.transform.LookAt(car.position + car.forward * .35f);
        Capture(camera, "FrontMist");
        camera.transform.SetPositionAndRotation(position, rotation);
    }

    private static void ToggleWeather(bool value, bool night = false)
    {
        var pause = Object.FindAnyObjectByType<TrackPauseMenu>();
        pause.SendMessage("Pause");
        pause.GetComponentsInChildren<Button>().Single(t => t.name == "Weather").onClick.Invoke();
        var toggle = pause.GetComponentsInChildren<Button>().Single(t => t.name == (night ? "Night" : "Rain"));
        Check(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.name == "Rain", "Weather navigation");
        Check((night ? pause.weather.NightMode : pause.weather.Rainy) != value && Time.timeScale == 0,
            "Option does not reflect the active weather");
        toggle.onClick.Invoke();
        Canvas.ForceUpdateCanvases();
        var label = toggle.GetComponentsInChildren<TMP_Text>().Single(t => t.text == (value ? "ON" : "OFF"));
        Check(label.color == Color.white && (night ? pause.weather.NightMode : pause.weather.Rainy) == value,
            "Weather option failed");
        Check(!toggle.GetComponentsInChildren<TMP_Text>().Any(t => t.isTextTruncated), "Clipped weather label");
        pause.SendMessage("Resume");
    }

    private static void CheckVergeBeam(WeatherManager manager)
    {
        var camera = manager.drivingCamera;
        var rig = manager.transform.Find("Night illumination");
        var pole = rig.GetComponentsInChildren<MeshRenderer>().Where(r => r.transform.parent == rig)
            .OrderBy(r => (r.transform.position-camera.transform.position).sqrMagnitude).First();
        var spot = rig.GetComponentsInChildren<Light>().Where(l => l.enabled)
            .OrderBy(l => (l.transform.position-pole.bounds.max).sqrMagnitude).First().transform;
        // Look squarely across the beam, with the light axis down the centre
        // of a seven-metre-high frame. Compare only the air, not the lit road.
        Vector3 centre = spot.position + spot.forward * 2.45f;
        float distance = 3.5f / Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
        camera.transform.position = centre + pole.transform.right * distance;
        camera.transform.LookAt(centre, -spot.forward);
        manager.SendMessage("LateUpdate");
        var beam = Capture(camera, "VergeLamp");
        var ink = pole.transform.Find("Prop silhouette ink").GetComponent<MeshRenderer>();
        ink.enabled = false;
        var bare = Capture(camera, "VergeLampNoInk");
        ink.enabled = true;
        int inkPixels = 0;
        for (int i = 0; i < beam.Length; i++)
            if (bare[i].b > beam[i].b + 12) inkPixels++;
        Check(inkPixels > 300, $"Missing toon silhouette on verge lamp ({inkPixels} ink pixels)");
        float strength = manager.beamScattering;
        manager.beamScattering = 0;
        manager.SendMessage("LateUpdate");
        var background = Capture(camera, "VergeLampNoMist");
        manager.beamScattering = strength;
        manager.SendMessage("LateUpdate");
        // A missing slice used to leave whole rows identical to the background.
        for (int y = 200; y <= 580; y += 4)
        {
            int difference = 0;
            for (int x = 636; x < 644; x++)
                difference += beam[y*1280+x].r - background[y*1280+x].r;
            Check(difference > 8, $"Gap in roadside beam at row {y}");
        }
    }

    private static void NightViews(WeatherManager manager, AlpineEndlessRoad course)
    {
        Camera camera = manager.drivingCamera;
        var eye = camera.transform.position;
        var rotation = camera.transform.rotation;
        void View(Transform anchor, Vector3 position, Vector3 target, string name)
        {
            camera.transform.position = anchor.TransformPoint(position);
            camera.transform.LookAt(anchor.TransformPoint(target));
            manager.SendMessage("LateUpdate");
            Capture(camera, name);
        }
        View(course.driver.transform, new Vector3(-2,1.3f,5), Vector3.forward, "Headlamps");
        View(course.driver.transform, new Vector3(2,3,-4), Vector3.forward * 8, "Beams");
        CheckVergeBeam(manager);
        View(course.FinishPaddock, new Vector3(0,2,-17), new Vector3(0,3,2), "NightFinish");
        View(course.FinishPaddock, new Vector3(1,4,5), new Vector3(8,2,24), "NightPits");
        View(GameObject.Find("Hillside Chalet").transform, new Vector3(6,3,-12), Vector3.up*2, "NightCabin");
        View(GameObject.Find("Hillside Parking").transform, new Vector3(0,3,12), Vector3.up, "NightParking");
        View(GameObject.Find("Hillside Billboard").transform, new Vector3(0,3,-13), Vector3.up*4, "NightPoster");
        View(GameObject.Find("Hillside Pokhara").transform, new Vector3(0,10,-42), Vector3.up*5, "NightLetters");
        camera.transform.SetPositionAndRotation(eye, rotation);
        manager.SendMessage("LateUpdate");
    }

    private static void CheckReplacement(WeatherManager manager, AlpineEndlessRoad course)
    {
        var driver = course.driver;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
        var vehicle = Object.Instantiate(prefab, driver.transform.TransformPoint(3, 0, 2), driver.transform.rotation);
        try
        {
            vehicle.SetActive(true);
            manager.SendMessage("LateUpdate");
            Check(Shader.GetGlobalInt("_CHHeadlightCount") == 4, "Spawned car did not inherit night");
            course.driver = vehicle.GetComponent<ArcadeCarController>();
            vehicle.transform.Rotate(0, 60, 0);
            manager.SendMessage("LateUpdate");
            var spots = manager.transform.Find("Night illumination").GetComponentsInChildren<Light>();
            Check(spots.Take(2).All(l => vehicle.transform.InverseTransformPoint(l.transform.position).z > 0 &&
                Vector3.Dot(vehicle.transform.forward, l.transform.forward) > .98f), "Headlights did not follow replacement");
        }
        finally
        {
            course.driver = driver;
            vehicle.SetActive(false);
            Object.Destroy(vehicle);
            manager.SendMessage("LateUpdate");
        }
        Check(Shader.GetGlobalInt("_CHHeadlightCount") == 2, "Disabled car left lights behind");
    }

    private static void CheckParkingShade(Camera camera)
    {
        var lot = GameObject.Find("Hillside Parking").transform;
        var display = lot.GetComponentInChildren<TougeParkedCar>();
        var eye = camera.transform.position;
        var rotation = camera.transform.rotation;
        try
        {
            Vector3 centre = display.transform.position;
            camera.transform.position = centre + lot.forward * 4 + lot.right * 1.6f + Vector3.up;
            camera.transform.LookAt(centre);
            var shaded = Capture(camera, "ParkingShade");
            // Only remove the contact contribution. Meshes, sun shadows and
            // screen-space occlusion still render in both frames.
            display.enabled = false;
            var bare = Capture(camera, "ParkingNoShade");
            int darker = 0;
            for (int i = 0; i < bare.Length / 2; i++)
                if (bare[i].g > shaded[i].g + 10) darker++;
            Debug.Log($"Parking: {darker} pixels darkened by contact shade");
            Check(darker > 500, $"Missing parked car contact shade ({darker} pixels)");
        }
        finally
        {
            display.enabled = true;
            camera.transform.SetPositionAndRotation(eye, rotation);
        }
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
            float night = Shader.GetGlobalVector("_CHNight").x;
            switch (stage)
            {
                case 0:
                    if (course.driver.GroundedFraction < 1) return;
                    Check(manager && !manager.Rainy && !manager.NightMode && night == 0 && state == Vector4.zero,
                        "Touge should start clear");
                    sunRotation = sun.transform.rotation;
                    initialSun = sun.intensity;
                    initialShadow = sun.shadowStrength;
                    initialMist = air.mistDensity;
                    ambient = RenderSettings.ambientEquatorColor;
                    manager.transitionSeconds = 1.5f;
                    manager.soakSeconds = 2;
                    manager.dryingSeconds = 4;
                    Capture(manager.drivingCamera, "Clear");
                    CheckParkingShade(manager.drivingCamera);
                    manager.nightTransitionSeconds = 1.5f;
                    ToggleWeather(true, true);
                    stage = 10;
                    break;
                case 10:
                    if (night <= 0) return;
                    Check(night < 1 && state == Vector4.zero, "Night did not fade independently");
                    stage++;
                    break;
                case 11:
                    if (night < 1) return;
                    Check(state == Vector4.zero && sun.intensity < initialSun && air.mistDensity > initialMist,
                        "Dry night atmosphere failed");
                    var spots = manager.transform.Find("Night illumination").GetComponentsInChildren<Light>()
                        .Where(l => l.enabled && l.type == LightType.Spot).ToArray();
                    Check(spots.Length <= manager.maxSceneryLights + 2 && spots.Length > 2, "Night light budget or missing verge lamp");
                    var headlights = spots.Where(l => l.range == manager.headlightRange).ToArray();
                    Check(headlights.Length == 2 && headlights.All(l =>
                        course.driver.transform.InverseTransformPoint(l.transform.position).z > 0 &&
                        Vector3.Dot(course.driver.transform.forward,l.transform.forward) > .9f), "Missing forward headlights");
                    var lit = Capture(manager.drivingCamera, "Night");
                    foreach (var lamp in headlights) lamp.enabled = false;
                    var dark = Capture(manager.drivingCamera, "NoHeadlights");
                    foreach (var lamp in headlights) lamp.enabled = true;
                    // Keep the low-resolution fog beams and emissive lenses on
                    // for both captures: only real surface lighting differs.
                    int illuminated = 0;
                    for (int i = 0; i < lit.Length; i++)
                        if (lit[i].g > dark[i].g + 15) illuminated++;
                    Check(illuminated > 1000, "Headlight spots did not illuminate the scene");
                    NightViews(manager,course);
                    CheckReplacement(manager,course);
                    keys = new KeyboardState(Key.Space);
                    stage = 13;
                    break;
                case 13:
                    if (course.driver.GetComponent<CarBrakeLights>().Brightness < .95f) return;
                    Capture(manager.drivingCamera, "NightBrakes");
                    keys = default;
                    ToggleWeather(true);
                    stage = 1;
                    break;
                case 1:
                    if (state.x <= 0) return;
                    Check(state.x < 1 && sun.intensity < initialSun, "Missing gradual transition");
                    stage++;
                    break;
                case 2:
                    if (state.z < 1) return;
                    Check(night == 1 && state.y == 1, "Rain interrupted night");
                    Capture(manager.drivingCamera, "RainNight");
                    ToggleWeather(false,true);
                    stage = 12;
                    break;
                case 12:
                    if (night > 0 || manager.transform.Find("Night illumination")) return;
                    Check(state.z == 1 && state.y == 1 && Shader.GetGlobalInt("_CHLampCount") == 0,
                        "Night teardown affected rain or left active lamps");
                    Check(air.mistDensity > initialMist && sun.shadowStrength < initialShadow &&
                        RenderSettings.ambientEquatorColor != ambient, "Atmosphere did not change");
                    Check(manager.transform.Find("Camera rain").GetComponent<ParticleSystem>().particleCount > 0,
                        "No rain particles");
                    Capture(manager.drivingCamera, "Rain");
                    // Isolate wheel spray from the short-lived ground splashes.
                    manager.splashesPerSecond = 0;
                    rearRate = manager.driftMistPerRearWheel;
                    manager.driftMistPerRearWheel = 0;
                    manager.transform.Find("Rain impacts and wheel spray").GetComponent<ParticleSystem>().Clear();
                    Time.captureDeltaTime = .025f;
                    sprayStart = Time.time;
                    course.driver.Body.linearVelocity = course.driver.transform.forward * 42;
                    TrackRain(manager, true);
                    stage = 3;
                    break;
                case 3:
                    TrackRain(manager, false);
                    // Speed alone should only produce droplets on the straight.
                    if (Time.time - sprayStart <= .15f)
                    {
                        var frontMist = manager.transform.Find("Wet drift mist");
                        Check(!frontMist || frontMist.GetComponent<ParticleSystem>().particleCount == 0,
                            "Front mist appeared while rolling straight");
                    }
                    if (Time.time - sprayStart < .35f) return;
                    Debug.Log($"Rain test: peak camera speed {peakSpeed:F1} m/s, peak horizontal drop motion {peakParallax:F1} m/s");
                    Check(peakSpeed > 30 && peakParallax < 20, "Excessive camera-relative rain movement at speed");
                    Check(manager.transform.Find("Rain impacts and wheel spray").GetComponent<ParticleSystem>().particleCount > 0,
                        "No spray from moving wheels");
                    Capture(manager.drivingCamera, "Spray");
                    course.GetComponent<TougeDownhillRun>().RestartRun();
                    stage++;
                    break;
                case 4:
                    if (!Slide(course.driver, manager)) return;
                    CheckFrontMist(manager, course.driver.transform);
                    manager.driftMistPerRearWheel = rearRate;
                    manager.mistPerFrontWheel = 0; // Isolate rear mist in the slide check.
                    course.GetComponent<TougeDownhillRun>().RestartRun();
                    stage++;
                    break;
                case 5:
                    if (!Slide(course.driver, manager)) return;
                    var mist = manager.transform.Find("Wet drift mist");
                    Check(mist && mist.GetComponent<ParticleSystem>().particleCount > 0, "No wet drift mist");
                    Check(mist.GetComponent<ParticleSystemRenderer>().sharedMaterial.IsKeywordEnabled("DRIFT_MIST"),
                        "Mist is using the rain streak shader variant");
                    Check(SmokeParticles(course.driver) == 0, "Dry smoke appeared during a wet drift");
                    Capture(manager.drivingCamera, "WetDrift");
                    course.GetComponent<TougeDownhillRun>().RestartRun();
                    Time.captureDeltaTime = 0;
                    ToggleWeather(false);
                    stage++;
                    break;
                case 6:
                    if (state.x > 0) return;
                    Check(state.y == 0 && state.z > 0 && state.z < 1, "Expected a drying interval");
                    Check(sun.intensity == initialSun && sun.shadowStrength == initialShadow &&
                        air.mistDensity == initialMist && RenderSettings.ambientEquatorColor == ambient &&
                        Quaternion.Angle(sun.transform.rotation, sunRotation) < .01f,
                        "Clear daylight not restored");
                    Capture(manager.drivingCamera, "Drying");
                    stage++;
                    break;
                case 7:
                    if (state.z > 0 || manager.transform.Find("Camera rain")) return;
                    Check(state == Vector4.zero, "Weather left stale globals");
                    Check(!manager.transform.Find("Wet drift mist"), "Mist not released after drying");
                    Time.captureDeltaTime = .025f;
                    stage++;
                    break;
                case 8:
                    if (!Slide(course.driver, manager)) return;
                    Check(SmokeParticles(course.driver) > 0, "Drift smoke did not return after drying");
                    Capture(manager.drivingCamera, "DryDrift");
                    // Simulate leaving the course during a second transition.
                    manager.SetNightMode(true);
                    stage++;
                    break;
                case 9:
                    if (night < .4f) return;
                    manager.enabled = false;
                    Check(Shader.GetGlobalVector("_CHNight") == Vector4.zero &&
                        Shader.GetGlobalInt("_CHLampCount") == 0 && Shader.GetGlobalInt("_CHHeadlightCount") == 0 &&
                        Shader.GetGlobalVector("_CHEmission") == Vector4.zero && sun.intensity == initialSun &&
                        air.mistDensity == initialMist && RenderSettings.ambientEquatorColor == ambient &&
                        !manager.GetComponentsInChildren<Light>().Any(l => l.enabled && l.type == LightType.Spot),
                        "Night leaked after disabling the Touge manager mid-transition");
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

    private static Color32[] Capture(Camera camera, string name)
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
        return pixels;
    }

    private static void Finish(int code)
    {
        Time.captureDeltaTime = 0;
        InputSystem.onBeforeUpdate -= FeedInput;
        EditorApplication.update -= Tick;
        SessionState.SetBool(SessionKey, false);
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}
