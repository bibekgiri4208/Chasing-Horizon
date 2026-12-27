using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Copy into Assets/Editor in a disposable project; run without -quit.
public static class UnityCarRosterValidation
{
    private const string Running = "CarRosterValidation.Running";
    private static readonly GarageCar[] Types = (GarageCar[])Enum.GetValues(typeof(GarageCar));
    private static readonly string[] Fields = { "redCoupe", "tofu86", "bmwM3", "roadster",
        "lancerEvo", "skyline", "syclone", "peugeot", "porsche911", "dodgeViper" };
    private static readonly string[] Maps = { "Track", "Alpine Endless", "Touge Downhill" };
    private static readonly List<string> Results = new();
    private static int frames;
    private static double began;

    public static void Run()
    {
        try
        {
            Require(Application.isBatchMode, "Use a disposable batch project.");
            PlayerSettings.companyName = "Chasing Horizon Car Roster Validation";
            Require(Types.Length == 10 && !Enum.IsDefined(typeof(GarageCar), 8), "Ten-car roster, retired slot excluded.");
            Require((int)GarageCar.Porsche911 == 9 && (int)GarageCar.DodgeViper == 10, "Serialized IDs preserved.");
            PlayerPrefs.SetString("Garage.SelectedCar", "retired-car");
            Require(GarageChoice.Selected == GarageCar.RedCoupe, "Unknown saved selection falls back safely.");
            foreach (var type in Types)
            {
                GarageChoice.Equip(type);
                Require(GarageChoice.Selected == type, "Selection round trip: " + type);
                for (int kit = 0; kit < GarageBodyKit.CountFor(type); kit++)
                {
                    var bay = Resources.Load<EngineBayDefinition>("Garage/Engines/" + type + "-" + kit);
                    Require(bay && bay.car == type, "Engine-bay serialized car ID: " + type + "/" + kit);
                }
            }
            Results.Add("PASS: ten selectable cars; stable IDs, saved selection, fallback and engine-bay definitions.");
            foreach (string map in Maps)
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + map + ".unity");
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid, map + " has a selection component.");
                var serialized = new SerializedObject(grid);
                var cars = Fields.Select(f => serialized.FindProperty(f).objectReferenceValue as GameObject).ToArray();
                Require(cars.All(c => c) && cars.Distinct().Count() == 10, map + ": ten valid distinct car references.");
                Require(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>(true)).Count() == 10,
                    map + ": exactly ten driving cars.");
                foreach (var car in cars)
                    Require(PrefabUtility.GetPrefabInstanceStatus(car) != PrefabInstanceStatus.MissingAsset,
                        map + ": valid prefab for " + car.name);
                Results.Add("PASS: " + map + ": exactly ten cars, valid selection bindings and prefab references.");
            }
            GarageChoice.Equip(GarageCar.Porsche911);
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            File.WriteAllLines("CarRosterValidation.result", Results);
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        frames = 0;
        began = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - began > 120) throw new TimeoutException("Garage did not start.");
            if (!EditorApplication.isPlaying || ++frames < 30) return;
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            Require(menu, "Main menu exists.");
            menu.Play();
            var modeNames = menu.gameModePanel.GetComponentsInChildren<UnityEngine.UI.Button>().Select(b => b.name).ToArray();
            var dragRace = menu.gameModePanel.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b => b.name == "Drag Race");
            Require(modeNames.Length == 5 && modeNames.Contains(menu.alpineButton.name) &&
                modeNames.Contains(menu.tougeButton.name) && modeNames.Contains(menu.trainingButton.name) &&
                modeNames.Contains(menu.gameModeBack.name), "Exactly four playable map choices and Back.");
            Require(menu.tougeButton.navigation.selectOnDown == dragRace &&
                dragRace.navigation.selectOnDown == menu.trainingButton, "Continuous course navigation.");
            Require(UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings == 5,
                "Only the menu and four playable maps remain in build settings.");
            menu.Back();
            menu.OpenGarage();
            Require(menu.garageSlider.maxValue == 9 && menu.garageSlider.value == 8 &&
                menu.displayCar == menu.porsche911Showcase, "Saved stable ID maps to contiguous garage index.");
            var showcases = new[] { menu.redShowcase, menu.tofuShowcase, menu.bmwShowcase, menu.roadsterShowcase,
                menu.lancerShowcase, menu.skylineShowcase, menu.sycloneShowcase, menu.peugeotShowcase,
                menu.porsche911Showcase, menu.dodgeViperShowcase };
            var seen = new HashSet<Transform>();
            for (int i = 0; i < Types.Length; i++)
            {
                menu.PreviewGarageIndex(i);
                Require(menu.displayCar && seen.Add(menu.displayCar), "Unique preview at garage index " + i);
                Require(menu.displayCar == showcases[i], "Correct garage order at " + i);
            }
            menu.garageNext.onClick.Invoke();
            Require(menu.garageSlider.value == 0 && menu.displayCar == menu.redShowcase, "Next wraps after the tenth car.");
            menu.garagePrevious.onClick.Invoke();
            Require(menu.garageSlider.value == 9 && menu.displayCar == menu.dodgeViperShowcase, "Previous wraps to the tenth car.");
            Finish(true, "Ten-car garage navigation, saved selection and both wrap directions.");
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish(bool pass, string message)
    {
        SessionState.SetBool(Running, false);
        EditorApplication.update -= Tick;
        File.AppendAllText("CarRosterValidation.result", (pass ? "PASS: " : "FAIL: ") + message + "\n");
        Debug.Log(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
