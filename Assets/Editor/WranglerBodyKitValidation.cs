using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Preferences and scene loading tests belong in a disposable batch project only.
public static class WranglerBodyKitValidation
{
    private const string Key = "ChasingHorizon.WranglerBodyKitValidation";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Wrangler Kit Validation";
        WranglerWidebodyAuthoring.ValidateSavedKit();
        RoundTrip();
        GarageChoice.Equip(GarageCar.Wrangler);
        GarageBodyKit.Save(GarageCar.Wrangler, 0); GarageLivery.Save(GarageCar.Wrangler, 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Key, false)) return;
        stage = frames = 0; started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick; Application.logMessageReceived += OnLog;
    }

    private static void RoundTrip()
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WranglerWidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var lamps = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var spare = car.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Spare wheel");
            var stockBody = body.sharedMesh; var stockInk = ink.sharedMesh; var stockLamps = lamps.sharedMesh; var stockSpare = spare.sharedMesh;
            var bodyMatrix = body.transform.localToWorldMatrix; var spareMatrix = spare.transform.localToWorldMatrix;
            var wheels = new[] { "FL", "FR", "RL", "RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray(); var rotations = wheels.Select(w => w.localRotation).ToArray();
            var wheelMeshes = wheels.Select(w => w.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var exhaust = car.GetComponent<ExhaustAfterfire>();
            var outlets = exhaust.GetOutletPositions(); var directions = exhaust.GetOutletDirections();
            string handling = EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>());
            int colliders = car.GetComponentsInChildren<Collider>(true).Length;
            Require(GarageBodyKit.CountFor(GarageCar.Wrangler) == 2, "Two Wrangler kit choices.");
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Wrangler, 0) && !car.GetComponent<WranglerBodyKitVisual>(), "Factory allocates no kit.");
            for (int pass = 0; pass < 3; pass++)
            {
                Require(GarageBodyKit.Apply(car.transform, GarageCar.Wrangler, 1), "Wrangler kit fits.");
                var visual = car.GetComponent<WranglerBodyKitVisual>();
                Require(visual.IsWidebody && visual.KitRoot.childCount == 15, "Fifteen baked parts.");
                Require(body.sharedMesh != stockBody && ink.sharedMesh != stockInk &&
                    lamps.sharedMesh == stockLamps && body.transform.localToWorldMatrix == bodyMatrix &&
                    spare.sharedMesh == stockSpare && spare.transform.localToWorldMatrix == spareMatrix, "Original lamps, spare and body transforms.");
                Require(car.GetComponentsInChildren<Collider>(true).Length == colliders &&
                    EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>()) == handling &&
                    visual.KitRoot.GetComponentsInChildren<MonoBehaviour>(true).Length == 0, "Unchanged collision and handling.");
                var fitted = exhaust.GetOutletPositions();
                Require(fitted.Length == 2 && Vector3.Distance(fitted[0], new Vector3(-.435f, .232f, -1.342f)) < .00001f &&
                    Vector3.Distance(fitted[1], new Vector3(-.33f, .232f, -1.342f)) < .00001f, "Two left afterfire mouths.");
                foreach (var filter in visual.KitRoot.GetComponentsInChildren<MeshFilter>())
                {
                    Require(!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(filter.sharedMesh)), "Persistent geometry.");
                    if (!filter.name.Contains("Hood")) Require(filter.sharedMesh.GetTriangles(0).Length == 0, "Only the hood uses coachwork paint.");
                }
                for (int i = 0; i < GarageLivery.Count; i++) { GarageLivery.Apply(car.transform, GarageCar.Wrangler, i); Paint(visual, i); }
                var root = visual.KitRoot; GarageBodyKit.Apply(car.transform, GarageCar.Wrangler, 1);
                Require(root == visual.KitRoot, "Repeated fitting reuses art.");
                GarageBodyKit.Apply(car.transform, GarageCar.Wrangler, 0);
                Require(!root.gameObject.activeSelf && body.sharedMesh == stockBody && ink.sharedMesh == stockInk &&
                    lamps.sharedMesh == stockLamps && spare.sharedMesh == stockSpare, "Exact Factory meshes.");
                for (int i = 0; i < wheels.Length; i++)
                    Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i] &&
                        wheels[i].localRotation == rotations[i] && wheels[i].GetComponent<MeshFilter>().sharedMesh == wheelMeshes[i],
                        "Exact Factory wheel transforms and original meshes.");
                Require(exhaust.GetOutletPositions().SequenceEqual(outlets) && exhaust.GetOutletDirections().SequenceEqual(directions), "Exact Factory exhaust restoration.");
            }
            GarageBodyKit.Save(GarageCar.Wrangler, 1);
            foreach (GarageCar other in Enum.GetValues(typeof(GarageCar)))
            {
                if (other == GarageCar.Wrangler) continue;
                GarageBodyKit.Save(other, 0);
                Require(GarageBodyKit.Get(other) == 0 && GarageBodyKit.Get(GarageCar.Wrangler) == 1, "Independent saves.");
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
                menu.OpenGarage(); menu.PreviewGarageIndex(8); menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizeHeading.text == "BODY KIT" && menu.customizeApply.interactable, "Wrangler Body Kit available.");
                menu.PreviewBodyKit(1);
                Require(GarageBodyKit.Get(GarageCar.Wrangler) == 0 && menu.displayCar.GetComponent<WranglerBodyKitVisual>().IsWidebody, "Preview does not save.");
                menu.CloseCustomize(); Require(!menu.displayCar.GetComponent<WranglerBodyKitVisual>().IsWidebody, "Cancel restores Factory.");
                menu.OpenCustomize(); menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1); menu.ApplyCustomize(); Require(GarageBodyKit.Get(GarageCar.Wrangler) == 1, "Apply saves.");
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                cards[0].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.Wrangler) == 0 && !menu.displayCar.GetComponent<WranglerBodyKitVisual>().IsWidebody, "Factory card.");
                cards[1].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.Wrangler) == 1 && menu.displayCar.GetComponent<WranglerBodyKitVisual>().IsWidebody, "Widebody card.");
                menu.NavigateHorizontal(true); Require(!menu.displayCar.GetComponent<WranglerBodyKitVisual>().IsWidebody, "Keyboard wraps to Factory.");
                menu.CloseCustomize(); Require(menu.displayCar.GetComponent<WranglerBodyKitVisual>().IsWidebody, "Cancel restores saved kit.");
                menu.OpenCustomize(); menu.customizeCategories[0].onClick.Invoke(); menu.ChooseLivery(4);
                Paint(menu.displayCar.GetComponent<WranglerBodyKitVisual>(), 4);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(), "opencode", "wrangler-widebody-menu.png"), true);
                GarageChoice.Equip(GarageCar.Wrangler); SceneManager.LoadScene("Track");
            }
            else if (stage == 2) { Track(); GarageBodyKit.Save(GarageCar.Wrangler, 0); SceneManager.LoadScene("Track"); }
            else if (stage == 3)
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.wrangler.activeInHierarchy && !grid.wrangler.GetComponent<WranglerBodyKitVisual>(), "Factory Track spawn.");
                GarageBodyKit.Save(GarageCar.Wrangler, 1); SceneManager.LoadScene("Alpine Endless");
            }
            else
            {
                Track();
                Finish(true, "PASS: three exact Factory/Widebody round trips; unchanged lamps, spare, wheel meshes, collision and handling; eight paints; fixed graphite fenders/aero/rack/wing and colored hardware/stripes; twin left afterfire; independent saves; garage preview/cancel/apply/cards/keyboard; Factory/Widebody Track spawns and saved Widebody on Alpine Endless.");
            }
            stage++; frames = 0;
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void Track()
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.wrangler.activeInHierarchy, "Wrangler selected.");
        var visual = grid.wrangler.GetComponent<WranglerBodyKitVisual>();
        Require(visual && visual.IsWidebody && visual.KitRoot.childCount == 15, "Saved kit on course.");
        Require(grid.wrangler.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.wrangler.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.wrangler.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 2, "Driving, lamps and twin afterfire.");
        Paint(visual, 4);
    }

    private static void Paint(WranglerBodyKitVisual visual, int option)
    {
        var block = new MaterialPropertyBlock();
        foreach (var renderer in visual.PaintRenderers)
        {
            renderer.GetPropertyBlock(block, 0);
            Require(block.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.Wrangler, option), "Hood follows paint.");
            for (int slot = 1; slot < renderer.sharedMaterials.Length; slot++)
            {
                renderer.GetPropertyBlock(block, slot);
                Require(block.GetFloat(GarageLivery.Enabled) == 0, "Graphite, lamps, stripes and hardware stay fixed.");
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
        File.WriteAllText("Library/WranglerBodyKitValidation.result", message);
        if (pass) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
