using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public sealed partial class AlpineEndlessRoad
{
    [Header("Alpine water and bridges")]
    public Material waterMaterial;
    public Material bridgeMaterial;
    private Material BridgeMaterial => bridgeMaterial ? bridgeMaterial : PropMaterial;
    private Vector2Int waterWindow;
    private int waterWindowRadius;
    // Scratch caches for ONE background band, reused rather than retained for
    // the endless map. Every queried coordinate lies on the same 4 m lattice.
    private readonly Dictionary<Vector2Int,float> backdropHeights=new Dictionary<Vector2Int,float>(32768);
    private readonly Dictionary<Vector2Int,Color> backdropColors=new Dictionary<Vector2Int,Color>(32768);
    private readonly Dictionary<Vector2Int,Vector3> backdropNormals=new Dictionary<Vector2Int,Vector3>(16384);

    private void PublishWaterWindow()
    {
        Vector3 p = driver && Application.isPlaying ? driver.Body.position : Vector3.zero;
        Vector2Int center = SceneryCenter(p);
        // Only hide the coarse backdrop under COMPLETE detailed rings. During
        // startup the outer detailed tiles have not been streamed in yet.
        for (int radius = sceneryRadius; radius >= 1; radius--)
            if (!MissingTile(center, radius, out _))
            {
                waterWindow = center;
                waterWindowRadius = radius;
                break;
            }
        Shader.SetGlobalVector("_AlpineWaterBounds", new Vector4(
            (float)((waterWindow.x-waterWindowRadius)*TileSize-originX),
            (float)((waterWindow.y-waterWindowRadius)*TileSize-originZ),
            (float)((waterWindow.x+waterWindowRadius+1)*TileSize-originX),
            (float)((waterWindow.y+waterWindowRadius+1)*TileSize-originZ)));
    }

    // A coarse continuation of the SAME continuous landscape. It is rendered
    // only outside the complete detailed window, never over the driving surface.
    private IEnumerator GroundBackdrop(int band, Transform parent)
    {
        streamingOperation="Backdrop cache reset";
        backdropHeights.Clear();backdropColors.Clear();backdropNormals.Clear();
        double zBase = band * 512.0;
        var bank = RentMesh(new Vector2(0,(float)zBase));
        var water = RentMesh(new Vector2(0,(float)zBase));
        try
        {
            // Outer edges lie beyond the camera range, not at the visible foot
            // of a mountain. Use coarser outer columns to keep the batch bounded.
            const int columns = 336, rows = 32;
            var heights = new float[columns + 3, rows + 3];
            for (int x = -1; x <= columns + 1; x++)
            {
                for (int z = -1; z <= rows + 1; z++)
                {
                    streamingOperation="Backdrop height field";
                    double wx = X(x), wz = zBase + z * 16;
                    heights[x+1,z+1] = DistantGroundHeight(wx,wz);
                    if((z&3)==3)yield return null;
                }
                yield return null;
            }
            for (int x = 0; x < columns; x++)
            {
                for (int z = 0; z < rows; z++)
                {
                    streamingOperation="Backdrop ground/water cell";
                    Vector3 a=Point(x,z),b=Point(x,z+1),c=Point(x+1,z+1),d=Point(x+1,z);
                    Color ca=BackdropColor(a.x,zBase+a.z),cb=BackdropColor(b.x,zBase+b.z);
                    Color cc=BackdropColor(c.x,zBase+c.z),cd=BackdropColor(d.x,zBase+d.z);
                    bool stitch=Mathf.Min(Mathf.Abs(a.x),Mathf.Abs(c.x))<=1024 &&
                        (Multiple128(a.x)||Multiple128(c.x)||z%8==0||(z+1)%8==0);
                    if(stitch)
                    {
                        // A streamed window always ends on a 128 m tile line.
                        // Its coarse neighbour needs the SAME 4 m edge vertices,
                        // not a clipped, differently-heighted floating panel.
                        Vector3 middle=(a+c)*.5f;
                        middle.y=DistantGroundHeight(middle.x,zBase+middle.z);
                        Vector3 mn=FieldNormal(middle);
                        Color mc=BackdropColor(middle.x,zBase+middle.z);
                        for(int edge=0;edge<4;edge++)
                        {
                            Vector3 from=edge==0?a:edge==1?b:edge==2?c:d;
                            Vector3 to=edge==0?b:edge==1?c:edge==2?d:a;
                            bool fine=edge==0?Multiple128(a.x):edge==1?(z+1)%8==0:
                                edge==2?Multiple128(c.x):z%8==0;
                            int pieces=fine?Mathf.RoundToInt(Vector2.Distance(new Vector2(from.x,from.z),new Vector2(to.x,to.z))/GroundGrid):1;
                            Vector3 previous=from;
                            for(int part=1;part<=pieces;part++)
                            {
                                streamingOperation="Backdrop stitched triangle";
                                Vector3 next=Vector3.Lerp(from,to,(float)part/pieces);
                                next.y=DistantGroundHeight(next.x,zBase+next.z);
                                bank.SmoothTriangle(middle,previous,next,mn,FieldNormal(previous),FieldNormal(next),
                                    mc,BackdropColor(previous.x,zBase+previous.z),BackdropColor(next.x,zBase+next.z));
                                if(waterMaterial)WaterTriangle(water,middle,previous,next,0,zBase,false,false);
                                previous=next;
                                yield return null;
                            }
                        }
                    }
                    else
                    {
                        bank.SmoothTriangle(a,b,c,Normal(x,z),Normal(x,z+1),Normal(x+1,z+1),ca,cb,cc);
                        bank.SmoothTriangle(a,c,d,Normal(x,z),Normal(x+1,z+1),Normal(x+1,z),ca,cc,cd);
                        if (waterMaterial)
                        {
                            WaterTriangle(water,a,b,c,0,zBase,false,false);
                            yield return null;
                            streamingOperation="Backdrop water triangle";
                            WaterTriangle(water,a,c,d,0,zBase,false,false);
                        }
                    }
                    yield return null;
                }
                yield return null;
            }
            foreach (var step in Steps(bank.BakeSteps("Distant Ground Continuation",parent,MeadowMaterial,false,false))) yield return step;
            foreach (var step in Steps(water.BakeSteps("Distant Water Continuation",parent,waterMaterial,false,false))) yield return step;
            streamingOperation="Backdrop renderer flags";
            SetFlag(parent.Find("Distant Ground Continuation"),"_Backdrop",1);
            SetFlag(parent.Find("Distant Ground Continuation"),"_ForestFloorData",UnifiedForestEnabled?1:0);
            SetFlag(parent.Find("Distant Water Continuation"),"_DistantWater",1);

            float X(int x) => x < 72 ? -3840 + x*32 : x <= 264 ? -1536 + (x-72)*16 : 1536 + (x-264)*32;
            Vector3 Point(int x,int z) => new Vector3(X(x),heights[x+1,z+1],z*16);
            Vector3 Normal(int x,int z) => new Vector3((heights[x,z+1]-heights[x+2,z+1])/(X(x+1)-X(x-1)),1,
                (heights[x+1,z]-heights[x+1,z+2])/32).normalized;
            bool Multiple128(float x)=>Mathf.Abs(x%128)<.001f;
            Vector3 FieldNormal(Vector3 p)
            {
                var key=BackdropKey(p.x,zBase+p.z);
                if(backdropNormals.TryGetValue(key,out var normal))return normal;
                normal=new Vector3(
                    DistantGroundHeight(p.x-GroundGrid,zBase+p.z)-DistantGroundHeight(p.x+GroundGrid,zBase+p.z),GroundGrid*2,
                    DistantGroundHeight(p.x,zBase+p.z-GroundGrid)-DistantGroundHeight(p.x,zBase+p.z+GroundGrid)).normalized;
                backdropNormals[key]=normal;
                return normal;
            }
        }
        finally { ReturnMesh(water);ReturnMesh(bank); }
    }

    private float DistantGroundHeight(double x,double z)
    {
        var key=BackdropKey(x,z);
        if(backdropHeights.TryGetValue(key,out float height))return height;
        // The restored original route is within +/-60 m, and grading ends 100 m
        // from it. Outside this envelope the stateless natural field is exact.
        if(System.Math.Abs(x)<192)height=GridHeight(key.x,key.y);
        else
        {
            var water=AlpineLandscape.SampleWater(x,z,seed);
            height=AlpineLandscape.CarveWater(AlpineLandscape.BaseHeight(x,z,seed),water);
        }
        backdropHeights[key]=height;
        return height;
    }

    private static Vector2Int BackdropKey(double x,double z)=>new Vector2Int(
        (int)System.Math.Round(x/GroundGrid),(int)System.Math.Round(z/GroundGrid));

    private Color BackdropColor(double x,double z)
    {
        var key=BackdropKey(x,z);
        if(backdropColors.TryGetValue(key,out var color))return color;
        color=MeadowColor(x,z);
        backdropColors[key]=color;
        return color;
    }

    private static void SetFlag(Transform target,string name,float value)
    {
        if (!target) return;
        if(target.TryGetComponent<MeshRenderer>(out var renderer))Apply(renderer);
        else foreach(var part in target.GetComponentsInChildren<MeshRenderer>(true))Apply(part);
        void Apply(MeshRenderer part)
        {
            var properties=new MaterialPropertyBlock();
            part.GetPropertyBlock(properties);
            properties.SetFloat(name,value);
            part.SetPropertyBlock(properties);
        }
    }

    private bool IsBridge(AlpineRoadPath.Sample a, AlpineRoadPath.Sample b)
    {
        // Cover the complete road/shoulder ribbon, including an oblique crossing.
        return a.bridge || b.bridge;
    }

    private readonly Vector3[] waterClip = new Vector3[4];
    private readonly float[] waterDistance = new float[3];
    private readonly Vector3[] waterSource = new Vector3[3];

    private void WaterTriangle(AlpineMesh mesh, Vector3 a, Vector3 b, Vector3 c, double wx, double wz,
        bool subdivide = true, bool detailed = true)
    {
        waterSource[0] = a; waterSource[1] = b; waterSource[2] = c;
        bool any = false;
        for (int i = 0; i < 3; i++)
        {
            var water = AlpineLandscape.SampleWater(wx + waterSource[i].x, wz + waterSource[i].z, seed);
            // Intersect the actual meadow triangle with the water plane.
            // A shape-only outline leaves tiny exposed wedges wherever the
            // coarse bed crosses the analytic shoreline between grid vertices.
            waterDistance[i] = Mathf.Max(water.shoreDistance - GroundGrid * 2,
                waterSource[i].y - water.level);
            if (waterDistance[i] <= 0) any = true;
        }
        if (!any) return;
        if (subdivide)
        {
            // Tessellate only wet triangles. Two-metre water vertices support
            // gentle waves without increasing the terrain/collider resolution.
            Vector3 ab = (a+b)*.5f, bc = (b+c)*.5f, ca = (c+a)*.5f;
            WaterTriangle(mesh,a,ab,ca,wx,wz,false,detailed); WaterTriangle(mesh,ab,b,bc,wx,wz,false,detailed);
            WaterTriangle(mesh,ca,bc,c,wx,wz,false,detailed); WaterTriangle(mesh,ab,bc,ca,wx,wz,false,detailed);
            return;
        }
        int count = 0;
        for (int i = 0, previous = 2; i < 3; previous = i++)
        {
            float d = waterDistance[i], pd = waterDistance[previous];
            if ((d <= 0) != (pd <= 0))
            {
                Vector3 from=waterSource[previous], to=waterSource[i];
                float fraction=pd/(pd-d);
                Vector3 edge=Vector3.Lerp(from,to,fraction);
                if(Mathf.Abs(Shore(edge))>.0001f)
                {
                    // River slope limits and curved shores need an actual root,
                    // not a linear interpolation of their endpoint distances.
                    float low=0,high=1;
                    for(int iteration=0;iteration<15;iteration++)
                    {
                        fraction=(low+high)*.5f;
                        edge=Vector3.Lerp(from,to,fraction);
                        if((Shore(edge)<=0)==(pd<=0)) low=fraction; else high=fraction;
                    }
                    edge=Vector3.Lerp(from,to,(low+high)*.5f);
                }
                waterClip[count++]=edge;
            }
            if (d <= 0) waterClip[count++] = waterSource[i];
        }
        for (int i = 0; i < count; i++)
            waterClip[i].y = AlpineLandscape.SampleWater(wx+waterClip[i].x,wz+waterClip[i].z,seed).level;
        for (int i = 1; i + 1 < count; i++)
        {
            if (!AlpineMesh.IsStableSurfaceTriangle(waterClip[0], waterClip[i], waterClip[i + 1])) continue;
            Color da=Depth(waterClip[0],out Vector2 ua),db=Depth(waterClip[i],out Vector2 ub),
                dc=Depth(waterClip[i+1],out Vector2 uc);
            mesh.SmoothTriangle(waterClip[0], waterClip[i], waterClip[i + 1], Vector3.up, Vector3.up, Vector3.up,da,db,dc);
            mesh.SetLastFlowUV(ua,ub,uc);
        }
        Color Depth(Vector3 p,out Vector2 streamUV)
        {
            var water = AlpineLandscape.SampleWater(wx + p.x, wz + p.z, seed);
            streamUV=water.streamUV;
            float bed;
            if (detailed) bed = TerrainMeshHeight(wx+p.x,wz+p.z);
            else
            {
                float area = Cross(b-a,c-a);
                float u = Cross(p-a,c-a)/area, v = Cross(b-a,p-a)/area;
                bed = a.y*(1-u-v)+b.y*u+c.y*v;
            }
            return new Color(Mathf.Clamp01((water.level - bed) / 8f),
                water.flow.x * .5f + .5f, water.flow.y * .5f + .5f, water.river ? 1 : 0);
        }
        float Shore(Vector3 p)
        {
            var water=AlpineLandscape.SampleWater(wx+p.x,wz+p.z,seed);
            return Mathf.Max(water.shoreDistance-GroundGrid*2,p.y-water.level);
        }
    }

    private void BridgeStructure(AlpineMesh mesh, Vector3 a, Vector3 b,
        AlpineRoadPath.Sample sa, AlpineRoadPath.Sample sb)
    {
        Vector3 direction = (b - a).normalized, right = Vector3.Lerp(sa.Right, sb.Right, .5f).normalized;
        float length = Vector3.Distance(a, b);
        Color timber = new Color(.39f, .26f, .15f);
        mesh.Box((a + b) * .5f + Vector3.up * (AsphaltHeight - .12f), right, direction,
            new Vector3((roadHalfWidth + ShoulderWidth) * 2, .18f, length + .012f), timber);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 p = (a + b) * .5f + right * (side * (roadHalfWidth + .30f));
            mesh.Box(p - Vector3.up * .20f, right, direction, new Vector3(.23f, .42f, length + .02f), timber);
            if ((int)(sa.distance / 3.7) != (int)(sb.distance / 3.7))
            {
                Vector3 post = a + sa.Right * (side * (roadHalfWidth + .30f));
                var water = AlpineLandscape.SampleWater(sa.position.x + originX, sa.position.z + originZ, seed);
                float bed = TerrainMeshHeight(sa.position.x + originX + sa.Right.x * side * (roadHalfWidth + .30f),
                    sa.position.z + originZ + sa.Right.z * side * (roadHalfWidth + .30f));
                float height = Mathf.Max(.5f, sa.position.y - Mathf.Min(bed, water.level - 2));
                mesh.Box(post - Vector3.up * height * .5f, sa.Right, sa.forward,
                    new Vector3(.32f, height, .32f), timber * .87f);
            }
        }
    }
}
