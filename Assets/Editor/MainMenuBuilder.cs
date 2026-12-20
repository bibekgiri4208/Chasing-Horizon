using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Authors normal, editable scene objects. Nothing is generated on entering Play.
public static class MainMenuBuilder
{
    private const string ScenePath = "Assets/Scenes/Main menu.unity";
    private const string Folder = "Assets/UI/MainMenu";
    private const string RootName = "Main Menu UI";
    private static readonly Color Ink = RallyMenuTheme.Ink;
    private static readonly Color Paper = RallyMenuTheme.Paper;
    private static readonly Color SkyTop = new Color32(100, 126, 166, 255);
    private static readonly Color SkyHorizon = new Color32(207, 215, 222, 255);
    private static TMP_FontAsset font;

    [MenuItem("Tools/Chasing Horizon/Build Main Menu")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        GameObject previous = scene.GetRootGameObjects().FirstOrDefault(go => go.name == RootName);
        if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Folder + "/Fonts/BarlowCondensed-BoldItalic SDF.asset");
        if (font == null) throw new InvalidOperationException("The Barlow Condensed TMP font asset is missing.");

        var root = new GameObject(RootName);
        var controller = root.AddComponent<MainMenuController>();
        controller.showcaseRider = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "Racer_girl")?.transform;
        controller.loadingArtwork = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Images/Chasing Horizon Thumbnail.png");
        ConfigureShowcase(scene, controller);

        RectTransform canvasRect = Rect("Menu Canvas", root.transform, Vector2.zero, new Vector2(1672, 941));
        Canvas canvas = canvasRect.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasRect.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1672, 941);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasRect.gameObject.AddComponent<GraphicRaycaster>();
        RectTransform frame = Rect("Reference Frame - 1672 x 941", canvasRect, Vector2.zero, new Vector2(1672, 941));

        var nav = Rect("Main Navigation", frame, Vector2.zero, new Vector2(1672, 941));
        nav.gameObject.AddComponent<CanvasGroup>();
        controller.navigation = nav.gameObject;
        controller.playButton = Card(nav, "Play", "PLAY", new Vector2(80, 274), new Vector2(565, 122),
            true, MenuIconGraphic.Symbol.Play, controller.Play);
        Button garage = Card(nav, "Garage", "GARAGE", new Vector2(88, 417), new Vector2(532, 100),
            false, MenuIconGraphic.Symbol.Garage, controller.OpenGarage);
        Button settings = Card(nav, "Settings", "SETTINGS", new Vector2(88, 537), new Vector2(524, 100),
            false, MenuIconGraphic.Symbol.Settings, controller.OpenSettings);
        Button quit = Card(nav, "Quit", "QUIT", new Vector2(88, 657), new Vector2(510, 100),
            false, MenuIconGraphic.Symbol.Quit, controller.Quit);
        VerticalNavigation(controller.playButton, garage, settings, quit);
        controller.status = Label(nav, "Status", "", new Vector2(115, 785), new Vector2(510, 35), 24, Paper);

        BuildGameModes(frame, controller);
        BuildGarage(frame, controller);
        GarageAuthoring.AddShowcase(controller);
        BuildSettings(frame, controller);
        controller.garagePanel.SetActive(false);
        controller.settingsPanel.SetActive(false);

        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
        {
            var events = new GameObject("Menu EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(root.transform);
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
        ApplyNavigation(controller);
        // Repair the stale SampleScene entry so Play works in standalone builds too.
        var scenes = EditorBuildSettings.scenes.Where(s => File.Exists(s.path) && s.path != ScenePath &&
            s.path != "Assets/Scenes/Track.unity").ToList();
        scenes.Insert(0, new EditorBuildSettingsScene("Assets/Scenes/Track.unity", true));
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Validate(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Main menu built: reference-style vector UI, scene-only car showcase, navigation and settings.");
    }

    private static void ConfigureShowcase(Scene scene, MainMenuController controller)
    {
        GameObject car = scene.GetRootGameObjects().First(go => go.name == "Red Coupe");
        // Remove simulation from this scene instance only; preserve the playable prefab.
        foreach (MonoBehaviour behaviour in car.GetComponents<MonoBehaviour>().Reverse())
            UnityEngine.Object.DestroyImmediate(behaviour);
        Rigidbody body = car.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.useGravity = false;
        }
        foreach (Collider collider in car.GetComponentsInChildren<Collider>()) collider.enabled = false;
        foreach (Light light in car.GetComponentsInChildren<Light>()) light.enabled = false;
        foreach (LensFlareComponentSRP flare in car.GetComponentsInChildren<LensFlareComponentSRP>()) flare.enabled = false;
        // Explicit scene-only paint assignment also avoids the FBX importer's implicit texture search.
        MeshRenderer carBody = car.transform.Find("Car body").GetComponent<MeshRenderer>();
        Material[] paint = carBody.sharedMaterials;
        paint[0] = AssetDatabase.LoadAssetAtPath<Material>("Assets/3D Models/Cars/Drift car/Materials/Car_WineRed.mat");
        carBody.sharedMaterials = paint;
        Bounds bounds = new Bounds(car.transform.position, Vector3.zero);
        bool first = true;
        foreach (MeshRenderer renderer in car.GetComponentsInChildren<MeshRenderer>())
        {
            if (first) { bounds = renderer.bounds; first = false; }
            else bounds.Encapsulate(renderer.bounds);
        }
        // Rest the tires on the floor without changing the source model/prefab.
        car.transform.position += Vector3.up * (0.008f - bounds.min.y);
        bounds.center += Vector3.up * (0.008f - bounds.min.y);
        controller.displayCar = car.transform;
        controller.showcaseCenter = new Vector3(bounds.center.x, 0f, bounds.center.z);
        // The lateral composition offset adds ~11 degrees to the actual view of the car.
        controller.showcaseYaw = 16f;
        float projectedWidth = bounds.size.x * Mathf.Cos(32f * Mathf.Deg2Rad) +
                               bounds.size.z * Mathf.Sin(32f * Mathf.Deg2Rad);
        controller.showcaseDistance = 1.02f * projectedWidth / (0.43f * 2f * Mathf.Tan(27.5f * Mathf.Deg2Rad) * (1672f / 941f));
        controller.showcaseHeight = bounds.size.y * 0.62f;
        Camera camera = scene.GetRootGameObjects().Select(go => go.GetComponent<Camera>()).First(c => c != null);
        controller.menuCamera = camera;
        camera.fieldOfView = 55f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 500f;
        camera.clearFlags = CameraClearFlags.Skybox;
        var cameraData = camera.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = false;
        cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        // Author the same 16:9 framing Play Mode gets, regardless of the Game
        // view aspect that happens to be open while building the menu.
        float previousAspect = camera.aspect;
        camera.aspect = 1672f / 941f;
        controller.FrameShowcase();
        camera.aspect = previousAspect;

        GameObject ground = scene.GetRootGameObjects().First(go => go.name == "Ground");
        ground.transform.position = controller.showcaseCenter;
        ground.transform.localScale = new Vector3(100f, 1f, 100f);
        Material floor = Material("Showcase Ground", "Universal Render Pipeline/Lit");
        floor.SetColor("_BaseColor", new Color(0.47f, 0.48f, 0.52f));
        floor.SetFloat("_Smoothness", 0.12f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = floor;
        Material sky = Material("Showcase Sky", "Chasing Horizon/Menu Sky");
        sky.SetColor("_Zenith", SkyTop);
        sky.SetColor("_Horizon", SkyHorizon);
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.56f, 0.64f, 0.77f);
        RenderSettings.ambientEquatorColor = new Color(0.39f, 0.43f, 0.48f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.25f, 0.28f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = false;
        Light sun = scene.GetRootGameObjects().Select(go => go.GetComponent<Light>()).First(l => l != null);
        sun.transform.rotation = Quaternion.Euler(43f, -35f, 0f);
        sun.color = new Color(1f, 0.96f, 0.91f);
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.82f;
        sun.shadowBias = 0.025f;
        sun.shadowNormalBias = 0.15f;
        RenderSettings.sun = sun;

        var probeObject = new GameObject("Showcase Sky Reflection");
        probeObject.transform.SetParent(controller.transform);
        probeObject.transform.position = bounds.center;
        var probe = probeObject.AddComponent<ReflectionProbe>();
        // A baked sky-only cubemap has no runtime capture cost and is immediately
        // available to URP's reflection atlas, including in background previews.
        probe.mode = ReflectionProbeMode.Custom;
        probe.customBakedTexture = MakeSkyReflection();
        probe.resolution = 128;
        probe.size = Vector3.one * 30f;
        probe.cullingMask = 0; // Sky only: no self-reflection or UI in the paint.
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;
        probe.intensity = 0.35f;
        Debug.Log("Menu showcase mesh bounds: " + bounds + "; camera distance: " + controller.showcaseDistance);
    }

    private static Material Material(string name, string shader)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Cubemap MakeSkyReflection()
    {
        const int size = 64;
        string path = Folder + "/Showcase Reflection.cubemap";
        Cubemap cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        if (cube == null)
        {
            cube = new Cubemap(size, TextureFormat.RGBA32, true) { name = "Showcase Reflection" };
            AssetDatabase.CreateAsset(cube, path);
        }
        for (int face = 0; face < 6; face++)
        {
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = 2f * (x + 0.5f) / size - 1f;
                    float v = 2f * (y + 0.5f) / size - 1f;
                    Vector3 direction = face switch
                    {
                        0 => new Vector3(1, -v, -u),
                        1 => new Vector3(-1, -v, u),
                        2 => new Vector3(u, 1, v),
                        3 => new Vector3(u, -1, -v),
                        4 => new Vector3(u, -v, 1),
                        _ => new Vector3(-u, -v, -1)
                    };
                    float height = direction.normalized.y;
                    pixels[y * size + x] = height >= 0
                        ? Color.Lerp(SkyHorizon, SkyTop,
                            Mathf.Pow(Mathf.Clamp01(height * 2.7f), 0.7f))
                        : Color.Lerp(SkyHorizon, new Color(0.40f, 0.42f, 0.45f), Mathf.Clamp01(-height * 5f));
                }
            cube.SetPixels(pixels, (CubemapFace)face);
        }
        cube.Apply(true, false);
        EditorUtility.SetDirty(cube);
        return cube;
    }

    private static void BuildGarage(RectTransform parent, MainMenuController c)
    {
        RectTransform panel = Rect("Garage Panel", parent, Vector2.zero, new Vector2(1672, 941));
        c.garagePanel = panel.gameObject;
        GarageHeader(panel, "GARAGE", MenuIconGraphic.Symbol.Garage);
        Shape(panel, "Garage surround", 50, 293, 578, 418, GaragePanelGraphic.Profile.Garage);
        c.garageInfo = Label(panel, "Description", "01 / 06    /    RWD    /    EQUIPPED", new Vector2(147, 376), new Vector2(430, 34), 28,
            new Color32(195, 200, 200, 255));
        BuildCarSelector(panel, c);
        c.garageCustomize = GarageButton(panel, "Customize", "CUSTOMIZE", new Vector2(127, 532), new Vector2(431, 58), false, c.OpenCustomize, 36);
        GarageIcon((RectTransform)c.garageCustomize.transform, MenuIconGraphic.Symbol.Wrench, 97, 7, 44, Ink);
        c.garageCustomize.GetComponentInChildren<TMP_Text>().rectTransform.anchoredPosition += Vector2.right * 27f;
        c.garageBack = GarageButton(panel, "Back", "BACK", new Vector2(88, 607), new Vector2(204, 65), false, c.Back, 36);
        c.garageUse = GarageButton(panel, "Use Car", "USE CAR", new Vector2(300, 605), new Vector2(285, 68), true, c.EquipCar, 39);
        VerticalNavigation(c.garageCustomize, c.garageUse, c.garageBack);
        BuildCustomize(parent, c);
        c.EnsureUpgradeUI();
    }

    private static void BuildGameModes(RectTransform parent, MainMenuController c)
    {
        var panel = Rect("Game Mode Panel", parent, Vector2.zero, new Vector2(1672, 941));
        c.gameModePanel = panel.gameObject;
        GarageHeader(panel, "GAME MODE", MenuIconGraphic.Symbol.Play);
        panel.Find("GAME MODE header/Heading").GetComponent<TMP_Text>().fontSize = 55;
        Shape(panel, "Mode surround", 50, 288, 722, 646, GaragePanelGraphic.Profile.Customize);
        c.alpineButton = GarageButton(panel, "Alpine Endless", "ALPINE ENDLESS", new Vector2(111, 400),
            new Vector2(500, 78), true, c.PlayAlpineEndless, 46);
        c.tougeButton = GarageButton(panel, "Touge Downhill", "TOUGE DOWNHILL", new Vector2(111, 496),
            new Vector2(500, 78), false, c.PlayTougeDownhill, 46);
        c.desertButton = GarageButton(panel, "Desert Dune", "DESERT DUNE", new Vector2(111, 592),
            new Vector2(500, 78), false, c.PlayDesertDune, 46);
        c.trainingButton = GarageButton(panel, "Training Track", "TRAINING TRACK", new Vector2(111, 688),
            new Vector2(500, 78), false, c.PlayTrainingTrack, 46);
        c.gameModeStatus = Label(panel, "Mode Status", "", new Vector2(127, 350), new Vector2(475, 32), 23, Paper);
        c.gameModeBack = GarageButton(panel, "Mode Back", "BACK", new Vector2(111, 799),
            new Vector2(500, 70), false, c.Back, 39);
        VerticalNavigation(c.alpineButton, c.tougeButton, c.desertButton, c.trainingButton, c.gameModeBack);
        panel.gameObject.SetActive(false);
    }

    [MenuItem("Tools/Chasing Horizon/Refresh Game Mode Menu")]
    public static void RefreshGameModeMenu()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        var menu = scene.GetRootGameObjects().Select(go => go.GetComponent<MainMenuController>()).First(c => c);
        // Refresh only this panel; leave the authored scenery, garage and settings untouched.
        if (menu.gameModePanel) UnityEngine.Object.DestroyImmediate(menu.gameModePanel);
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Folder + "/Fonts/BarlowCondensed-BoldItalic SDF.asset");
        if (!font) throw new InvalidOperationException("The Barlow Condensed TMP font asset is missing.");
        BuildGameModes((RectTransform)menu.navigation.transform.parent, menu);
        ApplyNavigation(menu);
        Validate(menu);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + scene.path);
    }

    private static void BuildCarSelector(RectTransform panel, MainMenuController c)
    {
        Shape(panel, "Carousel recess", 119, 425, 460, 87, GaragePanelGraphic.Profile.Recess);
        c.garagePrevious = GarageArrow(panel, "Previous Car", 121, 441, 58, 54, MenuIconGraphic.Symbol.Previous, c.PreviousCar);
        c.garageNext = GarageArrow(panel, "Next Car", 519, 441, 58, 54, MenuIconGraphic.Symbol.Next, c.CycleCar);
        c.garageName = Label(panel, "Car Name", "RED COUPE", new Vector2(188, 441), new Vector2(322, 54), 38, Paper);
        c.garageName.alignment = TextAlignmentOptions.Center;
        var rect = At("Drag carousel to browse", panel, new Vector2(213.5f, 436), new Vector2(270, 63));
        Image hit = rect.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var slider = rect.gameObject.AddComponent<Slider>();
        var handleArea = Rect("Handle Area", rect, Vector2.zero, Vector2.zero);
        Stretch(handleArea, Vector2.zero, Vector2.zero);
        slider.handleRect = Rect("Position", handleArea, Vector2.zero, Vector2.zero);
        slider.wholeNumbers = true;
        // Keyboard and D-pad are handled by the menu while vertical focus
        // remains on Use Car and Back.
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        UnityEventTools.AddPersistentListener(slider.onValueChanged, c.PreviewGarageIndex);
        c.garageSlider = slider;
    }

    private static void BuildCustomize(RectTransform parent, MainMenuController c)
    {
        var panel = Rect("Customize Panel", parent, Vector2.zero, new Vector2(1672, 941));
        c.customizePanel = panel.gameObject;
        GarageHeader(panel, "CUSTOMIZE", MenuIconGraphic.Symbol.Wrench);
        Shape(panel, "Customize surround", 50, 288, 722, 562, GaragePanelGraphic.Profile.Customize);
        c.customizeCarName = Label(panel, "Car Name", "RED COUPE", new Vector2(143, 309), new Vector2(384, 65), 56, Paper);
        Shape(panel, "Option well", 383, 462, 329, 196, GaragePanelGraphic.Profile.Recess);
        Shape(panel, "Category divider", 368, 404, 2, 309, GaragePanelGraphic.Profile.Rule, new Color32(114, 126, 134, 255));
        var names = new[] { "LIVERY", "WHEELS", "BODY KIT", "UNDERGLOW", "TUNES" };
        var icons = new[] { MenuIconGraphic.Symbol.Spray, MenuIconGraphic.Symbol.Wheel, MenuIconGraphic.Symbol.BodyKit,
            MenuIconGraphic.Symbol.Underglow, MenuIconGraphic.Symbol.Wrench };
        var list = Rect("Category List", panel, new Vector2(90, 386), new Vector2(280, 330));
        list.gameObject.AddComponent<RectMask2D>();
        var viewport = list;
        var content = Rect("Content", viewport, Vector2.zero, new Vector2(280, 420));
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0, 1);
        content.anchoredPosition = Vector2.zero;
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24f;
        scroll.inertia = true;
        c.customizeCategories = new Button[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var button = GarageButton(panel, names[i], names[i], new Vector2(8 - i * 2, 6 + i * 68),
                new Vector2(262 - i * 4, 58), i == 0, null, i == MainMenuController.UnderglowCategory ? 28 : 34);
            ((RectTransform)button.transform).SetParent(content, false);
            UnityEventTools.AddIntPersistentListener(button.onClick, c.ChooseCategory, i);
            GarageIcon((RectTransform)button.transform, icons[i], 25, 8, 42, i == 0 ? Color.white : Ink);
            button.GetComponentInChildren<TMP_Text>().rectTransform.anchoredPosition += Vector2.right * 18f;
            var motion = button.GetComponent<MenuButtonMotion>();
            if (motion)
            {
                motion.suppressCardFocus = true;
                motion.hoverPrimaryCard = true;
                motion.hoverGraphicColor = Color.clear;
            }
            c.customizeCategories[i] = button;
        }
        content.sizeDelta = new Vector2(280, 6 + names.Length * 68 + 10);
        c.customizeHeading = Label(panel, "Category Title", "LIVERY", new Vector2(397, 399), new Vector2(256, 55), 39, Paper);
        c.customizePrevious = GarageArrow(panel, "Previous Livery", 385, 522, 32, 47, MenuIconGraphic.Symbol.Previous, c.PreviousLivery);
        c.customizeNext = GarageArrow(panel, "Next Livery", 680, 522, 32, 47, MenuIconGraphic.Symbol.Next, c.NextLivery);
        c.liveryOptions = new Button[GarageLivery.Count];
        for (int i = 0; i < c.liveryOptions.Length; i++)
        {
            int column = i % 4;
            int row = i / 4;
            int x = 425 + 64 * column;
            int y = 486 + 67 * row;
            var tile = Shape(panel, GarageLivery.Name(i), x, y, 56, 54, GaragePanelGraphic.Profile.Swatch);
            tile.raycastTarget = true;
            var button = tile.gameObject.AddComponent<Button>();
            button.targetGraphic = tile;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            UnityEventTools.AddIntPersistentListener(button.onClick, c.ChooseLivery, i);
            c.liveryOptions[i] = button;
        }
        c.customizeOption = Label(panel, "Option Name", "FACTORY", new Vector2(390, 623), new Vector2(318, 58), 24, Paper);
        c.customizeOption.alignment = TextAlignmentOptions.Top;
        c.customizeBack = GarageButton(panel, "Customize Back", "BACK", new Vector2(89, 737), new Vector2(272, 70), false, c.CloseCustomize, 39);
        c.customizeApply = GarageButton(panel, "Apply", "APPLY", new Vector2(368, 737), new Vector2(326, 70), true, c.ApplyCustomize, 39);
        VerticalNavigation(c.customizeCategories.Concat(new[] { c.customizeApply, c.customizeBack }).ToArray());
        panel.gameObject.SetActive(false);
    }

    private static GaragePanelGraphic Shape(RectTransform parent, string name, int x, int y, int w, int h,
        GaragePanelGraphic.Profile profile, Color? color = null)
    {
        var shape = At(name, parent, new Vector2(x, y), new Vector2(w, h)).gameObject.AddComponent<GaragePanelGraphic>();
        shape.profile = profile;
        shape.color = color ?? Color.white;
        shape.raycastTarget = false;
        return shape;
    }

    private static void GarageHeader(RectTransform panel, string title, MenuIconGraphic.Symbol symbol)
    {
        var accent = At("Header red backing", panel, new Vector2(122, 211), new Vector2(502, 87)).gameObject.AddComponent<MenuCardGraphic>();
        accent.primary = accent.toonOutline = true;
        accent.raycastTarget = false;
        var rect = At(title + " header", panel, new Vector2(95, 182), new Vector2(506, 96));
        var header = rect.gameObject.AddComponent<MenuCardGraphic>();
        header.toonOutline = true;
        header.raycastTarget = false;
        GarageIcon(rect, symbol, 62, 18, 59, Ink);
        Label(rect, "Heading", title, new Vector2(147, -1), new Vector2(346, 96), 65, Ink);
    }

    private static void GarageIcon(RectTransform parent, MenuIconGraphic.Symbol symbol, float x, float y, float size, Color tint)
    {
        var icon = At("Icon", parent, new Vector2(x, y), new Vector2(size, size)).gameObject.AddComponent<MenuIconGraphic>();
        icon.symbol = symbol;
        icon.color = tint;
        icon.raycastTarget = false;
    }

    private static Button GarageArrow(RectTransform panel, string name, float x, float y, float w, float h,
        MenuIconGraphic.Symbol symbol, UnityAction action)
    {
        var rect = At(name, panel, new Vector2(x, y), new Vector2(w, h));
        var button = RallyMenuTheme.AddCardButton(rect, false);
        ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        GarageIcon(rect, symbol, (w - 28) / 2f, (h - 28) / 2f, 28, Ink);
        if (action != null) UnityEventTools.AddPersistentListener(button.onClick, action);
        return button;
    }

    private static Button GarageButton(RectTransform parent, string name, string title, Vector2 position, Vector2 size,
        bool primary, UnityAction action, int labelSize = 33)
    {
        var rect = At(name, parent, position, size);
        var button = RallyMenuTheme.AddCardButton(rect, primary);
        ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
        if (action != null) UnityEventTools.AddPersistentListener(button.onClick, action);
        var label = Label(rect, "Label", title, Vector2.zero, size, labelSize, primary ? Color.white : Ink);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }

    [MenuItem("Tools/Chasing Horizon/Refresh Garage UI")]
    public static void RefreshGarageUI()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        var menu = scene.GetRootGameObjects().Select(go => go.GetComponent<MainMenuController>()).First(c => c);
        RefreshGarage(menu);
        Validate(menu);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + scene.path);
    }

    public static void RefreshGarage(MainMenuController menu)
    {
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Folder + "/Fonts/BarlowCondensed-BoldItalic SDF.asset");
        if (!font) throw new InvalidOperationException("The Barlow Condensed TMP font asset is missing.");
        var frame = (RectTransform)menu.garagePanel.transform.parent;
        int order = menu.garagePanel.transform.GetSiblingIndex();
        UnityEngine.Object.DestroyImmediate(menu.garagePanel);
        if (menu.customizePanel) UnityEngine.Object.DestroyImmediate(menu.customizePanel);
        if (menu.upgradePanel) UnityEngine.Object.DestroyImmediate(menu.upgradePanel);
        BuildGarage(frame, menu);
        menu.garagePanel.transform.SetSiblingIndex(order);
        menu.garagePanel.SetActive(false);
        ApplyNavigation(menu);
    }

    private static void BuildSettings(RectTransform parent, MainMenuController c)
    {
        RectTransform panel = Rect("Settings Panel", parent, Vector2.zero, new Vector2(1672, 941));
        c.settingsPanel = panel.gameObject;

        // Match the garage/customize header and card language.
        var accent = At("Header red backing", panel, new Vector2(122, 211), new Vector2(502, 87)).gameObject.AddComponent<MenuCardGraphic>();
        accent.primary = accent.toonOutline = true;
        accent.raycastTarget = false;
        var header = At("SETTINGS header", panel, new Vector2(95, 182), new Vector2(506, 96)).gameObject.AddComponent<MenuCardGraphic>();
        header.toonOutline = true;
        header.raycastTarget = false;
        GarageIcon((RectTransform)header.transform, MenuIconGraphic.Symbol.Settings, 62, 18, 59, Ink);
        Label((RectTransform)header.transform, "Heading", "SETTINGS", new Vector2(147, -1), new Vector2(346, 96), 65, Ink);

        Shape(panel, "Settings surround", 50, 288, 722, 562, GaragePanelGraphic.Profile.Customize);
        Label(panel, "Section", "AUDIO  /  DISPLAY", new Vector2(111, 322), new Vector2(600, 38), 28, new Color32(195, 200, 200, 255));
        Shape(panel, "Divider", 111, 392, 520, 2, GaragePanelGraphic.Profile.Rule, RallyMenuTheme.Control);
        Shape(panel, "Divider accent", 111, 392, 66, 3, GaragePanelGraphic.Profile.Rule, RallyMenuTheme.Accent);
        Shape(panel, "Option well", 111, 414, 570, 250, GaragePanelGraphic.Profile.Recess);

        Label(panel, "Volume Label", "MASTER VOLUME", new Vector2(153, 440), new Vector2(360, 44), 32, Paper);
        c.volumeValue = Label(panel, "Volume Value", "80%", new Vector2(535, 440), new Vector2(126, 44), 32, Paper);
        c.volumeValue.alignment = TextAlignmentOptions.Right;
        RectTransform sliderRect = At("Master Volume", panel, new Vector2(153, 492), new Vector2(486, 30));
        c.volume = sliderRect.gameObject.AddComponent<Slider>();
        Image track = Image("Track", sliderRect, RallyMenuTheme.Control);
        Stretch(track.rectTransform, Vector2.zero, Vector2.zero);
        RectTransform fillArea = Rect("Fill Area", sliderRect, Vector2.zero, Vector2.zero);
        Stretch(fillArea, Vector2.zero, Vector2.zero);
        Image fill = Image("Fill", fillArea, RallyMenuTheme.Accent);
        Stretch(fill.rectTransform, Vector2.zero, Vector2.zero);
        RectTransform handleArea = Rect("Handle Area", sliderRect, Vector2.zero, Vector2.zero);
        Stretch(handleArea, new Vector2(10, 0), new Vector2(-10, 0));
        Image handle = Image("Handle", handleArea, Paper);
        handle.rectTransform.anchorMin = Vector2.zero;
        handle.rectTransform.anchorMax = new Vector2(0, 1);
        handle.rectTransform.pivot = new Vector2(.5f, 1);
        handle.rectTransform.sizeDelta = new Vector2(20, 0);
        c.volume.fillRect = fill.rectTransform;
        c.volume.handleRect = handle.rectTransform;
        c.volume.targetGraphic = handle;
        c.volume.value = 0.8f;
        c.volume.direction = Slider.Direction.LeftToRight;

        RectTransform toggleRect = At("Fullscreen", panel, new Vector2(153, 552), new Vector2(486, 62));
        c.fullscreen = toggleRect.gameObject.AddComponent<Toggle>();
        Label(toggleRect, "Label", "FULLSCREEN", Vector2.zero, new Vector2(305, 62), 32, Paper);
        Image box = Image("Box", toggleRect, RallyMenuTheme.Control);
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(0, 1);
        box.rectTransform.pivot = new Vector2(0, 1);
        box.rectTransform.anchoredPosition = new Vector2(448, -12);
        box.rectTransform.sizeDelta = new Vector2(38, 38);
        Image check = Image("Enabled", box.transform, RallyMenuTheme.Accent);
        Stretch(check.rectTransform, new Vector2(7, 7), new Vector2(-7, -7));
        c.fullscreen.targetGraphic = box;
        c.fullscreen.graphic = check;
        c.fullscreen.isOn = true;

        c.settingsBack = GarageButton(panel, "Back", "BACK", new Vector2(195.5f, 737), new Vector2(431, 70), false, c.Back, 39);
    }

    private static void Panel(RectTransform parent, Vector2 topLeft, Vector2 size)
    {
        RectTransform r = At("Panel Background", parent, topLeft, size);
        Image image = r.gameObject.AddComponent<Image>();
        image.color = RallyMenuTheme.Panel;
        RectTransform stripe = At("Red Accent", r, Vector2.zero, new Vector2(size.x, 5));
        stripe.gameObject.AddComponent<Image>().color = RallyMenuTheme.Accent;
    }

    private static Button Card(RectTransform parent, string name, string title, Vector2 position, Vector2 size,
        bool primary, MenuIconGraphic.Symbol icon, UnityAction action)
    {
        RectTransform rect = At(name, parent, position, size);
        Button button = RallyMenuTheme.AddCardButton(rect, primary);
        ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
        UnityEventTools.AddPersistentListener(button.onClick, action);
        float iconSize = primary ? 77f : 80f;
        RectTransform iconRect = At("Icon", rect, new Vector2(primary ? 72 : 64, (size.y - iconSize) * 0.5f),
            new Vector2(iconSize, iconSize));
        MenuIconGraphic symbol = iconRect.gameObject.AddComponent<MenuIconGraphic>();
        symbol.symbol = icon;
        symbol.color = primary ? Color.white : Ink;
        symbol.raycastTarget = false;
        TMP_Text label = Label(rect, "Label", title, new Vector2(primary ? 188 : 191, -1),
            new Vector2(size.x - 230, size.y), primary ? 79 : 59, primary ? Color.white : Ink);
        label.rectTransform.localScale = Vector3.Scale(label.rectTransform.localScale, new Vector3(1.25f, 1f, 1f));
        return button;
    }

    private static Button SmallButton(RectTransform parent, string name, string text, Vector2 position, Vector2 size, UnityAction action)
    {
        RectTransform r = At(name, parent, position, size);
        Image image = r.gameObject.AddComponent<Image>();
        image.color = new Color32(215, 27, 58, 255);
        Button button = r.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        UnityEventTools.AddPersistentListener(button.onClick, action);
        TMP_Text label = Label(r, "Label", text, Vector2.zero, size, 31, Paper);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static TMP_Text Label(RectTransform parent, string name, string value, Vector2 position, Vector2 size,
        int fontSize, Color tint)
    {
        RectTransform rect = At(name, parent, position, size);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Normal; // The font file is already bold italic.
        text.text = value;
        text.color = tint;
        text.alignment = TextAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static Image Image(string name, Transform parent, Color color)
    {
        RectTransform r = Rect(name, parent, Vector2.zero, Vector2.zero);
        Image image = r.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform At(string name, Transform parent, Vector2 topLeft, Vector2 size)
    {
        RectTransform rect = Rect(name, parent, new Vector2(topLeft.x, -topLeft.y), size);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        return rect;
    }

    private static void Stretch(RectTransform r, Vector2 min, Vector2 max)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = min;
        r.offsetMax = max;
    }

    [MenuItem("Tools/Chasing Horizon/Refresh Menu Navigation")]
    public static void RefreshNavigation()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        var menu = scene.GetRootGameObjects().Select(go => go.GetComponent<MainMenuController>()).First(c => c);
        ApplyNavigation(menu);
        Validate(menu);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + scene.path);
        Debug.Log("Menu navigation refreshed for gamepad, keyboard, and mouse.");
    }

    // Reusable authoring step: the controller drives focus itself so keyboard,
    // gamepad, and pointer all share one set of explicit, non-dead-end links.
    public static void ApplyNavigation(MainMenuController c)
    {
        if (!c) throw new InvalidOperationException("Main menu controller is missing.");

        VerticalNavigation(c.navigation.GetComponentsInChildren<Button>(true));
        foreach (var motion in c.navigation.GetComponentsInChildren<MenuButtonMotion>(true))
            motion.immediateFocus = true;
        if (c.gameModePanel) VerticalNavigation(new[] { c.alpineButton, c.tougeButton, c.desertButton,
            c.trainingButton, c.gameModeBack }.Where(b => b).ToArray());

        Link(c.garagePrevious, c.garageBack, c.garageCustomize, c.garageNext, c.garageSlider);
        Link(c.garageSlider, c.garageBack, c.garageCustomize, c.garagePrevious, c.garageNext);
        Link(c.garageNext, c.garageBack, c.garageCustomize, c.garageSlider, c.garagePrevious);
        Link(c.garageCustomize, c.garageSlider, c.garageUpgrade ? c.garageUpgrade : c.garageUse);
        if (c.garageUpgrade) Link(c.garageUpgrade, c.garageCustomize, c.garageUse);
        Link(c.garageUse, c.garageUpgrade ? c.garageUpgrade : c.garageCustomize, c.garageBack);
        Link(c.garageBack, c.garageUse, c.garagePrevious);

        int categories = c.customizeCategories.Length;
        for (int i = 0; i < categories; i++)
            Link(c.customizeCategories[i], c.customizeCategories[(i + categories - 1) % categories],
                i == categories - 1 ? (Selectable)c.customizePrevious : c.customizeCategories[i + 1]);
        int swatches = c.liveryOptions.Length;
        Selectable lastLivery = swatches > 0 ? c.liveryOptions[swatches - 1] : c.customizeNext;
        Link(c.customizePrevious, c.customizeCategories[categories - 1], c.customizeApply, lastLivery, c.liveryOptions[0]);
        for (int i = 0; i < swatches; i++)
            Link(c.liveryOptions[i], c.customizeCategories[categories - 1], c.customizeApply,
                i == 0 ? c.customizePrevious : c.liveryOptions[i - 1],
                i == swatches - 1 ? c.customizeNext : c.liveryOptions[i + 1]);
        Link(c.customizeNext, c.customizeCategories[categories - 1], c.customizeApply, lastLivery, c.customizePrevious);
        Link(c.customizeApply, lastLivery, c.customizeBack);
        Link(c.customizeBack, c.customizeApply, c.customizeCategories[0]);

        Link(c.volume, c.settingsBack, c.fullscreen);
        Link(c.fullscreen, c.volume, c.settingsBack);
        Link(c.settingsBack, c.fullscreen, c.volume);

        EnsureMotion(c.garageSlider);
        EnsureMotion(c.volume);
        EnsureMotion(c.fullscreen);
        EnsureMotion(c.settingsBack);
        foreach (Button swatch in c.liveryOptions)
        {
            EnsureMotion(swatch);
            var motion = swatch.GetComponent<MenuButtonMotion>();
            if (motion)
            {
                motion.focusOutlineColor = Color.white;
                motion.immediateFocus = true;
            }
        }
        EnsureSubmenuGroups(c);

        // Built-in 2D-vector movement is replaced by the controller's single
        // focus graph; Submit, Cancel, Point, and Click stay on the UI module.
        var module = UnityEngine.Object.FindAnyObjectByType<InputSystemUIInputModule>();
        if (module) module.move = null;
    }

    private static void Link(Selectable target, Selectable up = null, Selectable down = null,
        Selectable left = null, Selectable right = null)
    {
        if (!target) return;
        Navigation nav = target.navigation;
        nav.mode = Navigation.Mode.Explicit;
        nav.selectOnUp = up;
        nav.selectOnDown = down;
        nav.selectOnLeft = left;
        nav.selectOnRight = right;
        target.navigation = nav;
    }

    private static void EnsureMotion(Selectable target)
    {
        if (target && !target.GetComponent<MenuButtonMotion>()) target.gameObject.AddComponent<MenuButtonMotion>();
    }

    private static void EnsureSubmenuGroups(MainMenuController c)
    {
        var targets = new List<GameObject>();
        AddSubmenuTarget(targets, c.customizeHeading ? c.customizeHeading.gameObject : null);
        AddSubmenuTarget(targets, FindChild(c.customizePanel, "Option well"));
        AddSubmenuTarget(targets, c.customizePrevious ? c.customizePrevious.gameObject : null);
        AddSubmenuTarget(targets, c.customizeNext ? c.customizeNext.gameObject : null);
        AddSubmenuTarget(targets, c.customizeOption ? c.customizeOption.gameObject : null);
        AddSubmenuTarget(targets, c.customizeApply ? c.customizeApply.gameObject : null);
        foreach (Button swatch in c.liveryOptions)
            AddSubmenuTarget(targets, swatch ? swatch.gameObject : null);
        c.customizeSubmenuGroups = targets.Select(EnsureCanvasGroup).Where(group => group).ToArray();
    }

    private static void AddSubmenuTarget(List<GameObject> targets, GameObject target)
    {
        if (target && !targets.Contains(target)) targets.Add(target);
    }

    private static GameObject FindChild(GameObject root, string name)
    {
        if (!root) return null;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child.gameObject;
        return null;
    }

    private static CanvasGroup EnsureCanvasGroup(GameObject target)
    {
        if (!target) return null;
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        return group ? group : target.AddComponent<CanvasGroup>();
    }

    private static void VerticalNavigation(params Button[] buttons)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length];
            nav.selectOnDown = buttons[(i + 1) % buttons.Length];
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            buttons[i].navigation = nav;
        }
    }

    private static void Validate(MainMenuController c)
    {
        if (c.displayCar == null || c.menuCamera == null || c.navigation == null || c.customizePanel == null ||
            c.settingsPanel == null || c.garagePanel == null || c.volume == null || c.fullscreen == null ||
            c.garageSlider == null || c.garagePrevious == null || c.garageNext == null ||
            c.gameModePanel == null || c.alpineButton == null || c.desertButton == null || c.trainingButton == null ||
            c.gameModeBack == null || c.gameModeStatus == null)
            throw new InvalidOperationException("Main menu has an unassigned scene reference.");
        if (c.navigation.GetComponentsInChildren<Button>().Length != 4)
            throw new InvalidOperationException("Expected four main navigation buttons.");
        foreach (Button button in c.GetComponentsInChildren<Button>(true))
            if (button.onClick.GetPersistentEventCount() != 1 ||
                button.onClick.GetPersistentTarget(0) != c)
                throw new InvalidOperationException("Missing action on " + button.name);
        if (!c.displayCar.GetComponent<Rigidbody>().isKinematic ||
            c.displayCar.GetComponent<ArcadeCarController>() != null)
            throw new InvalidOperationException("The showcase must not run driving physics.");
        if (UnityEngine.Object.FindAnyObjectByType<InputSystemUIInputModule>() == null)
            throw new InvalidOperationException("The menu needs an Input System UI module.");
    }

    [MenuItem("Tools/Chasing Horizon/Capture Main Menu Preview")]
    public static void CapturePreview()
    {
        var controller = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        if (controller == null) return;
        Canvas canvas = controller.GetComponentInChildren<Canvas>();
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        Camera camera = controller.menuCamera;
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        float previousScale = canvas.scaleFactor;
        Vector3 previousCameraPosition = camera.transform.position;
        Quaternion previousCameraRotation = camera.transform.rotation;
        float previousCameraAspect = camera.aspect;
        var target = new RenderTexture(1672, 941, 24, RenderTextureFormat.ARGB32);
        var world = new RenderTexture(1672, 941, 24, RenderTextureFormat.ARGB32);
        var uiCameraObject = new GameObject("Menu preview compositing camera") { hideFlags = HideFlags.HideAndDontSave };
        var uiCamera = uiCameraObject.AddComponent<Camera>();
        uiCamera.enabled = false;
        uiCamera.clearFlags = CameraClearFlags.SolidColor;
        uiCamera.backgroundColor = Color.black;
        uiCamera.cullingMask = 1 << canvas.gameObject.layer;
        uiCamera.allowHDR = false;
        uiCamera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        GameObject backplate = null;
        var texture = new Texture2D(1672, 941, TextureFormat.RGB24, false);
        try
        {
            // Reproduce the runtime overlay order: grade the world, then draw
            // the crisp native menu on top, without running its text through DOF.
            camera.targetTexture = world;
            camera.aspect = 1672f / 941f;
            controller.FrameShowcase();
            // Allow SRP to populate its reflection atlas for this target first.
            camera.Render();
            camera.Render();
            uiCamera.targetTexture = target;
            uiCamera.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = uiCamera;
            canvas.planeDistance = 1f;
            canvas.scaleFactor = 1f;
            backplate = new GameObject("Preview background", typeof(RectTransform), typeof(RawImage));
            backplate.hideFlags = HideFlags.HideAndDontSave;
            backplate.layer = canvas.gameObject.layer;
            RectTransform rect = (RectTransform)backplate.transform;
            rect.SetParent(canvas.transform, false);
            rect.SetAsFirstSibling();
            Stretch(rect, Vector2.zero, Vector2.zero);
            backplate.GetComponent<RawImage>().texture = world;
            foreach (Graphic graphic in canvas.GetComponentsInChildren<Graphic>())
                graphic.SetAllDirty();
            Canvas.ForceUpdateCanvases();
            uiCamera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, 1672, 941), 0, 0);
            texture.Apply();
            string path = Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Debug.Log("Main menu preview: " + path);
        }
        finally
        {
            if (backplate) UnityEngine.Object.DestroyImmediate(backplate);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            canvas.scaleFactor = previousScale;
            scaler.enabled = true;
            camera.targetTexture = previousTarget;
            camera.aspect = previousCameraAspect;
            camera.transform.SetPositionAndRotation(previousCameraPosition, previousCameraRotation);
            RenderTexture.active = previousActive;
            uiCamera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(uiCameraObject);
            world.Release();
            UnityEngine.Object.DestroyImmediate(world);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
