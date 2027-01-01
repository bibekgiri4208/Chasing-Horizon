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
    public Material meadowMaterial, mountainMaterial;
    public Material foliageMaterial, propMaterial, grassMaterial, tougeMapleMaterial, treeMaterial;
    public Texture2D cherrySprig;
    public Shader waterShader, groundShader, roadShader, horizonShader;
    public Texture2D rockRelief;
    public TMPro.TMP_FontAsset signFont;
    public bool Ready { get; private set; }
    public float Progress { get; private set; }
    public string Stage { get; private set; } = "Surveying the coast";
    internal Island island;
    private Camera view;
    private ArcadeCarController driver;
    private AlpineAtmosphere air;
    private float localFogDensity;
    private readonly List<Object> owned = new();
    private PhysicsMaterial smooth;
    private Material road, meadow, verge, cliff, architecture, water, props, scrub, cedar, blossom;
    private Material broadleaf, grass;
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
        road = Own(new Material(roadShader));
        // Let the pavement reject covered terrain pixels before the more
        // expensive meadow and cliff shaders run.
        road.renderQueue=(int)RenderQueue.Geometry-2;
        road.SetTexture("_AsphaltMap",tougeMapleMaterial.GetTexture("_Aggregate"));
        road.SetTexture("_RoadNormalMap",tougeMapleMaterial.GetTexture("_Relief"));
        road.SetTexture("_DirtMap",meadowMaterial.GetTexture("_DirtMap"));
        road.SetFloat("_TerrainTiling",meadowMaterial.GetFloat("_TerrainTiling"));
        meadow = Own(new Material(groundShader));
        meadow.SetTexture("_MeadowMap",meadowMaterial.GetTexture("_MeadowMap"));
        meadow.SetTexture("_DirtMap",meadowMaterial.GetTexture("_DirtMap"));
        meadow.SetFloat("_TerrainTiling",meadowMaterial.GetFloat("_TerrainTiling"));
        meadow.SetColor("_ShadowTint",meadowMaterial.GetColor("_ShadowTint"));
        meadow.SetTexture("_RockRelief",rockRelief);
        verge=Local(meadow);
        verge.renderQueue=(int)RenderQueue.Geometry-1;
        verge.SetFloat("_Verge",1);
        cliff=Local(meadow);
        cliff.SetFloat("_Outcrop",1);
        props = Local(propMaterial);
        props.SetFloat("_TougeToon", 1);
        architecture = Local(tougeMapleMaterial);
        architecture.SetFloat("_PaddockInk", 1.12f);
        architecture.SetFloat("_PassWeather", 1);
        broadleaf = Local(treeMaterial);
        grass = Local(grassMaterial);
        scrub = Local(treeMaterial);
        scrub.SetColor("_Green",new Color(.25f,.47f,.19f));
        scrub.SetColor("_Light",new Color(.59f,.73f,.27f));
        cedar = Local(treeMaterial);
        cedar.SetColor("_Green",new Color(.19f,.42f,.26f));
        cedar.SetColor("_Light",new Color(.49f,.68f,.30f));
        blossom = Local(treeMaterial);
        blossom.SetTexture("_Sprig",cherrySprig);
        blossom.SetFloat("_Cherry",1);
        water = Own(new Material(waterShader));
        // A single repeating lattice for the meadow, gravel and sea.
        // Interpolation runs in the texture unit, including at the seam.
        var lattice=Own(new Texture2D(512,512,TextureFormat.R8,false,true) {
            name="Island variation", filterMode=FilterMode.Bilinear, wrapMode=TextureWrapMode.Repeat });
        var seeds=new byte[lattice.width*lattice.height];
        new System.Random(18891).NextBytes(seeds);
        lattice.SetPixelData(seeds,0);
        lattice.Apply(false,true);
        foreach(var material in new[]{meadow,verge,cliff,road,water,grass})
            material.SetTexture("_IslandNoise",lattice);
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
        var mesh = Own(paint && paint==joinery ? data.FinishPanels(title) : data.ToMesh(title));
        var go = Child(title);
        if (paint && paint == water) go.layer = WaterLayer;
        MeshRenderer r = null;
        MeshCollider c = null;
        if (paint)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if(Application.isPlaying && range<3000) scenery.Add(new Scenery(r));
        }
        if (Application.isPlaying && (!paint || surface != TireEffectSurface.Kind.None))
        {
            c = go.AddComponent<MeshCollider>();
            c.sharedMesh = mesh;
            if (surface!=TireEffectSurface.Kind.None) go.AddComponent<TireEffectSurface>().surface = surface;
            else if (!paint) c.sharedMaterial = smooth;
        }
        else mesh.UploadMeshData(true);
        staticBatches.Add(new Batch(r, c, range));
        data.Reuse(default);
    }

    private IEnumerator Start()
    {
        view = Camera.main;
        air = GetComponent<AlpineAtmosphere>();
        localFogDensity = air.localFogDensity;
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
        driver.BindWater(this);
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
        gameObject.AddComponent<IslandVisibility>().world=this;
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
        Stage = "Surfacing the island roads";
        foreach (var step in Roads()) yield return step;
        Stage = "Opening the harbour";
        foreach (var step in Landmarks()) yield return step;
        Stage = "Planting the headland";
        foreach (var step in Forest()) yield return step;
        foreach (var step in Meadows()) yield return step;
        foreach (var step in GroundShade()) yield return step;
        if (!Application.isPlaying) yield break;
        PrepareDistantMaterials();
        Stage = "Preparing the car";
        ApplyDetail();
        while (Stream(Island.Start, Vector3.zero)) yield return null;
        Physics.SyncTransforms();
        Progress = .98f;
    }

    private void ApplyDetail()
    {
        quality = MenuSettings.Effects;
        air.lightweightMist = quality < 2;
        air.sunShadows = quality >= 2;
        air.raySteps = quality == 3 ? 32 : 24;
        air.localFogDensity = localFogDensity * (quality switch { 0 => 0f, 1 => .62f, _ => 1f });
        water.SetFloat("_Detail", quality);
        // URP's Very High TAA reconstructs the pixel centre itself.
        float centrePaint=quality==3 ? 0 : 1;
        road.SetFloat("_CentrePaint",centrePaint);
        distantMaterials[road].SetFloat("_CentrePaint",centrePaint);
        meadow.SetFloat("_Detail",quality);
        verge.SetFloat("_Detail",quality);
        cliff.SetFloat("_Detail",quality);
        foreach(var pair in distantMaterials)
            if(pair.Key.shader==groundShader) pair.Value.SetFloat("_Detail",quality);
        // The far shoreline must stay beyond the same mist banks at every
        // preset, even looking across the whole island from its opposite end.
        view.farClipPlane = 6200;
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
        air.localGroundOffset=island.Ground(p.x,p.z);
        using (Streaming.Auto()) Stream(p, Vector3.ClampMagnitude(driver.Body.linearVelocity * 2, 190));
        if (Time.timeScale <= 0) return;
        // All terrain, including the seabed and lake, supports the car.
        // Recovery is manual unless the car has actually left the world.
        if (p.y < -25 || Max(Abs(p.x), Abs(p.z)) > Radius)
        {
            driver.ResetCar();
            return;
        }
        if (driver.GroundedFraction < .75f || driver.transform.up.y < .8f ||
            (p - lastRecovery).sqrMagnitude < 64) return;
        float best = 25;
        foreach (var route in island.roads)
        for (int i = 0; i < route.path.Count; i += 2)
        {
            var s = route.path[i];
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
        ReleaseReflection();
        foreach (var obj in owned) if (obj) Destroy(obj);
    }
}
