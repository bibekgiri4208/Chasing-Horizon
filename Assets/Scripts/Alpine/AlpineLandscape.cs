using System;
using System.Collections.Generic;
using UnityEngine;

// Stateless logical-world fields: tiles, road chunks and rebases all query the
// same watersheds. No chunk-local random water decisions or retained objects.
public static class AlpineLandscape
{
    public const double WatershedLength = 1280;
    public const double LakeSpacing = 640;
    public const float RiverGrade = .035f;
    private const float RoadCrossSlope = .035f;

    public struct Water
    {
        public float shoreDistance, level;
        public bool river;
        public Vector2 flow;
        public Vector2 streamUV;
    }

    public static float Hash(int seed, int band, uint salt)
    {
        uint h = unchecked((uint)seed * 747796405u + (uint)band * 2891336453u + salt);
        h = (h ^ (h >> 16)) * 2246822519u;
        h = (h ^ (h >> 13)) * 3266489917u;
        return (h ^ (h >> 16)) / (float)uint.MaxValue;
    }

    public struct Region
    {
        public double riverZ, lakeZ, lakeAnchorZ;
        public float bridgeX, riverWidth, phase, lakeX, lakeRadiusX, lakeRadiusZ, lakeSide, lakeAnchorX, lakeLevel;
        public bool lake, lakeFirst;
        public float BridgeHalfLength => riverWidth + 5f;
        public double RiverCenter(double x) => riverZ + 22 * (Math.Sin(x * .009 + phase) -
            Math.Sin(bridgeX * .009 + phase)) + 4 * (Math.Sin(x * .023 + phase * 2) - Math.Sin(bridgeX * .023 + phase * 2));
        public float CoastX(float t) => lakeX - lakeSide * (lakeRadiusX * .65f +
            (lakeRadiusX * .35f + 14) * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 2));
    }

    public static float CorridorX(double z, int seed)
    {
        double phase = Hash(seed, 0, 233) * Math.PI * 2;
        return (float)(82 * (Math.Sin(z * .0018 + phase) - Math.Sin(phase)) +
            26 * Math.Sin(z * .004));
    }

    private static readonly Region[] regionCache = new Region[64];
    private static readonly int[] regionSeeds = new int[64], regionBands = new int[64];
    private static readonly bool[] regionValid = new bool[64];
    private static readonly Region[] riverCache = new Region[64];
    private static readonly int[] riverSeeds = new int[64], riverBands = new int[64];
    private static readonly bool[] riverValid = new bool[64];
    private sealed class LayoutCell
    {
        public double z;
        public List<Vector2> points;
    }
    private static readonly List<LayoutCell> lakeLayout = new List<LayoutCell>(64);
    private static int layoutSeed, layoutCell;
    private static double layoutEnd;

    private static Region RiverPlan(int seed, int band)
    {
        int slot = (int)(unchecked((uint)seed * 397u ^ (uint)band) & 63);
        if (riverValid[slot] && riverSeeds[slot] == seed && riverBands[slot] == band) return riverCache[slot];
        double riverZ = band * WatershedLength + 200 + (Hash(seed, band, 17) - .5) * 140;
        var result = new Region
        {
            riverZ = riverZ, bridgeX = CorridorX(riverZ, seed), riverWidth = 7 + Hash(seed, band, 59) * 4,
            phase = Hash(seed, band, 37) * 6.283185f
        };
        riverCache[slot] = result; riverSeeds[slot] = seed; riverBands[slot] = band; riverValid[slot] = true;
        return result;
    }

    public static Region Plan(int seed, int band) => LakePlan(seed, band == 0 ? 0 : band * 2 + 1);

    public static Region LakePlan(int seed, int index)
    {
        int slot = (int)(unchecked((uint)seed * 397u ^ (uint)index) & 63);
        if (regionValid[slot] && regionSeeds[slot] == seed && regionBands[slot] == index) return regionCache[slot];
        // A starter lake in the first bends, followed by a lake every 640 m
        // of landscape, instead of randomly skipping whole 1,280 m watersheds.
        double lakeZ = index == 0 ? 58 : (index - 1) * LakeSpacing + 400 + (Hash(seed,index,421)-.5)*36;
        int band = (int)Math.Floor(lakeZ / WatershedLength);
        float side = Hash(seed, index, 83) > .5f ? 1 : -1;
        float rx = 40 + Hash(seed, index, 109) * 15;
        Region result = RiverPlan(seed, band);
        result.lakeZ = lakeZ; result.lakeFirst = index == 0;
        result.lake = true; result.lakeSide = side;
        result.lakeRadiusX = rx; result.lakeRadiusZ = index==0?35:53 + Hash(seed, index, 97) * 21;
        result.lakeAnchorZ = lakeZ;
        result.lakeX = side * (rx + 12);
        if (result.lake) FitLakeToRoad(seed, ref result);
        if(index==0)
        {
            // Keep the starter basin separate from an early river: otherwise
            // nearest-water selection could join two different water levels.
            double firstRiver=double.MaxValue;
            for(int probe=-2;probe<=2;probe++)
                firstRiver=Math.Min(firstRiver,result.RiverCenter(result.lakeX+probe*rx*.5));
            double safeCentre=firstRiver-result.riverWidth-result.lakeRadiusZ-14;
            if(result.lakeZ>safeCentre)
            {
                result.lakeZ=Math.Max(8,safeCentre);
                FitLakeToRoad(seed,ref result);
            }
        }
        result.lakeLevel = RouteHeight(result.lakeAnchorX, result.lakeAnchorZ, seed) - 1.7f;
        regionCache[slot] = result; regionSeeds[slot] = seed; regionBands[slot] = index; regionValid[slot] = true;
        return result;
    }

    private static void FitLakeToRoad(int seed, ref Region lake)
    {
        if (lake.lakeZ < 0) return;
        double from = lake.lakeZ - lake.lakeRadiusZ - 32, to = lake.lakeZ + lake.lakeRadiusZ + 32;
        if (lakeLayout.Count == 0 || layoutSeed != seed || from < lakeLayout[0].z)
        {
            lakeLayout.Clear(); layoutSeed = seed; layoutCell = 0; layoutEnd = 0;
        }
        while (layoutEnd < to)
        {
            var points = AlpineRoadPath.HorizontalCell(seed, layoutCell++, out float advance);
            lakeLayout.Add(new LayoutCell { z = layoutEnd, points = points });
            layoutEnd += advance;
            if (lakeLayout.Count > 64) lakeLayout.RemoveAt(0);
        }
        float required = float.NegativeInfinity;
        foreach (var cell in lakeLayout)
            foreach (Vector2 p in cell.points)
            {
                double z = cell.z + p.y;
                float across = (float)((z - lake.lakeZ) / (lake.lakeRadiusZ * 1.09f + 12));
                if (Mathf.Abs(across) >= 1) continue;
                float extent = lake.lakeSide * p.x + (lake.lakeRadiusX * 1.09f + 12) * Mathf.Sqrt(1 - across * across);
                if (extent <= required) continue;
                required = extent;
                lake.lakeAnchorX = p.x; lake.lakeAnchorZ = z;
            }
        if (!float.IsNegativeInfinity(required)) lake.lakeX = lake.lakeSide * required;
    }

    public static float ShelfHeight(double x, double z, int seed) =>
        AlpineRoadPath.RoadHeight(z) + RoadCrossSlope * ((float)x - CorridorX(z, seed));

    public static float RouteHeight(double x, double z, int seed)
    {
        float y = ShelfHeight(x, z, seed);
        int band = (int)Math.Floor(z / WatershedLength);
        // Vertical approaches can extend over a region boundary. Evaluate the
        // neighbouring plans too, so both cells share the same C2 height field.
        for (int i = band - 1; i <= band + 1; i++)
        {
            var plan = RiverPlan(seed, i);
            float straight = plan.BridgeHalfLength + 14;
            const float run = 450;
            double centre = plan.RiverCenter(x);
            float distance = (float)Math.Abs(z - centre);
            if (distance >= straight + run) continue;
            float crossingHeight=AlpineRoadPath.RoadHeight(plan.riverZ)+
                RiverGrade*Mathf.Clamp((float)x-plan.bridgeX,-650,650);
            if (distance <= straight) { y = crossingHeight; continue; }
            float sign = z < centre ? -1 : 1;
            double end = centre + sign * (straight + run);
            float t = (distance - straight) / run;
            float t2 = t*t, t3 = t2*t, t4 = t3*t, t5 = t4*t;
            double phase = Hash(seed, 0, 233) * Math.PI * 2;
            float corridorGrade = (float)(.1476*Math.Cos(end*.0018+phase)+.104*Math.Cos(end*.004));
            float corridorSecond = (float)(-.00026568*Math.Sin(end*.0018+phase)-.000416*Math.Sin(end*.004));
            float grade = AlpineRoadPath.RoadGrade(end) - RoadCrossSlope*corridorGrade;
            float second = (float)(-.00005082*Math.Sin(end*.0011)-.00005808*Math.Sin(end*.0022))-RoadCrossSlope*corridorSecond;
            // Match height, slope AND curvature at both ends. Blending a
            // constantly changing ShelfHeight by a window adds a large extra
            // grade term halfway through the approach (previously >22%).
            y = crossingHeight + (ShelfHeight(x,end,seed)-crossingHeight)*(10*t3-15*t4+6*t5) +
                sign*grade*run*(-4*t3+7*t4-3*t5) +
                second*run*run*.5f*(t3-2*t4+t5);
            // No lake-wide height plateau: the original route no longer follows
            // the old planned coast. Overlapping river/lake plateaus caused the
            // steep rises that the restored tight bends exposed.
        }
        return y;
    }

    private static float Smooth(float t) => t*t*t*(t*(t*6-15)+10);

    public struct Setting
    {
        public float enclosure, forest, rock;
    }

    // Slow coherent changes in landscape character, shared by terrain and props.
    // Alternate enclosed and more exposed sections, with different character in
    // each pair. Smooth blending avoids a visible biome/chunk boundary.
    public static Setting SettingAt(double z, int seed)
    {
        double phase = z / 384 + Hash(seed, 0, 401) * 4;
        int section = (int)Math.Floor(phase);
        float blend = Smooth((float)(phase - section));
        var a = At(section);
        var b = At(section + 1);
        return new Setting
        {
            enclosure = Mathf.Lerp(a.enclosure, b.enclosure, blend),
            forest = Mathf.Lerp(a.forest, b.forest, blend),
            rock = Mathf.Lerp(a.rock, b.rock, blend)
        };

        Setting At(int index)
        {
            float choice = Hash(seed, index, 409);
            if ((index & 1) == 0)
                return choice < .55f
                    ? new Setting { enclosure = 1, forest = 1, rock = .15f }
                    : new Setting { enclosure = .95f, forest = .45f, rock = .85f };
            return choice < .60f
                ? new Setting { enclosure = .55f, forest = .65f, rock = .35f }
                : new Setting { enclosure = .28f, forest = .22f, rock = .15f };
        }
    }

    public static float BaseHeight(double x, double z, int seed)
    {
        float across = (float)x - CorridorX(z, seed);
        float n = Mathf.PerlinNoise((float)(x * .005) + seed % 997 + 176, (float)(z * .005) + 371);
        float small = Mathf.PerlinNoise((float)(x * .022) + 87, (float)(z * .022) + 12);
        float hills = Mathf.SmoothStep(0, 1, (Mathf.Abs(across) - 50) / 330) * (25 + n * 60);
        float ground = AlpineRoadPath.RoadHeight(z) + Mathf.Clamp(across,-650,650) * .12f +
            (n - .48f) * 24 + (small - .5f) * 3 + hills;
        // Local rounded spurs enclose the road and interrupt long valley views.
        var setting = SettingAt(z, seed);
        float spurs = Mathf.PerlinNoise((float)(x*.009)+311+seed%67,(float)(z*.007)+92);
        ground += Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.72f,spurs)) * (10 + setting.enclosure * 26);
        float flank = Mathf.SmoothStep(0, 1, Mathf.Abs(across) / 100);
        ground += flank * (12 + n * 28) * setting.enclosure;
        ground -= (1-setting.enclosure)*30;
        var water = SampleWater(x,z,seed);
        // Broad coherent floodplains, not a narrow raised river causeway.
        float valley = water.level + .7f + Mathf.Max(0,water.shoreDistance)*.14f;
        float blend = Mathf.SmoothStep(0,1,(water.shoreDistance+8)/(water.river?100f:85f));
        return Mathf.Lerp(valley,ground,blend);
    }

    public static Water SampleWater(double x, double z, int seed)
    {
        int band = (int)Math.Floor(z / WatershedLength);
        var best = new Water { shoreDistance = float.MaxValue };
        for (int i = band - 1; i <= band + 1; i++)
        {
            var plan = RiverPlan(seed, i);
            float acrossRiver=(float)(z-plan.RiverCenter(x));
            float distance = Mathf.Abs(acrossRiver) - plan.riverWidth;
            if (distance < best.shoreDistance)
                best = new Water { shoreDistance = distance,
                    level = AlpineRoadPath.RoadHeight(plan.riverZ) - 4.5f +
                        RiverGrade*Mathf.Clamp((float)x-plan.bridgeX,-650,650), river = true,
                    flow = -new Vector2(1, .198f * (float)Math.Cos(x * .009 + plan.phase) +
                        .092f * (float)Math.Cos(x * .023 + plan.phase * 2)).normalized,
                    streamUV = new Vector2(-(float)x,acrossRiver) };

        }
        int lakeIndex = (int)Math.Floor((z - 400) / LakeSpacing) + 1;
        for (int i = lakeIndex - 1; i <= lakeIndex + 1; i++)
        {
            var plan = LakePlan(seed, i);
            double dx = (x - plan.lakeX) / plan.lakeRadiusX, dz = (z - plan.lakeZ) / plan.lakeRadiusZ;
            float radius = (float)Math.Sqrt(dx * dx + dz * dz);
            float scale = Mathf.Min(plan.lakeRadiusX, plan.lakeRadiusZ);
            if ((radius - 1.09f) * scale >= best.shoreDistance) continue;
            double angle = Math.Atan2(dz, dx);
            float edge = 1 + .055f * (float)Math.Sin(angle * 3 + plan.phase) + .035f * (float)Math.Cos(angle * 5 - plan.phase);
            float distance = (radius - edge) * scale;
            if (distance < best.shoreDistance)
                best = new Water { shoreDistance = distance, level = plan.lakeLevel,
                    river = false, flow = new Vector2(.8f, .6f),
                    streamUV = new Vector2((float)(x-plan.lakeX)*.8f+(float)(z-plan.lakeZ)*.6f,
                        -(float)(x-plan.lakeX)*.6f+(float)(z-plan.lakeZ)*.8f) };
        }
        return best;
    }

    public static float CarveWater(float ground, Water water)
    {
        float bank = water.river ? 24 : 38;
        if (water.shoreDistance >= bank) return ground;
        float bed = water.level - .12f - 2.9f * Mathf.SmoothStep(0, 1, -water.shoreDistance / 7f);
        // A sloping valley can lie BELOW a lake/river level on its downhill
        // side. Lerp-to-ground alone leaves a floating water edge there. Build
        // a closed, gently raised shore rim before fading back to that valley.
        if (water.shoreDistance <= 0) return bed;
        float original = Mathf.Lerp(bed, ground, Mathf.SmoothStep(0,1,water.shoreDistance/bank));
        float rim = water.level - .12f + .85f * Mathf.SmoothStep(0,1,water.shoreDistance/4);
        float outside = Mathf.SmoothStep(0, 1, (water.shoreDistance-8)/(bank-8));
        return Mathf.Lerp(Mathf.Max(original,rim), original, outside);
    }
}
