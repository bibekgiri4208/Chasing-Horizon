using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways, DefaultExecutionOrder(-80), DisallowMultipleComponent]
public sealed partial class AlpineEndlessRoad : MonoBehaviour
{
    [Header("Course")]
    public int seed = 61423;
    [Range(2.1f, 4.5f)] public float roadHalfWidth = 2.4f;
    [Min(800f)] public float roadAhead = 1800f;
    [Min(250f)] public float roadBehind = 380f;
    public ArcadeCarController driver;
    [Header("Alpine palette")]
    public Material surfaceMaterial;
    public Material asphaltMaterial;
    public Material paintMaterial;
    public Material meadowMaterial;
    public Material mountainMaterial;
    public Material foliageMaterial;
    public Material inkMaterial;
    public Material propMaterial;
    public Material grassMaterial;
    [Header("Scenery")]
    [Range(2, 5)] public int sceneryRadius = 4;
    [Range(8, 128)] public int pinesPerTile = 42;
    [Range(40, 1200)] public int grassPerTile = 900;
    [Range(8, 64)] public int stonesPerTile = 26;
    [SerializeField, HideInInspector] private int layoutRevision;

    private const float TileSize = 128f;
    // Distant height meshes must know the same deterministic road grading as
    // detailed tiles. This retains samples only, not extra rendered road chunks.
    private const float LandscapeRoadAhead = 12800f;
    private const float SearchCell = 32f;
    private Transform generated;
    private AlpineRoadPath path;
    private readonly List<RoadChunk> roads = new List<RoadChunk>();
    private readonly Dictionary<Vector2Int, GameObject> tiles = new Dictionary<Vector2Int, GameObject>();
    private readonly Dictionary<int, GameObject> ridges = new Dictionary<int, GameObject>();
    private readonly Dictionary<Vector2Int, List<int>> roadIndex = new Dictionary<Vector2Int, List<int>>();
    // Grading, road cuts, recovery and the road mesh all query the same
    // subdivided spline. Cache locally, bounded independently of drive length.
    private const int CachedSpans = 1024;
    private const int SpanStride = AlpineRoadPath.SurfaceSubdivisions + 1;
    private readonly int[] spanKeys = new int[CachedSpans];
    private readonly AlpineRoadPath.Sample[] spanSamples = new AlpineRoadPath.Sample[CachedSpans * SpanStride];
    private Vector2Int coverageCenter;
    private int coverageRadius = -1;
    private double coverageStart, coverageEnd;
    private double progress, nextRoadDistance;
    private double requiredRoadEnd, requiredRoadStart;
    private Bounds roadCoverageBounds;
    private double originX, originZ;
    private bool started;
    private bool startupHoldingDriver, startupDriverEnabled, startupDriverKinematic;
    private IEnumerator startupWork;
    private int recoverySample;
    // Old authored scenes remain usable if a specialized material is unassigned.
    private Material MeadowMaterial => meadowMaterial ? meadowMaterial : surfaceMaterial;
    private Material MountainMaterial => mountainMaterial ? mountainMaterial : surfaceMaterial;
    private Material FoliageMaterial => foliageMaterial ? foliageMaterial : surfaceMaterial;
    private Material InkMaterial => inkMaterial ? inkMaterial : surfaceMaterial;
    private Material PropMaterial => propMaterial ? propMaterial : surfaceMaterial;
    private Material GrassMaterial => grassMaterial ? grassMaterial : surfaceMaterial;

    private sealed class RoadChunk
    {
        public GameObject root;
        public double end;
        public Bounds localBounds;
        public MeshRenderer[] surfaces;
        private bool outsideWindow;

        public void UpdateVisibility(Vector4 window)
        {
            // The shader clips the whole ribbon outside complete terrain
            // rings. Skip those draws, but preserve off-camera shadow casters.
            Bounds b = localBounds;
            b.center += root.transform.position;
            bool outside = b.max.x < window.x || b.min.x > window.z ||
                           b.max.z < window.y || b.min.z > window.w;
            if (outside == outsideWindow) return;
            outsideWindow = outside;
            foreach (var part in surfaces)
            {
                if (!part || part.TryGetComponent<AlpineRoadsidePost>(out _)) continue;
                if (part.shadowCastingMode == ShadowCastingMode.Off)
                    part.forceRenderingOff = outside;
                else
                    part.shadowCastingMode = outside ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            }
        }
    }

