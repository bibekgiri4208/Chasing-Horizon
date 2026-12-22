using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

// One flat-shaded mesh per movable prop. Dimensions are in showcase units.
internal sealed class ParkingMesh
{
    public const int Luminous = 1 << 24;
    public const int Aggregate = 1 << 25;
    public const int Stucco = 1 << 26;
    public const int Foliage = 1 << 27;
    readonly List<Vector3> points = new();
    readonly List<Color32> colors = new();
    readonly List<int> indices = new();

    public void Write(Mesh mesh)
    {
        mesh.Clear(false);
        mesh.indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(points);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    void Vertex(Vector3 p, int rgb)
    {
        points.Add(p);
        colors.Add(new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb,
            (byte)((rgb & Luminous) != 0 ? 0 : (rgb & Foliage) != 0 ? 64 :
                (rgb & Aggregate) != 0 ? 128 : (rgb & Stucco) != 0 ? 192 : 255)));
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

    // A folded, lobed leaf with a shared midrib, visible from both sides.
    public void Leaf(Vector3 basePoint, Vector3 along, Vector3 across, Vector3 fold, int color, bool lobed)
    {
        int start = points.Count;
        Vertex(basePoint + along*.44f + fold,color | Foliage);
        Vertex(basePoint,color | Foliage);
        void Edge(int s)
        {
            if (lobed)
            {
                Vertex(basePoint + along*.22f + across*s,color | Foliage);
                Vertex(basePoint + along*.39f + across*(.61f*s),color | Foliage);
                Vertex(basePoint + along*.73f + across*(.93f*s),color | Foliage);
                Vertex(basePoint + along*.6f + across*(.39f*s),color | Foliage);
            }
            else Vertex(basePoint + along*.42f + across*s,color | Foliage);
        }
        Edge(1);
        Vertex(basePoint+along,color | Foliage);
        int right = points.Count;
        Edge(-1);
        points.Reverse(right,points.Count-right);
        for (int j=start+1;j<points.Count;j++)
        {
            int next = j+1 == points.Count ? start+1 : j+1;
            indices.Add(start); indices.Add(j); indices.Add(next);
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
        Quad(a-x-z,a+x-z,a+x+z,a-x+z,color);
        Quad(b-u-v,b-u+v,b+u+v,b+u-v,color);
        Quad(a-x-z,b-u-v,b+u-v,a+x-z,color);
        Quad(a+x+z,b+u+v,b-u+v,a-x+z,color);
        Quad(a+x-z,b+u-v,b+u+v,a+x+z,color);
        Quad(a-x+z,b-u+v,b-u-v,a-x-z,color);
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
        Vector3 p = u;
        for (int i=1; i<=sides; i++)
        {
            float t = i*2*PI/sides;
            Vector3 q = u*Cos(t) + v*Sin(t);
            Tri(a,a+q*radius,a+p*radius,color);
            Tri(b,b+p*tip,b+q*tip,color);
            Quad(a+p*radius,a+q*radius,b+q*tip,b+p*tip,color);
            p = q;
        }
    }

    // Closed faceted ellipsoid with differently coloured upper and lower slopes.
    public void Clump(Vector3 center, Vector3 radius, int bottom, int side, int top)
    {
        Vector3 Point(int i, int j)
        {
            float azimuth = (i + .38f*(j%2))*PI/4;
            float elevation = j*PI/4 - PI/2;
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
    }
}
