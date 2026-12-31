using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private sealed partial class HarbourKit
    {
        internal void Residence()
        {
            Street(16,5.91f,corner:true);
            var baseOfHouse=Root.Offset(-1.14f,0,2.22f);
            Plinth(baseOfHouse,10.25f,7.1f,.54f);
            var ground=baseOfHouse.Offset(0,.54f,0);
            Returns(ground,10.25f,2.92f,7.1f,Lime,Walnut);
            // The genkan is set back a full metre under a projecting cross gable.
            var entry=ground.Offset(-3.48f,0,0);
            var inner=Opening(entry,3.29f,2.92f,2.45f,0,2.57f,1.08f,Chestnut);
            Glaze(inner,2.45f,2.57f,4,Oak,true);
            Slats(inner.Offset(0,.39f,.13f),2.32f,1.51f,.11f,Chestnut);
            Box(entry,0,-.082f,1.057f,3.29f,.152f,1.948f,Basalt);
            Steps(entry.Offset(0,-.54f,2.03f),2.45f,.54f,3);
            for(int s=-1;s<=1;s+=2)
            {
                Box(entry,s*1.42f,1.41f,1.76f,.2f,2.82f,.2f,Chestnut);
                Box(entry,s*1.42f,.18f,1.76f,.29f,.36f,.29f,Stone);
                Box(entry,s*1.42f,2.66f,1.76f,.43f,.15f,.41f,Oak);
                Box(entry,s*1.42f,2.77f,.9f,.18f,.18f,2.4f,Walnut);
            }
            Lantern(entry.Offset(1.02f,2.06f,1.74f),.22f,Milk);
            var porch=entry.Offset(0,2.83f,1.9f);
            GableEnd(porch,3.94f,1.29f,Lime,Chestnut);
            Roof(Turn(porch.Offset(0,.06f,-1.1f),1),3.5f,4.1f,1.37f,0,Tile,true);

            // Engawa: raised floor, planked edge, screen tracks and exposed ties.
            var deck=ground.Offset(1.645f,0,0);
            for(int i=-1;i<=1;i++) Bay(deck.Offset(i*2.32f,0,0),2.32f,2.92f,2.14f,.035f,2.48f,3,Lime,Chestnut);
            Box(deck,0,-.09f,.7f,6.98f,.17f,1.42f,Walnut);
            if(Near)
                for(int i=0;i<10;i++) Box(deck,0,.006f,.071f+i*.14f,6.96f,.036f,.133f,Tone(Cedar,.98f+.05f*Sin(i*23)));
            for(int j=0;j<=3;j++)
            {
                float x=2.32f*(j-1.5f);
                Box(deck,x,1.25f,1.24f,.145f,3.34f,.145f,Chestnut);
                Box(deck,x,-.29f,1.24f,.22f,.44f,.22f,Basalt);
                Box(deck,x,2.56f,.78f,.125f,.184f,1.52f,Chestnut);
                if(Detail) Beam(deck.At(x,2.12f,1.24f),deck.At(x,2.58f,.75f),deck.right,.092f,.109f,Walnut);
            }
            Box(deck,0,2.68f,1.25f,7.2f,.23f,.19f,Walnut);
            Slats(deck.Offset(2.34f,.06f,1.26f),2.23f,2.55f,.145f,Cedar);
            Steps(deck.Offset(-.09f,-.54f,1.42f),2,.54f,3);
            Roof(baseOfHouse.Offset(0,3.48f,-3.07f),12,9.95f,1.45f,3,Tile,true);
            Drain(baseOfHouse,5.18f,3.48f,1.89f);

            // The upper storey interrupts the lower roof and steps back on
            // three sides, leaving the entrance wing one storey high.
            var upper=Root.Offset(-.14f,3.84f,1.22f);
            Returns(upper,7.62f,2.84f,5.32f,Lime,Chestnut);
            for(int i=-1;i<=1;i++)
            {
                var room=upper.Offset(i*2.54f,0,0);
                Bay(room,2.54f,2.84f,2.19f,.38f,2.4f,3,Lime,Walnut);
                if(Near) Box(room,0,2.45f,.15f,2.43f,.099f,.37f,Chestnut);
            }
            for(int i=0;i<=3;i++) Box(upper,(i-1.5f)*2.54f,1.42f,.022f,.22f,2.84f,.15f,Chestnut);
            Box(upper,0,.19f,.69f,7.96f,.24f,1.54f,Walnut);
            Rail(upper.Offset(0,.29f,1.42f),7.9f,.96f,Chestnut,.112f);
            for(int s=-1;s<=1;s+=2)
                Rail(Turn(upper.Offset(s*3.92f,.29f,.66f),s),1.31f,.96f,Chestnut);
            Box(upper,0,2.624f,0,7.9f,.296f,.27f,Chestnut);
            var ridge=upper.Offset(0,2.85f,-2.48f);
            Roof(ridge,9.74f,7.45f,2.22f,2.92f,Tile,true);
            Drain(upper,3.91f,2.85f,1.245f);

            // Gate, gravel drive and a clipped garden along the pavement.
            Box(Root,.34f,.074f,5.27f,7.42f,.086f,3.44f,Laurel);
            Box(Root,-6.89f,.074f,5.27f,2.14f,.086f,3.44f,Laurel);
            Box(Root,5.94f,-.022f,.92f,3.61f,.29f,11.98f,Stone);
            for(int s=-1;s<=1;s+=2) Box(Root,5.94f+1.31f*s,.131f,3.37f,.072f,.014f,5.1f,Porcelain);
            Box(Root,5.94f,.215f,1.19f,1.93f,.18f,.22f,Basalt);
            for(int j=0;j<4;j++) Box(Root,-4.62f,.101f,5.44f+j*.429f,2.21f,.103f,.398f,Paver);
            GardenWall(Root.Offset(.38f,0,6.71f),6.94f);
            GardenWall(Root.Offset(-6.79f,0,6.71f),1.92f);
            Box(Root,-3.04f,1.13f,6.96f,.52f,.36f,.26f,Ember);
            Box(Root,-3.04f,1.22f,7.102f,.34f,.048f,.04f,Ink);
            GardenLight(Root.Offset(2.15f,.117f,5.28f));
            Flowers(Root.Offset(0,.146f,7.05f),5.63f);
        }
    }
}
