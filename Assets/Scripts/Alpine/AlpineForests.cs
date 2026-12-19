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
    private bool UnifiedForestEnabled => !desertBiome&&!tougeDownhill&&forestMaterial&&hillForestDensity>0;
    private struct ForestShadow
    {
        public Vector2 center;
        public float along,across;
    }
    private readonly List<ForestShadow> forestShadows=new List<ForestShadow>(2048);
    private readonly Dictionary<Vector2Int,List<int>> forestShadowBins=new Dictionary<Vector2Int,List<int>>();
    private readonly Stack<List<int>> forestShadowBinPool=new Stack<List<int>>();
    private Vector2 forestShadowAxis;
    private float forestShadowSlope;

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
                if (tougeDownhill)
                {
                    runtimeForestMaterial.SetColor("_ForestShadow", new Color(.10f, .24f, .21f));
                    runtimeForestMaterial.SetColor("_ForestMid", new Color(.16f, .33f, .25f));
                    runtimeForestMaterial.SetColor("_ForestLight", new Color(.26f, .43f, .28f));
                    runtimeForestMaterial.SetFloat("_ForestPaletteStrength", .85f);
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
        PrepareForestSun();
        var root=new GameObject("Clustered Alpine Forest");
        root.transform.SetParent(parent,false);
        // World X/Z placement is relative to the owning streamed terrain root.
        root.transform.position=new Vector3((float)(wx-originX),0,(float)(wz-originZ));
        int cells=Mathf.CeilToInt(size/8f); // Dense overlapping crowns; submitted in <=500-instance draws.
        float spacing=size/(float)cells;
        var trees=new List<Matrix4x4>(cells*cells);
        // No raised canopy/depth shell: it produced the rejected solid-green
        // band above the real hills. Keep individual trees on the actual ground.
        for(int x=0;x<cells;x++)
            for(int z=0;z<cells;z++)
            {
                streamingOperation="Clustered forest placement";
                if((x&1)==0&&(z&1)==0)
                    for(int site=0;site<6;site++)
                    {
                        int gx=(int)(wx/16)+x/2,gz=(int)(wz/16)+z/2;
                        Vector2 point=ForestPoint(gx,gz,site,out uint hash);
                        if(KeepForestPoint(gx,gz,site,point,hash))
                        {
                            float px=x*spacing+point.x,pz=z*spacing+point.y;
                            if(ForestTree(px,pz,wx,wz,window,hash,height,out var tree))trees.Add(tree);
                        }
                        yield return null;
                    }
                yield return null;
            }
        if(trees.Count>0)
        {
            Bounds bounds=new Bounds(trees[0].GetColumn(3),Vector3.zero);
            foreach(var tree in trees)
            {
                Vector3 p=tree.GetColumn(3);
                bounds.Encapsulate(p-new Vector3(13,3,13));
                bounds.Encapsulate(p+new Vector3(13,tree.GetColumn(1).magnitude*1.15f+1,13));
            }
            root.AddComponent<AlpineForestPatch>().Initialize(trees,bounds,ForestMaterial,window);
        }
    }

    private bool ForestTree(float px,float pz,double wx,double wz,int window,uint hash,
        Func<float,float,float> height,out Matrix4x4 tree)
    {
        tree=default;
        uint traits=ForestHash(unchecked((int)hash),5723,seed^9137);
        double x=wx+px,z=wz+pz;
        // Only the distant ridge gets extra billboards. Open roadside meadows
        // retain their sparse original mesh trees, not another forest layer.
        if(Math.Abs(x-24)<RidgeWidths[2])return false;
        float ridge=MountainSurfaceHeight(x,z);
        if(float.IsNegativeInfinity(ridge)||ridge<=ForestBackdropHeight(x,z)+2)return false;
        float roadDistance=ForestRoadDistance(x,z);
        float stand=ForestCoverage(x,z,seed,0);
        float cover=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.65f,stand))*hillForestDensity*ForestEdge(x,z,roadDistance);
        if(roadDistance<=110||(traits&65535)/65535f>=cover)return false;
        float y=height(px,pz);
        if(window>0&&Math.Abs(x)>=650)y=Mathf.Max(y,MountainSurfaceHeight(x,z));
        var water=LandscapeWater(x,z);
        bool wet=water.shoreDistance<(water.river?8:24)&&y<water.level+6;
        bool reveal=Math.Abs(x)<150&&!water.river&&water.shoreDistance<24;
        if(wet||reveal)return false;
        float dx=height(px+4,pz)-height(px-4,pz),dz=height(px,pz+4)-height(px,pz-4);
        if(dx*dx+dz*dz>=240)return false;
        float age=Mathf.PerlinNoise((float)(x*.007)+seed%97,(float)(z*.007)+43);
        float h=Mathf.Lerp(8,13,age)+((traits>>16)&255)/255f*1.5f-.75f;
        if(((traits>>24)&7)==0)h*=.78f;
        int variant=((int)(age*3.99f)+(((traits>>24)&7)==1?1:0))%4;
        tree=Matrix4x4.TRS(new Vector3(px,y-.35f,pz),Quaternion.Euler(0,traits%360,0),
            new Vector3(h*(.78f+variant*.12f),h,h*(1.07f+((traits>>8)&255)/255f*.16f)));
        return true;
    }

    private void PrepareForestSun()
    {
        Vector3 light=RenderSettings.sun?RenderSettings.sun.transform.forward:new Vector3(.55f,-.8f,.25f);
        Vector2 horizontal=new Vector2(light.x,light.z);
        forestShadowSlope=horizontal.magnitude/Mathf.Max(.3f,-light.y);
        forestShadowAxis=horizontal.sqrMagnitude>.001f?horizontal.normalized:Vector2.up;
    }

    private float ForestCanopyShade(double x,double z)
    {
        float along=(float)x*forestShadowAxis.x+(float)z*forestShadowAxis.y;
        float across=-(float)x*forestShadowAxis.y+(float)z*forestShadowAxis.x;
        return .08f+Mathf.PerlinNoise(along*.045f+seed%83,across*.085f+71)*.12f;
    }

    private IEnumerator BakeForestShadowsSteps(AlpineMesh mesh,List<Matrix4x4> trees,double wx,double wz,int size,
        int window,Func<float,float,float> height)
    {
        if(mesh.VertexCount==0)yield break;
        foreach(var bin in forestShadowBins.Values){bin.Clear();forestShadowBinPool.Push(bin);}
        forestShadowBins.Clear();forestShadows.Clear();
        for(int i=0;i<trees.Count;i++)
        {
            AddShadow(trees[i]);if((i&31)==31)yield return null;
        }
        // Deterministic neighbour roots prevent a light seam at patch borders.
        // These are shade samples only, never extra tree draw instances.
        int cells=size/16;
        for(int x=-2;x<cells+2;x++)
            for(int z=-2;z<cells+2;z++)
            {
                if(x>=0&&x<cells&&z>=0&&z<cells)continue;
                for(int site=0;site<6;site++)
                {
                    int gx=(int)(wx/16)+x,gz=(int)(wz/16)+z;
                    Vector2 point=ForestPoint(gx,gz,site,out uint hash);
                    if(KeepForestPoint(gx,gz,site,point,hash)&&
                        ForestTree(x*16+point.x,z*16+point.y,wx,wz,window,hash,height,out var tree))AddShadow(tree);
                    yield return null;
                }
            }
        foreach(var step in Steps(mesh.BakeBlueChannelSteps(Sample)))yield return step;

        void AddShadow(Matrix4x4 tree)
        {
            Vector3 root=tree.GetColumn(3);
            float length=Mathf.Clamp((tree.m11-5.5f)*forestShadowSlope,2,26);
            var shadow=new ForestShadow {
                center=new Vector2(root.x,root.z)+forestShadowAxis*(length*.45f),
                along=length*.55f+1,across=tree.GetColumn(2).magnitude*.19f
            };
            int index=forestShadows.Count;forestShadows.Add(shadow);
            float radius=Mathf.Max(shadow.along,shadow.across);
            int x0=Mathf.FloorToInt((shadow.center.x-radius)/32),x1=Mathf.FloorToInt((shadow.center.x+radius)/32);
            int z0=Mathf.FloorToInt((shadow.center.y-radius)/32),z1=Mathf.FloorToInt((shadow.center.y+radius)/32);
            for(int x=x0;x<=x1;x++)
                for(int z=z0;z<=z1;z++)
                {
                    var key=new Vector2Int(x,z);
                    if(!forestShadowBins.TryGetValue(key,out var bin))
                    {
                        bin=forestShadowBinPool.Count>0?forestShadowBinPool.Pop():new List<int>(48);
                        forestShadowBins.Add(key,bin);
                    }
                    bin.Add(index);
                }
        }
        float Sample(Vector3 p)
        {
            float shade=ForestCanopyShade(wx+p.x,wz+p.z);
            if(!forestShadowBins.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x/32),Mathf.FloorToInt(p.z/32)),out var bin))return shade;
            foreach(int index in bin)
            {
                var shadow=forestShadows[index];
                Vector2 delta=new Vector2(p.x,p.z)-shadow.center;
                float along=Vector2.Dot(delta,forestShadowAxis)/shadow.along;
                float taper=1-Mathf.Clamp01(along*.5f+.5f)*.65f;
                float across=(-delta.x*forestShadowAxis.y+delta.y*forestShadowAxis.x)/(shadow.across*taper);
                float radius=along*along+across*across;
                if(radius>=1)continue;
                float stamp=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,1,radius)))*.28f;
                shade=Mathf.Max(shade,.08f+stamp);
            }
            return shade;
        }
    }

    private static uint ForestHash(int x,int z,int forestSeed)
    {
        unchecked
        {
            uint h=(uint)(x*73856093^z*19349663^forestSeed);
            h^=h>>16;h*=0x7feb352d;h^=h>>15;h*=0x846ca68b;return h^(h>>16);
        }
    }

    private Vector2 ForestPoint(int x,int z,int site,out uint hash)
    {
        hash=ForestHash(unchecked(x*7+site*31),unchecked(z*11+site*17),seed);
        return new Vector2(.1f+(hash&65535)/65535f*15.8f,.1f+(hash>>16)/65535f*15.8f);
    }

    private bool KeepForestPoint(int x,int z,int site,Vector2 point,uint priority)
    {
        // Coherent crown groups, not equally spaced stems everywhere. The
        // continuous lower canopy closes their inter-crown gaps at distance.
        float grove=Mathf.PerlinNoise((x*16+point.x)*.023f+seed%113,(z*16+point.y)*.023f+37);
        float spacing=Mathf.Lerp(2.6f,4f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,.7f,grove)));
        priority=ForestHash(unchecked((int)priority),1933,seed^751);
        for(int dx=-1;dx<=1;dx++)
            for(int dz=-1;dz<=1;dz++)
                for(int other=0;other<6;other++)
                {
                    if(dx==0&&dz==0&&other==site)continue;
                    Vector2 neighbour=ForestPoint(x+dx,z+dz,other,out uint rank);
                    rank=ForestHash(unchecked((int)rank),1933,seed^751);
                    if(rank>=priority)continue;
                    neighbour+=new Vector2(dx*16,dz*16);
                    if((neighbour-point).sqrMagnitude<spacing*spacing)return false;
                }
        return true;
    }

    private float ForestRoadDistance(double x,double z)
    {
        if(Math.Abs(x)>260)return 1000;
        if(path!=null&&path.Samples.Count>0&&
            (z<path.Samples[0].position.z+originZ-200||
             z>path.Samples[path.Samples.Count-1].position.z+originZ+200))return 1000;
        Nearest(new Vector3((float)(x-originX),0,(float)(z-originZ)),out float distance,out _,false);
        return distance;
    }

    private float ForestEdge(double x,double z,float roadDistance)
    {
        float scallop=Mathf.PerlinNoise((float)(x*.011)+seed%97,(float)(z*.011)+79);
        return Mathf.SmoothStep(0,1,Mathf.InverseLerp(110,150+scallop*36,roadDistance));
    }

    private float ForestFloorOcclusion(double x,double z)
    {
        if(Math.Abs(x-24)<RidgeWidths[2])return 0;
        return ForestFloorOcclusion(x,z,MountainSurfaceHeight(x,z));
    }

    private float ForestFloorOcclusion(double x,double z,float surfaceHeight)
    {
        if(Math.Abs(x-24)<RidgeWidths[2]||surfaceHeight<=ForestBackdropHeight(x,z)+2)return 0;
        float dapple=Mathf.PerlinNoise((float)(x*.075)+seed%89,(float)(z*.075)+51);
        return ForestEdge(x,z,ForestRoadDistance(x,z))*ForestCoverage(x,z,seed,0)*
            hillForestDensity*(.24f+dapple*.22f);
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
                var water=LandscapeWater(cx,zBase+cz);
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
        for(int layer=0;layer<RidgeLayerCount;layer++)
        {
            float across=((float)x-24)*side;
            if(across<RidgeWidths[0]||across>RidgeWidths[RidgeCrossSegments])continue;
            int ix=0;
            while(ix+1<RidgeCrossSegments&&across>RidgeWidths[ix+1])ix++;
            float u=Mathf.InverseLerp(RidgeWidths[ix],RidgeWidths[ix+1],across);
            float height=MountainPatchHeight(layer,ix,iz,u,v,side,zBase);
            highest=Mathf.Max(highest,height);
        }
        return highest;
    }

    private void ForestCanopyTile(AlpineMesh mesh,float x0,float z0,float x1,float z1,
        Func<float,float,float> height,double wx,double wz,int skirts)
    {
        uint hash=ForestHash((int)Math.Round((wx+(x0+x1)*.5)*4),(int)Math.Round((wz+(z0+z1)*.5)*4),seed);
        float stand=Mathf.PerlinNoise((float)((wx+(x0+x1)*.5)*.007)+seed%97,
            (float)((wz+(z0+z1)*.5)*.007)+43);
        Color color=Color.Lerp(new Color(.40f,.51f,.29f),new Color(.46f,.55f,.31f),stand);
        Vector3 a=Corner(x0,z0),b=Corner(x0,z1),c=Corner(x1,z1),d=Corner(x1,z0);
        float tx=Mathf.Lerp(x0,x1,.32f+((hash>>8)&255)/255f*.36f);
        float tz=Mathf.Lerp(z0,z1,.32f+((hash>>16)&255)/255f*.36f);
        Vector3 top=new Vector3(tx,height(tx,tz)+CrownHeight(tx,tz)+.4f,tz);
        Face(a,b,top,color);Face(b,c,top,color);
        Face(c,d,top,color);Face(d,a,top,color);
        for(int side=0;side<4;side++)
        {
            if((skirts&(1<<side))==0)continue;
            Vector3 p=side==0?a:side==1?b:side==2?c:d;
            Vector3 q=side==0?b:side==1?c:side==2?d:a;
            Vector3 lowP=p,lowQ=q;
            lowP.y=height(p.x,p.z)-.25f;lowQ.y=height(q.x,q.z)-.25f;
            Face(lowQ,q,p,color*.9f);Face(lowQ,p,lowP,color*.9f);
        }
        void Face(Vector3 p,Vector3 q,Vector3 r,Color pigment)
        {
            Color Payload(Vector3 v)
            {
                Color value=pigment;
                value.b=ForestCanopyShade(wx+v.x,wz+v.z);
                value.a=v.y-height(v.x,v.z)+.4f;
                return value;
            }
            Vector3 normal=Vector3.Cross(q-p,r-p).normalized;
            mesh.SmoothTriangle(p,q,r,normal,normal,normal,Payload(p),Payload(q),Payload(r));
        }
        Vector3 Corner(float x,float z)
        {
            return new Vector3(x,height(x,z)+CrownHeight(x,z),z);
        }
        float CrownHeight(float x,float z)
        {
            double lx=wx+x,lz=wz+z;
            float age=Mathf.PerlinNoise((float)(lx*.007)+seed%97,(float)(lz*.007)+43);
            float crown=Mathf.PerlinNoise((float)(lx*.055)+seed%53,(float)(lz*.055)+29);
            float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.9f,ForestEdge(lx,lz,ForestRoadDistance(lx,lz))));
            // Low connected crown cover under the individual silhouettes,
            // not one raised pyramidal mound for each coarse terrain cell.
            return Mathf.Lerp(4.5f,7,age)*(.94f+crown*.12f)*edge;
        }
    }

    // Reconstruct the actual coarse terrain triangles, including its 4 m fan
    // stitches. Trees sit on the rendered hills, not on an unrelated heightfield.
    private float ForestBackdropHeight(double x,double z)
    {
        int step=BackdropStep(x);
        double bx=Math.Floor(x/step)*step,bz=Math.Floor(z/16)*16;
        var p=new Vector2((float)(x-bx),(float)(z-bz));
        if(FineBackdropCell(bx,bz,step))
        {
            bx=Math.Floor(x/GroundGrid)*GroundGrid;bz=Math.Floor(z/GroundGrid)*GroundGrid;
            p=new Vector2((float)(x-bx),(float)(z-bz));
            Vector3 fa=P(bx,bz),fb=P(bx,bz+GroundGrid),fc=P(bx+GroundGrid,bz+GroundGrid),fd=P(bx+GroundGrid,bz);
            return (z-bz)>=(x-bx)?H(fa,fb,fc):H(fa,fc,fd);
        }
        Vector3 a=P(bx,bz),b=P(bx,bz+16),c=P(bx+step,bz+16),d=P(bx+step,bz);
        bool stitch=false;
        for(int edge=0;edge<4;edge++)if(BackdropEdgePieces(bx,bz,step,edge)>1)stitch=true;
        if(!stitch)return p.y/16>=p.x/step?H(a,b,c):H(a,c,d);
        Vector3 middle=P(bx+step*.5,bz+8);
        for(int edge=0;edge<4;edge++)
        {
            Vector3 from=edge==0?a:edge==1?b:edge==2?c:d;
            Vector3 to=edge==0?b:edge==1?c:edge==2?d:a;
            int pieces=BackdropEdgePieces(bx,bz,step,edge);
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
