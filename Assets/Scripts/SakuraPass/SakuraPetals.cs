using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class AlpineEndlessRoad
{
    private AlpineAtmosphere springAir;
    private WeatherManager springWeather;

    private void UpdateSpringAir(float roadHeight)
    {
        if (!springAir) return;
        float t = (float)progress;
        float canopy = Mathf.SmoothStep(0, 1, (t - 235) / 55) * Mathf.SmoothStep(1, 0, (t - 496) / 62);
        springAir.localGroundOffset = roadHeight;
        springAir.localFogDensity = springWeather && (springWeather.NightMode || springWeather.Rainy)
            ? 0 : .0019f * canopy;
    }

    private IEnumerator SpringPetals()
    {
        float[] openings = { 278, 312, 353, 406, 459, 505 };
        if (Application.isPlaying)
        {
            springAir = GetComponent<AlpineAtmosphere>();
            springWeather = GetComponent<WeatherManager>();
            springAir.sunOpenings = new Vector4[openings.Length];
            springAir.shaftStrength = .83f;
            for (int i = 0; i < openings.Length; i++)
            {
                var s = SampleAtDistance(openings[i]);
                Vector3 p = s.position + s.Right * (i % 2 == 0 ? 1.85f : -2.2f);
                springAir.sunOpenings[i] = new Vector4(p.x, p.z, .66f + i * .07f, .80f);
            }
        }

        // Opaque, folded petals avoid transparent overdraw.
        var petal = RentMesh();
        var drift = RentMesh();
        try
        {
            Color blush = new Color(1, .72f, .81f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 a = Vector3.back * .5f, b = new Vector3(side * .34f, .16f, .11f), c = Vector3.forward * .5f;
                petal.Triangle(a, b, c, blush);
                petal.Triangle(a, c, b, blush);
            }
            Mesh shared = SpringMesh(petal.ToMesh("Folded sakura petal"));
            foreach (float station in new[] { 46, 274, 314, 360, 410, 465, 506, 1490, 1625 })
            {
                var s = SampleAtDistance(station);
                var go = new GameObject("Petal shower " + station);
                go.transform.SetParent(generated, false);
                go.transform.position = s.position + Vector3.up * 5.6f;
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.randomSeed = (uint)station;
                var main = ps.main;
                main.startLifetime = 4.8f;
                main.startSpeed = 0;
                main.startSize = new ParticleSystem.MinMaxCurve(.055f, .114f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-3, 3);
                main.maxParticles = 27;
                main.prewarm = true;
                main.cullingMode = ParticleSystemCullingMode.Pause;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(13, 1, 12);
                var rate = ps.emission;
                rate.rateOverTime = 5;
                var wind = ps.velocityOverLifetime;
                wind.enabled = true;
                wind.x = new ParticleSystem.MinMaxCurve(.28f, .94f);
                wind.y = new ParticleSystem.MinMaxCurve(-1.09f, -.84f);
                wind.z = new ParticleSystem.MinMaxCurve(-.36f, .45f);
                var spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.separateAxes = true;
                spin.x = 2.1f; spin.y = 1.5f; spin.z = .86f;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = shared;
                renderer.sharedMaterial = springBlossomMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                var block = new MaterialPropertyBlock();
                block.SetFloat("_LoosePetal", 1);
                renderer.SetPropertyBlock(block);
                ps.Simulate(4.8f, true, true, false);
                if (Application.isPlaying) ps.Play();

                var rng = new System.Random((int)station);
                for (int j = 0; j < 104; j++)
                {
                    double d = station + rng.NextDouble() * 23 - 11;
                    var q = SampleAtDistance(d);
                    float side = j % 2 == 0 ? -1 : 1;
                    float offset = LaneHalfWidth(d) - .33f - Mathf.Pow((float)rng.NextDouble(), 3) * 2.5f;
                    Vector3 p = q.position + q.Right * (side * offset) + Vector3.up * (AsphaltHeight + .006f);
                    Vector3 u = (q.forward * Mathf.Sin(j) + q.Right * Mathf.Cos(j)) * .046f;
                    Vector3 v = Vector3.Cross(q.Normal, u) * .55f;
                    drift.Quad(p - u, p - v, p + u, p + v, blush);
                }
                var scatter = drift.Bake("Windblown petals", generated, PropMaterial, false, false);
                SetFlag(scatter.transform, "_OutlinePixels", 0);
                var lod = scatter.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(.32f, new Renderer[] { scatter.GetComponent<Renderer>() }) });
                lod.RecalculateBounds();
                drift.Reuse(default);
                yield return null;
            }
        }
        finally { ReturnMesh(drift); ReturnMesh(petal); }
    }
}
