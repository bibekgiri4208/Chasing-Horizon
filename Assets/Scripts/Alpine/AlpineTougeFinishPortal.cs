using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    // Local X is across the stripe. The driver approaches from negative Z.
    private static void RoadMark(AlpineMesh mesh, float x, float z, float width, float length, Color color)
    {
        Vector3 p = new Vector3(x, PaddockPaintHeight, z);
        Vector3 a = Vector3.right * (width * .5f), b = Vector3.forward * (length * .5f);
        mesh.Quad(p-a-b, p-a+b, p+a+b, p+a-b, color);
    }

    private static void FinishStripe(AlpineMesh paint)
    {
        // Flat paint, not individual raised blocks. UV0 stays in paddock metres
        // across adjacent checks so both tyre paths wear through continuously.
        const float cell = .4f;
        for (int row = 0; row < 4; row++)
            for (int column = 0; column < 30; column++)
                RoadMark(paint, (column-14.5f)*cell, (row-1.5f)*cell, cell, cell,
                    ((row+column)&1) == 0 ? Color.white : PaddockInk);
        for (int side = -1; side <= 1; side += 2)
        {
            RoadMark(paint, 0, side*.86f, 12, .12f, PaddockPaper);
            RoadMark(paint, 0, side*1.01f, 12, .09f, PaddockRed);
            RoadMark(paint, side*6.03f, 0, .06f, 1.84f, PaddockPaper);
        }
    }

    // Eight-sided chamfered extrusions give the portal its folded plate edges.
    private static void Fascia(AlpineMesh mesh, Vector3 p, float w, float h, float depth, float bevel, Color color)
    {
        float x=w*.5f, y=h*.5f;
        Vector3[] rim = {
            new(-x+bevel,-y,0), new(-x,-y+bevel,0), new(-x,y-bevel,0), new(-x+bevel,y,0),
            new(x-bevel,y,0), new(x,y-bevel,0), new(x,-y+bevel,0), new(x-bevel,-y,0)
        };
        Vector3 f=Vector3.forward*(depth*.5f);
        for(int i=0;i<rim.Length;i++)
        {
            Vector3 a=p+rim[i], b=p+rim[(i+1)%rim.Length];
            mesh.Triangle(p-f,a-f,b-f,color);
            mesh.Triangle(p+f,b+f,a+f,color);
            mesh.Quad(a-f,a+f,b+f,b-f,color*.8f);
        }
    }

    private void FinishPortal(Transform root, AlpineMesh mesh, AlpineMesh graphics)
    {
        // Box truss with four chords, gussets and a separate back face.
        for (int side=-1;side<=1;side+=2)
        {
            float x=side*6.82f;
            PadCollider(root,"Finish gantry upright",new Vector3(x,3,0),new Vector3(1.38f,6,1.36f));
            PadBox(mesh,new Vector3(x,.41f,0),new Vector3(1.46f,.6f,1.48f),PaddockInk);
            PadBox(mesh,new Vector3(x,.72f,0),new Vector3(1.4f,.13f,1.44f),PaddockSteel);
            for(int face=-1;face<=1;face+=2)
            {
                float z=face*.44f;
                PadBeam(mesh,new Vector3(0,6.25f,z),new Vector3(side*7.2f,6.25f,z),.115f,PaddockSteel);
                for(int i=0;i<12;i++)
                {
                    float a=(side<0?-7.2f:0)+.6f*i;
                    PadBeam(mesh,new Vector3(a,i%2==0?5.66f:6.25f,z),
                        new Vector3(a+.6f,i%2==0?6.25f:5.66f,z),.074f,PaddockSteel);
                }
                for(int edge=-1;edge<=1;edge+=2)
                {
                    float leg=x+edge*.45f;
                    PadBeam(mesh,new Vector3(leg,.65f,z),new Vector3(leg,6.3f,z),.145f,PaddockSteel);
                    for(int i=0;i<6;i++)
                        PadBeam(mesh,new Vector3(leg,.8f+i*.9f,z),new Vector3(leg,1.7f+i*.9f,-z),.075f,PaddockSteel);
                }
                PadBeam(mesh,new Vector3(x,3.15f,z),new Vector3(x-side*1.8f,4.96f,z),.22f,PaddockNavy);
                Fascia(mesh,new Vector3(x,2.79f,face*.55f),1.25f,4.22f,.17f,.18f,PaddockInk);
                Fascia(mesh,new Vector3(x,2.84f,face*.66f),1.06f,3.86f,.09f,.15f,PaddockRed);
                for(int j=0;j<3;j++)
                {
                    Vector3 tip=new Vector3(x,1.48f+j*.39f,face*.724f);
                    for(int k=-1;k<=1;k+=2)
                    {
                        Vector3 a=tip+Vector3.right*(k*.42f), b=tip+Vector3.up*.21f;
                        Vector3 stripe=Vector3.up*.126f;
                        if(k==face) graphics.Quad(a,a+stripe,b+stripe,b,PaddockPaper);
                        else graphics.Quad(b,b+stripe,a+stripe,a,PaddockPaper);
                    }
                }
                Fascia(mesh,new Vector3(x,3.25f,face*.73f),.72f,1.18f,.13f,.11f,PaddockInk);
                for(int j=0;j<3;j++)
                    Fascia(graphics,new Vector3(x,2.92f+j*.33f,face*.806f),.49f,.17f,.04f,.055f,
                        j==2?PaddockPaper:PaddockGold);
            }
            FloodlightHead(root,mesh,graphics,new Vector3(x-side*1.42f,6.71f,0),0,.76f);
        }
        Fascia(mesh,new Vector3(0,5.02f,0),15.15f,1.89f,1.24f,.38f,PaddockInk);
        for(int face=-1;face<=1;face+=2)
        {
            Fascia(mesh,new Vector3(0,5.02f,face*.66f),14.93f,1.69f,.12f,.31f,PaddockRed);
            Fascia(mesh,new Vector3(0,5.02f,face*.74f),9.35f,1.75f,.16f,.31f,PaddockPaper);
            Fascia(mesh,new Vector3(0,5.02f,face*.83f),9.13f,1.57f,.07f,.25f,PaddockNavy);
            PaddockLabel(root,"FINISH",new Vector3(0,5.08f,face*.9f),new Vector2(8,1.52f),16.8f,face<0?0:180);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*5.99f;
                for(int i=0;i<5;i++)
                    for(int j=0;j<3;j++)
                        if((i+j)%2==0)
                        {
                            Vector3 p=new Vector3(x+.37f*(i-2)+.08f*(j-1),5.02f+.37f*(j-1),face*.739f);
                            Vector3 r=Vector3.right*.185f, u=new Vector3(.04f,.185f,0);
                            if(face>0) r=-r;
                            graphics.Quad(p-r-u,p-r+u,p+r+u,p+r-u,PaddockPaper);
                        }
            }
        }
        Fascia(mesh,new Vector3(0,6.22f,0),6.28f,.67f,1.53f,.16f,PaddockRed);
        PaddockLabel(root,"CHASING HORIZON",new Vector3(0,6.26f,-.81f),new Vector2(6,.58f),5.45f);
    }

    private static void Mast(AlpineMesh mesh, Vector3 p, float height, float radius, Color color)
    {
        Vector3 top=p+Vector3.up*height;
        for(int i=0;i<8;i++)
        {
            float a=i*Mathf.PI/4, b=(i+1)*Mathf.PI/4;
            Vector3 v=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius;
            Vector3 w=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*radius;
            mesh.Quad(p+v,top+v*.68f,top+w*.68f,p+w,color);
        }
    }

    private static void FloodlightHead(Transform root, AlpineMesh mesh, AlpineMesh lit, Vector3 p, float yaw, float scale)
    {
        Quaternion rotation=Quaternion.Euler(0,yaw,0)*Quaternion.Euler(-18,0,0);
        Vector3 right=rotation*Vector3.right, up=rotation*Vector3.up, forward=rotation*Vector3.forward;
        if (Application.isPlaying)
            root.GetComponentInParent<WeatherManager>(true)?.RegisterLamp(root, WeatherManager.LampKind.Flood,
                p-forward*(.22f*scale), -forward + Vector3.down*.7f);
        void Plate(AlpineMesh target, Vector3 local, Vector3 size, Color color)
        {
            Vector3 c=p+rotation*local*scale;
            Vector3 x=right*size.x*scale*.5f, y=up*size.y*scale*.5f, z=forward*size.z*scale*.5f;
            target.Quad(c-x-y-z,c-x+y-z,c+x+y-z,c+x-y-z,color);
            if(size.z<=0) return;
            target.Quad(c+x-y+z,c+x+y+z,c-x+y+z,c-x-y+z,color);
            target.Quad(c-x+y-z,c-x+y+z,c+x+y+z,c+x+y-z,color);
            target.Quad(c-x-y+z,c-x-y-z,c+x-y-z,c+x-y+z,color);
            target.Quad(c-x-y+z,c-x+y+z,c-x+y-z,c-x-y-z,color);
            target.Quad(c+x-y-z,c+x+y-z,c+x+y+z,c+x-y+z,color);
        }
        Plate(mesh,Vector3.zero,new Vector3(2.12f,1.08f,.26f),PaddockInk);
        Plate(mesh,new Vector3(0,.56f,-.12f),new Vector3(2.22f,.065f,.55f),PaddockSteel);
        for(int i=-4;i<=4;i++)
            Plate(mesh,new Vector3(i*.22f,0,.16f),new Vector3(.055f,.84f,.11f),PaddockNavy);
        for(int i=-1;i<=1;i++)
            for(int j=-1;j<=1;j+=2)
            {
                var c=new Vector3(i*.68f,j*.25f,-.15f);
                Plate(mesh,c,new Vector3(.63f,.46f,.07f),PaddockSteel);
                Plate(lit,c+Vector3.back*.04f,new Vector3(.54f,.37f,0),PaddockGold);
                for(int k=-1;k<=1;k+=2)
                    Plate(lit,c+new Vector3(k*.132f,0,-.047f),new Vector3(.235f,.31f,0),new Color(1,.99f,.88f,0));
            }
        for(int side=-1;side<=1;side+=2)
            PadBeam(mesh,p+right*(side*.91f*scale)+forward*.18f*scale,
                p-Vector3.up*(.83f*scale),.12f*scale,PaddockSteel);
    }

    private static void Floodlight(Transform root, AlpineMesh mesh, AlpineMesh lit, Vector3 p, float height, float yaw)
    {
        PadCollider(root,"Floodlight footing",p+Vector3.up*.6f,new Vector3(.74f,1.2f,.74f));
        PadBox(mesh,p+Vector3.up*.32f,new Vector3(.8f,.64f,.8f),PaddockSteel);
        PadBox(mesh,p+Vector3.up*.68f,new Vector3(.62f,.1f,.62f),PaddockInk);
        Mast(mesh,p,height,.18f,PaddockSteel);
        Mast(mesh,p+Vector3.up*.7f,1.4f,.235f,PaddockNavy);
        for(int i=0;i<3;i++)
            Mast(mesh,p+Vector3.up*(.98f+i*.29f),.115f,.25f,PaddockGold);
        for(int i=0;i<3;i++)
            PadBox(mesh,p+Vector3.up*(height-1-i*2),new Vector3(.32f,.12f,.32f),PaddockNavy);
        FloodlightHead(root,mesh,lit,p+Vector3.up*height,yaw,1.3f);
    }

    private void PaddockFlags(Transform root, AlpineMesh poles)
    {
        if (!finishFlagMaterial) return;
        var cloth = new AlpineMesh();
        const int columns=24, rows=6;
        for(int i=0;i<columns;i++)
            for(int j=0;j<rows;j++)
            {
                Vector2 lo=new Vector2((float)i/columns,(float)j/rows);
                Vector2 hi=new Vector2((float)(i+1)/columns,(float)(j+1)/rows);
                Vector3 a=new Vector3(lo.x*2.16f,lo.y*1.08f,0);
                Vector3 b=new Vector3(hi.x*2.16f,hi.y*1.08f,0);
                cloth.Quad(a,new Vector3(a.x,b.y,0),b,new Vector3(b.x,a.y,0),PaddockRed);
                cloth.SetLastQuadUV(lo,hi);
            }
        void Flag(float x, float z, float height, float yaw, float scale)
        {
            var pole=new Vector3(x,0,z);
            Mast(poles,pole,height,.067f,PaddockSteel);
            if(z>0)
            {
                PadBox(poles,pole+Vector3.up*.27f,new Vector3(.62f,.28f,.62f),PaddockNavy);
                PadBox(poles,pole+Vector3.up*.46f,new Vector3(.46f,.12f,.46f),PaddockRed);
                PadCollider(root,"Festival flag base",pole+Vector3.up*.65f,new Vector3(.55f,1.03f,.55f));
            }
            PadBox(poles,pole+Vector3.up*height,Vector3.one*.15f,PaddockGold);
            Quaternion rotation=Quaternion.Euler(0,yaw,0);
            Vector3 attachment=pole+Vector3.up*(height-.19f-1.08f*scale);
            for(int i=0;i<3;i++)
                PadBox(poles,attachment+Vector3.up*(.05f+i*.49f)*scale,new Vector3(.15f,.062f,.15f),PaddockInk);
            var sheet=cloth.Bake("Chasing Horizon - race flag",root,finishFlagMaterial);
            sheet.transform.SetLocalPositionAndRotation(attachment+rotation*Vector3.right*.062f,rotation);
            sheet.transform.localScale=Vector3.one*scale;
            // Include the full shader-driven billow in camera and shadow culling.
            var filter=sheet.GetComponent<MeshFilter>();
            Bounds bounds=filter.sharedMesh.bounds;
            bounds.Expand(new Vector3(.15f,.34f,.42f));
            filter.sharedMesh.bounds=bounds;
        }
        if (sakuraPass)
        {
            Flag(-11.6f,-9.5f,6.32f,-12,1.35f);
            Flag(11.6f,-9.5f,5.45f,168,1.35f);
            Flag(-10.5f,8.4f,4.1f,-18,1.23f);
            Flag(10.5f,8.4f,4.1f,198,1.23f);
            return;
        }
        Flag(-11.25f,-9.5f,6.32f,-12,1.35f);
        Flag(7.92f,-8.6f,5.45f,12,1.35f);
        Flag(-8.1f,8.4f,4.1f,-18,1.23f);
        Flag(5.55f,8.4f,4.1f,8,1.23f);
        Flag(-20,25,5.1f,-38,1.25f);
        Flag(19,14,5.1f,37,1.25f);
    }
}
