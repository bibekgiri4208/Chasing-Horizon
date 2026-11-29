using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Run in an isolated project using -batchmode -executeMethod MainMenuValidation.Run.
// Do not pass -quit: the test exits after exercising the menu in Play Mode.
public static class MainMenuValidation
{
    private const string RunningKey = "ChasingHorizon.MenuValidation.Running";
    private static int frame;
    private static bool finished;
    private static float previousVolume;
    private static double started;
    private static Vector3 firstCameraPosition;
    private static float cameraSampleTime;
    private static bool waitingForTrack;
    private static GarageCar previousCar;
    private static int previousSkylineLivery;

    public static void Run()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Run this smoke test in a background batch-mode editor.");
        // Keep slider tests out of the game's real PlayerPrefs namespace.
        PlayerSettings.companyName = "Chasing Horizon UI Validation";
        ValidateSkylineExhaust();
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        ValidateGateStyle();
        ValidateCustomizeChrome();
        SessionState.SetBool(RunningKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        frame = 0;
        cameraSampleTime = -1f;
        finished = false;
        waitingForTrack = false;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void OnLog(string condition, string trace, LogType type)
    {
        // Unity 6000.4 can throw while starting its empty sandbox Search index.
        // This is editor-only and unrelated to the running scene; keep all menu/
        // rendering exceptions fatal.
        if (condition.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) &&
            trace.Contains("UnityEditor.Search.SearchDatabase"))
            return;
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            Finish(false, condition + "\n" + trace);
    }

