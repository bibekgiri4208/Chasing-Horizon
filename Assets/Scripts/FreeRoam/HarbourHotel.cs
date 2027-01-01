using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private sealed partial class HarbourKit
    {
        // Sweep a slab and its balustrade along the same tangent-continuous
        // outline. Radius is measured to the outside of the fascia.
        private void Terrace(Lot f,float w,float depth,float radius,float thick,Color32 color,bool railing)
        {
            Shelter(f.Offset(0,-thick*.5f,depth*.5f),w-.55f,thick,depth,.68f);
            float a=w*.5f;
            int steps=Near ? 10 : Detail ? 6 : 3;
            var mid=f.At(0,0,depth*.36f);
            // Offset both ends radially: adjacent rail segments share a
            // mitre instead of crossing on the horizontal faces of a bend.
            Vector3 Outward(Vector3 p)
            {
                float x=Vector3.Dot(p-f.centre,f.right);
                float z=Vector3.Dot(p-f.centre,f.front);
                return (p-f.At(Clamp(x,-a+radius,a-radius),0,Min(z,depth-radius))).normalized;
            }
            void Edge(Vector3 p,Vector3 q,bool solid=true)
            {
                var drop=Up*thick;
                Tri(mid,p,q,color);
                Tri(mid-drop,q-drop,p-drop,Tone(color,.9f));
                // End the fascia in a flush band. A raised strip here left a
                // sliver of bright slab visible underneath as the car moved.
                var seam=Up*(thick*.71f);
                Quad(p,q,q-seam,p-seam,color);
                Quad(p-seam,q-seam,q-drop,p-drop,Marine);
                var delta=q-p;
                if(!Detail || !railing) return;
                var left=Outward(p); var right=Outward(q);
                void Strip(float y,float width,float height,Color32 paint)
                {
                    var l=left*(width*.5f); var r=right*(width*.5f);
                    var h=Up*height;
                    var u=p+Up*(y-height*.5f); var v=q+Up*(y-height*.5f);
                    Quad(u-l+h,v-r+h,v+r+h,u+l+h,paint);
                    Quad(u+l,v+r,v-r,u-l,paint);
                    Quad(u-l,v-r,v-r+h,u-l+h,paint);
                    Quad(u+l+h,v+r+h,v+r,u+l,paint);
                }
                var cap=Up*1.05f;
                Strip(1.05f,.077f,.075f,Brass);
                if(solid)
                {
                    Strip(.503f,.105f,1.02f,Marine);
                    return;
                }
                Strip(.11f,.12f,.23f,Marine);
                int n=Max(1,CeilToInt(delta.magnitude/.207f));
                for(int j=0;j<=n;j++)
                {
                    var post=p+delta*((float)j/n);
                    float r=j%6==0 ? .067f : .05f;
                    m.Box(post+cap*.59f,f.right,f.front,new Vector3(r,.822f,r),SteelBlue);
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 Bend(int i)
                {
                    float t=i*PI*.5f/steps;
                    return f.At(s*(a-radius+radius*Cos(t)),0,depth-radius+radius*Sin(t));
                }
                if(s<0) Edge(f.At(-a,0,0),Bend(0));
                else Edge(Bend(0),f.At(a,0,0));
                for(int j=0;j<steps;j++)
                    if(s<0) Edge(Bend(j),Bend(j+1)); else Edge(Bend(j+1),Bend(j));
            }
            Edge(f.At(-a+radius,0,depth),f.At(a-radius,0,depth),false);
            Tri(mid,f.At(a,0,0),f.At(-a,0,0),color);
            Tri(mid-Up*thick,f.At(-a,-thick,0),f.At(a,-thick,0),Tone(color,.9f));
            Quad(f.At(a,0,0),f.At(-a,0,0),f.At(-a,-thick,0),f.At(a,-thick,0),color);
        }

        internal void Hotel()
        {
            var lobby=Root.Offset(0,0,2.61f);
            Plinth(lobby,16.65f,7.96f,.39f);
            var hall=lobby.Offset(0,.39f,0);
            Returns(hall,16.65f,3.9f,7.96f,Porcelain,Marine,5);
            var door=Opening(hall,5.55f,3.9f,4.78f,0,3.46f,1.17f,Marine);
            Glaze(door,4.78f,3.46f,6,Brass,true);
            for(int s=-1;s<=1;s+=2)
            {
                Bay(hall.Offset(s*5.55f,0,0),5.55f,3.9f,4.97f,.12f,3.41f,5,Porcelain,SteelBlue);
                Column(hall.Offset(2.93f*s,0,3.27f),3.08f);
                Column(hall.Offset(8.03f*s,0,.93f),3.64f);
                Bench(lobby.Offset(s*6.59f,.118f,3.44f),3.68f);
            }
            Slab(lobby,0,.214f,1.71f,6.87f,.35f,3.48f,Stone);
            Steps(lobby.Offset(0,0,3.46f),6.93f,.39f,3);
            Terrace(lobby.Offset(0,3.66f,-.09f),7.63f,4.41f,.93f,.49f,Marine,false);
            if(Detail)
            {
                for(int i=-4;i<=4;i++)
                    Box(lobby,i*.56f,3.16f,2.21f,.086f,.047f,3.71f,Brass);
                for(int i=-1;i<=1;i++)
                    Round(lobby.At(i*1.77f,3.093f,2.8f),lobby.At(i*1.77f,3.17f,2.8f),.245f,.245f,Milk,12);
            }
            Terrace(lobby.Offset(0,4.34f,-.44f),17.69f,2.11f,1.16f,.438f,Porcelain,true);

            var rooms=Root.Offset(-2.31f,4.32f,2.11f);
            for(int level=0;level<3;level++)
            {
                var storey=rooms.Offset(0,level*3.06f,0);
                Returns(storey,11.52f,3.06f,7.2f,Lime,Marine,ceiling:false);
                for(int i=-1;i<=1;i++)
                {
                    var room=storey.Offset(i*3.84f,0,0);
                    Bay(room,3.84f,3.06f,3.21f,.075f,2.54f,4,Porcelain,Marine,true);
                    if(Detail)
                    {
                        float side=(level+i)%2==0 ? 1 : -1;
                        Slats(room.Offset(side*1.227f,.08f,.21f),.78f,2.55f,.103f,Cedar);
                    }
                    if(i<1) Box(room,1.92f,1.35f,.68f,.124f,2.69f,1.58f,Marine);
                }
                // Rooms step behind the continuous curved decks.
                Terrace(storey.Offset(0,3.06f,-.48f),12.73f,level==2 ? 2.84f : 2.47f,1.08f,.343f,Porcelain,true);
                Box(storey,0,2.91f,-3.89f,12.52f,.316f,6.92f,Porcelain);
            }
            // A separate lift and stair lantern rises past the pergola.
            var tower=Root.Offset(5.94f,4.27f,2.74f);
            Returns(tower,4.95f,11.93f,7.81f,Porcelain,Marine,2);
            var slot=Opening(tower,4.95f,11.93f,4.09f,0,11.44f,.52f,Porcelain);
            Glaze(slot,4.09f,11.44f,5,Marine);
            Slats(tower.Offset(1.14f,0,-.17f),1.68f,11.35f,.185f,Cedar,.26f);
            for(int j=1;j<=3;j++) Box(tower,0,j*3.06f,-.32f,4.15f,.143f,.36f,Brass);
            Box(tower,-.69f,5.99f,.17f,1.57f,10.16f,.51f,Marine);
            for(int s=-1;s<=1;s+=2)
                Box(tower,-.69f+s*.745f,5.99f,.44f,.041f,9.99f,.044f,Brass);
            SunDisc(tower.Offset(-.69f,10.21f,.45f));
            Box(tower,0,11.94f,-3.69f,5.49f,.47f,8.78f,Porcelain);
            Box(tower,0,12.27f,-3.69f,5.01f,.24f,8.18f,Marine);
            var terrace=rooms.Offset(0,9.18f,0);
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<3;i++)
                    Box(terrace,i*3.88f-4.56f,1.18f,-1.75f+s*1.67f,.148f,2.45f,.148f,Walnut);
                Box(terrace,-.66f,2.39f,-1.75f+s*1.67f,8.96f,.192f,.17f,Chestnut);
            }
            for(int i=0;i<17;i++) Box(terrace,-4.93f+i*.533f,2.59f,-1.75f,.159f,.24f,4.62f,Cedar);
        }
        private void Bench(Lot f,float length)
        {
            Support(f.Offset(0,.2575f,0),length,.515f,.715f);
            Shelter(f.Offset(0,.32f,0),length,.38f,.66f,.42f);
            for(int s=-1;s<=1;s+=2)
                Box(f,s*length*.36f,.22f,0,.36f,.44f,.64f,Stone);
            for(int j=-2;j<=2;j++)
                Box(f,0,.475f,j*.146f,length,.08f,.131f,j%2==0 ? Cedar : Chestnut);
        }
        private void Column(Lot f,float h)
        {
            Support(f.Offset(0,h*.5f,0),.39f,h,.39f);
            // A single fluted shaft keeps the light and dark facets joined.
            // Separate thin rods used to flash across the shaft's outline.
            if(!Near) Round(f.At(0,.12f,0),f.At(0,h-.09f,0),.21f,.176f,Porcelain,12);
            else
            {
                Vector3 Point(int index,bool upper)
                {
                    float radius=(upper ? .176f : .21f)+(index%2==0 ? .009f : -.006f);
                    return f.At(0,upper ? h-.09f : .12f,0)+Radial((index%24)*PI/12)*radius;
                }
                for(int j=0;j<24;j++)
                    Quad(Point(j,false),Point(j,true),Point(j+1,true),Point(j+1,false),Porcelain);
            }
            Round(f.centre,f.At(0,.255f,0),.27f,.27f,Basalt,12);
            Round(f.At(0,h-.28f,0),f.At(0,h,0),.178f,.36f,Brass,12);
        }
        private void SunDisc(Lot f)
        {
            Round(f.centre,f.At(0,0,.055f),.316f,.316f,Brass,20);
            for(int i=0;i<12;i++)
            {
                var direction=Up*Cos(i*PI/6)+f.right*Sin(i*PI/6);
                Beam(f.centre+direction*.39f,f.centre+direction*.57f,f.front,.067f,.055f,Brass);
            }
        }
    }
}
