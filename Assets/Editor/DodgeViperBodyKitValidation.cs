using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run preference/scene tests only in a disposable project copy.
public static class DodgeViperBodyKitValidation
{
    private const string Key = "ChasingHorizon.DodgeViperBodyKitValidation";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Viper Kit Validation";
        DodgeViperWidebodyAuthoring.ValidateSavedKit();
        RoundTrip();
        GarageChoice.Equip(GarageCar.DodgeViper);
        GarageBodyKit.Save(GarageCar.DodgeViper, 0);
        GarageLivery.Save(GarageCar.DodgeViper, 0);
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

    private static void RoundTrip()
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DodgeViperWidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var lamps = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var stockBody = body.sharedMesh; var stockInk = ink.sharedMesh; var stockLamps = lamps.sharedMesh;
            var matrix = body.transform.localToWorldMatrix;
            var wheels = new[] { "FL", "FR", "RL", "RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray();
            var rotations = wheels.Select(w => w.localRotation).ToArray();
            var meshes = wheels.Select(w => w.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var exhaust = car.GetComponent<ExhaustAfterfire>();
            var outlets = exhaust.GetOutletPositions(); var directions = exhaust.GetOutletDirections();
            int colliders = car.GetComponentsInChildren<Collider>(true).Length;
            string handling = EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>());
            Require(GarageBodyKit.CountFor(GarageCar.DodgeViper) == 2, "Factory and Widebody choices.");
            Require(GarageBodyKit.Apply(car.transform, GarageCar.DodgeViper, 0) && !car.GetComponent<DodgeViperBodyKitVisual>(), "Factory allocates no kit.");
            for (int pass = 0; pass < 3; pass++)
            {
                Require(GarageBodyKit.Apply(car.transform, GarageCar.DodgeViper, 1), "Viper kit fits.");
                var visual = car.GetComponent<DodgeViperBodyKitVisual>();
                Require(visual.IsWidebody && visual.KitRoot.childCount == 15, "Fifteen baked parts.");
                Require(body.sharedMesh != stockBody && ink.sharedMesh != stockInk &&
                    lamps.sharedMesh == stockLamps && body.transform.localToWorldMatrix == matrix, "Derived shell/ink; original lamps/transforms.");
                Require(car.GetComponentsInChildren<Collider>(true).Length == colliders &&
                    visual.KitRoot.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                    EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>()) == handling, "Unchanged collision and handling.");
                var fittedOutlets = exhaust.GetOutletPositions();
                Require(fittedOutlets.Length == 2 && Vector3.Distance(fittedOutlets[0], new Vector3(-.072f, .161f, -1.43f)) < .00001f &&
                    Vector3.Distance(fittedOutlets[1], new Vector3(.072f, .161f, -1.43f)) < .00001f,
                    "Twin centre afterfire mouths.");
                var wing = visual.KitRoot.Find("Viper GT Wing V2").GetComponent<MeshFilter>().sharedMesh;
                Require(wing.GetTriangles(0).Length == 0, "GT wing stays graphite with every paint.");
                foreach (var f in visual.KitRoot.GetComponentsInChildren<MeshFilter>())
                    Require(!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)), "Persistent geometry.");
                for (int i = 0; i < GarageLivery.Count; i++)
                {
                    GarageLivery.Apply(car.transform, GarageCar.DodgeViper, i);
                    Paint(visual, i);
                }
                var root = visual.KitRoot;
                GarageBodyKit.Apply(car.transform, GarageCar.DodgeViper, 1);
                Require(root == visual.KitRoot, "Repeated fitting reuses art.");
                GarageBodyKit.Apply(car.transform, GarageCar.DodgeViper, 0);
                Require(!root.gameObject.activeSelf && body.sharedMesh == stockBody &&
                    ink.sharedMesh == stockInk && lamps.sharedMesh == stockLamps, "Exact Factory meshes.");
                for (int i = 0; i < wheels.Length; i++)
                    Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i] &&
                        wheels[i].localRotation == rotations[i] && wheels[i].GetComponent<MeshFilter>().sharedMesh == meshes[i],
                        "Exact Factory stance and original wheel meshes.");
                Require(exhaust.GetOutletPositions().SequenceEqual(outlets) && exhaust.GetOutletDirections().SequenceEqual(directions),
                    "Exact Factory exhausts and directions.");
            }
            GarageBodyKit.Save(GarageCar.DodgeViper, 1);
            foreach (GarageCar other in Enum.GetValues(typeof(GarageCar)))
            {
                if (other == GarageCar.DodgeViper) continue;
                GarageBodyKit.Save(other, 0);
                Require(GarageBodyKit.Get(other) == 0 && GarageBodyKit.Get(GarageCar.DodgeViper) == 1, "Independent saves.");
            }
        }
        finally { Object.DestroyImmediate(car); }
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup-started > 240) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 30) return;
        if (stage == 4)
        {
            var road = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if (road && !road.StartupReady) return;
        }
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                menu.OpenGarage(); menu.PreviewGarageIndex(10); menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizeHeading.text == "BODY KIT" && menu.customizeApply.interactable, "Viper Body Kit menu.");
                menu.PreviewBodyKit(1);
                Require(GarageBodyKit.Get(GarageCar.DodgeViper) == 0 &&
                    menu.displayCar.GetComponent<DodgeViperBodyKitVisual>().IsWidebody, "Preview does not save.");
                menu.CloseCustomize();
                Require(!menu.displayCar.GetComponent<DodgeViperBodyKitVisual>().IsWidebody, "Cancel restores Factory.");
                menu.OpenCustomize(); menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.DodgeViper) == 1, "Apply saves.");
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                cards[0].onClick.Invoke();
                Require(!menu.displayCar.GetComponent<DodgeViperBodyKitVisual>().IsWidebody &&
                    GarageBodyKit.Get(GarageCar.DodgeViper) == 0, "Factory card.");
                cards[1].onClick.Invoke();
                Require(menu.displayCar.GetComponent<DodgeViperBodyKitVisual>().IsWidebody &&
                    GarageBodyKit.Get(GarageCar.DodgeViper) == 1, "Widebody card.");
                menu.NavigateHorizontal(true);
                Require(!menu.displayCar.GetComponent<DodgeViperBodyKitVisual>().IsWidebody, "Keyboard wraps to Factory.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<DodgeViperBodyKitVisual>().IsWidebody, "Cancel restores saved kit.");
                menu.OpenCustomize(); menu.customizeCategories[0].onClick.Invoke(); menu.ChooseLivery(3);
                Paint(menu.displayCar.GetComponent<DodgeViperBodyKitVisual>(), 3);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(), "opencode", "dodge-viper-widebody-menu.png"), true);
                GarageChoice.Equip(GarageCar.DodgeViper); SceneManager.LoadScene("Track");
            }
            else if (stage == 2) { Track(); GarageBodyKit.Save(GarageCar.DodgeViper, 0); SceneManager.LoadScene("Track"); }
            else if (stage == 3)
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.dodgeViper.activeInHierarchy && !grid.dodgeViper.GetComponent<DodgeViperBodyKitVisual>(), "Factory Track spawn.");
                GarageBodyKit.Save(GarageCar.DodgeViper, 1); SceneManager.LoadScene("Alpine Endless");
            }
            else { Track(); Finish(true, "PASS: three exact Factory/Widebody round trips; unchanged lamps, wheel meshes, collision and handling; all eight paints; fixed graphite wing; twin centre afterfire; independent saves; garage preview/cancel/apply/cards/keyboard; Factory/Widebody on Track and saved Widebody on Alpine Endless."); }
            stage++; frames = 0;
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void Track()
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.dodgeViper.activeInHierarchy, "Viper selected.");
        var visual = grid.dodgeViper.GetComponent<DodgeViperBodyKitVisual>();
        Require(visual && visual.IsWidebody && visual.KitRoot.childCount == 15, "Saved kit on course.");
        Require(grid.dodgeViper.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.dodgeViper.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.dodgeViper.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 2, "Driving, lamps and twin afterfire.");
        Paint(visual, 3);
    }

    private static void Paint(DodgeViperBodyKitVisual visual, int option)
    {
        var properties = new MaterialPropertyBlock();
        foreach (var r in visual.PaintRenderers)
        {
            r.GetPropertyBlock(properties, 0);
            Require(properties.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.DodgeViper, option), "Kit follows paint.");
            for (int i = 1; i < r.sharedMaterials.Length; i++)
            {
                r.GetPropertyBlock(properties, i);
                Require(properties.GetFloat(GarageLivery.Enabled) == 0, "Trim/hardware stay fixed.");
            }
        }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void OnLog(string message, string trace, LogType type)
    {
        if (message.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) && trace.Contains("UnityEditor.Search")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Finish(false, message+"\n"+trace);
    }
    private static void Finish(bool pass, string message)
    {
        SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        File.WriteAllText("Library/DodgeViperBodyKitValidation.result", message);
        if (pass) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
