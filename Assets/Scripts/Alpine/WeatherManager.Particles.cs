using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class WeatherManager
{
    private enum WaterEffect { Rain, Splash, DriftMist }
    private ParticleSystem rainCurtain, waterKicks, driftMist;
    private ArcadeCarController wetDriver;
    private TireSmoke tireSmoke;
    private int driverRevision;
    private Material waterMaterial, mistMaterial;
    private ParticleSystemRenderer rainRenderer;
    private static readonly List<ParticleSystemVertexStream> MistStreams = new()
    {
        ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
        ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomXY,
        ParticleSystemVertexStream.AgePercent
    };
    private readonly System.Random random = new System.Random(61423);
    private readonly float[] sprayBudget = new float[2];
    private readonly float[] mistBudget = new float[4];
    private readonly Vector3[] lastPatch = new Vector3[4];
    private readonly bool[] misting = new bool[4];
    private float splashBudget;
    private Vector3 lastEye;
    private Vector3 rainTravel;
    private float exposure;

    private ParticleSystem CreateWater(string title, WaterEffect effect)
    {
        bool falling = effect == WaterEffect.Rain;
        bool mist = effect == WaterEffect.DriftMist;
        var go = new GameObject(title);
        go.transform.SetParent(transform, false);
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = falling ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = falling ? 7500 : mist ? 280 : 600;
        main.startSpeed = 0;
        main.startSize = new ParticleSystem.MinMaxCurve(.019f, .032f);
        main.startSize3D = mist;
        main.startColor = new Color(.69f, .83f, .93f, .36f);
        main.gravityModifier = falling ? 0 : mist ? .075f : 1.4f;
        var shape = system.shape;
        shape.enabled = falling;
        if (falling)
        {
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36, 1, 36);
            var velocity = system.velocityOverLifetime;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.enabled = true;
        }
        var emission = system.emission;
        emission.enabled = falling;
        var fade = system.colorOverLifetime;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            mist ? new[] { new GradientAlphaKey(.08f, 0), new GradientAlphaKey(1, .16f),
                new GradientAlphaKey(.64f, .48f), new GradientAlphaKey(0, 1) }
            : new[] { new GradientAlphaKey(falling ? 0 : 1, 0), new GradientAlphaKey(1, .1f),
                new GradientAlphaKey(1, falling ? .74f : .15f), new GradientAlphaKey(0, 1) });
        fade.color = gradient;
        fade.enabled = true;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = waterMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.renderMode = mist ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1;
        renderer.velocityScale = falling ? .018f : .025f;
        renderer.maxParticleSize = mist ? .32f : .05f;
        if (falling)
        {
            rainRenderer = renderer;
            // Camera translation is already accounted for by the local field.
            renderer.cameraVelocityScale = 0;
            exposure = .02f;
        }
        if (mist)
        {
            mistMaterial = new Material(rainShader) { name = "Touge drift mist" };
            mistMaterial.EnableKeyword("DRIFT_MIST");
            renderer.sharedMaterial = mistMaterial;
            renderer.SetActiveVertexStreams(MistStreams);
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            // A narrow sheet leaves the tread, opens quickly, then disperses.
            var growth = system.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0, .42f, 3.2f, 3.2f), new Keyframe(.32f, 1.16f, 1.3f, 1.3f),
                new Keyframe(1, 1.82f, .45f, .45f)));
        }
        system.Play();
        return system;
    }

    private void SetWetDriver(ArcadeCarController car)
    {
        if (tireSmoke) tireSmoke.SetWetRoad(false);
        wetDriver = car;
        tireSmoke = car ? car.GetComponent<TireSmoke>() : null;
        if (tireSmoke) tireSmoke.SetWetRoad(true);
        driverRevision = car ? car.ResetRevision : 0;
    }

    private void UpdateParticles(float dt, float rain, ArcadeCarController car)
    {
        Transform camera = drivingCamera.transform;
        Vector3 eye = camera.position;
        if (!rainCurtain)
        {
            if (rain <= 0) return;
            waterMaterial = new Material(rainShader) { name = "Touge water drops" };
            rainCurtain = CreateWater("Camera rain", WaterEffect.Rain);
            waterKicks = CreateWater("Rain impacts and wheel spray", WaterEffect.Splash);
        }
        bool reset = car != wetDriver || (eye - lastEye).sqrMagnitude > 25 * 25 ||
            (car && car.ResetRevision != driverRevision);
        if (car != wetDriver) SetWetDriver(car);
        if (reset)
        {
            // Only impacts and mist are world-space. Keep the local curtain
            // populated through recovery and floating-origin shifts.
            waterKicks.Clear();
            if (driftMist) driftMist.Clear();
            if (car) driverRevision = car.ResetRevision;
            System.Array.Clear(misting, 0, misting.Length);
        }
        UpdateRain(eye, dt, rain, reset);
        lastEye = eye;
        Vector3 ahead = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
        waterKicks.transform.position = eye;
        SplashGround(dt, rain, eye, ahead, car);
        if (car && car.isActiveAndEnabled) SprayTires(dt, car);
    }

    private void UpdateRain(Vector3 eye, float dt, float rain, bool reset)
    {
        // Follow the rendered eye, never a fixed-step body pose. The field
        // stays world-aligned when looking around or rotating through a slide.
        rainCurtain.transform.position = eye + Vector3.up * 9;
        Vector3 travel = Vector3.ProjectOnPlane(eye - lastEye, Vector3.up) / dt;
        float blend = 1 - Mathf.Exp(-dt * 9);
        rainTravel = reset ? Vector3.zero :
            Vector3.Lerp(rainTravel, Vector3.ClampMagnitude(travel * rainParallax, 13), blend);
        Vector3 drift = new Vector3(wind.x, 0, wind.y) - rainTravel;
        var velocity = rainCurtain.velocityOverLifetime;
        velocity.x = drift.x;
        velocity.y = -fallSpeed;
        velocity.z = drift.z;
        // Offset new births only. Moving the emitter by this lead would also
        // jerk every live streak sideways during braking and steering.
        var shape = rainCurtain.shape;
        shape.position = -drift * (9 / fallSpeed);
        var main = rainCurtain.main;
        main.startLifetime = 18 / fallSpeed;
        var emission = rainCurtain.emission;
        emission.rateOverTime = dropsPerSecond * rain * MenuSettings.Emission;
        // Cover the travel between frames without flickering on a single hitch.
        exposure = Mathf.Lerp(exposure, Mathf.Clamp(dt * 1.1f, .019f, .038f), blend);
        rainRenderer.velocityScale = exposure;
        main.startColor = new Color(.69f, .83f, .93f, .36f * Mathf.Sqrt(.019f / exposure));
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    private void SplashGround(float dt, float rain, Vector3 eye, Vector3 ahead, ArcadeCarController car)
    {
        // Probe a few visible impacts instead of colliding thousands of drops.
        splashBudget = Mathf.Min(3, splashBudget + dt * rain * splashesPerSecond * MenuSettings.Emission);
        while (splashBudget >= 1)
        {
            splashBudget--;
            Vector3 start = eye + ahead * Range(1, 15) + Vector3.Cross(Vector3.up, ahead) * Range(-5, 5);
            if (!Physics.Raycast(start + Vector3.up * 5, Vector3.down, out var hit, 18,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.normal.y < .6f || (car && hit.rigidbody == car.Body)) continue;
            for (int i = 0; i < 3; i++)
            {
                Vector3 kick = new Vector3(Range(-.7f, .7f), Range(.65f, 1.55f), Range(-.7f, .7f));
                EmitWater(hit.point + hit.normal * .015f, kick, Range(.018f, .044f), .17f, .72f);
            }
        }
    }

    private void SprayTires(float dt, ArcadeCarController car)
    {
        // Steering alone creates a large angle across a front tire. Only the
        // controller knows whether the car has actually entered a drift.
        bool drifting = car.IsArcadeDrifting && !car.IsBurningOut;
        float drift = Mathf.InverseLerp(10, 32, Mathf.Abs(car.SlipAngle));
        for (int i = 0; i < misting.Length; i++)
        {
            if (i < 2 && !drifting)
            {
                misting[i] = false;
                continue;
            }
            if (!car.TryGetWheelContact(i, out var contact) ||
                !car.TryGetWheelVisualContact(i, out var point, out float radius, out var forward))
            {
                misting[i] = false;
                continue;
            }
            float speed = Mathf.InverseLerp(5, fullSprayKmh, contact.velocity.magnitude * 3.6f);
            Vector3 outward = car.transform.right * (i % 2 == 0 ? -1 : 1);
            if (i < 2)
            {
                if (TireEffectSurface.Resolve(contact.surface) != TireEffectSurface.Kind.Road)
                {
                    misting[i] = false;
                    continue;
                }
                Vector3 axle = Vector3.Cross(contact.normal, forward);
                outward = Vector3.Dot(axle, outward) < 0 ? -axle : axle;
                float rate = mistPerFrontWheel * Mathf.Lerp(.55f, 1, speed);
                float opacity = frontMistOpacity * Mathf.Lerp(.35f, 1, drift) * Mathf.Lerp(.6f, 1, speed);
                Vector3 footprint = contact.point + Vector3.ProjectOnPlane(point - contact.point, contact.normal);
                Vector3 shoulder = footprint + outward * (contact.width * .5f)
                    - contact.velocity.normalized * (radius * .35f) + contact.normal * .045f;
                SprayMist(i, dt, shoulder, outward, contact, rate, opacity, drift);
                continue; // No separate beads or splashes at the front wheels.
            }

            int rear = i - 2;
            float slip = drifting && tireSmoke ? tireSmoke.WetSlide(rear) : 0;
            float rearRate = slip > 0 ? driftMistPerRearWheel * Mathf.Lerp(.64f, 1, slip) * Mathf.Lerp(.55f, 1, speed) : 0;
            Vector3 origin = point - contact.velocity.normalized * .1f + contact.normal * .09f;
            SprayMist(i, dt, origin, outward, contact, rearRate, driftMistOpacity * Mathf.Lerp(.5f, 1, speed), slip);
            sprayBudget[rear] = Mathf.Min(12, sprayBudget[rear] + dt * speed * wetness * sprayPerWheel * MenuSettings.Emission);
            // Distribute water along the swept contact patch. Emitting a
            // whole frame's budget in one spot makes bright, detached puffs.
            float step = Mathf.Min(dt, .08f) / Mathf.Max(1, Mathf.Floor(sprayBudget[rear]));
            float age = 0;
            while (sprayBudget[rear] >= 1)
            {
                sprayBudget[rear]--;
                Vector3 velocity = contact.normal * Range(.7f, 1.4f + speed * 1.75f)
                    + outward * Range(.1f, 2.2f) - contact.velocity * Range(.08f, .28f);
                Vector3 source = point + contact.normal * .04f + outward * Range(-.05f, .1f)
                    + (velocity - contact.velocity) * age;
                EmitWater(source, velocity, Range(.012f, .03f), Range(.15f, .26f) - age, .32f);
                age += step;
            }
        }
    }

    private void SprayMist(int wheel, float dt, Vector3 origin, Vector3 outward,
        ArcadeCarController.WheelContact contact, float rate, float opacity, float slip)
    {
        if (rate <= 0 || opacity <= 0 || contact.load <= 1)
        {
            misting[wheel] = false;
            return;
        }
        if (!driftMist) driftMist = CreateWater("Wet drift mist", WaterEffect.DriftMist);
        float alpha = opacity * Mathf.Sqrt(wetness);
        Vector3 breeze = new Vector3(wind.x, 0, wind.y) * .12f;
        // Interpolate the rendered patch through changes in slip angle and
        // camber, instead of extrapolating all births from the last physics hit.
        bool continuous = misting[wheel] && dt < .1f && (origin - lastPatch[wheel]).sqrMagnitude < 16;
        if (!continuous) mistBudget[wheel] = 0;
        float span = Mathf.Min(dt, .08f);
        rate *= MenuSettings.Emission;
        mistBudget[wheel] += span * rate;
        while (mistBudget[wheel] >= 1)
        {
            mistBudget[wheel]--;
            float age = mistBudget[wheel] / rate;
            Vector3 patch = continuous ? Vector3.Lerp(origin, lastPatch[wheel], age / dt) : origin;
            if (wheel < 2)
            {
                // Leave a low ribbon in the tire's path. The leading wheel
                // can overrun its spray while the trailing side fans out.
                float size = Range(.55f, .92f) * (1 + slip * .15f);
                Vector3 fan = contact.velocity * Range(.12f, .38f)
                    + outward * Range(.65f, 1.8f + slip) + breeze
                    + contact.normal * Range(.35f, .95f);
                driftMist.Emit(new ParticleSystem.EmitParams {
                    position = patch + fan * age,
                    velocity = fan,
                    startLifetime = Range(.24f, .38f) - age,
                    startSize3D = new Vector3(size, size * Range(.29f, .48f), 1),
                    rotation = Range(-9, 9),
                    startColor = new Color(.69f, .81f, .9f, alpha)
                }, 1);
                continue;
            }
            // Vary the carry so the mist shears apart behind the tire.
            bool core = random.Next(3) == 0;
            float width = core ? Range(.65f, .96f) : Range(1.05f, 1.5f);
            Vector3 velocity = contact.velocity * (core ? Range(.48f, .67f) : Range(.1f, .34f))
                + outward * Range(.25f, core ? .95f : 2.25f)
                + contact.normal * Range(.45f, core ? .95f : 1.55f) + breeze;
            driftMist.Emit(new ParticleSystem.EmitParams {
                position = patch + velocity * age + outward * Range(-.07f, .07f),
                velocity = velocity,
                startLifetime = (core ? Range(.17f, .26f) : Range(.46f, .72f)) - age,
                startSize3D = new Vector3(width, width * Range(.53f, .78f), 1),
                rotation = Range(-18, 18),
                startColor = new Color(.69f, .81f, .9f, alpha * (core ? .88f : 1))
            }, 1);
        }
        lastPatch[wheel] = origin;
        misting[wheel] = true;
    }

    private void EmitWater(Vector3 point, Vector3 velocity, float size, float lifetime, float alpha)
    {
        waterKicks.Emit(new ParticleSystem.EmitParams {
            position = point, velocity = velocity, startSize = size, startLifetime = lifetime,
            startColor = new Color(.73f, .86f, .94f, alpha)
        }, 1);
    }

    private void ReleaseParticles()
    {
        SetWetDriver(null);
        if (rainCurtain) Destroy(rainCurtain.gameObject);
        if (waterKicks) Destroy(waterKicks.gameObject);
        if (driftMist) Destroy(driftMist.gameObject);
        if (waterMaterial) Destroy(waterMaterial);
        if (mistMaterial) Destroy(mistMaterial);
        rainTravel = Vector3.zero;
        System.Array.Clear(misting, 0, misting.Length);
        splashBudget = 0;
        System.Array.Clear(sprayBudget, 0, sprayBudget.Length);
        System.Array.Clear(mistBudget, 0, mistBudget.Length);
    }
}
