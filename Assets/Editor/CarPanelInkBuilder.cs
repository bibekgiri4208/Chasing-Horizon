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
    private static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline", "Syclone", "Peugeot",
        "Wrangler", "Porsche 911", "Dodge Viper" };

    private sealed class Edge
    {
        public Vector3 a, b, normalA, normalB;
        public Color pigment;
        public int faces, material;
        public bool seam;
    }

    private struct Face
    {
        public Vector3 a, b, c, normal;
    }

    [MenuItem("Tools/Chasing Horizon/Bake Car Panel Ink")]
    public static void Bake()
    {
        BakeCars(Cars);
    }

    internal static void BakeCars(params string[] cars)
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
        foreach (string name in cars)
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
                        Mesh mesh = BuildEdges(filter, car.transform, renderer.sharedMaterials, palettes, out int edges);
                        if (!mesh)
                        {
                            if (old) Object.DestroyImmediate(old.gameObject);
                            continue;
                        }
                        string assetPath = Folder + "/" + name + " Lines " + index++ + ".asset";
                        mesh.name = Path.GetFileNameWithoutExtension(assetPath);
                        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                        if (existing)
                        {
                            EditorUtility.CopySerialized(mesh, existing);
                            Object.DestroyImmediate(mesh);
                            mesh = existing;
                        }
                        else AssetDatabase.CreateAsset(mesh, assetPath);
                        var child = old ? old.gameObject : new GameObject(ChildName, typeof(MeshFilter), typeof(MeshRenderer));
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
        Debug.Log("CAR PANEL INK PASSED: " + cars.Length + " cars, " + total + " meaningful edges; no runtime mesh generation.");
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
        var shadingNormals = source.normals;
        var toCar = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var rootVertices = vertices.Select(toCar.MultiplyPoint3x4).ToArray();
        var bodyBounds = new Bounds(rootVertices[0], Vector3.zero);
        foreach (var vertex in rootVertices) bodyBounds.Encapsulate(vertex);
        bool authorPanels = bodyBounds.size.x > .8f && bodyBounds.size.y > .45f && bodyBounds.size.z > 1.7f;
        var faces = new List<Face>();
        var normalToCar = toCar.inverse.transpose;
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
                if (shadingNormals.Length == vertices.Length &&
                    Vector3.Dot(n, shadingNormals[a] + shadingNormals[b] + shadingNormals[c]) < 0) n = -n;
                if (authorPanels)
                    faces.Add(new Face { a = rootVertices[a], b = rootVertices[b], c = rootVertices[c],
                        normal = Unit(normalToCar.MultiplyVector(n)) });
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
                    // Only strong pigment boundaries (glass, lights, trim),
                    // not every variation in a textured paint swatch.
                    edge.seam |= sub != edge.material || difference.sqrMagnitude > .18f;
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
            toCar.MultiplyVector(edge.b - edge.a).magnitude >= .025f &&
            (edge.faces == 1 || Vector3.Dot(edge.normalA, edge.normalB) >= -.95f)).ToArray();
        // Deliberately selective: broad structural folds and material borders.
        // Door/bonnet/hatch gaps below are authored continuous strokes instead
        // of the previous dense tracing of incidental mesh creases.
        float crease = Mathf.Cos(52 * Mathf.Deg2Rad);
        int emitted = 0;
        foreach (var edge in candidates)
        {
            if (edge.faces > 1 && !edge.seam && Vector3.Dot(edge.normalA, edge.normalB) > crease) continue;
            float length = toCar.MultiplyVector(edge.b - edge.a).magnitude;
            if (!edge.seam && edge.faces > 1 && length < .16f) continue;
            if (edge.faces == 1 && length < .07f) continue;
            if (authorPanels && edge.faces == 1 && length < .32f) continue;
            Emit(edge);
        }
        if (authorPanels) AddPanelGaps();
        count = emitted;
        if (count == 0) return null;
        var mesh = new Mesh { name = filter.name + " - selective panel contours",
            indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(points); mesh.SetUVs(0, others); mesh.SetUVs(1, faceA); mesh.SetUVs(2, faceB);
        mesh.SetUVs(3, sides); mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
        var bounds = mesh.bounds;
        float scale = Mathf.Max(.001f, Mathf.Min(toCar.MultiplyVector(Vector3.right).magnitude,
            Mathf.Min(toCar.MultiplyVector(Vector3.up).magnitude, toCar.MultiplyVector(Vector3.forward).magnitude)));
        bounds.Expand(.025f / scale); mesh.bounds = bounds;
        return mesh;

        void Emit(Edge edge)
        {
            int first = points.Count;
            for (int corner = 0; corner < 4; corner++)
            {
                bool end = corner >= 2;
                points.Add(end ? edge.b : edge.a); others.Add(end ? edge.a : edge.b);
                faceA.Add(edge.normalA); faceB.Add(edge.normalB);
                sides.Add(new Vector2(end ? -1 : 1, (corner & 1) == 0 ? -1 : 1));
            }
            indices.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            emitted++;
        }

        void AddPanelGaps()
        {
            var fromCar = toCar.inverse;
            var normalFromCar = toCar.transpose;
            Vector3 At(float x, float y, float z) => new Vector3(
                bodyBounds.center.x + bodyBounds.extents.x * x,
                Mathf.Lerp(bodyBounds.min.y, bodyBounds.max.y, y),
                Mathf.Lerp(bodyBounds.min.z, bodyBounds.max.z, z));

            // Side door U: no diagonal wireframe lines over the door skin.
            foreach (float side in new[] { -1f, 1f })
            {
                float outside = side * (1 + .5f / bodyBounds.extents.x);
                Stroke(new[] { At(outside,.51f,.33f), At(outside,.25f,.34f),
                    At(outside,.19f,.39f), At(outside,.19f,.63f),
                    At(outside,.26f,.68f), At(outside,.51f,.69f) }, Vector3.left * side);
            }
            // Bonnet gaps conform to actual painted surfaces. Starting
            // below the roof avoids drawing a rectangle on windscreens/spoilers.
            float cap = .63f;
            Stroke(new[] { At(-.65f,cap,.72f), At(-.65f,cap,.91f),
                At(.65f,cap,.91f), At(.65f,cap,.72f), At(-.65f,cap,.72f) }, Vector3.down);
            // Rear hatches, plates and lamp surrounds are taken from real
            // geometry/material boundaries, not generic rectangles that can
            // land on the wrong part of a different car's bumper.

            void Stroke(Vector3[] origins, Vector3 direction)
            {
                bool previousValid = false;
                Vector3 previous = default, previousNormal = default;
                for (int segment = 1; segment < origins.Length; segment++)
                {
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(origins[segment - 1], origins[segment]) / .045f));
                    for (int step = 0; step <= steps; step++)
                    {
                        var origin = Vector3.Lerp(origins[segment - 1], origins[segment], (float)step / steps);
                        if (!Project(origin, direction, out var hit, out var normal))
                        {
                            previousValid = false;
                            continue;
                        }
                        if (previousValid)
                        {
                            float distance = Vector3.Distance(previous, hit);
                            if (distance > .001f && distance < .13f)
                                Emit(new Edge { a = fromCar.MultiplyPoint3x4(previous + previousNormal * .001f),
                                    b = fromCar.MultiplyPoint3x4(hit + normal * .001f),
                                    normalA = Unit(normalFromCar.MultiplyVector(previousNormal)),
                                    normalB = Unit(normalFromCar.MultiplyVector(normal)) });
                        }
                        previousValid = true; previous = hit; previousNormal = normal;
                    }
                }
            }
        }

        bool Project(Vector3 origin, Vector3 direction, out Vector3 hit, out Vector3 normal)
        {
            float nearest = 3;
            normal = default;
            foreach (var face in faces)
            {
                if (Vector3.Dot(face.normal, direction) > -.25f) continue;
                Vector3 ab = face.b - face.a, ac = face.c - face.a;
                Vector3 p = Vector3.Cross(direction, ac);
                float determinant = Vector3.Dot(ab, p);
                if (Mathf.Abs(determinant) < 1e-10f) continue;
                Vector3 delta = origin - face.a;
                float u = Vector3.Dot(delta, p) / determinant;
                if (u < 0 || u > 1) continue;
                Vector3 q = Vector3.Cross(delta, ab);
                float v = Vector3.Dot(direction, q) / determinant;
                if (v < 0 || u + v > 1) continue;
                float distance = Vector3.Dot(ac, q) / determinant;
                if (distance < 0 || distance >= nearest) continue;
                nearest = distance; normal = face.normal;
            }
            hit = origin + direction * nearest;
            return normal.sqrMagnitude > .5f;
        }
    }

    private static Vector3 Unit(Vector3 value) => value / Mathf.Max(1e-12f, value.magnitude);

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
