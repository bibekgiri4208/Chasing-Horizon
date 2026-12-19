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
        var lake = TougeWater(x, z);
        if (lake.shoreDistance < 0)
            return 34.85f - 24 * (1 - Mathf.Exp(lake.shoreDistance / 65));
        if (pz <= nearBank)
        {
            float inland = nearBank - pz;
            // Fit the mainland to the route's overall slope, NOT to the wavy
            // shoreline. The latter made every road bend sit on its own mound.
            // Stretch the fitted mainland with the steeper road, while the
            // shoreline and lake level stay fixed. Otherwise it cuts into hills.
            float slope = AlpineRoadPath.TougeSummitHeight +
                (178.2f - pz * .1564f - px * .0041f - 180) * (AlpineRoadPath.TougeMeanGrade / .055f);
            float relief = Mathf.PerlinNoise(px * .0028f + 17, pz * .0028f + 53) - .5f;
            float away = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(110, 500, Mathf.Abs(px)));
            slope += relief * Mathf.Lerp(3, 28, away);
            float meadowFold = (Mathf.PerlinNoise(px * .012f + 73, pz * .008f + 29) - .5f) * 5 +
                Mathf.Sin(px * .025f + pz * .011f) * 1.2f;
            slope += meadowFold;
            if (slope > 300) slope = 300 + 100 * (1 - Mathf.Exp(-(slope - 300) / 100));
            float coast = 35 + Mathf.Max(inland, lake.shoreDistance) * .12f;
            return Mathf.Lerp(coast, Mathf.Max(coast, slope),
                Mathf.SmoothStep(0, 1, inland / 230));
        }
        if (pz < farBank) return 35 + lake.shoreDistance * .12f;
        // Independent, overlapping ridge axes with uneven crests and valleys.
        // No summed Gaussian humps and no single straight green horizon wall.
        float beyond = pz - farBank;
        float first = Ridge(210, 380, 75, 110, 17);
        float second = Ridge(800, 690, 90, 360, 71);
        float third = Ridge(1650, 1000, 110, 490, 137);
        float sideCoast = Mathf.Max(0, Mathf.Abs(px) - 1950) * .12f;
        float shelf = 22 * (1 - Mathf.Exp(-beyond / 120));
        return 35 + Mathf.Max(sideCoast, shelf +
            Mathf.Max(first, Mathf.Max(second, third)) * Mathf.SmoothStep(0, 1, beyond / 95));

        float Ridge(float axis, float width, float low, float variation, float phase)
        {
            float crest = Mathf.PerlinNoise(px * .0012f + phase, phase) * .65f +
                Mathf.PerlinNoise(px * .0037f + phase, phase + 11) * .25f +
                Mathf.PerlinNoise(px * .011f + phase, phase + 31) * .10f;
            float bend = (Mathf.PerlinNoise(px * .0019f + phase, 91) - .5f) * width * .65f;
            float profile = Mathf.Max(0, 1 - Mathf.Abs(beyond - axis - bend) / width);
            return (low + variation * crest) * Mathf.Pow(profile, 1.25f);
        }
    }

    private static void TougeLakeBanks(float x, out float near, out float far)
    {
        float u = x / 1950;
        float bay = Mathf.Sqrt(Mathf.Max(0, 1 - u * u));
        near = 1440 - 680 * bay + 70 * Mathf.Sin(x * .0019f) + 25 * Mathf.Sin(x * .0047f);
        far = 1440 + 680 * bay + 90 * Mathf.Sin(x * .0013f + .5f) + 30 * Mathf.Sin(x * .0042f + 2);
        // Readable coves and projecting headlands, rather than one nearly
        // straight far-bank contour when seen from the road across the lake.
        far += bay * (240 * Mathf.Exp(-Mathf.Pow((x + 100) / 260, 2)) +
            180 * Mathf.Exp(-Mathf.Pow((x - 1300) / 260, 2)) -
            340 * Mathf.Exp(-Mathf.Pow((x + 850) / 280, 2)) -
            430 * Mathf.Exp(-Mathf.Pow((x - 500) / 400, 2)));
    }

    private AlpineLandscape.Water TougeWater(double x, double z)
    {
        float px = (float)x, pz = (float)z;
        TougeLakeBanks(px, out float near, out float far);
        float shore = Mathf.Max(Mathf.Max(near - pz, pz - far), Mathf.Abs(px) - 1950);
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
                var b = SampleAtDistance(System.Math.Min(d + 2.5, CourseLength));
                float bend = Vector3.SignedAngle(a.forward, b.forward, Vector3.up);
                float downhillEdge = a.Right.z >= 0 ? 1 : -1;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = a.position + a.Right * (side * (roadHalfWidth + .85f));
                    Vector3 q = b.position + b.Right * (side * (roadHalfWidth + .85f));
                    bool outside = Mathf.Abs(a.forward.z) > .65f ? side == -Mathf.Sign(bend) : side == downhillEdge;
                    if (!outside) continue;
                    TougeRailContact(wall, apron, d, side);
                    // Narrow folded steel rail, not a thick concrete-looking slab.
                    rails.RibbonBox(p, q, a.Right, b.Right, .035f, .53f, .68f,
                        new Color(.52f, .57f, .58f), true, true);
                    rails.RibbonBox(p, q, a.Right, b.Right, .055f, .49f, .53f,
                        new Color(.68f, .72f, .71f), true, true);
                    rails.RibbonBox(p, q, a.Right, b.Right, .055f, .68f, .72f,
                        new Color(.76f, .79f, .77f), true, true);
                    foreach (float edge in new[] { -.055f, .055f })
                        foreach (float y in new[] { .49f, .72f })
                            InkPrism(railInk, p + a.Right * edge + Vector3.up * y,
                                q + b.Right * edge + Vector3.up * y, .016f, ink);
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
                    foreach (var step in Steps(rails.BakeSteps("Touge Safety Rail " + (int)d,
                        root, PropMaterial, false, false))) yield return step;
                    rails.Reuse(default);
                    foreach (var step in Steps(railInk.BakeSteps("Touge Rail Ink " + (int)d,
                        root, InkMaterial, false, false))) yield return step;
                    SetFlag(root.Find("Touge Rail Ink " + (int)d), "_SceneUnlit", 1);
                    railInk.Reuse(default);
                    foreach (var step in Steps(BakeTougeRailContactSteps(null, apron, root,
                        ((int)d).ToString(), background))) yield return step;
                    apron.Reuse(default);
                }
                yield return null;
            }
            var end = SampleAtDistance(CourseLength);
            rails.Box(end.position + Vector3.up * .60f, end.Right, end.forward,
                new Vector3(roadHalfWidth * 2 + 1.8f, .23f, .11f), new Color(.58f, .63f, .63f));
            wall.Box(end.position + Vector3.up * .275f, end.Right, end.forward,
                new Vector3(roadHalfWidth * 2 + 1.8f, 1.45f, .22f), Color.white);
            foreach (var step in Steps(rails.BakeSteps("Touge Runoff End Barrier",
                root, PropMaterial, false, false))) yield return step;
            foreach (var step in Steps(BakeTougeRailContactSteps(wall, apron, root,
                "Final", background))) yield return step;
            foreach (var step in Steps(railInk.BakeSteps("Touge Rail Ink Final", root, InkMaterial, false, false))) yield return step;
            SetFlag(root.Find("Touge Rail Ink Final"), "_SceneUnlit", 1);
            SetFlag(root, "_OutlinePixels", 0);
            foreach (var step in Steps(RegisterSurfaceContactSteps(root.gameObject))) yield return step;
        }
        finally { ReturnMesh(apron); ReturnMesh(wall); ReturnMesh(railInk); ReturnMesh(rails); }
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
