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

    private void BlendDaylight(float t)
    {
        if (sun)
        {
            sun.color = Color.Lerp(clearLight, lightColor, t);
            sun.intensity = Mathf.Lerp(clearIntensity, clearIntensity * sunlight, t);
            sun.shadowStrength = Mathf.Lerp(clearShadow, shadowStrength, t);
        }
        if (SceneManager.GetActiveScene() == gameObject.scene)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(clearSky, ambientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(clearHorizon, ambientHorizon, t);
            RenderSettings.ambientGroundColor = Color.Lerp(clearGround, ambientGround, t);
        }
        if (!air) return;
        air.hazeColor = Color.Lerp(clearHaze, hazeColor, t);
        air.mistColor = Color.Lerp(clearMist, mistColor, t);
        air.hazeDensity = Mathf.Lerp(clearHazeDensity, hazeDensity, t);
        air.mistDensity = Mathf.Lerp(clearMistDensity, mistDensity, t);
        air.mistHeight = Mathf.Lerp(clearHeight, mistHeight, t);
        air.sunScattering = Mathf.Lerp(clearScattering, .03f, t);
        air.valleySunShafts = clearShafts * (1 - t);
        air.ridgeMist = Mathf.Lerp(clearRidge, 1, t);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0 || (!rainy && cover == 0 && wetness == 0)) return;
        if (cover == 0 && rainy) CaptureDaylight();
        float previous = cover;
        cover = Mathf.MoveTowards(cover, rainy ? 1 : 0, dt / transitionSeconds);
        float overcast = Mathf.SmoothStep(0, 1, cover);
        float rain = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .92f, cover));
        if (cover != previous) BlendDaylight(overcast);

        // Water lingers after the last drops. Reversing the toggle always
        // continues from the current amount, even halfway through drying.
        wetness = Mathf.MoveTowards(wetness, rain, dt / (rain > wetness ? soakSeconds : dryingSeconds));
        if (cover == 0 && wetness == 0)
        {
            ClearWeather();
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
        if (cover > 0) BlendDaylight(0);
        cover = wetness = 0;
        ClearWeather();
    }
}
