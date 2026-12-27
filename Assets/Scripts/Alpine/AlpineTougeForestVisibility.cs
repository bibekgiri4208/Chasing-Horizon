using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    public Mesh[] tougeMaples;
    public Material tougeMapleMaterial;
    public Material tougeMapleInk;
    private readonly HashSet<Mesh> borrowedTreeMeshes = new HashSet<Mesh>();
    private const float TougeForestReach = 175;
    private const float TougeMeshTreeReach = 32;
    private const float TougeTreeInkReach = 55;
    private int tougeTreeInkLayer;
    private Mesh distantMapleQuad;
    private Texture2D tougeOccluders;
    private float[] tougeCellFloors;
    private const int OcclusionWidth = 4*TerrainResolution, OcclusionDepth = 7*TerrainResolution;
    private const float TougeForestViewSpacing = 8;
    private const int ForestViewColumns = 96, ForestViewRows = 40;
    private struct TougeForestView
    {
        public Vector3 road, eye, forward, right, up;
    }
    private sealed class TougeForestCandidate
    {
        public Vector3 root, scale;
        public uint hash;
        public ulong[] views;
    }
    private readonly List<TougeForestView> tougeForestViews = new List<TougeForestView>();
    private readonly List<Vector3> tougeBillboardRoots = new List<Vector3>();
    private readonly List<Vector3> tougeMeshTreeRoots = new List<Vector3>();
    private readonly List<ulong[]> tougeForestMasks = new List<ulong[]>();
    public int TougeForestCandidates { get; private set; }
    public int TougeForestViewCount => tougeForestViews.Count;
    public IReadOnlyList<Vector3> TougeBillboardRoots => tougeBillboardRoots;
    public IReadOnlyList<Vector3> TougeMeshTreeRoots => tougeMeshTreeRoots;

    private void PrepareTougeForestViews()
    {
        // The outline shader discards every fragment past its fade. Let Unity
        // reject whole hulls by bounds first, independently of trees and shadows.
        tougeTreeInkLayer = LayerMask.NameToLayer("Touge Tree Ink");
        var camera = Camera.main;
        if (tougeTreeInkLayer >= 0 && camera && camera.gameObject.scene == gameObject.scene)
        {
            var distances = camera.layerCullDistances;
            distances[tougeTreeInkLayer] = TougeTreeInkReach;
            camera.layerCullDistances = distances;
        }
        tougeForestViews.Clear();
        if (!Application.isPlaying || SystemInfo.SupportsTextureFormat(TextureFormat.RFloat))
            tougeCellFloors = new float[OcclusionWidth*OcclusionDepth];
        tougeBillboardRoots.Clear();
        tougeMeshTreeRoots.Clear();
        tougeForestMasks.Clear();
        TougeForestCandidates = 0;
        for (double d = 0; d <= CourseLength; d += TougeForestViewSpacing)
        {
            var sample = SampleAtDistance(d);
            // SnapToTarget uses yaw only, a 3.4 m arm and 1.8 m look-ahead.
            Vector3 heading = Vector3.ProjectOnPlane(sample.forward, Vector3.up).normalized;
            Vector3 forward = (heading * 5.2f - Vector3.up * .9f).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            tougeForestViews.Add(new TougeForestView {
                road = sample.position, eye = sample.position - heading * 3.4f + Vector3.up * 1.75f,
                forward = forward, right = right, up = Vector3.Cross(forward, right)
            });
        }
    }

    // Use the course's live shrub palette for the meshes and the atlas bake.
    public void ApplyTougeMapleShading(MeshRenderer renderer)
    {
        var block = new MaterialPropertyBlock();
        SetMaplePalette(block);
        renderer.SetPropertyBlock(block);
    }

    internal void SetMaplePalette(MaterialPropertyBlock block)
    {
        block.SetFloat("_ValleyTree", 1);
        block.SetColor("_FoliageShadow", FoliageMaterial.GetColor("_FoliageShadow"));
        block.SetColor("_FoliageMid", FoliageMaterial.GetColor("_FoliageMid"));
        block.SetColor("_FoliageLight", FoliageMaterial.GetColor("_FoliageLight"));
    }

    private void PlantTougeMaple(Transform parent, Vector3 root, float height)
    {
        if (InHillsideClearing(root, height * .45f + 1)) return;
        PlaceTougeMaple(parent, root, height);
    }

    private void PlaceTougeMaple(Transform parent, Vector3 root, float height)
    {
        // Share the two refined parking-lot meshes. Broad crowns
        // narrow slightly near the road to keep the driving line clear.
        uint hash = ForestHash(Mathf.RoundToInt(root.x * 4), Mathf.RoundToInt(root.z * 4), seed);
        int variant = (int)(hash % tougeMaples.Length);
        Mesh mesh = tougeMaples[variant];
        float scale = height / mesh.bounds.max.y;
        Nearest(root, out float clearance, out _, false);
        float width = Mathf.Min(scale * (.75f + ((hash >> 8) & 255) / 1400f),
            (clearance - roadHalfWidth) / (mesh.bounds.extents.x + Mathf.Abs(mesh.bounds.center.x)));
        var tree = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        tree.transform.SetParent(parent, false);
        tree.transform.SetPositionAndRotation(root - Vector3.up * .07f, Quaternion.Euler(0, hash % 360, 0));
        tree.transform.localScale = new Vector3(width, scale, width);
        tree.GetComponent<MeshFilter>().sharedMesh = mesh;
        var canopy = tree.GetComponent<MeshRenderer>();
        canopy.sharedMaterial = tougeMapleMaterial;
        ApplyTougeMapleShading(canopy);
        var ink = new GameObject(mesh.name + " ink", typeof(MeshFilter), typeof(MeshRenderer));
        if (tougeTreeInkLayer >= 0) ink.layer = tougeTreeInkLayer;
        ink.transform.SetParent(tree.transform, false);
        ink.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = ink.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = tougeMapleInk;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        SetFlag(ink.transform, "_TreeInkReach", TougeTreeInkReach);
        if (ForestMaterial && width > 0)
            AddDistantMaple(canopy,renderer,height,width/scale,variant);
        // Course teardown owns the instances, never the imported geometry.
        borrowedTreeMeshes.Add(mesh);
        tougeMeshTreeRoots.Add(root);
        AddTougeTreeShadow(root, height);
    }

    // At a few dozen pixels the original crown still reads in the eight-view
    // atlas. Unity selects the pair per camera, independently of route progress.
    private void AddDistantMaple(MeshRenderer canopy, MeshRenderer ink, float height, float width, int variant)
    {
        var tree = canopy.transform;
        var card = new GameObject("Distant maple",typeof(MeshFilter),typeof(MeshRenderer));
        card.transform.SetParent(tree,false);
        int row = variant % 2 + (width > .815f ? 2 : 0);
        float aspect = width/(row < 2 ? .76f : .87f);
        var scale = tree.lossyScale;
        card.transform.localScale = new Vector3(height*(.78f+row*.12f)/scale.x,
            height/scale.y,height*2*aspect/scale.z);
        if (!distantMapleQuad)
        {
            distantMapleQuad = AlpineForestPatch.CreateTreeCard();
            // Include the full camera-facing sweep, even on the narrow axis.
            distantMapleQuad.bounds = new Bounds(Vector3.up*.52f,new Vector3(2,1.25f,.82f));
            borrowedTreeMeshes.Add(distantMapleQuad);
        }
        card.GetComponent<MeshFilter>().sharedMesh = distantMapleQuad;
        var distant = card.GetComponent<MeshRenderer>();
        distant.sharedMaterial = ForestMaterial;
        distant.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var lod = tree.gameObject.AddComponent<LODGroup>();
        lod.localReferencePoint = Vector3.up*(height*.5f/scale.y);
        lod.size = height/scale.y;
        // Atlas crowns already carry the course lighting. Beyond the last
        // useful shadow cascade keep their baked terrain shadow only.
        lod.SetLODs(new[] { new LOD(.13f,new Renderer[] {canopy,ink}), new LOD(0,new Renderer[] {distant}) });
    }

    // Each texel bounds the lowest solid ground within one full grid step of
    // ANY point in this cell. Cuts and the outer border never occlude. The
    // vertex shader can therefore reject a whole tree without a depth readback.
    private IEnumerator PrepareTougeOccluders()
    {
        if (tougeCellFloors == null) yield break;
        var minimum = new float[tougeCellFloors.Length];
        for (int z = 1; z < OcclusionDepth-1; z++)
        {
            for (int x = 1; x < OcclusionWidth-1; x++)
            {
                int i = z*OcclusionWidth+x;
                float floor = tougeCellFloors[i];
                for (int row = i-OcclusionWidth; row <= i+OcclusionWidth; row+=OcclusionWidth)
                    floor = Mathf.Min(floor,Mathf.Min(tougeCellFloors[row],Mathf.Min(tougeCellFloors[row-1],tougeCellFloors[row+1])));
                minimum[i] = floor;
            }
            if ((z&15)==0) yield return null;
        }
        BindTerrainMinima(minimum);
    }

    private void BindTerrainMinima(float[] minimum)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) previewTerrainMinima = minimum;
