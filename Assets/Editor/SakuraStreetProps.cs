using UnityEngine;
using static UnityEngine.Mathf;
using static ParkingMesh;

public sealed partial class SakuraParkingLot
{
    static void Sign(ParkingMesh m)
    {
        m.Box(0,0,0,1.13f,.547f,.037f,0x483c52);
        m.Box(0,0,-.021f,1.105f,.522f,.013f,0xfff2e6);
        m.Box(0,-.16f,-.03f,1.104f,.071f,.008f,0xeb1535);
        for (int i=-1;i<=1;i+=2)
        for (int j=-1;j<=1;j+=2)
            m.Rod(new Vector3(i*.526f,j*.234f,-.028f),new Vector3(i*.526f,j*.234f,-.034f),.009f,0x6e6274);

        // Raised 駐車場 lettering. Each stroke is solid, with a shallow return.
        void Stroke(int glyph, float x, float y, float u, float v)
        {
            Vector3 Point(float a,float b) => new Vector3((glyph-1)*.292f+(a-5)*.024f,.181f-b*.024f,-.033f);
            m.Beam(Point(x,y),Point(u,v),.024f,.012f,0x22233e);
        }
        void Rect(int glyph,float x,float y,float u,float v)
        {
            Stroke(glyph,x,y,u,y); Stroke(glyph,u,y,u,v);
            Stroke(glyph,x,v,u,v); Stroke(glyph,x,y,x,v);
        }
        for (int i=0;i<=3;i++) Stroke(0,.5f,.5f+i*2,4.7f,.5f+i*2);
        Stroke(0,.8f,.5f,.8f,6.5f); Stroke(0,2.55f,.5f,2.55f,6.5f);
        Stroke(0,4.4f,6.5f,4.1f,10); Stroke(0,4.1f,9.7f,3.2f,9.7f);
        for (int i=0;i<3;i++) Stroke(0,.7f+i*1.23f,7.4f,.3f+i*1.42f,9.45f-i*.36f);
        Stroke(0,6.7f,.1f,8,1.6f); Stroke(0,5.3f,2.6f,10,2.6f);
        Stroke(0,5.6f,5.9f,9.7f,5.9f); Stroke(0,7.7f,2.6f,7.7f,9.3f); Stroke(0,5,9.3f,10,9.3f);
        Rect(1,1.35f,2.8f,8.65f,6.6f);
        Stroke(1,5,0,5,10); Stroke(1,.3f,1.2f,9.7f,1.2f);
        Stroke(1,1.3f,4.7f,8.7f,4.7f); Stroke(1,0,8.25f,10,8.25f);
        Stroke(2,1.65f,.5f,1.65f,7.45f); Stroke(2,0,3.45f,3.2f,3.45f); Stroke(2,0,8.2f,3.4f,6.64f);
        Rect(2,4.3f,.55f,9.3f,4); Stroke(2,4.3f,2.3f,9.3f,2.3f);
        Stroke(2,3.2f,5.4f,10.3f,5.4f); Stroke(2,5.5f,5.4f,3.15f,8.1f);
        Stroke(2,4.5f,6.94f,9.8f,6.94f); Stroke(2,9.55f,6.9f,9.1f,10);
        Stroke(2,6.3f,7,3.85f,9.65f); Stroke(2,8.18f,7,6,10);
    }

