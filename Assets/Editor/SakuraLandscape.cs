using UnityEngine;
using static UnityEngine.Mathf;
using static ParkingMesh;

public sealed partial class SakuraParkingLot
{
    void Landscape(Transform bays)
    {
        var garden = Group(root,"Gardens");
        Prop(garden,"Village green",Vector3.zero,m => m.Box(0,-.134f,0,46,.24f,46,0x66803d));
        Prop(garden,"Approach road",Vector3.zero,m =>
        {
            m.Box(0,-.058f,-4.48f,34,.112f,2.96f,0x5c5368 | Aggregate);
            // Join the actual rotated front edge of the bays to the roadside
            // planters, so there are no grass wedges across the driveway.
            Vector3 Edge(float x) => root.InverseTransformPoint(bays.TransformPoint(new Vector3(x,0,Front)));
            var a=Edge(Left);
            var b=Edge(Right);
            var c=new Vector3(4.3f,-.002f,-3);
            var d=new Vector3(-2.53f,-.002f,-3);
            m.Quad(a,b,c,d,0x766479 | Aggregate);
            m.Quad(a,d,d-Vector3.up*.05f,a-Vector3.up*.05f,0x514555);
            m.Quad(c,b,b-Vector3.up*.05f,c-Vector3.up*.05f,0x514555);
            for (int i=-10;i<=10;i++)
            {
                m.Box(i*1.6f,.002f,-4.46f,.89f,.004f,.047f,0xffc54b);
                m.Box(i*1.6f,.002f,-5.79f,1.6f,.004f,.054f,0xf3e6d6);
                m.Box(i*1.6f,.035f,-6,1.595f,.07f,.14f,0xac9f9c);
                m.Rod(new Vector3(i*1.6f,0,-6.14f),new Vector3(i*1.6f,.45f,-6.14f),.041f,0xb9acaf);
                m.Box(i*1.6f,.368f,-6.075f,1.588f,.168f,.041f,0xeee3d6);
            }
        });

        var bed = Group(garden,"Maple garden",bays.localPosition);
        bed.rotation = bays.rotation;
        Prop(bed,"Garden edging",Vector3.zero,m =>
        {
            m.Box(-4.62f,.048f,1.51f,2.21f,.096f,3.33f,0x655536);
            for (int j=0;j<6;j++)
            {
                m.Box(-3.5f,.056f,.115f+j*.556f,.105f,.112f,.552f,0xb8a7ab);
                m.Box(-3.5f,.114f,.115f+j*.556f,.093f,.018f,.55f,0xf6dece);
            }
            for (int j=0;j<4;j++)
                m.Box(-3.833f-j*.545f,.061f,-.142f,.54f,.122f,.098f,0xb8a7ab);
            for (int i=0;i<195;i++)
                Grass(m,new Vector3(Range(-5.64f,-3.59f),.09f,Range(-.09f,3.11f)),Range(.06f,.19f));
        });
        Prop(bed,"Maple",new Vector3(-3.971f,.083f,1.512f),Maple,19);
        for (int i=0;i<10;i++)
            Shrub(bed,-3.91f+Range(-.21f,.11f),.08f+i*.306f,.092f,Range(.65f,1.15f));

        void Tree(float x,float z,float scale,float yaw)
        {
            Prop(garden,"Garden maple",new Vector3(x,0,z),GardenTree,yaw).localScale=Vector3.one*scale;
        }
        // Two roadside maples cast shadows over the drive, outside the menu view.
        foreach (float x in new[]{-1.86f,3.63f})
        {
            Prop(garden,"Tree surround",new Vector3(x,0,-2.32f),m =>
            {
                m.Box(0,.038f,0,1.34f,.092f,1.28f,0xb7a5a1);
                m.Box(0,.083f,0,1.23f,.041f,1.17f,0x5f7733);
                for (int i=0;i<85;i++)
                    Grass(m,new Vector3(Range(-.6f,.6f),.09f,Range(-.57f,.57f)),Range(.07f,.18f));
            });
            Prop(garden,"Maple",new Vector3(x,.09f,-2.32f),Maple,x<0?42:142).localScale=Vector3.one*(x<0?1.164f:1.207f);
        }
        Tree(-5.75f,1.19f,1.13f,115);
        Tree(-5.42f,6.83f,.73f,159);
        Tree(.21f,9.29f,.686f,85);
        Tree(1.39f,10.3f,.595f,164);
        Tree(4.51f,8.81f,.588f,18);
        Tree(6.38f,7.23f,.488f,24);
        Tree(7.71f,6.42f,.81f,215);
        Tree(6.42f,1.02f,1.16f,76);
        Tree(9.31f,13.55f,1.03f,71);
        Tree(-7.56f,13.67f,1.19f,122);
        for (int i=-3;i<=3;i++) Tree(i*3.82f,-8.26f+.46f*Sin(i*3),1.1f+.21f*Cos(i),i*47);
        for (int i=0;i<17;i++)
        {
            Shrub(bed,Right+.72f,Back-i*.347f,0,Range(.85f,1.19f));
            Shrub(bed,Left+.36f+i*.52f,Back+.72f,0,Range(.86f,1.21f));
        }
        // Wooded banks around the village screen the ends of the lanes.
        for(int i=0;i<12;i++)
        {
            float yaw=i*30;
            Vector3 pos=Quaternion.Euler(0,yaw,0)*Vector3.forward*(i==0?21.6f:17f);
            Prop(garden,"Coppice",pos,m =>
            {
                m.Box(0,.56f,.46f,9.86f,1.16f,2.3f,0x1e4637);
                for(int k=0;k<14;k++)
                {
                    float x=(k-6.5f)*.77f;
                    float h=Range(1.42f,2.62f);
                    for(int j=0;j<3;j++)
                    {
                        var p=new Vector3(x+Range(-.39f,.39f),h-.794f*j,-.38f-.632f*j);
                        Crown(m,p,Range(.85f,1.27f),17,false,j==0?2:1);
                    }
                }
            },yaw,false).localScale=new Vector3(1,Range(.83f,1.23f),1);
        }
    }

