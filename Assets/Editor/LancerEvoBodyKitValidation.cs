using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run in a disposable batch project: isolates preferences and does not save scenes.
public static class LancerEvoBodyKitValidation
{
    private const string Key = "ChasingHorizon.LancerEvoBodyKitValidation";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Evo Kit Validation";
        RoundTrip();
        GarageChoice.Equip(GarageCar.LancerEvo);
        GarageBodyKit.Save(GarageCar.LancerEvo, 0);
        GarageWheels.Save(GarageCar.LancerEvo, 0);
        GarageLivery.Save(GarageCar.LancerEvo, 0);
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
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(LancerEvoWidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var lamps = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var stockBody = body.sharedMesh; var stockInk = ink.sharedMesh; var stockLamps = lamps.sharedMesh;
            var local = body.transform.localToWorldMatrix;
            var wheels = new[] { "FL", "FR", "RL", "RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray();
            var rotations = wheels.Select(w => w.localRotation).ToArray();
            var outlets = car.GetComponent<ExhaustAfterfire>().GetOutletPositions();
            int colliders = car.GetComponentsInChildren<Collider>(true).Length;
            Require(GarageBodyKit.Apply(car.transform, GarageCar.LancerEvo, 0) && !car.GetComponent<LancerEvoBodyKitVisual>(), "Factory allocates no kit.");
            Require(GarageBodyKit.Apply(car.transform, GarageCar.LancerEvo, 1), "Evo kit fits.");
            var visual = car.GetComponent<LancerEvoBodyKitVisual>();
            Require(visual.IsWidebody && visual.KitRoot.childCount == 13, "Thirteen persistent parts.");
            Require(body.sharedMesh != stockBody && ink.sharedMesh != stockInk && lamps.sharedMesh == stockLamps &&
                body.transform.localToWorldMatrix == local, "Derived body/ink, original lamps and body transform.");
            Require(car.GetComponentsInChildren<Collider>(true).Length == colliders &&
                visual.KitRoot.GetComponentsInChildren<MonoBehaviour>(true).Length == 0, "Visual-only kit.");
            var exhaust = visual.KitRoot.Find("Lancer Evo Quad Hollow Exhaust").GetComponent<MeshFilter>().sharedMesh;
            var wing = visual.KitRoot.Find("Lancer Evo Black GT Wing").GetComponent<MeshFilter>().sharedMesh;
            Require(wing.GetTriangles(0).Length == 0, "GT wing remains black under every paint.");
            var splitter = visual.KitRoot.Find("Lancer Evo Yellow Edge Front Splitter").GetComponent<MeshRenderer>();
            Require(splitter.GetComponent<MeshFilter>().sharedMesh.GetTriangles(3).Length > 0 &&
                splitter.sharedMaterials[3] != splitter.sharedMaterials[1], "Separate fixed yellow splitter accent.");
            var inspection = AssetDatabase.LoadAssetAtPath<GameObject>(
                LancerEvoWidebodyAuthoring.KitFolder+"/Lancer Evo Widebody - Inspection.prefab");
            var expected = inspection.transform.Find("Car body/Body").GetComponent<Renderer>().bounds;
            var actual = body.GetComponent<Renderer>().bounds;
            Require(Vector3.Distance(expected.min, actual.min) < .0001f &&
                Vector3.Distance(expected.max, actual.max) < .0001f, "Runtime body matches inspected art.");
            Require(car.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 4, "Quad afterfire.");
            foreach (var outlet in car.GetComponent<ExhaustAfterfire>().GetOutletPositions())
            {
                var mouth = exhaust.vertices.Where(p => Mathf.Abs(p.z-exhaust.bounds.min.z) < .0001f &&
                    Mathf.Abs(p.x-outlet.x) < .038f).Distinct().ToArray();
                Require(mouth.Length > 0 && Mathf.Abs(outlet.z-exhaust.bounds.min.z) < .0001f &&
                    Mathf.Abs(outlet.x-(mouth.Min(p => p.x)+mouth.Max(p => p.x))*.5f) < .0001f &&
                    Mathf.Abs(outlet.y-(mouth.Min(p => p.y)+mouth.Max(p => p.y))*.5f) < .0001f, "Afterfire aligns with exhaust mouths.");
            }
            foreach (var f in visual.KitRoot.GetComponentsInChildren<MeshFilter>())
                Require(!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)) &&
                    f.GetComponent<Renderer>().sharedMaterials.All(m => m && m.shader && !m.shader.name.Contains("Error")), "Persistent valid art.");
            for (int i = 0; i < GarageLivery.Count; i++)
            {
                GarageLivery.Apply(car.transform, GarageCar.LancerEvo, i);
                Paint(visual, i);
            }
            var root = visual.KitRoot;
            GarageBodyKit.Apply(car.transform, GarageCar.LancerEvo, 1);
            Require(visual.KitRoot == root, "Repeated fitting reuses assembly.");
            var tires = wheels.Select(w => w.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var materials = wheels.Select(w => w.GetComponent<Renderer>().sharedMaterials).ToArray();
            Require(GarageBodyKit.Apply(car.transform, GarageCar.LancerEvo, GarageBodyKit.DragSpec), "Drag Spec fits.");
            var drag = visual.KitRoot;
            Require(visual.IsDragSpec && !root.gameObject.activeSelf && drag.childCount == 12, "Separate drag assembly.");
            for (int i = 0; i < GarageLivery.Count; i++)
            {
                GarageLivery.Apply(car.transform, GarageCar.LancerEvo, i);
                Paint(visual, i);
            }
            foreach (int option in new[] { 0, 1, 8 })
            {
                Require(GarageWheels.Apply(car.transform, option), "Wheel preview during Drag Spec.");
                CheckSlicks(car.transform);
                for (int i = 0; i < 2; i++)
                    Require(wheels[i].GetComponent<MeshFilter>().sharedMesh == tires[i] &&
                        wheels[i].Find("RIM_RR").gameObject.activeSelf, "Front wheels remain selectable.");
            }
            GarageBodyKit.Apply(car.transform, GarageCar.LancerEvo, GarageBodyKit.Widebody);
            Require(!drag.gameObject.activeSelf && visual.KitRoot == root &&
                wheels[2].Find("RIM_RR/Equipped drift rim").gameObject.activeInHierarchy, "Custom rear rims return.");
            GarageBodyKit.Apply(car.transform, GarageCar.LancerEvo, GarageBodyKit.DragSpec);
            Require(visual.KitRoot == drag, "Drag Spec reuses assembly.");
            GarageWheels.Apply(car.transform, 0);
            GarageBodyKit.Apply(car.transform, GarageCar.LancerEvo, 0);
            Require(!root.gameObject.activeSelf && body.sharedMesh == stockBody && ink.sharedMesh == stockInk &&
                lamps.sharedMesh == stockLamps, "Factory restores exact original meshes.");
            for (int i = 0; i < wheels.Length; i++)
                Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i] &&
                    wheels[i].localRotation == rotations[i] && wheels[i].GetComponent<MeshFilter>().sharedMesh == tires[i] &&
                    wheels[i].GetComponent<Renderer>().sharedMaterials.SequenceEqual(materials[i]) &&
                    wheels[i].Find("RIM_RR").gameObject.activeSelf, "Factory restores stance, tires and rims.");
            Require(car.GetComponent<ExhaustAfterfire>().GetOutletPositions().SequenceEqual(outlets), "Factory restores exhaust.");
            GarageBodyKit.Save(GarageCar.LancerEvo, 1);
            foreach (GarageCar other in Enum.GetValues(typeof(GarageCar)))
            {
                if (other == GarageCar.LancerEvo) continue;
                GarageBodyKit.Save(other, 0);
                Require(GarageBodyKit.Get(other) == 0 && GarageBodyKit.Get(GarageCar.LancerEvo) == 1, "Independent saves.");
            }
        }
        finally { Object.DestroyImmediate(car); }
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup-started > 180) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 25) return;
        // Alpine holds the driver disabled while its road colliders stream in.
        if (stage == 3 || stage == 5)
        {
            var alpine = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if (!alpine || !alpine.StartupReady) return;
        }
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                menu.OpenGarage(); menu.PreviewGarageIndex(4); menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizeHeading.text == "BODY KIT" && menu.customizeApply.interactable, "Evo Body Kit menu available.");
                menu.PreviewBodyKit(1);
                Require(GarageBodyKit.Get(GarageCar.LancerEvo) == 0 && menu.displayCar.GetComponent<LancerEvoBodyKitVisual>().IsWidebody, "Preview does not save.");
                menu.CloseCustomize();
                Require(!menu.displayCar.GetComponent<LancerEvoBodyKitVisual>().IsWidebody, "Cancel restores Factory.");
                menu.OpenCustomize(); menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.LancerEvo) == 1, "Apply saves kit.");
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                Require(cards.Length == 3, "Three Evo kit choices.");
                cards[0].onClick.Invoke();
                Require(!menu.displayCar.GetComponent<LancerEvoBodyKitVisual>().IsWidebody && GarageBodyKit.Get(GarageCar.LancerEvo) == 0, "Factory card.");
                cards[1].onClick.Invoke();
                Require(menu.displayCar.GetComponent<LancerEvoBodyKitVisual>().IsWidebody && GarageBodyKit.Get(GarageCar.LancerEvo) == 1, "Widebody card.");
                menu.NavigateHorizontal(true);
                CheckSlicks(menu.displayCar);
                Require(GarageBodyKit.Get(GarageCar.LancerEvo) == 1, "Keyboard previews Drag without saving.");
                menu.NavigateHorizontal(true);
                Require(menu.displayCar.GetComponent<LancerEvoBodyKitVisual>().Option == 0, "Keyboard wraps to Factory.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<LancerEvoBodyKitVisual>().IsWidebody, "Cancel restores saved kit.");
                menu.OpenCustomize(); menu.customizeCategories[0].onClick.Invoke(); menu.ChooseLivery(3);
                Paint(menu.displayCar.GetComponent<LancerEvoBodyKitVisual>(), 3);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                cards[2].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.LancerEvo) == 2, "Drag card saves.");
                menu.CloseCustomize();
                menu.OpenUpgrade(); menu.OpenEngineCategory();
                Require(menu.displayCar.GetComponent<CarEngineShowcase>().IsOpen &&
                    menu.displayCar.Find("Showroom hood hinge"), "Drag hood opens in Upgrades.");
                menu.CloseUpgrade();
                menu.OpenCustomize(); menu.customizeCategories[0].onClick.Invoke(); menu.ChooseLivery(0);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(2); menu.ApplyCustomize();
                CheckSlicks(menu.displayCar);
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(), "opencode", "lancer-evo-body-kit-menu.png"), true);
                GarageChoice.Equip(GarageCar.LancerEvo);
                SceneManager.LoadScene("Track");
            }
            else if (stage == 2) { Track(true); SceneManager.LoadScene("Alpine Endless"); }
            else if (stage == 3) { Track(true); GarageBodyKit.Save(GarageCar.LancerEvo, 0); SceneManager.LoadScene("Track"); }
            else if (stage == 4)
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.lancerEvo.activeInHierarchy && !grid.lancerEvo.GetComponent<LancerEvoBodyKitVisual>(), "Factory Track spawn.");
                GarageBodyKit.Save(GarageCar.LancerEvo, 1); SceneManager.LoadScene("Alpine Endless");
            }
            else { Track(false); Finish(true, "PASS: Evo Factory/Widebody/Drag Spec round trip, rear slicks and custom rims, eight paints, Garage and engine preview, Track and Alpine Endless."); }
            stage++; frames = 0;
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void CheckSlicks(Transform car)
    {
        var drag = Resources.Load<LancerEvoBodyKitDefinition>("Garage/LancerEvoDragSpec");
        Require(car.GetComponent<LancerEvoBodyKitVisual>().IsDragSpec && drag && drag.rearSlick, "Drag Spec loaded.");
        var front = car.Find("FR");
        Require(drag.rearSlickMaterials.Contains(front.GetComponent<Renderer>().sharedMaterial) &&
            drag.rearSlickMaterials.Contains(front.Find("RIM_RR").GetComponent<Renderer>().sharedMaterial),
            "Rear slick shares the Evo's factory rubber and cast alloy.");
        foreach (string name in new[] { "RL", "RR" })
        {
            var wheel = car.Find(name);
            Require(wheel.GetComponent<MeshFilter>().sharedMesh == drag.rearSlick &&
                wheel.GetComponent<Renderer>().sharedMaterials.SequenceEqual(drag.rearSlickMaterials) &&
                !wheel.Find("RIM_RR").gameObject.activeSelf, "Rear slick replaces tire and rim on " + name);
        }
    }

    private static void Track(bool drag)
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.lancerEvo.activeInHierarchy, "Evo selected.");
        var visual = grid.lancerEvo.GetComponent<LancerEvoBodyKitVisual>();
        Require(visual && (drag ? visual.IsDragSpec : visual.IsWidebody), "Saved kit on course.");
        if (drag) CheckSlicks(grid.lancerEvo.transform);
        Require(grid.lancerEvo.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.lancerEvo.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.lancerEvo.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == (drag ? 2 : 4), "Driving, brake lamps and afterfire connected.");
        Paint(visual, 0);
    }

    private static void Paint(LancerEvoBodyKitVisual visual, int option)
    {
        var properties = new MaterialPropertyBlock();
        foreach (var r in visual.PaintRenderers)
        {
            r.GetPropertyBlock(properties, 0);
            Require(properties.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.LancerEvo, option), "Kit follows paint.");
            for (int i = 1; i < r.sharedMaterials.Length; i++)
            {
                r.GetPropertyBlock(properties, i);
                Require(properties.GetFloat(GarageLivery.Enabled) == 0, "Trim/metal/yellow accent stay fixed.");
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
        File.WriteAllText("Library/LancerEvoBodyKitValidation.result", message);
        if (pass) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
