using UnityEngine;
using static UnityEngine.Mathf;
using static ParkingMesh;

public sealed partial class SakuraParkingLot
{
    void Highlands()
    {
        var hills=Group(root,"Highlands");
        Prop(hills,"Mount Fuji",new Vector3(54,0,79),Fuji,0,false)
            .localScale=new Vector3(3.03f,2.57f,1.93f);
        Prop(hills,"Blue ridges",Vector3.zero,m =>
        {
            for(int i=0;i<32;i++)
            {
                float a=i*PI/16;
                var p=new Vector3(32*Sin(a),-1,32*Cos(a));
                var size=new Vector3(8.2f,Range(5.3f,7.1f),7.97f);
                m.Clump(p,size,0x25394b,0x385667,0x436479);
                for(int j=0;j<6;j++)
                {
                    var outcrop=p+new Vector3(Range(-4,4),size.y*.64f,Range(-4,4));
                    m.Clump(outcrop,new Vector3(3.2f,Range(1.36f,2.73f),3),0x25394b,0x375464,0x436479);
                }
            }
        },0,false);
        for(int i=0;i<14;i++)
        {
            float angle=i*360f/14+6;
            float height=i==0?13.9f:i==1?23.6f:Range(9.3f,15.4f);
            var point=Quaternion.Euler(0,angle,0)*new Vector3(0,height,39);
            Prop(hills,"Cumulus",point,m =>
            {
                const int shade=0xc9d9ee|Cloud, mid=0xe7f3f9|Cloud, ice=0xfffdf1|Cloud;
                m.Clump(Vector3.zero,new Vector3(5.41f,.401f,1.06f),shade,mid,ice);
                for(int k=-5;k<=5;k++)
                {
                    float r=Range(.8f,1.6f)*(1.53f-.216f*Abs(k));
                    var p=new Vector3(k*.827f,r-.18f,Range(-.51f,.59f));
                    m.Clump(p,new Vector3(1.14f,r,1.24f),shade,ice,ice);
                    var lobe=p+new Vector3(.16f,-r*.34f,-.855f);
                    m.Clump(lobe,new Vector3(.86f,r*.55f,.775f),mid,mid,ice);
                    for(int j=0;j<4;j++)
                        m.Clump(lobe+new Vector3(Range(-.72f,.72f),Range(-.25f,.46f),Range(-.68f,.26f)),
                            new Vector3(.54f,r*Range(.27f,.54f),.48f),shade,ice,ice);
                }
                for(int k=0;k<3;k++)
                    m.Clump(new Vector3(Range(-5.8f,5.8f),Range(-.91f,-.24f),Range(-2,2)),
                        new Vector3(Range(.74f,2.01f),.093f,.57f),shade,mid,ice);
            },angle+(i%3-1)*7,false).localScale=new Vector3(1.29f+.36f*Cos(7*i),1.17f+.46f*Cos(4*i),1);
            if (i%2==0)
                Prop(hills,"High cloud",point+Quaternion.Euler(0,angle,0)*new Vector3(7.6f,2.26f,-1.2f),m =>
                {
                    const int blue=0xc0dcf4|Cloud, haze=0xe3f2f9|Cloud, white=0xfffdf1|Cloud;
                    m.Clump(Vector3.zero,new Vector3(2.29f,.135f,.75f),blue,haze,white);
                    m.Clump(new Vector3(.43f,.19f,0),new Vector3(.98f,.34f,.62f),blue,haze,white);
                    m.Clump(new Vector3(-.36f,.093f,-.31f),new Vector3(.55f,.26f,.44f),blue,white,white);
                    m.Clump(new Vector3(1.36f,.36f,0),new Vector3(.91f,.49f,.49f),haze,white,white);
                    m.Clump(new Vector3(-1.82f,-.14f,0),new Vector3(1.63f,.042f,.34f),blue,blue,haze);
                },angle,false);
        }
    }

    void Fuji(ParkingMesh m)
    {
        // A closed volcanic cone. Alternating gullies run continuously
        // through the snow line, with a separate, uneven summit rim.
        const int steps=112;
        var ring=new Vector3[steps,6];
        for(int i=0;i<steps;i++)
        {
            float a=2*PI*i/steps;
            var dir=new Vector3(Sin(a),0,Cos(a));
            float fold=Range(-.62f,.62f);
            float edge=Range(2.82f,5.21f)+(i%5==0?1.13f:0);
            ring[i,0]=dir*(25+fold)+Vector3.down*1.7f;
            ring[i,1]=dir*(11.1f+fold*2)+Vector3.up*(5.32f+.23f*Sin(a*7));
            ring[i,2]=dir*(edge+fold)+Vector3.up*(12.23f-edge*.657f);
            ring[i,3]=dir*(.97f+fold*.26f)+Vector3.up*Range(11.41f,11.65f);
            ring[i,4]=Vector3.up*11.25f;
            ring[i,5]=Vector3.down*1.7f;
        }
        for(int i=0;i<steps;i++)
        {
            int j=(i+1)%steps;
            for(int k=0;k<3;k++)
            {
                int color=k==2 ? 0xe7f2ff : (i%4==0 ? 0x526691 : 0x364b73);
                m.Tri(ring[i,k],ring[j,k],ring[i,k+1],color);
                m.Tri(ring[i,k+1],ring[j,k],ring[j,k+1],color);
            }
            m.Tri(ring[i,3],ring[j,3],ring[i,4],0xddecff);
            m.Tri(ring[i,0],ring[i,5],ring[j,0],0x364976);
        }
    }

