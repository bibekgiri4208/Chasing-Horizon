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
    // One unchanging silhouette per species. Only the outline and shadow
    // passes have a shorter reach, after their shader fades finish.
    private readonly TreeDraw[,] models = new TreeDraw[4, 3];
    private const float InkReach = 76;
    private static readonly Unity.Profiling.ProfilerMarker Trees = new("Island.Vegetation");
    internal int SubmittedTrees { get; private set; }
    internal int HiddenTrees { get; private set; }

    private sealed class TreeDraw
    {
        internal readonly Mesh mesh;
        private readonly float scale;
        private readonly Matrix4x4[] batch = new Matrix4x4[500];
        private RenderParams color, outline;
#if UNITY_EDITOR
        internal void PreviewCamera(Camera camera) => color.camera = outline.camera = camera;
#endif
        private int count;
        internal TreeDraw(Camera view, Mesh tree, Material leaves, Material stroke, bool near)
        {
            mesh = tree; scale = 1 / tree.bounds.max.y;
            color = new RenderParams(leaves)
            {
                camera = view,
                lightProbeUsage = LightProbeUsage.Off,
                receiveShadows = true,
                shadowCastingMode = near ? ShadowCastingMode.On : ShadowCastingMode.Off
            };
            if (stroke) outline = new RenderParams(stroke) { camera = view, lightProbeUsage = LightProbeUsage.Off };
        }
        internal void Add(in Plant plant)
        {
            float h = plant.height * scale;
            batch[count++] = Matrix4x4.TRS(plant.root, plant.turn, new Vector3(h * .92f, h, h * .92f));
            if (count == batch.Length) Flush();
        }
        internal void Flush()
        {
            if (count == 0) return;
            if (SystemInfo.supportsInstancing)
            {
                Graphics.RenderMeshInstanced(color, mesh, 0, batch, count);
                if (outline.material) Graphics.RenderMeshInstanced(outline, mesh, 0, batch, count);
            }
            else for (int i = 0; i < count; i++)
            {
                Graphics.RenderMesh(color, mesh, 0, batch[i]);
                if (outline.material) Graphics.RenderMesh(outline, mesh, 0, batch[i]);
            }
            count = 0;
        }
    }

    // The showcase maples store separate vertices on almost every leaf
    // triangle. This shader uses the species palette for leaves, so share
    // their corners, retaining the original silhouette and baked shading.
    // Work on a local copy: Touge and the menu keep their authored normals.
    private Mesh IndexedMaple(Mesh original)
    {
        if (!original.isReadable || !original.HasVertexAttribute(VertexAttribute.TexCoord0) ||
            !original.HasVertexAttribute(VertexAttribute.Color) || !original.HasVertexAttribute(VertexAttribute.Normal))
            return original;
        var positions = original.vertices;
        var shading = original.normals;
        var masks = original.uv;
        var tint = original.colors32;
        var triangles = original.triangles;
        var corners = new Dictionary<(Vector3Int, byte), int>(5000);
        var remap = new int[positions.Length];
        var counts = new int[positions.Length];
        int count = 0;
        for (int i = 0; i < positions.Length; i++)
        {
            var key = (Vector3Int.RoundToInt(positions[i]*10000),tint[i].a);
            if (!corners.TryGetValue(key,out int index))
            {
                corners.Add(key,index = count++);
                positions[index] = positions[i];
                tint[index] = tint[i];
                shading[index] = shading[i];
                masks[index] = masks[i];
            }
            else
            {
                shading[index] += shading[i];
                masks[index] += masks[i];
            }
            counts[index]++;
            remap[i] = index;
        }
        for (int i = 0; i < count; i++)
        {
            shading[i].Normalize();
            masks[i] /= counts[i];
        }
        for (int i = 0; i < triangles.Length; i++) triangles[i] = remap[triangles[i]];
        var result = Own(new Mesh { name = original.name + " (coast)" });
        result.SetVertices(positions,0,count);
        result.SetNormals(shading,0,count);
        result.SetColors(tint,0,count);
        result.SetUVs(0,masks,0,count);
        result.SetTriangles(triangles,0);
        result.UploadMeshData(true);
        return result;
    }

    private IEnumerable<int> Forest()
    {
        // Use the authored tree even at the opposite side of a bay.
        var garden = IndexedMaple(tougeMaples[0]);
        yield return 0;
        var maple = IndexedMaple(tougeMaples[1]);
        yield return 0;
        for (int species = 0; species < 4; species++)
        {
            var shape = species == 3 ? Scrub() : species == 1 ? maple : garden;
            var leaves = species == 2 ? blossom : canopy;
            models[species, 0] = new TreeDraw(view, shape, leaves, ink, true);
            models[species, 1] = new TreeDraw(view, shape, leaves, null, true);
            models[species, 2] = new TreeDraw(view, shape, leaves, null, false);
        }
        var random = new System.Random(6841);
        float Roll() => (float)random.NextDouble();
        // Share spacing across grove boundaries. Scrub can grow beneath the
        // outer canopy, but two large trees need separate root zones.
        var occupied = new Dictionary<Vector2Int, List<Plant>>();
        bool Reserve(Plant candidate)
        {
            var p = candidate.root;
            var key = new Vector2Int(FloorToInt(p.x/12), FloorToInt(p.z/12));
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    if (!occupied.TryGetValue(key + new Vector2Int(i,j), out var neighbours)) continue;
                    foreach (var other in neighbours)
                    {
                        float dx = p.x - other.root.x, dz = p.z - other.root.z;
                        float spacing = candidate.species == 3 || other.species == 3
                            ? 1.75f : (candidate.height + other.height) * .31f;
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
                for (int i = 0; i < 1024; i++)
                {
                    float u = x + (i % 32 + Roll()) * 4, v = z + (i / 32 + Roll()) * 4;
                    int id = Index(u, v);
                    float gap = island.clearance[id];
                    if (gap < 3 || island.elevation[id] < 3) continue;
                    bool port = u < -208 && Abs(v + 126) < 77;
                    if (port || (u < -294 && Abs(v - 149) < 26)) continue;
                    bool bank = island.seaward[id];
                    if (bank && (v > 110 && Abs(u + 55) < 145 || gap > 12)) continue;
                    float density = PerlinNoise(u * .019f + 51, v * .019f + 29);
                    bool bush = gap < 6 || (gap < 12 && Roll() < .25f);
                    if (bank && !bush && !(u < -262 && v > 170 || v < -205 && u < 0)) continue;
                    float chance = bush ? .46f : Lerp(.075f, .66f, Fade(.29f,.71f,density));
                    if (Roll() > chance) continue;
                    bool pink = (u < -170 && v < 215 || v > 130 && u < 85 || v < -190 && u < 22)
                        && gap < 23 && Roll() < .75f;
                    int species = bush ? 3 : pink ? 2 : i % 2;
                    float height = bush ? .6f + Roll() * .92f : 7 + Roll() * (gap < 12 ? 3 : 8);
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
                if (x == -256 && z is -256 or -128)
                    foreach (int at in HarbourTrees)
                        if (at >= z && at < z + 128) PlantAtHarbour(grove, at);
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
    private static readonly int[] HarbourTrees = { -164, -151, -105, -64 };

    private void PlantAtHarbour(Grove grove, int z)
    {
        var p = new Vector3(-248.8f,4,z);
        if (island.SteepestGrade(p.x,p.z,2) > .50f) return;
        if (grove.trees.Count == 0) grove.bounds = new Bounds(p,Vector3.zero);
        grove.bounds.Encapsulate(p);
        grove.trees.Add(new Plant { root=p, height=10.4f, species=2, turn=Quaternion.Euler(0,z*31,0) });
    }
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
        bool harbour = eye.x < -247 && eye.x > -300 && Abs(eye.z+126) < 130 && eye.y < 12;
        bool refresh = (eye - lastTrunks).sqrMagnitude > 36;
        int colliders = 0;
        SubmittedTrees = HiddenTrees = 0;
        foreach (var grove in groves)
        {
            float gap = grove.bounds.SqrDistance(eye);
            if (gap > 6400 && !GeometryUtility.TestPlanesAABB(planes, grove.bounds)) continue;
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
                        if (planes[i].GetDistanceToPoint(centre) < -radius) { seen = false; break; }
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
                float stroke = InkReach + plant.height * 1.3f;
                int pass = d < stroke * stroke ? 0 : d < 130 * 130 ? 1 : 2;
                models[plant.species, pass].Add(plant);
                SubmittedTrees++;
            }
        }
        if (refresh)
        {
            lastTrunks = eye;
            for (int i = colliders; i < trunks.Count; i++) if (trunks[i].enabled) trunks[i].enabled = false;
        }
        for (int species = 0; species < 4; species++)
            for (int pass = 0; pass < 3; pass++) models[species, pass].Flush();
    }

    private Mesh Scrub()
    {
        var m = new AlpineMesh();
        const int count = 8;
        Color leaf = new Color32(121, 152, 75, 64);
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2 * PI / count + .34f;
            Crown(m, Radial(angle) * .78f + Up * (.39f + .2f * Sin(i*7)), .84f, .69f, leaf, 6, angle);
        }
        var mesh = Own(m.ToMesh("Coastal scrub"));
        var mask = new Vector2[mesh.vertexCount];
        var normals = mesh.normals;
        for (int i = 0; i < mask.Length; i++) mask[i] = new Vector2(0, Clamp01(.23f - .47f * normals[i].y));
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