    void Grass(ParkingMesh m, Vector3 p, float length)
    {
        for (int i=0;i<8;i++)
        {
            var side = Quaternion.Euler(0,i*137,0)*Vector3.right;
            var cross = Vector3.Cross(side,Vector3.up);
            var tip = p + (side*Range(.15f,.82f)+Vector3.up*Range(.42f,1))*length;
            var width = cross*length*.093f;
            var mid = (p+tip)*.5f+Vector3.up*(length*.143f);
            m.Quad(p-width,p+width,mid+width*.63f,mid-width*.63f,0x678225 | Foliage);
            m.Tri(mid-width*.63f,mid+width*.63f,tip,(i%2==0?0xb3c52c:0x91ac24) | Foliage);
        }
    }

    void Shrub(Transform parent,float x,float z,float y,float scale)
    {
        Prop(parent,"Azalea",new Vector3(x,y,z),m =>
        {
            for (int i=0;i<7;i++)
            {
                Vector3 dir = Quaternion.Euler(0,i*137,0)*Vector3.right;
                var tip = dir*Range(.09f,.22f)+Vector3.up*Range(.14f,.37f);
                m.Rod(Vector3.zero,tip,.021f,0x694332,5,.008f);
                Crown(m,tip,.185f,24,false,i%3);
            }
        },Range(0,360)).localScale=Vector3.one*scale;
    }

    // Build the canopy from overlapping sprays. Colour follows the height of
    // each spray and each leaf, keeping the undersides cool even in sunlight.
    static readonly int[] Leaves = {0x113d37,0x1e5431,0x396c28,0x648b1e,0x92ae19,0xc4d324,0xe1e836};
    void Crown(ParkingMesh m,Vector3 center,float size,int count,bool lobed,int level)
    {
        int Tone(int i) => Leaves[Clamp(i,0,Leaves.Length-1)] | Foliage;
        m.Clump(center,new Vector3(1,.55f,.85f)*size,Tone(level-1),Tone(level),Tone(level+1));
        for (int i=0;i<count;i++)
        {
            float a=i*2.3999632f;
            float h=Range(-.79f,1);
            float r=Sqrt(1-h*h);
            var radial = new Vector3(Cos(a),0,Sin(a));
            var side = Vector3.Cross(radial,Vector3.up);
            var stem = center+(radial*r*.83f+Vector3.up*(h*.465f))*size;
            var length = size*Range(.41f,.716f);
            var along = (radial*Range(.59f,1.1f)+Vector3.up*(.4f*h-Range(.25f,.71f)))*length;
            var across = (side+Vector3.up*Range(-.58f,.58f))*length*(lobed?.46f:.4f);
            int light = RoundToInt(h*1.65f+Range(-.64f,.49f));
            if (lobed && radial.z<-.26f) light += 1;
            m.Leaf(stem,along,across,Vector3.up*(length*.145f),Tone(level+light),lobed);
        }
    }

