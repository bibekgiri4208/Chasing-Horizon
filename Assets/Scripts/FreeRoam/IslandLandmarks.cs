using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    private static readonly Color Indigo = new Color32(36, 79, 117, 255), Glass = new Color32(80, 128, 152, 255);
    private readonly List<Bounds> shopWalls = new();
    private Vector3 LandPoint(float x, float z) => new(x, island.Ground(x, z), z);
    private static Vector3 Radial(float angle) => East * Cos(angle) + North * Sin(angle);
    private static void Tube(AlpineMesh mesh, Vector3 a, Vector3 b, float start, float end, Color pigment, int sides)
    {
        for (int i = 0; i < sides; i++)
        {
            var left = Radial(i * 2 * PI / sides); var right = Radial((i + 1) * 2 * PI / sides);
            mesh.Quad(a + left * start, b + left * end, b + right * end, a + right * start, pigment);
        }
    }
    private void Solid(Vector3 centre, Vector3 size, string title)
    {
        if (!Application.isPlaying) return;
        var box = Child(title).AddComponent<BoxCollider>();
        box.center = centre; box.size = size;
        staticBatches.Add(new Batch(null, box, 0));
    }
    private void Lettering(Vector3 p, Vector3 facing, string title, float width, float height)
    {
        var label = Child(title);
        label.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-facing));
        var text = label.AddComponent<TMPro.TextMeshPro>();
        text.font = signFont;
        text.text = title;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.rectTransform.sizeDelta = new Vector2(width, height);
        text.enableAutoSizing = true;
        text.fontSizeMin = 1; text.fontSizeMax = 18;
        text.ForceMeshUpdate();
        staticBatches.Add(new Batch(text.renderer, null, 155));
    }
    private IEnumerable<int> Landmarks()
    {
        var m = new AlpineMesh();
        foreach (var step in HarbourTown(m)) yield return step;
        TownLights(m);
        yield return 0;
        var decks=new AlpineMesh();
        foreach (int v in Piers)
        {
            m.UsePanelUVs=true;
            Pier(decks,m,v);
            Bake(m,"Wharf fittings "+v,joinery,1550,shadows:true);
            Boat(m,Point(397,v-5,0), East, Indigo);
            if (v != 655) Boat(m,Point(385,v+5,0), -East, Vermilion);
            Bake(m,"Moored boats "+v,props,900,shadows:true);
            yield return 0;
        }
        Bake(decks,"Pier deck",null,0,TireEffectSurface.Kind.Road);
        Boat(m,Point(362,606,0),Radial(1.2f),Indigo);
        Boat(m,Point(381,502,0),Radial(.62f),Vermilion);
        Bake(m,"Fishing fleet and pontoons",props,800,shadows:true);
        Progress = .74f;
        yield return 0;
        Lighthouse(m);
        Parasols(m);
        yield return 0;
        foreach (var step in Tides(m)) yield return step;
        Progress = .79f;
    }

    private static readonly int[] Piers={589,655,720};
    private void TownLights(AlpineMesh m)
    {
        m.UsePanelUVs=true;
        var bases=new List<Vector3>();
        bool Corner(Vector3 p)
        {
            if((p-Point(506,524)).sqrMagnitude<16*16) return true;
            foreach(var street in island.roads)
            foreach(var q in street.path)
            {
                float radius=street.half+(q.junction ? 3.12f : 1.45f);
                if((p-q.p).sqrMagnitude<radius*radius) return true;
            }
            return false;
        }
        foreach(var route in island.roads)
        {
            if(route.kind!=Route.Highway && route.kind!=Route.Village) continue;
            float next=10;
            foreach(var s in route.path)
            {
                if(s.distance<next || s.junction || !InTown(U(s.p.x),V(s.p.z))) continue;
                int side=route.kind==Route.Highway || bases.Count%2==0 ? -1 : 1;
                var p=s.At((route.half+1.73f)*side);
                p.y=island.Ground(p.x,p.z);
                if(Abs(p.y-s.p.y)>.55f || island.clearance[Index(p.x,p.z)]<.12f ||
                    island.SteepestGrade(p.x,p.z,.3f)>.45f) continue;
                if(p.x<Point(446,0).x && System.Array.Exists(Piers,v=>Abs(V(p.z)-v)<4)) continue;
                if(bases.Exists(q=>(q-p).sqrMagnitude<20*20) || OnTownPlot(p,.68f) || Corner(p)) continue;
                bases.Add(p);
                next=s.distance+28;
                var arm=-s.right*side;
                var across=Vector3.Cross(Up,arm);
                Solid(p+Up*2.4f,new Vector3(.29f,5.2f,.29f),"Town streetlamp");
                Color bronze=new Color32(191,139,77,255),enamel=new Color32(30,69,73,255);
                int first=m.VertexCount;
                void Lathe(Vector3 at,float low,float high,float a,float b,Color c)=>
                    Tube(m,at+Up*low,at+Up*high,a,b,c,12);
                Lathe(p,-.31f,.12f,.33f,.29f,Concrete);
                Lathe(p,.12f,.19f,.29f,.21f,Charcoal);
                Lathe(p,.19f,.72f,.21f,.15f,enamel);
                Lathe(p,.72f,.81f,.16f,.16f,bronze);
                Lathe(p,.81f,1.04f,.15f,.095f,enamel);
                Lathe(p,1.04f,4.95f,.095f,.068f,Charcoal);
                Lathe(p,4.74f,4.84f,.096f,.096f,bronze);
                // Sweep a continuous swan neck. Both ends are vertical so
                // the last ring fits the turned socket of the pendant.
                var spring=p+Up*4.95f;
                Vector3 Ring(int i,int j)
                {
                    float angle=i*PI/18,theta=j*PI/4;
                    var radial=Up*Sin(angle)-arm*Cos(angle);
                    return spring+arm*.91f+radial*(.91f+.068f*Cos(theta))+across*(.068f*Sin(theta));
                }
                for(int i=0;i<18;i++)
                for(int j=0;j<8;j++)
                    m.Quad(Ring(i,j),Ring(i+1,j),Ring(i+1,j+1),Ring(i,j+1),Charcoal);
                var head=spring+arm*1.82f;
                Lathe(head,-.06f,.21f,.129f,.1f,bronze);
                Lathe(head,-.24f,-.06f,.43f,.13f,enamel);
                Lathe(head,-.29f,-.24f,.44f,.43f,bronze);
                Lathe(head,-.315f,-.29f,.24f,.44f,Charcoal);
                Lathe(head,-.63f,-.57f,.001f,.177f,enamel);
                m.SetPanelFinish(first,250);
                first=m.VertexCount;
                Lathe(head,-.57f,-.49f,.166f,.224f,Ivory);
                Lathe(head,-.49f,-.315f,.224f,.24f,Ivory);
                m.SetPanelFinish(first,249);
            }
        }
        Bake(m,"Town lanterns",joinery,640,shadows:true);
    }

    // Cross sections follow the ramp. Adjacent boards meet at the bottom
    // of the V, with no overlapping faces, even at the change in slope.
    private static void Floorboard(AlpineMesh mesh,Vector3 start,Vector3 end,Vector3 half,Color tint)
    {
        var recess=Up*.014f;
        var chamfer=(end-start)*.055f;
        int first=mesh.VertexCount;
        mesh.Quad(start-half-recess,start+chamfer-half,start+chamfer+half,start+half-recess,tint);
        mesh.Quad(end-chamfer-half,end-half-recess,end+half-recess,end-chamfer+half,tint);
        mesh.SetPanelFinish(first,219);
        mesh.Quad(start+chamfer-half,end-chamfer-half,end-chamfer+half,start+chamfer+half,tint);
        mesh.SetPanelFinish(mesh.VertexCount-6,223);
    }

    private void Pier(AlpineMesh deck,AlpineMesh trim,int v)
    {
        var end=Point(378,v,1.42f);
        var foot=Point(410,v,end.y);
        var landing=Point(441,v);
        float closest=float.MaxValue;
        foreach(var s in island.samples)
        {
            float d=(Point(441,v)-s.p).sqrMagnitude;
            if(d>=closest) continue;
            closest=d;
            landing.x=s.At(-Half).x-.18f;
        }
        var lip=landing-Up*.018f;
        var ramp=lip-East*4;
        Color tar=new Color32(64,50,51,255), oak=new Color32(145,88,53,255),
            navy=new Color32(35,66,81,255), brass=new Color32(206,146,77,255);
        void Fitting(Vector3 p,float width,float height,float depth,Color color) =>
            trim.Box(p,East,North,new Vector3(width,height,depth),color);
        void Beam(Vector3 a,Vector3 b,float width,float bottom,float top,Color tint,bool capStart=true,bool capEnd=true)
        {
            int first=trim.VertexCount;
            trim.RibbonBox(a,b,North,North,width*.5f,bottom,top,tint,capStart,capEnd);
            trim.SetPanelFinish(first,221);
        }
        // A continuous tyre surface under the separate timber courses.
        void Span(Vector3 a,Vector3 b,bool rail)
        {
            deck.RibbonBox(a,b,North,North,2.82f,-.39f,0,Timber,a==lip,b==end);
            Beam(a,b,5.49f,-.21f,-.065f,tar,a==lip,b==end);
            int planks=CeilToInt((a-b).magnitude/.297f);
            for(int i=0;i<planks;i++)
            {
                var p=Vector3.Lerp(a,b,(float)i/planks);
                var q=Vector3.Lerp(a,b,(i+1f)/planks);
                Color wood=Color.Lerp(new Color32(161,105,69,255),new Color32(222,170,114,255),
                    .52f+.29f*Sin(i*7.7f+v)+.18f*Sin(i*41.52f));
                Floorboard(trim,p,q,North*2.66f,wood);
            }
            for(int side=-1;side<=1;side+=2)
            {
                var edge=North*(side*2.74f);
                Beam(a+edge,b+edge,.26f,-.48f,.052f,oak,a==lip,b==end);
                Beam(a+edge,b+edge,.306f,.045f,.125f,new Color32(202,139,80,255),a==lip,b==end);
                Beam(a+edge,b+edge,.276f,-.412f,-.335f,tar,a==lip,b==end);
                if(!rail) continue;
                int count=CeilToInt((a-b).magnitude/4.6f);
                for(int j=0;j<=count;j++)
                {
                    if(b==foot && j==count) continue;
                    var p=Vector3.Lerp(a,b,(float)j/count)+edge;
                    var baseY=Min(p.y-.55f,island.Ground(p.x,p.z)-.6f);
                    var outside=North*side;
                    var post=p+outside*.096f;
                    int first=trim.VertexCount;
                    Tube(trim,new Vector3(post.x,baseY,post.z),post+Up*.89f,.234f,.184f,oak,10);
                    trim.SetPanelFinish(first,220);
                    Tube(trim,post+Up*.14f,post+Up*.247f,.219f,.215f,navy,10);
                    Tube(trim,post+Up*.609f,post+Up*.81f,.202f,.201f,navy,10);
                    Tube(trim,post+Up*.799f,post+Up*.858f,.21f,.21f,brass,10);
                    Fitting(post+Up*.89f,.438f,.092f,.438f,navy);
                    Fitting(post+Up*.964f,.366f,.07f,.366f,Ivory);
                    Fitting(post-Up*.216f+outside*.204f,.307f,.43f,.061f,navy);
                    for(int k=-1;k<=1;k+=2)
                        Fitting(post+Up*(-.216f+.119f*k)+outside*.241f,.085f,.083f,.039f,brass);
                    if(side==1) Fitting(p-edge-Up*.544f,.324f,.23f,5.94f,Timber);
                    if(p.y-baseY>1.55f)
                    {
                        if(j>0 || a==foot) Beam(p-Up*1.37f,p+East*1.18f-Up*.4f,.204f,-.135f,.135f,oak);
                        if(j<count) Beam(p-Up*1.37f,p-East*1.18f-Up*.4f,.204f,-.135f,.135f,oak);
                        Tube(trim,post-Up*1.3f,post-Up*1.16f,.233f,.233f,navy,10);
                    }
                    if(j==count) continue;
                    var q=Vector3.Lerp(a,b,(j+1f)/count)+edge;
                    first=trim.VertexCount;
                    for(int n=0;n<8;n++)
                    {
                        Vector3 Rope(float t)=>Vector3.Lerp(p,q,t)+outside*.096f+Up*(.717f-.95f*t*(1-t));
                        trim.RibbonBox(Rope(n/8f),Rope((n+1)/8f),North,North,.036f,-.035f,.035f,
                            new Color32(225,193,139,255),false,false);
                    }
                    trim.SetPanelFinish(first,222);
                }
            }
        }
        Span(lip,ramp,false); Span(ramp,foot,true); Span(foot,end,true);
        Fitting(end+East*.061f-Up*.139f,.14f,.25f,5.29f,oak);
        for(int side=-1;side<=1;side+=2)
        {
            var p=end+East*1.2f+North*(side*2.1f);
            trim.Box(p+Up*.073f,East,North,new Vector3(.76f,.15f,.63f),Charcoal);
            Tube(trim,p,p+Up*.46f,.12f,.12f,Steel,8);
            trim.Box(p+Up*.48f,East,North,new Vector3(.62f,.12f,.24f),Charcoal);
            for(int j=0;j<5;j++)
            {
                var crate=end+East*(3.4f+j%3*.89f)+North*(side*2.03f)+Up*(.245f+j/3*.491f);
                var paint=side<0 ? Indigo : Vermilion;
                Fitting(crate,.788f,.452f,.698f,paint);
                for(int h=-1;h<=1;h+=2)
                {
                    Fitting(crate+Up*(h*.213f),.843f,.066f,.746f,h>0 ? Ivory : navy);
                    Fitting(crate+East*(h*.399f)+Up*.091f,.029f,.069f,.231f,tar);
                    Fitting(crate+East*(h*.306f),.058f,.399f,.728f,oak);
                }
                if(j>=2) for(int k=-2;k<=2;k++)
                    Fitting(crate+North*(k*.134f)+Up*.245f,.769f,.028f,.126f,paint);
            }
            // Hang the rescue ring from a crosspiece between the last pair
            // of bollards. The whole assembly stays outside the wheel path.
            var hook=end+East*2.22f+North*(side*2.78f);
            Fitting(hook+Up*.617f,4.43f,.166f,.118f,navy);
            Fitting(hook+Up*.68f,.087f,.203f,.339f,brass);
            var centre=hook+Up*.424f-North*(side*.17f);
            Vector3 Ring(int i,int j)
            {
                float theta=(i%32)*PI/16, phi=(j%6)*PI/3;
                var axis=East*Cos(theta)+Up*Sin(theta);
                return centre+axis*(.303f+.084f*Cos(phi))+North*(.084f*Sin(phi));
            }
            for(int i=0;i<32;i++)
            for(int j=0;j<6;j++)
                trim.Quad(Ring(i,j),Ring(i+1,j),Ring(i+1,j+1),Ring(i,j+1),
                    (i+1)%8<2 ? Ivory : new Color32(248,80,42,255));
            for(int i=0;i<4;i++)
            {
                var fender=end+East*(9+i*7.2f)+North*(side*2.99f);
                Tube(trim,fender-Up*1.04f,fender-Up*.12f,.24f,.22f,Charcoal,9);
                Tube(trim,fender-Up*.54f,fender-Up*.38f,.245f,.245f,Steel,9);
            }
        }
    }

    private static void Boat(AlpineMesh m, Vector3 p, Vector3 f, Color stripe)
    {
        var r = Vector3.Cross(Up,f);
        void Box(float x,float y,float z,float w,float h,float d,Color c) =>
            m.Box(p + r*x + Up*y + f*z, r, f, new Vector3(w,h,d),c);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 Edge(int i,float h) => p + f*(i*2.4f-4.8f) + Up*(h + (i==4?.63f:0))
                + r*s*(i==4?0:i==3?1.31f:1.57f)*(.83f+.17f*h);
            for (int i = 0; i < 4; i++)
            {
                void Panel(float low,float high,Color c)
                {
                    var a=Edge(i,low); var b=Edge(i+1,low); var u=Edge(i,high); var v=Edge(i+1,high);
                    if (s>0) m.Quad(a,u,v,b,c); else m.Quad(b,v,u,a,c);
                }
                Panel(-.8f,.6f,stripe); Panel(.6f,1.1f,Ivory); Panel(1.1f,1.22f,Charcoal);
            }
            Box(1.5f*s,.68f,-2,.28f,.73f,.57f,Charcoal);
        }
        Box(0,.54f,-1.15f,2.65f,.91f,7.3f,Concrete);
        Box(0,.48f,-4.77f,2.98f,1.3f,.1f,stripe);
        Box(0,1.16f,-4.77f,3.1f,.12f,.14f,Charcoal);
        Box(0,1.65f,.45f,2.3f,1.5f,2.8f,Ivory);
        Box(0,2.41f,.45f,2.35f,.82f,2.85f,Indigo);
        for (int s=-1;s<=1;s+=2)
        {
            for (int i=-1;i<=1;i++)
                Box(1.18f*s,2.41f,.45f+i*1.39f,.08f,.86f,.11f,Ivory);
            Box(.58f*s,2.41f,1.89f,.11f,.86f,.08f,Ivory);
            Box(1.51f*s,1.42f,-2.75f,.06f,.07f,3.98f,Steel);
            for (int i=0;i<4;i++)
            {
                Box(1.51f*s,1.29f,-4.55f+1.15f*i,.06f,.35f,.06f,Steel);
                Box(1.53f*s,.74f,-3.7f+1.93f*i,.24f,.48f,.27f,i%2==0 ? Vermilion : Ivory);
            }
        }
        for (int i=0;i<3;i++)
            Box(-.47f,1.17f+i*.31f,-2.7f,1.25f,.28f,.9f,Glass);
        Box(0,2.9f,.45f,2.7f,.19f,3.25f,stripe);
        Box(0,4.1f,.42f,.09f,3.4f,.09f,Charcoal);
        Box(0,4.7f,.42f,2.2f,.09f,.09f,Steel);
        Box(0,5.39f,-.1f,.04f,.57f,1,Vermilion);
    }

    private void Parasols(AlpineMesh m)
    {
        // A few paired parasols on the dry side of the high-water line.
        foreach (var (x,z) in new[]{(586,45),(594,46),(616,50),(651,87),(703,157),(721,162),(775,156),(840,89),(854,61),(869,42)})
        {
            var p = Point(x,z);
            p.y=island.Ground(p.x,p.z);
            if (p.y < .75f || p.y > 3.2f) continue;
            Tube(m,p-Up*.22f,p+Up*2.65f,.048f,.038f,Timber,6);
            for (int i=0;i<12;i++)
            {
                var a = p+Up*2.05f+Radial(i*PI/6)*1.82f;
                var b = p+Up*2.05f+Radial((i+1)*PI/6)*1.82f;
                Color c = i%2==0 ? Ivory : x%3==0 ? Indigo : Vermilion;
                m.Triangle(p+Up*2.7f,b,a,c);
                m.Triangle(a,b,p+Up*2.7f,c);
                m.Quad(a,b,b-Up*.17f,a-Up*.17f,c);
            }
        }
        Bake(m,"Beach parasols",props,460,shadows:true);
    }

    private void Lighthouse(AlpineMesh m)
    {
        var p = Beacon;
        m.UsePanelUVs = true;
        Tube(m,p-Up*2,p+Up*.26f,6.1f,5.7f,Concrete,24);
        for (int band=0; band<7; band++)
        {
            float r = 4.7f - band*.35f;
            Tube(m,p+Up*band*4,p+Up*(band+1)*4,r,r-.35f,band is 2 or 5 ? Vermilion : Ivory,24);
            if (band % 2 == 0)
                for (int i=0; i<4; i++)
                {
                    var f = Radial(i*PI*.5f);
                    m.Box(p+Up*(band*4+2)+f*(r-.13f),Vector3.Cross(Up,f),f,new Vector3(.85f,1.55f,.28f),Charcoal);
                }
        }
        Tube(m,p+Up*27,p+Up*28,2.7f,4,Charcoal,24);
        Tube(m,p+Up*28,p+Up*31,2.5f,2.5f,new Color32(255,211,103,255),16);
        Tube(m,p+Up*31,p+Up*33.6f,3.3f,.26f,Vermilion,16);
        Tube(m,p+Up*33,p+Up*36,.12f,.08f,Charcoal,8);
        for (int i=0; i<16; i++)
        {
            var f=Radial(i*PI/8);
            m.Box(p+Up*29.5f+f*2.5f,East,North,new Vector3(.17f,3.2f,.17f),Charcoal);
            m.Box(p+Up*28.52f+f*3.84f,East,North,new Vector3(.1f,1.1f,.1f),Charcoal);
        }
        Tube(m,p+Up*29,p+Up*29.12f,3.9f,3.9f,Charcoal,16);
        Solid(p+Up*14,new Vector3(8,32,8),"Beacon base");
        m.Box(p+East*8-Up*.27f,East,North,new Vector3(8,.36f,4),Concrete);
        Bake(m,"Cape lantern",architecture,1800,shadows:true);
    }

    // Estimate how much unobstructed water feeds this stretch of coast.
    // A headland across the bay interrupts the swell before it reaches shore.
    private float Fetch(int x,int z,float bank,Vector2 outward)
    {
        if(bank>100 || bank< -12) return 1;
        var side=new Vector2(-outward.y,outward.x);
        float open=0;
        for(int i=-2;i<=2;i++)
        {
            var ray=(outward+side*(i*.74f)).normalized;
            float water=1;
            for(int j=30;j<=150;j+=40)
            {
                float distance=-island.shore[Index(x+ray.x*j,z+ray.y*j)];
                water=Min(water,Fade(-3,24,distance));
            }
            open+=water;
        }
        float exposure=.39f+.61f*open/5;
        // The harbour is in the lee of the western cape.
        float harbour=Fade(475,575,V(z))*Fade(829,740,V(z))*Fade(354,406,U(x))*Fade(458,434,U(x));
        return Lerp(exposure*(1-.29f*harbour),1,Fade(40,100,bank));
    }

    private IEnumerable<int> Tides(AlpineMesh m)
    {
        // Signed bank distance and its gradient drive the same incoming
        // wave in the displacement, normal and foam calculations.
        var waterData=new List<Vector4>(8192);
        if (Application.isPlaying) waveExposure = new byte[N*N];
        // Let submerged sand and rocks evaluate the same tide as the mesh.
        // Only the shallow shelf needs full depth and bank precision.
        var shelfPixels=new Color32[N*N];
        var split=new int[65*65*2];
        var innerEdges=new Dictionary<(int,int),int>();
        for (int x=-Radius; x<Radius; x+=Tile)
            for (int z=-Radius; z<Radius; z+=Tile)
            {
                points.Clear(); colors.Clear(); indices.Clear(); waterData.Clear();
                System.Array.Fill(split,-1);
                bool deep = true;
                for (int j=0;j<=64;j++)
                    for (int i=0;i<=64;i++)
                    {
                        int u=x+i*Step, v=z+j*Step;
                        points.Add(new Vector3(u,0,v));
                        int k=Index(u,v);
                        float depth=-island.elevation[k];
                        var d=island.shore;
                        if (depth < 8 || d[k]>-175) deep = false;
                        var grad=new Vector2(d[Max(0,k-1)]-d[Min(k+1,d.Length-1)],
                            d[Max(0,k-N)]-d[Min(k+N,d.Length-1)])/(2*Step);
                        waterData.Add(new Vector4(depth,-d[k],grad.x,grad.y));
                        float exposure=island.lake[k] ? 1 : Fetch(u,v,-d[k],grad);
                        shelfPixels[k]=new Color(Clamp01(.5f+depth*.25f),Clamp01((16-d[k])/64),
                            exposure,island.lake[k]?1:0);
                        if (waveExposure != null) waveExposure[k] = (byte)RoundToInt(exposure*255);
                        colors.Add(new Color(1,exposure,island.lake[k]?1:0));
                    }
                if (deep)
                {
                    for(int u=x;u<x+Tile;u+=PatchSize)
                    for(int v=z;v<z+Tile;v+=PatchSize)
                        waterPatches[(v+Radius)/PatchSize*PatchCount+(u+Radius)/PatchSize]=true;
                    Sea(x,z,Tile,Tile);
                    continue;
                }
                for (int u=x; u<x+Tile; u+=Step)
                    for (int v=z; v<z+Tile; v+=Step)
                    {
                        int k = (u-x)/Step + 65*((v-z)/Step);
                        if (waterData[k].x<-1 && waterData[k+1].x<-1 &&
                            waterData[k+65].x<-1 && waterData[k+66].x<-1) continue;
                        waterPatches[(v+Radius)/PatchSize*PatchCount+(u+Radius)/PatchSize]=true;
                        if(Abs(waterData[k].y)>24)
                        {
                            Tri(indices,k,k+65,k+66); Tri(indices,k,k+66,k+1);
                            continue;
                        }
                        // Refine just the breaking zone. Both neighbours
                        // decide whether to split an edge from its endpoints.
                        int Mid(int a,int b)
                        {
                            int id=points.Count;
                            points.Add((points[a]+points[b])*.5f);
                            waterData.Add((waterData[a]+waterData[b])*.5f);
                            colors.Add(Color32.Lerp(colors[a],colors[b],.5f));
                            return id;
                        }
                        int centre=Mid(k,k+66);
                        void Rim(int a,int b)
                        {
                            if(Abs(waterData[a].y)>20 || Abs(waterData[b].y)>20)
                                Tri(indices,a,b,centre);
                            else
                            {
                                int edge=2*Min(a,b)+(Abs(a-b)==1 ? 0 : 1);
                                int h=split[edge];
                                if(h<0) split[edge]=h=Mid(a,b);
                                Tri(indices,a,h,centre); Tri(indices,h,b,centre);
                            }
                        }
                        Rim(k,k+65); Rim(k+65,k+66); Rim(k+66,k+1); Rim(k+1,k);
                    }
                if (indices.Count == 0) continue;
                // Half-metre spacing beside the piers. Split by endpoints so
                // the neighbouring tile always has the same displaced edge.
                if(U(x)<460 && U(x+Tile)>390 && V(z)>490 && V(z+Tile)<810)
                    RefineHarbour(waterData,innerEdges);
                var mesh = Own(new Mesh {name="Tidal shelf"});
                if(points.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetUVs(0,waterData); mesh.SetTriangles(indices,0);
                mesh.bounds=new Bounds(new Vector3(x+Tile*.5f,0,z+Tile*.5f),new Vector3(Tile,3,Tile));
                mesh.UploadMeshData(true);
                var go = Child(mesh.name);
                go.layer = WaterLayer;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = water;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if(Application.isPlaying) scenery.Add(new Scenery(renderer));
                yield return 0;
            }
        var shelf=Own(new Texture2D(N,N,TextureFormat.RGBA32,false,true) {
            name="Tide depth, bank, exposure and lake",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp });
        shelf.SetPixelData(shelfPixels,0);
        shelf.Apply(false,true);
        foreach(var paint in new[]{meadow,verge,cliff})
        {
            paint.SetTexture("_TideShelf",shelf);
            paint.SetVector("_SoilUV",new Vector4(1f/(N*Step),.5f,0,0));
        }
        void Sea(float x,float z,float width,float depth)
        {
            Vector3 a=new(x,0,z);
            m.Quad(a,a+North*depth,a+North*depth+East*width,a+East*width,Color.black);
        }
        Sea(-7000,-7000,14000,7000-Radius); Sea(-7000,Radius,14000,7000-Radius);
        Sea(-7000,-Radius,7000-Radius,2*Radius); Sea(Radius,-Radius,7000-Radius,2*Radius);
        Bake(m,"Open sea",water,20000);
        foreach(var step in Archipelago()) yield return step;
        var rng = new System.Random(484);
        for (int i=0;i<island.samples.Count;i+=rng.Next(6,19))
        {
            var s = island.samples[i];
            if (InTown(U(s.p.x),V(s.p.z)) || (s.p.z>285 && U(s.p.x)>525 && U(s.p.x)<958)) continue;
            float scale = 3 + (float)rng.NextDouble()*3;
            for (float offset = 18; offset < 109; offset += 1.5f)
            {
                var p = s.At(-offset);
                if (!SetStone(m,p,scale,i,true)) continue;
                SetStone(m,p+s.forward*scale*1.55f,scale*.66f,i+2,true);
                break;
            }
        }
        Bake(m,"Wave-cut rocks",cliff,1600,shadows:true);
    }

    private void RefineHarbour(List<Vector4> shelf, Dictionary<(int,int),int> edges)
    {
        edges.Clear();
        bool Near(int k)
        {
            var p=points[k];
            return Abs(shelf[k].y)<17 && U(p.x)>390 && U(p.x)<460 && V(p.z)>490 && V(p.z)<810;
        }
        int Split(int a,int b)
        {
            if(!Near(a) || !Near(b)) return -1;
            var key=(Min(a,b),Max(a,b));
            if(edges.TryGetValue(key,out int id)) return id;
            edges.Add(key,id=points.Count);
            points.Add((points[a]+points[b])*.5f);
            shelf.Add((shelf[a]+shelf[b])*.5f);
            colors.Add(Color32.Lerp(colors[key.Item1],colors[key.Item2],.5f));
            return id;
        }
        int count=indices.Count;
        for(int i=0;i<count;i+=3)
        {
            int a=indices[i], b=indices[i+1], c=indices[i+2];
            int ab=Split(a,b), bc=Split(b,c), ca=Split(c,a);
            // With both endpoints required, either one or all three
            // edges split. Keep the first triangle in its original slot.
            if(ab>=0 && bc>=0)
            {
                indices[i+1]=ab; indices[i+2]=ca;
                Tri(indices,ab,b,bc); Tri(indices,ca,bc,c); Tri(indices,ab,bc,ca);
            }
            else if(ab>=0) { indices[i+1]=ab; Tri(indices,ab,b,c); }
            else if(bc>=0) { indices[i+2]=bc; Tri(indices,a,bc,c); }
            else if(ca>=0) { indices[i]=ca; Tri(indices,a,b,ca); }
        }
    }
}
