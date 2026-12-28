using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(40)]
[DisallowMultipleComponent]
public sealed class ExhaustAfterfire : MonoBehaviour
{
    [SerializeField] private Vector3[] outlets;
    private Vector3[] outletDirections;
    [SerializeField] private Material glow;

    private ArcadeCarController car;
    private CarEngineAudio engineAudio;
    private ParticleSystem sparks;
    private FlamePacket[] flames;
    private Mesh flameMesh;
    private MaterialPropertyBlock flameProperties;
    private Light spill;
    private const int SparkLimit = 48;
    private const float DetonationFeedInterval = .075f;
    private static readonly int FlameMode = Shader.PropertyToID("_FlameMode");
    private static readonly int FlameShape = Shader.PropertyToID("_FlameShape");
    private static readonly int BurstAge = Shader.PropertyToID("_BurstAge");
    private static readonly int BurstAxis = Shader.PropertyToID("_BurstAxis");
    private readonly ParticleSystem.Particle[] live = new ParticleSystem.Particle[SparkLimit];
    private readonly System.Random random = new System.Random();
    private float delay;
    private float flameFeedDelay;
    private int revision;
    private int detonationSequence;
    private bool wasHandbraking;
    private bool feedingDetonation;
    private int nextPacket;

    private sealed class FlamePacket
    {
        public MeshRenderer renderer;
        public Vector3 origin, carry, jet, lift, outlet, outletDirection;
        public float age, lifetime, size, elongation, seed;
        public bool flash;
    }

    public Vector3[] GetOutletPositions() => outlets == null ? System.Array.Empty<Vector3>() : (Vector3[])outlets.Clone();

    public Vector3[] GetOutletDirections()
    {
        var directions = new Vector3[outlets == null ? 0 : outlets.Length];
        for (int i = 0; i < directions.Length; i++)
            directions[i] = outletDirections != null && i < outletDirections.Length &&
                outletDirections[i].sqrMagnitude > .001f ? outletDirections[i].normalized : Vector3.back;
        return directions;
    }

    public void SetOutletPositions(Vector3[] positions, Vector3[] directions = null)
    {
        Clear();
        ReleaseEffects();
        outlets = positions == null ? System.Array.Empty<Vector3>() : (Vector3[])positions.Clone();
        outletDirections = directions == null ? null : (Vector3[])directions.Clone();
    }

    private void Awake()
    {
        // A display-only prefab instance must never gain a driver through a visual effect.
        if (!TryGetComponent(out car)) enabled = false;
        else
        {
            revision = car.ResetRevision;
            TryGetComponent(out engineAudio);
        }
    }

    private void LateUpdate()
    {
        if (!car.isActiveAndEnabled || revision != car.ResetRevision)
        {
            revision = car.ResetRevision;
            Clear();
            return;
        }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool handbraking = car.IsHandbraking;
        bool pressed = handbraking && !wasHandbraking;
        wasHandbraking = handbraking;
        if (!glow || outlets == null || outlets.Length == 0) return;

        float remaining = engineAudio ? engineAudio.HandbrakeDetonationRemaining : 0f;
        float opacity = 1f;
        if (remaining > 0f)
        {
            if (flames == null) CreateEffects();
            feedingDetonation = true;
            float rev = Mathf.InverseLerp(1800f, 6200f, car.EngineRpm);
            flameFeedDelay -= Time.unscaledDeltaTime;
            if (engineAudio.HandbrakeDetonationSequence != detonationSequence)
            {
                detonationSequence = engineAudio.HandbrakeDetonationSequence;
                for (int i = 0; i < outlets.Length; i++) Burst(i, rev);
                flameFeedDelay = DetonationFeedInterval;
            }
            else if (flameFeedDelay <= 0f && remaining > .02f)
            {
                for (int i = 0; i < outlets.Length; i++) Burst(i, rev, sustain: true);
                flameFeedDelay = DetonationFeedInterval;
            }
            opacity = Mathf.SmoothStep(0f, 1f, remaining / .075f);
            delay = .21f; // Leave a gap before ordinary held-throttle rev bursts resume.
        }
        else
        {
            if (feedingDetonation)
            {
                feedingDetonation = false;
                ClearFlames();
            }
            if (handbraking)
            {
                delay -= dt;
                if (pressed || (car.DriveInput > .08f && delay <= 0f))
                {
                    if (flames == null) CreateEffects();
                    float rev = Mathf.InverseLerp(1800f, 6200f, car.EngineRpm);
                    for (int i = 0; i < outlets.Length; i++) Burst(i, rev);
                    delay = Range(.21f, .34f) * Mathf.Lerp(1f, .66f, rev);
                }
            }
            else delay = 0f;
        }
        if (flames != null) UpdateFlames(remaining > 0f ? Time.unscaledDeltaTime : dt, opacity);
        if (spill) LightEmbers();
    }

