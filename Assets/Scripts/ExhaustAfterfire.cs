using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(40)]
[DisallowMultipleComponent]
public sealed class ExhaustAfterfire : MonoBehaviour
{
    [SerializeField] private Vector3[] outlets;
    private Vector3[] outletDirections;
    [SerializeField] private Material glow;
    [SerializeField] private AudioClip shiftCrack, liftPop;
    [SerializeField, Range(0, 1)] private float volume = .64f;

    private ArcadeCarController car;
    private CarEngineAudio engineAudio;
    private AudioSource sound;
    private ParticleSystem sparks;
    private FlamePacket[] flames;
    private Mesh flameMesh;
    private MaterialPropertyBlock flameProperties;
    private Light spill;
    private const int SparkLimit = 48;
    private static readonly int FlameMode = Shader.PropertyToID("_FlameMode");
    private static readonly int FlameShape = Shader.PropertyToID("_FlameShape");
    private static readonly int BurstAge = Shader.PropertyToID("_BurstAge");
    private static readonly int BurstAxis = Shader.PropertyToID("_BurstAxis");
    private readonly ParticleSystem.Particle[] live = new ParticleSystem.Particle[SparkLimit];
    private readonly System.Random random = new System.Random();
    private enum Ignition { None, Upshift, Lift }
    private Ignition pending;
    private float loadedTime, liftWindow, delay, cooldown, intensity, effectTime;
    private int revision, previousGear;
    private int nextPacket;
    internal bool HandlingLift => pending == Ignition.Lift;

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
#if UNITY_EDITOR
            // Compile on load: the asynchronous placeholder draws the full
            // unscaled quad over the chase view during the first ignition.
            if (glow && Application.isPlaying && !UnityEditor.ShaderUtil.IsPassCompiled(glow, 0))
                UnityEditor.ShaderUtil.CompilePass(glow, 0, true);
#endif
        }
    }

    // Sample the pedal after the driver and before CarEngineAudio decides
    // whether to play its quieter, audio-only overrun.
    private void Update()
    {
        if (!car.isActiveAndEnabled || revision != car.ResetRevision)
        {
            revision = car.ResetRevision;
            if (previousGear != 0 || effectTime > 0) Clear();
            return;
        }
        if (Time.deltaTime <= 0f || !glow || outlets == null || outlets.Length == 0) return;
        float dt = Time.deltaTime;
        cooldown = Mathf.Max(0, cooldown - dt);
        int gear = car.Gear;
        bool upshift = car.IsShifting && previousGear > 0 && gear > previousGear;
        previousGear = gear;
        if (car.IsHandbraking || car.IsEngineUnloaded || car.IsBurningOut || gear <= 0 ||
            car.ForwardSpeedKmh < 14f || car.GroundedFraction < .75f || (car.Water?.Immersion ?? 0) > .3f)
        {
            Disarm();
            return;
        }

        float pedal = car.AcceleratorPedal;
        float rpm = car.EngineRpm / car.RedlineRpm;
        if (pending != Ignition.None)
        {
            bool cancelled = HandlingLift
                ? pedal > .25f || car.IsShifting || rpm < .55f
                : !car.IsShifting;
            if (cancelled)
                Disarm();
            else delay -= dt;
            return;
        }

        // A short spell at high cylinder load stands in for a hot exhaust.
        // Retain it briefly across the torque cut or a fast analog lift.
        if (!car.IsShifting && pedal >= .72f && car.EngineLoad >= .6f && rpm >= .55f)
        {
            loadedTime = Mathf.Min(.20f, loadedTime + Mathf.Min(dt, .05f));
            if (loadedTime >= .20f)
            {
                liftWindow = .14f;
                intensity = car.EngineLoad * Mathf.InverseLerp(.50f, .94f, rpm);
            }
            return;
        }
        loadedTime = 0;
        liftWindow = Mathf.Max(0, liftWindow - dt);
        if (liftWindow <= 0 || cooldown > 0) return;
        if (upshift && pedal >= .8f && rpm >= .80f)
            pending = Ignition.Upshift;
        else if (!car.IsShifting && pedal <= .12f && rpm >= .62f)
            pending = Ignition.Lift;
        else return;
        delay = HandlingLift ? .055f : .035f;
        liftWindow = 0;
    }

    private void Disarm()
    {
        loadedTime = liftWindow = delay = 0;
        pending = Ignition.None;
    }

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0 || !car.isActiveAndEnabled) return;
        // The shell has settled for this frame. Ignite once, at the actual
        // exhaust mouths, with one sound regardless of the number of pipes.
        if (pending != Ignition.None && delay <= 0 && (HandlingLift || car.ShiftTorque < .7f))
        {
            if (flames == null) CreateEffects();
            nextPacket = 0;
            for (int i = 0; i < outlets.Length; i++) Burst(i, intensity, HandlingLift);
            PlaySound(HandlingLift ? liftPop : shiftCrack);
            cooldown = .55f;
            effectTime = .38f;
            Disarm();
        }
        if (effectTime <= 0) return;
        UpdateFlames(Time.deltaTime, Mathf.Lerp(.72f, 1f, intensity));
        LightEmbers();
        effectTime -= Time.deltaTime;
        if (effectTime <= 0)
        {
            ClearFlames();
            spill.enabled = false;
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (!clip || !engineAudio || (!car.FreeRoam && !engineAudio.isActiveAndEnabled)) return;
        if (!sound)
        {
            sound = Child("Exhaust afterfire").AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.dopplerLevel = 0;
            sound.bypassReverbZones = true;
            sound.maxDistance = 80;
        }
        Vector3 centre = Vector3.zero;
        foreach (var outlet in outlets) centre += outlet;
        sound.transform.position = car.BodyMountPoint(centre / outlets.Length);
        engineAudio.ConfigureAfterfire(sound, volume * Mathf.Lerp(.62f, 1f, intensity));
        sound.pitch = Range(.94f, 1.05f);
        sound.clip = clip;
        sound.Play();
    }

    private float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());

    private void Burst(int index, float rev, bool lift)
    {
        Vector3 direction = outletDirections != null && index < outletDirections.Length &&
            outletDirections[index].sqrMagnitude > .001f ? outletDirections[index].normalized : Vector3.back;
        Vector3 outlet = outlets[index] + direction * .018f;
        Vector3 mouth = car.BodyMountPoint(outlet);
        Vector3 carry = car.Body.GetPointVelocity(mouth);
        Vector3 jet = car.RenderedBodyRotation * direction;
        Vector3 up = car.RenderedBodyRotation * Vector3.up;
        Vector3 fanAxis = Vector3.Cross(jet, up).normalized;
        // Split the pulse across the fitted tips so neighbouring outlets
        // don't merge into one solid flare in the close chase view.
        float share = 1f / Mathf.Sqrt(1f + .36f * (outlets.Length - 1));
        float strength = Mathf.Lerp(.58f, 1f, rev) * (lift ? .82f : 1f) * share;
        SpawnFlame(outlet, mouth, carry, jet, up, 0f, .045f, .145f * strength, 1.25f, true);
        int tongues = Mathf.CeilToInt((lift ? 2 : 4) * MenuSettings.Emission);
        for (int i = 0; i < tongues; i++)
        {
            float fan = i == 0 ? Range(-.25f, .25f) : (i % 2 == 0 ? 1f : -1f) * Range(.5f, 1.15f);
            Vector3 push = jet * (Range(3.3f, 4.6f) - i * .40f) + fanAxis * fan
                + up * Range(-.15f, 1.45f);
            float stagger = .012f + i * .012f;
            // Start each delayed tongue near the moving mouth, then advect it in world space.
            SpawnFlame(outlet, mouth + carry * stagger + jet * .045f, carry, push * strength, up,
                stagger, Range(.085f, .125f), Range(.18f, .24f) * strength, Range(1.2f, 1.56f), false);
        }
        int sparkCount = Mathf.RoundToInt(5 * strength * MenuSettings.Emission);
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
        // One pilot and up to four tongues; cooldown exceeds their lifetimes.
        flames = new FlamePacket[outlets.Length * 5];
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
        Disarm();
        previousGear = 0;
        cooldown = effectTime = 0;
        if (sound) sound.Stop();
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
        if (sound) Destroy(sound.gameObject);
        if (sparks) Destroy(sparks.gameObject);
        if (spill) Destroy(spill.gameObject);
        flames = null;
        flameMesh = null;
        sound = null;
        sparks = null;
        spill = null;
        nextPacket = 0;
    }
}
