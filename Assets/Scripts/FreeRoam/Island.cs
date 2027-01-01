using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

internal sealed partial class Island
{
    internal const int Radius = 768, Step = 2, N = 2 * Radius / Step + 1, Tile = 64 * Step;
    internal const float Half = 3.55f;
    internal readonly float[] elevation = new float[N * N], clearance = new float[N * N];
    internal readonly float[] shore = new float[N*N];
    internal readonly byte[] occlusion = new byte[N*N];
    internal Color32[] bounce;
    internal readonly bool[] lake = new bool[N*N];
    internal readonly bool[] seaward = new bool[N * N];
    private readonly float[] occluder = new float[N * N];
    private readonly float[] nearOccluder = new float[N * N];
    internal struct Section
    {
        internal Vector3 p, forward, right;
        internal float distance, turn;
        internal bool junction;
        internal Vector3 At(float offset) => p + right * offset;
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

    internal bool HiddenByRidge(Vector3 eye, in Bounds bounds)
    {
        // A ray to the entire crown stays below this upper envelope for
        // 1.5 m of camera motion. In XZ the bundle grows from that same
        // radius to the crown extent. Allow 3 m for the enclosing grid cell.
        float radius=Max(bounds.extents.x,bounds.extents.z);
        eye.y+=1.5f;
        Vector3 to = bounds.center - eye;
        to.y += bounds.extents.y;
        int steps = CeilToInt(Max(Abs(to.x),Abs(to.z)) / 18);
        if (steps < 3) return false;
        Vector3 delta = to / steps;
        float growth=Max(.01f,radius-1.5f);
        float small = 3.5f * steps / growth;
        float large = 11.5f * steps / growth;
        for (int i = 1; i < steps; i++)
        {
            if(i>large) break;
            eye += delta;
            var heights = i <= small ? nearOccluder : occluder;
            if (heights[Index(eye.x,eye.z)] > Max(eye.y,0)) return true;
        }
        return false;
    }

    // The 8 m minimum-height filter covers every ray to an 8 m water
    // patch, with 4 m spare for grid rounding and the terrain triangle.
    internal bool HiddenWater(Vector3 eye,Vector3 centre)
    {
        Vector3 to=centre+Vector3.up*2-eye;
        int steps=CeilToInt(Max(Abs(to.x),Abs(to.z))/4);
        for(int i=1;i<steps;i++)
        {
            var p=eye+to*((float)i/steps);
            if(nearOccluder[Index(p.x,p.z)]>p.y+.1f) return true;
        }
        return false;
    }

    // A whole terrain/water tile can be behind a much smaller nearby
    // obstruction. Test the *entire* bundle of rays to its top face.
    // The cached answer remains conservative for 2 m of camera movement.
    internal bool HiddenTile(Vector3 eye,Bounds tile)
    {
        var top=tile.center;
        top.y=tile.max.y;
        var delta=top-eye;
        float range=Max(Abs(delta.x),Abs(delta.z));
        if(range<180 || tile.SqrDistance(eye)<180*180) return false;
        float half=Max(tile.extents.x,tile.extents.z);
        // The min-height grid extends 16 m in x and z. Reserve 3 m
        // for nearest-sample rounding and the enclosing terrain triangle.
        float end=Min(.95f,11/Max(half,1));
        for(float t=9/range;t<end;t+=8/range)
        {
            var point=eye+t*delta;
            if(occluder[Index(point.x,point.z)]>Max(point.y+2,0)) return true;
        }
        return false;
    }

