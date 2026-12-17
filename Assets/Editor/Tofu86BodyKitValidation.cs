using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run in a disposable project; isolates all test preferences from the player's saves.
public static class Tofu86BodyKitValidation
{
    private const string Key = "ChasingHorizon.Tofu86BodyKitValidation";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Tofu86 Kit Validation";
        ValidateRoundTrip();
        GarageChoice.Equip(GarageCar.Tofu86);
        GarageBodyKit.Save(GarageCar.Tofu86, 0);
        GarageLivery.Save(GarageCar.Tofu86, 0);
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
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Tofu86WidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body").GetComponent<MeshFilter>();
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var lamps = body.transform.Find("Brake Lights").GetComponent<MeshFilter>();
            var stockBody = body.sharedMesh; var stockInk = ink.sharedMesh; var stockLamps = lamps.sharedMesh;
            var bodyPosition = body.transform.localPosition;
            var bodyRotation = body.transform.localRotation;
            var bodyScale = body.transform.localScale;
            var stockMaterials = body.GetComponent<Renderer>().sharedMaterials;
            var wheels = new[] { "FL", "FR", "RL", "RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray();
            var rotations = wheels.Select(w => w.localRotation).ToArray();
            var outlets = car.GetComponent<ExhaustAfterfire>().GetOutletPositions();
            var colliders = car.GetComponentsInChildren<Collider>(true).Length;
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Tofu86, 0) &&
                !car.GetComponent<Tofu86BodyKitVisual>(), "Factory allocates no kit.");
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Tofu86, 1), "Tofu86 kit fits.");
            var visual = car.GetComponent<Tofu86BodyKitVisual>();
            Require(visual.IsWidebody && visual.KitRoot.childCount == 13, "Thirteen persistent parts fitted.");
            Require(body.sharedMesh != stockBody && ink.sharedMesh != stockInk &&
                lamps.sharedMesh == stockLamps, "Derived shell/ink and original lamps retained.");
            ValidateInnerChassis(body.GetComponent<Renderer>(), true);
            Require(body.transform.localPosition == bodyPosition && body.transform.localRotation == bodyRotation &&
                body.transform.localScale == bodyScale &&
                body.GetComponent<Renderer>().sharedMaterials.SequenceEqual(stockMaterials),
                "Original body pivot and panda-paint material slots retained.");
            Require(car.GetComponentsInChildren<Collider>(true).Length == colliders &&
                visual.KitRoot.GetComponentsInChildren<MonoBehaviour>(true).Length == 0, "Kit is visual-only.");
            Require(car.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 4, "Quad afterfire.");
            var exhaust = visual.KitRoot.Find("Tofu86 Quad Hollow Exhaust").GetComponent<MeshFilter>().sharedMesh;
            foreach (var outlet in car.GetComponent<ExhaustAfterfire>().GetOutletPositions())
            {
                var mouth = exhaust.vertices.Where(p => Mathf.Abs(p.z-exhaust.bounds.min.z) < .0001f &&
                    Mathf.Abs(p.x-outlet.x) < .038f).Distinct().ToArray();
                Require(Mathf.Abs(outlet.z-exhaust.bounds.min.z) < .0001f && mouth.Length > 0 &&
                    Mathf.Abs(outlet.y-(mouth.Min(p => p.y)+mouth.Max(p => p.y))*.5f) < .0001f &&
                    Mathf.Abs(outlet.x-(mouth.Min(p => p.x)+mouth.Max(p => p.x))*.5f) < .0001f,
                    "Afterfire aligns with hollow exhaust mouths.");
            }
            foreach (var filter in visual.KitRoot.GetComponentsInChildren<MeshFilter>(true))
                Require(!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(filter.sharedMesh)) &&
                    filter.GetComponent<Renderer>().sharedMaterials.All(m => m && m.shader && !m.shader.name.Contains("Error")),
                    "Persistent meshes and valid materials.");
            var inspection = AssetDatabase.LoadAssetAtPath<GameObject>(
                Tofu86WidebodyAuthoring.KitFolder+"/Tofu86 Widebody - Inspection.prefab");
            var expected = inspection.transform.Find("Car body").GetComponent<Renderer>().bounds;
            var actual = body.GetComponent<Renderer>().bounds;
            Require(Vector3.Distance(expected.min,actual.min) < .0001f &&
                Vector3.Distance(expected.max,actual.max) < .0001f, "Runtime shell matches inspection art.");
            var wing = visual.KitRoot.Find("Tofu86 Black GT Wing").GetComponent<MeshFilter>().sharedMesh;
            Require(wing.GetTriangles(0).Length == 0, "GT wing stays black for every garage paint.");
            for (int i = 0; i < wheels.Length; i++)
                Require(wheels[i].localRotation == rotations[i], "Original camber is retained.");
            for (int i = 0; i < GarageLivery.Count; i++)
            {
                GarageLivery.Apply(car.transform, GarageCar.Tofu86, i);
                ValidatePaint(visual, i);
                ValidateInnerChassis(body.GetComponent<Renderer>(), true);
            }
            var root = visual.KitRoot;
            GarageBodyKit.Apply(car.transform, GarageCar.Tofu86, 1);
            Require(visual.KitRoot == root, "Repeated fitting reuses the assembly.");
            GarageBodyKit.Apply(car.transform, GarageCar.Tofu86, 0);
            Require(!root.gameObject.activeSelf && body.sharedMesh == stockBody && ink.sharedMesh == stockInk &&
                lamps.sharedMesh == stockLamps, "Factory restores original meshes exactly.");
            ValidateInnerChassis(body.GetComponent<Renderer>(), false);
            for (int i = 0; i < wheels.Length; i++)
                Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i] &&
                    wheels[i].localRotation == rotations[i], "Factory restores exact original stance/camber.");
            Require(car.GetComponent<ExhaustAfterfire>().GetOutletPositions().SequenceEqual(outlets),
                "Factory restores original exhaust.");
            GarageBodyKit.Save(GarageCar.Tofu86, 1);
            foreach (var other in new[] { GarageCar.Skyline, GarageCar.RedCoupe, GarageCar.Roadster, GarageCar.BmwM3 })
            {
                GarageBodyKit.Save(other, 0);
                Require(GarageBodyKit.Get(other) == 0 && GarageBodyKit.Get(GarageCar.Tofu86) == 1,
                    "Kit saves are independent.");
            }
        }
        finally { Object.DestroyImmediate(car); }
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup-started > 180) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 25) return;
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                menu.OpenGarage();
                menu.PreviewGarageIndex(1);
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizeHeading.text == "BODY KIT" && menu.customizeApply.interactable,
                    "Tofu86 Body Kit menu is available.");
                menu.PreviewBodyKit(1);
                Require(GarageBodyKit.Get(GarageCar.Tofu86) == 0 &&
                    menu.displayCar.GetComponent<Tofu86BodyKitVisual>().IsWidebody, "Preview does not save.");
                menu.CloseCustomize();
                Require(!menu.displayCar.GetComponent<Tofu86BodyKitVisual>().IsWidebody, "Cancel restores Factory.");
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1);
                menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Tofu86) == 1, "Apply saves widebody.");
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                cards[0].onClick.Invoke();
                Require(!menu.displayCar.GetComponent<Tofu86BodyKitVisual>().IsWidebody &&
                    GarageBodyKit.Get(GarageCar.Tofu86) == 0, "Factory card equips.");
                cards[1].onClick.Invoke();
                Require(menu.displayCar.GetComponent<Tofu86BodyKitVisual>().IsWidebody &&
                    GarageBodyKit.Get(GarageCar.Tofu86) == 1, "Widebody card equips.");
                menu.NavigateHorizontal(true);
                Require(!menu.displayCar.GetComponent<Tofu86BodyKitVisual>().IsWidebody, "Keyboard previews Factory.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<Tofu86BodyKitVisual>().IsWidebody, "Cancel restores saved kit.");
                menu.OpenCustomize();
                menu.customizeCategories[0].onClick.Invoke();
                menu.ChooseLivery(3);
                ValidatePaint(menu.displayCar.GetComponent<Tofu86BodyKitVisual>(), 3);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                stage = 1; frames = 0;
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(), "opencode", "tofu86-body-kit-menu.png"), true);
                GarageChoice.Equip(GarageCar.Tofu86);
                SceneManager.LoadScene("Track");
                stage = 2; frames = 0;
            }
            else if (stage == 2)
            {
                ValidateTrack();
                GarageBodyKit.Save(GarageCar.Tofu86, 0);
                SceneManager.LoadScene("Track");
                stage = 3; frames = 0;
            }
            else if (stage == 3)
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.tofu86.activeInHierarchy && !grid.tofu86.GetComponent<Tofu86BodyKitVisual>(),
                    "Factory track spawn has no kit.");
                GarageBodyKit.Save(GarageCar.Tofu86, 1);
                SceneManager.LoadScene("Alpine Endless");
                stage = 4; frames = 0;
            }
            else
            {
                ValidateTrack();
                Finish(true, "PASS: Tofu86 mesh/ink/stance/camber/exhaust round trip; original brake lamps; " +
                    "eight paints; independent saves; garage preview/apply/cancel/cards/keyboard; " +
                    "Factory and Widebody on Track; saved Widebody on Alpine Endless.");
            }
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void ValidateTrack()
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.tofu86.activeInHierarchy, "Tofu86 selected.");
        var visual = grid.tofu86.GetComponent<Tofu86BodyKitVisual>();
        Require(visual && visual.IsWidebody && visual.KitRoot.childCount == 13, "Saved kit fitted on course.");
        Require(grid.tofu86.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.tofu86.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.tofu86.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 4,
            "Driving, brake lamps and afterfire remain connected.");
        ValidatePaint(visual, 3);
    }

    private static void ValidatePaint(Tofu86BodyKitVisual visual, int option)
    {
        var properties = new MaterialPropertyBlock();
        foreach (var renderer in visual.PaintRenderers)
        {
            renderer.GetPropertyBlock(properties, 0);
            Require(properties.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.Tofu86, option),
                "Kit paint follows body paint.");
            for (int i = 1; i < renderer.sharedMaterials.Length; i++)
            {
                renderer.GetPropertyBlock(properties, i);
                Require(properties.GetFloat(GarageLivery.Enabled) == 0, "Trim and metal stay fixed.");
            }
        }
    }

    private static void ValidateInnerChassis(Renderer body, bool enabled)
    {
        var properties = new MaterialPropertyBlock();
        int property = Shader.PropertyToID("_TofuWidebodyInnerChassis");
        for (int i = 0; i < body.sharedMaterials.Length; i++)
        {
            body.GetPropertyBlock(properties, i);
            Require(properties.GetFloat(property) == (enabled ? 1f : 0f),
                "Inner chassis stays dark with Widebody and restores with Factory.");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void OnLog(string message, string trace, LogType type)
    {
        if (message.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) && trace.Contains("UnityEditor.Search")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Finish(false, message+"\n"+trace);
    }

    private static void Finish(bool pass, string message)
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        File.WriteAllText("Library/Tofu86BodyKitValidation.result", message);
        if (pass) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