    private static void Tick()
    {
        if (finished) return;
        if (EditorApplication.timeSinceStartup - started > 90)
        {
            Finish(false, "Timed out entering Play Mode or advancing the test.");
            return;
        }
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        if (++frame < 15) return;
        try
        {
            if (waitingForTrack)
            {
                if (SceneManager.GetActiveScene().name != "Track") return;
                var selection = UnityEngine.Object.FindAnyObjectByType<TrackCarSelection>();
                Require(selection && selection.skyline && selection.skyline.activeInHierarchy,
                    "The equipped Skyline is active on Track");
                Require(selection.redCoupe && !selection.redCoupe.activeInHierarchy &&
                    selection.tofu86 && !selection.tofu86.activeInHierarchy &&
                    selection.bmwM3 && !selection.bmwM3.activeInHierarchy &&
                    selection.roadster && !selection.roadster.activeInHierarchy &&
                    selection.lancerEvo && !selection.lancerEvo.activeInHierarchy,
                    "Only the equipped Skyline is active on Track");
                var body = selection.skyline.transform.Find("Car body");
                var block = new MaterialPropertyBlock();
                (body.Find("Body") ?? body).GetComponent<MeshRenderer>().GetPropertyBlock(block, 0);
                Require(block.GetFloat(GarageLivery.Enabled) == 1f &&
                    SameColor(block.GetColor(GarageLivery.PaintColor), GarageLivery.ColorFor(GarageCar.Skyline, 3)),
                    "Track applies the saved Skyline red paint");
                Finish(true, "PASS: Six-car Garage carousel with in-selector car names, solid paint swatches, " +
                    "preview/cancel/apply, Skyline paint on Track, inked shrine and temple gates, showcase sway, " +
                    "settings, and 4:3/16:9/21:9 framing.");
                return;
            }
            MainMenuController menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Require(menu != null, "Menu controller exists");
            if (cameraSampleTime < 0f)
            {
                firstCameraPosition = menu.menuCamera.transform.position;
                cameraSampleTime = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - cameraSampleTime < .4f) return;
            var swayingPosition = menu.menuCamera.transform.position;
            var swayingRotation = menu.menuCamera.transform.rotation;
            menu.FrameShowcase();
            Require(Vector3.Distance(firstCameraPosition, swayingPosition) > .0005f, "Showcase camera gently moves over time");
            Require(Vector3.Distance(swayingPosition, menu.menuCamera.transform.position) < .06f &&
                Quaternion.Angle(swayingRotation, menu.menuCamera.transform.rotation) < .3f,
                "Sway remains close to the authored framing");
            Require(menu.navigation.activeSelf && !menu.garagePanel.activeSelf && !menu.settingsPanel.activeSelf,
                "Only the navigation is visible at startup");
            Require(EventSystem.current != null, "Event system exists");
            Require(!menu.displayCar.TryGetComponent(out Rigidbody previewBody) || previewBody.isKinematic,
                "Showcase has no driving physics");
            Require(menu.redShowcase.GetComponent<ArcadeCarController>() == null &&
                menu.redShowcase.GetComponent<FrontTireSparks>() == null &&
                menu.tofuShowcase.GetComponent<ArcadeCarController>() == null &&
                menu.tofuShowcase.GetComponent<FrontTireSparks>() == null &&
                menu.bmwShowcase && menu.bmwShowcase.GetComponent<ArcadeCarController>() == null &&
                menu.bmwShowcase.GetComponent<FrontTireSparks>() == null &&
                menu.roadsterShowcase && menu.roadsterShowcase.GetComponent<ArcadeCarController>() == null &&
                menu.roadsterShowcase.GetComponent<FrontTireSparks>() == null &&
                menu.lancerShowcase && menu.lancerShowcase.GetComponent<ArcadeCarController>() == null &&
                menu.lancerShowcase.GetComponent<FrontTireSparks>() == null &&
                menu.skylineShowcase && menu.skylineShowcase.GetComponent<ArcadeCarController>() == null &&
                menu.skylineShowcase.GetComponent<FrontTireSparks>() == null,
                "Showcase cars do not inherit driving controllers or tire sparks");
            Require(menu.menuCamera.GetComponent<RacingChaseCamera>() == null, "No chase camera is spawned");
            RequireFrontShowcaseView(menu);
            foreach (MenuCardGraphic card in menu.GetComponentsInChildren<MenuCardGraphic>())
                Require(card.GetComponent<CanvasRenderer>() != null, "Card has a CanvasRenderer");
            MainMenuBuilder.CapturePreview();
            Require(Application.CanStreamedLevelBeLoaded("Track"), "Play destination is available");
            Button[] buttons = menu.navigation.GetComponentsInChildren<Button>();
            Require(buttons.Length == 4, "Four navigation buttons exist");
            foreach (Button button in buttons)
                Require(button.onClick.GetPersistentEventCount() == 1, button.name + " has a click action");

            var equipped = GarageChoice.Selected;
            var equippedCar = menu.displayCar;
            buttons[1].onClick.Invoke();
            Require(menu.garagePanel.activeSelf && !menu.navigation.activeSelf, "Garage opens");
            Require(menu.garagePanel.GetComponentInChildren<RawImage>(true) == null, "Garage uses only the live 3D preview");
            Require(EventSystem.current.currentSelectedGameObject == menu.garageUse.gameObject, "Use Car has initial focus");
            var slider = menu.garageSlider;
            Require(slider && slider.wholeNumbers && slider.minValue == 0f && slider.maxValue == 5f,
                "Garage slider has one stop per available car");
            float equippedIndex = slider.value;
            menu.garageNext.onClick.Invoke();
            Require(menu.displayCar != equippedCar && GarageChoice.Selected == equipped, "Browsing previews without equipping");
            Require(slider.value == (equippedIndex + 1f) % 6f, "Next arrow also moves the slider");
            RequireFrontShowcaseView(menu);
            Canvas.ForceUpdateCanvases();
            var handleArea = (RectTransform)slider.handleRect.parent;
            Vector2 SliderPoint(float fraction) => RectTransformUtility.WorldToScreenPoint(null,
                handleArea.TransformPoint(new Vector3(Mathf.Lerp(handleArea.rect.xMin, handleArea.rect.xMax, fraction),
                    handleArea.rect.center.y, 0f)));
            var drag = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
                position = SliderPoint(slider.normalizedValue) };
            slider.OnPointerDown(drag);
            drag.position = SliderPoint(2f / 5f);
            slider.OnDrag(drag);
            slider.OnPointerUp(drag);
            Require(menu.displayCar == menu.bmwShowcase && menu.garageInfo.text.StartsWith("03 / 06") &&
                menu.garageName.text == "BMW M3", "Dragging to the third slider stop previews the BMW");
            RequireFrontShowcaseView(menu);
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 3f && menu.displayCar == menu.roadsterShowcase &&
                menu.garageInfo.text.StartsWith("04 / 06") && menu.garageName.text == "ROADSTER",
                "Garage cycles from BMW to Roadster");
            RequireFrontShowcaseView(menu);
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                Path.Combine(Path.GetTempPath(), "opencode", "garage-car-slider.png"), true);
            string[] palette = { "FACTORY", "WHITE", "BLACK", "RED", "BLUE", "ORANGE", "PINK" };
            foreach (var entry in new[]
            {
                (GarageCar.RedCoupe, 0, 6, "pink-coupe"),
                (GarageCar.Tofu86, 1, 1, "white-tofu"),
                (GarageCar.BmwM3, 2, 5, "orange-bmw"),
                (GarageCar.Roadster, 3, 4, "blue-roadster"),
                (GarageCar.LancerEvo, 4, 5, "orange-lancer"),
                (GarageCar.Skyline, 5, 4, "skyline-blue")
            })
            {
                var (car, index, captureOption, capture) = entry;
                menu.PreviewGarageIndex(index);
                menu.OpenCustomize();
                Require(menu.liveryOptions.Length == palette.Length &&
                    menu.customizePanel.GetComponentInChildren<RawImage>(true) == null,
                    "Customize shows only the solid color palette");
                var body = menu.displayCar.Find("Car body");
                var renderer = (body.Find("Body") ?? body).GetComponent<MeshRenderer>();
                var block = new MaterialPropertyBlock();
                for (int option = 0; option < palette.Length; option++)
                {
                    Require(menu.liveryOptions[option].gameObject.activeSelf, "Swatch is available for every car");
                    menu.liveryOptions[option].onClick.Invoke();
                    renderer.GetPropertyBlock(block, 0);
                    Require(menu.customizeOption.text == palette[option] &&
                        block.GetFloat(GarageLivery.Enabled) == (option == GarageLivery.Factory ? 0f : 1f) &&
                        SameColor(block.GetColor(GarageLivery.PaintColor), GarageLivery.ColorFor(car, option)),
                        "Live paint applies " + palette[option] + " to " + car);
                }
                menu.liveryOptions[0].onClick.Invoke();
                menu.customizePrevious.onClick.Invoke();
                Require(menu.customizeOption.text == "PINK", "Colors wrap backwards from Factory");
                menu.customizeNext.onClick.Invoke();
                Require(menu.customizeOption.text == "FACTORY", "Colors wrap forward to Factory");
                menu.liveryOptions[captureOption].onClick.Invoke();
                CaptureLivery(capture);
                menu.CloseCustomize();
            }
            menu.PreviewGarageIndex(4);
            int saved = GarageLivery.Get(GarageCar.LancerEvo);
            int changed = (saved + 1) % GarageLivery.Count;
            menu.garageCustomize.onClick.Invoke();
            Require(menu.customizePanel.activeSelf && !menu.garagePanel.activeSelf &&
                menu.customizeHeading.text == "LIVERY", "Customize opens with Livery selected");
            menu.customizeCategories[1].onClick.Invoke();
            Require(menu.customizeHeading.text == "EXHAUST" && !menu.liveryOptions[0].gameObject.activeSelf,
                "Part categories show only their own options");
            menu.customizeCategories[0].onClick.Invoke();
            menu.liveryOptions[changed].onClick.Invoke();
            Require(GarageLivery.Get(GarageCar.LancerEvo) == saved, "Preview does not save the livery");
            menu.customizeBack.onClick.Invoke();
            Require(menu.garagePanel.activeSelf && !menu.customizePanel.activeSelf, "Customize Back returns to Garage");
            menu.garageCustomize.onClick.Invoke();
            menu.liveryOptions[changed].onClick.Invoke();
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                Path.Combine(Path.GetTempPath(), "opencode", "garage-customize.png"), true);
            menu.customizeApply.onClick.Invoke();
            Require(GarageLivery.Get(GarageCar.LancerEvo) == changed && menu.garagePanel.activeSelf,
                "Apply saves the current car's livery");
            GarageLivery.Save(GarageCar.LancerEvo, saved);
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 5f && menu.displayCar == menu.skylineShowcase &&
                menu.garageInfo.text.StartsWith("06 / 06") && menu.garageName.text == "SKYLINE",
                "Garage cycles from Lancer Evo to Skyline");
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 0f && menu.displayCar == menu.redShowcase, "Next wraps from Skyline to Red Coupe");
            menu.garagePrevious.onClick.Invoke();
            Require(slider.value == 5f && menu.displayCar == menu.skylineShowcase, "Previous wraps from Red Coupe to Skyline");
            menu.garageBack.onClick.Invoke();
            Require(menu.navigation.activeSelf && !menu.garagePanel.activeSelf, "Garage Back returns");
            Require(menu.displayCar == equippedCar && slider.value == equippedIndex, "Back restores the equipped showcase car and slider");
            menu.OpenGarage();
            slider.value = (equippedIndex + 2f) % 6f;
            var chosenPreview = menu.displayCar;
            menu.garageUse.onClick.Invoke();
            Require(GarageChoice.Selected != equipped && menu.displayCar == chosenPreview && menu.navigation.activeSelf,
                "Use Car equips the slider selection and returns to the menu");
            GarageChoice.Equip(equipped);
            menu.OpenGarage();
            menu.Back();

            buttons[2].onClick.Invoke();
            Require(menu.settingsPanel.activeSelf && !menu.navigation.activeSelf, "Settings opens");
            previousVolume = menu.volume.value;
            menu.volume.value = 0.37f;
            Require(Mathf.Abs(PlayerPrefs.GetFloat("Menu.MasterVolume") - 0.37f) < 0.001f,
                "Master-volume slider updates the saved setting");
            // The muted batch editor can test the setting, but has no live audio output.
            if (!Array.Exists(Environment.GetCommandLineArgs(),
                arg => string.Equals(arg, "-noaudio", StringComparison.OrdinalIgnoreCase)))
                Require(Mathf.Abs(AudioListener.volume - 0.37f) < 0.001f, "Master-volume slider controls audio");
            Require(menu.volumeValue.text == "37%", "Volume value updates");
            menu.volume.value = previousVolume;
            menu.settingsBack.onClick.Invoke();
            Require(menu.navigation.activeSelf && !menu.settingsPanel.activeSelf, "Settings Back returns");
            foreach (float aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f })
            {
                menu.menuCamera.aspect = aspect;
                menu.FrameShowcase();
                Vector3 point = menu.menuCamera.WorldToViewportPoint(menu.showcaseCenter);
                Require(point.x > 0.59f && point.x < 0.64f, "Car remains to the right at aspect " + aspect);
                RequireFrontShowcaseView(menu);
            }
            menu.menuCamera.ResetAspect();
            menu.FrameShowcase();
            previousCar = GarageChoice.Selected;
            previousSkylineLivery = GarageLivery.Get(GarageCar.Skyline);
            waitingForTrack = true;
            menu.OpenGarage();
            menu.PreviewGarageIndex(5);
            menu.OpenCustomize();
            menu.liveryOptions[3].onClick.Invoke();
            menu.customizeApply.onClick.Invoke();
            menu.garageUse.onClick.Invoke();
            menu.Play();
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void CaptureLivery(string name)
    {
        MainMenuBuilder.CapturePreview();
        var directory = Path.Combine(Path.GetTempPath(), "opencode");
        File.Copy(Path.Combine(directory, "chasing-horizon-main-menu.png"),
            Path.Combine(directory, $"livery-{name}.png"), true);
    }

    private static bool SameColor(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) < .002f && Mathf.Abs(a.g - b.g) < .002f && Mathf.Abs(a.b - b.b) < .002f;

    private static void ValidateCustomizeChrome()
    {
        GameObject panel = null;
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == "Customize Panel") { panel = child.gameObject; break; }
        Require(panel, "Customize Panel is present");
        foreach (Transform child in panel.GetComponentsInChildren<Transform>(true))
            Require(child.name != "Title rule", "Customize car name has no grey underline");
    }

    private static void ValidateGateStyle()
    {
        foreach (string name in new[] { "ShrineGateFenceTogether", "super gate" })
        {
            GameObject root = null;
            foreach (GameObject candidate in SceneManager.GetActiveScene().GetRootGameObjects())
                if (candidate.name == name) { root = candidate; break; }
            Require(root, name + " is present in the Main menu scene");
            int renderers = 0;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderers++;
                Material[] materials = renderer.sharedMaterials;
                Require(materials.Length > 0, name + "/" + renderer.name + " has materials");
                foreach (Material material in materials)
                {
                    Require(material, name + "/" + renderer.name + " has no missing materials");
                    Require(material.shader.name == "Chasing Horizon/Matte Facets Ink",
                        name + "/" + renderer.name + " uses the car ink shader");
                }
            }
            Require(renderers > 0, name + " has styled renderers");
        }
    }

    private static void ValidateSkylineExhaust()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Skyline.prefab");
        Require(prefab, "Skyline prefab exists");
        var exhaust = prefab.GetComponent<ExhaustAfterfire>();
        Require(exhaust, "Skyline has an exhaust effect");
        var outlets = new SerializedObject(exhaust).FindProperty("outlets");
        Require(outlets.arraySize == 1, "Skyline has a single exhaust outlet");
        var outlet = outlets.GetArrayElementAtIndex(0).vector3Value;
        Require(Vector3.Distance(outlet, new Vector3(-.245f, .174f, -1.369f)) < .01f,
            "Skyline exhaust is aligned with its single rear pipe");
    }

    private static void RequireFrontShowcaseView(MainMenuController menu)
    {
        Vector3 towardCamera = menu.menuCamera.transform.position - menu.displayCar.position;
        Require(Vector3.Dot(menu.displayCar.forward, towardCamera.normalized) > .7f,
            "Camera must show the front of " + menu.displayCar.name);
    }

    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Finish(bool passed, string message)
    {
        if (finished) return;
        finished = true;
        SessionState.SetBool(RunningKey, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        if (waitingForTrack)
        {
            GarageChoice.Equip(previousCar);
            GarageLivery.Save(GarageCar.Skyline, previousSkylineLivery);
        }
        File.WriteAllText("Library/MainMenuValidation.result", message);
        Debug.Log(message);
        EditorApplication.Exit(passed ? 0 : 1);
    }
}
