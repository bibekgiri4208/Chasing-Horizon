using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run only in a disposable project: never change the open project's scenes or preferences.
public static class SycloneBodyKitValidation
{
    private const string Key = "ChasingHorizon.SycloneBodyKitValidation";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Syclone Kit Validation";
        SycloneWidebodyAuthoring.ValidateSavedKit();
        RoundTrip();
        GarageChoice.Equip(GarageCar.Syclone);
        GarageBodyKit.Save(GarageCar.Syclone, 0);
        GarageLivery.Save(GarageCar.Syclone, 0);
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
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SycloneWidebodyAuthoring.Source));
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
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Syclone, 0) && !car.GetComponent<SycloneBodyKitVisual>(), "Factory allocates no kit.");
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Syclone, 1), "Syclone kit fits.");
            var visual = car.GetComponent<SycloneBodyKitVisual>();
            Require(visual.IsWidebody && visual.KitRoot.childCount == 14, "Fourteen persistent parts.");
            SycloneWidebodyAuthoring.ValidateWingSupports(visual.KitRoot
                .Find("Syclone Cross Braced Swan Neck GT Wing").GetComponent<MeshFilter>().sharedMesh);
            Require(body.sharedMesh != stockBody && ink.sharedMesh != stockInk && lamps.sharedMesh == stockLamps &&
                body.transform.localToWorldMatrix == local, "Derived body/ink, original lamps and transform.");
            Require(car.GetComponentsInChildren<Collider>(true).Length == colliders &&
                visual.KitRoot.GetComponentsInChildren<MonoBehaviour>(true).Length == 0, "Visual-only kit.");
            foreach (var f in visual.KitRoot.GetComponentsInChildren<MeshFilter>())
            {
                Require(!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)) &&
                    f.GetComponent<Renderer>().sharedMaterials.All(m => m && m.shader && !m.shader.name.Contains("Error")), "Persistent valid art.");
                if (f.name.Contains("Fender") || f.name.Contains("Skirt") || f.name.Contains("Wing"))
                    Require(f.sharedMesh.GetTriangles(0).Length == 0, "Graphite arches, skirts and black wing never recolor.");
            }
            var inspection = AssetDatabase.LoadAssetAtPath<GameObject>(
                SycloneWidebodyAuthoring.KitFolder+"/Syclone Widebody - Inspection.prefab");
            var expected = inspection.transform.Find("Car body/Body").GetComponent<Renderer>().bounds;
            var actual = body.GetComponent<Renderer>().bounds;
            Require(Vector3.Distance(expected.min, actual.min) < .0001f &&
                Vector3.Distance(expected.max, actual.max) < .0001f, "Runtime body matches inspected art.");
            var exhaust = visual.KitRoot.Find("Syclone Dual Hollow Exhaust").GetComponent<MeshFilter>().sharedMesh;
            foreach (var outlet in car.GetComponent<ExhaustAfterfire>().GetOutletPositions())
            {
                var mouth = exhaust.vertices.Where(p => Mathf.Abs(p.z-exhaust.bounds.min.z) < .0001f &&
                    Mathf.Abs(p.x-outlet.x) < .038f).Distinct().ToArray();
                Require(mouth.Length > 0 && outlet.x < 0 && Mathf.Abs(outlet.z-exhaust.bounds.min.z) < .0001f &&
                    Mathf.Abs(outlet.x-(mouth.Min(p => p.x)+mouth.Max(p => p.x))*.5f) < .0001f &&
                    Mathf.Abs(outlet.y-(mouth.Min(p => p.y)+mouth.Max(p => p.y))*.5f) < .0001f, "Afterfire aligns with both left exhaust mouths.");
            }
            for (int i = 0; i < GarageLivery.Count; i++)
            {
                GarageLivery.Apply(car.transform, GarageCar.Syclone, i);
                Paint(visual, i);
            }
            var root = visual.KitRoot;
            GarageBodyKit.Apply(car.transform, GarageCar.Syclone, 1);
            Require(visual.KitRoot == root, "Repeated fitting reuses assembly.");
            GarageBodyKit.Apply(car.transform, GarageCar.Syclone, 0);
            Require(!root.gameObject.activeSelf && body.sharedMesh == stockBody && ink.sharedMesh == stockInk &&
                lamps.sharedMesh == stockLamps, "Factory restores exact original meshes.");
            for (int i = 0; i < wheels.Length; i++)
                Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i] &&
                    wheels[i].localRotation == rotations[i], "Factory restores stance and preserves wheel rotations.");
            Require(car.GetComponent<ExhaustAfterfire>().GetOutletPositions().SequenceEqual(outlets), "Factory restores exhaust.");
            GarageBodyKit.Save(GarageCar.Syclone, 1);
            foreach (GarageCar other in Enum.GetValues(typeof(GarageCar)))
            {
                if (other == GarageCar.Syclone) continue;
                GarageBodyKit.Save(other, 0);
                Require(GarageBodyKit.Get(other) == 0 && GarageBodyKit.Get(GarageCar.Syclone) == 1, "Independent saves.");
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
                menu.OpenGarage(); menu.PreviewGarageIndex(6); menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizeHeading.text == "BODY KIT" && menu.customizeApply.interactable, "Syclone Body Kit menu available.");
                menu.PreviewBodyKit(1);
                Require(GarageBodyKit.Get(GarageCar.Syclone) == 0 && menu.displayCar.GetComponent<SycloneBodyKitVisual>().IsWidebody, "Preview does not save.");
                menu.CloseCustomize();
                Require(!menu.displayCar.GetComponent<SycloneBodyKitVisual>().IsWidebody, "Cancel restores Factory.");
                menu.OpenCustomize(); menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Syclone) == 1, "Apply saves kit.");
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                cards[0].onClick.Invoke();
                Require(!menu.displayCar.GetComponent<SycloneBodyKitVisual>().IsWidebody && GarageBodyKit.Get(GarageCar.Syclone) == 0, "Factory card.");
                cards[1].onClick.Invoke();
                Require(menu.displayCar.GetComponent<SycloneBodyKitVisual>().IsWidebody && GarageBodyKit.Get(GarageCar.Syclone) == 1, "Widebody card.");
                menu.NavigateHorizontal(true);
                Require(menu.displayCar.GetComponent<SycloneBodyKitVisual>().IsDragSpec, "Keyboard previews Drag Spec.");
                menu.NavigateHorizontal(true);
                Require(!menu.displayCar.GetComponent<SycloneBodyKitVisual>().IsWidebody, "Keyboard previews Factory.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<SycloneBodyKitVisual>().IsWidebody, "Cancel restores saved kit.");
                menu.OpenCustomize(); menu.customizeCategories[0].onClick.Invoke(); menu.ChooseLivery(3);
                Paint(menu.displayCar.GetComponent<SycloneBodyKitVisual>(), 3);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(), "opencode", "syclone-body-kit-menu.png"), true);
                GarageChoice.Equip(GarageCar.Syclone); SceneManager.LoadScene("Track");
            }
            else if (stage == 2) { Track(); GarageBodyKit.Save(GarageCar.Syclone, 0); SceneManager.LoadScene("Track"); }
            else if (stage == 3)
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.syclone.activeInHierarchy && !grid.syclone.GetComponent<SycloneBodyKitVisual>(), "Factory Track spawn.");
                GarageBodyKit.Save(GarageCar.Syclone, 1); SceneManager.LoadScene("Alpine Endless");
            }
            else { Track(); Finish(true, "PASS: Syclone body/ink/stance/exhaust round trip; solid closed wing supports; original lamps; eight paints; fixed graphite trim; independent saves; garage preview/cancel/apply/cards/keyboard; Factory/Widebody Track and Alpine Endless."); }
            stage++; frames = 0;
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void Track()
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.syclone.activeInHierarchy, "Syclone selected.");
        var visual = grid.syclone.GetComponent<SycloneBodyKitVisual>();
        Require(visual && visual.IsWidebody && visual.KitRoot.childCount == 14, "Saved kit on course.");
        Require(grid.syclone.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.syclone.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.syclone.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 2, "Driving, lamps and dual afterfire connected.");
        Paint(visual, 3);
    }

    private static void Paint(SycloneBodyKitVisual visual, int option)
    {
        var properties = new MaterialPropertyBlock();
        foreach (var r in visual.PaintRenderers)
        {
            r.GetPropertyBlock(properties, 0);
            Require(properties.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.Syclone, option), "Kit follows paint.");
            for (int i = 1; i < r.sharedMaterials.Length; i++)
            {
                r.GetPropertyBlock(properties, i);
                Require(properties.GetFloat(GarageLivery.Enabled) == 0, "Graphite/rubber/metal stay fixed.");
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
        File.WriteAllText("Library/SycloneBodyKitValidation.result", message);
        if (pass) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