#endif
        tougeCellFloors = null;
        if (!SystemInfo.SupportsTextureFormat(TextureFormat.RFloat)) return;
        tougeOccluders = new Texture2D(OcclusionWidth,OcclusionDepth,TextureFormat.RFloat,false,true) {
            name = "Touge solid terrain minima", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point
        };
        tougeOccluders.SetPixelData(minimum,0);
        tougeOccluders.Apply(false,true);
        ForestMaterial.SetTexture("_TerrainMinima",tougeOccluders);
        ForestMaterial.SetVector("_TerrainGrid",new Vector4(2*TileSize,TileSize,1/GroundGrid,GroundGrid));
    }

    private void AddTougeSaplings(Transform tile, Vector3 parent, float height)
    {
        // Small groups on the high side of a bend connect lone roadside
        // maples to the forest edge. Never fill the drop toward the lake.
        Nearest(parent, out _, out var road, false);
        if (parent.y < road.y + 2 || height < 4.5f) return;
        uint hash = ForestHash(Mathf.FloorToInt(parent.x), Mathf.FloorToInt(parent.z), seed + 903);
        for (int i = 0; i < 2; i++)
        {
            float a = (hash & 255) * .0123f + i * 2.15f;
            float radius = 2.8f + ((hash >> (8 + i * 4)) & 15) * .16f;
            Vector3 q = parent + new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * radius;
            Nearest(q, out float clearance, out var nearest, false);
            if (clearance < 9 || clearance > TougeMeshTreeReach || InTougePaddock(q, 2)) continue;
            q.y = TerrainMeshHeight(q.x, q.z);
            if (q.y < nearest.y + 1.5f || Mathf.Abs(q.y - parent.y) > radius * .65f) continue;
            float h = height * (.48f + ((hash >> (16 + i * 8)) & 255) / 640f);
            PlantTougeMaple(tile, q, h);
        }
    }

    public int TougeVisibleForestCount(int view)
    {
        int count = 0;
        foreach (var mask in tougeForestMasks)
            if ((mask[view >> 6] & (1UL << (view & 63))) != 0) count++;
        return count;
    }

    public float TougeForestRoadClearance(Vector3 point)
    {
        float squared = float.MaxValue;
        foreach (var view in tougeForestViews)
        {
            float x = view.road.x - point.x, z = view.road.z - point.z;
            squared = Mathf.Min(squared, x * x + z * z);
        }
        return Mathf.Sqrt(squared);
    }

    private IEnumerator BuildTougeVisibleForestSteps()
    {
        if (!ForestMaterial) yield break;
        foreach (var step in Steps(PrepareTougeOccluders())) yield return step;
        var candidates = new List<TougeForestCandidate>();
        Vector3 min = tougeForestViews[0].road, max = min;
        foreach (var view in tougeForestViews)
        { min = Vector3.Min(min, view.road); max = Vector3.Max(max, view.road); }
        const float spacing = 5.6f;
        int words = (tougeForestViews.Count + 63) / 64;
        for (int gx = Mathf.FloorToInt((min.x - TougeForestReach) / spacing);
            gx <= Mathf.CeilToInt((max.x + TougeForestReach) / spacing); gx++)
        {
            for (int gz = Mathf.FloorToInt((min.z - TougeForestReach) / spacing);
                gz <= Mathf.CeilToInt((max.z + TougeForestReach) / spacing); gz++)
            {
                uint hash = ForestHash(gx, gz, seed);
                float x = gx * spacing + 1 + (hash & 255) / 255f * (spacing - 2);
                float z = gz * spacing + 1 + ((hash >> 8) & 255) / 255f * (spacing - 2);
                TougeLakeBanks(x, out float nearBank, out _);
                if (z >= nearBank - 15) continue; // No far-shore or lake-side ridge trees.
                var root = new Vector3(x, 0, z);
                float clearance = TougeForestRoadClearance(root);
                if (clearance < 42 || clearance > TougeForestReach || InHillsideClearing(root, 4)) continue;
                // Vary the leading edge by grove. A single hard 42 m boundary
                // read as a row of planted trees when seen up the hillside.
                float stand = Mathf.PerlinNoise(x * .022f + 18, z * .022f + 51);
                float edge = 42 + 46 * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.30f, .60f, stand));
                float fill = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(edge - 4, edge + 7, clearance));
                float nearFill = .13f * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(42, 95, clearance)));
                if (((hash >> 16) & 255) / 255f > fill * Mathf.Clamp01(TougeForestCoverage(x, z) * .9f + nearFill)) continue;
                root.y = TerrainMeshHeight(x, z) - .2f;
                float age = Mathf.PerlinNoise(x * .007f + seed % 97, z * .007f + 43);
                float height = Mathf.Lerp(7, 14, age) + ((hash >> 24) & 255) / 255f * 4 - 2;
                // Saplings cluster at the grove edge, with a mix of both
                // maple silhouettes even where the stand is the same age.
                if (((hash >> 24) & 7) < 3) height *= Mathf.Lerp(.53f, .78f, fill);
                int variant = (int)((hash >> 27) & 3);
                candidates.Add(new TougeForestCandidate {
                    root = root, hash = hash, views = new ulong[words],
                    // Z sizes the camera-facing quad. Maple frames have twice
                    // the aspect ratio of the shared forest unit quad.
                    scale = new Vector3(height * (.78f + variant * .12f), height,
                        height * (1.82f + ((hash >> 8) & 255) / 255f * .28f))
                });
            }
            yield return null;
        }
        TougeForestCandidates = candidates.Count;
        var depths = new float[ForestViewColumns * ForestViewRows];
        var winners = new int[depths.Length];
        // A conservative, low-resolution canopy depth buffer for every 8m of
        // driving. Hidden forest interiors never become retained instances.
        for (int viewIndex = 0; viewIndex < tougeForestViews.Count; viewIndex++)
        {
            StartupProgress = .71f + .06f * viewIndex / tougeForestViews.Count;
            streamingOperation = "Baking road-visible forest front";
            var view = tougeForestViews[viewIndex];
            for (int pixel = 0; pixel < depths.Length; pixel++)
            { depths[pixel] = float.MaxValue; winners[pixel] = -1; }
            for (int i = 0; i < candidates.Count; i++)
            {
                var tree = candidates[i];
                Vector3 crown = tree.root + Vector3.up * tree.scale.y * .62f;
                Vector3 delta = crown - view.eye;
                float depth = Vector3.Dot(delta, view.forward);
                if (depth < 10 || depth > 220 || delta.sqrMagnitude > 240 * 240) continue;
                // 130x84-degree coverage includes fast FOV, drift yaw and camera
                // interpolation; actual runtime frustum culling remains tighter.
                float horizontal = Vector3.Dot(delta, view.right) / (depth * 2.145f);
                float vertical = Vector3.Dot(delta, view.up) / (depth * .9f);
                float radiusX = tree.scale.z * .25f / (depth * 2.145f);
                float radiusY = tree.scale.y * .48f / (depth * .9f);
                if (Mathf.Abs(horizontal) > 1 + radiusX || Mathf.Abs(vertical) > 1 + radiusY) continue;
                Vector3 top = tree.root + Vector3.up * tree.scale.y;
                if (!TougeCrownClearsTerrain(view.eye, top)) continue;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((horizontal - radiusX + 1) * .5f * ForestViewColumns), 0, ForestViewColumns - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((horizontal + radiusX + 1) * .5f * ForestViewColumns), 0, ForestViewColumns - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((vertical - radiusY + 1) * .5f * ForestViewRows), 0, ForestViewRows - 1);
                int y1 = Mathf.Clamp(Mathf.CeilToInt((vertical + radiusY + 1) * .5f * ForestViewRows), 0, ForestViewRows - 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int pixel = y * ForestViewColumns + x;
                        if (depth >= depths[pixel]) continue;
                        depths[pixel] = depth; winners[pixel] = i;
                    }
            }
            foreach (int winner in winners)
                if (winner >= 0)
                    // Diagnostic coverage only; runtime draws the stable union.
                    for (int adjacent = Mathf.Max(0, viewIndex - 2);
                        adjacent <= Mathf.Min(tougeForestViews.Count - 1, viewIndex + 2); adjacent++)
                        candidates[winner].views[adjacent >> 6] |= 1UL << (adjacent & 63);
            yield return null;
        }
        var groups = new Dictionary<Vector2Int, List<TougeForestCandidate>>();
        foreach (var tree in candidates)
        {
            bool seen = false;
            foreach (ulong word in tree.views) if (word != 0) { seen = true; break; }
            if (!seen) continue;
            tougeBillboardRoots.Add(tree.root); tougeForestMasks.Add(tree.views);
            AddTougeTreeShadow(tree.root, tree.scale.y);
            var key = new Vector2Int(Mathf.FloorToInt(tree.root.x / 64), Mathf.FloorToInt(tree.root.z / 64));
            if (!groups.TryGetValue(key, out var group)) groups.Add(key, group = new List<TougeForestCandidate>());
            group.Add(tree);
        }
        foreach (var pair in groups)
        {
            Vector3 origin = new Vector3(pair.Key.x * 64, 0, pair.Key.y * 64);
            var matrices = new List<Matrix4x4>(pair.Value.Count);
            var bounds = new Bounds(pair.Value[0].root - origin, Vector3.zero);
            for (int i = 0; i < pair.Value.Count; i++)
            {
                var tree = pair.Value[i];
                matrices.Add(Matrix4x4.TRS(tree.root - origin, Quaternion.Euler(0, tree.hash % 360, 0), tree.scale));
                bounds.Encapsulate(tree.root - origin - Vector3.one * tree.scale.y * .6f);
                bounds.Encapsulate(tree.root - origin + Vector3.one * tree.scale.y * 1.2f);
            }
            var root = new GameObject("Touge Road-Visible Forest Edge").transform;
            root.SetParent(generated, false); root.position = origin;
            var patch = root.gameObject.AddComponent<AlpineForestPatch>();
            // The bake already removed the hidden forest interior. Keep that
            // small union resident: switching runtime road masks caused popping.
            // This range exceeds every on-road camera/tree separation, so the
            // CPU only tests the frustum; the GPU tests solid ridgelines.
            patch.Initialize(matrices, bounds, ForestMaterial, 0, maxDistance: 1200);
            yield return null;
        }
    }

    private bool TougeCrownClearsTerrain(Vector3 eye, Vector3 crown)
    {
        float horizontal = new Vector2(crown.x - eye.x, crown.z - eye.z).magnitude;
        int steps = Mathf.CeilToInt(horizontal / 16);
        for (int i = 1; i < steps; i++)
        {
            Vector3 point = Vector3.Lerp(eye, crown, i / (float)steps);
            if (TerrainMeshHeight(point.x, point.z) > point.y + .35f) return false;
        }
        return true;
    }
}
