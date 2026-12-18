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

public static class DesertDuneBuilder
{
    public const string ScenePath = "Assets/Scenes/Desert Dune.unity";
    public const string Folder = "Assets/Desert Dune";

    [MenuItem("Tools/Chasing Horizon/Create Desert Dune")]
    public static void Build()
    {
        if (File.Exists(ScenePath)) throw new InvalidOperationException("Desert Dune already exists; use its Rebuild Preview command.");
        Scene previous = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(previous.path))
            throw new InvalidOperationException("Save the current untitled scene before creating Desert Dune.");
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        BakeTextures();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var sun = new GameObject("Desert afternoon sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(36, 128, 0);
            sun.color = new Color(1, .94f, .80f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .85f;
            sun.shadowBias = .035f;
            sun.shadowNormalBias = .12f;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.58f, .72f, .86f);
            RenderSettings.ambientEquatorColor = new Color(.72f, .66f, .51f);
            RenderSettings.ambientGroundColor = new Color(.39f, .30f, .20f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.78f, .77f, .68f);
            RenderSettings.fogDensity = .00115f;
            var sky = Material("Desert blue sky", "Chasing Horizon/Alpine Sky");
            sky.SetColor("_Zenith", new Color(.18f, .49f, .81f));
            sky.SetColor("_Horizon", new Color(.81f, .83f, .78f));
            sky.SetColor("_Cloud", new Color(.97f, .94f, .85f));
            RenderSettings.skybox = sky;
            RenderSettings.reflectionIntensity = .45f;
            EditorUtility.SetDirty(sky);

            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(RacingChaseCamera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 2100;
            camera.nearClipPlane = .1f;
            camera.fieldOfView = 60;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.requiresDepthTexture = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.dithering = true;
            var framing = new SerializedObject(camera.GetComponent<RacingChaseCamera>());
            framing.FindProperty("motionStrength").floatValue = .45f;
            framing.ApplyModifiedPropertiesWithoutUndo();
            var selection = new GameObject("Garage Car Selection").AddComponent<TrackCarSelection>();
            string[] names = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline", "Syclone",
                "Peugeot", "Wrangler", "Porsche 911", "Dodge Viper" };
            string[] fields = { "redCoupe", "tofu86", "bmwM3", "roadster", "lancerEvo", "skyline", "syclone",
                "peugeot", "wrangler", "porsche911", "dodgeViper" };
            var settings = new SerializedObject(selection);
            ArcadeCarController first = null;
            const double spawnZ = 9;
            var spawnPath = new AlpineRoadPath(73419, true);
            spawnPath.AppendCell();
            var spawnSample = spawnPath.Samples.First(s => s.distance >= spawnZ);
            Vector3 spawn = spawnSample.position + Vector3.up * .35f;
            for (int i = 0; i < names.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + names[i] + ".prefab");
                if (!prefab) throw new InvalidOperationException("Missing garage car " + names[i]);
                var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                car.transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(spawnSample.forward));
                car.SetActive(i == 0);
                settings.FindProperty(fields[i]).objectReferenceValue = car;
                if (i == 0) first = car.GetComponent<ArcadeCarController>();
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            camera.GetComponent<RacingChaseCamera>().SetTarget(first);
            var course = new GameObject("Desert Dune - Endless Drift Course").AddComponent<AlpineEndlessRoad>();
            course.gameObject.AddComponent<DesertDuneEndless>();
            course.driver = first;
            ConfigureCourse(course);
            var volume = new GameObject("Desert sunwashed grade").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, Folder + "/Desert daylight.asset");
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var grade = profile.Add<ColorAdjustments>();
            grade.contrast.Override(7);
            grade.saturation.Override(4);
            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(.10f);
            bloom.threshold.Override(1.3f);
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            volume.sharedProfile = profile;
            var pause = new GameObject("Pause Session").AddComponent<TrackPauseMenu>();
            var pauseSettings = new SerializedObject(pause);
            pauseSettings.FindProperty("labelFont").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/MainMenu/Fonts/BarlowCondensed-BoldItalic SDF.asset");
            pauseSettings.FindProperty("loadingArtwork").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Images/Chasing Horizon Thumbnail.png");
            pauseSettings.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
            var builds = EditorBuildSettings.scenes.ToList();
            if (!builds.Any(s => s.path == ScenePath)) builds.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = builds.ToArray();
            AssetDatabase.SaveAssets();
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
        Revise();
    }

    [MenuItem("Tools/Chasing Horizon/Revise Desert Drift Course and Lighting")]
    public static void Revise()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool alreadyOpen = scene.IsValid() && scene.isLoaded;
        if (!alreadyOpen) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var roots = scene.GetRootGameObjects();
            var facade = roots.SelectMany(g => g.GetComponentsInChildren<DesertDuneEndless>()).First();
            var course = facade.GetComponent<AlpineEndlessRoad>();
            if (!course) course = facade.gameObject.AddComponent<AlpineEndlessRoad>();
            ConfigureCourse(course);
            RenderSettings.fog = false;
            RenderSettings.sun.transform.rotation = Quaternion.Euler(32, 138, 0);
            RenderSettings.sun.color = new Color(1, .94f, .83f);
            RenderSettings.sun.intensity = 1.65f;
            RenderSettings.sun.shadowStrength = .88f;
            RenderSettings.sun.shadowNormalBias = .16f;
            RenderSettings.sun.GetUniversalAdditionalLightData().softShadowQuality = SoftShadowQuality.High;
            RenderSettings.ambientSkyColor = new Color(.58f, .71f, .85f);
            RenderSettings.ambientEquatorColor = new Color(.59f, .59f, .54f);
            RenderSettings.ambientGroundColor = new Color(.31f, .29f, .24f);
            var air = course.GetComponent<AlpineAtmosphere>();
            if (!air) air = course.gameObject.AddComponent<AlpineAtmosphere>();
            air.hazeColor = new Color(.75f, .79f, .81f);
            air.hazeDensity = .00045f;
            air.mistColor = new Color(.92f, .84f, .69f);
            air.mistDensity = .0013f;
            air.mistBaseHeight = 23;
            air.mistHeight = 28;
            air.mistDistance = 1200;
            air.patchiness = .83f;
            air.noiseRepeatDistance = 1100;
            air.clearDistance = 30;
            air.nearFadeDistance = 105;
            air.sunScattering = .58f;
            air.lightweightMist = false;
            air.raySteps = 24;
            air.downsample = 2;
            air.sunShadows = true;
            var path = new AlpineRoadPath(course.seed, true);
            path.AppendCell();
            var sample = path.Samples.First(s => s.distance >= 7);
            var cars = roots.SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>(true)).ToArray();
            foreach (var car in cars)
                car.transform.SetPositionAndRotation(sample.position + Vector3.up * .35f, Quaternion.LookRotation(sample.forward));
            course.driver = cars.First(c => c.gameObject.activeSelf);
            var camera = roots.SelectMany(g => g.GetComponentsInChildren<Camera>()).First();
            camera.farClipPlane = 3600;
            camera.GetComponent<RacingChaseCamera>().SetTarget(course.driver);
            var profile = roots.SelectMany(g => g.GetComponentsInChildren<Volume>()).First().sharedProfile;
            if (profile.TryGet<ColorAdjustments>(out var grade)) { grade.contrast.Override(9); grade.saturation.Override(3); }
            if (profile.TryGet<Bloom>(out var bloom)) bloom.intensity.Override(.16f);
            EditorUtility.SetDirty(profile);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
    }

    private static void ConfigureCourse(AlpineEndlessRoad course)
    {
        course.desertBiome = true;
        course.seed = 73419;
        course.roadHalfWidth = 2.65f;
        course.sceneryRadius = 3;
        course.pinesPerTile = 64;
        course.stonesPerTile = 24;
        course.grassPerTile = 120;
        course.hillForestDensity = 0;
        course.forestMaterial = null;
        course.waterMaterial = null;
        course.surfaceMaterial = course.propMaterial = Material("Desert props toon", "Chasing Horizon/Desert Illustrated Props");
        course.propMaterial.shader = Shader.Find("Chasing Horizon/Desert Illustrated Props");
        course.foliageMaterial = course.inkMaterial = course.grassMaterial = course.propMaterial;
        course.paintMaterial = course.propMaterial;
        course.meadowMaterial = Material("Wind-rippled dune sand", "Chasing Horizon/Desert Sand");
        course.mountainMaterial = Material("Layered desert sandstone", "Chasing Horizon/Desert Sand");
        course.asphaltMaterial = Material("Cracked ochre drift road", "Chasing Horizon/Desert Sand");
        foreach (var material in new[] { course.meadowMaterial, course.mountainMaterial, course.asphaltMaterial })
        {
            material.SetTexture("_SandMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Wind Sand.png"));
            material.SetTexture("_ClayMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Packed Clay.png"));
            material.SetFloat("_Packed", material == course.asphaltMaterial ? 1 : 0);
            material.SetFloat("_Rock", material == course.mountainMaterial ? 1 : 0);
            material.SetFloat("_ToonStrength", 1);
            EditorUtility.SetDirty(material);
        }
        course.propMaterial.SetFloat("_OutlinePixels", 1.5f);
        course.propMaterial.SetColor("_OutlineColor", new Color(.07f,.105f,.085f).linear);
        course.propMaterial.SetColor("_ShadowTint", new Color(.72f,.83f,.78f));
        EditorUtility.SetDirty(course.propMaterial);
    }

    // Targeted migration: clone only the existing training choice and reconnect
    // navigation. Never rebuild the user's menu scenery or garage customization.
    [MenuItem("Tools/Chasing Horizon/Add Desert Dune Menu Choice")]
    public static void UpdateMenu()
    {
        const string path = "Assets/Scenes/Main menu.unity";
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(path);
        bool alreadyOpen = scene.IsValid() && scene.isLoaded;
        if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var menu = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MainMenuController>(true)).First();
            if (!menu.desertButton)
            {
                menu.desertButton = Object.Instantiate(menu.trainingButton, menu.trainingButton.transform.parent);
                menu.desertButton.name = "Desert Dune";
                menu.desertButton.GetComponentInChildren<TMP_Text>(true).text = "DESERT DUNE";
                menu.desertButton.onClick = new Button.ButtonClickedEvent();
                UnityEventTools.AddPersistentListener(menu.desertButton.onClick, menu.PlayDesertDune);
            }
            var alpine = (RectTransform)menu.alpineButton.transform;
            var desert = (RectTransform)menu.desertButton.transform;
            var training = (RectTransform)menu.trainingButton.transform;
            desert.anchoredPosition = alpine.anchoredPosition + Vector2.down * 112;
            training.anchoredPosition = alpine.anchoredPosition + Vector2.down * 224;
            var back = (RectTransform)menu.gameModeBack.transform;
            back.anchoredPosition = new Vector2(back.anchoredPosition.x, -737);
            var surround = (RectTransform)menu.gameModePanel.transform.Find("Mode surround");
            surround.sizeDelta = new Vector2(surround.sizeDelta.x, 584);
            foreach (var button in new[] { menu.alpineButton, menu.desertButton, menu.trainingButton })
            {
                ((RectTransform)button.transform).sizeDelta = new Vector2(500, 88);
                button.GetComponentInChildren<TMP_Text>(true).rectTransform.sizeDelta = new Vector2(500, 88);
            }
            var buttons = new[] { menu.alpineButton, menu.desertButton, menu.trainingButton, menu.gameModeBack };
            for (int i = 0; i < buttons.Length; i++)
            {
                var nav = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                    selectOnDown = buttons[(i + 1) % buttons.Length] };
                buttons[i].navigation = nav;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
    }

    private static Material Material(string name, string shaderName)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        var shader = Shader.Find(shaderName);
        if (!shader) throw new InvalidOperationException("Missing shader " + shaderName);
        material = new Material(shader) { name = name };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    [MenuItem("Tools/Chasing Horizon/Rebake Desert Ground Textures")]
    public static void RefreshTextures() => BakeTextures(true);

    private static void BakeTextures(bool overwrite = false)
    {
        foreach (bool packed in new[] { false, true })
        {
            string path = Folder + (packed ? "/Packed Clay.png" : "/Wind Sand.png");
            if (File.Exists(path) && !overwrite) continue;
            string source = "ArtSource/Desert Dune/" + (packed ? "Painted Track.png" : "Painted Sand.png");
            if (!File.Exists(source))
                throw new FileNotFoundException("Run Tools/DesertArt/Build-PaintedSurfaces.ps1 before importing painted surfaces.", source);
            File.Copy(source, path, true);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 16;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }

}
