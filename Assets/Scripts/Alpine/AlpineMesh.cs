using System.Collections;
using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

// A type-backed shader enum avoids the seven-entry limit of the inline
// MaterialEnumDrawer constructor and keeps timber selectable in the inspector.
public enum AlpineSurfaceTreatment { Pigment, Meadow, Limestone, Foliage, Ink, Props, Grass, Timber }

// Chunk-sized batches, not a GameObject per tree, grass blade or wall block.
public sealed class AlpineMesh
{
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<Vector2> uv = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();
    private List<Vector3> outlineNormals;
    private bool hasOutlineNormals;
    private List<Vector2> flowUV;
    private bool hasFlowUV;
    private readonly List<int> uploadIndices = new List<int>();
    private readonly Vector3[] pineFace = new Vector3[8];
    private readonly Vector2[] pineFaceProjection = new Vector2[8];
    private readonly int[] pineFaceOrder = new int[8];
    private readonly Vector3[] boxCorners = new Vector3[8];
    private static readonly Vector3[] RockVertices =
    {
        new Vector3(-1,1.618034f,0).normalized, new Vector3(1,1.618034f,0).normalized,
        new Vector3(-1,-1.618034f,0).normalized, new Vector3(1,-1.618034f,0).normalized,
        new Vector3(0,-1,1.618034f).normalized, new Vector3(0,1,1.618034f).normalized,
        new Vector3(0,-1,-1.618034f).normalized, new Vector3(0,1,-1.618034f).normalized,
        new Vector3(1.618034f,0,-1).normalized, new Vector3(1.618034f,0,1).normalized,
        new Vector3(-1.618034f,0,-1).normalized, new Vector3(-1.618034f,0,1).normalized
    };
    private static readonly int[] RockFaces =
    {
        0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
        1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
        3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
        4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
    };
    private Vector2 uvOffset;
    private Vector3[] clipA, clipB, clipNormals;
    private static readonly float[] PineBottomHeights = { .25f, .41f, .57f, .72f, .85f };
    private static readonly float[] PineTopHeights = { .59f, .73f, .86f, .96f, 1.04f };
    public static readonly object WaitingForCollider = new object();
    public static readonly object WaitingForUpload = new object();
    // Negative during synchronous warm-up; the streaming service grants one
    // upload per rendered frame to avoid flooding the graphics command queue.
    public static int StreamingUploadsRemaining = -1;
    public static string StreamingOperation, StreamingMeshName;
    private const MeshColliderCookingOptions ColliderOptions = MeshColliderCookingOptions.CookForFasterSimulation |
        MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices |
        MeshColliderCookingOptions.UseFastMidphase;

    private struct CookMeshJob : IJob
    {
        public EntityId meshId;
        public void Execute() { Physics.BakeMesh(meshId, false, ColliderOptions); }
    }

    // Each job owns a distinct, immutable mesh. Let asphalt, shoulders and
    // verge cook together while the main thread uploads the remaining visuals.
    public sealed class ColliderBatch : System.IDisposable
    {
        private readonly List<(Mesh mesh, GameObject target, TireEffectSurface.Kind surface)> pending = new(4);
        private JobHandle fence;

        internal void Schedule(Mesh mesh, GameObject target, TireEffectSurface.Kind surface)
        {
            var job = new CookMeshJob { meshId = mesh.GetEntityId() }.Schedule();
            fence = JobHandle.CombineDependencies(fence, job);
            pending.Add((mesh, target, surface));
            JobHandle.ScheduleBatchedJobs();
        }

        public IEnumerator AttachSteps()
        {
            while (!fence.IsCompleted) yield return WaitingForCollider;
            fence.Complete();
            foreach (var item in pending)
            {
                AttachCollider(item.target, item.mesh, item.surface);
                yield return null;
            }
        }

        // Cancellation must finish all workers before the owner frees meshes.
        public void Dispose() => fence.Complete();
    }

    private static void AttachCollider(GameObject target, Mesh mesh, TireEffectSurface.Kind surface)
    {
        StreamingOperation = "Collider attachment";
        var collision = target.AddComponent<MeshCollider>();
        collision.cookingOptions = ColliderOptions;
        collision.sharedMesh = mesh;
        target.AddComponent<TireEffectSurface>().surface = surface;
    }
    public int VertexCount => vertices.Count;
    public int VertexCapacity => vertices.Capacity;
    // Sakura Parking reads signed face coordinates instead of world metres.
    public bool UsePanelUVs { get; set; }

    // Clipping can leave micrometre-wide slivers. These may have zero or
    // unstable normals in PhysX even though a vertical ray still hits them.
    public static bool IsStableSurfaceTriangle(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, bc = c - b;
        float longest = Mathf.Max(ab.sqrMagnitude, Mathf.Max(ac.sqrMagnitude, bc.sqrMagnitude));
        float minimumArea = Mathf.Max(.00001f, longest * .000001f);
        return Vector3.Cross(ab, ac).y > minimumArea;
    }

    public AlpineMesh(Vector2 uvOffset = default) { this.uvOffset = uvOffset; }

    public void Reuse(Vector2 offset)
    {
        vertices.Clear(); normals.Clear(); colors.Clear(); uv.Clear(); triangles.Clear();
        outlineNormals?.Clear(); hasOutlineNormals = false;
        flowUV?.Clear(); hasFlowUV=false;
        UsePanelUVs = false;
        uvOffset = offset;
    }

