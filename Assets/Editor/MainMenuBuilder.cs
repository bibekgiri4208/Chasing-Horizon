using System;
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
    private static Font font;

    [MenuItem("Tools/Chasing Horizon/Build Main Menu")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        GameObject previous = scene.GetRootGameObjects().FirstOrDefault(go => go.name == RootName);
        if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
        font = AssetDatabase.LoadAssetAtPath<Font>(Folder + "/Fonts/BarlowCondensed-BoldItalic.ttf");
        if (font == null) throw new InvalidOperationException("The Barlow Condensed menu font is missing.");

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
        paint[0] = AssetDatabase.LoadAssetAtPath<Material>("Assets/3D Models/Drift car/Materials/Car_WineRed.mat");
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
        controller.FrameShowcase();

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
        var header = At("Garage Header", panel, new Vector2(80, 274), new Vector2(540, 98));
        var graphic = header.gameObject.AddComponent<MenuCardGraphic>();
        graphic.toonOutline = true;
        graphic.raycastTarget = false;
        var iconRect = At("Garage Icon", header, new Vector2(61, 20), new Vector2(57, 57));
        var icon = iconRect.gameObject.AddComponent<MenuIconGraphic>();
        icon.symbol = MenuIconGraphic.Symbol.Garage;
        icon.color = Ink;
        icon.raycastTarget = false;
        Label(header, "Heading", "GARAGE", new Vector2(143, 0), new Vector2(330, 98), 65, Ink);

        Panel(panel, new Vector2(97, 394), new Vector2(501, 349));
        c.garageName = Label(panel, "Car Name", "RED COUPE", new Vector2(128, 407), new Vector2(431, 66), 55, Paper);
        c.garageInfo = Label(panel, "Description", "01 / 04     /     RWD     /     EQUIPPED", new Vector2(132, 475), new Vector2(430, 36), 26,
            new Color32(182, 193, 200, 255));
        c.garageRedCar = GarageButton(panel, "Red Coupe Card", "RED COUPE", new Vector2(123, 525), new Vector2(112, 58), true, c.PreviewRedCoupe, 27);
        c.garageTofuCar = GarageButton(panel, "Tofu86 Card", "TOFU86", new Vector2(243, 525), new Vector2(91, 58), false, c.PreviewTofu86, 27);
        c.garageBmwCar = GarageButton(panel, "BMW M3 Card", "BMW M3", new Vector2(342, 525), new Vector2(100, 58), false, c.PreviewBmwM3, 27);
        c.garageRoadsterCar = GarageButton(panel, "Roadster Card", "ROADSTER", new Vector2(450, 525), new Vector2(117, 58), false, c.PreviewRoadster, 27);
        // Pointer shortcuts. Keyboard and D-pad browse the preview directly;
        // vertical focus is reserved for the two actions below.
        c.garageRedCar.navigation = new Navigation { mode = Navigation.Mode.None };
        c.garageTofuCar.navigation = new Navigation { mode = Navigation.Mode.None };
        c.garageBmwCar.navigation = new Navigation { mode = Navigation.Mode.None };
        c.garageRoadsterCar.navigation = new Navigation { mode = Navigation.Mode.None };
        var hint = Label(panel, "Browse Hint", "LEFT / RIGHT   •   ARROW KEYS OR D-PAD", new Vector2(125, 605),
            new Vector2(445, 30), 23, new Color32(182, 193, 200, 255));
        hint.alignment = TextAnchor.MiddleCenter;
        c.garageBack = GarageButton(panel, "Back", "BACK", new Vector2(123, 654), new Vector2(169, 63), false, c.Back);
        c.garageUse = GarageButton(panel, "Use Car", "USE CAR", new Vector2(310, 654), new Vector2(256, 63), true, c.EquipCar);
        VerticalNavigation(c.garageUse, c.garageBack);
    }

    private static Button GarageButton(RectTransform parent, string name, string title, Vector2 position, Vector2 size,
        bool primary, UnityAction action, int labelSize = 33)
    {
        var rect = At(name, parent, position, size);
        var button = RallyMenuTheme.AddCardButton(rect, primary);
        ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
        UnityEventTools.AddPersistentListener(button.onClick, action);
        var label = Label(rect, "Label", title, Vector2.zero, size, labelSize, primary ? Color.white : Ink);
        label.alignment = TextAnchor.MiddleCenter;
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
        font = AssetDatabase.LoadAssetAtPath<Font>(Folder + "/Fonts/BarlowCondensed-BoldItalic.ttf");
        if (!font) throw new InvalidOperationException("The Barlow Condensed menu font is missing.");
        var frame = (RectTransform)menu.garagePanel.transform.parent;
        int order = menu.garagePanel.transform.GetSiblingIndex();
        UnityEngine.Object.DestroyImmediate(menu.garagePanel);
        BuildGarage(frame, menu);
        menu.garagePanel.transform.SetSiblingIndex(order);
        menu.garagePanel.SetActive(false);
    }

    private static void BuildSettings(RectTransform parent, MainMenuController c)
    {
        RectTransform panel = Rect("Settings Panel", parent, Vector2.zero, new Vector2(1672, 941));
        c.settingsPanel = panel.gameObject;
        Panel(panel, new Vector2(80, 275), new Vector2(540, 485));
        Label(panel, "Heading", "SETTINGS", new Vector2(130, 300), new Vector2(440, 85), 70, Paper);
        Label(panel, "Volume Label", "MASTER VOLUME", new Vector2(132, 418), new Vector2(310, 45), 32, Paper);
        c.volumeValue = Label(panel, "Volume Value", "80%", new Vector2(466, 418), new Vector2(100, 45), 32, Paper);
        c.volumeValue.alignment = TextAnchor.MiddleRight;
        RectTransform sliderRect = At("Master Volume", panel, new Vector2(136, 485), new Vector2(424, 30));
        c.volume = sliderRect.gameObject.AddComponent<Slider>();
        Image track = Image("Track", sliderRect, RallyMenuTheme.Control);
        Stretch(track.rectTransform, new Vector2(0, 10), new Vector2(0, -10));
        RectTransform fillArea = Rect("Fill Area", sliderRect, Vector2.zero, Vector2.zero);
        Stretch(fillArea, new Vector2(0, 10), new Vector2(-14, -10));
        Image fill = Image("Fill", fillArea, RallyMenuTheme.Accent);
        Stretch(fill.rectTransform, Vector2.zero, Vector2.zero);
        RectTransform handleArea = Rect("Handle Area", sliderRect, Vector2.zero, Vector2.zero);
        Stretch(handleArea, new Vector2(8, 0), new Vector2(-8, 0));
        Image handle = Image("Handle", handleArea, Paper);
        handle.rectTransform.sizeDelta = new Vector2(16, 30);
        c.volume.fillRect = fill.rectTransform;
        c.volume.handleRect = handle.rectTransform;
        c.volume.targetGraphic = handle;
        c.volume.value = 0.8f;
        c.volume.direction = Slider.Direction.LeftToRight;

        RectTransform toggleRect = At("Fullscreen", panel, new Vector2(132, 554), new Vector2(430, 50));
        c.fullscreen = toggleRect.gameObject.AddComponent<Toggle>();
        Image box = Image("Box", toggleRect, RallyMenuTheme.Control);
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(1, 0.5f);
        box.rectTransform.anchoredPosition = new Vector2(-20, 0);
        box.rectTransform.sizeDelta = new Vector2(38, 38);
        Image check = Image("Enabled", box.transform, RallyMenuTheme.Accent);
        Stretch(check.rectTransform, new Vector2(7, 7), new Vector2(-7, -7));
        c.fullscreen.targetGraphic = box;
        c.fullscreen.graphic = check;
        c.fullscreen.isOn = true;
        Label(toggleRect, "Label", "FULLSCREEN", Vector2.zero, new Vector2(310, 50), 32, Paper);
        c.settingsBack = SmallButton(panel, "Back", "BACK", new Vector2(128, 660), new Vector2(438, 65), c.Back);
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
        Text label = Label(rect, "Label", title, new Vector2(primary ? 188 : 191, -1),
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
        Text label = Label(r, "Label", text, Vector2.zero, size, 31, Paper);
        label.alignment = TextAnchor.MiddleCenter;
        return button;
    }

    private static Text Label(RectTransform parent, string name, string value, Vector2 position, Vector2 size, int fontSize, Color tint)
    {
        // Rasterize the dynamic glyphs at twice the linear density, including on
        // the horizontally stretched nav cards, without enlarging the controls.
        const int density = 2;
        RectTransform rect = At(name, parent, position, size * density);
        rect.localScale = new Vector3(1f / density, 1f / density, 1f);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize * density;
        text.fontStyle = FontStyle.Normal; // The font file is already bold italic.
        text.text = value;
        text.color = tint;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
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

    private static void VerticalNavigation(params Button[] buttons)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length];
            nav.selectOnDown = buttons[(i + 1) % buttons.Length];
            buttons[i].navigation = nav;
        }
    }

    private static void Validate(MainMenuController c)
    {
        if (c.displayCar == null || c.menuCamera == null || c.navigation == null ||
            c.settingsPanel == null || c.garagePanel == null || c.volume == null || c.fullscreen == null)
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
            controller.FrameShowcase();
            RenderTexture.active = previousActive;
            uiCamera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(uiCameraObject);
            world.Release();
            UnityEngine.Object.DestroyImmediate(world);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(texture);
            if (!Application.isPlaying)
            {
                EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
                EditorSceneManager.SaveScene(controller.gameObject.scene);
            }
        }
    }
}
