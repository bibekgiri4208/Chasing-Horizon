using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    [Header("Clustered hill forests")]
    public Material forestMaterial;
    [Range(0,1)] public float hillForestDensity=.94f;
    private Material runtimeForestMaterial;
    private readonly Dictionary<(double,double),float> forestGroundHeights=new Dictionary<(double,double),float>(32768);
    private bool UnifiedForestEnabled => forestMaterial&&hillForestDensity>0;

    private Material ForestMaterial
    {
        get
        {
            if(!runtimeForestMaterial&&forestMaterial)
            {
                runtimeForestMaterial=new Material(forestMaterial) {
                    name="Alpine instanced forest (scene local)",enableInstancing=true,
                    hideFlags=HideFlags.HideAndDontSave
                };
                if(FoliageMaterial)
                {
                    runtimeForestMaterial.SetColor("_ForestShadow",FoliageMaterial.GetColor("_FoliageShadow"));
                    runtimeForestMaterial.SetColor("_ForestMid",FoliageMaterial.GetColor("_FoliageMid"));
                    runtimeForestMaterial.SetColor("_ForestLight",FoliageMaterial.GetColor("_FoliageLight"));
                }
            }
            return runtimeForestMaterial;
        }
    }

    // Broad warped groves, smaller openings, an irregular altitude tree line.
    // Uses logical coordinates, so neighbouring bands and rebases agree.
    public static float ForestCoverage(double x,double z,int forestSeed,float height)
    {
        float sx=(float)(x*.0028),sz=(float)(z*.0028);
        float offset=forestSeed%997;
        float warp=Mathf.PerlinNoise(sx*.47f+offset,sz*.47f+31)-.5f;
        float broad=Mathf.PerlinNoise(sx+warp*.9f+offset,sz-warp*.7f+67);
        float opening=Mathf.PerlinNoise(sx*3.7f+109,sz*3.7f+offset);
        float grove=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.20f,.48f,broad+(opening-.5f)*.15f));
        float clearing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,.82f,opening));
        float coverage=Mathf.Lerp(.65f,1,grove)*(1-clearing*.35f);
        return Math.Abs(x)>=650?Mathf.Max(.94f,coverage):coverage;
    }

    private IEnumerator BuildForestPatchSteps(Transform parent,double wx,double wz,int size,int window,
        Func<float,float,float> height)
    {
        if(!ForestMaterial||hillForestDensity<=0)yield break;
        var root=new GameObject("Clustered Alpine Forest");
        root.transform.SetParent(parent,false);
        // World X/Z placement is relative to the owning streamed terrain root.
        root.transform.position=new Vector3((float)(wx-originX),0,(float)(wz-originZ));
        int cells=Mathf.CeilToInt(size/8f); // Dense overlapping crowns; submitted in <=500-instance draws.
        float spacing=size/(float)cells;
        var trees=new List<Matrix4x4>(cells*cells);
        var canopy=RentMesh();
        try
        {
            bool[,] occupied=null;
            if(wx<650&&wx+size>-650)
            {
                occupied=new bool[cells+2,cells+2];
                for(int x=-1;x<=cells;x++)
                    for(int z=-1;z<=cells;z++)
                    {
                        double gx=wx+(x+.5f)*spacing,gz=wz+(z+.5f)*spacing;
                        occupied[x+1,z+1]=Math.Abs(gx)<650&&
                            ForestCoverage(gx,gz,seed,0)*hillForestDensity>.35f&&
                            ForestRoadDistance(gx,gz)>roadHalfWidth+9&&
                            AlpineLandscape.SampleWater(gx,gz,seed).shoreDistance>28;
                        yield return null;
                    }
            }
            for(int x=0;x<cells;x++)
                for(int z=0;z<cells;z++)
                {
                    streamingOperation="Clustered forest placement";
                    uint hash=ForestHash((int)Math.Round(wx/spacing)+x,(int)Math.Round(wz/spacing)+z,seed);
                    float px=(x+.15f+(hash&255)/255f*.7f)*spacing;
                    float pz=(z+.15f+((hash>>8)&255)/255f*.7f)*spacing;
                    double logicalX=wx+px,logicalZ=wz+pz;
                    float y=height(px,pz);
                    if(window>0&&Math.Abs(logicalX)>=650)y=Mathf.Max(y,MountainSurfaceHeight(logicalX,logicalZ));
                    float coverage=ForestCoverage(logicalX,logicalZ,seed,y)*hillForestDensity;
                    float roadDistance=ForestRoadDistance(logicalX,logicalZ);
                    if(((hash>>16)&65535)/65535f<coverage)
                    {
                        var water=AlpineLandscape.SampleWater(logicalX,logicalZ,seed);
                        float dx=height(px+4,pz)-height(px-4,pz);
                        float dz=height(px,pz+4)-height(px,pz-4);
                        bool wet=water.shoreDistance<(water.river?8:24)&&y<water.level+6;
                        bool lakeReveal=Math.Abs(logicalX)<150&&!water.river&&water.shoreDistance<24;
                        if(!wet&&!lakeReveal&&dx*dx+dz*dz<240&&roadDistance>roadHalfWidth+4.5f)
                        {
                            float h=Mathf.Lerp(7,13,Mathf.InverseLerp(8,100,roadDistance))+((hash>>5)&255)/255f*5;
                            trees.Add(Matrix4x4.TRS(new Vector3(px,y-.35f,pz),
                                Quaternion.Euler(0,hash%360,0),new Vector3(h*(.85f+(hash&15)*.02f),h,h)));
                        }
                    }
                    // Adjacent crown tiles share their base vertices. There are
                    // no isolated hexagonal mounds or per-cell exposed skirts.
                    if(occupied!=null&&occupied[x+1,z+1])
                    {
                        int skirts=(!occupied[x,z+1]?1:0)|(!occupied[x+1,z+2]?2:0)|
                            (!occupied[x+2,z+1]?4:0)|(!occupied[x+1,z]?8:0);
                        ForestCanopyTile(canopy,x*spacing,z*spacing,(x+1)*spacing,(z+1)*spacing,
                            height,wx,wz,skirts);
                    }
                    yield return null;
                }
            foreach(var step in Steps(canopy.BakeSteps("Distant Forest Canopy",root.transform,ForestMaterial,false,false,
                maximumUploadVertices:12288)))yield return step;
            var filters=root.GetComponentsInChildren<MeshFilter>(true);
            var canopyMeshes=new Mesh[filters.Length];
            for(int part=0;part<filters.Length;part++)
            {
                canopyMeshes[part]=filters[part].sharedMesh;
                filters[part].GetComponent<MeshRenderer>().enabled=false; // Draw only the visible LOD.
            }
            if(trees.Count>0||canopyMeshes.Length>0)
            {
                Bounds bounds=canopyMeshes.Length>0?canopyMeshes[0].bounds:new Bounds(trees[0].GetColumn(3),Vector3.zero);
                foreach(var part in canopyMeshes)bounds.Encapsulate(part.bounds);
                foreach(var tree in trees)
                {
                    Vector3 p=tree.GetColumn(3);
                    bounds.Encapsulate(p-new Vector3(6,1,6));
                    bounds.Encapsulate(p+new Vector3(6,tree.GetColumn(1).magnitude*1.06f+1,6));
                }
                root.AddComponent<AlpineForestPatch>().Initialize(trees,bounds,ForestMaterial,window,canopyMeshes);
            }
        }
        finally { ReturnMesh(canopy); }
    }

    private static uint ForestHash(int x,int z,int forestSeed)
    {
        unchecked
        {
            uint h=(uint)(x*73856093^z*19349663^forestSeed);
            h^=h>>16;h*=0x7feb352d;h^=h>>15;h*=0x846ca68b;return h^(h>>16);
        }
    }

    private float ForestRoadDistance(double x,double z)
    {
        if(Math.Abs(x)>150)return 1000;
        Nearest(new Vector3((float)(x-originX),0,(float)(z-originZ)),out float distance,out _,false);
        return distance;
    }

    private void MountainForestCanopy(AlpineMesh mesh,Vector3 a,Vector3 b,Vector3 c,Vector3 d,double zBase,int layer)
    {
        float limit=layer<2?1290+layer*640:3330;
        float left=Mathf.Max(Mathf.Min(a.x,d.x),a.x<0?-limit:650+layer*640);
        float right=Mathf.Min(Mathf.Max(a.x,d.x),a.x<0?-(650+layer*640):limit);
        float width=right-left,depth=c.z-a.z;
        if(width<=.01f)return; // One owner per mountain region, never layered canopies.
        int columns=Mathf.CeilToInt(width/24),rows=Mathf.CeilToInt(depth/24);
        for(int x=0;x<columns;x++)
            for(int z=0;z<rows;z++)
            {
                float x0=Mathf.Lerp(left,right,x/(float)columns),x1=Mathf.Lerp(left,right,(x+1f)/columns);
                float z0=Mathf.Lerp(a.z,b.z,z/(float)rows),z1=Mathf.Lerp(a.z,b.z,(z+1f)/rows);
                float cx=(x0+x1)*.5f,cz=(z0+z1)*.5f;
                var water=AlpineLandscape.SampleWater(cx,zBase+cz,seed);
                if(water.shoreDistance<12&&Height(cx,cz)<water.level+5)continue;
                int skirts=0;
                float ownLeft=a.x<0?-limit:650+layer*640,ownRight=a.x<0?-(650+layer*640):limit;
                if(Mathf.Abs(x0-ownLeft)<.01f)skirts|=1;
                if(Mathf.Abs(x1-ownRight)<.01f)skirts|=4;
                if(Mathf.Abs(z0)<.01f)skirts|=8;
                if(Mathf.Abs(z1-512)<.01f)skirts|=2;
                ForestCanopyTile(mesh,Mathf.Min(x0,x1),z0,Mathf.Max(x0,x1),z1,Height,0,zBase,skirts);
            }
        float Height(float x,float z)
        {
            return ForestGroundHeight(x,zBase+z);
        }
    }

    private float ForestGroundHeight(double x,double z)
    {
        if(Math.Abs(x)<650)return ForestBackdropHeight(x,z);
        if(forestGroundHeights.TryGetValue((x,z),out float height))return height;
        height=Mathf.Max(ForestBackdropHeight(x,z),MountainSurfaceHeight(x,z));
        forestGroundHeights[(x,z)]=height;
        return height;
    }

    private float MountainSurfaceHeight(double x,double z)
    {
        double zBase=Math.Floor(z/512)*512;
        float along=(float)((z-zBase)/32),side=x<0?-1:1;
        int iz=Mathf.Clamp(Mathf.FloorToInt(along),0,RidgeAlongSegments-1);
        float v=along-iz,highest=float.NegativeInfinity;
        for(int layer=0;layer<3;layer++)
        {
            float across=((float)Math.Abs(x)-(650+layer*640))/(1000+layer*200)*RidgeCrossSegments;
            if(across<0||across>RidgeCrossSegments)continue;
            int ix=Mathf.Clamp(Mathf.FloorToInt(across),0,RidgeCrossSegments-1);
            float u=across-ix;
            float a=MountainPoint(layer,ix,iz,side,zBase).y,b=MountainPoint(layer,ix,iz+1,side,zBase).y;
            float c=MountainPoint(layer,ix+1,iz+1,side,zBase).y,d=MountainPoint(layer,ix+1,iz,side,zBase).y;
            float height=(ix+iz)%2==0?(v>=u?a*(1-v)+b*(v-u)+c*u:a*(1-u)+c*v+d*(u-v)):
                (u+v<=1?a*(1-u-v)+b*v+d*u:b*(1-u)+c*(u+v-1)+d*(1-v));
            highest=Mathf.Max(highest,height);
        }
        return highest;
    }

    private void ForestCanopyTile(AlpineMesh mesh,float x0,float z0,float x1,float z1,
        Func<float,float,float> height,double wx,double wz,int skirts)
    {
        uint hash=ForestHash((int)Math.Round((wx+(x0+x1)*.5)*4),(int)Math.Round((wz+(z0+z1)*.5)*4),seed);
        Color color=Color.Lerp(new Color(.40f,.51f,.29f),new Color(.46f,.55f,.31f),(hash&255)/255f);
        Vector3 a=Corner(x0,z0),b=Corner(x0,z1),c=Corner(x1,z1),d=Corner(x1,z0);
        float tx=Mathf.Lerp(x0,x1,.32f+((hash>>8)&255)/255f*.36f);
        float tz=Mathf.Lerp(z0,z1,.32f+((hash>>16)&255)/255f*.36f);
        Vector3 top=new Vector3(tx,height(tx,tz)+8+((hash>>24)&255)/255f*4,tz);
        mesh.Triangle(a,b,top,color);mesh.Triangle(b,c,top,color);
        mesh.Triangle(c,d,top,color);mesh.Triangle(d,a,top,color);
        for(int side=0;side<4;side++)
        {
            if((skirts&(1<<side))==0)continue;
            Vector3 p=side==0?a:side==1?b:side==2?c:d;
            Vector3 q=side==0?b:side==1?c:side==2?d:a;
            Vector3 lowP=p,lowQ=q;
            lowP.y=height(p.x,p.z)-.25f;lowQ.y=height(q.x,q.z)-.25f;
            mesh.Quad(lowQ,q,p,lowP,color*.9f);
        }
        Vector3 Corner(float x,float z)
        {
            uint corner=ForestHash((int)Math.Round((wx+x)*4),(int)Math.Round((wz+z)*4),seed);
            return new Vector3(x,height(x,z)+2.5f+(corner&255)/255f*.7f,z);
        }
    }

    // Reconstruct the actual coarse terrain triangles, including its 4 m fan
    // stitches. Trees sit on the rendered hills, not on an unrelated heightfield.
    private float ForestBackdropHeight(double x,double z)
    {
        int step=Math.Abs(x)<1536?16:32;
        double bx=Math.Floor(x/step)*step,bz=Math.Floor(z/16)*16;
        Vector3 a=P(bx,bz),b=P(bx,bz+16),c=P(bx+step,bz+16),d=P(bx+step,bz);
        var p=new Vector2((float)(x-bx),(float)(z-bz));
        bool stitch=Math.Min(Math.Abs(bx),Math.Abs(bx+step))<=1024&&
            (bx%128==0||(bx+step)%128==0||bz%128==0||(bz+16)%128==0);
        if(!stitch)return p.y/16>=p.x/step?H(a,b,c):H(a,c,d);
        Vector3 middle=P(bx+step*.5,bz+8);
        for(int edge=0;edge<4;edge++)
        {
            Vector3 from=edge==0?a:edge==1?b:edge==2?c:d;
            Vector3 to=edge==0?b:edge==1?c:edge==2?d:a;
            bool fine=edge==0?bx%128==0:edge==1?(bz+16)%128==0:
                edge==2?(bx+step)%128==0:bz%128==0;
            int pieces=fine?Mathf.RoundToInt(Vector3.Distance(new Vector3(from.x,0,from.z),new Vector3(to.x,0,to.z))/GroundGrid):1;
            Vector3 previous=from;
            for(int part=1;part<=pieces;part++)
            {
                Vector3 next=Vector3.Lerp(from,to,(float)part/pieces);
                next.y=DistantGroundHeight(bx+next.x,bz+next.z);
                if(Contains(middle,previous,next))return H(middle,previous,next);
                previous=next;
            }
        }
        return H(a,b,c);
        Vector3 P(double px,double pz)=>new Vector3((float)(px-bx),DistantGroundHeight(px,pz),(float)(pz-bz));
        float Cross(Vector2 u,Vector2 v)=>u.x*v.y-u.y*v.x;
        Vector2 XZ(Vector3 v)=>new Vector2(v.x,v.z);
        bool Contains(Vector3 u,Vector3 v,Vector3 w)
        {
            float area=Cross(XZ(v-u),XZ(w-u));
            float s=Cross(p-XZ(u),XZ(w-u))/area,t=Cross(XZ(v-u),p-XZ(u))/area;
            return s>=-.0001f&&t>=-.0001f&&s+t<=1.0001f;
        }
        float H(Vector3 u,Vector3 v,Vector3 w)
        {
            float area=Cross(XZ(v-u),XZ(w-u));
            float s=Cross(p-XZ(u),XZ(w-u))/area,t=Cross(XZ(v-u),p-XZ(u))/area;
            return u.y*(1-s-t)+v.y*s+w.y*t;
        }
    }
}
