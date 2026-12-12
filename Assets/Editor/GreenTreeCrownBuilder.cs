using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Re-sculpts only the green orchard trees already present in the main menu.
// The countryside scene, positions, trunks, materials' palettes and all other
// props are kept; only the leaf submesh of each green tree is replaced.
public static class GreenTreeCrownBuilder
{
    private const string ScenePath = "Assets/Scenes/Main menu.unity";
    private const string Facets = "Assets/UI/MainMenu/Countryside/Faceted";
    private const string GrovePath = "Countryside - Blossom Bend/Orchard and distant groves";

    private static readonly Dictionary<Mesh, Mesh> improved = new();
    private static readonly Dictionary<string, Material> pigments = new();

    [MenuItem("Tools/Chasing Horizon/Improve Green Menu Trees")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);

        var grove = GameObject.Find(GrovePath);
        if (!grove) throw new InvalidOperationException("The existing orchard grove is missing.");

        improved.Clear();
        pigments.Clear();
        if (!AssetDatabase.IsValidFolder(Facets)) EnsureFolder("Assets/UI/MainMenu/Countryside", "Faceted");

        int rebuilt = 0;
        foreach (var renderer in grove.GetComponentsInChildren<MeshRenderer>())
        {
            var filter = renderer.GetComponent<MeshFilter>();
            var source = filter ? filter.sharedMesh : null;
            if (!source) continue;

            var materials = renderer.sharedMaterials;
            int leaf = FindLeaf(materials, source);
            if (leaf < 0 || !IsGreen(materials[leaf])) continue;

            if (!improved.TryGetValue(source, out var mesh))
            {
                mesh = Sculpt(source, leaf);
                improved.Add(source, mesh);
            }
            filter.sharedMesh = mesh;
            materials[leaf] = Pigment(materials[leaf]);
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            rebuilt++;
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the improved green trees.");
        Debug.Log($"Improved the shape of {rebuilt} green menu trees without changing the surrounding scene.");
    }

