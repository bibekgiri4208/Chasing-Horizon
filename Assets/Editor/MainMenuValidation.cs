using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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
    private static bool waitingForAlpine;
    private static GarageCar previousCar;
    private static int previousSkylineLivery;

    public static void Run() => Begin(true);

    // Car/garage regressions can be checked without requiring optional scenery.
    public static void RunGarage() => Begin(false);

    private static void Begin(bool validateScenery)
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Run this smoke test in a background batch-mode editor.");
        // Keep slider tests out of the game's real PlayerPrefs namespace.
        PlayerSettings.companyName = "Chasing Horizon UI Validation";
        ValidateSkylineExhaust();
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        if (validateScenery) ValidateParkingLot();
        ValidateCustomizeChrome();
        ValidateNavigationSetup();
        ValidateTypography(UnityEngine.Object.FindAnyObjectByType<MainMenuController>());
        ValidateMenuHills();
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
        waitingForAlpine = false;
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
            if (waitingForAlpine)
            {
                if (SceneManager.GetActiveScene().name != "Alpine Endless") return;
                var selection = UnityEngine.Object.FindAnyObjectByType<TrackCarSelection>();
                Require(selection && selection.skyline && selection.skyline.activeInHierarchy,
                    "The equipped Skyline is active on Alpine");
                Require(selection.redCoupe && !selection.redCoupe.activeInHierarchy &&
                    selection.tofu86 && !selection.tofu86.activeInHierarchy &&
                    selection.bmwM3 && !selection.bmwM3.activeInHierarchy &&
                    selection.roadster && !selection.roadster.activeInHierarchy &&
                    selection.lancerEvo && !selection.lancerEvo.activeInHierarchy &&
                    selection.syclone && !selection.syclone.activeInHierarchy &&
                    selection.peugeot && !selection.peugeot.activeInHierarchy,
                    "Only the equipped Skyline is active on Alpine");
                var driver = selection.skyline.GetComponent<ArcadeCarController>();
                var course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                if (!course || !course.StartupReady || TrackSceneLoader.IsLoading) return;
                var chase = Camera.main ? Camera.main.GetComponent<RacingChaseCamera>() : null;
                Require(course && course.driver == driver, "Alpine streams around the equipped car");
                var air = course.GetComponent<AlpineAtmosphere>();
                Require(!air || air.farBlurRadius == 0, "Menu distant blur is disabled on the driving track");
                Require(chase && chase.Target == driver, "The camera follows the equipped car on Alpine");
                var body = selection.skyline.transform.Find("Car body");
                var block = new MaterialPropertyBlock();
                (body.Find("Body") ?? body).GetComponent<MeshRenderer>().GetPropertyBlock(block, 0);
                Require(block.GetFloat(GarageLivery.Enabled) == 1f &&
                    SameColor(block.GetColor(GarageLivery.PaintColor), GarageLivery.ColorFor(GarageCar.Skyline, 3)),
                    "Alpine applies the saved Skyline red paint");
                Finish(true, "PASS: Eleven-car Garage carousel with in-selector car names, solid paint swatches, " +
                    "locked Customize submenu until a category is clicked, selected-swatch instant apply, " +
                    "preview/cancel/apply, Skyline paint on Alpine, gamepad/keyboard/mouse " +
                    "focus, buttery UI motion, showcase sway, consistent menu typography, settings, and 4:3/16:9/21:9 framing.");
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
                menu.skylineShowcase.GetComponent<FrontTireSparks>() == null &&
                menu.sycloneShowcase && menu.sycloneShowcase.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                menu.peugeotShowcase && menu.peugeotShowcase.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                menu.wranglerShowcase && menu.wranglerShowcase.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                menu.porsche911Showcase && menu.porsche911Showcase.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                menu.dodgeViperShowcase && menu.dodgeViperShowcase.GetComponentsInChildren<MonoBehaviour>(true).Length == 0,
                "Showcase cars do not inherit driving controllers or tire sparks");
            Require(menu.menuCamera.GetComponent<RacingChaseCamera>() == null, "No chase camera is spawned");
            RequireFrontShowcaseView(menu);
            foreach (MenuCardGraphic card in menu.GetComponentsInChildren<MenuCardGraphic>())
                Require(card.GetComponent<CanvasRenderer>() != null, "Card has a CanvasRenderer");
            MainMenuBuilder.CapturePreview();
            Require(Application.CanStreamedLevelBeLoaded("Alpine Endless"), "Play destination is available");
            Require(Application.CanStreamedLevelBeLoaded("Touge Downhill"), "Touge Downhill is available");
            Require(Application.CanStreamedLevelBeLoaded("Sakura Pass"), "Sakura Pass is available");
            Require(Application.CanStreamedLevelBeLoaded("Track"), "Training Track is available");
            Require(menu.gameModePanel && !menu.gameModePanel.activeSelf, "Game modes start hidden");
            menu.playButton.onClick.Invoke();
            Require(menu.gameModePanel.activeSelf && !menu.navigation.activeSelf, "Play opens game modes");
            Require(EventSystem.current.currentSelectedGameObject == menu.alpineButton.gameObject,
                "Alpine Endless has initial mode focus");
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == menu.tougeButton.gameObject,
                "Mode focus moves to Touge Downhill");
            menu.CycleFocus(1);
            var sakura = menu.gameModePanel.GetComponentsInChildren<Button>().Single(b => b.name == "Sakura Pass");
            Require(EventSystem.current.currentSelectedGameObject == sakura.gameObject,
                "Mode focus moves to Sakura Pass");
            menu.CycleFocus(1);
            Require(EventSystem.current.currentSelectedGameObject == menu.trainingButton.gameObject,
                "Mode focus moves to Training Track");
            menu.CycleFocus(1);
            Require(EventSystem.current.currentSelectedGameObject == menu.gameModeBack.gameObject,
                "Mode focus moves to Back");
            menu.gameModeBack.onClick.Invoke();
            Require(!menu.gameModePanel.activeSelf && menu.navigation.activeSelf &&
                EventSystem.current.currentSelectedGameObject == menu.playButton.gameObject,
                "Mode Back restores Play focus without loading a scene");
            Button[] buttons = menu.navigation.GetComponentsInChildren<Button>();
            Require(buttons.Length == 4, "Four navigation buttons exist");
            foreach (Button button in buttons)
                Require(button.onClick.GetPersistentEventCount() == 1, button.name + " has a click action");

            EventSystem.current.SetSelectedGameObject(null);
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == buttons[0].gameObject,
                "First directional input focuses Play");
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == buttons[1].gameObject,
                "Main menu focus walks down to Garage");
            menu.CycleFocus(1);
            Require(EventSystem.current.currentSelectedGameObject == buttons[2].gameObject,
                "Tab-style focus walks to Settings");
            menu.CycleFocus(-1);
            Require(EventSystem.current.currentSelectedGameObject == buttons[1].gameObject,
                "Reverse focus walks back to Garage");
            EventSystem.current.SetSelectedGameObject(null);

            var equipped = GarageChoice.Selected;
            var equippedCar = menu.displayCar;
            buttons[1].onClick.Invoke();
            Require(menu.garagePanel.activeSelf && !menu.navigation.activeSelf, "Garage opens");
            Require(menu.garagePanel.GetComponentInChildren<RawImage>(true) == null, "Garage uses only the live 3D preview");
            Require(EventSystem.current.currentSelectedGameObject == menu.garageUse.gameObject, "Use Car has initial focus");
            var slider = menu.garageSlider;
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == menu.garageBack.gameObject,
                "Garage focus walks down to Back");
            menu.MoveSelection(true);
            menu.MoveSelection(true);
            Require(EventSystem.current.currentSelectedGameObject == menu.garageUpgrade.gameObject,
                "Garage focus walks up through Upgrade");
            menu.MoveSelection(true);
            Require(EventSystem.current.currentSelectedGameObject == menu.garageCustomize.gameObject,
                "Garage focus walks up to Customize");
            float focusedIndex = slider.value;
            menu.NavigateHorizontal(true);
            Require(slider.value == (focusedIndex + 1f) % (slider.maxValue + 1f) &&
                EventSystem.current.currentSelectedGameObject == menu.garageCustomize.gameObject,
                "Horizontal input browses cars without moving focus");
            menu.NavigateHorizontal(false);
            Require(slider.value == focusedIndex, "Reverse horizontal input returns to the previewed car");
            menu.MoveSelection(false);
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == menu.garageUse.gameObject,
                "Garage focus returns to Use Car");
            Require(slider && slider.wholeNumbers && slider.minValue == 0f && slider.maxValue == 10f,
                "Garage slider has one stop per available car");
            float equippedIndex = slider.value;
            menu.garageNext.onClick.Invoke();
            Require(menu.displayCar != equippedCar && GarageChoice.Selected == equipped, "Browsing previews without equipping");
            Require(slider.value == (equippedIndex + 1f) % 11f, "Next arrow also moves the slider");
            RequireFrontShowcaseView(menu);
            Canvas.ForceUpdateCanvases();
            var handleArea = (RectTransform)slider.handleRect.parent;
            Vector2 SliderPoint(float fraction) => RectTransformUtility.WorldToScreenPoint(null,
                handleArea.TransformPoint(new Vector3(Mathf.Lerp(handleArea.rect.xMin, handleArea.rect.xMax, fraction),
                    handleArea.rect.center.y, 0f)));
            var drag = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
                position = SliderPoint(slider.normalizedValue) };
            slider.OnPointerDown(drag);
            drag.position = SliderPoint(2f / 10f);
            slider.OnDrag(drag);
            slider.OnPointerUp(drag);
            Require(menu.displayCar == menu.bmwShowcase && menu.garageInfo.text.StartsWith("03 / 11") &&
                menu.garageName.text == "BMW M3", "Dragging to the third slider stop previews the BMW");
            RequireFrontShowcaseView(menu);
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 3f && menu.displayCar == menu.roadsterShowcase &&
                menu.garageInfo.text.StartsWith("04 / 11") && menu.garageName.text == "ROADSTER",
                "Garage cycles from BMW to Roadster");
            RequireFrontShowcaseView(menu);
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                Path.Combine(Path.GetTempPath(), "opencode", "garage-car-slider.png"), true);
            string[] palette = { "FACTORY", "WHITE", "BLACK", "RED", "BLUE", "ORANGE", "PINK", "GREEN" };
            foreach (var entry in new[]
            {
                (GarageCar.RedCoupe, 0, 6, "pink-coupe"),
                (GarageCar.Tofu86, 1, 1, "white-tofu"),
                (GarageCar.BmwM3, 2, 5, "orange-bmw"),
                (GarageCar.Roadster, 3, 4, "blue-roadster"),
                (GarageCar.LancerEvo, 4, 5, "orange-lancer"),
                (GarageCar.Skyline, 5, 4, "skyline-blue"),
                (GarageCar.Syclone, 6, 7, "syclone-green"),
                (GarageCar.Peugeot, 7, 4, "peugeot-blue")
            })
            {
                var (car, index, captureOption, capture) = entry;
                menu.PreviewGarageIndex(index);
                menu.OpenCustomize();
                Require(menu.customizeCategories.Length == 5 &&
                    menu.customizeCategories[0].name == "LIVERY" &&
                    menu.customizeCategories[1].name == "WHEELS" &&
                    menu.customizeCategories[MainMenuController.BodyKitCategory].name == "BODY KIT" &&
                    menu.customizeCategories[MainMenuController.UnderglowCategory].name == "UNDERGLOW" &&
                    menu.customizeCategories[MainMenuController.TunesCategory].name == "TUNES",
                    "Customization contains Livery, Wheels, Body Kit, Underglow and Tunes.");
                Require(menu.liveryOptions.Length == palette.Length && palette.Length == 8 &&
                    menu.customizePanel.GetComponentInChildren<RawImage>(true) == null,
                    "Customize shows two equal rows of solid colors");
                Require(menu.customizeHeading.text == "LIVERY" && menu.liveryOptions[0].gameObject.activeSelf,
                    "Customize opens on Livery with its submenu shown but locked");
                Require(menu.customizeSubmenuGroups.Length > 0,
                    "Customize submenu groups are authored for pointer and focus locking");
                foreach (CanvasGroup group in menu.customizeSubmenuGroups)
                    Require(group && group.alpha < .5f && !group.interactable && !group.blocksRaycasts,
                        "Locked submenu is greyed out and ignores pointer input");
                Require(!menu.customizeApply.interactable, "Apply is unavailable until a category is chosen");
                menu.PreviewCategory(1);
                Require(menu.customizeHeading.text == "WHEELS" && !menu.liveryOptions[0].gameObject.activeSelf &&
                    !menu.customizeApply.interactable,
                    "Focusing another part previews its submenu without unlocking it");
                menu.PreviewCategory(0);
                string lockedOption = menu.customizeOption.text;
                menu.NavigateHorizontal(true);
                Require(menu.customizeOption.text == lockedOption, "Locked submenu ignores directional input");
                menu.customizeCategories[0].onClick.Invoke();
                Require(menu.customizeHeading.text == "LIVERY" && menu.liveryOptions[0].gameObject.activeSelf,
                    "Choosing Livery unlocks the color palette");
                foreach (CanvasGroup group in menu.customizeSubmenuGroups)
                    Require(group && Mathf.Approximately(group.alpha, 1f) && group.interactable && group.blocksRaycasts,
                        "Unlocked submenu returns to full opacity and input");
                var body = menu.displayCar.Find("Car body");
                var renderer = (body.Find("Body") ?? body).GetComponent<MeshRenderer>();
                var block = new MaterialPropertyBlock();
                for (int option = 0; option < palette.Length; option++)
                {
                    Require(menu.liveryOptions[option].gameObject.activeSelf, "Swatch is available for every car");
                    menu.PreviewLivery(option);
                    renderer.GetPropertyBlock(block, 0);
                    Require(menu.customizeOption.text == palette[option] &&
                        block.GetFloat(GarageLivery.Enabled) == (option == GarageLivery.Factory ? 0f : 1f) &&
                        SameColor(block.GetColor(GarageLivery.PaintColor), GarageLivery.ColorFor(car, option)),
                        "Live paint applies " + palette[option] + " to " + car);
                }
                menu.PreviewLivery(0);
                menu.customizePrevious.onClick.Invoke();
                Require(menu.customizeOption.text == palette[palette.Length - 1],
                    "Colors wrap backwards from Factory");
                menu.customizeNext.onClick.Invoke();
                Require(menu.customizeOption.text == "FACTORY", "Colors wrap forward to Factory");
                menu.PreviewLivery(captureOption);
                CaptureLivery(capture);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                ValidateBodyKitLayout(menu);
                menu.customizeCategories[0].onClick.Invoke();
                Require(menu.customizePrevious.gameObject.activeSelf && menu.customizeNext.gameObject.activeSelf &&
                    Mathf.Approximately(menu.customizeOption.rectTransform.anchoredPosition.y, -623),
                    "Returning to Livery restores its arrows and label layout.");
                menu.CloseCustomize();
            }
            menu.PreviewGarageIndex(4);
            int saved = GarageLivery.Get(GarageCar.LancerEvo);
            int changed = (saved + 1) % GarageLivery.Count;
            menu.garageCustomize.onClick.Invoke();
            Require(menu.customizePanel.activeSelf && !menu.garagePanel.activeSelf &&
                menu.customizeHeading.text == "LIVERY", "Customize opens with Livery shown");
            Require(menu.liveryOptions[0].gameObject.activeSelf && !menu.customizeApply.interactable,
                "Livery submenu is visible but locked on open");
            Require(EventSystem.current.currentSelectedGameObject == menu.customizeCategories[0].gameObject,
                "Customize opens with the first category focused");
            menu.customizeCategories[0].onClick.Invoke();
            Require(menu.customizeHeading.text == "LIVERY" && menu.liveryOptions[0].gameObject.activeSelf,
                "Choosing a category unlocks the submenu");
            bool submenuFocused = false;
            foreach (Button swatch in menu.liveryOptions)
                submenuFocused |= EventSystem.current.currentSelectedGameObject == swatch.gameObject;
            Require(submenuFocused, "Clicking a category moves focus into its submenu");
            menu.PreviewLivery(0);
            EventSystem.current.SetSelectedGameObject(menu.liveryOptions[0].gameObject);
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == menu.liveryOptions[4].gameObject &&
                menu.customizeOption.text == palette[4],
                "Down moves to the swatch directly below and syncs the selection");
            menu.MoveSelection(true);
            Require(EventSystem.current.currentSelectedGameObject == menu.liveryOptions[0].gameObject &&
                menu.customizeOption.text == palette[0],
                "Up moves back to the swatch directly above and syncs the selection");
            menu.PreviewLivery(3);
            EventSystem.current.SetSelectedGameObject(menu.liveryOptions[3].gameObject);
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == menu.liveryOptions[7].gameObject &&
                menu.customizeOption.text == palette[7],
                "Down follows the aligned two-row swatch layout");
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == menu.liveryOptions[7].gameObject,
                "Bottom-row swatches do not jump to Back or Apply");
            menu.MoveSelection(true);
            Require(EventSystem.current.currentSelectedGameObject == menu.liveryOptions[3].gameObject &&
                menu.customizeOption.text == palette[3],
                "Up returns to the swatch above in the aligned two-row layout");
            string beforeLivery = menu.customizeOption.text;
            menu.NavigateHorizontal(true);
            Require(menu.customizeOption.text != beforeLivery &&
                EventSystem.current.currentSelectedGameObject == menu.liveryOptions[4].gameObject,
                "Horizontal input steps the livery preview and focus together");
            menu.NavigateHorizontal(false);
            Require(menu.customizeOption.text == beforeLivery &&
                EventSystem.current.currentSelectedGameObject == menu.liveryOptions[3].gameObject,
                "Reverse horizontal input restores the livery and focus together");
            menu.customizeCategories[1].onClick.Invoke();
            Require(menu.customizeHeading.text == "WHEELS" && !menu.liveryOptions[0].gameObject.activeSelf,
                "Part categories show only their own options");
            var wheelList = menu.customizePanel.transform.Find("Wheel Options/Wheel List/Content");
            var selectedWheel = EventSystem.current.currentSelectedGameObject;
            Require(wheelList && selectedWheel && selectedWheel.transform.IsChildOf(wheelList) &&
                selectedWheel.GetComponent<Button>().IsInteractable(),
                "Entering Wheels focuses an available wheel in the list");
            menu.customizeCategories[0].onClick.Invoke();
            menu.PreviewLivery(changed);
            Require(GarageLivery.Get(GarageCar.LancerEvo) == saved, "Preview does not save the livery");
            menu.customizeBack.onClick.Invoke();
            Require(menu.garagePanel.activeSelf && !menu.customizePanel.activeSelf, "Customize Back returns to Garage");
            menu.garageCustomize.onClick.Invoke();
            menu.customizeCategories[0].onClick.Invoke();
            menu.PreviewLivery(changed);
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                Path.Combine(Path.GetTempPath(), "opencode", "garage-customize.png"), true);
            menu.customizeApply.onClick.Invoke();
            Require(GarageLivery.Get(GarageCar.LancerEvo) == changed && menu.customizePanel.activeSelf &&
                menu.customizeOption.text.EndsWith("APPLIED"),
                "Apply saves the current car's livery and confirms in place");
            menu.customizeBack.onClick.Invoke();
            GarageLivery.Save(GarageCar.LancerEvo, saved);

            int instant = (saved + 2) % GarageLivery.Count;
            menu.garageCustomize.onClick.Invoke();
            menu.customizeCategories[0].onClick.Invoke();
            menu.PreviewLivery(instant);
            Require(GarageLivery.Get(GarageCar.LancerEvo) == saved && menu.customizePanel.activeSelf,
                "Selecting a different swatch still only previews the paint");
            menu.liveryOptions[instant].onClick.Invoke();
            Require(GarageLivery.Get(GarageCar.LancerEvo) == instant && menu.customizePanel.activeSelf &&
                menu.customizeOption.text.EndsWith("APPLIED"),
                "Clicking a swatch applies it and confirms without leaving the submenu");
            Require(menu.ReturnToCategories() && menu.customizeHeading.text == "LIVERY" &&
                menu.liveryOptions[0].gameObject.activeInHierarchy && !menu.liveryOptions[0].IsInteractable() &&
                !menu.customizeApply.interactable &&
                EventSystem.current.currentSelectedGameObject == menu.customizeCategories[0].gameObject,
                "Return goes back to the part list and relocks the submenu");
            menu.customizeBack.onClick.Invoke();
            GarageLivery.Save(GarageCar.LancerEvo, saved);
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 5f && menu.displayCar == menu.skylineShowcase &&
                menu.garageInfo.text.StartsWith("06 / 11") && menu.garageName.text == "SKYLINE",
                "Garage cycles from Lancer Evo to Skyline");
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 6f && menu.displayCar == menu.sycloneShowcase && menu.garageName.text == "SYCLONE",
                "Garage cycles from Skyline to Syclone");
            RequireFrontShowcaseView(menu);
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 7f && menu.displayCar == menu.peugeotShowcase && menu.garageName.text == "PEUGEOT",
                "Garage cycles from Syclone to Peugeot");
            RequireFrontShowcaseView(menu);
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 8f && menu.displayCar == menu.wranglerShowcase, "Garage cycles from Peugeot to Wrangler");
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 9f && menu.displayCar == menu.porsche911Showcase, "Garage cycles from Wrangler to Porsche 911");
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 10f && menu.displayCar == menu.dodgeViperShowcase, "Garage cycles from Porsche 911 to Dodge Viper");
            menu.garageNext.onClick.Invoke();
            Require(slider.value == 0f && menu.displayCar == menu.redShowcase, "Next wraps from Dodge Viper to Red Coupe");
            menu.garagePrevious.onClick.Invoke();
            Require(slider.value == 10f && menu.displayCar == menu.dodgeViperShowcase, "Previous wraps from Red Coupe to Dodge Viper");
            menu.garageBack.onClick.Invoke();
            Require(menu.navigation.activeSelf && !menu.garagePanel.activeSelf, "Garage Back returns");
            Require(menu.displayCar == equippedCar && slider.value == equippedIndex, "Back restores the equipped showcase car and slider");
            menu.OpenGarage();
            slider.value = (equippedIndex + 2f) % 11f;
            var chosenPreview = menu.displayCar;
            menu.garageUse.onClick.Invoke();
            Require(GarageChoice.Selected != equipped && menu.displayCar == chosenPreview && menu.navigation.activeSelf,
                "Use Car equips the slider selection and returns to the menu");
            GarageChoice.Equip(equipped);
            menu.OpenGarage();
            menu.Back();

            buttons[2].onClick.Invoke();
            Require(menu.settingsPanel.activeSelf && !menu.navigation.activeSelf, "Settings opens");
            ValidateSettingsLayout(menu.settingsPanel.transform, "Settings surround");
            Require(EventSystem.current.currentSelectedGameObject == menu.volume.gameObject,
                "Settings opens with volume focused");
            float focusedVolume = menu.volume.value;
            menu.NavigateHorizontal(true);
            Require(menu.volume.value > focusedVolume, "Horizontal input adjusts the focused volume slider");
            menu.volume.value = focusedVolume;
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == menu.fullscreen.gameObject,
                "Settings focus walks down to Fullscreen");
            bool beforeFullscreen = menu.fullscreen.isOn;
            menu.NavigateHorizontal(true);
            Require(menu.fullscreen.isOn != beforeFullscreen, "Horizontal input toggles the focused Fullscreen control");
            menu.fullscreen.isOn = beforeFullscreen;
            menu.MoveSelection(false);
            Require(EventSystem.current.currentSelectedGameObject == menu.settingsBack.gameObject,
                "Settings focus walks down to Back");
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
            ValidateTypography(menu);
            foreach (float aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f })
            {
                menu.menuCamera.aspect = aspect;
                menu.FrameShowcase();
                Vector3 point = menu.menuCamera.WorldToViewportPoint(menu.showcaseCenter);
                float frameWidth = Mathf.Min(1f, (1672f / 941f) / aspect);
                float offset = (point.x - .5f) / frameWidth;
                Require(offset > .09f && offset < .14f, "Car remains in the right-hand bay at aspect " + aspect);
                RequireFrontShowcaseView(menu);
            }
            menu.menuCamera.ResetAspect();
            menu.FrameShowcase();
            previousCar = GarageChoice.Selected;
            previousSkylineLivery = GarageLivery.Get(GarageCar.Skyline);
            waitingForAlpine = true;
            menu.OpenGarage();
            menu.PreviewGarageIndex(5);
            menu.OpenCustomize();
            menu.customizeCategories[0].onClick.Invoke();
            menu.PreviewLivery(3);
            menu.customizeApply.onClick.Invoke();
            menu.garageUse.onClick.Invoke();
            menu.Play();
            menu.alpineButton.onClick.Invoke();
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

    internal static void ValidateSettingsLayout(Transform panel, string surroundName)
    {
        Canvas.ForceUpdateCanvases();
        var surround = panel.Find(surroundName).GetComponent<Graphic>();
        var frame = surround.canvasRenderer.GetMesh();
        var points = frame.vertices; var colors = frame.colors32; var triangles = frame.triangles;
        foreach (string name in new[] { "Option well", "Divider" })
        {
            var graphic = panel.Find(name).GetComponent<Graphic>();
            var mesh = graphic.canvasRenderer.GetMesh();
            Require(mesh && mesh.vertexCount > 0, name + " has visible geometry.");
            foreach (Vector3 vertex in mesh.vertices)
            {
                Vector2 point = surround.transform.InverseTransformPoint(graphic.transform.TransformPoint(vertex));
                bool inside = false;
                for (int i = 0; i < triangles.Length && !inside; i += 3)
                {
                    // Only the charcoal interior layer, not its paper/red border.
                    Color32 color = colors[triangles[i]];
                    if (color.r < 20 || color.r > 40 || color.g > 50 || color.b > 60 || color.a != 255) continue;
                    Vector2 a = points[triangles[i]], b = points[triangles[i + 1]], c = points[triangles[i + 2]];
                    float ab = Cross(b - a, point - a), bc = Cross(c - b, point - b), ca = Cross(a - c, point - c);
                    inside = (ab >= -.01f && bc >= -.01f && ca >= -.01f) ||
                        (ab <= .01f && bc <= .01f && ca <= .01f);
                }
                Require(inside, name + " stays inside the angled settings surround at " + point);
            }
        }
    }

    internal static void ValidateBodyKitLayout(MainMenuController menu)
    {
        Canvas.ForceUpdateCanvases();
        var root = menu.customizePanel.transform.Find("Body Kit Options");
        var cards = root.GetComponentsInChildren<Button>();
        Require(cards.Length >= 2 && cards.Length <= 3, "Body Kit displays the available kit cards.");
        Require(!menu.customizePrevious.gameObject.activeSelf && !menu.customizeNext.gameObject.activeSelf,
            "Body Kit does not crowd its cards with redundant carousel arrows.");
        Bounds previous = default;
        for (int i = 0; i < cards.Length; i++)
        {
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(menu.customizePanel.transform, cards[i].transform);
            if (i > 0)
                Require(previous.min.y - bounds.max.y >= 24f,
                    "Body Kit cards leave room for shadows and focus outlines.");
            previous = bounds;
        }
        var label = RectTransformUtility.CalculateRelativeRectTransformBounds(menu.customizePanel.transform, menu.customizeOption.transform);
        var footer = RectTransformUtility.CalculateRelativeRectTransformBounds(menu.customizePanel.transform, menu.customizeApply.transform);
        Require(previous.min.y - label.max.y >= 20f, "Selected-kit label clears the last card.");
        Require(label.min.y - footer.max.y >= 14f, "Selected-kit label clears Apply.");
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private static bool SameColor(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) < .002f && Mathf.Abs(a.g - b.g) < .002f && Mathf.Abs(a.b - b.b) < .002f;

    private static void ValidateNavigationSetup()
    {
        var module = UnityEngine.Object.FindAnyObjectByType<InputSystemUIInputModule>();
        Require(module, "Menu UI input module exists");
        Require(module.move == null, "Menu controller owns focus navigation");
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        Require(menu, "Menu controller exists");
        foreach (Selectable selectable in menu.GetComponentsInChildren<Selectable>(true))
            Require(selectable.navigation.mode == Navigation.Mode.Explicit,
                selectable.name + " has explicit navigation links");
        Require(HasFocusMotion(menu.garageSlider) && HasFocusMotion(menu.volume) &&
            HasFocusMotion(menu.fullscreen) && HasFocusMotion(menu.settingsBack),
            "Carousel and settings controls show focus");
        foreach (Button swatch in menu.liveryOptions)
            Require(HasFocusMotion(swatch), swatch.name + " shows focus");
    }

    private static bool HasFocusMotion(Selectable selectable) =>
        selectable && selectable.GetComponent<MenuButtonMotion>();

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

    private static void ValidateMenuHills()
    {
        var lot = GameObject.Find("Sakura Parking Lot");
        if (!lot || !lot.TryGetComponent(out AlpineAtmosphere air)) return;
        Require(air.enabled && air.clearDistance >= 12 && air.farBlurStart > air.clearDistance &&
            air.farBlurEnd > air.farBlurStart && air.farBlurRadius > 0, "Background-only volumetric haze and blur");
        var sectors = lot.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name=="Coppice")
            .OrderBy(f=>Mathf.Repeat(Mathf.Atan2(f.transform.localPosition.x,
                f.transform.localPosition.z)*Mathf.Rad2Deg+1,360)).ToArray();
        Require(sectors.Length == 14 && sectors.Select(f=>f.sharedMesh).Distinct().Count()==14,
            "Fourteen individual foothill sectors");
        for(int s=0;s<sectors.Length;s++)
        {
            var a=sectors[s];
            var b=sectors[(s+1)%sectors.Length];
            Require(a.sharedMesh.vertexCount==25*9 && a.sharedMesh.bounds.size.y>2,
                "Open, front-facing foothill surface");
            var av=a.sharedMesh.vertices;
            var bv=b.sharedMesh.vertices;
            var an=a.sharedMesh.normals;
            var bn=b.sharedMesh.normals;
            for(int row=0;row<9;row++)
            {
                Require(Vector3.Distance(a.transform.TransformPoint(av[row*25+24]),
                    b.transform.TransformPoint(bv[row*25]))<.001f, "No gap between hill sectors");
                Require(Vector3.Dot(a.transform.TransformDirection(an[row*25+24]),
                    b.transform.TransformDirection(bn[row*25]))>.999f, "No lighting seam between hill sectors");
            }
        }
    }

    private static void ValidateTypography(MainMenuController menu)
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            MenuTypographyAuthoring.FontPath);
        Require(font, "Menu font is available");
        var labels = menu.GetComponentsInChildren<TMP_Text>(true);
        Require(labels.Length > 0, "Menu text exists");
        foreach (var label in labels)
        {
            Require(label.font == font && label.fontSharedMaterial == font.material,
                "Shared Exo 2 ExtraBold Italic font and material: " + label.name);
            Require(label.fontStyle == FontStyles.Normal && label.fontWeight == FontWeight.Regular,
                "No synthetic bold or italic on the already bold-italic font: " + label.name);
            var scale = label.rectTransform.localScale;
            Require(Mathf.Abs(scale.x-scale.y) < .001f, "Undistorted text: " + label.name);
        }
        foreach (var label in menu.GetComponentsInChildren<Text>(true))
            Require(label.font == font.sourceFontFile && label.fontStyle == FontStyle.Normal,
                "Loading overlay shares the menu typeface: " + label.name);
    }

    private static void ValidateParkingLot()
    {
        var lot = GameObject.Find("Sakura Parking Lot");
        Require(lot && !lot.GetComponent<MeshRenderer>(), "The lot is a group of independent 3D props");
        foreach (string path in new[] { "Asphalt", "Perimeter/North wall", "Perimeter/Drinks machine",
                     "Parking bays/Wheel stop", "Parking bays/Entrance walk/Curb stones", "Power and banners/Utility pole",
                     "Village/Plaster house/Kawara roof", "Village/Plaster house/Entry", "Village/Plaster house/Window",
                     "Village/Shrine approach/Torii", "Gardens/Maple garden/Maple", "Perimeter/North wall/Concrete pier",
                     "Parking bays/Driving lane/Turn arrow", "Parking bays/Entrance walk/Drainage grate",
                     "Highlands/Mount Fuji", "Highlands/Cumulus", "Highlands/Blue ridges" })
        {
            var prop = lot.transform.Find(path);
            Require(prop && prop.gameObject.activeInHierarchy, "Missing scenery: " + path);
            var renderer = prop.GetComponent<MeshRenderer>();
            var mesh = prop.GetComponent<MeshFilter>().sharedMesh;
            Require(mesh && mesh.bounds.size.x > 0 && mesh.bounds.size.y > 0 && mesh.bounds.size.z > 0 &&
                renderer.enabled && renderer.sharedMaterial && !ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader),
                "Solid mesh and working material: " + path);
        }
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        var pavement = lot.transform.Find("Asphalt").GetComponent<MeshRenderer>();
        Require(!menu.menuCamera.orthographic && menu.showcaseFieldOfView>=50f &&
            menu.showcaseFieldOfView<=60f, "Wide perspective menu camera");
        Require(pavement.sharedMaterial.GetTexture("_Aggregate") && pavement.sharedMaterial.GetTexture("_Relief"),
            "Original aggregate and normal textures on road");
        Require(pavement.receiveShadows && Mathf.Abs(pavement.bounds.max.y-menu.showcaseCenter.y) < .002f,
            "Asphalt receives shadows at tire height");
        var bays = lot.transform.Find("Parking bays");
        Require(Vector3.Distance(bays.position,menu.showcaseCenter) < .01f &&
            Vector3.Dot(-bays.forward,menu.displayCar.forward) > .999f, "Bay is centered and parallel to the car");
        var rear = lot.transform.Find("Perimeter/North wall");
        var drinks = lot.transform.Find("Perimeter/Drinks machine");
        Require(!lot.transform.Find("Perimeter/East wall") && Vector3.Dot(bays.forward,rear.forward)>.9999f &&
            Mathf.Abs(bays.InverseTransformPoint(rear.position).z-3.33f)<.001f,"Original straight wall axis");

        // Measure the actual mesh extents in the car's frame, not the screen
        // projection. Catch rotated or scaled props as well as spacing errors.
        Bounds InBay(Transform t)
        {
            var mesh = t.GetComponent<MeshFilter>().sharedMesh;
            var matrix = bays.worldToLocalMatrix * t.localToWorldMatrix;
            var bounds = new Bounds(matrix.MultiplyPoint3x4(mesh.bounds.center), Vector3.zero);
            foreach (var p in mesh.vertices) bounds.Encapsulate(matrix.MultiplyPoint3x4(p));
            return bounds;
        }
        Bounds[] Row(Transform parent, string name) => parent.Cast<Transform>()
            .Where(t=>t.name==name).Select(InBay).OrderBy(b=>b.center.x).ToArray();
        var stripes=Row(bays,"Ivory stripe");
        var stops=Row(bays,"Wheel stop");
        var lamps=Row(rear,"Wall light");
        var posts=Row(rear,"Concrete pier");
        Require(stops.Length==6 && stops.Length+1==stripes.Length && lamps.Length>=4 &&
            posts.Length==lamps.Length+1 && posts.First().min.x<stripes.First().min.x &&
            posts.Last().max.x>stripes.Last().max.x, "Wall and capped posts span the parking row");
        Require(Mathf.Abs(stops[1].center.x)<.001f, "Showcase centered in second bay");
        float pitch=stripes[1].center.x-stripes[0].center.x;
        float mouth=stripes[0].min.z;
        for(int i=0;i<stops.Length;i++)
        {
            var a=stripes[i];
            var b=stripes[i+1];
            Require(a.size.x<.1f && a.size.z>3 && Mathf.Abs(a.min.z-b.min.z)<.001f &&
                Mathf.Abs(a.max.z-b.max.z)<.001f && Mathf.Abs(b.center.x-a.center.x-pitch)<.001f,
                $"Equal perpendicular bays at stripe {i}");
            Require(Mathf.Abs(stops[i].center.x-(a.center.x+b.center.x)*.5f)<.001f &&
                Mathf.Abs(stops[i].center.z-stops[0].center.z)<.001f &&
                stops[i].min.z>1.54f && stops[i].max.z<a.max.z,$"Centered stop and vehicle clearance in bay {i}");
        }
        for(int i=0;i<lamps.Length;i++)
        {
            Require(lamps[i].min.x>posts[i].max.x && lamps[i].max.x<posts[i+1].min.x,
                $"Wall light {i} fits between posts");
            if(i>=2) Require((lamps[i].center-2*lamps[i-1].center+lamps[i-2].center).magnitude<.002f,
                "Even lamp pitch");
        }
        var lane=bays.Find("Driving lane");
        var edges=Row(lane,"Lane edge").OrderBy(b=>b.center.z).ToArray();
        var curb=InBay(bays.Find("Entrance walk/Curb stones"));
        Require(edges.Length==2 && Mathf.Abs(edges[1].center.z-mouth)<.001f &&
            edges[0].min.z>curb.max.z && edges[1].min.z-edges[0].max.z>3f &&
            edges.All(e=>e.size.z<.1f && e.min.x<stripes[0].min.x && e.max.x>stripes.Last().max.x),
            "Parallel lane edges, maneuvering space and curb clearance");
        foreach(var arrow in Row(lane,"Turn arrow"))
            Require(arrow.min.z>edges[0].max.z && arrow.max.z<edges[1].min.z,"Arrow inside lane");
        Require(InBay(drinks).max.x<stripes[0].min.x && InBay(drinks).min.z>mouth,"Vending service area");
        var planting=lot.transform.Find("Gardens/Rear planting");
        Require(planting && planting.childCount==stops.Length, "Rear troughs behind every bay");
        foreach (var plant in planting.GetComponentsInChildren<MeshFilter>())
            Require(InBay(plant.transform).min.z>stripes[0].max.z,"Planters clear of parking spaces");
        var sky = RenderSettings.skybox;
        Require(sky && !ShaderUtil.ShaderHasError(sky.shader) && sky.GetTexturePropertyNames().Length==0,
            "Untextured menu sky");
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
        if (waitingForAlpine)
        {
            GarageChoice.Equip(previousCar);
            GarageLivery.Save(GarageCar.Skyline, previousSkylineLivery);
        }
        File.WriteAllText("Library/MainMenuValidation.result", message);
        Debug.Log(message);
        EditorApplication.Exit(passed ? 0 : 1);
    }
}
