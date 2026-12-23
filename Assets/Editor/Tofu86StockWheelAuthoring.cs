using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Explicit migration only. Imported source meshes and wheel mounts stay intact.
public static class Tofu86StockWheelAuthoring
{
    public const string PrefabPath = "Assets/Prefab/Cars/Tofu86.prefab";
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };

    public static MeshFilter SharedRim => AssetDatabase.LoadAssetAtPath<GameObject>(
        "Assets/Prefab/Cars/Red Coupe.prefab").transform.Find("FR")
        .GetComponentsInChildren<MeshFilter>(true).Single(f => f.name.StartsWith("RIM_"));

    [MenuItem("Tools/Chasing Horizon/Use Shared Stock Rims on Tofu86")]
    public static void Apply()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            var car = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                ApplyToCar(car.transform);
                PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(car); }

            // The showroom is a copied visual hierarchy, not a prefab instance.
            // Update only its four rim children; never rebuild the menu/scenery.
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            if (!menu || !menu.tofuShowcase) throw new InvalidOperationException("Missing Tofu86 showcase.");
            ApplyToCar(menu.tofuShowcase);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(previous);
        }
    }

    public static void ApplyToCar(Transform car)
    {
        var source = SharedRim;
        foreach (string name in Wheels)
        {
            var rim = car.Find(name).GetComponentsInChildren<MeshFilter>(true)
                .Single(f => f.name == "WheelsBase" || f.name.StartsWith("RIM_"));
            if (rim.sharedMesh != source.sharedMesh)
            {
                Bounds old = rim.sharedMesh.bounds, shared = source.sharedMesh.bounds;
                if (old.size.y >= old.size.x || shared.size.x >= shared.size.y)
                    throw new InvalidOperationException("Unexpected Tofu86/source rim import axes.");
                // Tofu's axle is local Y; the shared rim's axle is local X.
                // Preserve the original rim envelope and its center inside the
                // tire, including the shared mesh's off-center authored origin.
                Quaternion rotation = Quaternion.Euler(0, 0, 90);
                Vector3 scale = new Vector3(old.size.y / shared.size.x,
                    old.size.x / shared.size.y, old.size.z / shared.size.z);
                Vector3 offset = old.center - rotation * Vector3.Scale(scale, shared.center);
                var t = rim.transform;
                t.localPosition += t.localRotation * Vector3.Scale(t.localScale, offset);
                t.localRotation *= rotation;
                t.localScale = Vector3.Scale(t.localScale, scale);
                rim.sharedMesh = source.sharedMesh;
            }
            rim.GetComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
        }
    }
}
