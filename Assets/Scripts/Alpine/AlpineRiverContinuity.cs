using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private const float MountainValleyReach = 110f;
    private readonly Dictionary<Vector2Int, bool> backdropWaterCells = new Dictionary<Vector2Int, bool>();
    private readonly Dictionary<Vector3Int, bool> mountainWaterCells = new Dictionary<Vector3Int, bool>();

    private static int BackdropStep(double x) => x >= -1536 && x < 1536 ? 16 : 32;

    private bool FineBackdropCell(double x, double z, float width)
    {
        if (desertBiome) return false;
        var key = new Vector2Int((int)(x / 16), (int)(z / 16));
        if (backdropWaterCells.TryGetValue(key, out bool fine)) return fine;
        // A narrow river can pass between ALL four coarse corners. Bound its
        // distance over the whole cell instead of checking only wet vertices.
        float radius = Mathf.Sqrt(width * width + 16 * 16) * .5f;
        float shore = LandscapeWater(x + width * .5, z + 8).shoreDistance;
        // The open lake's fragment normals do not need millions of tiny
        // offshore triangles. Keep the fine lattice at its actual shoreline.
        fine = tougeDownhill ? Mathf.Abs(shore) < 12 + radius : shore < 12 + radius;
        backdropWaterCells[key] = fine;
        return fine;
    }

    private int BackdropEdgePieces(double x, double z, int width, int edge)
    {
        float length = edge % 2 == 0 ? 16 : width;
        bool tileEdge = Math.Min(Math.Abs(x), Math.Abs(x + width)) <= 1024 &&
            (edge == 0 ? x % 128 == 0 : edge == 1 ? (z + 16) % 128 == 0 :
             edge == 2 ? (x + width) % 128 == 0 : z % 128 == 0);
        double nx = x, nz = z;
        int neighborWidth = width;
        if (edge == 0) { neighborWidth = BackdropStep(x - .01); nx -= neighborWidth; }
        else if (edge == 1) nz += 16;
        else if (edge == 2) { nx += width; neighborWidth = BackdropStep(nx + .01); }
        else nz -= 16;
        return tileEdge || FineBackdropCell(nx, nz, neighborWidth) ? Mathf.RoundToInt(length / GroundGrid) : 1;
    }

    private bool FineMountainCell(int column, int row, float side, double zBase)
    {
        if (desertBiome) return false;
        var key = new Vector3Int(column, (int)(zBase / 32) + row, side < 0 ? -1 : 1);
        if (mountainWaterCells.TryGetValue(key, out bool fine)) return fine;
        float width = RidgeWidths[column + 1] - RidgeWidths[column];
        double x = 24 + (RidgeWidths[column] + width * .5f) * side;
        double z = zBase + (row + .5) * 32;
        var water = LandscapeWater(x, z);
        // River meanders are bounded to +/-26 m, not the full width of a
        // distant mountain cell. Avoid refining entire hills unnecessarily.
        float radius = water.river ? 16 + Mathf.Min(52, width * .145f) :
            Mathf.Sqrt(width * width + 32 * 32) * .5f;
        // The broad valley blends over 110 m, but only the actual channel and
        // banks need dense geometry. Keep the dry outer slopes coarse.
        fine = water.shoreDistance < 24 + radius;
        mountainWaterCells[key] = fine;
        return fine;
    }

    private void MountainCellResolution(int column, int row, float side, double zBase, out int columns, out int rows)
    {
        bool fine = FineMountainCell(column, row, side, zBase);
        columns = fine ? Mathf.CeilToInt((RidgeWidths[column + 1] - RidgeWidths[column]) / 16) : 1;
        rows = fine ? 8 : 1;
    }

    private Vector3 MountainPatchPoint(int layer, int column, int row, float u, float v, float side, double zBase)
    {
        Vector3 point = MountainPoint(layer, column + u, row + v, side, zBase);
        // Refined patch boundaries meet the neighboring coarse chord exactly.
        // Do not open T-junction cracks elsewhere on the hills to fix a river.
        if (u <= 0 && column > 0 && !FineMountainCell(column - 1, row, side, zBase))
            point.y = Mathf.Lerp(MountainPoint(layer, column, row, side, zBase).y,
                MountainPoint(layer, column, row + 1, side, zBase).y, v);
        if (u >= 1 && column + 1 < RidgeCrossSegments && !FineMountainCell(column + 1, row, side, zBase))
            point.y = Mathf.Lerp(MountainPoint(layer, column + 1, row, side, zBase).y,
                MountainPoint(layer, column + 1, row + 1, side, zBase).y, v);
        if (v <= 0 && !FineMountainCell(column, row - 1, side, zBase))
            point.y = Mathf.Lerp(MountainPoint(layer, column, row, side, zBase).y,
                MountainPoint(layer, column + 1, row, side, zBase).y, u);
        if (v >= 1 && !FineMountainCell(column, row + 1, side, zBase))
            point.y = Mathf.Lerp(MountainPoint(layer, column, row + 1, side, zBase).y,
                MountainPoint(layer, column + 1, row + 1, side, zBase).y, u);
        return point;
    }

    private float MountainPatchHeight(int layer, int column, int row, float u, float v, float side, double zBase)
    {
        MountainCellResolution(column, row, side, zBase, out int columns, out int rows);
        int x = Mathf.Clamp(Mathf.FloorToInt(u * columns), 0, columns - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(v * rows), 0, rows - 1);
        float a = MountainPatchPoint(layer, column, row, x / (float)columns, z / (float)rows, side, zBase).y;
        float b = MountainPatchPoint(layer, column, row, x / (float)columns, (z + 1f) / rows, side, zBase).y;
        float c = MountainPatchPoint(layer, column, row, (x + 1f) / columns, (z + 1f) / rows, side, zBase).y;
        float d = MountainPatchPoint(layer, column, row, (x + 1f) / columns, z / (float)rows, side, zBase).y;
        u = u * columns - x; v = v * rows - z;
        return (column + row + x + z) % 2 == 0
            ? (v >= u ? a * (1 - v) + b * (v - u) + c * u : a * (1 - u) + c * v + d * (u - v))
            : (u + v <= 1 ? a * (1 - u - v) + b * v + d * u : b * (1 - u) + c * (u + v - 1) + d * (1 - v));
    }

    private void SealBridgeVerge(AlpineMesh mesh, AlpineRoadPath.Sample cap, bool entry, Vector3 origin)
    {
        // Close only the exposed visual lip below the land verge. Do not add
        // vertical collision curtains or move the shared road/deck top surface.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 inner = cap.position + cap.Right * (side * (roadHalfWidth + ShoulderWidth)) +
                Vector3.up * (cap.shoulderHeight + .001f);
            Vector3 outer = cap.position + cap.Right * (side * (roadHalfWidth + VergeWidth));
            double wx = originX, wz = originZ;
            outer.y = TerrainMeshHeight(outer.x + wx, outer.z + wz);
            gradeBreaks.Clear(); gradeBreaks.Add(0); gradeBreaks.Add(1);
            Crossings(inner.x + wx, outer.x + wx);
            Crossings(inner.z + wz, outer.z + wz);
            Crossings(inner.x + wx - inner.z - wz, outer.x + wx - outer.z - wz);
            gradeBreaks.Sort();
            for (int i = 0; i + 1 < gradeBreaks.Count; i++)
            {
                float t0 = gradeBreaks[i], t1 = gradeBreaks[i + 1];
                if (t1 - t0 < .00001f) continue;
                Vector3 a = Vector3.Lerp(inner, outer, t0), b = Vector3.Lerp(inner, outer, t1);
                Vector3 c = b + cap.forward * (entry ? .004f : -.004f), d = a + cap.forward * (entry ? .004f : -.004f);
                c.y = TerrainMeshHeight(c.x + wx, c.z + wz) - .02f;
                d.y = TerrainMeshHeight(d.x + wx, d.z + wz) - .02f;
                Color ca = TerrainMeshVertex(a.x + wx, a.z + wz).color, cb = TerrainMeshVertex(b.x + wx, b.z + wz).color;
                ca.a = t0; cb.a = t1;
                // This centimetre-scale seal is still the land verge, not a
                // newly exposed rock cliff. Continue its top-surface shading.
                Vector3 na=cap.Normal,nb=cap.Normal;
                mesh.SmoothTriangle(a-origin,b-origin,c-origin,na,na,na,ca,cb,cb);
                mesh.SmoothTriangle(a-origin,c-origin,d-origin,nb,nb,nb,ca,cb,ca);
                mesh.SmoothTriangle(c-origin,b-origin,a-origin,na,na,na,cb,cb,ca);
                mesh.SmoothTriangle(d-origin,c-origin,a-origin,nb,nb,nb,ca,cb,ca);
            }
        }
        void Crossings(double from, double to)
        {
            if (Math.Abs(to - from) < .000001) return;
            for (int grid = (int)Math.Floor(Math.Min(from,to)/GroundGrid)+1;
                 grid <= (int)Math.Floor(Math.Max(from,to)/GroundGrid); grid++)
            {
                float t = (float)((grid * (double)GroundGrid - from) / (to - from));
                if (t > .00001f && t < .99999f) gradeBreaks.Add(t);
            }
        }
    }
}
