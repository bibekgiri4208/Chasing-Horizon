using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Visual only: consumes the controller's existing suspension contacts. No extra
// wheel raycasts, artificial wheelspin or changes to driving forces.
[DisallowMultipleComponent]
[RequireComponent(typeof(ArcadeCarController))]
[DefaultExecutionOrder(30)]
public sealed class TireSmoke : MonoBehaviour
{
    [Header("Slip and tire heat")]
    [SerializeField, Min(1f)] private float minimumSpeedKmh = 12f;
    [SerializeField, Range(1f, 45f)] private float startSlipAngle = 10f;
    [SerializeField, Min(0.1f)] private float minimumLateralSpeed = 1.2f;
    [SerializeField, Min(0.1f)] private float heatBuildRate = 1.3f;
    [SerializeField, Min(0.1f)] private float heatCoolRate = 0.65f;
    [SerializeField] private LayerMask smokeLayers = ~0;
    [Tooltip("Off by default: grass/terrain should produce dust, not white tire smoke.")]
    [SerializeField] private bool smokeOnTerrain;

    [Header("World-space plume")]
    [SerializeField] private Material smokeMaterial;
    [SerializeField, Range(10f, 150f)] private float particlesPerSecondPerTire = 100f;
    [SerializeField, Range(64, 1200)] private int maximumParticlesPerTire = 600;
    [SerializeField, Range(1f, 6f)] private float lifetime = 2.6f;
    [SerializeField, Range(0.1f, 1f)] private float initialSize = 0.55f;
    [SerializeField] private Color smokeTint = new Color(0.88f, 0.89f, 0.9f, 0.95f);
    [SerializeField] private Vector3 wind = new Vector3(0.22f, 0f, 0.08f);

    private sealed class Emitter
    {
        public ParticleSystem particles;
        public ParticleSystem source;
        public float heat, remainder, sourceRemainder;
        public Vector3 previousPoint;
        public bool hasPoint, sliding;
    }

    private readonly Emitter[] emitters = { new Emitter(), new Emitter() };
    private ArcadeCarController car;
    private GameObject smokeObject;
    private Material runtimeMaterial;
    private Texture2D cloudTexture;
    private int resetRevision;

    private void Awake()
    {
        car = GetComponent<ArcadeCarController>();
        resetRevision = car.ResetRevision;
    }

    private bool EnsureParticles()
    {
        if (smokeObject != null) return true;
        if (smokeMaterial == null)
        {
            Debug.LogWarning("Assign a tire smoke material to enable drift smoke.", this);
            enabled = false;
            return false;
        }

        cloudTexture = CreateCloudTexture();
        runtimeMaterial = new Material(smokeMaterial) { name = "Tire smoke - " + name, hideFlags = HideFlags.DontSave };
        runtimeMaterial.SetTexture("_BaseMap", cloudTexture);
        smokeObject = new GameObject("Tire Smoke - " + name) { hideFlags = HideFlags.DontSave };
        SceneManager.MoveGameObjectToScene(smokeObject, gameObject.scene);
        for (int i = 0; i < emitters.Length; i++)
        {
            string side = i == 0 ? "Rear left" : "Rear right";
            emitters[i].particles = CreateEmitter(side + " - rolling plume", false);
            emitters[i].source = CreateEmitter(side + " - fresh tire smoke", true);
        }
        return true;
    }

