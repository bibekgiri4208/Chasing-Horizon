using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Preferences and scene changes are restricted to a disposable batch project.
public static class SycloneDragSpecValidation
{
    private const string Key = "ChasingHorizon.SycloneDragSpecValidation";
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        PlayerSettings.companyName = "Chasing Horizon Drag Spec Validation";
        ValidateSavedKit();
        RoundTrip();
        GarageChoice.Equip(GarageCar.Syclone);
        GarageBodyKit.Save(GarageCar.Syclone, GarageBodyKit.Factory);
        GarageLivery.Save(GarageCar.Syclone, 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Tools/Chasing Horizon/Syclone Drag Spec/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var definition = AssetDatabase.LoadAssetAtPath<SycloneBodyKitDefinition>(SycloneDragSpecAuthoring.ResourcePath);
        Require(definition && definition.body && definition.bodyInk && definition.kitPrefab &&
            definition.wheelMeshes.Length == 0 && definition.wheelMaterials.Length == 0 &&
            definition.exhaustOutlets.Length == 6 && definition.exhaustDirections.Length == 6, "Complete garage definition.");
        var car = PrefabUtility.LoadPrefabContents(SycloneDragSpecAuthoring.KitFolder + "/Syclone Drag Spec - Inspection.prefab");
        try
        {
            Require(car.GetComponentsInChildren<MonoBehaviour>(true).Length == 0 &&
                car.GetComponentsInChildren<Collider>(true).Length == 0 &&
                car.GetComponentsInChildren<Rigidbody>(true).Length == 0, "Inspection is visual only.");
            var kit = car.transform.Find("Car body/Syclone Reference Drag Spec Kit");
            var report = new StringBuilder();
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>())
            {
                RedCoupeWidebodyAuthoring.ValidateMesh(f.sharedMesh, report);
                Require(AssetDatabase.Contains(f.sharedMesh) &&
                    f.GetComponent<Renderer>().sharedMaterials.All(m => m && m.shader && !m.shader.name.Contains("Error")),
                    "Persistent mesh and valid materials: " + f.name);
                if (f.name.Contains("Fender") || f.name.Contains("Skirt") || f.name.Contains("Exhaust") || f.name.Contains("Scoop"))
                    Require(f.sharedMesh.GetTriangles(0).Length == 0, "Graphite and metal must not recolor.");
            }
            RedCoupeWidebodyAuthoring.ValidateFit(car, kit, report, SycloneDragSpecAuthoring.PartCount);
            var stock = AssetDatabase.LoadAssetAtPath<GameObject>(SycloneWidebodyAuthoring.Source);
            var source = SycloneWidebodyAuthoring.VehicleMesh(stock);
            try { ValidateReferenceFit(car, new RedCoupeWidebodyAuthoring.CoupeSurface(source, .55f)); }
            finally { Object.DestroyImmediate(source); }
            for (int i = 0; i < 6; i++)
            {
                var mouth = definition.exhaustOutlets[i];
                var direction = definition.exhaustDirections[i];
                Require(Mathf.Sign(mouth.x) == Mathf.Sign(direction.x) && Mathf.Abs(direction.x) > .95f,
                    "Side exhaust directions point outward.");
                var f = kit.Find((i < 3 ? "Left" : "Right") + " Triple Side Exit Exhaust").GetComponent<MeshFilter>();
                Require(f.sharedMesh.vertices.Any(p => Vector3.Distance(p, mouth) < .039f), "Outlet aligns with pipe mouth.");
            }
            foreach (string view in new[] { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" })
                Require(File.Exists(SycloneDragSpecAuthoring.KitFolder + "/Previews/Syclone Drag Spec-" + view + ".png"), "Six inspection views.");
            File.WriteAllText("Library/SycloneDragSpecArtValidation.result", "PASS: baked meshes, materials, four tyre clearances, road clearance, six side outlets and previews.\n" + report);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    internal static void ValidateClosedSolid(Mesh mesh)
    {
        var points = mesh.vertices; var triangles = mesh.triangles;
        var edges = new Dictionary<string, (int count, int direction)>();
        string Key(Vector3 p) => Vector3Int.RoundToInt(p * 100000).ToString();
        for (int i = 0; i < triangles.Length; i += 3)
            for (int j = 0; j < 3; j++)
            {
                string a = Key(points[triangles[i + j]]), b = Key(points[triangles[i + (j + 1) % 3]]);
                bool forward = string.CompareOrdinal(a, b) < 0;
                string key = forward ? a + "|" + b : b + "|" + a;
                edges.TryGetValue(key, out var edge);
                edges[key] = (edge.count + 1, edge.direction + (forward ? 1 : -1));
            }
        var invalid = edges.Where(pair => pair.Value.count != 2 || pair.Value.direction != 0).ToArray();
        Require(invalid.Length == 0, mesh.name + " has open or incorrectly wound edges: " +
            string.Join("; ", invalid.Take(4).Select(pair => pair.Key + " " + pair.Value)));
        double signedVolume = 0;
        for (int i = 0; i < triangles.Length; i += 3)
            signedVolume += Vector3.Dot(points[triangles[i]],
                Vector3.Cross(points[triangles[i + 1]], points[triangles[i + 2]])) / 6.0;
        Require(signedVolume > 1e-9, mesh.name + " must face outward, not form an inside-out closed shell.");
    }

    internal static void ValidateReferenceFit(GameObject car, RedCoupeWidebodyAuthoring.CoupeSurface hood)
    {
        var kit = car.transform.Find("Car body/Syclone Reference Drag Spec Kit");
        foreach (var f in kit.GetComponentsInChildren<MeshFilter>().Where(f => f.name.Contains("Fender")))
        {
            ValidateClosedSolid(f.sharedMesh);
            var wheel = car.transform.Find(f.name.StartsWith("Left") ? "FL" : "FR");
            if (f.name.Contains("Rear")) wheel = car.transform.Find(f.name.StartsWith("Left") ? "RL" : "RR");
            var bounds = wheel.GetComponent<Renderer>().bounds;
            float tyreOuter = Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x));
            float fenderOuter = f.sharedMesh.vertices.Max(p => Mathf.Abs(p.x));
            Require(fenderOuter <= SycloneDragSpecAuthoring.FenderLipHalfWidth + .00001f &&
                fenderOuter <= tyreOuter + .018f,
                f.name + " must remain stock-width trim, not a widebody extension.");
            Require(f.sharedMesh.bounds.size.z < bounds.size.z + .155f,
                f.name + " must have a slim wheel-arch band rather than a broad overfender.");
            var surface = new RedCoupeWidebodyAuthoring.CoupeSurface(f.sharedMesh, .55f);
            int sign = f.name.StartsWith("Left") ? -1 : 1;
            var sample = new Vector3(0, bounds.center.y + bounds.extents.y + .065f, bounds.center.z);
            Require(surface.Ray(sample + Vector3.right * sign * 2, Vector3.left * sign, out var outside) &&
                surface.Ray(sample, Vector3.right * sign, out var inside) &&
                Mathf.Abs(outside.x - inside.x) >= BodyKitFenderLinerAuthoring.MountThickness - .001f,
                f.name + " has substantial closed inner/outer returns visible with backface culling.");
        }
        var scoop = kit.Find("High Rise Hood Scoop and Hood Pins").GetComponent<MeshFilter>().sharedMesh;
        ValidateClosedSolid(scoop);
        var points = scoop.vertices;
        var stations = SycloneDragSpecAuthoring.ScoopStations;
        foreach (float z in stations)
            foreach (int sign in new[] { -1, 1 })
            {
                float x = sign * SycloneDragSpecAuthoring.ScoopWidth(z);
                float baseY = points.Where(p => Mathf.Abs(p.x - x) < .00001f && Mathf.Abs(p.z - z) < .00001f).Min(p => p.y);
                Require(Mathf.Abs(baseY - (hood.Top(x, z) - .002f)) < .00002f, "Intake flange contacts both sides of the actual hood.");
            }
        for (int i = 0; i < stations.Length - 1; i++)
            foreach (int sign in new[] { -1, 1 })
                for (int j = 0; j <= 20; j++)
                {
                    float a = stations[i], b = stations[i + 1], t = j / 20f;
                    float x0 = sign * SycloneDragSpecAuthoring.ScoopWidth(a), x1 = sign * SycloneDragSpecAuthoring.ScoopWidth(b);
                    float edgeY = Mathf.Lerp(hood.Top(x0, a), hood.Top(x1, b), t) - .002f;
                    Require(edgeY - hood.Top(Mathf.Lerp(x0, x1, t), Mathf.Lerp(a, b, t)) <= .0005f,
                        "No visible hood-to-intake gaps between flange samples.");
                }
        var spoiler = kit.Find("Paintable Cab Hatch Spoiler").GetComponent<MeshFilter>().sharedMesh;
        ValidateClosedSolid(spoiler);
        Require(spoiler.bounds.size.x <= .92f && spoiler.bounds.size.z <= .122f,
            "Spoiler stays within the cab width and has a short reference-style overhang.");
        Require(kit.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).All(m => !m.HasProperty("_Cull") || m.GetFloat("_Cull") == 2),
            "Solid geometry, not disabled backface culling.");
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(SycloneWidebodyAuthoring.Source);
        foreach (string name in new[] { "FL", "FR", "RL", "RR" })
        {
            var wheel = car.transform.Find(name); var original = stock.transform.Find(name);
            Require(wheel.GetComponent<MeshFilter>().sharedMesh == original.GetComponent<MeshFilter>().sharedMesh &&
                wheel.GetComponent<Renderer>().sharedMaterials.SequenceEqual(original.GetComponent<Renderer>().sharedMaterials) &&
                wheel.localPosition == original.localPosition && wheel.localScale == original.localScale,
                "Inspection retains exact original wheel mesh, materials and stance.");
            foreach (var r in wheel.GetComponentsInChildren<Renderer>(true))
                Require(r.enabled == original.GetComponentsInChildren<Renderer>(true).Single(s => s.name == r.name).enabled,
                    "Original child rims remain visible.");
        }
    }

