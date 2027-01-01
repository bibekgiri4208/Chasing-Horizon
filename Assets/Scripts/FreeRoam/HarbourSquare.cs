using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private void Park(Lot l)
    {
        Place(l,"Sakura Park",kit=>kit.Park());
        // Only reserve the hardscape. The lawns use the island's grass
        // and cherry trees, with their existing wind, density and LOD rules.
        townPlots.Add(l.Offset(0,0,1).Area(9.8f,1,17.34f));
        townPlots.Add(l.Area(19,1,4.32f));
        TownSolid(l,3.61f,.74f,3.61f,"Fountain");
        TownSolid(l.Offset(0,0,-5.89f),6.22f,.4465f,4.26f,"Park pavilion",true);
        for(int i=0;i<32;i++)
            townSupport.Triangle(l.At(0,.018f,0),l.At(0,.018f,0)+Radial((i+1)*PI/16)*3.93f,
                l.At(0,.018f,0)+Radial(i*PI/16)*3.93f,Color.white);
        for(int s=-1;s<=1;s+=2)
        {
            TownSolid(l.Offset(s*2.61f,0,-4.21f),.28f,3.39f,.28f,"Pavilion post");
            TownSolid(l.Offset(s*2.61f,0,-7.51f),.28f,3.39f,.28f,"Pavilion post");
            TownSolid(l.Offset(s*6.21f,0,-1.53f),2.61f,.73f,.61f,"Park bench");
            TownSolid(l.Offset(s*4.15f,0,5.74f),.63f,1.8f,.63f,"Stone lantern");
        }
    }
    private sealed partial class HarbourKit
    {
        internal void Park()
        {
            // Four alleys meet a circular two-tier fountain. Slightly raised
            // stone lips follow each ring, with an inset water surface.
            Slab(Root,0,-.109f,5.91f,3.43f,.207f,7.64f,Paver);
            Slab(Root,0,-.134f,0,18.95f,.201f,3.84f,Stone);
            Support(Root.Offset(0,-.05f,6.819f),3.213f,.13f,5.697f);
            Round(Root.At(0,-.24f,0),Root.At(0,.018f,0),3.98f,3.93f,Paver,32);
            Round(Root.At(0,.011f,0),Root.At(0,.24f,0),2.15f,2.07f,Basalt,24);
            Shelter(Root.Offset(0,.32f,0),3.18f,.63f,3.18f,.72f);
            Round(Root.At(0,.215f,0),Root.At(0,.59f,0),1.89f,1.96f,Stone,24);
            Round(Root.At(0,.58f,0),Root.At(0,.637f,0),1.87f,1.87f,new Color32(58,163,178,250),24);
            for(int i=0;i<24;i++)
            {
                var a=Radial(i*PI/12); var b=Radial((i+1)*PI/12);
                // Cut each stone radially so adjacent caps share an edge.
                var p=a*1.80f+Up*.722f; var q=b*1.80f+Up*.722f;
                var r=b*2.04f+Up*.722f; var t=a*2.04f+Up*.722f;
                var drop=Up*.17f;
                Quad(p,q,r,t,Paver);
                Quad(t,r,r-drop,t-drop,Stone);
                Quad(q,p,p-drop,q-drop,Basalt);
                if(!Detail) continue;
                // The radial border sits on its own bedding course.
                var lift=Up*.034f;
                var bevel=Vector3.Lerp(a,b,.012f);
                var far=Vector3.Lerp(b,a,.012f);
                Quad(bevel*3.61f+lift,far*3.61f+lift,far*3.91f+lift,bevel*3.91f+lift,
                    i%3==0 ? Stone : Sand);
            }
            if(Near) for(int j=0;j<8;j++)
            {
                float z=4.32f+j*.714f;
                for(int k=-1;k<=1;k++)
                    Box(Root,k*1.075f,.001f,z,1.063f,.028f,.699f,j%3==1 ? Paver : Sand);
            }
            Round(Up*.61f,Up*1.34f,.46f,.19f,Basalt,12);
            Round(Up*1.29f,Up*1.54f,.23f,.97f,Stone,16);
            Round(Up*1.525f,Up*1.605f,.98f,1,Brass,16);
            Round(Up*1.609f,Up*1.674f,.93f,.928f,Zinc,16);
            Round(Up*1.65f,Up*2.09f,.18f,.091f,Brass,12);
            if(Detail)
            for(int i=0;i<8;i++)
            {
                var dir=Radial(i*PI/4);
                Vector3 Stream(float t)=>dir*(.92f+.46f*t)+Up*(1.677f+.17f*t-1.22f*t*t);
                for(int j=0;j<6;j++) Round(Stream(j/6f),Stream((j+1)/6f),.037f,.036f,
                    new Color32(158,220,226,250),5,false);
            }
            var hut=Root.Offset(0,0,-5.89f);
            Box(hut,0,.081f,0,6.04f,.61f,4.11f,Basalt);
            Box(hut,0,.387f,0,6.22f,.119f,4.26f,Cedar);
            Steps(hut.Offset(0,0,2.16f),3.24f,.438f,3);
            for(int s=-1;s<=1;s+=2)
            {
                for(int j=-1;j<=1;j+=2)
                {
                    var post=hut.Offset(s*2.61f,0,j*1.65f);
                    Box(post,0,1.94f,0,.245f,3.06f,.245f,Chestnut);
                    Box(post,0,.62f,0,.34f,.41f,.34f,Stone);
                    Beam(post.At(0,2.48f,0),post.At(-s*.78f,3.27f,0),post.front,.143f,.178f,Oak);
                    Lantern(post.Offset(-s*.39f,2.46f,j*.37f),.268f,Ember);
                }
                Box(hut,0,3.27f,1.65f*s,6.51f,.24f,.28f,Walnut);
                // A low panel with two horizontal rails remains legible
                // through the pavilion at driving distance.
                var side=Turn(hut.Offset(s*2.61f,.45f,0),s);
                Box(side,0,.31f,0,3.18f,.58f,.11f,Chestnut);
                Box(side,0,.65f,0,3.19f,.12f,.16f,Cedar);
                Box(side,0,.91f,0,3.17f,.13f,.14f,Walnut);
                Bench(Root.Offset(6.21f*s,-.032f,-1.53f),2.61f);
                Trough(Root.Offset(6.21f*s,-.033f,1.58f),3.12f);
                GardenLight(Root.Offset(s*4.15f,-.17f,5.74f));
                Flowers(Turn(Root.Offset(2.07f*s,-.14f,6.35f),s),5.48f);
                if(Near) for(int j=0;j<8;j++)
                    Box(Root,s*1.69f,-.031f,3.83f+.78f*j,.14f,.152f,.761f,Basalt);
            }
            Bench(hut.Offset(0,.45f,-1.21f),4.78f);
            Roof(hut.Offset(0,3.5f,0),7.61f,5.74f,1.91f,2.72f,Zinc,true);
            Round(hut.At(0,5.56f,0),hut.At(0,6.33f,0),.21f,.035f,Brass);
        }

        internal void Flats(int floors,Color32 wall,bool hotel)
        {
            wall.a=254;
            var front=Root.Offset(0,0,3.3f);
            Plinth(front,15.6f,8.3f,.36f);
            for(int i=0;i<floors;i++)
            {
                bool top=i==floors-1;
                float width=top ? 13.8f : 15.6f;
                var row=front.Offset(0,.36f+3.12f*i,top ? -.89f : 0);
                Returns(row,width,3.12f,top ? 7.41f : 8.3f,wall,SteelBlue,4);
                for(int j=-1;j<=1;j++)
                {
                    var bay=row.Offset(j*width/3,0,0);
                    bool door=i==0 && j==0;
                    Bay(bay,width/3,3.12f,width/3-.94f,door ? 0 : .28f,2.74f,5,
                        j==0 ? Marine : wall,door ? Brass : SteelBlue,door);
                    if(!hotel && i>0)
                    {
                        Box(bay,0,-.043f,.73f,width/3-.06f,.218f,1.65f,Porcelain);
                        // Close the two outside corners. From the road the open
                        // ends exposed thin slices of sky through the last bars.
                        float inset=j==0 ? 0 : .68f;
                        Rail(bay.Offset(-j*inset*.5f,.07f,1.49f),width/3-.21f-inset,.98f,Marine,.19f);
                        if(j!=0)
                        {
                            float corner=j*(width/6-.42f);
                            Box(bay,corner,.541f,1.49f,.703f,.97f,.113f,Marine);
                            Box(bay,corner,1.049f,1.49f,.714f,.078f,.139f,SteelBlue);
                        }
                        if(j<0)
                        {
                            Box(bay,-width/6+.116f,.544f,.714f,.117f,.982f,1.45f,Marine);
                            Box(bay,-width/6+.116f,1.051f,.705f,.153f,.078f,1.467f,SteelBlue);
                        }
                        var divider=Turn(bay.Offset(width/6-.119f,0,.694f),1);
                        Box(divider,0,.39f,0,1.39f,.67f,.14f,Porcelain);
                        Slats(divider.Offset(0,.71f,0),1.38f,1.36f,.16f,Chestnut);
                        Box(divider,0,2.09f,0,1.43f,.082f,.17f,SteelBlue);
                    }
                }
                if(i>0)
                {
                    Box(row,0,-.096f,-3.45f,15.87f,.24f,9.93f,Porcelain);
                    if(hotel) Terrace(row.Offset(0,.04f,-.09f),width+.22f,1.89f,.82f,.265f,Porcelain,true);
                }
                if(!top) continue;
                Box(row,0,3.13f,-3.12f,width+1.27f,.31f,9.78f,Porcelain);
                Box(row,0,3.34f,-3.12f,width+1.36f,.12f,9.86f,Marine);
                Box(row,-3.67f,4.49f,-4.1f,4.25f,2.33f,4.21f,wall);
                Box(row,-3.67f,5.73f,-4.1f,4.58f,.201f,4.54f,SteelBlue);
                if(Detail) Slats(row.Offset(-3.67f,3.51f,-1.93f),3.76f,1.89f,.177f,Chestnut);
            }
            Slab(front,0,.13f,1.21f,4.33f,.451f,2.4f,Paver);
            Steps(front.Offset(0,0,2.44f),4.39f,.36f,2);
            Terrace(front.Offset(0,3.13f,-.08f),5.96f,2.89f,.54f,.423f,Marine,false);
            if(hotel) Box(front,0,2.97f,2.746f,4.94f,.667f,.172f,Marine);
            for(int s=-1;s<=1;s+=2)
            {
                Column(front.Offset(s*2.63f,0,2.09f),2.77f);
                var seat=front.Offset(s*5.21f,0,1.92f);
                Bench(seat,3.05f);
                Box(seat,0,.76f,-.36f,3.04f,.26f,.095f,Cedar);
                for(int k=-1;k<=1;k+=2)
                    Box(seat,k*1.09f,.62f,-.41f,.068f,.59f,.085f,SteelBlue);
                Trough(front.Offset(s*5.26f,0,.76f),4.39f);
                Trough(Turn(front.Offset(s*7.29f,0,2.23f),s),2.13f);
            }
        }

        internal void Hall()
        {
            var f=Root.Offset(0,0,5.5f);
            Plinth(f,18,11,.47f);
            for(int i=0;i<2;i++)
            {
                var row=f.Offset(0,.47f+3.09f*i,0);
                Returns(row,18,3.09f,11,Lime,Marine,5);
                for(int s=-1;s<=1;s+=2)
                for(int j=0;j<2;j++)
                    Bay(row.Offset(s*(4.2f+3.2f*j),0,0),3.2f,3.09f,2.36f,.51f,2.69f,3,Lime,Marine);
            }
            Roof(Root.Offset(0,6.62f,0),19.24f,12.46f,3.01f,4.47f,Zinc,false);
            Slab(f,0,.088f,1.18f,18.18f,.6f,2.41f,Stone);
            Box(f,0,3.32f,1.09f,18.44f,.35f,2.75f,Marine);
            for(int s=-1;s<=1;s+=2)
                for(int i=0;i<3;i++) Column(f.Offset(s*(3.17f+i*2.75f),.38f,1.92f),2.79f);
            var tower=Root.Offset(0,0,6.475f);
            Returns(tower,5.35f,9.2f,5.35f,Copper,Walnut,2);
            // The three upper returns carry solid masonry behind the clocks.
            Box(tower,0,11.6f,-2.695f,5.35f,4.8f,5.31f,Copper);
            Bay(tower.Offset(0,.47f,0),5.35f,3.24f,3.56f,0,2.82f,5,Chestnut,Oak,true);
            Bay(tower.Offset(0,3.71f,0),5.35f,5.49f,3.05f,.68f,4.37f,4,Copper,Porcelain);
            Face(tower,0,11.6f,0,5.35f,4.8f,Copper);
            Slab(tower,0,.31f,.75f,5.76f,.315f,1.62f,Paver);
            Steps(tower.Offset(0,0,1.58f),5.75f,.46f,3);
            Fascia(tower.Offset(0,3.61f,1.35f),5.7f,Marine);
            Box(tower,0,9.19f,-2.67f,5.78f,.41f,5.78f,Porcelain);
            Roof(tower.Offset(0,14,-2.67f),6.44f,6.44f,3.74f,3.15f,Zinc,false);
            Round(tower.At(0,17.77f,-2.67f),tower.At(0,19.17f,-2.67f),.177f,.044f,Brass);
            for(int i=0;i<4;i++)
            {
                var dir=Radial(i*PI*.5f);
                var dial=new Lot(m,tower.At(0,11.58f,-2.675f)+dir*2.72f,dir);
                Round(dial.centre,dial.At(0,0,.133f),1.98f,1.98f,Marine,32);
                Round(dial.At(0,0,.135f),dial.At(0,0,.19f),1.82f,1.82f,Porcelain,32);
                if(Detail) for(int j=0;j<12;j++)
                    Box(dial,1.51f*Sin(j*PI/6),1.51f*Cos(j*PI/6),.207f,.164f,.164f,.075f,Marine);
                Beam(dial.At(0,0,.276f),dial.At(-.68f,.47f,.276f),dir,.1f,.145f,Ink);
                Beam(dial.At(0,0,.305f),dial.At(.87f,.89f,.305f),dir,.098f,.117f,Ink);
            }
        }
    }
}
