using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Evo = LancerEvoWidebodyAuthoring;
using Object = UnityEngine.Object;

public static class LancerEvoDragSpecAuthoring
{
    private const string Output = "Assets/3D Models/Cars/Lancer Evo Drag Spec";
    private const string Folder = Output + "/Reference Kit";
    private const string Resource = "Assets/Resources/Garage/LancerEvoDragSpec.asset";
    private const string Name = "Lancer Evo Drag Spec";
    private const string HoodName = "Graphite Ram Air Hood";
    private const int Black = 1, Alloy = 2, Graphite = 3, Highlight = 4;
    private static readonly int[] Sides = { -1, 1 };
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };

    // The factory left mount already mirrors local +X. Revolve one profile for
    // both sides, from the inboard bead across the slick to the recessed hub.
    private static Mesh Slick(float radius)
    {
        var m = new Model();
        const int rubber = 0;
        const int segments = 48;
        var profile = new (float x, float r, int finish)[] {
            (-.121f,.60f,Black), (-.126f,.72f,rubber), (-.129f,.85f,rubber),
            (-.126f,.925f,rubber), (-.117f,.976f,rubber), (-.099f,.997f,rubber),
            (-.075f,1,rubber), (.075f,1,rubber), (.099f,.997f,rubber),
            (.114f,.982f,rubber), (.122f,.954f,rubber), (.127f,.912f,rubber),
            (.128f,.873f,rubber), (.129f,.859f,rubber), (.128f,.849f,rubber),
            (.127f,.776f,rubber), (.123f,.704f,rubber), (.119f,.679f,rubber),
            (.118f,.666f,Black), (.122f,.658f,Alloy), (.123f,.630f,Alloy),
            (.120f,.617f,Alloy), (.116f,.608f,Alloy), (.115f,.596f,Alloy),
            (.108f,.582f,Alloy), (.066f,.552f,Alloy), (.049f,.521f,Alloy),
            (.038f,.462f,Alloy), (.033f,.382f,Alloy), (.035f,.351f,Alloy),
            (.031f,.338f,Alloy), (.020f,.328f,Black), (.016f,.302f,Black),
            (.016f,.194f,Black), (.025f,.181f,Alloy), (-.113f,.151f,Black),
            (-.121f,.60f,Black)
        };
        Vector3 Radial(int i)
        {
            float a = i % segments * 2 * Mathf.PI / segments;
            return new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
        }
        for (int j = 1; j < profile.Length; j++)
        {
            var a = profile[j-1]; var b = profile[j];
            for (int i = 0; i < segments; i++)
            {
                var u = Radial(i); var v = Radial(i+1);
                var normal = Vector3.right * ((a.r-b.r)*radius) + (u+v).normalized * (b.x-a.x);
                m.Quad(Vector3.right*a.x+u*(radius*a.r), Vector3.right*b.x+u*(radius*b.r),
                    Vector3.right*b.x+v*(radius*b.r), Vector3.right*a.x+v*(radius*a.r), normal, b.finish);
            }
        }
        m.Tube(Vector3.left*.115f, Vector3.right*.028f, radius*.185f, 0, 32, Alloy);
        m.Tube(Vector3.right*.028f, Vector3.right*.031f, radius*.061f, 0, 20, Black);
        for (int i = 6; i < segments; i += 12)
        {
            var p = Vector3.right*.028f + Radial(i) * (radius*.122f);
            m.Tube(p-Vector3.right*.001f, p+Vector3.right*.002f, .0075f, 0, 12, Black);
            m.Tube(p+Vector3.right*.002f, p+Vector3.right*.005f, .0045f, 0, 6, Alloy);
        }
        var mesh = m.Mesh("Wide Slick - Four Lug Deep Dish");
        mesh.subMeshCount = 3;
        // Map the brushed barrel strip on the front rim's AO atlas around the
        // dish. The rolled lip catches the light; occlusion grows towards the hub.
        var points = mesh.vertices;
        var uv = mesh.uv;
        foreach (int i in mesh.GetTriangles(Alloy))
        {
            var p = points[i];
            float r = new Vector2(p.y,p.z).magnitude/radius;
            float depth = Mathf.InverseLerp(.119f,.030f,p.x);
            float u = r < .20f ? .076f+p.z*.28f : Mathf.Lerp(.022f,.10f,depth*depth);
            uv[i] = new Vector2(u,.45f+p.y*2.5f);
        }
        mesh.uv = uv;
        mesh.RecalculateTangents();
        return mesh;
    }

    // Peel the actual Evo bonnet along its stamped edges, including the sloped
    // nose above the grille. These are the welded panel stations in millimetres
    // (half-width, longitudinal position); the windshield is a separate submesh.
    private static Model Hood(Mesh fit, CoupeSurface surface, Model nose)
    {
        var panel = new HashSet<(int, int)> {
            (0,738),(118,733),(243,714),(356,674),(429,608),(457,660),
            (0,858),(135,853),(267,834),(443,789),
            (0,977),(135,971),(264,953),(411,918),
            (0,1087),(121,1082),(242,1069),(363,1047),
            (0,1179),(106,1174),(209,1162),(312,1147),
            (0,1261),(82,1259),(164,1255),(245,1248),
            (0,1311),(61,1310),(122,1308),(183,1307),(300,1243),(440,1131),
            (457,1013),(466,896),(468,778),(203,1306),(260,1259)
        };
        var lenses = new HashSet<(int,int)> {
            (267,1259),(301,1246),(371,1190),(406,1162),(441,1134),(480,1059),(486,1035),
            (290,1251),(316,1236),(381,1197),(406,1181),(450,1131),(482,1093),(494,1080)
        };
        (int, int) Station(Vector3 p) => (Mathf.RoundToInt(Mathf.Abs(p.x)*1000),Mathf.RoundToInt(p.z*1000));
        bool OnPanel(Vector3 p) => (p.y > .365f || Station(p) == (203,1306)) && panel.Contains(Station(p));
        var m = new Model();
        var points = fit.vertices; var triangles = fit.GetTriangles(0);
        var kept = new List<int>();
        var skin = new List<Vector3>();
        var index = new Dictionary<Vector3Int,int>();
        var hoodFaces = new List<int>();
        int Vertex(Vector3 p)
        {
            var key = Vector3Int.RoundToInt(p*100000);
            if (index.TryGetValue(key,out int id)) return id;
            index.Add(key,skin.Count);
            skin.Add(p);
            return skin.Count-1;
        }
        int glass = 0;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var a = points[triangles[i]]; var b = points[triangles[i+1]]; var c = points[triangles[i+2]];
            if (OnPanel(a) && OnPanel(b) && OnPanel(c))
            {
                hoodFaces.Add(Vertex(a)); hoodFaces.Add(Vertex(b)); hoodFaces.Add(Vertex(c));
            }
            else if (lenses.Contains(Station(a)) && lenses.Contains(Station(b)) && lenses.Contains(Station(c)))
            {
                nose.Triangle(a,b,c,Vector3.forward,Black);
                glass++;
            }
            else { kept.Add(triangles[i]); kept.Add(triangles[i+1]); kept.Add(triangles[i+2]); }
        }
        if (hoodFaces.Count != 100*3 || glass != 24)
            throw new InvalidOperationException($"Unexpected Evo hood/lamp topology: {hoodFaces.Count/3}/{glass} faces.");
        fit.SetTriangles(kept,0);
        Bonnet(m,skin,hoodFaces);

        // Rolled scoop rim, radiused shoulders and a deep, divided inlet.
        Vector3 Section(int i, float z, float width, float height)
        {
            float[] xs = { 1, .924f, .868f, .766f, 0 };
            float[] ys = { 0, .73f, .885f, .972f, 1 };
            float baseY = surface.Top(0,z);
            return new Vector3(width*xs[i], Mathf.Lerp(baseY-.012f,height,ys[i]), z);
        }
        foreach (int sign in Sides)
        {
            Vector3 S(int i, int row)
            {
                var p = row switch {
                    0 => Section(i,.761f,.132f,.542f),
                    1 => Section(i,.814f,.161f,.589f),
                    2 => Section(i,.887f,.173f,.606f),
                    3 => Section(i,1.054f,.174f,.603f),
                    4 => Section(i,1.065f,.168f,.598f),
                    5 => Section(i,1.065f,.155f,.585f),
                    _ => Section(i,.945f,.143f,.575f)
                };
                p.x *= sign;
                return p;
            }
            for (int row = 0; row < 6; row++)
                for (int i = 0; i < 4; i++)
                {
                    var n = new Vector3(sign*(4-i),i+1,0);
                    if (row == 4) n = Vector3.forward;
                    if (row == 5) n = -n;
                    int finish = row >= 4 ? Black : row == 3 || i == 2 ? Alloy : Graphite;
                    m.Quad(S(i,row),S(i+1,row),S(i+1,row+1),S(i,row+1),n,finish);
                }
            for (int i = 0; i < 4; i++)
                m.Triangle(S(i,6),S(i+1,6),new Vector3(0,.492f,.945f),Vector3.forward,Black);
            m.Triangle(S(0,6),new Vector3(0,.492f,.945f),new Vector3(0,.482f,.945f),Vector3.forward,Black);
            float x = sign*.251f, z = 1.108f;
            var pin = new Vector3(x,surface.Top(x,z)+.010f,z);
            var axis = new Vector3(.08f*sign,1,.33f).normalized;
            m.Tube(pin-axis*.006f,pin+axis*.004f,.023f,0,20,Black);
            m.Tube(pin+axis*.003f,pin+axis*.006f,.018f,0,20,Highlight);
            m.Tube(pin+axis*.006f,pin+axis*.009f,.007f,0,12,Black);
            m.Tube(pin+axis*.01f-Vector3.right*.01f,pin+axis*.01f+Vector3.right*.01f,.002f,0,8,Highlight);
            m.Box(new Vector3(sign*.052f,.538f,1.006f),new Vector3(.006f,.096f,.105f),Graphite);
        }
        m.Prism(new Vector2[] { new(.941f,.505f),new(1.07f,.48f),new(1.07f,.495f),new(.941f,.52f) },
            Vector3.zero,Vector3.forward,Vector3.up,.313f,Black);
        return m;
    }

    private static void Bonnet(Model m, List<Vector3> skin, List<int> faces)
    {
        // Lift the pressing off the fixed fenders, roll its edge into a dark
        // shut line and share normals across the original triangulated skin.
        var border = new HashSet<(int,int)>();
        for (int i = 0; i < faces.Count; i += 3)
            for (int j = 0; j < 3; j++)
            {
                int a = faces[i+j], b = faces[i+(j+1)%3];
                if (!border.Remove((b,a))) border.Add((a,b));
            }
        var crown = skin.Select(p => {
            float ridge = Mathf.Clamp01(1-Mathf.Abs(Mathf.Abs(p.x)-.251f)/.12f);
            float lift = .006f + .009f*ridge*Mathf.InverseLerp(1.24f,1.05f,p.z)*Mathf.InverseLerp(.74f,.86f,p.z);
            return p + Vector3.up*lift;
        }).ToArray();
        Vector3 Bevel(int i)
        {
            var p = skin[i];
            return p + new Vector3(p.x*.009f,.002f,(p.z-1)*.014f);
        }
        foreach (var (a,b) in border)
        {
            var n = Vector3.Cross(skin[b]-skin[a],Vector3.up);
            m.Quad(skin[a]-Vector3.up*.003f,skin[b]-Vector3.up*.003f,Bevel(b),Bevel(a),n,Black);
            m.Quad(Bevel(a),Bevel(b),crown[b],crown[a],n+Vector3.up,Graphite);
        }
        var panel = new Mesh { vertices = crown, triangles = faces.ToArray() };
        panel.uv = crown.Select(p => new Vector2(p.x+.5f,p.z-.5f)).ToArray();
        panel.RecalculateNormals();
        m.AppendMesh(panel,Graphite);
        Object.DestroyImmediate(panel);
    }

    private static void ShadeHood(Mesh mesh)
    {
        // Anchor the soft scoop shadow and the two stamped shoulder highlights
        // to the panel itself, so the shading travels with the opening hood.
        var points = mesh.vertices;
        var colors = mesh.colors;
        foreach (int i in mesh.GetTriangles(Graphite))
        {
            var p = points[i];
            float x = Mathf.Abs(p.x);
            float shoulder = Mathf.Lerp(.40f,.225f,Mathf.InverseLerp(.93f,1.25f,p.z));
            float form = Mathf.Clamp01(1-Mathf.Abs(x-shoulder)/.085f);
            float shadow = Mathf.InverseLerp(.30f,.14f,x)*Mathf.InverseLerp(1.21f,1.07f,p.z);
            float value = .83f + .88f*form - .51f*shadow;
            if (p.y > .55f) value = Mathf.Lerp(.52f,1.34f,Mathf.InverseLerp(.55f,.605f,p.y));
            colors[i] = new Color(value,value,value,1);
        }
        mesh.colors = colors;
        EditorUtility.SetDirty(mesh);
    }

    private static Model FrontBumper(CoupeSurface surface)
    {
        var m = new Model();
        // Each opening shares its perimeter with the surrounding painted skin.
        // A wider lower mouth leaves room for the two splitter stays.
        float[] low = { 0,.352f,.423f,.565f,.651f };
        float[] high = { 0,.263f,.355f,.532f,.634f };
        float[] y = { .009f,.032f,.048f,.202f,.226f,.265f,.30f };
        float[] z = { 1.395f,1.405f,1.373f,1.357f,1.383f,1.375f,1.32f };
        foreach (int sign in Sides)
        {
            Vector2[] seam = { new(0,1.32f),new(.236f,1.315f),new(.377f,1.251f),
                new(.493f,1.17f),new(.547f,1.04f) };
            Vector3 P(int col, int row)
            {
                float x = row < 3 ? low[col] : high[col];
                if (col == 1 && row == 3) x += .022f;
                float depth = z[row] - Mathf.Max(0,x-.263f)*.40f - (col == 4 ? .075f : 0);
                if (col == 1 && row < 4) depth -= .015f;
                if (col == 2 && row == 3) depth += .013f;
                if (row == 6)
                {
                    x = seam[col].x;
                    depth = seam[col].y;
                }
                return new Vector3(sign*x,y[row],depth);
            }
            for (int col = 0; col < 4; col++)
            {
                var top = P(col,6); var next = P(col+1,6);
                m.Quad(top,next,next+Vector3.back*.06f,top+Vector3.back*.06f,Vector3.up);
                for (int row = 0; row < 6; row++)
                {
                    if (col == 0 && row < 4 || col == 2 && row == 2) continue;
                    var a = P(col,row); var b = P(col+1,row);
                    var c = P(col+1,row+1); var d = P(col,row+1);
                    // The upper fold transitions from the wide ducts to the
                    // narrower, swept headlamp seam; shade its facets separately.
                    m.Triangle(a,b,c,Vector3.forward);
                    m.Triangle(a,c,d,Vector3.forward);
                }
            }
            // Rolled leading edges, shadowed returns, and a recessed vane.
            var rim = new[] { P(2,2), P(3,2), P(3,3), P(2,3) };
            var center = rim.Aggregate(Vector3.zero,(a,b) => a+b)*.25f;
            var lip = rim.Select(p => Vector3.Lerp(p,center,.09f)+Vector3.back*.011f).ToArray();
            var inner = rim.Select(p => Vector3.Lerp(p,center,.24f)+Vector3.back*.072f).ToArray();
            for (int i = 0; i < 4; i++)
            {
                int j = (i+1)%4;
                var n = center-(rim[i]+rim[j])*.5f;
                m.Quad(rim[i],rim[j],lip[j],lip[i],n+Vector3.forward*.15f,i == 2 ? Black : 0);
                m.Quad(lip[i],lip[j],inner[j],inner[i],n,i == 3 ? Graphite : Black);
            }
            m.Quad(inner[0],inner[1],inner[2],inner[3],Vector3.forward,Black);
            var left = Vector3.Lerp(lip[0],lip[3],.68f);
            var right = Vector3.Lerp(lip[1],lip[2],.68f);
            var edge = new Vector3(0,.009f,-.034f);
            m.Quad(left,right,right+edge,left+edge,Vector3.up,Graphite);
            m.Quad(left,right,right+Vector3.down*.005f,left+Vector3.down*.005f,Vector3.forward,Black);
            // Center opening: black returns and radiator end tanks.
            Vector3 Back(Vector3 p) => new Vector3(p.x,p.y,1.251f);
            for (int i = 0; i < 4; i++)
            {
                var a = P(1,i); var b = P(1,i+1);
                m.Quad(a,b,Back(b),Back(a),Vector3.left*sign,Black);
            }
            m.Quad(P(0,4),P(1,4),Back(P(1,4)),Back(P(0,4)),Vector3.down,Black);
            var reveal = new Vector3(0,-.009f,-.017f);
            m.Quad(P(0,4),P(1,4),P(1,4)+reveal,P(0,4)+reveal,Vector3.forward,Graphite);
            m.Box(new Vector3(sign*.243f,.118f,1.294f),new Vector3(.036f,.196f,.06f),Black);
            m.Box(new Vector3(sign*.222f,.118f,1.308f),new Vector3(.012f,.19f,.024f),Graphite);
            // Black upper grille follows the sweep between the lamp housings.
            var bottom = new Vector3(sign*.224f,.301f,1.31f);
            var topCorner = new Vector3(sign*.193f,.357f,1.311f);
            var topCenter = new Vector3(0,.364f,1.316f);
            var bottomCenter = new Vector3(0,.301f,1.317f);
            m.Quad(bottomCenter,bottom,topCorner,topCenter,Vector3.forward,Black);
            var blade = new Vector3(0,.009f,-.005f);
            var ledge = new Vector3(0,.008f,.009f);
            m.Quad(bottomCenter+ledge,bottom+ledge,bottom+ledge+blade,bottomCenter+ledge+blade,
                Vector3.forward,Graphite);
            for (int row = 0; row < 6; row++)
            {
                var a = P(4,row); var b = P(4,row+1);
                Vector3 Tail(Vector3 p) => new Vector3(sign*.625f,p.y,1.004f);
                m.Quad(a,b,Tail(b),Tail(a),Vector3.right*sign);
                m.Quad(Tail(a),Tail(b),Tail(b)+Vector3.left*sign*.13f,Tail(a)+Vector3.left*sign*.13f,Vector3.back,Black);
            }
            // Smoked housings and three white running-light fingers on the
            // slanted factory lenses. Project the strips onto the real glass.
            Vector3 Lens(float u, float v, float lift)
            {
                float x = Mathf.Lerp(.293f,.461f,u)+v*.005f;
                float h = Mathf.Lerp(.337f,.346f,u)+v*Mathf.Lerp(.032f,.061f,u);
                if (!surface.Ray(new Vector3(sign*x,h,1.5f),Vector3.back,out var hit))
                    throw new InvalidOperationException("Missing Evo headlamp.");
                return hit+Vector3.forward*lift;
            }
            for (int i = 0; i < 24; i++)
            {
                float a = i/24f, b = (i+1)/24f;
                float top = i < 2 || i == 10 || i == 11 || i >= 20 ? .83f : .39f;
                m.Quad(Lens(a,.11f,.007f),Lens(b,.11f,.007f),Lens(b,top,.007f),Lens(a,top,.007f),
                    Vector3.forward,Highlight);
            }
            // Straighten the lower bezel across the stock lens's stepped edge.
            Vector3[] bezel = { new(.290f,.333f,1.251f),new(.316f,.335f,1.236f),
                new(.381f,.340f,1.197f),new(.406f,.329f,1.181f),new(.450f,.335f,1.131f),new(.482f,.34f,1.093f) };
            Vector3 Trim(int i, bool top)
            {
                var p = bezel[i];
                return new Vector3(sign*p.x,top ? p.y+.004f : .324f+.06f*(p.x-.29f),p.z+.005f);
            }
            for (int i = 0; i < bezel.Length-1; i++)
                m.Quad(Trim(i,false),Trim(i+1,false),Trim(i+1,true),Trim(i,true),Vector3.forward,Black);
        }
        m.Box(new Vector3(0,.118f,1.239f),new Vector3(.71f,.232f,.026f),Black);
        m.Box(new Vector3(0,.118f,1.278f),new Vector3(.442f,.184f,.042f),Graphite);
        for (int i = 0; i < 9; i++)
        {
            float h = .039f+i*.0195f;
            m.Box(new Vector3(0,h,1.305f),new Vector3(.432f,.012f,.023f),Alloy);
            m.Box(new Vector3(0,h+.005f,1.317f),new Vector3(.43f,.002f,.002f),Highlight);
        }
        return m;
    }

    private static Model Splitter()
    {
        var m = new Model();
        Vector2[] outline = { new(0,1.51f),new(.336f,1.493f),new(.576f,1.397f),
            new(.689f,1.287f),new(.692f,1.061f),new(.657f,.986f) };
        var path = outline.Skip(1).Reverse().Select(p => new Vector2(-p.x,p.y)).Concat(outline).ToArray();
        m.Prism(path,Vector3.up*-.006f,Vector3.right,Vector3.forward,.026f,Black);
        var deck = path.Select(p => new Vector2(p.x*.986f,p.y-.01f)).ToArray();
        m.Prism(deck,Vector3.up*.008f,Vector3.right,Vector3.forward,.006f,Graphite);
        Vector3 Edge(int i, float t)
        {
            var p = Vector2.Lerp(path[i],deck[i],t);
            return new Vector3(p.x,.007f+t*.004f,p.y);
        }
        for (int i = 0; i < path.Length-1; i++)
        {
            m.Quad(Edge(i,0),Edge(i+1,0),Edge(i+1,.7f),Edge(i,.7f),Vector3.up,Black);
            m.Quad(Edge(i,.7f),Edge(i+1,.7f),Edge(i+1,1),Edge(i,1),Vector3.up,Alloy);
        }
        foreach (int sign in Sides)
        {
            var a = new Vector3(sign*.255f,.117f,1.326f);
            var b = new Vector3(sign*.274f,.016f,1.464f);
            m.Tube(a+Vector3.back*.008f,a+Vector3.forward*.008f,.017f,0,12,Graphite);
            m.Tube(a,b,.007f,0,10,Alloy);
            m.Tube(a,Vector3.Lerp(a,b,.20f),.009f,0,10,Black);
            m.Tube(Vector3.Lerp(a,b,.82f),b,.009f,0,10,Black);
            m.Tube(b-Vector3.up*.006f,b+Vector3.up*.003f,.016f,0,12,Graphite);
            m.Prism(new Vector2[] { new(.995f,.01f),new(1.02f,.064f),new(1.12f,.047f),new(1.24f,.01f) },
                Vector3.right*sign*.677f,Vector3.forward,Vector3.up,.014f,Graphite);
        }
        return m;
    }

    private static Model Skirt(int sign)
    {
        var m = new Model();
        Vector2[] profile = { new(.487f,.118f),new(.579f,.105f),new(.63f,.072f),
            new(.65f,.024f),new(.649f,.012f),new(.487f,.012f) };
        m.Prism(profile,Vector3.back*.03f,Vector3.right*sign,Vector3.up,1.13f);
        m.Box(new Vector3(sign*.611f,.003f,-.03f),new Vector3(.16f,.025f,1.125f),Black);
        m.Box(new Vector3(sign*.691f,.009f,-.03f),new Vector3(.006f,.01f,1.106f),Graphite);
        foreach (int end in Sides)
        {
            Vector2[] fin = { new(.293f,.012f),new(.34f,.063f),new(.505f,.07f),new(.557f,.012f) };
            m.Prism(fin,new Vector3(sign*.655f,0,-.03f),Vector3.forward*end,Vector3.up,.037f,Black);
        }
        m.Prism(new Vector2[] { new(.432f,.24f),new(.426f,.407f),new(.568f,.389f),new(.49f,.34f) },
            Vector3.right*sign*.572f,Vector3.forward,Vector3.up,.025f,Black);
        return m;
    }

    private static Model RearApron()
    {
        var m = new Model();
        foreach (int sign in Sides)
        {
            Vector2[] path = { new(0,-1.386f),new(.16f,-1.378f),new(.315f,-1.346f),
                new(.466f,-1.282f),new(.492f,-1.27f),new(.566f,-1.062f) };
            Vector3 P(int i, int j)
            {
                float flare = Mathf.InverseLerp(.32f,.56f,path[i].x);
                var top = new Vector3(sign*path[i].x,.31f,path[i].y);
                var offset = new Vector3(sign*flare*.113f,0,-.057f*(1-flare));
                return j switch {
                    0 => top,
                    1 => top+offset*.35f+Vector3.down*.03f,
                    2 => top+offset*.78f+Vector3.down*.122f,
                    3 => top+offset+Vector3.down*.14f,
                    4 => top+offset*.98f+Vector3.down*.249f,
                    _ => top+offset+Vector3.down*.27f
                };
            }
            for (int i = 0; i < path.Length-1; i++)
            {
                var n = Vector3.back+Vector3.right*sign;
                var top = P(i,0); var next = P(i+1,0);
                m.Quad(top,next,next+Vector3.forward*.055f,top+Vector3.forward*.055f,Vector3.up);
                for (int j = 0; j < 5; j++)
                    m.Quad(P(i,j),P(i+1,j),P(i+1,j+1),P(i,j+1),n,j < 3 || i >= 4 ? 0 : Black);
                var a = P(i,5); var b = P(i+1,5);
                m.Quad(a,b,new Vector3(b.x,.037f,-1.06f),new Vector3(a.x,.037f,-1.06f),Vector3.down,Black);
            }
            var tip = new Vector3(sign*.396f,.116f,-1.44f);
            m.Tube(tip+Vector3.forward*.104f,tip,.047f,.039f,24,Alloy);
            m.Tube(tip+Vector3.forward*.055f,tip+Vector3.forward*.051f,.04f,0,24,Black);
            m.Box(new Vector3(sign*.524f,.047f,-1.208f),new Vector3(.188f,.03f,.288f),Graphite);
        }
        return m;
    }

    private static Model WheelieBars(float road)
    {
        var m = new Model();
        float y = road+.068f;
        foreach (int sign in Sides)
        {
            var hub = new Vector3(sign*.219f,y,-1.974f);
            var axle = Vector3.right*sign;
            var upper = new Vector3(sign*.247f,.163f,-1.403f);
            var lower = new Vector3(sign*.245f,.063f,-1.383f);
            var fork = hub-axle*.036f;
            m.Box(new Vector3(sign*.247f,.108f,-1.425f),new Vector3(.077f,.138f,.057f),Graphite);
            m.Tube(upper,fork,.014f,0,12,Black);
            m.Tube(lower,fork,.013f,0,12,Black);
            m.Tube(Vector3.Scale(lower,new Vector3(-1,1,1)),fork,.009f,0,10,Graphite);
            m.Tube(Vector3.Lerp(upper,fork,.17f),Vector3.Lerp(upper,fork,.28f),.016f,0,12,Alloy);
            m.Tube(hub-axle*.023f,hub+axle*.023f,.051f,0,24,Black);
            m.Tube(hub-axle*.025f,hub+axle*.025f,.033f,0,24,Graphite);
            m.Tube(fork-axle*.012f,hub+axle*.027f,.019f,0,16,Alloy);
            m.Tube(hub+axle*.027f,hub+axle*.032f,.009f,0,8,Black);
        }
        m.Tube(new Vector3(-.185f,y,-1.974f),new Vector3(.185f,y,-1.974f),.012f,0,12,Black);
        return m;
    }

    private static Model Spoiler(CoupeSurface surface)
    {
        var m = new Model();
        foreach (int sign in Sides)
        {
            float h = surface.Top(sign*.361f,-1.229f);
            m.Prism(new Vector2[] { new(-1.176f,h-.012f),new(-1.232f,.67f),new(-1.337f,.677f),
                new(-1.278f,h-.025f) },Vector3.right*sign*.361f,Vector3.forward,Vector3.up,.037f,Black);
            m.Prism(new Vector2[] { new(-1.216f,.659f),new(-1.398f,.682f),new(-1.412f,.616f),new(-1.322f,.605f) },
                Vector3.right*sign*.535f,Vector3.forward,Vector3.up,.016f,Black);
        }
        m.Prism(new Vector2[] { new(-1.202f,.663f),new(-1.231f,.678f),new(-1.389f,.686f),
            new(-1.395f,.671f),new(-1.242f,.649f) },Vector3.zero,Vector3.forward,Vector3.up,1.07f,Graphite);
        return m;
    }

    private static Material Finish(Material template, string name, Color color, CarFinish finish = CarFinish.Automatic)
    {
        var material = GarageAuthoring.PartMaterial(template, name, finish);
        material.SetTexture("_BaseMap",null);
        material.SetColor("_BaseColor",color);
        material.SetFloat("_OutlineWidth",.0015f);
        AssetDatabase.CreateAsset(material,Output+"/"+name+".mat");
        return material;
    }

    [MenuItem("Tools/Chasing Horizon/Lancer Evo Drag Spec/Generate and Connect Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Directory.Exists(Output) || File.Exists(Resource) ||
            File.Exists("Assets/Resources/Garage/Engines/LancerEvo-2.asset"))
            throw new InvalidOperationException("Generate only outside Play mode with no existing Evo Drag Spec assets.");
        foreach (string dir in new[] { "Meshes","Parts","Previews" }) Directory.CreateDirectory(Folder+"/"+dir);
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Evo.Source);
        var report = new StringBuilder("# Lancer Evo — Drag Spec\n\nGarage > Lancer Evo > Customize > Body Kit > Drag Spec\n\n");
        Mesh original = null, fit = null;
        try
        {
            car.name = Name+" - Inspection";
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            original = Evo.VehicleMesh(car);
            fit = Evo.StripStockAero(original,report);
            var surface = new CoupeSurface(fit,.58f);
            var nose = FrontBumper(surface);
            var hood = Hood(fit,surface,nose);
            var cuts = new List<Bounds> {
                Limits(new Vector3(-2,-1,1.04f),new Vector3(2,.30f,2)),
                Limits(new Vector3(-2,-1,-2),new Vector3(2,.31f,-1.06f))
            };
            var shell = CutShell(fit,cuts);
            shell.name = "Evo Drag Shell";
            // Keep the inspection and runtime bodies in the imported Body frame.
            var matrix = body.transform.worldToLocalMatrix*car.transform.localToWorldMatrix;
            ValidateMesh(shell,report);
            shell.vertices = shell.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            shell.normals = shell.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
            shell.RecalculateBounds(); shell.RecalculateTangents();
            AssetDatabase.CreateAsset(shell,Folder+"/Meshes/"+shell.name+".asset");
            body.sharedMesh = shell;
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            var tire = car.transform.Find("RR").GetComponent<Renderer>().bounds;
            float radius = tire.extents.y;
            cuts.Add(Limits(new Vector3(-1,.57f,-1.6f),new Vector3(1,1,-.95f)));
            cuts.Add(Limits(new Vector3(-.35f,.436f,.75f),new Vector3(.35f,.56f,1.142f)));
            cuts.Add(Limits(new Vector3(-1,-1,-.61f),new Vector3(1,.055f,.56f)));
            foreach (float z in new[] { front.z,rear.z })
                foreach (int sign in Sides)
                    cuts.Add(Limits(new Vector3(sign < 0 ? -1 : .46f,-.05f,z-radius-.13f),
                        new Vector3(sign < 0 ? -.46f : 1,.49f,z+radius+.13f)));
            Evo.RetainBodyInk(car,cuts,report,Folder);
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>();
            Evo.MakeVisualOnly(car);
            var paint = body.GetComponent<Renderer>().sharedMaterials[0];
            var rubber = car.transform.Find("FR").GetComponent<Renderer>().sharedMaterial;
            var alloy = car.transform.Find("FR/RIM_RR").GetComponent<Renderer>().sharedMaterial;
            var materials = new[] { paint,
                Finish(rubber,"Drag Black",new Color32(14,16,21,255)),
                Finish(rubber,"Machined Silver",new Color32(144,152,158,255),CarFinish.Alloy),
                Finish(rubber,"Carbon Graphite",new Color32(59,65,74,255),CarFinish.Satin),
                Finish(rubber,"Ice White",new Color32(252,249,246,255)) };
            var hoodMaterials = (Material[])materials.Clone();
            hoodMaterials[Graphite] = Finish(paint,"Satin Black",new Color32(32,35,42,255),CarFinish.Satin);
            hoodMaterials[Graphite].SetFloat("_VertexTint",1);
            EditorUtility.SetDirty(hoodMaterials[Graphite]);
            hoodMaterials[Alloy] = materials[Graphite];
            var definition = ScriptableObject.CreateInstance<LancerEvoBodyKitDefinition>();
            definition.body = shell; definition.bodyInk = ink.sharedMesh;
            definition.rearSlick = Slick(radius);
            SaveMesh(definition.rearSlick,Folder,report);
            definition.rearSlickMaterials = new[] { rubber, materials[Black], alloy };
            definition.wheelOffsets = new Vector3[4];
            definition.wheelScaleMultipliers = Enumerable.Repeat(Vector3.one,4).ToArray();
            for (int i = 0; i < WheelNames.Length; i++)
            {
                var wheel = car.transform.Find(WheelNames[i]);
                var renderer = wheel.GetComponent<MeshRenderer>();
                if (i >= 2)
                {
                    wheel.GetComponent<MeshFilter>().sharedMesh = definition.rearSlick;
                    renderer.sharedMaterials = definition.rearSlickMaterials;
                    wheel.Find("RIM_RR").gameObject.SetActive(false);
                }
                float sign = Mathf.Sign(wheel.localPosition.x);
                float outer = Mathf.Abs(renderer.bounds.center.x)+renderer.bounds.extents.x;
                definition.wheelOffsets[i] = Vector3.right*sign*((i < 2 ? .663f : .68f)-outer);
                wheel.localPosition += definition.wheelOffsets[i];
            }
            var kit = new GameObject(Name+" Kit");
            kit.transform.SetParent(pivot,false);
            void Part(Model model, string name) => SavePart(model,name,Folder,kit.transform,materials,report);
            foreach (int sign in Sides)
            {
                string side = sign < 0 ? "Left " : "Right ";
                Part(Evo.EvoFender(surface,front,radius,sign,false,true),side+"Front Smooth Fender");
                Part(Evo.EvoFender(surface,rear,radius,sign,true,true),side+"Rear Smooth Fender");
                Part(Skirt(sign),side+"Air Extractor and Stepped Skirt");
            }
            Part(nose,"Three Duct Nose and Finned Intercooler");
            Part(Splitter(),"Splitter and Twin Stays");
            var bonnet = SavePart(hood,HoodName,Folder,kit.transform,hoodMaterials,report);
            ShadeHood(bonnet.GetComponent<MeshFilter>().sharedMesh);
            Part(RearApron(),"Drag Valance and Twin Outlets");
            Part(WheelieBars(tire.min.y),"Cross Braced Wheelie Bars");
            Part(Spoiler(surface),"Low Deck Wing");
            definition.exhaustOutlets = Sides.Select(s => new Vector3(s*.396f,.116f,-1.44f)).ToArray();
            foreach (var fender in kit.GetComponentsInChildren<MeshFilter>().Where(f => f.name.Contains("Fender")))
                BodyKitFenderLinerAuthoring.ValidateCoverage(fender.sharedMesh,
                    fender.name.Contains("Front") ? front : rear,radius,fender.name.Contains("Left") ? -1 : 1);
            ValidateFit(car,kit.transform,report,12);
            definition.kitPrefab = PrefabUtility.SaveAsPrefabAsset(kit,Folder+"/"+kit.name+".prefab");
            PrefabUtility.SaveAsPrefabAsset(car,Folder+"/"+car.name+".prefab");
            AssetDatabase.CreateAsset(definition,Resource);
            AssetDatabase.SaveAssets();
            EngineUpgradeAuthoring.BakeVariant(Evo.Source,GarageCar.LancerEvo,GarageBodyKit.DragSpec,report);
            Views(car);
            File.WriteAllText(Folder+"/README.md",report.ToString());
            AssetDatabase.Refresh();
            Debug.Log("LANCER EVO DRAG SPEC BAKE PASSED\n"+report);
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    private static void Views(GameObject car)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var visual = Object.Instantiate(car);
            foreach (var light in visual.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(light);
            preview.AddSingleGO(visual);
            preview.cameraFieldOfView = 26;
            var camera = preview.camera;
            camera.nearClipPlane = .025f; camera.farClipPlane = 24;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.36f,.41f,.48f);
            preview.ambientColor = new Color(.54f,.56f,.60f);
            preview.lights[0].intensity = 1.5f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40,-35,0);
            preview.lights[1].intensity = .75f;
            preview.lights[1].transform.rotation = Quaternion.Euler(25,140,0);
            void Render(string view, Vector3 eye, Vector3 focus, float size = 0)
            {
                camera.transform.position = eye;
                camera.transform.LookAt(focus);
                camera.orthographic = size > 0;
                camera.orthographicSize = size;
                preview.BeginStaticPreview(new Rect(0,0,1440,960));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes($"{Folder}/Previews/{Name}-{view}.png",texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            var center = new Vector3(0,.39f,-.22f);
            Render("FrontQuarter",new Vector3(4.19f,1.20f,3.46f),new Vector3(0,.39f,-.05f));
            Render("RearQuarter",new Vector3(-4.62f,1.65f,-4.66f),center);
            Render("Side",center+Vector3.right*5,center,1.25f);
            Render("Front",center+Vector3.forward*5,center,.565f);
            Render("Rear",center+Vector3.back*5,center,.565f);
            Render("Top",center+Vector3.up*6+Vector3.forward*.001f,center,1.86f);
            var wheel = car.transform.Find("RR").position;
            Render("RearSlick",wheel+new Vector3(1.125f,.135f,-.32f),wheel);
        }
        finally { preview.Cleanup(); }
    }
}
