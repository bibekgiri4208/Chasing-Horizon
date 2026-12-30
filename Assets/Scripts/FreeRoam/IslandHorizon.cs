using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    // Overlapping sprays of leaves grouped into crowns. Bake the height,
    // gradient and tint into one seamless mip chain shared by all islands.
    private Texture2D CanopyRelief()
    {
        const int side=256;
        var relief=new float[side*side];
        var shade=new float[side*side];
        var rng=new System.Random(76211);
        float Roll()=>(float)rng.NextDouble();
        int At(int u,int v)=>(u&(side-1))+side*(v&(side-1));
        for(int i=0;i<640;i++)
        {
            float x=side*Roll(), z=side*Roll(), width=4+Roll()*7;
            float light=.2f+.72f*Roll();
            for(int j=0;j<10;j++)
            {
                float t=Sqrt(j*.1f), a=j*2.4f+i;
                float cx=x+t*width*Cos(a), cz=z+t*width*Sin(a);
                float r=width*(.36f+.34f*Roll());
                float h=(1-.52f*t*t)*(.63f+.37f*Roll());
                for(int v=CeilToInt(cz-r);v<=cz+r;v++)
                for(int u=CeilToInt(cx-r);u<=cx+r;u++)
                {
                    float dx=u-cx,dz=v-cz;
                    float value=h*(1-(dx*dx+dz*dz)/(r*r));
                    int k=At(u,v);
                    if(value<=relief[k]) continue;
                    relief[k]=value;
                    shade[k]=light;
                }
            }
        }
        var pixels=new Color32[side*side];
        for(int v=0;v<side;v++)
        for(int u=0;u<side;u++)
        {
            int k=At(u,v);
            pixels[k]=new Color(.5f+relief[At(u-1,v)]-relief[At(u+1,v)],
                .5f+relief[At(u,v-1)]-relief[At(u,v+1)],relief[k],shade[k]);
        }
        var map=Own(new Texture2D(side,side,TextureFormat.RGBA32,true,true) {
            name="Island canopy relief",filterMode=FilterMode.Trilinear,anisoLevel=4 });
        map.SetPixelData(pixels,0);
        map.Apply(true,true);
        return map;
    }

    // Two curved scenic strips behind low relief islands. Everything is fixed
    // in the world: the beach, coast road and summit see different overlaps.
    private IEnumerable<int> Archipelago()
    {
        var paint=Own(new Material(horizonShader));
        paint.SetTexture("_Canopy",CanopyRelief());
        paint.SetTexture("_RockRelief",rockRelief);
        yield return 0;
        var positions=new List<Vector3>();
        var layers=new List<Color32>();
        var triangles=new List<int>();
        void Add(Vector3 p, float layer, float cliff,float foliage=0)
        {
            positions.Add(p);
            layers.Add(new Color(layer,cliff,foliage,1));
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
            if(positions.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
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

        // Low wind-pruned crowns break up the skyline of the closest stacks.
        // Anchor each one to a surface vertex and bury the skirt in the slope.
        var wind=new System.Random(1732);
        float Scatter()=>(float)wind.NextDouble();
        void Crown(Vector3 root,float r)
        {
            int start=positions.Count;
            float angle=Scatter()*2*PI;
            float h=(.46f+.45f*Scatter())*r;
            Add(root+Up*h+East*(r*.22f),0,0,1);
            for(int row=0;row<3;row++)
            for(int i=0;i<6;i++)
            {
                var side=Radial(angle+i*PI/3+row*.42f);
                var offset=side*(r*(.75f+.35f*Scatter())*(row==1 ? 1 : .63f));
                float y=row==0 ? h*(.62f+.29f*Scatter()) : row==1 ? .11f*h : -r*.91f;
                Add(root+offset+Up*y,0,0,row==0 ? .93f : row==1 ? .68f : .16f);
            }
            for(int i=0;i<6;i++)
                Tri(triangles,start,start+1+(i+1)%6,start+1+i);
            Join(start+1,6);
            Join(start+7,6);
        }

        // Closed contours, with a submerged apron and a broken limestone
        // shelf. Even a view along the long axis still sees the full flank.
        void Peak(Vector3 centre,Vector3 along,float width,float height,float seed,bool skerry=false)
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
                    float radius=t*(1+.33f*spur+(.15f*crag+.065f*cut)*t*t);
                    float shelf=Clamp((skerry ? .37f : .13f)+.32f*crag+.21f*spur+.14f*cut,.04f,skerry ? .63f : .41f);
                    float ridge=PerlinNoise(seed+4*x*t,35+4*z*t)-.5f;
                    float crown=PerlinNoise(60+14*x*t,seed+14*z*t)-.5f;
                    // Confine angular variation to the outer cliffs. Across
                    // the upper slopes sample continuous 2D ridges so the
                    // limestone cuts cannot radiate all the way to the peak.
                    float plateau=skerry ? .37f : .13f;
                    float y=Lerp(1,plateau,Fade(0,1,t))+
                        (shelf-plateau)*Fade(.64f,1,t)+
                        (.19f*spur+.43f*ridge+.13f*crown)*Sin(PI*t);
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
            if(!skerry || width<20) return;
            for(int i=0;i<segments*6;i++)
            {
                var root=positions[top+1+i];
                if(Scatter()>.43f || root.y<5) continue;
                Crown(root,Min(4.3f,width*.082f)*(.46f+.59f*Scatter()));
            }
        }
        // The close stacks have their own stepped cliffs and wooded tops,
        // sharing the island material and the same submerged waterline.
        foreach (var (x,z,size) in new[]{(-864,515,33),(-904,471,16),(-993,-474,57),
            (941,-120,34),(895,-146,15),(1130,560,82),(170,-896,47),(-280,-1042,62)})
        {
            var p=new Vector3(x,0,z);
            var along=Radial(x*.57f);
            Peak(p,along,size*1.24f,size*.59f,Abs(x),true);
            Peak(p-along*size*.96f,along,size*.71f,size*.34f,Abs(z),true);
            Peak(p+along*size*1.26f,along,size*.47f,size*.17f,Abs(z)+7,true);
        }
        yield return 0;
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
