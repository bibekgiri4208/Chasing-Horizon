using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class TougeMapleBaker
{
    const byte Leaf = 64;

    [MenuItem("Tools/Chasing Horizon/Bake Touge Maple Impostors")]
    public static void Bake()
    {
        var lot = AssetDatabase.LoadAllAssetsAtPath("Assets/UI/MainMenu/Sakura Parking Lot.asset").OfType<Mesh>();
        var trees = new[] { "Garden maple", "Maple" }.Select(name => SoftenJoins(lot.Single(m => m.name == name))).ToArray();
        AlpinePineImpostorBaker.BakeViews(TougeDownhillBuilder.ScenePath, trees);
    }

    // Keep the angular canopy. ParkingMesh.Clump emits 8 wedges of 6
    // unshared triangles. UV.x controls inner ink; UV.y stores canopy cover.
    static Mesh SoftenJoins(Mesh source)
    {
        const int stride = 8 * 6 * 3;
        var points = source.vertices;
        var normals = source.normals;
        var paint = source.colors32;
        var joins = new Vector2[points.Length];
        var clumps = new List<(int first, Bounds bounds)>();
        for (int i = 0; i < points.Length; i++)
        {
            if (paint[i].a != Leaf) continue;
            var bounds = new Bounds(points[i], Vector3.zero);
            for (int j = i; j < i + stride; j++)
            {
                if (j >= points.Length || paint[j].a != Leaf)
                    throw new System.InvalidOperationException("Unexpected maple foliage topology: " + source.name);
                bounds.Encapsulate(points[j]);
            }
            clumps.Add((i, bounds));
            i += stride - 1;
        }

        // Approximate each clump by its original ellipsoid. Blend the normals
        // at contacts and store the overlap for both ink passes. Exposed
        // vertices keep the menu's original normals and line weight.
        foreach (var clump in clumps)
        for (int i = clump.first; i < clump.first + stride; i++)
        {
            Vector3 sum = Vector3.zero;
            float weight = 0;
            foreach (var other in clumps)
            {
                if (other.first == clump.first) continue;
                var p = points[i] - other.bounds.center;
                var r = other.bounds.extents;
                var q = new Vector3(p.x / r.x, p.y / r.y, p.z / r.z);
                // Nearby lobes above or facing this point block more sky.
                // Take the strongest blocker so overlapping lobes of the same
                // branch don't accumulate into a black patch.
                Vector3 toward = -q.normalized;
                float facing = Mathf.Max(toward.y * .86f, Vector3.Dot(normals[i], toward));
                float cover = Mathf.Clamp01(facing + .15f) / Mathf.Max(1, q.sqrMagnitude);
                joins[i].y = Mathf.Max(joins[i].y, cover);
                if (q.sqrMagnitude >= 1.21f) continue;
                float contact = Mathf.SmoothStep(0, 1, (1.1f - q.magnitude) / .25f);
                sum += new Vector3(q.x / r.x, q.y / r.y, q.z / r.z).normalized * contact;
                weight += contact;
                joins[i].x = Mathf.Max(joins[i].x, contact);
            }
            if (weight > 0)
                normals[i] = Vector3.Lerp(normals[i], sum / weight, .48f * joins[i].x).normalized;
            joins[i].y = Mathf.Max(joins[i].y, joins[i].x * .8f);
        }

        string path = "Assets/Touge/" + source.name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear(false);
        mesh.name = source.name;
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetColors(paint);
        mesh.uv = joins;
        mesh.SetTriangles(source.triangles, 0);
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
        return mesh;
    }
}
