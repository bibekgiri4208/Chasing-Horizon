using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Matches the material dropdown in CarInk.shader.
internal enum CarFinish { Automatic = 0, Graphite = 1, Rubber = 2, Alloy = 3, Satin = 4 }

public static class GarageAuthoring
{
    // Kit builders copy the tire material for its shader and silhouette flags.
    // A marker, reflector or splitter must not inherit its rubber response.
    internal static Material PartMaterial(Material template, string name, CarFinish finish = CarFinish.Automatic)
    {
        var material = new Material(template) { name = name };
        material.SetFloat("_CarFinish", (float)finish);
        return material;
    }

    const string Menu = "Assets/Scenes/Main menu.unity";
    const string Track = "Assets/Scenes/Track.unity";
    const string Tofu = "Assets/Prefab/Cars/Tofu86.prefab";
    const string Dir = "Assets/UI/MainMenu/Tofu86";
    const string Facets = "Assets/UI/MainMenu/Countryside/Faceted/";
    const string Textures = "Assets/HellaFlush_DriftStyleCars_Free_2/Textures/";
    const string PreviewName = "Tofu86 - showcase";

    // Upgrade just the garage and the grid; don't rebuild either landscape.
    [MenuItem("Tools/Chasing Horizon/Author Garage Selection")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        StylePrefab();
        var scene = EditorSceneManager.OpenScene(Menu);
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        MainMenuBuilder.RefreshGarage(menu);
        AddShowcase(menu);
        Save(scene);
        scene = EditorSceneManager.OpenScene(Track);
        var roots = scene.GetRootGameObjects();
        var red = roots.First(g => g.name == "Red Coupe");
        var tofu = roots.First(g => g.name == "Tofu86");
        // Discard only the old body material overrides, so the car inherits its
        // newly styled prefab, including future palette adjustments.
        var body = tofu.transform.Find("Car body").GetComponent<MeshRenderer>();
        var materials = new SerializedObject(body).FindProperty("m_Materials");
        if (materials.prefabOverride)
            PrefabUtility.RevertPropertyOverride(materials, InteractionMode.AutomatedAction);
        body.sharedMaterials = AssetDatabase.LoadAssetAtPath<GameObject>(Tofu)
            .transform.Find("Car body").GetComponent<MeshRenderer>().sharedMaterials;
        PrefabUtility.RecordPrefabInstancePropertyModifications(body);
        var spawn = red.transform.position;
        spawn.y = tofu.transform.position.y; // Preserve model-specific suspension clearance.
        tofu.transform.SetPositionAndRotation(spawn, red.transform.rotation);
        PrefabUtility.RecordPrefabInstancePropertyModifications(tofu.transform);
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        if (!grid) grid = new GameObject("Player car selection").AddComponent<TrackCarSelection>();
        grid.redCoupe = red;
        grid.tofu86 = tofu;
        Save(scene);
        AssetDatabase.SaveAssets();
    }

