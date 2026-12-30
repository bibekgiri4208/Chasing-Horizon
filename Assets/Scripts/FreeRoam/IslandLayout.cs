using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Control points in the 1653 x 952 source illustration, north at the top.
// Only height (metres) is authored independently of the plan view.
internal sealed partial class Island
{
    internal const float Scale = 1.25f;
    internal static Vector3 Point(float u, float v, float h = 4) => new((u-812)*Scale,h,(460-v)*Scale);
    internal static float U(float x) => 812+x/Scale;
    internal static float V(float z) => 460-z/Scale;
    internal static readonly Vector3 Start = Point(441,680) - Vector3.right * 1.75f;
    internal static readonly Vector3 Beacon = Point(343,240,17);
    internal enum Route { Highway, Mountain, Hill, Lake, Village, Link, Bridge }
    internal sealed class Road
    {
        internal Route kind;
        internal bool loop;
        internal float half;
        internal readonly List<Section> path = new();
    }
    internal readonly List<Road> roads = new();
    internal List<Section> samples => roads[0].path;
    private readonly List<Vector3> junctions = new();

    internal Island()
    {
        Add(Route.Highway,true,
            (441,698,4),(441,680,4),(441,655,4),(442,620,4),(444,562,4),(446,548,4),
            (457,521,4),(479,483,4),(483,454,4),(476,426,4),(461,403,4),(440,383,6),
            (398,348,10),(389,325,13),(387,298,15),(370,264,17),(367,241,17),
            (372,222,17),(388,198,16),(406,157,14),(430,130,12),(465,112,11),
            (502,106,10),(545,111,10),(585,125,11),(609,142,12),(632,165,13),
            (665,186,13),(707,197,11),(755,196,10),(802,186,9),(838,168,9),
            (859,146,10),(886,106,13),(912,88,15),(944,81,16),(994,84,17),
            (1038,96,18),(1065,111,19),(1083,136,21),(1088,163,22),(1090,193,22),
            (1102,225,22),(1121,248,21),(1146,262,19),(1202,270,17),(1241,287,15),
            (1272,314,14),(1287,345,14),(1284,376,15),(1269,406,16),(1244,428,16),
            (1203,451,16),(1188,474,16),(1186,504,15),(1197,530,14),(1234,564,12),
            (1252,591,10),(1257,622,9),(1250,654,8),(1228,684,8),(1200,700,9),
            (1170,704,11),(1108,690,13),(1075,691,14),(1044,704,15),(1018,731,15),
            (1006,761,14),(995,800,13),(977,830,12),(942,855,11),(901,863,10),
            (861,858,10),(827,841,9),(785,794,8),(754,774,8),(710,763,8),
            (671,766,8),(636,781,7),(568,826,5),(529,842,4),(497,840,4),
            (467,824,4),(447,801,4),(438,773,4),(439,737,4));

        // West pass, from the south village entrance up to the saddle and
        // back down through the closely spaced northern hairpins.
        Add(Route.Mountain,false,
            (591,484,5),(594,476,6),(591,458,8),(596,448,9),(607,444,10),
            (644,456,14),(659,454,16),(667,446,17),(664,435,18),(644,427,20),
            (639,419,21),(644,410,22),(656,405,23),(677,410,25),(707,440,29),
            (726,446,31),(744,441,33),(754,430,34),(764,411,36),(774,405,37),
            (796,406,39),(807,401,40),(813,390,41),(811,378,42),(803,368,43),
            (783,358,44),(767,357,45),(755,363,46),(733,396,49),(719,403,50),
            (709,400,51),(705,390,52),(709,382,53),(723,371,54),(725,361,55),
            (717,353,56),(707,355,57),(686,373,59),(675,376,60),(666,372,61),
            (664,363,62),(669,355,63),(684,347,64),(689,335,65),(685,326,66),
            (674,323,67),(662,325,68),(655,333,69),(650,348,70),(640,352,71),
            (633,350,72),(625,341,73),(614,340,74),(586,354,76),(571,354,77),
            (562,347,77),(560,336,77),(566,325,76),(579,318,75),(608,311,72),
            (620,303,71),(622,292,70),(617,284,69),(608,282,68),(591,289,66),
            (583,286,65),(582,277,64),(594,265,62),(595,256,61),(587,250,60),
            (575,251,59),(560,261,57),(531,284,53),(517,288,52),(502,284,50),
            (496,273,49),(499,262,47),(511,254,46),(541,247,42),(551,240,41),
            (554,230,40),(550,220,39),(540,216,38),(520,217,36),(510,213,35),
            (507,205,34),(512,195,33),(523,190,32),(539,188,30),(557,191,28),
            (569,197,26),(582,210,24),(595,212,21));
        Add(Route.Link,false,(567,496,4),(580,491,4),(591,484,5));
        Add(Route.Link,false,(595,212,21),(605,206,19),(618,185,15),(632,165,13));
        Add(Route.Link,false,(803,368,43),(823,349,45),(827,332,48),(819,304,52));
        Add(Route.Hill,false,
            (819,304,52),(814,296,54),(801,285,56),(796,271,58),(799,256,60),
            (812,243,62),(829,235,64),(844,236,66),(856,244,67),(869,259,69),
            (881,264,70),(892,261,71),(899,251,72),(900,232,73),(907,220,74),
            (923,213,73),(966,210,68),(981,204,65),(986,194,63),(981,183,61),
            (962,171,57),(957,159,55),(962,145,52),(976,136,49),(994,134,46),
            (1011,139,43),(1024,152,40),(1029,181,34),(1037,191,31),(1050,196,28),
            (1063,196,25));
        // The final descent shares the highway's level junction.
        Add(Route.Link,false,(1063,196,25),(1090,193,22));
        Add(Route.Hill,false,
            (1228,404,17),(1221,373,21),(1206,356,24),(1182,343,27),(1155,335,30),
            (1134,336,33),(1124,343,34),(1124,354,35),(1133,360,36),(1154,362,38),
            (1168,369,40),(1175,381,41),(1173,394,42),(1162,403,44),(1144,406,45),
            (1082,401,51),(1067,405,51),(1060,415,50),(1063,426,48),(1081,437,45),
            (1087,450,43),(1082,463,41),(1068,470,38),(1027,467,30),(1013,472,27),
            (1006,484,25),(1009,495,23),(1019,511,20),(1018,524,18),(1008,535,15),
            (988,538,11));
        Add(Route.Link,false,(1244,428,16),(1233,415,16),(1228,404,17));
        Add(Route.Link,false,(988,538,11),(974,539,9),(960,545,7));
        Add(Route.Lake,true,
            (960,545,7),(965,558,7),(963,578,7),(971,591,7),(1000,605,8),
            (1011,619,9),(1011,636,9),(1000,651,8),(981,663,7),(940,675,6),
            (925,687,6),(921,702,6),(931,731,6),(924,747,6),(895,759,6),
            (871,775,6),(850,776,6),(819,754,6),(771,747,6),(753,735,6),
            (746,711,6),(733,701,6),(700,701,6),(680,692,6),(673,678,6),
            (673,655,6),(648,623,6),(648,605,6),(660,590,6),(681,583,6),
            (734,589,7),(756,578,8),(765,563,9),(769,541,10),(785,523,11),
            (814,508,11),(840,507,10),(885,529,8),(933,531,7),(949,535,7));

        // Village streets, including the service drives and the two small
        // blocks alongside the highway. Shared knots are actual junctions.
        Street((461,403),(486,390),(501,390),(540,407),(554,416),(557,428),
            (547,456),(550,473),(564,488),(567,496),(567,504),(567,524),(581,554),
            (578,575),(554,606),(550,627),(558,663),(554,677),(542,686),(511,687),(499,692));
        Street((529,842),(528,799),(502,768),(499,750),(499,724),(499,698),(499,692),
            (496,683),(487,679),(474,679),(441,680));
        Street((441,655),(474,655),(485,653),(490,644),(490,620),(490,550),
            (491,537),(496,530),(506,524),(515,517),(518,504),(518,474),(518,458));
        Street((496,439),(496,458),(496,474),(496,504));
        Street((496,458),(518,458));
        Street((496,474),(518,474),(550,473));
        Street((496,504),(518,504),(567,504));
        Street((506,524),(567,524));
        Street((446,548),(460,550),(490,550));
        Street((442,620),(490,620));
        Street((474,655),(474,679));
        Street((441,698),(473,698),(499,698));
        Street((473,698),(473,715));
        Street((499,724),(518,724));
        Street((441,720),(449,720));
        Street((449,720),(449,750));
        Street((452,620),(452,581));
        Street((454,655),(454,620));

        Add(Route.Link,false,(367,241,17),(352,240,17));
        Add(Route.Bridge,false,(673,655,6),(706,648,3),(736,641,2),(754,637,2),
            (774,641,2),(802,636,2),(824,633,2),(883,633,2),(892,633,2));
        SmoothJoins();
        // Links are part of the same climb. Grade the entire continuous
        // run so a paint/route change never introduces a suspension kick.
        GradePass(Point(567,496),Point(803,368,43),Point(560,336,68),Point(632,165,13));
        GradePass(Point(803,368,43),Point(907,220,57),Point(1090,193,22));
        GradePass(Point(1244,428,16),Point(1082,401,41),Point(960,545,7));
        GradePass(Point(673,655,6),Point(736,641,2),Point(892,633,2));
        FinishJunctions();
    }

