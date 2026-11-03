using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Extract only the existing red lens faces, never the body paint, white reverse
// sections or amber indicators. Runtime meshes remain independent of FBX Read/Write.
public static class BrakeLightMeshBuilder
{
    private const string OutputFolder = "Assets/Effects/Brake Lights";

    [MenuItem("Tools/Chasing Horizon/Rebuild Brake Lens Meshes")]
    public static void Rebuild()
    {
        if (!AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.CreateFolder("Assets/Effects", "Brake Lights");
        foreach (string name in new[] { "Tofu86", "Drift car red" })
        {
            string prefabPath = "Assets/Prefab/Cars/" + name + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new InvalidOperationException("Missing car prefab: " + prefabPath);
            Mesh source = prefab.transform.Find("Car body").GetComponent<MeshFilter>().sharedMesh;
            Mesh baked = Extract(source, name + " Brake Lenses", out Vector3 left, out Vector3 right);
            string path = OutputFolder + "/" + baked.name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) AssetDatabase.CreateAsset(baked, path);
            else
            {
                EditorUtility.CopySerialized(baked, existing);
                UnityEngine.Object.DestroyImmediate(baked);
                EditorUtility.SetDirty(existing);
            }
            Debug.Log(name + " fitted brake lenses: left=" + left.ToString("F6")
                + ", right=" + right.ToString("F6") + "; mesh=" + path);
        }
        AssetDatabase.SaveAssets();
    }

    public static Mesh Extract(Mesh source, string name, out Vector3 left, out Vector3 right)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var coordinates = new List<Vector2>();
        var triangles = new List<int>();
        var sides = new[] { new Bounds(), new Bounds() };
        var initialized = new bool[2];
        Vector3[] positions = source.vertices;
        Vector2[] uv = source.uv;
        for (int submesh = 0; submesh < source.subMeshCount; submesh++)
        {
            int[] indices = source.GetTriangles(submesh);
            for (int t = 0; t < indices.Length; t += 3)
            {
                int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                Vector3 center = (positions[a] + positions[b] + positions[c]) / 3f;
                Vector3 normal = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]).normalized;
                if (center.z > -1f || center.y < 0.14f || center.y > 0.29f || Mathf.Abs(center.x) < 0.18f
                    || normal.z > -0.2f || !IsRedLens(uv[a]) || !IsRedLens(uv[b]) || !IsRedLens(uv[c]))
                    continue;
                int side = center.x < 0f ? 0 : 1;
                foreach (int index in new[] { a, b, c })
                {
                    // One millimetre outside the original surface prevents
                    // z-fighting without floating visibly off curved housings.
                    Vector3 point = positions[index] + normal * 0.0012f;
                    if (!initialized[side]) { sides[side] = new Bounds(point, Vector3.zero); initialized[side] = true; }
                    else sides[side].Encapsulate(point);
                    triangles.Add(vertices.Count);
                    vertices.Add(point);
                    normals.Add(normal);
                    coordinates.Add(uv[index]);
                }
            }
        }
        if (!initialized[0] || !initialized[1])
            throw new InvalidOperationException("Could not find both red rear lens surfaces on " + source.name);
        left = sides[0].center;
        right = sides[1].center;
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, coordinates);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static bool IsRedLens(Vector2 uv)
    {
        // Both supplied cars use the bottom-left red swatch in their palette.
        return uv.x >= 0f && uv.x < 0.249f && uv.y >= 0f && uv.y < 0.249f;
    }
}
