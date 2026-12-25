using UnityEngine;
using UnityEngine.SceneManagement;

// Run after the chase camera and interpolated wheel visuals.
[DefaultExecutionOrder(200), DisallowMultipleComponent]
[RequireComponent(typeof(AlpineEndlessRoad), typeof(AlpineAtmosphere))]
public sealed partial class WeatherManager : MonoBehaviour
{
    public Camera drivingCamera;
    public Shader rainShader;

    [Header("Weather transition (seconds of driving)")]
    [SerializeField] private bool rainy;
    [Min(.1f)] public float transitionSeconds = 5f;
    [Min(.1f)] public float soakSeconds = 9f;
    [Min(.1f)] public float dryingSeconds = 24f;
    [Header("Overcast lighting")]
    [Range(0, 1)] public float sunlight = .32f;
    [Range(0, 1)] public float shadowStrength = .28f;
    public Color lightColor = new Color(.8f, .88f, 1f);
    public Color ambientSky = new Color(.48f, .56f, .65f);
    public Color ambientHorizon = new Color(.39f, .46f, .53f);
    public Color ambientGround = new Color(.26f, .29f, .32f);
    [Header("Valley and ridge volume")]
    public Color hazeColor = new Color(.42f, .51f, .59f);
    public Color mistColor = new Color(.57f, .64f, .68f);
    [Range(0, .003f)] public float hazeDensity = .00034f;
    [Range(0, .015f)] public float mistDensity = .00145f;
    [Min(1)] public float mistHeight = 96f;
    [Header("Wet surfaces")]
    [Range(0, 1)] public float puddleCoverage = .42f;
    [Range(0, 2)] public float roadReflection = 1f;
    [Range(0, 2)] public float carDroplets = 1f;
    [Range(0, 1)] public float vegetationWetness = 1f;
    [Header("Precipitation")]
    [Tooltip("Wind velocity in world X/Z, metres per second.")]
    public Vector2 wind = new Vector2(4.5f, 1.6f);
    [Range(10, 40)] public float fallSpeed = 23f;
    [Tooltip("How much horizontal camera motion affects streaks. Lower values steady the rain at speed.")]
    [Range(0, 1)] public float rainParallax = .34f;
    [Range(0, 9000)] public float dropsPerSecond = 4800f;
    [Range(0, 100)] public float splashesPerSecond = 56f;
    [Range(0, 200)] public float sprayPerWheel = 95f;
    [Min(10)] public float fullSprayKmh = 90f;
    [Range(0, 120)] public float mistPerFrontWheel = 78f;
    [Range(0, .4f)] public float frontMistOpacity = .19f;
    [Range(0, 120)] public float driftMistPerRearWheel = 100f;
    [Range(0, .4f)] public float driftMistOpacity = .22f;

    public bool Rainy => rainy;
    public void SetRainy(bool value) => rainy = value;

    private static readonly int WeatherId = Shader.PropertyToID("_CHWeather");
    private static readonly int FieldId = Shader.PropertyToID("_CHRainField");
    private static readonly int DetailId = Shader.PropertyToID("_CHWetDetail");
    private AlpineEndlessRoad course;
    private AlpineAtmosphere air;
    private Light sun;
    private float cover, wetness;
    private Color clearLight, clearSky, clearHorizon, clearGround, clearMist, clearHaze;
    private float clearIntensity, clearShadow, clearHazeDensity, clearMistDensity, clearHeight;
    private float clearScattering, clearShafts, clearRidge;
    private Quaternion clearRotation;
#if UNITY_EDITOR
    private bool settingsChanged;
    private void OnValidate() => settingsChanged = true;
#endif

    private void OnEnable()
    {
        course = GetComponent<AlpineEndlessRoad>();
        air = GetComponent<AlpineAtmosphere>();
    }

    private void CaptureDaylight()
    {
        sun = RenderSettings.sun;
        if (sun)
        {
            clearLight = sun.color;
            clearIntensity = sun.intensity;
            clearShadow = sun.shadowStrength;
            clearRotation = sun.transform.rotation;
        }
        clearSky = RenderSettings.ambientSkyColor;
        clearHorizon = RenderSettings.ambientEquatorColor;
        clearGround = RenderSettings.ambientGroundColor;
        clearMist = air.mistColor;
        clearHaze = air.hazeColor;
        clearHazeDensity = air.hazeDensity;
        clearMistDensity = air.mistDensity;
        clearHeight = air.mistHeight;
        clearScattering = air.sunScattering;
        clearShafts = air.valleySunShafts;
        clearRidge = air.ridgeMist;
    }

