using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Clockwise around the cape. The sea is always on the left.
internal sealed class Island
{
    internal const int Radius = 512, Step = 2, N = 2 * Radius / Step + 1, Tile = 64 * Step;
    internal const float Half = 3.55f;
    internal static readonly Vector3 Start = new(-257.75f, 4, -148);
    internal static readonly Vector3 Beacon = new(-323, 17, 149);
    internal static readonly (int x, int z, int style)[] Harbour = {
        (-242,-184,1), (-226,-163,3), (-244,-137,0), (-241,-117,2),
        (-225,-113,5), (-244,-90,4), (-239,-74,3), (-221,-66,2)
    };
    internal readonly float[] elevation = new float[N * N], clearance = new float[N * N];
    internal readonly bool[] seaward = new bool[N * N];
    private readonly float[] occluder = new float[N * N];
    private readonly float[] nearOccluder = new float[N * N];
    internal struct Section
    {
        internal Vector3 p, forward, right;
        internal float distance, turn, apron;
        internal Vector3 At(float offset) => p + right * offset;
    }
    internal readonly List<Section> samples = new();

    internal Island()
    {
        // x, z, road height. Two level shelves at the quay and the lighthouse.
        (float x, float z, float h)[] knots = {
            (-256,-164,4), (-256,-98,4), (-256,-64,4), (-239,-21,5),
            (-229,14,7), (-250,50,10), (-284,86,14), (-292,114,17),
            (-292,145,17), (-292,174,17), (-268,218,16), (-215,237,13),
            (-163,220,10), (-111,184,7), (-51,177,5), (12,202,5),
            (51,244,8), (106,253,12), (166,226,17), (177,176,21),
            (203,137,25), (269,123,30), (308,89,32), (292,43,31),
            (249,5,28), (245,-35,26), (279,-77,23), (282,-120,20),
            (245,-155,17), (177,-152,14), (135,-177,12), (112,-234,10),
            (66,-267,8), (17,-254,8), (-35,-212,11), (-90,-201,13),
            (-152,-230,12), (-210,-251,8), (-246,-231,5), (-256,-197,4)
        };
        int n = knots.Length;
        Vector3 Point(int i)
        {
            var k = knots[(i + n) % n];
            return new(k.x, k.h, k.z);
        }
        Vector3 Tangent(int i)
        {
            var a = (Point(i) - Point(i - 1)).normalized;
            var b = (Point(i + 1) - Point(i)).normalized;
            var t = (a + b).normalized;
            if (a.y * b.y <= 0) t.y = 0;
            return t.normalized;
        }
        float distance = 0;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = Point(i), q = Point(i + 1);
            float length = (q - p).magnitude;
            Vector3 a = Tangent(i) * length, b = Tangent(i + 1) * length;
            Vector3 c = (q - p) * 3 - 2 * a - b, d = (p - q) * 2 + a + b;
            int steps = CeilToInt(length / 1.3f);
            for (int j = 0; j < steps; j++)
            {
                float t = j / (float)steps;
                Vector3 v = p + t * (a + t * (c + t * d));
                if (samples.Count > 0) distance += (v - samples[^1].p).magnitude;
                samples.Add(new Section { p = v, forward = (a + t * (2 * c + t * 3 * d)).normalized, distance = distance });
            }
        }
        int last = samples.Count;
        samples.Add(new Section { p = Point(0), forward = Tangent(0), distance = distance + (Point(0) - samples[^1].p).magnitude });
        for (int i = 0; i <= last; i++)
        {
            var s = samples[i];
            var l = samples[(i + last - 7) % last]; var r = samples[(i + 7) % last];
            s.turn = Clamp(Vector3.Cross(l.forward, r.forward).y * 35 / (r.p - l.p).magnitude, -1, 1);
            if (s.p.x < -280)
            {
                float d = Abs(s.p.z - 145);
                s.apron = 9 * Fade(28, 13, d);
                s.turn *= Fade(28, 45, d);
            }
            s.right = Vector3.Cross(Vector3.up, s.forward).normalized;
            s.right.y = -s.turn * .038f;
            samples[i] = s;
        }
    }

    internal static float Fade(float a, float b, float v) => SmoothStep(0, 1, InverseLerp(a, b, v));
    internal static int Index(float x, float z) =>
        Clamp(RoundToInt((x + Radius) / Step), 0, N - 1) + N * Clamp(RoundToInt((z + Radius) / Step), 0, N - 1);
    internal float Ground(float x, float z)
    {
        float u = Clamp((x + Radius) / Step, 0, N - 1.001f), v = Clamp((z + Radius) / Step, 0, N - 1.001f);
        int k = (int)u + N * (int)v;
        u -= (int)u; v -= (int)v;
        float a = elevation[k], b = elevation[k + 1], c = elevation[k + N], d = elevation[k + N + 1];
        return u > v ? a + (b - a) * u + (d - b) * v : a + (c - a) * v + (d - c) * u;
    }

    // Test both physical triangles in every grid cell under the footprint.
    // A smoothed normal at the centre can hide a sharp lip on one side.
    internal float SteepestGrade(float x, float z, float radius)
    {
        int x0 = FloorToInt((x - radius + Radius) / Step), x1 = FloorToInt((x + radius + Radius) / Step);
        int z0 = FloorToInt((z - radius + Radius) / Step), z1 = FloorToInt((z + radius + Radius) / Step);
        if (x0 < 0 || z0 < 0 || x1 >= N - 1 || z1 >= N - 1) return float.PositiveInfinity;
        float peak = 0;
        for (int j = z0; j <= z1; j++)
            for (int i = x0; i <= x1; i++)
            {
                int k = i + j * N;
                float a = elevation[k], b = elevation[k+1], c = elevation[k+N], d = elevation[k+N+1];
                peak = Max(peak, (b-a)*(b-a) + (d-b)*(d-b));
                peak = Max(peak, (c-a)*(c-a) + (d-c)*(d-c));
            }
        return Sqrt(peak) / Step;
    }

    // Minimum height in a square. A cross-section of the entire tree's
    // viewing cone must fit, including lattice rounding and interpolation.
    private void BuildOccluder(float[] scratch, float[] output, int r)
    {
        for (int j = 0; j < N; j++)
            for (int i = r; i < N-r; i++)
            {
                int k = i + N*j;
                float y = elevation[k];
                for (int t = -r; t <= r; t++) y = Min(y,elevation[k+t]);
                scratch[k] = y;
            }
        for (int j = r; j < N-r; j++)
            for (int i = r; i < N-r; i++)
            {
                int k = i + N*j;
                float y = scratch[k];
                for (int t = -r; t <= r; t++) y = Min(y,scratch[k+t*N]);
                output[k] = y;
            }
    }

    internal bool HiddenByRidge(Vector3 eye, Vector3 root, float height, float radius)
    {
        // The tallest maple has a horizontal radius below 12 m. Sample
        // the ray to its highest possible tip, never the trunk or centre.
        Vector3 to = root - eye;
        to.y += height + 1;
        int steps = CeilToInt(Max(Abs(to.x),Abs(to.z)) / 18);
        if (steps < 3) return false;
        Vector3 delta = to / steps;
        float small = 5 * steps / radius;
        for (int i = 1; i < steps; i++)
        {
            eye += delta;
            var heights = i <= small ? nearOccluder : occluder;
            if (heights[Index(eye.x,eye.z)] > Max(eye.y,0)) return true;
        }
        return false;
    }

    internal void Grade()
    {
        System.Array.Fill(clearance, 1000f);
        // Project onto the closest segment. The sign of the cross-road
        // distance distinguishes the cliff edge from the uphill cutting.
        for (int i = 0; i < samples.Count - 1; i += 3)
        {
            var s = samples[i]; var t = samples[Min(i + 3, samples.Count - 1)];
            Vector3 delta = t.p - s.p;
            float inv = 1 / (delta.x * delta.x + delta.z * delta.z);
            int mid = Index(s.p.x, s.p.z);
            const int reach = 100 / Step;
            for (int j = mid / N - reach; j <= mid / N + reach; j++)
                for (int k = mid % N - reach; k <= mid % N + reach; k++)
                {
                    int id = j * N + k;
                    float x = k * Step - Radius - s.p.x, z = j * Step - Radius - s.p.z;
                    float u = Clamp01((x * delta.x + z * delta.z) * inv);
                    x -= u * delta.x; z -= u * delta.z;
                    float across = x * s.right.x + z * s.right.z;
                    float gap = Sqrt(x * x + z * z) - Half - (across < 0 ? Lerp(s.apron, t.apron, u) : 0);
                    if (gap >= clearance[id]) continue;
                    clearance[id] = gap;
                    seaward[id] = across < 0;
                    elevation[id] = s.p.y + u * delta.y + Clamp(across, -5, 5) * Lerp(s.right.y, t.right.y, u) - .14f;
                }
        }
        // Fill the unprojected interior by crossing the actual shoreline road.
        // The bend radii and distance to the centre vary around the cape.
        var edges = new List<float>();
        for (int j = 0; j < N; j++)
        {
            float z = j * Step - Radius;
            edges.Clear();
            for (int k = 1; k < samples.Count; k++)
            {
                var a = samples[k-1].p; var b = samples[k].p;
                if ((a.z > z) == (b.z > z)) continue;
                edges.Add(Lerp(a.x, b.x, (z - a.z) / (b.z - a.z)));
            }
            edges.Sort();
            int crossed = 0;
            for (int i = 0; i < N; i++)
            {
                int id = i + j * N;
                float x = i * Step - Radius, gap = clearance[id];
                while (crossed < edges.Count && x >= edges[crossed]) crossed++;
                if (gap > 90) seaward[id] = (crossed & 1) == 0;
                float h = elevation[id];
                float rock = PerlinNoise(31 + x * .034f, 43 + z * .034f);
                float roll = PerlinNoise(19 + x * .012f, 12 + z * .012f);
                if (seaward[id])
                {
                    float beach = Fade(100, 166, z) * Fade(168, 84, Abs(x + 57));
                    float width = 15 + 20 * roll + 8 * rock;
                    // A shallow rock shelf at the foot of the cliffs, then the drop to deep water.
                    float shelf = -.54f - .38f * roll;
                    float slope = Lerp(h, shelf, Fade(2, width, gap)) - (12+shelf) * Fade(38, 66, gap);
                    h = Lerp(slope, Max(-12, h - Max(0, gap - 2) * (.12f + .07f * roll)), beach);
                    // A level saddle connects the turnout to the lantern.
                    float dx = x - Clamp(x, Beacon.x, -305), dz = z - Beacon.z;
                    float cape = Sqrt(dx * dx + dz * dz);
                    h = Max(h, Lerp(16.8f,shelf,Fade(12,32+roll*9,cape)) - (12+shelf)*Fade(46,79,cape));
                    // The harbour ends in a vertical masonry quay.
                    float quay = Fade(96, 72, Abs(z + 127)) * Fade(-247, -256, x);
                    h = Lerp(h, x >= -262 ? 3.85f : -4 - 8*Fade(-264,-312,x), quay);
                }
                else
                {
                    float ridge = 28 + 48 * roll + 5 * rock + 40 * Fade(172, 12, Abs(x - 82) + Abs(z + 14));
                    // Behind the harbour the original abrupt transition to
                    // the house pads left a single sheer wall. Let a low
                    // wooded spur separate the shops from the high ridge.
                    float town = Fade(-96,-215,x) * Fade(182,69,Abs(z+125));
                    // Give trees a gently rising strip of soil between the verge and the rock face.
                    float foot = 13 + 13 * roll;
                    h += Max(0, gap - 3) * .13f;
                    float rise = Fade(foot, 87, gap);
                    float ledge = Fade(foot, 40, gap) * (1 - Fade(44, 75, gap));
                    h = Lerp(h, ridge, Lerp(rise, .19f, ledge * .91f));
                    h = Lerp(h, 3.9f, town * Fade(2, 6, gap));
                }
                elevation[id] = h;
            }
        }
        // Round the sharp seams where adjacent bends project different heights
        // into the same hillside. Leave pavement, foundations and coast alone.
        var buffer = new float[elevation.Length];
        for (int pass = 0; pass < 8; pass++)
        {
            var src = pass % 2 == 0 ? elevation : buffer;
            var dst = pass % 2 == 0 ? buffer : elevation;
            for (int k = 0; k < src.Length; k++)
            {
                if (seaward[k] || clearance[k] < 5 || k < N || k >= src.Length-N)
                {
                    dst[k] = src[k];
                    continue;
                }
                dst[k] = (src[k]*4 + src[k-1] + src[k+1] + src[k-N] + src[k+N]) * .125f;
            }
        }
        BuildOccluder(buffer, nearOccluder, 8/Step);
        BuildOccluder(buffer, occluder, 16/Step);
    }
}
