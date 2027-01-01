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

    // Out-of-town paint masks and detection of isolated street ends.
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
        if(road.kind is not (Route.Village or Route.Highway or Route.Link)) return road.path;
        var path=new List<Section>(road.path.Count);
        for(int i=1;i<road.path.Count;i++)
        {
            var a=road.path[i-1]; var b=road.path[i];
            path.Add(a);
            bool fork=(a.p-Point(506,524)).sqrMagnitude<18*18;
            if(!fork && ((!a.junction && !b.junction) || U(a.p.x)>581 || V(a.p.z)<380)) continue;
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

    // Each turn replaces two half-ribbons, from the node to the tangencies.
    // The opposite edge of a T is untouched, including at staggered junctions.
    private sealed class StreetCuts
    {
        internal readonly int[] sides;
        private readonly HashSet<int> gaps=new();
        private readonly float span;
        internal StreetCuts(List<Section> path,float half)
        {
            sides=new int[path.Count];
            span=half<2.9f ? 5.5f : 8;
        }
        internal void Trim(List<Section> path,int index,int side)
        {
            sides[index]|=side<0 ? 1 : 2;
            // Remove whole paint strokes, including the opposite half.
            int from=FloorToInt(path[index].distance/span-.77f)+1;
            int to=FloorToInt(path[index+1].distance/span-.23f);
            for(int k=from;k<=to;k++) gaps.Add(k);
        }
        internal Color Paint(Section s,float half)
        {
            bool gap=gaps.Contains(FloorToInt(s.distance/span));
            var colour=new Color(1,1,gap ? 0 : 1,half/5);
            foreach(var (centre,face) in CarParks)
            {
                if((centre-s.p).sqrMagnitude>19*19) continue;
                float facing=Vector3.Dot(face,s.right);
                if(Abs(facing)<.9f) continue;
                var delta=s.At(-Sign(facing)*half)-centre;
                float depth=Vector3.Dot(delta,face);
                if(depth<9 || depth>13) continue;
                float x=Abs(Vector3.Dot(delta,Vector3.Cross(Up,face)));
                float mask=Clamp01(.31f+(x-4.19f)*.54f);
                if(facing>0) colour.r=mask;
                else colour.g=mask;
            }
            return colour;
        }
    }

    private sealed class Arm
    {
        internal List<Section> path;
        internal StreetCuts cuts;
        internal int origin,step;
        internal float half,angle;
        internal int IndexAt(int n)
        {
            int j=origin+step*n,last=path.Count-1;
            if(path[0].p==path[last].p) return (j+last)%last;
            return Clamp(j,0,last);
        }
        internal Section At(int n)=>path[IndexAt(n)];
        internal Vector3 Outside(int n,int hand)=>At(n).right*(step*hand);
        internal Vector3 Rim(int n,int hand,float radius)=>At(n).p+Outside(n,hand)*(half+radius);
    }

    private StreetCuts[] StreetCorners(List<List<Section>> paths)
    {
        var cuts=new StreetCuts[paths.Count];
        var nodes=new HashSet<Vector3>{Point(518,474),Point(518,504),Point(567,496)};
        for(int i=0;i<paths.Count;i++)
        {
            var r=island.roads[i];
            if(r.kind is not (Route.Village or Route.Highway) &&
                !(r.kind==Route.Link && paths[i][0].p==Point(567,496))) continue;
            cuts[i]=new StreetCuts(paths[i],r.half);
            if(r.kind!=Route.Village) continue;
            nodes.Add(paths[i][0].p); nodes.Add(paths[i][^1].p);
        }
        var surface=new AlpineMesh(); var fringe=new AlpineMesh();
        foreach(var node in nodes)
        {
            var arms=new List<Arm>();
            var centre=node;
            for(int i=0;i<paths.Count;i++)
            {
                if(cuts[i]==null) continue;
                var path=paths[i];
                int at=-1;
                float best=1.8f*1.8f;
                for(int j=0;j<path.Count;j++)
                {
                    float d=(path[j].p-node).sqrMagnitude;
                    if(d>=best) continue;
                    best=d; at=j;
                }
                if(at<0) continue;
                bool loop=island.roads[i].loop;
                if(loop || at!=0 && at!=path.Count-1) centre=path[at].p;
                for(int step=-1;step<=1;step+=2)
                {
                    if(!loop && (at+step<0 || at+step>=path.Count)) continue;
                    var dir=path[at].forward*step;
                    arms.Add(new Arm{path=path,origin=at,step=step,half=island.roads[i].half,
                        cuts=cuts[i],angle=Atan2(dir.x,dir.z)});
                }
            }
            if(arms.Count<2) continue;
            arms.Sort((a,b)=>a.angle.CompareTo(b.angle));
            // Two short spurs end slightly off the sampled through line.
            foreach(var arm in arms)
            {
                var s=arm.At(0);
                s.p=centre;
                arm.path[arm.origin]=s;
            }
            for(int i=0;i<arms.Count;i++)
            {
                var a=arms[i]; var b=arms[(i+1)%arms.Count];
                if(a.path==b.path) continue;
                float angle=Repeat(b.angle-a.angle,2*PI);
                float radius=Abs(U(node.x)-499)<1 && Abs(V(node.z)-695)<4 ? .68f : 1.86f;
                TurnSurface(surface,fringe,a,b,angle,radius);
            }
        }
        Bake(surface,"Harbour turns",road,2400,Kind.Road);
        Bake(fringe,"Harbour turn verges",verge,1700,Kind.Gravel);
        return cuts;
    }

    private void TurnSurface(AlpineMesh asphalt,AlpineMesh fringe,Arm a,Arm b,float angle,float radius)
    {
        var hub=a.At(0).p;
        bool outside=angle>PI;
        int ia=0,ib=0;
        // Find the centre of the kerb radius on the two offset curves. This
        // follows the actual bend even on the acute fork below the pass.
        if(!outside)
        {
            float best=float.PositiveInfinity;
            for(int i=1;i<=90;i++)
            {
                var x=a.Rim(i,1,radius);
                if((a.At(i).p-hub).sqrMagnitude>400) break;
                for(int j=1;j<=90;j++)
                {
                    var y=b.Rim(j,-1,radius);
                    if((b.At(j).p-hub).sqrMagnitude>400) break;
                    float d=(x-y).sqrMagnitude;
                    if(d>=best) continue;
                    best=d; ia=i; ib=j;
                }
            }
        }
        const float border=.58f;
        Color inner=new(1-border/2.65f,0,0,0),rim=new(1,0,0,0);
        void Face(AlpineMesh m,Vector3 p,Vector3 q,Vector3 r,Color x,Color y,Color z)
        {
            if(Vector3.Cross(q-p,r-p).y<0) m.SmoothTriangle(p,r,q,Up,Up,Up,x,z,y);
            else m.SmoothTriangle(p,q,r,Up,Up,Up,x,y,z);
        }
        void Cut(Arm arm,int n,int hand)
        {
            var apex=arm.Rim(n,hand,-border);
            for(int k=0;k<n;k++)
            {
                arm.cuts.Trim(arm.path,arm.IndexAt(arm.step>0 ? k : k+1),hand*arm.step);
                Face(asphalt,arm.At(k).p,arm.At(k+1).p,apex,Color.clear,Color.clear,inner);
            }
        }
        Cut(a,ia,1); Cut(b,ib,-1);
        var x0=a.Rim(ia,1,0); var x3=b.Rim(ib,-1,0);
        float bend=Vector3.Angle(a.At(ia).forward*a.step,b.At(ib).forward*b.step)*Deg2Rad;
        float reach=outside ? .552285f*a.half : 4f/3*radius*Tan((PI-bend)*.25f);
        var x1=x0-a.At(ia).forward*(reach*a.step);
        var x2=x3-b.At(ib).forward*(reach*b.step);
        var p=x0; var normal=a.Outside(ia,1);
        var q=p-normal*border; var r=VergePoint(p,normal);
        for(int j=1;j<=16;j++)
        {
            float t=j/16f;
            var left=Vector3.Lerp(Vector3.Lerp(x0,x1,t),Vector3.Lerp(x1,x2,t),t);
            var right=Vector3.Lerp(Vector3.Lerp(x1,x2,t),Vector3.Lerp(x2,x3,t),t);
            var u=Vector3.Lerp(left,right,t);
            var n=j==16 ? b.Outside(ib,-1) : Vector3.Cross(right-left,Up).normalized;
            var v=u-n*border;
            var w=VergePoint(u,n*Lerp(1,Min(1,radius/1.8f),Sin(PI*t)));
            Face(asphalt,hub,q,v,Color.clear,inner,inner);
            Face(asphalt,q,p,u,inner,rim,rim);
            Face(asphalt,q,u,v,inner,rim,inner);
            var outer=new Color(1,0,0,1);
            Face(fringe,p,r,w,rim,outer,outer);
            Face(fringe,p,w,u,rim,outer,rim);
            p=u; q=v; r=w;
        }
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
        var outer=new Color(1,0,0,1);
        Vector3 Axis(int i)=>sign*(s.forward*Sin(PI*i/20)-s.right*Cos(PI*i/20));
        for(int i=0;i<20;i++)
        {
            var l=Axis(i); var r=Axis(i+1);
            var a=s.p+l*half; var b=s.p+r*half;
            var c=VergePoint(a,l); var d=VergePoint(b,r);
            asphalt.SmoothTriangle(s.p,a,b,Up,Up,Up,origin,rim,rim);
            shoulder.SmoothTriangle(a,c,d,Up,Up,Up,rim,outer,outer);
            shoulder.SmoothTriangle(a,d,b,Up,Up,Up,rim,outer,rim);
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
        var corners=StreetCorners(paths);
        foreach (var path in paths) total+=path.Count-1;
        int pathIndex=0;
        foreach (var route in island.roads)
        {
        var cuts=corners[pathIndex];
        var samples = paths[pathIndex++];
        float nextPost = 0, nextOutcrop = 0, half=route.half;
        bool highway=route.kind==Route.Highway, street=route.kind==Route.Village;
        bool bridge=route.kind==Route.Bridge;
        var mask=intersections.Mask(route,samples[0]);
        if(street && mask.b>=1) StreetEnd(ribbon,shoulder,samples[0],half,-1);
        if(street && intersections.Mask(route,samples[^1]).b>=1) StreetEnd(ribbon,shoulder,samples[^1],half,1);
        bool TownRoad(Section s)=>cuts!=null && (street || U(s.p.x)<581 && V(s.p.z)>390 && V(s.p.z)<855);
        if(TownRoad(samples[0])) mask=cuts.Paint(samples[0],half);
        for (int i = 0; i < samples.Count - 1; i++)
        {
            done++;
            var a = samples[i]; var b = samples[i + 1];
            var p = (a.p + b.p) * .5f;
            bool port = InTown(U(p.x),V(p.z));
            bool junction=a.junction || b.junction;
            var start=mask;
            mask=TownRoad(b) ? cuts.Paint(b,half) : intersections.Mask(route,b);
            int trimmed=cuts?.sides[i] ?? 0;
            // A single diagonal across a pitched hairpin twists the tyre
            // contact plane. Split the road into narrower strips on climbs.
            int strips=route.kind is Route.Mountain or Route.Hill or Route.Link ? 4 : street || port || trimmed!=0 ? 2 : 1;
            for(int strip=0;strip<strips;strip++)
            {
                if((trimmed & (strip<strips/2 ? 1 : 2))!=0) continue;
                float l=half*(2f*strip/strips-1), r=half*(2f*(strip+1)/strips-1);
                var al=a.At(l); var ar=a.At(r);
                var bl=b.At(l); var br=b.At(r);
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
                if((trimmed & (side<0 ? 1 : 2))!=0) continue;
                var ai = a.At(side*half); var bi = b.At(side*half);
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