    private void Street(params (int x,int y)[] points)
    {
        var knots = new (int,int,int)[points.Length];
        for (int i=0;i<points.Length;i++) knots[i]=(points[i].x,points[i].y,4);
        Add(Route.Village,false,knots);
    }

    private void Add(Route kind, bool loop, params (int u,int v,int h)[] knots)
    {
        var road = new Road { kind=kind, loop=loop, half=kind switch {
            Route.Highway => Half, Route.Village => 2.65f, Route.Bridge => 2.25f, _ => 3.2f } };
        roads.Add(road);
        var path = road.path;
        int n = knots.Length;
        Vector3 At(int i)
        {
            var k = knots[(i+n)%n];
            return Point(k.u,k.v,k.h);
        }
        Vector3 Tangent(int i)
        {
            if (!loop && i==0) return (At(1)-At(0)).normalized;
            if (!loop && i==n-1) return (At(i)-At(i-1)).normalized;
            var a=(At(i)-At(i-1)).normalized;
            var b=(At(i+1)-At(i)).normalized;
            var t=(a+b).normalized;
            t.y=a.y*b.y<=0 ? 0 : 2*a.y*b.y/(a.y+b.y);
            return t.normalized;
        }
        for (int i=0;i<(loop?n:n-1);i++)
        {
            Vector3 p=At(i), q=At(i+1);
            float length=(q-p).magnitude;
            Vector3 a=Tangent(i)*length, b=Tangent((i+1)%n)*length;
            Vector3 c=3*(q-p)-2*a-b, d=2*(p-q)+a+b;
            int count=CeilToInt(length/(kind is Route.Mountain or Route.Hill or Route.Link ? .70f : 1.25f));
            for (int j=0;j<count;j++)
            {
                float t=(float)j/count;
                path.Add(new Section { p=p+t*(a+t*(c+t*d)) });
            }
        }
        path.Add(new Section { p=At(loop?0:n-1) });
    }

