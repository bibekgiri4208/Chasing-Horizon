using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run only in a disposable batch-mode project; never save scenes or stock prefabs.
public static class SkylineBodyKitValidation
{
    private const string Key = "ChasingHorizon.SkylineBodyKitValidation";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch-mode editor.");
        PlayerSettings.companyName = "Chasing Horizon Skyline Kit Validation";
        SkylineBodyKitSetup.Build();
        ValidateRoundTrip();
        GarageChoice.Equip(GarageCar.Skyline);
        GarageBodyKit.Save(GarageCar.Skyline,0);
        GarageBodyKit.Save(GarageCar.RedCoupe,0);
        GarageLivery.Save(GarageCar.Skyline,0);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Key,false)) return;
        stage = frames = 0;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    private static void ValidateRoundTrip()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(SkylineWidebodyAuthoring.Source);
        var fitted = AssetDatabase.LoadAssetAtPath<GameObject>(SkylineBodyKitSetup.KitFolder+"/Skyline Widebody - Inspection.prefab");
        var car = Object.Instantiate(asset);
        car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var lamps = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var bodyInk = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var brakeInk = lamps.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var stockMeshes = new[] { body.sharedMesh,lamps.sharedMesh,bodyInk.sharedMesh,brakeInk.sharedMesh };
            var filters = new[] { body,lamps,bodyInk,brakeInk };
            var wheels = new[] { "FL","FR","RL","RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray();
            var bodyScale = body.transform.localScale;
            var inkParent = bodyInk.transform.parent;
            var controller = car.GetComponent<ArcadeCarController>();
            var brakeController = car.GetComponent<CarBrakeLights>();
            var afterfire = car.GetComponent<ExhaustAfterfire>();
            var outlets = afterfire.GetOutletPositions();
            Require(GarageBodyKit.Apply(car.transform,GarageCar.Skyline,0) && !car.GetComponent<SkylineBodyKitVisual>(),
                "Factory never instantiates a body kit.");
            Require(GarageBodyKit.Apply(car.transform,GarageCar.Skyline,1),"Skyline kit can be fitted.");
            var visual = car.GetComponent<SkylineBodyKitVisual>();
            Require(visual && visual.IsWidebody && visual.KitRoot.childCount == 13,"All 13 baked parts are fitted.");
            Require(body.sharedMesh != stockMeshes[0] && lamps.sharedMesh != stockMeshes[1] &&
                bodyInk.sharedMesh != stockMeshes[2] && brakeInk.sharedMesh != stockMeshes[3],
                "The shell, fitted brake lenses and both ink streams change together.");
            Require(body.transform.localScale == bodyScale && bodyInk.transform.parent == inkParent,
                "Imported Body scale and ink hierarchy never change.");
            var expected = fitted.transform.Find("Car body/Body").GetComponent<Renderer>().bounds;
            var actual = body.GetComponent<Renderer>().bounds;
            Require(Vector3.Distance(actual.min,expected.min)<.0001f && Vector3.Distance(actual.max,expected.max)<.0001f,
                "Runtime body bounds match the baked inspection car, despite 100x imported scale.");
            Require(car.GetComponent<ArcadeCarController>() == controller && car.GetComponent<CarBrakeLights>() == brakeController,
                "Original driving and brake-light components are retained.");
            Require(afterfire.GetOutletPositions().Length == 4,"Quad afterfire outlets are fitted.");
            var definition = AssetDatabase.LoadAssetAtPath<SkylineBodyKitDefinition>(SkylineBodyKitSetup.ResourcePath);
            foreach (var outlet in definition.exhaustOutlets)
                Require(Mathf.Abs(outlet.y-.097f)<.0001f && Mathf.Abs(outlet.z+1.440f)<.0001f,
                    "Exhaust emitters match the modeled mouths.");
            for (int option = 0; option < GarageLivery.Count; option++)
            {
                GarageLivery.Apply(car.transform,GarageCar.Skyline,option);
                ValidatePaint(visual,option);
            }
            var instance = visual.KitRoot;
            Require(GarageBodyKit.Apply(car.transform,GarageCar.Skyline,1) && visual.KitRoot == instance,
                "Repeated application never duplicates the kit.");
            Require(GarageBodyKit.Apply(car.transform,GarageCar.Skyline,0) && !visual.KitRoot.gameObject.activeSelf,
                "Factory hides the kit.");
            for (int i = 0; i < filters.Length; i++)
                Require(filters[i].sharedMesh == stockMeshes[i],"Factory restores every original mesh exactly.");
            for (int i = 0; i < wheels.Length; i++)
                Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i],
                    "Factory restores original wheel transforms.");
            Require(afterfire.GetOutletPositions().SequenceEqual(outlets),"Factory restores the single original exhaust emitter.");
            GarageBodyKit.Save(GarageCar.Skyline,1);
            GarageBodyKit.Save(GarageCar.RedCoupe,0);
            Require(GarageBodyKit.Get(GarageCar.Skyline)==1 && GarageBodyKit.Get(GarageCar.RedCoupe)==0,
                "Skyline and Red Coupe body kit choices are independent.");
            GarageBodyKit.Save(GarageCar.LancerEvo,0);
            Require(GarageBodyKit.Supports(GarageCar.LancerEvo) && GarageBodyKit.Get(GarageCar.LancerEvo)==0 &&
                GarageBodyKit.Get(GarageCar.Skyline)==1,"Evo and Skyline kit saves are independent.");
        }
        finally { Object.DestroyImmediate(car); }
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup-started>180) { Finish(false,"Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames<25) return;
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                Require(menu,"Main menu loaded.");
                menu.OpenGarage();
                menu.PreviewGarageIndex(5);
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizeHeading.text == "BODY KIT" && menu.customizeApply.interactable,
                    "Skyline Body Kit submenu is available.");
                menu.PreviewBodyKit(1);
                Require(GarageBodyKit.Get(GarageCar.Skyline)==0 && menu.displayCar.GetComponent<SkylineBodyKitVisual>().IsWidebody,
                    "Garage previews the kit without saving.");
                menu.CloseCustomize();
                Require(!menu.displayCar.GetComponent<SkylineBodyKitVisual>().IsWidebody,"Back cancels the preview.");
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1);
                menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Skyline)==1 && menu.customizeOption.text.EndsWith("APPLIED"),
                    "Apply equips and saves the Skyline kit.");
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                cards[0].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.Skyline)==0 && !menu.displayCar.GetComponent<SkylineBodyKitVisual>().IsWidebody,
                    "Factory card equips immediately.");
                cards[1].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.Skyline)==1 && menu.displayCar.GetComponent<SkylineBodyKitVisual>().IsWidebody,
                    "Widebody card equips immediately.");
                menu.customizeCategories[0].onClick.Invoke();
                menu.ChooseLivery(3);
                ValidatePaint(menu.displayCar.GetComponent<SkylineBodyKitVisual>(),3);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.NavigateHorizontal(true);
                Require(GarageBodyKit.Get(GarageCar.Skyline)==1 && !menu.displayCar.GetComponent<SkylineBodyKitVisual>().IsWidebody,
                    "Keyboard/gamepad navigation previews without saving.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<SkylineBodyKitVisual>().IsWidebody,"Cancel restores the saved kit.");
                menu.PreviewGarageIndex(0);
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1);
                Require(menu.displayCar.GetComponent<RedCoupeBodyKitVisual>().IsWidebody &&
                    !menu.displayCar.GetComponent<SkylineBodyKitVisual>(),"Red Coupe still uses its own kit.");
                menu.CloseCustomize();
                Require(GarageBodyKit.Get(GarageCar.RedCoupe)==0 && GarageBodyKit.Get(GarageCar.Skyline)==1,
                    "Red Coupe preview never changes Skyline's saved choice.");
                menu.PreviewGarageIndex(4);
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1);
                Require(menu.customizeApply.interactable && menu.displayCar.GetComponent<LancerEvoBodyKitVisual>().IsWidebody &&
                    !menu.displayCar.GetComponent<SkylineBodyKitVisual>(),"Evo exposes its own kit, not Skyline art.");
                menu.CloseCustomize();
                menu.PreviewGarageIndex(5);
                menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                stage = 1; frames = 0;
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(),"opencode","chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(),"opencode","skyline-body-kit-menu.png"),true);
                GarageChoice.Equip(GarageCar.Skyline);
                SceneManager.LoadScene("Track");
                stage = 2; frames = 0;
            }
            else if (stage == 2)
            {
                ValidateTrack("Track");
                GarageBodyKit.Save(GarageCar.Skyline,0);
                SceneManager.LoadScene("Track");
                stage = 3; frames = 0;
            }
            else if (stage == 3)
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid && grid.skyline.activeInHierarchy && !grid.skyline.GetComponent<SkylineBodyKitVisual>(),
                    "Factory starts on track without spawning kit geometry.");
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(SkylineWidebodyAuthoring.Source);
                Require(grid.skyline.transform.Find("Car body/Body").GetComponent<MeshFilter>().sharedMesh ==
                    source.transform.Find("Car body/Body").GetComponent<MeshFilter>().sharedMesh,"Factory uses the untouched source mesh.");
                GarageBodyKit.Save(GarageCar.Skyline,1);
                SceneManager.LoadScene("Alpine Endless");
                stage = 4; frames = 0;
            }
            else
            {
                ValidateTrack("Alpine Endless");
                Finish(true,"PASS: Skyline Factory/Widebody; exact mesh/ink/lamp/wheel/exhaust restoration; imported body scale; all eight paints; independent saves; garage preview/apply/cancel/cards/keyboard; Red Coupe regression; Track and Alpine Endless.");
            }
        }
        catch (Exception e) { Finish(false,e.ToString()); }
    }

    private static void ValidateTrack(string name)
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.skyline.activeInHierarchy,"Skyline is selected on "+name);
        var visual = grid.skyline.GetComponent<SkylineBodyKitVisual>();
        Require(visual && visual.IsWidebody && visual.KitRoot.childCount==13,"Saved kit loads on "+name);
        Require(grid.skyline.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.skyline.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.skyline.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length==4,
            "Controller, round brake lamps and quad afterfire remain connected on "+name);
        ValidatePaint(visual,3);
    }

    private static void ValidatePaint(SkylineBodyKitVisual visual, int option)
    {
        var properties = new MaterialPropertyBlock();
        foreach (var renderer in visual.PaintRenderers)
        {
            renderer.GetPropertyBlock(properties,0);
            Require(properties.GetFloat(GarageLivery.Enabled)==(option==0 ? 0f : 1f) &&
                properties.GetColor(GarageLivery.PaintColor)==GarageLivery.ColorFor(GarageCar.Skyline,option),
                "Every painted kit submesh matches the Skyline colour.");
            for (int i = 1; i < renderer.sharedMaterials.Length; i++)
            {
                renderer.GetPropertyBlock(properties,i);
                Require(properties.GetFloat(GarageLivery.Enabled)==0,"Trim, metal, vents and exhaust never get repainted.");
            }
        }
    }

    private static void OnLog(string message, string trace, LogType type)
    {
        if (message.StartsWith("ArgumentOutOfRangeException",StringComparison.Ordinal) && trace.Contains("UnityEditor.Search")) return;
        if (type==LogType.Error || type==LogType.Exception || type==LogType.Assert) Finish(false,message+"\n"+trace);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Finish(bool pass, string message)
    {
        SessionState.SetBool(Key,false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        File.WriteAllText("Library/SkylineBodyKitValidation.result",message);
        if (pass) Debug.Log(message); else Debug.LogError(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
