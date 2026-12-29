using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The prefab owns the static geometry, LODs and collision shapes. Unity does
// not serialize renderer property blocks or the runtime lamp/forest registries.
[DisallowMultipleComponent]
public sealed class TrackGeometryBake : MonoBehaviour
{
    public const string Downhill = "TougeDownhillGeometry", Endless = "AlpineSpawnGeometry";
    [SerializeField] private int seed, pines, grass, stones;
    [SerializeField] private float halfWidth, density;
    [SerializeField] internal Transform paddock;
    [SerializeField] internal GameObject[] roadRoots, tileRoots, panoramas;
    [SerializeField] internal WeatherManager.Site[] lamps;
    [SerializeField] internal MeshCollider rail;
    [SerializeField] internal float[] terrainMinima;
    [SerializeField] internal MeshRenderer[] forestCards;
    [SerializeField] internal Renderer[] smoke;
    [SerializeField] private Style[] styles;

    [Serializable]
    private struct Style
    {
        public MeshRenderer renderer;
        public string[] flags;
        public float[] values;
        public Texture artwork;
        public Vector4 canvasTint;
    }

    internal bool Matches(AlpineEndlessRoad course) =>
        seed == course.seed && halfWidth == course.roadHalfWidth && pines == course.pinesPerTile &&
        grass == course.grassPerTile && stones == course.stonesPerTile && density == course.hillForestDensity &&
        (course.tougeDownhill ? paddock && rail && roadRoots.Length > 0 && tileRoots.Length == 28 && panoramas.Length == 8 :
            tileRoots.Length == 9 && panoramas.Length == 3);

    internal IEnumerator RestoreStyles(AlpineEndlessRoad course)
    {
        var block = new MaterialPropertyBlock();
        for (int i = 0; i < styles.Length; i++)
        {
            var style = styles[i];
            var target = style.renderer;
            // Older Touge bakes contain raised strips. The asphalt now shades
            // both lane edges itself; keep the separate finish and bay markings.
            if (target.sharedMaterial == course.paintMaterial && target.name == "Ivory Lane Paint")
            {
                target.enabled = false;
                continue;
            }
            block.Clear();
            for (int j = 0; j < style.flags.Length; j++) block.SetFloat(style.flags[j], style.values[j]);
            if (style.artwork) block.SetTexture("_BaseMap", style.artwork);
            if (style.canvasTint != Vector4.zero) block.SetVector("_CanvasTint", style.canvasTint);
            if (block.HasFloat("_ValleyTree")) course.SetMaplePalette(block);
            if (block.HasFloat("_RoadRelief"))
            {
                block.SetTexture("_AsphaltMap", course.tougeMapleMaterial.GetTexture("_Aggregate"));
                block.SetTexture("_RoadNormalMap", course.tougeMapleMaterial.GetTexture("_Relief"));
            }
            target.SetPropertyBlock(block);
            if (course.tougeDownhill && target.sharedMaterial == course.waterMaterial && course.tougeHillMaterial)
                course.BindTougeReflections(target);
            if ((i & 63) == 63) yield return null;
        }
    }

#if UNITY_EDITOR
    internal void CaptureStyles(AlpineEndlessRoad course, Material forest, Transform[] roots)
    {
        seed = course.seed;
        halfWidth = course.roadHalfWidth;
        pines = course.pinesPerTile;
        grass = course.grassPerTile;
        stones = course.stonesPerTile;
        density = course.hillForestDensity;
        string[] names = {
            "_DetailedGround", "_Backdrop", "_DistantWater", "_WoodlandBackdrop", "_ForestFloorData",
            "_ToonStrength", "_DetailStrength", "_TougeHillside", "_RoadHalfWidth", "_RoadRelief",
            "_OutlinePixels", "_TimberDeck", "_SceneUnlit", "_TougeToon", "_FinishPaint", "_PaddockInk",
            "_PassWeather", "_TreeInkReach", "_PropHull", "_PropPixels", "_ValleyTree", "_NightPoster", "_LayerDepth"
        };
        var cards = new List<MeshRenderer>();
        var saved = new List<Style>();
        var block = new MaterialPropertyBlock();
        foreach (var root in roots)
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (forest && renderer.sharedMaterial == forest) cards.Add(renderer);
            if (!renderer.HasPropertyBlock()) continue;
            renderer.GetPropertyBlock(block);
            var flags = Array.FindAll(names, name => block.HasFloat(name));
            saved.Add(new Style {
                renderer = renderer, flags = flags, values = Array.ConvertAll(flags, name => block.GetFloat(name)),
                artwork = block.GetTexture("_BaseMap"), canvasTint = block.GetVector("_CanvasTint")
            });
        }
        forestCards = cards.ToArray();
        styles = saved.ToArray();
    }
#endif
}

public sealed partial class AlpineEndlessRoad
{
    private TrackGeometryBake bakedTouge, bakedSpawn;
    private Mesh bakedArms;

    private IEnumerator LoadBakedSpawn(TrackGeometryBake prefab)
    {
        StartupStage = "Opening valley";
        StartupProgress = .74f;
        bakedSpawn = Instantiate(prefab, generated, false);
        for (int i = 0; i < bakedSpawn.tileRoots.Length; i++)
            tiles.Add(new Vector2Int(i % 3 - 1, i / 3 - 1), bakedSpawn.tileRoots[i]);
        for (int i = 0; i < bakedSpawn.panoramas.Length; i++) ridges.Add(i - 1, bakedSpawn.panoramas[i]);
        foreach (var step in Steps(bakedSpawn.RestoreStyles(this))) yield return step;
        StartupProgress = .86f;
        StartupStage = "Preparing terrain contacts";
        foreach (var step in Steps(RegisterSurfaceContactSteps(bakedSpawn.gameObject))) yield return step;
        bakedSpawn.gameObject.SetActive(true);
        StartupProgress = .96f;
    }

