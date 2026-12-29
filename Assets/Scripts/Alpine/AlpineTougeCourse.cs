using System.Collections;
using UnityEngine;

// Opt-in fixed course over Alpine's shared rendering/collision infrastructure.
// The existing endless scenes retain their default path and landscape.
public sealed partial class AlpineEndlessRoad
{
    [Header("Finite touge course")]
    public bool tougeDownhill;
    public double CourseLength => tougeDownhill && path != null ? path.Length : 0;
    public double FinishDistance => System.Math.Max(0, CourseLength - 34);

    private float TougeGroundHeight(double x, double z)
    {
        float px = (float)x, pz = (float)z;
        TougeLakeBanks(px, out float nearBank, out float farBank);
        float shore = TougeShoreDistance(px, pz, nearBank, farBank);
        if (shore < 0)
            return 34.85f - 24 * (1 - Mathf.Exp(shore / 65));
        if (pz <= nearBank)
        {
            float inland = nearBank - pz;
            // Fit the mainland to the route's overall slope, NOT to the wavy
            // shoreline. The latter made every road bend sit on its own mound.
            float slope = AlpineRoadPath.TougeSummitHeight +
                (178.2f - pz * .1564f - px * .0041f - 180) * (AlpineRoadPath.TougeMeanGrade / .055f);
            float relief = Mathf.PerlinNoise(px * .0028f + 17, pz * .0028f + 53) - .5f;
            float away = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(110, 500, Mathf.Abs(px)));
            slope += relief * Mathf.Lerp(3, 28, away);
            float meadowFold = (Mathf.PerlinNoise(px * .012f + 73, pz * .008f + 29) - .5f) * 5 +
                Mathf.Sin(px * .025f + pz * .011f) * 1.2f;
            slope += meadowFold;
            if (slope > 300) slope = 300 + 100 * (1 - Mathf.Exp(-(slope - 300) / 100));
            // Break up the formerly ruler-straight horizon at either end
            // of the lake. These shoulders sit beyond the outermost coves.
            if (Mathf.Abs(px) > 1950)
            {
                float shoulder = Mathf.SmoothStep(0, 1, (Mathf.Abs(px) - 1950) / 850);
                float fold = Mathf.PerlinNoise(px * .002f + 94, pz * .0018f + 32);
                slope += shoulder * (90 + 240 * fold + 55 * relief);
            }
            float coast = 35 + Mathf.Max(inland, shore) * .12f;
            return Mathf.Lerp(coast, Mathf.Max(coast, slope),
                Mathf.SmoothStep(0, 1, inland / 100));
        }
        if (pz < farBank) return 35 + shore * .12f;
        // Only the low, irregular shoreline needs real relief. The forested
        // skyline beyond it is painted on three distant billboard arcs.
        float beyond = pz - farBank;
        float sideCoast = Mathf.Max(0, Mathf.Abs(px) - 1950) * .12f;
        float shelf = (7 + 48 * Mathf.PerlinNoise(px * .004f + 17, pz * .005f) +
            9 * Mathf.PerlinNoise(px * .026f, pz * .022f)) * (1 - Mathf.Exp(-beyond / 105));
        return 35 + Mathf.Max(sideCoast, shelf);
    }

    private static void TougeLakeBanks(float x, out float near, out float far)
    {
        float u = x / 1950;
        float bay = Mathf.Sqrt(Mathf.Max(0, 1 - u * u));
        near = 1440 - 680 * bay + 70 * Mathf.Sin(x * .0019f) + 25 * Mathf.Sin(x * .0047f);
        // A broad inlet along the last switchback reaches the lakeside
        // paddock. The same contour drives the water mesh, bank and tree line.
        near -= 207 * Mathf.Exp(-Mathf.Pow((x - 159) / 380, 2));
        far = 1440 + 680 * bay + 90 * Mathf.Sin(x * .0013f + .5f) + 30 * Mathf.Sin(x * .0042f + 2);
        // Readable coves and projecting headlands, rather than one nearly
        // straight far-bank contour when seen from the road across the lake.
        far += bay * (240 * Mathf.Exp(-Mathf.Pow((x + 100) / 260, 2)) +
            180 * Mathf.Exp(-Mathf.Pow((x - 1300) / 260, 2)) -
            340 * Mathf.Exp(-Mathf.Pow((x + 850) / 280, 2)) -
            430 * Mathf.Exp(-Mathf.Pow((x - 500) / 400, 2)));
    }

    private static float TougeShoreDistance(float x, float z, float near, float far) =>
        Mathf.Max(Mathf.Max(near - z, z - far), Mathf.Abs(x) - 1950);

    private AlpineLandscape.Water TougeWater(double x, double z)
    {
        float px = (float)x, pz = (float)z;
        TougeLakeBanks(px, out float near, out float far);
        float shore = TougeShoreDistance(px, pz, near, far);
        return new AlpineLandscape.Water { level = 35, river = false, shoreDistance = shore,
            flow = new Vector2(.8f, .6f), streamUV = new Vector2(px * .8f + pz * .6f, -px * .6f + pz * .8f) };
    }

    private IEnumerator BuildTougeFurnitureSteps(bool background)
    {
        var root = new GameObject("Touge - Road Safety Rails").transform;
        root.SetParent(generated, false);
        var rails = RentMesh();
        var railInk = RentMesh();
        var wall = RentMesh();
        var apron = RentMesh();
        Color ink = new Color(.045f, .060f, .065f);
        try
        {
            // Cullable batches, shared materials, no per-post MonoBehaviours or
            // dynamic rigidbodies. Only the roadside safety rail has collision.
            for (double d = 0; d < CourseLength; d += 2.5)
            {
                var a = SampleAtDistance(d);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = a.position + a.Right * (side * (roadHalfWidth + .85f));
                    if (!TougeHasRail(d, side)) continue;
                    TougeRailContact(wall, apron, d, side);
                    // Follow intermediate points of the contact spline. Share
                    // the banked cross section between spans, so the ink has
                    // neither a wedge-shaped gap nor an end cap at each joint.
                    var from = a;
                    for (int part = 1; part <= 2; part++)
                    {
                        var to = SampleAtDistance(d + part * 1.25);
                        bool start = part == 1 && !TougeHasRail(d - 2.5, side);
                        bool end = part == 2 && !TougeHasRail(d + 2.5, side);
                        RailSpan(rails, railInk, from, to, side * (roadHalfWidth + .85f), start, end, ink);
                        from = to;
                    }
                    if ((int)(d / 2.5) % 2 == 0)
                    {
                        rails.Box(p + Vector3.up * .32f, a.Right, a.forward,
                            new Vector3(.065f, .78f, .085f), new Color(.33f, .38f, .38f));
                        for (int sx = -1; sx <= 1; sx += 2)
                            for (int sz = -1; sz <= 1; sz += 2)
                            {
                                Vector3 edge = p + a.Right * (sx * .0325f) + a.forward * (sz * .0425f);
                                InkPrism(railInk, edge - Vector3.up * .07f, edge + Vector3.up * .71f, .010f, ink);
                            }
                    }
                }
                if ((int)(d / 2.5) % 40 == 39)
                {
                    StartupProgress = .20f + .06f * (float)(d / CourseLength);
                    foreach (var step in Steps(rails.BakeSteps("Touge Safety Rail " + (int)d,
                        root, PropMaterial, false, true, maximumUploadVertices: 16380))) yield return step;
                    rails.Reuse(default);
                    foreach (var step in Steps(railInk.BakeSteps("Touge Rail Ink " + (int)d,
                        root, InkMaterial, false, false, maximumUploadVertices: 16380))) yield return step;
                    var inkBatch = root.Find("Touge Rail Ink " + (int)d);
                    SetFlag(inkBatch, "_SceneUnlit", 1);
                    railInk.Reuse(default);
                    foreach (var step in Steps(BakeTougeRailContactSteps(null, apron, root,
                        ((int)d).ToString(), background))) yield return step;
                    apron.Reuse(default);
                }
                yield return null;
            }
            foreach (var step in Steps(rails.BakeSteps("Touge Safety Rail Final",
                root, PropMaterial, false, true))) yield return step;
            foreach (var step in Steps(BakeTougeRailContactSteps(wall, apron, root,
                "Final", background))) yield return step;
            foreach (var step in Steps(railInk.BakeSteps("Touge Rail Ink Final", root, InkMaterial, false, false))) yield return step;
            SetFlag(root.Find("Touge Rail Ink Final"), "_SceneUnlit", 1);
            SetFlag(root, "_OutlinePixels", 0);
            foreach (var step in Steps(RegisterSurfaceContactSteps(root.gameObject))) yield return step;
        }
        finally { ReturnMesh(apron); ReturnMesh(wall); ReturnMesh(railInk); ReturnMesh(rails); }
    }

    private static void RailSpan(AlpineMesh rails, AlpineMesh lines, in AlpineRoadPath.Sample a,
        in AlpineRoadPath.Sample b, float offset, bool start, bool end, Color ink)
    {
        Vector3 ar = a.Right, br = b.Right;
        Vector3 p = a.position + ar * offset, q = b.position + br * offset;
        rails.RibbonBox(p, q, ar, br, .035f, .53f, .68f, new Color(.52f, .57f, .58f), start, end);
        rails.RibbonBox(p, q, ar, br, .055f, .49f, .53f, new Color(.68f, .72f, .71f), start, end);
        rails.RibbonBox(p, q, ar, br, .055f, .68f, .72f, new Color(.76f, .79f, .77f), start, end);
        const float radius = .016f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 left = p + ar * (side * .055f), right = q + br * (side * .055f);
            lines.RibbonBox(left, right, ar, br, radius, .49f - radius, .49f + radius, ink, start, end);
            lines.RibbonBox(left, right, ar, br, radius, .72f - radius, .72f + radius, ink, start, end);
        }
    }

    private static void InkPrism(AlpineMesh mesh, Vector3 a, Vector3 b, float radius, Color color)
    {
        Vector3 axis = (b - a).normalized;
        Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized * radius;
        Vector3 v = Vector3.Cross(axis, u).normalized * radius;
        mesh.Quad(a - u - v, a + u - v, b + u - v, b - u - v, color);
        mesh.Quad(a + u - v, a + u + v, b + u + v, b + u - v, color);
        mesh.Quad(a + u + v, a - u + v, b - u + v, b + u + v, color);
        mesh.Quad(a - u + v, a - u - v, b - u - v, b - u + v, color);
        mesh.Quad(a - u + v, a + u + v, a + u - v, a - u - v, color);
        mesh.Quad(b - u - v, b + u - v, b + u + v, b - u + v, color);
    }
}
