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

// Explicit authoring only; importing a model must never change an open scene.
public static class NewCarsAuthoring
{
    internal const string WranglerPath = "Assets/Prefab/Cars/Wrangler.prefab";
    internal const string PorschePath = "Assets/Prefab/Cars/Porsche 911.prefab";
    internal const string ViperPath = "Assets/Prefab/Cars/Dodge Viper.prefab";
    internal const float SourceScale = .6f;
    private const string Art = "Assets/UI/MainMenu/Countryside/Faceted/";
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };
    private static readonly string[] Bindings = { "frontLeft", "frontRight", "rearLeft", "rearRight" };

    [MenuItem("Tools/Chasing Horizon/Author Wrangler Porsche and Viper")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            SetSourceScale("Wrangler", "Wrangler");
            SetSourceScale("Porsche 911", "Porsche_911");
            SetSourceScale("Dodge Viper", "Dodge Viper");
            BuildPrefab("Wrangler", "Wrangler", "blue.png");
            BuildPrefab("Porsche 911", "Porsche_911", "Black_Texture_2.png");
            BuildPrefab("Dodge Viper", "Dodge Viper", "Red Texture.png");
            CarPanelInkBuilder.BakeCars("Wrangler", "Porsche 911", "Dodge Viper");
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            menu.wranglerShowcase = GarageAuthoring.BuildVisualShowcase(menu, WranglerPath, "Wrangler - showcase");
            menu.porsche911Showcase = GarageAuthoring.BuildVisualShowcase(menu, PorschePath, "Porsche 911 - showcase");
            menu.dodgeViperShowcase = GarageAuthoring.BuildVisualShowcase(menu, ViperPath, "Dodge Viper - showcase");
            if (menu.garageSlider) menu.garageSlider.maxValue = Enum.GetValues(typeof(GarageCar)).Length - 1;
            Save(scene);
            foreach (string path in new[] { "Assets/Scenes/Track.unity", AlpineEndlessBuilder.ScenePath })
            {
                scene = EditorSceneManager.OpenScene(path);
                var grid = Object.FindAnyObjectByType<TrackCarSelection>();
                grid.wrangler = PlaceCar(scene, grid, grid.wrangler, WranglerPath);
                grid.porsche911 = PlaceCar(scene, grid, grid.porsche911, PorschePath);
                grid.dodgeViper = PlaceCar(scene, grid, grid.dodgeViper, ViperPath);
                EditorUtility.SetDirty(grid);
                Save(scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("NEW CARS AUTHORING PASS: three default-wheel prefabs, eleven-car Garage, Track and Alpine spawns.");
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
        float MinY(GameObject owner) => Wheels.Min(w =>
            owner.transform.Find(w).GetComponentsInChildren<MeshRenderer>(true).Min(r => r.bounds.min.y));
        car.transform.position += Vector3.up * (MinY(grid.tofu86) - MinY(car));
        car.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(car.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(car);
        return car;
    }

    private static void SetSourceScale(string name, string model)
    {
        string path = "Assets/3D Models/Cars/" + name + "/source/" + model + ".fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        if (Mathf.Approximately(importer.globalScale, SourceScale)) return;
        importer.globalScale = SourceScale;
        importer.SaveAndReimport();
    }

    private static void BuildPrefab(string name, string model, string texture)
    {
        string folder = "Assets/3D Models/Cars/" + name;
        var template = Load<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
        var imported = Object.Instantiate(Load<GameObject>(folder + "/source/" + model + ".fbx"));
        var car = Object.Instantiate(template);
        try
        {
            car.name = name;
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.transform.localScale = Vector3.one;
            Object.DestroyImmediate(car.transform.Find("Car body").gameObject);
            var pivot = Child(car.transform, "Car body");
            var original = imported.GetComponentsInChildren<MeshFilter>()
                .Single(f => !f.name.EndsWith("W", StringComparison.Ordinal));
            // The FBX importer has already applied exactly 0.6. Do not
            // normalize the length or multiply that scale into the car again.
            // SourceScale below is only for measurements in source-model units.
            const float scale = SourceScale;
            // Bake only the shell, never any of the supplied tire/rim meshes.
            var mesh = Object.Instantiate(original.sharedMesh);
            var matrix = original.transform.localToWorldMatrix;
            mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            var normalMatrix = matrix.inverse.transpose;
            mesh.normals = mesh.normals.Select(n => normalMatrix.MultiplyVector(n).normalized).ToArray();
            mesh.tangents = Array.Empty<Vector4>();
            if (name == "Wrangler")
            {
                // Its fifth wheel is baked into the shell, unlike the four
                // separately imported rolling wheels. Remove that geometry too.
                var vertices = mesh.vertices;
                bool Spare(int i)
                {
                    Vector3 p = vertices[i] / scale;
                    return Mathf.Abs(p.x) < .43f && p.z < -1.80f && p.y > .65f && p.y < 1.53f;
                }
                var remaining = new List<int>();
                var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                    if (!(Spare(indices[i]) && Spare(indices[i + 1]) && Spare(indices[i + 2])))
                        remaining.AddRange(new[] { indices[i], indices[i + 1], indices[i + 2] });
                if (remaining.Count == indices.Length) throw new InvalidOperationException("Wrangler spare wheel not found.");
                mesh.triangles = remaining.ToArray();
            }
            mesh.RecalculateBounds();
            var shell = Child(pivot, "Body").gameObject;
            var filter = shell.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = shell.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MakePaint(name, texture);
            var bounds = mesh.bounds;
            float frontAxle = 0, rearAxle = 0;
            for (int i = 0; i < Wheels.Length; i++)
            {
                var source = imported.transform.Find(Wheels[i] + "W");
                // Ignore the Wrangler's authored steering when measuring its
                // tire envelope. All cars start with straight, symmetric axles.
                source.localRotation = Quaternion.Euler(-90, 0, 0);
                var tireBounds = source.GetComponent<MeshRenderer>().bounds;
                var wheel = car.transform.Find(Wheels[i]);
                var defaultBounds = wheel.GetComponent<MeshRenderer>().bounds;
                float diameter = Mathf.Max(tireBounds.size.y, tireBounds.size.z);
                wheel.localScale = Vector3.Scale(wheel.localScale, new Vector3(
                    tireBounds.size.x / defaultBounds.size.x,
                    diameter / defaultBounds.size.y, diameter / defaultBounds.size.z));
                wheel.position += tireBounds.center - wheel.GetComponent<MeshRenderer>().bounds.center;
                if (i == 0) frontAxle = wheel.localPosition.z;
                if (i == 2) rearAxle = wheel.localPosition.z;
            }
            if (name == "Wrangler")
            {
                var spare = Object.Instantiate(car.transform.Find("RR").gameObject, pivot).transform;
                spare.name = "Spare wheel";
                spare.localPosition = new Vector3(0, 1.092f, -1.992f) * scale;
                spare.localRotation = Quaternion.Euler(0, 90, 0);
            }
            var collider = car.GetComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = Vector3.Scale(bounds.size, new Vector3(.92f, .85f, .94f));
            var controller = new SerializedObject(car.GetComponent<ArcadeCarController>());
            controller.FindProperty("carBody").objectReferenceValue = pivot;
            for (int i = 0; i < Wheels.Length; i++)
                controller.FindProperty(Bindings[i]).objectReferenceValue = car.transform.Find(Wheels[i]);
            controller.ApplyModifiedPropertiesWithoutUndo();
            // Reuse established profiles rather than shipping silent cars.
            EngineAudioAuthoring.Assign(car.GetComponent<CarEngineAudio>(),
                name == "Wrangler" ? "Syclone" : name == "Porsche 911" ? "BmwM3" : "RedCoupe");
            float lampStart = name == "Wrangler" ? .656f : .75f;
            float lampEnd = name == "Wrangler" ? .766f : .875f;
            FitBrakeLamps(car, pivot, filter, template, folder + "/" + name + " Brake Lenses.asset",
                (p, uv) => uv.x >= lampStart && uv.x < lampEnd && uv.y < .126f &&
                    p.z < rearAxle - .08f && p.y > bounds.min.y + .05f);
            var uv = mesh.uv;
            var points = mesh.vertices;
            // Measured cabin limits in the original model's metre scale.
            // Rear panes extend behind the rear axle; lamps share their pale
            // atlas swatch, so an axle cutoff would split a pane in half.
            float glassHeight = (name == "Wrangler" ? 1.23f : .82f) * scale;
            float glassRear = (name == "Wrangler" ? -1.8f : name == "Porsche 911" ? -1.5f : -1.98f) * scale;
            bool Window(int i) => uv[i].x >= (name == "Wrangler" ? .328f : .375f) &&
                uv[i].x < (name == "Wrangler" ? .438f : .5f) &&
                uv[i].y < (name == "Wrangler" ? .11f : .125f) &&
                points[i].y > glassHeight && points[i].z < frontAxle && points[i].z > glassRear;
            var solid = new List<int>();
            var glass = new List<int>();
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var part = Window(triangles[i]) && Window(triangles[i + 1]) && Window(triangles[i + 2]) ? glass : solid;
                part.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
            }
            if (glass.Count == 0) throw new InvalidOperationException(name + ": no cabin glass found.");
            mesh.subMeshCount = 2;
            mesh.SetTriangles(solid, 0);
            mesh.SetTriangles(glass, 1);
            filter.sharedMesh = Store(mesh, folder + "/" + name + " Toon Body.asset");
            renderer.sharedMaterials = new[] { renderer.sharedMaterial, Load<Material>(Art + "Smoked blue glass.mat") };
            var exhaust = new SerializedObject(car.GetComponent<ExhaustAfterfire>());
            var outlets = exhaust.FindProperty("outlets");
            outlets.arraySize = 2;
            outlets.GetArrayElementAtIndex(0).vector3Value = new Vector3(-bounds.size.x * .23f, bounds.min.y + .04f, bounds.min.z);
            outlets.GetArrayElementAtIndex(1).vector3Value = new Vector3(bounds.size.x * .23f, bounds.min.y + .04f, bounds.min.z);
            exhaust.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(car, "Assets/Prefab/Cars/" + name + ".prefab");
        }
        finally
        {
            Object.DestroyImmediate(imported);
            Object.DestroyImmediate(car);
        }
    }

    private static Mesh Store(Mesh mesh, string path)
    {
        mesh.name = Path.GetFileNameWithoutExtension(path);
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!saved) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, saved);
        Object.DestroyImmediate(mesh);
        return saved;
    }

    private static Material MakePaint(string name, string texture)
    {
        string folder = "Assets/3D Models/Cars/" + name;
        var atlas = new Texture2D(2, 2);
        atlas.LoadImage(File.ReadAllBytes(folder + "/textures/" + texture));
        var pixels = atlas.GetPixels32();
        Color32 pigment = name == "Wrangler" ? new Color32(60, 100, 149, 255) :
            name == "Porsche 911" ? new Color32(68, 77, 82, 255) : new Color32(195, 52, 48, 255);
        for (int y = 0; y < atlas.height; y++)
            for (int x = 0; x < atlas.width; x++)
            {
                // Keep the import's lamp, trim, metal and license plate swatches.
                if (y < atlas.height * (name == "Wrangler" ? .11f : .125f) ||
                    name == "Wrangler" && x < atlas.width * .11f) continue;
                Color32 p = pixels[y * atlas.width + x];
                float t = Mathf.InverseLerp(25f, 210f, Mathf.Max(p.r, Mathf.Max(p.g, p.b)));
                Color32 color = Color.Lerp((Color)pigment * .55f, (Color)pigment * 1.12f, t);
                color.a = 255;
                pixels[y * atlas.width + x] = color;
            }
        atlas.SetPixels32(pixels);
        atlas.Apply();
        string atlasPath = folder + "/textures/" + name + " toon palette.png";
        File.WriteAllBytes(atlasPath, atlas.EncodeToPNG());
        Object.DestroyImmediate(atlas);
        AssetDatabase.ImportAsset(atlasPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(atlasPath);
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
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
