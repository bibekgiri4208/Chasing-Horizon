using System;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Copy to Assets/Editor in a disposable copy; run -batchmode -executeMethod
// UnitySettingsValidation.Run with graphics enabled and without -quit.
public static class UnitySettingsValidation
{
    private const string Key = "ChasingHorizon.SettingsTest";
    private static IEnumerator test;
    private static double timeout;
    private static int lastFrame;
    private static MainMenuController menu;
    private static KeyboardState keys;
    private static GamepadState buttons;
    private static GameObject Selected => EventSystem.current.currentSelectedGameObject;
    private static UniversalRenderPipelineAsset Pipeline => (UniversalRenderPipelineAsset)QualitySettings.renderPipeline;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run on an isolated batch copy.");
        PlayerSettings.companyName = "Chasing Horizon Settings Validation";
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        PlayerPrefs.DeleteKey("Graphics.v2");
        PlayerPrefs.DeleteKey("Display.EditorPreview.v1");
        PlayerPrefs.SetString("Graphics.v1", "{\"fps\":144,\"sync\":true,\"baseLevel\":2,\"shadows\":3,\"textures\":2,\"effects\":2,\"aa\":3,\"post\":true}");
        PlayerPrefs.DeleteKey("Menu.MasterVolume");
        PlayerPrefs.Save();
        SessionState.SetInt(Key, 1);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        int stage = SessionState.GetInt(Key, 0);
        if (stage == 0) return;
        timeout = EditorApplication.timeSinceStartup + 210;
        test = Check();
        InputSystem.settings = Object.Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var pad = InputSystem.AddDevice<Gamepad>();
        InputSystem.onBeforeUpdate += () =>
        {
            if (!Application.isPlaying || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            InputSystem.QueueStateEvent(keyboard, keys);
            InputSystem.QueueStateEvent(pad, buttons);
        };
        EditorApplication.update += Tick;
        Application.logMessageReceived += Log;
    }

