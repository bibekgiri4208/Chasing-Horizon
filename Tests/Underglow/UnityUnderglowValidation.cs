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
using Object = UnityEngine.Object;

// Copy into Assets/Editor of a disposable project. Never run in the working editor.
public static class UnityUnderglowValidation
{
    private const string Running = "UnderglowValidation.Running";
    private static int stage, frames;
    private static double started;
    private static readonly List<string> results = new();

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        try
        {
            PlayerSettings.companyName = "Chasing Horizon Underglow Validation";
            foreach (GarageCar car in Enum.GetValues(typeof(GarageCar)))
            {
                GarageUnderglow.Save(car, 0);
                GarageBodyKit.Save(car, 0);
            }
            ValidateGeometry();
            SessionState.SetString(Running + ".Geometry", string.Join("\n", results));
            foreach (GarageCar car in Enum.GetValues(typeof(GarageCar))) GarageUnderglow.Save(car, 0);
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
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = new Vector3(0, -.1f, 0);
        ground.transform.localScale = new Vector3(30, .2f, 30);
        Physics.SyncTransforms();
        int combinations = 0;
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefab/Cars" })
            .Select(AssetDatabase.GUIDToAssetPath))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab.GetComponent<ArcadeCarController>()) continue;
            var car = Object.Instantiate(prefab);
            try
            {
                // Prevent simulation in this isolated edit-mode geometry check.
                car.transform.SetPositionAndRotation(new Vector3(0, .5f, 0), Quaternion.identity);
                int colliders = car.GetComponentsInChildren<Collider>(true).Length;
                string handling = EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>());
                Require(GarageUnderglow.Apply(car.transform, 0) && !car.GetComponent<CarUnderglow>(), "Off allocates no effect.");
                for (int option = 1; option < GarageUnderglow.Count; option++)
                {
                    Physics.SyncTransforms();
                    Require(GarageUnderglow.Apply(car.transform, option), path + ": apply color.");
                    var visual = car.GetComponent<CarUnderglow>();
                    Require(visual.Option == option && visual.IsIlluminating, path + ": ground illumination.");
                    var renderer = car.transform.Find("Underglow light pool").GetComponent<MeshRenderer>();
                    var block = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(block);
                    Require(block.GetColor("_GlowColor") == GarageUnderglow.ColorFor(option), "Exact selected hue.");
                    Require(renderer.sharedMaterial.shader.isSupported, "Shader supported.");
                    Require(!ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader), "Shader compiles.");
                    Require(renderer.sharedMaterial.renderQueue >= 2450 && renderer.sharedMaterial.renderQueue <= 2500,
                        "Ground light draws after scenery but before the screen-space car ink, never over black outlines.");
                    Require(renderer.receiveShadows, "Ground light preserves cast/contact shadows instead of filling them.");
                    var filter = renderer.GetComponent<MeshFilter>();
                    foreach (var vertex in filter.sharedMesh.vertices)
                    {
                        float height = renderer.transform.TransformPoint(vertex).y;
                        Require(Mathf.Abs(height - .002f) < .0005f, path + ": follows floor at decal height, ignores own colliders.");
                    }
                    combinations++;
                }
                var effect = car.GetComponent<CarUnderglow>();
                var first = car.transform.Find("Underglow light pool");
                Require(car.GetComponentsInChildren<CarUnderglow>(true).Length == 1, "Single effect component.");
                GarageUnderglow.Apply(car.transform, 0);
                Require(!effect.enabled && !effect.IsIlluminating, "Off stops updates and rendering.");
                GarageUnderglow.Apply(car.transform, 2);
                Require(car.transform.Find("Underglow light pool") == first, "Color changes reuse geometry.");
                ground.transform.rotation = Quaternion.Euler(0, 0, 8);
                Physics.SyncTransforms();
                GarageUnderglow.Apply(car.transform, 2);
                Vector3 plane = ground.transform.TransformPoint(Vector3.up * .5f);
                foreach (Vector3 vertex in first.GetComponent<MeshFilter>().sharedMesh.vertices)
                    Require(Mathf.Abs(Vector3.Dot(first.TransformPoint(vertex) - plane, ground.transform.up) - .002f) < .0005f,
                        "Mesh conforms to road slope without floating or clipping.");
                ground.transform.rotation = Quaternion.identity;
                car.transform.position += Vector3.up * 8;
                Physics.SyncTransforms();
                GarageUnderglow.Apply(car.transform, 2);
                Require(!effect.IsIlluminating, "Airborne glow disappears.");
                car.transform.position -= Vector3.up * 8;
                car.transform.rotation = Quaternion.Euler(0, 35, 180);
                Physics.SyncTransforms();
                GarageUnderglow.Apply(car.transform, 2);
                Require(!effect.IsIlluminating, "No inverted projection.");
                Require(colliders == car.GetComponentsInChildren<Collider>(true).Length &&
                    handling == EditorJsonUtility.ToJson(car.GetComponent<ArcadeCarController>()), "No physics/handling edits.");
            }
            finally { Object.DestroyImmediate(car); }
        }
        Require(combinations >= Enum.GetValues(typeof(GarageCar)).Length * (GarageUnderglow.Count - 1),
            "All selectable vehicles and enabled colors checked.");
        results.Add(combinations + " vehicle/color combinations: conforming geometry, exact colors, shader compilation, self-filtering, Off, reuse, airborne, inverted, unchanged physics.");
        Object.DestroyImmediate(ground);
        for (int i = 0; i < GarageUnderglow.Count; i++)
        {
            GarageUnderglow.Save(GarageCar.RedCoupe, i);
            Require(GarageUnderglow.Get(GarageCar.RedCoupe) == i, "Save round trip.");
        }
        Require(GarageUnderglow.Get(GarageCar.Tofu86) == 0, "Independent per-car saves.");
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
        // Unity 6000.7's first-import Search index can throw during domain
        // reload. Record this editor-only failure without hiding runtime errors.
        if (type == LogType.Exception && stack.Contains("UnityEditor.Search.SearchDatabase"))
        {
            results.Add("NOTE: Unity editor Search index startup exception (not a runtime rendering error).");
            return;
        }
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            Finish(false, text + "\n" + stack);
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > 240) { Finish(false, "Timed out."); return; }
        if (!EditorApplication.isPlaying || ++frames < 20) return;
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
                        menu.customizeCategories[3].name == "UNDERGLOW", "Underglow appended without reindexing existing categories.");
                    menu.PreviewCategory(3);
                    Require(menu.customizeHeading.text == "UNDERGLOW" && !menu.customizeApply.interactable, "Locked category preview.");
                    menu.PreviewUnderglow(2);
                    Require(GarageUnderglow.Get(type) == 0, "Locked selection cannot save.");
                    menu.customizeCategories[3].onClick.Invoke();
                    var swatches = menu.customizePanel.transform.Find("Underglow Options").GetComponentsInChildren<Button>();
                    Require(swatches.Length == GarageUnderglow.Count && !menu.liveryOptions[0].gameObject.activeSelf,
                        "Independent ten-swatch palette.");
                    for (int option = 1; option < GarageUnderglow.Count; option++)
                    {
                        menu.PreviewUnderglow(option);
                        Require(menu.displayCar.GetComponent<CarUnderglow>().Option == option &&
                            menu.displayCar.GetComponent<CarUnderglow>().IsIlluminating, "Live garage glow.");
                    }
                    Require(GarageUnderglow.Get(type) == 0, "Previews do not save.");
                    menu.CloseCustomize();
                    Require(!menu.displayCar.GetComponent<CarUnderglow>().IsIlluminating, "Cancel restores saved Off.");
                    menu.OpenCustomize();
                    menu.ChooseCategory(3);
                    menu.PreviewUnderglow(0);
                    EventSystem.current.SetSelectedGameObject(swatches[0].gameObject);
                    menu.MoveSelection(false);
                    Require(EventSystem.current.currentSelectedGameObject == swatches[5].gameObject &&
                        menu.customizeOption.text == GarageUnderglow.Name(5), "Vertical navigation follows two-row grid.");
                    menu.NavigateHorizontal(true);
                    Require(menu.displayCar.GetComponent<CarUnderglow>().Option == 6, "Horizontal navigation previews.");
                    menu.PreviewUnderglow(0);
                    menu.PreviousLivery();
                    Require(menu.displayCar.GetComponent<CarUnderglow>().Option == 9, "Backward wrap.");
                    menu.NextLivery();
                    Require(menu.displayCar.GetComponent<CarUnderglow>().Option == 0, "Forward wrap.");
                    menu.ChooseUnderglow(2);
                    Require(GarageUnderglow.Get(type) == 2, "Swatch click equips.");
                    menu.PreviewUnderglow(5);
                    menu.ApplyCustomize();
                    Require(GarageUnderglow.Get(type) == 5, "Apply saves preview.");
                    menu.ChooseCategory(0);
                    menu.PreviewLivery(3);
                    Require(menu.displayCar.GetComponent<CarUnderglow>().Option == 5, "Paint does not change glow.");
                    menu.ChooseCategory(MainMenuController.BodyKitCategory);
                    menu.PreviewBodyKit(1);
                    Require(menu.displayCar.GetComponent<CarUnderglow>().Option == 5, "Kit does not change glow.");
                    menu.ChooseCategory(3);
                    Require(menu.ReturnToCategories() && !menu.customizeApply.interactable, "Back locks submenu.");
                    menu.CloseCustomize();
                    Require(menu.displayCar.GetComponent<CarUnderglow>().Option == 5, "Reopening restores equipped glow.");
                }
                results.Add("Garage: all selectable cars, locked previews, ten swatches, live preview/cancel/apply/click, two-row navigation, wrap, independent paint/body kits, persistence.");
                menu.PreviewGarageIndex(0);
                menu.OpenCustomize();
                menu.ChooseCategory(3);
                menu.PreviewUnderglow(0);
                MainMenuBuilder.CapturePreview();
                string preview = Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png");
                File.Copy(preview, "Underglow-Off.png", true);
                Color32[] unlit = ReadPixels(preview);
                foreach (var sample in new[] { (1, "White"), (2, "Cyan"), (5, "Pink"), (8, "Gold"), (9, "Green") })
                {
                    menu.PreviewUnderglow(sample.Item1);
                    MainMenuBuilder.CapturePreview();
                    File.Copy(preview, "Underglow-" + sample.Item2 + ".png", true);
                    ValidateBlackInk(unlit, ReadPixels(preview), sample.Item2);
                }
                GarageChoice.Equip(GarageCar.RedCoupe);
                stage = 1; frames = 0;
                SceneManager.LoadScene("Track");
                return;
            }
            // Endless scenes stream/build their first drivable surface after
            // scene load. Do not mistake the intentionally airborne/loading
            // state (where glow must be hidden) for a rendering regression.
            var alpine = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if (alpine && !alpine.StartupReady)
            {
                frames = 0;
                return;
            }
            var selection = Object.FindAnyObjectByType<TrackCarSelection>();
            var chosen = selection ? selection.redCoupe : null;
            Require(chosen && chosen.activeInHierarchy, "Selected car spawned.");
            var glow = chosen.GetComponent<CarUnderglow>();
            Require(glow && glow.Option == 5 && glow.IsIlluminating, "Saved glow loaded and follows driving ground.");
            results.Add(SceneManager.GetActiveScene().name + ": saved underglow loaded on active driving car.");
            frames = 0;
            if (stage == 1) { stage++; SceneManager.LoadScene("Alpine Endless"); return; }
            if (stage == 2) { stage++; SceneManager.LoadScene("Touge Downhill"); return; }
            Finish(true, "All underglow checks passed.");
        }
        catch (Exception error) { Finish(false, error.ToString()); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static Color32[] ReadPixels(string path)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
        try
        {
            Require(texture.LoadImage(File.ReadAllBytes(path)), "Preview PNG loads.");
            Require(texture.width == 1672 && texture.height == 941, "Consistent outline comparison resolution.");
            return texture.GetPixels32();
        }
        finally { Object.DestroyImmediate(texture); }
    }

    private static void ValidateBlackInk(Color32[] unlit, Color32[] lit, string color)
    {
        int ink = 0, tinted = 0, illuminatedGround = 0;
        // Car-only region, excluding the UI and sky. Texture pixels are bottom-up.
        for (int y = 210; y < 560; y++)
        for (int x = 780; x < 1460; x++)
        {
            int index = y * 1672 + x;
            Color32 before = unlit[index], after = lit[index];
            int increase = Mathf.Max(after.r - before.r, Mathf.Max(after.g - before.g, after.b - before.b));
            if (Mathf.Max(before.r, Mathf.Max(before.g, before.b)) < 40)
            {
                // Compare the solid ink, not its one-pixel antialiased fringe:
                // fringe pixels legitimately blend black with the lit ground.
                // The previous 18 mm tire-intersection bug also changed these
                // solid interior pixels, so this still catches that regression.
                bool solid = true;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    Color32 neighbor = unlit[index + dy * 1672 + dx];
                    solid &= Mathf.Max(neighbor.r, Mathf.Max(neighbor.g, neighbor.b)) < 40;
                }
                if (!solid) continue;
                ink++;
                // Small tolerance for antialiasing / postprocessing at fringes.
                if (increase > 12) tinted++;
            }
            else if (y < 335 && increase > 8) illuminatedGround++;
        }
        Require(ink > 300, "Enough black car/tire outline pixels for regression test.");
        Require(tinted < ink * .002f, color + ": black outlines stay black (tinted " + tinted + "/" + ink + ").");
        Require(illuminatedGround > 500, color + ": light visibly illuminates the ground, not just a car edge.");
        results.Add(color + ": preserves " + (ink - tinted) + "/" + ink + " black pixels; lights " + illuminatedGround + " ground pixels.");
    }

    private static void Finish(bool success, string message)
    {
        SessionState.SetBool(Running, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        results.Add((success ? "PASS: " : "FAIL: ") + message);
        File.WriteAllLines("UnderglowValidation.result", results);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
