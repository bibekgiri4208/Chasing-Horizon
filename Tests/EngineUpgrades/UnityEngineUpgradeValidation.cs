using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Run only in the disposable, audio-disabled project prepared by RunValidation.
public static class UnityEngineUpgradeValidation
{
    private const string Running = "EngineUpgradeValidation.Running";
    private static double started;
    private static int frame, stage;
    private static bool finished;
    private static readonly List<string> results = new();

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode editor.");
        try
        {
            PlayerSettings.companyName = "Chasing Horizon Engine Validation";
            EngineUpgradeAuthoring.RefreshMenu();
            foreach (GarageCar car in Enum.GetValues(typeof(GarageCar)))
            {
                GarageEngines.Save(car, 0);
                GarageBodyKit.Save(car, 0);
            }
            GarageChoice.Equip(GarageCar.RedCoupe);
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void OnLog(string text, string stack, LogType type)
    {
        if (type == LogType.Exception && stack.Contains("UnityEditor.Search.SearchDatabase")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            Finish(false, text + "\n" + stack);
    }

    private static void Tick()
    {
        if (finished) return;
        if (EditorApplication.timeSinceStartup - started > 300) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frame < 30) return;
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                Require(menu && menu.upgradePanel && !menu.upgradePanel.activeSelf, "Upgrade starts hidden.");
                menu.OpenGarage();
                var customize = (RectTransform)menu.garageCustomize.transform;
                var upgrade = (RectTransform)menu.garageUpgrade.transform;
                Require(upgrade.anchoredPosition.y + upgrade.rect.height < customize.anchoredPosition.y,
                    "Upgrade fits below Customize.");
                menu.MoveSelection(true);
                Require(EventSystem.current.currentSelectedGameObject == menu.garageUpgrade.gameObject,
                    "Use Car navigates up to Upgrade.");
                Capture("Engine-Garage");
                int combinations = 0;
                for (int i = 0; i < 11; i++)
                {
                    GarageCar type = (GarageCar)i;
                    menu.PreviewGarageIndex(i);
                    foreach (int kit in Enumerable.Range(0, GarageBodyKit.CountFor(type)))
                    {
                        GarageBodyKit.Save(type, kit);
                        menu.CloseCustomize();
                        // Reload the selected car's saved kit using the garage.
                        menu.Back();
                        menu.OpenGarage();
                        menu.PreviewGarageIndex(i);
                        menu.OpenUpgrade();
                        Require(menu.upgradePanel.activeSelf && !menu.garagePanel.activeSelf &&
                            menu.engineOptions.Length == 2 && !menu.upgradeApply.interactable,
                            "Engine category initially locked: " + type);
                        menu.PreviewEngine(1);
                        Require(GarageEngines.Get(type) == 0, "Locked preview never saves.");
                        var filters = menu.displayCar.GetComponentsInChildren<MeshFilter>(false);
                        var meshes = filters.ToDictionary(f => f, f => f.sharedMesh);
                        int colliders = menu.displayCar.GetComponentsInChildren<Collider>(true).Length;
                        menu.upgradeEngine.onClick.Invoke();
                        var showcase = menu.displayCar.GetComponent<CarEngineShowcase>();
                        Require(showcase && showcase.IsOpen && menu.upgradeApply.interactable,
                            "Engine opens hood for " + type + "/" + kit);
                        Require(meshes.Any(p => p.Key.sharedMesh != p.Value), "Body really opens; not an overlay.");
                        foreach (string wheel in new[] { "FL", "FR", "RL", "RR" })
                        {
                            var mount = menu.displayCar.Find(wheel);
                            Require(meshes.Where(p => p.Key.transform == mount || p.Key.transform.IsChildOf(mount))
                                .All(p => p.Key.sharedMesh == p.Value), "Opening hood leaves wheels unchanged.");
                        }
                        var model = menu.displayCar.Find("Showroom engine bay");
                        Require(model && model.Find("Default engine").gameObject.activeSelf &&
                            !model.Find("Turbo engine").gameObject.activeSelf, "Default engine visible.");
                        EngineVisualAssertions.Compartment(menu.displayCar, type, kit);
                        EngineVisualAssertions.ReferenceTurbo(menu.displayCar);
                        Require(colliders == menu.displayCar.GetComponentsInChildren<Collider>(true).Length,
                            "Engine models have no physics.");
                        menu.NavigateHorizontal(true);
                        Require(model.Find("Turbo engine").gameObject.activeSelf && GarageEngines.Get(type) == 0,
                            "Turbo previews without saving.");
                        menu.CloseUpgrade();
                        Require(meshes.All(p => p.Key.sharedMesh == p.Value), "Closing exactly restores body and ink.");
                        menu.OpenUpgrade();
                        menu.OpenEngineCategory();
                        menu.MoveSelection(false);
                        Require(EventSystem.current.currentSelectedGameObject == menu.engineOptions[1].gameObject,
                            "Keyboard/gamepad reaches Turbo.");
                        menu.upgradeApply.onClick.Invoke();
                        Require(GarageEngines.Get(type) == 1, "Equip persists Turbo.");
                        menu.PreviewEngine(0);
                        menu.ReturnToUpgradeCategories();
                        Require(!menu.upgradeApply.interactable && !showcase.IsOpen &&
                            GarageEngines.Get(type) == 1, "Category Back closes hood and cancels preview.");
                        menu.OpenEngineCategory();
                        Require(menu.displayCar.Find("Showroom engine bay/Turbo engine").gameObject.activeSelf,
                            "Reentering restores saved Turbo.");
                        menu.ChooseEngine(0);
                        Require(GarageEngines.Get(type) == 0, "Click equips Default.");
                        menu.CloseUpgrade();
                        combinations++;
                    }
                }
                results.Add($"PASS: all 11 cars / {combinations} body-kit combinations: cut hood/body/ink, " +
                    "both 3D engines, no added colliders, exact close restore, lock/preview/cancel/equip/click, saved reload.");
                results.Add("PASS: per-car fitted opaque compartment; 121 floor rays and 16 side/underside rays per kit; reference inline-six turbo hardware and round compressor proportions.");
                GarageEngines.Save(GarageCar.RedCoupe, 1);
                Require(GarageEngines.Get(GarageCar.Tofu86) == 0, "Saves are per car.");
                Require(GarageEngines.Clamp(-1) == 0 && GarageEngines.Clamp(99) == 1, "Stable clamped IDs.");
                GarageBodyKit.Save(GarageCar.RedCoupe, 0);
                GarageChoice.Equip(GarageCar.RedCoupe);
                menu.Back(); menu.OpenGarage(); menu.PreviewGarageIndex(0);
                menu.OpenUpgrade(); menu.OpenEngineCategory(); menu.PreviewEngine(0);
                EventSystem.current.SetSelectedGameObject(menu.engineOptions[0].gameObject);
                stage = 1; frame = 0;
                return;
            }
            if (stage == 1 || stage == 2)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                var hinge = menu.displayCar.Find("Showroom hood hinge");
                Require(hinge && Quaternion.Angle(hinge.localRotation, Quaternion.identity) > 60,
                    "Hood animates open.");
                Capture(stage == 1 ? "Engine-Default" : "Engine-Turbo");
                if (stage == 1)
                {
                    menu.PreviewEngine(1);
                    EventSystem.current.SetSelectedGameObject(menu.engineOptions[1].gameObject);
                    stage = 2; frame = 0; return;
                }
                menu.CloseUpgrade();
                menu.OpenCustomize(); menu.ChooseCategory(0); menu.PreviewLivery(3); menu.CloseCustomize();
                results.Add("PASS: open animation, camera framing, Default/Turbo screenshots; Customize remains usable.");
                stage = 3; frame = 0;
                SceneManager.LoadScene("Track");
                return;
            }
            var course = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            var desert = Object.FindAnyObjectByType<DesertDuneEndless>();
            if ((course && !course.StartupReady) || (desert && !desert.StartupReady)) return;
            var selection = Object.FindAnyObjectByType<TrackCarSelection>();
            if (!selection) return;
            var driver = selection.redCoupe.GetComponent<ArcadeCarController>();
            Require(driver && driver.gameObject.activeInHierarchy && driver.EngineUpgrade == 1 &&
                Mathf.Approximately(driver.EnginePowerMultiplier, 1.12f), "Saved Turbo applies to driving controller.");
            Require(!driver.GetComponent<CarEngineShowcase>() && !driver.transform.Find("Showroom engine bay"),
                "Showroom geometry never reaches driving cars.");
            string scene = SceneManager.GetActiveScene().name;
            results.Add("PASS: " + scene + " loads saved Turbo; driving model stays closed.");
            if (stage == 3) { stage = 4; frame = 0; SceneManager.LoadScene("Alpine Endless"); }
            else if (stage == 4) { stage = 5; frame = 0; SceneManager.LoadScene("Desert Dune"); }
            else if (stage == 5) { stage = 6; frame = 0; SceneManager.LoadScene("Touge Downhill"); }
            else Finish(true, "");
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void Capture(string name)
    {
        MainMenuBuilder.CapturePreview();
        File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"), name + ".png", true);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish(bool success, string message)
    {
        if (finished) return;
        finished = true;
        SessionState.SetBool(Running, false);
        File.WriteAllText("EngineUpgradeValidation.result",
            string.Join("\n", results) + "\n" + (success ? "PASS" : "FAIL") + "\n" + message);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