    private static void Log(string message, string stack, LogType type)
    {
        if (type is LogType.Error or LogType.Exception or LogType.Assert &&
            !stack.Contains("UnityEditor.Search.SearchDatabase")) Finish(1, message + "\n" + stack);
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > timeout) throw new TimeoutException();
            if (!EditorApplication.isPlaying || lastFrame == Time.frameCount || Time.frameCount < 12) return;
            lastFrame = Time.frameCount;
            if (!test.MoveNext()) Finish(0, "PASS: Settings screen");
        }
        catch (Exception e) { Finish(1, e.ToString()); }
    }

    private static void Finish(int result, string message)
    {
        Application.logMessageReceived -= Log;
        EditorApplication.update -= Tick;
        SessionState.EraseInt(Key);
        Debug.Log("SETTINGS TEST: " + message);
        EditorApplication.Exit(result);
    }

    private static void Require(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException(description + " (focus: " + Selected?.name + ")");
        Debug.Log("SETTINGS PASS: " + description);
    }

    private static Button Find(string name) => menu.settingsPanel.GetComponentsInChildren<Button>().Single(b => b.name == name);
    private static void Click(string name) => Find(name).onClick.Invoke();
    private static bool Has(string text) => menu.settingsPanel.GetComponentsInChildren<TMP_Text>().Any(t => t.text == text);

    private static IEnumerator Check()
    {
        menu = Object.FindAnyObjectByType<MainMenuController>();
        menu.navigation.transform.Find("Settings").GetComponent<Button>().onClick.Invoke();
        yield return null;
        GameObject instance = menu.settingsPanel;
        Require(!menu.navigation.activeSelf && Selected.name == "Graphics", "Graphics selected on entry");
        Require(Object.FindObjectsByType<EventSystem>().Length == 1, "Single EventSystem");
        var camera = Camera.main.GetUniversalAdditionalCameraData();
        Require(Has("Ultra") && Pipeline.renderScale == 1.5f && Pipeline.mainLightShadowmapResolution == 4096 &&
            Pipeline.msaaSampleCount == 4 && Camera.main.allowMSAA &&
            camera.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing &&
            camera.antialiasingQuality == AntialiasingQuality.High && !QualitySettings.realtimeReflectionProbes &&
            QualitySettings.lodBias == 2 && !QualitySettings.streamingMipmapsActive &&
            QualitySettings.vSyncCount == 0 && Application.targetFrameRate == -1, "Original PC graphics and timing after migration");
        foreach (var (width, height) in new[] { (1920,1080), (1280,720), (2560,1440), (3840,2160), (1920,1200), (3440,1440) })
            Capture("graphics", width, height);
        var dimensions = new Vector2Int(Screen.width, Screen.height);
        var scale = Find("Render Scale");
        EventSystem.current.SetSelectedGameObject(scale.gameObject);
        menu.NavigateHorizontal(false);
        Require(Has("140%") && Has("Custom") && Pipeline.renderScale == 1.4f &&
            Pipeline.msaaSampleCount == 4 && new Vector2Int(Screen.width, Screen.height) == dimensions,
            "Render scale changes the world without changing display size or MSAA");
        yield return null;
        menu.NavigateHorizontal(true);
        Require(Has("150%") && Has("Ultra") && Pipeline.renderScale == 1.5f, "Restoring scale recovers Ultra");
        keys = new KeyboardState(UnityEngine.InputSystem.Key.Escape);
        yield return null;
        keys = default;
        yield return null;
        Require(Selected.name == "Graphics" && instance.activeSelf, "Escape returns from a value to categories");
        keys = new KeyboardState(UnityEngine.InputSystem.Key.RightArrow);
        float heldUntil = Time.realtimeSinceStartup + .55f;
        do { yield return null; } while (Time.realtimeSinceStartup < heldUntil);
        keys = default;
        yield return null;
        Require(Selected.name == "Render Scale" && Has("150%"), "Held Right enters remembered row without changing it");
        buttons = new GamepadState().WithButton(GamepadButton.East);
        yield return null;
        buttons = default;
        yield return null;
        Require(Selected.name == "Graphics", "Gamepad B returns to categories");
        keys = new KeyboardState(UnityEngine.InputSystem.Key.DownArrow);
        yield return null;
        keys = default;
        yield return null;
        Require(Selected.name == "Camera" && !Has("DISPLAY"), "Keyboard changes page on focus");
        buttons = new GamepadState().WithButton(GamepadButton.South);
        yield return null;
        buttons = default;
        yield return null;
        Require(!Has("DISPLAY") && Has("Camera") && instance.GetComponentsInChildren<TMP_Text>().Length == 9, "Pad submit, empty Camera");
        buttons = new GamepadState().WithButton(GamepadButton.RightShoulder);
        yield return null;
        buttons = default;
        yield return null;
        Require(Selected.name == "Audio" && Has("SFX Volume"), "Bumper cycles categories");
        keys = new KeyboardState(UnityEngine.InputSystem.Key.Tab);
        yield return null;
        keys = default;
        yield return null;
        Require(Selected.name == "Controls" && Has("Handbrake"), "Tab cycles categories");
        Click("Others");
        Require(instance.GetComponentsInChildren<TMP_Text>().Length == 9, "Empty Others");
        Click("Controls");
        yield return null;
        var scroll = instance.GetComponentInChildren<ScrollRect>();
        menu.MoveSelection(false);
        Require(Has("Handbrake") && Has("Shift up / down · Drag Race") && scroll.verticalNormalizedPosition < 1, "Controls scroll");
        scroll.verticalNormalizedPosition = 1;
        yield return null;
        Capture("controls", 1920, 1080);
        scroll.verticalNormalizedPosition = 0;
        yield return null;
        Capture("gamepad", 1920, 1080);
        Click("Audio");
        var volume = instance.GetComponentInChildren<Slider>();
        bool muted = Environment.GetCommandLineArgs().Contains("-noaudio");
        volume.value = 0;
        Require((muted || AudioListener.volume == 0) && Has("0%") && PlayerPrefs.GetFloat("Menu.MasterVolume") == 0,
            muted ? "SFX zero preference" : "SFX mute");
        volume.value = .32f;
        menu.NavigateHorizontal(true);
        Require((muted || Mathf.Approximately(AudioListener.volume, .37f)) && Has("37%") &&
            Mathf.Approximately(PlayerPrefs.GetFloat("Menu.MasterVolume"), .37f), "SFX feedback");
        Capture("audio", 1920, 1080);
        Click("Graphics");
        Require(Selected.name == "Render Scale", "Page change retains last graphics row");
        for (int i = 0; i < 5; i++) menu.MoveSelection(true);
        Require(Selected.name == "Display Mode", "Graphics row navigation");
        menu.MoveSelection(true);
        Require(Selected.name == "Post Processing", "Graphics rows wrap");
        menu.MoveSelection(false);
        yield return null;
        EventSystem.current.SetSelectedGameObject(null);
        yield return null;
        Require(Selected.name == "Display Mode", "Background click restores focus");
        Require(Has("Windowed"), "Game view initial window mode");
        menu.NavigateHorizontal(true);
        Require(Has("Borderless") && Selected.name == "Display Mode" && !Has("Keep"), "Editor shows selected mode immediately without a false confirmation");
        yield return null;
        Capture("editor-preview", 1920, 1080);
        menu.NavigateHorizontal(true);
        Require(Has("Exclusive Fullscreen"), "Editor can cycle past Borderless");
        menu.NavigateHorizontal(true);
        Require(Has("Windowed"), "Editor can return to Windowed");
        var display = Find("Display Mode");
        var pointer = new PointerEventData(EventSystem.current)
            { position = display.transform.TransformPoint(new Vector3(160, -22, 0)) };
        ExecuteEvents.Execute(display.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        Require(Has("Windowed"), "Clicking a row label does not change mode");
        pointer.position = display.transform.TransformPoint(new Vector3(1040, -22, 0));
        ExecuteEvents.Execute(display.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        Require(Has("Borderless"), "Display right arrow selects Borderless");
        pointer.position = display.transform.TransformPoint(new Vector3(660, -22, 0));
        ExecuteEvents.Execute(display.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        Require(Has("Windowed"), "Display left arrow selects Windowed");
        pointer.delta = Vector2.right;
        ExecuteEvents.Execute(Find("Resolution").gameObject, pointer, ExecuteEvents.pointerMoveHandler);
        Require(Selected.name == "Resolution", "Mouse and keyboard share focus");
        pointer.delta = Vector2.zero;
        ExecuteEvents.Execute(display.gameObject, pointer, ExecuteEvents.pointerMoveHandler);
        Require(Selected.name == "Resolution", "Stationary pointer does not steal focus");
        menu.MoveSelection(false);
        menu.NavigateHorizontal(true);
        Require(QualitySettings.vSyncCount == 1 && Application.targetFrameRate == -1, "V-Sync on");
        Click("Frame Limit");
        Require(Application.targetFrameRate == -1 && Has("30 FPS"), "V-Sync overrides the limit");
        Click("V-Sync");
        Require(QualitySettings.vSyncCount == 0 && Application.targetFrameRate == 30, "Frame cap");
        for (int i = 0; i < 8; i++) Click("Frame Limit");
        Require(Application.targetFrameRate == -1, "Unlimited");
        Click("Overall Quality");
        Require(Pipeline.renderScale < .8f && Pipeline.mainLightShadowmapResolution == 512 &&
            !camera.renderPostProcessing && QualitySettings.globalTextureMipmapLimit == 2, "Low budget");
        Click("Overall Quality");
        Require(Has("Medium") && Pipeline.renderScale == .85f && Pipeline.mainLightShadowmapResolution == 1024 &&
            camera.renderPostProcessing && QualitySettings.globalTextureMipmapLimit == 1, "Medium budget");
        Click("Overall Quality");
        Require(Has("High") && Pipeline.renderScale == 1 && Pipeline.mainLightShadowmapResolution == 2048 &&
            camera.renderPostProcessing && QualitySettings.globalTextureMipmapLimit == 0, "High budget");
        Click("Overall Quality");
        Require(Pipeline.renderScale == 1.5f && Pipeline.mainLightShadowmapResolution == 4096, "Ultra budget");
        Click("Overall Quality");
        Click("Shadows");
        Require(Has("Custom") && Pipeline.mainLightShadowmapResolution == 1024, "Custom shadows");
        for (int i = 0; i < 3; i++) Click("Shadows");
        Require(!camera.renderShadows && Pipeline.shadowDistance == 0, "Shadows disabled");
        Click("Textures");
        Require(QualitySettings.globalTextureMipmapLimit == 1, "Texture mip limit");
        Click("Effects");
        Click("Post Processing");
        Require(camera.renderPostProcessing, "Post-processing restored");
        for (int i = 0; i < 8; i++)
        {
            Click("Anti-Aliasing");
            Debug.Log($"SETTINGS AA: {camera.antialiasing}, MSAA {Pipeline.msaaSampleCount}");
            yield return null;
            if (Pipeline.msaaSampleCount == 1 && camera.antialiasing == AntialiasingMode.None) break;
        }
        var sync = Find("V-Sync");
        var point = sync.transform.TransformPoint(new Vector3(980, -22, 0));
        ExecuteEvents.Execute(sync.gameObject, new PointerEventData(EventSystem.current) { position = point },
            ExecuteEvents.pointerClickHandler);
        Require(QualitySettings.vSyncCount == 1 && Application.targetFrameRate == -1, "Pointer toggle");
        Click("V-Sync");
        Click("Overall Quality");
        Click("Render Scale");
        menu.Back();
        menu.OpenSettings();
        Require(menu.settingsPanel == instance && Has("Custom") && Has("75%") && Has("Unlimited"), "Reuse, persistence and Back");
        menu.Back();
        SceneManager.LoadScene("Track");
        yield return null;
        yield return null;
        Require(Camera.main.GetComponent<RacingChaseCamera>() && Pipeline.shadowDistance == 24 &&
            Pipeline.renderScale == .75f && !Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing,
            "Gameplay scene applies custom scale and Low shadow budget");
    }

    private static void Capture(string page, int width, int height)
    {
        var canvas = menu.settingsPanel.GetComponentInParent<Canvas>();
        var scaler = canvas.GetComponent<CanvasScaler>();
        var go = new GameObject("Settings preview camera");
        var camera = go.AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true; // Exclude the 3D atmosphere pass, as in ScreenSpaceOverlay.
        camera.allowHDR = camera.allowMSAA = false;
        camera.cullingMask = 1 << canvas.gameObject.layer;
        camera.clearFlags = CameraClearFlags.SolidColor;
        var target = new RenderTexture(width, height, 24);
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        float scale = canvas.scaleFactor;
        try
        {
            camera.targetTexture = target;
            scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            canvas.scaleFactor = Mathf.Min(width / 1672f, height / 941f);
            foreach (var item in canvas.GetComponentsInChildren<Graphic>()) item.SetAllDirty();
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes($"{page}-{width}x{height}.png", image.EncodeToPNG());
            int x = Mathf.RoundToInt(width * .5f - 766 * canvas.scaleFactor);
            int y = Mathf.RoundToInt(height * .5f + 392 * canvas.scaleFactor);
            Require(image.GetPixel(2, 2).b < .2f && image.GetPixel(x, y).r > .5f,
                "Opaque settings frame " + width + "x" + height);
        }
        finally
        {
            RenderTexture.active = previous;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            canvas.scaleFactor = scale;
            scaler.enabled = true;
            camera.targetTexture = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
        }
    }
}
