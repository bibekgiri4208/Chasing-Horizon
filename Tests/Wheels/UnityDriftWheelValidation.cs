using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Object = UnityEngine.Object;

// Copy to Assets/Editor of a disposable project. Run without -quit.
public static class UnityDriftWheelValidation
{
    private const string Running = "DriftWheelValidation.Running";
    private static readonly string[] Names = { "FL", "FR", "RL", "RR" };
    private static readonly string[] Prefabs = {
        "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline", "Syclone", "Peugeot",
        "Porsche 911", "Dodge Viper"
    };
    private static readonly float[] Depths = {
        .14f, .28f, .12f, .08f, .13f, .10f, .18f, .12f,
        .14f, .12f, .16f, .12f, .14f, .13f, .16f, .12f
    };
    private static int stage, frames;
    private static double started, menuReady;
    private static readonly List<string> results = new();

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch project.");
        try
        {
            PlayerSettings.companyName = "Chasing Horizon Drift Wheel Validation";
            DriftWheelAuthoring.Build();
            ValidateFitment();
            UnityDriftWheelDepthValidation.CaptureCurrent();
            UnityFactoryWheelInspection.Run();
            CaptureModels();
            File.WriteAllLines("DriftWheelFitment.result", results);
            EnterMenu();
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    // Validate the existing pack without regenerating approved models/materials.
    public static void RunMenu()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch project.");
        try
        {
            PlayerSettings.companyName = "Chasing Horizon Drift Wheel Validation";
            ValidateFitment();
            File.WriteAllLines("DriftWheelFitment.result", results);
            EnterMenu();
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void EnterMenu()
    {
        GarageChoice.Equip(GarageCar.RedCoupe);
        foreach (GarageCar car in Enum.GetValues(typeof(GarageCar)))
        {
            GarageWheels.Save(car, 0);
            GarageBodyKit.Save(car, 0);
        }
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void ValidateFitment()
    {
        int combinations = 0;
        var definition = Resources.Load<DriftWheelDefinition>("Garage/DriftWheels");
        Require(GarageWheels.Count == 17 && definition.designs.Length == 16,
            "Sixteen additional rims plus Factory, with append-only saved IDs");
        // PDF counts are estimates; real raised hardware / drilled wells add
        // geometry. Keep a strict low-poly cap without flattening those parts.
        foreach (var material in definition.materials)
            Require(!material.GetTexture("_BaseMap"), "Equipped rims use solid materials, not rim photographs");
        for (int i = 0; i < definition.designs.Length; i++)
        {
            var mesh = definition.designs[i];
            Require(mesh.triangles.Length / 3 <= (i == 11 ? 2400 : 1500),
                mesh.name + " stays low-poly with volumetric hardware");
            Require(mesh.name == GarageWheels.Name(i + 1) && mesh.uv2.Length == mesh.vertexCount &&
                mesh.subMeshCount == 5 && Vector3.Distance(mesh.bounds.size, new Vector3(2, 2, 1)) < .00001f,
                mesh.name + " matches the shared normalized fit and material contract");
            Require(Mathf.Approximately(GarageWheels.HubRecess(i + 1), Depths[i]), "Authored recess metadata agrees");
            var positions = mesh.vertices;
            var anchors = mesh.uv2;
            var face = positions.Where((p, v) => anchors[v].x > .5f).ToArray();
            Require(face.Max(v => v.z) - face.Min(v => v.z) >= Depths[i] + .055f,
                mesh.name + " has substantial axial geometry, not a thin silhouette");
            float hubFront = .5f - Depths[i];
            Require(Mathf.Abs(FrontDepth(mesh, Vector2.zero) - hubFront - .025f) < .001f,
                mesh.name + " center cap is a raised solid");
            for (int lug = 0; lug < 5; lug++)
            {
                float angle = (90 + lug * 72) * Mathf.Deg2Rad;
                float depth = FrontDepth(mesh, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .21f);
                Require(depth < hubFront - .005f && depth > hubFront - .04f,
                    mesh.name + " has recessed 3D lug hardware rather than a front-face disc");
            }
            results.Add(mesh.name + ": " + mesh.triangles.Length / 3 + " triangles");
        }
        foreach (int option in new[] { 11, 14, 15, 16 })
        {
            int holes = option == 11 ? 4 : option == 14 ? 5 : option == 15 ? 12 : 3;
            float radius = option == 11 ? .61f : option == 14 ? .69f : option == 15 ? .775f : .63f;
            for (int h = 0; h < holes; h++)
            {
                float angle = (90 + (h + (option == 11 || option == 15 ? .5f : 0)) * 360f / holes) * Mathf.Deg2Rad;
                Require(float.IsNegativeInfinity(FrontDepth(definition.designs[option - 1],
                    new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius)),
                    GarageWheels.Name(option) + " opening " + h + " passes completely through the solid face");
            }
        }
        foreach (GarageCar type in Enum.GetValues(typeof(GarageCar)))
        {
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefab/Cars/" + Prefabs[Array.IndexOf((GarageCar[])Enum.GetValues(typeof(GarageCar)), type)] + ".prefab"));
            try
            {
                var wheels = Names.Select(n => car.transform.Find(n)).ToArray();
                var rims = wheels.Select(w => w.GetComponentsInChildren<MeshFilter>(true)
                    .First(f => f.name == "WheelsBase" || f.name.StartsWith("RIM_"))).ToArray();
                var tireFilters = wheels.Select(w => w.GetComponentsInChildren<MeshFilter>(true)
                    .First(f => !f.name.StartsWith("RIM_") && f.name != "WheelsBase")).ToArray();
                var tireMeshes = tireFilters.Select(f => f.sharedMesh).ToArray();
                int colliders = car.GetComponentsInChildren<Collider>(true).Length;
                for (int kit = 0; kit < GarageBodyKit.CountFor(type); kit++)
                {
                    Require(GarageBodyKit.Apply(car.transform, type, kit), type + " kit fits");
                    bool dragEvo = type == GarageCar.LancerEvo && kit == GarageBodyKit.DragSpec;
                    var slick = dragEvo ? Resources.Load<LancerEvoBodyKitDefinition>("Garage/LancerEvoDragSpec").rearSlick : null;
                    var positions = wheels.Select(w => w.localPosition).ToArray();
                    var rotations = wheels.Select(w => w.localRotation).ToArray();
                    var scales = wheels.Select(w => w.localScale).ToArray();
                    for (int option = 1; option < GarageWheels.Count; option++)
                    {
                        Require(GarageWheels.Apply(car.transform, option), type + " wheel fits");
                        for (int i = 0; i < 4; i++)
                        {
                            Require(wheels[i].localPosition == positions[i] && wheels[i].localRotation == rotations[i] &&
                                wheels[i].localScale == scales[i], "Rim swap cannot alter stance");
                            bool fixedRear = dragEvo && i >= 2;
                            Require(tireFilters[i].sharedMesh == (fixedRear ? slick : tireMeshes[i]) &&
                                tireFilters[i].GetComponent<Renderer>().enabled, "Kit tire retained during rim changes");
                            if (fixedRear) Require(slick && !rims[i].gameObject.activeSelf, "No custom rim over the Evo slick");
                            var fitted = rims[i].transform.Find("Equipped drift rim").GetComponent<MeshFilter>();
                            var barrel = rims[i].transform.Find("Factory rim barrel").GetComponent<MeshFilter>();
                            var visual = car.GetComponent<DriftWheelVisual>();
                            var profile = visual.FactoryProfile(i);
                            Bounds expected = rims[i].sharedMesh.bounds;
                            var points = fitted.sharedMesh.vertices.Select(v =>
                                rims[i].transform.InverseTransformPoint(fitted.transform.TransformPoint(v))).ToArray();
                            var actual = new Bounds(points[0], Vector3.zero);
                            foreach (var point in points) actual.Encapsulate(point);
                            foreach (var point in barrel.sharedMesh.vertices)
                                actual.Encapsulate(rims[i].transform.InverseTransformPoint(barrel.transform.TransformPoint(point)));
                            Require(Vector3.Distance(actual.min, expected.min) < .0001f &&
                                Vector3.Distance(actual.max, expected.max) < .0001f,
                                type + " / " + kit + " / " + option + " exact original rim envelope including retained barrel");
                            Require(barrel.sharedMesh == profile.barrel && barrel.gameObject.activeSelf &&
                                barrel.GetComponent<MeshRenderer>().sharedMaterials.SequenceEqual(rims[i].GetComponent<MeshRenderer>().sharedMaterials),
                                "Factory tire-contact lip, thickness, original UVs and inner shading retained");
                            Require(fitted.sharedMesh.GetIndexCount(3) == 0, "No generic barrel overlaid on the factory shell");
                            Require(Quaternion.Angle(fitted.transform.localRotation, profile.rotation) < .01f,
                                "Factory profile and outward face use the same import frame");
                            Require(!rims[i].GetComponent<Renderer>().enabled && fitted.gameObject.activeSelf,
                                "No overlapping factory rim");
                            float fittedHub = visual.FittedHubPlane(i);
                            int hub = Array.FindIndex(fitted.sharedMesh.vertices, v => Mathf.Abs(v.x) < .00001f &&
                                Mathf.Abs(v.y) < .00001f && Mathf.Abs(v.z - fittedHub) < .00001f);
                            Require(hub >= 0, "Separate hub exists at the specified recess");
                            Require(fittedHub >= profile.minimumHubPlane - .0001f &&
                                fittedHub < .5f && fittedHub > 0,
                                "Hub remains safely within the rim, not behind the wheel center");
                            Mesh template = option == 8 && i % 2 == 1 ?
                                definition.mirroredTurbine : definition.designs[option - 1];
                            var templatePositions = template.vertices;
                            var templateAnchors = template.uv2;
                            float tip = templatePositions.Where((v, index) => templateAnchors[index].x > .5f).Max(v => v.z);
                            float outwardJoin = .5f - (.5f - tip) * visual.FittedAxialScale(i);
                            Require(Mathf.Abs(fitted.sharedMesh.vertices.Max(v => v.z) - outwardJoin) < .0001f,
                                type + "/" + kit + "/" + option + ": original outward join restored without altering design depth or thickness");
                            float radius = (fitted.transform.TransformVector(Vector3.right).magnitude +
                                fitted.transform.TransformVector(Vector3.up).magnitude) * .5f * profile.faceRadiusScale;
                            float width = fitted.transform.TransformVector(Vector3.forward).magnitude;
                            float expectedScale = Mathf.Min(radius / width,
                                (profile.maximumConnectionPlane - profile.minimumHubPlane) / (Depths[option - 1] - .02f));
                            Require(Mathf.Abs(visual.FittedAxialScale(i) - expectedScale) < .0001f,
                                "Approved axial design proportions and structural thickness unchanged");
                            Require(Mathf.Abs(FrontDepth(fitted.sharedMesh, Vector2.zero) -
                                fittedHub - .025f * visual.FittedAxialScale(i)) < .0001f,
                                "Raised cap and physical face depth survive factory seating");
                            Require(Vector3.Dot(fitted.transform.TransformVector(Vector3.forward),
                                car.transform.right * (i % 2 == 0 ? -1 : 1)) > 0, "Face points outwards");
                            Require(fitted.GetComponent<Renderer>().sharedMaterials.All(m => m && m.shader &&
                                !m.shader.name.Contains("Error")), "All materials valid");
                        }
                        Require(car.GetComponentsInChildren<Collider>(true).Length == colliders, "No wheel physics changes");
                        combinations++;
                    }
                    GarageWheels.Apply(car.transform, 0);
                    foreach (var rim in rims)
                        Require(rim.GetComponent<Renderer>().enabled &&
                            !rim.transform.Find("Equipped drift rim").gameObject.activeSelf &&
                            !rim.transform.Find("Factory rim barrel").gameObject.activeSelf, "Factory restores exactly");
                }
                // Repeated application never allocates additional model instances.
                Require(car.GetComponentsInChildren<MeshFilter>(true).Count(f => f.name == "Equipped drift rim") == 4,
                    "Exactly four persistent rim instances");
                results.Add("PASS: " + type + ": all designs/kits; outer-lip join restored; factory lip/barrel/shading and approved thickness retained; kit tires/stance.");
            }
            finally { Object.DestroyImmediate(car); }
        }
        foreach (GarageCar car in Enum.GetValues(typeof(GarageCar))) GarageWheels.Save(car, (int)car % 8 + 9);
        foreach (GarageCar car in Enum.GetValues(typeof(GarageCar)))
            Require(GarageWheels.Get(car) == (int)car % 8 + 9, "Independent new wheel saves");
        results.Add("PASS: " + combinations + " car/kit/design combinations; independent per-car saves.");
    }

    private static float FrontDepth(Mesh mesh, Vector2 point)
    {
        var vertices = mesh.vertices;
        var triangles = mesh.triangles;
        float depth = float.NegativeInfinity;
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
            Vector2 u = (Vector2)(b - a), v = (Vector2)(c - a), p = point - (Vector2)a;
            float determinant = u.x * v.y - u.y * v.x;
            if (Mathf.Abs(determinant) < .0000001f) continue;
            float x = (p.x * v.y - p.y * v.x) / determinant;
            float y = (u.x * p.y - u.y * p.x) / determinant;
            if (x < -.00001f || y < -.00001f || x + y > 1.00001f) continue;
            depth = Mathf.Max(depth, a.z + (b.z - a.z) * x + (c.z - a.z) * y);
        }
        return depth;
    }

    private static void CaptureModels()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Inspection camera").AddComponent<Camera>();
        camera.transform.SetPositionAndRotation(new Vector3(0, 0, 4), Quaternion.Euler(0, 180, 0));
        camera.orthographic = true;
        camera.orthographicSize = 1.16f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(31, 32, 42, 255);
        var light = new GameObject("Inspection key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(40, -35, 0);
        light.intensity = 1.2f;
        var definition = Resources.Load<DriftWheelDefinition>("Garage/DriftWheels");
        var root = new GameObject("Rim");
        var filter = root.AddComponent<MeshFilter>();
        root.AddComponent<MeshRenderer>().sharedMaterials = definition.materials;
        var target = new RenderTexture(384, 384, 24);
        camera.targetTexture = target;
        int rows = Mathf.CeilToInt(definition.designs.Length / 4f);
        var sheet = new Texture2D(1536, rows * 384, TextureFormat.RGB24, false);
        for (int i = 0; i < definition.designs.Length; i++)
        {
            filter.sharedMesh = definition.designs[i];
            camera.Render();
            RenderTexture.active = target;
            var tile = new Texture2D(384, 384, TextureFormat.RGB24, false);
            tile.ReadPixels(new Rect(0, 0, 384, 384), 0, 0);
            tile.Apply();
            sheet.SetPixels(i % 4 * 384, (rows - 1 - i / 4) * 384, 384, 384, tile.GetPixels());
            Object.DestroyImmediate(tile);
        }
        sheet.Apply();
        File.WriteAllBytes("DriftWheelModels.png", sheet.EncodeToPNG());
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(sheet);
        camera.targetTexture = null;
        target.Release();
        Object.DestroyImmediate(target);
        target = new RenderTexture(640, 320, 24);
        camera.targetTexture = target;
        sheet = new Texture2D(1280, 1280, TextureFormat.RGB24, false);
        for (int i = 0; i < 8; i++)
        {
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefab/Cars/" + Prefabs[i] + ".prefab"));
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            GarageWheels.Apply(car.transform, i + 9);
            var renderers = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            camera.orthographicSize = Mathf.Max(bounds.size.y * .75f, bounds.size.z * .31f);
            camera.transform.position = bounds.center + new Vector3(bounds.size.z * 2, bounds.size.y * .35f, bounds.size.z * .27f);
            camera.transform.LookAt(bounds.center);
            camera.Render();
            RenderTexture.active = target;
            var tile = new Texture2D(640, 320, TextureFormat.RGB24, false);
            tile.ReadPixels(new Rect(0, 0, 640, 320), 0, 0);
            tile.Apply();
            sheet.SetPixels(i % 2 * 640, (3 - i / 2) * 320, 640, 320, tile.GetPixels());
            Object.DestroyImmediate(tile);
            Object.DestroyImmediate(car);
        }
        sheet.Apply();
        File.WriteAllBytes("DriftWheelCars.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(sheet);
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        stage = frames = 0;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - started > 180) throw new TimeoutException("Stage " + stage);
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || ++frames < 30) return;
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            switch (stage)
            {
                case 0:
                    ValidateMainMenuFocus(menu);
                    menu.OpenGarage();
                    menu.OpenCustomize();
                    menu.ChooseCategory(MainMenuController.WheelsCategory);
                    // Current menus stagger row entrances. Test the settled
                    // layout instead of their intentionally translated start.
                    menuReady = EditorApplication.timeSinceStartup + 2;
                    stage = 20; frames = 0;
                    break;
                case 20:
                    if (EditorApplication.timeSinceStartup < menuReady) return;
                    var options = menu.customizePanel.transform.Find("Wheel Options").GetComponentsInChildren<Button>();
                    Require(options.Length == GarageWheels.Count, "All seventeen options accessible including Factory");
                    var wheelRoot = menu.customizePanel.transform.Find("Wheel Options");
                    var scroll = wheelRoot.Find("Wheel List").GetComponent<ScrollRect>();
                    Require(scroll && scroll.vertical && !scroll.horizontal && scroll.verticalScrollbar,
                        "Wheel choices use a single scrollable vertical list");
                    Require(!wheelRoot.GetComponentInChildren<GridLayoutGroup>(), "No wheel grid remains");
                    Require(!menu.customizeOption.gameObject.activeSelf, "No duplicate wheel name below the list");
                    ValidateRedHover(menu, options);
                    for (int i = 0; i < options.Length; i++)
                    {
                        var rect = (RectTransform)options[i].transform;
                        Require(rect.parent == scroll.content && Mathf.Abs(rect.anchoredPosition.x - 16) < 8,
                            "Rows share a single left-aligned column");
                        Require(rect.rect.width >= 250 && rect.rect.height >= 40, "Comfortable full-width list rows");
                        if (i > 0) Require(((RectTransform)options[i - 1].transform).anchoredPosition.y -
                            rect.anchoredPosition.y >= 50, "List rows keep generous spacing");
                    }
                    for (int i = 0; i < options.Length; i++)
                    {
                        options[i].onClick.Invoke();
                        Require(!menu.customizeOption.gameObject.activeSelf && menu.customizeOption.text == string.Empty,
                            "Wheel equip does not restore the redundant footer text");
                        Require(GarageWheels.Get(GarageCar.RedCoupe) == i, "Click equips and saves " + i);
                        Require(i == 0 || menu.displayCar.GetComponent<DriftWheelVisual>().Option == i, "Live rim swaps");
                        var label = options[i].GetComponentInChildren<TMP_Text>();
                        Require(label.text == GarageWheels.Label(i) && label.text.Length <= 7, "Compact wheel labels");
                        label.ForceMeshUpdate();
                        Require(label.preferredWidth <= label.rectTransform.rect.width + 1, label.text + " label fits");
                    }
                    for (int i = 0; i < options.Length; i++)
                    {
                        menu.NavigateHorizontal(true);
                        FocusWheel(options[i], scroll, "Directional selection reveals wheel " + i);
                        var icon = options[i].GetComponentInChildren<MenuIconGraphic>();
                        Require(icon && icon.GetComponent<CanvasRenderer>(), "Wheel uses the existing menu icon graphic");
                        Require(!options[i].GetComponentInChildren<RawImage>() &&
                            options[i].GetComponentsInChildren<Image>().Length == 0, "No image previews in a wheel row");
                        var graphicMesh = icon.canvasRenderer.GetMesh();
                        Require(graphicMesh && graphicMesh.vertexCount > 20, "Vector rim-design icon renders");
                        var colors = graphicMesh.colors32;
                        Require(colors.All(c => c.r == colors[0].r && c.g == colors[0].g && c.b == colors[0].b),
                            "Rim pictograms use a single menu tint, not shaded thumbnails");
                    }
                    Require(scroll.content.anchoredPosition.y > 200, "Bottom designs scroll into view");
                    menu.MoveSelection(false);
                    FocusWheel(options[0], scroll, "Last row wraps down within the wheel list");
                    menu.MoveSelection(true);
                    FocusWheel(options[GarageWheels.Count - 1], scroll, "First row wraps up within the wheel list");
                    menu.NavigateHorizontal(false);
                    FocusWheel(options[GarageWheels.Count - 2], scroll, "Left navigates back to the previous rim");
                    menu.NavigateHorizontal(true);
                    FocusWheel(options[GarageWheels.Count - 1], scroll, "Right navigates back to the last rim");
                    // Mouse scrolling must not snap back to the focused row.
                    scroll.verticalNormalizedPosition = 1;
                    menu.SendMessage("KeepWheelSelectionInView");
                    Canvas.ForceUpdateCanvases();
                    Require(scroll.content.anchoredPosition.y < 1, "List can also be scrolled independently of selection");
                    scroll.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -2) });
                    Require(scroll.content.anchoredPosition.y > 40, "Mouse wheel scrolls the list");
                    menu.NavigateHorizontal(true);
                    FocusWheel(options[0], scroll, "Wrapping to Stock scrolls to the top");
                    menu.MoveSelection(true);
                    FocusWheel(options[GarageWheels.Count - 1], scroll, "Up cannot escape to the Wheels category");
                    menu.MoveSelection(false);
                    ValidateListNavigation(menu, options);
                    Require(menu.ReturnToCategories() &&
                        EventSystem.current.currentSelectedGameObject == menu.customizeCategories[MainMenuController.WheelsCategory].gameObject,
                        "Back explicitly returns to the Wheels category");
                    ValidateLockedPreview(menu, MainMenuController.WheelsCategory);
                    menu.ChooseCategory(MainMenuController.WheelsCategory);
                    menu.PreviewWheels(3);
                    Require(GarageWheels.Get(GarageCar.RedCoupe) == GarageWheels.Count - 1, "Preview does not save");
                    menu.ApplyCustomize();
                    Require(GarageWheels.Get(GarageCar.RedCoupe) == 3, "Apply equips preview");
                    menu.ChooseCategory(MainMenuController.BodyKitCategory);
                    Require(menu.customizeOption.gameObject.activeSelf, "Body Kit retains its shared description label");
                    var kitRows = menu.customizePanel.transform.Find("Body Kit Options").GetComponentsInChildren<Button>();
                    ValidateRedHover(menu, kitRows);
                    ValidateListNavigation(menu, kitRows);
                    Require(menu.ReturnToCategories() &&
                        EventSystem.current.currentSelectedGameObject == menu.customizeCategories[MainMenuController.BodyKitCategory].gameObject,
                        "Back explicitly returns to the Body Kit category");
                    ValidateLockedPreview(menu, MainMenuController.BodyKitCategory);
                    menu.ChooseCategory(MainMenuController.BodyKitCategory);
                    menu.ChooseBodyKit(1);
                    Require(menu.displayCar.GetComponent<DriftWheelVisual>().Option == 3, "Kit change preserves rim design");
                    menu.ChooseCategory(MainMenuController.WheelsCategory);
                    menu.NavigateHorizontal(true);
                    Require(EventSystem.current.currentSelectedGameObject == options[4].gameObject, "Right changes wheel");
                    var animatedRow = (RectTransform)options[5].transform;
                    Vector2 rowOrigin = animatedRow.anchoredPosition;
                    animatedRow.anchoredPosition += Vector2.right * 7;
                    menu.MoveSelection(false);
                    FocusWheel(options[5], scroll, "Down follows list order even during focus motion");
                    animatedRow.anchoredPosition = rowOrigin;
                    menu.MoveSelection(true);
                    FocusWheel(options[4], scroll, "Up follows the previous list row");
                    menu.CycleFocus(1);
                    FocusWheel(options[5], scroll, "Tab follows the vertical list");
                    menu.CloseCustomize();
                    Require(menu.displayCar.GetComponent<DriftWheelVisual>().Option == 3, "Closing discards unsaved preview");
                    menu.OpenCustomize();
                    menu.ChooseCategory(0);
                    ValidateLiveryFocus(menu);
                    Require(menu.ReturnToCategories(), "Back returns from Livery to categories");
                    ValidateLockedPreview(menu, 0);
                    menu.ChooseCategory(MainMenuController.WheelsCategory);
                    Require(EventSystem.current.currentSelectedGameObject == options[3].gameObject, "Reopen focuses saved rim");
                    FocusWheel(options[3], scroll, "Reopening reveals the equipped row");
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        for (int i = 0; i < 3; i++) menu.NavigateHorizontal(false);
                        stage = 10; frames = 0;
                        break;
                    }
                    menu.ChooseWheels(16);
                    menu.CloseCustomize();
                    SceneManager.LoadScene("Track");
                    stage = 1; frames = 0;
                    break;
                case 10:
                    var chromeScroll = menu.customizePanel.transform.Find("Wheel Options/Wheel List").GetComponent<ScrollRect>();
                    foreach (float value in new[] { 0f, .5f, 1f })
                    {
                        chromeScroll.verticalScrollbar.value = value;
                        Canvas.ForceUpdateCanvases();
                        Require(Mathf.Abs(chromeScroll.verticalNormalizedPosition - value) < .01f,
                            "Wider scrollbar drag target controls the list");
                        ValidateWheelChrome(menu, chromeScroll);
                    }
                    CaptureMenu("DriftWheelMenu.png");
                    for (int i = 1; i < GarageWheels.Count; i++) menu.NavigateHorizontal(true);
                    stage = 11; frames = 0;
                    break;
                case 11:
                    ValidateWheelChrome(menu, menu.customizePanel.transform.Find("Wheel Options/Wheel List").GetComponent<ScrollRect>());
                    CaptureMenu("DriftWheelMenu-Scrolled.png");
                    menu.ChooseCategory(MainMenuController.BodyKitCategory);
                    stage = 12; frames = 0;
                    break;
                case 12:
                    CaptureMenu("DriftBodyKitMenu.png");
                    menu.ReturnToCategories();
                    stage = 13; frames = 0;
                    break;
                case 13:
                    ValidateLockedPreview(menu, MainMenuController.BodyKitCategory);
                    CaptureMenu("DriftSubmenuPreview.png");
                    menu.ChooseCategory(MainMenuController.WheelsCategory);
                    menu.ChooseWheels(16);
                    menu.CloseCustomize();
                    SceneManager.LoadScene("Track");
                    stage = 1; frames = 0;
                    break;
                case 1:
                    if (SceneManager.GetActiveScene().name != "Track") return;
                    var driver = Object.FindAnyObjectByType<ArcadeCarController>();
                    Require(driver && driver.GetComponent<DriftWheelVisual>().Option == 16, "Saved new rims on Training Track");
                    Require(driver.DrivenWheelRadius > .05f, "Controller caches valid tire geometry");
                    SceneManager.LoadScene("Alpine Endless");
                    stage = 2; frames = 0;
                    break;
                case 2:
                    if (SceneManager.GetActiveScene().name != "Alpine Endless") return;
                    var road = Object.FindAnyObjectByType<AlpineEndlessRoad>();
                    if (!road || !road.StartupReady) return;
                    Require(road.driver && road.driver.GetComponent<DriftWheelVisual>().Option == 16,
                        "Saved new rims on Alpine Endless");
                    Finish(true, "PASS: wheel list, short labels, icons, red-only hover, scrolling, confined list navigation, immediate livery focus, previews, equip/save, body kits and both driving modes.");
                    break;
            }
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void ValidateMainMenuFocus(MainMenuController menu)
    {
        var rows = menu.navigation.GetComponentsInChildren<Button>();
        Require(rows.Length > 1 && rows.All(row => row.GetComponent<MenuButtonMotion>().immediateFocus),
            "Main menu buttons use immediate focus transfer");
        for (int i = 0; i < rows.Length * 3; i++)
        {
            var previous = EventSystem.current.currentSelectedGameObject.GetComponent<Button>();
            if (i % 2 == 0) menu.MoveSelection(false);
            else menu.CycleFocus(-1);
            var selected = EventSystem.current.currentSelectedGameObject.GetComponent<Button>();
            Require(selected != previous && rows.Contains(selected), "Main menu navigation changes focus");
            // Navigation cards now use red inset styling, not the historical
            // white focus halo. Their visual animation has its own UI tests.
        }
        // Pointer selection uses the same select/deselect path.
        foreach (var row in rows)
        {
            EventSystem.current.SetSelectedGameObject(row.gameObject);
            Require(EventSystem.current.currentSelectedGameObject == row.gameObject,
                "Pointer selection transfers to the requested main menu button");
        }
    }

    private static void ValidateLockedPreview(MainMenuController menu, int category)
    {
        Require(menu.customizeHeading.text == new[] { "LIVERY", "WHEELS", "BODY KIT" }[category],
            "Returning retains the previous submenu heading");
        Require(menu.customizeOption.text != "CHOOSE A CATEGORY ABOVE", "No empty category placeholder after Back");
        Require(!menu.customizeApply.interactable, "Apply stays locked until the category is entered again");
        foreach (var group in menu.customizeSubmenuGroups)
            if (group && group.gameObject.activeInHierarchy)
                Require(!group.interactable && !group.blocksRaycasts && Mathf.Abs(group.alpha - .42f) < .01f,
                    "Visible submenu previews are greyed out and non-interactive");
        Require(menu.customizePanel.transform.Find("Wheel Options").gameObject.activeSelf ==
            (category == MainMenuController.WheelsCategory), "Wheel list stays visible only for its preview category");
        Require(menu.customizePanel.transform.Find("Body Kit Options").gameObject.activeSelf ==
            (category == MainMenuController.BodyKitCategory), "Body Kit list stays visible only for its preview category");
        Require(menu.liveryOptions.All(row => row.gameObject.activeSelf == (category == 0)),
            "Livery palette stays visible only for its preview category");
        int saved = GarageWheels.Get(GarageCar.RedCoupe);
        menu.ApplyCustomize();
        Require(GarageWheels.Get(GarageCar.RedCoupe) == saved, "Disabled preview cannot equip a wheel");
    }

    private static void ValidateListNavigation(MainMenuController menu, Button[] rows)
    {
        int index = Array.FindIndex(rows, row => row.gameObject == EventSystem.current.currentSelectedGameObject);
        Require(index >= 0, "Navigation starts inside the active list");
        // Repeated wraps must never land on categories, Apply, Back or hidden rows.
        for (int i = 0; i < rows.Length * 2; i++)
        {
            foreach (bool up in new[] { false, true })
            {
                menu.MoveSelection(up);
                index = (index + (up ? rows.Length - 1 : 1)) % rows.Length;
                Require(EventSystem.current.currentSelectedGameObject == rows[index].gameObject,
                    "Vertical navigation stays in active list order");
            }
            foreach (int direction in new[] { 1, -1 })
            {
                menu.CycleFocus(direction);
                index = (index + rows.Length + direction) % rows.Length;
                Require(EventSystem.current.currentSelectedGameObject == rows[index].gameObject,
                    "Tab and Shift-Tab cannot escape the active list");
            }
            menu.MoveSelection(false);
            index = (index + 1) % rows.Length;
        }
        foreach (var row in rows)
            Require(rows.Contains(row.navigation.selectOnUp as Button) &&
                rows.Contains(row.navigation.selectOnDown as Button),
                "Explicit row links also stay inside the active list");
    }

    private static void ValidateLiveryFocus(MainMenuController menu)
    {
        Require(menu.customizeOption.gameObject.activeSelf, "Livery retains its shared description label");
        for (int i = 0; i < menu.liveryOptions.Length * 2; i++)
        {
            var previous = EventSystem.current.currentSelectedGameObject.GetComponent<Button>();
            menu.NavigateHorizontal(i % 2 == 0);
            var selected = EventSystem.current.currentSelectedGameObject.GetComponent<Button>();
            Require(selected != previous && menu.liveryOptions.Contains(selected), "Livery selection changes immediately");
            Require(previous.GetComponent<MenuComicOutline>().Intensity == 0,
                "Previous livery highlight clears on deselect without waiting for a frame");
            Require(selected.GetComponent<MenuButtonMotion>().immediateFocus &&
                selected.GetComponent<MenuComicOutline>().Intensity == 1,
                "New livery highlight appears on select without waiting for a frame");
        }
    }

    private static void ValidateWheelChrome(MainMenuController menu, ScrollRect scroll)
    {
        Require(!menu.customizeOption.gameObject.activeSelf, "Wheel list has no duplicate footer label");
        var track = (RectTransform)scroll.verticalScrollbar.transform;
        var rail = track.Find("Rail").GetComponent<GaragePanelGraphic>();
        var thumb = scroll.verticalScrollbar.targetGraphic;
        Require(track.rect.width >= 12 && rail.profile == GaragePanelGraphic.Profile.ScrollRail &&
            thumb is GaragePanelGraphic, "Slim rounded scrollbar has a comfortable drag target");
        var well = menu.customizePanel.transform.Find("Option well").GetComponent<GaragePanelGraphic>();
        Canvas.ForceUpdateCanvases();
        var mesh = well.canvasRenderer.GetMesh();
        var vertices = mesh.vertices;
        var triangles = mesh.triangles;
        var colors = mesh.colors32;
        foreach (var graphic in new Graphic[] { rail, thumb })
        {
            var corners = new Vector3[4];
            graphic.rectTransform.GetWorldCorners(corners);
            foreach (Vector3 corner in corners)
                foreach (var padding in new[] { Vector2.left * 4, Vector2.right * 4, Vector2.up * 4, Vector2.down * 4 })
                {
                    Vector2 point = (Vector2)well.transform.InverseTransformPoint(corner) + padding;
                    bool inside = false;
                    for (int i = 0; i < triangles.Length && !inside; i += 3)
                    {
                        int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                        if (colors[a].a < 200 || colors[b].a < 200 || colors[c].a < 200) continue;
                        Vector2 v0 = vertices[a], v1 = vertices[b], v2 = vertices[c];
                        if (Mathf.Abs(Cross2D(v1 - v0, v2 - v0)) < .001f) continue;
                        float x = Cross2D(v1 - v0, point - v0), y = Cross2D(v2 - v1, point - v1),
                            z = Cross2D(v0 - v2, point - v2);
                        inside = (x >= 0 && y >= 0 && z >= 0) || (x <= 0 && y <= 0 && z <= 0);
                    }
                    Require(inside, graphic.name + " stays padded inside the well's actual sloped border");
                }
        }
        Require(Mathf.Abs(scroll.verticalScrollbar.size - scroll.viewport.rect.height / scroll.content.rect.height) < .02f,
            "Thumb length represents the visible fraction of the wheel list");
    }

    private static float Cross2D(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private static void ValidateRedHover(MainMenuController menu, Button[] rows)
    {
        foreach (var row in rows)
        {
            var motion = row.GetComponent<MenuButtonMotion>();
            Require(motion && motion.suppressCardFocus && motion.hoverPrimaryCard,
                row.name + " matches category red-only hover");
            EventSystem.current.SetSelectedGameObject(row.gameObject);
            menu.SendMessage("KeepWheelSelectionInView");
            motion.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
            var colors = row.targetGraphic.canvasRenderer.GetMesh().colors32;
            Require(colors.Any(c => c.r > 180 && c.g < 70 && c.b < 100 && c.a > 200),
                row.name + " has a red hover background");
            Require(!colors.Any(c => c.r > 245 && c.g > 245 && c.b > 245 && c.a > 0),
                row.name + " has no white focus outline");
            Require(row.GetComponentInChildren<TMP_Text>().color == Color.white,
                row.name + " hover label remains readable");
            var icon = row.GetComponentInChildren<MenuIconGraphic>();
            Require(!icon || icon.color == Color.white, row.name + " hover icon remains readable");
        }
    }

    private static void FocusWheel(Button option, ScrollRect scroll, string message)
    {
        Canvas.ForceUpdateCanvases();
        Require(EventSystem.current.currentSelectedGameObject == option.gameObject, message);
        var rect = (RectTransform)option.transform;
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        float bottom = scroll.viewport.InverseTransformPoint(corners[0]).y;
        float top = scroll.viewport.InverseTransformPoint(corners[1]).y;
        Require(top <= scroll.viewport.rect.yMax + 1 && bottom >= scroll.viewport.rect.yMin - 1,
            message + " stays fully visible");
    }

    private static void CaptureMenu(string path)
    {
        MainMenuBuilder.CapturePreview();
        File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"), path, true);
    }

    private static void Finish(bool success, string result)
    {
        EditorApplication.update -= Tick;
        SessionState.SetBool(Running, false);
        File.WriteAllText("DriftWheelValidation.result", result);
        Debug.Log(result);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
