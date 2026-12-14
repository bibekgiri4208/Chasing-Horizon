using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private const int TerrainResolution = (int)(TileSize / GroundGrid);
    private readonly float[,] tileHeights = new float[TerrainResolution + 1, TerrainResolution + 1];
    private readonly Vector3[,] tileNormals = new Vector3[TerrainResolution + 1, TerrainResolution + 1];
    private readonly Color[,] tileColors = new Color[TerrainResolution + 1, TerrainResolution + 1];
    private readonly List<Vector2Int> retiredTiles = new List<Vector2Int>();
    private readonly List<int> retiredRidges = new List<int>();
    private static readonly float[] RidgeWidths = { 190, 240, 310, 400, 500, 630, 770, 930, 1100, 1300, 1510, 1780, 2120 };
    private static readonly float[] RidgeLevels = { -22, 4, 25, 70, 145, 235, 340, 420, 465, 390, 290, 200, 80 };
    private const int RidgeCrossSegments = 24, RidgeAlongSegments = 32;

    private void UpdateScenery(Vector3 focus, int budget)
    {
        var center = new Vector2Int((int)Math.Floor((focus.x + originX) / TileSize),
            (int)Math.Floor((focus.z + originZ) / TileSize));
        var retired = retiredTiles;
        retired.Clear();
        foreach (var item in tiles)
            if (Mathf.Abs(item.Key.x - center.x) > sceneryRadius + 1 ||
                Mathf.Abs(item.Key.y - center.y) > sceneryRadius + 1) retired.Add(item.Key);
        foreach (var key in retired) { AlpineMesh.Release(tiles[key]); tiles.Remove(key); }

        // Nearest rings first. A bounded number of new tiles is built per frame.
        for (int ring = 0; ring <= sceneryRadius && budget > 0; ring++)
            for (int x = -ring; x <= ring && budget > 0; x++)
                for (int z = -ring; z <= ring && budget > 0; z++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                    var key = center + new Vector2Int(x, z);
                    if (tiles.ContainsKey(key)) continue;
                    tiles.Add(key, BuildMeadow(key));
                    budget--;
                }

        int band = (int)Math.Floor((focus.z + originZ) / 512);
        var oldRidges = retiredRidges;
        oldRidges.Clear();
        foreach (var item in ridges)
            if (item.Key < band - 3 || item.Key > band + 4) oldRidges.Add(item.Key);
        foreach (int key in oldRidges) { AlpineMesh.Release(ridges[key]); ridges.Remove(key); }
        for (int i = band - 2; i <= band + 3; i++)
            if (!ridges.ContainsKey(i)) ridges.Add(i, BuildRidge(i));
        PruneGradingCache(center);
    }

    private float GroundHeight(double x, double z, out float roadDistance)
    {
        Vector3 local = new Vector3((float)(x - originX), 0f, (float)(z - originZ));
        int near = Nearest(local, out roadDistance, out Vector3 closest, false);
        float verge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(roadHalfWidth + 4.5f, 26f, roadDistance));
        float noise = Mathf.PerlinNoise((float)(x % 100000) * .009f + 176f, (float)(z % 100000) * .009f + 371f);
        float small = Mathf.PerlinNoise((float)(x % 100000) * .035f + 87f, (float)(z % 100000) * .035f + 12f);
        float rolling = (noise - .42f) * 23f + (small - .5f) * 2f
            + 3.5f * Mathf.Sin((float)(x % 100000) * .018f + (float)(z % 100000) * .007f);
        Vector3 delta = local - closest;
        Vector3 right = path.Samples[near].Right;
        float roadPlane = closest.y + (delta.x * right.x + delta.z * right.z) * right.y + .07f;
        return Mathf.Lerp(roadPlane, AlpineRoadPath.RoadHeight(z) + .07f + rolling, verge);
    }

    private GameObject BuildMeadow(Vector2Int key)
    {
        GameObject result = null;
        Drain(BuildMeadowSteps(key, root => result = root));
        return result;
    }

    private IEnumerator BuildMeadowSteps(Vector2Int key, Action<GameObject> complete, bool background = false)
    {
        double xBase = (double)key.x * TileSize, zBase = (double)key.y * TileSize;
        var root = new GameObject("Alpine Meadow " + key.x + " " + key.y);
        root.transform.SetParent(generated, false);
        root.SetActive(false);
        root.transform.position = new Vector3((float)(xBase - originX), 0f, (float)(zBase - originZ));
        var ground = RentMesh(new Vector2((float)xBase, (float)zBase));
        var pines = RentMesh();
        var pineInk = RentMesh();
        var rocks = RentMesh();
        var grass = RentMesh();
        var roadCuts = TerrainRoadCuts(key);
        var collision = roadCuts.Count > 0 ? RentMesh() : null;
        var collisionFragments = collision != null ? new List<List<Vector3>>(8) : null;
        const int resolution = TerrainResolution;
        const float spacing = GroundGrid;
        var heights = tileHeights;
        var normals = tileNormals;
        var colors = tileColors;
        try
        {
            int gridX = (int)(xBase / GroundGrid), gridZ = (int)(zBase / GroundGrid);
            for (int x = 0; x <= resolution; x++)
                for (int z = 0; z <= resolution; z++)
                {
                    var vertex = GridVertex(gridX + x, gridZ + z);
                    heights[x, z] = vertex.height;
                    normals[x, z] = vertex.normal;
                    colors[x, z] = vertex.color;
                    if ((z & 3) == 3) yield return null;
                }
            for (int x = 0; x < resolution; x++)
            {
                for (int z = 0; z < resolution; z++)
                {
                    Vector3 a = new Vector3(x * spacing, heights[x, z], z * spacing);
                    Vector3 b = new Vector3(x * spacing, heights[x, z + 1], z * spacing + spacing);
                    Vector3 c = new Vector3(x * spacing + spacing, heights[x + 1, z + 1], z * spacing + spacing);
                    Vector3 d = new Vector3(x * spacing + spacing, heights[x + 1, z], z * spacing);
                    ground.SmoothTriangle(a, b, c, normals[x, z], normals[x, z + 1], normals[x + 1, z + 1],
                        colors[x, z], colors[x, z + 1], colors[x + 1, z + 1]);
                    ground.SmoothTriangle(a, c, d, normals[x, z], normals[x + 1, z + 1], normals[x + 1, z],
                        colors[x, z], colors[x + 1, z + 1], colors[x + 1, z]);
                    if (collision != null)
                    {
                        TerrainCollisionTriangle(collision, a, b, c, roadCuts, collisionFragments);
                        TerrainCollisionTriangle(collision, a, c, d, roadCuts, collisionFragments);
                        if ((z & 7) == 7) yield return null;
                    }
                }
                yield return null;
            }
            var random = new System.Random(unchecked(seed ^ key.x * 73856093 ^ key.y * 19349663));
            float Next() => (float)random.NextDouble();
            for (int i = 0; i < pinesPerTile + stonesPerTile + grassPerTile; i++)
            {
                if ((i & 7) == 0) yield return null;
                float x = Next() * TileSize, z = Next() * TileSize;
                Nearest(new Vector3((float)(xBase + x - originX), 0, (float)(zBase + z - originZ)), out float distance, out _, false);
                float height = TileHeight(x, z);
                Vector3 p = new Vector3(x, height, z);
                if (distance < roadHalfWidth + 1f) continue;
                if (i < pinesPerTile)
                {
                    if (distance < roadHalfWidth + 3.4f) continue;
                    float grove = Mathf.PerlinNoise((float)(xBase + x) * .013f + 14, (float)(zBase + z) * .013f + 69);
                    if (Next() > .35f + grove * .65f) continue;
                    float h = 2.8f + Next() * 4.8f;
                    Color green = Color.Lerp(new Color(.42f, .51f, .28f), new Color(.55f, .60f, .32f), Next());
                    pines.Pine(p, h, h * (.21f + Next() * .035f), Next() * Mathf.PI, green, distance < 65 ? pineInk : null);
                }
                else if (i < pinesPerTile + stonesPerTile)
                {
                    float size = .35f + Next() * 1.2f;
                    Color stone = Color.Lerp(new Color(.53f, .54f, .48f), new Color(.70f, .68f, .59f), Next());
                    rocks.Limestone(p, size, Next() * 6.28f, stone);
                }
                else
                {
                    float h = .23f + Next() * .36f;
                    Color blade = Color.Lerp(new Color(.62f, .71f, .36f), new Color(.88f, .86f, .56f), Next());
                    grass.GrassClump(p, h, Next() * 6.28f, blade);
                }
            }
            foreach (var step in Steps(ground.BakeSteps("Faceted Meadow", root.transform, MeadowMaterial, collision == null, false, background))) yield return step;
            if (collision != null)
                foreach (var step in Steps(collision.BakeSteps("Meadow Ground Collision", root.transform, MeadowMaterial,
                    true, false, background, false))) yield return step;
            foreach (var step in Steps(pines.BakeSteps("Angular Alpine Pines", root.transform, FoliageMaterial))) yield return step;
            foreach (var step in Steps(pineInk.BakeSteps("Drawn Branch Edges", root.transform, InkMaterial, false, false))) yield return step;
            foreach (var step in Steps(rocks.BakeSteps("Scattered Limestone", root.transform, PropMaterial))) yield return step;
            SetStoneOutline(root.transform.Find("Scattered Limestone"));
            foreach (var step in Steps(grass.BakeSteps("Pale Grass Flecks", root.transform, GrassMaterial, false, false))) yield return step;
            RegisterSurfaceContacts(root);
            root.SetActive(true);
            complete(root);
        }
        finally
        {
            if (collision != null) ReturnMesh(collision);
            ReturnMesh(grass); ReturnMesh(rocks); ReturnMesh(pineInk); ReturnMesh(pines); ReturnMesh(ground);
        }

        float TileHeight(float x, float z)
        {
            int ix = Mathf.Min(resolution - 1, Mathf.FloorToInt(x / spacing));
            int iz = Mathf.Min(resolution - 1, Mathf.FloorToInt(z / spacing));
            float u = x / spacing - ix, v = z / spacing - iz;
            return v >= u
                ? heights[ix, iz] * (1 - v) + heights[ix, iz + 1] * (v - u) + heights[ix + 1, iz + 1] * u
                : heights[ix, iz] * (1 - u) + heights[ix + 1, iz + 1] * v + heights[ix + 1, iz] * (u - v);
        }
    }

    private static void SetStoneOutline(Transform stones)
    {
        if (!stones || !stones.TryGetComponent<MeshRenderer>(out var renderer)) return;
        // Stones share the prop material with signs and reflectors. Override
        // only their silhouette width, leaving those other props unchanged.
        var properties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        properties.SetFloat("_OutlinePixels", 1.25f);
        renderer.SetPropertyBlock(properties);
    }

    private GameObject BuildRidge(int band)
    {
        GameObject result = null;
        Drain(BuildRidgeSteps(band, root => result = root));
        return result;
    }

    private IEnumerator BuildRidgeSteps(int band, Action<GameObject> complete)
    {
        double zBase = (double)band * 512;
        var root = new GameObject("Limestone Massifs " + band);
        root.transform.SetParent(generated, false);
        root.SetActive(false);
        root.transform.position = new Vector3((float)-originX, 0, (float)(zBase - originZ));
        var mesh = RentMesh(new Vector2(0, (float)zBase));
        var floor = RentMesh(new Vector2(0, (float)zBase));
        try
        {
            // A hazed valley floor continues beyond the detailed, collidable tiles.
            floor.Quad(new Vector3(-230, -12, 0), new Vector3(-230, -12, 512),
                new Vector3(330, -12, 512), new Vector3(330, -12, 0), new Color(.49f, .60f, .35f));
            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                float side = sideIndex == 0 ? -1f : 1f;
                for (int x = 0; x < RidgeCrossSegments; x++)
                {
                    for (int z = 0; z < RidgeAlongSegments; z++)
                    {
                        Vector3 a = RidgePoint(x, z, side), b = RidgePoint(x, z + 1, side);
                        Vector3 c = RidgePoint(x + 1, z + 1, side), d = RidgePoint(x + 1, z, side);
                        Vector3 na = RidgeNormal(x, z, side), nb = RidgeNormal(x, z + 1, side);
                        Vector3 nc = RidgeNormal(x + 1, z + 1, side), nd = RidgeNormal(x + 1, z, side);
                        // Shared analytical normals remove the old diagonal stripes.
                        // Alternating diagonals keep the broad spurs from reading as a grid.
                        if (((x + z) & 1) == 0)
                        {
                            Emit(a, b, c, na, nb, nc); Emit(a, c, d, na, nc, nd);
                        }
                        else
                        {
                            Emit(a, b, d, na, nb, nd); Emit(b, c, d, nb, nc, nd);
                        }

                        void Emit(Vector3 p, Vector3 q, Vector3 r, Vector3 pn, Vector3 qn, Vector3 rn)
                        {
                            if (side > 0) mesh.SmoothTriangle(p, q, r, pn, qn, rn, Color.white);
                            else mesh.SmoothTriangle(p, r, q, pn, rn, qn, Color.white);
                        }
                        if ((z & 7) == 7) yield return null;
                    }
                    yield return null;
                }
            }

            foreach (var step in Steps(floor.BakeSteps("Distant Valley Meadow", root.transform, MeadowMaterial, false, false))) yield return step;
            foreach (var step in Steps(mesh.BakeSteps("Pale Mountain Faces", root.transform, MountainMaterial, false, false))) yield return step;
            root.SetActive(true);
            complete(root);
        }
        finally { ReturnMesh(floor); ReturnMesh(mesh); }

        Vector3 RidgeNormal(float x, float z, float side)
        {
            Vector3 across = RidgePoint(x + .025f, z, side) - RidgePoint(x - .025f, z, side);
            Vector3 along = RidgePoint(x, z + .025f, side) - RidgePoint(x, z - .025f, side);
            return (Vector3.Cross(along, across) * side).normalized;
        }

        Vector3 RidgePoint(float x, float z, float side)
        {
            // Absolute longitudinal coordinates keep both positions AND normals
            // identical at band joins, including after a floating-origin shift.
            float profile = Mathf.Clamp(x * (RidgeWidths.Length - 1) / RidgeCrossSegments, 0, RidgeWidths.Length - 1.001f);
            int row = Mathf.FloorToInt(profile);
            float t = profile - row;
            float width = Mathf.Lerp(RidgeWidths[row], RidgeWidths[row + 1], t);
            float level = Mathf.Lerp(RidgeLevels[row], RidgeLevels[row + 1], t);
            float logicalZ = (float)(zBase + z * (512f / RidgeAlongSegments));
            float offset = seed % 1000 + (side > 0 ? 45 : 217);
            float n = Mathf.PerlinNoise(logicalZ * .0017f + 29, width * .0012f + offset);
            float spine = 1f - Mathf.Abs(Mathf.PerlinNoise(logicalZ * .0045f + 51,
                width * .0028f + offset) * 2 - 1);
            float gullies = Mathf.PerlinNoise(logicalZ * .018f + width * .007f, width * .009f + offset);
            float peak = (.48f + n * .65f + spine * spine * .46f) * (side > 0 ? 1.10f : .88f);
            float fold = (gullies - .5f) * Mathf.Max(0, level) * .16f;
            float wander = Mathf.Sin(logicalZ * .004f + width * .005f) * Mathf.SmoothStep(0, 32, x / RidgeCrossSegments);
            return new Vector3(24 + (width + wander) * side, level * peak + fold, z * (512f / RidgeAlongSegments));
        }
    }
}
