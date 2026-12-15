using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class BmwM3Authoring
{
    internal const string PrefabPath = "Assets/Prefab/Cars/BMW M3.prefab";
    private const string RedPath = "Assets/Prefab/Cars/Red Coupe.prefab";
    private const string Folder = "Assets/3D Models/Cars/BMW M3";
    private const string SharedArt = "Assets/UI/MainMenu/Countryside/Faceted/";
    private const string BrakeArt = "Assets/Effects/Brake Lights/";
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };

    [MenuItem("Tools/Chasing Horizon/Author BMW M3")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildPrefab();

        var menuScene = EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        MainMenuBuilder.RefreshGarage(menu);
        menu.bmwShowcase = GarageAuthoring.BuildVisualShowcase(menu, PrefabPath, "BMW M3 - showcase");
        if (!EditorSceneManager.SaveScene(menuScene)) throw new IOException("Could not save BMW Garage setup.");

        var track = EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        var spawn = grid.redCoupe.transform;
        if (!grid.bmwM3)
            grid.bmwM3 = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PrefabPath), track);
        // The BMW wheel centers sit higher relative to the model origin.
        var position = spawn.position;
        position.y = grid.tofu86.transform.position.y;
        grid.bmwM3.transform.SetPositionAndRotation(position, spawn.rotation);
        grid.bmwM3.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(grid.bmwM3.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(grid.bmwM3);
        if (!EditorSceneManager.SaveScene(track)) throw new IOException("Could not save BMW Track setup.");
        AssetDatabase.SaveAssets();
        Debug.Log("BMW M3 authored: playable prefab, Garage preview and Track spawn.");
    }

    internal static void BuildPrefab()
    {
        var red = Load<GameObject>(RedPath);
        var car = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var pivot = car.transform.Find("Car body");
            if (!pivot)
            {
                pivot = Child(car.transform, "Car body");
                // Preserve the FBX transform. Put suspension motion on a unit-scale pivot.
                car.transform.Find("Body").SetParent(pivot, false);
            }
            var body = pivot.Find("Body").GetComponent<MeshRenderer>();
            var bodyFilter = body.GetComponent<MeshFilter>();
            bodyFilter.sharedMesh = ImportedBody();
            FitBrakeLamps(car, pivot, bodyFilter, red);
            bodyFilter.sharedMesh = SplitWindowMaterial(pivot, bodyFilter, bodyFilter.sharedMesh);
            body.sharedMaterials = new[] { MakePaint(), Load<Material>(SharedArt + "Smoked blue glass.mat") };
            foreach (string name in WheelNames)
            {
                var wheel = car.transform.Find(name);
                wheel.GetComponent<MeshRenderer>().sharedMaterial = Load<Material>(SharedArt + "Charcoal rubber.mat");
                foreach (Transform child in wheel)
                    child.GetComponent<MeshRenderer>().sharedMaterial = Load<Material>(SharedArt + "Cast alloy.mat");
            }

            Copy<Rigidbody>(red, car);
            var collider = Copy<BoxCollider>(red, car);
            var bounds = body.bounds;
            collider.center = car.transform.InverseTransformPoint(bounds.center);
            collider.size = Vector3.Scale(bounds.size, new Vector3(.92f, .85f, .94f));
            var controller = new SerializedObject(Copy<ArcadeCarController>(red, car));
            controller.FindProperty("carBody").objectReferenceValue = pivot;
            string[] bindings = { "frontLeft", "frontRight", "rearLeft", "rearRight" };
            for (int i = 0; i < WheelNames.Length; i++)
                controller.FindProperty(bindings[i]).objectReferenceValue = car.transform.Find(WheelNames[i]);
            controller.ApplyModifiedPropertiesWithoutUndo();
            EngineAudioAuthoring.Assign(Copy<CarEngineAudio>(red, car), "BmwM3");
            Copy<TireSkidMarks>(red, car);
            Copy<TireSmoke>(red, car);
            Copy<FrontTireSparks>(red, car);
            var exhaust = new SerializedObject(Copy<ExhaustAfterfire>(red, car));
            var outlets = exhaust.FindProperty("outlets");
            outlets.arraySize = 2;
            outlets.GetArrayElementAtIndex(0).vector3Value = new Vector3(-.29f, .164f, -1.398f);
            outlets.GetArrayElementAtIndex(1).vector3Value = new Vector3(.29f, .164f, -1.398f);
            exhaust.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    // Rebuild just the shared mesh, leaving the prefab and scene bindings intact.
    internal static void RebuildWindowMesh()
    {
        var car = Load<GameObject>(PrefabPath);
        var pivot = car.transform.Find("Car body");
        var filter = pivot.Find("Body").GetComponent<MeshFilter>();
        SplitWindowMaterial(pivot, filter, ImportedBody());
        AssetDatabase.SaveAssets();
    }

    private static Mesh ImportedBody() => AssetDatabase.LoadAllAssetsAtPath(Folder + "/source/BMW.fbx").OfType<Mesh>()
        .Single(m => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m, out string _, out long id)
            && id == 2959467708922500008L);

    private static Mesh SplitWindowMaterial(Transform pivot, MeshFilter filter, Mesh original)
    {
        var matrix = pivot.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var points = original.vertices.Select(p => matrix.MultiplyPoint3x4(p)).ToArray();
        var uv = original.uv;
        var opaque = new List<int>();
        var glass = new List<int>();
        // The lower edge of the rear windshield reaches z = -1.096 in
        // body space. The glass swatch selects the pane without tinting its trim.
        bool Window(int i) => uv[i].x >= .375f && uv[i].x < .5f && uv[i].y < .125f
            && points[i].y > .40f && points[i].z > -1.10f && points[i].z < 1.05f;
        var triangles = original.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var part = Window(triangles[i]) && Window(triangles[i + 1]) && Window(triangles[i + 2]) ? glass : opaque;
            part.Add(triangles[i]);
            part.Add(triangles[i + 1]);
            part.Add(triangles[i + 2]);
        }
        if (glass.Count == 0) throw new InvalidOperationException("BMW window faces not found in source atlas.");
        var mesh = Object.Instantiate(original);
        mesh.name = "BMW M3 Toon Body";
        mesh.subMeshCount = 2;
        mesh.SetTriangles(opaque, 0, false);
        mesh.SetTriangles(glass, 1, false);
        const string meshPath = Folder + "/BMW M3 Toon Body.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (existing)
        {
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, meshPath);
        return mesh;
    }

    private static Material MakePaint()
    {
        var source = new Texture2D(2, 2);
        source.LoadImage(File.ReadAllBytes(Folder + "/textures/Black_Texture.png"));
        var pixels = source.GetPixels32();
        // The model UVs already pick out lamp, trim and paint swatches. Regrade
        // the original atlas in place so the molded details keep those boundaries.
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            int x = i % source.width, y = i / source.width;
            float l = p.r / 255f;
            if (y >= source.height / 8)
                pixels[i] = Color.Lerp(new Color32(29, 35, 40, 255), new Color32(99, 111, 117, 255),
                    Mathf.InverseLerp(.075f, .42f, l));
            else if (x < source.width / 2)
                pixels[i] = Color.Lerp(new Color32(25, 31, 37, 255), new Color32(193, 204, 197, 255), l);
            else if (x >= source.width * 7 / 8)
                pixels[i] = new Color32(223, 226, 208, 255);
            else if (x >= source.width * 6 / 8)
                pixels[i] = Color.Lerp(new Color32(88, 27, 29, 255), new Color32(207, 69, 50, 255), l);
        }
        source.SetPixels32(pixels);
        source.Apply();
        string atlasPath = Folder + "/textures/BMW graphite palette.png";
        File.WriteAllBytes(atlasPath, source.EncodeToPNG());
        Object.DestroyImmediate(source);
        AssetDatabase.ImportAsset(atlasPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(atlasPath);
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();

        string paintPath = Folder + "/Materials/BMW graphite coachwork.mat";
        var paint = AssetDatabase.LoadAssetAtPath<Material>(paintPath);
        if (!paint)
        {
            paint = new Material(Load<Material>(SharedArt + "Brick red coachwork.mat"));
            AssetDatabase.CreateAsset(paint, paintPath);
        }
        paint.SetTexture("_BaseMap", Load<Texture2D>(atlasPath));
        paint.SetFloat("_OutlineWidth", .0045f);
        EditorUtility.SetDirty(paint);
        return paint;
    }

    private static void FitBrakeLamps(GameObject car, Transform pivot, MeshFilter filter, GameObject red)
    {
        FitBrakeLamps(car, pivot, filter, red, Folder + "/BMW M3 Brake Lenses.asset",
            (point, uv) => uv.x >= .75f && uv.x < .875f && uv.y < .125f && point.z < -1.15f);
    }

    internal static void FitBrakeLamps(GameObject car, Transform pivot, MeshFilter filter, GameObject template,
        string lensPath, Func<Vector3, Vector2, bool> isLensVertex)
    {
        var mesh = filter.sharedMesh;
        var source = mesh.vertices;
        var uv = mesh.uv;
        var surfaceToBody = pivot.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var points = source.Select(p => surfaceToBody.MultiplyPoint3x4(p)).ToArray();
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        var lensUv = new List<Vector2>();
        bool LampVertex(int i) => isLensVertex(points[i], uv[i]);
        var triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            if (!LampVertex(triangles[i]) || !LampVertex(triangles[i + 1]) || !LampVertex(triangles[i + 2])) continue;
            for (int k = 0; k < 3; k++)
            {
                indices.Add(vertices.Count);
                vertices.Add(points[triangles[i + k]] + Vector3.back * .0025f);
                lensUv.Add(uv[triangles[i + k]]);
            }
        }
        if (!vertices.Any(p => p.x < 0f) || !vertices.Any(p => p.x > 0f))
            throw new InvalidOperationException(car.name + ": both rear lamps must match the source atlas.");
        var lensesMesh = new Mesh { name = Path.GetFileNameWithoutExtension(lensPath) };
        lensesMesh.SetVertices(vertices);
        lensesMesh.SetUVs(0, lensUv);
        lensesMesh.SetTriangles(indices, 0);
        lensesMesh.RecalculateNormals();
        var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(lensPath);
        if (savedMesh) { EditorUtility.CopySerialized(lensesMesh, savedMesh); Object.DestroyImmediate(lensesMesh); }
        else { AssetDatabase.CreateAsset(lensesMesh, lensPath); savedMesh = lensesMesh; }

        var fixture = Child(pivot, "Brake Lights");
        GetOrAdd<MeshFilter>(fixture.gameObject).sharedMesh = savedMesh;
        var lenses = GetOrAdd<MeshRenderer>(fixture.gameObject);
        lenses.sharedMaterial = Load<Material>(BrakeArt + "Brake Lens.mat");
        lenses.shadowCastingMode = ShadowCastingMode.Off;
        var fixtureTemplate = template.transform.Find("Car body/Brake Lights");
        var brake = new SerializedObject(Copy<CarBrakeLights>(template, car));
        brake.FindProperty("lenses").objectReferenceValue = lenses;
        var lights = brake.FindProperty("brakeLights");
        var glows = brake.FindProperty("sourceGlows");
        lights.arraySize = glows.arraySize = 2;
        for (int i = 0; i < 2; i++)
        {
            string name = i == 0 ? "Left Brake Light" : "Right Brake Light";
            var lamp = fixture.Find(name);
            if (!lamp)
            {
                lamp = Object.Instantiate(fixtureTemplate.Find(name).gameObject, fixture).transform;
                lamp.name = name;
            }
            var side = vertices.Where(p => i == 0 ? p.x < 0f : p.x > 0f).ToArray();
            var center = (side.Aggregate(Vector3.Min) + side.Aggregate(Vector3.Max)) * .5f;
            lamp.localPosition = center + Vector3.back * .045f;
            lights.GetArrayElementAtIndex(i).objectReferenceValue = lamp.GetComponent<Light>();
            glows.GetArrayElementAtIndex(i).objectReferenceValue = lamp.GetComponent<LensFlareComponentSRP>();
        }
        brake.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static T Load<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing BMW dependency: " + path);

    private static T GetOrAdd<T>(GameObject owner) where T : Component =>
        owner.TryGetComponent<T>(out var component) ? component : owner.AddComponent<T>();

    internal static T Copy<T>(GameObject source, GameObject destination) where T : Component
    {
        T result = GetOrAdd<T>(destination);
        EditorUtility.CopySerialized(source.GetComponent<T>(), result);
        return result;
    }

    internal static Transform Child(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child) return child;
        child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }
}
