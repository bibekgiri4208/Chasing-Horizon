using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    private struct Plant
    {
        internal Vector3 root;
        internal Quaternion turn;
        internal float height;
        internal int species, model;
        internal float width;
        internal void ChooseForm()
        {
            // Position keeps the same silhouette after streaming or reloading.
            float seed=Repeat(root.x*.173f+root.z*.317f+height*.71f,1);
            model=species+TreeTypes*FloorToInt(seed*TreeVariants);
            width=Lerp(.83f,1.02f,Repeat(seed*17.31f,1));
        }
    }
    private sealed class Grove
    {
        internal Bounds bounds;
        internal float radius;
        internal bool hidden;
        internal readonly List<Plant> trees = new();
        internal Matrix4x4[] poses;
        internal Bounds[] silhouettes;
        internal RidgeTest[] visibility;
    }
    private struct RidgeTest
    {
        private Vector3 eye;
        private bool valid, hidden;

        internal bool Occluded(Island map,Vector3 camera,in Bounds bounds)
        {
            if(valid && (eye-camera).sqrMagnitude<=2.25f) return hidden;
            eye=camera;
            valid=true;
            hidden=map.HiddenByRidge(camera,bounds);
            return hidden;
        }
    }
    private readonly List<Grove> groves = new();
    private readonly Plane[] planes = new Plane[6];
    private readonly List<CapsuleCollider> trunks = new();
    private Vector3 lastTrunks = new(10000, 0, 0);
    private const int TreeTypes=4, TreeVariants=4, ModelCount=TreeTypes*TreeVariants;
    private readonly TreeDraw[,] models = new TreeDraw[ModelCount, 3];
    private static readonly Unity.Profiling.ProfilerMarker Trees = new("Island.Vegetation");
    internal int SubmittedTrees { get; private set; }
    internal int HiddenTrees { get; private set; }

    // Use the rendered body pose in both camera modes. Keep the entire
    // underbody clear, including wheel travel and the gap below the chassis.
    private readonly struct CarClearance
    {
        private readonly Matrix4x4 worldToCar;
        private readonly Vector3 position;
        private readonly Bounds body;
        internal CarClearance(ArcadeCarController car)
        {
            worldToCar = car.transform.worldToLocalMatrix;
            position = car.transform.position;
            var box = car.ChassisBounds;
            box.Expand(new Vector3(.28f, .24f, .28f));
            box.Encapsulate(new Vector3(0, -.45f, 0));
            body = box;
        }

        // Limit growth about each root using the mesh's full reach along
        // the car axes. This also covers tilted tufts and overhanging leaves
        // whose roots are outside the car. Only the submitted pose changes.
        internal bool Fit(ref Matrix4x4 pose, Vector3 reach)
        {
            Vector3 root = new(pose.m03,pose.m13,pose.m23);
            if ((root - position).sqrMagnitude > 64 || body.extents.x == 0) return true;
            var local = worldToCar * pose;
            Vector3 offset = (Vector3)local.GetColumn(3) - body.center;
            Vector3 half = body.extents;
            float scale = 0;
            for (int axis = 0; axis < 3; axis++)
            {
                float gap = Abs(offset[axis]) - half[axis];
                if (gap <= 0) continue;
                float extent = Abs(local[axis, 0]) * reach.x + Abs(local[axis, 1]) * reach.y +
                    Abs(local[axis, 2]) * reach.z;
                if (gap >= extent) return true;
                scale = Max(scale, gap / extent);
            }
            if (scale < .02f) return false;
            for (int axis = 0; axis < 3; axis++) pose.SetColumn(axis, pose.GetColumn(axis) * scale);
            return true;
        }
    }

    private sealed class TreeDraw
    {
        internal readonly Mesh mesh;
        internal readonly Vector3 reach;
        private readonly float scale;
        private readonly Matrix4x4[] batch = new Matrix4x4[500];
        private RenderParams color;
        private Material distant;
        private bool needsNormals;
        internal void SetDistantMaterial(Dictionary<Material,Material> materials) => distant=materials[color.material];
#if UNITY_EDITOR
        internal void PreviewCamera(Camera camera) => color.camera = camera;
#endif
        private int count;
        internal TreeDraw(Camera view, Mesh tree, Material leaves, bool near,float referenceHeight=0)
        {
            mesh = tree; scale = 1 / (referenceHeight>0 ? referenceHeight : tree.bounds.max.y);
            reach = Vector3.Max(-tree.bounds.min, tree.bounds.max);
            color = new RenderParams(leaves)
            {
                camera = view,
                motionVectorMode = MotionVectorGenerationMode.Camera,
                lightProbeUsage = LightProbeUsage.Off,
                receiveShadows = true,
                shadowCastingMode = near ? ShadowCastingMode.On : ShadowCastingMode.Off
            };
        }
        internal Matrix4x4 Pose(in Plant plant)
        {
            float h = plant.height * scale;
            return Matrix4x4.TRS(plant.root, plant.turn, new Vector3(h * plant.width, h, h * .93f));
        }
        internal void Add(in Matrix4x4 matrix,bool near=true,Camera reflection=null)
        {
            needsNormals|=near;
            batch[count++] = matrix;
            if (count == batch.Length) Flush(reflection);
        }
        internal void Flush(Camera reflection = null)
        {
            if (count == 0) return;
            var draw=color;
            if(reflection) draw.camera=reflection;
            if(!needsNormals && distant) draw.material=distant;
            if (SystemInfo.supportsInstancing)
                Graphics.RenderMeshInstanced(draw, mesh, 0, batch, count);
            else for (int i = 0; i < count; i++)
                Graphics.RenderMesh(draw, mesh, 0, batch[i]);
            count = 0;
            needsNormals=false;
        }
    }

    private IEnumerable<int> Forest()
    {
        for (int variant=0;variant<TreeVariants;variant++)
        for (int species = 0; species < TreeTypes; species++)
        {
            var tree=GrowTree(species,variant);
            var leaves=species switch { 1=>cedar, 2=>blossom, 3=>scrub, _=>broadleaf };
            yield return 0;
            float height=0;
            for(int lod=0;lod<3;lod++)
            {
                var shape=Own(new TreeMesh().Build(tree,species,lod));
                if(lod==0) height=shape.bounds.max.y;
                models[variant*TreeTypes+species,lod]=new TreeDraw(view,shape,leaves,lod<2,height);
                yield return 0;
            }
        }
        var random = new System.Random(6841);
        float Roll() => (float)random.NextDouble();
        var understorey=new System.Random(23971);
        float Scatter() => (float)understorey.NextDouble();
        // Share spacing across grove boundaries. Scrub can grow beneath the
        // outer canopy, but two large trees need separate root zones.
        var occupied = new Dictionary<Vector2Int, List<Plant>>();
        bool Reserve(Plant candidate)
        {
            var p = candidate.root;
            var key = new Vector2Int(FloorToInt(p.x/16), FloorToInt(p.z/16));
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    if (!occupied.TryGetValue(key + new Vector2Int(i,j), out var neighbours)) continue;
                    foreach (var other in neighbours)
                    {
                        float dx = p.x - other.root.x, dz = p.z - other.root.z;
                        float spacing = candidate.species == 3 || other.species == 3
                            ? 2.45f : (candidate.height + other.height) * .43f;
                        if (dx*dx + dz*dz < spacing*spacing) return false;
                    }
                }
            if (!occupied.TryGetValue(key, out var cell)) occupied[key] = cell = new List<Plant>();
            cell.Add(candidate);
            return true;
        }
        for (int z = -Radius; z < Radius; z += 128)
            for (int x = -Radius; x < Radius; x += 128)
            {
                var grove = new Grove();
                for (int i = 0; i < 256; i++)
                {
                    float u = x + (i % 16 + Roll()) * 8, v = z + (i / 16 + Roll()) * 8;
                    int id = Index(u, v);
                    float gap = island.clearance[id];
                    if (gap < 3 || island.elevation[id] < 3) continue;
                    float px=U(u),py=V(v);
                    if (InTown(px,py) || (px<365 && Abs(py-240)<20)) continue;
                    if (island.shore[id]<7 || (Island.Beach(px,py) && island.elevation[id]<4)) continue;
                    float density = PerlinNoise(u * .019f + 51, v * .019f + 29);
                    bool bush = gap < 6 || (gap < 12 && Roll() < .25f);
                    float chance = bush ? .56f : Lerp(.067f, .77f, Fade(.29f,.71f,density));
                    if (Roll() > chance) continue;
                    bool pink = (py>665 || py<232 || px<456) && gap<26 && Roll()<.66f;
                    int species = bush ? 3 : pink ? 2 : i % 2;
                    float height = bush ? .6f + Roll() * .92f : 6.6f + Roll() * (gap < 12 ? 4 : 9);
                    // Keep the crown behind the verge, accounting for the
                    // nearest grid sample being up to half a diagonal away.
                    height = Min(height, (gap - 1.65f) / (bush ? 1.55f : .76f));
                    if (height < (bush ? .5f : 6.5f)) continue;
                    float radius = bush ? height * .82f : height * .19f;
                    if (island.SteepestGrade(u,v,radius) > (bush ? .60f : .50f)) continue;
                    var root = LandPoint(u,v);
                    if (root.y < 3.2f || !ClearOfStones(root, radius + .35f)) continue;
                    var plant = new Plant
                    {
                        root = root - Up * height * (bush ? .18f : .022f),
                        turn = Quaternion.Euler(0, 360 * Roll(), 0),
                        height = height, species = species
                    };
                    if (!Reserve(plant)) continue;
                    plant.ChooseForm();
                    if (grove.trees.Count == 0) grove.bounds = new Bounds(root,Vector3.zero);
                    grove.bounds.Encapsulate(root);
                    grove.trees.Add(plant);
                }
                foreach (var p in ParkTrees)
                {
                    if(p.x>=x && p.x<x+128 && p.z>=z && p.z<z+128)
                    {
                        // The two saplings nearest the lane need smaller crowns.
                        float room=island.clearance[Index(p.x,p.z)]-1.66f;
                        GardenPlant(p,Min(5.95f,room/.76f),2,true);
                    }
                }
                foreach (var p in HarbourTrees)
                {
                    if (p.x<x || p.x>=x+128 || p.z<z || p.z>=z+128) continue;
                    float angle=p.z*.37f+p.x;
                    GardenPlant(p,8.7f+1.7f*Sin(angle),Cos(angle)>.42f ? 0 : 2);
                    for(int j=0;j<3;j++)
                        GardenPlant(p+Radial(angle+j*.92f)*(3.4f+j*.51f),.94f+.23f*Sin(angle+j),3);
                }
                // Young trees gather at woodland margins. Keep open glades
                // and the coastal sightlines; grow scrub in loose groups
                // underneath the older trees instead of filling every gap.
                int mature=grove.trees.Count;
                for(int i=0;i<mature;i++)
                {
                    var parent=grove.trees[i];
                    if(parent.species==3 || InTown(U(parent.root.x),V(parent.root.z))) continue;
                    float angle=Scatter()*2*PI;
                    for(int j=0;j<4;j++)
                    {
                        bool low=j>=2;
                        var p=parent.root+Radial(angle+(low ? .71f*j : 2.4f*j))*
                            (low ? 3+Scatter()*4 : 7+Scatter()*7);
                        int k=Index(p.x,p.z);
                        if(island.shore[k]<9 || island.elevation[k]<4 || island.clearance[k]<4 ||
                            InTown(U(p.x),V(p.z)) || (U(p.x)<365 && Abs(V(p.z)-240)<20)) continue;
                        if(!low && (island.clearance[k]<9 || island.shore[k]<28 ||
                            PerlinNoise(p.x*.019f+51,p.z*.019f+29)<.43f)) continue;
                        int species=low ? 3 : parent.species==2 && Scatter()<.55f ? 2 : j;
                        GardenPlant(p,low ? .61f+Scatter()*.82f : 4.6f+Scatter()*3.3f,species);
                    }
                }
                void GardenPlant(Vector3 p,float height,int species,bool park=false)
                {
                    bool bush=species==3;
                    float radius=height*(bush ? .82f : .19f);
                    if(height<=0 || island.clearance[Index(p.x,p.z)]<1.65f+height*(bush ? 1.55f : .76f) ||
                        island.SteepestGrade(p.x,p.z,radius)>(bush ? .60f : .50f) ||
                        !ClearOfStones(p,radius+.35f)) return;
                    p.y=island.Ground(p.x,p.z);
                    if(p.y<3.2f) return;
                    float reach=bush ? 2.3f : height*.72f;
                    if(InTown(U(p.x),V(p.z)) && OnTownPlot(p,park ? 1.16f : reach*.7f)) return;
                    var plant=new Plant {root=p-Up*height*(bush ? .18f : .022f),height=height,
                        species=species,turn=Quaternion.Euler(0,p.z*31,0)};
                    if(!Reserve(plant)) return;
                    plant.ChooseForm();
                    if(grove.trees.Count==0) grove.bounds=new Bounds(p,Vector3.zero);
                    grove.bounds.Encapsulate(p);
                    grove.trees.Add(plant);
                }
                if (grove.trees.Count > 0)
                {
                    grove.poses=new Matrix4x4[grove.trees.Count];
                    grove.silhouettes=new Bounds[grove.trees.Count];
                    grove.visibility=new RidgeTest[grove.trees.Count];
                    for(int i=0;i<grove.trees.Count;i++)
                    {
                        var plant=grove.trees[i];
                        var pose=models[plant.model,0].Pose(plant);
                        grove.poses[i]=pose;
                        // All LODs share a root and scale. Bound the union once,
                        // including leaning crowns, instead of a height sphere.
                        var b=models[plant.model,0].mesh.bounds;
                        for(int lod=1;lod<3;lod++) b.Encapsulate(models[plant.model,lod].mesh.bounds);
                        var mid=pose.MultiplyPoint3x4(b.center);
                        var extent=b.extents;
                        var size=new Vector3(Abs(pose.m00)*extent.x+Abs(pose.m02)*extent.z,
                            pose.m11*extent.y,Abs(pose.m20)*extent.x+Abs(pose.m22)*extent.z);
                        grove.silhouettes[i]=new Bounds(mid,2*size);
                        grove.bounds.Encapsulate(grove.silhouettes[i]);
                    }
                    grove.radius=grove.bounds.extents.magnitude;
                    groves.Add(grove);
                }
                Progress = .79f + .16f * (z + Radius) / (2 * Radius);
                yield return 0;
            }
        if (!Application.isPlaying) yield break;
        var contacts = Child("Streamed trunk contacts");
        for (int i = 0; i < 144; i++)
        {
            var trunk = contacts.AddComponent<CapsuleCollider>();
            trunk.enabled = false;
            trunks.Add(trunk);
        }
    }
    private static readonly Vector3[] ParkTrees={
        Point(480.5f,660.6f),Point(480.5f,671.4f),Point(489,660.6f),Point(489,671.4f) };
    private static readonly Vector3[] HarbourTrees = {
        Point(486,407),Point(500,409),Point(526,413),Point(512,415),Point(542,425),
        Point(464,425),Point(488,429),Point(458,437),Point(518,439),Point(532,439),
        Point(470,445),Point(464,459),Point(454,473),Point(468,473),Point(460,485),
        Point(544,485),Point(554,495),Point(482,501),Point(506,513),Point(472,515),
        Point(492,517),Point(484,529),Point(464,531),Point(538,533),Point(518,547),
        Point(542,547),Point(500,551),Point(458,559),Point(536,559),Point(530,571),
        Point(512,571),Point(554,585),Point(470,587),Point(508,589),Point(530,591),
        Point(546,599),Point(470,607),Point(526,611),Point(512,629),Point(528,635),
        Point(502,651),Point(542,665),Point(492,665),Point(524,669),Point(504,673),
        Point(554,695),Point(522,701),Point(490,707),Point(554,711),Point(508,715),
        Point(538,715),Point(484,721),Point(468,725),Point(528,727),Point(524,741),
        Point(476,747),Point(458,751),Point(526,755),Point(554,759),Point(514,763),
        Point(450,763),Point(544,769),Point(480,769),Point(526,769),Point(462,769) };

    internal void DrawScenery()
    {
        UpdateHarbourLevels();
        CullTerrain(view.transform.position);
        using (Trees.Auto()) DrawGroves();
        ReflectShore();
    }

    // Index each wall's central X and Z cross sections by their direction
    // from the camera. The major axis fixes the side; the minor/major slope
    // is always in [-1,1]. A tree only tests walls along its own sightline.
    private const int Sectors=16;
    private readonly List<Bounds>[] wallSectors=new List<Bounds>[Sectors*4];
    private Vector3 wallEye;
    private static int Sector(float slope) => Clamp((int)((slope+1)*(Sectors*.5f)),0,Sectors-1);
    private void IndexWalls(Vector3 eye)
    {
        if(wallSectors[0]!=null && eye.Equals(wallEye)) return;
        wallEye=eye;
        for(int i=0;i<wallSectors.Length;i++)
        {
            wallSectors[i]??=new List<Bounds>(12);
            wallSectors[i].Clear();
        }
        foreach(var wall in shopWalls)
        {
            var offset=wall.center-eye;
            Add(wall,0,offset.x,offset.z,wall.extents.z);
            Add(wall,2,offset.z,offset.x,wall.extents.x);
        }
        void Add(Bounds wall,int axis,float depth,float lateral,float half)
        {
            float distance=Abs(depth);
            if(distance==0 || Abs(lateral)>distance+half) return;
            int start=(axis+(depth<0 ? 1 : 0))*Sectors;
            int last=start+Sector((lateral+half)/distance);
            for(int i=start+Sector((lateral-half)/distance);i<=last;i++) wallSectors[i].Add(wall);
        }
    }

    // Only reject a tree if its entire projected cross-section passes through
    // the solid shop body. Avoid relying on roof, balcony or awning geometry.
    private bool BehindShop(Vector3 eye, Vector3 root, float radius, float height)
    {
        var delta = root - eye;
        bool alongX=Abs(delta.x)>Abs(delta.z);
        float depth=alongX ? delta.x : delta.z;
        if(depth==0) return false;
        float slope=(alongX ? delta.z : delta.x)/Abs(depth);
        int side=(alongX ? 0 : 2)+(depth<0 ? 1 : 0);
        var candidates=wallSectors[side*Sectors+Sector(slope)];
        float bottom=height*(radius > height ? .65f : .04f);
        foreach (var wall in candidates)
        {
            var centre = wall.center;
            float t = (alongX ? centre.x-eye.x : centre.z-eye.z)/depth;
            if (t <= 0 || t >= 1) continue;
            var half = wall.extents;
            float spread = t*radius + .1f;
            // Most candidates miss on the lateral axis. Reject those before
            // projecting the trunk base and crown onto the wall.
            if(alongX)
            {
                if(Abs(eye.z+delta.z*t-centre.z)+spread>=half.z ||
                   Abs(eye.x+delta.x*t-centre.x)+spread>=half.x) continue;
            }
            else if(Abs(eye.x+delta.x*t-centre.x)+spread>=half.x ||
                    Abs(eye.z+delta.z*t-centre.z)+spread>=half.z) continue;
            float y=eye.y+delta.y*t-centre.y;
            if(y-t*bottom > -half.y && y+t*height < half.y) return true;
        }
        return false;
    }

    // The enclosing sphere covers every tree LOD. Keep individual tests
    // for intersecting groves and nearby trees with projected shadows.
    private bool InsideView(Grove grove)
    {
        var centre=grove.bounds.center;
        foreach(var plane in planes)
            if(plane.GetDistanceToPoint(centre)<=grove.radius) return false;
        return true;
    }

    private void DrawGroves()
    {
        Vector3 eye = view.transform.position;
        var clearance = driver ? new CarClearance(driver) : default;
        GeometryUtility.CalculateFrustumPlanes(view, planes);
        bool perspective = !view.orthographic;
        var sun=RenderSettings.sun;
        var light=sun ? -sun.transform.forward : Up;
        // Include off-screen crowns if the sun projects them into view.
        var cast=-light/Max(.15f,light.y);
        bool harbour = InTown(U(eye.x),V(eye.z)) && eye.y < 12;
        if(harbour && perspective) IndexWalls(eye);
        bool refresh = (eye - lastTrunks).sqrMagnitude > 36;
        int colliders = 0;
        SubmittedTrees = HiddenTrees = 0;
        foreach (var grove in groves)
        {
            if(perspective && grove.hidden) continue;
            float gap = grove.bounds.SqrDistance(eye);
            if (gap > 130*130 && !GeometryUtility.TestPlanesAABB(planes, grove.bounds)) continue;
            bool inside=gap>130*130 && InsideView(grove);
            for(int index=0;index<grove.trees.Count;index++)
            {
                var plant=grove.trees[index];
                bool bush = plant.species == 3;
                float d = (plant.root - eye).sqrMagnitude;
                if (refresh && !bush && d < 2304 && colliders < trunks.Count)
                {
                    var c = trunks[colliders++];
                    c.center = plant.root + Up * 2; c.height = 5; c.radius = plant.height * .019f;
                    c.enabled = true;
                }
                var bounds=grove.silhouettes[index];
                if (d < 130*130)
                {
                    var projected=bounds;
                    projected.center+=cast*(plant.height+3);
                    bounds.Encapsulate(projected);
                }
                if (!inside && !GeometryUtility.TestPlanesAABB(planes,bounds)) continue;
                float extent = plant.height * (bush ? 1.65f : .78f);
                if (perspective && d > 130 * 130 &&
                    (grove.visibility[index].Occluded(island,eye,bounds) ||
                     (harbour && BehindShop(eye,plant.root,extent,plant.height))))
                {
                    HiddenTrees++;
                    continue;
                }
                float detail=bush ? 12+quality*2 : plant.height*(2.8f+.57f*quality);
                int pass = d < detail*detail ? 0 : d < 130 * 130 ? 1 : 2;
                var model = models[plant.model, pass];
                var pose = grove.poses[index];
                if (bush && !clearance.Fit(ref pose, model.reach)) continue;
                model.Add(pose,pass<2 || bounds.SqrDistance(eye)<=lastReach*lastReach);
                SubmittedTrees++;
            }
        }
        if (refresh)
        {
            lastTrunks = eye;
            for (int i = colliders; i < trunks.Count; i++) if (trunks[i].enabled) trunks[i].enabled = false;
        }
        for (int model = 0; model < ModelCount; model++)
            for (int pass = 0; pass < 3; pass++) models[model, pass].Flush();
        DrawGrass(eye, clearance);
        DrawHarbourFlowers(eye);
    }

}
