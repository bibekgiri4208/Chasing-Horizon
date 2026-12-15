// Copy to Assets/Editor of an isolated project; invoke NewCarPlayValidation.Run without -quit.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

public static class NewCarPlayValidation
{
    private const string Running = "NewCarPlayValidation.Running";
    private static int stage, phase;
    private static float phaseStart;
    private static double started;
    private static bool finished;
    private static Keyboard keyboard;
    private static readonly GarageCar[] Cars = { GarageCar.Syclone, GarageCar.Peugeot };
    private static GarageCar Current => Cars[stage % 2];
    private static string Scene => stage < 2 ? "Track" : "Alpine Endless";

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run only in an isolated batch editor.");
        PlayerSettings.companyName = "Chasing Horizon New Car Play Validation";
        Directory.CreateDirectory("NewCarValidation");
        File.WriteAllText("NewCarValidation/PlayResult.txt", "");
        GarageChoice.Equip(GarageCar.Syclone);
        EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        stage = phase = 0;
        phaseStart = -1;
        started = EditorApplication.timeSinceStartup;
        // A batch editor has no focused Game View or physical keyboard.
        InputSystem.settings = UnityEngine.Object.Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.onBeforeUpdate += FeedInput;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void FeedInput()
    {
        if (!Application.isPlaying || finished || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
        InputSystem.QueueStateEvent(keyboard, phase == 1 ? new KeyboardState(Key.W) : new KeyboardState());
    }

    private static void OnLog(string text, string trace, LogType kind)
    {
        if (text.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) &&
            trace.Contains("UnityEditor.Search.SearchDatabase")) return;
        if (kind == LogType.Error || kind == LogType.Exception || kind == LogType.Assert)
            Finish(false, text + "\n" + trace);
    }

    private static void Require(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
        File.AppendAllText("NewCarValidation/PlayResult.txt", "PASS: " + message + "\n");
    }

    private static void Tick()
    {
        if (finished || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        if (EditorApplication.timeSinceStartup - started > 180) { Finish(false, "Play test timed out."); return; }
        try
        {
            if (SceneManager.GetActiveScene().name != Scene) return;
            if (phaseStart < 0) phaseStart = Time.time;
            float elapsed = Time.time - phaseStart;
            if (elapsed < .8f && phase == 0) return;
            var selection = UnityEngine.Object.FindAnyObjectByType<TrackCarSelection>();
            var chosen = Current == GarageCar.Syclone ? selection.syclone : selection.peugeot;
            var driver = chosen.GetComponent<ArcadeCarController>();
            if (phase == 0)
            {
                var cars = new[] { selection.redCoupe, selection.tofu86, selection.bmwM3, selection.roadster,
                    selection.lancerEvo, selection.skyline, selection.syclone, selection.peugeot };
                Require(cars.All(c => c.activeInHierarchy == (c == chosen)), Current + " alone is active in " + Scene);
                Require(Camera.main.GetComponent<RacingChaseCamera>().Target == driver, Current + " owns the chase camera in " + Scene);
                var course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                if (course) Require(course.driver == driver, Current + " owns Alpine streaming");
                Require(driver.GroundedFraction >= .75f, Current + " has ground contact in " + Scene);
                phase = 1;
                phaseStart = Time.time;
            }
            else if (phase == 1)
            {
                if (elapsed < 4f) return;
                Require(driver.SpeedKmh > 20, Current + " accelerates using W in " + Scene +
                    $" (speed={driver.SpeedKmh:F1}, input={driver.DriveInput:F1}, grounded={driver.GroundedFraction:F2})");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                if (++stage == 4) { Finish(true, "Both cars passed Track and Alpine Play Mode checks."); return; }
                GarageChoice.Equip(Current);
                phase = 0;
                phaseStart = -1;
                SceneManager.LoadScene(Scene);
            }
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void Finish(bool success, string result)
    {
        if (finished) return;
        finished = true;
        SessionState.SetBool(Running, false);
        File.AppendAllText("NewCarValidation/PlayResult.txt", (success ? "PASS: " : "FAIL: ") + result + "\n");
        EditorApplication.Exit(success ? 0 : 1);
    }
}