    static void Condenser(ParkingMesh m)
    {
        m.Box(0,.274f,0,.715f,.434f,.302f,0xa2a5a0);
        m.Box(0,.498f,0,.74f,.023f,.316f,0xccc6b5);
        for (int i=-1;i<=1;i+=2) m.Box(i*.24f,.033f,0,.073f,.066f,.28f,0x615664);
        for (int i=0;i<9;i++) m.Box(-.298f,.118f+i*.038f,-.154f,.069f,.023f,.014f,0x403c51);
        m.Box(.282f,.406f,-.155f,.104f,.04f,.014f,0x525575);
        m.Box(.267f,.41f,-.164f,.05f,.009f,.009f,0xb4d8f1);
        Vector3 hub = new Vector3(-.015f,.277f,-.166f);
        m.Rod(hub,hub+Vector3.forward*.02f,.187f,0x353d45,24);
        m.Rod(hub,hub-Vector3.forward*.02f,.032f,0xa8a598,12);
        for (int i=0;i<24;i++)
        {
            Vector3 Radius(int n) => Quaternion.Euler(0,0,15*n)*Vector3.right*.19f;
            m.Rod(hub+Radius(i),hub+Radius(i+1),.009f,0x737675,5);
            if (i%3==0) m.Rod(hub,hub+Radius(i),.005f,0xa7a89f,5);
        }
        for (int i=-10;i<=10;i++)
        {
            float x=i*.017f, y=Sqrt(.18f*.18f-x*x);
            m.Box(x+hub.x,hub.y,-.172f,.0035f,2*y,.004f,0x81888b);
        }
        m.Rod(new Vector3(.34f,.19f,0),new Vector3(.44f,.19f,0),.018f,0x6f606e);
        m.Rod(new Vector3(.44f,.19f,0),new Vector3(.44f,.25f,.31f),.018f,0x6f606e);
    }

    static void Vending(ParkingMesh m)
    {
        m.Box(0,.516f,0,.63f,1.006f,.438f,0x852324);
        m.Box(0,.525f,-.237f,.637f,1,.052f,0xbd3229);
        m.Box(0,1.024f,-.018f,.628f,.009f,.477f,0xfe6272);
        m.Box(0,.053f,-.268f,.608f,.027f,.014f,0x8e1230);
        for(int i=-1;i<=1;i+=2)
        {
            m.Box(i*.305f,.52f,-.265f,.006f,.962f,.006f,0xff5364);
            m.Box(i*.218f,.019f,-.177f,.063f,.038f,.084f,0x161527);
        }
        m.Box(0,.02f,0,.57f,.04f,.41f,0x342738);
        m.Box(0,.723f,-.267f,.536f,.501f,.011f,0x542645);
        m.Box(0,.723f,-.275f,.513f,.48f,.01f,0x8ccaff | Luminous);
        int[] flavors = {0xff4753,0x4dba5e,0xffa929,0x447cc8,0xf57198,0x53bfaa,0xde413c};
        for (int row=0;row<3;row++)
        {
            float y=.504f+.156f*row;
            m.Box(0,y,-.302f,.52f,.023f,.063f,0xfff6ed | Luminous);
            for (int i=0;i<7;i++)
            {
                float x=(i-3)*.071f;
                int c=flavors[(i+row*3)%flavors.Length];
                bool can=(row+i)%3==1;
                float h=can?.083f:.096f;
                m.Rod(new Vector3(x,y+.012f,-.306f),new Vector3(x,y+h,-.306f),.022f,c | Luminous);
                m.Rod(new Vector3(x,y+.04f,-.306f),new Vector3(x,y+.061f,-.306f),.023f,0xffebcf | Luminous);
                m.Rod(new Vector3(x,y+h,-.306f),new Vector3(x,y+h+.009f,-.306f),.022f,0xeaf1ff,8,can?.021f:.01f);
                if (!can) m.Rod(new Vector3(x,y+.104f,-.306f),new Vector3(x,y+.12f,-.306f),.012f,c);
                m.Box(x,y,-.336f,.034f,.01f,.006f,0xe63143);
            }
        }
        m.Box(.142f,.397f,-.277f,.211f,.104f,.033f,0x3e2536);
        m.Box(.11f,.41f,-.297f,.088f,.036f,.01f,0x70cca4 | Luminous);
        m.Rod(new Vector3(.201f,.401f,-.292f),new Vector3(.201f,.401f,-.31f),.025f,0xc1a19b);
        m.Box(-.116f,.392f,-.272f,.2f,.108f,.022f,0xf9ede0);
        m.Box(0,.211f,-.273f,.452f,.137f,.027f,0x641830);
        m.Box(0,.219f,-.289f,.406f,.097f,.015f,0x221a2c);
        m.Box(0,.168f,-.305f,.411f,.015f,.024f,0x866370);
        for (int i=0;i<6;i++) m.Box(.318f,.134f+i*.021f,0,.008f,.009f,.274f,0x68162c);
        for(int i=0;i<9;i++) m.Box(-.205f+i*.022f,.393f,-.286f,.011f,.077f,.009f,0xe5c3be);
        m.Box(.258f,.213f,-.27f,.043f,.039f,.028f,0x551e34);
        m.Box(.26f,.217f,-.288f,.012f,.01f,.009f,0xffce7e | Luminous);
    }