    private ParticleSystem CreateEmitter(string emitterName, bool fresh)
    {
        var emitterObject = new GameObject(emitterName);
        emitterObject.transform.SetParent(smokeObject.transform, false);
        var particles = emitterObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = fresh ? 96 : maximumParticlesPerTire;
        main.startLifetime = fresh ? new ParticleSystem.MinMaxCurve(0.18f, 0.32f)
            : new ParticleSystem.MinMaxCurve(lifetime * 0.8f, lifetime * 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(initialSize * (fresh ? 0.45f : 0.75f), initialSize * (fresh ? 0.8f : 1.25f));
        main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        main.startSpeed = 0f;
        main.startColor = smokeTint;
        main.gravityModifier = fresh ? 0f : -0.035f;
        var emission = particles.emission;
        emission.enabled = false; // Contact-distance interpolation below owns emission.
        var shape = particles.shape;
        shape.enabled = false;

        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, fresh
            ? new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(1f, 1.8f))
            : new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.12f, 2f), new Keyframe(0.5f, 3.8f), new Keyframe(1f, 5.5f)));
        var color = particles.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.92f, 0.95f), 1f) },
            fresh
                ? new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0.7f, 0.12f),
                    new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) }
                : new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.7f, 0.035f),
                    new GradientAlphaKey(0.5f, 0.3f), new GradientAlphaKey(0.18f, 0.7f), new GradientAlphaKey(0f, 1f) });
        color.color = new ParticleSystem.MinMaxGradient(fade);

        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = wind.x;
        velocity.y = wind.y + (fresh ? 0.1f : 0.55f);
        velocity.z = wind.z;
        var drag = particles.limitVelocityOverLifetime;
        drag.enabled = true;
        // Fresh smoke briefly shares the tire's momentum. An immediate 2.5 m/s
        // speed cap detached the old effect from a car travelling at 20+ m/s.
        drag.limit = 60f;
        drag.dampen = 0f;
        drag.drag = fresh ? 0.8f : 0.85f;
        var noise = particles.noise;
        noise.enabled = !fresh;
        noise.quality = ParticleSystemNoiseQuality.Medium;
        noise.separateAxes = true;
        var turbulence = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 0.5f), new Keyframe(1f, 1f));
        noise.strengthX = new ParticleSystem.MinMaxCurve(0.55f, turbulence);
        noise.strengthY = new ParticleSystem.MinMaxCurve(0.22f, turbulence);
        noise.strengthZ = new ParticleSystem.MinMaxCurve(0.55f, turbulence);
        noise.frequency = 0.55f;
        noise.scrollSpeed = 0.22f;
        noise.damping = true;
        var rotation = particles.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = runtimeMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.maxParticleSize = 0.6f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        particles.Play();
        return particles;
    }

    private void LateUpdate()
    {
        UpdateSmoke(Time.deltaTime);
    }

    private void UpdateSmoke(float dt)
    {
        if (car == null || dt <= 0f) return;
        if (car.ResetRevision != resetRevision)
        {
            resetRevision = car.ResetRevision;
            ResetEmitters(true);
            return;
        }
        // Render order is controller (0), smoke (30), chase camera (100). Tire
        // visuals have now been posed using the interpolated Rigidbody transform.
        for (int i = 0; i < emitters.Length; i++)
        {
            Emitter emitter = emitters[i];
            if (!car.isActiveAndEnabled || !car.TryGetWheelContact(i + 2, out ArcadeCarController.WheelContact contact)
                || !CanSmoke(contact)
                || !car.TryGetWheelVisualContact(i + 2, out Vector3 visualContact, out float radius))
            {
                emitter.heat = Mathf.MoveTowards(emitter.heat, 0f, heatCoolRate * dt);
                emitter.remainder = emitter.sourceRemainder = 0f;
                emitter.hasPoint = emitter.sliding = false;
                continue;
            }

            Vector3 forward = Vector3.ProjectOnPlane(car.transform.forward, contact.normal).normalized;
            Vector3 right = Vector3.Cross(contact.normal, forward);
            float longitudinal = Mathf.Abs(Vector3.Dot(contact.velocity, forward));
            float lateral = Mathf.Abs(Vector3.Dot(contact.velocity, right));
            float angle = Mathf.Atan2(lateral, Mathf.Max(0.5f, longitudinal)) * Mathf.Rad2Deg;
            bool sliding = angle >= (emitter.sliding ? startSlipAngle * 0.7f : startSlipAngle)
                && lateral >= minimumLateralSpeed * (emitter.sliding ? 0.75f : 1f);
            emitter.sliding = (sliding || car.IsHandbraking) && contact.velocity.magnitude * 3.6f >= minimumSpeedKmh;
            float slip = Mathf.InverseLerp(startSlipAngle, Mathf.Max(startSlipAngle + 1f, 32f), angle)
                * Mathf.InverseLerp(minimumLateralSpeed, minimumLateralSpeed + 3f, lateral);
            if (car.IsHandbraking)
                slip = Mathf.Max(slip, Mathf.InverseLerp(3f, 15f, longitudinal) * 0.65f);
            float speed = Mathf.InverseLerp(minimumSpeedKmh, minimumSpeedKmh + 16f, contact.velocity.magnitude * 3.6f);
            float strength = slip * speed;
            emitter.heat = Mathf.MoveTowards(emitter.heat, strength,
                (strength > emitter.heat ? heatBuildRate : heatCoolRate) * dt);
            // Heat thickens an already visible source, rather than delaying all
            // visible smoke until the car has travelled several metres away.
            float intensity = emitter.sliding ? Mathf.Lerp(0.5f, 1f, emitter.heat) * Mathf.Lerp(0.65f, 1f, slip) : 0f;
            // Roll out from the back/outboard edge of the tread, not inside the
            // wheel/fender where the chassis hides the entire fresh-smoke layer.
            Vector3 origin = visualContact + contact.normal * Mathf.Max(0.14f, radius * 0.8f)
                - forward * (radius * 0.4f) + right * ((i == 0 ? -1f : 1f) * contact.width * 0.25f);
            if (intensity > 0.01f && EnsureParticles())
            {
                if (!emitter.particles.isPlaying) emitter.particles.Play();
                if (!emitter.source.isPlaying) emitter.source.Play();
                // Limit catch-up after a long frame; don't scatter a line of
                // ancient smoke across an entire hitch/teleport.
                float emissionDt = Mathf.Min(dt, 0.05f);
                emitter.remainder += particlesPerSecondPerTire * intensity * emissionDt;
                emitter.sourceRemainder += particlesPerSecondPerTire * 0.65f * intensity * emissionDt;
                if (!emitter.hasPoint)
                {
                    emitter.remainder = Mathf.Max(1f, emitter.remainder);
                    emitter.sourceRemainder = Mathf.Max(1f, emitter.sourceRemainder);
                }
                int count = Mathf.FloorToInt(emitter.remainder);
                emitter.remainder -= count;
                Vector3 from = emitter.hasPoint && dt < 0.1f && Vector3.Distance(emitter.previousPoint, origin) < 3f
                    ? emitter.previousPoint : origin;
                for (int p = 0; p < count; p++)
                {
                    Vector3 point = Vector3.Lerp(from, origin, (p + 1f) / count);
                    Emit(emitter.particles, point, contact, right, false);
                }
                int sourceCount = Mathf.FloorToInt(emitter.sourceRemainder);
                emitter.sourceRemainder -= sourceCount;
                for (int p = 0; p < sourceCount; p++)
                    Emit(emitter.source, Vector3.Lerp(from, origin, (p + 1f) / sourceCount), contact, right, true);
            }
            else
                emitter.remainder = emitter.sourceRemainder = 0f;
            emitter.previousPoint = origin;
            emitter.hasPoint = intensity > 0.01f;
        }
    }

    private static void Emit(ParticleSystem particles, Vector3 point, ArcadeCarController.WheelContact contact, Vector3 right, bool fresh)
    {
        particles.Emit(new ParticleSystem.EmitParams
        {
            position = point + right * Random.Range(-contact.width, contact.width) * 0.2f,
            velocity = contact.velocity * (fresh ? Random.Range(0.85f, 1f) : Random.Range(0.35f, 0.5f))
                + contact.normal * (fresh ? Random.Range(0.25f, 0.45f) : Random.Range(0.9f, 1.3f))
                + right * Random.Range(-0.18f, 0.18f)
        }, 1);
    }

    private bool CanSmoke(ArcadeCarController.WheelContact contact)
    {
        return contact.surface != null && contact.load > 1f
            && (smokeOnTerrain || !(contact.surface is TerrainCollider))
            && (smokeLayers.value & (1 << contact.surface.gameObject.layer)) != 0;
    }

    private static Texture2D CreateCloudTexture()
    {
        // A soft, non-circular density field, generated once per car. Texture
        // sampling is much cheaper than evaluating fractal noise per smoke pixel.
        const int resolution = 128;
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, true, true)
        {
            name = "Soft turbulent tire smoke", wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave
        };
        var pixels = new Color[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 uv = new Vector2(x / (resolution - 1f), y / (resolution - 1f));
            float coarse = Mathf.PerlinNoise(uv.x * 3.2f + 7.3f, uv.y * 3.2f + 1.8f);
            float detail = Mathf.PerlinNoise(uv.x * 6.5f + 2.7f, uv.y * 6.5f + 8.1f);
            float fine = Mathf.PerlinNoise(uv.x * 12f + 4.5f, uv.y * 12f + 3.2f);
            float density = coarse * 0.6f + detail * 0.28f + fine * 0.12f;
            float radius = (uv - Vector2.one * 0.5f).magnitude * 2f;
            float edge = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(0.25f, 1f, radius + (coarse - 0.5f) * 0.2f));
            float alpha = edge * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, density));
            pixels[y * resolution + x] = new Color(density, density, density, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply(true, true);
        return texture;
    }

    private void ResetEmitters(bool clear)
    {
        foreach (Emitter emitter in emitters)
        {
            emitter.heat = emitter.remainder = emitter.sourceRemainder = 0f;
            emitter.hasPoint = emitter.sliding = false;
            if (emitter.particles != null)
                emitter.particles.Stop(false, clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
            if (emitter.source != null)
                emitter.source.Stop(false, clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void OnDisable()
    {
        // The detached world-space clouds finish fading even when the car is hidden.
        ResetEmitters(false);
    }

    private void OnDestroy()
    {
        if (Application.isPlaying)
        {
            if (smokeObject != null) Destroy(smokeObject);
            if (runtimeMaterial != null) Destroy(runtimeMaterial);
            if (cloudTexture != null) Destroy(cloudTexture);
        }
        else
        {
            if (smokeObject != null) DestroyImmediate(smokeObject);
            if (runtimeMaterial != null) DestroyImmediate(runtimeMaterial);
            if (cloudTexture != null) DestroyImmediate(cloudTexture);
        }
    }
}
