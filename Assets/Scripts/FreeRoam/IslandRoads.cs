using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Island;
using Kind = TireEffectSurface.Kind;

public sealed partial class FreeRoamWorld
{
    private static readonly Vector3 Up = Vector3.up, East = Vector3.right, North = Vector3.forward;
    private static readonly Color Concrete = new Color32(164, 163, 151, 255), Steel = new Color32(185, 194, 198, 255),
        Vermilion = new Color32(204, 54, 43, 255), Charcoal = new Color32(46, 56, 65, 255),
        Ivory = new Color32(244, 236, 206, 255), Timber = new Color32(115, 82, 58, 255);

    internal readonly List<(Vector3 centre, float radius)> stones = new();

    private bool ClearOfStones(Vector3 p, float radius)
    {
        foreach (var stone in stones)
        {
            float dx = p.x - stone.centre.x, dz = p.z - stone.centre.z;
            float separation = radius + stone.radius;
            if (dx*dx + dz*dz < separation*separation) return false;
        }
        return true;
    }

    // Both the large anchor and its smaller neighbours need a shelf of their
    // own. Limestone extends about 0.4 radii below its origin; sink the base
    // further so the downhill edge meets soil even on a tilted shelf.
    private bool SetStone(AlpineMesh mesh, Vector3 point, float size, float angle, bool tidal)
    {
        int k = Index(point.x, point.z);
        if (island.seaward[k] != tidal || island.clearance[k] < size + 3.6f ||
            island.SteepestGrade(point.x, point.z, size) > .40f) return false;
        point.y = island.Ground(point.x,point.z);
        if (tidal && (point.y > -.1f || point.y < -size * .48f)) return false;
        if (!ClearOfStones(point, size * .76f)) return false;
        stones.Add((point, size));
        mesh.Limestone(point - Up * (size * (tidal ? .17f : .30f)), size, angle, Concrete);
        return true;
    }