    // Signed distance in metres, positive on dry land. Rasterise the coast
    // and all lake contours with even/odd fill (including the two islets).
    // The same distance field drives the bank profile and incoming surf.
    private void Waterline()
    {
        var outlines = new List<Vector3[]>();
        void Ring(params (int x,int y)[] points)
        {
            var ring = new Vector3[points.Length];
            for(int i=0;i<points.Length;i++) ring[i]=Point(points[i].x,points[i].y);
            outlines.Add(ring);
        }
        Ring((428,766),(433,547),(447,495),(440,451),(414,417),(378,387),(359,355),
            (351,307),(311,284),(296,251),(302,211),(321,195),(351,184),(374,133),
            (414,88),(461,59),(538,51),(578,20),(601,11),(631,23),(656,49),
            (686,112),(709,134),(750,141),(786,132),(812,111),(828,43),(850,14),
            (879,0),(910,2),(963,22),(1049,38),(1089,62),(1119,105),(1130,137),
            (1136,176),(1155,207),(1230,223),(1283,250),(1318,285),(1333,331),
            (1329,380),(1295,443),(1243,481),(1246,513),(1288,554),(1300,612),
            (1294,664),(1268,699),(1210,740),(1166,747),(1098,728),(1064,735),
            (1040,773),(1029,825),(1000,865),(951,892),(899,905),(852,891),(808,870),
            (763,821),(730,805),(697,803),(660,821),(606,853),(557,882),(510,888),
            (470,872),(429,844),(410,809));
        Ring((691,608),(698,599),(743,597),(769,585),(780,557),(797,551),(820,556),
            (857,549),(873,556),(870,571),(887,579),(912,576),(934,591),(939,609),
            (970,623),(977,639),(966,653),(924,657),(902,672),(865,663),(839,677),
            (839,690),(875,695),(886,707),(910,715),(909,737),(883,757),(862,764),
            (850,753),(847,732),(823,718),(784,726),(761,723),(739,684),(731,657),
            (741,629),(726,615),(701,616));
        Ring((766,607),(782,590),(810,591),(838,613),(834,640),(786,654),(771,648),(777,631));
        Ring((877,634),(887,622),(903,626),(911,636),(902,644),(886,644));
        var edges=new List<float>();
        for (int j=0;j<N;j++)
        {
            float z=j*Step-Radius;
            edges.Clear();
            foreach (var ring in outlines)
                for (int i=0;i<ring.Length;i++)
                {
                    var a=ring[i]; var b=ring[(i+1)%ring.Length];
                    if ((a.z>z)!=(b.z>z)) edges.Add(Lerp(a.x,b.x,(z-a.z)/(b.z-a.z)));
                }
            edges.Sort();
            int crossed=0;
            for (int i=0;i<N;i++)
            {
                while (crossed<edges.Count && i*Step-Radius>=edges[crossed]) crossed++;
                int k=i+j*N;
                seaward[k]=(crossed&1)==0;
                shore[k]=1000;
                if (i>0 && seaward[k]!=seaward[k-1]) shore[k]=shore[k-1]=Step*.5f;
                if (j>0 && seaward[k]!=seaward[k-N]) shore[k]=shore[k-N]=Step*.5f;
            }
        }
        for (int pass=0;pass<2;pass++)
        {
            int d=pass==0 ? 1 : -1;
            for (int j=1;j<N-1;j++)
                for (int i=1;i<N-1;i++)
                {
                    int k=pass==0 ? i+j*N : shore.Length-1-i-j*N;
                    shore[k]=Min(shore[k],Min(Step+Min(shore[k-d],shore[k-d*N]),
                        Step*1.414214f+Min(shore[k-d*N-1],shore[k-d*N+1])));
                }
        }
        for (int k=0;k<shore.Length;k++) if (seaward[k]) shore[k]=-shore[k];
        // Smooth grid-scale stair steps without shifting the broad coves.
        for (int k=N+1;k<shore.Length-N-1;k++)
            elevation[k]=(4*shore[k]+shore[k+1]+shore[k-1]+shore[k+N]+shore[k-N])*.125f;
        for (int k=N+1;k<shore.Length-N-1;k++)
            shore[k]=(4*elevation[k]+elevation[k+1]+elevation[k-1]+elevation[k+N]+elevation[k-N])*.125f;
    }

