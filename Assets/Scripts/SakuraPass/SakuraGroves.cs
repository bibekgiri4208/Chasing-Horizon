using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class AlpineEndlessRoad
{
    public Material springBlossomMaterial;
    // One detailed mesh and proxy per silhouette, shared by the whole course.
    private readonly List<Mesh> springMeshes = new List<Mesh>();

    private Mesh SpringMesh(Mesh mesh)
    {
        springMeshes.Add(mesh);
        borrowedTreeMeshes.Add(mesh);
        return mesh;
    }

    private void ReleaseSpringMeshes()
    {
        foreach (var mesh in springMeshes)
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        springMeshes.Clear();
    }

    private Mesh SpringCrown(Mesh source)
    {
        // Taper the oversized roots without changing the parking-lot assets.
        // Displace coincident vertices together so hard edges stay watertight.
        var points = source.vertices;
        var paint = source.colors32;
        // The original sculpt's fine bark tessellation dominates both the
        // colour and ink passes. Cluster only wood; retain every blossom facet.
        var cells = new Dictionary<Vector3Int, int>();
        var positions = new List<Vector3>();
        var colors = new List<Color32>();
        var weights = new List<int>();
        var remap = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 p = points[i];
            float scale = Mathf.SmoothStep(.57f, 1, (p.y - .09f) / .32f);
            p.x *= scale;
            p.z *= scale;
            if (paint[i].b > paint[i].g + 6)
            {
                float tuft = Mathf.PerlinNoise(43 + p.x * 21 + p.y * 8, 79 + p.z * 21 - p.y * 13);
                p.y += (tuft - .5f) * .075f;
                p.x += (tuft - .5f) * .032f;
                p.z -= (tuft - .5f) * .032f;
            }
            else
            {
                var cell = Vector3Int.RoundToInt(p * 56);
                if (cells.TryGetValue(cell, out int index))
                {
                    remap[i] = index;
                    int count = weights[index] + 1;
                    weights[index] = count;
                    positions[index] += (p - positions[index]) / count;
                    colors[index] = Color32.Lerp(colors[index], paint[i], 1f / count);
                    continue;
                }
                cells.Add(cell, positions.Count);
            }
            remap[i] = positions.Count;
            positions.Add(p);
            colors.Add(paint[i]);
            weights.Add(1);
        }
        var triangles = source.triangles;
        int written = 0;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = remap[triangles[i]], b = remap[triangles[i + 1]], c = remap[triangles[i + 2]];
            if (a == b || b == c || c == a) continue;
            triangles[written++] = a;
            triangles[written++] = b;
            triangles[written++] = c;
        }
        var mesh = SpringMesh(new Mesh { name = source.name });
        mesh.SetVertices(positions);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0, written, 0);
        mesh.RecalculateNormals();
        if (!Application.isEditor) mesh.UploadMeshData(true);
        return mesh;
    }

    private IEnumerator SpringGroves()
    {
        var near = new Mesh[tougeMaples.Length];
        var mid = new Mesh[near.Length];
        for (int i = 0; i < near.Length; i++)
        {
            var source = near[i] = SpringCrown(tougeMaples[i]);
            Color blush = Color.Lerp(new Color(1, .63f, .70f), new Color(1, .81f, .85f), (i * 5 % 8) / 7f);
            var proxy = RentMesh();
            try
            {
                var bounds = source.bounds;
                float h = bounds.max.y;
                Vector3 crotch = new Vector3(bounds.center.x * .55f, h * .31f, bounds.center.z * .55f);
                Color bark = new Color(.37f, .21f, .17f);
                PadBeam(proxy, Vector3.zero, crotch, h * .066f, bark);
                for (int k = -1; k <= 1; k++)
                {
                    var p = new Vector3(bounds.center.x + k * bounds.extents.x * .56f,
                        (.74f - .09f * Mathf.Abs(k) + .035f * Mathf.Sin(i + k)) * h,
                        bounds.center.z + bounds.extents.z * .24f * Mathf.Sin(i + 3 * k));
                    PadBeam(proxy, crotch, p, h * .034f, bark);
                    proxy.Limestone(p, Mathf.Lerp(h * .25f, bounds.extents.x * .65f, .55f),
                        k * 1.87f, Color.Lerp(new Color(1, .44f, .65f), blush, k == 0 ? .8f : .36f), true);
                }
                for (int k = -1; k <= 1; k += 2)
                {
                    var tuft = new Vector3(bounds.center.x + Mathf.Sin(i + k) * h * .11f,
                        h * (.64f + .062f * Mathf.Cos(i * k + 1)), bounds.center.z + k * bounds.extents.z * .55f);
                    proxy.Limestone(tuft, bounds.extents.z * .61f, i + k, blush, true);
                }
                mid[i] = SpringMesh(proxy.ToMesh(source.name + " - orchard LOD"));
            }
            finally { ReturnMesh(proxy); }
            yield return null;
        }

        var random = new System.Random(seed);
        var cedars = new Dictionary<Transform, AlpineMesh>();
        float Next() => (float)random.NextDouble();
        // Groups follow the increasing canopy density on the climb. Keep the
        // north-facing slope of the ridge and the inside of the descent open.
        for (int side = -1; side <= 1; side += 2)
            for (float d = 2; d < CourseLength; )
            {
                float forest = Mathf.SmoothStep(0, 1, (d - 210) / 80) *
                    Mathf.SmoothStep(1, 0, (d - 479) / 82);
                bool ridge = d > 600 && d < 1280;
                bool arcade = d < 65 || d > FinishDistance - 56;
                var s = SampleAtDistance(d);
                float gap = arcade ? 7 : Mathf.Lerp(ridge ? 12 : 14, 5.6f, forest);
                float offset = LaneHalfWidth(d) + 2.4f + Next() * (arcade ? 3 : 5 - 4 * forest);
                if (ridge) offset += 2.1f;
                d += gap * (.77f + Next() * .6f);
                if (ridge && s.Right.z * side > .08f && Next() < .79f) continue;
                Vector3 p = s.position + s.Right * (side * offset);
                Plant(p, 5.4f + Next() * 3.8f + forest, ridge && Next() < .48f);
                if (forest > .2f || (!ridge && Next() < .45f))
                    for (int j = 0; j < 3; j++)
                        Plant(p + s.Right * (side * (6 + j * 5)) + s.forward * (Next() * 6 - 3),
                            4.3f + Next() * 6.5f, Next() < .32f);
                yield return null;
            }

        foreach (var pair in cedars)
        {
            foreach (var step in Steps(pair.Value.BakeSteps("Ridge cedars", pair.Key, FoliageMaterial,
                maximumUploadVertices: 24000, discardCpuCopy: true))) yield return step;
            ReturnMesh(pair.Value);
        }
        // Far slopes are opaque batches. Broad patches of woodland alternate
        // with open fields; blossom follows the lower edge of the pine belt.
        foreach (var tile in tiles)
        {
            var wood = RentMesh();
            try
            {
                Vector3 origin = tile.Value.transform.position;
                for (int i = 0; i < 340; i++)
                {
                    Vector3 p = origin + new Vector3(Next() * TileSize, 0, Next() * TileSize);
                    float density = Mathf.PerlinNoise(74 + p.x * .009f, 16 + p.z * .009f);
                    if (density < .43f + Next() * .15f || InHillsideClearing(p, 5)) continue;
                    Nearest(p, out float lateral, out _, false);
                    if (lateral < 31) continue;
                    p.y = TerrainMeshHeight(p.x, p.z) - .32f;
                    float h = 5 + 8 * Next();
                    float phase = Next() * 6.28f;
                    bool pink = density < .54f && Next() < .64f;
                    Color c = pink ? Color.Lerp(new Color(.87f, .42f, .59f), new Color(1, .73f, .79f), Next()) :
                        Color.Lerp(new Color(.17f, .32f, .25f), new Color(.37f, .50f, .31f), Next());
                    if (lateral < 90 && pink)
                    {
                        Plant(p, h, false);
                        continue;
                    }
                    LowForestTree(wood, p - origin, h, phase, c, pink);
                }
                foreach (var step in Steps(wood.BakeSteps("Pine belt and orchard", tile.Value.transform,
                    PropMaterial, false, false, maximumUploadVertices: 40000, discardCpuCopy: true))) yield return step;
                SetFlag(tile.Value.transform.Find("Pine belt and orchard"), "_OutlinePixels", 0);
            }
            finally { ReturnMesh(wood); }
        }

        void Plant(Vector3 p, float h, bool pine)
        {
            int index = Nearest(p, out float lateral, out _, false);
            if (lateral < LaneHalfWidth(path.Samples[index].distance) + 2.1f || InHillsideClearing(p, 4)) return;
            p.y = TerrainMeshHeight(p.x, p.z) - .18f;
            var key = new Vector2Int(Mathf.FloorToInt(p.x / TileSize), Mathf.FloorToInt(p.z / TileSize));
            var parent = tiles[key].transform;
            AddTougeTreeShadow(p, h);
            if (pine)
            {
                if (!cedars.TryGetValue(parent, out var evergreen)) cedars.Add(parent, evergreen = RentMesh());
                evergreen.Pine(p - parent.position, h, h * .21f, Next() * 6, new Color(.31f, .45f, .29f));
                return;
            }
            int i = random.Next(near.Length);
            var tree = HillsideInstance(parent, near[i].name, near[i], p - parent.position);
            tree.GetComponent<MeshRenderer>().sharedMaterial = springBlossomMaterial;
            tree.localRotation = Quaternion.Euler(0, Next() * 360, 0);
            float scale = h / near[i].bounds.max.y;
            float width = scale * (.9f + Next() * .24f);
            tree.localScale = new Vector3(width, scale, width);
            var ink = HillsideInstance(tree, "Sakura ink", near[i], Vector3.zero).GetComponent<MeshRenderer>();
            ink.sharedMaterial = tougeMapleInk;
            ink.shadowCastingMode = ShadowCastingMode.Off;
            SetFlag(ink.transform, "_TreeInkReach", 44);
            SetFlag(ink.transform, "_PropPixels", 1.25f);
            var distant = HillsideInstance(tree, "Blossom clusters", mid[i], Vector3.zero).GetComponent<MeshRenderer>();
            distant.sharedMaterial = springBlossomMaterial;
            distant.shadowCastingMode = ShadowCastingMode.Off;
            var group = tree.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] {
                new LOD(.39f, new Renderer[] { tree.GetComponent<MeshRenderer>(), ink }),
                new LOD(.039f, new Renderer[] { distant })
            });
            group.localReferencePoint = near[i].bounds.center;
            group.size = near[i].bounds.size.y;
        }
    }

    private static void LowForestTree(AlpineMesh mesh, Vector3 root, float h, float phase, Color color, bool pink)
    {
        Vector3 Point(float a, float radius, float y) =>
            root + new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius) * h;
        for (int k = 0; k < 5; k++)
        {
            float a = phase + k * 1.256637f, b = a + 1.256637f;
            if (pink)
            {
                mesh.Quad(Point(a,.042f,0), Point(a,.031f,.65f), Point(b,.031f,.65f),
                    Point(b,.042f,0), new Color(.31f, .21f, .19f));
                for (int j = -1; j <= 1; j++)
                {
                    var middle = Point(phase, j * .23f, .72f - .11f * Mathf.Abs(j) + .055f * Mathf.Sin(j + phase));
                    float r = j == 0 ? .29f : .22f;
                    var u = middle + Point(a,r,0) - root;
                    var v = middle + Point(b,r,0) - root;
                    mesh.Triangle(u, middle + Vector3.up * (r * h * .87f), v, color);
                    mesh.Triangle(v, middle - Vector3.up * (r * h * .7f), u, color * .82f);
                }
            }
            else
            {
                    // Overlapping skirts break up the distant rows of cones.
                    float r = .20f + .047f * Mathf.Sin(phase * 5);
                    mesh.Triangle(Point(a,r,0), Point(phase, .02f, .66f), Point(b,r,0), color);
                    mesh.Triangle(Point(a, r * .83f, .39f), root + Vector3.up * h,
                        Point(b, r * .83f, .39f), color * 1.18f);
            }
        }
    }
}
