using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Copy into Assets/Editor in a disposable project; run without -quit.
public static class UnityNewCarsValidation
{
    private const string Running = "NewCarsValidation.Running";
    private static readonly GarageCar[] Types = { GarageCar.Wrangler, GarageCar.Porsche911, GarageCar.DodgeViper };
    private static readonly string[] Names = { "Wrangler", "Porsche 911", "Dodge Viper" };
    private static readonly string[] Models = { "Wrangler", "Porsche_911", "Dodge Viper" };
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };
    private static readonly string[] Bindings = { "frontLeft", "frontRight", "rearLeft", "rearRight" };
    private static readonly List<string> Results = new();
    private static int stage, frames;
    private static Vector3 start;
    private static Keyboard keyboard;
    private static bool accelerating;
    private static float driveStarted;
    private static float readyAt = -1f;
    private static double began;

    public static void Run()
    {
        try
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch project.");
            Mute();
            PlayerSettings.companyName = "Chasing Horizon New Cars Validation";
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CheckPrefabs();
            foreach (var type in Types)
            {
                GarageWheels.Save(type, 0);
                GarageLivery.Save(type, 0);
            }
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void CheckPrefabs()
    {
        var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
        foreach (int index in Enumerable.Range(0, Types.Length))
        {
            string sourcePath = "Assets/3D Models/Cars/" + Names[index] + "/source/" + Models[index] + ".fbx";
            Require(Mathf.Approximately(((ModelImporter)AssetImporter.GetAtPath(sourcePath)).globalScale, .6f),
                Names[index] + " FBX import scale is exactly 0.6");
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath));
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + Names[index] + ".prefab"));
            try
            {
                Require(car.transform.localScale == Vector3.one, "Prefab has no second scale reduction");
                Require(car && car.GetComponent<Rigidbody>() && car.GetComponent<BoxCollider>(), Names[index] + " physics");
                var controller = new SerializedObject(car.GetComponent<ArcadeCarController>());
                Require(controller.FindProperty("carBody").objectReferenceValue == car.transform.Find("Car body"), "Body binding");
                for (int i = 0; i < Wheels.Length; i++)
                {
                    var wheel = car.transform.Find(Wheels[i]);
                    Require(wheel && controller.FindProperty(Bindings[i]).objectReferenceValue == wheel, "Wheel binding");
                    var expected = template.transform.Find(Wheels[i]).GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh);
                    Require(wheel.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh).SequenceEqual(expected), "Shared default wheel meshes");
                }
                var fl = car.transform.Find("FL");
                var fr = car.transform.Find("FR");
                var rl = car.transform.Find("RL");
                Require(fl.localPosition.x < 0 && fr.localPosition.x > 0 &&
                    fl.localPosition.z > rl.localPosition.z, "Correct wheel corners");
                Require(Vector3.Dot(fl.right, Vector3.left) > .999f &&
                    Vector3.Dot(fr.right, Vector3.right) > .999f, "Straight, outward-facing stock wheels");
                if (Types[index] == GarageCar.Wrangler)
                {
                    var spare = car.transform.Find("Car body/Spare wheel");
                    Require(spare && spare.GetComponent<MeshFilter>().sharedMesh ==
                        template.transform.Find("RR").GetComponent<MeshFilter>().sharedMesh, "Default rear-mounted spare");
                }
                var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
                var sourceBody = source.GetComponentsInChildren<MeshFilter>()
                    .Single(f => !f.name.EndsWith("W", StringComparison.Ordinal));
                Bounds importedBounds = sourceBody.GetComponent<MeshRenderer>().bounds;
                Bounds builtBounds = body.GetComponent<MeshRenderer>().bounds;
                Require(Vector3.Distance(importedBounds.size, builtBounds.size) < .001f &&
                    Vector3.Distance(importedBounds.center, builtBounds.center) < .001f,
                    Names[index] + " prefab exactly matches its 0.6-scale FBX, without length normalization");
                for (int i = 0; i < Wheels.Length; i++)
                {
                    var sourceWheel = source.transform.Find(Wheels[i] + "W");
                    sourceWheel.localRotation = Quaternion.Euler(-90, 0, 0);
                    var importedTire = sourceWheel.GetComponent<MeshRenderer>().bounds;
                    var fittedTire = car.transform.Find(Wheels[i]).GetComponent<MeshRenderer>().bounds;
                    Require(Vector3.Distance(importedTire.size, fittedTire.size) < .001f &&
                        Vector3.Distance(importedTire.center, fittedTire.center) < .001f,
                        "Default wheel matches the scaled FBX's wheel envelope");
                }
                Require(body.sharedMesh.subMeshCount == 2 && body.sharedMesh.GetIndexCount(1) > 0, "Separate cabin glass");
                Require(car.GetComponent<CarEngineAudio>() && car.GetComponent<TireSmoke>() &&
                    car.GetComponent<TireSkidMarks>() && car.GetComponent<CarBrakeLights>(), "Driving effects");
                foreach (var renderer in car.GetComponentsInChildren<MeshRenderer>(true))
                    Require(renderer.sharedMaterials.All(m => m && m.shader && m.shader.name != "Hidden/InternalErrorShader"), "Valid materials");
                for (int option = 0; option < GarageWheels.Count; option++)
                    Require(GarageWheels.Apply(car.transform, option), "Custom wheel compatibility " + option);
                GarageWheels.Apply(car.transform, 0);
                for (int option = 0; option < GarageLivery.Count; option++)
                    GarageLivery.Apply(car.transform, Types[index], option);
                GarageLivery.Apply(car.transform, Types[index], 0);
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) Capture(car, Names[index]);
                GarageChoice.Equip(Types[index]);
                Require(GarageChoice.Selected == Types[index], "Selection persistence");
                Results.Add(Names[index] + $": FBX import 0.6, matching prefab length {builtBounds.size.z:F3}, " +
                    "default wheels, all rim designs, paint, effects and saved selection PASS");
            }
            finally { Object.DestroyImmediate(car); Object.DestroyImmediate(source); }
        }
        File.WriteAllLines("NewCarsValidation.result", Results);
    }

    private static void Capture(GameObject car, string name)
    {
        Directory.CreateDirectory("NewCarsCaptures");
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
        foreach (var view in new[] { ("Front", new Vector3(-2.7f, 1.6f, 4)), ("Rear", new Vector3(2.5f, 1.5f, -4)) })
        {
            camera.transform.position = car.transform.position + view.Item2;
            camera.transform.LookAt(car.transform.position + Vector3.up * .5f);
            for (int i = 0; i < 4; i++) camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            image.Apply();
            File.WriteAllBytes("NewCarsCaptures/" + name + "-" + view.Item1 + ".png", image.EncodeToPNG());
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
        }
        camera.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camera.gameObject);
        Object.DestroyImmediate(sun.gameObject);
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        Mute();
        stage = 0;
        frames = 0;
        began = EditorApplication.timeSinceStartup;
        InputSystem.settings = Object.Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.onBeforeUpdate += FeedInput;
        EditorApplication.update += Tick;
    }

    private static void FeedInput()
    {
        Mute();
        if (Application.isPlaying && InputState.currentUpdateType == InputUpdateType.Dynamic)
            InputSystem.QueueStateEvent(keyboard, accelerating ? new KeyboardState(Key.W) : new KeyboardState());
    }

    private static void Mute()
    {
        EditorUtility.audioMasterMute = true;
        AudioListener.pause = true;
        AudioListener.volume = 0f;
    }

    private static void Tick()
    {
        try
        {
            if (!EditorApplication.isPlaying) return;
            Mute();
            if (EditorApplication.timeSinceStartup - began > 240) throw new TimeoutException("New-car play validation timed out.");
            if (++frames < 90) return;
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                Require(menu && menu.wranglerShowcase && menu.porsche911Showcase && menu.dodgeViperShowcase, "Garage previews");
                menu.OpenGarage();
                Require(Mathf.RoundToInt(menu.garageSlider.maxValue) == 10, "Eleven-car garage");
                for (int i = 0; i < Types.Length; i++)
                {
                    menu.garageSlider.value = (int)Types[i];
                    Require(menu.displayCar.name == Names[i] + " - showcase", Names[i] + " garage navigation");
                    Require(!menu.displayCar.GetComponent<ArcadeCarController>() &&
                        !menu.displayCar.GetComponent<Rigidbody>(), "Visual-only showcase");
                }
                Results.Add("Garage: eleven cars, three working previews and navigation PASS");
                LoadDrive(0);
            }
            else
            {
                int run = (stage - 1) / 2;
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid, "Map selection");
                var cars = new[] { grid.wrangler, grid.porsche911, grid.dodgeViper };
                var car = cars[run % 3];
                Require(car && car.activeInHierarchy, "Selected car activates");
                Require(Object.FindObjectsByType<ArcadeCarController>().Length == 1, "Only selected car drives");
                var controller = car.GetComponent<ArcadeCarController>();
                Require(controller.Body && float.IsFinite(car.transform.position.y), "Valid runtime physics");
                if (stage % 2 == 1)
                {
                    var loadingCourse = Object.FindAnyObjectByType<AlpineEndlessRoad>();
                    if (loadingCourse && !loadingCourse.StartupReady) return;
                    if (readyAt < 0f) readyAt = Time.time;
                    if (Time.time - readyAt < 1.5f) return;
                    Require(controller.GroundedFraction >= .75f,
                        $"{Names[run % 3]} / {SceneManager.GetActiveScene().name}: four-wheel road contact " +
                        $"(grounded={controller.GroundedFraction:F2}, position={car.transform.position:F3})");
                    start = car.transform.position;
                    accelerating = true;
                    driveStarted = Time.time;
                    stage++;
                    frames = 0;
                }
                else
                {
                    if (Time.time - driveStarted < 4f) return;
                    accelerating = false;
                    Require(controller.SpeedKmh > 20f, "W input accelerates the car");
                    Require(Vector3.Distance(start, car.transform.position) > 1f, "Car moves on road");
                    Require(Mathf.Abs(car.transform.position.y - start.y) < 3f, "Suspension stays on road");
                    var camera = Camera.main.GetComponent<RacingChaseCamera>();
                    Require(camera && camera.Target == controller, "Chase camera follows selected car");
                    var course = Object.FindAnyObjectByType<AlpineEndlessRoad>();
                    if (course) Require(course.driver == controller, "Alpine streaming follows selected car");
                    Results.Add(Names[run % 3] + " / " + SceneManager.GetActiveScene().name +
                        $": activation, suspension, chase camera and W acceleration PASS ({controller.SpeedKmh:F1} km/h)");
                    if (run == 5) { Finish(true, "All three cars validated on both maps."); return; }
                    LoadDrive(run + 1);
                }
            }
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void LoadDrive(int run)
    {
        GarageChoice.Equip(Types[run % 3]);
        SceneManager.LoadScene(run < 3 ? "Track" : "Alpine Endless");
        stage = run * 2 + 1;
        frames = 0;
        readyAt = -1f;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish(bool pass, string message)
    {
        SessionState.SetBool(Running, false);
        InputSystem.onBeforeUpdate -= FeedInput;
        EditorApplication.update -= Tick;
        Results.Add((pass ? "PASS: " : "FAIL: ") + message);
        File.AppendAllLines("NewCarsValidation.result", Results);
        Debug.Log(Results.Last());
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