    static void Save(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + scene.path);
    }

    static void StylePrefab()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/UI/MainMenu", "Tofu86");
        const string sourcePath = Textures + "VehiclesTex/Car_Tofu86.png";
        var original = new Texture2D(2, 2);
        original.LoadImage(File.ReadAllBytes(sourcePath));
        // The source atlas assigns both body panels and trim by UV. Keep the
        // panda livery, lamps and indicators; compress the baked specular ramps.
        const int size = 256;
        var palette = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size, v = (y + .5f) / size;
                Color src = original.GetPixelBilinear(u, v);
                if (v >= .25f && u < .375f)
                    pixels[y * size + x] = Color.Lerp(new Color32(199, 196, 181, 255),
                        new Color32(240, 238, 221, 255), Mathf.InverseLerp(.57f, 1f, src.r));
                else if (v >= .25f && u < .75f)
                    pixels[y * size + x] = Color.Lerp(new Color32(35, 42, 45, 255),
                        new Color32(58, 68, 70, 255), Mathf.InverseLerp(.15f, .43f, src.r));
                else if (Mathf.Abs(src.r - src.b) < .04f)
                    pixels[y * size + x] = Color.Lerp(new Color32(32, 43, 47, 255),
                        new Color32(155, 170, 170, 255), src.r * src.r);
                else pixels[y * size + x] = src;
            }
        palette.SetPixels32(pixels); palette.Apply();
        string path = Dir + "/Panda coupe palette.png";
        File.WriteAllBytes(path, palette.EncodeToPNG());
        Object.DestroyImmediate(original); Object.DestroyImmediate(palette);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();

        var paint = Faceted("Panda ivory and graphite", Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        var alloy = Tofu86StockWheelAuthoring.SharedRim.GetComponent<MeshRenderer>().sharedMaterial;
        var rubber = AssetDatabase.LoadAssetAtPath<Material>(Facets + "Charcoal rubber.mat");
        var car = PrefabUtility.LoadPrefabContents(Tofu);
        try
        {
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material mat = r.name switch { "Car body" => paint, "WheelsBase" => alloy, "TireBase" => rubber, _ => null };
                if (mat) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            }
            Tofu86StockWheelAuthoring.ApplyToCar(car.transform);
            PrefabUtility.SaveAsPrefabAsset(car, Tofu);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    static Material Faceted(string name, Color tint, Texture tex)
    {
        var path = Dir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) { mat = new Material(Shader.Find("Chasing Horizon/Matte Facets")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetColor("_BaseColor", tint); mat.SetTexture("_BaseMap", tex); EditorUtility.SetDirty(mat);
        return mat;
    }

    public static void AddShowcase(MainMenuController menu)
    {
        menu.redShowcase = menu.displayCar;
        menu.tofuShowcase = BuildVisualShowcase(menu, Tofu, PreviewName);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BmwM3Authoring.PrefabPath))
            menu.bmwShowcase = BuildVisualShowcase(menu, BmwM3Authoring.PrefabPath, "BMW M3 - showcase");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(RoadsterAuthoring.PrefabPath))
            menu.roadsterShowcase = BuildVisualShowcase(menu, RoadsterAuthoring.PrefabPath, "Roadster - showcase");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(LancerAuthoring.PrefabPath))
            menu.lancerShowcase = BuildVisualShowcase(menu, LancerAuthoring.PrefabPath, "Lancer Evo - showcase");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(SkylineAuthoring.PrefabPath))
            menu.skylineShowcase = BuildVisualShowcase(menu, SkylineAuthoring.PrefabPath, "Skyline - showcase");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(SyclonePeugeotAuthoring.SyclonePath))
            menu.sycloneShowcase = BuildVisualShowcase(menu, SyclonePeugeotAuthoring.SyclonePath, "Syclone - showcase");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(SyclonePeugeotAuthoring.PeugeotPath))
            menu.peugeotShowcase = BuildVisualShowcase(menu, SyclonePeugeotAuthoring.PeugeotPath, "Peugeot - showcase");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(NewCarsAuthoring.PorschePath))
            menu.porsche911Showcase = BuildVisualShowcase(menu, NewCarsAuthoring.PorschePath, "Porsche 911 - showcase");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(NewCarsAuthoring.ViperPath))
            menu.dodgeViperShowcase = BuildVisualShowcase(menu, NewCarsAuthoring.ViperPath, "Dodge Viper - showcase");
    }

    internal static Transform BuildVisualShowcase(MainMenuController menu, string prefabPath, string previewName)
    {
        var previous = menu.transform.Find(previewName);
        if (previous) Object.DestroyImmediate(previous.gameObject);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        // Copy only the render hierarchy: garage models never start controllers,
        // audio, physics, smoke, or a chase camera.
        var display = new GameObject(previewName).transform;
        display.SetParent(menu.transform, false);
        foreach (Transform child in asset.transform) CopyVisual(child, display);
        display.rotation = menu.redShowcase.rotation;
        var redBounds = BoundsOf(menu.redShowcase);
        var bounds = BoundsOf(display);
        display.localScale *= redBounds.size.z / bounds.size.z;
        bounds = BoundsOf(display);
        display.position += new Vector3(redBounds.center.x - bounds.center.x,
            redBounds.min.y - bounds.min.y, redBounds.center.z - bounds.center.z);
        display.gameObject.SetActive(false);
        return display;
    }

    static Bounds BoundsOf(Transform t)
    {
        var renderers = t.GetComponentsInChildren<MeshRenderer>();
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    static void CopyVisual(Transform src, Transform parent)
    {
        if (!src.gameObject.activeSelf || !src.GetComponentInChildren<MeshRenderer>()) return;
        var t = new GameObject(src.name).transform;
        t.SetParent(parent, false); t.SetLocalPositionAndRotation(src.localPosition, src.localRotation);
        t.localScale = src.localScale;
        if (src.TryGetComponent<MeshFilter>(out var mf) && src.TryGetComponent<MeshRenderer>(out var r) && r.enabled)
        {
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var copy = t.gameObject.AddComponent<MeshRenderer>();
            copy.sharedMaterials = r.sharedMaterials;
            copy.shadowCastingMode = r.shadowCastingMode;
            copy.receiveShadows = r.receiveShadows;
        }
        foreach (Transform child in src) CopyVisual(child, t);
    }
}
