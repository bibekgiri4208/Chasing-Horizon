using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    private static readonly Color Slate = new Color32(58,76,88,255), Clay = new Color32(159,74,56,255),
        Jade = new Color32(42,122,110,255), Ochre = new Color32(222,148,55,255),
        Mint = new Color32(163,199,177,255), Peach = new Color32(237,178,137,255),
        Mist = new Color32(177,204,216,255), Cream = new Color32(250,222,163,255),
        Rose = new Color32(215,88,105,255);

    // Plot coordinates are metres, +Z towards the street. The four compass
    // orientations keep the wall, contact shade and collider bounds identical.
    private readonly struct Lot
    {
        internal readonly AlpineMesh mesh;
        internal readonly Vector3 centre, right, front;
        internal Lot(AlpineMesh mesh,Vector3 centre,Vector3 front)
        {
            this.mesh=mesh; this.centre=centre; this.front=front;
            right=Vector3.Cross(Up,front);
        }
        internal Vector3 At(float x,float y,float z) => centre+right*x+Up*y+front*z;
        internal Lot Offset(float x,float y,float z) => new(mesh,At(x,y,z),front);
        internal void Box(float x,float y,float z,float w,float h,float d,Color c) =>
            mesh.Box(At(x,y,z),right,front,new Vector3(w,h,d),c);
        internal void Panel(float x,float y,float z,float w,float h,Color c)
        {
            var p=At(x,y,z); var a=right*(w*.5f); var b=Up*(h*.5f);
            mesh.Quad(p-a-b,p+a-b,p+a+b,p-a+b,c);
        }
        internal Bounds Area(float w,float h,float d) =>
            new(centre+Up*(h*.5f-.2f),front.x==0 ? new Vector3(w,h+.4f,d) : new Vector3(d,h+.4f,w));
    }

    private readonly List<Bounds> townPlots = new();
    private readonly AlpineMesh approaches=new() { UsePanelUVs=true };
    // Extend a threshold to the near edge of the street. Interpolate the
    // two ends separately so a driveway follows even a curved shoulder.
    private void Approach(Lot l,float width,float start,float height,float reach=5)
    {
        float half=width*.5f;
        float Edge(float x)
        {
            float best=float.PositiveInfinity;
            var p=l.At(x,0,0);
            foreach(var road in island.roads)
            {
                if(road.kind is not (Route.Highway or Route.Village)) continue;
                var path=road.path;
                for(int i=1;i<path.Count;i++)
                {
                    var a=path[i-1]; var b=path[i];
                    float facing=Vector3.Dot(a.right,l.front);
                    if(Abs(facing)<.76f) continue;
                    float offset=-Sign(facing)*(road.half+.09f);
                    var q=a.At(offset)-p;
                    float u=Vector3.Dot(q,l.right);
                    if(Abs(u)>4) continue;
                    var r=b.At(offset)-p;
                    float v=Vector3.Dot(r,l.right);
                    if(u*v>0 || Abs(u-v)<.0001f) continue;
                    float distance=Vector3.Dot(Vector3.Lerp(q,r,u/(u-v)),l.front);
                    if(distance>0) best=Min(best,distance);
                }
            }
            return best;
        }
        float left=Edge(-half),right=Edge(half);
        if(Min(left,right)<=start+.05f || Max(left,right)>start+reach) return;
        float end=Max(left,right);
        townPlots.Add(l.Offset(0,0,(start+end)*.5f).Area(width,1,end-start));
        var a=l.At(-half,height,start); var b=l.At(-half,-.019f,left);
        var c=l.At(half,-.019f,right); var d=l.At(half,height,start);
        approaches.Quad(a,b,c,d,StoneTint);
        var drop=Up*.29f;
        approaches.Quad(a-drop,b-drop,b,a,StoneTint);
        approaches.Quad(c-drop,d-drop,d,c,StoneTint);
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

    private IEnumerable<int> HarbourTown(AlpineMesh m)
    {
        joinery=Local(Resources.Load<Material>("HarbourFinishes"));
        if(SystemInfo.supports3DTextures && SystemInfo.maxTexture3DSize>=912 &&
            SystemInfo.SupportsTextureFormat(TextureFormat.R8)) shelter=new HarbourShade();
        var asphalt=new AlpineMesh();
        var west=-East; var south=-North;
        Lot At(float u,float v,Vector3 face) => new(m,Point(u,v),face);
        void Block(string name)
        {
            Bake(m,name,architecture,1500,shadows:true);
            m.UsePanelUVs=true;
        }
        m.UsePanelUVs=true;
        ShoppingWalks(m);
        // Across from the middle pier. Leave the turning space at the
        // starting junction open all the way into the municipal car park.
        Parking(At(452,667,west),asphalt,10.25f,0);
        Store(At(466,667,west),"NET & TACKLE",Jade,ShopType.Workshop);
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
        Home(At(469.8f,572.15f,East),House.Cottage,1);
        Apartments(At(480,564,East),4,Mist);
        Store(At(480,579,East),"KOBATO POST",Vermilion,ShopType.Office);
        Store(At(480,592,East),"MORI FLORIST",Jade,ShopType.Florist);
        Store(At(480,606,East),"SUSHI BAR",Indigo,ShopType.Noodles);
        Promenade(At(447.5f,600,west));
        Block("Harbour shopping street");
        yield return 0;

        // Taller silhouettes mark the town centre from both approaches.
        Parking(At(502,602,west),asphalt,12.5f,1);
        ClockHall(At(502,623,west));
        Store(At(500,582,west),"CYCLE SHOP",Ochre,ShopType.Workshop);
        Apartments(At(501,564,west),3,Cream);
        Apartments(At(519,600,west),4,Ivory,"BAY VIEW");
        Home(At(518,581,west),House.Villa,2);
        Home(At(518,562,North),House.Modern,3);
        Home(At(502,641,west),House.Terrace,0);
        Home(At(518,636,south),House.Cottage,0);
        Home(At(518,620,North),House.Villa,4);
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
        Home(At(459,728,west),House.AFrame,4);
        Home(At(459,742,west),House.Villa,0);
        Home(At(471,738,North),House.Cottage,2);
        Parking(At(488,737,East),asphalt,10.35f,2);
        Home(At(485,754,East),House.Terrace,3);
        Home(At(468,754,south),House.Modern,1);
        Block("Quay gardens");
        yield return 0;

        Home(At(511,706,west),House.Villa,2);
        Store(At(525,714,south),"FARM STAND",Jade,ShopType.Market);
        Home(At(512,737,North),House.Cottage,1);
        Home(At(513,751,west),House.Modern,4);
        Barn(At(539,705,North),true);
        Field(At(542,732,west),32,22,true);
        Field(At(540,751,west),12,24,false);
        Block("South farm");
        yield return 0;

        Home(At(503,661,south),House.Cottage,2);
        Home(At(516,676,south),House.Villa,3);
        Home(At(531,676,south),House.AFrame,0);
        Barn(At(539,646,East),false);
        Field(At(520,657,North),20,18,false);
        Field(At(538,617,East),32,15,true);
        Home(At(542,589,East),House.Cottage,3);
        Field(At(550,566,East),30,23,false);
        Home(At(530,551,North),House.Villa,4);
        Home(At(550,538,North),House.AFrame,1);
        Block("Hill farm");
        yield return 0;

        Home(At(470,539,south),House.Modern,3);
        Home(At(482,539,south),House.Cottage,2);
        Home(At(475,524,west),House.Terrace,0);
        Home(At(482,511,west),House.Villa,4);
        Home(At(487,492,East),House.AFrame,3);
        Home(At(507,489,west),House.Modern,1);
        Home(At(507,466,East),House.Cottage,4);
        Home(At(506,447,south),House.Terrace,2);
        Home(At(506,432,North),House.Villa,0);
        Home(At(490,420,west),House.AFrame,1);
        Apartments(At(506,539,west),3,Mint);
        Home(At(519,535,North),House.Terrace,3);
        Home(At(529,535,North),House.Cottage,2);
        Block("Hillside homes");
        yield return 0;

        Parking(At(541,514,North),asphalt,9.95f,3);
        Store(At(526,514,North),"PASS CAFE",Clay,ShopType.Cafe);
        Store(At(557,514,west),"PIT STOP",Indigo,ShopType.Market);
        Store(At(530,494,south),"HORIZON AUTO",Vermilion,ShopType.Workshop);
        Store(At(544,494,south),"TYRES",Indigo,ShopType.Workshop);
        Home(At(534,483,North),House.Modern,2);
        Home(At(535,463,south),House.Cottage,0);
        Home(At(530,449,south),House.Villa,3);
        Home(At(542,437,East),House.Terrace,1);
        Home(At(529,427,North),House.AFrame,4);
        Block("Mountain road services");
        Bake(asphalt,"Harbour parking",road,1500,TireEffectSurface.Kind.Road);
        approaches.SetPanelFinish(0,248);
        Bake(approaches,"Harbour approaches",joinery,750,TireEffectSurface.Kind.Road);
        if(shelter!=null) Own(shelter.Bind(joinery));
        shelter=null;
        designs.Clear();
        yield return 0;
    }

    private void ShoppingWalks(AlpineMesh trim)
    {
        // Continuous paving between shop aprons. Keep the top below their
        // threshold and stop short of junctions and car park entrances.
        var paving=new AlpineMesh { UsePanelUVs=true };
        void Walk(float u,float v,float end,Vector3 street,float depth)
        {
            float width=(end-v)*Scale;
            var path=new Lot(paving,Point(u,(v+end)*.5f)-street*(depth*.5f),street);
            townPlots.Add(path.Area(width,.1f,depth));
            var a=path.At(-width*.5f,-.046f,-depth*.5f);
            var b=a+street*depth;
            paving.Quad(a,b,b+path.right*width,a+path.right*width,new Color32(187,181,165,255));
            var kerb=new Lot(trim,path.centre,path.front);
            int count=CeilToInt(width/2);
            for(int i=0;i<count;i++)
                kerb.Box(width*((i+.5f)/count-.5f),-.106f,depth*.5f-.1f,width/count-.024f,.19f,.22f,Steel);
        }
        Walk(487.23f,555,615,East,2.41f);
        Walk(492.65f,554,593,-East,4.25f);
        Walk(492.65f,611,638,-East,3.42f);
        Walk(456.7f,624,650,-East,1.54f);
        Bake(paving,"Shopping street pavement",architecture,1000,TireEffectSurface.Kind.Road);
    }
}
