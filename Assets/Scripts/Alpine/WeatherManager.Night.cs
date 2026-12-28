using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed partial class WeatherManager
{
    [Header("Night Mode • Touge Downhill")]
    [SerializeField] private bool nightMode;
    [Min(.1f)] public float nightTransitionSeconds = 5;
    public Color moonColor = new Color(.58f, .72f, 1);
    [Range(0, 2)] public float moonIntensity = .48f;
    [Range(5, 80)] public float moonElevation = 13;
    [Range(-180, 180)] public float moonAzimuth = 46;
    public Color nightAmbient = new Color(.25f, .34f, .51f);
    [Range(.2f, 2)] public float nightVisibility = 1;
    [Range(0, 2)] public float starBrightness = 1;
    [Header("Night volume")]
    public Color nightHaze = new Color(.105f, .17f, .29f);
    public Color nightMist = new Color(.18f, .26f, .37f);
    [Range(0, .003f)] public float nightHazeDensity = .00058f;
    [Range(0, .015f)] public float nightMistDensity = .0023f;
    [Min(1)] public float nightMistHeight = 88;
    [Range(0, 2)] public float beamScattering = .62f;
    [Range(0, 2)] public float vergeBeamStrength = .86f;
    [Range(.35f, 1)] public float vergeBeamWidth = .64f;
    [Header("Lamps and bloom")]
    [Range(0, 6)] public float windowEmission = 2.4f;
    [Range(0, 6)] public float lampEmission = 3.2f;
    [Range(0, 2)] public float signEmission = .74f;
    [Range(0, 3)] public float lampIntensity = 1;
    [Range(20, 130)] public float lightDistance = 78;
    [Range(1, 8)] public int maxSceneryLights = 6;
    [Range(0, 1)] public float nightBloom = .27f;
    [Range(.3f, 2)] public float bloomThreshold = .93f;
    [Header("Vehicle lamps")]
    public Color headlightColor = new Color(1, .96f, .84f);
    [Range(0, 600)] public float headlightIntensity = 165;
    [Range(10, 80)] public float headlightRange = 44;
    [Range(15, 80)] public float headlightAngle = 48;
    [Range(0, 15)] public float headlightDip = 4;
    [Range(0, 4)] public float tailEmission = 1.15f;
    [Range(1, 3)] public float nightBrakeBoost = 1.35f;

    public bool NightMode => nightMode;
    public void SetNightMode(bool value) => nightMode = value;
    private float dusk;
    private Volume nightVolume;
    private Bloom bloom;
    private Mesh pole;
    private MaterialPropertyBlock poleStyle;
    private readonly List<Transform> polePool = new();
    // The underside of the tilted diffuser is also the spot's mounting plane.
    private static readonly Vector3 VergeLens = new(0, 5.37f, 1.64f);
    private static readonly Quaternion VergeTilt = Quaternion.Euler(-16, 0, 0);

    // One rigid transform per existing batch, not a Light or Update per bulb.
    internal enum LampKind { Road, Flood, Porch, Canopy, Poster }
    [System.Serializable]
    internal struct Site
    {
        public Transform root;
        public Vector3 position, aim;
        public LampKind kind;
    }
    private readonly List<Site> sites = new();
    internal Site[] CaptureLamps() => sites.ToArray();
    internal void ClearLamps() => sites.Clear();
    internal void RestoreLamps(Site[] lamps) => sites.AddRange(lamps);
    internal void RegisterLamp(Transform root, LampKind kind, Vector3 position, Vector3 aim)
    {
        sites.Add(new Site { root = root, kind = kind, position = position, aim = aim.normalized });
    }

    // Reserve two pairs for the driver and nearest other running car.
    private const int MaxLights = 12;
    private readonly Light[] lights = new Light[MaxLights];
    private readonly Vector4[] origins = new Vector4[MaxLights];
    private readonly Vector4[] directions = new Vector4[MaxLights];
    private readonly Vector4[] radiance = new Vector4[MaxLights];
    private readonly int[] nearby = new int[8];
    private readonly float[] scores = new float[8];
    private int used;
    private static readonly int NightId = Shader.PropertyToID("_CHNight");
    private static readonly int EmissionId = Shader.PropertyToID("_CHEmission");
    private static readonly int BrakeBoostId = Shader.PropertyToID("_CHBrakeBoost");
    private static readonly int HeadlightCountId = Shader.PropertyToID("_CHHeadlightCount");
    private static readonly int LampCountId = Shader.PropertyToID("_CHLampCount");
    private static readonly int OriginsId = Shader.PropertyToID("_CHLampOrigins");
    private static readonly int DirectionsId = Shader.PropertyToID("_CHLampDirections");
    private static readonly int RadianceId = Shader.PropertyToID("_CHLampRadiance");

    private void UpdateNight(float amount)
    {
        if (!nightVolume)
        {
            // A weighted override leaves the authored daylight profile intact.
            var go = new GameObject("Night illumination");
            go.transform.SetParent(transform, false);
            nightVolume = go.AddComponent<Volume>();
            nightVolume.isGlobal = true;
            nightVolume.priority = 100;
            bloom = nightVolume.profile.Add<Bloom>();
            bloom.scatter.Override(.55f);
            BuildPole();
        }
        nightVolume.weight = amount;
        bloom.intensity.Override(nightBloom);
        bloom.threshold.Override(bloomThreshold);
        Shader.SetGlobalVector(NightId, new Vector4(amount, nightVisibility, starBrightness, beamScattering));
        Shader.SetGlobalVector(EmissionId, new Vector4(windowEmission, lampEmission, signEmission, tailEmission));
        Shader.SetGlobalFloat(BrakeBoostId, nightBrakeBoost);
        Vector3 eye = drivingCamera ? drivingCamera.transform.position : transform.position;
        used = 0;
        Headlights(course.driver, eye, amount);
        ArcadeCarController other = null;
        float best = lightDistance * lightDistance;
        foreach (var car in ArcadeCarController.RunningCars)
        {
            if (!car || car == course.driver || !car.isActiveAndEnabled || car.gameObject.scene != gameObject.scene) continue;
            float d = (car.transform.position - eye).sqrMagnitude;
            if (d < best) { other = car; best = d; }
        }
        Headlights(other, eye, amount);
        Shader.SetGlobalInt(HeadlightCountId, used);

        // Bounded insertion sort. Sample local anchors after any origin shift.
        int count = 0, poles = 0;
        // Forward+ doesn't use the per-object light cap. Keep the headlights
        // above independent of the scenery budget.
        int budget = Mathf.Clamp(maxSceneryLights, 0, Mathf.Min(nearby.Length, 2 + MenuSettings.Effects * 2));
        for (int i = 0; i < sites.Count; i++)
        {
            Site site = sites[i];
            if (!site.root) { sites.RemoveAt(i--); continue; }
            if (!site.root.gameObject.activeInHierarchy) continue;
            Vector3 p = site.root.TransformPoint(site.position);
            float d = (p - eye).sqrMagnitude;
            if (site.kind == LampKind.Road && d < 210 * 210)
                PlacePole(poles++, p, site.root.TransformDirection(site.aim));
            if (d >= lightDistance * lightDistance) continue;
            // A distant flood can still cover the apron when a nearby porch
            // only lights a few steps. Rank by distance relative to reach.
            float score = d * (site.kind == LampKind.Flood ? .35f : site.kind == LampKind.Road ? .7f : 1);
            int slot = count;
            while (slot > 0 && scores[slot - 1] > score)
            {
                if (slot < budget)
                {
                    nearby[slot] = nearby[slot - 1];
                    scores[slot] = scores[slot - 1];
                }
                slot--;
            }
            if (slot >= budget) continue;
            nearby[slot] = i;
            scores[slot] = score;
            count = Mathf.Min(count + 1, budget);
        }
        for (int i = poles; i < polePool.Count; i++) polePool[i].gameObject.SetActive(false);
        for (int i = 0; i < count; i++)
        {
            Site site = sites[nearby[i]];
            Vector3 position = site.root.TransformPoint(site.position);
            Vector3 aim = site.root.TransformDirection(site.aim);
            bool flood = site.kind == LampKind.Flood;
            Color tint = flood ? new Color(1, .93f, .79f) : new Color(1, .76f, .46f);
            if (site.kind == LampKind.Road)
            {
                Quaternion orientation = Quaternion.LookRotation(aim);
                Vector3 axis = orientation * VergeTilt * Vector3.down;
                position += orientation * VergeLens + axis * .01f;
                // The softer outer part of the spot lights the shoulder; only
                // the brighter centre of the beam reads through the mist.
                Spot(position, axis, tint, 76 * lampIntensity, 13, 95,
                    amount * DistanceFade(Vector3.Distance(position, eye)), vergeBeamStrength, vergeBeamWidth);
                continue;
            }
            float fade = DistanceFade(Vector3.Distance(position, eye));
            Spot(position, aim, tint, (flood ? 185 : 13) * lampIntensity, flood ? 24 : 7,
                flood ? 82 : 120, amount * fade, flood ? .78f : .09f);
        }
        for (int i = used; i < MaxLights; i++) if (lights[i]) lights[i].enabled = false;
        Shader.SetGlobalInt(LampCountId, used);
        Shader.SetGlobalVectorArray(OriginsId, origins);
        Shader.SetGlobalVectorArray(DirectionsId, directions);
        Shader.SetGlobalVectorArray(RadianceId, radiance);
    }

    private float DistanceFade(float distance) =>
        1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lightDistance * .68f, lightDistance, distance));

    private void Headlights(ArcadeCarController car, Vector3 eye, float amount)
    {
        if (!car || !car.isActiveAndEnabled) return;
        float fade = DistanceFade(Vector3.Distance(car.transform.position, eye));
        if (fade <= 0) return;
        car.GetHeadlightMounts(out var centre, out var halfSpan, out var rotation);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 position = centre + halfSpan * side;
            Vector3 aim = rotation * Quaternion.Euler(headlightDip, side * 3, 0) * Vector3.forward;
            Spot(position, aim, headlightColor, headlightIntensity, headlightRange, headlightAngle, amount * fade, .42f);
        }
    }

    private void Spot(Vector3 position, Vector3 aim, Color color, float power, float range,
        float angle, float fade, float scatter, float beamWidth = 1)
    {
        if (power <= 0 || fade <= 0) return;
        var lamp = lights[used];
        if (!lamp)
        {
            var go = new GameObject("Pooled night spot");
            go.transform.SetParent(nightVolume.transform, false);
            lights[used] = lamp = go.AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.shadows = LightShadows.None;
#if UNITY_EDITOR
            lamp.lightmapBakeType = LightmapBakeType.Realtime;
#endif
        }
        lamp.transform.SetPositionAndRotation(position, Quaternion.LookRotation(aim,
            Mathf.Abs(aim.y) > .99f ? Vector3.forward : Vector3.up));
        lamp.range = range;
        lamp.spotAngle = angle;
        lamp.innerSpotAngle = angle * .45f;
        lamp.color = color;
        lamp.intensity = power * fade;
        lamp.enabled = true;
        origins[used] = new Vector4(position.x, position.y, position.z, range);
        directions[used] = new Vector4(aim.x, aim.y, aim.z, beamWidth * Mathf.Tan(angle * .5f * Mathf.Deg2Rad));
        Color c = color.linear;
        radiance[used++] = new Vector4(c.r, c.g, c.b, scatter * fade * Mathf.Min(1, power / 60));
    }

    private void BuildPole()
    {
        var mesh = new AlpineMesh();
        Color steel = new Color32(107,131,148,255), rim = new Color32(162,179,188,255);
        Color graphite = new Color32(40,52,67,255), stone = new Color32(141,143,142,255);
        Color amber = new Color32(255,164,46,220);

        // Sweep one octagonal section up the footing, mast and bent outreach.
        // Adjacent rings share their edges even through the tight bend.
        var ring = new Vector3[8];
        var next = new Vector3[8];
        void Join(Color paint)
        {
            for (int i = 0; i < 8; i++)
            {
                int j = (i + 1) % 8;
                if (ring[i] == ring[j]) mesh.Triangle(ring[i], next[i], next[j], paint);
                else if (next[i] == next[j]) mesh.Triangle(ring[i], next[i], ring[j], paint);
                else mesh.Quad(ring[i], next[i], next[j], ring[j], paint);
            }
            (ring, next) = (next, ring);
        }
        void Section(float y, float radius, Color paint, float z = 0, float bend = 0)
        {
            Vector3 centre = new Vector3(0, y, z);
            Vector3 across = Quaternion.Euler(bend,0,0) * Vector3.forward;
            for (int i = 0; i < 8; i++)
            {
                float a = (i + .5f) * Mathf.PI / 4;
                next[i] = centre + radius * (Vector3.right * Mathf.Cos(a) + across * Mathf.Sin(a));
            }
            Join(paint);
        }
        System.Array.Fill(ring, Vector3.down * .55f);
        Section(-.55f,.245f,stone);
        Section(.22f,.245f,stone);
        Section(.29f,.19f,rim);
        Section(.29f,.164f,graphite);
        Section(.36f,.164f,graphite);
        Section(.39f,.135f,steel);
        Section(.85f,.126f,steel);
        Section(.93f,.126f,amber);
        Section(.99f,.126f,graphite);
        Section(1.03f,.126f,amber);
        Section(1.14f,.126f,graphite);
        Section(1.19f,.091f,rim);
        Section(4.36f,.067f,steel);
        Section(4.38f,.085f,rim);
        Section(4.53f,.085f,graphite);
        Section(4.56f,.065f,rim);
        Section(4.79f,.065f,steel);
        for (int i = 1; i <= 6; i++)
        {
            float angle = i * 15;
            float a = angle * Mathf.Deg2Rad;
            Section(4.79f + .69f * Mathf.Sin(a), .065f, steel, .69f * (1 - Mathf.Cos(a)), angle);
        }
        Section(5.48f,.065f,steel,.98f,90);
        Section(5.48f,.09f,rim,1.01f,90);
        Section(5.48f,.09f,graphite,1.32f,90);

        // Chamfered luminaire: warm inset glass, dark gasket, silver lip and
        // a shallow weather hood. Alpha carries the emitter mask, not opacity.
        Vector2[] corners = { new(1,.68f), new(.68f,1), new(-.68f,1), new(-1,.68f),
            new(-1,-.68f), new(-.68f,-1), new(.68f,-1), new(1,-.68f) };
        void Housing(float y, float width, float length, Color paint)
        {
            for (int i = 0; i < 8; i++)
                next[i] = VergeLens + VergeTilt * new Vector3(corners[i].x * width, y, corners[i].y * length);
            Join(paint);
        }
        System.Array.Fill(ring, VergeLens);
        Housing(0,.185f,.388f,new Color32(255,237,198,0));
        Housing(.065f,.218f,.432f,new Color32(255,194,111,52));
        Housing(.065f,.279f,.527f,graphite);
        Housing(.105f,.292f,.55f,graphite);
        Housing(.137f,.292f,.55f,rim);
        Housing(.21f,.27f,.52f,steel);
        Housing(.296f,.175f,.386f,steel);
        Housing(.296f,0,0,rim);
        // Weld the silhouette across the octagonal rings without smoothing
        // the face normals used for the steel's cel shading.
        mesh.PreparePropInk();
        pole = mesh.ToMesh("Touge night • shared verge lamp");
        poleStyle = new MaterialPropertyBlock();
        poleStyle.SetFloat("_TougeToon", 1);
        poleStyle.SetFloat("_VergeLamp", 1);
        poleStyle.SetFloat("_OutlinePixels", 0); // The separate prop hull draws the silhouette.
    }

    private void PlacePole(int index, Vector3 p, Vector3 forward)
    {
        if (index == polePool.Count)
        {
            var go = new GameObject("Verge lamp", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(nightVolume.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = pole;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = course.propMaterial;
            renderer.SetPropertyBlock(poleStyle);
            course.CreatePropInk(go.transform, pole, 2f, vergeLamp: true);
            polePool.Add(go.transform);
        }
        polePool[index].SetPositionAndRotation(p, Quaternion.LookRotation(forward));
        polePool[index].gameObject.SetActive(true);
    }

    private void ReleaseNight()
    {
        Shader.SetGlobalVector(NightId, Vector4.zero);
        Shader.SetGlobalVector(EmissionId, Vector4.zero);
        Shader.SetGlobalFloat(BrakeBoostId, 0);
        Shader.SetGlobalInt(LampCountId, 0);
        Shader.SetGlobalInt(HeadlightCountId, 0);
        polePool.Clear();
        if (nightVolume)
        {
            nightVolume.gameObject.SetActive(false);
            Destroy(nightVolume.profile);
            Destroy(bloom);
            Destroy(nightVolume.gameObject);
            nightVolume = null;
            System.Array.Clear(lights, 0, lights.Length);
        }
        if (pole) Destroy(pole);
    }
}
