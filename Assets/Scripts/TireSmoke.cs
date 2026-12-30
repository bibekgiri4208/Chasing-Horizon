using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Visual only: consumes the controller's existing suspension contacts. No extra
// wheel raycasts, artificial wheelspin or changes to driving forces.
[DisallowMultipleComponent]
[RequireComponent(typeof(ArcadeCarController))]
[DefaultExecutionOrder(30)]
public sealed partial class TireSmoke : MonoBehaviour
{
    [Header("Slip and tire heat")]
    [SerializeField, Min(1f)] private float minimumSpeedKmh = 12f;
    [SerializeField, Range(1f, 45f)] private float startSlipAngle = 10f;
    [SerializeField, Min(0.1f)] private float minimumLateralSpeed = 1.2f;
    [SerializeField, Min(0.1f)] private float heatBuildRate = 1.3f;
    [SerializeField, Min(0.1f)] private float heatCoolRate = 0.65f;
    [Tooltip("Allowed layers for both road smoke and off-road dust/grass.")]
    [SerializeField] private LayerMask smokeLayers = ~0;

    [Header("World-space plume")]
    [SerializeField] private Material smokeMaterial;
    [SerializeField, Range(10f, 150f)] private float particlesPerSecondPerTire = 18f;
    [SerializeField, Range(64, 1200)] private int maximumParticlesPerTire = 80;
    [SerializeField, Range(1f, 6f)] private float lifetime = 1.55f;
    [SerializeField, Range(0.1f, 1f)] private float initialSize = 0.48f;
    [SerializeField] private Color smokeTint = Color.white;
    [SerializeField] private Vector3 wind = new Vector3(0.22f, 0f, 0.08f);

    private sealed class Emitter
    {
        public float heat, remainder, sourceRemainder, wetSlide;
        public Vector3 previousPoint;
        public bool hasPoint, sliding;
        public Collider surface;
        public TireEffectSurface.Kind surfaceKind;
    }

    private readonly Emitter[] emitters = { new Emitter(), new Emitter() };
    private static readonly List<ParticleSystemVertexStream> SmokeStreams = new List<ParticleSystemVertexStream>
    {
        ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color
    };
    private static readonly HashSet<TireSmoke> LiveSources = new HashSet<TireSmoke>();
    // Only road smoke uses the screen-space ink pass. Soft dust and tiny
    // clippings have their own materials and must not get smoke outlines.
    internal static bool HasVisibleParticles
    {
        get
        {
            foreach (var source in LiveSources)
                if ((source.plume && source.plume.particleCount > 0) ||
                    (source.freshSmoke && source.freshSmoke.particleCount > 0)) return true;
            return false;
        }
    }
    private Mesh[] puffMeshes;
    private ParticleSystem plume, freshSmoke;
    private Material freshMaterial;
    private ArcadeCarController car;
    private GameObject smokeObject;
    private int resetRevision;
    private bool wetRoad;

    // Weather reads this after the tire pass, using the same slip thresholds,
    // hysteresis and road classification as the dry effect.
    internal float WetSlide(int rearIndex) => isActiveAndEnabled ? emitters[rearIndex].wetSlide : 0f;

