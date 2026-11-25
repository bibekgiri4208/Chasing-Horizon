using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class ExhaustAfterfire : MonoBehaviour
{
    [SerializeField] private Vector3[] outlets;
    [SerializeField] private Material glow;

    private ArcadeCarController car;
    private ParticleSystem flames, sparks;
    private Light spill;
    private const int SparkLimit = 48;
    private readonly ParticleSystem.Particle[] live = new ParticleSystem.Particle[SparkLimit];
    private readonly System.Random random = new System.Random();
    private float delay;
    private int revision;

    private void Awake()
    {
        // A display-only prefab instance must never gain a driver through a visual effect.
        if (!TryGetComponent(out car)) enabled = false;
    }

    private void LateUpdate()
    {
        if (!car.isActiveAndEnabled || revision != car.ResetRevision)
        {
            revision = car.ResetRevision;
            Clear();
            return;
        }
        if (Time.deltaTime <= 0f) return;
        if (car.IsHandbraking && car.DriveInput > .08f && glow && outlets != null && outlets.Length > 0)
        {
            if (!flames) CreateEffects();
            delay -= Time.deltaTime;
            if (delay <= 0f)
            {
                float rev = Mathf.InverseLerp(1800f, 6200f, car.EngineRpm);
                foreach (var outlet in outlets) Burst(outlet, rev);
                delay = Range(.21f, .34f) * Mathf.Lerp(1f, .66f, rev);
            }
        }
        else delay = 0f;
        if (spill) LightEmbers();
    }

    private float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());

    private void Burst(Vector3 outlet, float rev)
    {
        Vector3 mouth = transform.TransformPoint(outlet);
        Vector3 carry = car.Body.GetPointVelocity(mouth);
        Vector3 jet = -transform.forward;
        float length = Range(.12f, .21f) * (1f + .45f * rev);
        for (int i = 0; i < 5; i++)
        {
            float t = i / 4f;
            flames.Emit(new ParticleSystem.EmitParams {
                position = mouth + jet * (t * length),
                velocity = carry + jet * Range(.65f, 1.25f) + transform.up * .14f,
                startSize = Mathf.Lerp(.135f, .055f, t), startLifetime = Range(.06f, .13f),
                startColor = Color.Lerp(new Color(1f, .82f, .45f), new Color(1f, .27f, .035f), t)
            }, 1);
        }
        for (int i = 0; i < 5; i++)
            sparks.Emit(new ParticleSystem.EmitParams {
                position = mouth + jet * length * .55f,
                velocity = carry + jet * Range(1.4f, 3.1f) + transform.right * Range(-.85f, .85f)
                    + transform.up * Range(.18f, 1.0f),
                startSize = Range(.018f, .038f), startLifetime = Range(.2f, .45f),
                startColor = new Color(1f, Range(.42f, .78f), .12f)
            }, 1);
    }

    private void CreateEffects()
    {
        flames = MakeParticles("Exhaust flame", false);
        sparks = MakeParticles("Exhaust sparks", true);
        spill = Child("Exhaust spark light").AddComponent<Light>();
        spill.type = LightType.Point;
        spill.color = new Color(1f, .48f, .13f);
        spill.range = 1.55f;
        spill.shadows = LightShadows.None;
        spill.enabled = false;
    }

    private GameObject Child(string label)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        return go;
    }

    private ParticleSystem MakeParticles(string label, bool ember)
    {
        var ps = Child(label).AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = ember ? SparkLimit : 24;
        main.gravityModifier = ember ? .65f : 0f;
        var emission = ps.emission; emission.enabled = false;
        var shape = ps.shape; shape.enabled = false;
        var color = ps.colorOverLifetime; color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f,.42f,.1f), 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .45f), new GradientAlphaKey(0, 1) });
        color.color = fade;
        if (ember)
        {
            var collision = ps.collision; collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.enableDynamicColliders = false;
            collision.bounce = .18f; collision.dampen = .55f;
        }
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = glow;
        renderer.renderMode = ember ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        renderer.lengthScale = 1.5f; renderer.velocityScale = .012f;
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
        spill.enabled = heat > .025f;
        if (!spill.enabled) return;
        spill.transform.position = center / heat + Vector3.up * .10f;
        spill.intensity = 3f * Mathf.Clamp01(heat / (outlets.Length * 4f));
    }

    private void Clear()
    {
        delay = 0f;
        if (flames) flames.Clear();
        if (sparks) sparks.Clear();
        if (spill) spill.enabled = false;
    }

    private void OnDisable() => Clear();
}
