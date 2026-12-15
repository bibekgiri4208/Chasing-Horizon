// Copy to Assets/Editor in an isolated Unity project. Never author/test against the open project.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class SyclonePeugeotValidation
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly StringBuilder Report = new();
    private static readonly GarageCar[] Cars = { GarageCar.Syclone, GarageCar.Peugeot };
    private static void Require(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
        Report.AppendLine("PASS: " + message);
    }
    private static object Call(object owner, string name, params object[] args) =>
        owner.GetType().GetMethod(name, Private).Invoke(owner, args);
    private static void Set(object owner, string name, object value) =>
        owner.GetType().GetField(name, Private).SetValue(owner, value);

    public static void AuthorAndRun()
    {
        SyclonePeugeotAuthoring.Build();
        Run();
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch editor.");
        PlayerSettings.companyName = "Chasing Horizon New Car Validation";
        Directory.CreateDirectory("NewCarValidation");
        var simulation = Physics.simulationMode;
        int exit = 0;
        try
        {
            foreach (GarageCar type in Cars)
            {
                GarageChoice.Equip(type);
                Require(GarageChoice.Selected == type, type + " selection persists with a stable ID");
            }
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            Require(menu.garageSlider.maxValue == 7, "Garage has eight selection stops");
            foreach (var display in new[] { menu.sycloneShowcase, menu.peugeotShowcase })
            {
                Require(display && display.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                    display.GetComponentsInChildren<Rigidbody>(true).Length == 0 &&
                    display.GetComponentsInChildren<Collider>(true).Length == 0, display.name + " is visual-only");
            }
            foreach (string path in new[] { "Assets/Scenes/Track.unity", "Assets/Scenes/Alpine Endless.unity" })
            {
                scene = EditorSceneManager.OpenScene(path);
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                foreach (GarageCar type in Cars)
                {
                    GarageChoice.Equip(type);
                    Call(grid, "Awake");
                    var chosen = type == GarageCar.Syclone ? grid.syclone : grid.peugeot;
                    var all = new[] { grid.redCoupe, grid.tofu86, grid.bmwM3, grid.roadster, grid.lancerEvo,
                        grid.skyline, grid.syclone, grid.peugeot };
                    Require(all.All(c => c && c.activeSelf == (c == chosen)), type + " is the only playable selection in " + scene.name);
                }
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Physics.simulationMode = SimulationMode.Script;
            var floor = new GameObject("Test road", typeof(BoxCollider));
            floor.GetComponent<BoxCollider>().size = new Vector3(500, 1, 500);
            floor.transform.position = Vector3.down * .5f;
            foreach (GarageCar type in Cars) CheckCar(type);
            foreach (string path in new[] { "Assets/Shaders/CarInk.shader", "Assets/Shaders/CarPanelInk.shader",
                "Assets/Shaders/CarOuterOutline.shader" })
                Require(!ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>(path)), path + " has no shader errors");
            Report.AppendLine("PASS: both cars drive, steer, brake and reset; toon/paint/glass/ink/lamps validated.");
        }
        catch (Exception e) { exit = 1; Report.AppendLine("FAIL: " + e); Debug.LogException(e); }
        finally
        {
            Physics.simulationMode = simulation;
            File.WriteAllText("NewCarValidation/Result.txt", Report.ToString());
        }
        EditorApplication.Exit(exit);
    }

    private static void CheckCar(GarageCar type)
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + type + ".prefab"));
        car.transform.SetPositionAndRotation(Vector3.up * .3f, Quaternion.identity);
        var driver = car.GetComponent<ArcadeCarController>();
        Call(driver, "Awake");
        Require(driver.Body && driver.Body.mass > 0 && !driver.Body.isKinematic, type + " has driving physics");
        var config = new SerializedObject(driver);
        foreach (string binding in new[] { "carBody", "frontLeft", "frontRight", "rearLeft", "rearRight" })
            Require(config.FindProperty(binding).objectReferenceValue, type + " binds " + binding);
        Require(car.GetComponent<CarEngineAudio>() && car.GetComponent<TireSmoke>() && car.GetComponent<TireSkidMarks>() &&
            car.GetComponent<FrontTireSparks>() && car.GetComponent<ExhaustAfterfire>(), type + " has the shared sound and driving effects");
        var body = car.transform.Find("Car body/Body").GetComponent<MeshRenderer>();
        Require(body.sharedMaterials.All(m => m.shader.name == "Chasing Horizon/Matte Facets Ink") &&
            body.sharedMaterial.GetFloat("_CarToon") > .5f, type + " uses the existing car toon shader");
        Require(body.sharedMaterials.Length == 2 && body.sharedMaterials[1].GetFloat("_ToonGlass") == 1,
            type + " has separate flat toon cabin glass");
        var mesh = body.GetComponent<MeshFilter>().sharedMesh;
        var vertices = mesh.vertices;
        Require(mesh.GetTriangles(1).All(i =>
            car.transform.InverseTransformPoint(body.transform.TransformPoint(vertices[i])).z < .9f),
            type + " headlamp faces are not cabin glass");
        Require(car.GetComponentsInChildren<MeshRenderer>().Any(r => r.name == "Toon Panel Lines"),
            type + " has baked panel ink");
        GarageLivery.Apply(car.transform, type, 5);
        var block = new MaterialPropertyBlock();
        body.GetPropertyBlock(block, 0);
        Require(block.GetFloat(GarageLivery.Enabled) == 1 &&
            block.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(type, 5), type + " supports Garage paint");
        GarageLivery.Apply(car.transform, type, 0);
        var brake = car.GetComponent<CarBrakeLights>();
        var lenses = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>().sharedMesh;
        Require(lenses.vertices.All(p => p.y > .3f), type + " brake emission excludes the tow loop and lower trim");
        var outlets = car.GetComponent<ExhaustAfterfire>().GetOutletPositions();
        Require(outlets.Length == 2 && outlets.All(p => type == GarageCar.Syclone ? p.x > .15f : p.x < -.25f),
            type + " exhaust aligns with its modeled twin tips");
        Call(brake, "Awake");
        Call(brake, "OnEnable");
        Require(!brake.IsLit, type + " brake lights start off");
        typeof(ArcadeCarController).GetProperty("IsBraking").SetValue(driver, true);
        Call(brake, "UpdateLights", .2f);
        Require(brake.IsLit, type + " brake lamps activate");
        typeof(ArcadeCarController).GetProperty("IsBraking").SetValue(driver, false);
        Call(brake, "UpdateLights", .4f);
        for (int frame = 0; frame < 150; frame++) Step(driver);
        Require(driver.GroundedFraction == 1 && Mathf.Abs(driver.Body.linearVelocity.y) < .1f, type + " rests on all four tires");
        Capture(car, type);
        Vector3 start = driver.Body.position;
        Set(driver, "throttle", 1f);
        Set(driver, "accelerator", 1f);
        Set(driver, "smoothThrottle", 1f);
        for (int frame = 0; frame < 250; frame++) Step(driver);
        Require(driver.SpeedKmh > 25 && driver.Body.position.z > start.z + 10, type + " accelerates forward");
        Set(driver, "steering", .6f);
        for (int frame = 0; frame < 40; frame++) Step(driver);
        Require(Quaternion.Angle(Quaternion.identity, driver.Body.rotation) > 5, type + " responds to steering");
        float speed = driver.SpeedKmh;
        Set(driver, "throttle", -1f);
        Set(driver, "accelerator", 0f);
        Set(driver, "serviceBrake", 1f);
        Set(driver, "smoothThrottle", -1f);
        Set(driver, "steering", 0f);
        for (int frame = 0; frame < 40; frame++) Step(driver);
        Require(driver.SpeedKmh < speed * .7f, type + " service brake reduces speed");
        driver.ResetCar();
        Require(driver.Body.linearVelocity.sqrMagnitude < .001f, type + " reset clears velocity");
        Object.DestroyImmediate(car);
    }

    private static void Step(ArcadeCarController driver)
    {
        Physics.SyncTransforms();
        Call(driver, "FixedUpdate");
        Physics.Simulate(Time.fixedDeltaTime);
    }

    private static void Capture(GameObject car, GarageCar type)
    {
        ShaderUtil.allowAsyncCompilation = false;
        GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline =
            AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        var sun = new GameObject("Preview sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.55f;
        sun.transform.rotation = Quaternion.Euler(43, -35, 0);
        RenderSettings.ambientLight = new Color(.6f, .65f, .7f);
        var camera = new GameObject("Preview camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.5f, .62f, .7f);
        camera.fieldOfView = 45;
        camera.nearClipPlane = .05f;
        camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var rt = new RenderTexture(1100, 750, 24);
        camera.targetTexture = rt;
        foreach (var view in new[] { ("Front", new Vector3(-2.7f, 1.45f, 4)),
            ("Rear", new Vector3(2.5f, 1.3f, -4)) })
        {
            camera.transform.position = car.transform.position + view.Item2;
            camera.transform.LookAt(car.transform.position + Vector3.up * .4f);
            for (int i = 0; i < 4; i++) camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            image.Apply();
            File.WriteAllBytes("NewCarValidation/" + type + "-" + view.Item1 + ".png", image.EncodeToPNG());
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
        }
        camera.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camera.gameObject);
        Object.DestroyImmediate(sun.gameObject);
    }
}
