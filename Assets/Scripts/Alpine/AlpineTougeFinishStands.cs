using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private void SpectatorStand(Transform root, AlpineMesh mesh, AlpineMesh graphics, int side)
    {
        bool upper=side<0;
        float front=upper?7.65f:7.95f, back=upper?12.3f:11.3f;
        float start=upper?-9:-8, length=upper?15:12, center=start+length*.5f;
        float deck=upper?.36f:.4f;
        Vector3 At(float x,float y,float z) => new Vector3(x*side,y,z);
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
        {
            if(side>0) mesh.Quad(a,b,c,d,color);
            else mesh.Quad(a,d,c,b,color);
        }
        void Block(float x,float y,float z,float w,float h,float d,Color color) =>
            PadBox(mesh,At(x,y,z),new Vector3(w,h,d),color);
        // One continuous stepped profile. The old skirt and deck were solid
        // overlapping boxes, both ending at the exact height of the shoes.
        float end=start+length;
        void Tread(float x0,float x1,float bottom,float top)
        {
            Face(At(x0,top,start),At(x0,top,end),At(x1,top,end),At(x1,top,start),PaddockNavy);
            Face(At(x0,bottom,start),At(x0,bottom,end),At(x0,top,end),At(x0,top,start),PaddockSteel);
            Face(At(x0,-.36f,start),At(x0,top,start),At(x1,top,start),At(x1,-.36f,start),PaddockSteel);
            Face(At(x1,-.36f,end),At(x1,top,end),At(x0,top,end),At(x0,-.36f,end),PaddockSteel);
        }
        const float stairs=9.38f, landing=9.95f, high=1.1f;
        float lowerEnd=upper?stairs:back;
        Tread(front,lowerEnd,-.36f,deck);
        PadCollider(root,upper?"Left spectator terrace":"Right spectator terrace",
            At((front+lowerEnd)*.5f,(deck-.36f)*.5f,center),new Vector3(lowerEnd-front,deck+.36f,length));
        if(upper)
        {
            for(int i=0;i<4;i++)
            {
                float x0=Mathf.Lerp(stairs,landing,i/3f), x1=i==3?back:Mathf.Lerp(stairs,landing,(i+1)/3f);
                float top=Mathf.Lerp(deck,high,(i+1)*.25f);
                Tread(x0,x1,Mathf.Lerp(deck,high,i*.25f),top);
                PadCollider(root,i==3?"Upper spectator terrace":"Terrace step",
                    At((x0+x1)*.5f,(top-.36f)*.5f,center),new Vector3(x1-x0,top+.36f,length));
            }
        }
        float rearTop=upper?high:deck;
        Face(At(back,-.36f,start),At(back,rearTop,start),At(back,rearTop,end),At(back,-.36f,end),PaddockSteel);

        // Rising roof, cantilevered over the crowd so the front row has a
        // clear view through the safety rail. Open bays face the road.
        float eave=upper?4.1f:3.48f;
        int bays=upper?5:4;
        float step=length/bays;
        // A single two-sided roof, with no coincident reversed copy.
        Face(At(back+.19f,eave-.2f,start),At(front-.15f,eave+.3f,start),
            At(front-.15f,eave+.3f,end),At(back+.19f,eave-.2f,end),PaddockNavy);
        Block(front-.15f,eave+.16f,center,.16f,.35f,length,PaddockRed);
        Block(front-.15f,eave-.035f,center,.17f,.055f,length,PaddockPaper);
        for(int i=0;i<=bays;i++)
        {
            float z=start+i*step;
            Block(back-.15f,(eave-.21f)*.5f,z,.16f,eave-.21f,.15f,PaddockNavy);
            PadBeam(mesh,At(back-.15f,eave-.24f,z),At(front-.08f,eave+.22f,z),.115f,PaddockSteel);
            PadBeam(mesh,At(back-.15f,eave-1.12f,z),At(back-1.5f,eave-.08f,z),.115f,PaddockNavy);
            Block(front,deck+.51f,z,.115f,1.12f,.115f,PaddockInk);
            if(i==bays) continue;
            Block(front,deck+.34f,z+step*.5f,.14f,.67f,step-.08f,i%2==0?PaddockRed:PaddockNavy);
            // Directional stripes on the crowd boards are visible along the approach.
            for(int j=0;j<3;j++)
            {
                float mark=z+.66f+j*.39f;
                PadBeam(graphics,At(front-.086f,deck+.14f,mark),
                    At(front-.086f,deck+.54f,mark+.27f),.13f,PaddockPaper);
            }
        }
        Block(front,deck+1.04f,center,.092f,.085f,length,PaddockSteel);
        Block(front,deck+.71f,center,.087f,.065f,length,PaddockPaper);
        Block(back-.12f,rearTop+1,center,.095f,.09f,length,PaddockNavy);
        foreach(float z in new[]{start,start+length})
        {
            // Rails follow the two levels. Keep the end boards outside the
            // deck profile so their caps never coincide with a tread.
            float edge=z+(z==start?-.065f:.065f);
            void EndRail(float x0,float x1,float y)
            {
                float mid=(x0+x1)*.5f;
                Block(mid,y+.34f,edge,x1-x0,.78f,.105f,PaddockNavy);
                Block(mid,y+1.04f,edge,x1-x0,.085f,.1f,PaddockSteel);
                Block(mid,y+.76f,edge,x1-x0,.08f,.12f,PaddockRed);
                for(float x=x0+.35f;x<x1;x+=.55f)
                    Block(x,y+.55f,edge,.06f,1.08f,.06f,PaddockSteel);
            }
            EndRail(front,lowerEnd,deck);
            if(upper)
            {
                EndRail(landing,back,high);
                PadBeam(mesh,At(stairs,deck+1.04f,edge),At(landing,high+1.04f,edge),.085f,PaddockSteel);
                PadBeam(mesh,At(stairs,deck+.76f,edge),At(landing,high+.76f,edge),.08f,PaddockRed);
                Block(stairs,deck+.52f,edge,.085f,1.08f,.09f,PaddockNavy);
                Block(landing,high+.52f,edge,.085f,1.08f,.09f,PaddockNavy);
            }
            PadBeam(mesh,At(back+.19f,eave-.2f,z),At(front-.15f,eave+.3f,z),.18f,PaddockRed);
        }
        PadCollider(root,upper?"Left crowd safety barrier":"Right crowd safety barrier",
            At(front,deck+.5f,center),new Vector3(.28f,1.08f,length));
        // Modular crash barriers with interlocking feet and recessed reflectors.
        for(int i=0;i<5;i++)
        {
            float z=-10.9f+i*1.94f;
            Color paint=i%2==0?PaddockRed:PaddockPaper;
            Block(6.63f,.24f,z,.76f,.48f,1.91f,paint);
            Block(6.63f,.59f,z,.51f,.36f,1.91f,paint);
            Block(6.63f,.79f,z,.54f,.06f,1.87f,paint*.84f);
            Block(6.34f,.62f,z,.07f,.13f,.52f,PaddockInk);
            PadBox(graphics,At(6.3f,.62f,z),new Vector3(.015f,.065f,.36f),PaddockGold);
        }
        PadCollider(root,"Finish approach safety blocks",At(6.63f,.41f,-7.02f),new Vector3(.76f,.82f,9.7f));
    }

