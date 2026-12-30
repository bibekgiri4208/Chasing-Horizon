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
        var m = new AlpineMesh { UsePanelUVs = true };
        foreach (var (u,v,style) in new[] {
            (468,580,1),(468,600,4),(469,638,0),(461,668,3),(471,739,2),
            (483,709,3),(516,708,1),(516,739,4),(511,635,2),(509,565,5),
            (508,538,3),(542,536,1),(540,514,3),(537,485,4),(506,488,3),
            (507,446,3),(535,431,1),(476,531,3),
            (509,580,2),(508,603,4),(469,562,3),(517,551,1),(520,675,5) })
        {
            Shop(m, Point(u,v), style);
            if (m.VertexCount<5400) continue;
            Bake(m, "Harbour frontage", architecture, 1800, shadows: true);
            m.UsePanelUVs = true;
            yield return 0;
        }
        Bake(m,"Village shops",architecture,1800,shadows:true);
        TownLights(m);
        yield return 0;
        var decks=new AlpineMesh();
        foreach (int v in Piers)
        {
            Pier(decks,m,v);
            Bake(m,"Wharf fittings "+v,props,530,shadows:true);
            Boat(m,Point(397,v-5,0), East, Indigo);
            if (v != 655) Boat(m,Point(385,v+5,0), -East, Vermilion);
            Bake(m,"Moored boats "+v,props,900,shadows:true);
            yield return 0;
        }
        Bake(decks,"Pier deck",props,1550,TireEffectSurface.Kind.Road,shadows:true);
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
        var bases=new List<Vector3>();
        foreach(var route in island.roads)
        {
            if(route.kind!=Route.Highway && route.kind!=Route.Village) continue;
            float next=10;
            foreach(var s in route.path)
            {
                if(s.distance<next || s.junction || !InTown(U(s.p.x),V(s.p.z))) continue;
                int side=route.kind==Route.Highway || bases.Count%2==0 ? -1 : 1;
                var p=s.At((route.half+1.22f)*side);
                p.y=island.Ground(p.x,p.z);
                if(Abs(p.y-s.p.y)>.55f || island.clearance[Index(p.x,p.z)]<.12f ||
                    island.SteepestGrade(p.x,p.z,.3f)>.45f) continue;
                if(p.x<Point(446,0).x && System.Array.Exists(Piers,v=>Abs(V(p.z)-v)<4)) continue;
                if(bases.Exists(q=>(q-p).sqrMagnitude<17*17) || shopWalls.Exists(w=>w.SqrDistance(p)<4)) continue;
                bases.Add(p);
                next=s.distance+28;
                var arm=-s.right*side;
                var across=Vector3.Cross(Up,arm);
                Solid(p+Up*2.4f,new Vector3(.29f,5.2f,.29f),"Town streetlamp");
                Tube(m,p-Up*.36f,p+Up*.18f,.32f,.27f,Concrete,8);
                Tube(m,p+Up*.17f,p+Up*.87f,.185f,.15f,Indigo,8);
                Tube(m,p+Up*.85f,p+Up*5.42f,.103f,.072f,Charcoal,8);
                Tube(m,p+Up*.76f,p+Up*.84f,.16f,.16f,Ivory,8);
                var top=p+Up*5.36f;
                var head=top+arm*2.08f+Up*.32f;
                m.RibbonBox(top,head,across,across,.067f,-.07f,.07f,Charcoal,true,true);
                m.RibbonBox(top-Up*.63f,top+arm*.92f+Up*.14f,across,across,.04f,-.04f,.04f,Steel,true,true);
                m.Box(head,across,arm,new Vector3(.46f,.16f,1.05f),Indigo);
                m.Box(head-Up*.11f,across,arm,new Vector3(.39f,.09f,.91f),Ivory);
            }
        }
        Bake(m,"Town lanterns",props,640,shadows:true);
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
        // A continuous tyre surface under the separate timber courses.
        void Span(Vector3 a,Vector3 b,bool rail)
        {
            deck.RibbonBox(a,b,North,North,2.82f,-.39f,0,Timber,true,true);
            int planks=CeilToInt((a-b).magnitude/.34f);
            for(int i=0;i<planks;i++)
            {
                var p=Vector3.Lerp(a,b,(i+.024f)/planks)+Up*.011f;
                var q=Vector3.Lerp(a,b,(i+.976f)/planks)+Up*.011f;
                Color wood=Color.Lerp(new Color32(152,107,71,255),new Color32(198,153,105,255),.5f+.46f*Sin(i*7.7f+v));
                trim.Quad(p-North*2.8f,q-North*2.8f,q+North*2.8f,p+North*2.8f,wood);
            }
            for(int side=-1;side<=1;side+=2)
            {
                var edge=North*(side*2.74f);
                trim.RibbonBox(a+edge,b+edge,North,North,.125f,-.47f,.12f,Timber,true,true);
                if(!rail) continue;
                int count=CeilToInt((a-b).magnitude/4.6f);
                for(int j=0;j<=count;j++)
                {
                    if(b==foot && j==count) continue;
                    var p=Vector3.Lerp(a,b,(float)j/count)+edge;
                    var baseY=Min(p.y-.55f,island.Ground(p.x,p.z)-.6f);
                    Tube(trim,new Vector3(p.x,baseY,p.z),p+Up*.89f,.21f,.168f,Timber,8);
                    Tube(trim,p+Up*.65f,p+Up*.78f,.18f,.18f,Charcoal,8);
                    trim.Box(p+Up*.9f,East,North,new Vector3(.38f,.065f,.38f),Ivory);
                    if(j==count) continue;
                    var q=Vector3.Lerp(a,b,(j+1f)/count)+edge;
                    for(int n=0;n<5;n++)
                    {
                        Vector3 Rope(float t)=>Vector3.Lerp(p,q,t)+Up*(.71f-.95f*t*(1-t));
                        trim.RibbonBox(Rope(n*.2f),Rope((n+1)*.2f),North,North,.028f,-.026f,.026f,Ivory,false,false);
                    }
                }
            }
        }
        Span(lip,ramp,false); Span(ramp,foot,true); Span(foot,end,true);
        for(int side=-1;side<=1;side+=2)
        {
            var p=end+East*1.2f+North*(side*2.1f);
            trim.Box(p+Up*.085f,East,North,new Vector3(.76f,.15f,.63f),Charcoal);
            Tube(trim,p,p+Up*.46f,.12f,.12f,Steel,8);
            trim.Box(p+Up*.48f,East,North,new Vector3(.62f,.12f,.24f),Charcoal);
            for(int j=0;j<5;j++)
            {
                var crate=end+East*(3.4f+j%3*.83f)+North*(side*2.03f)+Up*(.28f+j/3*.54f);
                trim.Box(crate,East,North,new Vector3(.79f,.52f,.71f),side<0 ? Indigo : Vermilion);
                for(int h=-1;h<=1;h+=2)
                    trim.Box(crate+Up*(h*.2f),East,North,new Vector3(.82f,.064f,.75f),Ivory);
            }
            for(int i=0;i<4;i++)
            {
                var fender=end+East*(9+i*7.2f)+North*(side*2.99f);
                Tube(trim,fender-Up*1.04f,fender-Up*.12f,.24f,.22f,Charcoal,9);
                Tube(trim,fender-Up*.54f,fender-Up*.38f,.245f,.245f,Steel,9);
            }
        }
    }

    private void Shop(AlpineMesh m, Vector3 p, int style)
    {
        bool market = style == 0 || style == 4;
        float w = style == 0 ? 8 : style == 3 ? 4.4f : 5.8f;
        float h = style is 1 or 4 or 5 ? 3.5f : 6.5f;
        Color roof = style is 1 or 3 ? new Color32(139,69,53,255) : new Color32(55,72,86,255);
        Color siding = style is 1 or 5 ? Timber : style == 4 ? Glass : Ivory;
        void Box(float x,float y,float z,float dx,float dy,float dz,Color c) =>
            m.Box(p + new Vector3(x,y,z), East, North, new Vector3(dx,dy,dz), c);
        Box(0,-.54f,0,8.5f,1.2f,2*w+.4f,Concrete);
        Box(0,h*.5f,0,8,h,2*w,siding);
        shopWalls.Add(new Bounds(p + Up*(h*.5f-.5f),new Vector3(8,h+1,2*w)));
        Solid(p + Up * (h * .5f - .5f),new Vector3(8,h+1,2*w),"Harbour shop");
        for (int s = -1; s <= 1; s += 2)
        {
            var ridge = p + Up * (h + 2.1f);
            var eave = p + Up * h + East * (s * 4.9f);
            var end = North * ((w + .74f) * s);
            m.Quad(eave - end, ridge - end, ridge + end, eave + end, roof);
            var peak = ridge + North * (w * s);
            var basePoint = p + Up * h + North * (w * s);
            m.Triangle(basePoint - East * (4*s), basePoint + East * (4*s), peak, siding);
            Box(s*4.9f,h-.08f,0,.21f,.24f,2*w+1.5f,Charcoal);
            // Expose the end grain and the window hoods on the cross streets.
            for(int floor=0;floor<(h>4 ? 2 : 1);floor++)
            {
                float y=1.72f+floor*3.22f;
                Box(0,y,s*w,2.9f,1.6f,.16f,Timber);
                Box(0,y,s*(w+.1f),2.7f,1.4f,.06f,Glass);
                Box(0,y,s*(w+.15f),.09f,1.5f,.05f,Charcoal);
                Box(0,y+.89f,s*(w+.27f),3.38f,.13f,.62f,roof);
                Box(0,y-.86f,s*(w+.12f),3.08f,.11f,.33f,Timber);
                Box(4.02f,y,s*w*.49f,.14f,1.52f,w*.57f,Timber);
                Box(4.11f,y,s*w*.49f,.06f,1.32f,w*.57f-.17f,Glass);
                Box(4.16f,y,s*w*.49f,.06f,1.34f,.09f,Charcoal);
            }
            Box(0,h-.08f,s*w,8.06f,.22f,.18f,Timber);
            Box(0,h+.65f,s*w,.76f,.76f,.13f,Timber);
            Box(0,h+.65f,s*(w+.08f),.57f,.57f,.06f,Indigo);
            for(int side=-1;side<=1;side+=2)
            {
                Box(4*side,h*.5f,s*w,.24f,h,.22f,Timber);
                var corner=p+Up*h+East*(side*4.9f);
                m.RibbonBox(ridge+end,corner+end,North,North,.08f,-.16f,.04f,Charcoal,true,true);
            }
        }
        Box(0,h+2.1f,0,.32f,.22f,2*w+1.6f,Charcoal);
        for (int floor = 0; floor < (h > 4 ? 2 : 1); floor++)
        {
            float y = 1.43f + floor * 3.25f;
            Box(-4.04f,y,0,.15f,2.5f,w*1.78f,Timber);
            for (int i = -3; i <= 3; i++)
                Box(-4.14f,y,i*w*.25f,.09f,2.23f,w*.25f-.09f, i == 0 && floor == 0 ? Charcoal : Glass);
            Box(-4.2f,y+.56f,0,.09f,.09f,w*1.8f,Timber);
            if (floor == 0) continue;
            Box(-4.51f,3.45f,0,1.25f,.16f,2*w,Charcoal);
            Box(-5,4.39f,0,.11f,.11f,2*w,Timber);
            for (int i = -12; i <= 12; i++) Box(-5,3.93f,i*w/12,.07f,.91f,.06f,Timber);
        }
        Color awning = style == 0 ? Indigo : style == 4 ? Vermilion : roof;
        Box(-4.77f,2.94f,0,1.8f,.18f,2*w+.5f,awning);
        if (!market) return;
        for (int i = -5; i <= 5; i++)
            Box(-5.62f,2.54f,i*w*.18f,.07f,.73f,w*.18f-.05f,awning);
        Box(-4.7f,3.45f,-w,2.84f,1.12f,.2f,awning);
        Lettering(p + new Vector3(-4.7f,3.45f,-w-.12f),-North,style == 0 ? "FISH MARKET" : "CAFE",2.58f,.9f);
        for (int i = 0; i < 7; i++)
        {
            float z = w*.39f + i%3 * .82f, y = .24f + i/3 * .41f;
            Box(-5.17f,y,z,.74f,.39f,.79f,style == 0 ? Glass : Timber);
            Box(-5.17f,y+.13f,z,.79f,.06f,.82f,Ivory);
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
                    Sea(x,z,Tile,Tile);
                    continue;
                }
                for (int u=x; u<x+Tile; u+=Step)
                    for (int v=z; v<z+Tile; v+=Step)
                    {
                        int k = (u-x)/Step + 65*((v-z)/Step);
                        if (waterData[k].x<-1 && waterData[k+1].x<-1 &&
                            waterData[k+65].x<-1 && waterData[k+66].x<-1) continue;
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