    internal static void RenderSurfaceInspection(GameObject car)
    {
        var kit = car.transform.Find("Car body/Syclone Reference Drag Spec Kit");
        foreach (string name in new[] { "Right Smooth Rear Drag Fender", "High Rise Hood Scoop and Hood Pins" })
        {
            var part = kit.Find(name);
            var preview = new PreviewRenderUtility();
            try
            {
                var visual = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                visual.GetComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                visual.GetComponent<MeshRenderer>().sharedMaterials = part.GetComponent<Renderer>().sharedMaterials;
                preview.AddSingleGO(visual);
                var bounds = visual.GetComponent<Renderer>().bounds;
                preview.camera.nearClipPlane = .01f; preview.camera.farClipPlane = 10;
                preview.camera.orthographic = true;
                preview.camera.orthographicSize = name.Contains("Fender") ? .34f : .26f;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.12f, .15f, .19f);
                preview.ambientColor = new Color(.5f, .5f, .5f);
                preview.lights[0].intensity = 1.5f;
                preview.lights[0].transform.rotation = Quaternion.Euler(-35, 40, 0);
                preview.lights[1].intensity = 1;
                preview.lights[1].transform.rotation = Quaternion.Euler(30, -140, 0);
                preview.camera.transform.position = bounds.center + new Vector3(-.6f, -.32f, -.7f);
                preview.camera.transform.LookAt(bounds.center);
                preview.BeginStaticPreview(new Rect(0, 0, 1280, 960));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes(SycloneDragSpecAuthoring.KitFolder + "/Previews/Syclone Drag Spec-" +
                    (name.Contains("Fender") ? "FenderInside" : "ScoopUnderside") + ".png", texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            finally { preview.Cleanup(); }
        }
    }

    private static void RoundTrip()
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SycloneWidebodyAuthoring.Source));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            var lights = car.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>();
            var originalBody = body.sharedMesh; var originalInk = ink.sharedMesh; var originalLights = lights.sharedMesh;
            var wheels = new[] { "FL", "FR", "RL", "RR" }.Select(n => car.transform.Find(n)).ToArray();
            var positions = wheels.Select(w => w.localPosition).ToArray();
            var scales = wheels.Select(w => w.localScale).ToArray();
            var rotations = wheels.Select(w => w.localRotation).ToArray();
            var meshes = wheels.Select(w => w.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var materials = wheels.Select(w => w.GetComponent<Renderer>().sharedMaterials).ToArray();
            var renderers = wheels.SelectMany(w => w.GetComponentsInChildren<Renderer>(true)).ToArray();
            var enabled = renderers.Select(r => r.enabled).ToArray();
            var afterfire = car.GetComponent<ExhaustAfterfire>();
            var outlets = afterfire.GetOutletPositions(); var directions = afterfire.GetOutletDirections();
            var controller = EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>());
            var bodyTransform = body.transform.localToWorldMatrix;
            int colliders = car.GetComponentsInChildren<Collider>(true).Length;
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Syclone, 0) && !car.GetComponent<SycloneBodyKitVisual>(), "Factory allocates no kit.");
            Require(GarageBodyKit.Apply(car.transform, GarageCar.Syclone, 2), "Drag Spec fits.");
            var visual = car.GetComponent<SycloneBodyKitVisual>();
            var dragRoot = visual.KitRoot;
            Require(visual.IsDragSpec && !visual.IsWidebody && dragRoot.childCount == SycloneDragSpecAuthoring.PartCount, "Separate Drag Spec assembly.");
            void OriginalWheels()
            {
                for (int i = 0; i < 4; i++)
                    Require(wheels[i].GetComponent<MeshFilter>().sharedMesh == meshes[i] &&
                        wheels[i].GetComponent<Renderer>().sharedMaterials.SequenceEqual(materials[i]) &&
                        wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i],
                        "Drag Spec uses exact original wheels, materials, size and stance.");
                for (int i = 0; i < renderers.Length; i++) Require(renderers[i].enabled == enabled[i], "Original rims stay visible.");
            }
            OriginalWheels();
            Require(afterfire.GetOutletPositions().Length == 6 && afterfire.GetOutletDirections().Any(d => d.x > .9f) &&
                afterfire.GetOutletDirections().Any(d => d.x < -.9f), "Six correctly aimed side outlets.");
            Require(lights.sharedMesh == originalLights && body.transform.localToWorldMatrix == bodyTransform &&
                car.GetComponentsInChildren<Collider>(true).Length == colliders &&
                EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>()) == controller, "Original brake lights, collisions and handling.");
            for (int i = 0; i < GarageLivery.Count; i++)
            {
                GarageLivery.Apply(car.transform, GarageCar.Syclone, i);
                Paint(visual, i);
            }
            foreach (int option in new[] { 1, 2, 0, 2, 1, 0, 1, 2, 2, 0 })
            {
                Require(GarageBodyKit.Apply(car.transform, GarageCar.Syclone, option), "Three-way switch.");
                Require(visual.Option == option, "Correct option.");
                if (option == 2)
                {
                    Require(visual.KitRoot == dragRoot, "Reuses baked drag assembly.");
                    OriginalWheels();
                }
            }
            Require(!dragRoot.gameObject.activeSelf && body.sharedMesh == originalBody && ink.sharedMesh == originalInk,
                "Factory restores exact body/ink.");
            for (int i = 0; i < 4; i++)
                Require(wheels[i].localPosition == positions[i] && wheels[i].localScale == scales[i] &&
                    wheels[i].localRotation == rotations[i] && wheels[i].GetComponent<MeshFilter>().sharedMesh == meshes[i] &&
                    wheels[i].GetComponent<Renderer>().sharedMaterials.SequenceEqual(materials[i]), "Factory restores complete wheels.");
            for (int i = 0; i < renderers.Length; i++) Require(renderers[i].enabled == enabled[i], "Factory restores child rims.");
            Require(afterfire.GetOutletPositions().SequenceEqual(outlets) && afterfire.GetOutletDirections().SequenceEqual(directions),
                "Factory restores exhaust positions and directions.");
            GarageBodyKit.Save(GarageCar.Syclone, 2);
            foreach (GarageCar other in Enum.GetValues(typeof(GarageCar)))
            {
                if (other == GarageCar.Syclone) continue;
                int count = other == GarageCar.Peugeot || other == GarageCar.BmwM3 || other == GarageCar.LancerEvo ||
                    other == GarageCar.Skyline || other == GarageCar.RedCoupe ? 3 : 2;
                Require(GarageBodyKit.CountFor(other) == count && GarageBodyKit.Clamp(other, 2) == count - 1,
                    "Other cars keep their own available body kit slots.");
                GarageBodyKit.Save(other, 0);
                Require(GarageBodyKit.Get(other) == 0 && GarageBodyKit.Get(GarageCar.Syclone) == 2, "Independent saves.");
            }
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
                menu.OpenGarage(); menu.PreviewGarageIndex(6); menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                var cards = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                Require(cards.Length == 3, "Three Syclone kit cards.");
                menu.PreviewBodyKit(2);
                Require(menu.displayCar.GetComponent<SycloneBodyKitVisual>().IsDragSpec && GarageBodyKit.Get(GarageCar.Syclone) == 0,
                    "Preview does not save.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<SycloneBodyKitVisual>().Option == 0, "Cancel restores Factory.");
                menu.OpenCustomize(); menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                cards[2].onClick.Invoke();
                Require(GarageBodyKit.Get(GarageCar.Syclone) == 2, "Drag card saves.");
                menu.NavigateHorizontal(true);
                Require(menu.displayCar.GetComponent<SycloneBodyKitVisual>().Option == 0, "Keyboard wraps to Factory.");
                menu.CloseCustomize();
                Require(menu.displayCar.GetComponent<SycloneBodyKitVisual>().IsDragSpec, "Cancel restores saved Drag Spec.");
                menu.OpenCustomize(); menu.customizeCategories[0].onClick.Invoke(); menu.ChooseLivery(3);
                Paint(menu.displayCar.GetComponent<SycloneBodyKitVisual>(), 3);
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                menu.PreviewBodyKit(1); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Syclone) == 1, "Apply Widebody.");
                menu.PreviewBodyKit(2); menu.ApplyCustomize();
                Require(GarageBodyKit.Get(GarageCar.Syclone) == 2, "Apply Drag Spec.");
            }
            else if (stage == 1)
            {
                MainMenuBuilder.CapturePreview();
                File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                    Path.Combine(Path.GetTempPath(), "opencode", "syclone-drag-spec-menu.png"), true);
                var menu = Object.FindAnyObjectByType<MainMenuController>();
                menu.CloseCustomize(); menu.PreviewGarageIndex(0); menu.OpenCustomize();
                menu.customizeCategories[MainMenuController.BodyKitCategory].onClick.Invoke();
                Require(menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>().Length == 2,
                    "Other cars hide Drag Spec card.");
                GarageChoice.Equip(GarageCar.Syclone); SceneManager.LoadScene("Track");
            }
            else if (stage == 2) { Track(); SceneManager.LoadScene("Alpine Endless"); }
            else if (stage == 3) { Track(); GarageBodyKit.Save(GarageCar.Syclone, 0); SceneManager.LoadScene("Track"); }
            else
            {
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                Require(grid.syclone.activeInHierarchy && !grid.syclone.GetComponent<SycloneBodyKitVisual>(), "Factory course spawn.");
                Finish(true, "PASS: 13 baked parts; exact original wheels/rims/materials/stance; closed two-sided fender solids; closed hood-conforming intake; compact cab spoiler; mesh channels/materials/fit; Factory-Widebody-Drag round trips; original handling/collisions/brake lights; eight paints; six side-facing afterfire outlets; isolated saves; Garage cards/keyboard/preview/cancel/apply; Drag Spec on Track and Alpine Endless; Factory restoration.");
            }
            stage++; frames = 0;
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void Track()
    {
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        Require(grid && grid.syclone.activeInHierarchy, "Syclone selected on course.");
        var visual = grid.syclone.GetComponent<SycloneBodyKitVisual>();
        Require(visual && visual.IsDragSpec && visual.KitRoot.childCount == SycloneDragSpecAuthoring.PartCount, "Saved Drag Spec on course.");
        Require(grid.syclone.GetComponent<ArcadeCarController>().isActiveAndEnabled &&
            grid.syclone.GetComponent<CarBrakeLights>().isActiveAndEnabled &&
            grid.syclone.GetComponent<ExhaustAfterfire>().GetOutletPositions().Length == 6, "Driving, lights and exhaust connected.");
        Paint(visual, 3);
        ValidateAfterfire(grid.syclone.GetComponent<ExhaustAfterfire>());
    }

    private static void ValidateAfterfire(ExhaustAfterfire afterfire)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ExhaustAfterfire);
        type.GetMethod("CreateEffects", flags).Invoke(afterfire, null);
        for (int i = 0; i < 6; i++)
            type.GetMethod("Burst", flags).Invoke(afterfire, new object[] { i, .5f, false });
        type.GetMethod("UpdateFlames", flags).Invoke(afterfire, new object[] { .016f, 1f });
        var packets = (Array)type.GetField("flames", flags).GetValue(afterfire);
        var directions = afterfire.GetOutletDirections();
        var block = new MaterialPropertyBlock();
        for (int i = 0; i < 6; i++)
        {
            var packet = packets.GetValue(i * 5);
            var packetType = packet.GetType();
            var renderer = (MeshRenderer)packetType.GetField("renderer").GetValue(packet);
            renderer.GetPropertyBlock(block);
            Vector4 axis = block.GetVector(Shader.PropertyToID("_BurstAxis"));
            var expected = afterfire.transform.TransformDirection(directions[i]);
            Require(renderer.enabled && Vector3.Dot(new Vector3(axis.x, axis.y, axis.z), expected) > .999f,
                "Ignition flash and shader point out of each side-exit pipe.");
        }
        // Switching kits must clear all emitted packets as well as restore the original outlets.
        var outlets = afterfire.GetOutletPositions();
        afterfire.SetOutletPositions(outlets, directions);
        Require(type.GetField("flames", flags).GetValue(afterfire) == null, "Switching exhaust releases active effects.");
    }

    private static void Paint(SycloneBodyKitVisual visual, int option)
    {
        var properties = new MaterialPropertyBlock();
        foreach (var r in visual.PaintRenderers)
        {
            r.GetPropertyBlock(properties, 0);
            Require(properties.GetColor(GarageLivery.PaintColor) == GarageLivery.ColorFor(GarageCar.Syclone, option), "Kit follows paint.");
            for (int i = 1; i < r.sharedMaterials.Length; i++)
            {
                r.GetPropertyBlock(properties, i);
                Require(properties.GetFloat(GarageLivery.Enabled) == 0, "Trim and alloy remain fixed.");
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
        File.WriteAllText("Library/SycloneDragSpecValidation.result", message);
        if (pass) Debug.Log(message); else Debug.LogWarning(message);
        EditorApplication.Exit(pass ? 0 : 1);
    }
}
