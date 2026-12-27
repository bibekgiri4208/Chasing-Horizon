using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Run only in a silent disposable project. Exercises real Play Mode activation callbacks.
public static class UnityEngineShowcaseLifecycleValidation
{
    private const string Running = "EngineShowcaseLifecycle.Running";
    private static MainMenuController menu;
    private static Transform car;
    private static CarEngineShowcase showcase;
    private static Dictionary<MeshFilter, Mesh> originals;
    private static readonly List<string> Results = new();
    private static readonly GarageCar[] Types = (GarageCar[])Enum.GetValues(typeof(GarageCar));
    private static int carIndex, kit, stage, waitFrames, combinations;
    private static bool finished;
    private static double started;
    private static AsyncOperation unloading;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Engine Lifecycle Validation";
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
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
        if (EditorApplication.timeSinceStartup - started > 180) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++waitFrames < 4) return;
        try
        {
            if (!menu)
            {
                menu = Object.FindAnyObjectByType<MainMenuController>();
                if (!menu) return;
                menu.OpenGarage();
            }
            if (stage == 3)
            {
                if (!unloading.isDone) return;
                Require(!car, "Scene unload destroys the open showcase.");
                Require(!Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Any(t => t.name.StartsWith("Retired Showroom") || t.name == "Retired Sealed engine compartment"),
                    "No retired geometry leaks after deferred destruction.");
                Results.Add("PASS: scene unload with an open Skyline hood cleans up without activation/reparenting errors.");
                Finish(true, "All engine-showcase lifecycle checks passed.");
                return;
            }
            if (stage == 0)
            {
                if (carIndex >= Types.Length)
                {
                    Results.Add("PASS: " + combinations + " car/body-kit combinations across all " + Types.Length + " cars: " +
                        "parent deactivation, reactivation while closed, component disable, same-frame reopen/close, " +
                        "ancestor deactivation, exact stock-mesh restoration and no duplicate active engine bays.");
                    PrepareUnload();
                    return;
                }
                GarageCar type = Types[carIndex];
                menu.PreviewGarageIndex(carIndex);
                car = menu.displayCar;
                Require(GarageBodyKit.Apply(car, type, kit), "Apply kit for " + type + "/" + kit);
                originals = car.GetComponentsInChildren<MeshFilter>(false).ToDictionary(f => f, f => f.sharedMesh);
                showcase = car.GetComponent<CarEngineShowcase>();
                if (!showcase) showcase = car.gameObject.AddComponent<CarEngineShowcase>();
                showcase.Open(type, kit, GarageEngines.Turbo);
                Require(showcase.IsOpen && originals.Any(p => p.Key.sharedMesh != p.Value), "Hood really opens.");
                car.gameObject.SetActive(false); // The user's failing callback path.
                CheckRestored();
                stage = 1;
                waitFrames = 0;
                return;
            }
            if (stage == 1)
            {
                car.gameObject.SetActive(true);
                stage = 2;
                waitFrames = 0;
                return; // Allow Update to run without an open definition after reactivation.
            }
            GarageCar current = Types[carIndex];
            CheckRestored();
            showcase.Open(current, kit, GarageEngines.Default);
            CheckSingleBay();
            showcase.enabled = false;
            CheckRestored();
            showcase.Open(current, kit, GarageEngines.Turbo);
            CheckSingleBay();
            showcase.Close();
            CheckRestored();
            showcase.Open(current, kit, GarageEngines.Default);
            CheckSingleBay();
            Transform previousParent = car.parent;
            var ancestor = new GameObject("Engine showcase deactivation test");
            car.SetParent(ancestor.transform, true);
            ancestor.SetActive(false);
            CheckRestored();
            ancestor.SetActive(true);
            car.SetParent(previousParent, true);
            Object.Destroy(ancestor);
            combinations++;
            kit++;
            if (kit >= GarageBodyKit.CountFor(current)) { kit = 0; carIndex++; }
            stage = 0;
            waitFrames = 0;
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void CheckRestored()
    {
        Require(!showcase.IsOpen, "The hood is closed after cleanup.");
        Require(originals.All(p => p.Key && p.Key.sharedMesh == p.Value), "All original body/ink meshes restore immediately.");
        Require(!car.Find("Showroom hood hinge") && !car.Find("Showroom engine bay") &&
            !car.Find("Sealed engine compartment"), "Retired roots cannot shadow a same-frame replacement.");
    }

    private static void CheckSingleBay()
    {
        Require(showcase.IsOpen, "Same-frame reopen succeeds.");
        var bay = car.Find("Showroom engine bay");
        Require(bay && bay.gameObject.activeInHierarchy, "Transform.Find returns the new active bay.");
        Require(car.GetComponentsInChildren<Transform>(true).Count(t =>
            t.name == "Showroom engine bay" && t.gameObject.activeSelf) == 1, "Exactly one current engine bay.");
    }

    private static void PrepareUnload()
    {
        menu.PreviewGarageIndex((int)GarageCar.Skyline);
        car = menu.displayCar;
        Require(GarageBodyKit.Apply(car, GarageCar.Skyline, GarageBodyKit.Factory), "Factory Skyline for unload.");
        showcase = car.GetComponent<CarEngineShowcase>();
        showcase.Open(GarageCar.Skyline, GarageBodyKit.Factory, GarageEngines.Default);
        Scene scene = SceneManager.CreateScene("Engine showcase unload validation");
        car.SetParent(null, true); // Outside activation callbacks; scene moves require a root.
        SceneManager.MoveGameObjectToScene(car.gameObject, scene);
        menu.PreviewGarageIndex((int)GarageCar.RedCoupe);
        // Reopen after ShowCar deactivated it, so scene unload itself closes a live hood.
        car.gameObject.SetActive(true);
        showcase.Open(GarageCar.Skyline, GarageBodyKit.Factory, GarageEngines.Default);
        unloading = SceneManager.UnloadSceneAsync(scene);
        stage = 3;
        waitFrames = 0;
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
        Results.Add((success ? "PASS: " : "FAIL: ") + message);
        File.WriteAllLines("EngineShowcaseLifecycle.result", Results);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
