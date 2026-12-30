using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    // Two curved scenic strips behind low relief islands. Everything is fixed
    // in the world: the beach, coast road and summit see different overlaps.
    private IEnumerable<int> Archipelago()
    {
        var paint=Own(new Material(horizonShader));
        var positions=new List<Vector3>();
        var layers=new List<Color32>();
        var triangles=new List<int>();
        void Add(Vector3 p, float layer, float cliff)
        {
            positions.Add(p);
            layers.Add(new Color(layer,cliff,0,1));
        }
        void Join(int start,int segments)
        {
            for(int i=0;i<segments;i++)
            {
                int a=start+i,b=start+(i+1)%segments;
                Tri(triangles,a,b,b+segments);
                Tri(triangles,a,b+segments,a+segments);
            }
        }
        void Finish(string name)
        {
            var mesh=Own(new Mesh { name=name });
            mesh.SetVertices(positions);
            mesh.SetColors(layers);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            var go=Child(name);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=paint;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            positions.Clear(); layers.Clear(); triangles.Clear();
        }

        for(int band=0;band<2;band++)
        {
            const int steps=896;
            float radius=band==0 ? 4490 : 3260;
            for(int row=0;row<4;row++)
            {
                for(int i=0;i<steps;i++)
                {
                    var axis=Radial(i*2*PI/steps);
                    float Noise(float f)=>PerlinNoise(41+band*23+axis.x*f,23+axis.z*f)-.5f;
                    float h=(band==0 ? 246 : 111) + 336*Noise(4)+153*Noise(13)+51*Noise(38)+23*Noise(95);
                    float depth=radius+285*Noise(9)-(3-row)*(93+90*Noise(27));
                    float y=row==0 ? -24 : h*(row/3f)+17*Noise(42+row);
                    Add(axis*depth+Vector3.up*y,band==0 ? 1 : .5f,0);
                }
                if(row>0) Join((row-1)*steps,steps);
            }
            Finish(band==0 ? "Outer mountains" : "Distant foothills");
            yield return 0;
        }

        // Closed contours, with a submerged apron and a broken limestone
        // shelf. Even a view along the long axis still sees the full flank.
        void Peak(Vector3 centre,Vector3 along,float width,float height,float seed)
        {
            var across=Vector3.Cross(along,Vector3.up);
            int segments=width>180 ? 88 : 36;
            int top=positions.Count;
            Add(centre+Vector3.up*height,0,0);
            for(int ring=1;ring<=9;ring++)
            {
                int start=positions.Count;
                for(int i=0;i<segments;i++)
                {
                    float a=i*2*PI/segments, x=Cos(a), z=Sin(a);
                    float Noise(float f)=>PerlinNoise(seed+x*f,39+z*f)-.5f;
                    float spur=Noise(2), crag=Noise(5), cut=Noise(11);
                    float t=Min(1,ring/7f);
                    float radius=t*(1+.33f*spur+.15f*crag+.065f*cut);
                    float shelf=Clamp(.13f+.56f*crag+.22f*spur+.31f*cut,.01f,.41f);
                    float ridge=PerlinNoise(seed+4*x*t,35+4*z*t)-.5f;
                    float crown=PerlinNoise(60+14*x*t,seed+14*z*t)-.5f;
                    float y=Lerp(1,shelf,Fade(0,1,t))+
                        (.39f*spur+.13f*crag+.31f*ridge)*Sin(PI*t)+.108f*crown;
                    if(ring>7)
                    {
                        radius+=ring==8 ? .024f : .17f;
                        y=ring==8 ? .013f : -.23f;
                    }
                    var lateral=along*(x*radius+.19f*t)+across*(z*radius*.68f);
                    Add(centre+lateral*width+Vector3.up*(height*y),0,ring>=8 ? 1 : ring==7 ? .37f : 0);
                }
                if(ring==1)
                    for(int i=0;i<segments;i++) Tri(triangles,top,start+(i+1)%segments,start+i);
                else Join(start-segments,segments);
            }
        }
        // Bearings from east towards north. Leave channels between groups.
        foreach(var (bearing,range,width,height) in new[]{
            (7,1890,323,121),(27,1530,103,37),(50,2240,535,179),(74,1660,111,41),
            (96,1810,318,129),(112,2050,124,47),(134,1560,95,42),(153,2350,489,146),
            (178,1720,304,98),(199,2060,108,38),(222,1870,446,153),(245,1430,113,41),
            (273,2380,564,176),(294,1760,145,47),(312,1890,313,127),(339,2110,169,63)})
        {
            var centre=Radial(bearing*Deg2Rad)*range;
            var along=Radial((bearing+83+14*Sin(bearing))*Deg2Rad);
            Peak(centre,along,width,height,bearing);
            if(width>220)
            {
                Peak(centre-along*width*.71f,along,width*.68f,height*.54f,bearing+11);
                Peak(centre+along*width*.92f,along,width*.51f,height*.47f,bearing+27);
            }
            yield return 0;
        }
        Finish("Offshore islands");
    }
}
