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
        var deck = RentMesh();
        var bridgeSides = RentMesh(offset);
        var abutments = RentMesh(offset);
        var night = tougeDownhill && !sakuraPass ? GetComponent<WeatherManager>() : null;
        Color asphalt = new Color(.46f, .465f, .48f);
        Color sand = new Color(.69f, .67f, .56f, 0f);
        Color ivory = new Color(.94f, .925f, .81f);
        Color ink = new Color(.075f, .10f, .09f);
        try
        {
            const int subdivisions=AlpineRoadPath.SurfaceSubdivisions;
            for (int section = first*subdivisions; section < last*subdivisions; section++)
            {
                int i=section/subdivisions;
                float t=(section%subdivisions)/(float)subdivisions;
                var a = path.SmoothSample(i,t); var b = path.SmoothSample(i,t+1f/subdivisions);
                // Reserve the last part of each chunk for uploads and cooking.
                if (startupWork != null && (section & 31) == 0)
                {
                    double begin = path.Samples[first].distance;
                    ReportRoadProgress(begin + .8 * (a.distance - begin));
                }
                // The apron owns the asphalt and paint from here. Continue
                // both shoulders along its widening edges to meet the grass.
                bool apron = tougeDownhill && !sakuraPass && i >= finishApproachIndex;
                if (apron)
                {
                    if (a.distance >= FinishDistance) break;
                    a = FinishSection(a);
                    b = FinishSection(b);
                }
                Vector3 ap = a.position - origin, bp = b.position - origin;
                Vector3 ar = a.Right, br = b.Right;
                float half = apron ? FinishApproachWidth(a.distance) : LaneHalfWidth(a.distance);
                float endHalf = apron ? FinishApproachWidth(b.distance) : LaneHalfWidth(b.distance);
                bool bridge = IsBridge(a, b);
                // Keep the fixtures local to the streamed ribbon. Avoid the
                // turnout entrance and the larger dedicated finish floods.
                if (night && !bridge && !apron && a.distance < FinishDistance - 30 &&
                    (a.distance < TurnoutBegin - 6 || a.distance > TurnoutEnd + 6) &&
                    (int)((a.distance + 24) / 46) != (int)((b.distance + 24) / 46))
                {
                    float side = (int)((b.distance + 24) / 46) % 2 == 0 ? 1 : -1;
                    Vector3 p = ap + ar * ((half + 1.15f) * side);
                    p.y += a.shoulderHeight;
                    night.RegisterLamp(root.transform, WeatherManager.LampKind.Road, p,
                        Vector3.ProjectOnPlane(-side * ar, Vector3.up));
                }
                var surface = bridge ? deck : road;
                Color pavement = bridge ? new Color(.63f, .45f, .27f) : asphalt;
                int asphaltBegin = road.VertexCount;
                if (!apron) RoadSurface(surface,ap,bp,ar,br,a,b,-half,half,pavement,bridge || tougeDownhill,endHalf-half);
                if (tougeDownhill && !bridge && !apron)
                {
                    // Look across a car's approach and exit, rather than snapping
                    // the worn driving line sideways at each change of curvature.
                    float turn = TougeTurn(i), nextTurn = TougeTurn(i + 1);
                    road.SetLastQuadAlpha(Mathf.Lerp(turn, nextTurn, t),
                        Mathf.Lerp(turn, nextTurn, t + 1f / subdivisions));
                }
                if (bridge)
                {
                    bool capStart = section % subdivisions == 0 &&
                        (i == 0 || !IsBridge(path.Samples[i - 1], path.Samples[i]));
                    bool capEnd = section % subdivisions == subdivisions - 1 &&
                        (i + 2 >= path.Samples.Count || !IsBridge(path.Samples[i + 1], path.Samples[i + 2]));
                    BridgeStructure(bridgeSides, ap, bp, a, b, capStart, capEnd);
                    if (capStart) SealBridgeVerge(abutments, a, true, origin);
                    if (capEnd) SealBridgeVerge(abutments, b, false, origin);
                }
                yield return null;
                for (int sideIndex = 0; sideIndex < 2; sideIndex++)
                {
                    float side = sideIndex == 0 ? -1f : 1f;
                    if (bridge)
                    {
                        if (side > 0) RoadSurface(surface,ap,bp,ar,br,a,b,half,half+ShoulderWidth,pavement,bridge);
                        else RoadSurface(surface,ap,bp,ar,br,a,b,-half-ShoulderWidth,-half,pavement,bridge);
                    }
                    else
                    {
                        var shoulder = shoulders;
                        Vector3 ai = ap + ar * (side * half) + Vector3.up * AsphaltHeight;
                        Vector3 bi = bp + br * (side * endHalf) + Vector3.up * AsphaltHeight;
                        Vector3 ao = ap + ar * (side * (half + ShoulderWidth)) + Vector3.up * a.shoulderHeight;
                        Vector3 bo = bp + br * (side * (endHalf + ShoulderWidth)) + Vector3.up * b.shoulderHeight;
                        if (side > 0) shoulder.RoadQuad(ai, bi, bo, ao, a.Normal, b.Normal, sand, default, default, false);
                        else shoulder.RoadQuad(ao, bo, bi, ai, a.Normal, b.Normal, sand, default, default, false);
                        GradeStrip(grading, ap, bp + br * (side * (endHalf - half)), ar, br, side,
                            half + ShoulderWidth, half + VergeWidth, a.shoulderHeight, 0f, origin, Color.white,
                            true, .001f, b.shoulderHeight);
                    }
                    if (apron) continue;
                    Vector3 al = ap + ar * ((half - .215f) * side), bl = bp + br * ((endHalf - .215f) * side);
                    Vector3 rr = bp + br * ((endHalf - .125f) * side), lr = ap + ar * ((half - .125f) * side);
                    if (!bridge && side > 0)
                    {
                        paint.OverlayTriangle(road, asphaltBegin, road.VertexCount, al, bl, rr, ivory);
                        paint.OverlayTriangle(road, asphaltBegin, road.VertexCount, al, rr, lr, ivory);
                    }
                    else if (!bridge)
                    {
                        paint.OverlayTriangle(road, asphaltBegin, road.VertexCount, al, rr, bl, ivory);
                        paint.OverlayTriangle(road, asphaltBegin, road.VertexCount, al, lr, rr, ivory);
                    }
                    Vector3 up = Vector3.up;
                    if (!tougeDownhill && !bridge && (int)(a.distance / 18f) != (int)(b.distance / 18f))
                    {
                        BuildRoadsidePost(root.transform, ap + ar * (half + .58f) * side + up * .01f, a.forward);
                    }
                    if (!tougeDownhill && !bridge && (int)(a.distance / 2f) != (int)(b.distance / 2f))
                        for (int tuft = 0; tuft < 3; tuft++)
                        {
                            float phase = (float)(a.distance % 10000) * .73f + tuft * 2.1f + side * 9;
                            Vector3 p = ap + ar * side * (half + .9f + tuft * .72f + Mathf.Sin(phase) * .28f);
                            Nearest(p + origin, out float clearance, out _, false);
                            if (clearance < half + .72f) continue;
                            if (LandscapeWater(p.x + origin.x + originX, p.z + origin.z + originZ).shoreDistance < 3) continue;
                            p.y = TerrainMeshHeight(p.x + origin.x + originX, p.z + origin.z + originZ) - origin.y;
                            verge.GrassClump(p, .27f + .27f * Mathf.Abs(Mathf.Sin(phase)), phase,
                                Color.Lerp(new Color(.63f, .71f, .36f), new Color(.88f, .86f, .56f), Mathf.Abs(Mathf.Cos(phase))));
                            if (!tougeDownhill && tuft == 2 && (int)(a.distance / 2) % 11 == 0)
                                vergeRocks.Limestone(p, .22f + .15f * Mathf.Abs(Mathf.Sin(phase)), phase, new Color(.65f, .64f, .54f));
                        }
                    yield return null;
                }
                // A single-lane drift pass: edge lines only, no highway lane divider.
                // Direction boards on the outside of tighter bends.
                if (!tougeDownhill && !bridge && (int)(a.distance / 22f) != (int)(b.distance / 22f))
                {
                    int look = Mathf.Min(i + 7, path.Samples.Count - 1);
                    float angle = Vector3.SignedAngle(a.forward, path.Samples[look].forward, Vector3.up);
                    if (Mathf.Abs(angle) > 18f)
                    {
                        Chevron(signs, ap, a.forward, ar, -Mathf.Sign(angle), half + .62f, ink, ivory);
                    }
                }
                float pineSpacing = tougeDownhill ? 31 : 13;
                if (!sakuraPass && (!tougeDownhill || a.distance < FinishDistance - 22) && !bridge &&
                    (int)(a.distance / pineSpacing) != (int)(b.distance / pineSpacing))
                {
                    int slot = (int)(a.distance / pineSpacing);
                    float side = tougeDownhill ? (ar.z < 0 ? 1 : -1) : slot % 2 == 0 ? -1 : 1;
                    float variation = Mathf.Abs(Mathf.Sin(slot * 8.317f + seed));
                    Vector3 p = ap + ar * side * (half + 2.4f + variation * 1.4f);
                    Nearest(p + origin, out float clearance, out _, false);
                    var water = LandscapeWater(p.x + origin.x + originX, p.z + origin.z + originZ);
                    if (clearance > half + 1.35f &&
                        water.shoreDistance > (water.river ? 4 : 25))
                    {
                        p.y = TerrainMeshHeight(p.x + origin.x + originX, p.z + origin.z + originZ) - origin.y;
                        float h = 3.9f + variation * 2.4f;
                        if (tougeDownhill) PlantTougeMaple(root.transform, p + origin, h);
                        else pines.Pine(p, h, h * .19f, slot * 1.9f,
                             Color.Lerp(new Color(.32f, .43f, .32f), new Color(.49f, .56f, .38f), variation),
                             pineInk);
                    }
                }
                yield return null;

            }
            using var batch = background ? new AlpineMesh.ColliderBatch() : null;
            foreach (var step in Steps(road.BakeSteps("Alpine Asphalt", root.transform, asphaltMaterial, true, true, background,
                tireSurface: TireEffectSurface.Kind.Road, batch: batch))) yield return step;
            if (tougeDownhill) SetFlag(root.transform.Find("Alpine Asphalt"), "_RoadHalfWidth", roadHalfWidth);
            foreach (var step in Steps(deck.BakeSteps("Wooden Bridge Deck", root.transform, BridgeMaterial, true, true, background, batch: batch))) yield return step;
            foreach (var step in Steps(bridgeSides.BakeSteps("Timber Bridge Underside Supports", root.transform, BridgeMaterial))) yield return step;
            // The closed slab/sides supply the bridge silhouette. Do not expand
            // an additional open top-surface shell over the drivable planks.
            SetFlag(root.transform.Find("Wooden Bridge Deck"), "_OutlinePixels", 0);
            SetFlag(root.transform.Find("Timber Bridge Underside Supports"), "_TimberDeck", 0);
            foreach (var step in Steps(abutments.BakeSteps("Bridge Abutment Infill", root.transform, MeadowMaterial, false, false))) yield return step;
            foreach (var step in Steps(shoulders.BakeSteps("Gravel Shoulders", root.transform, MeadowMaterial, true, false, background,
                tireSurface: TireEffectSurface.Kind.Gravel, batch: batch))) yield return step;
            foreach (var step in Steps(grading.BakeSteps("Graded Grass Verge", root.transform, MeadowMaterial, true, false, background,
                tireSurface: TireEffectSurface.Kind.Grass, batch: batch))) yield return step;
            foreach (var step in Steps(paint.BakeSteps("Ivory Lane Paint", root.transform, paintMaterial, false, false))) yield return step;
            if (sakuraPass) CullSpringDetail(root.transform.Find("Ivory Lane Paint"));
            foreach (var step in Steps(signs.BakeSteps("Bend Chevrons and Reflectors", root.transform, PropMaterial))) yield return step;
            foreach (var step in Steps(pines.BakeSteps("Roadside Pine Silhouettes", root.transform, FoliageMaterial))) yield return step;
            foreach (var step in Steps(pineInk.BakeSteps("Pine Branch Ink", root.transform, InkMaterial, false, false))) yield return step;
            foreach (var step in Steps(verge.BakeSteps("Tufted Roadside Verge", root.transform, GrassMaterial, false, false))) yield return step;
            foreach (var step in Steps(vergeRocks.BakeSteps("Outlined Verge Stones", root.transform, PropMaterial))) yield return step;
            SetStoneOutline(root.transform.Find("Outlined Verge Stones"));
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                SetFlag(renderer.transform,"_DetailedGround",tougeDownhill?0:1);
            if (batch != null)
                foreach (var step in Steps(batch.AttachSteps())) yield return step;
            streamingOperation = "Road contact registration/activation";
            foreach (var step in Steps(RegisterSurfaceContactSteps(root))) yield return step;
            root.SetActive(true);
            complete(root);
        }
        finally
        {
            ReturnMesh(abutments); ReturnMesh(bridgeSides); ReturnMesh(deck);
            ReturnMesh(vergeRocks); ReturnMesh(verge); ReturnMesh(pineInk); ReturnMesh(pines); ReturnMesh(signs);
            ReturnMesh(paint); ReturnMesh(grading); ReturnMesh(shoulders); ReturnMesh(road);
        }
    }

    private float TougeTurn(int i)
    {
        var samples = path.Samples;
        var approach = samples[Mathf.Max(0, i - 8)].forward;
        var exit = samples[Mathf.Min(samples.Count - 1, i + 8)].forward;
        return Mathf.Clamp01(.5f + .35f * Vector3.Dot(exit - approach, samples[i].Right));
    }

    // Not an iterator-local closure: capturing each subspan's samples/vertices
    // there allocated a new display object hundreds of times per road chunk.
    private static void RoadSurface(AlpineMesh surface,Vector3 ap,Vector3 bp,Vector3 ar,Vector3 br,
        in AlpineRoadPath.Sample a,in AlpineRoadPath.Sample b,float left,float right,Color pavement,bool alongRoad,
        float widening = 0)
    {
        surface.RoadQuad(ap+ar*left+Vector3.up*AsphaltHeight,bp+br*(left-widening)+Vector3.up*AsphaltHeight,
            bp+br*(right+widening)+Vector3.up*AsphaltHeight,ap+ar*right+Vector3.up*AsphaltHeight,a.Normal,b.Normal,pavement,
            new Vector2(left,(float)(a.distance%10240)),
            new Vector2(right,(float)(a.distance%10240+b.distance-a.distance)),alongRoad);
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
