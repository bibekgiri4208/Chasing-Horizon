using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private sealed partial class HarbourKit
    {
        private static readonly Color32
            BlueSlate=new(79,103,144,250), Casement=new(240,240,218,255),
            Lapboard=new(255,204,130,243), Firebrick=new(193,86,64,246),
            Enamel=new(55,90,130,255), Poppy=new(235,61,58,245),
            Flour=new(255,241,202,245), Crust=new(246,153,61,242);

        internal void Bakery()
        {
            Street(15.5f);
            painted=true;
            // Tall bakehouse with an exposed gable truss and upper hayloft.
            var high=Root.Offset(2.89f,0,3.35f);
            Plinth(high,6.45f,8.33f,.25f);
            var counter=high.Offset(0,.25f,0);
            Returns(counter,6.45f,3.41f,8.33f,Firebrick,Casement,2);
            var recess=Opening(counter,6.45f,3.41f,5.77f,.66f,2.87f,1.68f,Firebrick);
            Bakehouse(recess);
            Box(recess,0,2.176f,.84f,5.755f,.059f,1.673f,Chestnut);
            Box(counter,0,.65f,-.59f,5.98f,.143f,2.13f,Oak);
            Box(counter,0,.544f,.4f,5.94f,.07f,.12f,Enamel);
            for(int s=-1;s<=1;s+=2)
            {
                Box(counter,2.91f*s,1.79f,.052f,.129f,2.24f,.16f,Casement);
                Box(counter,1.48f*s,1.79f,-.59f,.096f,2.2f,.16f,Casement);
                Lantern(counter.Offset(s*1.97f,2.264f,-.45f),.192f,Saffron);
            }
            if(Detail)
                for(int i=-2;i<=2;i++) BreadTray(counter.Offset(i*1.058f,.722f,-.025f),i);
            var loft=counter.Offset(0,3.41f,0);
            Returns(loft,6.45f,2.43f,8.33f,Lapboard,Casement,2);
            for(int i=-1;i<=1;i++)
            {
                var bay=loft.Offset(i*2.15f,0,0);
                Bay(bay,2.15f,2.43f,1.41f,.48f,2.09f,2,Lapboard,Casement);
                if(Detail) Box(bay,0,.394f,.101f,1.72f,.094f,.238f,Enamel);
            }
            Box(loft,0,.086f,.02f,6.6f,.258f,.21f,Casement);
            var gable=loft.Offset(0,2.43f,0);
            GableEnd(gable,7.75f,3.06f,Porcelain,Enamel);
            GableEnd(new Lot(m,gable.At(0,0,-8.33f),-North),7.75f,3.06f,Porcelain,Enamel);
            Roof(Turn(gable.Offset(0,.07f,-4.12f),1),9.84f,7.85f,3.12f,0,BlueSlate,false);
            var stack=gable.Offset(-2.18f,0,-2.6f);
            Box(stack,0,1.49f,0,.94f,2.97f,.82f,Firebrick);
            Box(stack,0,2.86f,0,1.09f,.155f,.98f,Casement);
            Box(stack,0,3.02f,0,1.14f,.149f,1.02f,BlueSlate);
            for(int s=-1;s<=1;s+=2)
                Round(stack.At(.237f*s,3.08f,0),stack.At(.237f*s,3.41f,0),.158f,.188f,Copper);
            // Raised roundel with a gilded wheat sprig.
            Medallion(gable.Offset(0,1.13f,.23f),.776f);
            Awning(counter.Offset(0,3.11f,0),6.62f,1.78f,Poppy);

            // A separate lower tea room and deeply sheltered entrance.
            var wing=Root.Offset(-3.57f,0,2.45f);
            Plinth(wing,6.47f,7.18f,.25f);
            var tea=wing.Offset(0,.25f,0);
            Returns(tea,6.47f,3.72f,7.18f,Lapboard,Casement,2,sharedSide:1);
            var door=tea.Offset(1.7f,0,0);
            Bay(door,3.07f,3.72f,2.45f,0,2.85f,4,Firebrick,Enamel,true);
            Bay(tea.Offset(-1.535f,0,0),3.4f,3.72f,2.86f,.38f,2.83f,3,Firebrick,Casement);
            Box(door,0,-.079f,.46f,3.12f,.167f,.96f,Paver);
            Steps(door.Offset(0,-.25f,.94f),3.2f,.24f,2);
            Roof(wing.Offset(0,4.03f,-3.11f),7.65f,9.07f,1.42f,2.26f,BlueSlate,false);
            Drain(wing,-3.32f,4.03f,1.43f);
            for(int s=-1;s<=1;s+=2)
            {
                Box(wing,3.13f*s,2.08f,1.13f,.16f,3.91f,.17f,Casement);
                Box(wing,3.13f*s,.449f,1.13f,.38f,.72f,.38f,Firebrick);
                Box(wing,3.13f*s,.833f,1.13f,.436f,.095f,.436f,Casement);
            }
            Box(wing,0,3.81f,1.13f,6.67f,.19f,.23f,Casement);
            Box(wing,0,3.432f,1.13f,5.54f,.69f,.166f,Enamel);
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
            // Terracotta border runs between the two flower beds.
            Box(Root,0,.076f,4.42f,15.49f,.081f,5.1f,new Color32(191,174,162,247));
            if(Detail)
                Box(Root,.34f,.114f,6.55f,9.28f,.023f,.343f,Firebrick);
        }

        // The hatch is open. Keep the back, shelves and goods at different
        // depths so the display moves behind its posts on a drive past.
        private void Bakehouse(Lot f)
        {
            Face(f,0,1.105f,0,5.77f,2.21f,new Color32(118,61,47,244));
            if(!Detail) return;
            for(int row=0;row<3;row++)
            {
                var shelf=f.Offset(0,.29f+.49f*row,.28f);
                // Sink the rear face into the wall; at zero both surfaces
                // occupy exactly the same depth from oblique angles.
                // One honey-coloured lip. A separate glowing strip shrinks
                // below a pixel at street distance and flashes through the ink.
                Box(shelf,0,-.012f,-.012f,5.73f,.106f,.584f,Tone(Oak,1.1f));
                for(int j=-7;j<=7;j++)
                {
                    var pot=shelf.Offset(j*.354f,.043f,0);
                    if((j+row+8)%5==0) continue;
                    float r=.112f+.021f*Cos(j*7+row);
                    if(row==2)
                    {
                        float h=.27f+.044f*Sin(j*15);
                        Round(pot.centre,pot.At(0,h,0),r,r,j%2==0 ? Crust : Ember);
                        Round(pot.At(0,h-.014f,0),pot.At(0,h+.038f,0),r+.01f,r+.01f,Milk);
                        if(Near) Box(pot,0,h*.52f,r,.129f,.105f,.018f,Canvas);
                    }
                    else
                    {
                        Loaf(pot,r*1.16f,row==0 ? .21f : .147f,Tone(Crust,.83f+.14f*Sin(j*16+row)));
                    }
                }
            }
            for(int j=-1;j<=1;j+=2)
                Box(f,j*1.62f,1.08f,.103f,.11f,2.14f,.124f,Chestnut);
        }
        private void Awning(Lot f,float width,float depth,Color32 stripe)
        {
            Shelter(f.Offset(0,-.28f,depth*.5f),width,.18f,depth,.48f);
            const int stripes=17;
            float step=width/stripes;
            for(int i=0;i<stripes;i++)
            {
                // Share exact end points, including the two ends of each
                // scallop, so sub-pixel camera motion cannot expose a crack.
                float left=step*i-width*.5f,right=step*(i+1)-width*.5f;
                Color32 cloth=i%2==0 ? stripe : painted ? Flour : Canvas;
                Vector3 Rim(float x,float t) => f.At(x,-.51f*t-.094f*Sin(t*PI),depth*t);
                int n=Near ? 4 : 1;
                float r=step*.5f;
                var canopy=cloth;
                canopy.a=(byte)(i%2==0 ? 241 : 240);
                for(int j=0;j<n;j++)
                {
                    float a=(float)j/n,b=(j+1f)/n;
                    Quad(Rim(left,a),Rim(left,b),Rim(right,b),Rim(right,a),canopy);
                }
                var hem=f.Offset(0,-.51f,depth);
                Quad(hem.At(left,-.14f,0),Rim(left,1),Rim(right,1),hem.At(right,-.14f,0),canopy);
                float centre=(left+right)*.5f;
                for(int j=0;j<6;j++)
                {
                    Vector3 Edge(int k)=>k==0 ? hem.At(right,-.14f,0) : k==6 ? hem.At(left,-.14f,0) :
                        hem.At(centre+r*Cos(k*PI/6),-.14f-.11f*Sin(k*PI/6),0);
                    Tri(hem.At(centre,-.14f,0),Edge(j+1),Edge(j),cloth);
                }
            }
            if(!Detail) return;
            for(int i=-1;i<=1;i++)
            {
                if(painted && i==0) continue;
                float x=i*(width*.5f-.21f);
                Beam(f.At(x,-1.34f,painted ? 0 : -1.21f),f.At(x,-.55f,depth-.039f),f.right,.05f,.054f,Brass);
            }
        }
        private void Medallion(Lot f,float radius)
        {
            Round(f.centre,f.At(0,0,.078f),radius,radius,Brass,24);
            Round(f.At(0,0,.079f),f.At(0,0,.103f),radius*.9f,radius*.9f,Enamel,24);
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
            Box(f,0,.132f,.346f,.986f,.074f,.045f,Cedar);
            bool rolls=variety%2!=0;
            int count=rolls ? 3 : 2;
            for(int j=0;j<count;j++)
            {
                var tray=f.Offset(.95f*((j+.5f)/count-.5f),.105f,0);
                var crust=Tone(Crust,.94f+.105f*Sin(6*variety+j));
                if(rolls)
                {
                    Loaf(tray.Offset(0,0,.161f),.143f,.141f,crust);
                    Loaf(tray.Offset(0,0,-.157f),.138f,.145f,Tone(crust,.9f));
                }
                else Loaf(tray,.204f,.313f,crust);
            }
        }
        private void Loaf(Lot f,float width,float depth,Color32 crust)
        {
            // Flat base, rolled shoulder and a domed top. Keep the scoring
            // flush with the crown so it reads from the low driving camera.
            int sides=Near ? 10 : 6;
            float height=width*1.21f;
            Vector3 Ring(int j,float radius,float rise)
            {
                float a=(j%sides)*(2*PI/sides);
                return f.At(width*radius*Cos(a),rise*height,depth*radius*Sin(a));
            }
            for(int j=0;j<sides;j++)
            {
                void Band(float lo,float r,float hi,float end,Color32 c) =>
                    Quad(Ring(j,r,lo),Ring(j,end,hi),Ring(j+1,end,hi),Ring(j+1,r,lo),c);
                Band(0,.74f,.31f,1,Tone(crust,.71f));
                Band(.31f,1,.72f,.84f,crust);
                Band(.72f,.84f,.96f,.42f,Tone(crust,1.1f));
                Tri(Ring(j,.42f,.96f),f.At(0,height,0),Ring(j+1,.42f,.96f),Tone(crust,1.17f));
            }
            if(!Near) return;
            var cut=new Color32(255,228,152,242);
            for(int s=-1;s<=1;s+=2)
            {
                var centre=f.At(0,height*.975f,s*depth*.29f);
                Tri(centre-f.front*.026f,centre+f.front*.026f,f.At(width*.54f,height*.872f,depth*(s*.29f+.17f)),cut);
                Tri(centre+f.front*.026f,centre-f.front*.026f,f.At(-width*.54f,height*.872f,depth*(s*.29f-.17f)),cut);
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
