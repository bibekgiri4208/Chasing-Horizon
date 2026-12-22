using System;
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

// Run in a silent disposable project with -batchmode -noaudio
// -executeMethod UnityMenuButtonDesignValidation.Run (without -quit).
public static class UnityMenuButtonDesignValidation
{
    private const string RunningKey = "ChasingHorizon.ButtonDesignValidation";
    private static int frame, step;
    private static double started;
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static TMP_FontAsset[] fonts;
    private static TMP_Text[] labels;
    private static FontStyles[] styles;
    private static FontWeight[] weights;
    private static float[] fontLimits;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Button Design Validation";
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        var buttons = menu.navigation.GetComponentsInChildren<Button>(true);
        Require(buttons.Length == 4, "Four main navigation buttons.");
        foreach (var button in buttons)
        {
            Require(button.targetGraphic is MenuCardGraphic card && card.navigationCard, "Navigation card: " + button.name);
            Require(button.onClick.GetPersistentEventCount() == 1, "Original click action: " + button.name);
            CheckMesh(button.GetComponent<MenuCardGraphic>(), button == menu.playButton);
        }
        SessionState.SetBool(RunningKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        frame = step = 0;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > 100)
        {
            Finish(false, "Timed out.");
            return;
        }
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling || ++frame < 20) return;
        try
        {
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            var buttons = menu.navigation.GetComponentsInChildren<Button>(true);
            if (step == 0)
            {
                labels = menu.navigation.GetComponentsInChildren<TMP_Text>(true);
                fonts = labels.Select(label => label.font).ToArray();
                styles = labels.Select(label => label.fontStyle).ToArray();
                weights = labels.Select(label => label.fontWeight).ToArray();
                fontLimits = labels.Select(label => label.fontSizeMax).ToArray();
                Require(EventSystem.current.currentSelectedGameObject == menu.playButton.gameObject, "Initial Play focus.");
                Capture("menu-buttons-play.png");
            }
            else if (step <= buttons.Length)
            {
                int index = step - 1;
                for (int i = 0; i < buttons.Length; i++)
                {
                    var card = buttons[i].GetComponent<MenuCardGraphic>();
                    bool red = (bool)typeof(MenuCardGraphic).GetProperty("PrimaryLook", Private).GetValue(card);
                    Require(red == (i == index), "Exactly one red row after hover: " + buttons[index].name);
                    CheckMesh(card, red);
                }
                CheckFonts();
                if (index == 1) Capture("menu-buttons-garage-hover.png");
            }
            else
            {
                menu.MoveSelection(true);
                Require(EventSystem.current.currentSelectedGameObject == buttons[2].gameObject, "Keyboard/controller focus still moves up.");
                var disabled = buttons[1];
                disabled.interactable = false;
                ExecuteEvents.Execute(disabled.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                Require(EventSystem.current.currentSelectedGameObject == buttons[2].gameObject, "Disabled buttons ignore hover.");
                disabled.interactable = true;
                menu.playButton.onClick.Invoke();
                Require(menu.gameModePanel.activeSelf && !menu.navigation.activeSelf, "Play still opens game modes.");
                menu.gameModeBack.onClick.Invoke();
                Require(menu.navigation.activeSelf, "Back restores main navigation.");
                CheckFonts();
                Finish(true, "PASS: Four reference-style vector cards; silver/red gradients, inset red keyline and mountain mesh; " +
                    "single-row pointer hover, keyboard/controller navigation, disabled hover, Play/Back actions; " +
                    "existing font assets, styles, weights and size limits preserved. Captured Play and Garage hover previews.");
                return;
            }

            if (step < buttons.Length)
            {
                ExecuteEvents.Execute(buttons[step].gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                Require(EventSystem.current.currentSelectedGameObject == buttons[step].gameObject, "Pointer enter focuses " + buttons[step].name);
            }
            step++;
            frame = 0;
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void CheckFonts()
    {
        for (int i = 0; i < labels.Length; i++)
            Require(labels[i].font == fonts[i] && labels[i].fontStyle == styles[i] &&
                labels[i].fontWeight == weights[i] && labels[i].fontSizeMax == fontLimits[i],
                "Typography unchanged: " + labels[i].name);
    }

    private static void CheckMesh(MenuCardGraphic card, bool red)
    {
        using (var helper = new VertexHelper())
        {
            typeof(MenuCardGraphic).GetMethod("OnPopulateMesh", Private).Invoke(card, new object[] { helper });
            Require(helper.currentVertCount > 100 && helper.currentVertCount < 2000, "Bounded vector geometry.");
            bool keyline = false, face = false, silver = false, watermark = false;
            var vertex = new UIVertex();
            for (int i = 0; i < helper.currentVertCount; i++)
            {
                helper.PopulateUIVertex(ref vertex, i);
                Require(!float.IsNaN(vertex.position.x) && !float.IsNaN(vertex.position.y), "Finite vertices.");
                Color32 c = vertex.color;
                keyline |= c.r > 235 && c.g > 20 && c.g < 90 && c.a == 255;
                face |= c.r > 150 && c.g < 20 && c.a == 255;
                silver |= c.r > 200 && c.g > 200 && c.b >= c.r && c.a == 255;
                watermark |= c.r > 240 && c.g > 40 && c.a >= 100 && c.a <= 125;
            }
            Require(red ? keyline && face && watermark : silver && !keyline && !watermark,
                red ? "Red face, inset keyline and mountain watermark." : "Neutral cool silver face only.");
        }
    }

    private static void Capture(string file)
    {
        MainMenuBuilder.CapturePreview();
        File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"), file, true);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish(bool success, string message)
    {
        SessionState.SetBool(RunningKey, false);
        EditorApplication.update -= Tick;
        File.WriteAllText("MenuButtonDesign.result", message);
        if (!success) Debug.LogError(message);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
