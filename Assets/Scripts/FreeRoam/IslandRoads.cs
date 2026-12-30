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
        var rock = new AlpineMesh();
        var rng = new System.Random(154);
        float Roll() => (float)rng.NextDouble();
        road.SetFloat("_RoadHalfWidth", Half);
        int total=0, done=0;
        foreach (var route in island.roads) total+=route.path.Count-1;
        foreach (var route in island.roads)
        {
        var samples = route.path;
        float nextPost = 0, nextOutcrop = 0, half=route.half;
        bool highway=route.kind==Route.Highway, street=route.kind==Route.Village;
        bool bridge=route.kind==Route.Bridge;
        for (int i = 0; i < samples.Count - 1; i++)
        {
            done++;
            var a = samples[i]; var b = samples[i + 1];
            var p = (a.p + b.p) * .5f;
            bool port = InTown(U(p.x),V(p.z));
            bool junction=a.junction || b.junction;
            var asphalt = !highway || junction ? plain : ribbon;
            // A single diagonal across a pitched hairpin twists the tyre
            // contact plane. Split the road into narrower strips on climbs.
            int strips=route.kind is Route.Mountain or Route.Hill or Route.Link ? 4 : 1;
            for(int strip=0;strip<strips;strip++)
            {
                float l=half*(2f*strip/strips-1), r=half*(2f*(strip+1)/strips-1);
                asphalt.RoadQuad(a.At(l), b.At(l), b.At(r), a.At(r),
                    Vector3.Cross(a.forward, a.right).normalized, Vector3.Cross(b.forward, b.right).normalized,
                    Color.white, new Vector2(l, a.distance), new Vector2(r, b.distance), true);
                asphalt.SetLastQuadAlpha(a.turn * .5f + .5f, b.turn * .5f + .5f);
            }
            if (!junction && !street && !bridge && (!port || (int)(a.distance / 4) % 2 == 0))
                Stripe(paint, a, b, -.067f, .067f, port ? Ivory : new Color(1, .64f, .16f));
            bool post = a.distance >= nextPost;
            if (post) nextPost += 3.6f;
            for (int side = -1; side <= 1; side += 2)
            {
                float edge=side*half;
                var ai = a.At(edge); var bi = b.At(edge);
                if (!highway && !street && !junction)
                    Stripe(paint,a,b,edge-side*.22f-.055f,edge-side*.22f+.055f,Ivory);
                if (bridge && U(p.x)>729 && !junction)
                {
                    structure.RibbonBox(ai,bi,a.right,b.right,.15f,-.54f,.15f,Concrete,true,true);
                    structure.RibbonBox(ai,bi,a.right,b.right,.07f,.74f,.83f,Vermilion,false,false);
                    if(post) structure.Box(ai-Up*1.3f,a.right,a.forward,new Vector3(.2f,4.3f,.24f),Timber);
                    wall.RibbonBox(ai,bi,a.right,b.right,.12f,-.4f,.83f,Color.white,false,false);
                    if(side==1) structure.RibbonBox(a.p,b.p,a.right,b.right,half,-.49f,-.055f,Timber,false,false);
                    continue;
                }
                var ao = a.At(edge + side * 1.1f) - Up * .18f;
                var bo = b.At(edge + side * 1.1f) - Up * .18f;
                // Carry the gravel-to-grass blend across the shoulder so the
                // edge can break up before the terrain takes over.
                Color inner = new(.5f,0,0,0), outer = new(.5f,0,0,Fade(0,3,1.1f));
                var na=(Up+a.right*(side*.164f)).normalized;
                var nb=(Up+b.right*(side*.164f)).normalized;
                if (side > 0)
                {
                    shoulder.SmoothTriangle(ai,bi,bo,na,nb,nb,inner,inner,outer);
                    shoulder.SmoothTriangle(ai,bo,ao,na,nb,na,inner,outer,outer);
                }
                else
                {
                    shoulder.SmoothTriangle(ao,bo,bi,na,nb,nb,outer,outer,inner);
                    shoulder.SmoothTriangle(ao,bi,ai,na,nb,na,outer,inner,inner);
                }
                if (junction || port || street || bridge) continue;
                var left = a.At(edge + side * .85f); var right = b.At(edge + side * .85f);
                // Rails protect exposed corners only. Leave both sides of
                // every intersection and the open banks accessible.
                if (side < 0 && highway && !Island.Beach(U(p.x),V(p.z)) && Abs(a.turn)>.22f)
                {
                    structure.RibbonBox(left, right, a.right, b.right, .075f, .39f, .70f, Ivory, false, false);
                    structure.RibbonBox(left, right, a.right, b.right, .09f, .51f, .57f, Steel, false, false);
                    if (post)
                    {
                        structure.Box(left + Up * .28f, a.right, a.forward, new Vector3(.14f, 1, .15f), Charcoal);
                        structure.Box(left + Up * .77f, a.right, a.forward, new Vector3(.17f, .12f, .17f), Vermilion);
                    }
                    wall.RibbonBox(left, right, a.right, b.right, .1f, -.4f, .85f, Color.white, false, false);
                }
                if (side < 0 || !post) continue;
                // Broken groups on the inner bank, independent of guardrail spacing.
                if (a.distance >= nextOutcrop && (p.y>12 || highway && p.z<0))
                {
                    float size = 1.7f + Roll() * 3.3f;
                    var stone = a.At(half + size + 4 + Roll()*4);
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
                if (Abs(a.turn) > .63f && i % 4 == 0)
                {
                    var pole = a.At(half + 1.7f);
                    if(island.clearance[Index(pole.x,pole.z)]<.8f) continue;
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
            if ((i+1) % (strips==1 ? 144 : 240) != 0 && i != samples.Count - 2) continue;
            if (street && done<total && plain.VertexCount<4200) continue;
            Bake(ribbon, "Coast road " + (int)a.distance, road, 2400, Kind.Road);
            Bake(plain, route.kind.ToString(), pad, 2400, Kind.Road);
            Bake(shoulder, "Verge", meadow, 1700, Kind.Gravel);
            Bake(paint, "Centre paint", lane, 460);
            Bake(structure, "Guardrail and quay", props, 820, shadows: true);
            Bake(wall, "Sliding rail", null, 0);
            Bake(rock, "Bank outcrops", cliff, 1600, Kind.Gravel, shadows: true);
            Progress = .42f + .29f * done / total;
            yield return 0;
        }
        }
    }

    private static void Stripe(AlpineMesh m, Section a, Section b, float x, float y, Color paint)
    {
        var lift = Up * .008f;
        m.Quad(a.At(x) + lift, b.At(x) + lift, b.At(y) + lift, a.At(y) + lift, paint);
    }
}
