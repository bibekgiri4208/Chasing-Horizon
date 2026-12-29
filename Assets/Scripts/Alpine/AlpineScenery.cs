using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private const int TerrainResolution = (int)(TileSize / GroundGrid);
    private readonly float[,] tileHeights = new float[TerrainResolution + 1, TerrainResolution + 1];
    private readonly Vector3[,] tileNormals = new Vector3[TerrainResolution + 1, TerrainResolution + 1];
    private readonly Color[,] tileColors = new Color[TerrainResolution + 1, TerrainResolution + 1];
    private readonly List<Vector2Int> retiredTiles = new List<Vector2Int>();
    private readonly List<int> retiredRidges = new List<int>();
    private static readonly float[] RidgeWidths={190,260,335,420,510,610,740,900,1120,1390,1770};
    private static readonly float[] RidgeLevels={-20,12,45,100,190,310,400,370,260,190,70};
    private const int RidgeCrossSegments = 10, RidgeAlongSegments = 16, RidgeLayerCount = 1;
    private const int RidgeBehind = 8, RidgeAhead = 8;

    private void UpdateScenery(Vector3 focus, int budget)
    {
        var center = new Vector2Int((int)Math.Floor((focus.x + originX) / TileSize),
            (int)Math.Floor((focus.z + originZ) / TileSize));
        var retired = retiredTiles;
        retired.Clear();
        foreach (var item in tiles)
            if (Mathf.Abs(item.Key.x - center.x) > sceneryRadius + 1 ||
                Mathf.Abs(item.Key.y - center.y) > sceneryRadius + 1) retired.Add(item.Key);
        foreach (var key in retired) { AlpineMesh.Release(tiles[key]); tiles.Remove(key); }

        // Nearest rings first. A bounded number of new tiles is built per frame.
        for (int ring = 0; ring <= sceneryRadius && budget > 0; ring++)
            for (int x = -ring; x <= ring && budget > 0; x++)
                for (int z = -ring; z <= ring && budget > 0; z++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                    var key = center + new Vector2Int(x, z);
                    if (tiles.ContainsKey(key)) continue;
                    tiles.Add(key, BuildMeadow(key));
                    budget--;
                }

        int band = (int)Math.Floor((focus.z + originZ) / 512);
        var oldRidges = retiredRidges;
        oldRidges.Clear();
        foreach (var item in ridges)
            if (item.Key < band - RidgeBehind - 1 || item.Key > band + RidgeAhead + 1) oldRidges.Add(item.Key);
        foreach (int key in oldRidges) { AlpineMesh.Release(ridges[key]); ridges.Remove(key); forestRidges.Remove(key); }
        for (int i = band - RidgeBehind; i <= band + RidgeAhead; i++)
            if (!ridges.ContainsKey(i)) ridges.Add(i, BuildRidge(i));
        PruneGradingCache(center);
    }

    private float GroundHeight(double x, double z, out float roadDistance)
    {
        Vector3 local = new Vector3((float)(x - originX), 0f, (float)(z - originZ));
        int near = Nearest(local, out roadDistance, out Vector3 closest, false);
        float verge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(roadHalfWidth + 4.5f, 26f, roadDistance));
        Vector3 delta = local - closest;
        var nearestA=path.Samples[near];
        var nearestB=path.Samples[Mathf.Min(near+1,path.Samples.Count-1)];
        Vector3 segment=nearestB.position-nearestA.position;
        float along=segment.sqrMagnitude>.0001f?Mathf.Clamp01(Vector3.Dot(closest-nearestA.position,segment)/segment.sqrMagnitude):0;
        Vector3 right = path.SmoothSample(near,along).Right;
        float roadPlane = closest.y + (delta.x * right.x + delta.z * right.z) * right.y + .07f;
        if (tougeDownhill)
        {
            // A narrow real road bench on an exposed mountainside. The endless
            // terrain's 26 m flat apron blocked the lake from driver eye height.
            float naturalHeight = TougeGroundHeight(x, z);
            float bench = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(roadHalfWidth + .65f,
                roadHalfWidth + (naturalHeight > roadPlane ? 12f : 14f), roadDistance));
            float height = Mathf.Lerp(roadPlane, naturalHeight, bench);
            // Grade building pads after the long uphill falloff of the paddock.
            height = TougePaddockGround(local, height, nearestA.distance, roadDistance);
            return HillsideShelf(local, height, roadDistance);
        }
        float channel=RoadChannel(nearestA,nearestB,along);
        if(roadDistance>roadHalfWidth+VergeWidth && roadDistance<74)
        {
            float blended=BlendedRoadPlane(local,roadDistance,roadPlane,out float blendedChannel);
            float influence=Mathf.SmoothStep(0,1,Mathf.InverseLerp(roadHalfWidth+VergeWidth,7.5f,roadDistance));
            roadPlane=Mathf.Lerp(roadPlane,blended,influence);
            channel=Mathf.Lerp(channel,blendedChannel,influence);
        }
        var water = LandscapeWater(x, z);
        float natural = AlpineLandscape.BaseHeight(x, z, water);
        float graded = natural;
        if(roadDistance<74)
        {
            var setting = AlpineLandscape.SettingAt(z,seed);
            float reach = Mathf.Max(.05f,roadDistance-roadHalfWidth-4.5f);
            float limit = reach*(.55f+setting.rock*.25f);
            float difference = natural-roadPlane;
            // A soft slope envelope, not a high mesa carved down to road level
            // over a 19 m ramp. Fade back to the untouched hills farther away.
            float relaxed = roadPlane+difference/(1+Mathf.Abs(difference)/limit);
            graded = Mathf.Lerp(relaxed,natural,Mathf.SmoothStep(0,1,Mathf.InverseLerp(40,74,roadDistance)));
        }
        float ground = Mathf.Lerp(roadPlane, graded, verge);
        // Riverbanks continue under bridges; lakes retain a dry road embankment.
        float carved = AlpineLandscape.CarveWater(ground, water);
        float carve=Mathf.SmoothStep(0,1,(roadDistance-roadHalfWidth-VergeWidth)/12f);
        if(water.river)
        {
            // The former nearest-segment bridge flag jumped between riverbed
            // and road-height terrain. That made cliffs/skirts at abutments.
            // A world-space transition keeps land approaches supported and
            // the channel open without hidden vertical verge colliders.
            carve=1-(1-carve)*(1-channel);
        }
        return Mathf.Lerp(ground,carved,carve);
    }

    private static float RoadChannel(AlpineRoadPath.Sample a,AlpineRoadPath.Sample b,float t)
    {
        if(a.riverShoreDistance>=5&&b.riverShoreDistance>=5)return 0;
        if(a.riverShoreDistance<=-5&&b.riverShoreDistance<=-5)return 1;
        return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-5,5,
            Mathf.Lerp(a.riverShoreDistance,b.riverShoreDistance,t)));
    }

    private float BlendedRoadPlane(Vector3 p,float nearestDistance,float fallback,out float channel)
    {
        var cell=new Vector2Int(Mathf.FloorToInt(p.x/SearchCell),Mathf.FloorToInt(p.z/SearchCell));
        float sum=0,weightSum=0,channelSum=0;
        // The quintic is a convex combination of knots i-2 through i+3.
        // Leave four steps for the end samples and resampling remainder.
        float reach = nearestDistance + 18 + 4 * AlpineRoadPath.Step;
        for(int x=-3;x<=3;x++)
            for(int z=-3;z<=3;z++)
            {
                if(!roadIndex.TryGetValue(cell+new Vector2Int(x,z),out var indices))continue;
                foreach(int i in indices)
                {
                    var a=path.Samples[i];
                    float dx = p.x - a.position.x, dz = p.z - a.position.z;
                    if (dx * dx + dz * dz > reach * reach) continue;
                    var b=path.Samples[i+1];
                    Vector3 ab=b.position-a.position;
                    float t=Mathf.Clamp01(Vector2.Dot(new Vector2(p.x-a.position.x,p.z-a.position.z),
                        new Vector2(ab.x,ab.z))/Mathf.Max(.0001f,ab.x*ab.x+ab.z*ab.z));
                    var smooth = t <= 0 ? RoadSample(i, 0) : t >= 1 ?
                        RoadSample(i, AlpineRoadPath.SurfaceSubdivisions) : path.SmoothSample(i, t);
                    Vector3 q=smooth.position;
                    float d=new Vector2(p.x-q.x,p.z-q.z).magnitude-nearestDistance;
                    if(d>18)continue;
                    float weight=Mathf.Exp(-d/4.5f)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,18,d)));
                    Vector3 r=smooth.Right;
                    float plane=q.y+((p.x-q.x)*r.x+(p.z-q.z)*r.z)*r.y+.07f;
                    sum+=plane*weight;weightSum+=weight;
                    channelSum+=RoadChannel(a,b,t)*weight;
                }
            }
        channel=weightSum>0?channelSum/weightSum:0;
        return weightSum>0?sum/weightSum:fallback;
    }

    private GameObject BuildMeadow(Vector2Int key)
    {
        GameObject result = null;
        Drain(BuildMeadowSteps(key, root => result = root));
        return result;
    }

    private IEnumerator BuildMeadowSteps(Vector2Int key, Action<GameObject> complete, bool background = false)
    {
        double xBase = (double)key.x * TileSize, zBase = (double)key.y * TileSize;
        var root = new GameObject("Alpine Meadow " + key.x + " " + key.y);
        root.transform.SetParent(generated, false);
        root.SetActive(false);
        root.transform.position = new Vector3((float)(xBase - originX), 0f, (float)(zBase - originZ));
        var ground = RentMesh(new Vector2((float)xBase, (float)zBase));
        var pines = RentMesh();
        var pineInk = RentMesh();
        var rocks = RentMesh();
        var grass = RentMesh();
        var bushes = RentMesh();
        var waterMesh = RentMesh(new Vector2((float)xBase, (float)zBase));
        streamingOperation = "Terrain road cuts";
        var roadCuts = meadowRoadCuts;
        var collisionFragments = new List<List<Vector3>>(8);
        const int resolution = TerrainResolution;
        const float spacing = GroundGrid;
        var heights = tileHeights;
        var normals = tileNormals;
        var colors = tileColors;
        try
        {
            foreach (var step in Steps(TerrainRoadCuts(key,roadCuts))) yield return step;
            streamingOperation = "Terrain cut spatial index";
            foreach (var step in Steps(IndexTerrainCuts(roadCuts))) yield return step;
            int gridX = (int)(xBase / GroundGrid), gridZ = (int)(zBase / GroundGrid);
            for (int x = 0; x <= resolution; x++)
                for (int z = 0; z <= resolution; z++)
                {
                    streamingOperation = "Terrain height/normal field";
                    var vertex = GridVertex(gridX + x, gridZ + z);
                    heights[x, z] = vertex.height;
                    normals[x, z] = vertex.normal;
                    colors[x, z] = vertex.color;
                    if ((z & 3) == 3) yield return null;
                }
            for (int x = 0; x < resolution; x++)
            {
                for (int z = 0; z < resolution; z++)
                {
                    streamingOperation = "Terrain clipping";
                    Vector3 a = new Vector3(x * spacing, heights[x, z], z * spacing);
                    Vector3 b = new Vector3(x * spacing, heights[x, z + 1], z * spacing + spacing);
                    Vector3 c = new Vector3(x * spacing + spacing, heights[x + 1, z + 1], z * spacing + spacing);
                    Vector3 d = new Vector3(x * spacing + spacing, heights[x + 1, z], z * spacing);
                    // Subtract the same road ribbon from rendering AND physics.
                    // The asphalt no longer fights an overlapping meadow mesh.
                    var cellCuts = terrainCutGrid[x * resolution + z] ?? NoTerrainCuts;
                    if(cellCuts.Count==0)
                    {
                        if (tougeCellFloors != null)
                        {
                            int index = (gridZ+z+TerrainResolution)*OcclusionWidth+gridX+x+2*TerrainResolution;
                            tougeCellFloors[index] = Mathf.Min(Mathf.Min(a.y,b.y),Mathf.Min(c.y,d.y));
                        }
                        ground.SmoothTriangle(a,b,c,normals[x,z],normals[x,z+1],normals[x+1,z+1],
                            colors[x,z],colors[x,z+1],colors[x+1,z+1]);
                        ground.SmoothTriangle(a,c,d,normals[x,z],normals[x+1,z+1],normals[x+1,z],
                            colors[x,z],colors[x+1,z+1],colors[x+1,z]);
                    }
                    else
                    {
                        foreach (var step in Steps(TerrainCollisionTriangle(ground, a, b, c, cellCuts, collisionFragments, background,
                            normals[x, z], normals[x, z + 1], normals[x + 1, z + 1],
                            colors[x, z], colors[x, z + 1], colors[x + 1, z + 1]))) yield return step;
                        foreach (var step in Steps(TerrainCollisionTriangle(ground, a, c, d, cellCuts, collisionFragments, background,
                            normals[x, z], normals[x + 1, z + 1], normals[x + 1, z],
                            colors[x, z], colors[x + 1, z + 1], colors[x + 1, z]))) yield return step;
                    }
                    streamingOperation = "Water geometry";
                    if (waterMaterial)
                    {
                        WaterTriangle(waterMesh, a, b, c, xBase, zBase);
                        WaterTriangle(waterMesh, a, c, d, xBase, zBase);
                    }
                    if ((z & 3) == 3) yield return null;
                }
                yield return null;
            }
            var random = new System.Random(unchecked(seed ^ key.x * 73856093 ^ key.y * 19349663));
            float Next() => (float)random.NextDouble();
            for (int i = 0; i < pinesPerTile + stonesPerTile + grassPerTile; i++)
            {
                streamingOperation = "Terrain vegetation";
                if (i < pinesPerTile + stonesPerTile || (i & 3) == 0) yield return null;
                float x = Next() * TileSize, z = Next() * TileSize;
                Nearest(new Vector3((float)(xBase + x - originX), 0, (float)(zBase + z - originZ)), out float distance, out _, false);
                float height = TileHeight(x, z);
                Vector3 p = new Vector3(x, height, z);
                if (tougeDownhill && InTougePaddock(new Vector3((float)xBase + x, height, (float)zBase + z), 2)) continue;
                if (distance < roadHalfWidth + 1f) continue;
                var water = LandscapeWater(xBase + x, zBase + z);
                bool stoneCandidate = i >= pinesPerTile && i < pinesPerTile + stonesPerTile;
                if (tougeDownhill && stoneCandidate) continue;
                // Some boulders sit partly submerged; foliage never grows in
                // water. Their real opaque geometry supplies foam intersections.
                if (water.shoreDistance < 1.5f && height < water.level + .5f &&
                    (!stoneCandidate || water.shoreDistance < -4f)) continue;
                float grove = Mathf.PerlinNoise((float)((xBase + x) * .018) + 14 + seed % 137,
                    (float)((zBase + z) * .018) + 69);
                float clearing = Mathf.PerlinNoise((float)((xBase + x) * .006) + 117, (float)((zBase + z) * .006) + 27);
                var setting = AlpineLandscape.SettingAt(zBase + z, seed);
                float slope = normals[Mathf.Min(resolution, (int)(x / spacing)), Mathf.Min(resolution, (int)(z / spacing))].y;
                if (i < pinesPerTile)
                {
                    if (tougeDownhill && distance > TougeMeshTreeReach) continue;
                    if (distance < roadHalfWidth + 3.4f) continue;
                    if(!water.river && water.shoreDistance<22) continue; // Keep lake reveals open.
                    if (slope < .69f || clearing < .22f ||
                        Next() > Mathf.SmoothStep(0, 1, (grove - .52f + setting.forest * .28f) / .24f)) continue;
                    float h = 2.8f + Next() * 4.8f;
                    if (tougeDownhill)
                    {
                        Vector3 tree = root.transform.position + p;
                        PlantTougeMaple(root.transform, tree, h);
                        AddTougeSaplings(root.transform, tree, h);
                        continue;
                    }
                    Color green = Color.Lerp(new Color(.30f, .41f, .31f), new Color(.49f, .56f, .38f), Next());
                    float width=h*(.18f+Next()*.035f),angle=Next()*Mathf.PI;
                    // Preserve original roadside trees and their RNG sequence;
                    // only the separate hillside population uses impostors.
                    if(!UnifiedForestEnabled||distance<65)pines.Pine(p,h,width,angle,green,distance<65?pineInk:null);
                }
                else if (i < pinesPerTile + stonesPerTile)
                {
                    bool bank=water.shoreDistance<12;
                    if(slope<(bank?.90f:.94f) || (!bank&&distance>32))continue;
                    if (Next() > Mathf.SmoothStep(0,1,Mathf.InverseLerp(.39f,.65f,grove)) * .6f +
                        setting.rock * .35f + (water.shoreDistance < 8 ? .8f : .08f)) continue;
                    float size = .45f + Next() * (water.shoreDistance < 8 ? 2.3f : 1.5f);
                    if(!water.river && water.shoreDistance<22 && distance<14) size*=.45f;
                    if(distance<roadHalfWidth+VergeWidth+size*.95f)continue;
                    float radius=size*.60f;
                    float left=TerrainMeshHeight(xBase+x-radius,zBase+z),rightHeight=TerrainMeshHeight(xBase+x+radius,zBase+z);
                    float back=TerrainMeshHeight(xBase+x,zBase+z-radius),front=TerrainMeshHeight(xBase+x,zBase+z+radius);
                    float low=Mathf.Min(Mathf.Min(left,rightHeight),Mathf.Min(back,front));
                    float high=Mathf.Max(Mathf.Max(left,rightHeight),Mathf.Max(back,front));
                    if(high-low>size*(bank?.60f:.42f)+.04f)continue;
                    float broadNeighbours=(TerrainMeshHeight(xBase+x-6,zBase+z)+TerrainMeshHeight(xBase+x+6,zBase+z)+
                        TerrainMeshHeight(xBase+x,zBase+z-6)+TerrainMeshHeight(xBase+x,zBase+z+6))*.25f;
                    if(!bank&&height>broadNeighbours+.35f)continue;
                    p.y=Mathf.Min(p.y,low+size*.15f);
                    Color stone = Color.Lerp(new Color(.53f, .54f, .48f), new Color(.70f, .68f, .59f), Next());
                    rocks.Limestone(p, size, Next() * 6.28f, stone);
                }
                else
                {
                    // Touge concentrates its grass/shrubs beside the road in a
                    // separate, collision-grounded pass, not across entire tiles.
                    if (tougeDownhill) continue;
                    if (slope < .70f || Next() > .35f + grove * .65f) continue;
                    if (i % 19 == 0 && grove > .48f && clearing > .36f && distance > roadHalfWidth + 2)
                    {
                        bushes.Bush(p, .65f + Next() * .85f, Next() * 6.28f,
                            Color.Lerp(new Color(.33f, .46f, .26f), new Color(.57f, .63f, .32f), Next()));
                        continue;
                    }
                    float h = .23f + Next() * .36f;
                    Color blade = Color.Lerp(new Color(.62f, .71f, .36f), new Color(.88f, .86f, .56f), Next());
                    grass.GrassClump(p, h, Next() * 6.28f, blade);
                }
            }
            using var batch = background ? new AlpineMesh.ColliderBatch() : null;
            foreach (var step in Steps(ground.BakeSteps("Faceted Meadow", root.transform, MeadowMaterial, true, false, background,
                tireSurface: TireEffectSurface.Kind.Grass, batch: batch))) yield return step;
            SetFlag(root.transform.Find("Faceted Meadow"),"_DetailedGround",1);
            SetFlag(root.transform.Find("Faceted Meadow"),"_ForestFloorData",UnifiedForestEnabled?1:0);
            foreach (var step in Steps(waterMesh.BakeSteps("Turquoise Alpine Water", root.transform, waterMaterial, false, false))) yield return step;
            var waterSurface = root.transform.Find("Turquoise Alpine Water");
            if (waterSurface&&waterSurface.TryGetComponent<MeshFilter>(out var waterFilter))
            {
                var mesh = waterFilter.sharedMesh;
                Bounds bounds = mesh.bounds;
                bounds.Expand(new Vector3(0, .3f, 0)); // Shader wave displacement.
                mesh.bounds = bounds;
            }
            foreach (var step in Steps(pines.BakeSteps("Angular Alpine Pines",
                root.transform, FoliageMaterial))) yield return step;
            foreach (var step in Steps(pineInk.BakeSteps("Drawn Branch Edges", root.transform, InkMaterial, false, false))) yield return step;
            foreach (var step in Steps(rocks.BakeSteps("Scattered Limestone", root.transform, PropMaterial))) yield return step;
            SetStoneOutline(root.transform.Find("Scattered Limestone"));
            foreach (var step in Steps(grass.BakeSteps("Pale Grass Flecks", root.transform, GrassMaterial, false, false))) yield return step;
            foreach (var step in Steps(bushes.BakeSteps("Clustered Alpine Shrubs", root.transform, FoliageMaterial, false, false))) yield return step;
            // Roadside stays open and sparse. Additional billboard forest is
            // generated only on the single distant ridge, never on meadow tiles.
            // A prepared tile already contains ribbon cuts. Do not expose it
            // while asynchronous road cooking is still leaving those cuts open.
            if(background)
                while(roadWork!=null) yield return null;
            if (batch != null)
                foreach (var step in Steps(batch.AttachSteps())) yield return step;
            streamingOperation = "Terrain contact registration/activation";
            foreach (var step in Steps(RegisterSurfaceContactSteps(root))) yield return step;
            root.SetActive(true);
            complete(root);
        }
        finally
        {
            ReturnMesh(waterMesh); ReturnMesh(bushes);
            ReturnMesh(grass); ReturnMesh(rocks); ReturnMesh(pineInk); ReturnMesh(pines); ReturnMesh(ground);
        }

        float TileHeight(float x, float z)
        {
            int ix = Mathf.Min(resolution - 1, Mathf.FloorToInt(x / spacing));
            int iz = Mathf.Min(resolution - 1, Mathf.FloorToInt(z / spacing));
            float u = x / spacing - ix, v = z / spacing - iz;
            return v >= u
                ? heights[ix, iz] * (1 - v) + heights[ix, iz + 1] * (v - u) + heights[ix + 1, iz + 1] * u
                : heights[ix, iz] * (1 - u) + heights[ix + 1, iz + 1] * v + heights[ix + 1, iz] * (u - v);
        }
    }

    private static void SetStoneOutline(Transform stones)
    {
        if (!stones) return;
        // Stones share the prop material with signs and reflectors. Override
        // only their silhouette width, leaving those other props unchanged.
        if(stones.TryGetComponent<MeshRenderer>(out var renderer))Apply(renderer);
        else foreach(var part in stones.GetComponentsInChildren<MeshRenderer>(true))Apply(part);
        void Apply(MeshRenderer part)
        {
            var properties=new MaterialPropertyBlock();
            part.GetPropertyBlock(properties);
            properties.SetFloat("_OutlinePixels",1.25f);
            part.SetPropertyBlock(properties);
        }
    }

    private GameObject BuildRidge(int band)
    {
        GameObject result = null;
        Drain(BuildRidgeSteps(band, root => result = root));
        return result;
    }

    private IEnumerator BuildRidgeSteps(int band, Action<GameObject> complete, bool includeForest = true)
    {
        if (tougeDownhill)
        {
            var panorama = new GameObject("Touge Lake Valley Panorama " + band).transform;
            panorama.SetParent(generated, false);
            panorama.position = new Vector3(0, 0, band * 512);
            foreach (var step in Steps(GroundBackdrop(band, panorama))) yield return step;
            forestRidges.Add(band);
            complete(panorama.gameObject);
            yield break;
        }
        PrepareForestSun();
        forestGroundHeights.Clear();
        double zBase = (double)band * 512;
        var root = new GameObject("Limestone Massifs " + band);
        root.transform.SetParent(generated, false);
        root.SetActive(false);
        root.transform.position = new Vector3((float)-originX, 0, (float)(zBase - originZ));
        // There is deliberately NO render-only valley floor: the old fixed
        // Y=-12 sheet hid roads whose colliders were perfectly valid below it.
        for (int layer = 0; layer < RidgeLayerCount; layer++)
        {
            var mesh = RentMesh(new Vector2(0, (float)zBase));
            try
            {
                for (int sideIndex = 0; sideIndex < 2; sideIndex++)
                {
                    float side = sideIndex == 0 ? -1f : 1f;
                    for (int x = 0; x < RidgeCrossSegments; x++)
                    {
                        for (int z = 0; z < RidgeAlongSegments; z++)
                        {
                            streamingOperation="Mountain ridge cells";
                            MountainCellResolution(x,z,side,zBase,out int columns,out int rows);
                            for(int sx=0;sx<columns;sx++)
                                for(int sz=0;sz<rows;sz++)
                                {
                                    float u=sx/(float)columns,v=sz/(float)rows;
                                    float u1=(sx+1f)/columns,v1=(sz+1f)/rows;
                                    Vector3 a=MountainPatchPoint(layer,x,z,u,v,side,zBase);
                                    Vector3 b=MountainPatchPoint(layer,x,z,u,v1,side,zBase);
                                    Vector3 c=MountainPatchPoint(layer,x,z,u1,v1,side,zBase);
                                    Vector3 d=MountainPatchPoint(layer,x,z,u1,v,side,zBase);
                                    Vector3 na=RidgeNormal(x+u,z+v,side),nb=RidgeNormal(x+u,z+v1,side);
                                    Vector3 nc=RidgeNormal(x+u1,z+v1,side),nd=RidgeNormal(x+u1,z+v,side);
                                    if(((x+z+sx+sz)&1)==0)
                                    {Emit(a,b,c,na,nb,nc);Emit(a,c,d,na,nc,nd);}
                                    else
                                    {Emit(a,b,d,na,nb,nd);Emit(b,c,d,nb,nc,nd);}
                                    yield return null;
                                }
                            void Emit(Vector3 p, Vector3 q, Vector3 r, Vector3 pn, Vector3 qn, Vector3 rn)
                            {
                                Color Shade(Vector3 v)=>new Color(1,1,UnifiedForestEnabled?
                                    1-ForestFloorOcclusion(v.x,zBase+v.z,v.y):1,1);
                                if (side > 0) mesh.SmoothTriangle(p, q, r, pn, qn, rn, Shade(p),Shade(q),Shade(r));
                                else mesh.SmoothTriangle(p, r, q, pn, rn, qn, Shade(p),Shade(r),Shade(q));
                            }
                            if ((z & 7) == 7) yield return null;
                        }
                        yield return null;
                    }
                }

                // Keep opposite valley sides and large lateral spans out of the
                // same culling bounds. Unity can reject each resulting renderer.
                foreach (var step in Steps(mesh.BakeSteps("Alpine Mountain Range " + layer, root.transform, MountainMaterial, false, false,
                    maximumUploadVertices:3072))) yield return step;
                SetFlag(root.transform.Find("Alpine Mountain Range "+layer),"_ForestFloorData",UnifiedForestEnabled?1:0);
                // The summit sits at 520 m rather than Alpine's near-zero
                // origin. Keep the same altitude palette above a local datum,
                // instead of turning every roadside hillside into solid snow.
                if (tougeDownhill) SetFlag(root.transform.Find("Alpine Mountain Range "+layer), "_ElevationDatum", 220);
            }
            finally { ReturnMesh(mesh); }

            Vector3 RidgeNormal(float x, float z, float side)
            {
                Vector3 across = RidgePoint(x + .025f, z, side) - RidgePoint(x - .025f, z, side);
                Vector3 along = RidgePoint(x, z + .025f, side) - RidgePoint(x, z - .025f, side);
                return (Vector3.Cross(along, across) * side).normalized;
            }

            Vector3 RidgePoint(float x, float z, float side)
                =>MountainPoint(layer,x,z,side,zBase);
        }
        foreach (var step in Steps(GroundBackdrop(band,root.transform))) yield return step;
        if (includeForest)
        {
            foreach (var step in Steps(BuildRidgeForestSteps(band, root.transform))) yield return step;
            forestRidges.Add(band);
        }
        streamingOperation="Backdrop activation";
        root.SetActive(true);
        complete(root);
    }

    private IEnumerator BuildRidgeForestSteps(int band, Transform parent)
    {
        forestGroundHeights.Clear();
        double zBase = (double)band * 512;
        if(ForestMaterial)
            // Individual impostors end at 1.1 km. Beyond +/-1.28 km the
            // driving camera cannot draw them; use the continuous canopy only.
            for(int patchX=-5;patchX<5;patchX++)
                for(int patchZ=0;patchZ<2;patchZ++)
                {
                    double wx=patchX*256.0,wz=zBase+patchZ*256;
                    foreach(var step in Steps(BuildForestPatchSteps(parent,wx,wz,256,0,
                        (x,z)=>ForestGroundHeight(wx+x,wz+z))))yield return step;
                }
    }

    private Vector3 MountainPoint(int layer,float x,float z,float side,double zBase)
    {
        double logicalZ=zBase+z*(512.0/RidgeAlongSegments);
        int column=Mathf.Clamp(Mathf.FloorToInt(x),0,RidgeCrossSegments-1);
        float t=x-column;
        float width=Mathf.LerpUnclamped(RidgeWidths[column],RidgeWidths[column+1],t);
        float level=Mathf.LerpUnclamped(RidgeLevels[column],RidgeLevels[column+1],t);
        float n=Mathf.PerlinNoise((float)(logicalZ%100000)*.0028f+29,
            x*.67f+seed%1000+(side>0?45:0));
        float fine=Mathf.PerlinNoise((float)(logicalZ%100000)*.013f+51,x*1.3f+90);
        float peak=(.4f+n*.95f+fine*.33f)*(side>0?1.12f:.76f);
        float folded=Mathf.Sin((float)(logicalZ%100000)*.018f+x*.8f)*Mathf.Max(0,level)*.06f;
        // One low rounded skyline, not the original several-hundred-metre
        // mountain wall. The soft cap avoids a flattened/clipped crest.
        float relief=105f*(float)Math.Tanh((level*peak+folded)*.28f/105f);
        double logicalX=24+width*side;
        float height=tougeDownhill ? TougeGroundHeight(logicalX, logicalZ) + relief :
            AlpineRoadPath.RoadHeight(logicalZ)+relief;
        var water=LandscapeWater(logicalX,logicalZ);
        if(water.shoreDistance<MountainValleyReach)
        {
            // Ridges used to span straight over the river's carved bed. Open
            // the same continuous watershed through BOTH opaque terrain layers.
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,MountainValleyReach,water.shoreDistance));
            height=Mathf.Lerp(ForestBackdropHeight(logicalX,logicalZ),height,blend);
        }
        return new Vector3((float)logicalX,height,z*(512f/RidgeAlongSegments));
    }
}
