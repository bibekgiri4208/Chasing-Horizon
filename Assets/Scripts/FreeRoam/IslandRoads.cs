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

    // Sample the actual adjoining road, including T-junctions where only
    // one edge opens up. The three clearances drive paint and the corner flare.
    private sealed class Crossings
    {
        private readonly Dictionary<Vector2Int,List<(Road road,Vector3 a,Vector3 b)>> cells=new();
        private static Vector2Int Cell(Vector3 p)=>new(FloorToInt(p.x/16),FloorToInt(p.z/16));
        internal Crossings(Island map)
        {
            foreach(var route in map.roads)
            for(int i=1;i<route.path.Count;i++)
            {
                var a=route.path[i-1].p;
                var b=route.path[i].p;
                var key=Cell(a);
                if(!cells.TryGetValue(key,out var list)) cells[key]=list=new();
                list.Add((route,a,b));
            }
        }
        internal Color Mask(Road route,Section s)
        {
            float half=route.half;
            if(!s.junction && route.kind!=Route.Village) return new Color(1,1,1,half/5);
            var cell=Cell(s.p);
            var left=s.At(-half); var right=s.At(half);
            float l=4,r=4,c=4;
            for(int x=-1;x<=1;x++)
            for(int z=-1;z<=1;z++)
            {
                if(!cells.TryGetValue(cell+new Vector2Int(x,z),out var segments)) continue;
                foreach(var (other,a,b) in segments)
                {
                    if(other==route || (a-s.p).sqrMagnitude>144) continue;
                    var delta=b-a;
                    float inv=1/delta.sqrMagnitude;
                    float Gap(Vector3 p)
                    {
                        var d=p-a;
                        float along=Vector3.Dot(d,delta)*inv;
                        if(!other.loop)
                        {
                            var first=other.path[0]; var last=other.path[^1];
                            if(((p-first.p).sqrMagnitude<64 && Vector3.Dot(p-first.p,first.forward)<-.5f) ||
                               ((p-last.p).sqrMagnitude<64 && Vector3.Dot(p-last.p,last.forward)>.5f))
                                return 4;
                        }
                        return (d-delta*Clamp01(along)).magnitude-other.half;
                    }
                    l=Min(l,Gap(left)); r=Min(r,Gap(right)); c=Min(c,Gap(s.p));
                }
            }
            return new Color(Clamp01(l*.25f),Clamp01(r*.25f),Clamp01(c*.25f),half/5);
        }
    }

    // Refine only around town corners. Keep the traced centres, distances
    // and tyre plane exactly on their original straight spans.
    private static List<Section> PavementSamples(Road road)
    {
        if(road.kind!=Route.Village && road.kind!=Route.Highway) return road.path;
        var path=new List<Section>(road.path.Count);
        for(int i=1;i<road.path.Count;i++)
        {
            var a=road.path[i-1]; var b=road.path[i];
            path.Add(a);
            if((!a.junction && !b.junction) || !InTown(U(a.p.x),V(a.p.z))) continue;
            for(int j=1;j<5;j++)
            {
                float t=j*.2f;
                var s=a;
                s.p=Vector3.Lerp(a.p,b.p,t);
                s.forward=Vector3.Lerp(a.forward,b.forward,t).normalized;
                s.right=Vector3.Lerp(a.right,b.right,t).normalized;
                s.distance=Lerp(a.distance,b.distance,t);
                s.junction=true;
                path.Add(s);
            }
        }
        path.Add(road.path[^1]);
        return path;
    }

    private Vector3 VergePoint(Vector3 inner,Vector3 direction)
    {
        var outer=inner+direction*1.58f;
        outer.y=Min(inner.y-.05f,island.Ground(outer.x,outer.z)-.04f);
        return outer;
    }

    // Round the service lanes that end in the grass. Carry both the white
    // edge and the feathered gravel all the way around the turning head.
    private void StreetEnd(AlpineMesh asphalt,AlpineMesh shoulder,Section s,float half,int sign)
    {
        var origin=new Color(0,0,0,0);
        var rim=new Color(1,0,0,0);
        Vector3 Axis(int i)=>sign*(s.forward*Sin(PI*i/20)-s.right*Cos(PI*i/20));
        for(int i=0;i<20;i++)
        {
            var l=Axis(i); var r=Axis(i+1);
            var a=s.p+l*half; var b=s.p+r*half;
            var c=VergePoint(a,l); var d=VergePoint(b,r);
            asphalt.SmoothTriangle(s.p,a,b,Up,Up,Up,origin,rim,rim);
            shoulder.SmoothTriangle(a,c,d,Up,Up,Up,rim,Color.white,Color.white);
            shoulder.SmoothTriangle(a,d,b,Up,Up,Up,rim,Color.white,rim);
        }
    }

    private IEnumerable<int> Roads()
    {
        var ribbon = new AlpineMesh();
        var shoulder = new AlpineMesh(); var structure = new AlpineMesh(); var wall = new AlpineMesh();
        var rock = new AlpineMesh();
        var rng = new System.Random(154);
        float Roll() => (float)rng.NextDouble();
        var intersections=new Crossings(island);
        int total=0, done=0;
        var paths=island.roads.ConvertAll(PavementSamples);
        foreach (var path in paths) total+=path.Count-1;
        int pathIndex=0;
        foreach (var route in island.roads)
        {
        var samples = paths[pathIndex++];
        float nextPost = 0, nextOutcrop = 0, half=route.half;
        bool highway=route.kind==Route.Highway, street=route.kind==Route.Village;
        bool bridge=route.kind==Route.Bridge;
        var mask=intersections.Mask(route,samples[0]);
        if(street && mask.b>=1) StreetEnd(ribbon,shoulder,samples[0],half,-1);
        if(street && intersections.Mask(route,samples[^1]).b>=1) StreetEnd(ribbon,shoulder,samples[^1],half,1);
        for (int i = 0; i < samples.Count - 1; i++)
        {
            done++;
            var a = samples[i]; var b = samples[i + 1];
            var p = (a.p + b.p) * .5f;
            bool port = InTown(U(p.x),V(p.z));
            bool junction=a.junction || b.junction;
            var start=mask;
            mask=intersections.Mask(route,b);
            float Flare(Color m,int side)
            {
                if(!street && !port) return 0;
                float gap=4*(side<0 ? m.r : m.g);
                return 1.19f*Pow(Clamp01(1-gap/2.9f),2);
            }
            float Edge(Color m,int side)=>side*(half+Flare(m,side));
            // A single diagonal across a pitched hairpin twists the tyre
            // contact plane. Split the road into narrower strips on climbs.
            int strips=route.kind is Route.Mountain or Route.Hill or Route.Link ? 4 : street || port ? 2 : 1;
            for(int strip=0;strip<strips;strip++)
            {
                float l=half*(2f*strip/strips-1), r=half*(2f*(strip+1)/strips-1);
                var al=a.At(strip==0 ? Edge(start,-1) : l);
                var ar=a.At(strip==strips-1 ? Edge(start,1) : r);
                var bl=b.At(strip==0 ? Edge(mask,-1) : l);
                var br=b.At(strip==strips-1 ? Edge(mask,1) : r);
                var an=Vector3.Cross(a.forward,a.right).normalized;
                var bn=Vector3.Cross(b.forward,b.right).normalized;
                ribbon.SmoothTriangle(al,bl,br,an,bn,bn,start,mask,mask);
                ribbon.SmoothTriangle(al,br,ar,an,bn,an,start,mask,start);
                ribbon.SetLastQuadUV(new Vector2(l,a.distance),new Vector2(r,b.distance));
            }
            bool post = a.distance >= nextPost;
            if (post) nextPost += 3.6f;
            for (int side = -1; side <= 1; side += 2)
            {
                var ai = a.At(Edge(start,side)); var bi = b.At(Edge(mask,side));
                if (bridge && U(p.x)>729 && !junction)
                {
                    structure.RibbonBox(ai,bi,a.right,b.right,.15f,-.54f,.15f,Concrete,true,true);
                    structure.RibbonBox(ai,bi,a.right,b.right,.07f,.74f,.83f,Vermilion,false,false);
                    if(post) structure.Box(ai-Up*1.3f,a.right,a.forward,new Vector3(.2f,4.3f,.24f),Timber);
                    wall.RibbonBox(ai,bi,a.right,b.right,.12f,-.4f,.83f,Color.white,false,false);
                    if(side==1) structure.RibbonBox(a.p,b.p,a.right,b.right,half,-.49f,-.055f,Timber,false,false);
                    continue;
                }
                var ao=VergePoint(ai,a.right*side); var bo=VergePoint(bi,b.right*side);
                // Carry the gravel-to-grass blend across the shoulder so the
                // edge can break up before the terrain takes over.
                // Alpha is physical distance across the apron. Red carries
                // the same intersection mask as the adjoining asphalt.
                Color VergeMask(Color m,float distance)=>new(side<0 ? m.r : m.g,0,0,distance);
                var ia=VergeMask(start,0); var ib=VergeMask(mask,0);
                var ca=VergeMask(start,1); var cb=VergeMask(mask,1);
                var na=Vector3.Cross(a.forward,a.right).normalized;
                var nb=Vector3.Cross(b.forward,b.right).normalized;
                if (side > 0)
                {
                    shoulder.SmoothTriangle(ai,bi,bo,na,nb,nb,ia,ib,cb);
                    shoulder.SmoothTriangle(ai,bo,ao,na,nb,na,ia,cb,ca);
                }
                else
                {
                    shoulder.SmoothTriangle(ao,bo,bi,na,nb,nb,ca,cb,ib);
                    shoulder.SmoothTriangle(ao,bi,ai,na,nb,na,ca,ib,ia);
                }
                if (junction || port || street || bridge) continue;
                var left = a.At(side*(half+.85f)); var right = b.At(side*(half+.85f));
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
            if (street && done<total && ribbon.VertexCount<4200) continue;
            Bake(ribbon, "Coast road " + (int)a.distance, road, 2400, Kind.Road);
            Bake(shoulder, "Verge", verge, 1700, Kind.Gravel);
            Bake(structure, "Guardrail and quay", props, 820, shadows: true);
            Bake(wall, "Sliding rail", null, 0);
            Bake(rock, "Bank outcrops", cliff, 1600, Kind.Gravel, shadows: true);
            Progress = .42f + .29f * done / total;
            yield return 0;
        }
        }
    }

}
