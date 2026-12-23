using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Keep the parking lot's branches, crown placement and paint. Bake one soft
// surface around the leaf clumps so their intersections don't get ink rings.
internal static class TougeMapleBaker
{
    const float Step = .077f, Blend = .052f;
    const byte Leaf = 64;

    [MenuItem("Tools/Chasing Horizon/Bake Touge Maple Impostors")]
    public static void Bake()
    {
        var lot = AssetDatabase.LoadAllAssetsAtPath("Assets/UI/MainMenu/Sakura Parking Lot.asset").OfType<Mesh>();
        var trees = new[] { "Garden maple", "Maple" }.Select(name => Refine(lot.Single(m => m.name == name))).ToArray();
        AlpinePineImpostorBaker.BakeViews(TougeDownhillBuilder.ScenePath, trees);
    }

    static Mesh Refine(Mesh source)
    {
        var points = source.vertices;
        var paint = source.colors32;
        var normals = source.normals;
        var vertices = new List<Vector3>();
        var colors = new List<Color32>();
        var indices = new List<int>();
        var barkNormals = new List<Vector3>();
        var bark = new Dictionary<Vector3, int>();
        foreach (int i in source.triangles)
        {
            if (paint[i].a == Leaf) continue;
            if (!bark.TryGetValue(points[i], out int index))
            {
                bark[points[i]] = index = vertices.Count;
                vertices.Add(points[i]);
                colors.Add(paint[i]);
                barkNormals.Add(normals[i]);
            }
            indices.Add(index);
        }

        var origin = source.bounds.min - Vector3.one * .3f;
        var size = Vector3Int.CeilToInt((source.bounds.size + Vector3.one * .6f) / Step) + Vector3Int.one;
        int row = size.x, plane = row * size.y;
        var field = new float[plane * size.z];
        var pigment = new Color[field.Length];
        System.Array.Fill(field, 1f);

        // ParkingMesh.Clump emits 8 wedges of 6 unshared triangles, from
        // bottom to top. Read each lobe's actual dimensions and three colours.
        const int stride = 8 * 6 * 3;
        for (int i = 0; i < points.Length; i++)
        {
            if (paint[i].a != Leaf) continue;
            var bounds = new Bounds(points[i], Vector3.zero);
            for (int j = i; j < i + stride; j++)
            {
                if (j >= points.Length || paint[j].a != Leaf)
                    throw new System.InvalidOperationException("Unexpected parking maple foliage topology: " + source.name);
                bounds.Encapsulate(points[j]);
            }
            Color low = paint[i], middle = paint[i + stride / 2], high = paint[i + stride - 1];
            var r = bounds.extents;
            var center = bounds.center;
            // Stagger the small outer sprays so the branches finish in
            // scallops instead of disappearing into a single smooth dome.
            if (r.y < .26f)
            {
                float phase = Vector3.Dot(center, new Vector3(17, 31, 23));
                center += new Vector3(Mathf.Sin(phase), Mathf.Cos(phase * 1.7f), Mathf.Cos(phase)) * .078f;
                r *= 1.09f;
            }
            else r *= .94f;
            center = (center - origin) / Step;
            var extent = (r + Vector3.one * (Blend + Step)) / Step;
            var lo = Vector3Int.FloorToInt(center - extent);
            var hi = Vector3Int.CeilToInt(center + extent);
            for (int z = lo.z; z <= hi.z; z++)
            for (int y = lo.y; y <= hi.y; y++)
            for (int x = lo.x; x <= hi.x; x++)
            {
                int k = x + y * row + z * plane;
                var p = (new Vector3(x,y,z) - center) * Step;
                var q = new Vector3(p.x / r.x, p.y / r.y, p.z / r.z);
                float d = (q.magnitude - 1) * r.y;
                float mix = Mathf.Clamp01(.5f + .5f * (field[k] - d) / Blend);
                if (mix <= 0) continue;
                field[k] = Mathf.Lerp(field[k], d, mix) - Blend * mix * (1 - mix);
                Color shade = Color.Lerp(low, middle, (q.y + .8f) / .92f);
                pigment[k] = Color.Lerp(pigment[k], Color.Lerp(shade, high, (q.y - .12f) / .82f), mix);
            }
            i += stride - 1;
        }

        // Small offsets break up the silhouette without adding leaf cards.
        for (int z = 1; z < size.z - 1; z++)
        for (int y = 1; y < size.y - 1; y++)
        for (int x = 1; x < size.x - 1; x++)
        {
            int k = x + y * row + z * plane;
            if (Mathf.Abs(field[k]) < .16f)
                field[k] += .072f * (Mathf.PerlinNoise(x*.28f+z*.15f,y*.35f-z*.13f) - .5f);
        }

        // Surface nets: one shared vertex at the mean of the cell's zero
        // crossings. Join the four neighbouring cells around each cut edge.
        int[] axis = { 1, row, plane };
        var cells = new int[field.Length];
        for (int z = 1; z < size.z - 1; z++)
        for (int y = 1; y < size.y - 1; y++)
        for (int x = 1; x < size.x - 1; x++)
        {
            int k = x + y * row + z * plane;
            Vector3 sum = Vector3.zero;
            Color shade = Color.clear;
            int count = 0;
            for (int a = 0; a < 3; a++)
            {
                int b = (a + 1) % 3, c = (a + 2) % 3;
                for (int u = 0; u < 2; u++)
                for (int v = 0; v < 2; v++)
                {
                    int start = k + u * axis[b] + v * axis[c], end = start + axis[a];
                    if ((field[start] < 0) == (field[end] < 0)) continue;
                    float t = field[start] / (field[start] - field[end]);
                    sum[a] += t; sum[b] += u; sum[c] += v;
                    shade += Color.Lerp(pigment[start], pigment[end], t);
                    count++;
                }
            }
            if (count == 0) continue;
            cells[k] = vertices.Count;
            vertices.Add(origin + (new Vector3(x,y,z) + sum / count) * Step);
            shade /= count;
            shade.a = Leaf / 255f;
            colors.Add(shade);
            for (int a = 0; a < 3; a++)
            {
                if ((field[k] < 0) == (field[k + axis[a]] < 0)) continue;
                int u = axis[(a + 1) % 3], v = axis[(a + 2) % 3];
                if (field[k] >= 0) (u, v) = (v, u);
                indices.Add(cells[k]); indices.Add(cells[k-u]); indices.Add(cells[k-u-v]);
                indices.Add(cells[k]); indices.Add(cells[k-u-v]); indices.Add(cells[k-v]);
            }
        }
        string path = "Assets/Touge/" + source.name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear(false);
        mesh.name = source.name;
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        var smooth = mesh.normals;
        barkNormals.CopyTo(smooth);
        mesh.normals = smooth;
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
        return mesh;
    }
}
