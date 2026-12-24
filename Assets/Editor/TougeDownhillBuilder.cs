using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class TougeDownhillBuilder
{
    public const string ScenePath = "Assets/Scenes/Touge Downhill.unity";

    [MenuItem("Tools/Chasing Horizon/Create Touge Downhill")]
    public static void Build()
    {
        if (File.Exists(ScenePath)) throw new InvalidOperationException("Touge Downhill already exists.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene previous = SceneManager.GetActiveScene();
        // Copy the Alpine scene so lighting can be authored locally to the pass.
        if (!AssetDatabase.CopyAsset("Assets/Scenes/Alpine Endless.unity", ScenePath))
            throw new InvalidOperationException("Could not copy the Alpine scene.");
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var roots = scene.GetRootGameObjects();
            var course = roots.SelectMany(g => g.GetComponentsInChildren<AlpineEndlessRoad>()).Single();
            course.gameObject.name = "Touge Downhill - Finite Alpine Drift Course";
            course.tougeDownhill = true;
            course.roadHalfWidth = 2.4f;
            course.sceneryRadius = 3;
            var run = course.gameObject.AddComponent<TougeDownhillRun>();
            run.labelFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                MenuTypographyAuthoring.FontPath);
            var camera = roots.SelectMany(g => g.GetComponentsInChildren<Camera>()).First();
            ConfigureRoadAssets(course);
            ConfigureVista(course, camera);
            TougeFinishPaddockAuthoring.Configure(course);
            course.Rebuild();
            var sample = course.SampleAtDistance(7);
            foreach (var car in roots.SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>(true)))
                car.transform.SetPositionAndRotation(sample.position + Vector3.up * .35f,
                    Quaternion.LookRotation(sample.forward));
            camera.GetComponent<RacingChaseCamera>().SetTarget(course.driver);
            camera.GetComponent<RacingChaseCamera>().SnapToTarget();
            EditorSceneManager.SaveScene(scene);
            if (!EditorBuildSettings.scenes.Any(s => s.path == ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Concat(
                    new[] { new EditorBuildSettingsScene(ScenePath, true) }).ToArray();
            AssetDatabase.SaveAssets();
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
        UpdateMenu();
    }

    [MenuItem("Tools/Chasing Horizon/Rebuild Reference Touge and Lake Panorama")]
    public static void Revise()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool open = scene.IsValid() && scene.isLoaded;
        if (!open) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var roots = scene.GetRootGameObjects();
            var course = roots.SelectMany(g => g.GetComponentsInChildren<AlpineEndlessRoad>()).Single();
            var camera = roots.SelectMany(g => g.GetComponentsInChildren<Camera>()).First();
            course.roadHalfWidth = 2.4f;
            course.pinesPerTile = 36;
            course.grassPerTile = 1100;
            ConfigureRoadAssets(course);
            ConfigureVista(course, camera);
            TougeFinishPaddockAuthoring.Configure(course);
            course.Rebuild();
            var spawn = course.SampleAtDistance(7);
            foreach (var car in roots.SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>(true)))
                car.transform.SetPositionAndRotation(spawn.position + Vector3.up * .35f,
                    Quaternion.LookRotation(spawn.forward));
            camera.GetComponent<RacingChaseCamera>().SetTarget(course.driver);
            camera.GetComponent<RacingChaseCamera>().SnapToTarget();
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (!open) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
    }

    private static void ConfigureRoadAssets(AlpineEndlessRoad course)
    {
        course.asphaltMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Asphalt.mat");
        course.waterMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Touge/Valley Lake.mat");
        course.tougeHillMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Touge/Lake Hills.mat");
        course.chimneySmokeMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Effects/Tire Smoke.mat");
        course.campfireMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Touge/Hearth Smoke.mat");
        course.billboardMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Touge/Billboard Print.mat");
        course.festivalPoster = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Images/Billboard 1.png");
        course.driftQueenPoster = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Images/Billboard 2.png");
        course.worldTourPoster = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Images/Billboard 3.png");
        course.tougeMaples = new[] { "Garden maple", "Maple" }.Select(name =>
            AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Touge/" + name + ".asset")).ToArray();
        course.tougeMapleMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/MainMenu/Sakura Parking Lot.mat");
        course.tougeMapleInk = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/MainMenu/Outlines/Scenery ink.mat");
        course.forestMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Touge/Maple Forest.mat");
    }

    private static void ConfigureVista(AlpineEndlessRoad course, Camera camera)
    {
        if (!course.TryGetComponent<WeatherManager>(out var weather))
            weather = course.gameObject.AddComponent<WeatherManager>();
        weather.drivingCamera = camera;
        weather.rainShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/RainDrops.shader");
        course.gameObject.scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<TrackPauseMenu>()).Single().weather = weather;
        camera.farClipPlane = 6200;
        // Touge's lake uses painted reflections, and mist reads depth only.
        camera.GetUniversalAdditionalCameraData().requiresColorOption = CameraOverrideOption.Off;
        var chase = new SerializedObject(camera.GetComponent<RacingChaseCamera>());
        // Keep the authored Touge camera when rebuilding scenery.
        chase.FindProperty("distance").floatValue = 3.4f;
        chase.FindProperty("height").floatValue = 1.4f;
        chase.FindProperty("lookAhead").floatValue = 1.8f;
        chase.FindProperty("lookHeight").floatValue = .5f;
        chase.FindProperty("baseFieldOfView").floatValue = 60;
        chase.FindProperty("fastFieldOfView").floatValue = 68;
        chase.FindProperty("motionStrength").floatValue = .45f;
        chase.ApplyModifiedPropertiesWithoutUndo();
        var air = course.GetComponent<AlpineAtmosphere>();
        air.hazeDensity = .00014f;
        air.hazeColor = new Color(.57f, .71f, .83f);
        air.hazeHeight = 1100;
        air.maximumDistance = 6200;
        air.mistDensity = .00068f;
        air.mistColor = new Color(.41f, .56f, .67f);
        air.mistBaseHeight = 68;
        air.mistHeight = 78;
        air.mistDistance = 2650;
        air.noiseRepeatDistance = 3100;
        air.patchiness = .91f;
        air.clearDistance = 12;
        air.nearFadeDistance = 56;
        air.lightweightMist = false;
        air.raySteps = 32;
        air.downsample = 3;
        air.sunShadows = true;
        air.protectForegroundEdges = true;
        air.sunScattering = .25f;
        air.valleySunShafts = .37f;
        air.ridgeMist = .78f;
        var sun = course.gameObject.scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Light>(true))
            .First(l => l.type == LightType.Directional);
        sun.enabled = true;
        // The tree atlas is baked in this authored Alpine world-light direction.
        sun.transform.rotation = new Quaternion(.11020905f, .887355f, -.34953842f, .279782f);
        sun.color = new Color32(255, 236, 211, 255);
        sun.intensity = 2.3f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .86f;
        sun.shadowBias = .02f;
        sun.shadowNormalBias = .12f;
        var shadows = sun.GetUniversalAdditionalLightData();
        shadows.usePipelineSettings = false;
        shadows.softShadowQuality = SoftShadowQuality.High;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.66f, .77f, .91f);
        RenderSettings.ambientEquatorColor = new Color(.66f, .64f, .60f);
        RenderSettings.ambientGroundColor = new Color(.54f, .45f, .34f);
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Touge/Pass Sky.mat");

        // Share the menu's colour grade and warm bloom. The afternoon profile
        // explicitly disables depth of field so distant bends stay in focus.
        var grade = course.gameObject.scene.GetRootGameObjects()
            .Select(g => g.GetComponent<Volume>()).Single(v => v && v.isGlobal);
        grade.name = "Touge Afternoon Grade";
        grade.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(
            "Assets/UI/MainMenu/Countryside/Lighting/Blossom Bend Afternoon.asset");
        if (!camera.TryGetComponent<MenuParkingLighting>(out var accents))
            accents = camera.gameObject.AddComponent<MenuParkingLighting>();
        var lighting = new SerializedObject(accents);
        lighting.FindProperty("menuCamera").objectReferenceValue = camera;
        lighting.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Tools/Chasing Horizon/Add Touge Downhill Menu Choice")]
    public static void UpdateMenu()
    {
        const string path = "Assets/Scenes/Main menu.unity";
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(path);
        bool open = scene.IsValid() && scene.isLoaded;
        if (!open) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var menu = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MainMenuController>(true)).Single();
            if (!menu.tougeButton)
            {
                menu.tougeButton = Object.Instantiate(menu.trainingButton, menu.trainingButton.transform.parent);
                menu.tougeButton.name = "Touge Downhill";
                menu.tougeButton.GetComponentInChildren<TMP_Text>(true).text = "TOUGE DOWNHILL";
                menu.tougeButton.onClick = new Button.ButtonClickedEvent();
                UnityEventTools.AddPersistentListener(menu.tougeButton.onClick, menu.PlayTougeDownhill);
            }
            var choices = new[] { menu.alpineButton, menu.tougeButton, menu.trainingButton }
                .Where(b => b).ToArray();
            Vector2 first = ((RectTransform)menu.alpineButton.transform).anchoredPosition;
            for (int i = 0; i < choices.Length; i++)
            {
                var rect = (RectTransform)choices[i].transform;
                rect.anchoredPosition = first + Vector2.down * (96 * i);
                rect.sizeDelta = new Vector2(500, 78);
                choices[i].GetComponentInChildren<TMP_Text>(true).rectTransform.sizeDelta = new Vector2(500, 78);
            }
            var back = (RectTransform)menu.gameModeBack.transform;
            back.anchoredPosition = new Vector2(back.anchoredPosition.x, -703);
            var surround = (RectTransform)menu.gameModePanel.transform.Find("Mode surround");
            surround.sizeDelta = new Vector2(surround.sizeDelta.x, 550);
            var buttons = choices.Concat(new[] { menu.gameModeBack }).ToArray();
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                    selectOnDown = buttons[(i + 1) % buttons.Length] };
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (!open) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
    }
}
