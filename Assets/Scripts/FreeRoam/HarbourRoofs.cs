using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private sealed partial class HarbourKit
    {
        // w and d include the overhang. hip is the run taken off each
        // end of the ridge. Zero leaves two open ends for framed gables.
        private void Roof(Lot f,float w,float d,float rise,float hip,Color32 roof,bool tiled)
        {
            float a=w*.5f,b=d*.5f,r=a-hip;
            Shelter(f.Offset(0,-.08f,0),w,.16f,d,.57f);
            Box(f,0,-.068f,0,w,.14f,d,Walnut);
            Box(f,0,-.151f,0,w-.19f,.055f,d-.19f,Cedar);
            for(int s=-1;s<=1;s+=2)
            {
                var side=s==1 ? f : new Lot(m,f.centre,-f.front);
                Vector3 PointOn(float x,float t) => side.At(x,rise*t,b*(1-t));
                var left=PointOn(-a,0); var right=PointOn(a,0);
                var ridge=PointOn(r,1);
                Quad(left,right,ridge,PointOn(-r,1),roof);
                if(hip>0) Tri(right,side.At(a,0,-b),ridge,roof);
                if(!Detail) continue;
                Box(side,0,-.066f,b,w+.08f,.186f,.079f,roof);
                Box(side,0,-.075f,b+.049f,w-.12f,.043f,.027f,Tone(roof,1.34f));
                Box(side,a,-.073f,0,.088f,.18f,d,roof);
                // Broad cut tiles, with raised lap edges and running ribs.
                if(Near)
                {
                    int rows=Max(3,RoundToInt(Sqrt(b*b+rise*rise)/.34f));
                    if(tiled)
                    for(int j=1;j<rows;j++)
                    {
                        float t=(float)j/rows;
                        float half=Lerp(a,r,t);
                        Box(side,0,rise*t,b*(1-t),2*half,.038f,.081f,Tone(roof,1.08f));
                        if(hip>0) Box(side,half,rise*t,0,.081f,.038f,d*(1-t),Tone(roof,1.08f));
                    }
                    int n=CeilToInt(w/(tiled ? .29f : .55f));
                    for(int j=1;j<n;j++)
                    {
                        float x=w*((float)j/n-.5f);
                        float run=hip==0 ? 1 : Min(1,(a-Abs(x))/hip);
                        if(tiled)
                            Round(PointOn(x,0),PointOn(x,run),.049f,.042f,Tone(roof,1.13f),6);
                        else Beam(PointOn(x,0),PointOn(x,run),side.right,.04f,.09f,Tone(roof,1.13f));
                    }
                    if(hip>0)
                    for(float z=-b+.29f;z<b-.14f;z+=.29f)
                        Round(side.At(a,0,z),side.At(r+hip*Abs(z)/b,rise*(1-Abs(z)/b),z),
                            .047f,.04f,Tone(roof,1.1f),6);
                    for(float x=-a+.26f;x<a-.12f;x+=.49f)
                        Box(side,x,-.2f,b-.51f,.085f,.14f,.77f,Chestnut);
                }
                for(int j=-1;j<=1;j+=2)
                {
                    var end=side.At(a,0,j*b);
                    if(hip>0) Round(end,ridge,.109f,.107f,Tone(roof,1.21f));
                    else
                    {
                        // Stop the two rakes short of each other under a ridge block.
                        var stop=Vector3.MoveTowards(ridge,end,.19f);
                        Beam(end,stop,side.right,.21f,.31f,Walnut);
                        Beam(end+Up*.137f,stop+Up*.137f,side.right,.25f,.118f,roof);
                        Beam(Vector3.MoveTowards(end,stop,.055f)+side.right*.11f,
                            Vector3.MoveTowards(stop,end,.055f)+side.right*.11f,side.right,.026f,.057f,Oak);
                    }
                }
                if(hip==0) Box(side,a,rise-.084f,0,.28f,.337f,.53f,Walnut);
                // Half-round gutter with two straps and a dark trough.
                Round(left-Up*.13f+side.front*.11f,right-Up*.13f+side.front*.11f,.077f,.077f,SteelBlue);
                Box(side,0,-.063f,b+.113f,w-.035f,.022f,.137f,Ink);
                for(int j=-1;j<=1;j+=2)
                    Box(side,j*(a-.37f),-.121f,b+.11f,.087f,.162f,.172f,Brass);
            }
            Box(f,0,rise,0,2*r+.39f,.21f,.32f,Tone(roof,.83f));
            Round(f.At(-r-.26f,rise+.12f,0),f.At(r+.26f,rise+.12f,0),.135f,.135f,roof);
        }

        private void GableEnd(Lot f,float w,float rise,Color32 fill,Color32 wood)
        {
            Tri(f.At(-w*.5f,0,0),f.At(w*.5f,0,0),f.At(0,rise,0),fill);
            Box(f,0,0,.035f,w,.2f,.15f,wood);
            if(!Detail) return;
            Box(f,0,rise*.5f,.032f,.15f,rise,.171f,wood);
            for(int s=-1;s<=1;s+=2)
            {
                Beam(f.At(s*w*.5f,0,.055f),f.At(0,rise,.055f),f.front,.17f,.15f,wood);
                Beam(f.At(0,.1f,.045f),f.At(s*w*.286f,rise*.43f,.045f),f.front,.125f,.112f,wood);
            }
        }

        private void Drain(Lot f,float x,float height,float overhang)
        {
            if(!Detail) return;
            var corner=f.At(x,height-.51f,.14f);
            Round(corner,f.At(x,height-.1f,overhang+.11f),.058f,.058f,SteelBlue);
            Round(f.At(x,.08f,.14f),corner,.056f,.056f,SteelBlue);
            for(float y=.48f;y<height-.6f;y+=1.28f)
                Box(f,x,y,.093f,.132f,.041f,.22f,Brass);
        }
    }
}
