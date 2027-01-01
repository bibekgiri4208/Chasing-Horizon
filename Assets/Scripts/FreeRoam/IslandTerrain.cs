using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    // The visible ground never changes resolution under tree roots. Reuse
    // that same mesh when streaming collision, including along tile boundaries.
    private sealed class Land
    {
        internal int x, z;
        internal Mesh shell;
        internal MeshCollider ground;
        internal bool cooked;
        internal float priority;
    }
    private readonly List<Land> land = new();
    private sealed class Scenery
    {
        internal readonly MeshRenderer renderer;
        internal readonly Bounds bounds;
        internal readonly Material paint;
        internal Material distant;
        internal bool far,hidden;
        internal Scenery(MeshRenderer mesh)
        {
            renderer=mesh;
            bounds=mesh.bounds;
            paint=mesh.sharedMaterial;
        }
    }
    private readonly List<Scenery> scenery = new();
    private readonly List<Scenery> submergedFloor = new();
    private readonly Dictionary<Material,Material> distantMaterials=new();
    private Vector3 lastVisibility=new(10000,0,0);
    private float lastReach;

    // Island Afternoon's screen-space occlusion ends at 63 m of eye depth.
    // Beyond that, keep the identical opaque pass, colour, depth and camera
    // motion. Avoid drawing those meshes a second time for the normals buffer.
    private void PrepareDistantMaterials()
    {
        foreach(var paint in new[]{meadow,verge,cliff,road,architecture,joinery,broadleaf,cedar,blossom,scrub})
        {
            var distant=Local(paint);
            distant.SetShaderPassEnabled("DepthNormals",false);
            distant.SetShaderPassEnabled("DepthNormalsOnly",false);
            distantMaterials.Add(paint,distant);
        }
        remotePanels=new[]{distantMaterials[joinery]};
        foreach(var item in scenery)
            distantMaterials.TryGetValue(item.paint,out item.distant);
        for(int i=0;i<ModelCount;i++)
            models[i,2].SetDistantMaterial(distantMaterials);
    }

    private void CullTerrain(Vector3 eye)
    {
        // A sphere enclosing all four corners of the 63 m plane is safe
        // across camera rotations. Round up for camera travel and jitter.
        float slope=Tan(view.fieldOfView*.5f*Deg2Rad);
        float reach=8*Ceil((66*Sqrt(1+slope*slope*(1+view.aspect*view.aspect))+2)/8);
        if(reach==lastReach && (lastVisibility-eye).sqrMagnitude<4) return;
        lastReach=reach;
        lastVisibility=eye;
        // Deep tiles are normally hidden by opaque water. Keep a complete
        // seabed around a diving camera, beyond the underwater sight range.
        foreach(var floor in submergedFloor)
            floor.renderer.enabled=eye.y<4 && floor.bounds.SqrDistance(eye)<45*45;
        bool aboveGround=eye.y>island.Ground(eye.x,eye.z);
        CullBuildings(eye,reach,aboveGround);
        foreach(var grove in groves)
            grove.hidden=aboveGround && island.HiddenTile(eye,grove.bounds);
        foreach(var item in scenery)
        {
            bool hidden=aboveGround && island.HiddenTile(eye,item.bounds);
            if(item.hidden!=hidden) item.renderer.forceRenderingOff=item.hidden=hidden;
            if(hidden || item.distant==null) continue;
            bool far=item.bounds.SqrDistance(eye)>reach*reach;
            if(far==item.far) continue;
            item.far=far;
            item.renderer.sharedMaterial=far ? item.distant : item.paint;
        }
    }
    private readonly List<Vector3> points = new(4500), normals = new(4500);
    private readonly List<Color32> colors = new(4500);
    private readonly List<int> indices = new(25000);
    private readonly int[] grid = new int[65 * 65];
    private readonly bool[] refined = new bool[16 * 16];
    private Vector3 previousFocus, previousAhead;
    private bool dirty = true;
    private static readonly Unity.Profiling.ProfilerMarker TerrainUpload = new("Island.TerrainUpload");
    // Grid vertices are already shared and no triangles have zero area.
    private const MeshColliderCookingOptions GridCooking = MeshColliderCookingOptions.UseFastMidphase |
        MeshColliderCookingOptions.CookForFasterSimulation;
    private struct CookTile : IJob
    {
        internal EntityId mesh;
        public void Execute() => Physics.BakeMesh(mesh, false, GridCooking);
    }
    private Land cooking;
    private JobHandle cookFence;

    private static void AttachFloor(Land tile)
    {
        tile.ground.sharedMesh = tile.shell;
        tile.cooked = true;
        tile.ground.enabled = true;
    }

    private IEnumerable<int> TerrainTiles()
    {
        for (int z = -Radius; z < Radius; z += Tile)
            for (int x = -Radius; x < Radius; x += Tile)
            {
                var go = Child($"Coast {x} {z}");
                var t = new Land
                {
                    x = x,
                    z = z,
                    shell = Own(new Mesh { name = "Headland silhouette" })
                };
                if (Application.isPlaying)
                {
                    t.ground = go.AddComponent<MeshCollider>();
                    t.ground.enabled = false;
                    t.ground.cookingOptions = GridCooking;
                    go.AddComponent<TireEffectSurface>().surface = TireEffectSurface.Kind.Grass;
                }
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = meadow;
                renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                using (TerrainUpload.Auto()) Surface(t, t.shell, Application.isPlaying ? 4 : 1);
                go.AddComponent<MeshFilter>().sharedMesh = t.shell;
                // Retain collision even on the submerged tiles.
                if (Application.isPlaying && t.shell.bounds.max.y < -2)
                {
                    renderer.enabled = false;
                    submergedFloor.Add(new Scenery(renderer));
                }
                else if(Application.isPlaying)
                    scenery.Add(new Scenery(renderer));
                land.Add(t);
                int side = 2 * Radius / Tile;
                int done = (z + Radius) / Tile * side + (x + Radius) / Tile + 1;
                Progress = .21f + .21f * done / (side * side);
                yield return 0;
            }
    }

    private void Surface(Land t, Mesh mesh, int stride)
    {
        points.Clear(); normals.Clear(); colors.Clear(); indices.Clear();
        // Keep every land vertex fixed under plant roots even on distant tiles.
        // Only the deep ocean floor can use a wider grid.
        if (stride > 1)
        {
            System.Array.Fill(grid, -1);
            for (int j = 0; j < 16; j++)
                for (int i = 0; i < 16; i++)
                {
                    int x = t.x + (i * 4 + 2) * Step, z = t.z + (j * 4 + 2) * Step;
                    if (!(refined[j * 16 + i] = island.elevation[Index(x,z)] > -11 || island.clearance[Index(x, z)] < 80)) continue;
                    for (int r = 0; r <= 4; r++)
                        for (int c = 0; c <= 4; c++) grid[i * 4 + c + (j * 4 + r) * 65] = 0;
                }
        }
        for (int j = 0; j <= 64; j++)
            for (int i = 0; i <= 64; i++)
            {
                bool edge = i == 0 || i == 64 || j == 0 || j == 64;
                if (!edge && grid[i + j * 65] < 0 && ((i % stride) != 0 || (j % stride) != 0)) continue;
                int x = t.x + i * Step, z = t.z + j * Step, k = Index(x, z);
                var h = island.elevation;
                float y = h[k];
                grid[i + j * 65] = points.Count;
                points.Add(new Vector3(x, y, z));
                normals.Add(new Vector3(h[x == -Radius ? k : k - 1] - h[x == Radius ? k : k + 1], 2 * Step,
                    h[Max(0, k - N)] - h[Min(k + N, h.Length - 1)]).normalized);
                float sand = Fade(Beach(U(x),V(z)) ? 4.1f : 2, .5f, y);
                colors.Add(new Color(PerlinNoise(x*.017f+32,z*.017f+57),sand,
                    island.occlusion[k]/255f,Fade(0,3,island.clearance[k])));
            }
        for (int j = 0; j < 64; j += stride)
            for (int i = 0; i < 64; i += stride)
            {
                int k = i + 65 * j, a = grid[k], b = grid[k + 65 * stride], c = grid[k + 66 * stride], d = grid[k + stride];
                if (stride == 1 || refined[i / 4 + 16 * (j / 4)])
                {
                    for (int r = 0; r < stride; r++)
                        for (int col = 0; col < stride; col++)
                        {
                            int u = k + r * 65 + col;
                            Tri(indices, grid[u], grid[u + 65], grid[u + 66]); Tri(indices, grid[u], grid[u + 66], grid[u + 1]);
                        }
                    continue;
                }
                if (grid[k + 1] < 0 && grid[k + 65] < 0 && grid[k + stride + 65] < 0 && grid[k + stride * 65 + 1] < 0)
                {
                    Tri(indices, a, b, c); Tri(indices, a, c, d);
                    continue;
                }
                // Boundary cells use a centre fan. Subdivide just the outer edge.
                int m = points.Count;
                points.Add((points[a] + points[b] + points[c] + points[d]) * .25f);
                normals.Add((normals[a] + normals[b] + normals[c] + normals[d]).normalized);
                colors.Add(colors[a]);
                Edge(indices, m, k, 65, stride);
                Edge(indices, m, k + 65 * stride, 1, stride);
                Edge(indices, m, k + 66 * stride, -65, stride);
                Edge(indices, m, k + stride, -1, stride);
            }
        mesh.Clear();
        mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0, false);
        mesh.RecalculateBounds();
    }

    // Bake soft contact shade into the same vertices as the soil, including
    // the two copies of each tile boundary. No decals or camera-distance fade.
    private IEnumerable<int> GroundShade()
    {
        var cover=new byte[N*N];
        void Shade(Vector3 p,float r,float density)
        {
            int k=Index(p.x,p.z);
            int cells=CeilToInt(r/Step);
            for(int j=Max(0,k/N-cells);j<=Min(N-1,k/N+cells);j++)
                for(int i=Max(0,k%N-cells);i<=Min(N-1,k%N+cells);i++)
                {
                    float x=i*Step-Radius-p.x,z=j*Step-Radius-p.z;
                    float shade=Max(0,1-(x*x+z*z)/(r*r));
                    int id=i+j*N;
                    cover[id]=(byte)Max(cover[id],RoundToInt(255*density*shade*shade));
                }
        }
        foreach(var grove in groves)
            foreach(var plant in grove.trees)
                Shade(plant.root,plant.species==3 ? 2.9f : plant.height*.22f,.57f);
        foreach(var stone in stones)
            if(stone.centre.y>0) Shade(stone.centre,stone.radius*1.8f,.9f);
        foreach(var shop in shopWalls)
            for(float z=shop.min.z;z<=shop.max.z+1;z+=2)
                for(float x=shop.min.x;x<=shop.max.x+1;x+=2)
                    Shade(new Vector3(x,0,z),4.2f,.84f);
        // One bilinear field for both sides of the shoulder/terrain seam.
        // Store signed road clearance before the grass ramp, so differently
        // oriented triangles cannot produce different coverage at a crossing.
        var field=Own(new Texture2D(N,N,TextureFormat.RGBA32,false,true) {
            name="Island roadside soil",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp });
        var soil=new Color32[N*N];
        // Deep cells use an 8 m mesh over a 2 m texture. Unwritten texels
        // must mean flat ground away from roads. Zero would decode as a
        // slope of (-1,-1) with full road influence between mesh vertices.
        System.Array.Fill(soil,new Color32(128,128,0,255));
        foreach(var tile in land)
        {
            var mesh=tile.shell;
            mesh.GetVertices(points);
            mesh.GetColors(colors);
            mesh.GetNormals(normals);
            for(int i=0;i<points.Count;i++)
            {
                var p=points[i]; var c=colors[i];
                int k=Index(p.x,p.z);
                c.b=(byte)(c.b+(255-c.b)*cover[k]/255);
                island.bounce[k].a=c.b;
                var n=normals[i];
                soil[k]=new Color(n.x*.5f+.5f,n.z*.5f+.5f,c.b/255f,Clamp01((island.clearance[k]+4)*.1f));
                colors[i]=c;
            }
            mesh.SetColors(colors);
            if(!Application.isPlaying) mesh.UploadMeshData(true);
            yield return 0;
        }
        field.SetPixelData(soil,0);
        field.Apply(false,true);
        var bounce=Own(new Texture2D(N,N,TextureFormat.RGBA32,false,true) {
            name="Island diffuse bounce and occlusion",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp });
        bounce.SetPixelData(island.bounce,0);
        bounce.Apply(false,true);
        island.bounce=null;
        foreach(var material in new[]{meadow,verge,cliff,road,broadleaf,cedar,blossom,scrub,grass})
        {
            material.SetTexture("_GroundLight",bounce);
            material.SetFloat("_LightScale",1f/(N*Step));
        }
        foreach(var material in new[]{meadow,verge})
        {
            material.SetTexture("_Soil",field);
            material.SetVector("_SoilUV",new Vector4(1f/(N*Step),.5f,0,0));
        }
    }
    private static void Tri(List<int> dst, int a, int b, int c)
    {
        dst.Add(a); dst.Add(b); dst.Add(c);
    }
    private void Edge(List<int> dst, int m, int k, int direction, int stride)
    {
        int step = grid[k + direction] >= 0 ? 1 : stride;
        for (int n = 0; n < stride; n += step) Tri(dst, m, grid[k + n * direction], grid[k + (n + step) * direction]);
    }
    private static float Gap(Vector3 p, Land t)
    {
        float dx = Max(0, Abs(p.x - t.x - Tile / 2) - Tile / 2), dz = Max(0, Abs(p.z - t.z - Tile / 2) - Tile / 2);
        return dx * dx + dz * dz;
    }

    private bool Stream(Vector3 focus, Vector3 ahead)
    {
        // A respawn can jump outside the prefetch window.
        if (cooking != null && (cookFence.IsCompleted || (focus - previousFocus).sqrMagnitude > 10000))
        {
            cookFence.Complete();
            AttachFloor(cooking);
            cooking = null;
        }
        if (dirty || (focus - previousFocus).sqrMagnitude > 64 || (ahead - previousAhead).sqrMagnitude > 625)
        {
            previousFocus = focus; previousAhead = ahead; dirty = false;
            float reach = 210 + quality * 66;
            foreach (var t in land)
            {
                float gap = Gap(focus, t);
                float distance = Min(gap, Gap(focus + ahead, t) + 6400);
                t.priority = distance < reach * reach ? distance : float.PositiveInfinity;
                if (t.ground.enabled && distance > (reach + 64) * (reach + 64))
                    t.ground.enabled = false;
                if (t.cooked && distance < reach * reach && !t.ground.enabled)
                    t.ground.enabled = true;
            }
            foreach (var batch in staticBatches) batch.Activate(focus, focus + ahead, .58f + .14f * quality);
        }
        if (cooking != null) return true;
        Land next = null;
        float nearest = float.PositiveInfinity;
        foreach (var t in land)
            if (!t.cooked && t.priority < nearest) { next = t; nearest = t.priority; }
        if (next == null) return false;
        if (!Ready || nearest < 6400) AttachFloor(next);
        else
        {
            cooking = next;
            cookFence = new CookTile { mesh = next.shell.GetEntityId() }.Schedule();
            JobHandle.ScheduleBatchedJobs();
        }
        return true;
    }
}
