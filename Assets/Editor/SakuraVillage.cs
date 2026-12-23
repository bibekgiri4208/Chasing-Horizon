using UnityEngine;
using static UnityEngine.Mathf;
using static ParkingMesh;

public sealed partial class SakuraParkingLot
{
    void Streetscape(Transform bays)
    {
        var village = Group(root,"Village",bays.localPosition);
        village.rotation=bays.rotation;
        void House(float x, float z, float yaw, float scale, bool plaster)
        {
            var home = Group(village,plaster ? "Plaster house" : "Timber house",new Vector3(x,0,z),yaw);
            home.localScale = Vector3.one*scale;
            Prop(home,plaster ? "Apricot plaster" : "Sandstone plaster",Vector3.zero,
                m => HouseShell(m,plaster ? 0xf0b58d : 0xd19679));
            Prop(home,"Kawara roof",Vector3.zero,Roof);
            Prop(home,"Entry",new Vector3(-.53f,0,-1.86f),Door);
            for (int s=-1;s<=1;s+=2)
            {
                Prop(home,"Window",new Vector3(0,2.058f,s*1.861f),Window,s<0 ? 0 : 180);
                for (int k=-1;k<=1;k+=2)
                {
                    Prop(home,"Window",new Vector3(s*1.452f,2.058f,k*.89f),Window,-90*s);
                    Prop(home,"Window",new Vector3(s*1.452f,.811f,k*.89f),Window,-90*s);
                }
            }
            Prop(home,"Window",new Vector3(.719f,.811f,-1.861f),Window).localScale = new Vector3(.71f,1,1);
        }
        House(-1.88f,8.57f,-40,.928f,true);
        House(4.06f,9.6f,-41,.791f,false);
        House(12.61f,8.02f,32,.86f,true);
        House(-9.66f,6.54f,-49,.89f,false);
        House(-1.4f,13.3f,9,.9f,false);
        House(12.83f,1.48f,83,.83f,false);
        Prop(village,"Village lanes",Vector3.zero,m =>
        {
            // The footpath follows the outside of the wall; each doorstep
            // connects to the nearest branch instead of ending in the lawn.
            void Path(Vector3 a, Vector3 b, float width, float y)
            {
                var d=b-a;
                var rotation=Quaternion.LookRotation(d);
                m.Box((a+b)*.5f+Vector3.up*y,new Vector3(width,.02f,d.magnitude+.06f),rotation,0xad9994);
            }
            Path(new Vector3(-6.56f,0,4.94f),new Vector3(10.59f,0,4.94f),.76f,-.009f);
            Path(new Vector3(-6.42f,0,5.23f),new Vector3(-6.42f,0,Mouth),.75f,.001f);
            Path(new Vector3(10.59f,0,5.23f),new Vector3(10.59f,0,Mouth),.78f,.004f);
            Path(new Vector3(.36f,0,4.94f),new Vector3(.36f,0,11.65f),.72f,-.006f);
            foreach (Transform home in village)
            {
                var door=home.Find("Entry");
                if (!door) continue;
                Vector3 step=village.InverseTransformPoint(door.position);
                step.y=0;
                var end=step;
                if (step.x < -6) end.x=-6.42f;
                else if (step.x>10.35f) end.x=10.59f;
                else if (step.z>11) end=new Vector3(.36f,0,11.47f);
                else end.z=4.94f;
                Path(step,end,.713f,.008f);
            }
        });
        var shrine = Group(village,"Shrine approach",new Vector3(6.48f,0,7.03f),11);
        shrine.localScale = new Vector3(.676f,.839f,1);
        Prop(shrine,"Torii",Vector3.zero,Gate);
        Prop(shrine,"Stone path",Vector3.zero,m =>
        {
            for (int i=-4;i<10;i++)
            for (int s=-1;s<=1;s+=2)
                m.Box(s*.373f,.012f,i*.527f,.735f,.045f,.516f,(i+s)%3==0 ? 0xa299a2 : 0xbcb0ac);
        });
        var street = Group(root,"Power and banners",bays.localPosition);
        street.rotation=bays.rotation;
        Vector3[] poles = { new(-8,0,4),new(-2.26f,0,4),new(.14f,0,4),new(5.39f,0,4),new(7.36f,0,4) };
        float[] heights={.82f,.64f,.815f,.673f,.535f};
        for (int i=0;i<poles.Length;i++) Prop(street,"Utility pole",poles[i],Pole).localScale=new Vector3(.82f,heights[i],1);
        Prop(street,"Catenary cables",Vector3.zero,m =>
        {
            for (int i=1;i<poles.Length;i++)
            for (int j=-1;j<=1;j++)
            {
                Vector3 Anchor(int n) => poles[n]+new Vector3(.315f*.82f*j,(j==0 ? 3.98f : 3.801f)*heights[n],-.07f);
                Vector3 last = Anchor(i-1);
                for (int k=1;k<=20;k++)
                {
                    float t=k/20f;
                    var next = Vector3.Lerp(Anchor(i-1),Anchor(i),t)-Vector3.up*(.93f+.135f*j)*t*(1-t);
                    m.Rod(last,next,.005f,0x28253d,5);
                    last = next;
                }
            }
        });
        var fabric = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(Folder+"Horizon flag.mat");
        void Flag(float x, float yaw, float scale)
        {
            var flag = Prop(street,"Festival banner",new Vector3(x,0,3.69f),Banner,yaw);
            flag.localScale = Vector3.one*scale;
            flag.GetComponent<MeshRenderer>().sharedMaterials = new[]{finish,fabric};
        }
        Flag(.19f,0,.766f);
        Flag(5.46f,29,.681f);
    }

