using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    // Also used by the road paint pass to leave the four entries open.
    private static readonly (Vector3 centre,Vector3 face)[] CarParks={
        (Island.Point(452,667),Vector3.left),(Island.Point(502,602),Vector3.left),
        (Island.Point(488,737),Vector3.right),(Island.Point(541,514),Vector3.forward)};

    private void Parking(Lot l,AlpineMesh asphalt,bool quay)
    {
        townPlots.Add(l.Area(18.4f,2,18.4f));
        // On an apron (alpha zero), green tags the marked rectangle. Local
        // metres keep the bay lines aligned with the stops in every rotation.
        // The entry below remains unmarked.
        asphalt.Quad(l.At(-9,0,-9),l.At(-9,0,9),l.At(9,0,9),l.At(9,0,-9),new Color(0,1,0,0));
        asphalt.SetLastQuadUV(-9*Vector2.one,9*Vector2.one);
        townPlots.Add(l.Offset(0,0,10).Area(9.1f,1,5));
        Vector3 Mouth(int s,float t)
        {
            float x=s*(3.5f+.75f*t*t);
            return l.At(x,0,Lerp(9,StreetEdge(l,x),t));
        }
        for(int i=0;i<8;i++)
        {
            float a=i/8f,b=(i+1)/8f;
            asphalt.Quad(Mouth(-1,a),Mouth(-1,b),Mouth(1,b),Mouth(1,a),Color.clear);
            for(int s=-1;s<=1;s+=2)
            {
                var p=Mouth(s,a); var q=Mouth(s,b);
                var lip=l.right*(s*.147f);
                var c=p+Up*(.114f*(1-a)); var d=q+Up*(.114f*(1-b));
                approaches.Quad(c,d,d+lip,c+lip,Concrete);
                approaches.Quad(p-Up*.19f,c,d,q-Up*.19f,Slate);
                approaches.Quad(c+lip,p+lip-Up*.24f,q+lip-Up*.24f,d+lip,Slate);
            }
        }
        var lining=new Lot(approaches,l.centre,l.front);
        lining.Box(0,-.104f,-9,18,.46f,.28f,Concrete);
        for(int s=-1;s<=1;s+=2)
        {
            lining.Box(s*9,-.105f,0,.23f,.46f,17.72f,Concrete);
            lining.Box(s*6.28f,-.105f,9,5.48f,.46f,.22f,Concrete);
        }
        Place(l,quay ? "Quay carport" : "Hill carport",kit=>kit.Carport(quay));
        Lettering(l.At(4.25f,2.79f,8.81f),l.front,"P",1.12f,1.22f);
        TownSolid(l.Offset(4.25f,0,8.59f),.18f,3.3f,.18f,"Parking sign");
        TownSolid(l.Offset(-4.3f,0,8.45f),.76f,1.55f,.65f,"Ticket machine");
        for(int j=-2;j<=2;j++)
            TownSolid(l.Offset(8.69f,0,3.14f*j),.23f,3,.23f,"Carport post");
    }

    private void Barn(Lot l,bool dairy)
    {
        townPlots.Add(l.Offset(0,0,1.5f).Area(19,11,16));
        l=l.Scaled(LandmarkScale);
        Place(l,dairy ? "South dairy" : "Hill granary",kit=>kit.Farm(dairy));
        Approach(l.Offset(-2.85f,0,0),5.68f,9.5f,.106f,13);
        TownSolid(l.Offset(-2.85f,0,0),11,5.75f,13,"Farm barn",true);
        TownSolid(l.Offset(6,0,-3),4.11f,10,4.11f,"Grain silo",true);
        TownSolid(l.Offset(5.92f,0,3.54f),4.36f,1.93f,2.36f,"Hay bales");
    }

    private void Field(Lot l,float w,float d,bool grain)
    {
        townPlots.Add(l.Area(w,1,d));
        l.Box(0,-.16f,0,w,.21f,d,Timber);
        for(int s=-1;s<=1;s+=2)
        {
            Fence(new Lot(l.mesh,l.At(s*w*.5f,0,0),l.right*s),d);
            if(s<0) Fence(l.Offset(0,0,-d*.5f),w);
            float length=(w-4)*.5f;
            Fence(l.Offset(s*(length*.5f+2),0,d*.5f),length);
        }
        int rows=FloorToInt((w-1)/1.48f);
        var plants=new System.Collections.Generic.List<Matrix4x4>();
        for(int i=0;i<rows;i++)
        {
            float x=(i-(rows-1)*.5f)*1.48f;
            var row=l.Offset(x,0,0);
            // Trapezoidal earth ridges, two staggered drills per ridge.
            float edge=d*.5f-.81f;
            for(int s=-1;s<=1;s+=2)
            {
                var a=row.At(.65f*s,-.06f,-edge);
                var b=row.At(.46f*s,.085f,-edge);
                var delta=row.front*(edge*2);
                l.mesh.Quad(a,b,b+delta,a+delta,Timber);
                for(float z=-edge+.31f;z<edge-.19f;z+=grain ? .51f : .385f)
                {
                    float phase=i*19+z*37+s*13;
                    var p=row.At(.242f*s+.055f*Sin(phase),.086f,z+.099f*s+.04f*Cos(phase));
                    var turn=Quaternion.Euler(0,phase*25,0);
                    plants.Add(Matrix4x4.TRS(p,turn,Vector3.one*((grain ? 1 : 1.62f)+.13f*Sin(phase*23))));
                }
            }
            l.mesh.Quad(row.At(-.46f,.085f,-edge),row.At(-.46f,.085f,edge),
                row.At(.46f,.085f,edge),row.At(.46f,.085f,-edge),new Color32(137,96,66,255));
        }
        beds.Add((l.Area(w,2,d),grain,plants.ToArray()));
    }

    private void Fence(Lot l,float length)
    {
        int count=CeilToInt(length/2.75f);
        for(int i=0;i<=count;i++)
            l.Box(length*((float)i/count-.5f),.45f,0,.14f,1.47f,.14f,Timber);
        for(int i=0;i<2;i++) l.Box(0,.42f+.54f*i,.1f,length,.14f,.088f,Cream);
        TownSolid(l,length,1.07f,.21f,"Field fence");
    }
}
