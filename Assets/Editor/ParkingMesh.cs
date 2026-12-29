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
    public const int Landscape = unchecked((int)0x80000000);
    public const int LandscapeFoliage = Landscape | Foliage;
    const int Rounded = 1 << 30;
    readonly List<Vector3> points = new();
    readonly List<Color32> colors = new();
    readonly List<int> indices = new();
    readonly List<Vector2> panel = new();
    int clothStart = -1;
    readonly List<(int first,int end,Vector3 center,Vector3 radius)> crowns = new();
    readonly List<(int first,Vector3 a,Vector3 b)> roundSides = new();
    readonly List<int> branchSides = new();
    readonly List<(Vector3[] centers,float[] radii)> branchCurves = new();
    readonly List<(int index,Vector3 normal)> landformNormals = new();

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
        if (clothStart < 0) mesh.SetTriangles(indices, 0);
        else
        {
            mesh.subMeshCount = 2;
            mesh.SetTriangles(indices, 0, clothStart, 0);
            mesh.SetTriangles(indices, clothStart, indices.Count-clothStart, 1);
        }
        mesh.RecalculateNormals();
        if (crowns.Count>0 || roundSides.Count>0 || branchSides.Count>0 || landformNormals.Count>0)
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
            var barkNormals=new Dictionary<Vector3,Vector3>();
            foreach (int first in branchSides)
            {
                for(int i=first;i<first+4;i++)
                {
                    Vector3 p=points[i];
                    if (!barkNormals.TryGetValue(p,out var n))
                        barkNormals[p]=n=BranchNormal(p);
                    normals[i]=n;
                }
            }
            foreach(var (index,normal) in landformNormals) normals[index]=normal;
            mesh.normals=normals;
        }
        mesh.RecalculateBounds();
        if (clothStart >= 0)
        {
            // Include the flag's full wind displacement in renderer culling.
            var bounds = mesh.bounds;
            bounds.Expand(new Vector3(.1f,.32f,.42f));
            mesh.bounds = bounds;
        }
    }

    void Vertex(Vector3 p, int rgb)
    {
        points.Add(p);
        // Match the per-face IDs in SakuraParking.shader. Keep RGB in sRGB.
        byte finish = (rgb & ~0xffffff) switch
        {
            Luminous => 0, Cloud => 32, Foliage => 64, Rounded => 96,
            Aggregate => 128, Landscape => 160, LandscapeFoliage => 176, Stucco => 192, RoadPaint => 224, _ => 255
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

    // Shared vertices keep landforms continuous instead of shading each
    // triangle as an unrelated rock. The final column can close a full ring.
    public void Landform(int columns, int rows, System.Func<int,int,Vector3> point,
        System.Func<Vector3,int> pigment, bool wrap = false, System.Func<int,int,Vector3> normal = null)
    {
        int first=points.Count;
        for(int j=0;j<rows;j++)
        for(int i=0;i<columns;i++)
        {
            Vector3 p=point(i,j);
            if (float.IsNaN(p.sqrMagnitude) || float.IsInfinity(p.sqrMagnitude))
                throw new System.InvalidOperationException("Non-finite landform vertex");
            Vertex(p,pigment(p));
            if(normal!=null)landformNormals.Add((points.Count-1,normal(i,j)));
        }
        for(int j=0;j<rows-1;j++)
        for(int i=0;i<(wrap?columns:columns-1);i++)
        {
            int a=first+j*columns+i, b=first+j*columns+(i+1)%columns;
            int c=b+columns, d=a+columns;
            indices.Add(a);indices.Add(d);indices.Add(c);
            indices.Add(a);indices.Add(c);indices.Add(b);
        }
    }

    // Append a UV-mapped sheet as the last submesh so the hardware stays rigid.
    public void Cloth(Vector3 corner, float width, float height, int color)
    {
        const int across = 32, up = 10;
        clothStart = indices.Count;
        while (panel.Count < points.Count) panel.Add(Vector2.zero);
        Landform(across+1,up+1,(i,j) =>
        {
            var uv = new Vector2(i/(float)across,j/(float)up);
            panel.Add(uv);
            return corner + new Vector3(uv.x*width,uv.y*height,0);
        }, _ => color);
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

    // Use the existing panel channel for the grille's local coordinates.
    // Finish 208 lets the shader filter the wires on the solid backing.
    public void Grille(Vector3 hub, float radius, float depth, int color)
    {
        int first = points.Count;
        Rod(hub,hub+Vector3.forward*depth,radius,color,48);
        while (panel.Count < first) panel.Add(Vector2.zero);
        for (int i=first; i<points.Count; i++)
        {
            panel.Add(points[i]-hub);
            var pigment = colors[i];
            pigment.a = 208;
            colors[i] = pigment;
        }
    }

    // Continuous swept bark. Shared ring frames and normals avoid the flat
    // end caps, gaps and lighting seams made by stacking independent rods.
    public void Branch(Vector3[] path, float[] radii, int color, int sides = 8)
    {
        const int subdivisions=5;
        int count=(path.Length-1)*subdivisions+1;
        var centers=new Vector3[count];
        var sizes=new float[count];
        for(int i=0;i<count;i++)
        {
            int span=Min(i/subdivisions,path.Length-2);
            float t=(i-span*subdivisions)/(float)subdivisions;
            Vector3 a=path[Max(0,span-1)], b=path[span],
                c=path[span+1], d=path[Min(span+2,path.Length-1)];
            centers[i]=.5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
            sizes[i]=Lerp(radii[span],radii[span+1],t);
        }
        branchCurves.Add((centers,sizes));
        var rings=new Vector3[count,sides];
        Vector3 previousAxis=(centers[1]-centers[0]).normalized;
        Vector3 u=Vector3.Cross(previousAxis,Abs(previousAxis.y)>.9f ? Vector3.right : Vector3.up).normalized;
        for(int i=0;i<count;i++)
        {
            int lo=Max(0,i-1), hi=Min(count-1,i+1);
            Vector3 axis=(centers[hi]-centers[lo]).normalized;
            u=Quaternion.FromToRotation(previousAxis,axis)*u;
            Vector3 v=Vector3.Cross(axis,u).normalized;
            for(int j=0;j<sides;j++)
            {
                float angle=j*2*PI/sides;
                Vector3 radial=u*Cos(angle)+v*Sin(angle);
                rings[i,j]=centers[i]+radial*sizes[i];
            }
            previousAxis=axis;
        }
        for(int j=0;j<sides;j++)
        {
            int next=(j+1)%sides;
            Tri(centers[0],rings[0,next],rings[0,j],color);
            for(int i=0;i<count-1;i++)
            {
                branchSides.Add(points.Count);
                Quad(rings[i,j],rings[i,next],rings[i+1,next],rings[i+1,j],color|Rounded);
            }
            Tri(centers[count-1],rings[count-1,j],rings[count-1,next],color);
        }
    }

    Vector3 BranchNormal(Vector3 p)
    {
        float distance=float.PositiveInfinity;
        Vector3 normal=Vector3.up;
        foreach(var (centers,radii) in branchCurves)
        {
            float closest=float.PositiveInfinity;
            Vector3 gradient=Vector3.up;
            for(int i=0;i<centers.Length-1;i++)
            {
                Vector3 axis=centers[i+1]-centers[i];
                float length=axis.magnitude;
                float t=Clamp01(Vector3.Dot(p-centers[i],axis)/(length*length));
                Vector3 radial=p-Vector3.Lerp(centers[i],centers[i+1],t);
                float d=radial.magnitude-Lerp(radii[i],radii[i+1],t);
                if (d>=closest) continue;
                closest=d;
                gradient=(radial.normalized+axis*((radii[i]-radii[i+1])/(length*length))).normalized;
            }
            if (float.IsPositiveInfinity(distance))
            {
                distance=closest; normal=gradient; continue;
            }
            // Blend the normals of the whole fork, not each intersecting tube.
            // This removes dark cut lines and mismatched bands at branch collars.
            const float collar=.075f;
            float blend=Clamp01(.5f+.5f*(closest-distance)/collar);
            distance=Lerp(closest,distance,blend)-collar*blend*(1-blend);
            normal=Vector3.Lerp(gradient,normal,blend).normalized;
        }
        return normal;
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
