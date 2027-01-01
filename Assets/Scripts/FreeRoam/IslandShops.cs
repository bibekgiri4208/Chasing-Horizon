using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private enum ShopType { Market, Florist, Cafe, Noodles, Workshop, Office }

    private void Store(Lot l,string title,Color paint,ShopType type,float depth=4)
    {
        bool garage=type==ShopType.Workshop;
        float apron=depth<4 ? 2 : 3.6f;
        townPlots.Add(l.Offset(0,0,apron*.5f).Area(12.4f,8,depth*2+apron));
        l=l.Scaled(ShopScale);
        frontages.Add((l.Offset(0,0,depth),11.8f));
        Place(l,title,kit=>kit.Business(type,paint,depth));
        bool stall=type is ShopType.Market or ShopType.Florist;
        TownSolid(l,11.4f,garage ? 5 : stall ? 4.15f : 7,depth*2,title,true);
        float projection=type==ShopType.Noodles ? 1.31f : 0;
        BuildingSign(l.Offset(garage ? 1.2f : 0,garage ? 4.39f : 3.63f,depth+.363f+projection),
            title,garage ? 7.62f : 6.19f,.573f);
        if(type==ShopType.Cafe)
            for(int s=-1;s<=1;s+=2)
                TownSolid(l.Offset(3.52f*s,0,depth+2.31f),2.24f,.86f,1,"Cafe terrace");
        if(stall) TownSolid(l.Offset(3.15f,0,depth+1.12f),4,.9f,.95f,"Market stand");
    }

    private void Promenade(Lot l)
    {
        townPlots.Add(l.Area(35,1,3));
        Place(l,"Pier walk",kit=>kit.Promenade());
        for(int i=-2;i<=2;i++)
        {
            TownSolid(l.Offset(i*7-.71f,0,0).Scaled(HomeScale),2.82f,1,.75f,"Quay bench");
            TownSolid(l.Offset(i*7+1.98f,0,0),1.44f,.43f,.61f,"Quay planter");
        }
    }

    private sealed partial class HarbourKit
    {
        internal void Promenade()
        {
            Slab(Root,0,-.14f,0,35,.28f,3,Stone);
            Support(Root.Offset(0,.01f,1.34f),35,.08f,.29f);
            for(int i=-2;i<=2;i++)
            {
                var f=Root.Offset(i*7-.71f,0,0).Scaled(HomeScale);
                Bench(f.Offset(0,-.014f,0),2.82f);
                Trough(Root.Offset(i*7+1.98f,-.015f,0),1.38f);
                for(int s=-1;s<=1;s+=2) Box(f,s,.71f,-.31f,.085f,.73f,.093f,Ink);
                if(Detail) for(int j=0;j<3;j++) Box(f,0,.67f+.164f*j,-.26f,2.8f,.141f,.078f,Cedar);
            }
            if(Near) for(int i=-17;i<=17;i++) Box(Root,i,.01f,1.34f,.986f,.08f,.29f,Paver);
        }
        private void Shutter(Lot f,float w,float h,float opening,float top,Color32 paint)
        {
            var inset=Opening(f,w,h,opening,0,top,.41f,SteelBlue);
            int count=Detail ? 12 : 1;
            float step=top/count;
            for(int j=0;j<count;j++)
            {
                float y=(j+.5f)*step;
                if(j==8) Glaze(inset.Offset(0,j*step,0),opening,step,5,SteelBlue);
                else Face(inset,0,y,0,opening,step,j==3 ? paint : Stone);
                if(Near) Box(inset,0,y-step*.46f,.022f,opening,.031f,.056f,Basalt);
            }
            Box(f,0,top+.055f,.013f,opening+.14f,.13f,.28f,paint);
        }
        private void Fascia(Lot f,float width,Color32 paint)
        {
            Box(f,0,0,.204f,width,.815f,.266f,paint);
            for(int s=-1;s<=1;s+=2) Box(f,0,.396f*s,.317f,width+.085f,.051f,.078f,Brass);
        }

        private void MotorWorks(Lot f,float depth,Color32 paint)
        {
            var bay=f.Offset(1.2f,0,0);
            Returns(bay,9,5.08f,depth*2,Stone,SteelBlue);
            for(int s=-1;s<=1;s+=2)
            {
                Shutter(bay.Offset(2.25f*s,0,0),4.5f,5.08f,3.94f,3.75f,paint);
                var truss=s>0 ? bay : new Lot(m,bay.At(0,0,-depth*2),-North);
                GableEnd(truss.Offset(0,5.08f,0),9.84f,1.94f,Porcelain,paint);
                Box(bay,s*4.35f,1.87f,.079f,.217f,3.81f,.314f,paint);
                if(Detail)
                {
                    var pile=bay.Offset(s*4.06f,0,.92f);
                    Support(pile.Offset(0,.5f,0),.81f,1,.81f);
                    for(int j=0;j<4;j++)
                    {
                        Round(pile.At(0,.04f+j*.243f,0),pile.At(0,.27f+j*.243f,0),.424f,.424f,Ink,12);
                        if(Near) Round(pile.At(0,.11f+j*.243f,0),pile.At(0,.179f+j*.243f,0),.435f,.435f,Basalt,12,false);
                    }
                }
            }
            Roof(Turn(bay.Offset(0,5.14f,-depth+.13f),1),depth*2+1.51f,9.97f,2,0,SteelBlue,false);
            var office=f.Offset(-4.5f,0,0);
            Returns(office,2.4f,3.67f,depth*2,paint,Walnut,1,sharedSide:1);
            Bay(office,2.4f,3.67f,1.81f,0,2.8f,2,paint,Brass,true);
            Box(office,0,3.71f,-depth+.44f,2.98f,.29f,depth*2+1.63f,paint);
            Box(office,0,3.91f,-depth+.44f,3.12f,.15f,depth*2+1.77f,Porcelain);
            Fascia(bay.Offset(0,4.39f,0),8.02f,paint);
            Box(bay,0,3.89f,.54f,9.15f,.123f,1.31f,SteelBlue);
            if(Near) for(int i=-2;i<=2;i++)
                Box(bay,i*1.85f,3.805f,.92f,1.32f,.054f,.14f,Milk);
        }

        internal void Business(ShopType type,Color32 paint,float depth)
        {
            var f=Root.Offset(0,0,depth);
            bool dining=type==ShopType.Noodles,office=type==ShopType.Office;
            if(type==ShopType.Workshop)
            {
                MotorWorks(f,depth,paint);
                return;
            }
            var wall=dining ? Cedar : office ? Porcelain : Lime;
            var trim=dining ? Walnut : Marine;
            Plinth(f,11.4f,depth*2,.212f);
            var ground=f.Offset(0,.212f,0);
            Returns(ground,11.4f,3.94f,depth*2,wall,trim);
            var lobby=Opening(ground,2.72f,3.94f,2.31f,0,2.82f,.86f,trim);
            Glaze(lobby,2.31f,2.82f,4,Oak,true);
            Steps(f.Offset(0,0,.128f),2.58f,.212f,2);
            for(int s=-1;s<=1;s+=2)
            {
                var side=ground.Offset(s*3.53f,0,0);
                Bay(side,4.34f,3.94f,3.77f,.43f,2.78f,5,wall,trim);
                Box(side,s*2.1f,1.96f,.063f,.196f,3.95f,.189f,trim);
                if(dining) Slats(side.Offset(0,.49f,.119f),3.71f,1.54f,.153f,Chestnut);
            }
            Fascia(f.Offset(0,3.63f,dining ? 1.31f : 0),6.61f,paint);
            if(type is not (ShopType.Market or ShopType.Florist))
            {
                float retreat=office ? 0 : dining ? .48f : 1.36f;
                var row=f.Offset(0,4.152f,-retreat);
                Returns(row,11.4f,2.81f,depth*2-retreat,wall,trim);
                for(int i=-1;i<=1;i++)
                    Bay(row.Offset(i*3.8f,0,0),3.8f,2.81f,3.14f,.48f,2.46f,4,wall,trim);
                Box(f,0,4.13f,-.51f,11.89f,.235f,2.45f,trim);
                if(office)
                {
                    Box(Root,0,7,0,12.1f,.42f,depth*2+.91f,paint);
                    Box(Root,0,7.27f,0,12.27f,.157f,depth*2+1.08f,Lime);
                    Terrace(f.Offset(0,3.04f,-.032f),8.8f,2.33f,.77f,.26f,Marine,false);
                    Box(f,-3.7f,.75f,2,.67f,1.45f,.71f,Ember);
                    Box(f,-3.7f,1.1f,2.37f,.5f,.123f,.047f,Ink);
                    return;
                }
                var roof=row.Offset(0,2.89f,-depth+retreat*.5f);
                Roof(roof,12.56f,depth*2-retreat+1.84f,dining ? 2.41f : 2.08f,dining ? 3.28f : 0,
                    dining ? Tile : Copper,dining);
                if(!dining)
                {
                    for(int s=-1;s<=1;s+=2)
                        GableEnd(Turn(roof.Offset(s*5.7f,-.06f,0),s),depth*2-retreat+1.73f,2.08f,Lime,Chestnut);
                    Rail(f.Offset(0,4.25f,.54f),11.48f,.89f,trim,.19f);
                }
            }
            else
                Roof(Root.Offset(0,4.21f,0),12.39f,depth*2+1.37f,1.71f,2.01f,Zinc,false);
            if(dining)
            {
                Roof(f.Offset(0,2.96f,.63f),11.82f,1.88f,.49f,.76f,Tile,true);
                for(int j=-2;j<=2;j++)
                {
                    var cloth=f.Offset(j*.634f,2.47f,1.42f);
                    Box(cloth,0,0,0,.602f,.787f,.047f,paint);
                    Quad(cloth.At(0,.2f,.036f),cloth.At(-.2f,0,.036f),cloth.At(0,-.2f,.036f),cloth.At(.2f,0,.036f),Milk);
                }
                for(int s=-1;s<=1;s+=2)
                {
                    Slab(f,s*5.46f,1.47f,1.34f,.182f,2.95f,.182f,Chestnut);
                    if(Detail) for(int j=0;j<3;j++) Lantern(f.Offset(s*(2.91f+j*.91f),2.15f,1.22f),.281f,j==1 ? Milk : Ember);
                }
                return;
            }
            Awning(f.Offset(0,3.14f,0),11.28f,1.63f,paint);
            if(type==ShopType.Cafe)
            {
                if(Detail)
                {
                    for(int s=-1;s<=1;s+=2) CafeSet(f.Offset(3.52f*s,.013f,2.31f));
                    MenuBoard(f.Offset(1.56f,.015f,2.53f));
                }
                return;
            }
            for(int i=0;i<4;i++)
            {
                var crate=f.Offset(1.65f+i,0,1.12f);
                Box(crate,0,.393f,0,.96f,.762f,.87f,Chestnut);
                Box(crate,0,.72f,0,.985f,.181f,.96f,Oak);
                if(!Detail) continue;
                for(int j=0;j<3;j++) Box(crate,0,.19f+j*.16f,.434f,.92f,.13f,.047f,Cedar);
                if(type==ShopType.Florist)
                {
                    Box(crate,0,.817f,0,.87f,.048f,.79f,Walnut);
                    for(int j=-1;j<=1;j++) Flowers(crate.Offset(0,.84f,.26f*j),.86f);
                    continue;
                }
                Color32 goods=depth<4 ? Mist : i switch { 0=>Rose,1=>Ochre,2=>Tea,_=>Ember };
                for(int j=0;j<9;j++)
                {
                    var p=crate.At((j%3-1)*.286f,.779f,(j/3-1)*.27f);
                    Round(p,p+Up*.18f,.144f,.089f,goods,6);
                }
            }
            Trough(f.Offset(-3.61f,.012f,1.23f),3.27f);
        }
    }
}
