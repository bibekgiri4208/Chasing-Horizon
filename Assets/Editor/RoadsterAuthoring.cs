using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static BmwM3Authoring;
using Object = UnityEngine.Object;

public static class RoadsterAuthoring
{
    internal const string PrefabPath = "Assets/Prefab/Cars/Roadster.prefab";
    private const string OriginalPath = "Assets/Prefab/Cars/Rodster.prefab";
    private const string Folder = "Assets/3D Models/Cars/Rodster";
    private const string SharedArt = "Assets/UI/MainMenu/Countryside/Faceted/";

    [MenuItem("Tools/Chasing Horizon/Author Roadster")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath))
        {
            string error = AssetDatabase.MoveAsset(OriginalPath, PrefabPath);
            if (error.Length > 0) throw new IOException(error);
        }
        BuildRoadsterPrefab();
        var menuScene = EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        MainMenuBuilder.RefreshGarage(menu);
        menu.roadsterShowcase = GarageAuthoring.BuildVisualShowcase(menu, PrefabPath, "Roadster - showcase");
        if (!EditorSceneManager.SaveScene(menuScene)) throw new IOException("Could not save Roadster Garage setup.");

        var track = EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        if (!grid.roadster)
            grid.roadster = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PrefabPath), track);
        grid.roadster.transform.SetPositionAndRotation(grid.tofu86.transform.position, grid.redCoupe.transform.rotation);
        grid.roadster.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(grid.roadster.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(grid.roadster);
        if (!EditorSceneManager.SaveScene(track)) throw new IOException("Could not save Roadster Track setup.");
        AssetDatabase.SaveAssets();
        Debug.Log("ROADSTER AUTHORING PASS: playable prefab, Garage preview, and Track spawn.");
    }

    private static void BuildRoadsterPrefab()
    {
        var red = Load<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
        var car = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            car.name = "Roadster";
            var pivot = car.transform.Find("Car body");
            if (!pivot)
            {
                pivot = Child(car.transform, "Car body");
                car.transform.Find("Body").SetParent(pivot, false);
            }
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            var source = ImportedBody();
            body.sharedMesh = source;
            Copy<Rigidbody>(red, car);
            var collider = Copy<BoxCollider>(red, car);
            var bounds = body.GetComponent<MeshRenderer>().bounds;
            collider.center = car.transform.InverseTransformPoint(bounds.center);
            collider.size = Vector3.Scale(bounds.size, new Vector3(.92f, .85f, .94f));
            var config = new SerializedObject(Copy<ArcadeCarController>(red, car));
            config.FindProperty("carBody").objectReferenceValue = pivot;
            var wheels = new[] { ("FL", "frontLeft"), ("FR", "frontRight"), ("RL", "rearLeft"), ("RR", "rearRight") };
            foreach (var (name, property) in wheels)
            {
                var wheel = car.transform.Find(name);
                config.FindProperty(property).objectReferenceValue = wheel;
                wheel.GetComponent<MeshRenderer>().sharedMaterial = Load<Material>(SharedArt + "Charcoal rubber.mat");
                foreach (var child in wheel.GetComponentsInChildren<MeshRenderer>())
                    if (child.transform != wheel) child.sharedMaterial = Load<Material>(SharedArt + "Cast alloy.mat");
            }
            config.ApplyModifiedPropertiesWithoutUndo();
            EngineAudioAuthoring.Assign(Copy<CarEngineAudio>(red, car), "Roadster");
            Copy<TireSkidMarks>(red, car);
            Copy<TireSmoke>(red, car);
            Copy<FrontTireSparks>(red, car);
            var exhaust = new SerializedObject(Copy<ExhaustAfterfire>(red, car));
            var outlets = exhaust.FindProperty("outlets");
            outlets.arraySize = 2;
            // The modeled tips are staggered, not symmetrical about the bumper.
            outlets.GetArrayElementAtIndex(0).vector3Value = new Vector3(-.231f, .155f, -1.283f);
            outlets.GetArrayElementAtIndex(1).vector3Value = new Vector3(.266f, .156f, -1.137f);
            exhaust.ApplyModifiedPropertiesWithoutUndo();
            FitBrakeLamps(car, pivot, body, red, Folder + "/Roadster Brake Lenses.asset",
                (p, uv) => uv.x >= .656f && uv.x < .766f && uv.y < .11f && p.z < -1.18f && p.y > .38f);
            body.sharedMesh = SplitGlass(pivot, body, source);
            body.GetComponent<MeshRenderer>().sharedMaterials = new[] { MakePaint(), Load<Material>(SharedArt + "Smoked blue glass.mat") };
            PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    internal static void RebuildWindowMesh()
    {
        var car = Load<GameObject>(PrefabPath);
        var pivot = car.transform.Find("Car body");
        SplitGlass(pivot, pivot.Find("Body").GetComponent<MeshFilter>(), ImportedBody());
        AssetDatabase.SaveAssets();
    }

    private static Mesh ImportedBody() =>
        AssetDatabase.LoadAllAssetsAtPath(Folder + "/source/Rodster.fbx").OfType<Mesh>()
            .Single(m => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m, out string _, out long id)
                && id == -3014937882001165872L);

    private static Mesh SplitGlass(Transform pivot, MeshFilter body, Mesh source)
    {
        var matrix = pivot.worldToLocalMatrix * body.transform.localToWorldMatrix;
        var vertices = source.vertices.Select(p => matrix.MultiplyPoint3x4(p)).ToArray();
        var uv = source.uv;
        var solid = new List<int>();
        var glass = new List<int>();
        // The lamps use the same pale swatch as the windows; only take cabin faces.
        bool IsPane(int i) => uv[i].x >= .328f && uv[i].x < .438f && uv[i].y < .11f &&
            vertices[i].y > .50f && vertices[i].z > -.48f && vertices[i].z < .69f;
        var indices = source.triangles;
        for (int i = 0; i < indices.Length; i += 3)
        {
            int a = indices[i], b = indices[i + 1], c = indices[i + 2];
            var target = IsPane(a) && IsPane(b) && IsPane(c) ? glass : solid;
            target.Add(a);
            target.Add(b);
            target.Add(c);
        }
        if (glass.Count == 0) throw new InvalidOperationException("Roadster cabin glass is missing.");
        var mesh = Object.Instantiate(source);
        mesh.name = "Roadster Toon Body";
        mesh.subMeshCount = 2;
        mesh.SetTriangles(solid, 0, false);
        mesh.SetTriangles(glass, 1, false);
        const string path = Folder + "/Roadster Toon Body.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!existing)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    internal static Material MakePaint()
    {
        var source = new Texture2D(2, 2);
        source.LoadImage(File.ReadAllBytes(Folder + "/textures/blue.png"));
        const int size = 1024;
        var atlas = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size, v = (y + .5f) / size;
                Color original = source.GetPixelBilinear(u, v);
                // Keep the source UV swatches, lamp colors, and trim.
                pixels[y * size + x] = v > .111f && u > .110f
                    ? Color.Lerp(new Color32(28, 54, 88, 255), new Color32(99, 144, 184, 255),
                        Mathf.InverseLerp(.22f, .82f, original.b))
                    : original;
            }
        PaintPlate(pixels, size);
        atlas.SetPixels32(pixels);
        atlas.Apply();
        string atlasPath = Folder + "/textures/Roadster blue palette.png";
        File.WriteAllBytes(atlasPath, atlas.EncodeToPNG());
        Object.DestroyImmediate(atlas);
        Object.DestroyImmediate(source);
        AssetDatabase.ImportAsset(atlasPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(atlasPath);
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        string paintPath = Folder + "/Roadster blue coachwork.mat";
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

    private static void PaintPlate(Color32[] pixels, int size)
    {
        // Both plates sample this patch of the atlas. Keep the border and color stripe.
        var panel = new Color32(51, 51, 51, 255);
        var ink = new Color32(247, 245, 230, 255);
        var b = new Vector2[] { new(0, 0), new(5.3f, 0), new(7, 1.25f), new(7, 3.15f),
            new(6, 4), new(7, 4.9f), new(7, 6.75f), new(5.3f, 8), new(0, 8) };
        var g = new Vector2[] { new(1.5f, 0), new(6.15f, 0), new(7, .85f), new(7, 1.85f),
            new(2.7f, 1.85f), new(2, 2.5f), new(2, 5.5f), new(2.7f, 6.15f), new(5.15f, 6.15f),
            new(5.15f, 4.85f), new(3.7f, 4.85f), new(3.7f, 3.25f), new(7, 3.25f), new(7, 6.6f),
            new(5.65f, 8), new(1.5f, 8), new(0, 6.6f), new(0, 1.4f) };

        // Coordinates are in the 1024px authored palette, measured from the bottom.
        for (int y = 16; y < 96; y++)
            for (int x = 808; x < 1000; x++)
            {
                int covered = 0;
                for (int sy = 0; sy < 2; sy++)
                    for (int sx = 0; sx < 2; sx++)
                    {
                        float down = (86f - y - (.25f + sy * .5f)) / 7.5f;
                        float across = (x + .25f + sx * .5f - 841f) / 7.5f - (8f - down) * .15f;
                        bool hole = across > 1.95f && across < 5.05f &&
                            (down > 1.65f && down < 3.16f || down > 4.84f && down < 6.35f);
                        if (Inside(b, across, down) && !hole || Inside(g, across - 9.1f, down)) covered++;
                    }
                pixels[y * size + x] = Color.Lerp(panel, ink, covered * .25f);
            }
    }

    private static bool Inside(Vector2[] outline, float x, float y)
    {
        bool inside = false;
        for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
        {
            Vector2 a = outline[i], b = outline[j];
            if ((a.y > y) != (b.y > y) && x < a.x + (b.x - a.x) * (y - a.y) / (b.y - a.y))
                inside = !inside;
        }
        return inside;
    }
}
