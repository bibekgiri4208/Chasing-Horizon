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
        internal int species;
    }
    private sealed class Grove
    {
        internal Bounds bounds;
        internal readonly List<Plant> trees = new();
    }
    private readonly List<Grove> groves = new();
    private readonly Plane[] planes = new Plane[6];
    private readonly List<CapsuleCollider> trunks = new();
    private Vector3 lastTrunks = new(10000, 0, 0);
    private const int TreeTypes=3, TreeVariants=2, ShrubModel=TreeTypes*TreeVariants;
    private readonly TreeDraw[,] models = new TreeDraw[ShrubModel+1, 3];
    private static readonly Unity.Profiling.ProfilerMarker Trees = new("Island.Vegetation");
    internal int SubmittedTrees { get; private set; }
    internal int HiddenTrees { get; private set; }

    private sealed class TreeDraw
    {
        internal readonly Mesh mesh;
        private readonly float scale;
        private readonly Matrix4x4[] batch = new Matrix4x4[500];
        private RenderParams color;
#if UNITY_EDITOR
        internal void PreviewCamera(Camera camera) => color.camera = camera;
#endif
        private int count;
        internal TreeDraw(Camera view, Mesh tree, Material leaves, bool near,float referenceHeight=0)
        {
            mesh = tree; scale = 1 / (referenceHeight>0 ? referenceHeight : tree.bounds.max.y);
            color = new RenderParams(leaves)
            {
                camera = view,
                lightProbeUsage = LightProbeUsage.Off,
                receiveShadows = true,
                shadowCastingMode = near ? ShadowCastingMode.On : ShadowCastingMode.Off
            };
        }
        internal void Add(in Plant plant)
        {
            float h = plant.height * scale;
            Add(Matrix4x4.TRS(plant.root, plant.turn, new Vector3(h * .92f, h, h * .92f)));
        }
        internal void Add(in Matrix4x4 matrix)
        {
            batch[count++] = matrix;
            if (count == batch.Length) Flush();
        }
        internal void Flush()
        {
            if (count == 0) return;
            if (SystemInfo.supportsInstancing)
                Graphics.RenderMeshInstanced(color, mesh, 0, batch, count);
            else for (int i = 0; i < count; i++)
                Graphics.RenderMesh(color, mesh, 0, batch[i]);
            count = 0;
        }
    }

    private IEnumerable<int> Forest()
    {
        for (int variant=0;variant<TreeVariants;variant++)
        for (int species = 0; species < TreeTypes; species++)
        {
            var tree=GrowTree(species,variant);
            var leaves=species==2 ? blossom : species==0 ? treeMaterial : cedar;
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
        var shrub=Scrub();
        for(int lod=0;lod<3;lod++) models[ShrubModel,lod]=new TreeDraw(view,shrub,scrub,lod<2);
        var random = new System.Random(6841);
        float Roll() => (float)random.NextDouble();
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
                    if (grove.trees.Count == 0) grove.bounds = new Bounds(root,Vector3.zero);
                    grove.bounds.Encapsulate(root);
                    grove.trees.Add(plant);
                }
                foreach (var p in HarbourTrees)
                {
                    if (p.x<x || p.x>=x+128 || p.z<z || p.z>=z+128) continue;
                    float angle=p.z*.37f+p.x;
                    GardenPlant(p,8.7f+1.7f*Sin(angle),Cos(angle)>.42f ? 0 : 2);
                    for(int j=0;j<3;j++)
                        GardenPlant(p+Radial(angle+j*.92f)*(3.4f+j*.51f),.94f+.23f*Sin(angle+j),3);
                }
                void GardenPlant(Vector3 p,float height,int species)
                {
                    bool bush=species==3;
                    float radius=height*(bush ? .82f : .19f);
                    if(island.clearance[Index(p.x,p.z)]<1.65f+height*(bush ? 1.55f : .76f) ||
                        island.SteepestGrade(p.x,p.z,radius)>(bush ? .60f : .50f) ||
                        !ClearOfStones(p,radius+.35f)) return;
                    p.y=island.Ground(p.x,p.z);
                    if(p.y<3.2f) return;
                    float reach=bush ? 2.3f : height*.72f;
                    foreach(var building in shopWalls)
                        if(building.SqrDistance(p)<reach*reach) return;
                    var plant=new Plant {root=p-Up*height*(bush ? .18f : .022f),height=height,
                        species=species,turn=Quaternion.Euler(0,p.z*31,0)};
                    if(!Reserve(plant)) return;
                    if(grove.trees.Count==0) grove.bounds=new Bounds(p,Vector3.zero);
                    grove.bounds.Encapsulate(p);
                    grove.trees.Add(plant);
                }
                grove.bounds.Expand(50);
                if (grove.trees.Count > 0) groves.Add(grove);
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
    private static readonly Vector3[] HarbourTrees = {
        Point(458,704),Point(474,766),Point(485,777),Point(506,415),
        Point(524,567),Point(537,608),Point(534,651),Point(520,661),Point(453,562),
        Point(480,609),Point(480,594),Point(481,573),Point(479,558),Point(500,584),
        Point(501,605),Point(506,591),Point(499,628),Point(481,638),Point(499,653),
        Point(536,556),Point(558,566),Point(559,585),Point(524,600),Point(512,611),
        Point(481,718),Point(461,733),Point(456,753),Point(483,747),Point(505,677),
        Point(464,529),Point(479,513),Point(533,451),Point(490,406),Point(513,425) };

    private void LateUpdate()
    {
        if (!Ready) return;
        using (Trees.Auto()) DrawGroves();
    }

    // Near the quay, the first row of buildings hides much of the hillside.
    // Only reject a tree if its entire projected cross-section passes through
    // the solid shop body. Avoid relying on roof, balcony or awning geometry.
    private bool BehindShop(Vector3 eye, Vector3 root, float radius, float height)
    {
        var delta = root - eye;
        foreach (var wall in shopWalls)
        {
            var centre = wall.center;
            var half = wall.extents;
            float t = Abs(delta.x) > Abs(delta.z) ? (centre.x-eye.x)/delta.x : (centre.z-eye.z)/delta.z;
            if (t <= 0 || t >= 1) continue;
            float spread = t*radius + .1f;
            var crossing = eye + delta*t - centre;
            if (Abs(crossing.x)+spread < half.x && Abs(crossing.z)+spread < half.z &&
                crossing.y - t*height*(radius > height ? .65f : .04f) > -half.y &&
                crossing.y + t*height < half.y) return true;
        }
        return false;
    }

    private void DrawGroves()
    {
        Vector3 eye = view.transform.position;
        GeometryUtility.CalculateFrustumPlanes(view, planes);
        bool perspective = !view.orthographic;
        var sun=RenderSettings.sun;
        var light=sun ? -sun.transform.forward : Up;
        // Include off-screen crowns if the sun projects them into view.
        var cast=-light/Max(.15f,light.y);
        bool harbour = InTown(U(eye.x),V(eye.z)) && eye.y < 12;
        bool refresh = (eye - lastTrunks).sqrMagnitude > 36;
        int colliders = 0;
        SubmittedTrees = HiddenTrees = 0;
        foreach (var grove in groves)
        {
            float gap = grove.bounds.SqrDistance(eye);
            if (gap > 130*130 && !GeometryUtility.TestPlanesAABB(planes, grove.bounds)) continue;
            foreach (var plant in grove.trees)
            {
                bool bush = plant.species == 3;
                float d = (plant.root - eye).sqrMagnitude;
                if (refresh && !bush && d < 2304 && colliders < trunks.Count)
                {
                    var c = trunks[colliders++];
                    c.center = plant.root + Up * 2; c.height = 5; c.radius = plant.height * .019f;
                    c.enabled = true;
                }
                if (d > 32 * 32)
                {
                    var centre = plant.root + Up * (plant.height * .5f);
                    float radius = plant.height * (bush ? 1.7f : 1.02f) + 3;
                    bool seen = true;
                    for (int i = 0; i < 6; i++)
                    {
                        float reach=d<130*130 ? Max(0,Vector3.Dot(planes[i].normal,cast)*plant.height) : 0;
                        if (planes[i].GetDistanceToPoint(centre) < -radius-reach) { seen = false; break; }
                    }
                    if (!seen) continue;
                    float extent = plant.height * (bush ? 1.65f : .78f);
                    if (perspective && d > 130 * 130 &&
                        (island.HiddenByRidge(eye,plant.root,plant.height,extent) ||
                         (harbour && BehindShop(eye,plant.root,extent,plant.height))))
                    {
                        HiddenTrees++;
                        continue;
                    }
                }
                float detail=plant.height*(2.8f+.57f*quality);
                int pass = d < detail*detail ? 0 : d < 130 * 130 ? 1 : 2;
                int model=bush ? ShrubModel : plant.species+TreeTypes*(FloorToInt(plant.height*9)%TreeVariants);
                models[model, pass].Add(plant);
                SubmittedTrees++;
            }
        }
        if (refresh)
        {
            lastTrunks = eye;
            for (int i = colliders; i < trunks.Count; i++) if (trunks[i].enabled) trunks[i].enabled = false;
        }
        for (int model = 0; model <= ShrubModel; model++)
            for (int pass = 0; pass < 3; pass++) models[model, pass].Flush();
        DrawGrass(eye);
    }

    private Mesh Scrub()
    {
        var m = new AlpineMesh();
        Color leaf = new Color32(121, 152, 75, 64);
        Crown(m,Up*.68f,.83f,.72f,leaf,7,.15f);
        for (int i = 0; i < 11; i++)
        {
            float angle = i * 2.4f;
            var axis=Radial(angle);
            float radius=.5f+.12f*Sin(i*4.7f);
            var lobe=axis*(.48f+i*.056f)+Up*(.72f-.033f*i+.19f*Sin(i*7));
            Crown(m,lobe,radius,radius*1.15f,leaf,6,angle);
            Crown(m,lobe+axis*.29f+Up*(radius*.56f),radius*.52f,radius*.57f,leaf,5,angle+.7f);
        }
        var mesh = Own(m.ToMesh("Coastal scrub"));
        var mask = new Vector2[mesh.vertexCount];
        var normals = mesh.normals;
        var positions=mesh.vertices;
        for (int i = 0; i < mask.Length; i++)
            mask[i] = new Vector2(0, Clamp01(.63f - .28f*positions[i].y - .25f*normals[i].y));
        mesh.uv = mask;
        return mesh;
    }

    private static void Crown(AlpineMesh m, Vector3 p, float radius, float height, Color color, int sides, float angle)
    {
        Vector3 Rim(int j)
        {
            float t = angle + (j % sides) * 2 * PI / sides;
            return Radial(t) * (radius * (1 + .13f * Sin(3 * t + angle))) + Up * (height * .2f * Cos(2 * t));
        }
        for (int i = 0; i < sides; i++)
        {
            Vector3 a = Rim(i), b = Rim(i + 1);
            Vector3 l = p + a - Up * height * .24f, r = p + b - Up * height * .24f;
            Vector3 u = p + a * .76f + Up * height * .52f, v = p + b * .76f + Up * height * .52f;
            m.Quad(l, u, v, r, color);
            m.Triangle(u, p + Up * height, v, color);
            m.Triangle(r, p - Up * height, l, color);
        }
    }
}
