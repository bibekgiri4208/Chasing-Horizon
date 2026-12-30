using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

// One world-space particle pool for the four wheels, including impact bursts.
internal sealed class WaterSpray
{
    private readonly Transform parent;
    private readonly VehicleWaterSettings s;
    private readonly Texture noise;
    private readonly System.Random random = new(316);
    private ParticleSystem pool;
    private Material material;

    internal WaterSpray(Transform owner, VehicleWaterSettings settings, Texture noise)
    {
        parent = owner;
        s = settings;
        this.noise = noise;
    }

    private void Create()
    {
        var go = new GameObject("Island wheel spray");
        go.transform.SetParent(parent,false);
        pool = go.AddComponent<ParticleSystem>();
        pool.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = pool.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.gravityModifier = 1;
        main.maxParticles = s.particleBudget;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var shape = pool.shape;
        shape.enabled = false;
        var emission = pool.emission;
        emission.enabled = false;
        var size = pool.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1,new AnimationCurve(
            new Keyframe(0,.65f),new Keyframe(.2f,1),new Keyframe(.7f,.7f),new Keyframe(1,0)));
        material = new Material(Resources.Load<Shader>("Effects/WaterSpray"));
        material.SetTexture("_IslandNoise",noise);
        var renderer = pool.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.alignment = ParticleSystemRenderSpace.View;
        renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream> {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomXY,
            ParticleSystemVertexStream.Velocity, ParticleSystemVertexStream.AgePercent
        });
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.maxParticleSize = .28f;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
    }

    private float Range(float a, float b) => Lerp(a,b,(float)random.NextDouble());

    internal void Emit(Vector3 point, Vector3 travel, Vector3 outward,
        float intensity, int count, float sweep)
    {
        if (count == 0) return;
        if (!pool) Create();
        float height = Sqrt(2*9.81f*s.sprayHeight)*Lerp(.21f,1,intensity);
        Vector3 along = Vector3.Cross(outward,Vector3.up);
        for (int i=0; i<count; i++)
        {
            // Short, overlapping fans cling to the surface. Lighter drops
            // break away above them and curl back under particle gravity.
            bool fan = random.NextDouble() < .29;
            float up = height*(fan ? Range(.26f,.50f) : Range(.38f,1));
            float width = (fan ? s.splashSize*Range(.7f,1.2f) : s.dropSize*Range(.5f,1.55f));
            float carry = fan ? Range(.44f,.71f) : Range(.06f,.35f);
            var dropParams = new ParticleSystem.EmitParams {
                position = point + Vector3.up*(fan ? .015f : .06f) + outward*Range(.04f,.23f)
                    + along*Range(-.23f,.23f) - travel*Range(0,sweep),
                velocity = travel*carry + Vector3.up*up +
                    outward*(Range(.28f,fan ? .72f : 1)*s.sprayWidth*(.28f+intensity)) + along*Range(-.8f,.8f),
                startSize = width*(.4f+.8f*intensity),
                startLifetime = Max(.13f,up*(fan ? .18f : .21f)),
                // Alpha selects the silhouette in WaterSpray.shader.
                startColor = new Color(1,1,1,fan ? .25f : 1)
            };
            pool.Emit(dropParams,1);
        }
    }

    internal void Clear() { if (pool) pool.Clear(); }
    internal void Dispose()
    {
        if (pool) Object.Destroy(pool.gameObject);
        if (material) Object.Destroy(material);
    }
}