    private void BlendDaylight(float t, float night)
    {
        if (sun)
        {
            sun.color = Color.Lerp(Color.Lerp(clearLight, lightColor, t), moonColor, night);
            sun.intensity = Mathf.Lerp(Mathf.Lerp(clearIntensity, clearIntensity * sunlight, t),
                moonIntensity * (1 - t * .42f), night);
            sun.shadowStrength = Mathf.Lerp(Mathf.Lerp(clearShadow, shadowStrength, t), .36f - t * .2f, night);
            sun.transform.rotation = Quaternion.Slerp(clearRotation, Quaternion.Euler(moonElevation, moonAzimuth + 180, 0), night);
        }
        if (SceneManager.GetActiveScene() == gameObject.scene)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(Color.Lerp(clearSky, ambientSky, t), nightAmbient, night);
            RenderSettings.ambientEquatorColor = Color.Lerp(Color.Lerp(clearHorizon, ambientHorizon, t), nightAmbient * .77f, night);
            RenderSettings.ambientGroundColor = Color.Lerp(Color.Lerp(clearGround, ambientGround, t), nightAmbient * .48f, night);
        }
        if (!air) return;
        air.hazeColor = Color.Lerp(Color.Lerp(clearHaze, hazeColor, t), nightHaze, night);
        air.mistColor = Color.Lerp(Color.Lerp(clearMist, mistColor, t), nightMist, night);
        air.hazeDensity = Mathf.Lerp(Mathf.Lerp(clearHazeDensity, hazeDensity, t), nightHazeDensity * (1 + .3f*t), night);
        air.mistDensity = Mathf.Lerp(Mathf.Lerp(clearMistDensity, mistDensity, t), nightMistDensity * (1 + .45f*t), night);
        air.mistHeight = Mathf.Lerp(Mathf.Lerp(clearHeight, mistHeight, t), nightMistHeight, night);
        air.sunScattering = Mathf.Lerp(Mathf.Lerp(clearScattering, .03f, t), .015f, night);
        air.valleySunShafts = clearShafts * (1 - t) * (1 - night);
        air.ridgeMist = Mathf.Lerp(clearRidge, 1, Mathf.Max(t, night));
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        bool nightRequested = nightMode && course.tougeDownhill;
        if (!rainy && cover == 0 && wetness == 0 && !nightRequested && dusk == 0) return;
        // One baseline for both transitions, even when one reverses mid-fade.
        if (cover == 0 && dusk == 0 && (rainy || nightRequested)) CaptureDaylight();
        float previous = cover, previousDusk = dusk;
        cover = Mathf.MoveTowards(cover, rainy ? 1 : 0, dt / transitionSeconds);
        dusk = Mathf.MoveTowards(dusk, nightRequested ? 1 : 0, dt / nightTransitionSeconds);
        float night = Mathf.SmoothStep(0, 1, dusk);
        float overcast = Mathf.SmoothStep(0, 1, cover);
        float rain = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .92f, cover));
        bool updateLighting = cover != previous || dusk != previousDusk;
#if UNITY_EDITOR
        updateLighting |= settingsChanged && (night > 0 || cover > 0);
        settingsChanged = false;
#endif
        if (updateLighting) BlendDaylight(overcast, night);
        if (night > 0) UpdateNight(night);
        else if (previousDusk > 0) ReleaseNight();

        // Water lingers after the last drops. Reversing the toggle always
        // continues from the current amount, even halfway through drying.
        bool wasWet = wetness > 0;
        wetness = Mathf.MoveTowards(wetness, rain, dt / (rain > wetness ? soakSeconds : dryingSeconds));
        if (cover == 0 && wetness == 0)
        {
            if (previous > 0 || wasWet) ClearWeather();
            return;
        }

        // Period shared with the shader's wrapped noise lattice. Newly
        // streamed meshes automatically sample the same logical world.
        Vector3 origin = course.AtmosphereOrigin(1024);
        Shader.SetGlobalVector(FieldId, new Vector4(origin.x, origin.z, wind.x, wind.y));
        Shader.SetGlobalVector(DetailId, new Vector4(roadReflection, carDroplets, vegetationWetness, 0));
        Shader.SetGlobalVector(WeatherId, new Vector4(overcast, rain, wetness, puddleCoverage));
        if (drivingCamera && rainShader) UpdateParticles(dt, rain, course.driver);
    }

    private void ClearWeather()
    {
        Shader.SetGlobalVector(WeatherId, Vector4.zero);
        Shader.SetGlobalVector(FieldId, Vector4.zero);
        Shader.SetGlobalVector(DetailId, Vector4.zero);
        ReleaseParticles();
    }

    private void OnDisable()
    {
        if (cover > 0 || dusk > 0) BlendDaylight(0, 0);
        if (dusk > 0) ReleaseNight();
        cover = wetness = dusk = 0;
        ClearWeather();
    }
}