    [MenuItem("Tools/Chasing Horizon/Capture Green Tree Menu Preview")]
    public static void CapturePreview()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        MainMenuBuilder.CapturePreview();
    }

    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    private static int FindLeaf(Material[] materials, Mesh mesh)
    {
        for (int i = 0; i < materials.Length && i < mesh.subMeshCount; i++)
        {
            string name = materials[i] ? materials[i].name : string.Empty;
            if (name.IndexOf("leaves", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("green", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("lime", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("gold", StringComparison.OrdinalIgnoreCase) >= 0) return i;
        }
        return -1;
    }

    private static bool IsGreen(Material material)
    {
        if (!material) return false;
        string name = material.name;
        if (name.IndexOf("plum", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("blossom", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        return name.IndexOf("leaves", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("green", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("lime", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("gold", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static Material Pigment(Material original)
    {
        string label = original.name.IndexOf("Birch", StringComparison.OrdinalIgnoreCase) >= 0 ? "Birch leaves" : "Orchard green";
        string name = label + " sculpted canopy";
        if (pigments.TryGetValue(name, out var cached)) return cached;

        string path = Facets + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Chasing Horizon/Matte Facets")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.CopyPropertiesFromMaterial(original);
        material.name = name;
        material.SetFloat("_VertexTint", 1f);
        material.SetFloat("_Cull", 2f);
        EditorUtility.SetDirty(material);
        pigments.Add(name, material);
        return material;
    }

    private static Mesh Sculpt(Mesh source, int leaf)
    {
        var builder = new Canopy(source, leaf);
        builder.AddSilhouette();
        var mesh = builder.Create();
        string clean = source.name.Replace(" - orchard crown", string.Empty);
        mesh.name = clean + " - sculpted green crown";
        return Store(mesh);
    }

    // Use the original leaf positions and branches of each species for a more
    // finely broken-up silhouette in the shrine composition.
    internal static Mesh SculptForShrine(Mesh source, int leaf, string folder, bool flowering)
    {
        var builder = new Canopy(source, leaf);
        builder.AddSilhouette(flowering, true);
        var mesh = builder.Create();
        mesh.name = source.name + (flowering ? " - sakura crown" : " - shrine green crown");
        return Store(mesh, folder);
    }

    private static Mesh Store(Mesh mesh, string folder = Facets)
    {
        string path = folder + "/" + mesh.name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old)
        {
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(old);
            return old;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private sealed class Canopy
    {
        private readonly List<Vector3> points;
        private readonly List<Vector3> normals;
        private readonly List<Vector2> uv;
        private readonly List<Color> colors;
        private readonly List<int>[] triangles;
        private readonly int leaf;
        private readonly Vector3[] foliage;
        private readonly Bounds foliageBounds;
        private readonly System.Random random;

        public Canopy(Mesh source, int leaf)
        {
            this.leaf = leaf;
            points = new List<Vector3>(source.vertices);
            normals = new List<Vector3>(source.normals.Length == points.Count ? source.normals : new Vector3[points.Count]);
            uv = new List<Vector2>(source.uv.Length == points.Count ? source.uv : new Vector2[points.Count]);
            var previousColors = source.colors.Length == points.Count ? source.colors : null;
            colors = new List<Color>(previousColors ?? Enumerable.Repeat(Color.white, points.Count).ToArray());
            triangles = new List<int>[source.subMeshCount];
            for (int i = 0; i < triangles.Length; i++)
            {
                triangles[i] = new List<int>(source.GetTriangles(i));
                if (i == leaf) triangles[i].Clear();
            }
            foliage = source.GetTriangles(leaf).Distinct().Select(i => source.vertices[i]).ToArray();
            foliageBounds = new Bounds(foliage[0], Vector3.zero);
            foreach (var point in foliage) foliageBounds.Encapsulate(point);
            random = new System.Random(DeterministicSeed(source.name));
        }

        private static int DeterministicSeed(string name)
        {
            int seed = 104729;
            foreach (char c in name) seed = seed * 31 + c;
            return seed;
        }

        public void AddSilhouette(bool flowering = false, bool detailed = false)
        {
            int count = detailed
                ? Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(foliage.Length) * 1.35f), 19, 46)
                : Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(foliage.Length) * .72f), 11, 21);
            var centers = ClusterCenters(foliage, count);
            var assigned = Assign(foliage, centers);

            // One cohesive crown keeps the tree from reading as a pile of balls.
            AddLobe(foliageBounds.center + Vector3.up * foliageBounds.extents.y * .06f,
                new Vector3(foliageBounds.extents.x * (flowering ? .55f : detailed ? .66f : .82f),
                    foliageBounds.extents.y * (flowering ? .60f : .72f),
                    foliageBounds.extents.z * (flowering ? .55f : detailed ? .66f : .82f)),
                11, 4, 811, flowering ? .84f : 1f);

            for (int i = 0; i < centers.Length; i++)
            {
                var bounds = new Bounds(centers[i], Vector3.zero);
                bool used = false;
                for (int j = 0; j < foliage.Length; j++)
                    if (assigned[j] == i) { bounds.Encapsulate(foliage[j]); used = true; }
                if (!used) continue;

                float height = Mathf.InverseLerp(foliageBounds.min.y, foliageBounds.max.y, centers[i].y);
                float taper = detailed ? Mathf.Lerp(1.35f, 1.04f, height) : Mathf.Lerp(1.08f, .68f, height);
                var radii = new Vector3(
                    Mathf.Max(detailed ? foliageBounds.extents.x * .075f : .12f, bounds.extents.x * 1.18f * taper),
                    Mathf.Max(detailed ? foliageBounds.extents.y * .13f : .14f, bounds.extents.y * 1.35f),
                    Mathf.Max(detailed ? foliageBounds.extents.z * .075f : .12f, bounds.extents.z * 1.18f * taper));
                float clusterTint = detailed ? Range(random, .74f, 1.28f) : 1f;
                AddLobe(centers[i] + Vector3.up * bounds.extents.y * .08f, radii, 9, 4, 1301 + i * 37, clusterTint);

                // Small outer tufts break up the smooth spherical outline.
                if (i % 2 == 0)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var tip = centers[i] + new Vector3(outward.x * radii.x * .84f,
                        (float)(random.NextDouble() - .35) * radii.y, outward.z * radii.z * .84f);
                    AddLobe(tip, radii * (detailed ? .60f : .46f), 7, 3, 2903 + i * 53, clusterTint * 1.05f);
                    if (detailed)
                    {
                        var upperBud = centers[i] + new Vector3(-outward.z * radii.x * .65f,
                            radii.y * .71f, outward.x * radii.z * .65f);
                        AddLobe(upperBud, radii * .52f, 6, 3, 3407 + i * 43, clusterTint * 1.13f);
                    }
                }
            }

            // A few higher, narrower leaf fans form a natural crown tip.
            if (detailed) return;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * .5f + (float)random.NextDouble() * .45f;
                var tip = foliageBounds.center + new Vector3(
                    Mathf.Cos(angle) * foliageBounds.extents.x * .28f,
                    foliageBounds.extents.y * (.72f + (float)random.NextDouble() * .22f),
                    Mathf.Sin(angle) * foliageBounds.extents.z * .28f);
                AddLobe(tip, new Vector3(foliageBounds.extents.x * .28f,
                    foliageBounds.extents.y * .26f, foliageBounds.extents.z * .28f), 7, 3, 5891 + i * 71);
            }
        }

        private Vector3[] ClusterCenters(Vector3[] samples, int count)
        {
            count = Mathf.Clamp(count, 1, samples.Length);
            var centers = new Vector3[count];
            centers[0] = samples[0];
            for (int j = 1; j < count; j++)
            {
                float best = -1f;
                int pick = 0;
                for (int i = 0; i < samples.Length; i++)
                {
                    float nearest = float.MaxValue;
                    for (int c = 0; c < j; c++) nearest = Mathf.Min(nearest, (samples[i] - centers[c]).sqrMagnitude);
                    if (nearest > best) { best = nearest; pick = i; }
                }
                centers[j] = samples[pick];
            }
            for (int pass = 0; pass < 6; pass++)
            {
                var sums = new Vector3[count];
                var counts = new int[count];
                var assignment = Assign(samples, centers);
                for (int i = 0; i < samples.Length; i++) { sums[assignment[i]] += samples[i]; counts[assignment[i]]++; }
                for (int j = 0; j < count; j++) if (counts[j] > 0) centers[j] = sums[j] / counts[j];
            }
            return centers;
        }

        private static int[] Assign(Vector3[] samples, Vector3[] centers)
        {
            var result = new int[samples.Length];
            for (int i = 0; i < samples.Length; i++)
            {
                float best = float.MaxValue;
                int id = 0;
                for (int j = 0; j < centers.Length; j++)
                {
                    float distance = (samples[i] - centers[j]).sqrMagnitude;
                    if (distance < best) { best = distance; id = j; }
                }
                result[i] = id;
            }
            return result;
        }

        private void AddLobe(Vector3 center, Vector3 radii, int sides, int rings, int seed, float variation = 1f)
        {
            if (radii.x < .02f || radii.y < .02f || radii.z < .02f) return;
            var rand = new System.Random(seed);
            var rows = new Vector3[rings, sides];
            float[] offsets = { -.78f, -.28f, .24f, .74f };
            float[] widths = { .56f, .96f, 1f, .72f };
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float angle = (s + (r % 2) * .38f) * Mathf.PI * 2f / sides;
                    float wobble = Range(rand, .88f, 1.12f);
                    float width = widths[Mathf.Min(r, widths.Length - 1)] * wobble;
                    rows[r, s] = center + new Vector3(
                        Mathf.Cos(angle) * radii.x * width,
                        radii.y * offsets[Mathf.Min(r, offsets.Length - 1)] + Range(rand, -.09f, .09f) * radii.y,
                        Mathf.Sin(angle) * radii.z * width);
                }
            }
            var bottom = center - Vector3.up * radii.y;
            var top = center + Vector3.up * radii.y;
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                Tri(bottom, rows[0, next], rows[0, s], Shade(-.8f, rand) * variation, center);
                for (int r = 0; r < rings - 1; r++)
                {
                    float height = Mathf.Lerp(-.6f, .8f, (r + 1f) / rings);
                    var tint = Shade(height, rand) * variation;
                    Quad(rows[r, s], rows[r, next], rows[r + 1, next], rows[r + 1, s], tint, center);
                }
                Tri(top, rows[rings - 1, s], rows[rings - 1, next], Shade(.95f, rand) * variation, center);
            }
        }

        private static Color Shade(float height, System.Random rand)
        {
            float value = Mathf.Clamp01(.79f + height * .12f + (float)rand.NextDouble() * .10f);
            return new Color(value, value * Range(rand, .97f, 1.03f), value * Range(rand, .95f, 1.02f), 1f);
        }

        private static float Range(System.Random rand, float min, float max) =>
            Mathf.Lerp(min, max, (float)rand.NextDouble());

        private void Tri(Vector3 a, Vector3 b, Vector3 c, Color tint, Vector3 center)
        {
            var normal = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(normal, (a + b + c) / 3f - center) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            normal.Normalize();
            int start = points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            normals.Add(normal); normals.Add(normal); normals.Add(normal);
            uv.Add(Vector2.zero); uv.Add(Vector2.zero); uv.Add(Vector2.zero);
            colors.Add(tint); colors.Add(tint); colors.Add(tint);
            triangles[leaf].Add(start);
            triangles[leaf].Add(start + 1);
            triangles[leaf].Add(start + 2);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, Vector3 center)
        {
            Tri(a, b, c, tint, center);
            Tri(a, c, d, tint, center);
        }

        public Mesh Create()
        {
            var mesh = new Mesh { indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