    private void GradeRoads()
    {
        System.Array.Fill(clearance, 1000f);
        foreach (var road in roads)
        {
            var path=road.path;
            for (int i=0;i<path.Count-1;i+=2)
            {
                var p=path[i].p; var delta=path[Min(i+2,path.Count-1)].p-p;
                float inv=1/(delta.x*delta.x+delta.z*delta.z);
                int mid=Index(p.x,p.z);
                int reach=(road.kind==Route.Bridge ? 10 : 44)/Step;
                for(int j=mid/N-reach;j<=mid/N+reach;j++)
                    for(int k=mid%N-reach;k<=mid%N+reach;k++)
                    {
                        int id=j*N+k;
                        float x=k*Step-Radius-p.x, z=j*Step-Radius-p.z;
                        float t=Clamp01((x*delta.x+z*delta.z)*inv);
                        x-=t*delta.x; z-=t*delta.z;
                        float gap=Sqrt(x*x+z*z)-road.half;
                        if (gap>=clearance[id]) continue;
                        clearance[id]=gap;
                        elevation[id]=p.y+t*delta.y-.17f;
                    }
            }
        }
    }

    internal static bool InTown(float u,float v) => u<572 && v>385 && v<790;
    internal static bool Beach(float u,float v) => v<190 && u>540 && u<943;

    // Blend the elevation of neighbouring roads over the width of a hill.
    // This prevents a low valley and a high switchback from each projecting
    // their full height halfway across the gap and leaving a sheer wall.
    private float[] Hills()
    {
        int side=(N-1)/4+1;
        var heights=new float[side*side];
        var weights=new float[side*side];
        foreach(var road in roads)
        {
            for(int i=1;i<road.path.Count;i+=6)
            {
                var p=road.path[i].p;
                int cx=RoundToInt((p.x+Radius)/8),cz=RoundToInt((p.z+Radius)/8);
                for(int z=Max(0,cz-15);z<=Min(side-1,cz+15);z++)
                    for(int x=Max(0,cx-15);x<=Min(side-1,cx+15);x++)
                    {
                        float dx=x*8-Radius-p.x,dz=z*8-Radius-p.z;
                        float w=Max(0,1-(dx*dx+dz*dz)/(120*120));
                        w*=w*w*w;
                        weights[x+side*z]+=w;
                        heights[x+side*z]+=p.y*w;
                    }
            }
        }
        for(int i=0;i<heights.Length;i++) heights[i]=(heights[i]+3)/(weights[i]+.1f);
        return heights;
    }

