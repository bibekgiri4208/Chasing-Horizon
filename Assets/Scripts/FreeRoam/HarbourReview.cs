using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Island;

public sealed partial class FreeRoamWorld
{
    internal bool retainHarbourMeshes;
    private Material joinery,harbourInk;
    private HarbourShade shelter;
    private readonly List<(Bounds bounds,bool grain,Matrix4x4[] plants)> beds=new();
    private TreeDraw[,] cropDraw;

    private sealed partial class HarbourKit
    {
        internal Mesh Build(string title,bool outlined=false)
        {
            if(outlined) m.PreparePropInk();
            return m.FinishPanels(title);
        }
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
    private const float NearHeight=.36f, MiddleHeight=.126f;
    private sealed class BuildingView
    {
        internal LODGroup group;
        internal Renderer[] renderers;
        internal Bounds bounds;
        internal bool hidden,far;
        internal Vector3 centre;
        internal float size;
        internal int level=-1;
    }
    private readonly List<BuildingView> buildings=new();
    private Material[] inkedPanels,plainPanels,remotePanels;
    private float inkReach;

    // Preserve all three meshes and their shadows. Beyond both the SSAO
    // volume and the last possible ink pixel, only the colour pass is needed.
    private void CullBuildings(Vector3 eye,float reach,bool aboveGround)
    {
        float distance=Mathf.Max(reach,inkReach+3);
        foreach(var b in buildings)
        {
            bool hidden=aboveGround && island.HiddenTile(eye,b.bounds);
            if(hidden!=b.hidden)
            {
                b.hidden=hidden;
                foreach(var r in b.renderers) r.forceRenderingOff=hidden;
            }
            if(hidden) continue;
            bool far=b.bounds.SqrDistance(eye)>distance*distance;
            if(far==b.far) continue;
            b.far=far;
            for(int i=0;i<b.renderers.Length;i++)
                b.renderers[i].sharedMaterials=far ? remotePanels : i<2 ? inkedPanels : plainPanels;
        }
    }

    // A small chase-camera movement or FOV change at a threshold must not
    // alternate two meshes every frame. Hold the current detail level within
    // a band on either side. Unity still handles distant culling and previews.
    internal static int HarbourLevel(float height,int previous)
    {
        if(height<MiddleHeight*.5f) return -1;
        if(height>=NearHeight*(previous==0 ? .90f : 1.10f)) return 0;
        if(height>=MiddleHeight*(previous is 0 or 1 ? .90f : 1.10f)) return 1;
        return 2;
    }
    private void UpdateHarbourLevels()
    {
        var eye=view.transform.position;
        float scale=.5f*QualitySettings.lodBias/Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
        foreach(var b in buildings)
        {
            float height=scale*b.size/Mathf.Max(.01f,Vector3.Distance(eye,b.centre));
            int level=HarbourLevel(height,b.level);
            if(b.level==level) continue;
            b.group.ForceLOD(level);
            b.level=level;
        }
    }
    private void Place(Lot plot,string title,System.Action<HarbourKit> build)
    {
        if(!designs.TryGetValue(title,out var design))
        {
            designs.Add(title,design=new Design());
            for(int i=0;i<3;i++)
            {
                var kit=new HarbourKit(i,plot.scale);
                build(kit);
                var mesh=Own(kit.Build(title+" LOD "+i,i<2));
                if(!retainHarbourMeshes) mesh.UploadMeshData(true);
                design.meshes[i]=mesh;
                if(i!=0) continue;
                design.shade=kit.shade;
                design.flowers=kit.flowers;
            }
        }
        var root=Child(title);
        root.transform.SetPositionAndRotation(plot.centre,Quaternion.LookRotation(plot.front));
        root.transform.localScale=Vector3.one*plot.scale;
        var group=root.AddComponent<LODGroup>();
        var levels=new LOD[3];
        var renderers=new Renderer[3];
        var envelope=new Bounds(plot.centre,Vector3.zero);
        for(int i=0;i<levels.Length;i++)
        {
            var mesh=design.meshes[i];
            var go=Child(mesh.name);
            go.transform.SetParent(root.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=i<2 ? inkedPanels : plainPanels;
            renderers[i]=renderer;
            envelope.Encapsulate(renderer.bounds);
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            levels[i]=new LOD(i==0 ? NearHeight : i==1 ? MiddleHeight : .012f,new Renderer[]{renderer});
        }
        group.SetLODs(levels);
        group.RecalculateBounds();
        var pose=root.transform.localToWorldMatrix;
        if(Application.isPlaying)
            buildings.Add(new BuildingView { group=group,renderers=renderers,bounds=envelope,
                size=group.size*plot.scale,centre=pose.MultiplyPoint3x4(group.localReferencePoint) });
        if(shelter!=null)
        foreach(var (b,weight) in design.shade)
        {
            var size=b.size*plot.scale;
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
            var street=new Lot(walk,origin,-East);
            var plot=street.Scaled(title=="Bakery" ? ShopScale : HomeScale,QuayLevel);
            Place(plot,title,kit=>
            {
                if(title=="Residence") kit.Residence();
                else if(title=="Bakery") kit.Bakery();
                else kit.Hotel();
            });
            yield return 0;
            townPlots.Add(street.Offset(0,0,1.92f).Area(width,1,14.86f));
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
                BuildingSign(plot.Offset(-3.57f,3.44f,3.69f),"M U G I   B A K E R Y",4.74f,.48f);
            }
            else
            {
                TownSolid(plot.Offset(0,0,-1.37f),16.65f,4.26f,7.96f,title,true);
                TownSolid(plot.Offset(-2.31f,4.32f,-1.49f),11.52f,9.18f,7.2f,title,true);
                TownSolid(plot.Offset(5.94f,4.27f,-1.165f),4.95f,11.93f,7.81f,title,true);
                TownSolid(plot.Offset(0,0,4.32f),6.87f,.39f,3.48f,"Lobby steps");
                BuildingSign(plot.Offset(5.25f,9.84f,3.23f),"H\nO\nT\nE\nL",1.1f,7.08f);
                BuildingSign(plot.Offset(0,3.415f,6.968f),"M I N A T O",3.66f,.38f);
            }
            // Keep one drivable plane under the paving joints, sloping down
            // over the kerb cut. It stops at the existing road's outer edge.
            void Span(float z,float y,float end,float h)
            {
                float a=width*.5f;
                float cut=title=="Residence" && end>9 ? 1.1f : 0;
                walk.Quad(street.At(-a,y,z),street.At(-a+cut,h,end),street.At(a,h,end),street.At(a,y,z),StoneTint);
            }
            Span(-5.5f,-.17f,-4,.093f);
            Span(-4,.093f,8.73f,.102f);
            Span(8.73f,.102f,9.35f,-.017f);
        }
        walk.SetPanelFinish(0,248);
        Bake(walk,"Quay pavement",joinery,1000,TireEffectSurface.Kind.Road);
        cropDraw=new TreeDraw[2,2];
        for(int kind=0;kind<2;kind++)
        for(int lod=0;lod<2;lod++)
        {
            var crop=Own(new HarbourKit(lod).CropMesh(kind==1));
            crop.UploadMeshData(true);
            cropDraw[kind,lod]=new TreeDraw(view,crop,joinery,lod==0);
        }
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
        }
        for(int kind=0;kind<2;kind++)
        for(int lod=0;lod<2;lod++) cropDraw[kind,lod].Flush();
    }
}
