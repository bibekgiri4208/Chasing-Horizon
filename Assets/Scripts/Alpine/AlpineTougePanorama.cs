using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private static float TougeForestCoverage(float x, float z)
    {
        float grove = Mathf.PerlinNoise(x * .0035f + 51, z * .0035f + 19);
        float coverage = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.23f, .57f, grove));
        float corridor = Mathf.Exp(-Mathf.Pow(Mathf.Abs(x) / 110, 4)) *
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-100, 0, z)) *
            (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(650, 850, z)));
        // The reference's downhill face is an open meadow with scattered pines,
        // not a tree wall between the close chase camera and the water.
        float meadow = Mathf.Exp(-Mathf.Pow(Mathf.Abs(x) / 420, 4)) *
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-60, 80, z)) *
            (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(800, 1050, z)));
        return coverage * (1 - corridor * .9f) * (1 - meadow * .85f);
    }

    private static void TougeChevron(AlpineMesh mesh, Vector3 p, Vector3 forward, Vector3 right, float side, float offset)
    {
        Vector3 centre = p + right * (side * offset) + Vector3.up * 1.05f;
        Color ink = new Color(.12f, .14f, .14f), white = new Color(.94f, .94f, .89f), red = new Color(.85f, .06f, .07f);
        mesh.Box(centre - Vector3.up * .5f, right, forward, new Vector3(.07f, 1.2f, .07f), ink);
        mesh.Box(centre, right, forward, new Vector3(1.15f, .64f, .06f), white, true);
        Vector3 face = centre - forward * .034f;
        for (int i = -1; i <= 1; i++)
        {
            Vector3 mid = face + right * (i * .32f - side * .10f);
            Vector3 tip = mid - right * side * .18f;
            Vector3 top = mid + Vector3.up * .23f, bottom = mid - Vector3.up * .23f;
            Vector3 width = right * .065f;
            mesh.Quad(top + width, tip + width, tip - width, top - width, red);
            mesh.Quad(tip + width, bottom + width, bottom - width, tip - width, red);
        }
    }

    private IEnumerator BuildTougeForestSteps(int band, Transform parent)
    {
        if (!forestMaterial) yield break;
        for (int patchX = -14; patchX <= 13; patchX++)
            for (int patchZ = 0; patchZ < 2; patchZ++)
            {
                float wx = patchX * 256, wz = band * 512 + patchZ * 256;
                var trees = new List<Matrix4x4>();
                var bounds = new Bounds();
                const int cells = 22;
                const float spacing = 256f / cells;
                for (int x = 0; x < cells; x++)
                    for (int z = 0; z < cells; z++)
                    {
                        uint hash = ForestHash(patchX * cells + x, (band * 2 + patchZ) * cells + z, seed);
                        float px = wx + x * spacing + 1 + (hash & 255) / 255f * (spacing - 2);
                        float pz = wz + z * spacing + 1 + ((hash >> 8) & 255) / 255f * (spacing - 2);
                        float y = DistantGroundHeight(px, pz);
                        var water = TougeWater(px, pz);
                        if (water.shoreDistance < 10 || y < 40 || y > 600) continue;
                        Nearest(new Vector3(px, 0, pz), out float clearance, out _, false);
                        if (clearance < 80) continue; // Keep atlas cards out of the foreground.
                        float grove = TougeForestCoverage(px, pz);
                        if (((hash >> 16) & 255) / 255f > grove * .9f) continue;
                        float age = ((hash >> 24) & 255) / 255f;
                        float h = clearance < 180 ? 9 + age * 5 : 16 + age * 8;
                        Vector3 p = new Vector3(px - wx, y - .2f, pz - wz);
                        trees.Add(Matrix4x4.TRS(p, Quaternion.Euler(0, hash % 360, 0),
                            new Vector3(h * .9f, h, h)));
                        if (trees.Count == 1) bounds = new Bounds(p, Vector3.zero);
                        bounds.Encapsulate(p - Vector3.one * h * .5f);
                        bounds.Encapsulate(p + Vector3.one * h);
                    }
                if (trees.Count > 0)
                {
                    var root = new GameObject("Touge Hillside Pine Billboards").transform;
                    root.SetParent(parent, false);
                    root.position = new Vector3(wx, 0, wz);
                    root.gameObject.AddComponent<AlpineForestPatch>().Initialize(trees, bounds, ForestMaterial, 0,
                        maxDistance: 3300);
                }
                yield return null;
            }
    }

    private void TougeLookout(Transform root, AlpineMesh props, AlpineMesh clouds)
    {
        var perch = SampleAtDistance(8);
        Vector3 p = perch.position + perch.Right * 9;
        p.y = GroundHeight(p.x, p.z, out _);
        Vector3 r = Vector3.right, f = Vector3.forward;
        Color timber = new Color(.37f, .27f, .20f), roof = new Color(.23f, .25f, .28f);
        props.Box(p + Vector3.up * .2f, r, f, new Vector3(6.5f, .4f, 4.8f), new Color(.60f, .58f, .51f));
        foreach (float x in new[] { -2.5f, 2.5f })
            foreach (float z in new[] { -1.7f, 1.7f })
                props.Box(p + new Vector3(x, 1.9f, z), r, f, new Vector3(.22f, 3.4f, .22f), timber, true);
        props.Box(p + Vector3.up * 3.4f, r, f, new Vector3(5.7f, .22f, 4), timber);
        Vector3 a = p + new Vector3(-3.5f, 3.45f, -2.6f), b = p + new Vector3(3.5f, 3.45f, -2.6f);
        Vector3 c = p + new Vector3(3.5f, 3.45f, 2.6f), d = p + new Vector3(-3.5f, 3.45f, 2.6f);
        Vector3 peakA = p + new Vector3(-2.7f, 4.6f, 0), peakB = p + new Vector3(2.7f, 4.6f, 0);
        props.Quad(a, peakA, peakB, b, roof); props.Quad(c, peakB, peakA, d, roof);
        props.Triangle(a, d, peakA, roof * .8f); props.Triangle(b, peakB, c, roof * .8f);
        props.Box(p + Vector3.up * 1.15f, r, f, new Vector3(3.8f, .15f, .8f), timber);
        foreach (float z in new[] { -1.1f, 1.1f })
            props.Box(p + new Vector3(0, .75f, z), r, f, new Vector3(4.4f, .16f, .42f), timber);
        for (int i = -3; i <= 3; i++)
        {
            Vector3 post = p + new Vector3(i * 2.4f, 0, -4.8f);
            post.y = GroundHeight(post.x, post.z, out _);
            props.Box(post + Vector3.up * .65f, r, f, new Vector3(.16f, 1.3f, .16f), timber);
            if (i < 3)
                foreach (float y in new[] { .5f, 1f })
                    props.Box(post + r * 1.2f + Vector3.up * y, r, f, new Vector3(2.5f, .10f, .10f), timber);
        }
        // Crisp, low-poly cloud banks, distant and non-collidable. The original
        // Alpine sky remains behind them; no screen-space scenery picture.
        Vector3[] sites = { new Vector3(-1600, 1100, 700), new Vector3(1700, 1240, 1200),
            new Vector3(-2100, 1280, 1950), new Vector3(-550, 1450, 2650),
            new Vector3(850, 1400, 2600), new Vector3(2400, 1380, 2200) };
        for (int n = 0; n < sites.Length; n++)
        {
            Vector3 centre = sites[n];
            Vector3 right = Vector3.Cross(Vector3.up, (new Vector3(0, 0, 300) -
                new Vector3(centre.x, 0, centre.z)).normalized);
            for (int puff = 0; puff < 7; puff++)
            {
                float shift = (puff - 3) * 85;
                float rise = Mathf.Sin((puff + n) * 2.3f) * 28;
                Vector3 mid = centre + right * shift + Vector3.up * rise;
                float width = 100 + 45 * Mathf.Abs(Mathf.Sin(puff * 3.1f + n)), height = 42 + (puff % 3) * 22;
                for (int edge = 0; edge < 16; edge++)
                {
                    float t0 = edge * Mathf.PI / 8, t1 = (edge + 1) * Mathf.PI / 8;
                    Vector3 u = mid + right * (Mathf.Cos(t0) * width) + Vector3.up * (Mathf.Sin(t0) * height);
                    Vector3 v = mid + right * (Mathf.Cos(t1) * width) + Vector3.up * (Mathf.Sin(t1) * height);
                    Color colour = edge < 8 ? new Color(.97f, .98f, 1) : new Color(.80f, .87f, .96f);
                    clouds.Triangle(mid, u, v, colour); clouds.Triangle(mid, v, u, colour);
                }
            }
        }
    }

    private IEnumerator BuildTougeVillageSteps(int band, Transform parent)
    {
        if (band != 1 && band != 3) yield break;
        var village = RentMesh();
        try
        {
            for (int i = 0; i < (band == 3 ? 110 : 70); i++)
            {
                uint h = ForestHash(i, band, seed + 7883);
                float x = band == 3 ? -450 + i % 22 * 44 + (h & 255) / 255f * 15 :
                    (i % 2 == 0 ? -1 : 1) * (1170 + (i % 7) * 20);
                float z = band == 3 ? 1830 + i / 22 * 28 + ((h >> 8) & 255) / 255f * 9 :
                    560 + i / 7 * 38;
                if (TougeWater(x, z).shoreDistance < 25) continue;
                float y = DistantGroundHeight(x, z);
                if (y > 210) continue;
                Vector3 p = new Vector3(x, y + 2.1f, z - band * 512);
                float w = 5 + ((h >> 16) & 255) / 255f * 3, depth = 5 + ((h >> 24) & 3);
                Color plaster = i % 4 == 0 ? new Color(.86f, .77f, .59f) : new Color(.87f, .87f, .79f);
                Color roof = i % 3 == 0 ? new Color(.40f, .35f, .31f) : new Color(.64f, .26f, .16f);
                village.Box(p, Vector3.right, Vector3.forward, new Vector3(w, 4.2f, depth), plaster);
                Vector3 a = p + new Vector3(-w * .6f, 2.1f, -depth * .6f);
                Vector3 b = p + new Vector3(w * .6f, 2.1f, -depth * .6f);
                Vector3 c = p + new Vector3(w * .6f, 2.1f, depth * .6f);
                Vector3 d = p + new Vector3(-w * .6f, 2.1f, depth * .6f);
                Vector3 peakA = p + new Vector3(-w * .6f, 4.2f, 0), peakB = p + new Vector3(w * .6f, 4.2f, 0);
                village.Quad(a, peakA, peakB, b, roof); village.Quad(c, peakB, peakA, d, roof);
                village.Triangle(a, d, peakA, plaster); village.Triangle(b, peakB, c, plaster);
                if ((i & 7) == 0) yield return null;
            }
            foreach (var step in Steps(village.BakeSteps("Touge Lakeside Villages", parent, PropMaterial, false, false)))
                yield return step;
        }
        finally { ReturnMesh(village); }
    }
}