    void Landscape(Transform bays)
    {
        var garden = Group(root,"Gardens",bays.localPosition);
        garden.rotation=bays.rotation;
        Prop(garden,"Village green",Vector3.zero,m => m.Box(0,-.121f,0,64,.24f,64,0x627c44));
        Prop(garden,"Approach road",Vector3.zero,m =>
        {
            // Open ends connect the aisle to the streets on both sides.
            foreach (int side in new[]{-1,1})
            {
                float edge=side<0?Left:Right;
                m.Box(edge+side*4,-.058f,(Front+Mouth)*.5f,8,.116f,LaneWidth,LaneColor | Aggregate);
                for (int i=0;i<16;i++)
                {
                    float x=edge+side*(i+.5f)*.5f;
                    m.Box(x,.002f,Mouth,.5f,.004f,Paint,WhitePaint);
                    m.Box(x,.002f,NearEdge,.5f,.004f,Paint,WhitePaint);
                    m.Box(x,.032f,Mouth+.113f,.495f,.064f,.12f,0xaf9fa8);
                }
            }
            const float road=Front-3.495f;
            m.Box(0,-.058f,road,32,.116f,2.82f,0x5c5368 | Aggregate);
            for(int i=-9;i<=9;i++)
            {
                m.Box(i*1.6f,.002f,road,.86f,.004f,.047f,0xffc54b);
                m.Box(i*1.6f,.002f,road-1.21f,1.6f,.004f,.054f,0xf3e6d6);
                m.Rod(new Vector3(i*1.6f,0,road-1.45f),new Vector3(i*1.6f,.45f,road-1.45f),.041f,0xb9acaf);
                m.Box(i*1.6f,.368f,road-1.39f,1.588f,.168f,.041f,0xeee3d6);
            }
        });
        var bed = Group(garden,"Maple garden");
        Prop(bed,"Garden edging",new Vector3(-4.27f,0,-.46f),m =>
        {
            m.Box(0,.045f,0,1.966f,.09f,1.82f,0x625435);
            for(int side=-1;side<=1;side+=2)
            {
                m.Box(side*.972f,.06f,0,.084f,.12f,1.92f,0x909497);
                m.Box(0,.06f,side*.918f,1.86f,.12f,.084f,0xa4a49c);
            }
        });
        Prop(bed,"Maple",new Vector3(-3.97f,.079f,-.045f),Maple,19);
        for(int i=0;i<4;i++)
        {
            Prop(bed,"Azalea",new Vector3(-4.86f+i*.395f,.09f,-1.095f),Shrub,i*90);
            Prop(bed,"Azalea",new Vector3(-3.56f,.09f,-.74f+i*.308f),Shrub,i*73)
                .localScale=Vector3.one*(1.05f+.06f*i);
        }

        var planters=Group(garden,"Rear planting");
        for(int i=First;i<=Last;i++)
        {
            // Leave a service gap around the condenser and its pipe.
            bool compact=i==0;
            float x=i*Pitch+(compact ? .479f : 0);
            float length=compact ? 1.06f : 1.785f;
            var box=Prop(planters,compact?"Short planter":"Concrete planter",new Vector3(x,0,Back-.49f),m =>
            {
                m.Box(0,.059f,0,length,.118f,.56f,0x889092);
                m.Box(0,.118f,0,length-.078f,.012f,.478f,0x584638);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    m.Box(0,.127f,sign*.263f,length,.021f,.041f,0xbdb9ad);
                    m.Box(sign*(length-.04f)*.5f,.127f,0,.04f,.021f,.486f,0xabaeaa);
                }
            });
            int count=compact?3:5;
            for(int j=0;j<count;j++)
                Prop(box,"Azalea",new Vector3((j-(count-1)*.5f)*.331f,.12f,0),Shrub,j*90)
                    .localScale=new Vector3(1,j%2==0?1:1.13f,1);
        }

