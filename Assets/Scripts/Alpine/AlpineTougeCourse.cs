using System.Collections;
using TMPro;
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
        if (pz <= nearBank)
        {
            // One continuous mainland slope: uphill behind/right, lake below
            // the left-hand drop. No radial cone peaks or isolated road island.
            float inland = nearBank - pz;
            float rise = inland <= 1000 ? inland * .19f :
                190 + 80 * (1 - Mathf.Exp(-(inland - 1000) / 421));
            float shoreFade = Mathf.SmoothStep(0, 1, inland / 180);
            float rolls = (Mathf.PerlinNoise(px * .0022f + 17, pz * .0022f + 53) - .5f) * 25 +
                Mathf.Sin(px * .0032f) * 11;
            return 35 + rise + rolls * shoreFade;
        }
        if (pz < farBank) return 31.5f;
        // Broad overlapping WOODED ridges, rather than a row of snow cones.
        float beyond = pz - farBank;
        float shoreLift = 65 * (1 - Mathf.Exp(-beyond / 220));
        float firstAxis = 440 + 110 * Mathf.Sin(px * .0016f + .8f);
        float secondAxis = 1240 + 180 * Mathf.Sin(px * .0011f - .7f);
        float first = 120 * Mathf.Exp(-Mathf.Pow((beyond - firstAxis) / 370, 2));
        float ridgeHeight = 300 + 140 * Mathf.PerlinNoise(px * .0014f + 41, 7);
        float second = ridgeHeight * Mathf.Exp(-Mathf.Pow((beyond - secondAxis) / 580, 2));
        float folds = 12 * (Mathf.PerlinNoise(px * .004f + 91, pz * .004f + 17) - .5f);
        float landFade = 1 - Mathf.Exp(-beyond / 160);
        return 35 + shoreLift + (first + second) * landFade +
            folds * Mathf.SmoothStep(0, 1, beyond / 120);
    }

    private static void TougeLakeBanks(float x, out float near, out float far)
    {
        float u = x / 1950;
        float bay = Mathf.Sqrt(Mathf.Max(0, 1 - u * u));
        near = 1440 - 680 * bay + 70 * Mathf.Sin(x * .0019f) + 25 * Mathf.Sin(x * .0047f);
        far = 1440 + 680 * bay + 90 * Mathf.Sin(x * .0013f + .5f) + 30 * Mathf.Sin(x * .0042f + 2);
    }

    private AlpineLandscape.Water TougeWater(double x, double z)
    {
        float px = (float)x, pz = (float)z;
        TougeLakeBanks(px, out float near, out float far);
        float shore = Mathf.Max(Mathf.Max(near - pz, pz - far), Mathf.Abs(px) - 1950);
        // Match Alpine lake flow and longitudinal/across-wave coordinates.
        // Zero stream UVs made the previous lake one flat, frozen colour.
        return new AlpineLandscape.Water { level = 35, river = false, shoreDistance = shore,
            flow = new Vector2(.8f, .6f), streamUV = new Vector2(px * .8f + pz * .6f, -px * .6f + pz * .8f) };
    }

    private IEnumerator BuildTougeFurnitureSteps(bool background)
    {
        var root = new GameObject("Touge - Start Finish and Guardrails").transform;
        root.SetParent(generated, false);
        var rails = RentMesh();
        var frames = RentMesh();
        var paint = RentMesh();
        var clouds = RentMesh();
        var flowers = RentMesh();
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
                    rails.RibbonBox(p, q, a.Right, b.Right, .07f, .52f, .81f,
                        new Color(.80f, .83f, .82f), true, true);
                    if ((int)(d / 2.5) % 2 == 0)
                    {
                        rails.Box(p + Vector3.up * .38f, a.Right, a.forward,
                            new Vector3(.10f, .88f, .12f), new Color(.38f, .43f, .41f));
                        rails.Box(p + Vector3.up * .85f, a.Right, a.forward,
                            new Vector3(.09f, .08f, .09f), new Color(.97f, .83f, .12f));
                    }
                }
                // Short uphill stone retaining walls, not a second continuous
                // racing fence. Valleyside views stay unobstructed.
                if ((int)(d / 26) % 4 == 1 && Mathf.Abs(a.forward.x) > .65f)
                {
                    float side = -downhillEdge;
                    Vector3 p = a.position + a.Right * (side * (roadHalfWidth + 1.1f));
                    Vector3 q = b.position + b.Right * (side * (roadHalfWidth + 1.1f));
                    for (int layer = 0; layer < 4; layer++)
                    {
                        Color stone = Color.Lerp(new Color(.43f, .45f, .44f), new Color(.64f, .65f, .60f),
                            Mathf.Abs(Mathf.Sin((float)d * .31f + layer * 2)));
                        rails.RibbonBox(p, q, a.Right, b.Right, .24f, layer * .43f,
                            layer * .43f + .39f, stone, true, true);
                    }
                }
                if ((int)(d / 2.5) % 40 == 39)
                {
                    foreach (var step in Steps(rails.BakeSteps("Touge Safety Rail " + (int)d,
                        root, PropMaterial, true, false, background))) yield return step;
                    rails.Reuse(default);
                }
                yield return null;
            }
            var end = SampleAtDistance(CourseLength);
            rails.Box(end.position + Vector3.up * .65f, end.Right, end.forward,
                new Vector3(roadHalfWidth * 2 + 1.8f, 1.2f, .35f), new Color(.72f, .12f, .11f));
            foreach (var step in Steps(rails.BakeSteps("Touge Runoff End Barrier",
                root, PropMaterial, true, false, background))) yield return step;
            Gate(18, "TOUGE DOWNHILL", "SUMMIT / START");
            Gate(FinishDistance, "FINISH", "VALLEY / FINISH");
            TougeLookout(root, frames, clouds);
            for (double d = 32; d < CourseLength - 20; d += 27)
            {
                var s = SampleAtDistance(d);
                float angle = Vector3.SignedAngle(SampleAtDistance(d - 3).forward,
                    SampleAtDistance(d + 3).forward, Vector3.up);
                if (Mathf.Abs(angle) < 8) continue;
                float size = .7f + .8f * Mathf.Abs(Mathf.Sin((float)d * .17f));
                Vector3 p = s.position + s.Right * Mathf.Sign(angle) * (roadHalfWidth + 3.5f + size);
                Nearest(p, out float clearance, out _, false);
                if (clearance < roadHalfWidth + 2 + size) continue;
                p.y = TerrainMeshHeight(p.x, p.z) - size * .2f;
                frames.Limestone(p, size, (float)d, new Color(.58f, .59f, .54f));
            }
            for (double d = 9; d < CourseLength; d += 8)
            {
                var s = SampleAtDistance(d);
                float phase = (float)d * 1.317f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 site = s.position + s.Right * side * (roadHalfWidth + 2.4f + Mathf.Abs(Mathf.Sin(phase)) * 4);
                    Nearest(site, out float clearance, out _, false);
                    if (clearance < roadHalfWidth + 2) continue;
                    site.y = TerrainMeshHeight(site.x, site.z);
                    for (int bloom = 0; bloom < 5; bloom++)
                    {
                        Vector3 mid = site + new Vector3(Mathf.Sin(phase + bloom) * .65f, .18f,
                            Mathf.Cos(phase * 2 + bloom) * .65f);
                        float radius = .075f + .025f * Mathf.Abs(Mathf.Sin(bloom + phase));
                        for (int petal = 0; petal < 5; petal++)
                        {
                            float angle = petal * Mathf.PI * .4f;
                            Vector3 outwards = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * radius;
                            Vector3 width = new Vector3(outwards.z, 0, -outwards.x) * .40f;
                            flowers.Quad(mid - width, mid + outwards - width, mid + outwards + width, mid + width,
                                new Color(.96f, .95f, .78f));
                        }
                    }
                }
                yield return null;
            }
            foreach (var step in Steps(frames.BakeSteps("Touge Timing Gates", root, PropMaterial))) yield return step;
            foreach (var step in Steps(paint.BakeSteps("Touge Checkered Lines", root, paintMaterial, false, false))) yield return step;
            foreach (var step in Steps(clouds.BakeSteps("Touge Illustrated Cloud Banks", root, paintMaterial, false, false))) yield return step;
            SetFlag(root.Find("Touge Illustrated Cloud Banks"), "_SceneUnlit", 1);
            foreach (var step in Steps(flowers.BakeSteps("Touge Meadow Wildflowers", root, paintMaterial, false, false))) yield return step;
        }
        finally { ReturnMesh(flowers); ReturnMesh(clouds); ReturnMesh(paint); ReturnMesh(frames); ReturnMesh(rails); }

        void Gate(double distance, string title, string subtitle)
        {
            var s = SampleAtDistance(distance);
            Color ink = new Color(.065f, .08f, .085f), red = new Color(.83f, .10f, .12f);
            for (int side = -1; side <= 1; side += 2)
            {
                var p = s.position + s.Right * (side * (roadHalfWidth + 1.25f));
                frames.Box(p + Vector3.up * 2.8f, s.Right, s.forward,
                    new Vector3(.40f, 5.6f, .45f), ink, true);
                frames.Box(p + Vector3.up * .45f, s.Right, s.forward,
                    new Vector3(.9f, .9f, .9f), new Color(.65f, .65f, .59f), true);
                var flag = p + s.Right * side * 1.5f;
                frames.Box(flag + Vector3.up * 2, s.Right, s.forward,
                    new Vector3(.06f, 4, .06f), ink);
                frames.Box(flag + Vector3.up * 2.7f, s.Right, s.forward,
                    new Vector3(.7f, 2.1f, .04f), red);
                for (int stripe = -1; stripe <= 1; stripe++)
                    Stripe(flag + Vector3.up * (2.7f + stripe * .22f) - s.forward * .023f,
                        .52f, .30f, new Color(.96f, .96f, .92f));
            }
            frames.Box(s.position + Vector3.up * 5.3f, s.Right, s.forward,
                new Vector3(roadHalfWidth * 2 + 2.9f, 1.05f, .48f), ink, true);
            for (int side = -1; side <= 1; side += 2)
                for (int stripe = -1; stripe <= 1; stripe++)
                    Stripe(s.position + Vector3.up * 5.3f - s.forward * .245f +
                        s.Right * (side * (roadHalfWidth + .55f) + stripe * .23f), .18f, .52f, red);
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 12; col++)
                {
                    float left = Mathf.Lerp(-roadHalfWidth, roadHalfWidth, col / 12f);
                    float right = Mathf.Lerp(-roadHalfWidth, roadHalfWidth, (col + 1f) / 12);
                    var a = SampleAtDistance(distance + row * .45f);
                    var b = SampleAtDistance(distance + (row + 1) * .45f);
                    Vector3 up = Vector3.up * (AsphaltHeight + .012f);
                    paint.Quad(a.position + a.Right * left + up, b.position + b.Right * left + up,
                        b.position + b.Right * right + up, a.position + a.Right * right + up,
                        (row + col) % 2 == 0 ? Color.white : ink);
                }
            var run = GetComponent<TougeDownhillRun>();
            var label = new GameObject(subtitle).AddComponent<TextMeshPro>();
            label.transform.SetParent(root, false);
            label.transform.SetPositionAndRotation(s.position + Vector3.up * 5.3f - s.forward * .26f,
                Quaternion.LookRotation(s.forward));
            if (run && run.labelFont) label.font = run.labelFont;
            label.text = title;
            label.fontSize = 6.5f;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(roadHalfWidth * 2 + 1.8f, .8f);
            label.color = Color.white;

            void Stripe(Vector3 p, float width, float height, Color colour)
            {
                Vector3 diagonal = s.Right * (width * .42f) + Vector3.up * (height * .5f);
                Vector3 thickness = s.Right * (width * .20f);
                frames.Quad(p - diagonal - thickness, p + diagonal - thickness,
                    p + diagonal + thickness, p - diagonal + thickness, colour);
            }
        }
    }
}
