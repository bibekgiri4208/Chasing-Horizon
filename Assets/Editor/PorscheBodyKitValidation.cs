using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Preference/interactive checks must run in the disposable, audio-disabled test project.
public static class PorscheBodyKitValidation
{
    private const string Key = "ChasingHorizon.PorscheKitValidation";
    private static int frames, stage;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode || !Directory.GetCurrentDirectory().Contains("porsche-gt-validation"))
            throw new InvalidOperationException("Use the isolated Porsche validation project.");
        PlayerSettings.companyName = "Chasing Horizon Porsche Kit Validation";
        PorscheWidebodyAuthoring.ValidateSavedKit();
        PorscheWidebodyAuthoring.ValidateRepairs();
        PorscheWidebodyAuthoring.ValidateHoodVents();
        RoundTrip();
        GarageChoice.Equip(GarageCar.Porsche911);
        GarageBodyKit.Save(GarageCar.Porsche911, 0);
        GarageLivery.Save(GarageCar.Porsche911, 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Key, false)) return;
        frames = stage = 0;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void RoundTrip()
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PorscheWidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var renderer = body.GetComponent<MeshRenderer>();
            var lamps = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var stockBody = body.sharedMesh; var stockInk = ink.sharedMesh; var stockLamps = lamps.sharedMesh;
            var materials = renderer.sharedMaterials;
            var afterfire=car.GetComponent<ExhaustAfterfire>();
            var outlets=afterfire.GetOutletPositions();var directions=afterfire.GetOutletDirections();
            var wheels = new[] { "FL","FR","RL","RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray();
            var meshes = wheels.Select(w => w.GetComponent<MeshFilter>().sharedMesh).ToArray();
            int colliderCount = car.GetComponentsInChildren<Collider>(true).Length;
            string handling = EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>());
            Require(GarageBodyKit.CountFor(GarageCar.Porsche911) == 2, "Two Porsche kit choices.");
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Porsche911, 0) && !car.GetComponent<PorscheBodyKitVisual>(), "Factory allocates no art.");
            for (int pass = 0; pass < 3; pass++)
            {
                Require(GarageBodyKit.Apply(car.transform, GarageCar.Porsche911, 1), "Kit fits.");
                var visual = car.GetComponent<PorscheBodyKitVisual>();
                Require(visual.IsWidebody && visual.KitRoot.childCount == 21 &&
                    visual.KitRoot.Find("Porsche GT Dual Rear Exhaust"), "Complete assembly with dual exhaust.");
                Require(afterfire.GetOutletPositions().SequenceEqual(new[] {new Vector3(-.34f,.112f,-1.414f),
                    new Vector3(.34f,.112f,-1.414f)}),"Afterfire at both new exhaust tips.");
                Require(body.sharedMesh != stockBody && ink.sharedMesh != stockInk && lamps.sharedMesh == stockLamps, "Derived shell; functioning original brake lamps.");
                Require(renderer.sharedMaterials[0] != materials[0] && renderer.sharedMaterials[1] == materials[1], "Purple coat; original glass.");
                Require(car.GetComponentsInChildren<Collider>(true).Length == colliderCount &&
                    EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>()) == handling, "Unchanged physics.");
                foreach (var f in visual.KitRoot.GetComponentsInChildren<MeshFilter>(true))
                    Require(!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)), "Baked persistent meshes.");
                foreach (int option in Enumerable.Range(0, GarageLivery.Count))
                {
                    GarageLivery.Apply(car.transform, GarageCar.Porsche911, option);
                    var properties = new MaterialPropertyBlock();
                    foreach (var part in visual.PaintRenderers)
                    {
                        part.GetPropertyBlock(properties, 0);
                        Require(properties.GetFloat(GarageLivery.Enabled) == (option == 0 ? 0 : 1), "Paint enable state.");
                        for (int slot = 1; slot < part.sharedMaterials.Length; slot++)
                        {
                            part.GetPropertyBlock(properties, slot);
                            Require(properties.GetFloat(GarageLivery.Enabled) == 0, "Fixed stripes, lamps and hardware.");
                        }
                    }
                }
                var root = visual.KitRoot;
                GarageBodyKit.Apply(car.transform, GarageCar.Porsche911, 1);
                Require(root == visual.KitRoot, "Repeated fitting reuses art.");
                GarageBodyKit.Apply(car.transform, GarageCar.Porsche911, 0);
                Require(!root.gameObject.activeSelf && body.sharedMesh == stockBody && ink.sharedMesh == stockInk &&
                    renderer.sharedMaterials.SequenceEqual(materials), "Exact Factory meshes and materials.");
                Require(afterfire.GetOutletPositions().SequenceEqual(outlets) &&
                    afterfire.GetOutletDirections().SequenceEqual(directions),"Exact Factory exhaust restoration.");
                for (int i = 0; i < 4; i++)
                    Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i] &&
                        wheels[i].GetComponent<MeshFilter>().sharedMesh == meshes[i], "Exact Factory wheels.");
            }
            GarageBodyKit.Save(GarageCar.Porsche911, 1);
            foreach (GarageCar other in Enum.GetValues(typeof(GarageCar)))
            {
                if (other == GarageCar.Porsche911) continue;
                GarageBodyKit.Save(other, 0);
                Require(GarageBodyKit.Get(other) == 0 && GarageBodyKit.Get(GarageCar.Porsche911) == 1, "Independent kit saves.");
            }
        }
        finally { Object.DestroyImmediate(car); }
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup-started > 180) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 30) return;
        frames=0;
        try
        {
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            // Give deferred category-button destruction and TMP's mask setup a
            // real frame between screens, just as a player navigating does.
            if (stage==0) { menu.OpenGarage(); menu.PreviewGarageIndex(9); stage++; return; }
            if (stage==1) { menu.OpenCustomize(); stage++; return; }
            if (stage==2)
            {
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizeHeading.text=="BODY KIT" && menu.customizeApply.interactable,"Porsche body-kit category available.");
                stage++; return;
            }
            if (stage==3)
            {
                menu.PreviewBodyKit(1);
                Require(GarageBodyKit.Get(GarageCar.Porsche911)==0 &&
                    menu.displayCar.GetComponent<PorscheBodyKitVisual>().IsWidebody,"Preview does not save.");
                menu.CloseCustomize();
                Require(!menu.displayCar.GetComponent<PorscheBodyKitVisual>().IsWidebody,"Cancel restores Factory.");
                menu.OpenCustomize(); stage++; return;
            }
            if (stage==4)
            {
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Porsche911)==1,"Apply saves kit.");
                var cards=menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                Require(cards.Length==2,"Factory and GT Widebody cards.");
                cards[0].onClick.Invoke();
                Require(!menu.displayCar.GetComponent<PorscheBodyKitVisual>().IsWidebody,"Factory card works.");
                cards[1].onClick.Invoke(); menu.NavigateHorizontal(true);
                Require(!menu.displayCar.GetComponent<PorscheBodyKitVisual>().IsWidebody,"Keyboard wraps to Factory.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<PorscheBodyKitVisual>().IsWidebody,"Cancel restores saved GT kit.");
                menu.OpenCustomize(); stage++; return;
            }
            if (stage==5)
            {
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                stage++; return;
            }
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Path.GetTempPath(),"opencode","chasing-horizon-main-menu.png"), "Library/PorscheGarage.png", true);
            // Exercise the actual Awake callback in Play Mode, not SendMessage
            // from Edit Mode (which triggers Unity's ShouldRunBehaviour assert).
            GarageBodyKit.Apply(menu.displayCar,GarageCar.Porsche911,0);
            var grid=new GameObject("Track selection validation");
            grid.SetActive(false);
            grid.AddComponent<TrackCarSelection>().porsche911=menu.displayCar.gameObject;
            grid.SetActive(true);
            Require(menu.displayCar.GetComponent<PorscheBodyKitVisual>().IsWidebody,"Track selector equips saved GT kit.");
            Object.Destroy(grid);
            Finish(true, "PASS: nonoverlapping hood vent rims and louvers; nonoverlapping bumper faces; complete windshield; dual hollow exhaust tips and aligned afterfire; three Factory/GT round trips including exhaust restoration; original wheel meshes, brake lamps, glass and handling; eight paints; fixed detail materials; independent persistence; saved-kit Track selector; garage category, preview/cancel/apply/cards/keyboard; garage screenshot.");
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void OnLog(string message, string trace, LogType type)
    {
        // Same Unity 6 editor-only indexing bug excluded by the other kit tests.
        if (message.StartsWith("ArgumentOutOfRangeException",StringComparison.Ordinal) && trace.Contains("UnityEditor.Search")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Finish(false, message+"\n"+trace);
    }
    private static void Finish(bool pass, string message)
    {
        SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        File.WriteAllText("Library/PorscheRuntime.result", message);
        if (pass) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