    // Fit a common tangent across both colour segments before grading them.
    // Rotating only the very last cross-section folds the inside edge.
    private void SmoothJoins()
    {
        foreach(var road in roads)
        {
            if(road.kind!=Route.Link) continue;
            foreach(var other in roads)
            {
                if(other==road || other.loop || other.half!=road.half) continue;
                var a=road.path; var b=other.path;
                foreach(int i in new[]{0,a.Count-1})
                {
                    var p=a[i].p;
                    int j=b[0].p==p ? 0 : b[^1].p==p ? b.Count-1 : -1;
                    if(j<0) continue;
                    int da=i==0 ? 1 : -1, db=j==0 ? 1 : -1;
                    var direction=((a[i+da].p-p).normalized-(b[j+db].p-p).normalized).normalized;
                    Fit(a,i,da,direction);
                    Fit(b,j,db,-direction);
                }
            }
        }
        static void Fit(List<Section> path,int start,int step,Vector3 direction)
        {
            const int count=12;
            int end=start+step*count;
            var p=path[start].p; var q=path[end].p;
            float length=(q-p).magnitude;
            var a=direction*length;
            var b=(path[end+step].p-path[end-step].p).normalized*length;
            for(int i=1;i<count;i++)
            {
                float t=(float)i/count;
                path[start+i*step]=new Section {p=p+(q-p)*(t*t*(3-2*t))+t*(1-t)*(a*(1-t)-b*t)};
            }
        }
    }

