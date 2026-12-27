using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private struct TougeTreeShadow
    {
        public Vector2 root;
        public float width, length;
    }

    private readonly List<TougeTreeShadow> tougeTreeShadows = new List<TougeTreeShadow>();
    private readonly Dictionary<Vector2Int, List<int>> tougeShadowBins = new Dictionary<Vector2Int, List<int>>();
    private readonly Dictionary<Vector2Int, float> tougeShadeCache = new Dictionary<Vector2Int, float>();

    private void BeginTougeArt()
    {
        tougeTreeShadows.Clear();
        tougeShadowBins.Clear();
        tougeShadeCache.Clear();
        PrepareForestSun();
        PrepareTougePaddockFrame();
        PrepareHillsideSites();
        PrepareTougeForestViews();
        tougeGrassRoots.Clear();
        tougeBushes.Clear();
    }

    private void AddTougeTreeShadow(Vector3 root, float height)
    {
        var shade = new TougeTreeShadow {
            root = new Vector2(root.x, root.z),
            width = Mathf.Max(.75f, height * .21f),
            length = Mathf.Max(2, height * forestShadowSlope * .85f)
        };
        int index = tougeTreeShadows.Count;
        tougeTreeShadows.Add(shade);
        Vector2 end = shade.root + forestShadowAxis * shade.length;
        // Cover the soft falloff as well as the narrow cast shadow. At five
        // widths the canopy term is below a single vertex-colour step.
        Vector2 spread = Vector2.one * shade.width * 5;
        Vector2 low = Vector2.Min(shade.root - spread, end - Vector2.one * shade.width);
        Vector2 high = Vector2.Max(shade.root + spread, end + Vector2.one * shade.width);
        for (int x = Mathf.FloorToInt(low.x / 32); x <= Mathf.FloorToInt(high.x / 32); x++)
            for (int z = Mathf.FloorToInt(low.y / 32); z <= Mathf.FloorToInt(high.y / 32); z++)
            {
                var key = new Vector2Int(x, z);
                if (!tougeShadowBins.TryGetValue(key, out var bin))
                    tougeShadowBins.Add(key, bin = new List<int>());
                bin.Add(index);
            }
    }

    private float TougeTreeShade(Vector3 point)
    {
        var cacheKey = new Vector2Int(Mathf.RoundToInt(point.x * 2), Mathf.RoundToInt(point.z * 2));
        if (tougeShadeCache.TryGetValue(cacheKey, out float cached)) return cached;
        float shade = 0;
        var binKey = new Vector2Int(Mathf.FloorToInt(point.x / 32), Mathf.FloorToInt(point.z / 32));
        if (tougeShadowBins.TryGetValue(binKey, out var bin))
            foreach (int index in bin)
            {
                var tree = tougeTreeShadows[index];
                Vector2 delta = new Vector2(point.x, point.z) - tree.root;
                float radiusSquared = delta.sqrMagnitude / (tree.width * tree.width);
                // The four-metre terrain lattice can miss an entire trunk.
                // Include the cooler bed of needles under the spread of the crown.
                float contact = Mathf.Exp(-radiusSquared) * .44f + Mathf.Exp(-radiusSquared * .18f) * .32f;
                float along = Vector2.Dot(delta, forestShadowAxis) / tree.length;
                float across = (-delta.x * forestShadowAxis.y + delta.y * forestShadowAxis.x) /
                    (tree.width * Mathf.Lerp(1, .12f, Mathf.Clamp01(along)));
                float cast = along < 0 || along > 1 ? 0 :
                    (1 - Mathf.SmoothStep(0, 1, Mathf.Abs(across))) *
                    (1 - Mathf.SmoothStep(.65f, 1, along)) * .42f;
                shade = Mathf.Max(shade, Mathf.Max(contact, cast));
            }
        // Wider contact shade under the eaves survives beyond the sun cascades.
        foreach (var site in hillside)
        {
            float d2 = site.PlanDistanceSquared(point);
            if (d2 > 81 || site.style == Clearing.Parking || site.style == Clearing.Flowers ||
                site.style == Clearing.Solar) continue;
            float r = site.radius;
            shade = Mathf.Max(shade, .56f * Mathf.SmoothStep(1, 0, d2 / (r*r)));
        }
        tougeShadeCache[cacheKey] = shade;
        return shade;
    }

    private IEnumerator FinishTougeArtSteps()
    {
        // The menu material already references the paired pavement textures.
        // Keep shared Alpine materials intact, including during additive loads.
        var pavement = new MaterialPropertyBlock();
        var aggregate = tougeMapleMaterial.GetTexture("_Aggregate");
        var relief = tougeMapleMaterial.GetTexture("_Relief");
        // Only track props use the extra toon bands. The parking-lot maples
        // already have their own painted shader and outline renderer.
        var filters = generated.GetComponentsInChildren<MeshFilter>(true);
        for (int index = 0; index < filters.Length; index++)
        {
            if (!sakuraPass) StartupProgress = .90f + .09f * index / filters.Length;
            var filter = filters[index];
            if (!filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
            if (borrowedTreeMeshes.Contains(filter.sharedMesh)) continue;
            if (renderer.sharedMaterial == asphaltMaterial || renderer.sharedMaterial == paintMaterial)
            {
                renderer.GetPropertyBlock(pavement);
                pavement.SetTexture("_AsphaltMap", aggregate);
                pavement.SetTexture("_RoadNormalMap", relief);
                pavement.SetFloat("_RoadRelief", 1);
                renderer.SetPropertyBlock(pavement);
                continue;
            }
            if (renderer.sharedMaterial == waterMaterial && tougeHillMaterial)
                BindTougeReflections(renderer);
            // A non-instanced override (even zero) breaks instancing on the
            // parking shader and on ink. Only the rail material needs this.
            if (renderer.sharedMaterial == PropMaterial) SetFlag(filter.transform, "_TougeToon", 1);
            if (renderer.sharedMaterial != MeadowMaterial) continue;
            SetFlag(filter.transform, "_ToonStrength", .58f);
            SetFlag(filter.transform, "_DetailStrength", 1.35f);
            SetFlag(filter.transform, "_TougeHillside", 1);
            Mesh mesh = filter.sharedMesh;
            var vertices = mesh.vertices;
            var colors = mesh.colors;
            for (int i = 0; i < vertices.Length; i++)
            {
                colors[i].b = TougeTreeShade(filter.transform.TransformPoint(vertices[i]));
                if ((i & 1023) == 1023) yield return null;
            }
            mesh.colors = colors;
            SetFlag(filter.transform, "_ForestFloorData", 1);
            yield return null;
        }
        tougeShadeCache.Clear();
        // Static bake data is not needed during driving.
        tougeTreeShadows.Clear();
        tougeShadowBins.Clear();
    }
}
