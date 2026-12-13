using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Bake only meaningful edges, never a triangle wireframe. Persistent local-space
// meshes follow their original body/suspension transforms without runtime CPU work.
public static class CarPanelInkBuilder
{
    private const string Folder = "Assets/Effects/Car Panel Ink";
    private const string ChildName = "Toon Panel Lines";
    private static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline" };

    private sealed class Edge
    {
        public Vector3 a, b, normalA, normalB;
        public Color pigment;
        public int faces, material;
        public bool seam;
    }

    [MenuItem("Tools/Chasing Horizon/Bake Car Panel Ink")]
    public static void Bake()
    {
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Panel Ink.mat");
        if (!material)
        {
            material = new Material(Shader.Find("Chasing Horizon/Car Panel Ink")) { name = "Panel Ink" };
            AssetDatabase.CreateAsset(material, Folder + "/Panel Ink.mat");
        }
        int total = 0;
        foreach (string name in Cars)
        {
            string path = "Assets/Prefab/Cars/" + name + ".prefab";
            var car = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int index = 0, count = 0;
                var palettes = new Dictionary<Texture, Texture2D>();
                try
                {
                    foreach (var filter in car.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (!filter || filter.name == ChildName || !filter.sharedMesh ||
                            !filter.TryGetComponent<MeshRenderer>(out var renderer) || IsWheel(filter.transform, car.transform)) continue;
                        // Only our own previously baked child may be replaced.
                        var old = filter.transform.Find(ChildName);
                        if (old) Object.DestroyImmediate(old.gameObject);
                        Mesh mesh = BuildEdges(filter, car.transform, renderer.sharedMaterials, palettes, out int edges);
                        if (!mesh) continue;
                        string assetPath = Folder + "/" + name + " Lines " + index++ + ".asset";
                        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                        if (existing)
                        {
                            EditorUtility.CopySerialized(mesh, existing);
                            Object.DestroyImmediate(mesh);
                            mesh = existing;
                        }
                        else AssetDatabase.CreateAsset(mesh, assetPath);
                        var child = new GameObject(ChildName, typeof(MeshFilter), typeof(MeshRenderer));
                        child.layer = filter.gameObject.layer;
                        child.transform.SetParent(filter.transform, false);
                        child.GetComponent<MeshFilter>().sharedMesh = mesh;
                        var ink = child.GetComponent<MeshRenderer>();
                        ink.sharedMaterial = material;
                        ink.shadowCastingMode = ShadowCastingMode.Off;
                        ink.receiveShadows = false;
                        ink.lightProbeUsage = LightProbeUsage.Off;
                        ink.reflectionProbeUsage = ReflectionProbeUsage.Off;
                        count += edges;
                    }
                }
                finally { foreach (var texture in palettes.Values) Object.DestroyImmediate(texture); }
                if (count == 0) throw new InvalidOperationException("No body panel edges found: " + name);
                PrefabUtility.SaveAsPrefabAsset(car, path);
                Debug.Log(name + ": baked " + count + " crease/palette/boundary edges.");
                total += count;
            }
            finally { PrefabUtility.UnloadPrefabContents(car); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("CAR PANEL INK PASSED: six cars, " + total + " meaningful edges; no runtime mesh generation.");
    }

    private static bool IsWheel(Transform part, Transform root)
    {
        for (; part && part != root; part = part.parent)
            if (part.name == "FL" || part.name == "FR" || part.name == "RL" || part.name == "RR" ||
                part.name.IndexOf("wheel", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    internal static Mesh BuildEdges(MeshFilter filter, Transform root, Material[] materials,
        Dictionary<Texture, Texture2D> palettes, out int count)
    {
        var source = filter.sharedMesh;
        var vertices = source.vertices;
        var uv = source.uv;
        var colors = source.colors;
        var toCar = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        // Weld UV/normal splits before adjacency analysis: a split vertex is NOT
        // automatically a seam. Coplanar triangles with the same pigment disappear.
        var welded = new Dictionary<Vector3Int, int>();
        var ids = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = toCar.MultiplyPoint3x4(vertices[i]) * 10000;
            var key = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
            if (!welded.TryGetValue(key, out int id)) welded[key] = id = welded.Count;
            ids[i] = id;
        }
        var edges = new Dictionary<ulong, Edge>();
        for (int sub = 0; sub < source.subMeshCount; sub++)
        {
            var triangles = source.GetTriangles(sub);
            var material = materials.Length > sub ? materials[sub] : null;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                Vector3 cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                float area = cross.magnitude;
                if (area < 1e-14f) continue;
                // Some FBX bodies use tiny local coordinates with a large parent
                // scale. Vector3.normalized's epsilon would discard valid faces.
                Vector3 n = cross / area;
                Color pigment = Color.white;
                if (material)
                {
                    if (material.HasProperty("_BaseColor")) pigment = material.GetColor("_BaseColor");
                    if (uv.Length == vertices.Length && material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap"))
                    {
                        var texture = material.GetTexture("_BaseMap");
                        if (!palettes.TryGetValue(texture, out var readable)) palettes[texture] = readable = Readable(texture);
                        Vector2 coord = (uv[a] + uv[b] + uv[c]) / 3;
                        coord = Vector2.Scale(coord, material.GetTextureScale("_BaseMap")) + material.GetTextureOffset("_BaseMap");
                        pigment *= readable.GetPixelBilinear(coord.x, coord.y);
                    }
                    if (colors.Length == vertices.Length && material.HasProperty("_VertexTint") && material.GetFloat("_VertexTint") > .5f)
                        pigment *= (colors[a] + colors[b] + colors[c]) / 3;
                }
                Add(a, b); Add(b, c); Add(c, a);

                void Add(int i, int j)
                {
                    if (ids[i] == ids[j]) return;
                    uint lo = (uint)Math.Min(ids[i], ids[j]), hi = (uint)Math.Max(ids[i], ids[j]);
                    ulong key = ((ulong)lo << 32) | hi;
                    if (!edges.TryGetValue(key, out var edge))
                    {
                        edges[key] = new Edge { a = vertices[i], b = vertices[j], normalA = n,
                            normalB = n, faces = 1, material = sub, pigment = pigment };
                        return;
                    }
                    edge.faces++;
                    if (Vector3.Dot(edge.normalA, n) < Vector3.Dot(edge.normalA, edge.normalB)) edge.normalB = n;
                    Vector3 difference = new Vector3(pigment.r - edge.pigment.r, pigment.g - edge.pigment.g, pigment.b - edge.pigment.b);
                    edge.seam |= sub != edge.material || difference.sqrMagnitude > .055f;
                }
            }
        }
        var points = new List<Vector3>();
        var others = new List<Vector3>();
        var faceA = new List<Vector3>();
        var faceB = new List<Vector3>();
        var sides = new List<Vector2>();
        var indices = new List<int>();
        var candidates = edges.Values.Where(edge =>
            toCar.MultiplyVector(edge.b - edge.a).magnitude >= .035f &&
            (edge.faces == 1 || Vector3.Dot(edge.normalA, edge.normalB) >= -.95f)).ToArray();
        // The imported cars vary greatly in polygon density. Keep a restrained
        // threshold on detailed bodies, but don't lose every hood/fender crease
        // on the simpler BMW/Lancer/Skyline meshes. Coplanar diagonals still vanish.
        float crease = Mathf.Cos(38 * Mathf.Deg2Rad);
        foreach (float angle in new[] { 38f, 28f, 20f, 14f })
        {
            crease = Mathf.Cos(angle * Mathf.Deg2Rad);
            if (candidates.Count(edge => edge.faces == 1 || edge.seam ||
                Vector3.Dot(edge.normalA, edge.normalB) <= crease) >= 120) break;
        }
        count = 0;
        foreach (var edge in candidates)
        {
            if (edge.faces > 1 && !edge.seam && Vector3.Dot(edge.normalA, edge.normalB) > crease) continue;
            int first = points.Count;
            for (int corner = 0; corner < 4; corner++)
            {
                bool end = corner >= 2;
                points.Add(end ? edge.b : edge.a); others.Add(end ? edge.a : edge.b);
                faceA.Add(edge.normalA); faceB.Add(edge.normalB);
                sides.Add(new Vector2(end ? -1 : 1, (corner & 1) == 0 ? -1 : 1));
            }
            indices.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            count++;
        }
        if (count == 0) return null;
        var mesh = new Mesh { name = filter.name + " - panel seams and creases",
            indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(points); mesh.SetUVs(0, others); mesh.SetUVs(1, faceA); mesh.SetUVs(2, faceB);
        mesh.SetUVs(3, sides); mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
        var bounds = mesh.bounds; bounds.Expand(.05f); mesh.bounds = bounds;
        return mesh;
    }

    private static Texture2D Readable(Texture source)
    {
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            texture.Apply();
            texture.wrapMode = source.wrapMode;
            return texture;
        }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
    }
}
