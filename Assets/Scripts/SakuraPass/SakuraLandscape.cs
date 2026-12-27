using System.Collections;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    [Header("Sakura Pass (finite course)")]
    public bool sakuraPass;
    private const float SpringPadWidth = 13;
    private const int West = -2, East = 4, South = -1, North = 10;

    private bool SpringTileHasCollision(Vector3 corner)
    {
        // The controller recovers at 100 m lateral. Include every tile it can
        // reach, with room for the car and the distance between path knots.
        foreach (var sample in path.Samples)
        {
            Vector3 p = sample.position - corner;
            float dx = p.x - Mathf.Clamp(p.x, 0, TileSize);
            float dz = p.z - Mathf.Clamp(p.z, 0, TileSize);
            if (dx * dx + dz * dz < 108 * 108) return true;
        }
        return false;
    }

    private float LaneHalfWidth(double d)
    {
        if (!sakuraPass) return roadHalfWidth;
        float pad = Mathf.Max(1 - Mathf.InverseLerp(23, 38, (float)d),
            Mathf.InverseLerp(-28, -9, (float)(d - FinishDistance)));
        return Mathf.SmoothStep(roadHalfWidth, SpringPadWidth, pad);
    }

    private static float SpringHills(float x, float z)
    {
        float Hill(float cx, float cz, float rx, float rz)
        {
            float u = (x - cx) / rx, v = (z - cz) / rz;
            return Mathf.Exp(-u * u - v * v);
        }
        // A saddle behind the orchard, a long southern spur, and the open
        // basin on its north face. The two switchbacks cut across this slope.
        float y = 87 + 40 * Hill(86, 436, 310, 152) - 23 * Hill(180, 769, 360, 175)
            + 38 * Hill(-175, 368, 90, 240) + 30 * Hill(150, 270, 95, 150)
            - 24 * Hill(430, 550, 115, 290) + 24 * Hill(466, 1060, 120, 156);
        y += 9 * Mathf.Sin(x * .016f + z * .004f) * Mathf.Cos(z * .021f)
            + 14 * (Mathf.PerlinNoise(42 + x * .008f, 31 + z * .008f) - .5f);
        return y;
    }

    private float SpringGround(Vector3 p, float lateral, float plane, double station)
    {
        float natural = SpringHills(p.x, p.z);
        float edge = lateral - LaneHalfWidth(station);
        float t = Mathf.InverseLerp(2, station > 640 && station < 1160 ? 14 : 22, edge);
        // Cut a level shelf at the paddocks and keep the outer wheel track
        // on the same bank as the asphalt. Reach natural ground before
        // switching nearest branches at the apex of either hairpin.
        return HillsideShelf(p, Mathf.SmoothStep(plane, natural, t), lateral);
    }

    private void PrepareSpringSites()
    {
#if UNITY_EDITOR
        HillsideFootings.Clear();
#endif
        hillside.Clear();
        tougeTreeShadows.Clear();
        tougeShadowBins.Clear();
        tougeShadeCache.Clear();
        tougeGrassRoots.Clear();
        tougeBushes.Clear();
        tougeTreeInkLayer = LayerMask.NameToLayer("Touge Tree Ink");
        PrepareForestSun();
        void SiteAt(float x, float z, float yaw, Clearing style, Paint tint, float radius = 8)
        {
            hillside.Add(new Site {
                centre = new Vector3(x, SpringHills(x, z), z), rotation = Quaternion.Euler(0, yaw, 0),
                style = style, paint = tint, radius = radius,
                district = style == Clearing.Flowers ? District.WildMeadows : District.CedarHollow
            });
        }
        SiteAt(69, 155, 65, Clearing.TeaHouse, Paint.Honey);
        SiteAt(174, 810, -80, Clearing.Chalet, Paint.Spruce);
        SiteAt(148, 828, -115, Clearing.Lodge, Paint.Rowan);
        SiteAt(-19, 63, 7, Clearing.Flowers, Paint.Spruce, 12);
        SiteAt(71, 191, 62, Clearing.Flowers, Paint.Honey, 10);
        SiteAt(271, 789, 65, Clearing.Flowers, Paint.Blueberry, 12);
        SiteAt(177, 868, 35, Clearing.Flowers, Paint.Spruce, 13);
        SiteAt(286, 962, 10, Clearing.Flowers, Paint.Honey, 11);
    }

    private IEnumerator BuildSakuraPass(bool background)
    {
        const int count = (North - South) * (East - West);
        for (int z = South; z < North; z++)
            for (int x = West; x < East; x++)
            {
                var key = new Vector2Int(x, z);
                foreach (var step in Steps(BuildMeadowSteps(key, go => tiles.Add(key, go), background)))
                    yield return step;
                StartupProgress = .50f + .24f * tiles.Count / count;
            }
        StartupStage = "Building mountain panorama";
        foreach (var step in Steps(SpringSkyline())) yield return step;
        StartupProgress = .78f;
        StartupStage = "Building hillside and groves";
        foreach (var step in Steps(BuildHillsideSteps())) yield return step;
        foreach (var step in Steps(SpringGroves())) yield return step;
        StartupProgress = .87f;
        StartupStage = "Preparing roadside";
        foreach (var step in Steps(BuildTougeFurnitureSteps(background))) yield return step;
        foreach (var step in Steps(SpringRoadside(background))) yield return step;
        foreach (var step in Steps(BuildTougeVergeVegetationSteps())) yield return step;
        foreach (var step in Steps(SpringPetals())) yield return step;
        StartupProgress = .92f;
        StartupStage = "Setting up festival";
        foreach (var step in Steps(SpringFestival(false))) yield return step;
        foreach (var step in Steps(SpringFestival(true))) yield return step;
        StartupProgress = .96f;
        StartupStage = "Shading terrain";
        foreach (var step in Steps(FinishTougeArtSteps())) yield return step;
        ClearGradingCache();
        meshBuilders.Clear();
    }

    // At valley scale the paint and rail ink are subpixel. Keep the actual
    // road, silver rail and their collision intact across every switchback.
    private static void CullSpringDetail(Transform batch)
    {
        if (!batch) return;
        var group = batch.gameObject.AddComponent<LODGroup>();
        // The road chunk stays inactive until its collider has been cooked.
        group.SetLODs(new[] { new LOD(.2f, batch.GetComponentsInChildren<MeshRenderer>(true)) });
        group.RecalculateBounds();
        group.size = 32;
    }

    private IEnumerator SpringSkyline()
    {
        // Stitch the silhouette rings to the exact meadow lattice. Split the
        // distant spine into spurs rather than extruding flat vertical panels.
        Vector3 Corner(int i) => new Vector3((i == 0 || i == 3 ? West : East) * TileSize,
            0, (i < 2 ? South : North) * TileSize);
        Vector3 center = (Corner(0) + Corner(2)) * .5f;
        float[] spread = { 0, 34, 80, 145, 220, 320, 470, 640, 830, 990, 1140, 1300, 1550,
            1700, 1820, 1970, 2100, 2250, 2380, 2520, 2650, 2780, 2930, 3110, 3340, 3600 };
        float[] crests = { 0, 0, 4, 18, 58, 26, -24, 24, 105, 135, 103, 55, 125,
            191, 255, 223, 210, 290, 360, 437, 515, 586, 540, 440, 230, 60 };
        for (int side = 0; side < 4; side++)
        {
            Vector3 start = Corner(side), end = Corner((side + 1) % 4);
            int panels = Mathf.RoundToInt(Vector3.Distance(start, end) / 16);
            Vector3 Point(int row, float column)
            {
                Vector3 p = Vector3.Lerp(start, end, column / panels);
                if (row == 0)
                {
                    p.y = GridHeight(Mathf.RoundToInt(p.x / GroundGrid), Mathf.RoundToInt(p.z / GroundGrid));
                    return p;
                }
                Vector3 ray = (p - center).normalized;
                // Jitter the rings without moving the four shared seams.
                float d = spread[row];
                if (column > 0 && column < panels && row + 1 < spread.Length)
                    d += (spread[row + 1] - spread[row - 1]) * .14f *
                        Mathf.Sin(row * 23.34f + column * 7.97f);
                float angle = Mathf.Atan2(ray.z, ray.x);
                float shoulder = Mathf.Sin(angle * 13 + .5f) * .5f + Mathf.Sin(angle * 7) * .5f;
                p += ray * (d * (1 + .068f * shoulder));
                float folds = Mathf.PerlinNoise(77 + p.x * .0021f, 5 + p.z * .0021f) - .5f;
                float crags = Mathf.PerlinNoise(7 + p.x * .007f, 44 + p.z * .007f) - .5f;
                float peak = 1 - 2 * Mathf.Abs(Mathf.Sin(8 * angle + 1.15f * shoulder + d * .0007f));
                float alpine = Mathf.SmoothStep(0, 1, (d - 710) / 1430);
                p.y = Mathf.Lerp(SpringHills(p.x, p.z), 87, Mathf.InverseLerp(0, 440, d))
                    + crests[row] + (folds * .75f + crags * (.11f + .16f * alpine)) *
                    Mathf.Min(390, d * .20f) + (peak + shoulder * .65f) * Mathf.SmoothStep(0, 164, (d - 680) / 1900);
                return p;
            }
            var range = RentMesh();
            try
            {
                var inner = new Vector3[panels + 1];
                var outer = new Vector3[panels + 1];
                for (int i = 0; i <= panels; i++) inner[i] = Point(0, i);
                for (int row = 0; row + 1 < spread.Length; row++)
                {
                    for (int i = 0; i <= panels; i++) outer[i] = Point(row + 1, i);
                    for (int i = 0; i < panels; i++)
                    {
                        // Break up the long radial triangles. The centre of
                        // each panel carries its own relief, not a flat quad.
                        Vector3 a = inner[i], b = inner[i + 1], c = outer[i + 1], d = outer[i];
                        Vector3 m = (a + b + c + d) * .25f;
                        m.y += Mathf.Min(19, spread[row] * .009f) * Mathf.Sin(i * 13.71f + row * 8.43f);
                        if (row == 0)
                        {
                            for (int j = 0; j < 4; j++)
                                range.Triangle(Point(0, i + j * .25f), Point(0, i + (j + 1) * .25f), m, Color.white);
                        }
                        else range.Triangle(a, b, m, Color.white);
                        range.Triangle(b, c, m, Color.white);
                        range.Triangle(c, d, m, Color.white);
                        range.Triangle(d, a, m, Color.white);
                    }
                    (inner, outer) = (outer, inner);
                    yield return null;
                }
                string label = "Snowline and foothills " + side;
                foreach (var step in Steps(range.BakeSteps(label, generated, MountainMaterial,
                    false, false, maximumUploadVertices: 24000, discardCpuCopy: true))) yield return step;
            }
            finally { ReturnMesh(range); }
        }
    }
}
