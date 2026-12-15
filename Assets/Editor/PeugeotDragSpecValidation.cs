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

// Scene transitions and preference writes are restricted to a disposable batch project.
public static class PeugeotDragSpecValidation
{
    private const string Key = "ChasingHorizon.PeugeotDragSpecValidation";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Peugeot Drag Validation";
        ValidateSavedKit();
        RoundTrip();
        GarageChoice.Equip(GarageCar.Peugeot);
        GarageBodyKit.Save(GarageCar.Peugeot, 0);
        GarageLivery.Save(GarageCar.Peugeot, 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Tools/Chasing Horizon/Peugeot Drag Spec/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var definition = AssetDatabase.LoadAssetAtPath<PeugeotBodyKitDefinition>(PeugeotDragSpecAuthoring.ResourcePath);
        Require(definition && definition.body && definition.bodyInk && definition.kitPrefab &&
            definition.exhaustOutlets.Length == 6 && definition.exhaustDirections.Length == 6, "Complete garage definition.");
        Require(definition.wheelOffsets.All(v => v == Vector3.zero) &&
            definition.wheelScaleMultipliers.All(v => v == Vector3.one), "Original stance.");
        var car = PrefabUtility.LoadPrefabContents(PeugeotDragSpecAuthoring.KitFolder + "/Peugeot Drag Spec - Inspection.prefab");
        try
        {
            Require(car.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                car.GetComponentsInChildren<Collider>(true).Length == 0 &&
                car.GetComponentsInChildren<Rigidbody>(true).Length == 0, "Visual-only inspection assembly.");
            var kit = car.transform.Find("Car body/Peugeot Reference Drag Spec Kit");
            var report = new StringBuilder();
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>())
            {
                RedCoupeWidebodyAuthoring.ValidateMesh(f.sharedMesh, report);
                Require(AssetDatabase.Contains(f.sharedMesh) &&
                    AssetDatabase.LoadAssetAtPath<GameObject>(PeugeotDragSpecAuthoring.KitFolder + "/Parts/" + f.name + ".prefab") &&
                    f.GetComponent<Renderer>().sharedMaterials.All(m => m && m.shader && !m.shader.name.Contains("Error")),
                    "Persistent part and valid materials: " + f.name);
                if (f.name.Contains("Fender"))
                {
                    SycloneDragSpecValidation.ValidateClosedSolid(f.sharedMesh);
                    Require(f.sharedMesh.GetTriangles(0).Length == 0 &&
                        f.sharedMesh.GetTriangles(3).Length == f.sharedMesh.triangles.Length &&
                        f.GetComponent<Renderer>().sharedMaterials[3] ==
                            kit.Find("Angular Drag Front Bumper and Recessed Intake").GetComponent<Renderer>().sharedMaterials[3],
                        "All four fenders share the bumper's matte graphite material.");
                    var wheel = car.transform.Find(f.name.Contains("Front") ? "FR" : "RR");
                    ValidateFenderLiner(f.sharedMesh, wheel.localPosition, wheel.GetComponent<Renderer>().bounds.extents.y,
                        f.name.StartsWith("Left") ? -1 : 1);
                }
                if (f.name.Contains("Exhaust"))
                    Require(f.sharedMesh.GetTriangles(0).Length == 0 && f.sharedMesh.GetTriangles(2).Length > 0,
                        "Polished exhaust is not painted.");
            }
            RedCoupeWidebodyAuthoring.ValidateFit(car, kit, report, PeugeotDragSpecAuthoring.PartCount);
            var bumper = kit.Find("Angular Drag Front Bumper and Recessed Intake").GetComponent<MeshFilter>().sharedMesh;
            Require(bumper.bounds.max.z < 1.30f &&
                bumper.vertices.Where(p => Mathf.Abs(p.x) > .49f).Max(p => p.z) < 1.19f,
                "Front bumper follows the swept nose; no forward-projecting corner brick.");
            var splitter = kit.Find("Graphite Drag Front Splitter").GetComponent<MeshFilter>().sharedMesh;
            Require(splitter.bounds.max.z < 1.32f &&
                splitter.vertices.Where(p => Mathf.Abs(p.x) > .55f).Max(p => p.z) < 1.16f,
                "Splitter follows the bumper curve, without square projecting corners.");
            var stock = AssetDatabase.LoadAssetAtPath<GameObject>(PeugeotWidebodyAuthoring.Source);
            foreach (string name in new[] { "FL", "FR", "RL", "RR" })
            {
                var a = car.transform.Find(name); var b = stock.transform.Find(name);
                Require(a.localPosition == b.localPosition && a.localScale == b.localScale &&
                    a.GetComponent<MeshFilter>().sharedMesh == b.GetComponent<MeshFilter>().sharedMesh &&
                    a.GetComponent<Renderer>().sharedMaterials.SequenceEqual(b.GetComponent<Renderer>().sharedMaterials),
                    "Exact factory wheel and rim: " + name);
            }
            for (int i = 0; i < 6; i++)
            {
                var mouth = definition.exhaustOutlets[i]; var direction = definition.exhaustDirections[i];
                Require(Mathf.Sign(mouth.x) == Mathf.Sign(direction.x) && Mathf.Abs(direction.x) > .95f,
                    "Six side-facing outlets.");
                var pipe = kit.Find((i < 3 ? "Left" : "Right") + " Triple Side Exit Exhaust").GetComponent<MeshFilter>().sharedMesh;
                Require(pipe.vertices.Any(p => Vector3.Distance(p, mouth) < .040f), "Afterfire aligns with pipe mouth.");
            }
            foreach (string view in new[] { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top",
                "FrontFenderInside", "RearFenderInside", "LowFront", "LowRear" })
                Require(File.Exists(PeugeotDragSpecAuthoring.KitFolder + "/Previews/Peugeot Drag Spec-" + view + ".png"),
                    "Six inspection renders.");
            File.WriteAllText("Library/PeugeotDragSpecArtValidation.result",
                "PASS: 14 persistent parts; fenders share bumper graphite; 18 mm mounting shells and 180 mm closed wheel-well returns; inboard coverage rays; swept bumper/splitter; mesh channels/winding/materials; original wheels; tyre/road clearances; six side outlets; ten inspection views.\n" + report);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    private static void ValidateFenderLiner(Mesh mesh, Vector3 wheel, float radius, int sign)
    {
        var points = mesh.vertices;
        Require(points.Min(p => sign * p.x) < .445f && points.Max(p => sign * p.x) > .615f,
            mesh.name + ": deep return must reach inboard, not remain a thin skin.");
        var surface = new RedCoupeWidebodyAuthoring.CoupeSurface(mesh, .623f);
        foreach (float x in new[] { .46f, .50f, .56f })
            foreach (float angle in new[] { 0f, 30f, 60f, 90f, 120f, 150f, 180f })
            {
                float a = angle * Mathf.Deg2Rad;
                var origin = new Vector3(sign * x, wheel.y, wheel.z);
                var direction = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a));
                Require(surface.Ray(origin, direction, out var hit),
                    mesh.name + ": open wheel-well return at " + x + " / " + angle);
                float clearance = Vector3.Distance(origin, hit) - radius;
                Require(clearance >= .009f && clearance < .032f,
                    mesh.name + ": liner must cover the blue shell while clearing the tyre (" + clearance + ").");
            }
    }

    private static void RoundTrip()
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PeugeotWidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var lights = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var originalBody = body.sharedMesh; var originalInk = ink.sharedMesh; var originalLights = lights.sharedMesh;
            var matrix = body.transform.localToWorldMatrix;
            var wheels = new[] { "FL", "FR", "RL", "RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray();
            var rotations = wheels.Select(w => w.localRotation).ToArray();
            var meshes = wheels.Select(w => w.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var materials = wheels.Select(w => w.GetComponent<Renderer>().sharedMaterials).ToArray();
            var wheelRenderers = wheels.SelectMany(w => w.GetComponentsInChildren<Renderer>(true)).ToArray();
            var wheelVisibility = wheelRenderers.Select(r => r.enabled).ToArray();
            var afterfire = car.GetComponent<ExhaustAfterfire>();
            var outlets = afterfire.GetOutletPositions(); var directions = afterfire.GetOutletDirections();
            var handling = EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>());
            int collisions = car.GetComponentsInChildren<Collider>(true).Length;
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Peugeot, 0) && !car.GetComponent<PeugeotBodyKitVisual>(),
                "Factory allocates no kit.");
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Peugeot, 2), "Drag Spec fits.");
            var visual = car.GetComponent<PeugeotBodyKitVisual>();
            var root = visual.KitRoot;
            Require(visual.IsDragSpec && !visual.IsWidebody && root.childCount == PeugeotDragSpecAuthoring.PartCount,
                "Separate drag assembly.");
            Require(afterfire.GetOutletPositions().Length == 6 &&
                afterfire.GetOutletDirections().Count(d => d.x > .95f) == 3 &&
                afterfire.GetOutletDirections().Count(d => d.x < -.95f) == 3, "Side afterfire directions.");
            var inspection = AssetDatabase.LoadAssetAtPath<GameObject>(
                PeugeotDragSpecAuthoring.KitFolder + "/Peugeot Drag Spec - Inspection.prefab");
            var expected = inspection.transform.Find("Car body/Body").GetComponent<Renderer>().bounds;
            var actual = body.GetComponent<Renderer>().bounds;
            Require(Vector3.Distance(expected.min, actual.min) < .0001f &&
                Vector3.Distance(expected.max, actual.max) < .0001f, "Garage shell matches inspection geometry.");
            for (int i = 0; i < GarageLivery.Count; i++)
            {
                GarageLivery.Apply(car.transform, GarageCar.Peugeot, i);
                Paint(visual, i);
            }
            foreach (int option in new[] { 1, 2, 0, 2, 1, 0, 1, 2, 2, 0 })
            {
                Require(GarageBodyKit.Apply(car.transform, GarageCar.Peugeot, option) && visual.Option == option, "Three-way switch.");
                if (option == 2)
                {
                    Require(visual.KitRoot == root, "Repeated fitting reuses assembly.");
                    for (int i = 0; i < 4; i++)
                        Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i],
                            "Drag restores original wheel stance after Widebody.");
                }
                if (option == 1)
                    Require(afterfire.GetOutletPositions().Length == 1 &&
                        afterfire.GetOutletDirections().Single() == Vector3.back, "Widebody retains rear-facing single exhaust.");
            }
            Require(body.sharedMesh == originalBody && ink.sharedMesh == originalInk && !root.gameObject.activeSelf,
                "Exact Factory shell and panel ink.");
            Require(lights.sharedMesh == originalLights && body.transform.localToWorldMatrix == matrix &&
                car.GetComponentsInChildren<Collider>(true).Length == collisions &&
                EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>()) == handling, "Original lamps, transforms, collisions and handling.");
            for (int i = 0; i < 4; i++)
                Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i] &&
                    wheels[i].localRotation == rotations[i] && wheels[i].GetComponent<MeshFilter>().sharedMesh == meshes[i] &&
                    wheels[i].GetComponent<Renderer>().sharedMaterials.SequenceEqual(materials[i]), "Exact original wheels.");
            for (int i = 0; i < wheelRenderers.Length; i++)
                Require(wheelRenderers[i].enabled == wheelVisibility[i], "Original child rims remain visible.");
            Require(afterfire.GetOutletPositions().SequenceEqual(outlets) && afterfire.GetOutletDirections().SequenceEqual(directions),
                "Exact factory exhaust restoration.");
            var previous = Enum.GetValues(typeof(GarageCar)).Cast<GarageCar>().ToDictionary(c => c, GarageBodyKit.Get);
            GarageBodyKit.Save(GarageCar.Peugeot, 2);
            foreach (var pair in previous.Where(p => p.Key != GarageCar.Peugeot))
                Require(GarageBodyKit.Get(pair.Key) == pair.Value, "Peugeot save leaves other cars untouched.");
        }
        finally { Object.DestroyImmediate(car); }
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Key, false)) return;
        stage = frames = 0; started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick; Application.logMessageReceived += OnLog;
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > 240) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 30) return;
        try
        {
            if (stage == 0)
            {
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                menu.OpenGarage(); menu.PreviewGarageIndex(7); menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                Require(cards.Length == 3, "Three Peugeot Body Kit cards.");
                menu.PreviewBodyKit(2);
                Require(menu.displayCar.GetComponent<PeugeotBodyKitVisual>().IsDragSpec && GarageBodyKit.Get(GarageCar.Peugeot) == 0,
                    "Preview does not save.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<PeugeotBodyKitVisual>().Option == 0, "Cancel restores Factory.");
                menu.OpenCustomize(); menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                cards[2].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.Peugeot) == 2, "Drag card saves.");
                menu.NavigateHorizontal(true);
                Require(menu.displayCar.GetComponent<PeugeotBodyKitVisual>().Option == 0, "Keyboard wraps to Factory.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<PeugeotBodyKitVisual>().IsDragSpec, "Cancel restores saved Drag Spec.");
                menu.OpenCustomize(); menu.customizeCategories[0].onClick.Invoke(); menu.ChooseLivery(3);
                Paint(menu.displayCar.GetComponent<PeugeotBodyKitVisual>(), 3);
                menu.ChooseLivery(0);
                Paint(menu.displayCar.GetComponent<PeugeotBodyKitVisual>(), 0);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Peugeot) == 1, "Apply Widebody.");
                menu.PreviewBodyKit(2); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Peugeot) == 2, "Apply Drag Spec.");
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(), "opencode", "peugeot-drag-spec-menu.png"), true);
                GarageChoice.Equip(GarageCar.Peugeot); SceneManager.LoadScene("Track");
            }
            else if (stage == 2) { Track(); SceneManager.LoadScene("Alpine Endless"); }
            else if (stage == 3) { Track(); GarageBodyKit.Save(GarageCar.Peugeot, 0); SceneManager.LoadScene("Track"); }
            else
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.peugeot.activeInHierarchy && !grid.peugeot.GetComponent<PeugeotBodyKitVisual>(), "Factory course spawn.");
                Finish(true, "PASS: 14 baked parts; swept front bumper/splitter unchanged; fenders match bumper graphite under all eight paints; closed 180 mm inboard wheel-well returns and 18 mm mounting shells; original wheels/rims/stance and physics; Factory/Widebody/Drag switching; six side-facing outlets; independent saves; Garage preview/cancel/apply/cards/keyboard; saved Drag Spec on Track and Alpine Endless; exact Factory restoration.");
            }
            stage++; frames = 0;
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void Track()
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.peugeot.activeInHierarchy, "Peugeot selected on course.");
        var visual = grid.peugeot.GetComponent<PeugeotBodyKitVisual>();
        Require(visual && visual.IsDragSpec && visual.KitRoot.childCount == PeugeotDragSpecAuthoring.PartCount, "Saved Drag Spec on course.");
        Require(grid.peugeot.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.peugeot.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.peugeot.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 6, "Driving, lights, six exhausts.");
        Paint(visual, 0);
    }

    private static void Paint(PeugeotBodyKitVisual visual, int option)
    {
        var properties = new MaterialPropertyBlock();
        foreach (var r in visual.PaintRenderers)
        {
            if (r.name.Contains("Fender"))
                Require(r.GetComponent<MeshFilter>().sharedMesh.GetTriangles(0).Length == 0 &&
                    r.sharedMaterials[3] == visual.KitRoot.Find("Angular Drag Front Bumper and Recessed Intake")
                        .GetComponent<Renderer>().sharedMaterials[3],
                    "Wheel fenders retain the same graphite material as the bumper for every paint option.");
            r.GetPropertyBlock(properties, 0);
            Require(properties.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.Peugeot, option), "Kit follows paint.");
            for (int i = 1; i < r.sharedMaterials.Length; i++)
            {
                r.GetPropertyBlock(properties, i);
                Require(properties.GetFloat(GarageLivery.Enabled) == 0, "Graphite, lamps and alloy stay fixed.");
            }
        }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void OnLog(string message, string trace, LogType type)
    {
        if (message.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) && trace.Contains("UnityEditor.Search")) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Finish(false, message + "\n" + trace);
    }
    private static void Finish(bool pass, string message)
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        File.WriteAllText("Library/PeugeotDragSpecValidation.result", message);
        if (pass) Debug.Log(message); else Debug.LogWarning(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
