using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static BmwM3Authoring;
using Object = UnityEngine.Object;

// Explicit, repeatable authoring: never runs automatically on import.
public static class SyclonePeugeotAuthoring
{
    internal const string SyclonePath = "Assets/Prefab/Cars/Syclone.prefab";
    internal const string PeugeotPath = "Assets/Prefab/Cars/Peugeot.prefab";
    private const string Art = "Assets/UI/MainMenu/Countryside/Faceted/";
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };
    private static readonly string[] Bindings = { "frontLeft", "frontRight", "rearLeft", "rearRight" };

    [MenuItem("Tools/Chasing Horizon/Author Syclone and Peugeot")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            BuildPrefab("Syclone", "GreenTexture.png", new Color32(62, 126, 68, 255));
            BuildPrefab("Peugeot", "Blue_Texture.png", new Color32(44, 126, 161, 255));
            CarPanelInkBuilder.BakeCars("Syclone", "Peugeot");
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            menu.sycloneShowcase = GarageAuthoring.BuildVisualShowcase(menu, SyclonePath, "Syclone - showcase");
            menu.peugeotShowcase = GarageAuthoring.BuildVisualShowcase(menu, PeugeotPath, "Peugeot - showcase");
            if (menu.garageSlider) menu.garageSlider.maxValue = Enum.GetValues(typeof(GarageCar)).Length - 1;
            Save(scene);
            foreach (string path in new[] { "Assets/Scenes/Track.unity", AlpineEndlessBuilder.ScenePath })
            {
                scene = EditorSceneManager.OpenScene(path);
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                grid.syclone = PlaceCar(scene, grid, grid.syclone, SyclonePath);
                grid.peugeot = PlaceCar(scene, grid, grid.peugeot, PeugeotPath);
                EditorUtility.SetDirty(grid);
                Save(scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("SYCLONE / PEUGEOT AUTHORING PASS: toon prefabs, eight-car Garage, Track and Alpine spawns.");
        }
        finally
        {
            if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(previous);
        }
    }

    private static void Save(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + scene.path);
    }

    private static GameObject PlaceCar(Scene scene, TrackCarSelection grid, GameObject car, string path)
    {
        if (!car) car = scene.GetRootGameObjects().FirstOrDefault(g =>
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == path);
        if (!car) car = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), scene);
        car.transform.SetPositionAndRotation(grid.tofu86.transform.position, grid.redCoupe.transform.rotation);
        // Fit the tire contact plane, not the body bounding box or another model's origin.
        float MinY(GameObject owner) => Wheels.Min(w =>
            owner.transform.Find(w).GetComponentsInChildren<MeshRenderer>(true).Min(r => r.bounds.min.y));
        car.transform.position += Vector3.up * (MinY(grid.tofu86) - MinY(car));
        car.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(car.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(car);
        return car;
    }

    private static void BuildPrefab(string name, string texture, Color32 pigment)
    {
        string path = "Assets/Prefab/Cars/" + name + ".prefab";
        string folder = "Assets/3D Models/Cars/" + name;
        var template = Load<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
        var car = PrefabUtility.LoadPrefabContents(path);
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.transform.localScale = Vector3.one;
            var pivot = Child(car.transform, "Car body");
            var shell = pivot.Find("Body") ?? car.transform.Find("Body");
            if (shell.parent != pivot) shell.SetParent(pivot, false);
            var filter = shell.GetComponent<MeshFilter>();
            // Always start from the imported body, including on subsequent authoring runs.
            var source = AssetDatabase.LoadAllAssetsAtPath(folder + "/source/" + name + ".fbx")
                .OfType<Mesh>().Single(m => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m, out string _, out long id) &&
                    id == (name == "Syclone" ? 2959467708922500008L : -2813673232419840024L));
            filter.sharedMesh = source;
            var toCar = pivot.worldToLocalMatrix * shell.localToWorldMatrix;
            var points = source.vertices.Select(toCar.MultiplyPoint3x4).ToArray();
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) bounds.Encapsulate(p);
            FitBrakeLamps(car, pivot, filter, template, folder + "/" + name + " Brake Lenses.asset",
                (p, uv) => uv.x >= .75f && uv.x < .875f && uv.y < .125f &&
                    p.z < bounds.min.z + .35f && p.y > .3f); // Exclude the Peugeot's red rear tow loop.
            filter.sharedMesh = SplitGlass(source, points, folder + "/" + name + " Toon Body.asset");
            shell.GetComponent<MeshRenderer>().sharedMaterials =
                new[] { MakePaint(folder, name, texture, pigment), Load<Material>(Art + "Smoked blue glass.mat") };
            foreach (string wheelName in Wheels)
            {
                var wheel = car.transform.Find(wheelName);
                foreach (var r in wheel.GetComponentsInChildren<MeshRenderer>(true))
                    r.sharedMaterial = Load<Material>(Art + (r.transform == wheel ? "Charcoal rubber.mat" : "Cast alloy.mat"));
            }
            Copy<Rigidbody>(template, car);
            var collider = Copy<BoxCollider>(template, car);
            collider.center = bounds.center;
            collider.size = Vector3.Scale(bounds.size, new Vector3(.92f, .85f, .94f));
            var controller = new SerializedObject(Copy<ArcadeCarController>(template, car));
            controller.FindProperty("carBody").objectReferenceValue = pivot;
            for (int i = 0; i < Wheels.Length; i++)
                controller.FindProperty(Bindings[i]).objectReferenceValue = car.transform.Find(Wheels[i]);
            controller.ApplyModifiedPropertiesWithoutUndo();
            EngineAudioAuthoring.Assign(Copy<CarEngineAudio>(template, car), name);
            Copy<TireSkidMarks>(template, car);
            Copy<TireSmoke>(template, car);
            Copy<FrontTireSparks>(template, car);
            var exhaust = new SerializedObject(Copy<ExhaustAfterfire>(template, car));
            var outlets = exhaust.FindProperty("outlets");
            outlets.arraySize = 2;
            // Measured at the two modeled mouths, not at the bumper's bounds.
            // The effect starts .018 m behind these origins.
            outlets.GetArrayElementAtIndex(0).vector3Value = name == "Syclone"
                ? new Vector3(.1957f, .1727f, -1.3113f) : new Vector3(-.3432f, .1355f, -1.3115f);
            outlets.GetArrayElementAtIndex(1).vector3Value = name == "Syclone"
                ? new Vector3(.2366f, .1727f, -1.3113f) : new Vector3(-.3042f, .1355f, -1.3115f);
            exhaust.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(car, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    private static Mesh SplitGlass(Mesh source, Vector3[] points, string path)
    {
        var uv = source.uv;
        // Headlamps share the pale swatch, including the Syclone's upper lenses.
        bool Pane(int i) => uv[i].x >= .375f && uv[i].x < .5f && uv[i].y < .125f &&
            points[i].y > .45f && points[i].z < .9f;
        var solid = new List<int>();
        var glass = new List<int>();
        var indices = source.triangles;
        for (int i = 0; i < indices.Length; i += 3)
        {
            var part = Pane(indices[i]) && Pane(indices[i + 1]) && Pane(indices[i + 2]) ? glass : solid;
            part.AddRange(new[] { indices[i], indices[i + 1], indices[i + 2] });
        }
        if (glass.Count == 0) throw new InvalidOperationException("Missing cabin glass: " + path);
        var mesh = Object.Instantiate(source);
        mesh.name = Path.GetFileNameWithoutExtension(path);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(solid, 0);
        mesh.SetTriangles(glass, 1);
        return Store(mesh, path);
    }

    private static Mesh Store(Mesh mesh, string path)
    {
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!saved) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, saved);
        Object.DestroyImmediate(mesh);
        return saved;
    }

    private static Material MakePaint(string folder, string name, string texture, Color32 pigment)
    {
        var atlas = new Texture2D(2, 2);
        atlas.LoadImage(File.ReadAllBytes(folder + "/textures/" + texture));
        var pixels = atlas.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            if (i / atlas.width < atlas.height / 8) continue; // Keep trim, lamps and plate swatches.
            Color32 p = pixels[i];
            float t = Mathf.InverseLerp(28f, 210f, Mathf.Max(p.r, Mathf.Max(p.g, p.b)));
            pixels[i] = Color.Lerp((Color)pigment * .55f, (Color)pigment * 1.12f, t);
            pixels[i].a = 255;
        }
        atlas.SetPixels32(pixels);
        atlas.Apply();
        string atlasPath = folder + "/textures/" + name + " toon palette.png";
        File.WriteAllBytes(atlasPath, atlas.EncodeToPNG());
        Object.DestroyImmediate(atlas);
        AssetDatabase.ImportAsset(atlasPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(atlasPath);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        string path = folder + "/" + name + " toon coachwork.mat";
        var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!paint)
        {
            paint = new Material(Load<Material>(Art + "Brick red coachwork.mat"));
            AssetDatabase.CreateAsset(paint, path);
        }
        paint.SetTexture("_BaseMap", Load<Texture2D>(atlasPath));
        paint.SetFloat("_OutlineWidth", .0045f);
        EditorUtility.SetDirty(paint);
        return paint;
    }
}
