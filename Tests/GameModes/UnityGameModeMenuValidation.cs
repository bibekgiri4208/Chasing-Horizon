using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Copy into Assets/Editor in a disposable project, then run -batchmode
// -executeMethod UnityGameModeMenuValidation.Run (without -quit).
public static class UnityGameModeMenuValidation
{
    private const string Running = "GameModeMenuValidation.Running";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch editor.");
        PlayerSettings.companyName = "Chasing Horizon Game Mode Validation";
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    public static void CaptureLayout()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch editor.");
        MainMenuBuilder.RefreshGameModeMenu();
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        menu.Play();
        ValidateLayout(menu);
        MainMenuBuilder.CapturePreview();
        File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
            "GameModeMenu.png", true);
    }

    private static void ValidateLayout(MainMenuController menu)
    {
        var first = (RectTransform)menu.alpineButton.transform;
        var touge = (RectTransform)menu.tougeButton.transform;
        var second = (RectTransform)menu.trainingButton.transform;
        var back = (RectTransform)menu.gameModeBack.transform;
        foreach (var rect in new[] { touge, second, back })
        {
            Require(Mathf.Approximately(rect.anchoredPosition.x, first.anchoredPosition.x),
                rect.name + " shares the left alignment");
            Require(Mathf.Approximately(rect.sizeDelta.x, first.sizeDelta.x),
                rect.name + " shares the same width");
        }
        Require(Mathf.Approximately(first.sizeDelta.y, second.sizeDelta.y), "Map buttons have equal height");
        Require(first.anchoredPosition.y - first.sizeDelta.y - touge.anchoredPosition.y >= 16 &&
            touge.anchoredPosition.y - touge.sizeDelta.y - second.anchoredPosition.y >= 16,
            "Map buttons leave room for focus outlines");
        Require(second.anchoredPosition.y - second.sizeDelta.y - back.anchoredPosition.y >= 24,
            "Back is separated from the map choices");
        var surround = (RectTransform)menu.gameModePanel.transform.Find("Mode surround");
        var outline = (Vector2[])typeof(GaragePanelGraphic).GetField("Customize",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        foreach (var rect in new[] { first, touge, second, back })
        {
            // Include the focused button's rightward motion, 1.018 scale,
            // white outline and shadow, rather than checking only its hit box.
            Vector2 topLeft = rect.anchoredPosition - surround.anchoredPosition;
            foreach (float x in new[] { -16f, rect.sizeDelta.x + 32f })
                foreach (float y in new[] { -16f, rect.sizeDelta.y + 22f })
                {
                    Vector2 point = new Vector2((topLeft.x + x) / surround.sizeDelta.x * 722,
                        (-topLeft.y + y) / surround.sizeDelta.y * 562);
                    bool inside = false;
                    for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
                    {
                        Vector2 a = outline[i], b = outline[j];
                        if ((a.y > point.y) != (b.y > point.y) &&
                            point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                            inside = !inside;
                    }
                    Require(inside, rect.name + " stays inside the shaped border including its focus effect");
                }
        }
        int visibleLabels = 0;
        foreach (var text in menu.gameModePanel.GetComponentsInChildren<TMP_Text>())
            if (!string.IsNullOrWhiteSpace(text.text)) visibleLabels++;
        Require(visibleLabels == 5, "Only the title, three map names and Back have visible text");
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        stage = frames = 0;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Debug.Log("PASS: " + message);
    }

    private static void FocusIs(Selectable target, string message) =>
        Require(EventSystem.current.currentSelectedGameObject == target.gameObject, message);

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - started > 150)
                throw new TimeoutException("Game mode validation timed out at stage " + stage);
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || ++frames < 20) return;
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            switch (stage)
            {
                case 0:
                    Require(menu && menu.navigation.activeSelf && !menu.gameModePanel.activeSelf,
                        "Main menu starts with game modes hidden");
                    Require(Application.CanStreamedLevelBeLoaded("Track") &&
                        Application.CanStreamedLevelBeLoaded("Alpine Endless") &&
                        Application.CanStreamedLevelBeLoaded("Touge Downhill"), "All destinations are in the build");
                    menu.playButton.onClick.Invoke();
                    Require(menu.gameModePanel.activeSelf && !menu.navigation.activeSelf &&
                        !menu.garagePanel.activeSelf && !menu.settingsPanel.activeSelf,
                        "Play opens only the game mode panel without loading");
                    FocusIs(menu.alpineButton, "Alpine Endless is focused first");
                    ValidateLayout(menu);
                    menu.MoveSelection(false);
                    FocusIs(menu.tougeButton, "Down focuses Touge Downhill");
                    menu.MoveSelection(false);
                    FocusIs(menu.trainingButton, "Down focuses Training Track");
                    menu.CycleFocus(1);
                    FocusIs(menu.gameModeBack, "Tab focuses Back");
                    menu.MoveSelection(false);
                    FocusIs(menu.alpineButton, "Navigation wraps from Back to Alpine");
                    menu.MoveSelection(true);
                    FocusIs(menu.gameModeBack, "Up wraps from Alpine to Back");
                    EventSystem.current.SetSelectedGameObject(null);
                    menu.MoveSelection(false);
                    FocusIs(menu.alpineButton, "Lost focus recovers to Alpine, not hidden Play");
                    foreach (var button in menu.gameModePanel.GetComponentsInChildren<Button>())
                    {
                        Require(button.onClick.GetPersistentEventCount() == 1,
                            button.name + " has one persistent click action");
                        Require(button.GetComponent<MenuButtonMotion>(), button.name + " has focus animation");
                    }
                    Canvas.ForceUpdateCanvases();
                    foreach (var label in menu.gameModePanel.GetComponentsInChildren<TMP_Text>())
                    {
                        label.ForceMeshUpdate();
                        Require(label.preferredWidth <= label.rectTransform.rect.width + 1,
                            label.name + " fits its label width");
                    }
                    var serialized = new SerializedObject(menu);
                    var destination = serialized.FindProperty("raceScene");
                    string originalDestination = destination.stringValue;
                    destination.stringValue = "Missing Game Mode Validation Scene";
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    menu.alpineButton.onClick.Invoke();
                    Require(menu.gameModePanel.activeSelf && !TrackSceneLoader.IsLoading &&
                        !string.IsNullOrEmpty(menu.gameModeStatus.text),
                        "An unavailable map keeps selection open and shows an error");
                    destination.stringValue = originalDestination;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    menu.gameModeBack.onClick.Invoke();
                    Require(menu.navigation.activeSelf && !menu.gameModePanel.activeSelf, "Back closes mode selection");
                    FocusIs(menu.playButton, "Back restores Play focus");
                    menu.Play();
                    Require(menu.gameModeStatus.text == "", "Reopening selection clears a previous error");
                    // Capture while the authored mode panel is visible.
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        MainMenuBuilder.CapturePreview();
                        File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                            "GameModeMenu.png", true);
                    }
                    menu.trainingButton.onClick.Invoke();
                    stage = 1;
                    frames = 0;
                    break;
                case 1:
                    if (SceneManager.GetActiveScene().name != "Track" || TrackSceneLoader.IsLoading) return;
                    Require(UnityEngine.Object.FindAnyObjectByType<ArcadeCarController>(),
                        "Training Track loads a playable car");
                    SceneManager.LoadScene("Main menu");
                    stage = 2;
                    frames = 0;
                    break;
                case 2:
                    if (!menu || SceneManager.GetActiveScene().name != "Main menu") return;
                    Require(menu.navigation.activeSelf && !menu.gameModePanel.activeSelf,
                        "Returning from Training Track resets menu state");
                    menu.Play();
                    menu.Back(); // The same action used by Escape/controller B.
                    Require(menu.navigation.activeSelf && !menu.gameModePanel.activeSelf,
                        "Cancel action returns without starting a drive");
                    menu.Play();
                    menu.alpineButton.onClick.Invoke();
                    stage = 3;
                    frames = 0;
                    break;
                case 3:
                    if (SceneManager.GetActiveScene().name != "Alpine Endless" || TrackSceneLoader.IsLoading) return;
                    var course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                    if (!course || !course.StartupReady) return;
                    Require(course.driver, "Alpine Endless loads and follows the playable car");
                    SceneManager.LoadScene("Main menu");
                    stage = 4;
                    frames = 0;
                    break;
                case 4:
                    if (!menu || SceneManager.GetActiveScene().name != "Main menu") return;
                    menu.Play();
                    menu.tougeButton.onClick.Invoke();
                    stage = 5;
                    frames = 0;
                    break;
                case 5:
                    if (SceneManager.GetActiveScene().name != "Touge Downhill" || TrackSceneLoader.IsLoading) return;
                    var tougeCourse = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                    if (!tougeCourse || !tougeCourse.StartupReady) return;
                    Require(tougeCourse.tougeDownhill && tougeCourse.driver && tougeCourse.driver.enabled,
                        "Touge Downhill loads and releases the selected car");
                    Finish(true, "PASS: Play selection, all three destinations, labels, focus, wrap, Back, cancel and return.");
                    break;
            }
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void Finish(bool success, string result)
    {
        EditorApplication.update -= Tick;
        SessionState.SetBool(Running, false);
        File.WriteAllText("GameModeMenuValidation.result", result);
        Debug.Log(result);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
