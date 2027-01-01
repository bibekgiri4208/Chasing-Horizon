using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    // Player Syclone: 2.79 long, .95 high. Aim for a door including
    // its transom about twice the cab height. Preserve road and bay sizes.
    private const float HomeScale=.76f, ShopScale=.72f, LandmarkScale=.80f;
    private const float QuayLevel=.116f;
    private static readonly Color Slate = new Color32(58,76,88,255), Clay = new Color32(159,74,56,255),
        Jade = new Color32(42,122,110,255), Ochre = new Color32(222,148,55,255),
        Mint = new Color32(163,199,177,255), Peach = new Color32(237,178,137,255),
        Mist = new Color32(177,204,216,255), Cream = new Color32(250,222,163,255),
        Rose = new Color32(215,88,105,255);

    // Plot +Z faces the street. Scale applies to authored building coordinates,
    // including their signs and colliders. Road and pavement work uses Metres.
    private readonly struct Lot
    {
        internal readonly AlpineMesh mesh;
        internal readonly Vector3 centre, right, front;
        internal readonly float scale;
        internal Lot(AlpineMesh mesh,Vector3 centre,Vector3 front,float scale=1)
        {
            this.mesh=mesh; this.centre=centre; this.front=front;
            this.scale=scale;
            right=Vector3.Cross(Up,front);
        }
        internal Lot Scaled(float factor,float ground=0) => new(mesh,centre+Up*(ground*(1-factor)),front,factor);
        internal Lot Metres => new(mesh,centre,front);
        internal Vector3 At(float x,float y,float z) => centre+(right*x+Up*y+front*z)*scale;
        internal Lot Offset(float x,float y,float z) => new(mesh,At(x,y,z),front,scale);
        internal void Box(float x,float y,float z,float w,float h,float d,Color c) =>
            mesh.Box(At(x,y,z),right,front,new Vector3(w,h,d)*scale,c);
        internal void Panel(float x,float y,float z,float w,float h,Color c)
        {
            var p=At(x,y,z); var a=right*(w*.5f*scale); var b=Up*(h*.5f*scale);
            mesh.Quad(p-a-b,p+a-b,p+a+b,p-a+b,c);
        }
        internal Bounds Area(float w,float h,float d) =>
            new(centre+Up*(h*scale*.5f-.2f),(front.x==0 ? new Vector3(w,h,d) : new Vector3(d,h,w))*scale+Up*.4f);
    }

    private readonly List<Bounds> townPlots = new();
    private readonly List<(Lot door,float width)> frontages=new();
    private readonly AlpineMesh approaches=new() { UsePanelUVs=true };
    private float StreetEdge(Lot l,float x)
    {
        float best=float.PositiveInfinity;
        var p=l.At(x,0,0);
        foreach(var road in island.roads)
        {
            if(road.kind is not (Route.Highway or Route.Village)) continue;
            var path=road.path;
            for(int i=1;i<path.Count;i++)
            {
                var a=path[i-1];
                if((a.p-p).sqrMagnitude>32*32) continue;
                float facing=Vector3.Dot(a.right,l.front);
                if(Abs(facing)<.76f) continue;
                float offset=-Sign(facing)*road.half;
                var q=a.At(offset)-p;
                float u=Vector3.Dot(q,l.right);
                if(Abs(u)>4) continue;
                var r=path[i].At(offset)-p;
                float v=Vector3.Dot(r,l.right);
                if(u*v>0 || Abs(u-v)<.0001f) continue;
                float distance=Vector3.Dot(Vector3.Lerp(q,r,u/(u-v)),l.front);
                if(distance>0) best=Min(best,distance);
            }
        }
        return best;
    }
    private void Approach(Lot l,float width,float start,float height,float reach=10)
    {
        width*=l.scale;
        start*=l.scale;
        height*=l.scale;
        l=l.Metres;
        float half=width*.5f;
        float left=StreetEdge(l,-half),right=StreetEdge(l,half);
        if(Min(left,right)<=start+.05f || Max(left,right)>start+reach) return;
        float end=Max(left,right);
        townPlots.Add(l.Offset(0,0,(start+end)*.5f).Area(width,1,end-start));
        // Low edging follows each path and opens out at the dropped kerb.
        Vector3 PointAt(int side,float t,float inset=0)
        {
            float flare=.34f*Pow(t,5);
            return l.At(side*(half+flare-inset),Lerp(height,-.006f,t),Lerp(start,side<0 ? left : right,t));
        }
        for(int j=0;j<6;j++)
        {
            float t=j/6f,u=(j+1)/6f;
            approaches.Quad(PointAt(-1,t,.12f),PointAt(-1,u,.12f),PointAt(1,u,.12f),PointAt(1,t,.12f),StoneTint);
            for(int s=-1;s<=1;s+=2)
            {
                var a=PointAt(s,t); var b=PointAt(s,u);
                if(s<0) approaches.Quad(a,b,PointAt(s,u,.12f),PointAt(s,t,.12f),Slate);
                else approaches.Quad(b,a,PointAt(s,t,.12f),PointAt(s,u,.12f),Slate);
                approaches.Quad(a-Up*.31f,b-Up*.31f,b,a,Slate);
            }
        }
    }
    private bool OnTownPlot(Vector3 p,float margin)
    {
        p.y=4;
        foreach(var b in townPlots)
            if(b.SqrDistance(p)<=margin*margin) return true;
        return false;
    }
    private void TownSolid(Lot lot,float width,float height,float depth,string name,bool wall=false)
    {
        var b=lot.Area(width,height,depth);
        if(wall) shopWalls.Add(b);
        Solid(b.center,b.size,name);
    }
    private void BuildingSign(Lot mount,string title,float width,float height) =>
        Lettering(mount.centre,mount.front,title,width*mount.scale,height*mount.scale);

    private IEnumerable<int> HarbourTown(AlpineMesh m)
    {
        joinery=Local(Resources.Load<Material>("HarbourFinishes"));
        harbourInk=Resources.Load<Material>("HarbourInk");
        inkedPanels=new[]{joinery,harbourInk};
        plainPanels=new[]{joinery};
        inkReach=harbourInk.GetFloat("_TreeInkReach");
        if(SystemInfo.supports3DTextures && SystemInfo.maxTexture3DSize>=912 &&
            SystemInfo.SupportsTextureFormat(TextureFormat.R8)) shelter=new HarbourShade();
        var asphalt=new AlpineMesh();
        var west=-East; var south=-North;
        Lot At(float u,float v,Vector3 face) => new(m,Point(u,v),face);
        void CarPark(int index)
        {
            var (centre,face)=CarParks[index];
            Parking(new Lot(m,centre,face),asphalt,index%2==0);
        }
        void Block(string name)
        {
            Bake(m,name,architecture,1500,shadows:true);
            m.UsePanelUVs=true;
        }
        m.UsePanelUVs=true;
        // Across from the middle pier. Leave the turning space at the
        // starting junction open all the way into the municipal car park.
        CarPark(0);
        Store(At(465,667,East),"NET & TACKLE",Jade,ShopType.Workshop);
        Store(At(449,643,west),"FISH MARKET",Indigo,ShopType.Market,3);
        Store(At(449,631,west),"RAMEN",Vermilion,ShopType.Noodles,3);
        Store(At(463,644,west),"SHIO BAKERY",Clay,ShopType.Cafe);
        Store(At(463,631,west),"PORT COFFEE",Jade,ShopType.Cafe);
        Apartments(At(479,630,North),3,Peach,"PIER HOTEL");
        Home(At(479,643,East),House.Terrace,2);
        Block("Pier market and hotel");
        yield return 0;

        // Twin rows on the quay service lanes, opening onto the cross street.
        foreach(var step in QuayBuildings()) yield return step;
        Store(At(454,568,west),"SAKURA TEA",Jade,ShopType.Noodles);
        Home(At(468,562,North),House.Terrace,3);
        Home(At(456,559,North),House.Cottage,1);
        Apartments(At(480,564,East),4,Mist);
        Store(At(480,579,East),"KOBATO POST",Vermilion,ShopType.Office);
        Store(At(480,592,East),"MORI FLORIST",Jade,ShopType.Florist);
        Store(At(480,606,East),"SUSHI BAR",Indigo,ShopType.Noodles);
        Promenade(At(447.5f,600,west));
        Block("Harbour shopping street");
        yield return 0;

        // Taller silhouettes mark the town centre from both approaches.
        CarPark(1);
        ClockHall(At(502,623,west));
        Store(At(500.45f,581,west),"CYCLE SHOP",Ochre,ShopType.Workshop);
        Apartments(At(501,564,west),3,Cream);
        Home(At(501,551,west),House.Villa,2);
        Home(At(500,651,west),House.Modern,3);
        Home(At(501,640,west),House.Terrace,0);
        Block("Clock square");
        yield return 0;

        // Low houses, garages and garden walls on the south approach.
        Store(At(451,689,west),"DOCKSIDE",Ochre,ShopType.Noodles);
        Store(At(464,689,North),"HARBOUR INN",Indigo,ShopType.Cafe);
        Home(At(477,689,south),House.Modern,2);
        Home(At(488,689,south),House.Cottage,3);
        Park(At(484,666,west));
        Apartments(At(451,709,west),3,Ivory);
        Home(At(464,709,East),House.Terrace,1);
        Home(At(482,709,west),House.Modern,0);
        Apartments(At(488,721,East),4,Ivory,"BAY VIEW");
        Home(At(459,728,west),House.AFrame,4);
        Home(At(459,742,west),House.Villa,0);
        Home(At(450,762,west),House.Cottage,2);
        CarPark(2);
        Home(At(488,754,East),House.Terrace,3);
        Home(At(488,766,East),House.Modern,1);
        Block("Quay gardens");
        yield return 0;

        Home(At(511,706,west),House.Villa,2);
        Store(At(512,714,south),"FARM STAND",Jade,ShopType.Market);
        Home(At(512,737,North),House.Cottage,1);
        Home(At(513,751,west),House.Modern,4);
        Barn(At(539,705,North),true);
        Field(At(542,732,west),32,22,true);
        Field(At(540,751,west),12,24,false);
        Block("South farm");
        yield return 0;

        Home(At(507,676,south),House.Cottage,2);
        Home(At(516,676,south),House.Villa,3);
        Home(At(531,676,south),House.AFrame,0);
        Home(At(546,665,East),House.Villa,4);
        Barn(At(539,646,East),false);
        Field(At(520,657,North),20,18,false);
        Field(At(538,617,East),32,15,true);
        Home(At(552,591,East),House.Cottage,3);
        Field(At(550,566,East),30,23,false);
        Home(At(540,535,North),House.Villa,4);
        Home(At(551,535,North),House.AFrame,1);
        Home(At(562,536,North),House.Cottage,0);
        Block("Hill farm");
        yield return 0;

        Home(At(470,539,south),House.Modern,3);
        Home(At(482,539,south),House.Cottage,2);
        Home(At(471,524,west),House.Terrace,0);
        Home(At(478,512,west),House.Villa,4);
        Home(At(487,492,East),House.AFrame,3);
        Home(At(507,489,west),House.Modern,1);
        Home(At(507,466,East),House.Cottage,4);
        Home(At(506,447,south),House.Terrace,2);
        Home(At(491,432,west),House.Villa,0);
        Home(At(486,420,west),House.AFrame,1);
        Apartments(At(506,539,west),3,Mint);
        Home(At(519,535,North),House.Terrace,3);
        Home(At(529,535,North),House.Cottage,2);
        Block("Hillside homes");
        yield return 0;

        CarPark(3);
        Store(At(526,514,North),"PASS CAFE",Clay,ShopType.Cafe);
        Store(At(557,514,East),"PIT STOP",Indigo,ShopType.Market);
        Store(At(530,494,south),"HORIZON AUTO",Vermilion,ShopType.Workshop);
        Store(At(544,494,south),"TYRES",Indigo,ShopType.Workshop);
        Home(At(534,483,North),House.Modern,2);
        Home(At(535,463,south),House.Cottage,0);
        Home(At(537,448,East),House.Villa,3);
        Home(At(542,437,East),House.Terrace,1);
        Home(At(529,414,North),House.AFrame,4);
        Block("Mountain road services");
        Bake(asphalt,"Harbour parking",road,1500,TireEffectSurface.Kind.Road);
        Bake(townSupport,"Harbour steps and foundations",null,0,TireEffectSurface.Kind.Road);
        ShoppingWalks();
        approaches.SetPanelFinish(0,247);
        Bake(approaches,"Harbour approaches",joinery,750,TireEffectSurface.Kind.Road);
        if(shelter!=null) Own(shelter.Bind(joinery));
        shelter=null;
        designs.Clear();
        yield return 0;
    }

    // Frontages in each row are ordered along the local right axis. Between
    // doors the paving recedes into planting pockets, keeping the kerb continuous.
    private void ShoppingWalks()
    {
        var paving=new AlpineMesh { UsePanelUVs=true };
        void Row(List<(Lot door,float width)> entries)
        {
            // Row membership uses the full lot widths. Only the paving at
            // the back of the walk narrows to the new building thresholds.
            var path=entries[0].door.Metres;
            var facing=path.front;
            float X(Lot door)=>Vector3.Dot(door.centre-path.centre,path.right);
            var last=entries[^1];
            float start=-entries[0].width*.5f-.44f,end=X(last.door)+last.width*.5f+.44f;
            int count=CeilToInt((end-start)/.38f);
            Vector3 back=default,front=default;
            var occupied=new Bounds();
            // The last course slopes into the lawn. Carry the edge down to
            // the sampled soil instead of leaving the sides of a slab exposed.
            void Border(Vector3 a,Vector3 b,Vector3 direction)
            {
                Vector3 Toe(Vector3 p)
                {
                    p+=direction*.32f;
                    p.y=island.Ground(p.x,p.z)-.026f;
                    return p;
                }
                // The visible finish is two-sided; suspension rays only hit
                // front faces. Wind every slope towards the sky.
                if(Vector3.Cross(direction,b-a).y<0) (a,b)=(b,a);
                int first=paving.VertexCount;
                paving.Quad(a,Toe(a),Toe(b),b,new Color32(119,121,97,255));
                paving.SetPanelFinish(first,247);
            }
            for(int i=0;i<=count;i++)
            {
                float x=Lerp(start,end,(float)i/count);
                float edge=StreetEdge(path,x);
                // Bound the forecourt at the end of a short service lane.
                edge=Min(edge,10);
                float inset=Min(x-start,end-x);
                // Leave room for the entire 56 cm kerb even at the rounded
                // ends. Otherwise the last flag folds back over the gutter.
                const float radius=.76f;
                float turn=radius-Sqrt(Max(0,radius*radius-Pow(Max(0,radius-inset),2)));
                float z=edge-1.94f;
                foreach(var (door,width) in entries)
                {
                    float gap=Abs(x-X(door))-width*door.scale*.5f;
                    float rear=Vector3.Dot(door.centre-path.centre,facing)-.08f;
                    z=Min(z,Lerp(rear,edge-1.94f,Fade(-.21f,2.3f,gap)));
                }
                var a=path.At(x,.002f,Min(z+turn*.55f,edge-turn-.68f));
                var b=path.At(x,.002f,edge-.03f-turn);
                var lip=Up*.002f;
                if(i>0)
                {
                    int first=paving.VertexCount;
                    var band=facing*.34f;
                    var trim=facing*.56f;
                    paving.Quad(back,front-trim,b-trim,a,StoneTint);
                    paving.Quad(front-trim,front-band,b-band,b-trim,new Color32(122,108,93,255));
                    Border(back,a,-facing);
                    paving.SetPanelFinish(first,247);
                    // One gently sloped face over the gravel shoulder. Keep
                    // the 11 cm channel and drain slots inside its footprint
                    // so their edges can be filtered at shallow angles.
                    int kerb=paving.VertexCount;
                    paving.Quad(front-band,front-lip,b-lip,b-band,i%3==0 ? Concrete : new Color32(189,185,168,255));
                    paving.SetPanelFinish(kerb,(byte)(i%19==7 && inset>1.4f ? 216 : 215));
                    int face=paving.VertexCount;
                    paving.Quad(front-lip,front-Up*.29f,b-Up*.29f,b-lip,new Color32(144,138,127,255));
                    paving.SetPanelFinish(face,247);
                }
                if(i%10==0) occupied=new Bounds(a,Vector3.one*.4f);
                occupied.Encapsulate(a);
                occupied.Encapsulate(b);
                if(i%10==9 || i==count)
                {
                    occupied.Expand(.45f);
                    townPlots.Add(occupied);
                }
                if(i==0 || i==count)
                {
                    var outward=path.right*(i==0 ? -1 : 1);
                    Border(a,b-facing*.34f,outward);
                    Border(b-facing*.34f,b-lip,outward);
                }
                back=a; front=b;
            }
        }
        // Join successive doors on the same building line.
        frontages.Sort((a,b)=>Vector3.Dot(a.door.centre,a.door.right)
            .CompareTo(Vector3.Dot(b.door.centre,b.door.right)));
        while(frontages.Count>0)
        {
            var entries=new List<(Lot door,float width)>{frontages[0]};
            frontages.RemoveAt(0);
            for(int i=0;i<frontages.Count;i++)
            {
                var (door,width)=entries[^1];
                var next=frontages[i];
                var delta=next.door.centre-door.centre;
                if(door.front!=next.door.front || Abs(Vector3.Dot(delta,door.front))>1.6f ||
                    Vector3.Dot(delta,door.right)>(width+next.width)*.5f+8) continue;
                entries.Add(next);
                frontages.RemoveAt(i--);
            }
            Row(entries);
        }
        Bake(paving,"Shopping street pavement",joinery,1000,TireEffectSurface.Kind.Road);
    }
}
