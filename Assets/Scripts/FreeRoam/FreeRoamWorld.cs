using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Island;
using Timer = System.Diagnostics.Stopwatch;

[DefaultExecutionOrder(-80)]
public sealed partial class FreeRoamWorld : MonoBehaviour
{
    [Header("Shared driving and scenery assets")]
    public Material asphaltMaterial, paintMaterial, meadowMaterial, mountainMaterial;
    public Material foliageMaterial, propMaterial, grassMaterial, tougeMapleMaterial, tougeMapleInk;
    public Mesh[] tougeMaples;
    public Shader waterShader;
    public TMPro.TMP_FontAsset signFont;
    public bool Ready { get; private set; }
    public float Progress { get; private set; }
    public string Stage { get; private set; } = "Surveying the coast";
    internal Island island;
    private Camera view;
    private ArcadeCarController driver;
    private AlpineAtmosphere air;
    private readonly List<Object> owned = new();
    private PhysicsMaterial smooth;
    private Material road, lane, pad, meadow, architecture, water, props, canopy, blossom, ink;
    private int quality = -1;
    private readonly List<Batch> staticBatches = new();
    private sealed class Batch
    {
        internal readonly Renderer render;
        internal readonly Collider solid;
        internal readonly Bounds bounds;
        internal readonly float reach;
        private bool visible, collidable;
        internal Batch(Renderer r, Collider c, float range)
        {
            render = r; solid = c; bounds = r ? r.bounds : c.bounds; reach = range;
            visible = r; collidable = c;
        }
        internal void Activate(Vector3 focus, Vector3 ahead, float scale)
        {
            float d = bounds.SqrDistance(focus);
            float range = reach * scale;
            bool show = d < range * range;
            bool collide = d < 300 * 300 || bounds.SqrDistance(ahead) < 220 * 220;
            if (show != visible && render) render.enabled = show;
            if (collide != collidable && solid) solid.enabled = collide;
            visible = show; collidable = collide;
        }
    }

    private T Own<T>(T item) where T : Object
    {
        if (!Application.isPlaying) item.hideFlags = HideFlags.HideAndDontSave;
        owned.Add(item);
        return item;
    }
    private Material Local(Material source) => Own(new Material(source));
    private GameObject Child(string title)
    {
        var go = new GameObject(title);
        if (!Application.isPlaying) go.hideFlags = HideFlags.HideAndDontSave;
        go.transform.SetParent(transform, false);
        return go;
    }

    private void Palette()
    {
        road = Local(asphaltMaterial);
        lane = Local(paintMaterial);
        foreach (var m in new[] { road, lane })
        {
            m.SetTexture("_AsphaltMap", tougeMapleMaterial.GetTexture("_Aggregate"));
            m.SetTexture("_RoadNormalMap", tougeMapleMaterial.GetTexture("_Relief"));
            m.SetFloat("_RoadRelief", 1);
        }
        pad = Local(road);
        meadow = Local(meadowMaterial);
        meadow.SetFloat("_ToonStrength", .58f);
        meadow.SetFloat("_DetailStrength", 1.35f);
        meadow.SetFloat("_TougeHillside", 1);
        meadow.SetFloat("_ForestFloorData", 1);
        props = Local(propMaterial);
        props.SetFloat("_TougeToon", 1);
        architecture = Local(tougeMapleMaterial);
        architecture.SetFloat("_PaddockInk", 1.12f);
        architecture.SetFloat("_PassWeather", 1);
        canopy = Local(tougeMapleMaterial);
        canopy.SetFloat("_ValleyTree", 1);
        foreach (string key in new[] { "_FoliageShadow", "_FoliageMid", "_FoliageLight" })
            canopy.SetColor(key, foliageMaterial.GetColor(key));
        blossom = Local(canopy);
        blossom.SetColor("_FoliageShadow", new Color(.61f, .27f, .45f));
        blossom.SetColor("_FoliageMid", new Color(.92f, .53f, .68f));
        blossom.SetColor("_FoliageLight", new Color(1, .80f, .83f));
        ink = Local(tougeMapleInk);
        ink.SetFloat("_TreeInkReach", InkReach);
        water = Own(new Material(waterShader));
        smooth = Own(new PhysicsMaterial("Island guardrail")
        {
            dynamicFriction = 0,
            staticFriction = 0,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        });
    }

    private void Bake(AlpineMesh data, string title, Material paint, float range,
        TireEffectSurface.Kind surface = TireEffectSurface.Kind.None, bool shadows = false)
    {
        if (data.VertexCount == 0) return;
        if (!Application.isPlaying && !paint) { data.Reuse(default); return; }
        var mesh = Own(data.ToMesh(title));
        var go = Child(title);
        MeshRenderer r = null;
        MeshCollider c = null;
        if (paint)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
        if (Application.isPlaying && (!paint || surface != TireEffectSurface.Kind.None))
        {
            c = go.AddComponent<MeshCollider>();
            c.sharedMesh = mesh;
            if (!paint) c.sharedMaterial = smooth;
            else go.AddComponent<TireEffectSurface>().surface = surface;
        }
        else mesh.UploadMeshData(true);
        staticBatches.Add(new Batch(r, c, range));
        data.Reuse(default);
    }

