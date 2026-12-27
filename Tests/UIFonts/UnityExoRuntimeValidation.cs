using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Play Mode in an isolated project, never the working editor.
public static class UnityExoRuntimeValidation
{
    private const string Running = "ExoRuntimeValidation.Running";
    private static readonly List<string> Results = new();
    private static TMP_FontAsset font;
    private static int frames, labels;
    private static bool finished;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon UI Font Validation";
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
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

    private static void OnLog(string text, string stack, LogType type)
    {
        if (type == LogType.Exception && stack.Contains("UnityEditor.Search.SearchDatabase")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            Finish(false, text + "\n" + stack);
    }

    private static void Tick()
    {
        if (finished) return;
        if (EditorApplication.timeSinceStartup - started > 180) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 20) return;
        try
        {
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MenuTypographyAuthoring.FontPath);
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            Require(font && menu, "Menu and native Exo font loaded.");
            Check(menu.transform);
            Capture("layout-main-menu.png");
            menu.Play();
            Check(menu.transform);
            Capture("layout-game-modes.png");
            menu.Back();
            menu.OpenGarage();
            int carCount = Enum.GetValues(typeof(GarageCar)).Length;
            for (int car = 0; car < carCount; car++)
            {
                menu.PreviewGarageIndex(car);
                Check(menu.transform);
                if (car == carCount - 1) Capture("layout-garage.png");
                menu.OpenCustomize();
                for (int category = 0; category < MainMenuController.TunesCategory + 1; category++)
                {
                    menu.ChooseCategory(category);
                    Check(menu.transform);
                    menu.ApplyCustomize();
                    Check(menu.transform);
                    if (car == carCount - 1) Capture("layout-customize-" + category + ".png");
                }
                menu.CloseCustomize();
                menu.OpenUpgrade();
                menu.OpenEngineCategory();
                Check(menu.transform);
                menu.PreviewEngine(GarageEngines.Turbo);
                Check(menu.transform);
                menu.EquipEngine();
                Check(menu.transform);
                if (car == carCount - 1) Capture("layout-upgrade.png");
                menu.CloseUpgrade();
            }
            Results.Add("PASS: all selectable cars, customization categories and engine previews use native Exo 2 ExtraBold Italic.");
            menu.Back();
            menu.OpenSettings();
            Check(menu.transform);
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                "exo-ui-settings-runtime.png", true);

            var pauseHost = new GameObject("Pause font validation");
            var pause = pauseHost.AddComponent<TrackPauseMenu>();
            typeof(TrackPauseMenu).GetMethod("Pause", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pause, null);
            Check(pauseHost.transform);
            typeof(TrackPauseMenu).GetMethod("Resume", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pause, null);
            Object.Destroy(pauseHost);
            Results.Add("PASS: dynamically generated pause/settings UI uses the same Exo font.");

            var loadingHost = new GameObject("Loading font validation");
            var type = typeof(MainMenuController).Assembly.GetType("TrackLoadingScreen");
            Activator.CreateInstance(type, new object[] { loadingHost.transform, null, null });
            var legacy = loadingHost.GetComponentsInChildren<Text>(true);
            Require(legacy.Length > 0, "Legacy loading label exists.");
            foreach (var label in legacy)
                Require(label.font == font.sourceFontFile && label.fontStyle == FontStyle.Normal,
                    "Loading text uses native Exo outlines, not the builtin fallback.");
            Object.Destroy(loadingHost);
            Results.Add("PASS: loading overlay legacy Text uses the bundled native Exo source font.");
            Results.Add(labels + " live TMP label checks passed.");
            Results.Add(MenuTextBoundsAssertions.GlyphChecks + " rendered glyph-corner checks: inside text bounds, clear of icons/card slopes, inside menu frames.");
            Finish(true, "Runtime typography checks passed.");
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void Check(Transform root)
    {
        Canvas.ForceUpdateCanvases();
        foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            Require(label.font == font, "Exo font on " + label.name);
            Require(label.fontStyle == FontStyles.Normal && label.fontWeight == FontWeight.Regular,
                "No synthetic styling on " + label.name);
            if (label.gameObject.activeInHierarchy && !string.IsNullOrEmpty(label.text))
            {
                label.ForceMeshUpdate(true, true);
                Require(!label.isTextOverflowing, "Text fits its rectangle: " + label.name + " = " + label.text);
                MenuTextBoundsAssertions.Check(label);
            }
            labels++;
        }
    }

    private static void Capture(string name)
    {
        MainMenuBuilder.CapturePreview();
        File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"), name, true);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish(bool success, string message)
    {
        if (finished) return;
        finished = true;
        SessionState.SetBool(Running, false);
        Results.Add((success ? "PASS: " : "FAIL: ") + message);
        File.WriteAllLines("ExoRuntime.result", Results);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
