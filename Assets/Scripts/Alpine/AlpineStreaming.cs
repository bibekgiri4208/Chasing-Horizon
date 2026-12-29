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
    private readonly HashSet<int> forestRidges = new HashSet<int>();
    public double LastStreamingMilliseconds { get; private set; }
    public double MaxStreamingStepMilliseconds { get; private set; }
    public int StreamingMeshPoolMisses { get; private set; }
    private string streamingOperation;
    private long streamingSliceDeadline;
    private bool StreamingSliceExpired => Stopwatch.GetTimestamp() >= streamingSliceDeadline;
    public string SlowestStreamingOperation { get; private set; }
    private readonly Dictionary<string, StreamingTiming> streamingTimings = new Dictionary<string, StreamingTiming>();
    private struct StreamingTiming
    {
        public int count, spikes, collectionSpikes;
        public double total, maximum;
    }
    public string StreamingTimingReport()
    {
        var report = new System.Text.StringBuilder();
        foreach (var item in streamingTimings)
            report.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}: {1} steps, total {2:F3}ms, max {3:F3}ms, {4} steps over 3ms ({5} crossed a GC collection).",
                item.Key, item.Value.count, item.Value.total, item.Value.maximum, item.Value.spikes,item.Value.collectionSpikes));
        report.AppendLine("Largest step: "+MaxStreamingStepMilliseconds.ToString("F3")+"ms / "+SlowestStreamingOperation);
        report.AppendLine("Pending: road="+(roadWork?.GetType().Name??"none")+
            ", scenery="+(sceneryWork?.GetType().Name??"none")+
            ", coverage="+nextRoadDistance.ToString("F0")+"/"+requiredRoadEnd.ToString("F0")+
            ", progress="+progress.ToString("F0"));
        return report.ToString();
    }

    // Used by validation after an artificial teleport. Normal driving never
    // waits: the road and terrain are generated far outside the visible area.
    public bool StreamingReady
    {
        get
        {
            if (path == null || !generated || roadWork != null || sceneryWork != null) return false;
            if (tougeDownhill) return tiles.Count == 28 && ridges.Count == TougeBackdropBands;
            Vector3 focus = Application.isPlaying && driver ? driver.Body.position : Vector3.zero;
            return !RoadNeeded() && !MissingTile(SceneryCenter(focus), out _) &&
                !MissingRidge(focus, out _) && !MissingForest(focus, out _);
        }
    }

    private AlpineMesh RentMesh(Vector2 offset = default)
    {
        AlpineMesh mesh;
        if(meshBuilders.Count>0)mesh=meshBuilders.Pop();
        else { mesh=new AlpineMesh();StreamingMeshPoolMisses++; }
        mesh.Reuse(offset);
        return mesh;
    }

    private void ReturnMesh(AlpineMesh mesh) { mesh.Reuse(default); meshBuilders.Push(mesh); }

    private void WarmStreaming()
    {
        // Road work rents 11 builders and an overlapping tile rents another 7.
        // A 16-builder pool allocated cold buffers during gameplay. Keep a
        // bounded 20-builder pool, with common geometry/UV1 streams prewarmed.
        foreach (var mesh in meshBuilders) mesh.Reserve(65536,true);
        while (meshBuilders.Count < 20)
        {
            var mesh = new AlpineMesh();
            mesh.Reserve(65536,true);
            meshBuilders.Push(mesh);
        }
        var ordered=new List<AlpineMesh>(meshBuilders);
        ordered.Sort((a,b)=>a.VertexCapacity.CompareTo(b.VertexCapacity));
        meshBuilders.Clear();
        foreach(var mesh in ordered)meshBuilders.Push(mesh);
        while (indexBuckets.Count < 64) indexBuckets.Push(new List<int>(64));
        // Reserve the retained tile grid while loading. Growing these tables
        // on the first drive otherwise copies the whole field in one tick.
        int width = (2 * sceneryRadius + 3) * TerrainResolution + 3;
        gradingHeights.EnsureCapacity(width * width);
        gradingVertices.EnsureCapacity(width * width);
        MaxStreamingStepMilliseconds = LastStreamingMilliseconds = 0;
        SlowestStreamingOperation = null;
        streamingTimings.Clear();
        StreamingMeshPoolMisses=0;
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
        // The old ascending order started four kilometres behind the camera.
        // Complete nearby scenery before spending the budget on distant bands.
        for (int ring = 0; ring <= Math.Max(RidgeBehind, RidgeAhead); ring++)
        {
            if (ring <= RidgeAhead && !ridges.ContainsKey(band + ring)) { key = band + ring; return true; }
            if (ring > 0 && ring <= RidgeBehind && !ridges.ContainsKey(band - ring)) { key = band - ring; return true; }
        }
        key = 0;
        return false;
    }

    private bool MissingForest(Vector3 p, out int key)
    {
        if (UnifiedForestEnabled)
        {
            int band = (int)Math.Floor((p.z + originZ) / 512);
            for (int ring = 0; ring <= Math.Max(RidgeBehind, RidgeAhead); ring++)
            {
                if (ring <= RidgeAhead && ridges.ContainsKey(band + ring) && !forestRidges.Contains(band + ring))
                { key = band + ring; return true; }
                if (ring > 0 && ring <= RidgeBehind && ridges.ContainsKey(band - ring) && !forestRidges.Contains(band - ring))
                { key = band - ring; return true; }
            }
        }
        key = 0;
        return false;
    }

    private bool RoadNeeded() => path.Samples[path.Samples.Count - 1].distance > nextRoadDistance + .01 &&
        nextRoadDistance < requiredRoadEnd;

    private void Retire(GameObject root)
    {
        if (!root) return;
        root.SetActive(false);
        UnregisterSurfaceContacts(root);
        // Spawn assets are shared. Destroy the instance, never the prefab's
        // meshes. Streamed replacements use the usual incremental release.
        if (bakedSpawn && root.transform.parent == bakedSpawn.transform)
        {
            Destroy(root);
            return;
        }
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
            if (ridge.Key < band - RidgeBehind - 1 || ridge.Key > band + RidgeAhead + 1) retiredRidges.Add(ridge.Key);
        foreach (int key in retiredRidges) { Retire(ridges[key]); ridges.Remove(key); forestRidges.Remove(key); }
    }

    private IEnumerator StartRoadWork()
    {
        int first = 0;
        var samples = path.Samples;
        while (first < samples.Count && samples[first].distance < nextRoadDistance - .01) first++;
        int last = first;
        while (last + 1 < samples.Count && samples[last].distance - samples[first].distance < 110f) last++;
        return BuildRoadChunkSteps(first, last, chunk =>
        {
            roads.Add(chunk);
            nextRoadDistance = chunk.end;
        }, true);
    }

    private IEnumerator StartTileWork(Vector2Int key) => BuildMeadowSteps(key, root =>
    {
        var current = SceneryCenter(Application.isPlaying && driver ? driver.Body.position : Vector3.zero);
        if (Mathf.Abs(key.x - current.x) > sceneryRadius + 1 || Mathf.Abs(key.y - current.y) > sceneryRadius + 1)
            Retire(root);
        else tiles.Add(key, root);
    }, true);

    private IEnumerator StartRidgeWork(int band) => BuildRidgeSteps(band, root => ridges.Add(band, root), false);

    private IEnumerator StartForestWork(int band)
    {
        var root = ridges[band];
        var work = BuildRidgeForestSteps(band, root.transform);
        try
        {
            // The car can leave this band while its trees are being prepared.
            // Never resume placement into an inactive/retired hierarchy.
            while (root && root.activeSelf && work.MoveNext()) yield return work.Current;
        }
        finally { (work as IDisposable)?.Dispose(); }
        if (root && root.activeSelf && ridges.TryGetValue(band, out var current) && current == root)
            forestRidges.Add(band);
    }

    private IEnumerator StartSceneryWork(Vector3 p)
    {
        if (MissingTile(SceneryCenter(p), out var key)) return StartTileWork(key);
        bool ridgeNeeded = MissingRidge(p, out int ridgeBand);
        bool forestNeeded = MissingForest(p, out int forestBand);
        int focusBand = (int)Math.Floor((p.z + originZ) / 512);
        // Populate the already-visible startup bands before spending seconds
        // preparing terrain several kilometres away.
        if (forestNeeded && (!ridgeNeeded ||
            Math.Abs(forestBand - focusBand) <= Math.Abs(ridgeBand - focusBand)))
            return StartForestWork(forestBand);
        return ridgeNeeded ? StartRidgeWork(ridgeBand) : null;
    }

    private void ServiceStreaming(Vector3 p, long frameStart, bool geometryFence)
    {
        AlpineMesh.StreamingUploadsRemaining=1;
        try { ServiceStreamingBudgeted(p,frameStart,geometryFence); }
        finally { AlpineMesh.StreamingUploadsRemaining=-1; }
    }

    private void ServiceStreamingBudgeted(Vector3 p,long frameStart,bool geometryFence)
    {
        double deadline = streamingBudgetMilliseconds * Stopwatch.Frequency / 1000.0;
        // Always make a little disposal progress, even while terrain generation
        // has a backlog. Otherwise inactive meshes can accumulate during driving.
        if (releaseWork == null && retiredGeometry.Count > 0) releaseWork = AlpineMesh.ReleaseSteps(retiredGeometry.Dequeue());
        if (releaseWork != null) Step(ref releaseWork, "Retirement");
        for (int steps = 0; steps < 256 && Stopwatch.GetTimestamp() - frameStart < deadline; steps++)
        {
            // A large terrain cut can span many frames. While it holds up a
            // trim/rebase, keep enough road for a fast approach. Maintenance
            // still runs only when both generators have finished their meshes.
            if (roadWork == null && RoadNeeded() &&
                (!geometryFence || (sceneryWork != null && nextRoadDistance - progress < 550)))
                roadWork = StartRoadWork();
            if (roadWork != null && Step(ref roadWork, "Road geometry")) continue;
            if (sceneryWork == null && !geometryFence)
                sceneryWork = StartSceneryWork(p);
            if (sceneryWork != null && Step(ref sceneryWork, "Scenery geometry")) continue;
            if (releaseWork == null && retiredGeometry.Count > 0) releaseWork = AlpineMesh.ReleaseSteps(retiredGeometry.Dequeue());
            if (releaseWork != null) { Step(ref releaseWork, "Retirement"); continue; }
            if (cacheWork == null && lastGradingCenter != SceneryCenter(p)) cacheWork = PruneGradingSteps(SceneryCenter(p));
            if (cacheWork != null) { Step(ref cacheWork, "Grading cache"); continue; }
            break;
        }
    }

    private bool Step(ref IEnumerator work, string category)
    {
        streamingOperation = category;
        AlpineMesh.StreamingOperation = null;
        AlpineMesh.StreamingMeshName = null;
        long start = Stopwatch.GetTimestamp();
        int collections=GC.CollectionCount(0);
        streamingSliceDeadline = start + Stopwatch.Frequency / 2000; // 0.5 ms cooperative slice.
        if (!work.MoveNext()) { (work as IDisposable)?.Dispose(); work = null; }
        double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        string operation = AlpineMesh.StreamingOperation ?? streamingOperation;
        streamingTimings.TryGetValue(operation, out var timing);
        timing.count++; timing.total += ms; timing.maximum = Math.Max(timing.maximum, ms);
        if (ms > 3) timing.spikes++;
        bool collected=GC.CollectionCount(0)!=collections;
        if(ms>3&&collected)timing.collectionSpikes++;
        streamingTimings[operation] = timing;
        if (ms > MaxStreamingStepMilliseconds)
        {
            MaxStreamingStepMilliseconds = ms;
            SlowestStreamingOperation = operation + (AlpineMesh.StreamingMeshName == null ? "" : " / " + AlpineMesh.StreamingMeshName)+
                (collected?" / GC collection":"");
        }
        return work == null || (work.Current != AlpineMesh.WaitingForCollider &&
            work.Current != AlpineMesh.WaitingForUpload);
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
