using System.Collections;
using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

// Chunk-sized batches, not a GameObject per tree, grass blade or wall block.
public sealed class AlpineMesh
{
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<Vector2> uv = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();
    private Vector2 uvOffset;
    private Vector3[] clipA, clipB, clipNormals;
    private static readonly float[] PineBottomHeights = { .26f, .44f, .62f, .79f };
    private static readonly float[] PineTopHeights = { .58f, .75f, .89f, 1f };
    public static readonly object WaitingForCollider = new object();
    private const MeshColliderCookingOptions ColliderOptions = MeshColliderCookingOptions.CookForFasterSimulation |
        MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices |
        MeshColliderCookingOptions.UseFastMidphase;

    private struct CookMeshJob : IJob
    {
        public EntityId meshId;
        public void Execute() { Physics.BakeMesh(meshId, false, ColliderOptions); }
    }
    public int VertexCount => vertices.Count;

    public AlpineMesh(Vector2 uvOffset = default) { this.uvOffset = uvOffset; }

    public void Reuse(Vector2 offset)
    {
        vertices.Clear(); normals.Clear(); colors.Clear(); uv.Clear(); triangles.Clear();
        uvOffset = offset;
    }

    public void Reserve(int capacity)
    {
        if (vertices.Capacity >= capacity) return;
        vertices.Capacity = normals.Capacity = colors.Capacity = uv.Capacity = triangles.Capacity = capacity;
    }

    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        int first = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        for (int i = 0; i < 3; i++)
        {
            normals.Add(normal); colors.Add(color); triangles.Add(first + i);
        }
        uv.Add(new Vector2(a.x, a.z) + uvOffset);
        uv.Add(new Vector2(b.x, b.z) + uvOffset);
        uv.Add(new Vector2(c.x, c.z) + uvOffset);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        Triangle(a, b, c, color); Triangle(a, c, d, color);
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
    public void OverlayTriangle(AlpineMesh surface, int begin, int end, Vector3 a, Vector3 b, Vector3 c, Color color)
    {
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
                p.y = sa.y * u + sb.y * v + sc.y * w + .009f;
                clipB[i] = p;
                clipNormals[i] = surface.normals[vertex] * u + surface.normals[vertex + 1] * v + surface.normals[vertex + 2] * w;
            }
            for (int i = 1; i + 1 < count; i++)
            {
                if (Mathf.Abs(Cross2D(clipB[i] - clipB[0], clipB[i + 1] - clipB[0])) < .0000001f) continue;
                SmoothTriangle(clipB[0], clipB[i], clipB[i + 1], clipNormals[0], clipNormals[i], clipNormals[i + 1], color);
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
            if ((distance >= -.000001f) != (previousDistance >= -.000001f))
                result[written++] = Vector3.LerpUnclamped(previous, current, previousDistance / (previousDistance - distance));
            if (distance >= -.000001f) result[written++] = current;
            previous = current; previousDistance = distance;
        }
        return written;
    }

    private static float Cross2D(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;

    public void Box(Vector3 center, Vector3 right, Vector3 forward, Vector3 size, Color color)
    {
        Vector3 r = right * size.x * .5f, f = forward * size.z * .5f, u = Vector3.up * size.y * .5f;
        Quad(center-r-u-f, center-r+u-f, center+r+u-f, center+r-u-f, color);
        Quad(center+r-u+f, center+r+u+f, center-r+u+f, center-r-u+f, color);
        Quad(center-r-u+f, center-r+u+f, center-r+u-f, center-r-u-f, color);
        Quad(center+r-u-f, center+r+u-f, center+r+u+f, center+r-u+f, color);
        Quad(center-r+u-f, center-r+u+f, center+r+u+f, center+r+u-f, color);
        Quad(center-r-u+f, center-r-u-f, center+r-u-f, center+r-u+f, color);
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

    public void Pine(Vector3 p, float height, float width, float angle, Color green, AlpineMesh ink = null)
    {
        Vector3 r = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Vector3 f = Vector3.Cross(r, Vector3.up);
        Color bark = new Color(.43f, .35f, .28f);
        Color pen = new Color(.16f, .21f, .17f);
        float trunk = Mathf.Clamp(height * .033f, .11f, .22f);
        Box(p + Vector3.up * height * .27f, r, f, new Vector3(trunk, height * .54f, trunk), bark);
        ink?.InkLine(p - r * trunk * .51f, p - r * trunk * .51f + Vector3.up * height * .42f, .012f, pen);
        for (int tier = 0; tier < 4; tier++)
        {
            float bottom = height * PineBottomHeights[tier];
            float radius = width * (1f - tier * .225f);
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
                Color face = green * (k % 3 == 0 ? 1.04f : .98f) * (1f + tier * .025f);
                Triangle(v0, tip, branch, face);
                Triangle(branch, tip, v1, face);
                Vector3 underside = p + lean * .5f + Vector3.up * bottom;
                Triangle(v0, branch, underside, green * .82f);
                Triangle(branch, v1, underside, green * .82f);
                // Actual branch-edge geometry: a restrained ink silhouette,
                // not identical stacked cone primitives with a flat fill.
                ink?.InkLine(v0, branch, .010f, pen);
                ink?.InkLine(branch, v1, .010f, pen);
                if (k % 3 == 0) ink?.InkLine(v0, tip, .007f, pen);
            }
        }
    }

    public void GrassClump(Vector3 p, float height, float phase, Color color)
    {
        for (int i = 0; i < 3; i++)
        {
            float a = phase + i * 2.2f;
            Vector3 r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 foot = p + r * .055f;
            Vector3 tip = foot + Vector3.up * height * (i == 1 ? 1f : .72f) + r * height * .22f;
            Vector3 edge = Vector3.Cross(r, Vector3.up) * .018f;
            Triangle(foot - edge, tip, foot + edge, color);
            Triangle(foot + edge, tip, foot - edge, color);
        }
    }

    public void Limestone(Vector3 p, float size, float angle, Color color)
    {
        Vector3 top = p + new Vector3(size * .17f, size * .64f, -size * .05f);
        for (int i = 0; i < 7; i++)
        {
            float a = angle + i * Mathf.PI * 2 / 7, b = angle + (i + 1) * Mathf.PI * 2 / 7;
            Vector3 v0 = p + new Vector3(Mathf.Cos(a) * size, 0, Mathf.Sin(a) * size * .7f);
            Vector3 v1 = p + new Vector3(Mathf.Cos(b) * size, 0, Mathf.Sin(b) * size * .7f);
            Vector3 shoulder0 = Vector3.Lerp(v0, top, .35f) + Vector3.up * size * .18f;
            Vector3 shoulder1 = Vector3.Lerp(v1, top, .35f) + Vector3.up * size * .18f;
            Quad(v0, shoulder0, shoulder1, v1, color * .9f);
            Triangle(shoulder0, top, shoulder1, color);
        }
    }

    public GameObject Bake(string name, Transform parent, Material material, bool collider = false, bool shadows = true)
    {
        if (vertices.Count == 0) return null;
        var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
        mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0, false); mesh.RecalculateBounds();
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
        bool backgroundCollider = false)
    {
        if (vertices.Count == 0) yield break;
        var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        yield return null;
        mesh.SetVertices(vertices); mesh.SetNormals(normals);
        yield return null;
        mesh.SetColors(colors); mesh.SetUVs(0, uv);
        yield return null;
        mesh.SetTriangles(triangles, 0, false); mesh.RecalculateBounds();
        yield return null;
        mesh.UploadMeshData(false);
        yield return null;
        if (collider)
        {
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
            var collision = go.AddComponent<MeshCollider>();
            collision.cookingOptions = ColliderOptions;
            collision.sharedMesh = mesh;
        }
        yield return null;
    }

    public static void Release(GameObject root)
    {
        if (!root) return;
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            if (filter.sharedMesh) Destroy(filter.sharedMesh);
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
            Destroy(mesh);
            yield return null;
        }
        if (root) Destroy(root);
    }

    private static void Destroy(Object value)
    {
        if (Application.isPlaying) Object.Destroy(value);
        else Object.DestroyImmediate(value);
    }
}
