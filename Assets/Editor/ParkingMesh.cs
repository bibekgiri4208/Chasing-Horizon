using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

// One mesh per movable prop. Dimensions are in showcase units.
internal sealed class ParkingMesh
{
    public const int Luminous = 1 << 24;
    public const int Aggregate = 1 << 25;
    public const int Stucco = 1 << 26;
    public const int Foliage = 1 << 27;
    public const int Cloud = 1 << 28;
    public const int RoadPaint = 1 << 29;
    const int Rounded = 1 << 30;
    readonly List<Vector3> points = new();
    readonly List<Color32> colors = new();
    readonly List<int> indices = new();
    readonly List<Vector2> panel = new();
    readonly List<(int first,int end,Vector3 center,Vector3 radius)> crowns = new();
    readonly List<(int first,Vector3 a,Vector3 b)> roundSides = new();

    public void Write(Mesh mesh)
    {
        mesh.Clear(false);
        mesh.indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(points);
        mesh.SetColors(colors);
        if (panel.Count>0)
        {
            while (panel.Count<points.Count) panel.Add(Vector2.zero);
            mesh.SetUVs(0,panel);
        }
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        if (crowns.Count>0 || roundSides.Count>0)
        {
            // Keep a little faceting, but light the whole lobe as one form.
            var normals=mesh.normals;
            foreach (var (first,end,center,r) in crowns)
            {
                Vector3 scale=new(1/(r.x*r.x),1/(r.y*r.y),1/(r.z*r.z));
                for(int i=first;i<end;i++)
                {
                    var smooth=Vector3.Scale(points[i]-center,scale).normalized;
                    normals[i]=Vector3.Lerp(smooth,normals[i],.18f).normalized;
                }
            }
            foreach (var (first,a,b) in roundSides)
            {
                normals[first]=normals[first+3]=a;
                normals[first+1]=normals[first+2]=b;
            }
            mesh.normals=normals;
        }
        mesh.RecalculateBounds();
    }

