using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private sealed partial class HillsideBuilder
    {
        private void Railing(Vector3 a, Vector3 b, int spans)
        {
            if (distant)
            {
                PadBeam(mesh,a+Vector3.up,b+Vector3.up,.19f,Pine);
                PadBeam(mesh,a,a+Vector3.up,.15f,Beam);
                return;
            }
            for (int i = 0; i <= spans; i++)
            {
                Vector3 p = Vector3.Lerp(a,b,(float)i/spans);
                PadBeam(mesh,p-Vector3.up*.08f,p+Vector3.up*1.18f,.13f,Beam);
            }
            for (int i = 1; i <= 3; i++)
            {
                Vector3 y = Vector3.up*(i*.36f);
                PadBeam(mesh,a+y,b+y,i == 3 ? .14f : .075f,i == 3 ? Pine : Beam);
            }
        }

        private void Watchtower(Transform root)
        {
            // Four stone shoes, a braced timber frame, and two opposing
            // flights with a common landing and an opening in the top deck.
            const float deck = 6.4f, eaves = 9.4f;
            for (int i = 0; i < 4; i++)
            {
                Quaternion q = Quaternion.Euler(0,i*90,0);
                Vector3 At(float x, float y) => q*new Vector3(x,y,-2.25f);
                Vector3 p = At(-2.25f,0);
                Foot(p.x,p.z,.81f,.81f,.58f,Slate);
                Box(p.x,4.93f,p.z,.36f,9.02f,.36f,Beam);
                if (!distant) PadCollider(root,"Lookout pier",p+Vector3.up*3,new Vector3(.64f,6,.64f));
                for (int level = 0; level < 2; level++)
                {
                    float y = level*3.2f;
                    PadBeam(mesh,At(-2.67f,y+3),At(2.67f,y+3),.32f,cedar);
                    if (i == 0 && level == 0) continue;
                    PadBeam(mesh,At(-2.25f,y+.5f),At(2.25f,y+3),.19f,cedar);
                    if (!distant) PadBeam(mesh,At(2.25f,y+.5f),At(-2.25f,y+3),.19f,cedar);
                }
                for (int side = -1; !distant && side <= 1; side+=2)
                {
                    PadBeam(mesh,At(side*2.25f,5.05f),At(side*3.05f,6.2f),.22f,Beam);
                    PadBeam(mesh,At(side*2.25f,8.34f),At(side*1.32f,eaves),.18f,cedar);
                }
                Vector3 Front(float x, float y) => q*new Vector3(x,y,-3.18f);
                Railing(Front(-3.18f,deck),Front(3.18f,deck),5);
                PadBeam(mesh,Front(-3.38f,6.21f),Front(3.38f,6.21f),.27f,Beam);
                PadBeam(mesh,At(-2.6f,eaves),At(2.6f,eaves),.31f,Beam);
                Vector3 corner = q*new Vector3(-3.71f,9.2f,-3.71f);
                Vector3 opposite = q*new Vector3(3.71f,9.2f,-3.71f);
                Vector3 tip = Vector3.up*11.58f;
                mesh.Triangle(tip,opposite,corner,roof);
                PadBeam(mesh,corner,opposite,.22f,roof*.76f);
                if (distant) continue;
                PadBeam(mesh,corner,tip,.17f,roof*.8f);
                PadBeam(mesh,corner,q*new Vector3(-2.25f,eaves,-2.25f),.19f,Pine);
            }
            Box(0,11.72f,0,.31f,.68f,.31f,Beam);
            Box(0,12.07f,0,.5f,.15f,.5f,roof);
            Box(0,3.11f,1.68f,4.57f,.18f,1.21f,cedar);
            Box(-1.65f,6.31f,0,3.31f,.18f,6.62f,cedar);
            Box(2.53f,6.31f,0,1.56f,.18f,6.62f,cedar);
            Box(.87f,6.31f,-2.47f,1.76f,.18f,1.68f,cedar);
            Box(.87f,6.31f,2.2f,1.76f,.18f,2.22f,cedar);
            Foot(-.87f,-1.86f,1.61f,.5f,.2f,Beam);
            for (int i = 0; i < 2; i++)
            {
                float direction = i == 0 ? 1 : -1;
                Vector3 Start(float x) => new Vector3(x-.87f*direction,3.2f*i,i == 0 ? -1.64f : 1.09f);
                Vector3 rise = new Vector3(0,3.2f,2.73f*direction);
                if (distant)
                {
                    mesh.Quad(Start(-.83f),Start(-.83f)+rise,Start(.83f)+rise,Start(.83f),Pine);
                    continue;
                }
                for (int j = 0; j < 15; j++)
                    PadBox(mesh,Start(0)+rise*((j+.5f)/15),new Vector3(1.65f,.215f,.22f),Pine);
                for (int side = -1; side <= 1; side+=2)
                {
                    Vector3 p = Start(.78f*side);
                    PadBeam(mesh,p,p+rise,.17f,Beam);
                    Railing(p,p+rise,3);
                }
            }
        }

        private void LakeDeck(Transform root)
        {
            const float height = .76f;
            for (int i = -2; i <= 2; i++)
            {
                for (int j = -1; j <= 1; j+=2)
                    Foot(i*2,j*2.04f,.28f,.28f,height,Beam);
                Box(i*2,height-.15f,0,.22f,.27f,4.84f,Beam);
            }
            if (distant) Box(0,height-.04f,0,8.62f,.14f,4.76f,cedar);
            else
            {
                for (int i = -8; i <= 8; i++)
                    Box(0,height-.04f,i*.28f,8.62f,.14f,.279f,i%2 == 0 ? cedar : cedar*.94f);
                PadCollider(root,"Viewing platform",new Vector3(0,height-.1f,0),new Vector3(8.6f,.26f,4.76f));
            }
            for (int i = 0; i < 4; i++) Foot(0,-2.55f-i*.35f,2.45f,.36f,.62f-.16f*i,Beam);
            for (int side = -1; side <= 1; side+=2)
            {
                Vector3 a = new Vector3(side*4.18f,height,-2.27f);
                Railing(a,new Vector3(side*1.24f,height,-2.27f),2);
                Railing(a,new Vector3(side*4.18f,height,2.27f),3);
            }
            Railing(new Vector3(-4.18f,height,2.27f),new Vector3(4.18f,height,2.27f),6);
            if (distant) return;
            // Coin-operated viewing scope, aimed out across the valley.
            Box(1.7f,.87f,1.35f,.58f,.21f,.58f,Slate);
            Box(1.7f,1.5f,1.35f,.19f,1.25f,.19f,Slate);
            Box(1.7f,2.13f,1.35f,.63f,.39f,.46f,PaddockSteel);
            for (int side = -1; side <= 1; side+=2)
                Box(1.7f+side*.15f,2.18f,1.35f,.2f,.2f,.83f,Bark);
        }
    }
}
