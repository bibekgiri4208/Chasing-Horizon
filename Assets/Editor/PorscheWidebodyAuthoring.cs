using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Explicit, Porsche-specific authoring. Never changes the stock model or driving prefab.
public static partial class PorscheWidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Porsche 911.prefab";
    public const string Output = "Assets/3D Models/Cars/Porsche GT Widebody";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/PorscheWidebody.asset";
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };

    private static Material Solid(Material template, string name, Color color)
    {
        var material = GarageAuthoring.PartMaterial(template, name);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_OutlineWidth", .0018f);
        AssetDatabase.CreateAsset(material, KitFolder + "/Materials/" + name + ".mat");
        return material;
    }

    // Convex surface patch, with a dark recessed return rather than a black decal.
    private static void Panel(Model model, Vector2[] polygon, Func<Vector2, Vector3> face,
        Vector3 outward, int material = 0)
    {
        var p = polygon.Select(face).ToArray();
        var q = p.Select(v => v - outward * .018f).ToArray();
        var center = p.Aggregate(Vector3.zero, (a, b) => a + b) / p.Length;
        for (int i = 1; i < p.Length - 1; i++)
        {
            model.Triangle(p[0], p[i], p[i+1], outward, material);
            model.Triangle(q[0], q[i], q[i+1], -outward, material);
        }
        for (int i = 0; i < p.Length; i++)
        {
            int j = (i+1) % p.Length;
            model.Quad(p[i], q[i], q[j], p[j], (p[i]+p[j])*.5f-center, material);
        }
    }

    private static void Recess(Model model, Vector3[] rim, Vector3 direction)
    {
        var center = rim.Aggregate(Vector3.zero, (a,b) => a+b) / rim.Length;
        for (int i = 0; i < rim.Length; i++)
        {
            int j = (i+1) % rim.Length;
            model.Quad(rim[i], rim[j], rim[j]+direction, rim[i]+direction, center-(rim[i]+rim[j])*.5f, 1);
        }
        for (int i = 1; i < rim.Length-1; i++)
            model.Triangle(rim[0]+direction, rim[i]+direction, rim[i+1]+direction, -direction, 1);
    }

    private static Model FenderPanel(CoupeSurface surface, Vector3 wheel, float radius, int sign, bool rear)
    {
        const int segments = 48, rows = 7;
        var model = new Model();
        var skin = new Vector3[segments+1, rows];
        var inner = new Vector3[segments+1, rows];
        float lip = surface.halfWidth + (rear ? .112f : .098f);
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Lerp(-26, 206, i/(float)segments)*Mathf.Deg2Rad;
            float sy = Mathf.Sin(angle), sz = Mathf.Cos(angle);
            float opening = radius+.020f;
            float mountY = wheel.y+sy*(opening+.083f), mountZ = wheel.z+sz*(opening+.083f);
            float drop = 0;
            if (sy > .15f && surface.Ray(new Vector3(sign*surface.halfWidth*.82f,3,mountZ),Vector3.down,out var shoulder))
            {
                float fitted = Mathf.Max(wheel.y+sy*(opening+.022f), Mathf.Min(mountY,shoulder.y-.004f));
                drop = mountY-fitted; mountY = fitted;
            }
            float stock = surface.Side(sign,mountY,mountZ,surface.halfWidth*.93f);
            for (int j = 0; j < rows; j++)
            {
                float t = j/(float)(rows-1);
                float r = Mathf.Lerp(opening+.083f,opening,t);
                float y = wheel.y+sy*r-drop*(1-t), z = wheel.z+sz*r;
                float x = Mathf.Lerp(stock+.004f,lip,Mathf.Sin(t*Mathf.PI*.5f));
                if (surface.Ray(new Vector3(sign*3,y,z),Vector3.left*sign,out var hit) && Mathf.Abs(hit.x)>surface.halfWidth*.75f)
                    x = Mathf.Max(x,Mathf.Abs(hit.x)+.004f);
                skin[i,j] = new Vector3(sign*x,y,z);
                inner[i,j] = BodyKitFenderLinerAuthoring.InsidePoint(skin[i,j],wheel,radius,sign,t);
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows-1; j++)
            {
                model.Quad(skin[i,j],skin[i+1,j],skin[i+1,j+1],skin[i,j+1],Vector3.right*sign,j==rows-2 ? 1 : 0);
                model.Quad(inner[i,j],inner[i,j+1],inner[i+1,j+1],inner[i+1,j],Vector3.left*sign,1);
            }
            foreach (int j in new[] {0,rows-1})
            {
                var radial = new Vector3(0,skin[i,j].y-wheel.y,skin[i,j].z-wheel.z);
                model.Quad(skin[i,j],inner[i,j],inner[i+1,j],skin[i+1,j],radial*(j==0 ? 1 : -1),j==0 ? 0 : 1);
            }
            var a=skin[i,0]+Vector3.right*sign*.001f;
            var b=skin[i+1,0]+Vector3.right*sign*.001f;
            model.Quad(a,b,b+Vector3.up*.0025f,a+Vector3.up*.0025f,Vector3.right*sign,1);
        }
        foreach (int i in new[] {0,segments})
            for (int j = 0; j < rows-1; j++)
                model.Quad(skin[i,j],skin[i,j+1],inner[i,j+1],inner[i,j],
                    BodyKitFenderLinerAuthoring.EndNormal(i==0 ? -26 : 206,i==0));
        for (int bolt = 0; bolt <= 10; bolt++)
        {
            int i = Mathf.RoundToInt(segments*bolt/10f);
            var p = Vector3.Lerp(skin[i,0],skin[i,1],.5f)+Vector3.right*sign*.002f;
            model.Tube(p,p+Vector3.right*sign*.003f,.0048f,0,8,1);
            model.Tube(p+Vector3.right*sign*.0028f,p+Vector3.right*sign*.0045f,.0028f,0,6,2);
        }
        return model;
    }

    private static Mesh SmoothFender(Model model, string name, Vector3 wheel, int sign)
    {
        var mesh = model.Mesh(name);
        var p = mesh.vertices; var n = mesh.normals; var uv = mesh.uv;
        var sums = new Dictionary<Vector3Int, Vector3>();
        var coat = new HashSet<int>();
        var triangles = mesh.GetTriangles(0);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var face = Vector3.Cross(p[triangles[i+1]]-p[triangles[i]],p[triangles[i+2]]-p[triangles[i]]);
            if (face.normalized.x*sign < .15f) continue;
            for (int k = 0; k < 3; k++)
            {
                int v=triangles[i+k]; var key=Vector3Int.RoundToInt(p[v]*1000000);
                sums.TryGetValue(key,out var sum); sums[key]=sum+face; coat.Add(v);
            }
        }
        foreach (int v in triangles.Distinct()) uv[v]=new Vector2(.31f+(p[v].z-wheel.z)*.025f,.68f+(p[v].y-wheel.y)*.025f);
        foreach (int v in coat) n[v]=sums[Vector3Int.RoundToInt(p[v]*1000000)].normalized;
        mesh.normals=n; mesh.uv=uv; mesh.RecalculateTangents();
        return mesh;
    }

    private static void BumperTransitions(Model m, CoupeSurface surface, float width, float top,
        float bottom, float z, bool rear, float[] fasciaStations=null)
    {
        int direction=rear ? -1 : 1;
        float sweep=rear ? .065f : .13f;
        Vector3 Face(float x,float y) => new Vector3(x,y,z-direction*sweep*Mathf.Pow(Mathf.Abs(x)/width,4));
        // A continuous top flange bridges the original narrower body to the
        // widened fascia. No open slit between the new rail and original lamps.
        var stations=fasciaStations ?? Enumerable.Range(0,25).Select(i=>Mathf.Lerp(-width,width,i/24f)).ToArray();
        for (int i=0;i<stations.Length-1;i++)
        {
            float a=stations[i],b=stations[i+1];
            Vector3 Anchor(float x)
            {
                float sx=x*.82f;
                if (surface.Ray(new Vector3(sx,top+.001f,direction*3),Vector3.back*direction,out var hit))
                    return hit+Vector3.forward*direction*.001f;
                return new Vector3(sx,top+.001f,z-direction*.12f);
            }
            m.Quad(Face(a,top),Face(b,top),Anchor(b),Anchor(a),Vector3.up);
        }
        foreach (int sign in new[] {-1,1})
        {
            const int count=10;
            float outerZ=z-direction*sweep,joinZ=rear ? -.903f : .900f;
            var upper=new Vector3[count+1];var lower=new Vector3[count+1];
            for (int i=0;i<=count;i++)
            {
                float t=i/(float)count,station=Mathf.Lerp(outerZ,joinZ,t);
                float target=surface.Side(sign,top-.01f,station,surface.halfWidth)+.003f;
                float x=Mathf.Lerp(width,target,Mathf.SmoothStep(0,1,t));
                upper[i]=new Vector3(sign*x,top,station);
                lower[i]=new Vector3(sign*(x+.007f*Mathf.Sin(t*Mathf.PI)),
                    bottom+(rear ? .045f+.015f*Mathf.Sin(t*Mathf.PI) : .012f),station);
            }
            for (int i=0;i<count;i++)
            {
                m.Quad(upper[i],upper[i+1],lower[i+1],lower[i],Vector3.right*sign);
                m.Quad(lower[i],lower[i+1],lower[i+1]-Vector3.right*sign*.022f,
                    lower[i]-Vector3.right*sign*.022f,Vector3.down,1);
            }
        }
    }

    private static Model FrontBumper(CoupeSurface surface, float width, float top, float bottom, float z)
    {
        var m = new Model();
        Vector3 Face(Vector2 p) => new Vector3(p.x,p.y,z-.13f*Mathf.Pow(Mathf.Abs(p.x)/width,4));
        void Patch(params Vector2[] p) => FrontSkin(m,p,Face,0);
        // Continuous 964-style indicator rail, above three genuinely recessed ducts.
        var stations=FrontStations(width);
        var levels=new[] {top-.065f,top-.050f,top-.046f,top-.022f,top-.018f,top};
        for (int i = 0; i < stations.Length-1; i++)
        {
            float a=stations[i],b=stations[i+1];
            for (int row=0;row<levels.Length-1;row++)
            {
                float y=(levels[row]+levels[row+1])*.5f,x=Mathf.Abs((a+b)*.5f);
                bool socket=x>width*.53f && x<width*.92f && y>top-.050f && y<top-.018f;
                bool amber=socket && x>width*.72f && x<width*.91f && y>top-.046f && y<top-.022f;
                FrontSkin(m,new[] {new Vector2(a,levels[row]),new Vector2(b,levels[row]),
                    new Vector2(b,levels[row+1]),new Vector2(a,levels[row+1])},Face,amber ? 3 : socket ? 1 : 0);
            }
            Patch(new Vector2(a,bottom),new Vector2(b,bottom),new Vector2(b,bottom+.026f),new Vector2(a,bottom+.026f));
        }
        float low=bottom+.026f, high=top-.065f, center=width*.45f, outer=width*.85f;
        foreach (int sign in new[] {-1,1})
        {
            Patch(new Vector2(sign*center,low),new Vector2(sign*(center+.037f),high),
                new Vector2(sign*(center+.080f),high),new Vector2(sign*(center+.046f),low));
            Patch(new Vector2(sign*outer,low),new Vector2(sign*(outer-.02f),high),
                new Vector2(sign*width,high),new Vector2(sign*width,low));
            var rim = new[] { new Vector2(sign*(center+.046f),low),new Vector2(sign*outer,low),
                new Vector2(sign*(outer-.02f),high),new Vector2(sign*(center+.080f),high) };
            Recess(m,rim.Select(Face).ToArray(),Vector3.back*.072f);
        }
        Recess(m,new[] {Face(new Vector2(-center,low)),Face(new Vector2(center,low)),
            Face(new Vector2(center+.037f,high)),Face(new Vector2(-center-.037f,high))},Vector3.back*.085f);
        BumperTransitions(m,surface,width,top,bottom,z,false,stations);
        return m;
    }

    private static Model Splitter(float width, float frontZ, float bottom)
    {
        var m = new Model();
        var outline = new[] {new Vector2(-width+.035f,frontZ-.22f),new Vector2(-width,frontZ-.07f),
            new Vector2(-width,frontZ+.025f),new Vector2(-width*.86f,frontZ+.062f),
            new Vector2(-width*.5f,frontZ+.083f),new Vector2(0,frontZ+.087f),
            new Vector2(width*.5f,frontZ+.083f),new Vector2(width*.86f,frontZ+.062f),
            new Vector2(width,frontZ+.025f),new Vector2(width,frontZ-.07f),new Vector2(width-.035f,frontZ-.22f)};
        m.Prism(outline,new Vector3(0,bottom-.003f,0),Vector3.right,Vector3.forward,.014f);
        m.Prism(outline,new Vector3(0,bottom-.014f,0),Vector3.right,Vector3.forward,.006f,1);
        foreach (int sign in new[] {-1,1})
        {
            m.Prism(new[] {new Vector2(frontZ-.16f,bottom),new Vector2(frontZ+.015f,bottom),
                new Vector2(frontZ-.10f,bottom+.067f),new Vector2(frontZ-.17f,bottom+.075f)},
                new Vector3(sign*(width-.032f),0,0),Vector3.forward,Vector3.up,.008f);
            var a=new Vector3(sign*width*.54f,bottom+.012f,frontZ+.065f);
            var b=new Vector3(sign*width*.49f,bottom+.145f,frontZ-.010f);
            m.Tube(a,b,.0042f,0,8,2);
            m.Box(a,new Vector3(.032f,.008f,.022f),2);
            m.Tube(b-Vector3.forward*.004f,b+Vector3.forward*.004f,.008f,.003f,12,2);
        }
        return m;
    }

    private static Model Canards(int sign, float width, float z, float bottom)
    {
        var m = new Model();
        for (int tier = 0; tier < 2; tier++)
        {
            float y=bottom+.075f+tier*.075f;
            var outline = new[] {new Vector2(sign*(width-.025f),z-.18f),
                new Vector2(sign*(width+.085f),z-.115f),
                new Vector2(sign*(width+.015f),z+.008f),new Vector2(sign*(width-.045f),z-.02f)};
            m.Prism(outline,new Vector3(0,y,0),Vector3.right,Vector3.forward,.007f);
        }
        return m;
    }

    private static Model Hood(Mesh source, CoupeSurface surface, float rear, float front)
    {
        const float half = .30f, ventHalf = .145f;
        float va=Mathf.Lerp(rear,front,.18f),vb=Mathf.Lerp(rear,front,.55f);
        var cuts = new List<Bounds> {
            Limits(new Vector3(-3,-3,-3),new Vector3(-half,3,3)),
            Limits(new Vector3(half,-3,-3),new Vector3(3,3,3)),
            Limits(new Vector3(-3,-3,-3),new Vector3(3,3,rear)),
            Limits(new Vector3(-3,-3,front),new Vector3(3,3,3)),
            Limits(new Vector3(-3,-3,-3),new Vector3(3,.27f,3)),
            Limits(new Vector3(-ventHalf,.26f,va),new Vector3(ventHalf,1,vb))
        };
        foreach (int sign in new[] {-1,1})
            cuts.Add(Limits(new Vector3(sign*.225f-.040f,.26f,rear+.075f),
                new Vector3(sign*.225f+.040f,1,rear+.155f)));
        var skin=CutShell(source,cuts);
        // The forward edge of the windshield crosses this rectangular hood
        // extraction. Glass belongs to the original glass material, never slot 0.
        if (skin.subMeshCount>1) skin.SetTriangles(Array.Empty<int>(),1);
        var model=new Model();
        var borders=HoodSkin(model,skin,new Rect(-half,rear,half*2,front-rear),
            new[] {new Rect(-ventHalf,va,ventHalf*2,vb-va),
                new Rect(-.265f,rear+.075f,.08f,.08f),new Rect(.185f,rear+.075f,.08f,.08f)});
        Object.DestroyImmediate(skin);
        HoodVentWell(model,surface,borders,new Rect(-ventHalf,va,ventHalf*2,vb-va),5,.055f);
        foreach (int sign in new[] {-1,1})
        {
            float x=sign*.225f,a=rear+.075f,b=rear+.155f;
            HoodVentWell(model,surface,borders,new Rect(x-.04f,a,.08f,b-a),3,.040f);
        }
        foreach (int sign in new[] {-1,1})
            foreach (float z in new[] {rear+.045f,front-.055f})
            {
                float x=sign*.245f;
                Panel(model,new[] {new Vector2(x-.014f,z-.020f),new Vector2(x+.014f,z-.020f),
                    new Vector2(x+.014f,z+.020f),new Vector2(x-.014f,z+.020f)},
                    p=>new Vector3(p.x,surface.Top(p.x,p.y)+.002f,p.y),Vector3.up,1);
            }
        return model;
    }

    private static Model Skirt(CoupeSurface surface, int sign, float rear, float front, float bottom)
    {
        var m=new Model();
        float x=sign*(surface.halfWidth+.080f);
        var profile=new[] {new Vector2(rear,bottom+.006f),new Vector2(front,bottom+.006f),
            new Vector2(front,bottom+.090f),new Vector2(rear,bottom+.110f)};
        m.Prism(profile,new Vector3(x,0,0),Vector3.forward,Vector3.up,.035f);
        m.Box(new Vector3(x,bottom-.003f,(front+rear)*.5f),new Vector3(.065f,.013f,front-rear+.022f),1);
        // Side intake and the reference's two pale lavender diagonal slashes.
        Panel(m,new[] {new Vector2(Mathf.Lerp(rear,front,.38f),bottom+.033f),
            new Vector2(Mathf.Lerp(rear,front,.80f),bottom+.033f),
            new Vector2(Mathf.Lerp(rear,front,.83f),bottom+.075f),
            new Vector2(Mathf.Lerp(rear,front,.36f),bottom+.075f)},
            p=>new Vector3(x+sign*.0185f,p.y,p.x),Vector3.right*sign,1);
        for (int i=0;i<2;i++)
        {
            float z=rear+.070f+i*.055f;
            Panel(m,new[] {new Vector2(z,bottom+.025f),new Vector2(z+.027f,bottom+.025f),
                new Vector2(z+.084f,bottom+.082f),new Vector2(z+.057f,bottom+.082f)},
                p=>new Vector3(x+sign*.020f,p.y,p.x),Vector3.right*sign,4);
        }
        return m;
    }

    private static Model QuarterVents(CoupeSurface surface, int sign, Vector3 rearWheel, float radius)
    {
        var m=new Model();
        float z=rearWheel.z+radius+.045f;
        float y=rearWheel.y+.03f;
        Vector3 Face(Vector2 p) => new Vector3(sign*(surface.Side(sign,p.y,p.x,surface.halfWidth*.94f)+.008f),p.y,p.x);
        var rim=new[] {new Vector2(z-.020f,y-.09f),new Vector2(z+.055f,y-.075f),
            new Vector2(z+.085f,y+.105f),new Vector2(z+.025f,y+.10f)};
        Panel(m,rim,Face,Vector3.right*sign,1);
        for (int i=0;i<4;i++)
        {
            float h=y-.060f+i*.043f;
            var a=Face(new Vector2(z+.005f,h))+Vector3.right*sign*.004f;
            var b=Face(new Vector2(z+.065f,h+.010f))+Vector3.right*sign*.004f;
            m.Tube(a,b,.005f,0,6,1);
        }
        return m;
    }

    private static Model Wing(float width, float deckZ, float deckY, float height, bool stands, bool ends,
        Func<float,float,float> deckSurface=null)
    {
        var m=new Model();
        if (stands)
        {
            foreach (int sign in new[] {-1,1})
            {
                float x=sign*width*.57f;
                float Deck(float z) => deckSurface!=null ? deckSurface(x,z) : deckY+(z-deckZ)*.47f;
                m.Prism(new[] {new Vector2(deckZ-.04f,Deck(deckZ-.04f)+.002f),
                    new Vector2(deckZ+.10f,Deck(deckZ+.10f)+.002f),
                    new Vector2(deckZ+.10f,Deck(deckZ+.10f)+.014f),
                    new Vector2(deckZ-.04f,Deck(deckZ-.04f)+.014f)},
                    new Vector3(x,0,0),Vector3.forward,Vector3.up,.085f,1);
                var a=new Vector3(x,Deck(deckZ+.075f)+.012f,deckZ+.075f);
                var b=new Vector3(x,height-.018f,deckZ-.045f);
                var c=new Vector3(x,Deck(deckZ-.040f)+.012f,deckZ-.040f);
                var d=new Vector3(x,height-.018f,deckZ+.035f);
                m.Tube(a,b,.010f,0,6,1); m.Tube(c,d,.010f,0,6,1);
                m.Tube(Vector3.Lerp(a,b,.25f),Vector3.Lerp(c,d,.72f),.006f,0,6,1);
                m.Tube(Vector3.Lerp(a,b,.72f),Vector3.Lerp(c,d,.25f),.006f,0,6,1);
                m.Box(new Vector3(x,height-.02f,deckZ),new Vector3(.055f,.014f,.13f),1);
            }
        }
        else if (ends)
        {
            foreach (int sign in new[] {-1,1})
            {
                var outline=new[] {new Vector2(-.145f,-.115f),new Vector2(.12f,-.095f),
                    new Vector2(.14f,.105f),new Vector2(-.13f,.115f)};
                m.Prism(outline,new Vector3(sign*width,height,deckZ),Vector3.forward,Vector3.up,.012f);
                for (int i=0;i<2;i++)
                {
                    float y=-.065f+i*.036f;
                    Panel(m,new[] {new Vector2(deckZ-.125f,height+y+.035f),new Vector2(deckZ+.12f,height+y-.025f),
                        new Vector2(deckZ+.12f,height+y-.007f),new Vector2(deckZ-.125f,height+y+.053f)},
                        p=>new Vector3(sign*(width+.0067f),p.y,p.x),Vector3.right*sign,4);
                }
            }
        }
        else
        {
            var foil=new[] {new Vector2(-.13f,-.004f),new Vector2(-.08f,.018f),new Vector2(.095f,.021f),
                new Vector2(.14f,.006f),new Vector2(.10f,-.013f),new Vector2(-.08f,-.015f)};
            m.Prism(foil,new Vector3(0,height,deckZ),Vector3.forward,Vector3.up,width*2);
            m.Box(new Vector3(0,height+.024f,deckZ-.12f),new Vector3(width*2,.012f,.016f),1);
        }
        return m;
    }

    private static Model RearBumper(CoupeSurface surface, float width, float top, float bottom, float z)
    {
        var m=new Model();
        Vector3 Face(Vector2 p) => new Vector3(p.x,p.y,z+.065f*Mathf.Pow(Mathf.Abs(p.x)/width,4));
        void Patch(params Vector2[] p) => Panel(m,p,Face,Vector3.back);
        for (int i=0;i<20;i++)
        {
            float a=Mathf.Lerp(-width,width,i/20f),b=Mathf.Lerp(-width,width,(i+1)/20f);
            Patch(new Vector2(a,bottom+.135f),new Vector2(b,bottom+.135f),new Vector2(b,top),new Vector2(a,top));
        }
        foreach (int sign in new[] {-1,1})
        {
            Patch(new Vector2(sign*width*.82f,bottom+.045f),new Vector2(sign*width,bottom+.045f),
                new Vector2(sign*width,top),new Vector2(sign*width*.82f,bottom+.14f));
            Patch(new Vector2(sign*width*.38f,bottom+.105f),new Vector2(sign*width*.82f,bottom+.105f),
                new Vector2(sign*width*.82f,bottom+.147f),new Vector2(sign*width*.38f,bottom+.147f));
        }
        Panel(m,new[] {new Vector2(-width*.38f,bottom+.03f),new Vector2(width*.38f,bottom+.03f),
            new Vector2(width*.43f,bottom+.135f),new Vector2(-width*.43f,bottom+.135f)},Face,Vector3.back,1);
        Panel(m,new[] {new Vector2(-.055f,bottom+.047f),new Vector2(.055f,bottom+.047f),
            new Vector2(.07f,bottom+.078f),new Vector2(-.07f,bottom+.078f)},
            p=>Face(p)+Vector3.back*.004f,Vector3.back,3);
        BumperTransitions(m,surface,width,top,bottom,z,true);
        return m;
    }

    private static Mesh StripStockWing(Mesh source, StringBuilder report, out List<Bounds> inkCuts)
    {
        var p=source.vertices;
        var weld=new Dictionary<Vector3Int,int>();
        var ids=new int[p.Length];
        for (int i=0;i<p.Length;i++)
        {
            var key=Vector3Int.RoundToInt(p[i]*100000);
            if (!weld.TryGetValue(key,out int id)) weld[key]=id=weld.Count;
            ids[i]=id;
        }
        var parents=Enumerable.Range(0,weld.Count).ToArray();
        int Root(int i) { while (parents[i]!=i) {parents[i]=parents[parents[i]];i=parents[i];}return i; }
        var t=source.triangles;
        for (int i=0;i<t.Length;i+=3)
        {
            parents[Root(ids[t[i+1]])]=Root(ids[t[i]]);
            parents[Root(ids[t[i+2]])]=Root(ids[t[i]]);
        }
        var groups=new Dictionary<int,Bounds>();
        foreach (int v in t)
        {
            int id=Root(ids[v]);
            if (!groups.TryGetValue(id,out var b)) b=new Bounds(p[v],Vector3.zero);
            b.Encapsulate(p[v]); groups[id]=b;
        }
        var removed=new HashSet<int>(groups.Where(g=>g.Value.min.y>.44f && g.Value.max.z<-.80f &&
            g.Value.min.z<-.90f && (g.Value.max.y>.60f || g.Value.size.x<.11f)).Select(g=>g.Key));
        if (removed.Count==0) throw new InvalidOperationException("Could not identify the original Porsche spoiler.");
        inkCuts=removed.Select(id=> {var b=groups[id];b.Expand(.008f);return b;}).ToList();
        var mesh=Object.Instantiate(source);
        for (int s=0;s<source.subMeshCount;s++)
        {
            var input=source.GetTriangles(s);var kept=new List<int>();
            for (int i=0;i<input.Length;i+=3)
                if (!removed.Contains(Root(ids[input[i]])))
                    kept.AddRange(new[] {input[i],input[i+1],input[i+2]});
            mesh.SetTriangles(kept,s);
        }
        // The lower ducktail pedestal is welded into the coachwork island.
        // Collapse that excess height onto the descending engine deck instead
        // of cutting a hole through the rear quarters or retaining a second wing.
        var normals=mesh.normals;
        var coordinates=mesh.uv;
        var glazing=new HashSet<int>(mesh.subMeshCount>1 ? mesh.GetTriangles(1) : Array.Empty<int>());
        for (int i=0;i<p.Length;i++)
        {
            if (p[i].z<-.86f && p[i].y>.34f && !glazing.Contains(i))
                coordinates[i]=new Vector2(.31f+p[i].x*.015f,.68f);
            if (p[i].z>=-.90f) continue;
            float deck=Mathf.Max(.34f,.36f+(p[i].z+1.20f)*.47f);
            if (p[i].y<=deck) continue;
            p[i].y=deck;
            normals[i]=new Vector3(0,1,p[i].z< -1.2425f ? 0 : -.47f).normalized;
        }
        mesh.vertices=p; mesh.normals=normals; mesh.uv=coordinates; mesh.RecalculateBounds();
        inkCuts.Add(Limits(new Vector3(-.60f,.34f,-1.35f),new Vector3(.60f,.77f,-.90f)));
        report.AppendLine("- Removed "+removed.Count+" disconnected stock wing/mount islands from the derived shell; no doubled spoilers.");
        report.AppendLine("- Lower welded stock ducktail is reprofiled onto the descending engine deck; original cabin and rear lamps remain intact.");
        return mesh;
    }

    [MenuItem("Tools/Chasing Horizon/Porsche GT Widebody/Generate Complete Reference Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(KitFolder))
            throw new InvalidOperationException("A Porsche kit already exists; preserve the existing bake before rebuilding.");
        foreach (string folder in new[] {"Meshes","Parts","Materials","Previews"})
            Directory.CreateDirectory(KitFolder+"/"+folder);
        Directory.CreateDirectory("Assets/Resources/Garage");
        AssetDatabase.Refresh();
        var car=PrefabUtility.LoadPrefabContents(Source);
        Mesh original=null;
        try
        {
            car.name="Porsche GT Widebody - Inspection";
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var report=new StringBuilder("# Porsche 911 - Purple GT reference kit\n\n");
            var raw=PeugeotWidebodyAuthoring.VehicleMesh(car);
            original=StripStockWing(raw,report,out var wingInkCuts);
            Object.DestroyImmediate(raw);
            var surface=new CoupeSurface(original,.50f);
            var pivot=car.transform.Find("Car body");
            var body=pivot.Find("Body").GetComponent<MeshFilter>();
            const float width=.612f, bottom=.048f, frontZ=1.25f, rearZ=-1.32f;
            const float frontTop=.280f, rearTop=.263f, hoodRear=.36f, hoodFront=1.055f;
            var cuts=new List<Bounds> {
                Limits(new Vector3(-3,-3,.891f),new Vector3(3,frontTop,3)),
                Limits(new Vector3(-3,-3,-3),new Vector3(3,rearTop,-.895f)),
                Limits(new Vector3(-.30f,.27f,hoodRear),new Vector3(.30f,1,hoodFront))
            };
            var shell=FittedBody(original,cuts); shell.name="Porsche GT - fitted base shell";
            SaveMesh(shell,KitFolder,report);
            body.sharedMesh=shell;
            RetainOriginalInk(car,cuts.Concat(wingInkCuts).ToList(),KitFolder,report);
            var ink=body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
            StripDrivingComponents(car);

            var paint=PurplePaint(body.GetComponent<Renderer>().sharedMaterials[0]);
            var originalMaterials=body.GetComponent<Renderer>().sharedMaterials;
            originalMaterials[0]=paint; body.GetComponent<Renderer>().sharedMaterials=originalMaterials;
            const string art="Assets/UI/MainMenu/Countryside/Faceted/";
            var trim=AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            var alloy=AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat");
            var amber=Solid(trim,"Porsche GT Amber",new Color32(255,174,12,255));
            var stripe=Solid(trim,"Porsche GT Lavender Stripes",new Color32(190,161,209,255));
            var red=Solid(trim,"Porsche GT Red Hardware",new Color32(202,38,48,255));
            var materials=new[] {paint,trim,alloy,amber,stripe};
            var rearMaterials=new[] {paint,trim,alloy,red,stripe};
            var kit=new GameObject("Porsche Reference GT Kit");
            kit.transform.SetParent(pivot,false);
            var front=car.transform.Find("FR").localPosition;
            var rear=car.transform.Find("RR").localPosition;
            float radius=car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            foreach (int sign in new[] {-1,1})
            {
                string side=sign<0 ? "Left" : "Right";
                foreach (bool back in new[] {false,true})
                {
                    var axle=back ? rear : front;
                    string name="Porsche "+(back ? "Rear " : "Front ")+side+" Riveted Fender";
                    var mesh=SmoothFender(FenderPanel(surface,axle,radius,sign,back),name,axle,sign);
                    SaveMeshPart(mesh,name,kit.transform,materials,report);
                }
                SavePart(Skirt(surface,sign,rear.z+radius+.035f,front.z-radius-.035f,bottom),
                    "Porsche "+side+" Striped Side Skirt",KitFolder,kit.transform,materials,report);
                SavePart(Canards(sign,width,frontZ,bottom),"Porsche "+side+" Stacked Canards",
                    KitFolder,kit.transform,materials,report);
                SavePart(QuarterVents(surface,sign,rear,radius),"Porsche "+side+" Quarter Cooling Louvers",
                    KitFolder,kit.transform,materials,report);
            }
            SavePart(FrontBumper(surface,width,frontTop,bottom,frontZ),"Porsche GT Front Bumper",
                KitFolder,kit.transform,materials,report);
            SavePart(Splitter(width+.038f,frontZ,bottom),"Porsche GT Braced Front Splitter",
                KitFolder,kit.transform,materials,report);
            SavePart(Hood(original,surface,hoodRear,hoodFront),"Porsche GT Vented Hood",
                KitFolder,kit.transform,materials,report);
            SavePart(RearBumper(surface,.560f,rearTop,bottom,rearZ),"Porsche GT Rear Bumper and Red Rain Light",
                KitFolder,kit.transform,rearMaterials,report);
            // The ramp starts behind the rear tyre's clearance circle.
            var diffuser=new Model();
            diffuser.Prism(new[] {new Vector2(rearZ+.22f,bottom+.01f),new Vector2(rearZ-.012f,bottom+.074f),
                new Vector2(rearZ-.025f,bottom+.055f),new Vector2(rearZ+.22f,bottom-.006f)},
                Vector3.zero,Vector3.forward,Vector3.up,width*1.65f,1);
            for (int i=-2;i<=2;i++)
                diffuser.Prism(new[] {new Vector2(rearZ+.20f,bottom+.005f),new Vector2(rearZ-.014f,bottom+.069f),
                    new Vector2(rearZ-.035f,bottom-.018f),new Vector2(rearZ+.16f,bottom-.018f)},
                    new Vector3(i*.112f,0,0),Vector3.forward,Vector3.up,.009f,1);
            SaveMeshPart(ExhaustClearance(diffuser.Mesh("Porsche GT Five Fin Diffuser")),
                "Porsche GT Five Fin Diffuser",kit.transform,materials,report);
            SavePart(DualExhaust(),"Porsche GT Dual Rear Exhaust",KitFolder,kit.transform,materials,report);
            float deckZ=-1.08f,deckY=surface.TopBelow(.30f,deckZ,.70f);
            const float wingY=.72f;
            SavePart(Wing(width-.030f,deckZ,deckY,wingY,false,false),"Porsche GT Cambered Wing",
                KitFolder,kit.transform,materials,report);
            SavePart(Wing(width-.030f,deckZ,deckY,wingY,true,false,(x,z)=>surface.TopBelow(x,z,.70f)),
                "Porsche GT Open Truss Wing Stands",
                KitFolder,kit.transform,materials,report);
            SavePart(Wing(width-.030f,deckZ,deckY,wingY,false,true),"Porsche GT Striped Wing Endplates",
                KitFolder,kit.transform,materials,report);
            var hook=new Model();
            var hookCenter=new Vector3(-.19f,bottom+.115f,frontZ+.021f);
            hook.Tube(hookCenter-Vector3.forward*.012f,hookCenter+Vector3.forward*.012f,.026f,.017f,24,3);
            hook.Box(hookCenter+Vector3.up*.027f,new Vector3(.055f,.014f,.022f),3);
            SavePart(hook,"Porsche GT Red Tow Hook",KitFolder,kit.transform,rearMaterials,report);
            // Optional part supplied separately, as on the sheet; not installed on the smooth roof.
            var roof=new Model();
            float roofZ=-.10f,roofY=surface.Top(0,roofZ)+.010f;
            roof.Box(new Vector3(0,roofY,roofZ),new Vector3(.23f,.012f,.16f),1);
            for (int i=0;i<3;i++) roof.Box(new Vector3(0,roofY+.012f,roofZ-.055f+i*.05f),new Vector3(.21f,.016f,.014f));
            var optional=SavePart(roof,"Porsche GT Optional Roof Vent",KitFolder,kit.transform,materials,report);
            optional.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(optional);
            var stock=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            var offsets=new Vector3[4]; var scales=new Vector3[4];
            for (int i=0;i<Wheels.Length;i++)
            {
                var wheel=car.transform.Find(Wheels[i]); int sign=Wheels[i][1]=='L' ? -1 : 1;
                wheel.localScale=Vector3.Scale(wheel.localScale,new Vector3(1.13f,1,1));
                var b=wheel.GetComponent<Renderer>().bounds;
                float outer=sign>0 ? b.max.x : -b.min.x;
                float lip=surface.halfWidth+(Wheels[i][0]=='R' ? .112f : .098f);
                wheel.localPosition+=Vector3.right*sign*(lip-.013f-outer);
                var originalWheel=stock.transform.Find(Wheels[i]);
                offsets[i]=wheel.localPosition-originalWheel.localPosition;
                scales[i]=new Vector3(wheel.localScale.x/originalWheel.localScale.x,1,1);
            }
            ValidateFit(car,kit.transform,report,21);
            var kitPrefab=PrefabUtility.SaveAsPrefabAsset(kit,KitFolder+"/Porsche GT Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car,KitFolder+"/Porsche GT Widebody - Inspection.prefab");
            var definition=ScriptableObject.CreateInstance<PorscheBodyKitDefinition>();
            definition.body=shell; definition.bodyInk=ink; definition.coachwork=paint; definition.kitPrefab=kitPrefab;
            definition.wheelOffsets=offsets; definition.wheelScaleMultipliers=scales;
            definition.exhaustOutlets=DualOutlets();
            AssetDatabase.CreateAsset(definition,ResourcePath);
            RenderViews(car,KitFolder+"/Previews/Porsche GT",.40f);
            report.AppendLine("\n21 native modular parts (optional roof vent supplied but not fitted), including dual hollow rear exhaust tips with matching diffuser openings and afterfire outlets. Deep purple paint, riveted wide arches, amber indicators, three front ducts, braced splitter, two canards per side, central hood louvers and four pins, quarter cooling louvers, twin lavender skirt/wing stripes, red tow hook/rain light, five-fin diffuser, high cambered GT wing with open truss stands.\n\nGarage > Porsche 911 > Customize > Body Kit > GT Widebody. Factory restores stock. Existing paints remain available. Original wheels, complete glass and working rear lamps retained; collision, handling and source prefab are unchanged.");
            File.WriteAllText(KitFolder+"/README.md",report.ToString());
            File.WriteAllText("Library/PorscheArt.result","PASS: persistent modular art, mesh data, four tyre-cylinder clearances and road clearance.\n"+report);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        }
        finally { if (original) Object.DestroyImmediate(original); PrefabUtility.UnloadPrefabContents(car); }
    }

    private static void SaveMeshPart(Mesh mesh,string name,Transform parent,Material[] materials,StringBuilder report)
    {
        SaveMesh(mesh,KitFolder,report);
        var part=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        part.transform.SetParent(parent,false);
        part.GetComponent<MeshFilter>().sharedMesh=mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials=materials;
        var prefab=PrefabUtility.SaveAsPrefabAsset(part,KitFolder+"/Parts/"+name+".prefab");
        Object.DestroyImmediate(part); PrefabUtility.InstantiatePrefab(prefab,parent);
    }

    private static void StripDrivingComponents(GameObject car)
    {
        // Remove dependants first: Unity refuses to remove a required controller
        // (and its Rigidbody/Collider) while effects still depend on it.
        foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true).Where(c=>!(c is ArcadeCarController)))
            Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<ArcadeCarController>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
    }

    [MenuItem("Tools/Chasing Horizon/Porsche GT Widebody/Refresh Wing Foot Fit and Inspection")]
    public static void RefineSavedAssembly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Refine outside Play Mode.");
        var definition=AssetDatabase.LoadAssetAtPath<PorscheBodyKitDefinition>(ResourcePath);
        if (!definition) throw new InvalidOperationException("Bake the kit first.");
        var surface=new CoupeSurface(definition.body,.50f);
        const string name="Porsche GT Open Truss Wing Stands";
        var mesh=Wing(.582f,-1.08f,surface.TopBelow(.30f,-1.08f,.70f),.72f,true,false,
            (x,z)=>surface.TopBelow(x,z,.70f)).Mesh(name);
        ValidateMesh(mesh,new StringBuilder());
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/"+name+".asset");
        EditorUtility.CopySerialized(mesh,existing); existing.UploadMeshData(false); EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        var path=KitFolder+"/Porsche GT Widebody - Inspection.prefab";
        var car=PrefabUtility.LoadPrefabContents(path);
        try
        {
            StripDrivingComponents(car);
            PrefabUtility.SaveAsPrefabAsset(car,path);
            RenderViews(car,KitFolder+"/Previews/Porsche GT",.40f);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh(); ValidateSavedKit();
    }

    private static Material PurplePaint(Material stock)
    {
        var texture=new Texture2D(2,2);
        texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(stock.GetTexture("_BaseMap"))));
        var pixels=texture.GetPixels32();
        for (int y=texture.height/8;y<texture.height;y++)
            for (int x=0;x<texture.width;x++)
            {
                var p=pixels[y*texture.width+x];
                float shade=Mathf.InverseLerp(20,100,Mathf.Max(p.r,Mathf.Max(p.g,p.b)));
                pixels[y*texture.width+x]=Color.Lerp(new Color32(49,34,65,255),new Color32(91,67,112,255),shade);
            }
        texture.SetPixels32(pixels); texture.Apply();
        string path=KitFolder+"/Materials/Porsche GT Purple Palette.png";
        File.WriteAllBytes(path,texture.EncodeToPNG()); Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.wrapMode=TextureWrapMode.Clamp; importer.SaveAndReimport();
        var paint=new Material(stock) {name="Porsche GT Deep Purple Coachwork"};
        paint.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        paint.SetFloat("_OutlineWidth",.003f);
        AssetDatabase.CreateAsset(paint,KitFolder+"/Materials/"+paint.name+".mat");
        return paint;
    }

    [MenuItem("Tools/Chasing Horizon/Porsche GT Widebody/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var definition=AssetDatabase.LoadAssetAtPath<PorscheBodyKitDefinition>(ResourcePath);
        if (!definition || !definition.body || !definition.bodyInk || !definition.kitPrefab || !definition.coachwork ||
            definition.wheelOffsets.Length!=4 || definition.wheelScaleMultipliers.Length!=4 ||
            definition.exhaustOutlets==null || definition.exhaustOutlets.Length!=2)
            throw new InvalidOperationException("Incomplete Porsche garage definition.");
        var car=PrefabUtility.LoadPrefabContents(KitFolder+"/Porsche GT Widebody - Inspection.prefab");
        try
        {
            var kit=car.transform.Find("Car body/Porsche Reference GT Kit");
            var report=new StringBuilder();
            if (!kit || car.GetComponentsInChildren<MonoBehaviour>(true).Length!=0 ||
                car.GetComponentsInChildren<Collider>(true).Length!=0 ||
                car.GetComponentsInChildren<Rigidbody>(true).Length!=0)
                throw new InvalidOperationException("Inspection prefab must be visual only.");
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                ValidateMesh(f.sharedMesh,report);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)) ||
                    !AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Parts/"+f.name+".prefab") ||
                    f.GetComponent<Renderer>().sharedMaterials.Any(m=>!m || !m.shader || m.shader.name.Contains("Error")))
                    throw new InvalidOperationException("Missing persistent art: "+f.name);
            }
            ValidateFit(car,kit,report,21);
            if (kit.Find("Porsche GT Optional Roof Vent").gameObject.activeSelf)
                throw new InvalidOperationException("Optional roof vent should be supplied unfitted.");
            foreach (string view in new[] {"FrontQuarter","RearQuarter","Side","Front","Rear","Top"})
                if (!File.Exists(KitFolder+"/Previews/Porsche GT-"+view+".png"))
                    throw new InvalidOperationException("Missing inspection view: "+view);
            File.WriteAllText("Library/PorscheSavedArt.result","PASS: 21 persistent part prefabs; mesh data, materials, saved definition; four tyre clearances, road clearance and six previews.\n"+report);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    [MenuItem("Tools/Chasing Horizon/Porsche GT Widebody/Inspect Source")]
    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh mesh = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh = PeugeotWidebodyAuthoring.VehicleMesh(car);
            var report = new StringBuilder();
            foreach (var f in car.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = f.GetComponent<Renderer>().bounds;
                report.AppendLine(f.name + " " + b.min.ToString("F5") + " / " + b.max.ToString("F5"));
            }
            foreach (string name in Wheels) report.AppendLine(name + " pivot " + car.transform.Find(name).localPosition.ToString("F5"));
            var p = mesh.vertices;
            var weld = new Dictionary<Vector3Int, int>();
            var ids = new int[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                var key = Vector3Int.RoundToInt(p[i] * 100000);
                if (!weld.TryGetValue(key, out int id)) weld[key] = id = weld.Count;
                ids[i] = id;
            }
            var parents = Enumerable.Range(0, weld.Count).ToArray();
            int Root(int i) { while (parents[i] != i) { parents[i] = parents[parents[i]]; i = parents[i]; } return i; }
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                parents[Root(ids[triangles[i+1]])] = Root(ids[triangles[i]]);
                parents[Root(ids[triangles[i+2]])] = Root(ids[triangles[i]]);
            }
            var groups = new Dictionary<int, (Bounds b, int faces)>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int id = Root(ids[triangles[i]]);
                if (!groups.TryGetValue(id, out var g)) g = (new Bounds(p[triangles[i]], Vector3.zero), 0);
                for (int j = 0; j < 3; j++) g.b.Encapsulate(p[triangles[i+j]]);
                g.faces++; groups[id] = g;
            }
            foreach (var g in groups.OrderByDescending(g => g.Value.faces))
                report.AppendLine($"island {g.Key}: {g.Value.faces} faces {g.Value.b.min:F5} / {g.Value.b.max:F5}");
            File.WriteAllText("Library/PorscheSource.txt", report.ToString());
            RenderViews(car, "Library/PorscheSource", .4f);
        }
        finally { if (mesh) Object.DestroyImmediate(mesh); PrefabUtility.UnloadPrefabContents(car); }
    }
}