    public void Reserve(int capacity, bool auxiliaryStreams = false)
    {
        if (vertices.Capacity < capacity)
            vertices.Capacity = normals.Capacity = colors.Capacity = uv.Capacity = triangles.Capacity = capacity;
        if(auxiliaryStreams)
        {
            if(outlineNormals==null)outlineNormals=new List<Vector3>(capacity);
            else if(outlineNormals.Capacity<capacity)outlineNormals.Capacity=capacity;
            if(flowUV==null)flowUV=new List<Vector2>(capacity);
            else if(flowUV.Capacity<capacity)flowUV.Capacity=capacity;
            if(uploadIndices.Capacity<12288)uploadIndices.Capacity=12288;
            while(uploadIndices.Count<12288)uploadIndices.Add(uploadIndices.Count);
        }
    }

    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        if (UsePanelUVs) color.a = 1; // Alpha selects the menu shader's finish, not brightness.
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        int first = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        for (int i = 0; i < 3; i++)
        {
            normals.Add(normal); colors.Add(color); triangles.Add(first + i);
            if (hasOutlineNormals) outlineNormals.Add(normal);
            if (hasFlowUV) flowUV.Add(Vector2.zero);
        }
        if (UsePanelUVs)
        {
            // Triangle fans: ink only the outer rim BC, never the radial joins.
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.right);
            return;
        }
        uv.Add(new Vector2(a.x, a.z) + uvOffset);
        uv.Add(new Vector2(b.x, b.z) + uvOffset);
        uv.Add(new Vector2(c.x, c.z) + uvOffset);
    }

    public void SetLastFlowUV(Vector2 a,Vector2 b,Vector2 c)
    {
        if(flowUV==null)flowUV=new List<Vector2>();
        if(!hasFlowUV)
        {
            for(int i=0;i<vertices.Count;i++)flowUV.Add(Vector2.zero);
            hasFlowUV=true;
        }
        int first=vertices.Count-3;
        flowUV[first]=a;flowUV[first+1]=b;flowUV[first+2]=c;
    }

    // Optional streamed canopy payload. Original surface/tree colours are never
    // routed through this; the forest shader reads blue as baked soft occlusion.
    public IEnumerator BakeBlueChannelSteps(System.Func<Vector3,float> sample)
    {
        for(int i=0;i<vertices.Count;i++)
        {
            Color color=colors[i];color.b=sample(vertices[i]);colors[i]=color;
            if((i&31)==31)yield return null;
        }
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        Triangle(a, b, c, color); Triangle(a, c, d, color);
        if (UsePanelUVs) SetLastQuadUV(-Vector2.one, Vector2.one);
    }

    public void SmoothTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Color color)
    {
        Triangle(a, b, c, color);
        int last = normals.Count - 3;
        normals[last] = na; normals[last + 1] = nb; normals[last + 2] = nc;
    }

    public void SmoothTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc,
        Color ca, Color cb, Color cc)
    {
        SmoothTriangle(a, b, c, na, nb, nc, ca);
        int last = colors.Count - 3;
        colors[last] = ca; colors[last + 1] = cb; colors[last + 2] = cc;
    }

    // Paint follows the actual conformed asphalt triangles, including their
    // inserted terrain intersections, instead of floating over a different plane.
    public void OverlayTriangle(AlpineMesh surface, int begin, int end, Vector3 a, Vector3 b, Vector3 c, Color color,
        float lift = .009f, Vector3? coverage = null)
    {
        // Optional per-corner grass coverage for trails across the meadow.
        // Interpolate in XZ before lifting the clipped vertices onto the slope.
        float sourceArea = coverage.HasValue ? Cross2D(b-a,c-a) : 1;
        if (Mathf.Abs(sourceArea) < .0000001f) return;
        Color Paint(Vector3 p)
        {
            Vector3 alpha = coverage.Value;
            Color shade = color;
            shade.a = Mathf.Clamp01(alpha.x + ((alpha.y-alpha.x)*Cross2D(p-a,c-a) +
                (alpha.z-alpha.x)*Cross2D(b-a,p-a)) / sourceArea);
            return shade;
        }
        if (clipA == null) { clipA = new Vector3[12]; clipB = new Vector3[12]; clipNormals = new Vector3[12]; }
        float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
        float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
        for (int vertex = begin; vertex < end; vertex += 3)
        {
            Vector3 sa = surface.vertices[vertex], sb = surface.vertices[vertex + 1], sc = surface.vertices[vertex + 2];
            if (Mathf.Min(sa.x, Mathf.Min(sb.x, sc.x)) > maxX || Mathf.Max(sa.x, Mathf.Max(sb.x, sc.x)) < minX ||
                Mathf.Min(sa.z, Mathf.Min(sb.z, sc.z)) > maxZ || Mathf.Max(sa.z, Mathf.Max(sb.z, sc.z)) < minZ) continue;
            clipA[0] = a; clipA[1] = b; clipA[2] = c;
            int count = ClipEdge(clipA, 3, clipB, sa, sb);
            count = ClipEdge(clipB, count, clipA, sb, sc);
            count = ClipEdge(clipA, count, clipB, sc, sa);
            if (count < 3) continue;
            float area = Cross2D(sb - sa, sc - sa);
            if (Mathf.Abs(area) < .0000001f) continue;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = clipB[i];
                float v = Cross2D(p - sa, sc - sa) / area, w = Cross2D(sb - sa, p - sa) / area, u = 1 - v - w;
                p.y = sa.y * u + sb.y * v + sc.y * w + lift;
                // Let the worn tread win where two feathered trails meet.
                if (coverage.HasValue) p.y -= lift*.75f*Paint(p).a;
                clipB[i] = p;
                clipNormals[i] = surface.normals[vertex] * u + surface.normals[vertex + 1] * v + surface.normals[vertex + 2] * w;
            }
            for (int i = 1; i + 1 < count; i++)
            {
                if (Mathf.Abs(Cross2D(clipB[i] - clipB[0], clipB[i + 1] - clipB[0])) < .0000001f) continue;
                if (coverage.HasValue)
                    SmoothTriangle(clipB[0], clipB[i], clipB[i + 1], clipNormals[0], clipNormals[i], clipNormals[i + 1],
                        Paint(clipB[0]),Paint(clipB[i]),Paint(clipB[i+1]));
                else SmoothTriangle(clipB[0], clipB[i], clipB[i + 1], clipNormals[0], clipNormals[i], clipNormals[i + 1], color);
            }
        }
    }

    private static int ClipEdge(Vector3[] source, int count, Vector3[] result, Vector3 a, Vector3 b)
    {
        int written = 0;
        if (count == 0) return 0;
        Vector3 previous = source[count - 1];
        float previousDistance = -Cross2D(b - a, previous - a);
        for (int i = 0; i < count; i++)
        {
            Vector3 current = source[i];
            float distance = -Cross2D(b - a, current - a);
            if ((distance >= 0) != (previousDistance >= 0))
                result[written++] = Vector3.LerpUnclamped(previous, current, Mathf.Clamp01(previousDistance / (previousDistance - distance)));
            if (distance >= 0) result[written++] = current;
            previous = current; previousDistance = distance;
        }
        return written;
    }

    private static float Cross2D(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;

    // Two well-conditioned triangles per road span. UVs use distance/across
    // for wood and Touge wear, logical-world XZ elsewhere.
    public void RoadQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        Vector3 startNormal, Vector3 endNormal, Color color, Vector2 startUV, Vector2 endUV, bool alongRoad)
    {
        SmoothTriangle(a, b, c, startNormal, endNormal, endNormal, color);
        SmoothTriangle(a, c, d, startNormal, endNormal, startNormal, color);
        if (alongRoad) SetLastQuadUV(startUV, endUV);
    }

    // Apply a Sakura Parking finish after generating the panel UVs and edges.
    public void SetPanelFinish(int first, byte finish)
    {
        for (int i = first; i < colors.Count; i++)
        {
            Color paint = colors[i];
            paint.a = finish / 255f;
            colors[i] = paint;
        }
    }

    public void SetLastQuadAlpha(float start, float end)
    {
        int first = colors.Count - 6;
        Color a = colors[first], b = a;
        a.a = start;
        b.a = end;
        colors[first] = colors[first + 3] = colors[first + 5] = a;
        colors[first + 1] = colors[first + 2] = colors[first + 4] = b;
    }

    public void SetLastQuadAcross()
    {
        // RoadQuad winds the two triangles as left-left-right, left-right-right.
        int first = colors.Count - 6;
        Color left = colors[first];
        left.a = 0;
        colors[first] = colors[first + 1] = colors[first + 3] = left;
    }

    public void SetLastQuadUV(Vector2 startUV, Vector2 endUV)
    {
        int first = vertices.Count - 6;
        uv[first] = new Vector2(startUV.x, startUV.y);
        uv[first + 1] = new Vector2(startUV.x, endUV.y);
        uv[first + 2] = new Vector2(endUV.x, endUV.y);
        uv[first + 3] = uv[first];
        uv[first + 4] = uv[first + 2];
        uv[first + 5] = new Vector2(endUV.x, startUV.y);
    }

    public void Box(Vector3 center, Vector3 right, Vector3 forward, Vector3 size, Color color,
        bool outlined = false, bool inkEdges = true)
    {
        if (outlined) EnsureOutlineNormals();
        int begin = vertices.Count;
        Vector3 r = right * size.x * .5f, f = forward * size.z * .5f, u = Vector3.up * size.y * .5f;
        Quad(center-r-u-f, center-r+u-f, center+r+u-f, center+r-u-f, color);
        Quad(center+r-u+f, center+r+u+f, center-r+u+f, center-r-u+f, color);
        Quad(center-r-u+f, center-r+u+f, center-r+u-f, center-r-u-f, color);
        Quad(center+r-u-f, center+r+u-f, center+r+u+f, center+r-u+f, color);
        Quad(center-r+u-f, center-r+u+f, center+r+u+f, center+r+u-f, color);
        Quad(center-r-u+f, center-r-u-f, center+r-u-f, center+r-u+f, color);
        if (outlined)
        {
            boxCorners[0] = center-r-u-f; boxCorners[1] = center+r-u-f;
            boxCorners[2] = center+r-u+f; boxCorners[3] = center-r-u+f;
            for (int i = 0; i < 4; i++) boxCorners[i + 4] = boxCorners[i] + u * 2;
            Color pen = new Color(.025f, .032f, .028f);
            for (int i = 0; inkEdges && i < 4; i++)
            {
                int next = (i + 1) % 4;
                InkEdge(boxCorners[i], boxCorners[next], .003f, pen);
                InkEdge(boxCorners[i + 4], boxCorners[next + 4], .003f, pen);
                InkEdge(boxCorners[i], boxCorners[i + 4], .003f, pen);
            }
            var basis = Matrix4x4.identity;
            basis.SetColumn(0, new Vector4(right.x, right.y, right.z, 0));
            basis.SetColumn(2, new Vector4(forward.x, forward.y, forward.z, 0));
            var inverse = basis.inverse;
            var normalTransform = inverse.transpose;
            for (int i = begin; i < vertices.Count; i++)
            {
                Vector3 local = inverse.MultiplyVector(vertices[i] - center);
                Vector3 corner = new Vector3(Mathf.Sign(local.x), Mathf.Sign(local.y), Mathf.Sign(local.z));
                outlineNormals[i] = normalTransform.MultiplyVector(corner).normalized;
            }
        }
    }

    // One closed post with a painted band, not stacked outlined boxes. All
    // colour splits share shell normals; no cap/ink line crosses a side face.
    public void ReflectorPost()
    {
        EnsureOutlineNormals();
        int begin = vertices.Count;
        const float half = .05f, height = .82f;
        Color paint = new Color(.94f, .925f, .81f), band = new Color(.075f, .10f, .09f);
        for (int side = 0; side < 4; side++)
        {
            Vector3 a = side == 0 ? new Vector3(-half, 0, -half) :
                side == 1 ? new Vector3(half, 0, -half) :
                side == 2 ? new Vector3(half, 0, half) : new Vector3(-half, 0, half);
            Vector3 b = side == 0 ? new Vector3(half, 0, -half) :
                side == 1 ? new Vector3(half, 0, half) :
                side == 2 ? new Vector3(-half, 0, half) : new Vector3(-half, 0, -half);
            Face(0, .6375f, paint);
            Face(.6375f, .7225f, band);
            Face(.7225f, height, paint);
            void Face(float bottom, float top, Color color) =>
                Quad(a + Vector3.up * bottom, a + Vector3.up * top,
                    b + Vector3.up * top, b + Vector3.up * bottom, color);
        }
        Quad(new Vector3(-half, height, -half), new Vector3(-half, height, half),
            new Vector3(half, height, half), new Vector3(half, height, -half), paint);
        Quad(new Vector3(-half, 0, half), new Vector3(-half, 0, -half),
            new Vector3(half, 0, -half), new Vector3(half, 0, half), paint);
        for (int i = begin; i < vertices.Count; i++)
        {
            Vector3 p = vertices[i];
            // Continuous along each upright edge, including the band joins.
            outlineNormals[i] = new Vector3(Mathf.Sign(p.x),
                Mathf.Lerp(-1, 1, p.y / height), Mathf.Sign(p.z)).normalized;
        }
    }

    // Continuous bridge volume: no end caps or ink strokes at tessellation/
    // road-chunk joins. Independent shell normals weld the curved silhouette.
    public void RibbonBox(Vector3 a, Vector3 b, Vector3 ar, Vector3 br,
        float halfWidth, float bottom, float top, Color color,
        bool capStart, bool capEnd, bool topFace = true)
    {
        EnsureOutlineNormals();
        Vector3 al = a - ar * halfWidth + Vector3.up * bottom;
        Vector3 bl = b - br * halfWidth + Vector3.up * bottom;
        Vector3 cr = b + br * halfWidth + Vector3.up * bottom;
        Vector3 dr = a + ar * halfWidth + Vector3.up * bottom;
        Vector3 rise = Vector3.up * (top - bottom), forward = (b - a).normalized;
        Vector3 start = capStart ? -forward : Vector3.zero, end = capEnd ? forward : Vector3.zero;
        Vector3 aln = (-ar - Vector3.up + start).normalized, bln = (-br - Vector3.up + end).normalized;
        Vector3 crn = (br - Vector3.up + end).normalized, drn = (ar - Vector3.up + start).normalized;
        Vector3 alt = (-ar + Vector3.up + start).normalized, blt = (-br + Vector3.up + end).normalized;
        Vector3 crt = (br + Vector3.up + end).normalized, drt = (ar + Vector3.up + start).normalized;
        Face(al, bl, bl + rise, al + rise, aln, bln, blt, alt);
        Face(dr, dr + rise, cr + rise, cr, drn, drt, crt, crn);
        Face(al, dr, cr, bl, aln, drn, crn, bln);
        if (topFace) Face(al + rise, bl + rise, cr + rise, dr + rise, alt, blt, crt, drt);
        if (capStart) Face(al, al + rise, dr + rise, dr, aln, alt, drt, drn);
        if (capEnd) Face(cr, cr + rise, bl + rise, bl, crn, crt, blt, bln);

        void Face(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 pn, Vector3 qn, Vector3 rn, Vector3 sn)
        {
            int first = vertices.Count;
            Quad(p, q, r, s, color);
            outlineNormals[first] = pn; outlineNormals[first + 1] = qn; outlineNormals[first + 2] = rn;
            outlineNormals[first + 3] = pn; outlineNormals[first + 4] = rn; outlineNormals[first + 5] = sn;
        }
    }

    public void InkLine(Vector3 a, Vector3 b, float width, Color color)
    {
        Vector3 direction = (b - a).normalized;
        Vector3 across = Vector3.Cross(direction, Vector3.up).normalized;
        if (across.sqrMagnitude < .01f) across = Vector3.right;
        Vector3 edge = Vector3.Cross(direction, across).normalized * width;
        Quad(a - edge, b - edge, b + edge, a + edge, color);
        Quad(a + edge, b + edge, b - edge, a - edge, color);
    }

    private void InkEdge(Vector3 a, Vector3 b, float width, Color color)
    {
        // Two crossed, double-sided strips: real-area triangles visible from
        // either side, rather than collapsed vertices expanded only by a shader.
        InkLine(a, b, width, color);
        Vector3 direction = (b - a).normalized;
        Vector3 edge = Vector3.Cross(direction, Vector3.up).normalized;
        if (edge.sqrMagnitude < .01f) edge = Vector3.right;
        edge *= width;
        Quad(a-edge, b-edge, b+edge, a+edge, color);
        Quad(a+edge, b+edge, b-edge, a-edge, color);
    }

    public void Pine(Vector3 p, float height, float width, float angle, Color green, AlpineMesh ink = null)
    {
        EnsureOutlineNormals();
        Vector3 r = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Vector3 f = Vector3.Cross(r, Vector3.up);
        int begin = vertices.Count;
        Color bark = new Color(.34f, .26f, .21f);
        Color pen = new Color(.055f, .085f, .055f);
        float trunk = Mathf.Clamp(height * .033f, .11f, .22f);
        Box(p + Vector3.up * height * .27f, r, f, new Vector3(trunk, height * .54f, trunk), bark);
        ink?.InkLine(p - r * trunk * .51f, p - r * trunk * .51f + Vector3.up * height * .42f, .012f, pen);
        int canopyBegin = vertices.Count;
        for (int tier = 0; tier < PineBottomHeights.Length; tier++)
        {
            float bottom = height * PineBottomHeights[tier];
            float radius = width * (1f - tier * .19f);
            Vector3 lean = r * height * .022f * PineTopHeights[tier];
            Vector3 tip = p + lean + Vector3.up * (height * PineTopHeights[tier]);
            for (int k = 0; k < 6; k++)
            {
                float a = angle + k * Mathf.PI / 3, b = a + Mathf.PI / 3;
                float ra = radius * (1f + Mathf.Sin(a * 3 + tier) * .10f);
                float rb = radius * (1f + Mathf.Sin(b * 3 + tier) * .10f);
                Vector3 v0 = p + lean * .5f + new Vector3(Mathf.Cos(a) * ra, bottom + (k % 2) * height * .024f, Mathf.Sin(a) * ra);
                Vector3 v1 = p + lean * .5f + new Vector3(Mathf.Cos(b) * rb, bottom + ((k + 1) % 2) * height * .024f, Mathf.Sin(b) * rb);
                float mid = (a + b) * .5f;
                Vector3 branch = p + lean * .5f + new Vector3(Mathf.Cos(mid) * radius * 1.10f,
                    bottom - height * .025f, Mathf.Sin(mid) * radius * 1.10f);
                Vector3 radial0 = v0 - p; radial0.y = 0;
                Vector3 radial1 = v1 - p; radial1.y = 0;
                // A projecting branch followed by a recessed notch breaks the
                // long straight side of each tier, as in the painted reference.
                Vector3 shoulder0 = Vector3.Lerp(tip, v0, .60f) + radial0 * .24f;
                Vector3 notch0 = Vector3.Lerp(tip, v0, .69f) - radial0 * .07f;
                Vector3 shoulder1 = Vector3.Lerp(tip, v1, .60f) + radial1 * .24f;
                Vector3 notch1 = Vector3.Lerp(tip, v1, .69f) - radial1 * .07f;
                Color face = green * (k % 3 == 0 ? 1.04f : .98f) * (1f + tier * .025f);
                pineFace[0] = v0; pineFace[1] = notch0; pineFace[2] = shoulder0; pineFace[3] = tip;
                pineFace[4] = shoulder1; pineFace[5] = notch1; pineFace[6] = v1; pineFace[7] = branch;
                PineFace(face, Vector3.Cross(tip - v0, v1 - v0).normalized);
                Vector3 underside = p + lean * .5f + Vector3.up * bottom;
                Triangle(v0, branch, underside, green * .82f);
                Triangle(branch, v1, underside, green * .82f);
                // Actual branch-edge geometry: a restrained ink silhouette,
                // not identical stacked cone primitives with a flat fill.
                ink?.InkLine(v0, branch, .013f, pen);
                ink?.InkLine(branch, v1, .013f, pen);
            }
        }
        // Shared radial normals make a closed silhouette shell at hard face
        // splits. The foliage shader still lights the real flat face normals.
        for (int i = begin; i < vertices.Count; i++)
        {
            Vector3 radial = vertices[i] - p;
            float rise = radial.y / height;
            radial.y = 0;
            if (i >= canopyBegin) radial.y = height * (rise > .98f ? .15f : .018f);
            outlineNormals[i] = radial.sqrMagnitude > .000001f ? radial.normalized : Vector3.up;
        }
    }

    public void Bush(Vector3 p, float size, float angle, Color green)
    {
        // Reuse the faceted rock topology for three overlapping leafy lobes.
        for (int lobe = 0; lobe < 3; lobe++)
        {
            float a = angle + lobe * 2.0944f;
            Limestone(p + new Vector3(Mathf.Cos(a), .26f, Mathf.Sin(a)) * size * .38f,
                size * (lobe == 0 ? .72f : .56f), a, green, true);
        }
    }

    private void PineFace(Color color, Vector3 normal)
    {
        // A true concave polygon, not an overlapping triangle fan: the branch
        // notch must cut into the silhouette without holes or diagonal ink.
        Vector3 u = (pineFace[6] - pineFace[0]).normalized;
        Vector3 v = Vector3.Cross(normal, u);
        float area = 0;
        for (int i = 0; i < 8; i++)
        {
            pineFaceProjection[i] = new Vector2(Vector3.Dot(pineFace[i], u), Vector3.Dot(pineFace[i], v));
            pineFaceOrder[i] = i;
        }
        for (int i = 0; i < 8; i++) area += Cross(pineFaceProjection[i], pineFaceProjection[(i + 1) % 8]);
        float winding = area >= 0 ? 1 : -1;
        int count = 8;
        while (count > 3)
        {
            bool clipped = false;
            for (int i = 0; i < count; i++)
            {
                int a = pineFaceOrder[(i + count - 1) % count], b = pineFaceOrder[i], c = pineFaceOrder[(i + 1) % count];
                Vector2 pa = pineFaceProjection[a], pb = pineFaceProjection[b], pc = pineFaceProjection[c];
                if (Cross(pb - pa, pc - pb) * winding <= 1e-8f) continue;
                bool occupied = false;
                for (int j = 0; j < count; j++)
                {
                    int index = pineFaceOrder[j];
                    if (index == a || index == b || index == c) continue;
                    Vector2 p = pineFaceProjection[index];
                    if (Cross(pb - pa, p - pa) * winding >= -1e-8f &&
                        Cross(pc - pb, p - pb) * winding >= -1e-8f &&
                        Cross(pa - pc, p - pc) * winding >= -1e-8f) { occupied = true; break; }
                }
                if (occupied) continue;
                SmoothTriangle(pineFace[a], pineFace[b], pineFace[c], normal, normal, normal, color);
                for (int j = i; j < count - 1; j++) pineFaceOrder[j] = pineFaceOrder[j + 1];
                count--; clipped = true; break;
            }
            if (!clipped) break;
        }
        if (count == 3)
            SmoothTriangle(pineFace[pineFaceOrder[0]], pineFace[pineFaceOrder[1]], pineFace[pineFaceOrder[2]],
                normal, normal, normal, color);

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }

    public void GrassClump(Vector3 p, float height, float phase, Color color)
    {
        for (int i = 0; i < 3; i++)
        {
            float a = phase + i * 2.2f;
            Vector3 r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 foot = p + r * .055f;
            float h = height * (i == 1 ? 1f : .72f);
            Vector3 tip = foot + Vector3.up * h + r * h * .34f;
            Vector3 edge = Vector3.Cross(r, Vector3.up) * Mathf.Max(.018f, h * .075f);
            Vector3 knee = foot + Vector3.up * h * .48f + r * h * .12f + edge * .60f;
            // Bent, double-sided folded blades read as a little 3D grass model
            // instead of nearly invisible straight dark needles.
            Triangle(foot - edge, tip, knee, color * 1.04f);
            Triangle(foot - edge, knee, foot + edge, color * .91f);
            Triangle(knee, tip, foot - edge, color * 1.04f);
            Triangle(foot + edge, knee, foot - edge, color * .91f);
        }
    }

    public void Limestone(Vector3 p, float size, float angle, Color color, bool preservePigment = false)
    {
        EnsureOutlineNormals();
        int begin = vertices.Count;
        Vector3 right = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
        Vector3 forward = Vector3.Cross(right,Vector3.up);
        float height = .65f+.10f*Mathf.Sin(angle*3.7f);
        float width = .87f+.10f*Mathf.Sin(angle*2.1f);
        float grey = Mathf.Clamp(color.grayscale,.54f,.70f);
        Color stone = preservePigment ? color : new Color(grey,grey*1.01f,grey*1.025f);
        Vector3 center = p + Vector3.up * size * .20f;
        // A deformed, once-subdivided icosahedron: rounded faceted boulders,
        // not a cone, a pitched roof or a stack of rings. Only 80 triangles.
        for (int i = 0; i < RockFaces.Length; i += 3)
        {
            Vector3 a = RockVertices[RockFaces[i]],b = RockVertices[RockFaces[i+1]],c = RockVertices[RockFaces[i+2]];
            Vector3 ab = (a+b).normalized,bc = (b+c).normalized,ca = (c+a).normalized;
            Emit(a,ab,ca); Emit(b,bc,ab); Emit(c,ca,bc); Emit(ab,bc,ca);
        }
        for (int i = begin; i < vertices.Count; i++)
            outlineNormals[i] = (vertices[i] - center).normalized;

        Vector3 Point(Vector3 n)
        {
            float irregular = .96f+.045f*Mathf.Sin(Vector3.Dot(n,new Vector3(13,17,23))+angle*4);
            return center+(right*n.x*width+Vector3.up*n.y*height+forward*n.z*.79f)*size*irregular;
        }
        void Emit(Vector3 a,Vector3 b,Vector3 c) => Triangle(Point(a),Point(b),Point(c),stone);
    }

    private void EnsureOutlineNormals()
    {
        if (hasOutlineNormals) return;
        if (outlineNormals == null) outlineNormals = new List<Vector3>();
        outlineNormals.Clear(); outlineNormals.AddRange(normals);
        hasOutlineNormals = true;
    }

    // The lit pass needs flat facets. Weld only the extrusion directions so
    // an ink hull stays closed around hard corners and across upload splits.
    public void PreparePropInk()
    {
        EnsureOutlineNormals();
        var sums = new Dictionary<Vector3,Vector3>();
        for (int i = 0; i < vertices.Count; i++)
        {
            sums.TryGetValue(vertices[i],out var sum);
            sums[vertices[i]] = sum + normals[i];
        }
        for (int i = 0; i < vertices.Count; i++)
            outlineNormals[i] = sums[vertices[i]].normalized;
    }

    // Final upload for generated panels. Keep six corners during authoring
    // (per-triangle UVs and weighted ink normals), then index shared diagonal
    // corners only when *all* vertex data matches. Reuse before writing again.
    internal Mesh FinishPanels(string name)
    {
        if(!UsePanelUVs || hasFlowUV) return ToMesh(name);
        int count=0;
        bool Same(int a,int b) => vertices[a].Equals(vertices[b]) && normals[a].Equals(normals[b]) &&
            colors[a].Equals(colors[b]) && uv[a].Equals(uv[b]) &&
            (!hasOutlineNormals || outlineNormals[a].Equals(outlineNormals[b]));
        void Copy(int i)
        {
            vertices[count]=vertices[i]; normals[count]=normals[i];
            colors[count]=colors[i]; uv[count]=uv[i];
            if(hasOutlineNormals) outlineNormals[count]=outlineNormals[i];
            triangles[i]=count++;
        }
        for(int i=0;i<vertices.Count;)
        {
            bool quad=i+5<vertices.Count && Same(i,i+3) && Same(i+2,i+4);
            Copy(i); Copy(i+1); Copy(i+2);
            if(quad)
            {
                triangles[i+3]=triangles[i]; triangles[i+4]=triangles[i+2];
                Copy(i+5);
            }
            i+=quad ? 6 : 3;
        }
        int tail=vertices.Count-count;
        vertices.RemoveRange(count,tail); normals.RemoveRange(count,tail);
        colors.RemoveRange(count,tail); uv.RemoveRange(count,tail);
        if(hasOutlineNormals) outlineNormals.RemoveRange(count,tail);
        return ToMesh(name);
    }

    public Mesh ToMesh(string name)
    {
        if (vertices.Count == 0) return null;
        var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
        mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0, false); mesh.RecalculateBounds();
        if (hasFlowUV) mesh.SetUVs(1,flowUV);
        else if (hasOutlineNormals) mesh.SetUVs(1, outlineNormals);
        return mesh;
    }

    public GameObject Bake(string name, Transform parent, Material material, bool collider = false, bool shadows = true)
    {
        var mesh = ToMesh(name);
        if (!mesh) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    // Each MoveNext is a small upload/cooking step. The owning root remains
    // inactive until all its surfaces and collision meshes are complete.
    public IEnumerator BakeSteps(string name, Transform parent, Material material, bool collider = false, bool shadows = true,
        bool backgroundCollider = false, bool visible = true, int maximumUploadVertices = 6144,
        TireEffectSurface.Kind tireSurface = TireEffectSurface.Kind.None, bool discardCpuCopy = false,
        ColliderBatch batch = null)
    {
        if (vertices.Count == 0) yield break;
        if(maximumUploadVertices>0&&vertices.Count>maximumUploadVertices&&!collider&&visible)
        {
            foreach(var step in PartitionedBakeSteps(name,parent,material,shadows,maximumUploadVertices,discardCpuCopy))yield return step;
            yield break;
        }
        StreamingOperation = "Mesh object creation"; StreamingMeshName = name;
        var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.enabled = visible;
        renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        yield return null;
        StreamingOperation = "Mesh vertices/normals"; StreamingMeshName = name;
        mesh.SetVertices(vertices);
        if (visible) mesh.SetNormals(normals);
        yield return null;
        if (visible)
        {
            StreamingOperation = "Mesh colours/UVs"; StreamingMeshName = name;
            mesh.SetColors(colors); mesh.SetUVs(0, uv);
            if (hasFlowUV) mesh.SetUVs(1,flowUV);
            else if (hasOutlineNormals) mesh.SetUVs(1, outlineNormals);
        }
        yield return null;
        StreamingOperation = "Mesh triangles/bounds"; StreamingMeshName = name;
        mesh.SetTriangles(triangles, 0, false); mesh.RecalculateBounds();
        yield return null;
        StreamingOperation = "Mesh upload"; StreamingMeshName = name;
        if (visible)
        {
            while(StreamingUploadsRemaining==0)yield return WaitingForUpload;
            if(StreamingUploadsRemaining>0)StreamingUploadsRemaining--;
            StreamingOperation="Mesh upload";StreamingMeshName=name;
            mesh.UploadMeshData(discardCpuCopy && !collider && !Application.isEditor);
        }
        yield return null;
        if (collider)
        {
            StreamingOperation = "Collider bake scheduling"; StreamingMeshName = name;
            if (batch != null)
            {
                batch.Schedule(mesh, go, tireSurface);
                yield break;
            }
            if (backgroundCollider)
            {
                // Bake the SAME collision geometry/options on a worker. Keep the
                // mesh alive and immutable until the job has completed.
                JobHandle cook = new CookMeshJob { meshId = mesh.GetEntityId() }.Schedule();
                JobHandle.ScheduleBatchedJobs();
                try
                {
                    while (!cook.IsCompleted) yield return WaitingForCollider;
                    cook.Complete();
                }
                finally { cook.Complete(); } // Also safe on scene unload/rebuild.
            }
            AttachCollider(go, mesh, tireSurface);
        }
        yield return null;
    }

    private IEnumerable<object> PartitionedBakeSteps(string name,Transform parent,Material material,bool shadows,int limit,
        bool discardCpuCopy)
    {
        // Retain every triangle/attribute; split only upload and renderer bounds.
        // This also culls off-screen strips of the 9 km-wide background bands.
        if(triangles.Count!=vertices.Count)
            throw new System.InvalidOperationException("Partitioned uploads require AlpineMesh's unshared triangle topology.");
        var group=new GameObject(name);
        group.transform.SetParent(parent,false);
        limit=Mathf.Max(3,limit-limit%3);
        while(uploadIndices.Count<limit)
        {
            uploadIndices.Add(uploadIndices.Count);
            if((uploadIndices.Count&2047)==0)yield return null;
        }
        for(int start=0;start<vertices.Count;start+=limit)
        {
            int count=Mathf.Min(limit,vertices.Count-start);
            StreamingOperation="Mesh object creation";StreamingMeshName=name;
            var mesh=new Mesh {name=name,indexFormat=count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            var go=new GameObject(name);
            go.transform.SetParent(group.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;
            yield return null;
            StreamingOperation="Mesh vertices/normals";StreamingMeshName=name;
            mesh.SetVertices(vertices,start,count);
            mesh.SetNormals(normals,start,count);
            yield return null;
            StreamingOperation="Mesh colours/UVs";StreamingMeshName=name;
            mesh.SetColors(colors,start,count);
            mesh.SetUVs(0,uv,start,count);
            if(hasFlowUV)mesh.SetUVs(1,flowUV,start,count);
            else if(hasOutlineNormals)mesh.SetUVs(1,outlineNormals,start,count);
            yield return null;
            StreamingOperation="Mesh triangles/bounds";StreamingMeshName=name;
            mesh.SetTriangles(uploadIndices,0,count,0,false);
            mesh.RecalculateBounds();
            Bounds bounds=mesh.bounds;
            bounds.Expand(hasFlowUV?new Vector3(.3f,.3f,.3f):Vector3.one*.3f);
            mesh.bounds=bounds;
            yield return null;
            StreamingOperation="Mesh upload";StreamingMeshName=name;
            while(StreamingUploadsRemaining==0)yield return WaitingForUpload;
            if(StreamingUploadsRemaining>0)StreamingUploadsRemaining--;
            StreamingOperation="Mesh upload";StreamingMeshName=name;
            mesh.UploadMeshData(discardCpuCopy && !Application.isEditor);
            yield return null;
        }
    }

    public static void Release(GameObject root, HashSet<Mesh> borrowedMeshes = null, TrackGeometryBake baked = null)
    {
        if (!root) return;
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            if ((!baked || !filter.transform.IsChildOf(baked.transform)) &&
                filter.sharedMesh && (borrowedMeshes == null || !borrowedMeshes.Contains(filter.sharedMesh))
                && !SharedPostMesh(filter, filter.sharedMesh)) Destroy(filter.sharedMesh);
        Destroy(root);
    }

    public static IEnumerator ReleaseSteps(GameObject root)
    {
        if (!root) yield break;
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!filter || !filter.sharedMesh) continue;
            Mesh mesh = filter.sharedMesh;
            filter.sharedMesh = null;
            if (filter.TryGetComponent(out MeshCollider collider)) collider.sharedMesh = null;
            if (!SharedPostMesh(filter, mesh)) Destroy(mesh);
            yield return null;
        }
        if (root) Destroy(root);
    }

    // Reflectors lease one course-owned mesh. Chunk/debris destruction must not
    // invalidate the geometry of the other live chunks.
    private static bool SharedPostMesh(MeshFilter filter, Mesh mesh) =>
        filter.GetComponentInParent<TougeParkedCar>(true) ||
        (filter.TryGetComponent<AlpineRoadsidePost>(out var post) && post.UsesSharedMesh(mesh));

    public void UpdateDynamicMesh(Mesh mesh)
    {
        mesh.Clear();
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
        mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0, true);
    }

    private static void Destroy(Object value)
    {
        if (Application.isPlaying) Object.Destroy(value);
        else Object.DestroyImmediate(value);
    }
}
