using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

// Showroom-only visual regression checks, in the silent disposable project.
public static class UnityEngineArtValidation
{
    private const string Running = "EngineArtValidation.Running";
    private static readonly (GarageCar car, int kit, string name)[] Views = {
        (GarageCar.Skyline, 0, "Skyline-Stock"),
        (GarageCar.Skyline, 1, "Skyline-Widebody"),
        (GarageCar.Porsche911, 0, "Porsche-Stock"),
        (GarageCar.Porsche911, 1, "Porsche-GT")
    };
    private static int view;
    private static double started;
    private static float openedAt = -1;
    private static bool finished;

    public static void RunCameraStudy()
    {
        SessionState.SetBool(Running + ".CameraStudy", true);
        Run();
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode editor.");
        PlayerSettings.companyName = "Chasing Horizon Engine Art Validation";
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        GarageChoice.Equip(GarageCar.RedCoupe);
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void OnLog(string text, string trace, LogType type)
    {
        if (trace.Contains("UnityEditor.Search.SearchDatabase")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            Finish(false, text + "\n" + trace);
    }

    private static void Tick()
    {
        if (finished) return;
        if (EditorApplication.timeSinceStartup - started > 180) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || Time.unscaledTime < .5f) return;
        try
        {
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            if (!menu) return;
            var entry = Views[view];
            if (openedAt < 0)
            {
                GarageBodyKit.Save(entry.car, entry.kit);
                GarageEngines.Save(entry.car, 0);
                if (menu.garagePanel.activeSelf) menu.Back();
                menu.OpenGarage();
                menu.PreviewGarageIndex((int)entry.car);
                menu.OpenUpgrade();
                menu.OpenEngineCategory();
                menu.PreviewEngine(1);
                EventSystem.current.SetSelectedGameObject(menu.engineOptions[1].gameObject);
                openedAt = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - openedAt < .7f) return;
            menu.menuCamera.aspect = 1672f/941f;
            menu.FrameShowcase();
            EngineVisualAssertions.Compartment(menu.displayCar, entry.car, entry.kit);
            EngineVisualAssertions.ReferenceTurbo(menu.displayCar);
            if (entry.car == GarageCar.Porsche911)
            {
                if (SessionState.GetBool(Running + ".CameraStudy", false)) StudyCamera(menu, entry.kit);
                else EngineVisualAssertions.PorscheVisibility(menu, menu.displayCar);
            }
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                "Engine-Art-" + entry.name + ".png", true);
            menu.CloseUpgrade();
            openedAt = -1;
            if (++view == Views.Length) Finish(true, "Captured Skyline stock/widebody and Porsche stock/GT.");
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void StudyCamera(MainMenuController menu, int kit)
    {
        var definition = Resources.Load<EngineBayDefinition>($"Garage/Engines/Porsche911-{kit}");
        var original = definition.cameraDirection;
        var report = new System.Text.StringBuilder();
        int best = -1;
        var bestDirection = original;
        float bestDistance = definition.cameraDistance;
        foreach (float distance in kit == 0 ? new[] { 1.8f } : new[] { 1.05f, 1.25f, 1.5f, 1.8f })
        foreach (float elevation in kit == 0 ? new[] { 25f } : new[] { 25f, 35f, 45f, 55f })
            for (int yaw = kit == 0 ? -140 : -180; yaw < (kit == 0 ? -139 : 180); yaw += 15)
            {
                float e = elevation*Mathf.Deg2Rad, a = yaw*Mathf.Deg2Rad;
                definition.cameraDirection = new Vector3(Mathf.Sin(a)*Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a)*Mathf.Cos(e));
                definition.cameraDistance = distance;
                menu.FrameShowcase();
                int visible = EngineVisualAssertions.VisibleRunners(menu.menuCamera, menu.displayCar);
                bool compressor = EngineVisualAssertions.VisibleCompressor(menu.menuCamera, menu.displayCar);
                int score = visible < 4 ? -1 : visible*4+(compressor ? 10 : 0);
                report.AppendLine($"distance={distance}, yaw={yaw}, elevation={elevation}: {visible}/6, compressor={compressor}");
                if (score <= best) continue;
                best = score;
                bestDirection = definition.cameraDirection;
                bestDistance = distance;
            }
        definition.cameraDirection = bestDirection;
        definition.cameraDistance = bestDistance;
        menu.FrameShowcase();
        report.AppendLine("BEST: " + bestDirection.ToString("F5") + ", distance = " + bestDistance + ", score = " + best);
        File.WriteAllText("Engine-CameraStudy-" + kit + ".txt", report.ToString());
        // Keep the chosen setting through CapturePreview's own framing call.
        // The disposable editor exits without saving these in-memory changes.
    }

    private static void Finish(bool success, string message)
    {
        if (finished) return;
        finished = true;
        SessionState.SetBool(Running, false);
        SessionState.SetBool(Running + ".CameraStudy", false);
        File.WriteAllText("EngineArtValidation.result", (success ? "PASS\n" : "FAIL\n") + message);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
