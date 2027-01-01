using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    // Local metres: +Z out of the facade, origin on the street datum.
    // Each pass appends directly to one mesh; no transforms per fitting.
    private sealed partial class HarbourKit
    {
        private readonly int lod;
        private readonly float plotScale;
        private bool Near => lod==0;
        private bool Detail => lod<2;
        private readonly AlpineMesh m=new() { UsePanelUVs=true };
        internal HarbourKit(int lod,float scale=1) { this.lod=lod; plotScale=scale; }
        private Lot Root => new(m,Vector3.zero,North);
        private static Lot Turn(Lot f,int side) => new(f.mesh,f.centre,f.right*side);

        private void PorchBoards(Lot origin,float width,float depth)
        {
            Support(origin.Offset(0,-.12f,depth*.5f),width,.24f,depth);
            if(!Detail)
            {
                // The simplified board's vertical back face would coincide
                // with the wall. Start on the projecting sill, clear of both
                // the facade and the return, and keep the front edge fixed.
                Box(origin,0,-.032f,depth*.5f+.009f,width,.064f,depth-.018f,Cedar);
                return;
            }
            // Close the ends below the bevels against the veranda base.
            Box(origin,0,-.039f,depth*.5f,width,.05f,depth,Chestnut);
            for(int i=0;i<10;i++)
            {
                var a=origin.At(0,0,depth*i/10);
                var b=origin.At(0,0,depth*(i+1)/10);
                Floorboard(m,a,b,origin.right*(width*.5f),Tone(Cedar,1.07f+.078f*Sin(i*23)));
            }
            Box(origin,0,-.052f,depth,width+.04f,.08f,.058f,Chestnut);
        }

        // Alpha stores the finish used by HarbourJoinery. RGB is sRGB.
        private static readonly Color32
            Lime=new(245,232,202,254), Porcelain=new(246,243,226,254), Sand=new(212,184,143,254),
            Basalt=new(74,81,84,248), Stone=new(167,161,144,248), Paver=new(203,195,175,248),
            Chestnut=new(105,60,41,253), Cedar=new(164,96,56,253), Oak=new(201,145,88,253),
            Walnut=new(71,45,39,253), SteelBlue=new(52,75,83,250), Brass=new(219,168,86,250),
            Tile=new(65,81,100,250), Zinc=new(60,113,115,250), Copper=new(181,99,64,250),
            Ink=new(41,45,52,255), Saffron=new(255,196,98,249), Milk=new(253,237,193,249),
            Marine=new(28,76,84,255), Ember=new(202,81,54,255), Canvas=new(255,225,172,255),
            SkyGlass=new(51,94,115,252), SmokeGlass=new(48,67,80,252);

        private static Color32 Tone(Color32 c,float factor) =>
            new((byte)Min(255,c.r*factor),(byte)Min(255,c.g*factor),(byte)Min(255,c.b*factor),c.a);
        // A second bank of finishes (224–239) shares the same mesh layout,
        // contact field, instanced material and outline pass.
        private bool painted;
        private void Finish(int start,Color32 c)
        {
            if(painted) m.SetPanelFinish(start,(byte)(c.a-16));
            else if(c.a!=255) m.SetPanelFinish(start,c.a);
        }
        private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 finish)
        {
            int first=m.VertexCount;
            m.Quad(a,b,c,d,finish);
            Finish(first,finish);
        }
        private void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 finish)
        {
            int first=m.VertexCount;
            m.Triangle(a,b,c,finish);
            Finish(first,finish);
        }
        private void Box(Lot f,float x,float y,float z,float w,float h,float d,Color32 finish)
        {
            if(Near && y>.18f && (w*d>1.2f || h*Max(w,d)>1.1f || h>1.8f && Min(w,d)>.11f))
                Shelter(f.Offset(x,y,z),w,h,d,w*d>3 ? .42f : .19f);
            int first=m.VertexCount;
            f.Box(x,y,z,w,h,d,finish);
            Finish(first,finish);
        }
        private void Face(Lot f,float x,float y,float z,float w,float h,Color32 finish)
        {
            int first=m.VertexCount;
            f.Panel(x,y,z,w,h,finish);
            Finish(first,finish);
        }
        private void Beam(Vector3 a,Vector3 b,Vector3 across,float w,float h,Color32 c)
        {
            var r=across*(w*.5f);
            var u=Vector3.Cross(b-a,across).normalized*(h*.5f);
            Quad(a-r+u,b-r+u,b+r+u,a+r+u,c);
            Quad(a+r-u,b+r-u,b-r-u,a-r-u,c);
            Quad(a-r-u,b-r-u,b-r+u,a-r+u,c);
            Quad(a+r+u,b+r+u,b+r-u,a+r-u,c);
            Quad(a-r-u,a-r+u,a+r+u,a+r-u,c);
            Quad(b-r-u,b+r-u,b+r+u,b-r+u,c);
        }
        private void Round(Vector3 a,Vector3 b,float r,float end,Color32 c,int sides=8,bool caps=true)
        {
            var axis=(b-a).normalized;
            var x=Vector3.Cross(axis,Abs(axis.y)>.95f ? East : Up).normalized;
            var y=Vector3.Cross(axis,x);
            var v=x;
            for(int j=1;j<=sides;j++)
            {
                float t=2*PI*j/sides;
                var w=x*Cos(t)+y*Sin(t);
                Quad(a+v*r,a+w*r,b+w*end,b+v*end,c);
                if(caps) { Tri(a,a+w*r,a+v*r,c); Tri(b,b+v*end,b+w*end,c); }
                v=w;
            }
        }
        private void Rail(Lot f,float length,float height,Color32 paint,float spacing=.16f)
        {
            Box(f,0,height,0,length+.07f,.075f,.105f,paint);
            // A continuous kick plate closes the narrow gaps against the
            // bright balcony floor. Stop each baluster inside both rails.
            Box(f,0,.079f,0,length+.031f,.172f,.094f,paint);
            int bays=CeilToInt(length/1.48f);
            // Keep the rhythm of verticals locked between street and middle
            // distance. Changing the pitch makes every bar jump at once.
            int n=Detail ? CeilToInt(length/bays/spacing) : 1;
            for(int i=0;i<=bays*n;i++)
            {
                float width=i%n==0 ? .075f : Min(.046f,spacing*.32f);
                Box(f,length*((float)i/(bays*n)-.5f),height*.5f+.07f,0,width,height-.174f,width,paint);
            }
        }
        private void Slats(Lot f,float w,float h,float pitch,Color32 c,float depth=.09f)
        {
            if(!Detail) { Face(f,0,h*.5f,0,w,h,c); return; }
            int n=Max(2,RoundToInt(w/pitch));
            for(int i=0;i<n;i++)
                Box(f,w*((i+.5f)/n-.5f),h*.5f,0,.48f*w/n,h,depth,Tone(c,.96f+.045f*Sin(i*13)));
        }

        // Build only the wall around the void. The jambs, soffit and sill
        // close onto a second plane inside it. No wall behind the glass.
        private Lot Opening(Lot f,float width,float height,float clear,float bottom,float top,
            float depth,Color32 finish)
        {
            Shelter(f.Offset(0,height*.5f,-depth-.12f),width,height,.23f,.46f);
            float flank=(width-clear)*.5f;
            float mid=(top+bottom)*.5f;
            for(int s=-1;s<=1;s+=2)
            {
                Face(f,s*(width-flank)*.5f,height*.5f,0,flank,height,finish);
                var edge=f.Offset(s*clear*.5f,mid,-depth*.5f);
                Face(Turn(edge,-s),0,0,0,depth,top-bottom,Tone(finish,.77f));
            }
            if(bottom>0) Face(f,0,bottom*.5f,0,clear,bottom,finish);
            if(top<height) Face(f,0,(top+height)*.5f,0,clear,height-top,finish);
            float a=clear*.5f;
            Quad(f.At(-a,top,0),f.At(-a,top,-depth),f.At(a,top,-depth),f.At(a,top,0),Tone(finish,.6f));
            float sill=bottom==0 ? .014f : bottom;
            Quad(f.At(-a,sill,-depth),f.At(-a,sill,0),f.At(a,sill,0),f.At(a,sill,-depth),Stone);
            return f.Offset(0,bottom,-depth);
        }
        private void Glaze(Lot f,float w,float h,int lights,Color32 trim,bool door=false)
        {
            if(!Detail) { Face(f,0,h*.5f,0,w,h,SkyGlass); return; }
            float pitch=w/lights;
            for(int i=0;i<lights;i++)
            {
                float x=(i+.5f)*pitch-w*.5f;
                Face(f,x,h*.5f,0,pitch,h,i%3==2 ? SmokeGlass : SkyGlass);
                if(Near && !door)
                {
                    // A pleated blind above the transom, at varying drops.
                    float drop=h*(.11f+.044f*Cos(i*1.67f+f.centre.x));
                    Face(f,x,h-drop*.5f,.012f,pitch,drop,Tone(Lime,.74f));
                }
            }
            for(int i=0;i<=lights;i++)
                Box(f,i*pitch-w*.5f,h*.5f,.044f,i==0 || i==lights ? .105f : .058f,h-.14f,.1f,trim);
            Box(f,0,.05f,.053f,w+.034f,.085f,.11f,trim);
            Box(f,0,h-.057f,.053f,w+.034f,.099f,.11f,trim);
            // The narrowest chalet has no space for a separate transom.
            float head=door ? Max(1.58f/plotScale,h*.72f) : h*.78f;
            if(head<h-.17f) Box(f,0,head,.032f,w-.03f,.059f,.097f,trim);
            if(!door) return;
            Box(f,0,.225f,.032f,w-.025f,.34f,.079f,trim);
            for(int s=-1;s<=1;s+=2)
                Round(f.At(.113f*s,.91f,.122f),f.At(.113f*s,1.4f,.122f),.022f,.022f,Brass);
        }
        private void Bay(Lot f,float w,float h,float clear,float bottom,float top,int lights,
            Color32 finish,Color32 trim,bool door=false)
        {
            var inset=Opening(f,w,h,clear,bottom,top,door ? .36f : .215f,finish);
            Glaze(inset,clear,top-bottom,lights,trim,door);
            if(!Detail) return;
            Box(f,0,bottom-.045f,-.034f,Min(w-.026f,clear+.25f),.095f,.39f,door ? Stone : trim);
            Box(f,0,top+.038f,.011f,Min(w-.026f,clear+.19f),.088f,.135f,trim);
            for(int s=-1;s<=1;s+=2)
                Box(f,s*(clear*.5f+.038f),(top+bottom)*.5f,.013f,.083f,top-bottom,.115f,trim);
        }
        // Back and returns of a bay train. Its front is deliberately open:
        // each design supplies a different set of facade sections.
        private void Returns(Lot f,float w,float h,float depth,Color32 finish,Color32 trim,int count=3,
            bool ceiling=true,int sharedSide=0)
        {
            for(int i=0;i<3;i++)
            {
                if(i!=0 && i==sharedSide) continue;
                var side=i==0 ? new Lot(m,f.At(0,0,-depth),-f.front) :
                    Turn(f.Offset(i==1 ? w*.5f : -w*.5f,0,-depth*.5f),i==1 ? 1 : -1);
                int n=i==0 ? count : Max(1,RoundToInt(depth/3.5f));
                float pitch=(i==0 ? w : depth)/n;
                for(int k=0;k<n;k++)
                {
                    var bay=side.Offset((k+.5f-n*.5f)*pitch,0,0);
                    Bay(bay,pitch,h,pitch*.6f,h*.32f,h*.82f,2,finish,trim);
                }
            }
            if(ceiling) Box(f,0,h-.045f,-depth*.5f,w-.04f,.09f,depth-.04f,finish);
        }
        private void Plinth(Lot f,float w,float depth,float height)
        {
            Box(f,0,(height-.35f)*.5f,-depth*.5f,w+.12f,height+.15f,depth+.12f,Basalt);
            Box(f,0,height-.068f,-depth*.5f,w+.22f,.136f,depth+.22f,Stone);
            if(!Near) return;
            int n=CeilToInt(w/.92f);
            for(int i=0;i<n;i++) Box(f,w*((i+.5f)/n-.5f),height*.38f,.06f,w/n-.02f,
                height*.73f,.04f,Tone(Stone,.75f+.063f*Sin(i*4)));
        }
        private void Steps(Lot f,float width,float rise,int count)
        {
            for(int i=0;i<count;i++)
            {
                float y=rise*(1-(float)i/count);
                Box(f,0,y*.5f-.08f,.34f*i+.17f,width,y+.06f,.333f,Stone);
                Box(f,0,y-.029f,.34f*i+.19f,width+.05f,.058f,.36f,Paver);
                Support(f.Offset(0,y*.5f-.05f,.34f*i+.19f),width+.05f,y+.1f,.36f);
            }
        }
    }
}
