using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private sealed partial class HarbourKit
    {
        internal void Farm(bool dairy)
        {
            var barn=Root.Offset(-2.85f,0,6.5f);
            var f=barn.Offset(0,.18f,0);
            var wall=dairy ? Ember : Cedar;
            var roof=dairy ? Tile : Zinc;
            Plinth(barn,11,13,.18f);
            Returns(f,11,5.57f,13,wall,Porcelain,4);
            var door=Opening(f,11,5.57f,6.49f,0,4.74f,.46f,wall);
            Box(barn,0,-.029f,1.5f,7.18f,.27f,3,Stone);
            Box(f,0,4.91f,.08f,10.52f,.141f,.18f,SteelBlue);
            for(int s=-1;s<=1;s+=2)
            {
                var panel=door.Offset(1.62f*s,0,0);
                Box(panel,0,2.34f,0,3.229f,4.71f,.17f,Tone(wall,.84f));
                for(int j=-1;j<=1;j+=2)
                {
                    Box(panel,j*1.49f,2.36f,.127f,.165f,4.69f,.151f,Lime);
                    Box(panel,0,2.36f+j*2.18f,.15f,3.21f,.19f,.145f,Porcelain);
                    Beam(panel.At(-1.43f,2.36f-2.13f*j,.121f+j*.032f),
                        panel.At(1.43f,2.36f+2.13f*j,.121f+j*.032f),f.front,.104f,.153f,Lime);
                }
                if(Detail)
                {
                    for(int k=-3;k<=3;k++) Box(panel,k*.39f,2.36f,.087f,.044f,4.65f,.041f,wall);
                    for(int k=0;k<5;k++) Box(f,s*(3.46f+k*.446f),2.81f,.029f,.108f,5.49f,.1f,Tone(wall,1.21f));
                }
                Box(f,5.39f*s,2.77f,.05f,.24f,5.63f,.26f,Porcelain);
                var end=s>0 ? barn.Offset(0,5.75f,0) : new Lot(m,barn.At(0,5.75f,-13),-North);
                if(dairy)
                {
                    Quad(end.At(-5.85f,0,0),end.At(5.85f,0,0),end.At(3.67f,3.27f,0),end.At(-3.67f,3.27f,0),wall);
                    GableEnd(end.Offset(0,3.27f,0),7.46f,1.42f,wall,Porcelain);
                    Box(end,0,.037f,.04f,11.64f,.225f,.21f,Porcelain);
                    var a=barn.At(5.97f*s,5.64f,-6.5f);
                    var b=barn.At(3.65f*s,9.12f,-6.5f);
                    Beam(a,b,North,14.63f,.24f,roof);
                    var rake=(b-a).normalized*.057f;
                    if(Detail) for(int j=-1;j<=1;j+=2)
                        Beam(a-rake+North*(7.32f*j),b+rake+North*(7.32f*j),North,.152f,.31f,Lime);
                    if(Near) for(int k=-11;k<=11;k++)
                        Beam(a+rake+North*(k*.62f),b-rake+North*(k*.62f),North,.043f,.309f,SteelBlue);
                }
                else GableEnd(end,12.08f,3.79f,wall,Lime);
                var hatch=end.Offset(0,.49f,.218f);
                Glaze(hatch,2.31f,1.73f,3,Lime);
                Box(hatch,0,-.08f,.056f,2.67f,.164f,.39f,Chestnut);
            }
            Roof(Turn(barn.Offset(0,dairy ? 9.11f : 5.81f,-6.5f),1),14.81f,dairy ? 7.51f : 12.19f,
                dairy ? 1.51f : 3.88f,0,roof,false);
            if(dairy)
            {
                var vent=barn.Offset(0,10.1f,-6.5f);
                Box(vent,0,.74f,0,1.67f,1.65f,1.67f,Lime);
                if(Detail) for(int j=0;j<4;j++) Box(vent,0,.73f+j*.21f,0,1.74f,.112f,1.74f,Chestnut);
                Roof(vent.Offset(0,1.62f,0),2.41f,2.41f,1.12f,1.13f,Tile,false);
            }
            var silo=Root.Offset(6,0,-3);
            Round(silo.At(0,-.28f,0),silo.At(0,9.6f,0),2.39f,2.39f,dairy ? Porcelain : Stone,20);
            Round(silo.At(0,9.52f,0),silo.At(0,11.61f,0),2.63f,.14f,roof,20);
            Shelter(silo.Offset(0,4.8f,0),3.9f,9.6f,3.9f,.75f);
            for(int j=0;j<=5;j++)
                Round(silo.At(0,j*1.86f,0),silo.At(0,j*1.86f+.126f,0),2.46f,2.46f,SteelBlue,20);
            if(Detail)
            {
                for(int s=-1;s<=1;s+=2)
                    Round(silo.At(s*.33f,.31f,2.59f),silo.At(s*.33f,10.31f,2.59f),.048f,.048f,Basalt);
                for(int j=0;j<25;j++) Box(silo,0,.53f+j*.385f,2.59f,.73f,.059f,.077f,SteelBlue);
                for(int j=0;j<4;j++) Box(silo,0,.39f+j*2.94f,2.43f,.79f,.123f,.411f,Basalt);
            }
            for(int i=0;i<5;i++)
            {
                var bale=Root.Offset(4.46f+i%3*1.47f+i/3*.735f,.53f+i/3*1.22f,3.54f);
                Round(bale.At(0,0,-1.18f),bale.At(0,0,1.18f),.706f,.706f,Ochre,14);
                for(int s=-1;s<=1;s+=2)
                {
                    Round(bale.At(0,0,s*.69f),bale.At(0,0,s*.78f),.724f,.724f,Canvas,14,false);
                    if(Detail) Round(bale.At(0,0,s*1.178f),bale.At(0,0,s*1.203f),.56f,.53f,Oak,14);
                }
            }
        }
        internal void Carport(bool quay)
        {
            // Cantilevers spring from behind the wheel stops, leaving the
            // full aisle and all ten bays open at ground level.
            var paint=quay ? Marine : SteelBlue;
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=0;j<=5;j++)
                {
                    float z=(j-2.5f)*3.14f;
                    var line=Root.Offset(5.99f*side,.009f,z);
                    Quad(line.At(-2.5f,0,-.052f),line.At(-2.5f,0,.052f),
                        line.At(2.5f,0,.052f),line.At(2.5f,0,-.052f),Porcelain);
                    if(j==5 || !Detail) continue;
                    var stop=Root.Offset(8.22f*side,0,z+1.57f);
                    Box(stop,0,.069f,0,.238f,.144f,1.72f,Basalt);
                    for(int k=-1;k<=1;k+=2)
                        Box(stop,0,.085f,k*.56f,.251f,.129f,.24f,Saffron);
                }
                Trough(Root.Offset(side*6.84f,0,8.4f),3.39f);
                Trough(Root.Offset(side*5.12f,0,-8.39f),6.2f);
            }
            for(int i=-2;i<=2;i++)
            {
                float z=i*3.14f;
                Box(Root,8.69f,1.45f,z,.219f,3.07f,.24f,paint);
                Box(Root,8.69f,.251f,z,.36f,.524f,.4f,Stone);
                Beam(Root.At(8.69f,2.13f,z),Root.At(6.41f,3.04f,z),North,.149f,.142f,paint);
                Beam(Root.At(8.99f,2.94f,z),Root.At(3.69f,3.41f,z),North,.184f,.205f,paint);
                if(Detail) Box(Root,5.06f,3.17f,z,1.69f,.068f,.168f,Milk);
            }
            Beam(Root.At(9.04f,3.09f,0),Root.At(3.55f,3.58f,0),North,16.49f,.132f,quay ? Zinc : Tile);
            Shelter(Root.Offset(6.3f,3.28f,0),5.44f,.22f,16.41f,.63f);
            if(Near) for(int i=-13;i<=13;i++)
                Beam(Root.At(9.04f,3.17f,i*.61f),Root.At(3.55f,3.66f,i*.61f),North,.056f,.09f,paint);
            Box(Root,3.61f,3.51f,0,.155f,.32f,16.68f,Porcelain);
            Box(Root,8.97f,3.05f,0,.197f,.31f,16.64f,paint);
            var post=Root.Offset(4.25f,0,8.59f);
            Box(post,0,1.62f,0,.148f,3.39f,.148f,SteelBlue);
            Box(post,0,2.79f,.053f,1.48f,1.54f,.227f,Porcelain);
            Box(post,0,2.79f,.144f,1.34f,1.41f,.114f,Indigo);
            var ticket=Root.Offset(-4.3f,0,8.45f);
            Box(ticket,0,.77f,0,.78f,1.63f,.642f,paint);
            Box(ticket,0,1.56f,0,.91f,.143f,.82f,Brass);
            Box(ticket,0,1.21f,.324f,.58f,.39f,.072f,SkyGlass);
            if(Detail)
            {
                Box(ticket,0,.76f,.337f,.37f,.063f,.043f,Ink);
                for(int j=-1;j<=1;j++) Box(ticket,.16f*j,.923f,.334f,.11f,.083f,.052f,j==0 ? Ember : Milk);
            }
        }
    }
}
