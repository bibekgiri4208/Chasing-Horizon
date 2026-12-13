using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private void UpdateScenery(Vector3 focus, int budget)
    {
        var center = new Vector2Int((int)Math.Floor((focus.x + originX) / TileSize),
            (int)Math.Floor((focus.z + originZ) / TileSize));
        var retired = new List<Vector2Int>();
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
        var oldRidges = new List<int>();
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
        double xBase = (double)key.x * TileSize, zBase = (double)key.y * TileSize;
        var root = new GameObject("Alpine Meadow " + key.x + " " + key.y);
        root.transform.SetParent(generated, false);
        root.transform.position = new Vector3((float)(xBase - originX), 0f, (float)(zBase - originZ));
        var ground = new AlpineMesh(new Vector2((float)xBase, (float)zBase));
        var pines = new AlpineMesh();
        var pineInk = new AlpineMesh();
        var rocks = new AlpineMesh();
        var grass = new AlpineMesh();
        const int resolution = (int)(TileSize / GroundGrid);
        const float spacing = GroundGrid;
        var heights = new float[resolution + 1, resolution + 1];
        var normals = new Vector3[resolution + 1, resolution + 1];
        var colors = new Color[resolution + 1, resolution + 1];
        int gridX = (int)(xBase / GroundGrid), gridZ = (int)(zBase / GroundGrid);
        for (int x = 0; x <= resolution; x++)
            for (int z = 0; z <= resolution; z++)
            {
                var vertex = GridVertex(gridX + x, gridZ + z);
                heights[x, z] = vertex.height;
                normals[x, z] = vertex.normal;
                colors[x, z] = vertex.color;
            }
        for (int x = 0; x < resolution; x++)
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
            }
        var random = new System.Random(unchecked(seed ^ key.x * 73856093 ^ key.y * 19349663));
        float Next() => (float)random.NextDouble();
        for (int i = 0; i < pinesPerTile + 15 + grassPerTile; i++)
        {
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
                Color green = Color.Lerp(new Color(.30f, .41f, .31f), new Color(.49f, .56f, .38f), Next());
                pines.Pine(p, h, h * (.18f + Next() * .035f), Next() * Mathf.PI, green, distance < 65 ? pineInk : null);
            }
            else if (i < pinesPerTile + 15)
            {
                float size = .35f + Next() * 1.2f;
                Color stone = Color.Lerp(new Color(.47f, .49f, .43f), new Color(.66f, .65f, .56f), Next());
                rocks.Limestone(p, size, Next() * 6.28f, stone);
            }
            else
            {
                float h = .16f + Next() * .28f;
                Color blade = Color.Lerp(new Color(.53f, .62f, .34f), new Color(.79f, .80f, .52f), Next());
                grass.GrassClump(p, h, Next() * 6.28f, blade);
            }
        }
        ground.Bake("Faceted Meadow", root.transform, surfaceMaterial, true, false);
        pines.Bake("Angular Alpine Pines", root.transform, surfaceMaterial);
        pineInk.Bake("Drawn Branch Edges", root.transform, surfaceMaterial, false, false);
        rocks.Bake("Scattered Limestone", root.transform, surfaceMaterial, false, false);
        grass.Bake("Pale Grass Flecks", root.transform, surfaceMaterial, false, false);
        return root;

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

    private GameObject BuildRidge(int band)
    {
        double zBase = (double)band * 512;
        var root = new GameObject("Limestone Massifs " + band);
        root.transform.SetParent(generated, false);
        root.transform.position = new Vector3((float)-originX, 0, (float)(zBase - originZ));
        var mesh = new AlpineMesh();
        // A hazed valley floor continues beyond the detailed, collidable tiles.
        mesh.Quad(new Vector3(-230, -12, 0), new Vector3(-230, -12, 512),
            new Vector3(330, -12, 512), new Vector3(330, -12, 0), new Color(.47f, .58f, .34f));
        float[] widths = { 190, 260, 335, 420, 510, 610, 740, 900, 1120, 1390, 1770 };
        float[] levels = { -20, 12, 45, 100, 190, 310, 400, 370, 260, 190, 70 };
        foreach (float side in new[] { -1f, 1f })
            for (int x = 0; x < widths.Length - 1; x++)
                for (int z = 0; z < 16; z++)
                {
                    Vector3 a = RidgePoint(x, z, side), b = RidgePoint(x, z + 1, side);
                    Vector3 c = RidgePoint(x + 1, z + 1, side), d = RidgePoint(x + 1, z, side);
                    float elevation = (a.y + b.y + c.y + d.y) * .25f;
                    float strata = Mathf.PerlinNoise((float)(zBase + z * 32) * .026f + 16, x * .42f + 7);
                    Color limestone = Color.Lerp(new Color(.69f, .69f, .60f), new Color(.90f, .87f, .75f), strata);
                    Color rock = Color.Lerp(new Color(.46f, .57f, .33f), limestone,
                        Mathf.InverseLerp(12, 85, elevation));
                    if (elevation > 350) rock = Color.Lerp(rock, new Color(.92f, .91f, .84f), .48f);
                    if (side > 0) { mesh.Triangle(a, b, c, rock); mesh.Triangle(a, c, d, rock * .98f); }
                    else { mesh.Triangle(a, c, b, rock); mesh.Triangle(a, d, c, rock * .98f); }
                }

        mesh.Bake("Pale Mountain Faces", root.transform, surfaceMaterial, false, false);
        return root;

        Vector3 RidgePoint(int x, int z, float side)
        {
            // Neighboring bands evaluate exactly the same shared edge.
            double logicalZ = zBase + z * 32;
            float n = Mathf.PerlinNoise((float)(logicalZ % 100000) * .0028f + 29f,
                x * .67f + seed % 1000 + (side > 0 ? 45 : 0));
            float fine = Mathf.PerlinNoise((float)(logicalZ % 100000) * .013f + 51f, x * 1.3f + 90);
            float peak = (.4f + n * .95f + fine * .33f) * (side > 0 ? 1.12f : .76f);
            float folded = Mathf.Sin((float)(logicalZ % 100000) * .018f + x * .8f) * Mathf.Max(0, levels[x]) * .06f;
            return new Vector3(24f + widths[x] * side, levels[x] * peak + folded, z * 32);
        }
    }
}
