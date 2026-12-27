using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    public readonly struct TougeBush
    {
        public readonly Vector3 root;
        public readonly float size;
        public TougeBush(Vector3 root, float size) { this.root = root; this.size = size; }
    }

    private readonly List<Vector3> tougeGrassRoots = new List<Vector3>();
    private readonly List<TougeBush> tougeBushes = new List<TougeBush>();
    private readonly RaycastHit[] tougePlantHits = new RaycastHit[32];
    private static readonly float[] TougeGrassOffsets = { 1.25f, 1.95f, 2.85f, 4.1f };
    private static readonly float[] TougeBushOffsets = { 3.0f, 4.2f, 5.6f, 7.0f };
    public IReadOnlyList<Vector3> TougeGrassRoots => tougeGrassRoots;
    public IReadOnlyList<TougeBush> TougeBushes => tougeBushes;

    private IEnumerator BuildTougeVergeVegetationSteps()
    {
        // All road/verge/terrain colliders are ready. Use their actual triangles,
        // not a coarse vertex normal or an analytic height on the carved banks.
        Physics.SyncTransforms();
        var occupiedBushes = new HashSet<Vector2Int>();
        for (double start = 0; start < CourseLength; start += 64)
        {
            double end = System.Math.Min(start + 64, CourseLength);
            if (!sakuraPass) StartupProgress = .78f + .12f * (float)(start / CourseLength);
            var root = new GameObject("Touge Grounded Verge " + (int)start).transform;
            root.SetParent(generated, false);
            Vector3 origin = SampleAtDistance(start).position;
            root.position = origin;
            var grass = RentMesh();
            var bushes = RentMesh();
            try
            {
                for (double d = start + .25; d < end; d += 1.1)
                {
                    streamingOperation = "Grounding roadside grass";
                    var sample = SampleAtDistance(d);
                    for (int side = -1; side <= 1; side += 2)
                        for (int lane = 0; lane < TougeGrassOffsets.Length; lane++)
                        {
                            uint hash = ForestHash((int)(d * 10), lane * 2 + side, seed + 4621);
                            if ((hash & 255) < 24) continue; // Broken clumps, never uniform rows.
                            float lateral = roadHalfWidth + TougeGrassOffsets[lane] +
                                (((hash >> 8) & 255) / 255f - .5f) * .6f;
                            Vector3 p = sample.position + sample.Right * (side * lateral) +
                                sample.forward * ((((hash >> 16) & 255) / 255f - .5f) * .75f);
                            Nearest(p, out float clearance, out _, false);
                            if (clearance < roadHalfWidth + 1.05f || clearance > 8) continue;
                            if (!TryTougePlantGround(p, .87f, out var hit)) continue;
                            p = hit.point - Vector3.up * .025f;
                            float height = .23f + ((hash >> 24) & 255) / 255f * .24f;
                            Color green = Color.Lerp(new Color(.27f, .46f, .22f),
                                new Color(.69f, .76f, .37f), ((hash >> 16) & 255) / 255f);
                            float phase = (hash % 628) * .01f;
                            grass.GrassClump(p - origin, height, phase, green);
                            // A few sunny patches flower together. Use the
                            // grounded blade itself as the stem, in its batch.
                            float bloom = Mathf.PerlinNoise(p.x * .12f + 93, p.z * .12f + 41);
                            if (bloom > .56f && (hash & 1) == 0)
                                TougeWildflower(grass, p - origin, height, phase, bloom > .65f);
                            tougeGrassRoots.Add(p);
                        }
                    yield return null;
                }
                for (double d = start + 3; d < end; d += 5.4)
                {
                    streamingOperation = "Seating shrubs on gentle ground";
                    var sample = SampleAtDistance(d);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        uint hash = ForestHash((int)(d * 10), side, seed + 8743);
                        if ((hash & 255) < 45) continue;
                        float size = .65f + ((hash >> 8) & 255) / 255f * .45f;
                        float radius = size * 1.1f + .08f;
                        for (int attempt = 0; attempt < TougeBushOffsets.Length; attempt++)
                        {
                            int lane = (attempt + (int)((hash >> 24) & 3)) % TougeBushOffsets.Length;
                            float lateral = roadHalfWidth + TougeBushOffsets[lane] +
                                (((hash >> 16) & 255) / 255f - .5f) * .7f;
                            Vector3 p = sample.position + sample.Right * (side * lateral);
                            Nearest(p, out float clearance, out _, false);
                            if (clearance < roadHalfWidth + VergeWidth + radius || clearance > 10.5f) continue;
                            var cell = new Vector2Int(Mathf.FloorToInt(p.x / 2.5f), Mathf.FloorToInt(p.z / 2.5f));
                            if (occupiedBushes.Contains(cell)) continue;
                            if (!TryTougeBushGround(p, size, out Vector3 seated)) continue;
                            bushes.Bush(seated - origin, size, (hash % 628) * .01f,
                                Color.Lerp(new Color(.33f, .46f, .26f), new Color(.57f, .63f, .32f),
                                    ((hash >> 24) & 255) / 255f));
                            tougeBushes.Add(new TougeBush(seated, size));
                            occupiedBushes.Add(cell);
                            break;
                        }
                    }
                    yield return null;
                }
                // Existing opaque blade/shrub geometry and materials, no plant
                // colliders, shadow casters, per-plant objects or runtime updates.
                foreach (var step in Steps(grass.BakeSteps("Touge Dense Verge Grass", root, GrassMaterial,
                    false, false, maximumUploadVertices: 12288, discardCpuCopy: true))) yield return step;
                CullDistantGrass(root);
                foreach (var step in Steps(bushes.BakeSteps("Touge Grounded Alpine Shrubs", root, FoliageMaterial,
                    false, false, maximumUploadVertices: 12288, discardCpuCopy: true))) yield return step;
            }
            finally { ReturnMesh(bushes); ReturnMesh(grass); }
        }
    }

    // Tiny blades and garden flowers used to draw all the way across the
    // valley. Cull each batch around its own centre (~130 m at PC settings),
    // leaving the meadow surface and larger shrubs visible behind it.
    private static void CullDistantGrass(Transform root)
    {
        foreach (var batch in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var group = batch.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.2f,new Renderer[] {batch}) });
            group.localReferencePoint = batch.localBounds.center;
            group.size = 15;
        }
    }

    private static void TougeWildflower(AlpineMesh mesh, Vector3 root, float height, float phase, bool gold)
    {
        Vector3 lean = new Vector3(Mathf.Cos(phase), 0, Mathf.Sin(phase));
        float h = height * .72f;
        Vector3 center = root + lean * (.055f + h * .34f) + Vector3.up * h;
        Color petals = gold ? new Color(1, .72f, .18f) : new Color(1, .98f, .82f);
        for (int i = 0; i < 5; i++)
        {
            float a = phase + i * Mathf.PI * .4f;
            Vector3 radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 edge = center + radial * .064f + Vector3.up * (.032f - .026f * Vector3.Dot(radial, lean));
            Vector3 width = Vector3.Cross(radial, Vector3.up) * .032f;
            mesh.Triangle(center, edge + width, edge - width, petals);
            mesh.Triangle(center, edge - width, edge + width, petals * .85f);
        }
    }

    private bool TryTougePlantGround(Vector3 p, float minimumUp, out RaycastHit ground)
    {
        ground = default;
        if ((!sakuraPass && InTougePaddock(p, 1)) || InHillsideClearing(p, -.5f)) return false;
        var water = LandscapeWater(p.x, p.z);
        if (water.shoreDistance < 12) return false;
        float field = TerrainMeshHeight(p.x, p.z);
        float top = Mathf.Max(p.y, field) + 4;
        int count = Physics.RaycastNonAlloc(new Vector3(p.x, top, p.z), Vector3.down,
            tougePlantHits, top - Mathf.Min(p.y, field) + 8, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var hit = tougePlantHits[i];
            if (hit.collider.gameObject.scene != gameObject.scene || hit.collider.attachedRigidbody ||
                hit.distance >= nearest) continue;
            nearest = hit.distance; ground = hit;
        }
        return ground.collider && ground.normal.y >= minimumUp &&
            TireEffectSurface.Resolve(ground.collider) == TireEffectSurface.Kind.Grass;
    }

    private bool TryTougeBushGround(Vector3 p, float size, out Vector3 seated)
    {
        seated = default;
        if (!TryTougePlantGround(p, .985f, out var center)) return false;
        float low = center.point.y, high = low;
        float radius = size * 1.1f + .08f;
        // Check the WHOLE lobe footprint. A flat centre alone can leave a bush
        // floating over a cut bank, straddling a ledge or embedded in a slope.
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * .25f;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
            if (!TryTougePlantGround(center.point + offset, .985f, out var edge)) return false;
            low = Mathf.Min(low, edge.point.y); high = Mathf.Max(high, edge.point.y);
        }
        if (high - low > size * .3f) return false;
        seated = center.point - Vector3.up * (size * .04f);
        return true;
    }
}
