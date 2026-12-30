using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    // The visible ground never changes resolution under tree roots. Reuse
    // that same mesh when streaming collision, including along tile boundaries.
    private sealed class Land
    {
        internal int x, z;
        internal Mesh shell;
        internal MeshCollider ground;
        internal bool cooked;
        internal float priority;
    }
    private readonly List<Land> land = new();
    private readonly List<Vector3> points = new(4500), normals = new(4500);
    private readonly List<Color32> colors = new(4500);
    private readonly List<Vector2> groundUV = new(4500);
    private readonly List<int> indices = new(25000), sand = new(9000);
    private readonly int[] grid = new int[65 * 65];
    private readonly bool[] refined = new bool[16 * 16];
    private Vector3 previousFocus, previousAhead;
    private bool dirty = true;
    private static readonly Unity.Profiling.ProfilerMarker TerrainUpload = new("Island.TerrainUpload");
    // Grid vertices are already shared and no triangles have zero area.
    private const MeshColliderCookingOptions GridCooking = MeshColliderCookingOptions.UseFastMidphase |
        MeshColliderCookingOptions.CookForFasterSimulation;
    private struct CookTile : IJob
    {
        internal EntityId mesh;
        public void Execute() => Physics.BakeMesh(mesh, false, GridCooking);
    }
    private Land cooking;
    private JobHandle cookFence;

    private static void AttachFloor(Land tile)
    {
        tile.ground.sharedMesh = tile.shell;
        tile.cooked = true;
        tile.ground.enabled = true;
    }

    private IEnumerable<int> TerrainTiles()
    {
        var materials = new[] { meadow, props };
        for (int z = -Radius; z < Radius; z += Tile)
            for (int x = -Radius; x < Radius; x += Tile)
            {
                var go = Child($"Coast {x} {z}");
                var t = new Land
                {
                    x = x,
                    z = z,
                    shell = Own(new Mesh { name = "Headland silhouette" })
                };
                if (Application.isPlaying)
                {
                    t.ground = go.AddComponent<MeshCollider>();
                    t.ground.enabled = false;
                    t.ground.cookingOptions = GridCooking;
                    go.AddComponent<TireEffectSurface>().surface = TireEffectSurface.Kind.Grass;
                }
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                using (TerrainUpload.Auto()) Surface(t, t.shell, Application.isPlaying ? 4 : 1);
                go.AddComponent<MeshFilter>().sharedMesh = t.shell;
                // Deep ocean tiles are always behind opaque water. Keep the
                // mesh in the editor preview but skip its draw and physics.
                if (Application.isPlaying && t.shell.bounds.max.y < -2)
                    renderer.enabled = false;
                else land.Add(t);
                if (!Application.isPlaying || !renderer.enabled) t.shell.UploadMeshData(true);
                int side = 2 * Radius / Tile;
                int done = (z + Radius) / Tile * side + (x + Radius) / Tile + 1;
                Progress = .21f + .21f * done / (side * side);
                yield return 0;
            }
    }

    private void Surface(Land t, Mesh mesh, int stride)
    {
        points.Clear(); normals.Clear(); groundUV.Clear(); colors.Clear(); indices.Clear(); sand.Clear();
        // Keep every land vertex fixed under plant roots even on distant tiles.
        // Only the deep ocean floor can use a wider grid.
        if (stride > 1)
        {
            System.Array.Fill(grid, -1);
            for (int j = 0; j < 16; j++)
                for (int i = 0; i < 16; i++)
                {
                    int x = t.x + (i * 4 + 2) * Step, z = t.z + (j * 4 + 2) * Step;
                    if (!(refined[j * 16 + i] = island.elevation[Index(x,z)] > -11 || island.clearance[Index(x, z)] < 80)) continue;
                    for (int r = 0; r <= 4; r++)
                        for (int c = 0; c <= 4; c++) grid[i * 4 + c + (j * 4 + r) * 65] = 0;
                }
        }
        for (int j = 0; j <= 64; j++)
            for (int i = 0; i <= 64; i++)
            {
                bool edge = i == 0 || i == 64 || j == 0 || j == 64;
                if (!edge && grid[i + j * 65] < 0 && ((i % stride) != 0 || (j % stride) != 0)) continue;
                int x = t.x + i * Step, z = t.z + j * Step, k = Index(x, z);
                var h = island.elevation;
                float y = h[k];
                grid[i + j * 65] = points.Count;
                points.Add(new Vector3(x, y, z));
                normals.Add(new Vector3(h[x == -Radius ? k : k - 1] - h[x == Radius ? k : k + 1], 2 * Step,
                    h[Max(0, k - N)] - h[Min(k + N, h.Length - 1)]).normalized);
                groundUV.Add(new Vector2(x, z));
                Color c = new Color(.48f,.61f,.4f * Fade(8,32,island.clearance[k]));
                if (z>120 && Abs(x+57)<160 && y<4.6f)
                {
                    float dune = Fade(2.55f,4.05f,y+.2f*Sin(x*.32f));
                    float light = .94f + .06f*PerlinNoise(x*.14f,z*.14f);
                    c = Color.Lerp(new Color(.99f*light,.88f*light,.69f*light),new Color(.54f,.64f,.32f),dune);
                }
                colors.Add(c);
            }
        for (int j = 0; j < 64; j += stride)
            for (int i = 0; i < 64; i += stride)
            {
                int k = i + 65 * j, a = grid[k], b = grid[k + 65 * stride], c = grid[k + 66 * stride], d = grid[k + stride];
                if (stride == 1 || refined[i / 4 + 16 * (j / 4)])
                {
                    for (int r = 0; r < stride; r++)
                        for (int col = 0; col < stride; col++)
                        {
                            int u = k + r * 65 + col;
                            var p = points[grid[u]];
                            var dst = p.z > 120 && Abs(p.x+57) < 160 && p.y < 4.15f &&
                                island.clearance[Index(p.x,p.z)] > 4 ? sand : indices;
                            Tri(dst, grid[u], grid[u + 65], grid[u + 66]); Tri(dst, grid[u], grid[u + 66], grid[u + 1]);
                        }
                    continue;
                }
                if (grid[k + 1] < 0 && grid[k + 65] < 0 && grid[k + stride + 65] < 0 && grid[k + stride * 65 + 1] < 0)
                {
                    Tri(indices, a, b, c); Tri(indices, a, c, d);
                    continue;
                }
                // Boundary cells use a centre fan. Subdivide just the outer edge.
                int m = points.Count;
                points.Add((points[a] + points[b] + points[c] + points[d]) * .25f);
                normals.Add((normals[a] + normals[b] + normals[c] + normals[d]).normalized);
                groundUV.Add((groundUV[a] + groundUV[c]) * .5f);
                colors.Add(colors[a]);
                Edge(indices, m, k, 65, stride);
                Edge(indices, m, k + 65 * stride, 1, stride);
                Edge(indices, m, k + 66 * stride, -65, stride);
                Edge(indices, m, k + stride, -1, stride);
            }
        mesh.Clear();
        mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetColors(colors);
        mesh.SetUVs(0, groundUV); mesh.subMeshCount = 2;
        mesh.SetTriangles(indices, 0, false); mesh.SetTriangles(sand, 1, false);
        mesh.RecalculateBounds();
    }
    private static void Tri(List<int> dst, int a, int b, int c)
    {
        dst.Add(a); dst.Add(b); dst.Add(c);
    }
    private void Edge(List<int> dst, int m, int k, int direction, int stride)
    {
        int step = grid[k + direction] >= 0 ? 1 : stride;
        for (int n = 0; n < stride; n += step) Tri(dst, m, grid[k + n * direction], grid[k + (n + step) * direction]);
    }
    private static float Gap(Vector3 p, Land t)
    {
        float dx = Max(0, Abs(p.x - t.x - Tile / 2) - Tile / 2), dz = Max(0, Abs(p.z - t.z - Tile / 2) - Tile / 2);
        return dx * dx + dz * dz;
    }

    private bool Stream(Vector3 focus, Vector3 ahead)
    {
        // A respawn can jump outside the prefetch window.
        if (cooking != null && (cookFence.IsCompleted || (focus - previousFocus).sqrMagnitude > 10000))
        {
            cookFence.Complete();
            AttachFloor(cooking);
            cooking = null;
        }
        if (dirty || (focus - previousFocus).sqrMagnitude > 64 || (ahead - previousAhead).sqrMagnitude > 625)
        {
            previousFocus = focus; previousAhead = ahead; dirty = false;
            float reach = 210 + quality * 66;
            foreach (var t in land)
            {
                float gap = Gap(focus, t);
                float distance = Min(gap, Gap(focus + ahead, t) + 6400);
                t.priority = distance < reach * reach ? distance : float.PositiveInfinity;
                if (t.ground.enabled && distance > (reach + 64) * (reach + 64))
                    t.ground.enabled = false;
                if (t.cooked && distance < reach * reach && !t.ground.enabled)
                    t.ground.enabled = true;
            }
            foreach (var batch in staticBatches) batch.Activate(focus, focus + ahead, .58f + .14f * quality);
        }
        if (cooking != null) return true;
        Land next = null;
        float nearest = float.PositiveInfinity;
        foreach (var t in land)
            if (!t.cooked && t.priority < nearest) { next = t; nearest = t.priority; }
        if (next == null) return false;
        if (!Ready || nearest < 6400) AttachFloor(next);
        else
        {
            cooking = next;
            cookFence = new CookTile { mesh = next.shell.GetEntityId() }.Schedule();
            JobHandle.ScheduleBatchedJobs();
        }
        return true;
    }
}
