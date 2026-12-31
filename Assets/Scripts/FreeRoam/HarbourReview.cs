using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Island;

public sealed partial class FreeRoamWorld
{
    internal bool retainHarbourMeshes;
    private Material joinery;
    private HarbourShade shelter;
    private readonly List<(Bounds bounds,bool grain,Matrix4x4[] plants)> beds=new();
    private TreeDraw[,] cropDraw;

    private sealed partial class HarbourKit
    {
        internal Mesh Build(string title) => m.ToMesh(title);
    }

    // Repeated designs share all three meshes. Keep only the local shade
    // boxes and flower poses needed to place a second copy on another street.
    private sealed class Design
    {
        internal readonly Mesh[] meshes=new Mesh[3];
        internal List<(Bounds bounds,float weight)> shade;
        internal List<Matrix4x4> flowers;
    }
    private readonly Dictionary<string,Design> designs=new();
    private void Place(Lot plot,string title,System.Action<HarbourKit> build)
    {
        if(!designs.TryGetValue(title,out var design))
        {
            designs.Add(title,design=new Design());
            for(int i=0;i<3;i++)
            {
                var kit=new HarbourKit(i);
                build(kit);
                var mesh=Own(kit.Build(title+" LOD "+i));
                if(!retainHarbourMeshes) mesh.UploadMeshData(true);
                design.meshes[i]=mesh;
                if(i!=0) continue;
                design.shade=kit.shade;
                design.flowers=kit.flowers;
            }
        }
        var root=Child(title);
        root.transform.SetPositionAndRotation(plot.centre,Quaternion.LookRotation(plot.front));
        var group=root.AddComponent<LODGroup>();
        var levels=new LOD[3];
        for(int i=0;i<levels.Length;i++)
        {
            var mesh=design.meshes[i];
            var go=Child(mesh.name);
            go.transform.SetParent(root.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=joinery;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            levels[i]=new LOD(i==0 ? .36f : i==1 ? .126f : .012f,new Renderer[]{renderer});
        }
        group.SetLODs(levels);
        group.RecalculateBounds();
        var pose=root.transform.localToWorldMatrix;
        if(shelter!=null)
        foreach(var (b,weight) in design.shade)
        {
            var size=b.size;
            if(plot.front.x!=0) size=new Vector3(size.z,size.y,size.x);
            shelter.Stamp(new Bounds(pose.MultiplyPoint3x4(b.center),size),weight);
        }
        if(design.flowers.Count==0) return;
        var plants=design.flowers.ConvertAll(p=>pose*p);
        var bounds=new Bounds(plants[0].GetColumn(3),Vector3.zero);
        foreach(var p in plants) bounds.Encapsulate((Vector3)p.GetColumn(3));
        bounds.Expand(1.4f);
        beds.Add((bounds,false,plants.ToArray()));
    }

    private IEnumerable<int> QuayBuildings()
    {
        var walk=new AlpineMesh { UsePanelUVs=true };
        foreach(var (title,v,width) in new[]{
            ("Residence",610.4f,16f),("Bakery",597.8f,15.5f),("Hotel",584f,19f)})
        {
            var origin=Point(461.6f,v);
            var plot=new Lot(walk,origin,-East);
            Place(plot,title,kit=>
            {
                if(title=="Residence") kit.Residence();
                else if(title=="Bakery") kit.Bakery();
                else kit.Hotel();
            });
            yield return 0;
            townPlots.Add(plot.Offset(0,0,1.92f).Area(width,1,14.86f));
            if(title=="Residence")
            {
                TownSolid(plot.Offset(-1.14f,0,-1.33f),10.25f,3.47f,7.1f,title,true);
                TownSolid(plot.Offset(-.14f,3.84f,-1.44f),7.62f,2.84f,5.32f,title,true);
                TownSolid(plot.Offset(.38f,0,6.71f),6.94f,1.29f,.31f,"Garden wall");
                TownSolid(plot.Offset(-6.79f,0,6.71f),1.92f,1.29f,.31f,"Garden wall");
                TownSolid(plot.Offset(-1.14f,0,2.89f),10.24f,.55f,1.34f,"Veranda");
            }
            else if(title=="Bakery")
            {
                TownSolid(plot.Offset(2.89f,0,-.815f),6.45f,6.09f,8.33f,title,true);
                TownSolid(plot.Offset(-3.57f,0,-1.14f),6.47f,3.97f,7.18f,title,true);
                TownSolid(plot.Offset(-5.2f,0,5.17f),2.16f,.85f,1,"Cafe terrace");
                TownSolid(plot.Offset(4.81f,0,5.63f),2.16f,.85f,1,"Cafe terrace");
                Lettering(plot.At(-3.57f,3.44f,3.69f),plot.front,"M U G I   B A K E R Y",4.74f,.48f);
            }
            else
            {
                TownSolid(plot.Offset(0,0,-1.37f),16.65f,4.26f,7.96f,title,true);
                TownSolid(plot.Offset(-2.31f,4.32f,-1.49f),11.52f,9.18f,7.2f,title,true);
                TownSolid(plot.Offset(5.94f,4.27f,-1.165f),4.95f,11.93f,7.81f,title,true);
                TownSolid(plot.Offset(0,0,4.32f),6.87f,.39f,3.48f,"Lobby steps");
                Lettering(plot.At(5.25f,9.84f,3.23f),plot.front,"H\nO\nT\nE\nL",1.1f,7.08f);
                Lettering(plot.At(0,3.415f,6.968f),plot.front,"M I N A T O",3.66f,.38f);
            }
            // Keep one drivable plane under the paving joints, sloping down
            // over the kerb cut. It stops at the existing road's outer edge.
            void Span(float z,float y,float end,float h)
            {
                float a=width*.5f;
                float cut=title=="Residence" && end>9 ? 1.1f : 0;
                walk.Quad(plot.At(-a,y,z),plot.At(-a+cut,h,end),plot.At(a,h,end),plot.At(a,y,z),StoneTint);
            }
            Span(-5.5f,-.17f,-4,.093f);
            Span(-4,.093f,8.73f,.102f);
            Span(8.73f,.102f,9.35f,-.017f);
        }
        walk.SetPanelFinish(0,248);
        Bake(walk,"Quay pavement",joinery,1000,TireEffectSurface.Kind.Road);
        QuayJunctions();
        cropDraw=new TreeDraw[2,2];
        for(int kind=0;kind<2;kind++)
        for(int lod=0;lod<2;lod++)
        {
            var crop=Own(new HarbourKit(lod).CropMesh(kind==1));
            crop.UploadMeshData(true);
            cropDraw[kind,lod]=new TreeDraw(view,crop,joinery,lod==0);
        }
    }

    // Carry paint around the offset side streets, highway and hall.
    // The overlay has no collider. Its UVs carry the existing road shader's
    // edge distance, so line weight, wear and lighting match both approaches.
    private void QuayJunctions()
    {
        var markings=new AlpineMesh();
        const float half=2.65f, inset=.265f, reach=1.37f;
        // The painted line follows the flared edge of the existing ribbon.
        float flare=1.19f*Mathf.Pow(1-reach/2.9f,2);
        float start=flare*(1-inset/half)-inset;
        float slope=2*(flare/(2.9f-reach))*(1-inset/half);
        // The hall approach curves slightly. Project the nominal ends back
        // onto the actual sampled centreline before meeting the two tangents.
        var junctions=new Crossings(island);
        var approaches=island.roads.FindAll(r=>r.kind is Route.Village or Route.Highway &&
            r.path.Exists(s=>Mathf.Abs(V(s.p.z)-620)<6 && U(s.p.x)<495));
        var paths=approaches.ConvertAll(PavementSamples);
        Vector3 PaintEnd(Vector3 centre,Vector3 along,Vector3 across,float width,float crossWidth)
        {
            var desired=centre+along*(crossWidth+reach)+across*(width+start);
            for(int i=0;i<paths.Count;i++)
            {
                if(approaches[i].half!=width) continue;
                var path=paths[i];
                for(int j=1;j<path.Count;j++)
                {
                    var a=path[j-1]; var b=path[j];
                    if((a.p-centre).sqrMagnitude>36 || Mathf.Abs(Vector3.Dot(a.forward,along))<.95f) continue;
                    int sign=Vector3.Dot(a.right,across)>0 ? 1 : -1;
                    float Gap(Section s)
                    {
                        var mask=junctions.Mask(approaches[i],s);
                        return 4*(sign>0 ? mask.g : mask.r);
                    }
                    float l=Gap(a),r=Gap(b);
                    if((l-reach)*(r-reach)>0 || Mathf.Abs(l-r)<.001f) continue;
                    float x=sign*(width+flare*(1-inset/width)-inset);
                    var painted=Vector3.Lerp(a.At(x),b.At(x),(reach-l)/(r-l));
                    if((painted-desired).sqrMagnitude<.16f) return painted;
                }
            }
            return desired;
        }
        void Return(Vector3 centre,Vector3 a,Vector3 b,float width=half)
        {
            var p=PaintEnd(centre,a,b,width,half)+Up*.008f;
            var r=PaintEnd(centre,b,a,half,width)+Up*.008f;
            float run=Vector3.Dot(p-r,a+slope*b)/(1-slope*slope);
            var q=p+run*(-a+slope*b);
            Vector3 Edge(float t,float side)
            {
                var s=Vector3.Lerp(p,q,t);
                var e=Vector3.Lerp(q,r,t);
                var n=Vector3.Cross(Up,e-s).normalized;
                if(Vector3.Dot(n,a+b)<0) n=-n;
                return Vector3.Lerp(s,e,t)+n*side;
            }
            const float strip=.155f;
            for(int i=0;i<16;i++)
            {
                float t=i/16f,u=(i+1)/16f;
                float dx=Vector3.Cross(a,b).y<0 ? strip : -strip;
                markings.RoadQuad(Edge(t,-dx),Edge(u,-dx),Edge(u,dx),Edge(t,dx),
                    Up,Up,new Color(1,1,0,half/5),new Vector2(half-inset-dx,t),new Vector2(half-inset+dx,u),true);
            }
        }
        foreach(int s in new[]{-1,1})
        {
            Return(Point(452,620),North,s*East);
            Return(Point(454,620),-North,s*East);
            Return(Point(490,620),-East,s*North);
            Return(Point(442,620),s*North,East,Half);
        }
        // The junction mask clips the first/last dash to a few centimetres
        // on these two approaches. Finish those fragments as bare asphalt.
        void EndDash(Vector3 p,Vector3 direction)
        {
            var a=p+direction*3.83f+Up*.009f;
            var b=a+direction*.88f;
            var side=Vector3.Cross(Up,direction)*.26f;
            markings.RoadQuad(a-side,b-side,b+side,a+side,Up,Up,new Color(1,1,0,half/5),
                new Vector2(-.26f,0),new Vector2(.26f,.88f),true);
        }
        EndDash(Point(452,620),North);
        EndDash(Point(490,620),North);
        Bake(markings,"Quay junction markings",road,260);
        CornerWalks();
    }

    private void CornerWalks()
    {
        // Wrap the spare verge between the offset side streets and the quay,
        // then carry the shop walk around the turn opposite the town hall.
        var paving=new AlpineMesh { UsePanelUVs=true };
        void Apron(Vector3 centre,Vector3 along,float left,float right,float end)
        {
            const float radius=2.05f,edge=2.92f;
            Vector3 At(float x,float z)=>centre-East*x+along*z+Up*.026f;
            var mid=At((left+right)*.5f,(edge+end)*.5f);
            var previous=At(left,end);
            void Kerb(Vector3 next)
            {
                var a=previous; var b=next;
                if(Vector3.Cross(a-mid,b-mid).y<0) (a,b)=(b,a);
                paving.Triangle(mid,a,b,StoneTint);
                var outward=Vector3.Cross(b-a,Up).normalized;
                // Place the kerbstones inside the boundary.
                if(Vector3.Dot(outward,a-mid)>0) outward=-outward;
                var tangent=(b-a).normalized;
                paving.Box((a+b)*.5f+outward*.087f-Up*.064f,tangent,outward,
                    new Vector3((b-a).magnitude-.012f,.18f,.17f),Concrete);
                previous=next;
            }
            for(int i=0;i<=2;i++)
                Kerb(At(left,Mathf.Lerp(end,edge+radius,(i+1)/3f)));
            for(int s=-1;s<=1;s+=2)
            {
                float x=s<0 ? left+radius : right-radius;
                for(int j=s<0 ? 1 : 0;j<=8;j++)
                {
                    float angle=(s<0 ? 8-j : j)*Mathf.PI/16;
                    Kerb(At(x+s*radius*Mathf.Sin(angle),edge+radius*(1-Mathf.Cos(angle))));
                }
            }
            var endPoint=At(right,end);
            Kerb(endPoint);
            var first=At(left,end);
            if(Vector3.Cross(first-mid,endPoint-mid).y>0) paving.Triangle(mid,first,endPoint,StoneTint);
            else paving.Triangle(mid,endPoint,first,StoneTint);
            townPlots.Add(new Bounds(mid,new Vector3(right-left,1,end-edge)));
        }
        Apron(Point(454,620),-North,2.94f,11.28f,8.04f);
        Apron(Point(490,620),North,3.42f,10.89f,6.32f);
        paving.SetPanelFinish(0,254);
        Bake(paving,"Quay corner walks",joinery,750,TireEffectSurface.Kind.Road);
    }
    private static readonly Color32 StoneTint=new(153,147,131,255);
    private void DrawHarbourFlowers(Vector3 eye)
    {
        if(cropDraw==null) return;
        foreach(var (bounds,grain,plants) in beds)
        {
            float d=bounds.SqrDistance(eye);
            if(d>190*190 || !GeometryUtility.TestPlanesAABB(planes,bounds)) continue;
            var draw=cropDraw[grain ? 1 : 0,d<42*42 ? 0 : 1];
#if UNITY_EDITOR
            draw.PreviewCamera(view);
#endif
            foreach(var pose in plants) draw.Add(pose);
            draw.Flush();
        }
    }
}
