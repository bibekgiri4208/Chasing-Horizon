using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(ArcadeCarController))]
[DefaultExecutionOrder(40)]
public sealed class CarBrakeLights : MonoBehaviour
{
    [Header("Authored Unity lights and fitted lenses")]
    [SerializeField] private MeshRenderer lenses;
    [SerializeField] private Light[] brakeLights;
    [SerializeField] private LensFlareComponentSRP[] sourceGlows;

    [Header("Lens surface (nearby illumination comes from the Unity Lights)")]
    [SerializeField, ColorUsage(false, true)] private Color emissionColor = new Color(1f, 0.008f, 0.002f);
    [SerializeField, Min(0f)] private float brakeEmission = 1.8f;

    [Header("Lamp fade, in seconds")]
    [SerializeField, Min(0.01f)] private float fadeInDuration = 0.14f;
    [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.28f;

    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private ArcadeCarController car;
    private MaterialPropertyBlock properties;
    private float[] lightIntensities, glowIntensities;
    private float activation, brightness;
    private int resetRevision;

    public bool IsLit => brightness > 0.001f;
    public float Brightness => brightness;

    private void Awake()
    {
        car = GetComponent<ArcadeCarController>();
        resetRevision = car.ResetRevision;
        properties = new MaterialPropertyBlock();
        // The maximum intensities/ranges/cones/shadows live on ordinary Unity
        // Light components in the prefab, visible and editable before Play Mode.
        lightIntensities = new float[brakeLights == null ? 0 : brakeLights.Length];
        for (int i = 0; i < lightIntensities.Length; i++)
            if (brakeLights[i] != null) lightIntensities[i] = brakeLights[i].intensity;
        glowIntensities = new float[sourceGlows == null ? 0 : sourceGlows.Length];
        for (int i = 0; i < glowIntensities.Length; i++)
            if (sourceGlows[i] != null) glowIntensities[i] = sourceGlows[i].intensity;
    }

    private void OnEnable()
    {
        if (lenses == null || brakeLights == null || brakeLights.Length == 0)
        {
            Debug.LogWarning("Assign the fitted lenses and the prefab's Unity brake lights.", this);
            enabled = false;
            return;
        }
        ForceOff();
    }

    private void LateUpdate()
    {
        UpdateLights(Time.deltaTime);
    }

    private void UpdateLights(float dt)
    {
        if (car == null || lenses == null || properties == null || dt <= 0f) return;
        if (resetRevision != car.ResetRevision)
        {
            resetRevision = car.ResetRevision;
            ForceOff();
        }
        bool braking = car.isActiveAndEnabled && (car.IsBraking || car.IsHandbraking);
        float duration = braking ? fadeInDuration : fadeOutDuration;
        activation = Mathf.MoveTowards(activation, braking ? 1f : 0f, dt / Mathf.Max(0.01f, duration));
        // Smooth endpoints, continuous brightness when the pedal is tapped or
        // reapplied mid-fade. All three outputs share the same fade envelope.
        brightness = Mathf.SmoothStep(0f, 1f, activation);
        ApplyBrightness();
    }

    private void ApplyBrightness()
    {
        if (lenses == null || properties == null) return;
        Color radiance = emissionColor * (brakeEmission * brightness);
        lenses.GetPropertyBlock(properties);
        // Already-linear emission; SetColor would apply another sRGB conversion.
        properties.SetVector(EmissionColor, new Vector4(radiance.r, radiance.g, radiance.b, 1f));
        lenses.SetPropertyBlock(properties);
        for (int i = 0; i < lightIntensities.Length; i++)
        {
            Light light = brakeLights[i];
            if (light == null) continue;
            light.intensity = lightIntensities[i] * brightness;
            light.enabled = brightness > 0.0001f && lightIntensities[i] > 0f;
        }
        for (int i = 0; i < glowIntensities.Length; i++)
        {
            LensFlareComponentSRP glow = sourceGlows[i];
            if (glow == null) continue;
            glow.intensity = glowIntensities[i] * brightness;
            glow.enabled = brightness > 0.0001f && glowIntensities[i] > 0f;
        }
    }

    private void ForceOff()
    {
        activation = brightness = 0f;
        ApplyBrightness();
    }

    private void OnDisable()
    {
        // Object/component disable and reset are cleanup, not a pedal release.
        ForceOff();
    }
}
