using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private sealed partial class HarbourKit
    {
        internal void Bakery()
        {
            Street(15.5f);
            // Tall bakehouse with an exposed gable truss and upper hayloft.
            var high=Root.Offset(2.89f,0,3.35f);
            Plinth(high,6.45f,8.33f,.25f);
            var counter=high.Offset(0,.25f,0);
            Returns(counter,6.45f,3.41f,8.33f,Lime,Marine,2);
            var recess=Opening(counter,6.45f,3.41f,5.77f,.66f,2.87f,1.21f,Marine);
            Glaze(recess,5.77f,2.21f,5,Oak);
            Box(counter,0,.65f,-.4f,5.98f,.143f,1.75f,Cedar);
            Slats(counter.Offset(0,.025f,.061f),5.66f,.54f,.123f,Chestnut);
            Box(counter,0,.148f,.16f,5.96f,.079f,.13f,Brass);
            for(int s=-1;s<=1;s+=2)
            {
                Box(counter,1.48f*s,1.79f,-.06f,.11f,2.2f,.16f,Marine);
                Lantern(counter.Offset(s*1.97f,2.21f,-.45f),.192f,Milk);
            }
            if(Detail)
                for(int i=-2;i<=2;i++) BreadTray(counter.Offset(i*1.058f,.722f,-.15f),i);
            var loft=counter.Offset(0,3.41f,0);
            Returns(loft,6.45f,2.43f,8.33f,Sand,Marine,2);
            for(int i=-1;i<=1;i++)
            {
                var bay=loft.Offset(i*2.15f,0,0);
                Bay(bay,2.15f,2.43f,1.65f,.48f,2.09f,2,Lime,Marine);
                Box(bay,.99f,1.18f,.045f,.16f,2.41f,.15f,Chestnut);
            }
            Box(loft,0,.086f,.02f,6.6f,.258f,.21f,Chestnut);
            var gable=loft.Offset(0,2.43f,0);
            GableEnd(gable,7.75f,3.06f,Lime,Chestnut);
            GableEnd(new Lot(m,gable.At(0,0,-8.33f),-North),7.75f,3.06f,Lime,Chestnut);
            Roof(Turn(gable.Offset(0,.07f,-4.12f),1),9.84f,7.85f,3.12f,0,Zinc,false);
            // Raised roundel with a gilded wheat sprig.
            Medallion(gable.Offset(0,1.13f,.23f),.776f);
            Awning(counter.Offset(0,3.11f,0),6.62f,1.78f,Ember);

            // A separate lower tea room and deeply sheltered entrance.
            var wing=Root.Offset(-3.57f,0,2.45f);
            Plinth(wing,6.47f,7.18f,.25f);
            var tea=wing.Offset(0,.25f,0);
            Returns(tea,6.47f,3.72f,7.18f,Lime,Marine,2,sharedSide:1);
            var door=tea.Offset(1.7f,0,0);
            Bay(door,3.07f,3.72f,2.45f,0,2.85f,4,Marine,Oak,true);
            Bay(tea.Offset(-1.535f,0,0),3.4f,3.72f,2.86f,.38f,2.83f,3,Marine,Oak);
            Box(door,0,-.079f,.46f,3.12f,.167f,.96f,Paver);
            Steps(door.Offset(0,-.25f,.94f),3.2f,.24f,2);
            Roof(wing.Offset(0,4.03f,-3.11f),7.65f,9.07f,1.42f,2.26f,Zinc,false);
            Drain(wing,-3.32f,4.03f,1.43f);
            for(int s=-1;s<=1;s+=2)
                Box(wing,3.13f*s,2.08f,1.13f,.16f,3.91f,.17f,Marine);
            Box(wing,0,3.81f,1.13f,6.67f,.19f,.23f,Chestnut);
            Box(wing,0,3.432f,1.13f,5.54f,.69f,.166f,Marine);
            Box(wing,0,3.104f,1.15f,5.59f,.036f,.184f,Brass);
            if(Detail)
            {
                // Bracket and projecting blade sign readable down the street.
                Box(high,3.075f,3.93f,1.2f,.083f,.1f,2.4f,Ink);
                Beam(high.At(3.075f,4.52f,0),high.At(3.075f,3.96f,1.61f),high.right,.062f,.062f,Ink);
                for(int s=-1;s<=1;s+=2)
                {
                    Box(high,3.075f,3.58f,1.98f+s*.23f,.043f,.69f,.044f,Brass);
                    Medallion(Turn(high.Offset(3.075f+s*.032f,2.92f,1.98f),s),.485f);
                }
                CafeSet(wing.Offset(-1.63f,.13f,2.72f));
                CafeSet(high.Offset(1.92f,.13f,2.28f));
                MenuBoard(door.Offset(1.57f,-.12f,2.57f));
            }
            Trough(Root.Offset(-5.34f,.12f,6.54f),2.27f);
            Trough(Root.Offset(6.08f,.12f,6.54f),2.14f);
            // Tile the forecourt up to the through pavement.
            int tiles=Near ? 19 : 1;
            float pitch=15.5f/tiles;
            for(int i=0;i<tiles;i++)
                Box(Root,pitch*(i+.5f)-7.75f,.076f,4.42f,pitch-.012f,.081f,5.1f,Paver);
        }
        private void Awning(Lot f,float width,float depth,Color32 stripe)
        {
            Shelter(f.Offset(0,-.28f,depth*.5f),width,.18f,depth,.48f);
            const int stripes=17;
            float step=width/stripes;
            for(int i=0;i<stripes;i++)
            {
                float x=step*(i+.5f)-width*.5f;
                Color32 cloth=i%2==0 ? stripe : Canvas;
                Vector3 Rim(float dx,float t) => f.At(x+dx,-.51f*t-.094f*Sin(t*PI),depth*t);
                int n=Near ? 4 : 1;
                float r=step*.5f;
                for(int j=0;j<n;j++)
                {
                    float a=(float)j/n,b=(j+1f)/n;
                    Quad(Rim(-r,a),Rim(-r,b),Rim(r,b),Rim(r,a),cloth);
                }
                var hem=f.Offset(x,-.51f,depth);
                Face(hem,0,-.07f,0,step,.14f,cloth);
                for(int j=0;j<6;j++)
                {
                    Vector3 Edge(int k)=>hem.At(r*Cos(k*PI/6),-.14f-.11f*Sin(k*PI/6),0);
                    Tri(hem.At(0,-.14f,0),Edge(j+1),Edge(j),cloth);
                }
            }
            if(!Detail) return;
            for(int i=-1;i<=1;i++)
            {
                float x=i*(width*.5f-.21f);
                Beam(f.At(x,-1.34f,-1.21f),f.At(x,-.55f,depth-.039f),f.right,.05f,.054f,Brass);
            }
        }
        private void Medallion(Lot f,float radius)
        {
            Round(f.centre,f.At(0,0,.078f),radius,radius,Brass,24);
            Round(f.At(0,0,.079f),f.At(0,0,.103f),radius*.9f,radius*.9f,Marine,24);
            if(!Detail) return;
            Box(f,0,0,.122f,.034f,radius*1.34f,.038f,Brass);
            for(int i=0;i<3;i++)
            for(int s=-1;s<=1;s+=2)
            {
                float y=(i*.31f-.53f)*radius;
                var p=f.At(0,y,.125f);
                var d=f.right*(radius*s);
                Quad(p,p+d*.34f+Up*(.135f*radius),p+d*.46f+Up*(.439f*radius),
                    p+d*.105f+Up*(.31f*radius),Milk);
            }
        }
        private void BreadTray(Lot f,int variety)
        {
            Box(f,0,.053f,0,.99f,.101f,.74f,Oak);
            for(int j=0;j<3;j++)
            {
                var loaf=f.Offset((j-1)*.305f,.145f,0);
                Round(loaf.At(0,0,-.284f),loaf.At(0,.061f,.28f),.131f,.116f,
                    Tone(Copper,1.2f+.112f*Sin(6*variety+j)),8);
                if(Near)
                    for(int k=-1;k<=1;k++)
                        Box(loaf,0,.152f+k*.011f,k*.109f,.157f,.022f,.031f,Canvas);
            }
        }
        private void CafeSet(Lot f)
        {
            Round(f.centre,f.At(0,.7f,0),.057f,.034f,Ink);
            Round(f.centre,f.At(0,.07f,0),.286f,.21f,Ink);
            Round(f.At(0,.7f,0),f.At(0,.76f,0),.498f,.498f,Oak,16);
            for(int s=-1;s<=1;s+=2)
            {
                var seat=f.Offset(.86f*s,0,.08f*s);
                Round(seat.At(0,.41f,0),seat.At(0,.47f,0),.271f,.271f,Chestnut,10);
                for(int j=-1;j<=1;j+=2)
                for(int k=-1;k<=1;k+=2)
                    Round(seat.At(j*.19f,0,k*.19f),seat.At(j*.139f,j==s ? .91f : .431f,k*.139f),.018f,.018f,Ink);
                Box(seat,.17f*s,.82f,0,.054f,.174f,.457f,Oak);
            }
        }
        private void MenuBoard(Lot f)
        {
            for(int s=-1;s<=1;s+=2)
                Beam(f.At(0,0,s*.31f),f.At(0,1.18f,0),f.right,s==1 ? .823f : .77f,.061f,Oak);
            Beam(f.At(0,.18f,.3f),f.At(0,1.08f,.066f),f.right,.708f,.034f,SlateBoard);
            for(int j=0;j<5;j++)
                Box(f,0,.92f-j*.129f,.135f+j*.034f,j==0 ? .32f : .55f,.024f,.026f,Canvas);
        }
        private static readonly Color32 SlateBoard=new(36,63,59,255);
    }
}