    internal void Grade()
    {
        Waterline();
        GradeRoads();
        var hills=Hills();
        for (int j=0;j<N;j++)
            for (int i=0;i<N;i++)
            {
                int id=i+j*N;
                float x=i*Step-Radius,z=j*Step-Radius,u=U(x),v=V(z);
                float d=shore[id], gap=clearance[id], deck=elevation[id];
                lake[id]=u>655 && u<1010 && v>524 && v<782;
                if(d<0)
                {
                    elevation[id]=-.85f*Fade(0,7,-d)-11.15f*Fade(12,49,-d);
                    continue;
                }
                float roll=PerlinNoise(19+x*.012f,12+z*.012f);
                float crag=PerlinNoise(31+x*.043f,43+z*.043f);
                // A pair of broken east-west ridges frame the drift course.
                float Ridge(float cx,float cy,float rx,float ry,float tilt)
                {
                    float a=(u-cx)/rx,b=(v-cy+tilt*(u-cx))/ry;
                    return Fade(1,0,a*a+b*b);
                }
                float high=Max(Ridge(713,272,288,184,-.27f),Ridge(864,434,302,85,.30f));
                high=Max(high,.76f*Ridge(1097,562,137,100,-.35f));
                int stride=(N-1)/4+1, k=i/4+j/4*stride;
                float blend=(i%4)*.25f;
                float baseHeight=Lerp(Lerp(hills[k],hills[k+1],blend),Lerp(hills[k+stride],hills[k+stride+1],blend),(j%4)*.25f);
                float ridge=high*(9+19*roll)+14*roll+crag*3;
                float h=(baseHeight+ridge)*Fade(-6,62,d);
                float town=Fade(615,555,u)*Fade(350,418,v)*Fade(837,764,v);
                h=Lerp(h,3.83f,town);
                float beach=Fade(489,566,u)*Fade(964,895,u)*Fade(211,167,v);
                h=Lerp(h,d*(.058f+roll*.03f),beach);
                h=Lerp(h,16.83f,Fade(34,12,Vector2.Distance(new Vector2(u,v),new Vector2(343,240))));
                if(lake[id]) h=Min(h,d*.29f);
                if(gap<37)
                {
                    float soil=deck+Max(0,gap-3)*(.035f+.14f*roll);
                    h=Lerp(soil,h,Fade(9,37,gap));
                }
                float bank=Fade(0,16,d);
                if(gap>2) h*=Lerp(1,bank,Fade(2,7,gap));
                elevation[id]=Max(.01f,h);
            }
        // Diffuse the difference between adjacent switchbacks while holding
        // their carriageways fixed. Water and both bridge spans stay open.
        var buffer = new float[elevation.Length];
        for (int pass = 0; pass < 22; pass++)
        {
            var src = pass % 2 == 0 ? elevation : buffer;
            var dst = pass % 2 == 0 ? buffer : elevation;
            for (int k = 0; k < src.Length; k++)
            {
                if (shore[k] < 0 || clearance[k] < 3 || k < N || k >= src.Length-N)
                {
                    dst[k] = src[k];
                    continue;
                }
                dst[k] = (src[k]*4 + src[k-1] + src[k+1] + src[k-N] + src[k+N]) * .125f;
            }
        }
        // Incise ledges in the exposed cuts and low hummocks in the meadows.
        // The final heights feed both collision and the root/stone tests.
        for (int j=1;j<N-1;j++)
            for(int i=1;i<N-1;i++)
            {
                int k=i+j*N;
                float amount=Fade(4,17,clearance[k])*Fade(2,9,shore[k]);
                if(amount<=0) continue;
                float x=i*Step-Radius,z=j*Step-Radius;
                float steep=Fade(1.35f,3.7f,Max(Abs(buffer[k+1]-buffer[k-1]),Abs(buffer[k+N]-buffer[k-N])));
                float relief=PerlinNoise(x*.071f+15,z*.071f+42)-.5f;
                float crease=PerlinNoise(x*.14f+135,z*.14f+215)-.5f;
                float ribs=Abs(PerlinNoise(x*.044f+42,z*.044f+32)-.5f);
                elevation[k]+=amount*Lerp(.92f*relief+.26f*crease,
                    4*relief+10*(ribs-.14f)+1.12f*crease,steep);
            }
        RockSpurs(buffer);
        // The reclaimed blocks share a level foundation with the village streets.
        // Blend back to the natural banks and foothills beyond the last lots.
        for(int z=-400;z<=86;z+=Step)
        for(int x=-470;x<=-300;x+=Step)
        {
            int k=Index(x,z);
            float u=U(x),v=V(z);
            float pad=Fade(436,447,u)*Fade(570,555,u)*Fade(392,410,v)*Fade(780,761,v);
            elevation[k]=Lerp(elevation[k],3.83f,pad*Fade(6,16,shore[k]));
        }
        BakeHorizon();
        BuildOccluder(buffer, nearOccluder, 8/Step);
        BuildOccluder(buffer, occluder, 16/Step);
    }

