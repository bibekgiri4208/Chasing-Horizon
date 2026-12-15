using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static BmwM3Authoring;
using Object = UnityEngine.Object;

public static class SkylineAuthoring
{
    internal const string PrefabPath = "Assets/Prefab/Cars/Skyline.prefab";
    private const string RedPath = "Assets/Prefab/Cars/Red Coupe.prefab";
    private const string Folder = "Assets/3D Models/Cars/Skyline";
    private const string SharedArt = "Assets/UI/MainMenu/Countryside/Faceted/";
    private const string BrakeArt = "Assets/Effects/Brake Lights/";
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };

    [MenuItem("Tools/Chasing Horizon/Author Skyline")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildPrefab();

        var menuScene = EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        MainMenuBuilder.RefreshGarage(menu);
        menu.skylineShowcase = GarageAuthoring.BuildVisualShowcase(menu, PrefabPath, "Skyline - showcase");
        if (!EditorSceneManager.SaveScene(menuScene)) throw new IOException("Could not save Skyline Garage setup.");

        var track = EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
        var grid = Object.FindAnyObjectByType<TrackCarSelection>();
        var spawn = grid.tofu86.transform;
        if (!grid.skyline)
            grid.skyline = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PrefabPath), track);
        var position = spawn.position;
        grid.skyline.transform.SetPositionAndRotation(position, grid.redCoupe.transform.rotation);
        // Match the tire contact plane instead of copying another car's root height.
        grid.skyline.SetActive(true);
        position.y += RendererMinY(grid.tofu86) - RendererMinY(grid.skyline);
        grid.skyline.transform.position = position;
        grid.skyline.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(grid.skyline.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(grid.skyline);
        if (!EditorSceneManager.SaveScene(track)) throw new IOException("Could not save Skyline Track setup.");
        AssetDatabase.SaveAssets();
        Debug.Log("Skyline authored: playable prefab, Garage preview and Track spawn.");
    }

    internal static void BuildPrefab()
    {
        var red = Load<GameObject>(RedPath);
        var car = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            car.name = "Skyline";
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.transform.localScale = Vector3.one;

            var pivot = Child(car.transform, "Car body");
            var shell = pivot.Find("Body") ?? car.transform.Find("Body");
            if (shell.parent != pivot) shell.SetParent(pivot, false);

            var body = shell.GetComponent<MeshRenderer>();
            var filter = shell.GetComponent<MeshFilter>();
            var source = ImportedBody();
            filter.sharedMesh = source;
            FitBrakeLamps(car, pivot, filter, red, Folder + "/Skyline Brake Lenses.asset",
                (p, uv) => uv.x >= .75f && uv.x < .875f && uv.y < .125f && p.z < -1.18f);
            filter.sharedMesh = SplitWindowMaterial(pivot, filter, source);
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
            EngineAudioAuthoring.Assign(Copy<CarEngineAudio>(red, car), "Skyline");
            Copy<TireSkidMarks>(red, car);
            Copy<TireSmoke>(red, car);
            Copy<FrontTireSparks>(red, car);
            var exhaust = new SerializedObject(Copy<ExhaustAfterfire>(red, car));
            var outlets = exhaust.FindProperty("outlets");
            outlets.arraySize = 1;
            // The source body has one pipe on the left, centred at (-.245, .174)
            // and ending at z = -.387. ExhaustAfterfire starts the plume .018
            // further back, so this origin puts it at the modeled mouth.
            outlets.GetArrayElementAtIndex(0).vector3Value = new Vector3(-.245f, .174f, -1.369f);
            exhaust.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    private static Mesh ImportedBody()
    {
        var meshes = AssetDatabase.LoadAllAssetsAtPath(Folder + "/source/Skyline.fbx").OfType<Mesh>().ToArray();
        var body = meshes.FirstOrDefault(m => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m, out string _, out long id)
            && id == -2124705421725058983L);
        return body ?? meshes.Single(m => m.name == "Circle");
    }

    private static Mesh SplitWindowMaterial(Transform pivot, MeshFilter filter, Mesh original)
    {
        var matrix = pivot.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var points = original.vertices.Select(p => matrix.MultiplyPoint3x4(p)).ToArray();
        var uv = original.uv;
        var opaque = new List<int>();
        var glass = new List<int>();
        // Swatch 3 is the pale trim/glazing colour. Only the faces above the
        // beltline are cabin glass; the lamps and mirrors sit lower or further back.
        bool Window(int i) => uv[i].x >= .375f && uv[i].x < .5f && uv[i].y < .125f && points[i].y > .45f;
        var triangles = original.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var part = Window(triangles[i]) && Window(triangles[i + 1]) && Window(triangles[i + 2]) ? glass : opaque;
            part.Add(triangles[i]);
            part.Add(triangles[i + 1]);
            part.Add(triangles[i + 2]);
        }
        if (glass.Count == 0) throw new InvalidOperationException("Skyline cabin glass is missing from the source atlas.");
        var mesh = Object.Instantiate(original);
        mesh.name = "Skyline Toon Body";
        mesh.subMeshCount = 2;
        mesh.SetTriangles(opaque, 0, false);
        mesh.SetTriangles(glass, 1, false);
        const string meshPath = Folder + "/Skyline Toon Body.asset";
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
        source.LoadImage(File.ReadAllBytes(Folder + "/textures/Dark_Blue_Texture.png"));
        var pixels = source.GetPixels32();
        // Keep the eight UV swatches and their boundaries. Regrade only the
        // coachwork ramp so the factory blue reads like the rest of the roster.
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            if (i / source.width < source.height / 8) continue;
            float t = Mathf.InverseLerp(47f, 254f, p.b);
            var ink = (Color)Color.Lerp(new Color32(20, 44, 102, 255), new Color32(52, 112, 228, 255), t);
            ink.a = p.a / 255f;
            pixels[i] = ink;
        }
        source.SetPixels32(pixels);
        source.Apply();
        string atlasPath = Folder + "/textures/Skyline cobalt palette.png";
        File.WriteAllBytes(atlasPath, source.EncodeToPNG());
        Object.DestroyImmediate(source);
        AssetDatabase.ImportAsset(atlasPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(atlasPath);
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();

        string paintPath = Folder + "/Materials/Skyline ink coachwork.mat";
        var paint = AssetDatabase.LoadAssetAtPath<Material>(paintPath);
        if (!paint)
        {
            paint = new Material(Load<Material>(SharedArt + "Brick red coachwork.mat"));
            AssetDatabase.CreateAsset(paint, paintPath);
        }
        paint.SetTexture("_BaseMap", Load<Texture2D>(atlasPath));
        paint.SetFloat("_OutlineWidth", .0045f);
        paint.SetColor("_OutlineColor", new Color(.105f, .079f, .106f, 1f));
        EditorUtility.SetDirty(paint);
        return paint;
    }

    private static float RendererMinY(GameObject car)
    {
        var renderers = car.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers.Length == 0) throw new InvalidOperationException(car.name + " has no renderers.");
        float min = renderers[0].bounds.min.y;
        foreach (var renderer in renderers) min = Mathf.Min(min, renderer.bounds.min.y);
        return min;
    }
}
