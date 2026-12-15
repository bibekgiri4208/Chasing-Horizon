using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BmwM3DragSpecValidation
{
    private const string Key = "ChasingHorizon.BmwM3DragSpecValidation";
    private static int stage, frames;
    private static double started;

    [MenuItem("Tools/Chasing Horizon/BMW M3 Drag Spec/Validate Saved Art and Switching")]
    public static void ValidateSavedKit()
    {
        var definition = AssetDatabase.LoadAssetAtPath<BmwM3BodyKitDefinition>(BmwM3DragSpecAuthoring.ResourcePath);
        Require(definition && definition.body && definition.bodyInk && definition.kitPrefab &&
            definition.exhaustOutlets.Length == 2 && definition.wheelOffsets.Length == 4 &&
            definition.wheelScaleMultipliers.All(v => v == Vector3.one),
            "Complete persistent BMW Drag Spec definition: definition="+(bool)definition+
            ", body="+(definition && definition.body)+", ink="+(definition && definition.bodyInk)+
            ", prefab="+(definition && definition.kitPrefab)+", outlets="+definition?.exhaustOutlets?.Length+
            ", offsets="+definition?.wheelOffsets?.Length+", scales="+
            (definition ? string.Join(";",definition.wheelScaleMultipliers.Select(v=>v.ToString("F4"))) : "missing"));
        var report = new StringBuilder();
        var car = PrefabUtility.LoadPrefabContents(BmwM3DragSpecAuthoring.KitFolder+"/BMW M3 Drag Spec - Inspection.prefab");
        try
        {
            Require(car.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                car.GetComponentsInChildren<Collider>(true).Length == 0 &&
                car.GetComponentsInChildren<Rigidbody>(true).Length == 0, "Visual-only inspection car.");
            var kit = car.transform.Find("Car body/BMW M3 Reference Drag Spec Kit");
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>())
            {
                RedCoupeWidebodyAuthoring.ValidateMesh(f.sharedMesh,report);
                Require(AssetDatabase.Contains(f.sharedMesh) &&
                    AssetDatabase.LoadAssetAtPath<GameObject>(BmwM3DragSpecAuthoring.KitFolder+"/Parts/"+f.name+".prefab") &&
                    f.GetComponent<Renderer>().sharedMaterials.All(m=>m && m.shader && !m.shader.name.Contains("Error")),
                    "Persistent reusable part/materials: "+f.name);
                if (f.name.Contains("Fender"))
                {
                    SycloneDragSpecValidation.ValidateClosedSolid(f.sharedMesh);
                    var wheel = car.transform.Find((f.name.Contains("Front")?"F":"R")+(f.name.StartsWith("Left")?"L":"R"));
                    var b = wheel.GetComponent<Renderer>().bounds;
                    int sign = f.name.StartsWith("Left")?-1:1;
                    var surface = new RedCoupeWidebodyAuthoring.CoupeSurface(f.sharedMesh,.682f);
                    foreach (float x in new[] { .51f,.56f,.63f })
                        foreach (float angle in new[] { 0f,30f,60f,90f,120f,150f,180f })
                        {
                            float a = angle*Mathf.Deg2Rad;
                            var origin = new Vector3(sign*x,b.center.y,b.center.z);
                            Require(surface.Ray(origin,new Vector3(0,Mathf.Sin(a),Mathf.Cos(a)),out var hit),
                                f.name+": continuous inboard wheel-well return.");
                            Require(Vector3.Distance(origin,hit)-b.extents.y >= .008f,
                                f.name+": liner clears tire.");
                        }
                }
            }
            RedCoupeWidebodyAuthoring.ValidateFit(car,kit,report,BmwM3DragSpecAuthoring.PartCount);
            var exhaust = kit.Find("Centered Twin Hollow Exhaust").GetComponent<MeshFilter>().sharedMesh;
            foreach (var outlet in definition.exhaustOutlets)
            {
                var ring = exhaust.vertices.Where(p=>Mathf.Abs(p.z-outlet.z)<.00001f &&
                    Mathf.Abs(p.x-outlet.x)<.051f).Distinct().ToArray();
                Require(ring.Length >= 32 && Mathf.Abs(exhaust.bounds.min.z-outlet.z)<.00001f &&
                    Mathf.Abs((ring.Min(p=>p.y)+ring.Max(p=>p.y))*.5f-outlet.y)<.00001f,
                    "Centered twin afterfire mouths align exactly.");
            }
            var spoiler = kit.Find("Raised Ducktail Spoiler").GetComponent<MeshFilter>().sharedMesh;
            SycloneDragSpecValidation.ValidateClosedSolid(spoiler);
            Require(spoiler.bounds.max.y<.85f && spoiler.bounds.size.y<.21f && spoiler.bounds.size.x<1.30f,
                "Low ducktail, not the tall widebody GT wing.");
            var louvers = kit.Find("Six Blade Rear Window Louvers").GetComponent<MeshFilter>().sharedMesh;
            Require(louvers.bounds.size.z>.32f && louvers.bounds.min.z < -1.05f &&
                louvers.bounds.max.z < -.72f && louvers.bounds.max.y<.83f,
                "Rear glass coverage, no roof/side-window louvers.");
            var stock = AssetDatabase.LoadAssetAtPath<GameObject>(BmwM3WidebodyAuthoring.Source);
            var source = BmwM3WidebodyAuthoring.VehicleMesh(stock);
            try
            {
                var surface = new RedCoupeWidebodyAuthoring.CoupeSurface(source,.5754f);
                BmwM3DragSpecSurfaceRepair.ValidateSurfaces(source,
                    car.transform.Find("Car body/Body").GetComponent<MeshFilter>().sharedMesh,
                    kit.Find("Central Scoop and Eight Louver Hood").GetComponent<MeshFilter>().sharedMesh);
                foreach (int sign in new[] { -1,1 })
                    foreach (float z in new[] { -1.13f,-1.184f })
                    {
                        var foot = spoiler.vertices.Where(p=>Mathf.Sign(p.x)==sign && Mathf.Abs(p.z-z)<.00001f).ToArray();
                        Require(foot.Length>0 && foot.All(p=>Mathf.Abs(p.x)<.46f) &&
                            Mathf.Abs(foot.Min(p=>p.y)-(surface.TopBelow(sign*.440f,z,.65f)-.004f))<.00002f,
                            "Ducktail feet contact the trunk skin, not unsupported space outside the quarter panels.");
                    }
            }
            finally { Object.DestroyImmediate(source); }
            foreach (string name in new[] { "FL","FR","RL","RR" })
            {
                var a = car.transform.Find(name); var b = stock.transform.Find(name);
                Require(a.localScale==b.localScale && a.GetComponent<MeshFilter>().sharedMesh==b.GetComponent<MeshFilter>().sharedMesh &&
                    a.GetComponent<Renderer>().sharedMaterials.SequenceEqual(b.GetComponent<Renderer>().sharedMaterials),
                    "Original wheel/rim artwork and diameter retained.");
            }
            foreach (string view in new[] { "FrontQuarter","RearQuarter","Side","Front","Rear","Top" })
                Require(File.Exists(BmwM3DragSpecAuthoring.KitFolder+"/Previews/BMW M3 Drag Spec-"+view+".png"),"Inspection views.");
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        RoundTrip();
        File.WriteAllText("Library/BmwM3DragSpecArtValidation.result",
            "PASS: 14 native reusable parts; UV0/UV1, finite data, winding and normals; closed deep-return fenders; four tire/road clearances; twin centered exhausts; low ducktail and rear louvers; hood liners separated from painted returns; complete original windshield/glass and no glazing in the hood; original wheels; eight paints; Factory/Widebody/Drag round trips; unchanged handling, lamps, transforms and collision.\n"+report);
    }

    private static void RoundTrip()
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BmwM3WidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var lamps = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var originalBody = body.sharedMesh; var originalInk = ink.sharedMesh; var originalLamps = lamps.sharedMesh;
            var bodyMatrix = body.transform.localToWorldMatrix;
            var wheels = new[] { "FL","FR","RL","RR" }.Select(n=>car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w=>w.localPosition).ToArray();
            var scales = wheels.Select(w=>w.localScale).ToArray();
            var meshes = wheels.Select(w=>w.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var afterfire = car.GetComponent<ExhaustAfterfire>();
            var outlets = afterfire.GetOutletPositions(); var directions = afterfire.GetOutletDirections();
            string handling = EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>());
            int collisions = car.GetComponentsInChildren<Collider>(true).Length;
            Require(GarageBodyKit.CountFor(GarageCar.BmwM3)==3,"Three BMW choices.");
            Require(GarageBodyKit.Apply(car.transform,GarageCar.BmwM3,0) && !car.GetComponent<BmwM3BodyKitVisual>(),
                "Factory allocates no kit.");
            Transform drag = null;
            foreach (int option in new[] { 2,1,0,1,2,2,0,2,1,0 })
            {
                Require(GarageBodyKit.Apply(car.transform,GarageCar.BmwM3,option),"Kit switching succeeds.");
                var visual = car.GetComponent<BmwM3BodyKitVisual>();
                Require(visual.Option==option && visual.IsDragSpec==(option==2) && visual.IsWidebody==(option==1),"Exact option state.");
                if (option==2)
                {
                    if (!drag) drag = visual.KitRoot;
                    Require(visual.KitRoot==drag && drag.childCount==BmwM3DragSpecAuthoring.PartCount,"Drag assembly reused.");
                    Require(afterfire.GetOutletPositions().Length==2,"Twin afterfire.");
                    foreach (int paint in Enumerable.Range(0,GarageLivery.Count))
                    {
                        GarageLivery.Apply(car.transform,GarageCar.BmwM3,paint); Paint(visual,paint);
                    }
                }
                else if (option==1)
                    Require(visual.KitRoot.childCount==13 && afterfire.GetOutletPositions().Length==4 &&
                        !drag.gameObject.activeSelf,"Existing widebody preserved.");
                else
                {
                    Require(body.sharedMesh==originalBody && ink.sharedMesh==originalInk && !drag.gameObject.activeSelf,"Factory meshes restored.");
                    Require(afterfire.GetOutletPositions().SequenceEqual(outlets) && afterfire.GetOutletDirections().SequenceEqual(directions),
                        "Factory exhaust restored.");
                    for (int i=0;i<4;i++)
                        Require(wheels[i].localPosition==positions[i] && wheels[i].localScale==scales[i],"Factory stance restored.");
                }
                Require(lamps.sharedMesh==originalLamps && body.transform.localToWorldMatrix==bodyMatrix &&
                    car.GetComponentsInChildren<Collider>(true).Length==collisions &&
                    EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>())==handling,"Lamps, imported transform, collision and physics unchanged.");
                for (int i=0;i<4;i++)
                    Require(wheels[i].GetComponent<MeshFilter>().sharedMesh==meshes[i],"Wheel art unchanged.");
            }
        }
        finally { Object.DestroyImmediate(car); }
    }

    // Integration changes preferences/scenes, so it must run in an explicitly marked disposable copy.
    public static void Run()
    {
        if (!Application.isBatchMode || !File.Exists("BmwDragSpecValidation.disposable"))
            throw new InvalidOperationException("Run only in a marked disposable batch project.");
        PlayerSettings.companyName = "Chasing Horizon BMW Drag Validation";
        ValidateSavedKit();
        GarageChoice.Equip(GarageCar.BmwM3);
        GarageBodyKit.Save(GarageCar.BmwM3,0); GarageLivery.Save(GarageCar.BmwM3,0);
        foreach (var other in new[] { GarageCar.Peugeot,GarageCar.Syclone })
        {
            GarageBodyKit.Save(other,2);
            Require(GarageBodyKit.Get(other)==2 && GarageBodyKit.Get(GarageCar.BmwM3)==0,"Independent saves.");
        }
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key,true); EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Key,false)) return;
        stage=frames=0; started=EditorApplication.timeSinceStartup;
        EditorApplication.update+=Tick; Application.logMessageReceived+=OnLog;
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup-started>240) { Finish(false,"Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames<30) return;
        try
        {
            if (stage==0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                menu.OpenGarage(); menu.PreviewGarageIndex(2); menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                Require(cards.Length==3,"Three BMW Body Kit cards.");
                menu.PreviewBodyKit(2);
                Require(menu.displayCar.GetComponent<BmwM3BodyKitVisual>().IsDragSpec && GarageBodyKit.Get(GarageCar.BmwM3)==0,
                    "Preview does not save.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<BmwM3BodyKitVisual>().Option==0,"Cancel restores Factory.");
                menu.OpenCustomize(); menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                cards[2].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.BmwM3)==2,"Drag card saves.");
                menu.NavigateHorizontal(true);
                Require(menu.displayCar.GetComponent<BmwM3BodyKitVisual>().Option==0,"Keyboard wraps to Factory.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<BmwM3BodyKitVisual>().IsDragSpec,"Cancel restores saved Drag.");
                menu.OpenCustomize(); menu.customizeCategories[0].onClick.Invoke(); menu.ChooseLivery(3);
                Paint(menu.displayCar.GetComponent<BmwM3BodyKitVisual>(),3);
                menu.ChooseLivery(0); Paint(menu.displayCar.GetComponent<BmwM3BodyKitVisual>(),0);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.BmwM3)==1,"Apply existing Widebody.");
                menu.PreviewBodyKit(2); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.BmwM3)==2,"Apply Drag.");
            }
            else if (stage==1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(),"opencode","chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(),"opencode","bmw-m3-drag-spec-menu.png"),true);
                GarageChoice.Equip(GarageCar.BmwM3); SceneManager.LoadScene("Track");
            }
            else if (stage==2) { Track(); SceneManager.LoadScene("Alpine Endless"); }
            else if (stage==3) { Track(); GarageBodyKit.Save(GarageCar.BmwM3,0); SceneManager.LoadScene("Track"); }
            else
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.bmwM3.activeInHierarchy && !grid.bmwM3.GetComponent<BmwM3BodyKitVisual>(),"Factory course spawn.");
                Finish(true,"PASS: BMW M3 Drag Spec saved art/switching; eight paints; independent saves; three Garage cards; preview/cancel/apply/keyboard; saved Drag Spec on Track and Alpine Endless; Factory course restoration. Existing BMW Widebody and both earlier Drag Spec options preserved.");
            }
            stage++; frames=0;
        }
        catch (Exception e) { Finish(false,e.ToString()); }
    }

    private static void Track()
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.bmwM3.activeInHierarchy,"BMW selected on course.");
        var visual = grid.bmwM3.GetComponent<BmwM3BodyKitVisual>();
        Require(visual && visual.IsDragSpec && visual.KitRoot.childCount==BmwM3DragSpecAuthoring.PartCount,"Saved Drag Spec on course.");
        Require(grid.bmwM3.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.bmwM3.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.bmwM3.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length==2,"Driving, brake lamps and twin exhaust.");
        Paint(visual,0);
    }

    private static void Paint(BmwM3BodyKitVisual visual,int option)
    {
        var block = new MaterialPropertyBlock();
        foreach (var r in visual.PaintRenderers)
        {
            r.GetPropertyBlock(block,0);
            Require(block.GetColor(GarageLivery.PaintColor)==GarageLivery.ColorFor(GarageCar.BmwM3,option),"Kit follows selected paint.");
            for (int i=1;i<r.sharedMaterials.Length;i++)
            {
                r.GetPropertyBlock(block,i);
                Require(block.GetFloat(GarageLivery.Enabled)==0,"Ducts, lights, alloy and reflector remain fixed.");
            }
        }
    }

    private static void Require(bool condition,string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void OnLog(string message,string trace,LogType type)
    {
        if (message.StartsWith("ArgumentOutOfRangeException",StringComparison.Ordinal) && trace.Contains("UnityEditor.Search")) return;
        if (type==LogType.Error || type==LogType.Exception || type==LogType.Assert) Finish(false,message+"\n"+trace);
    }
    private static void Finish(bool pass,string message)
    {
        SessionState.SetBool(Key,false); EditorApplication.update-=Tick; Application.logMessageReceived-=OnLog;
        File.WriteAllText("Library/BmwM3DragSpecValidation.result",message);
        if (pass) Debug.Log(message); else Debug.LogWarning(message);
        EditorApplication.Exit(pass?0:1);
    }
}
