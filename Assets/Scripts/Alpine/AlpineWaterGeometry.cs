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
    private Vector4 DetailWindow => new Vector4(
        (float)((waterWindow.x-waterWindowRadius)*TileSize-originX),
        (float)((waterWindow.y-waterWindowRadius)*TileSize-originZ),
        (float)((waterWindow.x+waterWindowRadius+1)*TileSize-originX),
        (float)((waterWindow.y+waterWindowRadius+1)*TileSize-originZ));
    private Vector4 publishedWindow;
    private static readonly Vector4 TougeDetailWindow = new Vector4(-256, -128, 256, 768);
    // Scratch caches for ONE background band, reused rather than retained for
    // the endless map. Every queried coordinate lies on the same 4 m lattice.
    private readonly Dictionary<Vector2Int,float> backdropHeights=new Dictionary<Vector2Int,float>(32768);
    private readonly Dictionary<Vector2Int,Color> backdropColors=new Dictionary<Vector2Int,Color>(32768);
    private readonly Dictionary<Vector2Int,Vector3> backdropNormals=new Dictionary<Vector2Int,Vector3>(16384);

    private void PublishWaterWindow()
    {
        if (tougeDownhill)
        {
            Shader.SetGlobalVector("_AlpineWaterBounds", TougeDetailWindow);
            return;
        }
        Vector3 p = driver && Application.isPlaying ? driver.Body.position : Vector3.zero;
        Vector2Int center = SceneryCenter(p);
        // Only hide the coarse backdrop under COMPLETE detailed rings. During
        // startup the outer detailed tiles have not been streamed in yet.
        // MissingTile visits rings from the inside out. Everything before
        // the first gap is complete; no need to search those rings again.
        int radius = MissingTile(center, out var missing)
            ? Mathf.Max(Mathf.Abs(missing.x-center.x), Mathf.Abs(missing.y-center.y)) - 1
            : sceneryRadius;
        if (radius >= 1)
        {
            waterWindow = center;
            waterWindowRadius = radius;
        }
        Vector4 window = DetailWindow;
        if (window != publishedWindow)
        {
            foreach (var road in roads) road.UpdateVisibility(window);
            publishedWindow = window;
        }
        Shader.SetGlobalVector("_AlpineWaterBounds", window);
    }

    // A coarse continuation of the SAME continuous landscape. It is rendered
    // only outside the complete detailed window, never over the driving surface.
    private IEnumerator GroundBackdrop(int band, Transform parent)
    {
        streamingOperation="Backdrop cache reset";
        backdropHeights.Clear();backdropColors.Clear();backdropNormals.Clear();
        backdropWaterCells.Clear();mountainWaterCells.Clear();
        double zBase = band * 512.0;
        var bank = RentMesh(new Vector2(0,(float)zBase));
        var water = RentMesh(new Vector2(0,(float)zBase));
        try
        {
            // Keep distant dry land coarse, but resolve the riverbed and banks
            // on the same 4 m lattice as detailed ground.
            const int columns = 336, rows = 32;
            for (int x = 0; x < columns; x++)
            {
                for (int z = 0; z < rows; z++)
                {
                    streamingOperation="Backdrop ground/water cell";
                    float left = X(x), right = X(x + 1), back = z * 16;
                    // Touge never streams its detailed tiles out. Omit the hidden
                    // coarse land and lake, keeping the stitched perimeter cells.
                    if (tougeDownhill && left > TougeDetailWindow.x && right < TougeDetailWindow.z &&
                        zBase + back > TougeDetailWindow.y && zBase + back + 16 < TougeDetailWindow.w)
                        continue;
                    int width = Mathf.RoundToInt(right - left);
                    if (FineBackdropCell(left, zBase + back, width))
                    {
                        for (int dx = 0; dx < width; dx += (int)GroundGrid)
                            for (int dz = 0; dz < 16; dz += (int)GroundGrid)
                            {
                                Vector3 fa = Point(left + dx, back + dz), fb = Point(left + dx, back + dz + GroundGrid);
                                Vector3 fc = Point(left + dx + GroundGrid, back + dz + GroundGrid), fd = Point(left + dx + GroundGrid, back + dz);
                                Emit(fa, fb, fc); Emit(fa, fc, fd);
                                yield return null;
                            }
                        continue;
                    }
                    Vector3 a=Point(left,back),b=Point(left,back+16),c=Point(right,back+16),d=Point(right,back);
                    bool stitch = false;
                    for (int edge = 0; edge < 4; edge++)
                        if (BackdropEdgePieces(left, zBase + back, width, edge) > 1) stitch = true;
                    if(stitch)
                    {
                        // A streamed window always ends on a 128 m tile line.
                        // Its coarse neighbour needs the SAME 4 m edge vertices,
                        // not a clipped, differently-heighted floating panel.
                        Vector3 middle=(a+c)*.5f;
                        middle.y=DistantGroundHeight(middle.x,zBase+middle.z);
                        for(int edge=0;edge<4;edge++)
                        {
                            Vector3 from=edge==0?a:edge==1?b:edge==2?c:d;
                            Vector3 to=edge==0?b:edge==1?c:edge==2?d:a;
                            int pieces=BackdropEdgePieces(left,zBase+back,width,edge);
                            Vector3 previous=from;
                            for(int part=1;part<=pieces;part++)
                            {
                                streamingOperation="Backdrop stitched triangle";
                                Vector3 next=Vector3.Lerp(from,to,(float)part/pieces);
                                next.y=DistantGroundHeight(next.x,zBase+next.z);
                                Emit(middle,previous,next);
                                previous=next;
                                yield return null;
                            }
                        }
                    }
                    else
                    {
                        Emit(a,b,c); Emit(a,c,d);
                    }
                    yield return null;
                }
                yield return null;
            }
            foreach (var step in Steps(bank.BakeSteps("Distant Ground Continuation",parent,MeadowMaterial,false,false))) yield return step;
            foreach (var step in Steps(water.BakeSteps("Distant Water Continuation",parent,waterMaterial,false,false))) yield return step;
            streamingOperation="Backdrop renderer flags";
            SetFlag(parent.Find("Distant Ground Continuation"),"_Backdrop",1);
            SetFlag(parent.Find("Distant Ground Continuation"),"_ForestFloorData",tougeDownhill||UnifiedForestEnabled?1:0);
            SetFlag(parent.Find("Distant Water Continuation"),"_DistantWater",1);
            if (tougeDownhill)
                SetFlag(parent.Find("Distant Ground Continuation"), "_WoodlandBackdrop", 1);

            float X(int x) => x < 72 ? -3840 + x*32 : x <= 264 ? -1536 + (x-72)*16 : 1536 + (x-264)*32;
            Vector3 Point(float x,float z) => new Vector3(x,DistantGroundHeight(x,zBase+z),z);
            void Emit(Vector3 a,Vector3 b,Vector3 c)
            {
                bank.SmoothTriangle(a,b,c,FieldNormal(a),FieldNormal(b),FieldNormal(c),
                    BackdropColor(a.x,zBase+a.z),BackdropColor(b.x,zBase+b.z),BackdropColor(c.x,zBase+c.z));
                if(waterMaterial)WaterTriangle(water,a,b,c,0,zBase,
                    !tougeDownhill&&Mathf.Min(Mathf.Abs(a.x),Mathf.Min(Mathf.Abs(b.x),Mathf.Abs(c.x)))<=1024,false);
            }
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
        if(System.Math.Abs(x)<(tougeDownhill?300:192))height=GridHeight(key.x,key.y);
        else if (tougeDownhill) height = TougeGroundHeight(x, z);
        else
        {
            var water=LandscapeWater(x,z);
            height=AlpineLandscape.CarveWater(AlpineLandscape.BaseHeight(x,z,water),water);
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
        // Extra forest stands live on the ridge mesh above this continuation.
        // Where that ridge opens into the river valley there are no stands.
        // Avoid reconstructing a hidden ridge for every refined bed vertex.
        color=MeadowColor(x,z,false);
        if (tougeDownhill) color.b = TougeForestCoverage((float)x, (float)z) * .38f;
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
            var water = LandscapeWater(wx + waterSource[i].x, wz + waterSource[i].z);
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
            waterClip[i].y = LandscapeWater(wx+waterClip[i].x,wz+waterClip[i].z).level;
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
            var water = LandscapeWater(wx + p.x, wz + p.z);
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
            var water=LandscapeWater(wx+p.x,wz+p.z);
            return Mathf.Max(water.shoreDistance-GroundGrid*2,p.y-water.level);
        }
    }

    private void BridgeStructure(AlpineMesh mesh, Vector3 a, Vector3 b,
        AlpineRoadPath.Sample sa, AlpineRoadPath.Sample sb, bool capStart, bool capEnd)
    {
        Color timber = new Color(.39f, .26f, .15f);
        mesh.RibbonBox(a, b, sa.Right, sb.Right, roadHalfWidth + ShoulderWidth,
            AsphaltHeight - .21f, AsphaltHeight, timber, capStart, capEnd, false);
        for (int side = -1; side <= 1; side += 2)
        {
            float offset = side * (roadHalfWidth + .30f);
            mesh.RibbonBox(a + sa.Right * offset, b + sb.Right * offset, sa.Right, sb.Right,
                .115f, -.41f, .01f, timber, capStart, capEnd);
            if ((int)(sa.distance / 3.7) != (int)(sb.distance / 3.7))
            {
                Vector3 post = a + sa.Right * (side * (roadHalfWidth + .30f));
                var water = LandscapeWater(sa.position.x + originX, sa.position.z + originZ);
                float bed = TerrainMeshHeight(sa.position.x + originX + sa.Right.x * side * (roadHalfWidth + .30f),
                    sa.position.z + originZ + sa.Right.z * side * (roadHalfWidth + .30f));
                float height = Mathf.Max(.5f, sa.position.y - Mathf.Min(bed, water.level - 2));
                mesh.Box(post - Vector3.up * height * .5f, sa.Right, sa.forward,
                    new Vector3(.32f, height, .32f), timber * .87f, true, false);
            }
        }
    }
}
