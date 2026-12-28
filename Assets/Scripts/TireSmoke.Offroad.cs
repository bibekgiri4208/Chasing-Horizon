using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class TireSmoke
{
    [Header("Light off-road debris (per rear tire)")]
    [SerializeField, Range(1f, 30f)] private float dustParticlesPerSecond = 14f;
    [SerializeField, Range(1f, 15f)] private float grassParticlesPerSecond = 7f;
    [SerializeField] private Color dustTint = new Color(.69f, .56f, .39f, .85f);
    [SerializeField] private Color grassTint = new Color(.37f, .46f, .15f, 1f);
    [SerializeField] private Material dustMaterial;
    [SerializeField] private Material grassMaterial;

    private static readonly List<ParticleSystemVertexStream> DustStreams = new List<ParticleSystemVertexStream>
    {
        ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV
    };

    private ParticleSystem dust, grass;
    private Mesh grassMesh;

    private void EmitOffroad(Emitter emitter, float intensity, bool continuous, Vector3 from, Vector3 origin,
        ArcadeCarController.WheelContact contact, Vector3 right, float dt)
    {
        if (!dust) dust = CreateOffroadEmitter(false);
        if (!dust) return;
        if (!dust.isPlaying) dust.Play();
        // A light drift must still read from the chase camera; intensity varies
        // the density, not whether the entire effect is effectively invisible.
        float time = Mathf.Min(dt, .05f) * Mathf.Lerp(.75f, 1f, intensity);
        EmitDebris(dust, ref emitter.remainder, dustParticlesPerSecond * time, continuous,
            from, origin, contact, right, false, dt);

        // Gravel gets a little dust, never torn-up vegetation.
        if (emitter.surfaceKind != TireEffectSurface.Kind.Grass) return;
        if (!grass) grass = CreateOffroadEmitter(true);
        if (!grass) return;
        if (!grass.isPlaying) grass.Play();
        EmitDebris(grass, ref emitter.sourceRemainder, grassParticlesPerSecond * time, continuous,
            from, origin, contact, right, true, dt);
    }

    private ParticleSystem CreateOffroadEmitter(bool blades)
    {
        if (blades && !grassMaterial) grassMaterial = Resources.Load<Material>("Effects/Grass Clippings");
        if (!blades && !dustMaterial) dustMaterial = Resources.Load<Material>("Effects/Ground Dust");
        Material material = blades ? grassMaterial : dustMaterial;
        if (!material) return null;
        var root = new GameObject(blades ? "Loose grass fragments" : "Light ground dust");
        root.transform.SetParent(smokeObject.transform, false);
        var particles = root.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = blades ? 32 : 64;
        main.startLifetime = blades ? new ParticleSystem.MinMaxCurve(.5f, .75f)
            : new ParticleSystem.MinMaxCurve(.85f, 1.2f);
        main.startSize3D = true;
        main.startSizeX = blades ? new ParticleSystem.MinMaxCurve(.065f, .12f)
            : new ParticleSystem.MinMaxCurve(.65f, .9f);
        main.startSizeY = blades ? new ParticleSystem.MinMaxCurve(.065f, .12f)
            : new ParticleSystem.MinMaxCurve(.45f, .65f);
        main.startSizeZ = blades ? new ParticleSystem.MinMaxCurve(.065f, .12f)
            : new ParticleSystem.MinMaxCurve(.65f, .9f);
        main.startColor = blades ? grassTint : dustTint;
        main.startSpeed = 0f;
        main.startRotation3D = true;
        main.startRotationX = blades ? new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI)
            : new ParticleSystem.MinMaxCurve(0f);
        main.startRotationY = main.startRotationX;
        main.startRotationZ = blades ? main.startRotationX : new ParticleSystem.MinMaxCurve(-.25f, .25f);
        main.gravityModifier = blades ? .85f : 0f;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, blades
            ? AnimationCurve.Constant(0, 1, 1)
            : new AnimationCurve(new Keyframe(0, .75f), new Keyframe(.35f, 1.3f), new Keyframe(1, 1.65f)));
        var color = particles.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(blades ? 1f : .85f, 0),
                new GradientAlphaKey(1, .15f), new GradientAlphaKey(blades ? 1f : .7f, .65f),
                new GradientAlphaKey(0, 1) });
        color.color = new ParticleSystem.MinMaxGradient(fade);
        var drag = particles.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.drag = blades ? .4f : 1.1f;
        drag.limit = 60f;
        drag.dampen = 0f;
        if (blades)
        {
            var rotation = particles.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rotation.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
            rotation.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
        }
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = blades ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
        if (blades)
        {
            if (!grassMesh) grassMesh = CreateGrassFragment();
            renderer.mesh = grassMesh;
        }
        renderer.enableGPUInstancing = false;
        renderer.SetActiveVertexStreams(blades ? SmokeStreams : DustStreams);
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        particles.Play();
        return particles;
    }

    private void EmitDebris(ParticleSystem particles, ref float carry, float births, bool continuous,
        Vector3 from, Vector3 origin, ArcadeCarController.WheelContact contact, Vector3 right, bool blades, float dt)
    {
        births *= MenuSettings.Emission;
        float previous = continuous ? carry : 1f;
        int count = Mathf.FloorToInt(previous + births);
        carry = previous + births - count;
        for (int i = 0; i < count; i++)
        {
            float fraction = Mathf.Clamp01((1f + i - previous) / births);
            Vector3 velocity = contact.velocity * (blades ? Random.Range(.14f, .22f) : Random.Range(.16f, .23f));
            Vector3 point = Vector3.Lerp(from, origin, fraction);
            if (continuous) point += velocity * ((1f - fraction) * dt);
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = point + contact.normal * (blades ? .065f : .12f)
                    + right * Random.Range(-.45f, .45f) * contact.width,
                velocity = velocity + contact.normal * (blades ? Random.Range(1.8f, 2.6f) : Random.Range(.55f, .85f))
                    + right * Random.Range(blades ? -.9f : -.3f, blades ? .9f : .3f),
                startColor = blades ? Color.Lerp(new Color(.58f, .51f, .23f), grassTint, Random.value) : dustTint
            }, 1);
        }
    }

    private static Mesh CreateGrassFragment()
    {
        // One small bent clipping, not two crossed full-sized grass tufts.
        // The folded centre catches light while the double-sided material
        // keeps the thin silhouette visible as it tumbles.
        float[] widths = { .055f, .10f, .085f, .06f, .006f };
        var vertices = new List<Vector3>(15);
        var triangles = new List<int>(48);
        for (int row = 0; row < widths.Length; row++)
        {
            float t = row / (float)(widths.Length - 1);
            float bend = t * t * .18f;
            vertices.Add(new Vector3(bend - widths[row], t - .5f, t * t * .12f));
            vertices.Add(new Vector3(bend, t - .5f, t * t * .12f + widths[row] * .3f));
            vertices.Add(new Vector3(bend + widths[row], t - .5f, t * t * .12f));
            if (row == 0) continue;
            for (int side = 0; side < 2; side++)
            {
                int a = (row - 1) * 3 + side, b = row * 3 + side;
                triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
            }
        }
        var mesh = new Mesh { name = "Small folded grass clipping", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }
}