    void GardenTree(ParkingMesh m)
    {
        var joint=new Vector3(.18f,1.18f,0);
        m.Rod(Vector3.down*.02f,joint,.16f,0x754132,9,.107f);
        for (int i=0;i<9;i++)
        {
            var dir=Quaternion.Euler(0,i*137,0)*Vector3.right;
            var fork=joint+dir*.47f+Vector3.up*(.43f+i*.108f);
            m.Rod(joint,fork,.084f,0x673332,7,.041f);
            for(int j=-1;j<=1;j++)
            {
                var end=fork+Quaternion.Euler(0,j*49,0)*dir*(.81f-.069f*i)+Vector3.up*Range(.18f,.59f);
                m.Rod(fork,end,.052f,0x753f31,6,.017f);
                Crown(m,end,Range(.408f,.62f),43,false,1+i/3);
            }
        }
    }

    void Maple(ParkingMesh m)
    {
        // Joined, tapered rings, with bark ridges running along each limb.
        void Limb(Vector3 a,Vector3 elbow,Vector3 b,float width,float taper)
        {
            Vector3 axis=(b-a).normalized;
            Vector3 u=Vector3.Cross(axis,Vector3.forward).normalized;
            Vector3 v=Vector3.Cross(axis,u);
            Vector3 Ring(float t) => (u*Cos(t)+v*Sin(t))*(1+.093f*Sin(5*t));
            for (int i=0;i<11;i++)
            {
                var dir=Ring(i*2*PI/11);
                var next=Ring((i+1)*2*PI/11);
                var p=a+dir*width;
                var q=a+next*width;
                var s=elbow+dir*width*.76f;
                var t=elbow+next*width*.76f;
                int color=i%3==0?0x703334:0x904a32;
                if (dir.z<-.36f && dir.x<.3f)
                    color = dir.x<-.17f ? 0xc66839 : 0xf89746;
                m.Quad(p,q,t,s,color);
                m.Quad(s,t,b+next*taper,b+dir*taper,color);
                for (int j=0;j<4;j++)
                {
                    float start=Range(.04f,.76f);
                    var lift=dir*.003f;
                    var h=Vector3.Lerp(p,s,start)+lift;
                    var span=Vector3.Lerp(q,t,start)-h;
                    m.Tri(h+span*.21f,h+span*.64f+(s-p)*.07f,h+span*.51f+(s-p)*Range(.113f,.227f),
                        j%2==0?0xf39846:0x6c3530);
                }
            }
        }
        var fork=new Vector3(.54f,1.54f,0);
        Limb(Vector3.down*.09f,new Vector3(.159f,.777f,-.04f),fork,.203f,.132f);
        Limb(fork,new Vector3(.443f,2.12f,.021f),new Vector3(.62f,3.05f,0),.144f,.057f);
        for (int i=0;i<10;i++)
        {
            Vector3 axis=Quaternion.Euler(0,i*137,0)*Vector3.right;
            var start=fork+Vector3.up*(i*.085f-.089f);
            var elbow=start+axis*Range(.49f,.89f)+Vector3.up*Range(.36f,.57f);
            if(i==0) elbow.y+=.15f;
            var end=elbow+axis*Range(.32f,.535f)+Vector3.up*Range(.14f,.32f);
            Limb(start,elbow,end,.09f-i*.003f,.029f);
            for(int j=-1;j<=1;j++)
            {
                var outwards=Quaternion.Euler(0,64*j,0)*axis;
                var tip=end+outwards*Range(.29f,.67f)+Vector3.up*Range(.13f,.38f);
                m.Rod(end,tip,.04f,0x653130,7,.012f);
                for(int k=0;k<4;k++)
                {
                    var spray=tip+Quaternion.Euler(0,k*97,0)*outwards*.285f+Vector3.up*Range(-.157f,.219f);
                    m.Rod(tip,spray,.012f,0x592e2d,5,.006f);
                    Crown(m,spray,Range(.235f,.353f),42,true,2+(i>4?1:0)+(k%2));
                }
            }
        }
        for(int i=0;i<14;i++)
        {
            var crown=new Vector3(.52f,3.26f,0)+Quaternion.Euler(0,137*i,0)*Vector3.right*Range(.14f,.85f);
            Crown(m,crown,Range(.41f,.62f),61,true,4);
        }
        // Smaller sun-facing shoots on the outside of the main fork.
        for(int i=0;i<5;i++)
        {
            var end = new Vector3(.51f+.24f*i,2.25f+.145f*Sin(i*2),-.62f+.23f*Cos(i*2));
            m.Rod(fork+Vector3.up*.21f,end,.048f,0x683232,6,.014f);
            for(int k=0;k<4;k++)
            {
                var spray=end+Quaternion.Euler(0,k*94,0)*Vector3.right*.208f+Vector3.up*Range(.01f,.196f);
                Crown(m,spray,.233f,35,true,k==3?4:3);
            }
        }
    }
}
