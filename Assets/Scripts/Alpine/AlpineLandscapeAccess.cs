using System;
using UnityEngine;

// Shared landscape queries and route sampling for Alpine and Touge.
public sealed partial class AlpineEndlessRoad
{
    private AlpineLandscape.Water LandscapeWater(double x, double z) => sakuraPass
        ? new AlpineLandscape.Water { shoreDistance = float.MaxValue } : tougeDownhill
        ? TougeWater(x, z) : AlpineLandscape.SampleWater(x, z, seed);

    private float LandscapeHeight(double x, double z) => tougeDownhill
        ? TougeGroundHeight(x, z) : AlpineLandscape.BaseHeight(x, z, seed);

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

}
