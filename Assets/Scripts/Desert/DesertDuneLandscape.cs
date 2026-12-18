using System;
using UnityEngine;

public static class DesertDuneLandscape
{
    public static float RouteHeight(double x, double z) =>
        16 + AlpineRoadPath.RoadHeight(z) * .42f + (float)x * .018f;

    public static float BaseHeight(double x, double z, int seed)
    {
        double wind = x * .018 + z * .011 + 1.1 * Math.Sin(z * .0023);
        float broad = Mathf.PerlinNoise((float)(x % 100000) * .006f + 71,
            (float)(z % 100000) * .006f + seed % 89);
        float dune = (float)Math.Pow(.5 + .5 * Math.Sin(wind), 2.2) * 22;
        float cross = (float)Math.Sin(x * .009 - z * .017) * 3.5f;
        return RouteHeight(x, z) + dune + broad * 9 + cross - 4;
    }

    public static float MassifHeight(double x, double z, int seed)
    {
        float across = (float)Math.Abs(x - 24);
        float ramp = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(190, 600, across));
        float n = Mathf.PerlinNoise((float)(z % 100000) * .0038f + 84, (float)x * .002f + seed % 103);
        float terraces = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, .68f, n));
        float relief = ramp * (48 + 95 * terraces);
        return RouteHeight(0, z) + relief + (float)Math.Sin(z * .008 + x * .006) * ramp * 9;
    }
}