    // A steep cut branches into a main buttress and shorter flanking ribs.
    // Project the tapered wedges onto the height field so their faces have
    // exact tyre contact, without separate props or collider seams.
    private void RockSpurs(float[] smooth)
    {
        var relief=new float[elevation.Length];
        var random=new System.Random(5231);
        float Roll() => (float)random.NextDouble();
        void Rib(Vector2 centre, Vector2 fall, float length, float width, float height, int depth)
        {
            var across=new Vector2(-fall.y,fall.x);
            int radius=CeilToInt(length+width);
            for(int z=(int)centre.y-radius;z<=centre.y+radius;z++)
                for(int x=(int)centre.x-radius;x<=centre.x+radius;x++)
                {
                    if(x<1 || z<1 || x>=N-1 || z>=N-1) continue;
                    var offset=new Vector2(x,z)-centre;
                    float along=Vector2.Dot(offset,fall)/length;
                    float side=Abs(Vector2.Dot(offset,across))/width;
                    // Long upper shelf and a broken, steeper downhill nose.
                    // The child ribs below interrupt the two outer edges.
                    float taper=Min(Min(1+along,1.58f*(1-along)),1.42f-side*1.45f-.38f*along);
                    int k=x+z*N;
                    relief[k]=Max(relief[k],height*taper);
                }
            if(depth==0) return;
            for(int s=-1;s<=1;s+=2)
            {
                float scale=.48f+Roll()*.31f;
                var child=centre+across*(s*width*.79f)+fall*(length*(Roll()-.36f));
                Rib(child,(fall+across*(s*.29f)).normalized,length*scale,width*scale,height*scale,depth-1);
            }
        }
        for(int j=8;j<N-8;j+=7)
            for(int i=8;i<N-8;i+=7)
            {
                int x=i+random.Next(7),z=j+random.Next(7),k=x+z*N;
                if(clearance[k]<10 || shore[k]<12 || elevation[k]<9) continue;
                var fall=new Vector2(smooth[k-1]-smooth[k+1],smooth[k-N]-smooth[k+N]);
                if(fall.sqrMagnitude<10 || Roll()<.29f) continue;
                Rib(new Vector2(x,z),fall.normalized,5+Roll()*4,2.8f+Roll()*2,3+Roll()*5,1);
            }
        for(int k=0;k<relief.Length;k++)
            if(relief[k]>0) elevation[k]+=relief[k]*Fade(6,15,clearance[k])*Fade(4,12,shore[k]);
    }

    // Estimate the blocked sky above the local tangent plane in eight
    // directions. Once per island, on the grading worker, shared by tiles.
    private void BakeHorizon()
    {
        int[] steps={1,-1,N,-N,N+1,N-1,-N+1,-N-1};
        // Approximate diffuse reflectance in linear light. Cache it once
        // before gathering the visible slopes and floor in each direction.
        var albedo=new Vector3[N*N];
        bounce=new Color32[N*N];
        for(int k=N+1;k<albedo.Length-N-1;k++)
        {
            float dx=elevation[k+1]-elevation[k-1], dz=elevation[k+N]-elevation[k-N];
            float rock=Fade(4,13,dx*dx+dz*dz);
            var ground=Vector3.Lerp(new Vector3(.16f,.31f,.078f),new Vector3(.29f,.247f,.203f),rock);
            ground=Vector3.Lerp(ground,new Vector3(.72f,.54f,.29f),Fade(3,1,elevation[k]));
            ground=Vector3.Lerp(ground,new Vector3(.033f,.19f,.28f),Fade(.7f,0,elevation[k]));
            albedo[k]=Vector3.Lerp(new Vector3(.085f,.092f,.11f),ground,Fade(-.25f,2,clearance[k]));
        }
        for(int j=16;j<N-16;j++)
            for(int i=16;i<N-16;i++)
            {
                int k=i+j*N;
                if(shore[k]<0) continue;
                float total=0;
                Vector3 reflected=Vector3.zero;
                for(int a=0;a<steps.Length;a++)
                {
                    int d=steps[a];
                    float tilt=(elevation[k+d]-elevation[k-d])*.5f;
                    float horizon=0;
                    int hit=k+d;
                    for(int r=1;r<=16;r*=2)
                    {
                        int sample=k+r*d;
                        float rise=(elevation[sample]-elevation[k])/r-tilt;
                        if(rise>horizon) { horizon=rise; hit=sample; }
                    }
                    horizon*=a<4 ? .5f : .35355f;
                    float blocked=horizon/Sqrt(1+horizon*horizon);
                    total+=blocked;
                    reflected+=albedo[k+2*d]*.55f+albedo[k+5*d]*.2f+albedo[hit]*(.25f+blocked);
                }
                occlusion[k]=(byte)Min(255,RoundToInt(58*total));
                reflected*=.125f;
                bounce[k]=new Color(reflected.x,reflected.y,reflected.z,0);
            }
    }
}