    public double DistanceTravelled => progress;
    public int LiveRoadChunks => roads.Count;
    public int LiveSceneryTiles => tiles.Count;
    public int LiveSamples => path == null ? 0 : path.Samples.Count;
    public int OriginShifts { get; private set; }
    public bool StartupReady => started;
    private float startupProgress, fallbackStart;
    public float StartupProgress
    {
        get => startupProgress;
        private set => startupProgress = Mathf.Lerp(fallbackStart, 1f, value);
    }
    public string StartupStage { get; private set; } = "Preparing route";

    // Keep procedural air stationary across floating-origin shifts, without
    // eventually losing noise precision on very long drives.
    public Vector3 AtmosphereOrigin(float period) => new Vector3((float)(originX % period), 0, (float)(originZ % period));

    private void OnEnable()
    {
#if UNITY_EDITOR
        if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode &&
            surfaceMaterial && asphaltMaterial && paintMaterial) Initialize(false);
        UnityEditor.EditorApplication.update += UpdatePreview;
#endif
    }

    private IEnumerator Start()
    {
        if (!Application.isPlaying) yield break;
        // Garage selection has already enabled exactly one controller in Awake.
        var chase = Camera.main ? Camera.main.GetComponent<RacingChaseCamera>() : null;
        if (chase && chase.Target && chase.Target.isActiveAndEnabled) driver = chase.Target;
        else driver = FindAnyObjectByType<ArcadeCarController>();
        EnableSurfaceContacts();
        if (driver)
        {
            startupDriverEnabled = driver.enabled;
            startupDriverKinematic = driver.Body.isKinematic;
            startupHoldingDriver = true;
            driver.enabled = false;
            driver.Body.isKinematic = true;
        }
        var work = InitializeSteps(false, true);
        startupWork = work;
        try
        {
            bool pending = true;
            while (pending)
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                // Loading can use more CPU than driving, while still yielding
                // to render the real progress and service input every frame.
                long deadline = start + System.Diagnostics.Stopwatch.Frequency / 80;
                AlpineMesh.StreamingUploadsRemaining = 12;
                try
                {
                    do
                    {
                        streamingSliceDeadline = System.Diagnostics.Stopwatch.GetTimestamp() +
                            System.Diagnostics.Stopwatch.Frequency / 2000;
                        pending = work.MoveNext();
                        if (!pending || work.Current is ResourceRequest || work.Current == AlpineMesh.WaitingForCollider ||
                            work.Current == AlpineMesh.WaitingForUpload) break;
                    } while (System.Diagnostics.Stopwatch.GetTimestamp() < deadline);
                }
                finally { AlpineMesh.StreamingUploadsRemaining = -1; }
                if (pending) yield return null;
            }
        }
        finally
        {
            startupWork = null;
            (work as IDisposable)?.Dispose();
            RestoreStartupDriver();
        }
        if (driver && path != null)
        {
            // Also fixes an already-open prototype scene whose car still has
            // the old flat-road spawn after scripts have been refreshed.
            int spawn = 0;
            while (spawn + 1 < path.Samples.Count && path.Samples[spawn].distance < 7) spawn++;
            var sample = path.Samples[spawn];
            driver.SetRecoveryPose(sample.position, Quaternion.LookRotation(sample.forward));
            driver.ResetCar();
        }
        started = path != null;
        StartupProgress = started ? 1f : 0f;
    }

    private void RestoreStartupDriver()
    {
        if (!startupHoldingDriver) return;
        startupHoldingDriver = false;
        if (!driver) return;
        driver.Body.isKinematic = startupDriverKinematic;
        driver.enabled = startupDriverEnabled;
    }

    private void CancelStartup()
    {
        StopAllCoroutines();
        (startupWork as IDisposable)?.Dispose();
        startupWork = null;
        RestoreStartupDriver();
    }

    [ContextMenu("Rebuild Alpine Preview")]
    public void Rebuild()
    {
        bool resume = started || startupHoldingDriver;
        CancelStartup();
        Initialize(true);
        started = Application.isPlaying && resume && path != null;
    }

    private void Initialize(bool completePreview) => Drain(InitializeSteps(completePreview, false));

    private IEnumerator InitializeSteps(bool completePreview, bool background)
    {
        Clear();
        if (layoutRevision < 4)
        {
            roadHalfWidth = 2.4f;
            layoutRevision = 4;
        }
        fallbackStart = 0;
        StartupProgress = 0;
        StartupStage = "Preparing route";
        if (!surfaceMaterial || !asphaltMaterial || !paintMaterial) yield break;
        originX = originZ = progress = nextRoadDistance = 0;
        publishedWindow = default;
        OriginShifts = 0;
        path = new AlpineRoadPath(seed, downhill: tougeDownhill);
        path.EnsureAhead(Mathf.Max(roadAhead+1600f,LandscapeRoadAhead));
        Reindex();
        // Include every road cut in the initial 3x3 tiles, even if a bend
        // doubles back. TickStreaming restores the full driving window.
        UpdateRoadCoverage(Vector3.zero, spawnOnly: background && !tougeDownhill);
        var request = background ? Resources.LoadAsync<GameObject>(
            tougeDownhill ? TrackGeometryBake.Downhill : TrackGeometryBake.Endless) : null;
        if (request != null && tougeDownhill)
        {
            StartupStage = "Loading mountain pass";
            while (!request.isDone)
            {
                StartupProgress = .60f * request.progress;
                yield return request;
            }
            if (request.asset is GameObject prefab && prefab.TryGetComponent<TrackGeometryBake>(out var bake) && bake.Matches(this))
            {
                foreach (var step in Steps(LoadBakedTouge(bake))) yield return step;
                yield break;
            }
            // A stale cache can finish loading before we discover a changed
            // layout. Give regeneration the remaining range without rewinding.
            fallbackStart = StartupProgress;
        }
        generated = new GameObject(tougeDownhill ? "Touge Downhill - Geometry" :
            "Alpine - Streamed Geometry").transform;
        generated.SetParent(transform, false);
        // Preview is reconstructed on scene load; never serialize transient meshes.
        generated.gameObject.hideFlags = HideFlags.DontSave;
        if (tougeDownhill) BeginTougeArt();
        StartupProgress = .05f;
        StartupStage = "Building road";
        yield return null;
        foreach (var step in Steps(GenerateRoadSteps(background))) yield return step;
        StartupStage = "Preparing terrain";
        if (request != null && !tougeDownhill)
        {
            // The terrain read runs concurrently with live road generation.
            while (!request.isDone)
            {
                StartupProgress = .50f + .24f * request.progress;
                yield return request;
            }
            if (request.asset is GameObject prefab && prefab.TryGetComponent<TrackGeometryBake>(out var bake) && bake.Matches(this))
                foreach (var step in Steps(LoadBakedSpawn(bake))) yield return step;
            else fallbackStart = Mathf.InverseLerp(.50f, 1, StartupProgress);
        }
        if (tougeDownhill)
        {
            StartupStage = "Fitting guardrails";
            foreach (var step in Steps(BuildTougeFurnitureSteps(background))) yield return step;
            StartupProgress = .26f;
            StartupStage = "Preparing terrain";
            // A finite track can prepare its entire narrow terrain corridor and
            // complete panorama before releasing the car. Lower switchbacks
            // must not disappear behind the endless map's moving LOD window.
            for (int z = -1; z <= 5; z++)
                for (int x = -2; x <= 1; x++)
                {
                    var key = new Vector2Int(x, z);
                    foreach (var step in Steps(BuildMeadowSteps(key, root => tiles.Add(key, root), background)))
                        yield return step;
                    StartupProgress = .26f + .22f * tiles.Count / 28;
                }
            StartupStage = "Building lake panorama";
            for (int band = -2; band < TougeBackdropBands - 2; band++)
            {
                int key = band;
                foreach (var step in Steps(BuildRidgeSteps(key, root => ridges.Add(key, root)))) yield return step;
                StartupProgress = .48f + .12f * ridges.Count / TougeBackdropBands;
            }
            BuildTougeHillBillboards();
            StartupStage = "Preparing finish area";
            foreach (var step in Steps(BuildTougeFinishPaddockSteps(background))) yield return step;
            StartupProgress = .64f;
            StartupStage = "Building hillside";
            foreach (var step in Steps(BuildHillsideSteps())) yield return step;
            StartupProgress = .70f;
            StartupStage = "Placing forest";
            foreach (var step in Steps(BuildTougeVisibleForestSteps())) yield return step;
            StartupProgress = .78f;
            StartupStage = "Planting roadside";
            foreach (var step in Steps(BuildTougeVergeVegetationSteps())) yield return step;
            StartupProgress = .90f;
        }
        else if (completePreview) UpdateScenery(Vector3.zero, int.MaxValue);
        else if (!bakedSpawn)
        {
            // Keep a complete collision/visual neighbourhood at spawn, but do
            // not block scene activation on 81 tiles and 340 forest patches.
            var center = SceneryCenter(Vector3.zero);
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    var key = center + new Vector2Int(x, z);
                    foreach (var step in Steps(BuildMeadowSteps(key, root => tiles.Add(key, root), background)))
                        yield return step;
                    StartupProgress = .50f + .20f * tiles.Count / 9f;
                }
            // Visible valley ground and skyline are ready on the first frame.
            // Tree placement is independent and can follow under the budget.
            StartupStage = "Building mountain panorama";
            for (int band = -1; band <= 1; band++)
            {
                int key = band;
                foreach (var step in Steps(BuildRidgeSteps(key, root => ridges.Add(key, root), false)))
                    yield return step;
                StartupProgress = .70f + .26f * ridges.Count / 3f;
            }
        }
        waterWindow = Vector2Int.zero;
        waterWindowRadius = completePreview ? sceneryRadius : 1;
        PublishWaterWindow();
        if (tougeDownhill)
        {
            StartupStage = "Shading terrain";
            foreach (var step in Steps(FinishTougeArtSteps())) yield return step;
        }
        else
        {
            WarmStreaming();
            // A baked spawn bypasses the meadow generator entirely. Start its
            // first real tile here so Mono compiles the iterator during loading,
            // then resume the same work under the driving budget.
            if (bakedSpawn && MissingTile(waterWindow, out var next))
            {
                sceneryWork = StartTileWork(next);
                if (!sceneryWork.MoveNext()) sceneryWork = null;
                yield return null;
            }
        }
        StartupStage = "Positioning car";
        recoverySample = 0;
        StartupProgress = 1f;
    }

