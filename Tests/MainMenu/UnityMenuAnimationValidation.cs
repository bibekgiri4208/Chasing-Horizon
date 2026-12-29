using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Copy into a silent disposable project's Assets/Editor folder. Run with
// -batchmode -noaudio -executeMethod UnityMenuAnimationValidation.Run, no -quit.
public static class UnityMenuAnimationValidation
{
    private const string RunningKey = "ChasingHorizon.MenuAnimationValidation";
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static IEnumerator<float> checks;
    private static double started, next;
    private static bool finished;
    private static MainMenuController menu;
    private static readonly List<string> Results = new List<string>();

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Animation Validation";
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(RunningKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        started = EditorApplication.timeSinceStartup;
        next = 0;
        finished = false;
        checks = null;
        Results.Clear();
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void OnLog(string condition, string trace, LogType type)
    {
        if (condition.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) &&
            trace.Contains("UnityEditor.Search.SearchDatabase")) return;
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            Finish(false, condition + "\n" + trace);
    }

    private static void Tick()
    {
        if (finished) return;
        if (EditorApplication.timeSinceStartup - started > 150) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < next) return;
        try
        {
            if (checks == null) checks = Check().GetEnumerator();
            if (!checks.MoveNext()) { Finish(true, "PASS: Main menu animation validation."); return; }
            next = EditorApplication.timeSinceStartup + checks.Current;
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static IEnumerable<float> Check()
    {
        yield return .8f;
        menu = Object.FindAnyObjectByType<MainMenuController>();
        Require(menu && menu.navigation.activeSelf, "Main navigation is ready.");
        var panels = new[] { menu.navigation, menu.gameModePanel, menu.garagePanel, menu.customizePanel,
            menu.upgradePanel };
        foreach (var panel in panels) Require(panel && panel.GetComponent<MenuPanelMotion>(), "Panel animation: " + panel.name);
        var labels = menu.GetComponentsInChildren<TMP_Text>(true);
        var fonts = labels.Select(label => label.font).ToArray();
        var styles = labels.Select(label => label.fontStyle).ToArray();
        var sizes = labels.Select(label => label.fontSizeMax).ToArray();
        CheckSettled(menu.navigation);
        var buttons = menu.navigation.GetComponentsInChildren<Button>();
        var first = buttons[0].GetComponent<MenuButtonMotion>();
        var last = buttons[3].GetComponent<MenuButtonMotion>();
        Require(Field<float>(first, "entranceDelay") < Field<float>(last, "entranceDelay"), "Navigation entrance is staggered.");

        var hovered = buttons[1];
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(hovered.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        yield return .2f;
        Require(EventSystem.current.currentSelectedGameObject == hovered.gameObject, "Hover still selects one main row.");
        ExecuteEvents.Execute(hovered.gameObject, pointer, ExecuteEvents.pointerDownHandler);
        yield return .14f;
        Require(hovered.transform.localScale.x < 1f, "Pointer-down compresses the button.");
        ExecuteEvents.Execute(hovered.gameObject, pointer, ExecuteEvents.pointerUpHandler);
        hovered.GetComponent<MenuButtonMotion>().OnSubmit(new BaseEventData(EventSystem.current));
        yield return .32f;
        Require(hovered.transform.localScale.x > 1f && hovered.transform.localScale.x < 1.05f, "Release/submit settles to focused scale.");
        Results.Add("PASS: Staggered entrance, hover selection, press/release and submit feedback.");

        Time.timeScale = 0f;
        menu.Play();
        CheckStarting(menu.gameModePanel);
        Require(!menu.navigation.activeSelf && EventSystem.current.currentSelectedGameObject == menu.alpineButton.gameObject,
            "Panel switching and input focus are immediate.");
        yield return .75f;
        CheckSettled(menu.gameModePanel);
        CheckRedHoverPolicy(menu.gameModePanel);
        ExecuteEvents.Execute(menu.tougeButton.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        yield return .2f;
        var hoveredCard = menu.tougeButton.GetComponent<MenuCardGraphic>();
        Require((bool)typeof(MenuCardGraphic).GetProperty("PrimaryLook", Private).GetValue(hoveredCard) &&
            menu.tougeButton.GetComponentInChildren<TMP_Text>().color == Color.white,
            "Play menu pointer hover uses the customization-style red face and white text.");
        var alpineCard = menu.alpineButton.GetComponent<MenuCardGraphic>();
        Require(!alpineCard.primary && !(bool)typeof(MenuCardGraphic).GetProperty("PrimaryLook", Private).GetValue(alpineCard) &&
            menu.alpineButton.GetComponentInChildren<TMP_Text>().color == RallyMenuTheme.Ink,
            "Alpine returns to neutral when another mode is hovered.");
        Require(EventSystem.current.currentSelectedGameObject == menu.tougeButton.gameObject,
            "Pointer hover moves the single mode highlight.");
        ExecuteEvents.Execute(menu.tougeButton.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        menu.MoveSelection(false);
        Require(EventSystem.current.currentSelectedGameObject?.name == "Drag Race",
            "Down from Touge focuses the runtime Drag Race row.");
        menu.MoveSelection(false);
        Require(EventSystem.current.currentSelectedGameObject == menu.trainingButton.gameObject, "Navigation works while timeScale is zero.");
        yield return .2f;
        Require(!(bool)typeof(MenuCardGraphic).GetProperty("PrimaryLook", Private).GetValue(hoveredCard) &&
            !(bool)typeof(MenuCardGraphic).GetProperty("PrimaryLook", Private).GetValue(alpineCard),
            "Neither Alpine nor the previous mode retains its red highlight after keyboard movement.");
        Results.Add("PASS: Alpine is not permanently red; pointer and keyboard share one mode highlight.");
        menu.Back();
        CheckStarting(menu.navigation);
        yield return .75f;
        CheckSettled(menu.navigation);
        Time.timeScale = 1f;
        Results.Add("PASS: Game modes and Back animate with unscaled time, without input delays.");

        menu.OpenGarage();
        CheckStarting(menu.garagePanel);
        yield return .75f;
        CheckSettled(menu.garagePanel);
        EventSystem.current.SetSelectedGameObject(menu.garageSlider.gameObject);
        yield return .3f;
        CheckRedHoverPolicy(menu.garagePanel);
        menu.OpenCustomize();
        CheckStarting(menu.customizePanel);
        yield return .75f;
        CheckSettled(menu.customizePanel);
        foreach (var group in menu.customizeSubmenuGroups)
            Require(Mathf.Abs(group.alpha - .42f) < .001f && !group.interactable,
                "Locked customization alpha and interaction are preserved.");
        menu.ChooseCategory(MainMenuController.WheelsCategory);
        yield return .7f;
        CheckSettled(menu.customizePanel);
        var wheelRows = menu.customizePanel.transform.Find("Wheel Options").GetComponentsInChildren<Button>(true);
        Require(wheelRows.Length > 0 && wheelRows.All(row => row.GetComponent<MenuButtonMotion>()),
            "Runtime wheel options have animated feedback.");
        foreach (var group in menu.customizeSubmenuGroups)
            Require(group.alpha == 1f && group.interactable, "Unlocked groups are not overridden by animations.");
        menu.ChooseCategory(MainMenuController.BodyKitCategory);
        yield return .65f;
        CheckSettled(menu.customizePanel);
        menu.CloseCustomize();
        yield return .65f;
        CheckSettled(menu.garagePanel);
        Results.Add("PASS: Garage, Customize, runtime option reveals, scroll rows and locked/unlocked groups.");

        menu.OpenUpgrade();
        CheckStarting(menu.upgradePanel);
        yield return .7f;
        CheckSettled(menu.upgradePanel);
        CheckRedHoverPolicy(menu.upgradePanel);
        Require(menu.engineOptionGroup.alpha == .42f && !menu.engineOptionGroup.interactable, "Locked engine list stays dimmed.");
        var lockedMotion = menu.engineOptions[0].GetComponent<MenuButtonMotion>();
        lockedMotion.OnPointerDown(pointer);
        Require(!Field<bool>(lockedMotion, "pressed"), "Parent-locked controls ignore press feedback.");
        menu.OpenEngineCategory();
        yield return .7f;
        CheckSettled(menu.upgradePanel);
        Require(menu.engineOptionGroup.alpha == 1f && menu.engineOptionGroup.interactable, "Opening the engine list preserves its state.");
        menu.CloseUpgrade();
        menu.Back();
        menu.OpenSettings();
        var settings = menu.settingsPanel;
        Require(settings.GetComponent<Image>().color.a == 1f, "Settings covers the scene immediately.");
        menu.MoveSelection(false);
        menu.MoveSelection(false);
        menu.NavigateHorizontal(true);
        yield return .7f;
        var volume = settings.GetComponentInChildren<Slider>();
        Require(EventSystem.current.currentSelectedGameObject == volume.gameObject, "Audio focuses SFX.");
        volume.value = .35f;
        yield return .3f;
        Require(settings.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "35%" && t.canvasRenderer.GetAlpha() > .99f),
            "Changed values settle fully visible.");
        Results.Add("PASS: Red hover in Play, Garage and Upgrade; Settings SFX feedback.");

        // Interrupt each entrance before its first frame; no stale tween or
        // coroutine may later move a hidden panel or steal input focus.
        for (int i = 0; i < 3; i++)
        {
            menu.Back();
            menu.OpenGarage();
            menu.OpenCustomize();
            menu.CloseCustomize();
            menu.OpenUpgrade();
            menu.CloseUpgrade();
            menu.Back();
            menu.OpenSettings();
        }
        yield return .8f;
        Require(settings == menu.settingsPanel && EventSystem.current.currentSelectedGameObject.name == "Graphics",
            "Reopening Settings reuses the screen and restores Graphics focus.");
        menu.Back();
        yield return .8f;
        CheckSettled(menu.navigation);
        foreach (var panel in panels)
        {
            var motion = panel.GetComponent<MenuPanelMotion>();
            Require(Vector2.Distance(((RectTransform)panel.transform).anchoredPosition, Field<Vector2>(motion, "origin")) < .01f,
                "Panel restores exactly after interrupted transitions: " + panel.name);
            Require(panel.GetComponent<CanvasGroup>().alpha == 1f, "No panel remains transparent.");
        }
        for (int i = 0; i < labels.Length; i++)
            if (labels[i])
                Require(labels[i].font == fonts[i] && labels[i].fontStyle == styles[i] && labels[i].fontSizeMax == sizes[i],
                    "Typography preserved: " + labels[i].name);
        Results.Add("PASS: Rapid interruptions, exact transform restoration and unchanged fonts/styles/size limits.");
        MainMenuBuilder.CapturePreview();
        File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"), "menu-animation-settled.png", true);
    }

    private static void CheckStarting(GameObject panel)
    {
        Require(panel.activeSelf && panel.GetComponent<CanvasGroup>().alpha == 0f, "Panel begins with a fade: " + panel.name);
        var motion = panel.GetComponent<MenuPanelMotion>();
        Require(Mathf.Abs(((RectTransform)panel.transform).anchoredPosition.x - Field<Vector2>(motion, "origin").x + 28f) < .01f,
            "Panel begins with a short horizontal reveal.");
    }

    private static void CheckRedHoverPolicy(GameObject panel)
    {
        foreach (var motion in panel.GetComponentsInChildren<MenuButtonMotion>(true))
        {
            Require(motion.hoverPrimaryCard && motion.suppressCardFocus,
                "Red hover mode: " + panel.name + "/" + motion.name);
            var card = motion.GetComponent<MenuCardGraphic>();
            if (card) Require(Field<float>(card, "focus") == 0f, "No white card focus band.");
            var target = motion.GetComponent<Selectable>().targetGraphic;
            var outline = target ? target.GetComponent<MenuComicOutline>() : null;
            if (outline) Require(outline.Intensity == 0f, "No white outline on non-card controls.");
        }
    }

    private static void CheckSettled(GameObject panel)
    {
        Require(panel.GetComponent<CanvasGroup>().alpha > .999f, "Panel finishes fully visible: " + panel.name);
        foreach (var motion in panel.GetComponentsInChildren<MenuButtonMotion>())
        {
            var rect = (RectTransform)motion.transform;
            if (motion.GetComponent<MenuCardGraphic>())
            {
                Vector2 delta = rect.anchoredPosition - Field<Vector2>(motion, "origin");
                Require(Mathf.Abs(delta.y) < .01f && delta.x >= -.1f && delta.x <= 7.1f,
                    "No entrance drift or vertical layout changes: " + motion.name);
            }
            var alpha = Field<CanvasGroup>(motion, "entranceGroup");
            if (alpha) Require(alpha.alpha > .999f, "Control finishes visible: " + motion.name);
        }
    }

    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish(bool success, string message)
    {
        if (finished) return;
        finished = true;
        SessionState.SetBool(RunningKey, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        Time.timeScale = 1f;
        Results.Add(message);
        File.WriteAllLines("MenuAnimation.result", Results);
        if (!success) Debug.LogError(message);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