    private IEnumerator Start()
    {
        view = Camera.main;
        air = GetComponent<AlpineAtmosphere>();
        driver = FindAnyObjectByType<ArcadeCarController>();
        driver.enabled = false;
        driver.Body.isKinematic = true;
        Palette();
        var work = Prepare();
        long end = Timer.GetTimestamp() + Timer.Frequency / 125;
        while (work.MoveNext())
        {
            if (island != null && Timer.GetTimestamp() < end) continue;
            yield return null;
            end = Timer.GetTimestamp() + Timer.Frequency / 125;
        }
        driver.Body.isKinematic = false;
        driver.enabled = true;
        view.GetComponent<RacingChaseCamera>().SetTarget(driver);
        driver.SetRecoveryPose(Island.Start, Quaternion.identity);
        driver.ResetCar();
        // ResetCar releases the suspension 35 cm above the road. At high
        // render rates that short drop can take over a hundred frames.
        Stage = "Setting down the car";
        var tick = new WaitForFixedUpdate();
        int supported = 0;
        for (int i = 0; i < CeilToInt(2 / Time.fixedDeltaTime) && supported < 3; i++)
        {
            yield return tick;
            supported = driver.GroundedFraction == 1 ? supported + 1 : 0;
        }
        if (supported < 3) Debug.LogError("Free Roam: incomplete wheel contact at the harbour.", driver);
        Progress = 1;
        Ready = true;
    }

    private IEnumerator Prepare()
    {
        var survey = Task.Run(() => { var map = new Island(); map.Grade(); return map; });
        while (!survey.IsCompleted) yield return null;
        island = survey.GetAwaiter().GetResult();
        Progress = .21f;
        Stage = "Shaping the cliffs";
        foreach (var step in TerrainTiles()) yield return step;
        Stage = "Surfacing the coast road";
        foreach (var step in Roads()) yield return step;
        Stage = "Opening the harbour";
        foreach (var step in Landmarks()) yield return step;
        Stage = "Planting the headland";
        foreach (var step in Forest()) yield return step;
        if (!Application.isPlaying) yield break;
        Stage = "Preparing the car";
        ApplyDetail();
        while (Stream(Island.Start, Vector3.zero)) yield return null;
        Physics.SyncTransforms();
        Progress = .98f;
    }

    private void ApplyDetail()
    {
        quality = MenuSettings.Effects;
        air.lightweightMist = quality < 3;
        air.sunShadows = quality == 3;
        air.raySteps = 16;
        air.hazeDensity = .00024f + (3 - quality) * .00006f;
        water.SetFloat("_Detail", quality);
        view.farClipPlane = 3500 + quality * 900;
        // Alpine air identifies the sky at its integration limit. Keep that
        // limit inside the active far plane at every quality level.
        air.maximumDistance = view.farClipPlane * .98f;
    }

    private static readonly Unity.Profiling.ProfilerMarker Streaming = new("Island.Stream");
    private void Update()
    {
        if (!Ready) return;
        if (quality != MenuSettings.Effects) { ApplyDetail(); dirty = true; }
        var p = driver.Body.position;
        using (Streaming.Auto()) Stream(p, Vector3.ClampMagnitude(driver.Body.linearVelocity * 2, 190));
        if (Time.timeScale <= 0) return;
        if (p.y < -.35f || Max(Abs(p.x), Abs(p.z)) > Radius - 15)
        {
            driver.ResetCar();
            return;
        }
        if (driver.GroundedFraction < .75f || driver.transform.up.y < .8f ||
            (p - lastRecovery).sqrMagnitude < 64) return;
        float best = 25;
        for (int i = 0; i < island.samples.Count; i += 2)
        {
            var s = island.samples[i];
            float d = (p - s.p).sqrMagnitude;
            if (d >= best || Abs(p.y - s.p.y) > 1.5f) continue;
            best = d;
            var f = Vector3.Dot(driver.transform.forward, s.forward) < 0 ? -s.forward : s.forward;
            driver.SetRecoveryPose(s.p, Quaternion.LookRotation(f));
        }
        lastRecovery = p;
    }
    private Vector3 lastRecovery;
    private void FixedUpdate()
    {
        // Reactivate a distant recovery point before suspension raycasts.
        if (Ready && (driver.Body.position - previousFocus).sqrMagnitude > 100 * 100)
            Stream(driver.Body.position, Vector3.zero);
    }
    private void OnDestroy()
    {
        cookFence.Complete();
        foreach (var obj in owned) if (obj) Destroy(obj);
    }
}
