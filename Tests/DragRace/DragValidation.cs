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
    private static double start;
    private static float menuOpened;
    private static bool failed;
    private static bool captured;
    private static float previousFov, entryFov, zoom, shakeTravel, deepestSquat;
    private static float shiftAt = -1, recoveryZoom;
    private static bool shifting;

    private static void Check(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException(description);
        Debug.Log("PASS: " + description);
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch project.");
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
        InputSystem.onBeforeUpdate += () =>
        {
            if (Application.isPlaying && InputState.currentUpdateType == InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard, keys);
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

    private static void Tick()
    {
        try
        {
            MuteTestAudio();
            if (EditorApplication.timeSinceStartup - start > 220) throw new TimeoutException("Stage " + stage);
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || ++frames < 6) return;
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            var race = Object.FindAnyObjectByType<DragRace>();
            if (TrackSceneLoader.IsLoading) return;
            switch (stage)
            {
                case 0:
                    if (!menu || frames < 25) return;
                    menu.Play();
                    menuOpened = Time.unscaledTime;
                    menu.MoveSelection(false);
                    menu.CycleFocus(1);
                    menu.MoveSelection(false);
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
                    // With the audio backend disabled Unity does not retain listener state.
                    Check(File.ReadAllText("ProjectSettings/AudioManager.asset").Contains("m_DisableAudio: 1") ||
                        (AudioListener.pause && AudioListener.volume == 0f), "Test audio disabled or muted");
                    Check(race.skyline.position.x - race.chase.transform.position.x > 1f, "Staged rear-quarter view");
                    Check(!race.skyline.GetComponentsInChildren<LineRenderer>().Any(l => l.enabled), "No wing trails at rest");
                    Input(Key.S, Key.W);
                    Next();
                    break;
                case 3:
                    if (race.drive.State != Stage.Countdown || race.drive.Lamps < 1) return;
                    Check(race.drive.Distance == 0 && race.drive.Rpm > 5000, "Staged free rev");
                    Capture(race, "Launch");
                    Input(Key.W);
                    Next();
                    break;
                case 4:
                    Check(race.drive.State == Stage.Foul, "Early release disqualifies");
                    race.GetComponentsInChildren<Button>().Single(b => b.name == "RESTART RACE").onClick.Invoke();
                    Check(race.drive.State == Stage.Grid && race.drive.Gear == 1, "Restart");
                    Input(Key.S);
                    Next();
                    break;
                case 5:
                    if (race.drive.Lamps == 3) Input(Key.W, Key.S);
                    if (race.drive.State != Stage.Green) return;
                    Input(Key.W);
                    Next();
                    break;
                case 6:
                    var cam = Camera.main;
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
                        var trails = race.skyline.GetComponentsInChildren<LineRenderer>();
                        Check(trails.Length == 2 && trails.All(l => l.enabled && l.sharedMaterial &&
                            l.GetPosition(0).z - l.GetPosition(l.positionCount - 1).z > 1.5f &&
                            l.GetPosition(0).y - l.GetPosition(l.positionCount - 1).y > .15f) &&
                            Mathf.Abs(trails[0].GetPosition(0).x - trails[1].GetPosition(0).x) > 1.6f,
                            "Two distinct spoiler trails at speed");
                        if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                        {
                            float ms = race.chase.shutterMs;
                            race.chase.shutterMs = 0;
                            var sharp = Capture(race, "NoBlur");
                            race.chase.shutterMs = ms;
                            var exposed = Capture(race, "Approach");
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
                        Input();
                        Next();
                    }
                    else if (!race.drive.Shifting && !race.drive.Spinning && race.drive.Speed > 3 && race.drive.Rpm >= 7520) Input(Key.W, Key.E);
                    else Input(Key.W);
                    break;
                case 7:
                    if (frames < 24) return;
                    Capture(race, "Result");
                    race.GetComponentsInChildren<Button>().Single(b => b.name == "RETURN TO MENU").onClick.Invoke();
                    Next();
                    break;
                case 8:
                    if (!menu || frames < 25) return;
                    menu.Play();
                    menu.trainingButton.onClick.Invoke();
                    Next();
                    break;
                case 9:
                    if (frames < 35 || !Object.FindAnyObjectByType<ArcadeCarController>()) return;
                    Check(!race && Object.FindAnyObjectByType<RacingChaseCamera>() && Object.FindAnyObjectByType<CarEngineAudio>() &&
                        !Object.FindAnyObjectByType<DragEngineAudio>(), "Training Track restores drift systems");
                    Input(Key.W);
                    Next();
                    break;
                case 10:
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

    private static float GearSharpness(Color32[] frame)
    {
        float energy = 0;
        foreach (var p in new RectInt(1190, 135, 70, 65).allPositionsWithin)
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

    private static Color32[] Capture(DragRace race, string name)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
        var cam = Camera.main;
        var canvas = race.GetComponentInChildren<Canvas>();
        var target = new RenderTexture(1600, 900, 24);
        var old = RenderTexture.active;
        var texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        cam.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = .3f;
        canvas.scaleFactor = 1600f / 1672;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = target;
        texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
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
