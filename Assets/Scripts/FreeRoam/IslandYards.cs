using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private void Parking(Lot l,AlpineMesh asphalt,float entrance,int pattern)
    {
        // Ten bays flank a clear seven metre aisle. The apron meets the road
        // just below the paint, above the shoulder and its grass transition.
        townPlots.Add(l.Offset(0,0,(entrance-9)*.5f).Area(18.4f,2,entrance+9));
        void Surface(float edge,float from,float to) =>
            asphalt.Quad(l.At(-edge,-.014f,from),l.At(-edge,-.014f,to),
                l.At(edge,-.014f,to),l.At(edge,-.014f,from),Color.black);
        Surface(9,-9,9);
        Surface(3.5f,9,entrance);
        l.Box(0,-.11f,-9,18,.51f,.28f,Concrete);
        for(int s=-1;s<=1;s+=2)
        {
            l.Box(s*9,-.11f,0,.23f,.51f,18,Concrete);
            l.Box(s*6.28f,-.11f,9,5.48f,.51f,.22f,Concrete);
            l.Box(s*8.38f,.006f,0,.11f,.014f,15.82f,Ivory);
            for(int i=0;i<=5;i++)
            {
                float z=(i-2.5f)*3.14f;
                l.Box(s*5.99f,.008f,z,4.84f,.014f,.106f,Ivory);
                if(i==5) continue;
                z+=1.57f;
                l.Box(s*8.03f,.066f,z,.27f,.15f,1.77f,Concrete);
                int id=i+(s>0 ? 5 : 0);
                if(((id*7+pattern*3)%10)>=6 || id==4) continue;
                Color paint=((id+pattern*2)%7) switch
                {
                    0=>Ivory,1=>Indigo,2=>Vermilion,3=>Steel,4=>Jade,5=>Ochre,_=>Slate
                };
                ParkedCar(new Lot(l.mesh,l.At(s*5.96f,0,z),l.right*(id%3==0 ? s : -s)),paint,(id+pattern)%4);
            }
        }
        Place(l,pattern%2==0 ? "Quay carport" : "Hill carport",kit=>kit.Carport(pattern%2==0));
        Lettering(l.At(4.25f,2.79f,8.81f),l.front,"P",1.12f,1.22f);
        TownSolid(l.Offset(4.25f,0,8.59f),.18f,3.3f,.18f,"Parking sign");
        TownSolid(l.Offset(-4.3f,0,8.45f),.76f,1.55f,.65f,"Ticket machine");
        for(int j=-2;j<=2;j++)
            TownSolid(l.Offset(8.69f,0,3.14f*j),.23f,3,.23f,"Carport post");
    }

    private void ParkedCar(Lot l,Color paint,int body)
    {
        bool van=body==1, pickup=body==2, hatch=body==3;
        float roof=van ? 1.98f : pickup ? 1.74f : hatch ? 1.58f : 1.39f;
        float nose=van || pickup ? 1.85f : 1.18f, back=pickup ? .18f : body==0 ? -1.37f : -1.94f;
        float topFront=nose-(van || pickup ? .29f : .69f), topBack=back+(body==0 ? .58f : .13f);
        TownSolid(l,1.76f,roof-.09f,4.02f,"Parked vehicle");
        l.Box(0,.34f,0,1.72f,.25f,4.12f,Charcoal);
        l.Box(0,.64f,0,1.82f,.53f,4.06f,paint);
        l.Box(0,.89f,0,1.77f,.09f,4,paint);
        Color tint=new Color32(45,74,92,255);
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*.85f;
            l.mesh.Quad(l.At(x,.92f,s>0 ? back : nose),l.At(s*.71f,roof,s>0 ? topBack : topFront),
                l.At(s*.71f,roof,s>0 ? topFront : topBack),l.At(x,.92f,s>0 ? nose : back),tint);
            l.Box(s*.56f,.66f,2.04f,.55f,.18f,.05f,Ivory);
            l.Box(s*.61f,.69f,-2.04f,.49f,.22f,.053f,Vermilion);
            l.Box(s*.94f,1.02f,nose-.3f,.23f,.14f,.22f,paint);
            l.Box(0,.42f,s*2.078f,.46f,.17f,.034f,Cream);
            l.Box(s*.92f,.78f,back+.52f,.04f,.052f,.23f,Steel);
            if(pickup) l.Box(s*.81f,1.03f,-.92f,.14f,.24f,2.1f,paint);
            if(!pickup) l.Box(s*.78f,(roof+.92f)*.5f,-.17f,.14f,roof-.92f,.136f,paint);
            for(int j=-1;j<=1;j+=2)
            {
                var hub=l.At(.955f*s,.323f,1.29f*j);
                var axis=l.right*s;
                Vector3 Spoke(int i) => Up*Cos(i*PI/6)+l.front*(s*Sin(i*PI/6));
                for(int i=0;i<12;i++)
                {
                    var a=Spoke(i); var b=Spoke(i+1);
                    var p=hub+a*.328f; var q=hub+b*.328f;
                    l.mesh.Quad(p,p-axis*.24f,q-axis*.24f,q,Charcoal);
                    l.mesh.Triangle(hub,p,q,Charcoal);
                    l.mesh.Triangle(hub+axis*.01f,hub+axis*.01f+a*.19f,hub+axis*.01f+b*.19f,Steel);
                }
            }
        }
        l.mesh.Quad(l.At(-.85f,.92f,nose),l.At(.85f,.92f,nose),l.At(.71f,roof,topFront),l.At(-.71f,roof,topFront),Glass);
        l.mesh.Quad(l.At(.85f,.92f,back),l.At(-.85f,.92f,back),l.At(-.71f,roof,topBack),l.At(.71f,roof,topBack),tint);
        l.Box(0,roof,(topFront+topBack)*.5f,1.49f,.1f,topFront-topBack+.11f,paint);
        l.Box(0,.62f,2.047f,.86f,.2f,.045f,Charcoal);
        if(pickup)
        {
            l.Box(0,.95f,-.93f,1.52f,.07f,1.98f,Slate);
            l.Box(0,1.03f,-1.97f,1.71f,.24f,.12f,paint);
        }
    }

    private void Barn(Lot l,bool dairy)
    {
        townPlots.Add(l.Offset(0,0,1.5f).Area(19,11,16));
        Place(l,dairy ? "South dairy" : "Hill granary",kit=>kit.Farm(dairy));
        Approach(l.Offset(-2.85f,0,0),5.68f,9.42f,.088f,13);
        TownSolid(l.Offset(-2.85f,0,0),11,5.75f,13,"Farm barn",true);
        TownSolid(l.Offset(6,0,-3),4.11f,10,4.11f,"Grain silo",true);
        TownSolid(l.Offset(5.92f,0,3.54f),4.36f,1.93f,2.36f,"Hay bales");
    }

    private void Field(Lot l,float w,float d,bool grain)
    {
        townPlots.Add(l.Area(w,1,d));
        l.Box(0,-.16f,0,w,.21f,d,Timber);
        for(int s=-1;s<=1;s+=2)
        {
            Fence(new Lot(l.mesh,l.At(s*w*.5f,0,0),l.right*s),d);
            if(s<0) Fence(l.Offset(0,0,-d*.5f),w);
            float length=(w-4)*.5f;
            Fence(l.Offset(s*(length*.5f+2),0,d*.5f),length);
        }
        int rows=FloorToInt((w-1)/1.48f);
        var plants=new System.Collections.Generic.List<Matrix4x4>();
        for(int i=0;i<rows;i++)
        {
            float x=(i-(rows-1)*.5f)*1.48f;
            var row=l.Offset(x,0,0);
            // Trapezoidal earth ridges, two staggered drills per ridge.
            float edge=d*.5f-.81f;
            for(int s=-1;s<=1;s+=2)
            {
                var a=row.At(.65f*s,-.06f,-edge);
                var b=row.At(.46f*s,.085f,-edge);
                var delta=row.front*(edge*2);
                l.mesh.Quad(a,b,b+delta,a+delta,Timber);
                for(float z=-edge+.31f;z<edge-.19f;z+=grain ? .51f : .385f)
                {
                    float phase=i*19+z*37+s*13;
                    var p=row.At(.242f*s+.055f*Sin(phase),.086f,z+.099f*s+.04f*Cos(phase));
                    var turn=Quaternion.Euler(0,phase*25,0);
                    plants.Add(Matrix4x4.TRS(p,turn,Vector3.one*((grain ? 1 : 1.62f)+.13f*Sin(phase*23))));
                }
            }
            l.mesh.Quad(row.At(-.46f,.085f,-edge),row.At(-.46f,.085f,edge),
                row.At(.46f,.085f,edge),row.At(.46f,.085f,-edge),new Color32(137,96,66,255));
        }
        beds.Add((l.Area(w,2,d),grain,plants.ToArray()));
    }

    private void Fence(Lot l,float length)
    {
        int count=CeilToInt(length/2.75f);
        for(int i=0;i<=count;i++)
            l.Box(length*((float)i/count-.5f),.45f,0,.14f,1.47f,.14f,Timber);
        for(int i=0;i<2;i++) l.Box(0,.42f+.54f*i,.1f,length,.14f,.088f,Cream);
        TownSolid(l,length,1.07f,.21f,"Field fence");
    }
}