    internal void SetWetRoad(bool wet)
    {
        if (wetRoad == wet) return;
        wetRoad = wet;
        if (wet)
        {
            if (plume) plume.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (freshSmoke) freshSmoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        foreach (var emitter in emitters)
        {
            emitter.wetSlide = 0;
            if (emitter.surfaceKind != TireEffectSurface.Kind.Road) continue;
            emitter.hasPoint = false;
            emitter.heat = emitter.remainder = emitter.sourceRemainder = 0;
        }
    }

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

        smokeObject = new GameObject("Tire Smoke - " + name) { hideFlags = HideFlags.DontSave };
        SceneManager.MoveGameObjectToScene(smokeObject, gameObject.scene);
        puffMeshes = new[] { ToonSmokeMesh.Create(0), ToonSmokeMesh.Create(1), ToonSmokeMesh.Create(2) };
        // One renderer per layer, shared by both tires. Fix the layer order as
        // well: the camera must not swap the trail and the contact puffs.
        freshMaterial = new Material(smokeMaterial) { hideFlags = HideFlags.DontSave };
        freshMaterial.renderQueue = smokeMaterial.renderQueue + 1;
        plume = CreateEmitter("Rolling plume", false);
        freshSmoke = CreateEmitter("Fresh tire smoke", true);
        LiveSources.Add(this);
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
        main.maxParticles = emitters.Length * (fresh ? 24 : maximumParticlesPerTire);
        main.startLifetime = fresh ? new ParticleSystem.MinMaxCurve(0.18f, 0.32f)
            : new ParticleSystem.MinMaxCurve(lifetime * 0.8f, lifetime * 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(initialSize * (fresh ? 0.45f : 0.75f), initialSize * (fresh ? 0.8f : 1.25f));
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        main.startRotationY = main.startRotationX;
        main.startRotationZ = main.startRotationX;
        main.startSpeed = 0f;
        main.startColor = smokeTint;
        main.gravityModifier = fresh ? 0f : -0.035f;
        var emission = particles.emission;
        emission.enabled = false; // Contact-distance interpolation below owns emission.
        var shape = particles.shape;
        shape.enabled = false;
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        // Keep the cel fill readable as the cloud contracts, then disappear
        // at zero size instead of leaving behind a large transparent puff.
        size.size = new ParticleSystem.MinMaxCurve(1f, fresh
            ? new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(.43f, 1.28f),
                new Keyframe(.75f, .70f, -2.8f, -2.8f), new Keyframe(1f, 0f))
            : new AnimationCurve(new Keyframe(0f, 0.42f, 6.4f, 6.4f),
                new Keyframe(.20f, 1.65f, 3.1f, 3.1f), new Keyframe(.50f, 2.45f),
                new Keyframe(.76f, 1.7f, -5.9f, -5.9f), new Keyframe(1f, 0f)));
        var color = particles.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.92f, 0.95f), 1f) },
            fresh
                ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.76f, .12f),
                    new GradientAlphaKey(.68f, .89f), new GradientAlphaKey(0f, 1f) }
                : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.91f, .09f),
                    new GradientAlphaKey(.80f, .89f), new GradientAlphaKey(0f, 1f) });
        color.color = new ParticleSystem.MinMaxGradient(fade);

        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = wind.x;
        velocity.y = wind.y + (fresh ? 0.09f : 0.22f);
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
        noise.strengthX = new ParticleSystem.MinMaxCurve(0.28f, turbulence);
        noise.strengthY = new ParticleSystem.MinMaxCurve(0.12f, turbulence);
        noise.strengthZ = new ParticleSystem.MinMaxCurve(0.28f, turbulence);
        noise.frequency = 0.55f;
        noise.scrollSpeed = 0.22f;
        noise.damping = true;
        var rotation = particles.rotationOverLifetime;
        rotation.enabled = true;
        rotation.separateAxes = true;
        rotation.x = new ParticleSystem.MinMaxCurve(-.85f, .85f);
        rotation.y = new ParticleSystem.MinMaxCurve(-.65f, .65f);
        rotation.z = new ParticleSystem.MinMaxCurve(-.95f, .95f);

        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = fresh ? freshMaterial : smokeMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.SetMeshes(puffMeshes);
        renderer.enableGPUInstancing = false; // use Unity's mesh particle vertex streams
        renderer.SetActiveVertexStreams(SmokeStreams);
        // Age does not change the relative draw order of existing puffs as a
        // drift crosses its own trail, unlike sorting by distance to the camera.
        renderer.sortMode = ParticleSystemSortMode.YoungestInFront;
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
            emitter.wetSlide = 0;
            if (!car.isActiveAndEnabled || !car.TryGetWheelContact(i + 2, out ArcadeCarController.WheelContact contact)
                || car.Water?.Submerged(i + 2) == true || !CanEmit(contact)
                || !car.TryGetWheelVisualContact(i + 2, out Vector3 visualContact, out float radius))
            {
                emitter.heat = Mathf.MoveTowards(emitter.heat, 0f, heatCoolRate * dt);
                emitter.remainder = emitter.sourceRemainder = 0f;
                emitter.hasPoint = emitter.sliding = false;
                emitter.surface = null;
                continue;
            }

            if (emitter.surface != contact.surface)
            {
                emitter.surface = contact.surface;
                emitter.surfaceKind = TireEffectSurface.Resolve(contact.surface);
                emitter.heat = emitter.remainder = emitter.sourceRemainder = 0f;
                emitter.hasPoint = emitter.sliding = false;
            }
            if (emitter.surfaceKind == TireEffectSurface.Kind.None)
                continue;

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
            float burnout = emitter.surfaceKind == TireEffectSurface.Kind.Road
                ? Mathf.InverseLerp(.8f, 3.5f, car.BurnoutSlipMps) : 0f;
            float strength = Mathf.Max(slip * speed, burnout);
            emitter.heat = Mathf.MoveTowards(emitter.heat, strength,
                (strength > emitter.heat ? heatBuildRate : heatCoolRate) * dt);
            // Heat thickens an already visible source, rather than delaying all
            // visible smoke until the car has travelled several metres away.
            float intensity = emitter.sliding ? Mathf.Lerp(0.5f, 1f, emitter.heat) * Mathf.Lerp(0.65f, 1f, slip) : 0f;
            if (wetRoad && emitter.surfaceKind == TireEffectSurface.Kind.Road)
            {
                emitter.wetSlide = intensity;
                continue;
            }
            intensity = Mathf.Max(intensity, burnout * Mathf.Lerp(.56f, .92f, emitter.heat));
            // Use the rendered tire's horizontal position but the actual support
            // plane's height. A sliding tire sheds smoke at the trailing edge of
            // its footprint, including when the direction of travel is sideways.
            Vector3 patch = contact.point + Vector3.ProjectOnPlane(visualContact - contact.point, contact.normal);
            Vector3 travelDirection = burnout > 0f ? forward : contact.velocity.normalized;
            Vector3 origin = patch - travelDirection * (radius * 0.34f)
                + right * ((i == 0 ? -1f : 1f) * contact.width * 0.22f)
                + contact.normal * Mathf.Clamp(radius * 0.055f, 0.006f, 0.018f);
            if (intensity > 0.01f && EnsureParticles())
            {
                // Limit catch-up after a long frame; don't scatter a line of
                // ancient smoke across an entire hitch/teleport.
                bool continuous = emitter.hasPoint && dt < 0.1f && (origin - emitter.previousPoint).sqrMagnitude < 9f;
                Vector3 from = continuous ? emitter.previousPoint : origin;
                if (emitter.surfaceKind == TireEffectSurface.Kind.Road)
                {
                    if (!plume.isPlaying) plume.Play();
                    if (!freshSmoke.isPlaying) freshSmoke.Play();
                    float births = particlesPerSecondPerTire * intensity * Mathf.Min(dt, 0.05f);
                    // Keep the drift cloud lower and thinner without changing contact puffs or burnouts.
                    bool lowPlume = sliding && !car.IsBurningOut;
                    float plumeBirths = lowPlume ? births * .85f : births;
                    Vector3 wake = -forward * burnout;
                    EmitAlongPatch(plume, ref emitter.remainder, plumeBirths, continuous, from, origin, contact, right, wake, false, lowPlume, dt);
                    EmitAlongPatch(freshSmoke, ref emitter.sourceRemainder, births * 1.65f, continuous, from, origin, contact, right, wake, true, false, dt);
                }
                else
                    EmitOffroad(emitter, intensity, continuous, from, origin, contact, right, dt);
            }
            else
                emitter.remainder = emitter.sourceRemainder = 0f;
            emitter.previousPoint = origin;
            emitter.hasPoint = intensity > 0.01f;
        }
    }

    private static void EmitAlongPatch(ParticleSystem particles, ref float carry, float births, bool continuous,
        Vector3 from, Vector3 origin, ArcadeCarController.WheelContact contact, Vector3 right, Vector3 wake,
        bool fresh, bool lowPlume, float dt)
    {
        // Preserve sub-frame emission phase. Putting a single birth at the end of
        // whichever frame crossed the threshold makes the trail bunch and skip.
        births *= MenuSettings.Emission;
        float previous = continuous ? carry : 1f;
        int count = Mathf.FloorToInt(previous + births);
        carry = previous + births - count;
        for (int i = 0; i < count; i++)
        {
            float fraction = Mathf.Clamp01((1f + i - previous) / births);
            Vector3 point = Vector3.Lerp(from, origin, fraction);
            Vector3 carryVelocity = contact.velocity * (fresh ? Random.Range(0.79f, 0.87f) : Random.Range(0.36f, 0.44f));
            carryVelocity += wake * (fresh ? .55f : Random.Range(1f, 1.55f));
            if (continuous) point += carryVelocity * ((1f - fraction) * dt);
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = point + contact.normal * (fresh ? .045f : lowPlume ? .055f : .09f)
                    + right * Random.Range(-0.22f, 0.22f) * contact.width,
                velocity = carryVelocity + contact.normal * (fresh ? Random.Range(.12f, .20f)
                    : lowPlume ? Random.Range(.16f, .29f) : Random.Range(.42f, .62f))
            }, 1);
        }
    }

    private bool CanEmit(ArcadeCarController.WheelContact contact)
    {
        return contact.surface != null && contact.load > 1f
            && (smokeLayers.value & (1 << contact.surface.gameObject.layer)) != 0;
    }

    private void ResetEmitters(bool clear)
    {
        foreach (Emitter emitter in emitters)
        {
            emitter.heat = emitter.remainder = emitter.sourceRemainder = emitter.wetSlide = 0f;
            emitter.hasPoint = emitter.sliding = false;
            emitter.surface = null;
            emitter.surfaceKind = TireEffectSurface.Kind.None;
        }
        var stop = clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting;
        if (plume) plume.Stop(false, stop);
        if (freshSmoke) freshSmoke.Stop(false, stop);
        if (dust) dust.Stop(false, stop);
        if (grass) grass.Stop(false, stop);
    }

    private void OnDisable()
    {
        // The detached world-space clouds finish fading even when the car is hidden.
        ResetEmitters(false);
    }

    private void OnDestroy()
    {
        LiveSources.Remove(this);
        if (Application.isPlaying)
        {
            if (smokeObject != null) Destroy(smokeObject);
            if (freshMaterial) Destroy(freshMaterial);
            if (puffMeshes != null) foreach (Mesh mesh in puffMeshes) Destroy(mesh);
            if (grassMesh) Destroy(grassMesh);
        }
        else
        {
            if (smokeObject != null) DestroyImmediate(smokeObject);
            if (freshMaterial) DestroyImmediate(freshMaterial);
            if (puffMeshes != null) foreach (Mesh mesh in puffMeshes) DestroyImmediate(mesh);
            if (grassMesh) DestroyImmediate(grassMesh);
        }
    }
}
