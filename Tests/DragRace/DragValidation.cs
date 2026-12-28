// Copy to Assets/Editor in a disposable checkout. Run Unity -batchmode -noaudio
// -executeMethod DragValidation.Run (no -quit). Graphics are optional.
using System;
using System.IO;
using System.Linq;
using ChasingHorizon.Drag;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Stage = ChasingHorizon.Drag.Stage;

public static class DragValidation
{
    private const string Running = "ChasingHorizon.DragValidation";
    private static int stage, frames;
    private static Keyboard keyboard;
    private static KeyboardState keys;
    private static Gamepad gamepad;
    private static GamepadState pad;
    private static Mouse mouse;
    private static Vector2 mouseDelta;
    private static int lookStage;
    private static float lookStart;
    private static Quaternion gridView, heldView;
    private static int padStage;
    private static float brakeSpeed, padShiftTime;
    private static double start;
    private static float menuOpened;
    private static bool failed;
    private static bool captured;
    private static bool perfectCaptured;
    private static bool truckCaptured;
    private static bool rearCaptured;
    private static float previousFov, entryFov, zoom, shakeTravel, deepestSquat;
    private static float shiftAt = -1, recoveryZoom;
    private static bool shifting;
    private static float pausedTime, pausedDistance;
    private static int pausedGear;
    private static Vector3 pausedCamera;
    private static readonly (GarageCar car, string sound, int limiter, int kit, int paint)[] Roster =
    {
        (GarageCar.RedCoupe, "RB26DETT", 8000, GarageBodyKit.DriftKing, 3),
        (GarageCar.Roadster, "6.2 L V8", 6600, GarageBodyKit.Widebody, 4),
        (GarageCar.LancerEvo, "4G63T", 7500, GarageBodyKit.DragSpec, 1),
        (GarageCar.Peugeot, "4G63T", 7500, GarageBodyKit.DragSpec, 5),
        (GarageCar.DodgeViper, "5.2 L V10", 8700, GarageBodyKit.Widebody, 7),
        (GarageCar.Tofu86, "4A-GE", 8200, GarageBodyKit.Widebody, 1),
        (GarageCar.Porsche911, "911 GT3", 9000, GarageBodyKit.Widebody, 5),
        (GarageCar.BmwM3, "6.2 L V8", 6600, GarageBodyKit.DragSpec, 4),
        (GarageCar.Skyline, "RB26DETT", 8000, GarageBodyKit.AeroStyle, 4)
    };
    private static int rosterIndex;

    private static void Check(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException(description);
        Debug.Log("PASS: " + description);
    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Environment.GetCommandLineArgs().Contains("-noaudio") ||
            !File.ReadAllText("ProjectSettings/AudioManager.asset").Contains("m_DisableAudio: 1"))
            throw new InvalidOperationException("Use a disposable batch project with audio disabled and -noaudio.");
        MuteTestAudio();
        PlayerSettings.companyName = "DragValidation";
        Simulate();
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    // Menu and race startup restore the player's volume. Pause the listener
    // independently in this test process, including after the Play Mode reload.
    private static void MuteTestAudio()
    {
        AudioListener.pause = true;
        AudioListener.volume = 0f;
    }

    private static DragDrive Launch(float revSeconds = .65f, float wait = .18f)
    {
        var d = new DragDrive();
        d.Reset();
        d.Advance(3.01f - revSeconds, false, true, 0);
        d.Advance(revSeconds, true, true, 0);
        d.Advance(wait, true, true, 0);
        d.Advance(.01f, true, false, 0);
        return d;
    }

    private static float Pass(float rpm, float rev, float dt)
    {
        var d = Launch(rev);
        float slip = 0;
        for (int i = 0; i < 35 / dt && d.State == Stage.Green; i++)
        {
            bool shift = d.Rpm >= rpm && !d.Shifting && !d.Spinning && d.Speed > 3 && d.CanUpshift;
            d.Advance(dt, true, false, shift ? 1 : 0);
            slip = Mathf.Max(slip, d.WheelSlip);
        }
        Debug.Log($"PASS DATA: rev={rev} shift={rpm} dt={dt} elapsed={d.Elapsed:F4} speed={d.TrapKmh:F2} slip={slip:F2}");
        Check(d.State == Stage.Finished && d.Distance >= 1000 && d.Distance < 1000 + 70 * dt &&
            d.TrapKmh > 200 && d.TrapKmh <= d.topSpeedKmh + .01f, "Standing kilometre trap");
        float elapsed = d.Elapsed, speed = d.TrapKmh;
        d.Advance(12, true, false, 1);
        Check(d.Speed < .01f && d.Distance < DragStripMesh.End && d.Elapsed == elapsed && d.TrapKmh == speed,
            "Runoff and frozen result");
        return elapsed;
    }