    private void GradePass(params Vector3[] anchors)
    {
        // Walk matching endpoints, in either direction. Knots between the
        // anchors determine the plan, not the pitch of individual quads.
        var run=new List<(Road road,int index,float distance)>();
        Vector3 cursor=anchors[0];
        float distance=0;
        Road previous=null;
        while (cursor!=anchors[^1])
        {
            var next=roads.Find(r=>r!=previous && !r.loop && r.kind!=Route.Village &&
                (r.path[0].p==cursor || r.path[^1].p==cursor));
            if(next==null || distance>10000) throw new System.InvalidOperationException("Open climb at "+cursor);
            var path=next.path;
            bool reverse=path[^1].p==cursor;
            for(int i=0;i<path.Count;i++)
            {
                int index=reverse ? path.Count-1-i : i;
                var p=path[index].p;
                float dx=p.x-cursor.x,dz=p.z-cursor.z;
                distance+=Sqrt(dx*dx+dz*dz);
                run.Add((next,index,distance));
                cursor=p;
            }
            previous=next;
        }
        int start=0;
        for(int stop=1;stop<anchors.Length;stop++)
        {
            var target=anchors[stop];
            int end=run.FindIndex(start,item=>{
                var p=item.road.path[item.index].p;
                return p.x==target.x && p.z==target.z;
            });
            float length=run[end].distance-run[start].distance;
            float flat=Min(9,length*.12f);
            float span=length-2*flat, ease=Min(50,span*.24f);
            // Integral of a linear grade ramp. Both ends are horizontal;
            // tangents match even where the ascent reverses at the summit.
            for(int j=start;j<=end;j++)
            {
                var (road,index,at)=run[j];
                var s=road.path[index];
                float t=Clamp(at-run[start].distance-flat,0,span);
                float ramp=Min(t,span-t);
                float rise=ramp<ease ? .5f*ramp*ramp/ease : ramp-.5f*ease;
                float f=rise/(span-ease);
                s.p.y=Lerp(anchors[stop-1].y,target.y,t<=span*.5f ? f : 1-f);
                road.path[index]=s;
            }
            start=end;
        }
    }

    private void FinishJunctions()
    {
        // A change of line colour along one continuous climb needs a common
        // cross-section. Flatten the T-junctions separately from these joins.
        var joins=new Dictionary<Vector3,Vector3>();
        foreach(var road in roads)
        {
            if(road.loop) continue;
            var path=road.path;
            foreach(int end in new[]{0,path.Count-1})
            {
                var p=path[end].p;
                int next=end==0 ? 1 : end-1;
                if(road.kind!=Route.Village)
                {
                    foreach(var other in roads)
                    {
                        if(other==road || other.loop || other.half!=road.half) continue;
                        var q=other.path;
                        int inward=q[0].p==p ? 1 : q[^1].p==p ? q.Count-2 : -1;
                        if(inward<0) continue;
                        joins[p]=(path[next].p-q[inward].p).normalized;
                    }
                }
                if(!joins.ContainsKey(p) && !junctions.Contains(p)) junctions.Add(p);
            }
        }
        foreach (var road in roads)
        {
            var path=road.path;
            int last=path.Count-1;
            for (int i=0;i<=last;i++)
            {
                var s=path[i];
                foreach (var node in junctions)
                {
                    float dx=node.x-s.p.x, dz=node.z-s.p.z;
                    float d=dx*dx+dz*dz;
                    if (d>18*18) continue;
                    s.junction |= d<8*8;
                    if(road.loop) s.p.y=Lerp(node.y,s.p.y,Fade(9,18,Sqrt(d)));
                }
                path[i]=s;
            }
            if(road.loop)
            {
                var y=new float[last];
                for(int pass=0;pass<10;pass++)
                {
                    for(int i=0;i<last;i++)
                    {
                        float sum=0;
                        for(int j=-3;j<=3;j++) sum+=path[(i+last+j)%last].p.y;
                        y[i]=sum/7;
                    }
                    for(int i=0;i<=last;i++)
                    {
                        var s=path[i];
                        if(!s.junction || pass>=7) s.p.y=y[i%last];
                        path[i]=s;
                    }
                }
            }
            Vector3 Pos(int i) => path[road.loop ? (i+last)%last : Clamp(i,0,last)].p;
            for (int i=0;i<=last;i++)
            {
                var s=path[i];
                if(i>0) s.distance=path[i-1].distance+(s.p-path[i-1].p).magnitude;
                s.forward=(Pos(i+1)-Pos(i-1)).normalized;
                if ((i==0 || i==last) && joins.TryGetValue(s.p,out var shared))
                    s.forward=Vector3.Dot(s.forward,shared)<0 ? -shared : shared;
                var a=Pos(i)-Pos(i-6); var b=Pos(i+6)-Pos(i);
                s.turn=Clamp(Vector3.Cross(a.normalized,b.normalized).y*35/Max(1,a.magnitude+b.magnitude),-1,1);
                s.right=Vector3.Cross(Vector3.up,s.forward).normalized;
                path[i]=s;
            }
        }
    }
}