    const int Timber = 0x543647;
    static void HouseShell(ParkingMesh m, int paint)
    {
        m.Box(0,1.281f,0,2.9f,2.56f,3.72f,paint | Stucco);
        m.Box(0,.104f,0,3,.208f,3.8f,0x847582);
        m.Box(0,1.412f,0,2.99f,.113f,3.8f,Timber);
        m.Box(0,2.49f,0,3.04f,.11f,3.83f,Timber);
        // A closed triangular prism fills both gables.
        Vector3 left = new(-1.45f,2.55f,-1.86f), right = new(1.45f,2.55f,-1.86f);
        Vector3 peak = new(0,3.31f,-1.86f), length = Vector3.forward*3.72f;
        m.Tri(left,peak,right,paint);
        m.Tri(left+length,right+length,peak+length,paint);
        m.Quad(left,left+length,peak+length,peak,paint);
        m.Quad(peak,peak+length,right+length,right,paint);
        for (int s=-1;s<=1;s+=2)
        {
            m.Box(0,2.925f,s*1.865f,.09f,.771f,.084f,Timber);
            m.Box(0,2.764f,s*1.87f,2.31f,.071f,.086f,Timber);
            for (int k=-1;k<=1;k+=2) m.Box(s*1.444f,1.315f,k*1.855f,.115f,2.57f,.119f,Timber);
            m.Box(s*1.46f,1.31f,0,.081f,2.53f,.09f,Timber);
            m.Box(s*1.46f,1.446f,0,.34f,.051f,3.83f,0x35293e);
            m.Box(s*1.46f,1.481f,0,.32f,.025f,3.84f,0x746a79);
            m.Rod(new Vector3(s*1.54f,.08f,1.77f),new Vector3(s*1.54f,2.49f,1.77f),.034f,0x423043);
            for(int i=0;i<13;i++)
                m.Box(s*1.565f,2.448f,i*.299f-1.79f,.286f,.113f,.076f,0x493046);
        }
        m.Box(-.98f,2.89f,.9f,.285f,1.12f,.34f,0xbc8874);
        m.Box(-.98f,3.45f,.9f,.369f,.082f,.414f,0x544457);
        for(int i=-1;i<=1;i++)
            m.Box(-.98f+i*.071f,3.342f,.728f,.032f,.066f,.015f,0x493446);
    }

