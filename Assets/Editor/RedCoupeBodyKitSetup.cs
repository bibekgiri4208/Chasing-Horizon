using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class RedCoupeBodyKitSetup
{
    public const string ResourcePath = "Assets/Resources/Garage/RedCoupeWidebody.asset";
    public const string KitFolder = "Assets/3D Models/Cars/Red Coupe Widebody/Reference Kit";

    [MenuItem("Tools/Chasing Horizon/Connect Red Coupe Body Kit")]
    public static void Build()
    {
        Directory.CreateDirectory("Assets/Resources/Garage");
        AssetDatabase.Refresh();
        var definition = AssetDatabase.LoadAssetAtPath<RedCoupeBodyKitDefinition>(ResourcePath);
        if (!definition)
        {
            definition = ScriptableObject.CreateInstance<RedCoupeBodyKitDefinition>();
            AssetDatabase.CreateAsset(definition, ResourcePath);
        }
        definition.kitPrefab = Load<GameObject>(KitFolder + "/Red Coupe Widebody Kit.prefab");
        definition.body = Mesh("Red Coupe - fitted widebody base shell");
        definition.headlights = Mesh("Retained original headlight lenses");
        definition.bodyInk = Mesh("Retained original panel ink 1");
        definition.brakeInk = Mesh("Retained original panel ink 0");
        var stock = Load<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
        var fitted = Load<GameObject>(KitFolder + "/Red Coupe Widebody - Inspection.prefab");
        string[] wheels = { "FL", "FR", "RL", "RR" };
        definition.wheelOffsets = new Vector3[4];
        definition.wheelScaleMultipliers = new Vector3[4];
        for (int i = 0; i < wheels.Length; i++)
        {
            var a = stock.transform.Find(wheels[i]);
            var b = fitted.transform.Find(wheels[i]);
            if (!a || !b) throw new InvalidOperationException("Missing Red Coupe wheel: " + wheels[i]);
            definition.wheelOffsets[i] = b.localPosition - a.localPosition;
            definition.wheelScaleMultipliers[i] = new Vector3(b.localScale.x / a.localScale.x,
                b.localScale.y / a.localScale.y, b.localScale.z / a.localScale.z);
        }
        // Four mouths of the already-baked quad exhaust, in vehicle-local space.
        var exhaust = Mesh("Quad Hollow Exhaust");
        float end = exhaust.bounds.min.z;
        float height = exhaust.vertices.Where(p => p.z < end + .0001f).Average(p => p.y);
        float width = Mesh("Front Bumper - Recessed Grille and Fog Lamps").bounds.extents.x;
        definition.exhaustOutlets = new[] {
            new Vector3(-width * .67f, height, end), new Vector3(-width * .54f, height, end),
            new Vector3(width * .54f, height, end), new Vector3(width * .67f, height, end)
        };
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssets();
        Debug.Log("Red Coupe Body Kit connected: existing baked assets, reversible Factory fitment, four exhaust outlets.");
    }

    private static UnityEngine.Mesh Mesh(string name) => Load<UnityEngine.Mesh>(KitFolder + "/Meshes/" + name + ".asset");
    private static T Load<T>(string path) where T : UnityEngine.Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing body kit dependency: " + path);
}
