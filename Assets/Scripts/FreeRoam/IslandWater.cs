using UnityEngine;
using static UnityEngine.Mathf;
using static Island;

// Queries use the unperturbed water. Feeding the car's own waves back into
// contact detection would retrigger entry bursts at the edge of each ripple.
public sealed partial class FreeRoamWorld
{
    public VehicleWaterSettings vehicleWater = new();
    private byte[] waveExposure;
    internal Texture WaterNoise => water.GetTexture("_IslandNoise");

    internal bool NearWater(Vector3 p) => isActiveAndEnabled && island != null && p.y < 4;

    internal bool WaterLevel(Vector3 p, out float level)
    {
        level = 0;
        if (p.y > 1.5f) return false;
        float bed = island.Ground(p.x,p.z);
        if (bed > 1.5f) return false;
        float u = Clamp((p.x + Radius) / Step, 0, N - 1.001f);
        float v = Clamp((p.z + Radius) / Step, 0, N - 1.001f);
        int k = (int)u + N * (int)v;
        u -= (int)u; v -= (int)v;
        float Interpolate(float a, float b, float c, float d) =>
            u > v ? a + (b-a)*u + (d-b)*v : a + (c-a)*v + (d-c)*u;

        // Same shelf attributes and wave phases as IslandTide.Vert. Evaluate
        // at each contact instead of reading the displaced mesh back from GPU.
        var d = island.shore;
        float bank = -Interpolate(d[k], d[k+1], d[k+N], d[k+N+1]);
        var e = waveExposure;
        float exposure = Interpolate(e[k], e[k+1], e[k+N], e[k+N+1]) / 255f;
        bool lake = island.lake[Index(p.x,p.z)];
        float strength = exposure * (lake ? .22f : 1) * (1-Fade(105,174,bank)) *
            (1-Fade(719,768,Max(Abs(p.x),Abs(p.z))));
        float shore = 1-Fade(4,34,bank);
        float x = p.x, z = p.z, t = Time.time;
        level = (.202f*Sin(.213f*t)+.092f*Sin(.349f*t+1.3f)) * (lake ? .09f : 1);
        level += strength*(1-.94f*shore)*(.37f*Sin(.142f*x-.087f*z-1.28f*t)
            +.21f*Sin(.199f*x-.044f*z-1.417f*t)+.155f*Sin(-.113f*x-.292f*z-1.751f*t));
        if (shore > 0)
        {
            float bend = 1.6f*Sin(.047f*x-.031f*z+.162f*t);
            float set = .68f+.32f*Sin(.314f*t+.063f*x+.041f*z+bend*.58f);
            float a = Sin(bank*.372f+1.31f*t+bend-.038f*x+.059f*z+.67f*Clamp01(-bed*.86f));
            float b = Sin(bank*.627f+1.823f*t+.107f*x+.023f*z-.58f*bend);
            level += strength*shore*(.24f+.76f*Fade(-5,5,bank))*(.435f*set*(a+.36f*(a*a-.5f))+.144f*b);
        }
        return bed < level;
    }
}
