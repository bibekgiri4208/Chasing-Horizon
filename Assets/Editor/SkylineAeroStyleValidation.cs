using System;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class SkylineAeroStyleValidation
{
    private const string Key = "ChasingHorizon.SkylineAeroStyleValidation";
    private static int stage, frames;
    private static double started;
    private static float driveStarted;
    private static Vector3 drivePosition;
    private static Gamepad pad;

    [MenuItem("Tools/Chasing Horizon/Skyline Aero Style/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var d = AssetDatabase.LoadAssetAtPath<SkylineBodyKitDefinition>(SkylineAeroStyleAuthoring.ResourcePath);
        Require(d && d.body && d.bodyInk && d.brakeInk && d.brakeLenses && d.kitPrefab &&
            d.wheelOffsets.Length == 4 && d.wheelScaleMultipliers.Length == 4 &&
            d.exhaustOutlets.Length == 1,"Complete baked definition.");
        var report = new StringBuilder();
        var car = PrefabUtility.LoadPrefabContents(SkylineAeroStyleAuthoring.KitFolder+"/Skyline Aero Style - Inspection.prefab");
        try
        {
            var kit = car.transform.Find("Car body/Skyline Reference Aero Style Kit");
            Require(kit && kit.childCount == SkylineAeroStyleAuthoring.PartCount,"Fifteen complete parts.");
            Require(car.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                car.GetComponentsInChildren<Collider>(true).Length == 0 &&
                car.GetComponentsInChildren<Rigidbody>(true).Length == 0,"Visual-only inspection.");
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                RedCoupeWidebodyAuthoring.ValidateMesh(f.sharedMesh,report);
                Require(AssetDatabase.Contains(f.sharedMesh) &&
                    AssetDatabase.LoadAssetAtPath<GameObject>(SkylineAeroStyleAuthoring.KitFolder+"/Parts/"+f.name+".prefab") &&
                    f.GetComponent<Renderer>().sharedMaterials.All(m=>m && m.shader && !m.shader.name.Contains("Error")),
                    "Persistent mesh, part prefab, material and shader: "+f.name);
                if (!f.name.Contains("Fender")) continue;
                SycloneDragSpecValidation.ValidateClosedSolid(f.sharedMesh);
                var wheel = car.transform.Find((f.name.Contains("Front") ? "F" : "R")+(f.name.StartsWith("Left") ? "L" : "R"));
                var b = wheel.GetComponent<Renderer>().bounds;
                var surface = new RedCoupeWidebodyAuthoring.CoupeSurface(f.sharedMesh,.64f);
                int sign = f.name.StartsWith("Left") ? -1 : 1;
                foreach (float x in new[] { .48f,.53f,.59f })
                    foreach (float angle in new[] { 0f,30f,60f,90f,120f,150f,180f })
                    {
                        float a = angle*Mathf.Deg2Rad;
                        var origin = new Vector3(sign*x,b.center.y,b.center.z);
                        Require(surface.Ray(origin,new Vector3(0,Mathf.Sin(a),Mathf.Cos(a)),out var hit),
                            f.name+": deep continuous inner return.");
                        Require(Vector3.Distance(origin,hit)-b.extents.y >= .008f,"Liner clears tyre.");
                    }
            }
            RedCoupeWidebodyAuthoring.ValidateFit(car,kit,report,SkylineAeroStyleAuthoring.PartCount);
            ValidateReferenceSurfaces(car,kit);
            var exhaust = kit.Find("Single Large Bore Left Exhaust").GetComponent<MeshFilter>().sharedMesh;
            Require(Mathf.Abs(exhaust.bounds.min.z-d.exhaustOutlets[0].z)<.00001f,"Afterfire at actual single mouth.");
            var source = SkylineWidebodyAuthoring.VehicleMesh(AssetDatabase.LoadAssetAtPath<GameObject>(SkylineWidebodyAuthoring.Source));
            try
            {
                var surface = new RedCoupeWidebodyAuthoring.CoupeSurface(source,.53082f);
                var louvers = kit.Find("Seven Blade Rear Window Louvers").GetComponent<MeshFilter>().sharedMesh;
                var p = louvers.vertices; var t = louvers.GetTriangles(3);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var center = (p[t[i]]+p[t[i+1]]+p[t[i+2]])/3;
                    Require(center.y-surface.Top(center.x,center.z) >= .009f,"Every louver clears the curved glass.");
                }
            }
            finally { Object.DestroyImmediate(source); }
            foreach (string view in new[] { "FrontQuarter","RearQuarter","Side","Front","Rear","Top" })
                Require(File.Exists(SkylineAeroStyleAuthoring.KitFolder+"/Previews/Skyline Aero Style-"+view+".png"),"Six inspection renders.");
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        RoundTrip();
        File.WriteAllText("Library/SkylineAeroStyleArtValidation.result",
            "PASS: 15 native parts, persistent materials/shaders, finite vertices, UV0/UV1, normals/winding; four closed deep-return fenders; conservative tyre and road clearance; physically cut fender ducts with recessed walls; open front intakes; short contoured splitter without corner fins; two compact diffuser strakes; single exhaust mouth; inspection views; three-way switching; all eight paints; exact Factory restoration; unchanged controller, collisions and imported transforms.\n"+report);
    }

    private static void ValidateReferenceSurfaces(GameObject car,Transform kit)
    {
        Mesh Part(string name) => kit.Find(name).GetComponent<MeshFilter>().sharedMesh;
        RedCoupeWidebodyAuthoring.CoupeSurface Painted(Mesh mesh,out Mesh copy)
        {
            copy = Object.Instantiate(mesh); copy.subMeshCount = 1; copy.SetTriangles(mesh.GetTriangles(0),0);
            return new RedCoupeWidebodyAuthoring.CoupeSurface(copy,.64f);
        }
        var front = Part("Aero Front Bumper - Deep Intakes and Amber Markers");
        var fascia = Painted(front,out var frontPaint);
        try
        {
            Require(!fascia.Ray(new Vector3(0,.180f,3),Vector3.back,out _),"Central intake is an opening, not a black surface on blue skin.");
            foreach (int sign in new[] { -1,1 })
                Require(!fascia.Ray(new Vector3(sign*.355f,.145f,3),Vector3.back,out _),"Smaller front intake is open.");
        }
        finally { Object.DestroyImmediate(frontPaint); }
        var splitter = Part("Painted Aero Front Splitter");
        Require(splitter.bounds.max.z <= 1.425f && splitter.bounds.extents.x < .640f && splitter.bounds.max.y < .073f,
            "Short rounded lip follows the bumper; no projecting shelf or vertical corner fences.");
        var diffuser = Part("V2 Rear Diffuser and Red Reflector");
        var low = diffuser.vertices.Where(p=>p.z < -1.410f && p.y < .090f).ToArray();
        Require(low.Length > 0 && low.All(p=>Mathf.Abs(Mathf.Abs(p.x)-.180f)<.008f) &&
            diffuser.bounds.min.y >= .055f,"Only two compact vertical strakes; no sawtooth fins or low side bars.");
        Require(diffuser.bounds.max.y >= .190f &&
            !diffuser.vertices.Any(p=>p.z > -1.390f && Mathf.Abs(p.x) > .490f),
            "Diffuser meets the bumper's raised edge without a daylight gap or projecting undertray side bars.");
        var duct = Part("Recessed Side Ducts and Bumper Gills");
        var ductPaint = Painted(duct,out var paint);
        var shell = new RedCoupeWidebodyAuthoring.CoupeSurface(car.transform.Find("Car body/Body").GetComponent<MeshFilter>().sharedMesh,.53f);
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(SkylineWidebodyAuthoring.Source);
        var wheel = stock.transform.Find("FR"); float radius = SkylineAeroStyleRevision.TyreRadius(wheel,stock.transform);
        try
        {
            foreach (int sign in new[] { -1,1 })
            {
                var region = SkylineAeroStyleRevision.VentBounds(wheel.localPosition,radius,sign);
                foreach (float t in new[] { .34f,.69f })
                {
                    float z = Mathf.Lerp(region.min.z,region.max.z,t);
                    var ray = new Vector3(sign*3,.240f,z);
                    Require(!ductPaint.Ray(ray,Vector3.left*sign,out _),"Fender duct entrance contains no stuck-on painted or black plate.");
                    bool hit = shell.Ray(ray,Vector3.left*sign,out var inner);
                    Require(!hit || sign*inner.x < .43f,
                        "Original outer fender skin is cut away behind each duct: side="+sign+", z="+z+", hit="+hit+", point="+inner);
                }
            }
            var black = Object.Instantiate(duct); black.subMeshCount = 1; black.SetTriangles(duct.GetTriangles(1),0);
            try
            {
                var interior = new RedCoupeWidebodyAuthoring.CoupeSurface(black,.53f);
                var region = SkylineAeroStyleRevision.VentBounds(wheel.localPosition,radius,1);
                float z = Mathf.Lerp(region.min.z,region.max.z,.34f);
                Require(interior.Ray(new Vector3(3,.24f,z),Vector3.left,out var hit) && hit.x < .480f,
                    "Duct floor is recessed deep inside the body rather than attached outside.");
            }
            finally { Object.DestroyImmediate(black); }
        }
        finally { Object.DestroyImmediate(paint); }
    }

    private static void RoundTrip()
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SkylineWidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var lamps = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var filters = new[] { body,lamps,body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>(),
                lamps.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>() };
            var meshes = filters.Select(f=>f.sharedMesh).ToArray();
            var wheels = new[] { "FL","FR","RL","RR" }.Select(n=>car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w=>w.localPosition).ToArray();
            var scales = wheels.Select(w=>w.localScale).ToArray();
            var wheelMeshes = wheels.Select(w=>w.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var afterfire = car.GetComponent<ExhaustAfterfire>();
            var outlets = afterfire.GetOutletPositions();
            var matrix = body.transform.localToWorldMatrix;
            string handling = EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>());
            int collisionCount = car.GetComponentsInChildren<Collider>(true).Length;
            Require(GarageBodyKit.CountFor(GarageCar.Skyline) == 3 &&
                GarageBodyKit.Name(GarageCar.Skyline,2) == "AERO STYLE" &&
                GarageBodyKit.Name(GarageCar.BmwM3,2) == "DRAG SPEC","Car-specific third slot.");
            Require(GarageBodyKit.Apply(car.transform,GarageCar.Skyline,0) && !car.GetComponent<SkylineBodyKitVisual>(),
                "Factory allocates no kit.");
            Transform aero = null;
            foreach (int option in new[] { 2,1,0,2,2,1,2,0 })
            {
                Require(GarageBodyKit.Apply(car.transform,GarageCar.Skyline,option),"Fit option "+option);
                var visual = car.GetComponent<SkylineBodyKitVisual>();
                Require(visual.Option == option && visual.IsAeroStyle == (option == 2) &&
                    visual.IsWidebody == (option == 1),"Exact option state.");
                if (option == 2)
                {
                    if (!aero) aero = visual.KitRoot;
                    Require(visual.KitRoot == aero && aero.childCount == SkylineAeroStyleAuthoring.PartCount,"Reused Aero assembly.");
                    Require(afterfire.GetOutletPositions().Length == 1,"Single Aero outlet.");
                    foreach (int paint in Enumerable.Range(0,GarageLivery.Count))
                    {
                        GarageLivery.Apply(car.transform,GarageCar.Skyline,paint); Paint(visual,paint);
                    }
                }
                else if (option == 1)
                    Require(visual.KitRoot.childCount == 13 && afterfire.GetOutletPositions().Length == 4 &&
                        !aero.gameObject.activeSelf,"Existing Widebody remains intact.");
                else
                {
                    for (int i = 0; i < filters.Length; i++) Require(filters[i].sharedMesh == meshes[i],"Exact factory mesh/ink/lamp restoration.");
                    for (int i = 0; i < 4; i++) Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i],"Exact stock stance.");
                    Require(afterfire.GetOutletPositions().SequenceEqual(outlets) && !aero.gameObject.activeSelf,"Factory exhaust and visibility.");
                }
                Require(body.transform.localToWorldMatrix == matrix &&
                    car.GetComponentsInChildren<Collider>(true).Length == collisionCount &&
                    EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>()) == handling,"No physics or imported-scale changes.");
                for (int i = 0; i < 4; i++) Require(wheels[i].GetComponent<MeshFilter>().sharedMesh == wheelMeshes[i],"Original wheels.");
            }
        }
        finally { Object.DestroyImmediate(car); }
    }

    // Integration modifies preferences only in a marked, disposable batch project.
    public static void Run()
    {
        if (!Application.isBatchMode || !File.Exists("SkylineAeroValidation.disposable"))
            throw new InvalidOperationException("Use a marked disposable batch project.");
        PlayerSettings.companyName = "Chasing Horizon Skyline Aero Validation";
        ValidateSavedKit();
        GarageChoice.Equip(GarageCar.Skyline);
        GarageBodyKit.Save(GarageCar.Skyline,0); GarageLivery.Save(GarageCar.Skyline,0);
        var saved = Enum.GetValues(typeof(GarageCar)).Cast<GarageCar>().ToDictionary(c=>c,GarageBodyKit.Get);
        GarageBodyKit.Save(GarageCar.Skyline,2);
        foreach (var pair in saved.Where(p=>p.Key != GarageCar.Skyline))
            Require(GarageBodyKit.Get(pair.Key) == pair.Value,"Independent per-car saves.");
        GarageBodyKit.Save(GarageCar.Skyline,0);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key,true); EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Key,false)) return;
        AudioListener.pause = true;
        AudioListener.volume = 0f;
        stage = frames = 0; started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick; Application.logMessageReceived += OnLog;
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup-started > 240) { Finish(false,"Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 30) return;
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                menu.OpenGarage(); menu.PreviewGarageIndex(5); menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                Require(cards.Length == 3 && cards[2].GetComponentInChildren<TMP_Text>().text == "AERO STYLE","Three correctly labeled cards.");
                menu.PreviewBodyKit(2);
                Require(menu.displayCar.GetComponent<SkylineBodyKitVisual>().IsAeroStyle && GarageBodyKit.Get(GarageCar.Skyline) == 0,"Unsaved preview.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<SkylineBodyKitVisual>().Option == 0,"Cancel restores Factory.");
                menu.OpenCustomize(); menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                cards[2].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.Skyline) == 2,"Aero card saves.");
                menu.NavigateHorizontal(true);
                Require(menu.displayCar.GetComponent<SkylineBodyKitVisual>().Option == 0,"Keyboard wraps all three.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<SkylineBodyKitVisual>().IsAeroStyle,"Cancel restores saved Aero.");
                menu.OpenCustomize(); menu.customizeCategories[0].onClick.Invoke();
                menu.ChooseLivery(3); Paint(menu.displayCar.GetComponent<SkylineBodyKitVisual>(),3);
                menu.ChooseLivery(0);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Skyline) == 1,"Widebody still saves.");
                menu.PreviewBodyKit(2); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Skyline) == 2 && menu.customizeOption.text == "AERO STYLE APPLIED","Aero Apply and name.");
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(),"opencode","chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(),"opencode","skyline-aero-style-menu.png"),true);
                SceneManager.LoadScene("Track");
            }
            else if (stage == 2 || stage == 4)
            {
                Track();
                if (stage == 2) CaptureDrivingViews(Object.FindAnyObjectByType<TrackCarSelection>().skyline);
                drivePosition = Object.FindAnyObjectByType<TrackCarSelection>().skyline.transform.position;
                driveStarted = Time.time;
                pad = InputSystem.AddDevice<Gamepad>();
                InputSystem.QueueStateEvent(pad,new GamepadState { rightTrigger = 1 });
            }
            else if (stage == 3 || stage == 5)
            {
                InputSystem.QueueStateEvent(pad,new GamepadState { rightTrigger = 1 });
                if (Time.time-driveStarted < 3f) return;
                var car = Object.FindAnyObjectByType<TrackCarSelection>().skyline;
                Require(car.GetComponent<ArcadeCarController>().ThrottleInput > .5f &&
                    Vector3.Distance(car.transform.position,drivePosition) > .5f &&
                    car.GetComponent<Rigidbody>().linearVelocity.magnitude > 1,"Aero Skyline accelerates and moves on "+SceneManager.GetActiveScene().name);
                InputSystem.RemoveDevice(pad); pad = null;
                if (stage == 3) SceneManager.LoadScene("Alpine Endless");
                else { GarageBodyKit.Save(GarageCar.Skyline,0); SceneManager.LoadScene("Track"); }
            }
            else
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.skyline.activeInHierarchy && !grid.skyline.GetComponent<SkylineBodyKitVisual>(),"Factory course restoration.");
                Finish(true,"PASS: saved meshes/materials, deep closed fenders and tyre/road clearances; exact Factory/Widebody/Aero switching; eight paints; independent saves; three named Garage cards; preview/cancel/apply/keyboard; saved Aero on Track and Alpine Endless; virtual-gamepad acceleration and movement on both courses; Factory spawn.");
                return;
            }
            stage++; frames = 0;
        }
        catch (Exception e) { Finish(false,e.ToString()); }
    }

    private static void Track()
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.skyline.activeInHierarchy,"Skyline selected.");
        var visual = grid.skyline.GetComponent<SkylineBodyKitVisual>();
        Require(visual && visual.IsAeroStyle && visual.KitRoot.childCount == SkylineAeroStyleAuthoring.PartCount,"Saved Aero on course.");
        Require(grid.skyline.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.skyline.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.skyline.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 1,"Driving, brake lamps and single exhaust connected.");
        Paint(visual,0);
    }

    private static void CaptureDrivingViews(GameObject car)
    {
        var camera = Camera.main;
        Require(camera,"Driving camera exists.");
        string folder = "Library/SkylineAeroGameplay";
        Directory.CreateDirectory(folder);
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var position = camera.transform.position; var rotation = camera.transform.rotation;
        float aspect = camera.aspect, fov = camera.fieldOfView;
        var target = new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
        var texture = new Texture2D(1280,720,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target; camera.aspect = 1280f/720; camera.fieldOfView = 34;
            var shots = new[] {
                ("Rear",new Vector3(0,.65f,-3.8f),new Vector3(0,.28f,-.20f)),
                ("Front",new Vector3(2.6f,.72f,3.6f),new Vector3(0,.27f,.20f)),
                ("SideVent",new Vector3(2.3f,.37f,.52f),new Vector3(.5f,.24f,.48f))
            };
            foreach (var shot in shots)
            {
                camera.transform.position = car.transform.TransformPoint(shot.Item2);
                camera.transform.LookAt(car.transform.TransformPoint(shot.Item3));
                camera.Render(); camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0,0,1280,720),0,0); texture.Apply();
                File.WriteAllBytes(folder+"/"+shot.Item1+".png",texture.EncodeToPNG());
            }
        }
        finally
        {
            camera.targetTexture = oldTarget; camera.aspect = aspect; camera.fieldOfView = fov;
            camera.transform.SetPositionAndRotation(position,rotation); RenderTexture.active = oldActive;
            target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(texture);
        }
    }

    private static void Paint(SkylineBodyKitVisual visual,int option)
    {
        var block = new MaterialPropertyBlock();
        foreach (var r in visual.PaintRenderers)
        {
            r.GetPropertyBlock(block,0);
            Require(block.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.Skyline,option),"Matching paint.");
            for (int i = 1; i < r.sharedMaterials.Length; i++)
            {
                r.GetPropertyBlock(block,i);
                Require(block.GetFloat(GarageLivery.Enabled) == 0,"Fixed trim, louvers, alloy and reflector.");
            }
        }
    }

    private static void Require(bool condition,string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void OnLog(string message,string trace,LogType type)
    {
        if (message.StartsWith("ArgumentOutOfRangeException",StringComparison.Ordinal) && trace.Contains("UnityEditor.Search")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Finish(false,message+"\n"+trace);
    }
    private static void Finish(bool pass,string message)
    {
        SessionState.SetBool(Key,false); EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        if (pad != null) InputSystem.RemoveDevice(pad);
        File.WriteAllText("Library/SkylineAeroStyleValidation.result",message);
        if (pass) Debug.Log(message); else Debug.LogWarning(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