    private IEnumerator LoadBakedTouge(TrackGeometryBake prefab)
    {
        StartupProgress = .60f;
        StartupStage = "Opening mountain pass";
        yield return null;
        BeginTougeArt();
        bakedTouge = Instantiate(prefab, transform, false);
        generated = bakedTouge.transform;
        generated.name = "Touge Downhill - Geometry";
        generated.gameObject.SetActive(true);
        FinishPaddock = bakedTouge.paddock;
        for (int i = 0; i < bakedTouge.roadRoots.Length; i++)
            roads.Add(new RoadChunk { root = bakedTouge.roadRoots[i] });
        for (int i = 0; i < bakedTouge.tileRoots.Length; i++)
            tiles.Add(new Vector2Int(i % 4 - 2, i / 4 - 1), bakedTouge.tileRoots[i]);
        for (int i = 0; i < bakedTouge.panoramas.Length; i++) ridges.Add(i - 2, bakedTouge.panoramas[i]);
        bakedTouge.rail.sharedMaterial = TougeRailPhysics;
        bakedTouge.rail.contactOffset = .015f;
        if (TryGetComponent<WeatherManager>(out var weather)) weather.RestoreLamps(bakedTouge.lamps);
        bakedArms = FinishPaddock.GetComponentInChildren<TougeFinishCrowd>().RestoreAnimation(this);
        foreach (var renderer in bakedTouge.smoke)
        {
            woodsmokeRenderers.Add(renderer);
            TireSmokeOutlineFeature.Scenery.Add(renderer);
            renderer.GetComponent<ParticleSystem>().Play();
        }
        StartupStage = "Preparing forest and lighting";
        StartupProgress = .75f;
        if (tougeCellFloors != null && bakedTouge.terrainMinima.Length > 0)
            BindTerrainMinima(bakedTouge.terrainMinima);
        foreach (var card in bakedTouge.forestCards) card.sharedMaterial = ForestMaterial;
        foreach (var patch in generated.GetComponentsInChildren<AlpineForestPatch>())
            patch.RestoreTouge(ForestMaterial);
        foreach (var step in Steps(bakedTouge.RestoreStyles(this))) yield return step;
        StartupStage = "Preparing road contacts";
        StartupProgress = .82f;
        foreach (var step in Steps(RegisterSurfaceContactSteps(generated.gameObject))) yield return step;
        PublishWaterWindow();
        recoverySample = 0;
        StartupStage = "Positioning car";
        StartupProgress = .99f;
    }

#if UNITY_EDITOR
    private float[] previewTerrainMinima;

    public TrackGeometryBake CopyGeometryForBake()
    {
        Initialize(false);
        var data = generated.gameObject.AddComponent<TrackGeometryBake>();
        try
        {
            if (!tougeDownhill)
            {
                data.tileRoots = new GameObject[9];
                foreach (var pair in tiles) data.tileRoots[(pair.Key.y + 1) * 3 + pair.Key.x + 1] = pair.Value;
                data.panoramas = new GameObject[3];
                foreach (var pair in ridges) data.panoramas[pair.Key + 1] = pair.Value;
                var roots = new List<Transform>();
                foreach (var tile in tiles.Values) roots.Add(tile.transform);
                foreach (var ridge in ridges.Values) roots.Add(ridge.transform);
                data.CaptureStyles(this, null, roots.ToArray());
                var spawn = Instantiate(data);
                spawn.gameObject.hideFlags = HideFlags.None;
                spawn.gameObject.SetActive(false);
                // Roads keep their runtime posts and physics. Only the nine
                // nearby tiles and three mountain bands belong in this prefab.
                for (int i = spawn.transform.childCount - 1; i >= 0; i--)
                {
                    var child = spawn.transform.GetChild(i).gameObject;
                    if (Array.IndexOf(spawn.tileRoots, child) < 0 && Array.IndexOf(spawn.panoramas, child) < 0)
                        DestroyImmediate(child);
                }
                return spawn;
            }
            if (!StreamingReady || !FinishPaddock)
                throw new InvalidOperationException("A complete Touge preview is required.");
            data.paddock = FinishPaddock;
            data.roadRoots = roads.ConvertAll(chunk => chunk.root).ToArray();
            data.tileRoots = new GameObject[28];
            foreach (var pair in tiles) data.tileRoots[(pair.Key.y + 1) * 4 + pair.Key.x + 2] = pair.Value;
            data.panoramas = new GameObject[TougeBackdropBands];
            foreach (var pair in ridges) data.panoramas[pair.Key + 2] = pair.Value;
            data.lamps = GetComponent<WeatherManager>().CaptureLamps();
            data.smoke = woodsmokeRenderers.ToArray();
            data.terrainMinima = previewTerrainMinima;
            foreach (var collider in generated.GetComponentsInChildren<MeshCollider>())
                if (collider.sharedMaterial == tougeRailPhysics) data.rail = collider;
            data.CaptureStyles(this, runtimeForestMaterial, new[] { generated });
            var copy = Instantiate(data);
            copy.gameObject.hideFlags = HideFlags.None;
            copy.gameObject.SetActive(false);
            copy.rail.sharedMaterial = null;
            foreach (var card in copy.forestCards) card.sharedMaterial = forestMaterial;
            return copy;
        }
        finally { DestroyImmediate(data); }
    }
#endif
}
