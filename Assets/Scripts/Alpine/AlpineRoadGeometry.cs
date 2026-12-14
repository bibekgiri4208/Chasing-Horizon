using System;
using System.Collections;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private GameObject BuildRoadChunk(int first, int last)
    {
        GameObject result = null;
        Drain(BuildRoadChunkSteps(first, last, root => result = root));
        return result;
    }

    private IEnumerator BuildRoadChunkSteps(int first, int last, Action<GameObject> complete, bool background = false)
    {
        var root = new GameObject("Drift Road " + path.Samples[first].distance.ToString("F0"));
        root.transform.SetParent(generated, false);
        root.SetActive(false);
        Vector3 origin = path.Samples[first].position;
        root.transform.position = origin;
        Vector2 offset = new Vector2((float)(origin.x + originX), (float)(origin.z + originZ));
        var road = RentMesh(offset);
        var shoulders = RentMesh(offset);
        var grading = RentMesh(offset);
        var paint = RentMesh();
        var signs = RentMesh();
        var pines = RentMesh();
        var pineInk = RentMesh();
        var verge = RentMesh();
        var vergeRocks = RentMesh();
        Color asphalt = new Color(.46f, .465f, .48f);
        Color sand = new Color(.69f, .67f, .56f, 0f);
        Color ivory = new Color(.94f, .925f, .81f);
        Color ink = new Color(.075f, .10f, .09f);
        try
        {
            for (int i = first; i < last; i++)
            {
                var a = path.Samples[i]; var b = path.Samples[i + 1];
                Vector3 ap = a.position - origin, bp = b.position - origin;
                Vector3 ar = a.Right, br = b.Right;
                float half = roadHalfWidth;
                int asphaltBegin = road.VertexCount;
                GradeStrip(road, ap, bp, ar, br, 1, -half, half, AsphaltHeight, AsphaltHeight, origin, asphalt, false);
                yield return null;
                for (int sideIndex = 0; sideIndex < 2; sideIndex++)
                {
                    float side = sideIndex == 0 ? -1f : 1f;
                    GradeStrip(shoulders, ap, bp, ar, br, side, half, half + ShoulderWidth,
                        AsphaltHeight, .09f, origin, sand, false);
                    GradeStrip(grading, ap, bp, ar, br, side, half + ShoulderWidth, half + VergeWidth,
                        .09f, 0f, origin, Color.white, true);
                    Vector3 al = ap + ar * ((half - .215f) * side), bl = bp + br * ((half - .215f) * side);
                    Vector3 rr = bp + br * ((half - .125f) * side), lr = ap + ar * ((half - .125f) * side);
                    if (side > 0)
                    {
                        paint.OverlayTriangle(road, asphaltBegin, road.VertexCount, al, bl, rr, ivory);
                        paint.OverlayTriangle(road, asphaltBegin, road.VertexCount, al, rr, lr, ivory);
                    }
                    else
                    {
                        paint.OverlayTriangle(road, asphaltBegin, road.VertexCount, al, rr, bl, ivory);
                        paint.OverlayTriangle(road, asphaltBegin, road.VertexCount, al, lr, rr, ivory);
                    }
                    Vector3 up = Vector3.up;
                    if ((int)(a.distance / 18f) != (int)(b.distance / 18f))
                    {
                        Vector3 post = ap + ar * (half + .58f) * side + up * .42f;
                        signs.Box(post, ar, a.forward, new Vector3(.10f, .82f, .10f), ivory, true);
                        signs.Box(post + up * .27f, ar, a.forward, new Vector3(.108f, .085f, .108f), ink, true);
                    }
                    if ((int)(a.distance / 2f) != (int)(b.distance / 2f))
                        for (int tuft = 0; tuft < 3; tuft++)
                        {
                            float phase = (float)(a.distance % 10000) * .73f + tuft * 2.1f + side * 9;
                            Vector3 p = ap + ar * side * (half + .9f + tuft * .72f + Mathf.Sin(phase) * .28f);
                            Nearest(p + origin, out float clearance, out _, false);
                            if (clearance < half + .72f) continue;
                            p.y = TerrainMeshHeight(p.x + origin.x + originX, p.z + origin.z + originZ) - origin.y;
                            verge.GrassClump(p, .27f + .27f * Mathf.Abs(Mathf.Sin(phase)), phase,
                                Color.Lerp(new Color(.63f, .71f, .36f), new Color(.88f, .86f, .56f), Mathf.Abs(Mathf.Cos(phase))));
                            if (tuft == 2 && (int)(a.distance / 2) % 11 == 0)
                                vergeRocks.Limestone(p, .22f + .15f * Mathf.Abs(Mathf.Sin(phase)), phase, new Color(.65f, .64f, .54f));
                        }
                    yield return null;
                }
                // A single-lane drift pass: edge lines only, no highway lane divider.
                // Direction boards on the outside of tighter bends.
                if ((int)(a.distance / 22f) != (int)(b.distance / 22f))
                {
                    int look = Mathf.Min(i + 7, path.Samples.Count - 1);
                    float angle = Vector3.SignedAngle(a.forward, path.Samples[look].forward, Vector3.up);
                    if (Mathf.Abs(angle) > 18f)
                        Chevron(signs, ap, a.forward, ar, -Mathf.Sign(angle), half + .62f, ink, ivory);
                }
                if ((int)(a.distance / 13f) != (int)(b.distance / 13f))
                {
                    int slot = (int)(a.distance / 13f);
                    float side = slot % 2 == 0 ? -1 : 1;
                    float variation = Mathf.Abs(Mathf.Sin(slot * 8.317f + seed));
                    Vector3 p = ap + ar * side * (half + 2.4f + variation * 1.4f);
                    Nearest(p + origin, out float clearance, out _, false);
                    if (clearance > half + 1.35f)
                    {
                        p.y = TerrainMeshHeight(p.x + origin.x + originX, p.z + origin.z + originZ) - origin.y;
                        float h = 3.9f + variation * 2.4f;
                        pines.Pine(p, h, h * .225f, slot * 1.9f,
                            Color.Lerp(new Color(.42f, .51f, .28f), new Color(.55f, .60f, .32f), variation), pineInk);
                    }
                }
                yield return null;
            }
            foreach (var step in Steps(road.BakeSteps("Alpine Asphalt", root.transform, asphaltMaterial, true, true, background))) yield return step;
            foreach (var step in Steps(shoulders.BakeSteps("Gravel Shoulders", root.transform, MeadowMaterial, true, false, background))) yield return step;
            foreach (var step in Steps(grading.BakeSteps("Graded Grass Verge", root.transform, MeadowMaterial, true, false, background))) yield return step;
            foreach (var step in Steps(paint.BakeSteps("Ivory Lane Paint", root.transform, paintMaterial, false, false))) yield return step;
            foreach (var step in Steps(signs.BakeSteps("Bend Chevrons and Reflectors", root.transform, PropMaterial))) yield return step;
            foreach (var step in Steps(pines.BakeSteps("Roadside Pine Silhouettes", root.transform, FoliageMaterial))) yield return step;
            foreach (var step in Steps(pineInk.BakeSteps("Pine Branch Ink", root.transform, InkMaterial, false, false))) yield return step;
            foreach (var step in Steps(verge.BakeSteps("Tufted Roadside Verge", root.transform, GrassMaterial, false, false))) yield return step;
            foreach (var step in Steps(vergeRocks.BakeSteps("Outlined Verge Stones", root.transform, PropMaterial))) yield return step;
            SetStoneOutline(root.transform.Find("Outlined Verge Stones"));
            RegisterSurfaceContacts(root);
            root.SetActive(true);
            complete(root);
        }
        finally
        {
            ReturnMesh(vergeRocks); ReturnMesh(verge); ReturnMesh(pineInk); ReturnMesh(pines); ReturnMesh(signs);
            ReturnMesh(paint); ReturnMesh(grading); ReturnMesh(shoulders); ReturnMesh(road);
        }
    }

    private static void Chevron(AlpineMesh mesh, Vector3 p, Vector3 forward, Vector3 right,
        float side, float offset, Color ink, Color ivory)
    {
        Vector3 center = p + right * (side * offset) + Vector3.up * 1.05f;
        mesh.Box(center - Vector3.up * .5f, right, forward, new Vector3(.07f, 1.1f, .07f), ink, true);
        mesh.Box(center, right, forward, new Vector3(.72f, .43f, .065f), ink, true);
        Vector3 face = center - forward * .039f;
        // Two broad diagonal strokes on the approaching face.
        Vector3 mid = face - right * side * .18f;
        Vector3 top = face + right * side * .04f + Vector3.up * .15f;
        Vector3 bottom = face + right * side * .04f - Vector3.up * .15f;
        Vector3 width = right * .085f;
        mesh.Quad(top + width, mid + width, mid - width, top - width, ivory);
        mesh.Quad(mid + width, bottom + width, bottom - width, mid - width, ivory);
    }
}