    static void Bin(ParkingMesh m)
    {
        m.Box(0,.162f,0,.288f,.324f,.261f,0x494967);
        m.Box(0,.322f,0,.307f,.026f,.284f,0x7a7791);
        m.Block(Vector3.up*.33f,Vector3.right*.149f,Vector3.forward*.137f,
            Vector3.up*.437f,Vector3.right*.105f,Vector3.forward*.087f,0x39374a);
        for (int i=-1;i<=1;i+=2)
            m.Rod(new Vector3(i*.056f,.377f,-.104f),new Vector3(i*.056f,.385f,-.124f),.035f,0x171a27,10);
    }

    static void Pole(ParkingMesh m)
    {
        m.Rod(Vector3.zero,Vector3.up*4.02f,.085f,0x855344,10,.06f);
        m.Box(0,3.69f,-.07f,.79f,.075f,.082f,0x69443f);
        for (int s=-1;s<=1;s+=2)
        {
            m.Beam(new Vector3(0,3.38f,-.06f),new Vector3(.28f*s,3.68f,-.06f),.021f,.023f,0x3c3347);
            m.Rod(new Vector3(.315f*s,3.7f,-.07f),new Vector3(.315f*s,3.806f,-.07f),.02f,0x383047);
        }
        for (int i=0;i<4;i++)
            m.Rod(Vector3.up*(.7f+.85f*i),Vector3.up*(.75f+.85f*i),.086f,0x423443);
    }

    static void Banner(ParkingMesh m)
    {
        m.Rod(Vector3.zero,Vector3.up*3.41f,.036f,0x724439);
        m.Box(.297f,3.24f,0,.863f,.054f,.054f,0x69413a);
        for (int j=0;j<3;j++) m.Box(.13f+j*.242f,3.2f,0,.025f,.132f,.023f,0x372e41);
        Vector3 Cloth(float x,float y) => new Vector3(.37f+x,y,
            .031f*Sin(14*x+.75f*y)+.016f*Sin(7*y+4*x));
        for(int k=-8;k<8;k++)
        {
            float x=k*.034f, u=x+.034f;
            for(int j=0;j<8;j++)
            {
                Vector3 Point(float a,int row) => Cloth(a,Lerp(2.16f-.51f*Abs(a),3.163f,row/8f));
                m.Quad(Point(x,j),Point(x,j+1),Point(u,j+1),Point(u,j),j==7?0xa31f25:0xc52b28);
            }
        }
        Vector2[] petal={new(0,.032f),new(-.058f,.102f),new(-.063f,.165f),
            new(-.021f,.203f),new(0,.181f),new(.021f,.203f),new(.063f,.165f),new(.058f,.102f)};
        for(int side=-1;side<=1;side+=2)
        for(int j=0;j<5;j++)
        {
            var rotation=Quaternion.Euler(0,0,72*j);
            Vector3 Blossom(Vector2 a)
            {
                Vector3 p=rotation*a;
                return Cloth(p.x,p.y+2.65f)+Vector3.forward*(.012f*side);
            }
            for(int k=0;k<petal.Length;k++)
                m.Tri(Blossom(new Vector2(0,.122f)),Blossom(petal[k]),Blossom(petal[(k+1)%petal.Length]),0xfff6ee | Luminous);
        }
    }
}
