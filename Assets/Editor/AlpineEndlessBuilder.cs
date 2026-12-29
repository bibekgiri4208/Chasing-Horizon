using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class AlpineEndlessBuilder
{
    public const string ScenePath = "Assets/Scenes/Alpine Endless.unity";
    private const string Folder = "Assets/Alpine";

    [MenuItem("Tools/Chasing Horizon/Create Alpine Endless Scene")]
    public static void Build()
    {
        if (File.Exists(ScenePath))
            throw new InvalidOperationException("Alpine scene already exists. Open it and use Rebuild Alpine Preview on the course component.");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Alpine");
        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
        Scene previous = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(previous.path))
            throw new InvalidOperationException("Save the current untitled scene before creating the Alpine scene.");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var sun = new GameObject("Alpine Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(43f, 145f, 0);
            sun.color = new Color(1f, .96f, .86f);
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .82f;
            sun.shadowBias = .045f;
            sun.shadowNormalBias = .18f;
            sun.GetUniversalAdditionalLightData().softShadowQuality = SoftShadowQuality.High;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .75f, .89f);
            RenderSettings.ambientEquatorColor = new Color(.63f, .67f, .65f);
            RenderSettings.ambientGroundColor = new Color(.36f, .39f, .32f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false; // Custom height-integrated atmosphere, not uniform Unity fog.
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .0009f;
            RenderSettings.fogColor = new Color(.79f, .85f, .84f);
            RenderSettings.skybox = Material("Alpine Day Sky", "Chasing Horizon/Alpine Sky");
            RenderSettings.reflectionIntensity = .5f;

            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(RacingChaseCamera))
                .GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 3600f;
            camera.nearClipPlane = .1f;
            camera.fieldOfView = 58f;
            camera.allowHDR = true;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.transform.position = new Vector3(0, 2.8f, 3);
            camera.transform.rotation = Quaternion.Euler(7f, 0, 0);
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.requiresDepthTexture = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.dithering = true;
            ConfigureCamera(camera);

            var selection = new GameObject("Garage Car Selection").AddComponent<TrackCarSelection>();
            string[] names = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline", "Syclone", "Peugeot",
                "Porsche 911", "Dodge Viper" };
            var cars = new GameObject[names.Length];
            for (int i = 0; i < cars.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + names[i] + ".prefab");
                if (!prefab) throw new InvalidOperationException("Missing car prefab " + names[i]);
                cars[i] = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                cars[i].transform.SetPositionAndRotation(new Vector3(0, .4f, 9), Quaternion.identity);
                cars[i].SetActive(i == 0);
            }
            selection.redCoupe = cars[0]; selection.tofu86 = cars[1]; selection.bmwM3 = cars[2];
            selection.roadster = cars[3]; selection.lancerEvo = cars[4]; selection.skyline = cars[5];
            selection.syclone = cars[6]; selection.peugeot = cars[7];
            selection.porsche911 = cars[8]; selection.dodgeViper = cars[9];

            var course = new GameObject("Alpine Endless - Seeded Drift Course").AddComponent<AlpineEndlessRoad>();
            course.surfaceMaterial = Material("Alpine Matte", "Chasing Horizon/Alpine Surface");
            course.asphaltMaterial = Material("Alpine Asphalt", "Chasing Horizon/Alpine Surface");
            course.asphaltMaterial.SetFloat("_Asphalt", 1f);
            EditorUtility.SetDirty(course.asphaltMaterial);
            course.paintMaterial = Material("Alpine Lane Paint", "Chasing Horizon/Alpine Surface");
            course.surfaceMaterial.SetShaderPassEnabled("SRPDefaultUnlit", false);
            course.asphaltMaterial.SetShaderPassEnabled("SRPDefaultUnlit", false);
            course.paintMaterial.SetShaderPassEnabled("SRPDefaultUnlit", false);
            ConfigurePalette(course);
            course.driver = cars[0].GetComponent<ArcadeCarController>();
            course.gameObject.AddComponent<AlpineAtmosphere>();
            course.Rebuild();
            PlaceCars(cars.Select(c => c.GetComponent<ArcadeCarController>()).ToArray(), course.seed, 7f);
            camera.GetComponent<RacingChaseCamera>().SetTarget(course.driver);

            var atmosphere = new GameObject("Alpine Daylight Grade").AddComponent<Volume>();
            atmosphere.isGlobal = true;
            atmosphere.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, Folder + "/Alpine Daylight.asset");
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            var grade = profile.Add<ColorAdjustments>();
            grade.postExposure.Override(.12f);
            grade.contrast.Override(9);
            grade.saturation.Override(3);
            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(.18f);
            bloom.threshold.Override(1.2f);
            bloom.scatter.Override(.55f);
            bloom.highQualityFiltering.Override(true);
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            atmosphere.sharedProfile = profile;
            // Reuse the existing pause flow. No racing HUD or reference UI is added.
            var pause = new GameObject("Pause Session").AddComponent<TrackPauseMenu>();
            var pauseSettings = new SerializedObject(pause);
            pauseSettings.FindProperty("labelFont").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(MenuTypographyAuthoring.FontPath);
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
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
        }
        Debug.Log("Alpine Endless scene created. Existing scenes and menu navigation unchanged.");
    }

    private static void ConfigureCamera(Camera camera)
    {
        var framing = new SerializedObject(camera.GetComponent<RacingChaseCamera>());
        framing.FindProperty("distance").floatValue = 3.6f;
        framing.FindProperty("height").floatValue = 1.1f;
        framing.FindProperty("lookHeight").floatValue = .5f;
        framing.FindProperty("lookAhead").floatValue = 1.8f;
        framing.FindProperty("positionSmoothTime").floatValue = .14f;
        framing.FindProperty("verticalSmoothTime").floatValue = .28f;
        framing.FindProperty("yawSmoothTime").floatValue = .26f;
        framing.FindProperty("lookSmoothTime").floatValue = .12f;
        framing.FindProperty("velocityHeadingInfluence").floatValue = .5f;
        framing.FindProperty("driftHeadingInfluence").floatValue = .88f;
        framing.FindProperty("driftYawSmoothTime").floatValue = .2f;
        framing.FindProperty("driftSmoothTime").floatValue = .24f;
        framing.FindProperty("driftSideOffset").floatValue = .3f;
        framing.FindProperty("driftExtraDistance").floatValue = .2f;
        framing.FindProperty("velocityLookAhead").floatValue = .055f;
        framing.FindProperty("baseFieldOfView").floatValue = 60f;
        framing.FindProperty("fastFieldOfView").floatValue = 68f;
        framing.FindProperty("extraDistanceAtSpeed").floatValue = .35f;
        framing.FindProperty("motionStrength").floatValue = .45f;
        framing.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void PlaceCars(ArcadeCarController[] cars, int seed, float distance)
    {
        var path = new AlpineRoadPath(seed);
        path.AppendCell();
        var sample = path.Samples.First(s => s.distance >= distance);
        foreach (var car in cars)
            car.transform.SetPositionAndRotation(sample.position + Vector3.up * .35f, Quaternion.LookRotation(sample.forward));
    }

    // Explicit authoring command, also used in the isolated test project. Never
    // reauthors the menu, practice track, car prefabs or shared pipeline settings.
    [MenuItem("Tools/Chasing Horizon/Apply Revised Alpine Course Presentation")]
    public static void RefreshPresentation()
    {
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var roots = scene.GetRootGameObjects();
            var course = roots.SelectMany(g => g.GetComponentsInChildren<AlpineEndlessRoad>()).First();
            course.roadHalfWidth = 2.4f;
            course.pinesPerTile = 42;
            course.grassPerTile = 900;
            course.stonesPerTile = 26;
            ConfigurePalette(course);
            course.Rebuild();
            var cars = roots.SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>(true)).ToArray();
            PlaceCars(cars, course.seed, 7f);
            var camera = roots.SelectMany(g => g.GetComponentsInChildren<Camera>()).First();
            ConfigureCamera(camera);
            camera.GetComponent<RacingChaseCamera>().SetTarget(cars.First(c => c.gameObject.activeSelf));
            RenderSettings.sun.intensity = 1.55f;
            RenderSettings.sun.shadowStrength = .82f;
            RenderSettings.sun.shadowBias = .045f;
            RenderSettings.sun.shadowNormalBias = .18f;
            RenderSettings.fog = false;
            RenderSettings.fogDensity = .0009f;
            if (!course.TryGetComponent<AlpineAtmosphere>(out var air)) air = course.gameObject.AddComponent<AlpineAtmosphere>();
            air.hazeDensity = .00042f;
            air.hazeHeight = 1100f;
            air.maximumDistance = 3600f;
            air.mistDensity = .0014f;
            air.mistBaseHeight=32;air.mistHeight=42;air.mistDistance=1000;
            air.clearDistance=28;air.nearFadeDistance=85;
            var profile = roots.SelectMany(g => g.GetComponentsInChildren<Volume>()).First().sharedProfile;
            if (profile.TryGet<ColorAdjustments>(out var grade))
            {
                grade.contrast.Override(9);
                grade.saturation.Override(3);
            }
            EditorUtility.SetDirty(profile);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
        }
    }

    private static void ConfigurePalette(AlpineEndlessRoad course)
    {
        AlpineGroundTextureBaker.Ensure();
        course.meadowMaterial = Surface("Alpine Meadow", 1, 1.45f, .12f);
        course.mountainMaterial = Surface("Alpine Limestone", 2, 1.35f, .08f);
        course.foliageMaterial = Surface("Alpine Pine Toon", 3, .8f, .92f);
        course.forestMaterial = Material("Alpine Forest","Chasing Horizon/Alpine Instanced Forest");
        course.forestMaterial.enableInstancing=true;
        course.inkMaterial = Surface("Alpine Branch Ink", 4, 0, 0);
        course.propMaterial = Surface("Alpine Props Toon", 5, 1, 1);
        course.grassMaterial = Surface("Alpine Grass Blades", 6, 1, .6f);
        course.waterMaterial = Material("Alpine Toon Water", "Chasing Horizon/Alpine Toon Water");
        course.bridgeMaterial = Surface("Alpine Bridge Timber", 7, .35f, 1);
        course.bridgeMaterial.SetFloat("_OutlinePixels", 1.5f);
        course.bridgeMaterial.SetColor("_OutlineColor", Color.black);
        course.bridgeMaterial.SetFloat("_TimberDeck", 1);
        course.poleImpactSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Pole Impact.wav");
        var meadowMap = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineGroundTextureBaker.MeadowPath);
        var dirtMap = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineGroundTextureBaker.DirtPath);
        var asphaltMap = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineGroundTextureBaker.AsphaltPath);
        if (!meadowMap || !dirtMap) throw new InvalidOperationException("Alpine ground albedo assets must import as 2D textures.");
        course.meadowMaterial.SetTexture("_MeadowMap", meadowMap);
        course.meadowMaterial.SetTexture("_DirtMap", dirtMap);
        course.meadowMaterial.SetFloat("_TerrainTextureStrength", 1);
        course.meadowMaterial.SetFloat("_TerrainTiling", .20f);
        EditorUtility.SetDirty(course.meadowMaterial);
        if (course.asphaltMaterial && asphaltMap)
        {
            course.asphaltMaterial.SetTexture("_AsphaltMap",asphaltMap);
            EditorUtility.SetDirty(course.asphaltMaterial);
        }

        Material Surface(string name, float type, float detail, float toon)
        {
            var material = Material(name, "Chasing Horizon/Alpine Surface");
            material.SetFloat("_SurfaceType", type);
            // Only the pine, prop and timber treatments have expanded shells.
            material.SetShaderPassEnabled("SRPDefaultUnlit", type == 3 || type == 5 || type == 7);
            material.SetFloat("_DetailStrength", detail);
            material.SetFloat("_ToonStrength", toon);
            material.SetColor("_ShadowTint", type == 3 ? new Color(.78f, .86f, .86f) : new Color(.78f, .86f, .94f));
            if (type == 3)
            {
                material.SetColor("_FoliageShadow", new Color(.23f, .34f, .25f));
                material.SetColor("_FoliageMid", new Color(.43f, .52f, .29f));
                material.SetColor("_FoliageLight", new Color(.68f, .68f, .33f));
                material.SetColor("_OutlineColor", new Color(.045f, .065f, .045f));
                material.SetFloat("_OutlinePixels", 1.4f);
            }
            if (type == 5)
            {
                material.SetColor("_OutlineColor", new Color(.035f, .045f, .04f));
                material.SetFloat("_OutlinePixels", 1.05f);
            }
            if (type == 6) material.SetFloat("_OutlinePixels", 0);
            EditorUtility.SetDirty(material);
            return material;
        }
    }

    private static Material Material(string name, string shaderName)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        Shader shader = Shader.Find(shaderName);
        if (!shader) throw new InvalidOperationException("Missing shader: " + shaderName);
        material = new Material(shader) { name = name };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    [MenuItem("Tools/Chasing Horizon/Validate Alpine Road Generator")]
    public static void Validate()
    {
        int turns = 0, tested = 0;
        float maxTransfer = 0f;
        for (int seed = 0; seed < 12; seed++)
        {
            var path = new AlpineRoadPath(seed);
            var same = new AlpineRoadPath(seed);
            for (int cell = 0; cell < 4; cell++) { path.AppendCell(); same.AppendCell(); }
            if (path.Samples.Count != same.Samples.Count) throw new Exception("Determinism failure.");
            float transferRun = 0f;
            for (int i = 1; i < path.Samples.Count; i++)
            {
                var a = path.Samples[i - 1]; var b = path.Samples[i];
                if (b.position != same.Samples[i].position) throw new Exception("Seed mismatch.");
                float length = Vector3.Distance(a.position, b.position);
                if (length < .01f || length > 1.85f) throw new Exception("Road sampling gap/duplicate at " + i);
                if (b.distance <= a.distance) throw new Exception("Distance not monotonic.");
                float angle = Vector3.Angle(a.forward, b.forward);
                if (angle > 8f) throw new Exception("Abrupt tangent at seed " + seed + ", sample " + i + ": " + angle +
                    ", position " + b.position + ", bridge " + b.bridge + ", neighbours " +
                    path.Samples[Mathf.Max(0,i-2)].position + "/" + path.Samples[Mathf.Min(path.Samples.Count-1,i+2)].position);
                if (Mathf.Abs(b.position.y - a.position.y) / Mathf.Max(.01f, new Vector2(b.position.x-a.position.x,b.position.z-a.position.z).magnitude) > .24f)
                    throw new Exception("Excessive mountain-road grade at seed " + seed + ", sample " + i +
                        ": " + a.position + " -> " + b.position);
                if (a.bridge && Mathf.Abs(a.crossfall) > .0001f)
                    throw new Exception("A crossing has a twisted deck.");
                float horizontalAngle = Mathf.Abs(Vector3.SignedAngle(
                    new Vector3(a.forward.x,0,a.forward.z),new Vector3(b.forward.x,0,b.forward.z),Vector3.up));
                transferRun = horizontalAngle/length < .20f ? transferRun+length : 0f;
                maxTransfer = Mathf.Max(maxTransfer,transferRun);
                if (Vector3.Dot(b.forward, Vector3.back) > .95f) turns++;
                // Ignore nearby samples along the same strip. All other center
                // lines must leave room for BOTH walls, shoulders and road widths.
                for (int j = i + 32; j < path.Samples.Count; j++)
                {
                    Vector3 d = b.position - path.Samples[j].position;
                    // 5.9-unit road/shoulder envelope, plus separation between
                    // opposing switchback strips; don't demand highway spacing.
                    if (Mathf.Abs(d.z) > 7.5f || Mathf.Abs(d.x) > 7.5f) continue;
                    if (new Vector2(d.x, d.z).magnitude < 7.5f)
                        throw new Exception("Road self-intersection seed " + seed + ", samples " + i + "/" + j);
                }
                tested++;
            }
            Vector3 before = path.Samples[100].position;
            path.Shift(new Vector3(128, 0, 1536));
            if (Vector3.Distance(path.Samples[100].position, before - new Vector3(128, 0, 1536)) > .001f)
                throw new Exception("Origin shift changed geometry.");
            path.TrimBefore(path.Samples[path.Samples.Count / 2].distance);
            path.AppendCell();
            if (path.Samples.Count > 9000) throw new Exception("Path retention exceeded bound.");
        }
        if (turns < 100) throw new Exception("Missing true hairpins.");
        if(maxTransfer>2.7f) throw new Exception("Original low-curvature transfer exceeded: "+maxTransfer+"m.");
        string result = "ORIGINAL ALPINE LAYOUT PASSED: " + tested +
            " samples; full hairpins, grade/tangent continuity, deterministic generation and no intersections. " +
            "Maximum low-curvature steering transfer "+maxTransfer.ToString("F2")+"m; no inserted straight connectors.";
        Debug.Log(result);
        if(Application.isBatchMode) File.WriteAllText("RestoredLayoutResult.txt",result);
    }

    public static void Capture(string output)
    {
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            Camera camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()).First();
            camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
            var course = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AlpineEndlessRoad>()).First();
            // Normal scene opening now streams the preview. Explicit offline
            // captures still need the complete world before the first render.
            course.Rebuild();
            var cars = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>()).ToArray();
            ConfigureCamera(camera);
            string folder = Path.GetDirectoryName(output);
            Directory.CreateDirectory(folder);
            foreach (float distance in new[] { 7f, 39f, 82f })
            {
                PlaceCars(cars, course.seed, distance);
                var pose = cars[0].transform;
                float bottom = cars[0].GetComponentsInChildren<MeshRenderer>().Min(r => r.bounds.min.y);
                // PlaceCars used the actual planned route, including bridge and
                // lake approaches; the old global height approximation can bury it.
                pose.position += Vector3.up * (pose.position.y - .35f + .15f - bottom);
                Physics.SyncTransforms();
                camera.GetComponent<RacingChaseCamera>().SetTarget(cars[0]);
                SaveFrame(camera, distance == 7f ? output : Path.Combine(folder, distance == 39f ? "DriftTransfer.png" : "Hairpin.png"));
            }
            camera.orthographic = true;
            camera.orthographicSize = 140;
            camera.transform.SetPositionAndRotation(new Vector3(24, 420, 120), Quaternion.Euler(90, 0, 0));
            SaveFrame(camera, Path.Combine(folder, "CourseOverhead.png"), 1200, 1200);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
        }
    }

    private static void SaveFrame(Camera camera, string output, int width = 1600, int height = 900)
    {
        try
        {
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = texture;
            // Warm newly imported material variants and render-graph resources;
            // the very first editor render can still contain fallback variants.
            camera.Render();
            camera.Render();
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previousTarget = RenderTexture.active;
            RenderTexture.active = texture;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            RenderTexture.active = previousTarget;
            File.WriteAllBytes(output, image.EncodeToPNG());
            camera.targetTexture = null;
            Object.DestroyImmediate(image); texture.Release(); Object.DestroyImmediate(texture);
        }
        finally
        {
            camera.targetTexture = null;
        }
    }
}