#if UNITY_EDITOR
    // An open scene can receive OnEnable after script reload with the new
    // fields still empty, before the editor's course builder has run.
    public bool BindFinishWallMeshes()
    {
        foreach(var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/UI/MainMenu/Sakura Parking Lot.asset"))
        {
            if(asset is not Mesh mesh) continue;
            switch(mesh.name)
            {
                case "North wall": finishWall=mesh; break;
                case "Concrete pier": finishPier=mesh; break;
                case "Downpipe": finishDownpipe=mesh; break;
                case "Wall light": finishSconce=mesh; break;
            }
        }
        return finishWall && finishPier && finishDownpipe && finishSconce;
    }
#endif

    private void ParkingWall(Transform root, Vector3 origin, Vector3 along, float length, bool low,
        bool startPier=true, bool endPier=false)
    {
        var wall=new GameObject("Sakura parking wall",typeof(MeshFilter),typeof(MeshRenderer));
        wall.transform.SetParent(root,false);
        // Sink the lower course at the lake instead of compressing the fixtures.
        wall.transform.SetLocalPositionAndRotation(origin-Vector3.up*(low?.49f:0),
            Quaternion.LookRotation(Vector3.Cross(along,Vector3.up)));
        wall.GetComponent<MeshFilter>().sharedMesh=ParkingWallMesh(length,startPier,endPier);
        wall.GetComponent<MeshRenderer>().sharedMaterial=tougeMapleMaterial;
        SetFlag(wall.transform,"_PaddockInk",1);
    }

    // Combine once per run so teardown owns only the generated mesh.
    private Mesh ParkingWallMesh(float length, bool startPier, bool endPier)
    {
        const int spans=7;
        float width=finishWall && finishWall.isReadable ? finishWall.bounds.size.x : 0;
        if(width<=.001f)
        {
            // A missing source in a player or during reimport must not leave
            // an invisible perimeter collider or interrupt course startup.
            var barrier=new AlpineMesh { UsePanelUVs=true };
            PadBox(barrier,new Vector3(length*.5f,.65f,0),new Vector3(length,1.3f,.18f),PaddockSteel);
            PadBox(barrier,new Vector3(length*.5f,1.34f,0),new Vector3(length,.08f,.24f),PaddockPaper);
            return barrier.ToMesh("Finish perimeter fallback");
        }
        int runs=Mathf.Max(1,Mathf.RoundToInt(length/width));
        float pitch=length/(runs*spans);
        var parts=new List<CombineInstance>();
        void Add(Mesh source, float x, float y=0, float z=0, float stretch=1)
        {
            if(!source || !source.isReadable) return;
            parts.Add(new CombineInstance { mesh=source, transform=Matrix4x4.TRS(
                new Vector3(x,y,z), Quaternion.identity, new Vector3(stretch,1,1)) });
        }
        for(int run=0;run<runs;run++)
        {
            float start=run*spans*pitch;
            Add(finishWall,start+spans*pitch*.5f,0,0,spans*pitch/width);
            for(int j=0;j<spans;j++)
            {
                float joint=start+j*pitch;
                if(joint>0 || startPier) Add(finishPier,joint);
                if(j==1 || j==3 || j==6) Add(finishDownpipe,joint+.182f,0,-.139f);
                Add(finishSconce,joint+pitch*.5f+.35f,1.106f,-.111f);
            }
        }
        if(endPier) Add(finishPier,length);
        var combined=new Mesh { name="Sakura parking wall" };
        combined.CombineMeshes(parts.ToArray());
        return combined;
    }

    private static void ParkingMarkings(AlpineMesh paint, AlpineMesh mesh)
    {
        void Bay(float x,float z,float width)
        {
            for(int side=-1;side<=1;side+=2)
            {
                RoadMark(paint,x+side*width*.5f,z,.105f,5.7f,PaddockPaper);
                RoadMark(paint,x+side*(width*.5f-.25f),z-2.79f,.395f,.12f,PaddockPaper);
                PadBox(mesh,new Vector3(x+side*.76f,.216f,z+2.44f),new Vector3(.86f,.17f,.26f),PaddockSteel);
                PadBox(mesh,new Vector3(x+side*.76f,.24f,z+2.3f),new Vector3(.48f,.08f,.029f),PaddockGold);
            }
            RoadMark(paint,x,z+2.85f,width-.1f,.105f,PaddockPaper);
        }
        for(int i=0;i<3;i++) Bay(-16+i*4.1f,14,3.78f);
        for(int i=0;i<4;i++)
        {
            float x=-13+i*8.5f;
            Bay(x,33,5.4f);
            for(int j=0;j<6;j++)
            {
                Vector3 a=new Vector3(x-3.9f,PaddockPaintHeight,30.4f+j*.86f);
                Vector3 b=a+new Vector3(.94f,0,.63f);
                paint.Quad(a,a+Vector3.forward*.115f,b+Vector3.forward*.115f,b,PaddockGold);
            }
        }
        Bay(15,7,4.5f);
        for(int i=0;i<9;i++) RoadMark(paint,3.55f,5+i*2.5f,.12f,1.35f,PaddockGold);
        for(int i=0;i<2;i++)
        {
            Vector3 p=new Vector3(.2f,PaddockPaintHeight,10+i*11);
            RoadMark(paint,p.x,p.z-.65f,.24f,1.3f,PaddockPaper);
            paint.Triangle(p-Vector3.right*.75f,p+Vector3.forward*1.28f,p+Vector3.right*.75f,PaddockPaper);
        }
    }

    private void PaddockShelter(Transform root, AlpineMesh mesh, AlpineMesh lit)
    {
        const float left=-17.25f, pitch=8.5f;
        for(int i=0;i<=4;i++)
        {
            float x=left+i*pitch;
            foreach(float z in new[]{29.6f,36.6f})
            {
                PadBox(mesh,new Vector3(x,1.83f,z),new Vector3(.21f,3.4f,.21f),PaddockNavy);
                PadBox(mesh,new Vector3(x,.54f,z),new Vector3(.41f,.84f,.41f),PaddockRed);
                PadBox(mesh,new Vector3(x,1,z),new Vector3(.43f,.12f,.43f),PaddockPaper);
                PadCollider(root,"Pit shelter support",new Vector3(x,1.8f,z),new Vector3(.41f,3.4f,.41f));
                for(int side=-1;side<=1;side+=2)
                    if(i+side>=0 && i+side<=4)
                        PadBeam(mesh,new Vector3(x,2.45f,z),new Vector3(x+side*1.14f,3.42f,z),.115f,PaddockSteel);
            }
            if(i==4) continue;
            float mid=x+pitch*.5f;
            PadBox(mesh,new Vector3(mid,3.54f,33),new Vector3(pitch,.19f,8.7f),PaddockNavy);
            PadBox(mesh,new Vector3(mid,3.31f,28.64f),new Vector3(pitch,.57f,.18f),PaddockInk);
            PadBox(mesh,new Vector3(mid,3.62f,28.6f),new Vector3(pitch,.095f,.32f),PaddockRed);
            PadBox(mesh,new Vector3(x+1,3.31f,28.52f),new Vector3(1.78f,.57f,.09f),PaddockRed);
            PaddockLabel(root,"0"+(i+1),new Vector3(x+1,3.31f,28.44f),new Vector2(1.6f,.54f),6);
            PadBox(lit,new Vector3(mid,3.08f,29.1f),new Vector3(3.2f,.06f,.16f),PaddockPaper);
            if (Application.isPlaying)
                GetComponent<WeatherManager>()?.RegisterLamp(root, WeatherManager.LampKind.Canopy,
                    new Vector3(mid,3,29.1f), Vector3.down + Vector3.forward * .4f);
            for(int j=0;j<8;j++)
                PadBox(mesh,new Vector3(x+j*pitch/8,3.655f,33),new Vector3(.06f,.06f,8.67f),PaddockSteel);
        }
    }
}
