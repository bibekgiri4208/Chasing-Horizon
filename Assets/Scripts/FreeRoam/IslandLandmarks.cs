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
        foreach (var (x,z,style) in Harbour)
        {
            Shop(m, new Vector3(x,4,z), style);
            Bake(m, "Harbour frontage", architecture, 720, shadows: true);
            m.UsePanelUVs = true;
            yield return 0;
        }
        // The fish market backs onto a raised pavement and drainage kerb.
        m.Box(new Vector3(-246,3.8f,-126), East, North, new Vector3(12,.4f,130), Concrete);
        foreach (int z in HarbourTrees)
        {
            var bed = new Vector3(-248.8f,4,z);
            m.Box(bed,East,North,new Vector3(2.05f,.32f,2.5f),Concrete);
            m.Box(bed+Up*.16f,East,North,new Vector3(1.75f,.06f,2.2f),Timber);
        }
        m.Box(new Vector3(-262,0,-127), East, North, new Vector3(2,8,144), Concrete);
        m.Box(new Vector3(-261,3.85f,-127), East, North, new Vector3(2,.28f,144), Concrete);
        for (int i = 0; i < 7; i++)
        {
            const int spacing = 21;
            var p = new Vector3(-250.85f,4,-191 + spacing * i);
            Solid(p + Up*2, new Vector3(.3f,4,.3f), "Utility pole");
            Tube(m, p - Up * .3f, p + Up * 8.65f, .17f, .11f, Concrete, 8);
            for (int j = 0; j < 5; j++)
                Tube(m, p + Up * (.3f + j * .21f), p + Up * (.51f + j * .21f), .18f, .18f,
                    j % 2 == 0 ? Charcoal : new Color(1,.65f,.13f), 8);
            m.Box(p + Up * 8, East, North, new Vector3(2.6f,.13f,.13f), Charcoal);
            m.Box(p + Up * 5.3f - East * .8f, East, North, new Vector3(1.6f,.11f,.12f), Steel);
            m.Box(p + Up * 5.2f - East * 1.55f, East, North, new Vector3(.8f,.18f,.36f), Ivory);
            for (int j = -1; j <= 1; j++)
            {
                var tip = p + Up * 8.3f + East * j;
                m.Box(tip - Up * .16f, East, North, new Vector3(.13f,.42f,.13f), Ivory);
                if (i == 6) continue;
                var previous = tip;
                for (int n = 1; n <= 8; n++)
                {
                    float t = n / 8f;
                    var next = tip + North * (spacing * t) - Up * (t * (1 - t) * 3);
                    m.RibbonBox(previous, next, East, East, .018f, -.02f, .02f, Charcoal, false, false);
                    previous = next;
                }
            }
        }
        Bake(m, "Harbour quay and utilities", architecture, 520, shadows: true);
        yield return 0;
        for (int z = -171; z <= -70; z += 46)
        {
            m.Box(new Vector3(-278,.62f,z),East,North,new Vector3(31,.48f,2.4f),Timber);
            for (int i = 0; i < 6; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    var p = new Vector3(-266 - i * 5,0,z + side);
                    Tube(m, p - Up * 4, p + Up * 1.46f, .17f,.17f,Charcoal,7);
                    Tube(m, p + Up * 1.26f, p + Up * 1.47f, .18f,.18f,Ivory,7);
                }
            Boat(m,new Vector3(-274,0,z + 4), East, Indigo);
            if (z != -125) Boat(m,new Vector3(-286,0,z - 4), -East, Vermilion);
        }
        Boat(m,new Vector3(-302,0,-95),Radial(1.2f),Indigo);
        Boat(m,new Vector3(-319,0,-23),Radial(.62f),Vermilion);
        Bake(m,"Fishing fleet and pontoons",props,800,shadows:true);
        Progress = .74f;
        yield return 0;
        Lighthouse(m);
        Beach(m);
        yield return 0;
        foreach (var step in Tides(m)) yield return step;
        Progress = .79f;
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
            Box(0,1.72f,s*w,2.9f,1.6f,.16f,Timber);
            Box(0,1.72f,s*(w+.1f),2.7f,1.4f,.06f,Glass);
            Box(0,1.72f,s*(w+.15f),.09f,1.5f,.05f,Charcoal);
            Box(-4,h*.5f,s*w,.26f,h,.22f,Timber);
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

    private void Beach(AlpineMesh m)
    {
        // A few paired parasols on the dry side of the high-water line.
        foreach (var (x,z) in new[]{(-106,202),(-98,201),(-65,195),(-59,199),(-32,202),(-4,213)})
        {
            var p = LandPoint(x,z);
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
        m.Box(new Vector3(-311,16.76f,149),East,North,new Vector3(14,.36f,3),Concrete);
        Bake(m,"Cape lantern",architecture,1800,shadows:true);
        for (int i=-3;i<=3;i++)
            m.Box(new Vector3(-302,17.012f,145+i*3.1f),East,North,new Vector3(4.7f,.006f,.1f),Ivory);
        Bake(m,"Lookout bays",lane,350);
    }

    private IEnumerable<int> Tides(AlpineMesh m)
    {
        // Share the heightfield with the water colour and breaking surf.
        for (int x=-Radius; x<Radius; x+=Tile)
            for (int z=-Radius; z<Radius; z+=Tile)
            {
                points.Clear(); colors.Clear(); indices.Clear();
                bool deep = true;
                for (int j=0;j<=64;j++)
                    for (int i=0;i<=64;i++)
                    {
                        int u=x+i*Step, v=z+j*Step;
                        points.Add(new Vector3(u,0,v));
                        float depth = -island.elevation[Index(u,v)]/8;
                        if (depth < 1) deep = false;
                        colors.Add(new Color(Clamp01(depth),0,0));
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
                        if ((colors[k].r | colors[k+65].r | colors[k+66].r | colors[k+1].r)==0) continue;
                        Tri(indices,k,k+65,k+66); Tri(indices,k,k+66,k+1);
                    }
                if (indices.Count == 0) continue;
                var mesh = Own(new Mesh {name="Tidal shelf"});
                mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
                mesh.UploadMeshData(true);
                var go = Child(mesh.name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = water;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                yield return 0;
            }
        void Sea(float x,float z,float width,float depth)
        {
            Vector3 a=new(x,0,z);
            m.Quad(a,a+North*depth,a+North*depth+East*width,a+East*width,Color.red);
        }
        Sea(-7000,-7000,14000,7000-Radius); Sea(-7000,Radius,14000,7000-Radius);
        Sea(-7000,-Radius,7000-Radius,2*Radius); Sea(Radius,-Radius,7000-Radius,2*Radius);
        Bake(m,"Open sea",water,20000);
        foreach (var (x,z,size) in new[]{(-470,266,34),(-506,310,24),(-583,-314,66),(-147,395,23),
            (482,-69,33),(520,-97,15),(717,342,126),(132,-468,37),(-80,-807,92)})
        {
            var p = new Vector3(x,-size*.21f,z);
            m.Limestone(p,size,x,Concrete);
            m.Limestone(p+East*size*.71f,size*.58f,z,Concrete);
            m.Limestone(p-North*size*.8f,size*.43f,z+2,Concrete);
        }
        Bake(m,"Offshore skerries",mountainMaterial,2600);
        var rng = new System.Random(484);
        for (int i=0;i<island.samples.Count;i+=rng.Next(6,19))
        {
            var s = island.samples[i];
            if ((s.p.x < -220 && Abs(s.p.z+126)<93) || (s.p.z>130 && Abs(s.p.x+50)<120)) continue;
            float scale = 3 + (float)rng.NextDouble()*3;
            for (float offset = 22; offset < 58; offset += 1.5f)
            {
                var p = s.At(-offset);
                if (!SetStone(m,p,scale,i,true)) continue;
                SetStone(m,p+s.forward*scale*1.55f,scale*.66f,i+2,true);
                break;
            }
        }
        Bake(m,"Wave-cut rocks",mountainMaterial,1600,shadows:true);
    }
}
