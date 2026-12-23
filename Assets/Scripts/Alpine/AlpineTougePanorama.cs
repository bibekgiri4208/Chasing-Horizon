using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    // Eight 512 m bands from -1024 to 3072 cover the lake and its low shelf.
    private const int TougeBackdropBands = 8;
    public Material tougeHillMaterial;

    // Radius, artwork height, repeats per radian and skyline offset. The
    // water shader intersects the same cylinders for camera-correct mirrors.
    private static readonly Vector4[] HillArcs = {
        new Vector4(2480, 505, .57f, .22f),
        new Vector4(3210, 840, .48f, .66f),
        new Vector4(4270, 1300, .43f, .36f)
    };
    private static readonly string[] HillMaps = { "_HillNear", "_HillMiddle", "_HillFar" };
    private const float HillCentreZ = 420;

    private void BuildTougeHillBillboards()
    {
        if (!tougeHillMaterial) return;
        const int segments = 128;
        const int rows = 5;
        var left = new (Vector3 position, Color data)[rows + 1];
        var right = new (Vector3 position, Color data)[rows + 1];
        var mesh = RentMesh();
        try
        {
            for (int layer = 0; layer < HillArcs.Length; layer++)
            {
                Vector4 arc = HillArcs[layer];
                mesh.Reuse(default);
                // Fold the foot of each painted strip forward onto the shelf.
                // The two wings curl back inside the generated terrain, then
                // descend below it without vertically squashing the artwork.
                for (int i = 0; i <= segments; i++)
                {
                    float angle = Mathf.Lerp(-1.9f, 1.9f, (float)i / segments);
                    float wing = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.41f, 1.9f, Mathf.Abs(angle)));
                    float radius = Mathf.Lerp(arc.x, Mathf.Min(arc.x, 3450), wing);
                    float x = Mathf.Sin(angle), z = Mathf.Cos(angle);
                    // At the side coves an inward step changes both x and z.
                    // Keep the entire skirt outside the lake's radial envelope.
                    float reach = Mathf.Min(radius - 2360, 280 + 170 * Mathf.PerlinNoise(angle * 6 + 20, layer + .5f));
                    for (int row = 0; row <= rows; row++)
                    {
                        float v = (float)row / rows;
                        float r = radius - reach * (1 - Mathf.SmoothStep(0, 1, v / .6f));
                        var p = new Vector3(x * r, (v - wing) * arc.y, HillCentreZ + z * r);
                        // Interpolate signed clearance so both surfaces use
                        // identical world-space canopy colour at the join.
                        float clearance = p.y - TougeGroundHeight(p.x, p.z);
                        right[row] = (p, new Color(clearance, 0, 0));
                        if (i == 0 || row == 0) continue;
                        var a = left[row - 1]; var b = left[row];
                        var c = right[row]; var d = right[row - 1];
                        Vector3 n = new Vector3(-x, 0, -z);
                        mesh.SmoothTriangle(a.position, b.position, c.position, n, n, n, a.data, b.data, c.data);
                        mesh.SmoothTriangle(a.position, c.position, d.position, n, n, n, a.data, c.data, d.data);
                        float u = angle * arc.z + arc.w;
                        mesh.SetLastQuadUV(new Vector2(u - 3.8f * arc.z / segments, v - 1f / rows), new Vector2(u, v));
                    }
                    (left, right) = (right, left);
                }
                var card = mesh.Bake("Touge Hill Billboards " + layer, generated, tougeHillMaterial, false, false);
                var block = new MaterialPropertyBlock();
                block.SetTexture("_BaseMap", tougeHillMaterial.GetTexture(HillMaps[layer]));
                block.SetFloat("_LayerDepth", layer * .5f);
                card.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }
        }
        finally { ReturnMesh(mesh); }
    }

    private void BindTougeReflections(MeshRenderer renderer)
    {
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetFloat("_HillCentreZ", HillCentreZ);
        block.SetVectorArray("_HillArcs", HillArcs);
        foreach (string map in HillMaps)
            block.SetTexture(map, tougeHillMaterial.GetTexture(map));
        renderer.SetPropertyBlock(block);
    }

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