    private float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());

    private void Burst(int index, float rev, bool sustain = false)
    {
        Vector3 direction = outletDirections != null && index < outletDirections.Length &&
            outletDirections[index].sqrMagnitude > .001f ? outletDirections[index].normalized : Vector3.back;
        Vector3 outlet = outlets[index] + direction * .018f;
        Vector3 mouth = car.BodyMountPoint(outlet);
        Vector3 carry = car.Body.GetPointVelocity(mouth);
        Vector3 jet = car.RenderedBodyRotation * direction;
        Vector3 up = car.RenderedBodyRotation * Vector3.up;
        Vector3 fanAxis = Vector3.Cross(jet, up).normalized;
        // Only the ignition has the violet pilot and sparks. Feed fresh hot
        // tongues during the clip so the plume keeps moving and curling.
        if (!sustain) SpawnFlame(outlet, mouth, carry, jet, up, 0f, .056f, .145f, 1.25f, true);
        float strength = Mathf.Lerp(1f, 1.17f, rev);
        int tongues = Mathf.CeilToInt((sustain ? 2 : 4) * MenuSettings.Emission);
        for (int i = 0; i < tongues; i++)
        {
            float fan = i == 0 ? Range(-.35f, .35f) : (i % 2 == 0 ? 1f : -1f) * Range(.8f, 1.75f);
            Vector3 push = jet * (Range(3.3f, 4.6f) - i * .40f) + fanAxis * fan
                + up * Range(-.15f, 1.45f);
            float stagger = (sustain ? 0f : .026f) + i * .018f;
            // Start each delayed tongue near the moving mouth, then advect it in world space.
            SpawnFlame(outlet, mouth + carry * stagger + jet * .045f, carry, push * strength, up,
                stagger, Range(.125f, .158f), Range(.23f, .31f) * strength, Range(1.2f, 1.56f), false);
        }
        if (sustain) return;
        int sparkCount = Mathf.RoundToInt(6 * MenuSettings.Emission);
        for (int i = 0; i < sparkCount; i++)
            sparks.Emit(new ParticleSystem.EmitParams {
                position = mouth + jet * Range(.045f, .09f),
                velocity = carry + jet * Range(1.6f, 3.8f) + fanAxis * Range(-.95f, .95f)
                    + transform.up * Range(.36f, 1.4f),
                startSize = Range(.024f, .041f), startLifetime = Range(.19f, .33f),
                startColor = new Color(1f, 1f, 1f, Range(.84f, 1f))
            }, 1);
    }

    private void SpawnFlame(Vector3 outlet, Vector3 origin, Vector3 carry, Vector3 jet, Vector3 lift,
        float delay, float lifetime, float size, float elongation, bool flash)
    {
        FlamePacket flame = flames[nextPacket];
        nextPacket = (nextPacket + 1) % flames.Length;
        flame.outlet = outlet;
        flame.outletDirection = Quaternion.Inverse(car.RenderedBodyRotation) * jet.normalized;
        flame.origin = origin;
        flame.carry = carry;
        flame.jet = jet;
        flame.lift = lift;
        flame.age = -delay;
        flame.lifetime = lifetime;
        flame.size = size;
        flame.elongation = elongation;
        flame.seed = Range(0f, 11f);
        flame.flash = flash;
    }

    private void UpdateFlames(float dt, float burstOpacity)
    {
        foreach (var flame in flames)
        {
            if (flame.lifetime <= 0f) continue;
            float elapsed = flame.age;
            flame.age += dt;
            if (elapsed >= flame.lifetime)
            {
                flame.lifetime = 0f;
                flame.renderer.enabled = false;
                continue;
            }
            flame.renderer.enabled = elapsed >= 0f;
            if (elapsed < 0f) continue;

            float age = elapsed / flame.lifetime;
            const float drag = 8f;
            float jetTravel = (1f - Mathf.Exp(-drag * elapsed)) / drag;
            flame.renderer.transform.position = flame.flash
                ? car.BodyMountPoint(flame.outlet + flame.outletDirection * .036f)
                : flame.origin + flame.carry * elapsed + flame.jet * jetTravel + flame.lift * (3.4f * elapsed * elapsed);
            float expansion = 1f - (1f - age) * (1f - age);
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(flame.flash ? .20f : .44f, 1f, age));
            float width = flame.size * Mathf.Lerp(.74f, flame.flash ? 1.04f : 1.53f, expansion);
            flameProperties.SetVector(FlameShape, new Vector4(width * Mathf.Lerp(flame.elongation, 1.17f, age),
                width, opacity * burstOpacity, flame.seed));
            flameProperties.SetFloat(BurstAge, age);
            Vector3 axis = flame.flash ? car.RenderedBodyRotation * flame.outletDirection : flame.jet.normalized;
            flameProperties.SetVector(BurstAxis, new Vector4(axis.x, axis.y, axis.z, flame.flash ? 1f : 0f));
            flame.renderer.SetPropertyBlock(flameProperties);
        }
    }

    private void CreateEffects()
    {
        flameMesh = new Mesh
        {
            name = "Exhaust flame packet quad", hideFlags = HideFlags.DontSave,
            vertices = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.right + Vector3.up },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 1, 2, 1, 3, 2 },
            bounds = new Bounds(Vector3.zero, Vector3.one * .90f)
        };
        flameProperties = new MaterialPropertyBlock();
        flameProperties.SetFloat(FlameMode, 1f);
        flames = new FlamePacket[outlets.Length * 10];
        for (int i = 0; i < flames.Length; i++)
        {
            var card = Child("Exhaust flame packet " + (i + 1));
            card.AddComponent<MeshFilter>().sharedMesh = flameMesh;
            var renderer = card.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = glow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            flames[i] = new FlamePacket { renderer = renderer };
        }
        sparks = MakeSparks();
        spill = Child("Exhaust spark light").AddComponent<Light>();
        spill.type = LightType.Point;
        spill.color = new Color(1f, .48f, .13f);
        spill.range = 1.55f;
        spill.shadows = LightShadows.None;
        spill.enabled = false;
    }

    private GameObject Child(string label)
    {
        var go = new GameObject(label) { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(transform, false);
        return go;
    }

    private ParticleSystem MakeSparks()
    {
        var ps = Child("Exhaust sparks").AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = SparkLimit;
        main.gravityModifier = .65f;
        var emission = ps.emission; emission.enabled = false;
        var shape = ps.shape; shape.enabled = false;
        var color = ps.colorOverLifetime; color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, .69f, .36f), 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1f, .51f), new GradientAlphaKey(0, 1) });
        color.color = fade;
        var collision = ps.collision; collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.enableDynamicColliders = false;
        collision.bounce = .18f; collision.dampen = .55f;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = glow;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 2.7f; renderer.velocityScale = .012f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // One shadowless light follows the bright part of the world-space shower,
    // including its short tail after the driver releases the controls.
    private void LightEmbers()
    {
        int count = sparks.GetParticles(live);
        Vector3 center = Vector3.zero;
        float heat = 0f;
        for (int i = 0; i < count; i++)
        {
            float life = live[i].remainingLifetime / live[i].startLifetime;
            float weight = life * life;
            center += live[i].position * weight;
            heat += weight;
        }
        spill.enabled = MenuSettings.Effects > 0 && heat > .025f;
        if (!spill.enabled) return;
        spill.transform.position = center / heat + Vector3.up * .10f;
        spill.intensity = 1.8f * Mathf.Clamp01(heat / (outlets.Length * 5f));
    }

    private void Clear()
    {
        delay = 0f;
        flameFeedDelay = 0f;
        wasHandbraking = false;
        feedingDetonation = false;
        nextPacket = 0;
        ClearFlames();
        if (sparks) sparks.Clear();
        if (spill) spill.enabled = false;
    }

    private void ClearFlames()
    {
        if (flames != null)
            foreach (var flame in flames)
            {
                flame.age = flame.lifetime = 0f;
                flame.renderer.enabled = false;
            }
    }

    private void OnDisable() => Clear();

    private void OnDestroy() => ReleaseEffects();

    private void ReleaseEffects()
    {
        if (flames != null)
            foreach (var flame in flames)
                if (flame.renderer) Destroy(flame.renderer.gameObject);
        if (flameMesh) Destroy(flameMesh);
        if (sparks) Destroy(sparks.gameObject);
        if (spill) Destroy(spill.gameObject);
        flames = null;
        flameMesh = null;
        sparks = null;
        spill = null;
        nextPacket = 0;
    }
}