    static void Roof(ParkingMesh m)
    {
        for (int side=-1;side<=1;side+=2)
        {
            var tilt = Quaternion.Euler(0,0,-side*27);
            Vector3 Slope(float distance,float lift,float z)
                => new Vector3(0,3.355f,0)+tilt*new Vector3(side*distance,lift,z);
            m.Box(Slope(.98f,0,0),new Vector3(1.98f,.127f,4.31f),tilt,0x343045);
            for (int edge=-1;edge<=1;edge+=2)
                m.Box(Slope(.98f,.045f,edge*2.155f),new Vector3(2.01f,.156f,.087f),tilt,0x282538);
            // Courses overlap down the slope. Each pan has a rolled lip on
            // one side, a broad glazed trough and a dark exposed end.
            int[] glaze={0x716b80,0x696477,0x777284,0x655f72,0x736c81};
            for (int row=0;row<9;row++)
            for (int tile=0;tile<22;tile++)
            {
                float d = row*.217f;
                float z = (tile-11)*.193f;
                int c = glaze[(row*13+tile*7+row*tile)%glaze.Length];
                void Strip(float a,float b,float u,float v,int color)
                {
                    var lo=Slope(d+.238f,.102f+b,z+a);
                    var hi=Slope(d+.238f,.102f+v,z+u);
                    m.Quad(Slope(d,.067f+b,z+a),lo,hi,Slope(d,.067f+v,z+u),color);
                    m.Quad(lo,Slope(d+.238f,.059f,z+a),Slope(d+.238f,.059f,z+u),hi,0x30283d);
                }
                Strip(0,0,.028f,.028f,0x9990a1);
                Strip(.028f,.028f,.06f,.002f,0x52495f);
                Strip(.06f,.002f,.135f,-.011f,c);
                Strip(.135f,-.011f,.193f,0,c);
            }
            m.Rod(Slope(1.99f,-.016f,-2.17f),Slope(1.99f,-.016f,2.17f),.045f,0x2d283d);
        }
        m.Rod(new Vector3(0,3.451f,-2.24f),new Vector3(0,3.451f,2.24f),.093f,0x413c50,10);
        for (int i=-6;i<=6;i++)
            m.Rod(new Vector3(0,3.451f,i*.361f-.021f),new Vector3(0,3.451f,i*.361f+.021f),.108f,0x645c70,10);
    }

    static void Window(ParkingMesh m)
    {
        m.Box(0,0,0,1.437f,.746f,.086f,0x392634);
        for (int i=0;i<3;i++)
        {
            float x=(i-1)*.454f;
            m.Box(x,.005f,-.045f,.419f,.636f,.024f,(i==2 ? 0xffe5a4 : 0xf0cd85) | Luminous);
            m.Box(x,.204f,-.059f,.419f,.025f,.012f,0x77432d);
        }
        m.Box(0,-.381f,-.04f,1.536f,.061f,.173f,Timber);
        m.Box(0,.396f,-.063f,1.539f,.074f,.23f,0x3e3243);
    }

    static void Door(ParkingMesh m)
    {
        m.Box(0,.701f,0,1.044f,1.385f,.115f,Timber);
        for (int i=-1;i<=1;i+=2)
        {
            m.Box(i*.241f,.7f,-.067f,.446f,1.208f,.039f,0x995742);
            m.Box(i*.241f,.916f,-.093f,.352f,.632f,.018f,0xfbd092 | Luminous);
        }
        for (int k=0;k<4;k++) m.Box(0,.745f+k*.134f,-.107f,.92f,.027f,.024f,Timber);
        m.Box(0,.06f,-.205f,1.251f,.12f,.51f,0x9a8990);
    }

    static void Gate(ParkingMesh m)
    {
        const int red = 0xc43126;
        foreach (int i in new[]{-1,1})
        {
            Vector3 foot=new(i*.712f,0,0), top=new(i*.614f,2.93f,0);
            m.Rod(foot,top,.108f,red,12,.079f);
            m.Rod(foot,Vector3.Lerp(foot,top,.211f),.122f,0x312439,12);
            m.Rod(foot,foot+Vector3.up*.149f,.188f,0x837787,8);
            m.Box(i*.62f,2.835f,0,.289f,.098f,.244f,0x98203c);
        }
        m.Box(0,2.517f,0,2.013f,.133f,.123f,red);
        m.Box(0,2.724f,0,.146f,.427f,.14f,red);
        m.Box(0,2.695f,-.088f,.212f,.311f,.061f,0x322739);
        m.Box(0,2.695f,-.123f,.133f,.221f,.021f,0xe5b24b);
        for (int i=-7;i<7;i++)
        {
            Vector3 Arch(int k) => new Vector3(k*.164f,3.026f+.149f*Pow(k/7f,4),0);
            m.Beam(Arch(i)*.957f,Arch(i+1)*.957f,.154f,.201f,red);
            m.Beam(Arch(i),Arch(i+1),.119f,.314f,0x302538);
        }
    }
}