    private static void Simulate()
    {
        var auto = new DragDrive();
        auto.Reset();
        auto.Advance(1.6f, false, false, 0);
        Check(auto.State == Stage.Countdown && auto.Lamps == 1 && auto.Elapsed == 0, "Tree starts without input");
        auto.Advance(1.3f, true, false, 0);
        Check(auto.Lamps == 3 && auto.Distance == 0 && auto.Rpm > 6000, "Auto hold allows free revving");
        auto.Advance(.3f, true, false, 0);
        Check(auto.State == Stage.Green && auto.Reaction == 0 && auto.Distance > 0 &&
            Mathf.Abs(auto.Elapsed - .2f) < .002f, "Held throttle launches on green");
        auto.Reset();
        auto.Advance(3.2f, false, false, 0);
        Check(auto.Reaction < 0 && auto.Distance == 0 && auto.State == Stage.Green, "No creep on unattended green");
        auto.Advance(.1f, true, false, 0);
        Check(Mathf.Abs(auto.Reaction - .2f) < .002f, "Late throttle counts toward reaction");
        auto.Reset();
        auto.Advance(2, true, true, 0);
        auto.Advance(.1f, true, false, 0);
        Check(auto.State == Stage.Foul && auto.Distance == 0, "Early manual brake release under power fouls");
        auto.Reset();
        auto.Advance(.5f, .3f, 0f, 0);
        Check(Mathf.Abs(auto.Throttle - .3f) < .001f, "Partial throttle is proportional");
        auto.Advance(0, 1f, 1f, 1);
        Check(auto.Gear == 1 && !auto.Braking && Mathf.Abs(auto.Throttle - .3f) < .001f,
            "Zero-time input cannot change drivetrain state");
        var halfBrake = Launch();
        var fullBrake = Launch();
        halfBrake.Advance(2, true, false, 0);
        fullBrake.Advance(2, true, false, 0);
        halfBrake.Advance(.25f, 0f, .5f, 0);
        fullBrake.Advance(.25f, 0f, 1f, 0);
        Check(halfBrake.Speed > fullBrake.Speed + .6f && halfBrake.Braking && fullBrake.Braking,
            "Partial braking is proportional");
        var d = Launch();
        Check(Mathf.Abs(d.Reaction - .19f) < .003f, "Reaction measured from green");
        d.Advance(.38f, true, false, 0);
        Check(d.Pitch < -.65f && d.LaneOffset > .01f && d.LaneOffset < .2f, "Launch squat and controlled traction movement");
        d.Advance(5.62f, true, false, 0);
        Check(Mathf.Abs(d.LaneOffset) < .001f, "Lane assist recentres after grip returns");
        Debug.Log($"LIMITER: RPM {d.Rpm} speed {d.Kmh}");
        Check(d.Gear == 1 && d.Rpm > 7600 && d.Rpm < 8100, "Limiter holds first without auto shifts");
        d.Advance(.31f, true, false, 1);
        Check(d.Gear == 2 && d.Rpm < 5600, "Upshift drops crank speed");
        d.Advance(.8f, true, false, 0);
        d.Advance(.01f, true, false, -1);
        Check(d.Gear == 2, "Over-rev downshift blocked");
        d.Advance(1.2f, false, true, 0);
        Check(d.Pitch > .5f, "Braking transfers weight forward");
        float before = d.Rpm;
        d.Advance(.3f, false, false, -1);
        Check(d.Gear == 1 && d.Rpm > before, "Safe downshift blips and raises RPM");
        float best = Pass(7675, .65f, .01f);
        Check(Pass(5400, .65f, .01f) > best + .1f, "Short shifts cost time");
        Check(Mathf.Abs(Pass(7675, .01f, .01f) - best) > .015f, "Launch RPM changes elapsed time");
        Check(Mathf.Abs(Pass(7675, .65f, 1f / 30) - best) < .14f, "Frame rate stability");
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        MuteTestAudio();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, _) => MuteTestAudio();
        InputSystem.settings = Object.Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        gamepad = InputSystem.AddDevice<Gamepad>();
        mouse = InputSystem.AddDevice<Mouse>();
        InputSystem.onBeforeUpdate += () =>
        {
            if (Application.isPlaying && InputState.currentUpdateType == InputUpdateType.Dynamic)
            {
                InputSystem.QueueStateEvent(keyboard, keys);
                InputSystem.QueueStateEvent(gamepad, pad);
                InputSystem.QueueDeltaStateEvent(mouse.delta, mouseDelta);
                mouseDelta = Vector2.zero;
            }
        };
        start = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Application.logMessageReceived += (msg, stack, type) =>
        {
            // A clean batch project can log an editor-only search database
            // exception during initial indexing, before any game input.
            if (type == LogType.Exception && stack.Contains("UnityEditor.Search.SearchDatabase")) return;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            {
                failed = true;
                Console.WriteLine($"PLAY MODE ERROR: {msg}");
            }
        };
    }

    private static void Input(params Key[] pressed) => keys = new KeyboardState(pressed);
    private static void Next() { stage++; frames = 0; }
    private static Button ButtonNamed(DragRace race, string name) =>
        race.GetComponentsInChildren<Button>().Single(button => button.name == name);

    private static void Tick()
    {
        try
        {
            MuteTestAudio();
            if (EditorApplication.timeSinceStartup - start > 310) throw new TimeoutException("Stage " + stage + " pad " + padStage);
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || ++frames < 6) return;
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            var race = Object.FindAnyObjectByType<DragRace>();
            if (TrackSceneLoader.IsLoading) return;
            switch (stage)
            {
                case 0:
                    if (!menu || frames < 25) return;
                    GarageChoice.Equip(GarageCar.Skyline);
                    GarageBodyKit.Save(GarageCar.Skyline, GarageBodyKit.Widebody);
                    GarageLivery.Save(GarageCar.Skyline, 4);
                    GarageWheels.Save(GarageCar.Skyline, 4);
                    GarageTunes.Save(GarageCar.Skyline, GarageTunes.Default);
                    GarageUnderglow.Save(GarageCar.Skyline, 2);
                    GarageEngines.Save(GarageCar.Skyline, GarageEngines.Default);
                    menu.Play();
                    menuOpened = Time.unscaledTime;
                    menu.MoveSelection(false);
                    menu.CycleFocus(1);
                    Check(EventSystem.current.currentSelectedGameObject.name == "Drag Race", "Menu navigation");
                    Next();
                    break;
                case 1:
                    if (Time.unscaledTime - menuOpened < .65f) return;
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) MainMenuBuilder.CapturePreview();
                    menu.gameModePanel.transform.Find("Drag Race").GetComponent<Button>().onClick.Invoke();
                    Next();
                    break;
                case 2:
                    if (!race || frames < 20) return;
                    Check(!Object.FindAnyObjectByType<ArcadeCarController>() && !Object.FindAnyObjectByType<CarEngineAudio>() &&
                        !Object.FindAnyObjectByType<RacingChaseCamera>(), "No drift components");
                    Check(race.tree.Length == 7 && Object.FindObjectsByType<DragStripMesh>().All(x =>
                        x.GetComponent<MeshFilter>().sharedMesh && x.GetComponent<Renderer>().sharedMaterial), "Strip geometry loaded");
                    Check(Mathf.Abs(GameObject.Find("FINISH").transform.position.z - DragDrive.Finish) < 1 &&
                        GameObject.Find("Distance 900") && race.chase.motionBlur, "Finish, markers and shutter assigned");
                    Check(File.ReadAllText("ProjectSettings/AudioManager.asset").Contains("m_DisableAudio: 1"),
                        "Test audio disabled");
                    var sound = new SerializedObject(race.sound);
                    foreach (var field in new[] { "tyreScrub", "tyreSqueal" })
                    {
                        var clip = sound.FindProperty(field).objectReferenceValue as AudioClip;
                        var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
                        Check(clip && importer && importer.defaultSampleSettings.loadType == AudioClipLoadType.DecompressOnLoad,
                            $"{field} loop assigned and readable by the drag mixer");
                    }
                    Check(race.skyline.position.x - race.chase.transform.position.x > 1f, "Staged rear-quarter view");
                    CheckBuild(race, GarageCar.Skyline, 4, 4, 2);
                    Check(Profile(race) == "RB26DETT" && race.drive.powerMultiplier == 1,
                        "Skyline retains its RB26 and standard engine power");
                    var kit = race.skyline.GetComponent<SkylineBodyKitVisual>();
                    Check(kit && kit.IsWidebody && kit.KitRoot.gameObject.activeInHierarchy &&
                        kit.KitRoot.parent == race.skyline.Find("Car body"), "Widebody fitted to the sprung shell");
                    float nose = kit.PaintRenderers.Max(r => r.bounds.max.z);
                    Debug.Log($"START DATA: nose={nose:F4} m");
                    Check(Mathf.Abs(nose) < .01f, "Widebody nose staged at the beam");
                    var dial = race.GetComponentsInChildren<DragTachometer>().Single(t => t.name == "Analog tachometer");
                    Check(race.dialShader && race.dialShader.isSupported &&
                        dial.GetComponentsInChildren<DragTachometer>().All(t => t.material.shader == race.dialShader),
                        "Dial, needle and hub use the analytic antialiasing shader");
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                    {
                        CheckDialCoverage(dial, 128);
                        CheckDialCoverage(dial, 512);
                    }
                    Check(dial.MaximumRpm == 8000 && dial.NeedleRpm == race.drive.Rpm && dial.PerfectVisible &&
                        dial.PerfectLow == race.drive.PerfectShiftLow && dial.PerfectHigh == race.drive.PerfectShiftHigh,
                        "Analog dial follows real RPM and the drivetrain shift window");
                    Check(dial.GetComponentsInChildren<TMPro.TMP_Text>().Count(t => int.TryParse(t.name, out _)) == 9 &&
                        Mathf.Abs(DragTachometer.Angle(.5f) - 90) < .001f,
                        "Dial has an ordered 0-8 RPM scale ending at the 8000 RPM limiter");
                    Check(dial.PerfectLow < dial.PerfectHigh && dial.PerfectHigh < race.drive.redline &&
                        dial.PerfectLow < dial.WarningRpm && dial.WarningRpm < dial.MaximumRpm &&
                        race.drive.redline == dial.MaximumRpm, "Green shift range precedes the red max-RPM range");
                    var topGear = new DragDrive { ratios = new[] { 3.827f } };
                    topGear.Reset();
                    dial.Follow(topGear);
                    Check(!dial.PerfectVisible && !dial.Ready, "Top gear hides the perfect shift band");
                    dial.Follow(race.drive);
                    Next();
                    break;
                case 3:
                    if (race.drive.State != Stage.Green) return;
                    if (!CheckLook(race)) return;
                    Input(Key.R);
                    Next();
                    break;
                case 4:
                    Check(race.drive.State == Stage.Countdown && race.drive.Elapsed == 0 && race.drive.Gear == 1,
                        "Restart resets the clock and automatically starts the tree");
                    Check(Quaternion.Angle(race.chase.transform.rotation, gridView) < 1, "Restart restores staging view");
                    Input(Key.Escape);
                    Next();
                    break;
                case 5:
                    Check(race.IsPaused && Time.timeScale == 0 && Cursor.lockState == CursorLockMode.None &&
                        race.drive.State == Stage.Countdown &&
                        EventSystem.current.currentSelectedGameObject == ButtonNamed(race, "RESUME").gameObject,
                        "Escape pauses the countdown and focuses Resume");
                    Input();
                    ButtonNamed(race, "OPTIONS").onClick.Invoke();
                    Next();
                    break;
                case 6:
                    if (frames < 20) return;
                    Check(race.IsPaused && race.GetComponentInChildren<Slider>() &&
                        race.GetComponentsInChildren<Toggle>().Single().name == "Fullscreen",
                        "Pause options match the fixed drag camera");
                    Capture(race, "Options");
                    Input(Key.Escape);
                    Next();
                    break;
                case 7:
                    Check(race.IsPaused && ButtonNamed(race, "RESTART RACE"), "Escape returns from options to pause");
                    ButtonNamed(race, "RESTART RACE").onClick.Invoke();
                    Check(!race.IsPaused && Time.timeScale == 1 && race.drive.State == Stage.Countdown &&
                        race.drive.Lamps == 0 && race.drive.Elapsed == 0, "Pause restart restores the automatic start");
                    Input(Key.W);
                    Next();
                    break;
                case 8:
                    if (race.drive.Lamps < 2) return;
                    Check(race.drive.Distance == 0 && race.drive.Rpm > 5000, "Staged free rev without S");
                    Check(!race.transform.Find("Drag telemetry/Controls") &&
                        !race.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.Contains("HOLD W")),
                        "Countdown has no control prompts");
                    Capture(race, "Launch");
                    Next();
                    break;
                case 9:
                case 12:
                    if (race.drive.State == Stage.Countdown) return;
                    if (stage == 9 && race.drive.Distance > 130)
                    {
                        Input(Key.W, Key.Escape);
                        Next();
                        break;
                    }
                    var cam = Camera.main;
                    var liveDial = race.GetComponentsInChildren<DragTachometer>().Single(t => t.name == "Analog tachometer");
                    CheckNeedle(race, liveDial);
                    if (!perfectCaptured && race.drive.CanPerfectShift && race.drive.Rpm < liveDial.WarningRpm)
                    {
                        Check(liveDial.Ready && liveDial.PerfectVisible &&
                            liveDial.NeedleRpm >= liveDial.PerfectLow && liveDial.NeedleRpm <= liveDial.PerfectHigh,
                            "Perfect shift accent lights green only in the valid window");
                        Capture(race, "PerfectShift");
                        Capture(race, "Dial720", 1280, 720);
                        Capture(race, "Dial1440", 2560, 1440);
                        perfectCaptured = true;
                    }
                    if (race.drive.Shifting && !shifting)
                    {
                        entryFov = previousFov;
                        shiftAt = race.drive.Elapsed;
                    }
                    if (race.drive.Shifting) zoom = Mathf.Max(zoom, entryFov - cam.fieldOfView);
                    float sinceShift = race.drive.Elapsed - shiftAt;
                    if (!race.drive.Shifting && sinceShift >= .38f && sinceShift < .48f)
                        recoveryZoom = Mathf.Max(recoveryZoom, entryFov - cam.fieldOfView);
                    previousFov = cam.fieldOfView;
                    shifting = race.drive.Shifting;
                    deepestSquat = Mathf.Min(deepestSquat, Mathf.DeltaAngle(0, race.skyline.Find("Car body").localEulerAngles.x));
                    if (race.drive.Kmh > 185) shakeTravel = Mathf.Max(shakeTravel,
                        Mathf.Abs(cam.transform.position.x - race.skyline.position.x));
                    if (!captured && race.drive.Distance > DragDrive.Finish - 84)
                    {
                        Check(race.drive.Reaction == 0, "W alone launched on green");
                        Check(!race.skyline.GetComponentInChildren<LineRenderer>(), "No spoiler trails at speed");
                        if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                        {
                            float opacity = race.chase.speedLineOpacity;
                            race.chase.speedLineOpacity = 0;
                            float ms = race.chase.shutterMs;
                            race.chase.shutterMs = 0;
                            var sharp = Capture(race, "NoBlur");
                            race.chase.shutterMs = ms;
                            var exposed = Capture(race, "BlurOnly");
                            race.chase.speedLineOpacity = opacity;
                            var lines = Capture(race, "Approach");
                            float left = Difference(exposed, lines, new RectInt(0, 115, 410, 640));
                            float right = Difference(exposed, lines, new RectInt(1190, 250, 410, 640));
                            float centre = Difference(exposed, lines, new RectInt(550, 240, 500, 420));
                            Debug.Log($"LINES DATA: left={left:F3}, right={right:F3}, centre={centre:F3}");
                            Check(left > .01f && right > .01f && centre < .05f,
                                "Speed lines reach both edges and leave the centre clear");
                            // Compare the road edges and tail of the car at the same instant.
                            float wall = Difference(sharp, exposed, new RectInt(1260, 255, 320, 225));
                            float tail = Difference(sharp, exposed, new RectInt(725, 285, 150, 70));
                            // The capture reattaches the canvas, which can move
                            // text by a fraction of a pixel. Compare edge contrast.
                            float hud = GearSharpness(exposed) / GearSharpness(sharp);
                            Debug.Log($"SHUTTER DATA: wall={wall:F2}, tail={tail:F2}, gear sharpness={hud:P0}");
                            Check(wall > 1 && tail < .5f && hud > .8f && hud < 1.2f,
                                "Shutter streaks the barriers and preserves the Skyline and HUD");
                        }
                        captured = true;
                    }
                    if (race.drive.State == Stage.Finished)
                    {
                        Debug.Log($"CAMERA DATA: shift zoom={zoom:F2}, recovery={recoveryZoom:F2}, lateral travel={shakeTravel:F3}, pitch={deepestSquat:F2}");
                        Check(recoveryZoom > .5f, "Zoom eases out after the clutch has re-engaged");
                        Check(zoom > 1 && shakeTravel > .005f && shakeTravel < .12f && deepestSquat < -.5f,
                            "Shift push, centred speed shake and body motion");
                        Check(race.drive.Gear >= 5 && race.drive.TrapKmh > 220, "Keyboard race completed");
                        Check(perfectCaptured && !liveDial.PerfectVisible, "Green shift feedback captured and cleared at finish");
                        Input();
                        Next();
                    }
                    else if (!race.drive.Shifting && !race.drive.Spinning && race.drive.Speed > 3 && race.drive.Rpm >= 7520) Input(Key.W, Key.E);
                    else Input(Key.W);
                    break;
                case 10:
                    Check(race.IsPaused && Time.timeScale == 0 && race.drive.Speed > 20, "Escape pauses at speed");
                    pausedTime = race.drive.Elapsed;
                    pausedDistance = race.drive.Distance;
                    pausedGear = race.drive.Gear;
                    pausedCamera = race.chase.transform.position;
                    Input(Key.E, Key.R);
                    Next();
                    break;
                case 11:
                    if (frames < 25) return;
                    Check(race.drive.Elapsed == pausedTime && race.drive.Distance == pausedDistance &&
                        race.drive.Gear == pausedGear && race.chase.transform.position == pausedCamera,
                        "Paused timer, car and camera stay frozen; shift and restart keys are ignored");
                    Capture(race, "Pause");
                    Input(Key.Escape, Key.W);
                    Next();
                    break;
                case 13:
                    if (frames < 24) return;
                    Capture(race, "Result");
                    Input(Key.Escape);
                    Next();
                    break;
                case 14:
                    Input();
                    ButtonNamed(race, "RESUME").onClick.Invoke();
                    Next();
                    break;
                case 15:
                    Check(!race.IsPaused && race.drive.State == Stage.Finished && Cursor.lockState == CursorLockMode.None &&
                        EventSystem.current.currentSelectedGameObject == ButtonNamed(race, "RESTART RACE").gameObject,
                        "Resume restores time slip and menu focus");
                    ButtonNamed(race, "RETURN TO MENU").onClick.Invoke();
                    Next();
                    break;
                case 16:
                    if (!menu || frames < 25) return;
                    GarageChoice.Equip(GarageCar.Syclone);
                    GarageBodyKit.Save(GarageCar.Syclone, GarageBodyKit.DragSpec);
                    GarageLivery.Save(GarageCar.Syclone, 5);
                    GarageWheels.Save(GarageCar.Syclone, 2);
                    GarageTunes.Save(GarageCar.Syclone, GarageTunes.Drift);
                    GarageUnderglow.Save(GarageCar.Syclone, 7);
                    GarageEngines.Save(GarageCar.Syclone, GarageEngines.Turbo);
                    menu.Play();
                    menu.gameModePanel.transform.Find("Drag Race").GetComponent<Button>().onClick.Invoke();
                    Next();
                    break;
                case 17:
                    if (!race) return;
                    CheckGamepad(race);
                    break;
                case 18:
                    Input();
                    Pad();
                    ButtonNamed(race, "EXIT TO MAIN MENU").onClick.Invoke();
                    Next();
                    break;
                case 19:
                    if (!menu || frames < 25) return;
                    if (rosterIndex == 0)
                        Check(Time.timeScale == 1 && !race, "Explicit pause exit restores normal menu time");
                    var entry = Roster[rosterIndex];
                    GarageChoice.Equip(entry.car);
                    GarageBodyKit.Save(entry.car, entry.kit);
                    GarageLivery.Save(entry.car, entry.paint);
                    GarageWheels.Save(entry.car, 3);
                    GarageTunes.Save(entry.car, GarageTunes.Drift);
                    GarageUnderglow.Save(entry.car, 2);
                    GarageEngines.Save(entry.car, entry.car == GarageCar.Peugeot ? GarageEngines.Turbo : GarageEngines.Default);
                    menu.Play();
                    menu.gameModePanel.transform.Find("Drag Race").GetComponent<Button>().onClick.Invoke();
                    Next();
                    break;
                case 20:
                    if (!race || frames < 20) return;
                    CheckRosterCar(race);
                    race.ReturnToMenu();
                    stage = ++rosterIndex < Roster.Length ? 19 : 21;
                    frames = 0;
                    break;
                case 21:
                    if (!menu || frames < 25) return;
                    menu.Play();
                    menu.trainingButton.onClick.Invoke();
                    Next();
                    break;
                case 22:
                    if (frames < 35 || !Object.FindAnyObjectByType<ArcadeCarController>()) return;
                    Check(!race && Object.FindAnyObjectByType<RacingChaseCamera>() && Object.FindAnyObjectByType<CarEngineAudio>() &&
                        !Object.FindAnyObjectByType<DragEngineAudio>(), "Training Track restores drift systems");
                    Input(Key.Escape);
                    Next();
                    break;
                case 23:
                    var pause = Object.FindAnyObjectByType<TrackPauseMenu>();
                    Check(Time.timeScale == 0 && pause.GetComponentsInChildren<Button>().Length == 3 &&
                        pause.GetComponentsInChildren<Toggle>(true).Any(t => t.name == "Camera"),
                        "Training Track retains its normal pause actions and camera option");
                    pause.GetComponentsInChildren<Button>().Single(b => b.name == "RESUME").onClick.Invoke();
                    Input(Key.W);
                    Next();
                    break;
                case 24:
                    if (Object.FindAnyObjectByType<ArcadeCarController>().SpeedKmh < 20) return;
                    Check(Camera.main.GetComponent<RacingChaseCamera>().Target.SpeedKmh > 19, "Original camera follows accelerating drift car");
                    Check(!failed, "No play-mode errors");
                    SessionState.SetBool(Running, false);
                    EditorApplication.Exit(0);
                    break;
            }
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            SessionState.SetBool(Running, false);
            EditorApplication.Exit(1);
        }
    }

    private static void Pad(float gas = 0, float brake = 0, params GamepadButton[] buttons)
        => pad = new GamepadState(buttons) { rightTrigger = gas, leftTrigger = brake };

    private static void NextPad() { padStage++; frames = 0; }

    private static void CheckNeedle(DragRace race, DragTachometer dial)
    {
        float angle = dial.transform.Find("RPM needle").localEulerAngles.z;
        if (dial.NeedleRpm != race.drive.Rpm || Mathf.Abs(Mathf.DeltaAngle(angle, dial.NeedleDegrees)) > .01f ||
            dial.PerfectLow != race.drive.PerfectShiftLow || dial.PerfectHigh != race.drive.PerfectShiftHigh)
            throw new InvalidOperationException("Analog needle and band must stay synchronized with each shift.");
    }

    private static void CheckDialCoverage(DragTachometer dial, int size)
    {
        var target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
        var old = RenderTexture.active;
        RenderTexture.active = target;
        GL.Clear(true, true, Color.clear);
        Graphics.Blit(Texture2D.whiteTexture, target, dial.material);
        var image = new Texture2D(size, size, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        image.Apply();
        var pixels = image.GetPixels32();
        int partial = 0, outside = 0, opaque = 0;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float px = ((x + .5f) / size - .5f) * 240, py = ((y + .5f) / size - .5f) * 240;
            float radius = Mathf.Sqrt(px * px + py * py);
            byte alpha = pixels[x + y * size].a;
            if (radius > 117 && alpha > 0 && alpha < 255) partial++;
            if (radius > 128 && alpha > 2) outside++;
            if (radius < 80 && alpha == 255) opaque++;
        }
        Debug.Log($"DIAL AA DATA: {size}px partial rim={partial}, stray pixels={outside}, opaque face={opaque}");
        if (size == 512)
        {
            Color32 SampleBand(float rpm)
            {
                float angle = DragTachometer.Angle(rpm / dial.MaximumRpm) * Mathf.Deg2Rad;
                int x = Mathf.Clamp(Mathf.FloorToInt((.5f + 105.5f * Mathf.Cos(angle) / 240) * size), 0, size - 1);
                int y = Mathf.Clamp(Mathf.FloorToInt((.5f + 105.5f * Mathf.Sin(angle) / 240) * size), 0, size - 1);
                return pixels[x + y * size];
            }
            var before = SampleBand(dial.PerfectLow - 200);
            var green = SampleBand((dial.PerfectLow + Mathf.Min(dial.PerfectHigh, dial.WarningRpm)) * .5f);
            var red = SampleBand((dial.WarningRpm + dial.MaximumRpm) * .5f);
            Check(before.r < 70 && before.g < 70 && green.g > green.r + 50 &&
                red.r > red.g + 50, "Rendered order is neutral, green shift band, then red max-RPM band");
        }
        File.WriteAllBytes($"DialCoverage{size}.png", image.EncodeToPNG());
        RenderTexture.active = old;
        RenderTexture.ReleaseTemporary(target);
        Object.Destroy(image);
        Check(partial > size / 2 && outside == 0 && opaque > size * size / 4,
            $"Dial has subpixel rim coverage and no sweep-seam artifacts at {size}px");
    }

    // The synth assembly isn't auto-referenced by Assembly-CSharp-Editor.
    // Construct the selected profile in memory without opening an audio device.
    private static string Profile(DragRace race)
    {
        var factory = typeof(DragEngineAudio).GetMethod("CreateEngine",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var synth = factory.Invoke(race.sound, new object[] { 48000 });
        return (string)synth.GetType().GetProperty("ProfileName").GetValue(synth);
    }

    private static void CheckRosterCar(DragRace race)
    {
        var (car, sound, limiter, _, paint) = Roster[rosterIndex];
        CheckBuild(race, car, paint, 3, 2);
        var root = race.Vehicle;
        bool fitted = car switch
        {
            GarageCar.RedCoupe => root.GetComponent<RedCoupeBodyKitVisual>().IsDriftKing,
            GarageCar.Roadster => root.GetComponent<RoadsterBodyKitVisual>().IsWidebody,
            GarageCar.LancerEvo => root.GetComponent<LancerEvoBodyKitVisual>().IsDragSpec,
            GarageCar.Peugeot => root.GetComponent<PeugeotBodyKitVisual>().IsDragSpec,
            GarageCar.DodgeViper => root.GetComponent<DodgeViperBodyKitVisual>().IsWidebody,
            GarageCar.Tofu86 => root.GetComponent<Tofu86BodyKitVisual>().IsWidebody,
            GarageCar.Porsche911 => root.GetComponent<PorscheBodyKitVisual>().IsWidebody,
            GarageCar.BmwM3 => root.GetComponent<BmwM3BodyKitVisual>().IsDragSpec,
            GarageCar.Skyline => root.GetComponent<SkylineBodyKitVisual>().IsAeroStyle,
            _ => false
        };
        var drive = race.drive;
        var dial = race.GetComponentInChildren<DragTachometer>();
        float power = car == GarageCar.Peugeot ? GarageEngines.TurboPower : 1;
        Check(root.GetComponent<CarTuneVisual>().Option == GarageTunes.Drift && drive.powerMultiplier == power,
            $"{car} uses the saved stance and power");
        Check(fitted && Profile(race) == sound && drive.redline == limiter && dial.MaximumRpm == limiter,
            $"{car} has the saved kit, {sound} and {limiter} RPM dial");
        Capture(race, car == GarageCar.Skyline ? "SkylineAero" : car + "Grid");
        if (car == GarageCar.BmwM3)
            Check(drive.idle == 750 && drive.ratios.Length == 6 && drive.Rpm == drive.idle,
                "BMW M3 V8 idle and six-speed manual");
        if (car == GarageCar.Porsche911)
            Check(drive.idle == 900 && drive.ratios.Length == 6 && drive.Rpm == drive.idle,
                "911 GT3 flat-six idle and six-speed manual");
        if (car == GarageCar.Tofu86)
        {
            Check(drive.idle == 850 && drive.ratios.Length == 5, "Blacktop idle and five-speed manual");
            var wheel = root.Find("FL");
            var start = wheel.localRotation;
            drive.Advance(3.6f, true, false, 0);
            for (int i = 0; i < 60 && (drive.WheelAngle < 60 || drive.WheelAngle > 300); i++)
                drive.Advance(1f / 60, true, false, 0);
            race.SendMessage("Present");
            Check(Quaternion.Angle(start, wheel.localRotation) > 50 &&
                Vector3.Dot(start * Vector3.up, wheel.localRotation * Vector3.up) > .99999f,
                "Tofu86 spins around the fitted axle without changing camber");
            race.Restart();
        }
        float peakBoost = 0;
        int perfect = 0;
        for (int frame = 0; frame < 60 * 45 && drive.State != Stage.Finished; ++frame)
        {
            // A wheelspinning launch can reach the limiter before grip returns.
            // Shift even if the first change will be graded late.
            int shift = drive.Speed > 3 && !drive.Spinning && !drive.Shifting &&
                drive.CanUpshift && drive.Rpm >= drive.PerfectShiftLow ? 1 : 0;
            drive.Advance(1f / 60, true, false, shift);
            if (shift == 1 && drive.Grade == ShiftGrade.Perfect) perfect++;
            peakBoost = Mathf.Max(peakBoost, drive.Boost);
        }
        Debug.Log($"DRAG DATA: {car} {drive.Elapsed:F3}s {drive.TrapKmh:F1}km/h gear={drive.Gear} perfect={perfect} boost={peakBoost:F2}");
        bool turbo = car is GarageCar.RedCoupe or GarageCar.LancerEvo or GarageCar.Peugeot or GarageCar.Skyline;
        Check(drive.State == Stage.Finished && perfect >= 2 && drive.TrapKmh > 180 &&
            (turbo ? peakBoost > .5f : peakBoost == 0), $"{car} completes a manual kilometre with expected induction");
        race.Restart();
        Check(race.Vehicle == root && drive.State == Stage.Countdown && drive.Rpm == drive.idle && drive.powerMultiplier == power,
            $"{car} restarts on the same build");
    }

    private static void CheckBuild(DragRace race, GarageCar car, int paint, int wheels, int glow)
    {
        var vehicle = race.Vehicle;
        Check(race.Car == car && GarageChoice.Selected == car && vehicle.gameObject.activeInHierarchy &&
            race.gameObject.scene.GetRootGameObjects().Count(go => go.activeSelf && go.transform.Find("Car body")) == 1 &&
            !vehicle.GetComponent<ArcadeCarController>() && !vehicle.GetComponent<CarEngineAudio>(),
            $"{car} is the only active drag vehicle");
        var shell = vehicle.Find("Car body");
        var block = new MaterialPropertyBlock();
        (shell.Find("Body") ?? shell).GetComponent<Renderer>().GetPropertyBlock(block, 0);
        var pool = vehicle.GetComponent<CarUnderglow>();
        Check(block.GetFloat(GarageLivery.Enabled) == 1 &&
            block.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(car, paint) &&
            vehicle.GetComponent<DriftWheelVisual>().Option == wheels && pool.Option == glow && pool.IsIlluminating,
            $"{car} uses saved paint, wheels and underglow");
        float nose = shell.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).Max(r => r.bounds.max.z);
        var tyre = vehicle.Find(car == GarageCar.Tofu86 ? "FL/TireBase" : "FL").GetComponent<Renderer>();
        Debug.Log($"BUILD DATA: {car} nose={nose:F4} bounds={race.Clearance:F3} wheel={tyre.bounds.min.y:F4}");
        Check(Mathf.Abs(nose) < .01f, $"{car} fitted body staged at the beam");
    }

    private static bool CheckLook(DragRace race)
    {
        var camera = race.chase.transform;
        float elapsed = Time.time - lookStart;
        switch (lookStage)
        {
            case 0:
                Check(race.drive.Distance == 0 && race.drive.Reaction < 0, "Hands-free countdown to green");
                gridView = camera.rotation;
                pad.rightStick = new Vector2(.9f, -.35f);
                break;
            case 1:
                if (elapsed < .4f) return false;
                Check(Quaternion.Angle(camera.rotation, gridView) > 45 && camera.position.y > 2,
                    "Right stick orbits horizontally and vertically without a toggle");
                Capture(race, "StickLook");
                Pad();
                break;
            case 2:
                if (elapsed < .25f) return false;
                heldView = camera.rotation;
                break;
            case 3:
                if (elapsed < 1) return false;
                Check(Quaternion.Angle(camera.rotation, heldView) < 1 && Quaternion.Angle(camera.rotation, gridView) > 45,
                    "Released stick holds the chosen angle");
                mouseDelta = new Vector2(-920, 0);
                break;
            case 4:
                if (elapsed < .3f) return false;
                Check(camera.position.x > race.Vehicle.position.x + 2 && Quaternion.Angle(camera.rotation, heldView) > 100,
                    "Mouse movement continues the orbit without a button");
                heldView = camera.rotation;
                Capture(race, "MouseLook");
                break;
            case 5:
                if (elapsed < 1.3f) return false;
                Check(Quaternion.Angle(camera.rotation, heldView) < 1, "Idle mouse holds the chosen angle");
                Input(Key.W);
                break;
            case 6:
                if (race.drive.Distance < 10) return false;
                Check(Quaternion.Angle(camera.rotation, heldView) < 5, "Launch sweep respects manual view");
                return true;
        }
        lookStage++;
        lookStart = Time.time;
        return false;
    }

    private static void CheckGamepad(DragRace race)
    {
        var drive = race.drive;
        switch (padStage)
        {
            case 0:
                Input();
                Pad(.335f);
                NextPad();
                break;
            case 1:
                if (frames < 20) return;
                CheckBuild(race, GarageCar.Syclone, 5, 2, 7);
                var kit = race.Vehicle.GetComponent<SycloneBodyKitVisual>();
                Check(kit.IsDragSpec && kit.KitRoot.gameObject.activeInHierarchy &&
                    race.Vehicle.GetComponent<CarTuneVisual>().Option == GarageTunes.Drift &&
                    drive.powerMultiplier == GarageEngines.TurboPower, "Syclone Drag Spec, stance and engine upgrade applied");
                var dial = race.GetComponentInChildren<DragTachometer>();
                Check(Profile(race) == "HEMI V8" && drive.idle == 725 && drive.redline == 6200 &&
                    dial.MaximumRpm == drive.redline && drive.ratios.Length == 4, "HEMI V8, tachometer and transmission selected");
                Capture(race, "SycloneGrid");
                Check(Mathf.Abs(drive.Throttle - .3f) < .01f, "R2 supplies proportional throttle");
                Pad(1);
                NextPad();
                break;
            case 2:
                if (drive.Kmh < 25) return;
                Check(drive.State == Stage.Green && drive.Reaction == 0, "R2 revs and launches on automatic green");
                padShiftTime = drive.Elapsed;
                Pad(1, 0, GamepadButton.RightShoulder);
                NextPad();
                break;
            case 3:
                if (drive.Shifting || drive.Elapsed - padShiftTime < .45f) return;
                Check(drive.Gear == 2, "Holding R1 upshifts once");
                Debug.Log($"GAMEPAD SHIFT DATA: speed={drive.Kmh:F1}, gear={drive.Gear}, shifting={drive.Shifting}");
                Pad(1, 0, GamepadButton.LeftShoulder);
                NextPad();
                break;
            case 4:
                Check(drive.Gear == 1, "L1 safely downshifts");
                brakeSpeed = drive.Speed;
                Pad(0, .5f);
                NextPad();
                break;
            case 5:
                if (frames < 25) return;
                Check(drive.Braking && drive.Speed < brakeSpeed, "L2 brakes the car");
                Pad(0, 0, GamepadButton.Start);
                NextPad();
                break;
            case 6:
                Check(race.IsPaused && Time.timeScale == 0, "Gamepad Start pauses");
                pausedTime = drive.Elapsed;
                pausedGear = drive.Gear;
                Pad(1, 1, GamepadButton.LeftShoulder, GamepadButton.RightShoulder);
                NextPad();
                break;
            case 7:
                if (frames < 20) return;
                Check(drive.Elapsed == pausedTime && drive.Gear == pausedGear, "Controller pedals and shifts do not advance a paused race");
                Pad(0, 0, GamepadButton.DpadDown);
                NextPad();
                break;
            case 8:
                Check(EventSystem.current.currentSelectedGameObject == ButtonNamed(race, "RESTART RACE").gameObject,
                    "D-pad navigates the pause menu");
                Pad();
                NextPad();
                break;
            case 9:
                Pad(0, 0, GamepadButton.South);
                NextPad();
                break;
            case 10:
                Check(!race.IsPaused && drive.State == Stage.Countdown && drive.Gear == 1,
                    "Cross or A restarts from the pause menu");
                Check(race.Vehicle == race.syclone && Profile(race) == "HEMI V8" &&
                    drive.powerMultiplier == GarageEngines.TurboPower, "Restart retains Syclone and applies upgrade once");
                Pad(1);
                NextPad();
                break;
            case 11:
                if (!rearCaptured && drive.Distance > 500)
                {
                    Check(race.chase.transform.forward.z < -.95f, "Right stick reaches rear view at speed");
                    Capture(race, "RearLook");
                    rearCaptured = true;
                }
                if (!truckCaptured && drive.Distance > 700)
                {
                    Check(race.chase.transform.forward.z < -.95f, "Released stick holds rear view at speed");
                    Capture(race, "SycloneRun");
                    truckCaptured = true;
                }
                if (drive.State == Stage.Finished)
                {
                    Debug.Log($"SYCLONE DATA: gear={drive.Gear}, trap={drive.TrapKmh:F1}, elapsed={drive.Elapsed:F3}");
                    Check(drive.Gear == 4 && drive.TrapKmh > 220, "Gamepad-only Syclone race completed");
                    Pad(0, 0, GamepadButton.Start);
                    NextPad();
                }
                else Pad(1, 0, !drive.Shifting && !drive.Spinning && drive.Speed > 3 &&
                    drive.Rpm >= drive.PerfectShiftLow && drive.CanUpshift ? new[] { GamepadButton.RightShoulder } : Array.Empty<GamepadButton>());
                if (drive.Distance > 390 && !rearCaptured) pad.rightStick = Vector2.left;
                break;
            case 12:
                Check(race.IsPaused, "Gamepad opens pause from the time slip");
                Pad();
                Next();
                break;
        }
    }

    private static float GearSharpness(Color32[] frame)
    {
        float energy = 0;
        foreach (var p in new RectInt(1270, 133, 54, 51).allPositionsWithin)
        {
            int i = p.x + p.y * 1600;
            int dx = frame[i].g - frame[i + 1].g;
            int dy = frame[i].g - frame[i + 1600].g;
            energy += dx * dx + dy * dy;
        }
        return energy;
    }

    private static float Difference(Color32[] a, Color32[] b, RectInt region)
    {
        float sum = 0;
        foreach (var p in region.allPositionsWithin)
        {
            int i = p.x + p.y * 1600;
            sum += Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
        }
        return sum / (region.width * region.height * 3);
    }

    private static Color32[] Capture(DragRace race, string name, int width = 1600, int height = 900)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
        var cam = Camera.main;
        var canvas = race.GetComponentInChildren<Canvas>();
        var target = new RenderTexture(width, height, 24);
        var old = RenderTexture.active;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        cam.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = .3f;
        canvas.scaleFactor = width / 1672f;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = target;
        texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        texture.Apply();
        File.WriteAllBytes(name + ".png", texture.EncodeToPNG());
        var pixels = texture.GetPixels32();
        RenderTexture.active = old;
        cam.targetTexture = null;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        Object.Destroy(target);
        Object.Destroy(texture);
        return pixels;
    }
}
