using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    [Header("Streaming")]
    [Tooltip("CPU budget for background mesh generation/upload per frame. Geometry is prepared well ahead of the car.")]
    [Range(.5f, 4f)] public float streamingBudgetMilliseconds = 1.5f;

    private static readonly ProfilerMarker StreamingMarker = new ProfilerMarker("Alpine.Streaming");
    private readonly Stack<AlpineMesh> meshBuilders = new Stack<AlpineMesh>(16);
    private readonly Stack<List<int>> indexBuckets = new Stack<List<int>>(256);
    private readonly Queue<GameObject> retiredGeometry = new Queue<GameObject>();
    private IEnumerator roadWork, sceneryWork, cacheWork, releaseWork;
    private Vector2Int streamingCenter = new Vector2Int(int.MinValue, int.MinValue);
    public double LastStreamingMilliseconds { get; private set; }
    public double MaxStreamingStepMilliseconds { get; private set; }

    // Used by validation after an artificial teleport. Normal driving never
    // waits: the road and terrain are generated far outside the visible area.
    public bool StreamingReady
    {
        get
        {
            if (path == null || !generated || roadWork != null || sceneryWork != null) return false;
            Vector3 focus = driver ? driver.Body.position : Vector3.zero;
            return !RoadNeeded() && !MissingTile(SceneryCenter(focus), out _) && !MissingRidge(focus, out _);
        }
    }

    private AlpineMesh RentMesh(Vector2 offset = default)
    {
        var mesh = meshBuilders.Count > 0 ? meshBuilders.Pop() : new AlpineMesh();
        mesh.Reuse(offset);
        return mesh;
    }

    private void ReturnMesh(AlpineMesh mesh) { mesh.Reuse(default); meshBuilders.Push(mesh); }

    private void WarmStreaming()
    {
        foreach (var mesh in meshBuilders) mesh.Reserve(16384);
        while (meshBuilders.Count < 16)
        {
            var mesh = new AlpineMesh();
            mesh.Reserve(16384);
            meshBuilders.Push(mesh);
        }
        while (indexBuckets.Count < 64) indexBuckets.Push(new List<int>(64));
        MaxStreamingStepMilliseconds = LastStreamingMilliseconds = 0;
    }

    private static void Drain(IEnumerator work)
    {
        try { while (work.MoveNext()) { } }
        finally { (work as IDisposable)?.Dispose(); }
    }

    private static IEnumerable<object> Steps(IEnumerator work)
    {
        try { while (work.MoveNext()) yield return work.Current; }
        finally { (work as IDisposable)?.Dispose(); }
    }

    private static Vector2Int InvalidCenter => new Vector2Int(int.MinValue, int.MinValue);
    private Vector2Int SceneryCenter(Vector3 p) => new Vector2Int(
        (int)Math.Floor((p.x + originX) / TileSize), (int)Math.Floor((p.z + originZ) / TileSize));

    private bool MissingTile(Vector2Int center, out Vector2Int key)
    {
        for (int ring = 0; ring <= sceneryRadius; ring++)
            for (int x = -ring; x <= ring; x++)
                for (int z = -ring; z <= ring; z++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                    key = center + new Vector2Int(x, z);
                    if (!tiles.ContainsKey(key)) return true;
                }
        key = default;
        return false;
    }

    private bool MissingRidge(Vector3 p, out int key)
    {
        int band = (int)Math.Floor((p.z + originZ) / 512);
        for (int i = band - 2; i <= band + 3; i++)
            if (!ridges.ContainsKey(i)) { key = i; return true; }
        key = 0;
        return false;
    }

    private bool RoadNeeded() => path.Samples[path.Samples.Count - 1].distance > nextRoadDistance + .01 &&
        nextRoadDistance < progress + roadAhead;

    private void Retire(GameObject root)
    {
        if (!root) return;
        root.SetActive(false);
        UnregisterSurfaceContacts(root);
        retiredGeometry.Enqueue(root);
    }

    private void RetireScenery(Vector3 p)
    {
        var center = SceneryCenter(p);
        if (center == streamingCenter) return;
        streamingCenter = center;
        retiredTiles.Clear();
        foreach (var tile in tiles)
            if (Mathf.Abs(tile.Key.x - center.x) > sceneryRadius + 1 ||
                Mathf.Abs(tile.Key.y - center.y) > sceneryRadius + 1) retiredTiles.Add(tile.Key);
        foreach (var key in retiredTiles) { Retire(tiles[key]); tiles.Remove(key); }
        int band = (int)Math.Floor((p.z + originZ) / 512);
        retiredRidges.Clear();
        foreach (var ridge in ridges)
            if (ridge.Key < band - 3 || ridge.Key > band + 4) retiredRidges.Add(ridge.Key);
        foreach (int key in retiredRidges) { Retire(ridges[key]); ridges.Remove(key); }
    }

    private IEnumerator StartRoadWork()
    {
        int first = 0;
        var samples = path.Samples;
        while (first < samples.Count && samples[first].distance < nextRoadDistance - .01) first++;
        int last = first;
        while (last + 1 < samples.Count && samples[last].distance - samples[first].distance < 110f) last++;
        double end = samples[last].distance;
        return BuildRoadChunkSteps(first, last, root =>
        {
            roads.Add(new RoadChunk { root = root, end = end });
            nextRoadDistance = end;
        }, true);
    }

    private IEnumerator StartTileWork(Vector2Int key) => BuildMeadowSteps(key, root =>
    {
        var current = SceneryCenter(driver ? driver.Body.position : Vector3.zero);
        if (Mathf.Abs(key.x - current.x) > sceneryRadius + 1 || Mathf.Abs(key.y - current.y) > sceneryRadius + 1)
            Retire(root);
        else tiles.Add(key, root);
    }, true);

    private IEnumerator StartRidgeWork(int band) => BuildRidgeSteps(band, root => ridges.Add(band, root));

    private void ServiceStreaming(Vector3 p, long frameStart, bool geometryFence)
    {
        double deadline = streamingBudgetMilliseconds * Stopwatch.Frequency / 1000.0;
        // Always make a little disposal progress, even while terrain generation
        // has a backlog. Otherwise inactive meshes can accumulate during driving.
        if (releaseWork == null && retiredGeometry.Count > 0) releaseWork = AlpineMesh.ReleaseSteps(retiredGeometry.Dequeue());
        if (releaseWork != null) Step(ref releaseWork);
        for (int steps = 0; steps < 256 && Stopwatch.GetTimestamp() - frameStart < deadline; steps++)
        {
            if (roadWork == null && !geometryFence && RoadNeeded()) roadWork = StartRoadWork();
            if (roadWork != null && Step(ref roadWork)) continue;
            if (sceneryWork == null && !geometryFence)
            {
                if (MissingTile(SceneryCenter(p), out var key))
                    sceneryWork = StartTileWork(key);
                else if (MissingRidge(p, out int band))
                    sceneryWork = StartRidgeWork(band);
            }
            if (sceneryWork != null && Step(ref sceneryWork)) continue;
            if (releaseWork == null && retiredGeometry.Count > 0) releaseWork = AlpineMesh.ReleaseSteps(retiredGeometry.Dequeue());
            if (releaseWork != null) { Step(ref releaseWork); continue; }
            if (cacheWork == null && lastGradingCenter != SceneryCenter(p)) cacheWork = PruneGradingSteps(SceneryCenter(p));
            if (cacheWork != null) { Step(ref cacheWork); continue; }
            break;
        }
    }

    private bool Step(ref IEnumerator work)
    {
        long start = Stopwatch.GetTimestamp();
        if (!work.MoveNext()) { (work as IDisposable)?.Dispose(); work = null; }
        MaxStreamingStepMilliseconds = Math.Max(MaxStreamingStepMilliseconds,
            (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        return work == null || work.Current != AlpineMesh.WaitingForCollider;
    }

    private bool GeometryBusy => roadWork != null || sceneryWork != null;

    private void CancelStreaming()
    {
        (roadWork as IDisposable)?.Dispose(); (sceneryWork as IDisposable)?.Dispose();
        (cacheWork as IDisposable)?.Dispose(); (releaseWork as IDisposable)?.Dispose();
        roadWork = sceneryWork = cacheWork = releaseWork = null;
        retiredGeometry.Clear();
        streamingCenter = InvalidCenter;
    }
}
