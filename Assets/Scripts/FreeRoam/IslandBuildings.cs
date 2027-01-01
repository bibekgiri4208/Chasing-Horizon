using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private enum House { Cottage, AFrame, Villa, Terrace, Modern }

    private void Home(Lot l,House type,int style)
    {
        bool chalet=type==House.AFrame, cottage=type==House.Cottage;
        float width=chalet ? 8.9f : cottage ? 8.4f : 9.4f;
        townPlots.Add(l.Offset(0,0,1.6f).Area(10.75f,8,11.6f));
        l=l.Scaled(HomeScale);
        Place(l,$"{type} {style}",kit=>kit.Home(type,style));
        Approach(l,2.15f,chalet || cottage ? 6.82f : 7.38f,-.005f);
        if(type==House.Modern) Approach(l.Offset(-2.91f,0,0),3.59f,7.57f,.039f);
        TownSolid(l,width,chalet ? 1 : cottage ? 3.62f : 6.5f,8,"Harbour home",true);
        if(chalet)
        {
            TownSolid(l.Offset(0,1,0),6.85f,2.6f,8,"Cabin loft");
            TownSolid(l.Offset(0,3.6f,0),3.85f,2.9f,8,"Cabin ridge");
        }
        if(chalet || cottage)
            TownSolid(l.Offset(0,0,4.89f),7.52f,.46f,1.78f,"Veranda");
        else
            TownSolid(l.Offset(0,0,4.77f),2.58f,.34f,1.54f,"Entrance steps");
        if(type!=House.Modern)
            TownSolid(l.Offset(-3.29f,0,7),3.34f,1.3f,.36f,"Garden wall");
        TownSolid(l.Offset(3.29f,0,7),3.34f,1.3f,.36f,"Garden wall");
    }

    private void Apartments(Lot l,int floors,Color wall,string sign=null)
    {
        townPlots.Add(l.Offset(0,0,1.62f).Area(16.8f,16,13.2f));
        l=l.Scaled(HomeScale);
        frontages.Add((l.Offset(0,0,3.3f),15.7f));
        Place(l,sign ?? $"Apartments {floors} {ColorUtility.ToHtmlStringRGB(wall)}",
            kit=>kit.Flats(floors,wall,sign!=null));
        TownSolid(l.Offset(0,0,-.85f),15.6f,floors*3.12f,8.3f,"Harbour apartments",true);
        TownSolid(l.Offset(0,0,4.47f),4.25f,.36f,2.34f,"Entrance steps");
        if(sign!=null) BuildingSign(l.Offset(0,2.97f,6.16f),sign,4.7f,.49f);
    }

    private void ClockHall(Lot l)
    {
        townPlots.Add(l.Offset(0,0,2).Area(19,19,15));
        l=l.Scaled(LandmarkScale);
        frontages.Add((l.Offset(0,0,5.5f),18.4f));
        Place(l,"Harbour Hall",kit=>kit.Hall());
        TownSolid(l,18,6.58f,11,"Harbour hall",true);
        TownSolid(l.Offset(0,0,3.8f),5.35f,14,5.35f,"Clock tower",true);
        TownSolid(l.Offset(0,0,7.21f),5.7f,.47f,1.58f,"Entrance steps");
        BuildingSign(l.Offset(0,3.61f,8.186f),"HARBOUR HALL",5.12f,.56f);
    }

    private sealed partial class HarbourKit
    {
        private void Chimney(Lot f,float height)
        {
            Box(f,0,height*.5f,0,.77f,height,.89f,Copper);
            Box(f,0,height-.14f,0,.92f,.18f,1.04f,Basalt);
            for(int s=-1;s<=1;s+=2)
                Round(f.At(0,height-.08f,.217f*s),f.At(0,height+.34f,.217f*s),.17f,.21f,Chestnut);
        }

        // The A-frame is a pair of pitched shells. The triangular end walls
        // sit behind the rafters, with separate trapezoidal lights each side.
        private void Chalet(Color32 roof,bool tall)
        {
            float peak=tall ? 8.7f : 7.62f;
            var baseLine=Root.Offset(0,0,4);
            Plinth(baseLine,8.9f,8,.46f);
            float Span(float y)=>4.53f*(peak-y)/(peak-.35f);
            for(int s=-1;s<=1;s+=2)
            {
                var a=Root.At(s*4.53f,.35f,-4.67f);
                var b=Root.At(0,peak,-4.67f);
                var end=North*10.02f;
                Beam(a+end*.5f,b+end*.5f,North,10.02f,.245f,roof);
                if(Near)
                    for(int i=1;i<=16;i++)
                        Beam(Vector3.MoveTowards(a,b,.042f)+North*(i*.59f),
                            Vector3.MoveTowards(b,a,.32f)+North*(i*.59f),North,.061f,.316f,Tone(roof,1.26f));
                for(int i=0;i<2;i++)
                {
                    var offset=i==0 ? -North*.035f : end+North*.035f;
                    Beam(Vector3.MoveTowards(a,b,-.065f)+offset,Vector3.MoveTowards(b,a,.47f)+offset,North,.27f,.41f,Chestnut);
                    var accent=offset+North*(i==0 ? -.146f : .146f);
                    if(Detail) Beam(Vector3.MoveTowards(a,b,.079f)+accent,Vector3.MoveTowards(b,a,.49f)+accent,
                        North,.044f,.13f,Oak);
                }
                var f=s>0 ? baseLine : new Lot(m,Root.At(0,0,-4),-North);
                float tie=tall ? 3.67f : 3.29f;
                var frame=f.Offset(0,.46f,0);
                Bay(frame,2.58f,tie-.46f,2.13f,s>0 ? 0 : .46f,tie-.73f,3,Cedar,Oak,s>0);
                float top=Span(tie),foot=Span(.46f);
                for(int j=-1;j<=1;j+=2)
                {
                    Quad(f.At(j*1.29f,.46f,-.13f),f.At(j*foot,.46f,-.13f),
                        f.At(j*top,tie,-.13f),f.At(j*1.29f,tie,-.13f),SkyGlass);
                    Box(f,j*1.29f,(tie+.46f)*.5f,-.029f,.16f,tie-.46f,.32f,Chestnut);
                    // Keep glazing beads under the pitched skin, including
                    // where the rear end wall crosses a standing seam.
                    Beam(f.At(j*(foot-.145f),.46f,.03f),f.At(j*(Span(peak-.72f)-.145f),peak-.72f,.03f),
                        f.front,.24f,.32f,Cedar);
                    if(Detail)
                    {
                        Box(f,j*2.19f,(tie+.46f)*.5f,-.053f,.091f,tie-.46f,.17f,Oak);
                        Box(f,j*1.05f,tie+(peak-tie)*.303f,-.067f,.109f,(peak-tie)*.606f,.19f,Oak);
                    }
                }
                Box(f,0,tie,.049f,top*2+.25f,.25f,.38f,Chestnut);
                Tri(f.At(-top,tie,-.15f),f.At(top,tie,-.15f),f.At(0,peak,-.15f),SmokeGlass);
                Box(f,0,(tie+peak)*.5f,.026f,.18f,peak-tie,.36f,Cedar);
                Box(f,0,(tie+peak)*.5f,-.042f,top,.12f,.235f,Oak);
                Box(f,0,peak-.29f,.023f,.58f,.61f,.56f,Chestnut);
                Shelter(f.Offset(0,2,-.25f),6,3.5f,.25f,.5f);
                Shelter(f.Offset(0,4.62f,-.25f),3,2,.25f,.52f);
            }
            Round(Root.At(0,peak,-4.94f),Root.At(0,peak,5.62f),.235f,.235f,roof);
            for(int s=-1;s<=1;s+=2)
                Box(Root,0,peak-.31f,.34f+5.045f*s,.58f,.52f,.31f,Chestnut);
            Chimney(Root.Offset(-2.58f,3,-1.74f),3.56f);
            Lantern(baseLine.Offset(1.31f,2.37f,.32f),.29f,Milk);
        }

        private void Cottage(Color32 wall,Color32 roof,bool wide)
        {
            var f=Root.Offset(0,.46f,4);
            Plinth(Root.Offset(0,0,4),8.4f,8,.46f);
            Returns(f,8.4f,3.12f,8,wall,Chestnut);
            Bay(f,2.4f,3.12f,1.8f,0,2.59f,2,Chestnut,Oak,true);
            for(int s=-1;s<=1;s+=2)
            {
                var bay=f.Offset(2.7f*s,0,0);
                Bay(bay,3,3.12f,1.73f,.67f,2.5f,3,wall,Chestnut);
                if(Detail)
                for(int j=-1;j<=1;j+=2)
                {
                    Box(bay,j*1.2f,1.58f,.091f,.43f,1.89f,.105f,roof);
                    for(int i=0;i<6;i++) Box(bay,j*1.2f,.91f+i*.27f,.15f,.37f,.067f,.061f,Tone(roof,1.23f));
                }
                Box(f,s*1.47f,1.27f,1.5f,.18f,2.62f,.21f,Walnut);
                if(Detail) Beam(f.At(s*1.47f,1.83f,1.5f),f.At(s*.79f,2.52f,1.5f),f.front,.145f,.14f,Oak);
            }
            float rise=wide ? 2.37f : 3.32f;
            Roof(Turn(Root.Offset(0,3.64f,0),1),9.35f,9.87f,rise,0,roof,false);
            GableEnd(f.Offset(0,3.12f,0),9.78f,rise,wall,Chestnut);
            GableEnd(new Lot(m,Root.At(0,3.58f,-4),-North),9.78f,rise,wall,Chestnut);
            Round(f.At(0,4.25f,.14f),f.At(0,4.25f,.26f),.65f,.65f,Chestnut,16);
            Round(f.At(0,4.25f,.25f),f.At(0,4.25f,.29f),.53f,.53f,SkyGlass,16);
            Box(f,0,4.25f,.31f,1.12f,.072f,.096f,Oak);
            Box(f,0,4.25f,.319f,.072f,1.12f,.105f,Oak);
            if(wide) Roof(f.Offset(0,2.78f,.87f),8.37f,2.29f,.67f,1.3f,roof,false);
            else
            {
                GableEnd(f.Offset(0,2.64f,1.53f),3.78f,1.13f,Lime,Chestnut);
                Roof(Turn(f.Offset(0,2.72f,.71f),1),2.58f,3.91f,1.19f,0,roof,false);
            }
            Chimney(Root.Offset(2.81f,3.51f,-1.86f),3.24f);
            Lantern(f.Offset(.99f,1.98f,1.35f),.215f,Milk);
        }

        internal void Home(House type,int style)
        {
            Color32 wall=style switch { 0=>Porcelain,1=>Peach,2=>Mist,3=>Lime,_=>Mint };
            wall.a=254;
            var roof=style switch { 0=>Copper,1=>Tile,2=>Zinc,3=>SteelBlue,_=>Marine };
            bool modern=type==House.Modern;
            if(type is House.AFrame or House.Cottage)
            {
                if(type==House.AFrame) Chalet(roof,style%2==0);
                else Cottage(wall,roof,style%2==0);
                Box(Root,0,.22f,4.91f,7.64f,.43f,1.81f,Walnut);
                int n=Near ? 10 : 1;
                for(int i=0;i<n;i++)
                    Box(Root,0,.45f,4.02f+1.8f*(i+.5f)/n,7.72f,.066f,1.8f/n-.009f,Cedar);
                Steps(Root.Offset(0,0,5.85f),2.59f,.47f,3);
                for(int s=-1;s<=1;s+=2)
                    Rail(Root.Offset(2.62f*s,.476f,5.72f),2.35f,.83f,Chestnut,.21f);
            }
            else
            {
                bool villa=type==House.Villa;
                var f=Root.Offset(0,.34f,4);
                Plinth(Root.Offset(0,0,4),9.4f,8,.34f);
                Returns(f,9.4f,3.07f,8,wall,Walnut);
                Bay(f,2.24f,3.07f,1.76f,0,2.55f,3,Chestnut,Oak,true);
                Box(f,0,-.14f,.55f,2.46f,.29f,1.11f,Stone);
                Steps(Root.Offset(0,0,5.13f),2.56f,.34f,2);
                for(int s=-1;s<=1;s+=2)
                {
                    var bay=f.Offset(2.91f*s,0,0);
                    if(modern && s<0)
                    {
                        Shutter(bay,3.58f,3.07f,3.13f,2.61f,roof);
                        Box(bay,0,-.39f,1.8f,3.59f,.205f,3.69f,Stone);
                    }
                    else Bay(bay,3.58f,3.07f,2.87f,.42f,2.54f,4,wall,Chestnut);
                }
                float w=villa ? 7.49f : modern ? 8.34f : 9.4f;
                float shift=(style%2==0 ? 1 : -1)*(9.4f-w)*.5f;
                var upper=Root.Offset(shift,3.51f,villa ? 2.41f : 3.27f);
                float d=villa ? 6.25f : 7.16f;
                Box(Root,0,3.39f,.45f,9.78f,.243f,9.42f,villa ? Chestnut : Porcelain);
                Returns(upper,w,2.92f,d,wall,Walnut);
                for(int i=-1;i<=1;i++)
                    Bay(upper.Offset(i*w/3,0,0),w/3,2.92f,w/3-.54f,.31f,2.48f,3,
                        modern && i==1 ? Cedar : wall,modern ? SteelBlue : Chestnut);
                if(modern)
                {
                    Box(upper,0,2.97f,-3.12f,w+.98f,.29f,9.14f,Porcelain);
                    Box(upper,0,3.14f,-3.12f,w+1.03f,.104f,9.19f,roof);
                    Box(upper,2.1f,3.69f,-5,2.85f,1.12f,2.42f,wall);
                    Slats(upper.Offset(2.75f,0,1.48f),2.33f,2.89f,.215f,Cedar,.174f);
                }
                else
                {
                    Roof(upper.Offset(0,3,-d*.5f),w+1.29f,d+1.52f,villa ? 2.38f : 1.94f,
                        villa ? 2.83f : 0,roof,true);
                    if(!villa)
                    for(int s=-1;s<=1;s+=2)
                        GableEnd(Turn(upper.Offset(w*.5f*s,2.94f,-d*.5f),s),d+1.44f,1.94f,wall,Chestnut);
                    else Roof(f.Offset(0,2.86f,.55f),10.16f,2.38f,.79f,1.66f,roof,false);
                    Drain(f,4.74f,3.2f,1.14f);
                    for(int s=-1;s<=1;s+=2) Box(f,s*4.57f,1.48f,.91f,.19f,3.01f,.2f,Chestnut);
                }
                float deck=5-upper.centre.z;
                Rail(upper.Offset(0,.019f,deck),w-.2f,1.01f,modern ? SteelBlue : Chestnut,.18f);
                for(int s=-1;s<=1;s+=2)
                    Rail(Turn(upper.Offset(s*(w*.5f-.14f),.019f,deck*.5f),s),
                        deck-.19f,1.01f,modern ? SteelBlue : Chestnut,.18f);
                for(int i=0;i<4;i++) Box(Root,0,-.093f,5.98f+i*.41f,2.18f,.223f,.386f,Paver);
            }
            for(int s=modern ? 1 : -1;s<=1;s+=2)
            {
                GardenWall(Root.Offset(3.29f*s,-.14f,7),3.34f);
                Flowers(Root.Offset(3.29f*s,-.153f,6.62f),2.85f);
            }
            Box(Root,1.85f,.85f,7.25f,.51f,.36f,.27f,Ember);
            Box(Root,1.85f,.924f,7.396f,.35f,.054f,.035f,Ink);
        }
    }
}
