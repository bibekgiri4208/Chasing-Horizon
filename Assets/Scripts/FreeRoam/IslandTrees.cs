using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    // A single growth graph supplies all three LODs. Units are metres for
    // a roughly ten metre tree before the placement scale is applied.
    private sealed class Branch
    {
        internal Vector3 p, pull;
        internal int parent, children, tips;
        internal float radius;
        internal Branch(Vector3 position,int previous) { p=position; parent=previous; }
    }

    private static List<Branch> GrowTree(int species,int variant)
    {
        var random=new System.Random(3947+species*171+variant*343);
        float Roll() => (float)random.NextDouble();
        var targets=new List<Vector3>();
        var tree=new List<Branch> { new(-Up*.38f,-1) };
        void Grow(int parent,Vector3 p)
        {
            tree.Add(new Branch(p,parent));
            tree[parent].children++;
        }
        bool bush=species==3;
        float stem=bush ? .11f : variant switch { 1=>.46f, 2=>.71f, _=>.56f };
        var wind=Radial(species+variant*1.41f);
        for(int i=1;i<=6;i++)
            Grow(i-1,Up*(i*stem)+Radial(i*.52f+species)*(.009f*i*i));

        // Distribute buds around a spiral of offset crown centres. Wide
        // lower branches and a smaller upper leader leave gaps for sunlight.
        float spread=species switch { 2=>3.72f, 1=>2.64f, 3=>3.02f, _=>3.36f };
        int clusters=bush ? 11 : variant==3 ? 16 : 19;
        for(int i=0;i<clusters;i++)
        {
            float t=(float)i/(clusters-1);
            var axis=Radial(i*2.4f+Roll()*.72f);
            float height=bush ? 1.1f+2.1f*t : 4.8f+3.8f*t+(species==1 ? t : 0);
            float width=spread*(.8f+.29f*Roll())*Sqrt(1-t*t);
            var centre=Up*(height+Roll()*.75f)+axis*width;
            // Broad low forks, upright leaders and a wind-swept crown.
            if(variant==1) centre+=axis*width*.13f-Up*(bush ? .42f : .83f);
            if(variant==2) centre+=Up*(bush ? .68f : 1.42f)-axis*width*(bush ? .29f : .17f);
            if(variant==3) centre+=wind*(.32f+1.26f*t)+Up*Vector3.Dot(axis,wind)*.73f;
            for(int j=0;j<(bush ? 8 : 21);j++)
                targets.Add(centre+Radial(6.283f*Roll())*((bush ? .87f : 1.32f)*Sqrt(Roll()))+Up*(1.54f*Roll()-.77f));
        }

        // Space colonization: assign each bud to its closest live node,
        // remove reached buds, then extend each attracted node once.
        for(int step=0;step<30 && targets.Count>0;step++)
        {
            int count=tree.Count;
            for(int t=targets.Count-1;t>=0;t--)
            {
                float best=5.5f*5.5f;
                int winner=-1;
                for(int i=5;i<count;i++)
                {
                    float d=(targets[t]-tree[i].p).sqrMagnitude;
                    if(d>=best) continue;
                    best=d; winner=i;
                }
                if(best<.64f*.64f) targets.RemoveAt(t);
                else if(winner>=0) tree[winner].pull+=(targets[t]-tree[winner].p).normalized;
            }
            for(int i=5;i<count;i++)
            {
                var b=tree[i];
                if(b.pull.sqrMagnitude<.001f) continue;
                var previous=(b.p-tree[b.parent].p).normalized;
                var next=b.p+(b.pull.normalized+.26f*previous+.12f*Up).normalized*.48f;
                b.pull=Vector3.zero;
                bool duplicate=false;
                for(int j=i+1;j<tree.Count;j++)
                    if((tree[j].p-next).sqrMagnitude<.04f) { duplicate=true; break; }
                if(!duplicate) Grow(i,next);
            }
            if(tree.Count==count) break;
        }
        // The cross section of a fork supports all its terminal shoots.
        for(int i=tree.Count-1;i>=0;i--)
        {
            var b=tree[i];
            if(b.children==0) b.tips=1;
            if(b.parent>=0) tree[b.parent].tips+=b.tips;
            b.radius=(.009f+.021f*Sqrt(b.tips))*(i==0 ? 1.7f : i==1 ? 1.21f : 1);
        }
        return tree;
    }

    private sealed class TreeMesh
    {
        private readonly List<Vector3> positions=new(), normals=new();
        private readonly List<Vector2> uv=new();
        private readonly List<Color32> colors=new();
        private readonly List<int> indices=new();
        // Material IDs: bark, cutout sprig, solid leaf, petal, pollen.
        private void Vertex(Vector3 p,Vector3 n,byte kind,float exposure,float u=0,float v=0)
        {
            positions.Add(p); normals.Add(n); uv.Add(new Vector2(u,v));
            colors.Add(new Color32(kind,(byte)(255*Clamp01(exposure)),0,255));
        }
        private void Triangle(int a,int b,int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }
        private void Quad(int a,int b,int c,int d)
        {
            Triangle(a,b,c); Triangle(a,c,d);
        }
        private void Limb(Vector3 a,Vector3 b,float ra,float rb,int sides)
        {
            var axis=(b-a).normalized;
            var right=Vector3.Cross(axis,Abs(axis.z)<.9f ? North : East).normalized;
            var forward=Vector3.Cross(axis,right);
            int start=positions.Count;
            if(sides==2)
            {
                // Sub-pixel twig at distance. Keep the connection to the
                // same fork and shoot using a single two-sided strip.
                Vertex(a+ra*right,forward,0,1); Vertex(a-ra*right,forward,0,1);
                Vertex(b-rb*right,forward,0,1); Vertex(b+rb*right,forward,0,1);
                Quad(start,start+1,start+2,start+3);
                return;
            }
            for(int i=0;i<sides;i++)
            {
                float angle=2*PI*i/sides;
                var n=right*Cos(angle)+forward*Sin(angle);
                Vertex(a+ra*n-axis*ra*.32f,n,0,1);
                Vertex(b+rb*n+axis*rb*.32f,n,0,1);
                int k=start+i*2,j=start+((i+1)%sides)*2;
                Quad(k,j,j+1,k+1);
            }
        }

        private void Sprig(Vector3 p,Vector3 axis,Vector3 side,Vector3 normal,float exposure)
        {
            int k=positions.Count;
            Vertex(p-side,normal,64,exposure,0,0);
            Vertex(p+side,normal,64,exposure,1,0);
            Vertex(p+axis+side,(normal+axis*.31f+side*.47f).normalized,64,exposure+.18f,1,1);
            Vertex(p+axis-side,(normal+axis*.31f-side*.47f).normalized,64,exposure+.18f,0,1);
            Quad(k,k+1,k+2,k+3);
        }
        private void Leaf(Vector3 p,Vector3 dir,Vector3 side,Vector3 normal,float exposure)
        {
            int k=positions.Count;
            var middle=p+dir*.43f;
            Vertex(p,normal,128,exposure);
            Vertex(middle+side,(normal+side*3).normalized,128,exposure+.12f);
            Vertex(p+dir,normal,128,exposure+.2f);
            Vertex(middle-side,(normal-side*3).normalized,128,exposure+.12f);
            Vertex(middle+normal*.028f,normal,128,exposure+.15f);
            for(int i=0;i<4;i++) Triangle(k+i,k+(i+1)%4,k+4);
        }
        private void Flower(Vector3 p,Vector3 normal,Vector3 side,float exposure)
        {
            var up=Vector3.Cross(normal,side).normalized;
            side=Vector3.Cross(up,normal);
            int centre=positions.Count;
            Vertex(p+normal*.025f,normal,255,1);
            for(int i=0;i<5;i++)
            {
                float angle=2*PI*i/5;
                var axis=side*Cos(angle)+up*Sin(angle);
                var across=Vector3.Cross(normal,axis)*.048f;
                var tip=p+axis*.085f+normal*.032f;
                int k=positions.Count;
                Vertex(p,normal,192,exposure);
                Vertex(tip+across,normal,192,1);
                Vertex(tip+axis*.032f,normal,192,1);
                Vertex(tip-across,normal,192,1);
                Quad(k,k+1,k+2,k+3);
                Vertex(p+axis*.026f+normal*.012f,normal,255,1);
                Triangle(centre,k+4,centre+5*((i+1)%5+1));
            }
        }

        internal Mesh Build(List<Branch> tree,int species,int lod)
        {
            for(int i=1;i<tree.Count;i++)
            {
                var b=tree[i];
                var parent=tree[b.parent];
                // At 130 m the thinnest shoots are well below a pixel.
                // Keep their attached sprays; only the main forks need wood.
                if(lod==2 && i>5 && b.tips<(species==3 ? 6 : 3)) continue;
                // Distant wood skips intermediate nodes between forks.
                if(lod>0 && b.children==1 && i>5 && b.tips<6) continue;
                if(lod>0 && b.tips<6)
                    while(parent.children==1 && parent.parent>=5) parent=tree[parent.parent];
                int sides=lod==2 ? (b.tips<7 ? 2 : 3) : lod==1 ? (b.tips<3 ? 3 : 5) : b.tips>=6 ? 8 : 4;
                Limb(parent.p,b.p,Min(parent.radius,b.radius*1.53f),
                    b.children==0 ? .009f : b.radius,sides);
            }
            for(int i=6;i<tree.Count;i++)
            {
                var b=tree[i];
                if(b.children!=0) continue;
                bool bush=species==3;
                Vector3 outward=(b.p-(bush ? 2 : 6.45f)*Up).normalized;
                Vector3 direction=(b.p-tree[b.parent].p).normalized;
                float exposure=InverseLerp(bush ? .5f : 3.7f,bush ? 3.6f : 9.35f,b.p.y)*.68f+.16f;
                // A shaded spray grows back into the fork. Keep it attached
                // to the same branch when the distant mesh drops thin twigs.
                if(!bush)
                {
                    var inward=(Radial(i*2.4f)-outward*.82f+Up*.27f).normalized;
                    var side=Vector3.Cross(inward,Up).normalized;
                    Sprig(tree[b.parent].p,inward*1.48f,side*.91f,
                        (outward+inward*.36f+Up*.22f).normalized,exposure*.72f);
                }
                // Fixed orientations and attachment points across all LODs.
                // Only the closest mesh carries the individual folded leaves.
                // A distant shrub spans only a handful of pixels. Retain
                // the upper, middle and lower sprays at every tip, widening
                // them to compensate for the two overlapping inner cards.
                bool farBush=bush && lod==2;
                for(int j=0;j<5;j+=farBush ? 2 : 1)
                {
                    float angle=2.4f*(i+j);
                    var dir=(Radial(angle)+direction*.71f+Up*(.61f-.37f*j)).normalized;
                    var side=Vector3.Cross(dir,Up).normalized;
                    side=Quaternion.AngleAxis(51*Sin(i*3.4f+j*4.1f),dir)*side;
                    var n=(outward+dir*.46f+Up*.38f).normalized;
                    float length=(bush ? 1.57f : 1.46f)+.18f*Sin(2.7f*i+j);
                    var p=b.p-dir*.17f;
                    Sprig(p,dir*length,side*length*(farBush ? .70f : bush ? .53f : .62f),n,exposure);
                    if(lod!=0) continue;
                    if(species==2)
                    {
                        Flower(p+dir*length*.79f,n,side,exposure);
                        continue;
                    }
                    for(int s=-1;s<=1;s+=2)
                    {
                        var axis=(dir*.63f+side*(s*.85f)+Up*.22f).normalized;
                        Leaf(p+dir*(length*(.62f+s*.16f)),axis*.32f,
                            Vector3.Cross(axis,n).normalized*(bush ? .088f : .11f),n,exposure);
                    }
                }
            }
            var mesh=new Mesh { name=$"Island tree {species} LOD {lod}" };
            if(positions.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetUVs(0,uv); mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