#if UNITY_EDITOR
    private void UpdatePreview()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode ||
            !this || !isActiveAndEnabled || path == null || !generated || StreamingReady) return;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        int ready = roads.Count + tiles.Count + ridges.Count + forestRidges.Count;
        ServiceStreaming(Vector3.zero, start, false);
        PublishWaterWindow();
        if (ready != roads.Count + tiles.Count + ridges.Count + forestRidges.Count)
            UnityEditor.SceneView.RepaintAll();
    }
#endif

    private void Update()
    {
        if (!Application.isPlaying || !started || !driver || path == null || Time.timeScale <= 0f) return;
        long frameStart = System.Diagnostics.Stopwatch.GetTimestamp();
        using (StreamingMarker.Auto()) TickStreaming(frameStart);
        PublishWaterWindow();
        LastStreamingMilliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - frameStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    private void TickStreaming(long frameStart)
    {
        // Physics owns the driving pose. An interpolated Transform can briefly
        // retain a pre-rebase position and must not retire road kilometres ahead.
        Vector3 p = driver.Body.position;
        int nearest = Nearest(p, out float lateral, out Vector3 point);
        if (tougeDownhill && InTougePaddock(p, 2) && p.y > tougePaddockOrigin.y - 3)
        {
            driver.SetRecoveryPose(tougePaddockOrigin + tougePaddockRotation * new Vector3(0, .13f, 8),
                tougePaddockRotation);
            return;
        }
        progress = path.Samples[nearest].distance;
        recoverySample = Mathf.Max(0, nearest - 3);
        AlpineRoadPath.Sample recovery = path.Samples[recoverySample];
        driver.SetRecoveryPose(recovery.position, Quaternion.LookRotation(recovery.forward));
        if (p.y < point.y - 12f || lateral > 100f)
        {
            driver.ResetCar();
            p = driver.Body.position;
        }
        if (tougeDownhill) return; // Fixed geometry, panorama and LOD batches.

        int previousCount = path.Samples.Count;
        path.EnsureAhead(progress+Mathf.Max(roadAhead+1600f,LandscapeRoadAhead));
        if (path.Samples.Count != previousCount) Reindex();
        UpdateRoadCoverage(p);
        for (int i = roads.Count - 1; i >= 0; i--)
        {
            if (tougeDownhill) break;
            if (roads[i].end >= progress - roadBehind) continue;
            Bounds bounds=roads[i].localBounds;
            bounds.center+=roads[i].root.transform.position;
            if(bounds.min.x<=roadCoverageBounds.max.x && bounds.max.x>=roadCoverageBounds.min.x &&
                bounds.min.z<=roadCoverageBounds.max.z && bounds.max.z>=roadCoverageBounds.min.z) continue;
            Retire(roads[i].root);
            roads.RemoveAt(i);
        }
        // Terrain grading needs the road under the entire retained scenery
        // window, not only the shorter window of rendered asphalt chunks.
        float gradingBehind = Mathf.Max(roadBehind, (sceneryRadius + 2) * TileSize * 2.6f);
        double keepFrom=Math.Min(progress-gradingBehind,requiredRoadStart-120);
        bool trim = !tougeDownhill && path.Samples.Count > 0 && path.Samples[0].distance < keepFrom - 100f;
        bool rebase = !tougeDownhill && new Vector2(p.x, p.z).sqrMagnitude > 1600f * 1600f;
        RetireScenery(p);
        // A coordinate/index change cannot interrupt a partially generated mesh.
        // Finish existing work, then perform maintenance before starting another.
        if ((trim || rebase) && !GeometryBusy)
        {
            // Maintenance gets its own frame rather than being added after a
            // full frame's generation/upload budget.
            if (trim)
            {
                path.TrimBefore(keepFrom - 15f);
                Reindex();
            }
            if (rebase) Rebase(p);
            return;
        }
        ServiceStreaming(p, frameStart, trim || rebase);
    }

    private void Reindex()
    {
        // A trim renumbers spans, a rebase moves them, and appending changes
        // the smoothing kernel at the old end of the path.
        Array.Clear(spanKeys, 0, spanKeys.Length);
        coverageRadius = -1;
        foreach (var list in roadIndex.Values) { list.Clear(); indexBuckets.Push(list); }
        roadIndex.Clear();
        for (int i = 0; i < path.Samples.Count - 1; i++)
        {
            Vector3 p = path.Samples[i].position;
            var key = new Vector2Int(Mathf.FloorToInt(p.x / SearchCell), Mathf.FloorToInt(p.z / SearchCell));
            if (!roadIndex.TryGetValue(key, out var list))
                roadIndex[key] = list = indexBuckets.Count > 0 ? indexBuckets.Pop() : new List<int>(64);
            list.Add(i);
        }
    }

    private AlpineRoadPath.Sample RoadSample(int segment, int part)
    {
        int slot = segment % CachedSpans;
        int start = slot * SpanStride;
        if (spanKeys[slot] != segment + 1)
        {
            for (int j = 0; j < SpanStride; j++)
                spanSamples[start + j] = path.SmoothSample(segment, j / (float)AlpineRoadPath.SurfaceSubdivisions);
            spanKeys[slot] = segment + 1;
        }
        return spanSamples[start + part];
    }

    private int Nearest(Vector3 p, out float lateral, out Vector3 point, bool fallback = true)
    {
        var key = new Vector2Int(Mathf.FloorToInt(p.x / SearchCell), Mathf.FloorToInt(p.z / SearchCell));
        float best = float.MaxValue;
        float searchRadiusSq = float.MaxValue;
        Vector3 foundPoint = p;
        int found = 0;
        for (int x = -2; x <= 2; x++)
            for (int z = -2; z <= 2; z++)
            {
                if (!roadIndex.TryGetValue(key + new Vector2Int(x, z), out var list)) continue;
                foreach (int i in list) Test(i);
            }
        if (fallback && best == float.MaxValue)
            for (int i = 0; i < path.Samples.Count - 1; i++) Test(i);
        if (best < 80f * 80f)
        {
            // Refine against the same tessellated spline ribbon used by the
            // renderer/collider. Chords only select the candidate efficiently.
            int candidate = found;
            best = float.MaxValue;
            for (int i = Mathf.Max(0, candidate - 1); i <= Mathf.Min(path.Samples.Count - 2, candidate + 1); i++)
            {
                var a = RoadSample(i, 0);
                for (int part = 1; part <= AlpineRoadPath.SurfaceSubdivisions; part++)
                {
                    var b = RoadSample(i, part);
                    TestSpan(i, a.position, b.position);
                    a = b;
                }
            }
        }
        point = foundPoint;
        lateral = Mathf.Sqrt(best);
        return found;

        void Test(int i)
        {
            // Buckets include several switchbacks. A chord starts at most
            // one resampling step plus the final (< .5 m) remainder away
            // from its closest point. Reject only provably farther chords.
            Vector3 a = path.Samples[i].position;
            float dx = a.x - p.x, dz = a.z - p.z;
            if (dx * dx + dz * dz > searchRadiusSq) return;
            float previous = best;
            TestSpan(i, a, path.Samples[i + 1].position);
            if (best < previous)
            {
                float reach = Mathf.Sqrt(best) + AlpineRoadPath.Step + 1;
                searchRadiusSq = reach * reach;
            }
        }

        void TestSpan(int i, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            Vector2 delta = new Vector2(p.x - a.x, p.z - a.z);
            float t = Mathf.Clamp01(Vector2.Dot(delta, new Vector2(ab.x, ab.z)) /
                Mathf.Max(.0001f, ab.x * ab.x + ab.z * ab.z));
            Vector3 q = a + ab * t;
            float d = (new Vector2(q.x - p.x, q.z - p.z)).sqrMagnitude;
            if (d >= best) return;
            best = d; found = i; foundPoint = q;
        }
    }

    private IEnumerator GenerateRoadSteps(bool background)
    {
        var samples = path.Samples;
        int first = 0;
        while (first < samples.Count && samples[first].distance < nextRoadDistance - .01) first++;
        while (first + 1 < samples.Count && samples[first].distance < requiredRoadEnd)
        {
            int last = first;
            while (last + 1 < samples.Count && samples[last].distance - samples[first].distance < 110f) last++;
            if (last == first) break;
            foreach (var step in Steps(BuildRoadChunkSteps(first, last, roads.Add, background))) yield return step;
            nextRoadDistance = samples[last].distance;
            ReportRoadProgress(nextRoadDistance);
            first = last;
        }
    }

    private void ReportRoadProgress(double distance)
    {
        float share = tougeDownhill ? .15f : .45f;
        StartupProgress = .05f + share * Mathf.Clamp01((float)(distance / requiredRoadEnd));
    }

    // Terrain removes the FULL known road ribbon, not just roadBehind metres.
    // Cover every cut in retained tiles before allowing its asphalt to retire.
    private void UpdateRoadCoverage(Vector3 focus, bool spawnOnly = false)
    {
        var center=SceneryCenter(focus);
        int radius = spawnOnly ? 1 : sceneryRadius + 1;
        if (coverageRadius != radius || coverageCenter != center)
            CacheRoadCoverage(center, radius);
        requiredRoadStart = Math.Min(progress, coverageStart);
        requiredRoadEnd = Math.Max(progress + (spawnOnly ? 440f : roadAhead), coverageEnd);
        // All lower switchbacks are visible from the summit.
        if (tougeDownhill) { requiredRoadStart = 0; requiredRoadEnd = path.Length; }
    }

    private void CacheRoadCoverage(Vector2Int center, int radius)
    {
        coverageRadius = radius;
        coverageCenter = center;
        float minX=(float)((center.x-radius)*TileSize-originX);
        float maxX=(float)((center.x+radius+1)*TileSize-originX);
        float minZ=(float)((center.y-radius)*TileSize-originZ);
        float maxZ=(float)((center.y+radius+1)*TileSize-originZ);
        roadCoverageBounds=new Bounds(new Vector3((minX+maxX)*.5f,0,(minZ+maxZ)*.5f),
            new Vector3(maxX-minX,1,maxZ-minZ));
        coverageStart = double.PositiveInfinity;
        coverageEnd = double.NegativeInfinity;
        foreach(var sample in path.Samples)
        {
            var p=sample.position;
            if(p.x<minX-8 || p.x>maxX+8 || p.z<minZ-8 || p.z>maxZ+8) continue;
            coverageStart=Math.Min(coverageStart,sample.distance);
            coverageEnd=Math.Max(coverageEnd,sample.distance+AlpineRoadPath.Step*2);
        }
    }

    private RoadChunk RoadRecord(GameObject root, int first, int last, MeshRenderer[] surfaces)
    {
        var bounds=new Bounds(path.Samples[first].position-root.transform.position,Vector3.zero);
        for(int i=first+1;i<=last;i++) bounds.Encapsulate(path.Samples[i].position-root.transform.position);
        bounds.Expand(12);
        var chunk = new RoadChunk {root=root,end=path.Samples[last].distance,localBounds=bounds};
        if (!tougeDownhill)
        {
            chunk.surfaces = surfaces;
            foreach (var part in chunk.surfaces)
            {
                Bounds local = part.bounds;
                local.center -= root.transform.position;
                chunk.localBounds.Encapsulate(local);
            }
            chunk.UpdateVisibility(DetailWindow);
        }
        return chunk;
    }

    private void Rebase(Vector3 p)
    {
        Vector3 offset = new Vector3(Mathf.Round(p.x / TileSize) * TileSize, 0f, Mathf.Round(p.z / TileSize) * TileSize);
        foreach (Transform child in generated) child.position -= offset;
        originX += offset.x; originZ += offset.z;
        publishedWindow = default;
        path.Shift(offset);
        Reindex();
        driver.ShiftWorldOrigin(offset);
        Physics.SyncTransforms();
        OriginShifts++;
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= UpdatePreview;
#endif
        CancelStartup();
        started = false; DisableSurfaceContacts(); Clear();
    }

    private void Clear()
    {
        CancelStreaming();
        if (tougeDownhill && TryGetComponent<WeatherManager>(out var weather)) weather.ClearLamps();
        surfaceContactNormals.Clear();
        System.Threading.Interlocked.Exchange(ref correctedSurfaceEdges, 0);
        ClearWoodsmoke();
        if (bakedTouge)
        {
            // Shared prefab meshes live across retries; only the animated
            // spectator mesh belongs to this instance.
            if (bakedArms) Destroy(bakedArms);
            Destroy(bakedTouge.gameObject);
            bakedTouge = null;
        }
        else if (generated) AlpineMesh.Release(generated.gameObject, borrowedTreeMeshes, bakedSpawn);
        bakedSpawn = null;
        borrowedTreeMeshes.Clear();
        tougeCellFloors = null;
        if (tougeOccluders)
        {
            if (Application.isPlaying) Destroy(tougeOccluders); else DestroyImmediate(tougeOccluders);
            tougeOccluders = null;
        }
        if (distantMapleQuad)
        {
            if (Application.isPlaying) Destroy(distantMapleQuad); else DestroyImmediate(distantMapleQuad);
            distantMapleQuad = null;
        }
        ClearTougeRailPhysics();
        ClearRoadsideProps();
        generated = null; path = null;
        roads.Clear(); tiles.Clear(); ridges.Clear(); forestRidges.Clear(); roadIndex.Clear();
        ClearGradingCache();
        if(runtimeForestMaterial)
        {
            if(Application.isPlaying)Destroy(runtimeForestMaterial);
            else DestroyImmediate(runtimeForestMaterial);
            runtimeForestMaterial=null;
        }
    }
}
