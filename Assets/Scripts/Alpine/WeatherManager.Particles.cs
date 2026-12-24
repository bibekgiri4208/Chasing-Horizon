using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class WeatherManager
{
    private ParticleSystem rainCurtain, waterKicks;
    private Material waterMaterial;
    private readonly System.Random random = new System.Random(61423);
    private readonly float[] sprayBudget = new float[4];
    private float splashBudget;
    private Vector3 lastEye;
    private Vector3 lastVelocity;

    private ParticleSystem CreateWater(string title, bool falling)
    {
        var go = new GameObject(title);
        go.transform.SetParent(transform, false);
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = falling ? 7500 : 600;
        main.startSpeed = 0;
        main.startSize = new ParticleSystem.MinMaxCurve(.014f, .031f);
        main.startColor = new Color(.69f, .83f, .93f, .43f);
        main.gravityModifier = falling ? 0 : 1.4f;
        var shape = system.shape;
        shape.enabled = falling;
        if (falling)
        {
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34, 1, 34);
        }
        var emission = system.emission;
        emission.enabled = falling;
        var fade = system.colorOverLifetime;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, falling ? .74f : .15f),
                new GradientAlphaKey(0, 1) });
        fade.color = gradient;
        fade.enabled = true;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = waterMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1;
        renderer.velocityScale = falling ? .018f : .025f;
        renderer.maxParticleSize = .05f;
        system.Play();
        return system;
    }

    private void UpdateParticles(float dt, float rain, ArcadeCarController car)
    {
        Transform camera = drivingCamera.transform;
        Vector3 eye = camera.position;
        if (!rainCurtain)
        {
            if (rain <= 0) return;
            waterMaterial = new Material(rainShader) { name = "Touge water drops" };
            rainCurtain = CreateWater("Camera rain", true);
            waterKicks = CreateWater("Rain impacts and wheel spray", false);
        }
        else if ((eye - lastEye).sqrMagnitude > 25 * 25)
        {
            // Restart, recovery or a floating-origin shift.
            rainCurtain.Clear();
            waterKicks.Clear();
        }
        lastEye = eye;
        Vector3 ahead = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
        Vector3 breeze = new Vector3(wind.x, 0, wind.y);
        Vector3 travel = car && car.Body ? car.Body.linearVelocity : Vector3.zero;
        // Lead the moving camera by the time a drop takes to fall to eye
        // height. Already emitted drops remain fixed in the world on turns.
        Vector3 lead = Vector3.ProjectOnPlane(travel - breeze, Vector3.up) * (9 / fallSpeed);
        rainCurtain.transform.position = eye + ahead * 7 + Vector3.up * 9 + lead;
        Vector3 dropVelocity = breeze - Vector3.up * fallSpeed;
        if (dropVelocity != lastVelocity)
        {
            var main = rainCurtain.main;
            main.startLifetime = 18 / fallSpeed;
            var velocity = rainCurtain.velocityOverLifetime;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = wind.x;
            velocity.y = -fallSpeed;
            velocity.z = wind.y;
            velocity.enabled = true;
            lastVelocity = dropVelocity;
        }
        var emission = rainCurtain.emission;
        emission.rateOverTime = dropsPerSecond * rain;
        waterKicks.transform.position = eye;
        SplashGround(dt, rain, eye, ahead, car);
        if (car && car.isActiveAndEnabled) SprayTires(dt, car);
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    private void SplashGround(float dt, float rain, Vector3 eye, Vector3 ahead, ArcadeCarController car)
    {
        // Probe a few visible impacts instead of colliding thousands of drops.
        splashBudget = Mathf.Min(3, splashBudget + dt * rain * splashesPerSecond);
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
        for (int i = 0; i < sprayBudget.Length; i++)
        {
            if (!car.TryGetWheelContact(i, out var contact) ||
                !car.TryGetWheelVisualContact(i, out var point, out _)) continue;
            float speed = Mathf.InverseLerp(5, fullSprayKmh, contact.velocity.magnitude * 3.6f);
            sprayBudget[i] = Mathf.Min(12, sprayBudget[i] + dt * speed * wetness * sprayPerWheel);
            Vector3 outward = car.transform.right * (i % 2 == 0 ? -1 : 1);
            // Distribute water along the swept contact patch. Emitting a
            // whole frame's budget in one spot makes bright, detached puffs.
            float step = Mathf.Min(dt, .08f) / Mathf.Max(1, Mathf.Floor(sprayBudget[i]));
            float age = 0;
            while (sprayBudget[i] >= 1)
            {
                sprayBudget[i]--;
                Vector3 velocity = contact.normal * Range(.7f, 1.6f + speed * 2.9f)
                    + outward * Range(.1f, 2.2f) - contact.velocity * Range(.08f, .28f);
                Vector3 source = point + contact.normal * .04f + outward * Range(-.05f, .1f)
                    + (velocity - contact.velocity) * age;
                bool mist = random.Next(3) == 0;
                EmitWater(source, velocity, mist ? Range(.09f, .17f) : Range(.018f, .054f),
                    Range(.15f, .3f) - age, mist ? .19f : .53f);
                age += step;
            }
        }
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
        if (rainCurtain) Destroy(rainCurtain.gameObject);
        if (waterKicks) Destroy(waterKicks.gameObject);
        if (waterMaterial) Destroy(waterMaterial);
        lastVelocity = Vector3.zero;
        splashBudget = 0;
        System.Array.Clear(sprayBudget, 0, sprayBudget.Length);
    }
}
