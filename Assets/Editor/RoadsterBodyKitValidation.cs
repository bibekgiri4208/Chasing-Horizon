using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Uses a separate batch-mode project and preference namespace, never the user's saves.
public static class RoadsterBodyKitValidation
{
    private const string Key = "ChasingHorizon.RoadsterBodyKitValidation";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Roadster Kit Validation";
        RoadsterWidebodyAuthoring.ValidateSurfaceRepairs();
        ValidateRoundTrip();
        GarageChoice.Equip(GarageCar.Roadster);
        GarageBodyKit.Save(GarageCar.Roadster, 0);
        GarageLivery.Save(GarageCar.Roadster, 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Key, false)) return;
        stage = frames = 0;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void ValidateRoundTrip()
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RoadsterWidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var lamps = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var stockBody = body.sharedMesh; var stockInk = ink.sharedMesh; var stockLamps = lamps.sharedMesh;
            var scale = body.transform.localScale;
            var wheels = new[] { "FL", "FR", "RL", "RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray();
            var outlets = car.GetComponent<ExhaustAfterfire>().GetOutletPositions();
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Roadster, 0) &&
                !car.GetComponent<RoadsterBodyKitVisual>(), "Factory allocates no kit.");
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Roadster, 1), "Roadster kit fits.");
            var visual = car.GetComponent<RoadsterBodyKitVisual>();
            Require(visual.IsWidebody && visual.KitRoot.childCount == 15, "Fifteen persistent parts fitted.");
            Require(body.sharedMesh != stockBody && ink.sharedMesh != stockInk &&
                lamps.sharedMesh == stockLamps && body.transform.localScale == scale,
                "Derived shell/ink, original lamps and imported transform retained.");
            Require(car.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 4, "Quad afterfire.");
            var exhaust = visual.KitRoot.Find("Roadster Quad Hollow Exhaust").GetComponent<MeshFilter>().sharedMesh;
            foreach (var outlet in car.GetComponent<ExhaustAfterfire>().GetOutletPositions())
                Require(Mathf.Abs(outlet.z - exhaust.bounds.min.z) < .0001f &&
                    Mathf.Abs(outlet.y - exhaust.bounds.center.y) < .0001f, "Afterfire exits at the modeled exhaust mouths.");
            foreach (var filter in visual.KitRoot.GetComponentsInChildren<MeshFilter>(true))
                Require(!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(filter.sharedMesh)) &&
                    filter.GetComponent<Renderer>().sharedMaterials.All(m => m && m.shader && !m.shader.name.Contains("Error")),
                    "Every kit mesh and material is a valid persistent asset.");
            var fitted = AssetDatabase.LoadAssetAtPath<GameObject>(
                RoadsterWidebodyAuthoring.KitFolder + "/Roadster Widebody - Inspection.prefab");
            var expected = fitted.transform.Find("Car body/Body").GetComponent<Renderer>().bounds;
            var actual = body.GetComponent<Renderer>().bounds;
            Require(Vector3.Distance(expected.min, actual.min) < .0001f &&
                Vector3.Distance(expected.max, actual.max) < .0001f, "Runtime shell matches inspection art.");
            for (int i = 0; i < GarageLivery.Count; i++)
            {
                GarageLivery.Apply(car.transform, GarageCar.Roadster, i);
                ValidatePaint(visual, i);
            }
            var root = visual.KitRoot;
            GarageBodyKit.Apply(car.transform, GarageCar.Roadster, 1);
            Require(visual.KitRoot == root, "Repeated fitting reuses the assembly.");
            GarageBodyKit.Apply(car.transform, GarageCar.Roadster, 0);
            Require(!root.gameObject.activeSelf && body.sharedMesh == stockBody && ink.sharedMesh == stockInk &&
                lamps.sharedMesh == stockLamps, "Factory restores original meshes exactly.");
            for (int i = 0; i < wheels.Length; i++)
                Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i],
                    "Factory restores original stance.");
            Require(car.GetComponent<ExhaustAfterfire>().GetOutletPositions().SequenceEqual(outlets),
                "Factory restores staggered original exhaust.");
            GarageBodyKit.Save(GarageCar.Roadster, 1);
            GarageBodyKit.Save(GarageCar.Skyline, 0);
            GarageBodyKit.Save(GarageCar.RedCoupe, 0);
            Require(GarageBodyKit.Get(GarageCar.Roadster) == 1 &&
                GarageBodyKit.Get(GarageCar.Skyline) == 0 && GarageBodyKit.Get(GarageCar.RedCoupe) == 0,
                "Body kit saves are independent.");
        }
        finally { Object.DestroyImmediate(car); }
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > 180) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 25) return;
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                menu.OpenGarage();
                menu.PreviewGarageIndex(3);
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizeHeading.text == "BODY KIT" && menu.customizeApply.interactable,
                    "Roadster Body Kit menu is available.");
                menu.PreviewBodyKit(1);
                Require(GarageBodyKit.Get(GarageCar.Roadster) == 0 &&
                    menu.displayCar.GetComponent<RoadsterBodyKitVisual>().IsWidebody, "Preview does not save.");
                menu.CloseCustomize();
                Require(!menu.displayCar.GetComponent<RoadsterBodyKitVisual>().IsWidebody, "Cancel restores Factory.");
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1);
                menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Roadster) == 1, "Apply saves widebody.");
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                cards[0].onClick.Invoke();
                Require(!menu.displayCar.GetComponent<RoadsterBodyKitVisual>().IsWidebody &&
                    GarageBodyKit.Get(GarageCar.Roadster) == 0, "Factory card equips.");
                cards[1].onClick.Invoke();
                Require(menu.displayCar.GetComponent<RoadsterBodyKitVisual>().IsWidebody &&
                    GarageBodyKit.Get(GarageCar.Roadster) == 1, "Widebody card equips.");
                menu.NavigateHorizontal(true);
                Require(!menu.displayCar.GetComponent<RoadsterBodyKitVisual>().IsWidebody, "Keyboard previews Factory.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<RoadsterBodyKitVisual>().IsWidebody, "Cancel restores saved kit.");
                menu.OpenCustomize();
                menu.customizeCategories[0].onClick.Invoke();
                menu.ChooseLivery(3);
                ValidatePaint(menu.displayCar.GetComponent<RoadsterBodyKitVisual>(), 3);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                stage = 1; frames = 0;
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(), "opencode", "roadster-body-kit-menu.png"), true);
                GarageChoice.Equip(GarageCar.Roadster);
                SceneManager.LoadScene("Track");
                stage = 2; frames = 0;
            }
            else if (stage == 2)
            {
                ValidateTrack();
                GarageBodyKit.Save(GarageCar.Roadster, 0);
                SceneManager.LoadScene("Track");
                stage = 3; frames = 0;
            }
            else if (stage == 3)
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.roadster.activeInHierarchy && !grid.roadster.GetComponent<RoadsterBodyKitVisual>(),
                    "Factory track spawn has no kit.");
                GarageBodyKit.Save(GarageCar.Roadster, 1);
                SceneManager.LoadScene("Alpine Endless");
                stage = 4; frames = 0;
            }
            else
            {
                ValidateTrack();
                Finish(true, "PASS: Roadster mesh/ink/stance/exhaust round trip; original brake lamps; " +
                    "eight paints with fixed yellow accents; independent saves; garage preview/apply/cancel/cards/keyboard; " +
                    "Factory and Widebody on Track; saved Widebody on Alpine Endless.");
            }
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void ValidateTrack()
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.roadster.activeInHierarchy, "Roadster selected.");
        var visual = grid.roadster.GetComponent<RoadsterBodyKitVisual>();
        Require(visual && visual.IsWidebody && visual.KitRoot.childCount == 15, "Saved kit fitted on course.");
        Require(grid.roadster.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.roadster.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.roadster.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 4,
            "Driving, brake lamps and afterfire remain connected.");
        ValidatePaint(visual, 3);
    }

    private static void ValidatePaint(RoadsterBodyKitVisual visual, int option)
    {
        var properties = new MaterialPropertyBlock();
        foreach (var renderer in visual.PaintRenderers)
        {
            renderer.GetPropertyBlock(properties, 0);
            Require(properties.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.Roadster, option),
                "Kit paint follows body paint.");
            for (int i = 1; i < renderer.sharedMaterials.Length; i++)
            {
                renderer.GetPropertyBlock(properties, i);
                Require(properties.GetFloat(GarageLivery.Enabled) == 0, "Trim, lenses, metal and yellow accents stay fixed.");
            }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void OnLog(string message, string trace, LogType type)
    {
        if (message.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) && trace.Contains("UnityEditor.Search")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Finish(false, message + "\n" + trace);
    }

    private static void Finish(bool pass, string message)
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        File.WriteAllText("Library/RoadsterBodyKitValidation.result", message);
        if (pass) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