    private IEnumerable<int> Roads()
    {
        var ribbon = new AlpineMesh(); var plain = new AlpineMesh(); var paint = new AlpineMesh();
        var shoulder = new AlpineMesh(); var structure = new AlpineMesh(); var wall = new AlpineMesh();
        var plants = new AlpineMesh(); var rock = new AlpineMesh();
        var rng = new System.Random(154);
        float Roll() => (float)rng.NextDouble();
        road.SetFloat("_RoadHalfWidth", Half);
        var samples = island.samples;
        float nextPost = 0, nextOutcrop = 0;
        for (int i = 0; i < samples.Count - 1; i++)
        {
            var a = samples[i]; var b = samples[i + 1];
            var p = (a.p + b.p) * .5f;
            bool port = p.x < -240 && Abs(p.z + 124) < 68;
            bool beach = p.z > 165 && Abs(p.x + 55) < 56;
            bool wide = a.apron > 0 || b.apron > 0;
            float al = -Half - a.apron, bl = -Half - b.apron;
            var asphalt = wide ? plain : ribbon;
            asphalt.RoadQuad(a.At(al), b.At(bl), b.At(Half), a.At(Half),
                Vector3.Cross(a.forward, a.right).normalized, Vector3.Cross(b.forward, b.right).normalized,
                Color.white, new Vector2(-Half, a.distance), new Vector2(Half, b.distance), true);
            asphalt.SetLastQuadAlpha(a.turn * .5f + .5f, b.turn * .5f + .5f);
            if (!port || (int)(a.distance / 4) % 2 == 0)
                Stripe(paint, a, b, -.067f, .067f, port ? Ivory : new Color(1, .64f, .16f));
            if (wide) Stripe(paint, a, b, Half - .36f, Half - .23f, Ivory);
            bool post = a.distance >= nextPost;
            if (post) nextPost += 3.6f;
            for (int side = -1; side <= 1; side += 2)
            {
                float l = side < 0 ? al : Half, r = side < 0 ? bl : Half;
                var ai = a.At(l); var bi = b.At(r);
                var ao = a.At(l + side * 1.1f) - Up * .16f;
                var bo = b.At(r + side * 1.1f) - Up * .16f;
                Color verge = new(.61f,.59f,.52f,0);
                if (side > 0) shoulder.Quad(ai, bi, bo, ao, verge);
                else shoulder.Quad(ao, bo, bi, ai, verge);
                var left = a.At(l + side * .85f); var right = b.At(r + side * .85f);
                if (side < 0 && !beach && !wide)
                {
                    if (port)
                    {
                        structure.RibbonBox(left, right, a.right, b.right, .19f, -.25f, .43f, Concrete, true, true);
                        structure.RibbonBox(left, right, a.right, b.right, .22f, .43f, .49f, Ivory, false, false);
                    }
                    else
                    {
                        structure.RibbonBox(left, right, a.right, b.right, .075f, .39f, .70f, Ivory, false, false);
                        structure.RibbonBox(left, right, a.right, b.right, .09f, .51f, .57f, Steel, false, false);
                        if (post)
                        {
                            structure.Box(left + Up * .28f, a.right, a.forward, new Vector3(.14f, 1, .15f), Charcoal);
                            structure.Box(left + Up * .77f, a.right, a.forward, new Vector3(.17f, .12f, .17f), Vermilion);
                        }
                    }
                    wall.RibbonBox(left, right, a.right, b.right, port ? .2f : .1f, -.4f, port ? .49f : .85f, Color.white, false, false);
                }
                if (port || wide) continue;
                for (int n = 0; n < 6; n++)
                {
                    var g = Vector3.Lerp(ao, bo, Roll()) + a.right * side * (.03f + Roll() * 2.3f);
                    g.y = island.Ground(g.x, g.z) - .035f;
                    plants.GrassClump(g, .16f + .35f * Roll(), i + n, new Color(.57f, .68f, .28f));
                }
                if (side < 0 || !post) continue;
                // Broken groups on the inner bank, independent of guardrail spacing.
                if (a.distance >= nextOutcrop && (p.x > 130 || p.z < -192 || (p.x < -200 && p.z > 0 && p.z < 90)))
                {
                    float size = 1.7f + Roll() * 3.3f;
                    var stone = a.At(Half + size + 4 + Roll()*4);
                    if (SetStone(rock, stone, size, i, false))
                    {
                        nextOutcrop = a.distance + 18 + 38*Roll();
                        for (int n = -1; n <= 1; n += 2)
                        {
                            var offset = a.forward * (n * size * 1.4f) + a.right * (Roll() * 4 - 2);
                            SetStone(rock, stone + offset, size * (.24f + Roll()*.34f), i+n, false);
                        }
                    }
                }
                if (Abs(a.turn) > .61f && i % 3 == 0)
                {
                    var pole = a.At(Half + 1.7f);
                    var face = pole + Up * 1.62f;
                    structure.Box(pole + Up * .74f, a.right, a.forward, new Vector3(.08f, 2, .08f), Steel);
                    structure.Box(face, a.right, a.forward, new Vector3(.72f,.83f,.08f), Ivory);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var tip = face + a.right * Sign(a.turn) * .3f - a.forward * .06f;
                        var tail = tip - a.right * Sign(a.turn) * .38f + Up * s * .34f;
                        var width = a.right * Sign(a.turn) * .21f;
                        structure.Quad(tip, tail, tail - width, tip - width, Vermilion);
                        structure.Quad(tip - width, tail - width, tail, tip, Vermilion);
                    }
                }
            }
            if (i % 80 != 79 && i != samples.Count - 2) continue;
            Bake(ribbon, "Coast road " + (int)a.distance, road, 1050, Kind.Road);
            Bake(plain, "Lighthouse turnout", pad, 1050, Kind.Road);
            Bake(shoulder, "Verge", meadow, 960, Kind.Gravel);
            Bake(paint, "Centre paint", lane, 460);
            Bake(structure, "Guardrail and quay", props, 820, shadows: true);
            Bake(wall, "Sliding rail", null, 0);
            Bake(rock, "Bank outcrops", mountainMaterial, 1600, Kind.Gravel, shadows: true);
            Bake(plants, "Verge grass", grassMaterial, 125);
            Progress = .42f + .29f * i / samples.Count;
            yield return 0;
        }
    }

    private static void Stripe(AlpineMesh m, Section a, Section b, float x, float y, Color paint)
    {
        var lift = Up * .008f;
        m.Quad(a.At(x) + lift, b.At(x) + lift, b.At(y) + lift, a.At(y) + lift, paint);
    }
}
