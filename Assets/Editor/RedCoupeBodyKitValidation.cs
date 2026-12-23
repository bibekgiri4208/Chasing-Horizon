using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Isolated batch-mode integration test; does not save scenes or vehicle prefabs.
public static class RedCoupeBodyKitValidation
{
    private const string Key = "ChasingHorizon.BodyKitValidation";
    private static int stage, frames;
    private static double started;
    private static Mesh stockMesh;

    public static void Run()
    {
        if (!Application.isBatchMode || !File.Exists("RedCoupeValidation.disposable"))
            throw new InvalidOperationException("Use a disposable project copy containing RedCoupeValidation.disposable.");
        PlayerSettings.companyName = "Chasing Horizon Body Kit Validation";
        RedCoupeDriftKingAuthoring.ValidateSavedKit();
        ValidateRoundTrip();
        GarageChoice.Equip(GarageCar.RedCoupe);
        GarageBodyKit.Save(GarageCar.RedCoupe, GarageBodyKit.Factory);
        GarageLivery.Save(GarageCar.RedCoupe, GarageLivery.Factory);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Key, false)) return;
        AudioListener.pause = true;
        AudioListener.volume = 0;
        stage = frames = 0;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void ValidateRoundTrip()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
        var car = Object.Instantiate(asset);
        try
        {
            var body = car.transform.Find("Car body").GetComponent<MeshFilter>();
            stockMesh = body.sharedMesh;
            var originalWheels = new[] { "FL", "FR", "RL", "RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = originalWheels.Select(w => w.localPosition).ToArray();
            var scales = originalWheels.Select(w => w.localScale).ToArray();
            var afterfire = car.GetComponent<ExhaustAfterfire>();
            var outlets = afterfire.GetOutletPositions();
            var controller = car.GetComponent<ArcadeCarController>();
            Require(GarageBodyKit.Apply(car.transform, GarageCar.RedCoupe, 1), "Widebody can be fitted");
            var visual = car.GetComponent<RedCoupeBodyKitVisual>();
            Require(visual && visual.IsWidebody && visual.KitRoot.childCount == 13, "All 13 baked parts are instantiated");
            Require(body.sharedMesh != stockMesh && afterfire.GetOutletPositions().Length == 4, "Shell and quad outlets change together");
            Require(car.GetComponent<ArcadeCarController>() == controller, "Original driving component is retained");
            var sceneInk = car.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Toon Panel Lines").ToArray();
            Require(sceneInk.Any(f => f.sharedMesh.name == "Retained original panel ink 1"), "Body ink follows the replacement shell");
            GarageLivery.Apply(car.transform, GarageCar.RedCoupe, 4);
            ValidatePaint(visual, 4);
            var instance = visual.KitRoot;
            GarageBodyKit.Apply(car.transform, GarageCar.RedCoupe, 1);
            Require(visual.KitRoot == instance, "Repeated application never duplicates the kit");
            var rivetedBody = body.sharedMesh;
            Require(GarageBodyKit.Apply(car.transform, GarageCar.RedCoupe, 2), "Drift King fits");
            var driftKing = visual.KitRoot;
            Require(visual.IsDriftKing && driftKing != instance && !instance.gameObject.activeSelf &&
                driftKing.childCount == RedCoupeDriftKingAuthoring.PartCount && body.sharedMesh != rivetedBody,
                "Drift King is a separate fitted shell and assembly");
            for (int i = 0; i < 4; i++)
            {
                var sourceWheel = asset.transform.Find(originalWheels[i].name);
                Require(originalWheels[i].localScale == scales[i] &&
                    originalWheels[i].GetComponent<MeshFilter>().sharedMesh == sourceWheel.GetComponent<MeshFilter>().sharedMesh &&
                    originalWheels[i].GetComponent<Renderer>().sharedMaterials.SequenceEqual(sourceWheel.GetComponent<Renderer>().sharedMaterials),
                    "Default wheel meshes, scale and materials are retained");
            }
            for (int paint = 0; paint < GarageLivery.Count; paint++)
            {
                GarageLivery.Apply(car.transform, GarageCar.RedCoupe, paint);
                ValidatePaint(visual, paint);
            }
            var hood = driftKing.Find("Drift King Twin Vent Hood").GetComponent<MeshFilter>();
            var closed = hood.sharedMesh;
            var engine = car.AddComponent<CarEngineShowcase>();
            engine.Open(GarageCar.RedCoupe, 2, 0);
            Require(engine.IsOpen && hood.sharedMesh != closed, "Drift King has its own opening showroom hood");
            engine.Close();
            Require(hood.sharedMesh == closed, "Showroom restores the fitted hood");
            GarageBodyKit.Apply(car.transform, GarageCar.RedCoupe, 1);
            Require(visual.IsWidebody && visual.KitRoot == instance && body.sharedMesh == rivetedBody &&
                !driftKing.gameObject.activeSelf, "Riveted Widebody remains independently selectable");
            GarageBodyKit.Apply(car.transform, GarageCar.RedCoupe, 2);
            Require(visual.KitRoot == driftKing, "Reuses Drift King on repeated changes");
            GarageBodyKit.Apply(car.transform, GarageCar.RedCoupe, 0);
            Require(body.sharedMesh == stockMesh && !visual.KitRoot.gameObject.activeSelf &&
                !driftKing.gameObject.activeSelf, "Factory restores the exact original body");
            Require(afterfire.GetOutletPositions().SequenceEqual(outlets), "Factory restores original exhaust emitters");
            for (int i = 0; i < 4; i++)
                Require(originalWheels[i].localPosition == positions[i] && originalWheels[i].localScale == scales[i],
                    "Factory restores original wheel transforms");
            GarageLivery.Save(GarageCar.RedCoupe, 4);
            GarageBodyKit.Save(GarageCar.RedCoupe, 1);
            Require(GarageLivery.Get(GarageCar.RedCoupe) == 4 && GarageBodyKit.Get(GarageCar.RedCoupe) == 1,
                "Paint and body kit are saved independently");
            GarageBodyKit.Save(GarageCar.LancerEvo, 0);
            Require(GarageBodyKit.Supports(GarageCar.LancerEvo) && GarageBodyKit.Get(GarageCar.LancerEvo) == 0 &&
                GarageBodyKit.Get(GarageCar.RedCoupe) == 1, "Evo and coupe kit saves are independent");
        }
        finally { Object.DestroyImmediate(car); }
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > 120) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 20) return;
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                Require(menu, "Main menu loaded");
                menu.OpenGarage();
                menu.PreviewGarageIndex(0);
                menu.OpenCustomize();
                Require(menu.customizeCategories.Length > MainMenuController.BodyKitCategory, "Body Kit category exists");
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizeHeading.text == "BODY KIT" && menu.customizeApply.interactable,
                    "Red Coupe Body Kit submenu is available");
                menu.PreviewBodyKit(1);
                Require(GarageBodyKit.Get(GarageCar.RedCoupe) == 0, "Preview does not save");
                Require(menu.displayCar.GetComponent<RedCoupeBodyKitVisual>().IsWidebody, "Garage shows the real kit");
                menu.CloseCustomize();
                Require(!menu.displayCar.GetComponent<RedCoupeBodyKitVisual>().IsWidebody, "Back cancels an unapplied kit preview");
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1);
                menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.RedCoupe) == 1 && menu.customizeOption.text.EndsWith("APPLIED"),
                    "Apply equips and saves the kit");
                var options = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                Require(options.Length == 3 && options[1].GetComponentInChildren<TMPro.TMP_Text>().text == "RIVETED WIDEBODY" &&
                    options[2].GetComponentInChildren<TMPro.TMP_Text>().text == "DRIFT KING", "Three separately labeled kit cards");
                MainMenuValidation.ValidateBodyKitLayout(menu);
                options[0].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.RedCoupe) == 0, "Factory card equips immediately");
                options[1].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.RedCoupe) == 1, "Widebody card equips immediately");
                menu.customizeCategories[0].onClick.Invoke();
                menu.ChooseLivery(4);
                ValidatePaint(menu.displayCar.GetComponent<RedCoupeBodyKitVisual>(), 4);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.NavigateHorizontal(true);
                Require(GarageBodyKit.Get(GarageCar.RedCoupe) == 1 &&
                    menu.displayCar.GetComponent<RedCoupeBodyKitVisual>().IsDriftKing,
                    "Keyboard/gamepad arrows preview Drift King without saving");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<RedCoupeBodyKitVisual>().IsWidebody, "Saved widebody is restored after cancel");
                menu.PreviewGarageIndex(4);
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1);
                Require(menu.customizeApply.interactable && menu.displayCar.GetComponent<LancerEvoBodyKitVisual>().IsWidebody &&
                    !menu.displayCar.GetComponent<RedCoupeBodyKitVisual>(), "Evo exposes its own kit, not the coupe kit");
                menu.CloseCustomize();
                menu.PreviewGarageIndex(0);
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.ReturnToCategories() && !menu.customizeApply.interactable, "Body kit obeys submenu locking");
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                options[2].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.RedCoupe) == 2 &&
                    menu.displayCar.GetComponent<RedCoupeBodyKitVisual>().IsDriftKing, "Drift King card saves");
                menu.NavigateHorizontal(true);
                Require(menu.displayCar.GetComponent<RedCoupeBodyKitVisual>().Option == 0, "Third card wraps to Factory");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<RedCoupeBodyKitVisual>().IsDriftKing, "Cancel restores Drift King");
                menu.OpenCustomize();
                menu.customizeCategories[0].onClick.Invoke();
                menu.ChooseLivery(0);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(2); menu.ApplyCustomize();
                Require(menu.customizeOption.text == "DRIFT KING APPLIED", "Correct garage confirmation");
                stage = 1; frames = 0;
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                    "Library/RedCoupeDriftKingMenu.png", true);
                GarageChoice.Equip(GarageCar.RedCoupe);
                SceneManager.LoadScene("Track");
                stage = 2; frames = 0;
            }
            else if (stage == 2)
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid && grid.redCoupe.activeInHierarchy, "Red Coupe is selected on track");
                var visual = grid.redCoupe.GetComponent<RedCoupeBodyKitVisual>();
                Require(visual && visual.IsDriftKing && visual.KitRoot.childCount == RedCoupeDriftKingAuthoring.PartCount,
                    "Equipped Drift King survives scene loading");
                Require(grid.redCoupe.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
                    grid.redCoupe.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 4,
                    "Gameplay controller and quad afterfire remain connected");
                ValidatePaint(visual, 0);
                GarageBodyKit.Save(GarageCar.RedCoupe, 0);
                SceneManager.LoadScene("Track");
                stage = 3; frames = 0;
            }
            else if (stage == 3)
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid && !grid.redCoupe.GetComponent<RedCoupeBodyKitVisual>(), "Factory starts without spawning kit geometry");
                Require(grid.redCoupe.transform.Find("Car body").GetComponent<MeshFilter>().sharedMesh ==
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab")
                        .transform.Find("Car body").GetComponent<MeshFilter>().sharedMesh,
                    "Factory gameplay uses the untouched original mesh");
                GarageBodyKit.Save(GarageCar.RedCoupe, 2);
                SceneManager.LoadScene("Alpine Endless");
                stage = 4; frames = 0;
            }
            else
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid && grid.redCoupe.activeInHierarchy &&
                    grid.redCoupe.GetComponent<RedCoupeBodyKitVisual>().IsDriftKing,
                    "Saved Drift King is fitted on Alpine Endless");
                ValidatePaint(grid.redCoupe.GetComponent<RedCoupeBodyKitVisual>(), 0);
                Finish(true, "PASS: separate Factory/Riveted Widebody/Drift King; saved choice; garage preview/apply/cancel, cards and keyboard; all eight paints; default wheel art and scale; showroom hood; controller, outlets, Track reload and Alpine Endless.");
            }
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void ValidatePaint(RedCoupeBodyKitVisual visual, int option)
    {
        var properties = new MaterialPropertyBlock();
        foreach (var renderer in visual.PaintRenderers)
        {
            renderer.GetPropertyBlock(properties, 0);
            Require(properties.GetFloat(GarageLivery.Enabled) == (option == 0 ? 0 : 1) &&
                properties.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.RedCoupe, option),
                "Every kit paint submesh follows the selected paint");
            renderer.GetPropertyBlock(properties, 4);
            Require(properties.GetFloat(GarageLivery.Enabled) == 0, "Dark intake/exhaust swatches are not repainted");
        }
    }

    private static void OnLog(string message, string trace, LogType type)
    {
        if (message.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) && trace.Contains("UnityEditor.Search")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Finish(false, message + "\n" + trace);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish(bool pass, string message)
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        File.WriteAllText("Library/RedCoupeBodyKitValidation.result", message);
        if (pass) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
