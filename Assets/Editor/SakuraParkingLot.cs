using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Bake the painting across a real floor and back wall. The car, its shadow,
// the racer and floating petals are rendered independently of the painting.
public static class SakuraParkingLot
{
    const string ScenePath = "Assets/Scenes/Main menu.unity";
    const string Folder = "Assets/UI/MainMenu/";
    const string Name = "Sakura Parking Lot";

    [MenuItem("Tools/Chasing Horizon/Build Sakura Parking Lot")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        Apply(UnityEngine.Object.FindAnyObjectByType<MainMenuController>());
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + ScenePath);
    }

    internal static void Apply(MainMenuController menu)
    {
        var painting = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Sakura Parking.png");
        var shader = Shader.Find("Chasing Horizon/Sakura Parking");
        if (!painting || !shader) throw new InvalidOperationException("Missing Sakura Parking painting or shader.");
        var roots = menu.gameObject.scene.GetRootGameObjects();
        foreach (var root in roots)
            if (root.name == "Countryside - Blossom Bend" || root.name == "Global Volume")
                root.SetActive(false);
        roots.First(root => root.name == "Ground").GetComponent<MeshRenderer>().enabled = false;
        RenderSettings.fog = false;
        var sun = RenderSettings.sun;
        sun.color = new Color32(255, 239, 227, 255);
        sun.intensity = 1.65f;
        sun.shadowStrength = .9f;
        sun.shadows = LightShadows.Soft;

        var camera = menu.menuCamera;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        camera.aspect = 1672f / 941f;
        menu.FrameShowcase();
        var level = Quaternion.LookRotation(Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up));
        sun.transform.rotation = level * Quaternion.LookRotation(new Vector3(-.23f, -1f, .65f));
        var lot = roots.FirstOrDefault(root => root.name == Name);
        if (!lot) lot = new GameObject(Name, typeof(MeshFilter), typeof(MeshRenderer));
        lot.transform.SetPositionAndRotation(menu.showcaseCenter, level);

        const string meshPath = Folder + Name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (!mesh)
        {
            mesh = new Mesh { name = Name };
            AssetDatabase.CreateAsset(mesh, meshPath);
        }
        // The bend is at the foot of the painted wall, behind the longest car.
        Vector3 eye = lot.transform.InverseTransformPoint(camera.transform.position);
        float back = eye.z + 5.7f;
        float front = eye.z + .25f;
        var vertices = new Vector3[] {
            new(-15, 0, front), new(15, 0, front), new(-15, 0, back),
            new(15, 0, back), new(-15, 10, back), new(15, 10, back)
        };
        var projection = new Vector3[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 view = camera.WorldToViewportPoint(lot.transform.TransformPoint(vertices[i]));
            // The 1678 x 937 composition has painted overscan on all four sides.
            projection[i] = new Vector3((361 + view.x * 1678) / 2400f,
                (215 + view.y * 937) / 1364f, 1) * view.z;
        }
        camera.ResetAspect();
        mesh.vertices = vertices;
        mesh.SetUVs(0, projection);
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 };
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        lot.GetComponent<MeshFilter>().sharedMesh = mesh;

        const string materialPath = Folder + Name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.mainTexture = painting;
        EditorUtility.SetDirty(material);
        var renderer = lot.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = true;
    }
}
