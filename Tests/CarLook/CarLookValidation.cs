// Copy to Assets/Editor in an isolated graphics-enabled Unity project.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class CarLookValidation
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline", "Syclone", "Peugeot" };
    public static void Baseline() => Capture("CarLookBaseline", false);
    public static void Run() => Capture("CarLookUpdated", true);

    private static void Capture(string output, bool validate)
    {
        try
        {
            Require(Application.isBatchMode, "Use an isolated batch editor.");
            Directory.CreateDirectory(output);
            if (validate) BrakeLightPrefabBuilder.RefreshSourceGlow();
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .75f, .89f);
            RenderSettings.ambientEquatorColor = new Color(.63f, .67f, .65f);
            RenderSettings.ambientGroundColor = new Color(.36f, .39f, .32f);
            var sun = new GameObject("Alpine sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.55f;
            sun.color = new Color(1f, .96f, .86f);
            sun.transform.rotation = Quaternion.Euler(43, 145, 0);
            sun.shadows = LightShadows.Soft;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 5;
            var groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            groundMaterial.SetColor("_BaseColor", new Color(.23f, .25f, .27f));
            groundMaterial.SetFloat("_Smoothness", .08f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;
            var volume = new GameObject("Alpine grade").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Alpine/Alpine Daylight.asset");
            var camera = new GameObject("Capture camera").AddComponent<Camera>();
            camera.allowHDR = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.53f, .65f, .75f);
            camera.fieldOfView = 60;
            camera.nearClipPlane = .1f;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.requiresDepthTexture = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            foreach (string name in Cars)
            {
                var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + name + ".prefab"));
                car.name = name;
                var bounds = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.name != "Toon Panel Lines")
                    .Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                car.transform.SetPositionAndRotation(Vector3.up * (.035f - (bounds.min.y - car.transform.position.y)), Quaternion.identity);
                var driver = car.GetComponent<ArcadeCarController>();
                Call(driver, "Awake");
                var brake = car.GetComponent<CarBrakeLights>();
                Call(brake, "Awake");
                Call(brake, "OnEnable");
                if (validate)
                {
                    var lenses = (MeshRenderer)typeof(CarBrakeLights).GetField("lenses", Flags).GetValue(brake);
                    Color idleColor = lenses.sharedMaterial.GetColor("_BaseColor");
                    Require(lenses.sharedMaterial.shader.name == "Chasing Horizon/Toon Brake Lens",
                        name + " idle lens pigment is independent of shadow brightness");
                    Require(idleColor.r >= .65f && idleColor.r > idleColor.g * 10f,
                        name + " idle lenses use bright red pigment, not near-black");
                    var idleProperties = new MaterialPropertyBlock();
                    lenses.GetPropertyBlock(idleProperties);
                    Require(idleProperties.GetVector("_EmissionColor") == new Vector4(0, 0, 0, 1),
                        name + " idle lenses have no brake emission");
                    Require(car.GetComponentsInChildren<Light>(true).All(light => !light.enabled) &&
                        car.GetComponentsInChildren<LensFlareComponentSRP>(true).All(glow => !glow.enabled),
                        name + " brake lighting and halos stay off at idle");
                }
                driver.Body.useGravity = false;
                Vector3 aim = car.transform.position + Vector3.up * .45f;
                foreach (var view in new[] { ("Rear", new Vector3(1.65f, 1.15f, -3.6f)),
                    ("Chase", new Vector3(0, 1.1f, -3.6f)), ("Front", new Vector3(-1.8f, 1.3f, 3.8f)) })
                {
                    camera.transform.position = car.transform.position + view.Item2;
                    camera.transform.LookAt(aim);
                    Frame(camera, output + "/" + name + "-" + view.Item1 + "-Off.png");
                    if (view.Item1 == "Front") continue;
                    typeof(ArcadeCarController).GetProperty("IsBraking").SetValue(driver, true);
                    Call(brake, "UpdateLights", .2f);
                    Require(brake.Brightness > .99f, "Brake activates: " + name);
                    Frame(camera, output + "/" + name + "-" + view.Item1 + "-On.png");
                    typeof(ArcadeCarController).GetProperty("IsBraking").SetValue(driver, false);
                    Call(brake, "UpdateLights", .4f);
                    Require(!brake.IsLit, "Brake releases: " + name);
                }
                if (validate)
                {
                    // Exercise the same silhouette pass in deferred and forward
                    // rendering, including a reduced internal render resolution.
                    camera.transform.position = car.transform.position + new Vector3(0, 1.1f, -3.6f);
                    camera.transform.LookAt(aim);
                    var desktop = (UniversalRenderPipelineAsset)GraphicsSettings.defaultRenderPipeline;
                    var mobile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
                    float desktopScale = desktop.renderScale, mobileScale = mobile.renderScale;
                    try
                    {
                        desktop.renderScale = .65f;
                        Frame(camera, output + "/" + name + "-Chase-Desktop65.png");
                        GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline = mobile;
                        mobile.renderScale = .65f;
                        Frame(camera, output + "/" + name + "-Chase-Mobile65.png");
                    }
                    finally
                    {
                        desktop.renderScale = desktopScale;
                        mobile.renderScale = mobileScale;
                        GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline = desktop;
                    }
                    foreach (int fps in new[] { 30, 60, 144 })
                    {
                        typeof(ArcadeCarController).GetProperty("IsBraking").SetValue(driver, true);
                        Advance(brake, .07f, 1f / fps);
                        Require(Mathf.Abs(brake.Brightness - .5f) < .003f, name + " half-on fade at " + fps + " FPS");
                        Advance(brake, .07f, 1f / fps);
                        Require(brake.Brightness > .99f, name + " full brake at " + fps + " FPS");
                        typeof(ArcadeCarController).GetProperty("IsBraking").SetValue(driver, false);
                        Advance(brake, .14f, 1f / fps);
                        Require(Mathf.Abs(brake.Brightness - .5f) < .003f, name + " half-off fade at " + fps + " FPS");
                        Advance(brake, .14f, 1f / fps);
                        Require(!brake.IsLit, name + " brake fully off at " + fps + " FPS");
                    }
                    typeof(ArcadeCarController).GetField("handbrake", Flags).SetValue(driver, true);
                    Call(brake, "UpdateLights", .2f);
                    Require(brake.IsLit, name + " handbrake lights up rear lamps");
                    typeof(ArcadeCarController).GetField("handbrake", Flags).SetValue(driver, false);
                    Call(brake, "UpdateLights", .4f);
                    var pivot = car.transform.Find("Car body");
                    var body = (pivot.Find("Body") ?? pivot).GetComponent<MeshRenderer>();
                    Require(body.sharedMaterial.GetFloat("_CarToon") > .5f, name + " opts into car-only toon shading");
                    Require(!body.sharedMaterial.HasProperty("_ToonSpecular"), name + " has no clearcoat/specular control");
                    Require(body.sharedMaterial.FindPass("Combined car silhouette") >= 0,
                        name + " participates in the combined exterior mask");
                    foreach (var panel in car.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Toon Panel Lines"))
                        Require(Mathf.Approximately(panel.sharedMaterial.GetFloat("_LineWidth"), 1.4f),
                            name + " interior panel strokes retain their original width");
                    if (name == "Red Coupe" || name == "Tofu86")
                        Require(body.sharedMaterial.GetVector("_GlassAtlasRegion").z > 0,
                            name + " embedded glass has a flat tint");
                    else
                        Require(body.sharedMaterials.Any(material => material.GetFloat("_ToonGlass") > .5f),
                            name + " glass material uses flat tint instead of triangle lighting");
                    Require(car.GetComponentsInChildren<LensFlareComponentSRP>(true).All(g => g.useOcclusion),
                        name + " glow respects occlusion");
                    GarageLivery.Apply(car.transform, (GarageCar)Array.IndexOf(Cars, name), 3);
                    var block = new MaterialPropertyBlock();
                    body.GetPropertyBlock(block, 0);
                    Require(block.GetFloat(GarageLivery.Enabled) == 1, name + " retains saved solid paint");
                }
                Object.DestroyImmediate(car);
            }
            if (validate)
            {
                ground.SetActive(false);
                volume.enabled = false;
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
                ValidateExteriorOnly(camera, output);
            }
            var shader = Shader.Find("Chasing Horizon/Matte Facets Ink");
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity.ToString() == "Error").ToArray();
            Require(shader.isSupported && errors.Length == 0, string.Join("\n", errors.Select(m => m.message)));
            var panelShader = Shader.Find("Chasing Horizon/Car Panel Ink");
            var panelErrors = ShaderUtil.GetShaderMessages(panelShader).Where(m => m.severity.ToString() == "Error").ToArray();
            Require(panelShader.isSupported && panelErrors.Length == 0, string.Join("\n", panelErrors.Select(m => m.message)));
            var outerShader = Shader.Find("Hidden/Chasing Horizon/Car Outer Outline");
            var outerErrors = ShaderUtil.GetShaderMessages(outerShader).Where(m => m.severity.ToString() == "Error").ToArray();
            Require(outerShader.isSupported && outerErrors.Length == 0, string.Join("\n", outerErrors.Select(m => m.message)));
            var lensShader = Shader.Find("Chasing Horizon/Toon Brake Lens");
            var lensErrors = ShaderUtil.GetShaderMessages(lensShader).Where(m => m.severity.ToString() == "Error").ToArray();
            Require(lensShader.isSupported && lensErrors.Length == 0, string.Join("\n", lensErrors.Select(m => m.message)));
            if (validate)
            {
                var scenery = AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/UI/MainMenu/Countryside/Faceted/Tree_01 ink bark.mat");
                if (scenery) Require(scenery.GetFloat("_CarToon") == 0, "Scenery keeps its original matte shading");
            }
            File.WriteAllText(output + "/Result.txt", validate
                ? "PASS: Eight cars captured front/rear/chase plus desktop/mobile at 65% render scale; combined exterior-only ink changes no fill pixels and respects foreground occlusion; original 1.4-pixel panel strokes, flat glass, idle/braking lamps, shader compilation, brake fades and saved garage paint checked."
                : "PASS: Eight-car front/rear/chase baseline captured, with brakes off/on.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(output);
            File.WriteAllText(output + "/Result.txt", "FAIL: " + error);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void ValidateExteriorOnly(Camera camera, string output)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var pigment = new Material(Shader.Find("Chasing Horizon/Matte Facets Ink"));
        pigment.SetFloat("_CarToon", 1);
        pigment.SetFloat("_ToonGlass", 1);
        pigment.SetColor("_BaseColor", new Color(.7f, .35f, .12f));
        cube.GetComponent<Renderer>().sharedMaterial = pigment;
        camera.transform.SetPositionAndRotation(new Vector3(0, 0, -5), Quaternion.identity);
        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        var feature = rendererData.rendererFeatures.OfType<CarOuterOutlineFeature>().Single();
        var settings = new SerializedObject(feature);
        Require(settings.FindProperty("widthPixels").floatValue >= 4, "Heavy exterior-only width is enabled");
        var color = settings.FindProperty("inkColor").colorValue;
        Require(Mathf.Max(color.r, Mathf.Max(color.g, color.b)) <= .01f, "Exterior ink is near-black");
        feature.SetActive(false);
        var baseline = Frame(camera, output + "/Exterior-Baseline.png");
        feature.SetActive(true);
        var outlined = Frame(camera, output + "/Exterior-Only.png");
        Color fill = baseline[360 * 1280 + 640];
        int interior = 0, changedOutside = 0;
        for (int pixel = 0; pixel < baseline.Length; pixel++)
        {
            if (Difference(baseline[pixel], fill) < .00001f)
            {
                interior++;
                Require(Difference(baseline[pixel], outlined[pixel]) < .00001f,
                    "Outer ink must never change an interior fill pixel");
            }
            else if (Difference(baseline[pixel], outlined[pixel]) > .02f) changedOutside++;
        }
        Require(interior > 10000 && changedOutside > 1000, "Visible thick ink exists ONLY outside the silhouette");

        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = new Vector3(-.48f, 0, -1);
        wall.transform.localScale = new Vector3(.35f, 1.7f, .3f);
        var wallMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        wallMaterial.SetColor("_BaseColor", new Color(.1f, .7f, .8f));
        wall.GetComponent<Renderer>().sharedMaterial = wallMaterial;
        feature.SetActive(false);
        baseline = Frame(camera, output + "/Exterior-Occluder-Baseline.png");
        feature.SetActive(true);
        outlined = Frame(camera, output + "/Exterior-Occluder-Outlined.png");
        Vector3 point = camera.WorldToViewportPoint(wall.transform.position);
        Color wallColor = baseline[(int)(point.y * 720) * 1280 + (int)(point.x * 1280)];
        int wallPixels = 0;
        for (int pixel = 0; pixel < baseline.Length; pixel++)
            if (Difference(baseline[pixel], wallColor) < .00001f)
            {
                wallPixels++;
                Require(Difference(baseline[pixel], outlined[pixel]) < .00001f,
                    "A foreground wall must occlude exterior ink");
            }
        Require(wallPixels > 1000, "Foreground occlusion was actually tested");
        Object.DestroyImmediate(wall);
        Object.DestroyImmediate(cube);
        Object.DestroyImmediate(wallMaterial);
        Object.DestroyImmediate(pigment);
    }

    private static float Difference(Color a, Color b) =>
        Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));

    private static void Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Flags).Invoke(target, args);
    private static void Advance(CarBrakeLights lights, float duration, float dt)
    {
        while (duration > .00001f)
        {
            float step = Mathf.Min(duration, dt);
            Call(lights, "UpdateLights", step);
            duration -= step;
        }
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static Color[] Frame(Camera camera, string path)
    {
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        var image = new Texture2D(1280, 720, TextureFormat.RGBAHalf, false, true);
        var png = new Texture2D(1280, 720, TextureFormat.RGB24, false, true);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            for (int i = 0; i < 4; i++) camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            // Preserve HDR through bloom/tonemapping, then encode display-sRGB.
            // Reading an HDR target straight into an 8-bit PNG hides the glow.
            var pixels = image.GetPixels();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = pixels[i].gamma;
            png.SetPixels(pixels);
            png.Apply();
            File.WriteAllBytes(path, png.EncodeToPNG());
            return pixels;
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(png);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}