        void Tree(float x,float z,float scale,float yaw)
        {
            Prop(garden,"Garden maple",new Vector3(x,0,z),GardenTree,yaw).localScale=Vector3.one*scale;
        }
        Tree(-4.93f,5.98f,1.08f,120);
        Tree(-.59f,6.35f,.587f,45);
        Tree(2.19f,6.21f,.804f,114);
        Tree(4.89f,6.04f,.534f,18);
        Tree(8.4f,5.86f,.66f,24);
        Tree(9.92f,10.81f,.637f,94);
        Tree(8.56f,8.64f,.742f,121);
        Tree(9.55f,4.008f,.895f,75);
        Tree(-7.35f,1.53f,1.02f,76);
        // Verge trees shade the approach without a trunk in the footpath.
        Prop(garden,"Maple",new Vector3(-3.87f,0,Front-1.588f),Maple,-12)
            .localScale=new Vector3(1.24f,1.95f,1.4f);
        Tree(3.28f,Front-1.588f,.84f,94);
        Tree(8.77f,Front-1.588f,.95f,44);
        for(int i=-3;i<=3;i++) Tree(i*3.82f,-11.42f+.46f*Sin(i*3),1.1f+.21f*Cos(i),i*47);
        for(int i=0;i<14;i++)
        {
            float yaw=i*360f/14;
            var pos=Quaternion.Euler(0,yaw,0)*Vector3.forward*19;
            Prop(garden,"Coppice",pos,m =>
            {
                for(int k=-5;k<=5;k++)
                {
                    var p=new Vector3(k*.863f,Range(1.39f,2.43f),Range(-.55f,.55f));
                    m.Clump(p,new Vector3(1.36f,1.14f,1.16f),0x245344|Foliage,0x376c46|Foliage,0x619246|Foliage);
                    m.Clump(p*.92f-Vector3.up*1.29f,new Vector3(1.37f,1.53f,1.37f),0x21473f|Foliage,0x376745|Foliage,0x528349|Foliage);
                }
            },yaw,false);
        }
    }

    static void Crown(ParkingMesh m, Vector3 p, float r, bool sunny)
    {
        // Interlocking lobes give a broken silhouette without individual leaves.
        int bottom=(sunny?0x476b3b:0x294e3b) | Foliage;
        int middle=(sunny?0x77953f:0x467645) | Foliage;
        int top=(sunny?0x9eaf50:0x799641) | Foliage;
        m.Clump(p,new Vector3(.94f,.61f,.85f)*r,bottom,middle,top);
        for(int i=0;i<6;i++)
        {
            float a=i*PI/3;
            var lobe=p+new Vector3(Cos(a)*.635f,.177f*Sin(2*a+p.y*5)-.05f,Sin(a)*.553f)*r;
            m.Clump(lobe,new Vector3(.544f,.41f,.539f)*r,bottom,middle,top);
            for(int j=-1;j<=1;j+=2)
            {
                float b=a+j*.58f;
                var spray=lobe+new Vector3(Cos(b)*.354f,.167f*Sin(3*b+p.x*7),Sin(b)*.35f)*r;
                m.Clump(spray,new Vector3(.273f,.224f,.282f)*r,bottom,middle,top);
            }
        }
    }

    static void Shrub(ParkingMesh m)
    {
        Crown(m,Vector3.up*.121f,.202f,false);
    }

    static void GardenTree(ParkingMesh m)
    {
        Vector3 joint=new(.127f,1.05f,0);
        m.Rod(Vector3.down*.02f,joint,.14f,0x684033,7,.085f);
        for (int i=0;i<6;i++)
        {
            var dir=Quaternion.Euler(0,i*137,0)*Vector3.right;
            var fork=joint+dir*.369f+Vector3.up*(.3f+i*.134f);
            var end=fork+dir*(.679f-.103f*i)+Vector3.up*.318f;
            m.Rod(joint,fork,.079f,0x613235,6,.048f);
            m.Rod(fork,end,.055f,0x753f31,6,.026f);
            Crown(m,end,.635f,i>=3);
        }
        Crown(m,new Vector3(.14f,2.636f,.07f),.741f,true);
    }

    static void Maple(ParkingMesh m)
    {
        var joint=new Vector3(.354f,1.45f,0);
        var bend=new Vector3(.14f,.813f,-.022f);
        m.Rod(Vector3.down*.055f,bend,.174f,0x99462f,8,.151f);
        m.Rod(bend-Vector3.up*.039f,joint,.154f,0xa55033,8,.113f);
        void Branch(Vector3 elbow,Vector3 tip,float radius,bool bright)
        {
            m.Rod(joint-Vector3.up*.05f,elbow,.108f,0x99432f,7,.067f);
            m.Rod(elbow,tip,.074f,0x93412c,7,.032f);
            Crown(m,tip,radius,bright);
        }
        Branch(new Vector3(.018f,1.87f,.13f),new Vector3(-.53f,2.24f,.189f),.797f,false);
        Branch(new Vector3(.84f,1.838f,.052f),new Vector3(1.52f,2.27f,.228f),.708f,true);
        Branch(new Vector3(.446f,2.02f,-.38f),new Vector3(.781f,2.434f,-.48f),.643f,true);
        Branch(new Vector3(.338f,2.07f,.58f),new Vector3(.734f,2.377f,.85f),.664f,false);
        Branch(new Vector3(.251f,2.18f,0),new Vector3(.323f,2.802f,.036f),1.12f,true);
    }
}
