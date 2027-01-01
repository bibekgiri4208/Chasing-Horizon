using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    private sealed class MeadowCell
    {
        internal Bounds bounds;
        internal int shortCount;
        internal readonly List<(Matrix4x4 pose,int form)> tufts = new();
    }
    private readonly List<MeadowCell> meadows = new();
    private readonly List<MeadowCell> nearbyMeadows = new();
    private Vector3 meadowEye;
    private float meadowReach;
    private const int ShortGrass=3;
    private readonly TreeDraw[] grasses = new TreeDraw[4];
    private readonly TreeDraw[] castingGrass = new TreeDraw[4];
    internal int SubmittedGrass { get; private set; }
    internal int GrassCasters { get; private set; }

    // Shape grammar: patch -> central fan + smaller side fans;
    // fan -> bent blades + optional flowering stem. Expand the forms
    // once so every meadow and roadside shares the same vertex buffers.
    private Mesh GrassForm(int form)
    {
        var mesh = new AlpineMesh();
        var random = new System.Random(301 + form);
        float Roll() => (float)random.NextDouble();
        void Fan(Vector3 root, float height, bool flower)
        {
            for (int j = 0; j < 6; j++)
            {
                var dir = Radial(j * 2.4f + Roll());
                var side = Vector3.Cross(dir,Up) * (.032f + .019f * Roll());
                var foot = root + dir * (.09f * Roll());
                float h = height * (1 - .10f*j);
                var bend = foot + (Up*.57f + dir*.19f)*h;
                var tip = foot + (Up + dir*(.24f + .6f*Roll()))*h;
                Color c = Color.Lerp(new Color(.28f,.52f,.22f),new Color(.72f,.79f,.29f),Roll());
                mesh.Quad(foot-side, bend-side*.64f, bend+side*.64f, foot+side, c);
                mesh.Triangle(bend-side*.64f,tip,bend+side*.64f,c);
            }
            if (!flower) return;
            var centre = root + Up*height*1.13f;
            mesh.Quad(root-East*.012f,centre-East*.012f,centre+East*.012f,root+East*.012f,new Color(.39f,.54f,.23f));
            var petal = Roll()<.5f ? new Color(1,.84f,.24f) : new Color(1,.96f,.78f);
            for(int s=0;s<5;s++)
            {
                var a=Radial(s*PI*.4f);
                var b=Radial((s+1)*PI*.4f);
                mesh.Triangle(centre,centre+b*.081f+Up*.04f,centre+a*.081f+Up*.04f,petal);
            }
        }
        if(form==ShortGrass)
        {
            // A spreading mat of short blades fills the space between the
            // taller bunches. Each spray has one dark and two lighter leaves.
            for(int j=0;j<18;j++)
            {
                var root=Radial(2.4f*j)*(.17f*Sqrt(j));
                float angle=Roll()*2*PI;
                float h=.14f+Roll()*.13f;
                for(int s=-1;s<=1;s++)
                {
                    var axis=Radial(angle+s*.97f);
                    var edge=Vector3.Cross(axis,Up)*(.028f+Roll()*.026f);
                    var tip=root+axis*(.05f+Roll()*.11f)+Up*(s==0?h:h*.81f);
                    var color=Color.Lerp(new Color(.29f,.49f,.19f),new Color(.69f,.77f,.29f),.25f*(s+1)+Roll()*.48f);
                    mesh.Triangle(root-edge,tip,root+edge,color);
                }
            }
        }
        else
        {
            Fan(Vector3.zero,.52f,form==2);
            int sides = form==0 ? 3 : 6;
            for(int j=0;j<sides;j++)
                Fan(Radial(2.4f*j)*(.18f+.29f*Roll()),.25f+.21f*Roll(),form==2 && j%2==0);
        }
        var shape=Own(mesh.ToMesh("Island grass "+form));
        shape.UploadMeshData(true);
        return shape;
    }

    private IEnumerable<int> Meadows()
    {
        for(int i=0;i<grasses.Length;i++)
        {
            grasses[i]=new TreeDraw(view,GrassForm(i),grass,false);
            castingGrass[i]=new TreeDraw(view,grasses[i].mesh,grass,true);
        }
        var rng = new System.Random(418);
        var low = new System.Random(748);
        float Scatter() => (float)low.NextDouble();
        float Roll() => (float)rng.NextDouble();
        const int width=32;
        foreach(var tile in land)
        {
            if(tile.shell.bounds.max.y<2.8f) continue;
            for(int z=tile.z;z<tile.z+Tile;z+=width)
            for(int x=tile.x;x<tile.x+Tile;x+=width)
            {
                var cell=new MeadowCell();
                void Place(Vector3 p,int form,float yaw,float scale,float height)
                {
                    int id=Index(p.x,p.z);
                    if(island.clearance[id]<2.2f || island.elevation[id]<2.5f ||
                        island.shore[id]<5 || island.SteepestGrade(p.x,p.z,.55f)>.63f) return;
                    if(Beach(U(p.x),V(p.z)) && island.elevation[id]<4) return;
                    if(InTown(U(p.x),V(p.z)) && OnTownPlot(p,.4f)) return;
                    p.y=island.Ground(p.x,p.z)-.069f;
                    var normal=new Vector3(island.Ground(p.x-.5f,p.z)-island.Ground(p.x+.5f,p.z),
                        1,island.Ground(p.x,p.z-.5f)-island.Ground(p.x,p.z+.5f));
                    var rot=Quaternion.FromToRotation(Up,normal)*Quaternion.AngleAxis(yaw,Up);
                    var pose=Matrix4x4.TRS(p,rot,new Vector3(scale,height,scale));
                    if(cell.tufts.Count==0) cell.bounds=new Bounds(p,Vector3.zero);
                    cell.bounds.Encapsulate(p);
                    cell.tufts.Add((pose,form));
                }
                const int rows=18;
                for(int i=0;i<rows*rows;i++)
                {
                    float u=x+width*(i%rows+Scatter())/rows, v=z+width*(i/rows+Scatter())/rows;
                    if(island.elevation[Index(u,v)]<2.5f) continue;
                    float patch=PerlinNoise(u*.13f+34,v*.13f+58);
                    if(Scatter()>.22f+.76f*Fade(.24f,.65f,patch)) continue;
                    Place(new Vector3(u,0,v),ShortGrass,360*Scatter(),.74f+.54f*Scatter(),.86f+.45f*Scatter());
                }
                cell.shortCount=cell.tufts.Count;
                // Jittered seed sites grow irregular drifts along a common
                // aspect. Test each offshoot on its own terrain triangle.
                for(int i=0;i<64;i++)
                {
                    float u=x+4*(i%8+Roll()), v=z+4*(i/8+Roll());
                    int k=Index(u,v);
                    if(island.elevation[k]<2.5f || island.clearance[k]<1) continue;
                    bool verge=island.clearance[k]<7;
                    float field=PerlinNoise(u*.061f+13,v*.061f+7);
                    if(!verge && field<.38f) continue;
                    if(InTown(U(u),V(v)) && Roll()<.62f) continue;
                    int count=1+FloorToInt(6*Fade(.39f,.74f,field)+(verge?2:0));
                    float angle=Roll()*2*PI;
                    bool flowers=Roll()<.085f;
                    for(int j=0;j<count;j++)
                    {
                        var p=new Vector3(u,0,v)+Radial(angle+j*2.4f)*(.55f*j);
                        float scale=.68f+.64f*Roll();
                        int form=flowers && j<2 ? 2 : field>.54f ? 1 : 0;
                        Place(p,form,360*Roll(),scale,scale*(.77f+.41f*Roll()));
                    }
                }
                if(cell.tufts.Count==0) continue;
                cell.bounds.Expand(3);
                meadows.Add(cell);
            }
            yield return 0;
        }
    }

    private void DrawGrass(Vector3 eye, in CarClearance clearance)
    {
        SubmittedGrass=GrassCasters=0;
        // Share each mesh between two batches. Only nearby blades cover
        // enough shadow texels to cast a stable silhouette.
        var sun=RenderSettings.sun;
        float castRange=quality>=2 && sun && sun.shadows==LightShadows.Soft ? (quality==3 ? 24 : 16) : 0;
        float reach=SystemInfo.supportsInstancing ? 34+quality*18 : 18;
        // The shortlist includes an extra 16 m in every direction. Recheck
        // exact distances every frame, including after camera cuts.
        const float margin=16;
        if(meadowReach!=reach || (eye-meadowEye).sqrMagnitude>=margin*margin)
        {
            meadowEye=eye;
            meadowReach=reach;
            nearbyMeadows.Clear();
            foreach(var cell in meadows)
                if(cell.bounds.SqrDistance(eye)<=(reach+margin)*(reach+margin)) nearbyMeadows.Add(cell);
        }
        foreach(var cell in nearbyMeadows)
        {
            float gap=cell.bounds.SqrDistance(eye);
            if(gap>reach*reach ||
                !GeometryUtility.TestPlanesAABB(planes,cell.bounds)) continue;
            int first=gap>reach*reach*.54f*.54f ? cell.shortCount : 0;
            for(int i=first;i<cell.tufts.Count;i++)
            {
                var (pose,form)=cell.tufts[i];
                Vector3 root=new(pose.m03,pose.m13,pose.m23);
                float d=(root-eye).sqrMagnitude;
                float range=form==ShortGrass ? reach*.54f : reach;
                if(d>=range*range) continue;
                if(planes[0].GetDistanceToPoint(root)<-1.5f || planes[1].GetDistanceToPoint(root)<-1.5f ||
                    planes[2].GetDistanceToPoint(root)<-1.5f || planes[3].GetDistanceToPoint(root)<-1.5f) continue;
                // Taper height while retaining contact across the slope.
                var m=pose;
                if(d>.35f*range*range)
                {
                    float taper=Max(.01f,Fade(range*range,.35f*range*range,d));
                    m.m01*=taper; m.m11*=taper; m.m21*=taper;
                }
                if (!clearance.Fit(ref m, grasses[form].reach)) continue;
                bool cast=d<castRange*castRange;
                if(cast) GrassCasters++;
                (cast ? castingGrass : grasses)[form].Add(m);
                SubmittedGrass++;
            }
        }
        foreach(var model in grasses) model.Flush();
        foreach(var model in castingGrass) model.Flush();
    }
}