    void Vertex(Vector3 p, int rgb)
    {
        points.Add(p);
        // Match the per-face IDs in SakuraParking.shader. Keep RGB in sRGB.
        byte finish = (rgb & ~0xffffff) switch
        {
            Luminous => 0, Cloud => 32, Foliage => 64, Rounded => 96,
            Aggregate => 128, Stucco => 192, RoadPaint => 224, _ => 255
        };
        colors.Add(new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, finish));
    }

    public void Tri(Vector3 a, Vector3 b, Vector3 c, int color)
    {
        int k = points.Count;
        Vertex(a, color); Vertex(b, color); Vertex(c, color);
        indices.Add(k); indices.Add(k+1); indices.Add(k+2);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color)
    {
        int k = points.Count;
        Tri(a,b,c,color);
        Vertex(d,color);
        indices.Add(k); indices.Add(k+2); indices.Add(k+3);
    }

    // Shared grid vertices for surfaces with baked contact shading.
    public void Surface(float[] x,float[] z,System.Func<float,float,int> shade)
    {
        int start = points.Count;
        for (int j=0;j<z.Length;j++)
        for (int i=0;i<x.Length;i++)
        {
            int k=start+j*x.Length+i;
            Vertex(new Vector3(x[i],0,z[j]),shade(x[i],z[j]));
            if (j==0 || i==0) continue;
            int prev=k-x.Length;
            indices.Add(prev-1); indices.Add(k-1); indices.Add(k);
            indices.Add(prev-1); indices.Add(k); indices.Add(prev);
        }
    }

    public void Box(float x, float y, float z, float width, float height, float depth, int color)
        => Box(new Vector3(x,y,z), new Vector3(width,height,depth), Quaternion.identity, color);

    public void Box(Vector3 center, Vector3 size, Quaternion rotation, int color)
    {
        var x = rotation * Vector3.right * (.5f * size.x);
        var y = rotation * Vector3.up * (.5f * size.y);
        var z = rotation * Vector3.forward * (.5f * size.z);
        Block(center-y, x, z, center+y, x, z, color);
    }

    // Two horizontal sections, also used for battered kerbs and plinths.
    public void Block(Vector3 a, Vector3 x, Vector3 z, Vector3 b, Vector3 u, Vector3 v, int color)
    {
        int first=points.Count;
        Quad(a-x-z,a+x-z,a+x+z,a-x+z,color);
        Quad(b-u-v,b-u+v,b+u+v,b+u-v,color);
        Quad(a-x-z,b-u-v,b+u-v,a+x-z,color);
        Quad(a+x+z,b+u+v,b-u+v,a-x+z,color);
        Quad(a+x-z,b+u-v,b+u+v,a+x+z,color);
        Quad(a-x+z,b-u+v,b-u-v,a-x-z,color);
        // Four corners per constructed face: ink stops at the perimeter,
        // never on the diagonal between the two rendering triangles.
        if ((color & (Luminous|Aggregate|RoadPaint))!=0) return;
        while (panel.Count<first) panel.Add(Vector2.zero);
        for(int face=first;face<points.Count;face+=4)
        {
            panel.Add(new Vector2(-1,-1)); panel.Add(new Vector2(1,-1));
            panel.Add(new Vector2(1,1)); panel.Add(new Vector2(-1,1));
        }
    }

    public void Beam(Vector3 a, Vector3 b, float width, float depth, int color)
    {
        Vector3 axis = b-a;
        Box((a+b)*.5f, new Vector3(axis.magnitude,width,depth),
            Quaternion.FromToRotation(Vector3.right,axis), color);
    }

    public void Rod(Vector3 a, Vector3 b, float radius, int color, int sides = 8, float tip = -1)
    {
        Vector3 axis = (b-a).normalized;
        var u = Vector3.Cross(axis, Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized;
        var v = Vector3.Cross(axis,u);
        if (tip < 0) tip = radius;
        bool rounded = (color & ~0xffffff)==0 && radius>=.025f && (b-a).sqrMagnitude>radius*radius;
        Vector3 taper = axis*((radius-tip)/Max(.001f,(b-a).magnitude));
        Vector3 p = u;
        for (int i=1; i<=sides; i++)
        {
            float t = i*2*PI/sides;
            Vector3 q = u*Cos(t) + v*Sin(t);
            Tri(a,a+q*radius,a+p*radius,color);
            Tri(b,b+p*tip,b+q*tip,color);
            if (rounded) roundSides.Add((points.Count,(p+taper).normalized,(q+taper).normalized));
            Quad(a+p*radius,a+q*radius,b+q*tip,b+p*tip,rounded ? color|Rounded : color);
            p = q;
        }
    }

    // Closed faceted ellipsoid with differently coloured upper and lower slopes.
    public void Clump(Vector3 center, Vector3 radius, int bottom, int side, int top)
    {
        int first=points.Count;
        Vector3 Point(int i, int j)
        {
            float azimuth = (i + .38f*(j%2))*PI/4;
            float elevation = j*PI/4 - PI/2;
            if (j==2 && (side & Foliage)!=0)
                elevation -= .225f+.19f*Sin(3*azimuth+center.x*8);
            return center + Vector3.Scale(radius, new Vector3(Cos(azimuth)*Cos(elevation),
                Sin(elevation), Sin(azimuth)*Cos(elevation)));
        }
        for (int j=0; j<4; j++)
        for (int i=0; i<8; i++)
        {
            int color = j < 2 ? bottom : j == 2 ? side : top;
            if (j>0) Tri(Point(i,j),Point(i,j+1),Point(i+1,j),color);
            if (j<3) Tri(Point(i+1,j),Point(i,j+1),Point(i+1,j+1),color);
        }
        if ((side & (Foliage|Cloud))!=0) crowns.Add((first,points.Count,center,radius));
    }
}
