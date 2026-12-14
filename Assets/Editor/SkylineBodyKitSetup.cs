using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class SkylineBodyKitSetup
{
    public const string ResourcePath = "Assets/Resources/Garage/SkylineWidebody.asset";
    public const string KitFolder = "Assets/3D Models/Cars/Skyline Widebody/Reference Kit";
    private const string BodyPath = "Assets/3D Models/Cars/Skyline Widebody/Skyline - garage fitted body.asset";

    [MenuItem("Tools/Chasing Horizon/Connect Skyline Body Kit")]
    public static void Build()
    {
        Directory.CreateDirectory("Assets/Resources/Garage");
        AssetDatabase.Refresh();
        var definition = AssetDatabase.LoadAssetAtPath<SkylineBodyKitDefinition>(ResourcePath);
        if (!definition)
        {
            definition = ScriptableObject.CreateInstance<SkylineBodyKitDefinition>();
            AssetDatabase.CreateAsset(definition,ResourcePath);
        }
        var stock = Load<GameObject>(SkylineWidebodyAuthoring.Source);
        var fitted = Load<GameObject>(KitFolder+"/Skyline Widebody - Inspection.prefab");
        var stockBody = stock.transform.Find("Car body/Body");
        var fittedBody = fitted.transform.Find("Car body/Body");
        var mesh = Object.Instantiate(fittedBody.GetComponent<MeshFilter>().sharedMesh);
        mesh.name = "Skyline - garage fitted body";
        // Inspection art is vehicle-local; the original imported Body is 100x
        // scaled. Bake the conversion once, without moving live glass/ink nodes.
        var matrix = stockBody.worldToLocalMatrix * stock.transform.localToWorldMatrix *
            fitted.transform.worldToLocalMatrix * fittedBody.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(BodyPath);
        if (existing)
        {
            EditorUtility.CopySerialized(mesh,existing);
            Object.DestroyImmediate(mesh);
            mesh = existing;
        }
        else AssetDatabase.CreateAsset(mesh,BodyPath);
        definition.body = mesh;
        definition.kitPrefab = Load<GameObject>(KitFolder+"/Skyline Widebody Kit.prefab");
        definition.brakeLenses = fitted.transform.Find("Car body/Brake Lights").GetComponent<MeshFilter>().sharedMesh;
        definition.bodyInk = fitted.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        definition.brakeInk = fitted.transform.Find("Car body/Brake Lights/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        string[] names = { "FL","FR","RL","RR" };
        definition.wheelOffsets = new Vector3[4];
        definition.wheelScaleMultipliers = new Vector3[4];
        for (int i = 0; i < names.Length; i++)
        {
            var a = stock.transform.Find(names[i]); var b = fitted.transform.Find(names[i]);
            definition.wheelOffsets[i] = b.localPosition-a.localPosition;
            definition.wheelScaleMultipliers[i] = new Vector3(b.localScale.x/a.localScale.x,
                b.localScale.y/a.localScale.y,b.localScale.z/a.localScale.z);
        }
        var exhaust = Load<Mesh>(KitFolder+"/Meshes/Skyline Quad Hollow Exhaust.asset");
        float end = exhaust.bounds.min.z;
        // Read the four actual modeled mouths, not the modified front bumper width.
        var points = exhaust.vertices;
        var weld = new Dictionary<Vector3Int,int>();
        var ids = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var key = Vector3Int.RoundToInt(points[i]*100000);
            if (!weld.TryGetValue(key,out int id)) weld[key] = id = weld.Count;
            ids[i] = id;
        }
        var parent = Enumerable.Range(0,weld.Count).ToArray();
        int Root(int i) { while (parent[i]!=i) { parent[i]=parent[parent[i]]; i=parent[i]; } return i; }
        var triangles = exhaust.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            parent[Root(ids[triangles[i+1]])] = Root(ids[triangles[i]]);
            parent[Root(ids[triangles[i+2]])] = Root(ids[triangles[i]]);
        }
        var groups = new Dictionary<int,Bounds>();
        for (int i = 0; i < points.Length; i++)
        {
            int id = Root(ids[i]);
            if (!groups.TryGetValue(id,out var bounds)) bounds = new Bounds(points[i],Vector3.zero);
            bounds.Encapsulate(points[i]); groups[id] = bounds;
        }
        var mouths = groups.Values.Where(b => Mathf.Abs(b.min.z-end)<.0001f).OrderBy(b => b.center.x).ToArray();
        if (mouths.Length != 4) throw new InvalidOperationException("Expected four Skyline exhaust mouths.");
        definition.exhaustOutlets = mouths.Select(b => new Vector3(b.center.x,b.center.y,end)).ToArray();
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssets();
        Debug.Log("Skyline Body Kit connected: reversible Factory/Widebody, original body scale, wheel stance, lamps, panel ink and quad exhaust.");
    }

    private static T Load<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing Skyline body kit dependency: "+path);
}
