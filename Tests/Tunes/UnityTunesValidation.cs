using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run only in a disposable, silent batch-mode project.
public static class UnityTunesValidation
{
    private const string Running = "TunesValidation.Running";
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };
    private static readonly List<string> results = new();
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        try
        {
            PlayerSettings.companyName = "Chasing Horizon Tunes Validation";
            foreach (GarageCar car in Enum.GetValues(typeof(GarageCar)))
            {
                GarageTunes.Save(car, 0);
                GarageBodyKit.Save(car, 0);
                GarageWheels.Save(car, 0);
            }
            ValidateGeometry();
            SessionState.SetString(Running + ".Geometry", string.Join("\n", results));
            GarageChoice.Equip(GarageCar.RedCoupe);
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void ValidateGeometry()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        int combinations = 0, cars = 0;
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefab/Cars" })
            .Select(AssetDatabase.GUIDToAssetPath))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab.GetComponent<ArcadeCarController>()) continue;
            Require(Enum.TryParse<GarageCar>(prefab.name.Replace(" ", "").Replace("_", ""), true, out var type),
                "Recognized car prefab: " + prefab.name);
            var car = Object.Instantiate(prefab);
            var clean = Object.Instantiate(prefab);
            try
            {
                // Match the actual menu: showrooms retain meshes/physics
                // components but strip driving/effect behaviours.
                foreach (var behaviour in car.GetComponents<MonoBehaviour>().Reverse())
                    Object.DestroyImmediate(behaviour);
                foreach (var behaviour in clean.GetComponents<MonoBehaviour>().Reverse())
                    Object.DestroyImmediate(behaviour);
                car.transform.SetPositionAndRotation(new Vector3(2, 1, -3), Quaternion.Euler(0, 37, 0));
                clean.transform.SetPositionAndRotation(car.transform.position, car.transform.rotation);
                string physics = EditorJsonUtility.ToJson(car.GetComponent<Rigidbody>());
                int colliderCount = car.GetComponentsInChildren<Collider>(true).Length;
                Require(GarageTunes.Apply(car.transform, 0) && !car.GetComponent<CarTuneVisual>(), "Default allocates nothing.");
                for (int kit = 0; kit < GarageBodyKit.CountFor(type); kit++)
                {
                    Require(GarageBodyKit.Apply(clean.transform, type, kit), "Clean kit.");
                    // Subsequent kits are fitted while Drift is still selected.
                    Require(GarageBodyKit.Apply(car.transform, type, kit), "Tuned kit.");
                    GarageTunes.Apply(car.transform, 0);
                    foreach (string name in WheelNames)
                    {
                        var actual = car.transform.Find(name);
                        var expected = clean.transform.Find(name);
                        Require(Vector3.Distance(actual.localPosition, expected.localPosition) < .00001f &&
                            Quaternion.Angle(actual.localRotation, expected.localRotation) < .01f &&
                            Vector3.Distance(actual.localScale, expected.localScale) < .00001f,
                            type + ": kit fitting never captures a tilted mount.");
                    }
                    foreach (int rim in new[] { 0, 4, 8 })
                    {
                        Require(GarageWheels.Apply(car.transform, rim), "Rim fits.");
                        var positions = WheelNames.Select(n => car.transform.Find(n).localPosition).ToArray();
                        var rotations = WheelNames.Select(n => car.transform.Find(n).localRotation).ToArray();
                        var scales = WheelNames.Select(n => car.transform.Find(n).localScale).ToArray();
                        for (int repeat = 0; repeat < 8; repeat++)
                        {
                            Require(GarageTunes.Apply(car.transform, 1), "Drift applies.");
                            for (int i = 0; i < 4; i++)
                            {
                                var wheel = car.transform.Find(WheelNames[i]);
                                Quaternion delta = wheel.localRotation * Quaternion.Inverse(rotations[i]);
                                Require(Quaternion.Angle(delta, GarageTunes.WheelRotation(1, i)) < .02f,
                                    type + ": 10/8-degree inward camber, no accumulation.");
                                Require(wheel.localScale == scales[i], "Tire size unchanged.");
                            }
                            Require(GarageTunes.Apply(car.transform, 0), "Default restores.");
                            for (int i = 0; i < 4; i++)
                            {
                                var wheel = car.transform.Find(WheelNames[i]);
                                Require(Vector3.Distance(wheel.localPosition, positions[i]) < .00001f &&
                                    Quaternion.Angle(wheel.localRotation, rotations[i]) < .01f,
                                    "Default exactly restores the original wheel pose.");
                            }
                        }
                        combinations++;
                    }
                    GarageTunes.Apply(car.transform, 1);
                }
                GarageBodyKit.Apply(car.transform, type, 0);
                GarageBodyKit.Apply(clean.transform, type, 0);
                GarageTunes.Apply(car.transform, 0);
                for (int i = 0; i < 4; i++)
                    Require(Vector3.Distance(car.transform.Find(WheelNames[i]).localPosition,
                        clean.transform.Find(WheelNames[i]).localPosition) < .00001f, "Factory kit restore.");
                Require(colliderCount == car.GetComponentsInChildren<Collider>(true).Length &&
                    physics == EditorJsonUtility.ToJson(car.GetComponent<Rigidbody>()),
                    "No rigidbody or collider changes.");
                cars++;
            }
            finally { Object.DestroyImmediate(car); Object.DestroyImmediate(clean); }
        }
        Require(cars == Enum.GetValues(typeof(GarageCar)).Length, "Every car checked.");
        GarageTunes.Save(GarageCar.RedCoupe, 1);
        Require(GarageTunes.Get(GarageCar.RedCoupe) == 1 && GarageTunes.Get(GarageCar.Tofu86) == 0,
            "Independent per-car saving.");
        GarageTunes.Save(GarageCar.RedCoupe, -1);
        Require(GarageTunes.Get(GarageCar.RedCoupe) == 0 && GarageTunes.Clamp(99) == 1, "Clamped IDs.");
        results.Add($"{cars} cars / {combinations} kit-rim combinations: 10/8-degree mirrored camber, repeated switching, exact Default restore, body-kit compatibility, unchanged physics, independent saves.");
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        results.Add(SessionState.GetString(Running + ".Geometry", ""));
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void OnLog(string text, string stack, LogType type)
    {
        if (type == LogType.Exception && stack.Contains("UnityEditor.Search.SearchDatabase")) return;
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            Finish(false, text + "\n" + stack);
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > 240) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 25) return;
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                if (!menu) return;
                menu.OpenGarage();
                var types = (GarageCar[])Enum.GetValues(typeof(GarageCar));
                for (int i = 0; i < types.Length; i++)
                {
                    var type = types[i];
                    menu.PreviewGarageIndex(i);
                    menu.OpenCustomize();
                    Require(menu.customizeCategories.Length == 5 &&
                        menu.customizeCategories[MainMenuController.TunesCategory].name == "TUNES",
                        $"Tunes appended on car {i}; garage={menu.garagePanel.activeSelf}, customize={menu.customizePanel.activeSelf}, display={menu.displayCar}, categories=" +
                        string.Join(",", menu.customizeCategories.Select(b => b ? b.name : "null")));
                    menu.PreviewCategory(MainMenuController.TunesCategory);
                    menu.PreviewTune(1);
                    Require(!menu.customizeApply.interactable && GarageTunes.Get(type) == 0, "Locked preview.");
                    menu.ChooseCategory(MainMenuController.TunesCategory);
                    var options = menu.customizePanel.transform.Find("Tune Options").GetComponentsInChildren<Button>();
                    Require(options.Length == 2 && options[0].name == "DEFAULT" && options[1].name == "DRIFT TUNE",
                        "Two tune cards.");
                    Require(!menu.customizePrevious.gameObject.activeSelf && !menu.customizeNext.gameObject.activeSelf,
                        "No irrelevant color-palette arrows.");
                    menu.NavigateHorizontal(true);
                    Require(menu.displayCar.GetComponent<CarTuneVisual>().Option == 1 &&
                        GarageTunes.Get(type) == 0, "Horizontal preview does not save.");
                    menu.CloseCustomize();
                    Require(menu.displayCar.GetComponent<CarTuneVisual>().Option == 0, "Cancel restores saved tune.");
                    menu.OpenCustomize();
                    menu.ChooseCategory(MainMenuController.TunesCategory);
                    menu.MoveSelection(false);
                    Require(EventSystem.current.currentSelectedGameObject == options[1].gameObject &&
                        menu.displayCar.GetComponent<CarTuneVisual>().Option == 1, "Down previews Drift.");
                    menu.CycleFocus(1);
                    Require(EventSystem.current.currentSelectedGameObject == options[0].gameObject, "Tab wraps list.");
                    options[1].onClick.Invoke();
                    Require(GarageTunes.Get(type) == 1, "Click saves Drift.");
                    menu.PreviewTune(0);
                    menu.ApplyCustomize();
                    Require(GarageTunes.Get(type) == 0, "Apply saves Default.");
                    menu.ChooseTune(1);
                    menu.ChooseCategory(MainMenuController.BodyKitCategory);
                    menu.PreviewBodyKit(1);
                    Require(menu.displayCar.GetComponent<CarTuneVisual>().Option == 1, "Kit preserves selected tune.");
                    menu.ChooseCategory(MainMenuController.WheelsCategory);
                    menu.PreviewWheels(4);
                    Require(menu.displayCar.GetComponent<CarTuneVisual>().Option == 1, "Rims preserve tune.");
                    menu.ChooseCategory(MainMenuController.TunesCategory);
                    Require(menu.ReturnToCategories() && !menu.customizeApply.interactable, "Back locks submenu.");
                    menu.CloseCustomize();
                    Require(menu.displayCar.GetComponent<CarTuneVisual>().Option == 1, "Saved tune reloads.");
                }
                results.Add("Garage: all selectable cars, category lock, two cards, live previews, cancel/click/apply, keyboard/gamepad navigation, wrap, saved reload, body-kit/rim compatibility.");
                menu.PreviewGarageIndex(0);
                menu.OpenCustomize();
                menu.ChooseCategory(MainMenuController.TunesCategory);
                foreach (var sample in new[] { (0, "Default"), (1, "Drift") })
                {
                    menu.PreviewTune(sample.Item1);
                    MainMenuBuilder.CapturePreview();
                    File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                        "Tunes-" + sample.Item2 + ".png", true);
                }
                GarageChoice.Equip(GarageCar.RedCoupe);
                stage = 1; frames = 0;
                SceneManager.LoadScene("Track");
                return;
            }
            var alpine = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if (alpine && !alpine.StartupReady) return;
            var controller = Object.FindAnyObjectByType<ArcadeCarController>();
            if (!controller) return;
            Require(controller.VisualTune == 1, "Saved Drift loaded in " + SceneManager.GetActiveScene().name);
            ValidateRolling(controller);
            results.Add(SceneManager.GetActiveScene().name + ": saved Drift loads; camber remains steady through steering/spin; Default restores; physical wheel geometry unchanged.");
            if (stage == 1) { stage = 2; frames = 0; SceneManager.LoadScene("Alpine Endless"); }
            else if (stage == 2) { stage = 3; frames = 0; SceneManager.LoadScene("Touge Downhill"); }
            else Finish(true, "");
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void ValidateRolling(ArcadeCarController controller)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var wheels = (Array)typeof(ArcadeCarController).GetField("wheels", flags).GetValue(controller);
        var render = typeof(ArcadeCarController).GetMethod("UpdateWheelVisuals", flags);
        string handling = EditorJsonUtility.ToJson(controller);
        bool enabled = controller.enabled;
        controller.enabled = false;
        GarageTunes.Apply(controller.transform, 0);
        Require(controller.VisualTune == 0 && !controller.GetComponent<CarTuneVisual>(),
            "Temporarily disabled drivers still use render-only tuning, not showroom transforms.");
        GarageTunes.Apply(controller.transform, 1);
        controller.enabled = enabled;
        var geometry = new List<(object wheel, float radius, Vector3 mount)>();
        for (int i = 0; i < 4; i++)
        {
            object wheel = wheels.GetValue(i);
            Type t = wheel.GetType();
            geometry.Add((wheel, (float)t.GetField("radius").GetValue(wheel),
                (Vector3)t.GetField("localMount").GetValue(wheel)));
        }
        foreach (int option in new[] { 0, 1, 0, 1 })
        {
            GarageTunes.Apply(controller.transform, option);
            foreach (float spin in new[] { 0f, 90f, 180f, 270f, 359f })
            {
                for (int i = 0; i < 4; i++)
                {
                    object wheel = wheels.GetValue(i);
                    Type t = wheel.GetType();
                    t.GetField("spinAngle").SetValue(wheel, spin);
                    t.GetField("lastSpinStep").SetValue(wheel, 0f);
                    t.GetField("steer").SetValue(wheel, i < 2 ? 23f : 0f);
                    t.GetField("previousSteer").SetValue(wheel, i < 2 ? 23f : 0f);
                }
                render.Invoke(controller, new object[] { .02f, 1f });
                for (int i = 0; i < 4; i++)
                {
                    object wheel = wheels.GetValue(i);
                    Type t = wheel.GetType();
                    var visual = (Transform)t.GetField("visual").GetValue(wheel);
                    var model = (Quaternion)t.GetField("modelRotation").GetValue(wheel);
                    var axis = (Vector3)t.GetField("localSpinAxis").GetValue(wheel);
                    Quaternion expected = controller.transform.rotation * Quaternion.Euler(0, i < 2 ? 23 : 0, 0)
                        * GarageTunes.WheelRotation(option, i) * model * Quaternion.AngleAxis(spin, axis);
                    // Compare basis vectors: acos(dot(q,q)) can report a small
                    // nonzero angle for identical single-precision rotations.
                    Require((visual.rotation * Vector3.up - expected * Vector3.up).sqrMagnitude < 1e-8f &&
                        (visual.rotation * Vector3.right - expected * Vector3.right).sqrMagnitude < 1e-8f,
                        $"Camber composed before rolling: {SceneManager.GetActiveScene().name}, wheel {i}, tune {option}, spin {spin}.");
                    Require((float)t.GetField("radius").GetValue(wheel) == geometry[i].radius &&
                        (Vector3)t.GetField("localMount").GetValue(wheel) == geometry[i].mount,
                        "Physical radius/mount unchanged.");
                }
            }
        }
        Require(handling == EditorJsonUtility.ToJson(controller), "Handling settings unchanged.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Finish(bool success, string error)
    {
        SessionState.SetBool(Running, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        File.WriteAllText("TunesValidation.result", (success ? "PASS\n" : "FAIL\n") + string.Join("\n", results) + "\n" + error);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
