using System;
using UnityEngine;

// Desert uses the proven drift spline, clipped terrain, streaming and collision
// infrastructure. The opt-in biome changes scenery, never the Alpine scene.
public sealed partial class AlpineEndlessRoad
{
    [Header("Environment")]
    public bool desertBiome;

    private AlpineLandscape.Water LandscapeWater(double x, double z) => desertBiome
        ? new AlpineLandscape.Water { shoreDistance = float.MaxValue }
        : tougeDownhill ? TougeWater(x, z) : AlpineLandscape.SampleWater(x, z, seed);

    private float LandscapeHeight(double x, double z) => desertBiome
        ? DesertDuneLandscape.BaseHeight(x, z, seed)
        : tougeDownhill ? TougeGroundHeight(x, z) : AlpineLandscape.BaseHeight(x, z, seed);

    public AlpineRoadPath.Sample SampleAtDistance(double distance)
    {
        if (path == null || path.Samples.Count < 2) return default;
        var samples = path.Samples;
        int low = 0, high = samples.Count - 2;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (samples[mid].distance <= distance) low = mid; else high = mid - 1;
        }
        float t = (float)((distance - samples[low].distance) /
            Math.Max(.0001, samples[low + 1].distance - samples[low].distance));
        return path.SmoothSample(low, Mathf.Clamp01(t));
    }

    private void DesertPlant(AlpineMesh mesh, Vector3 p, float size, float angle, int variant)
    {
        if (variant % 4 == 0) DesertDuneProps.DeadTree(mesh, p - Vector3.up * .04f, size, angle);
        else DesertDuneProps.Saguaro(mesh, p - Vector3.up * .04f, size, angle, variant);
    }
}
