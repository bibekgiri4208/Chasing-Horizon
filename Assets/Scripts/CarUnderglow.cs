using UnityEngine;
using UnityEngine.Rendering;

// A surface-conforming light pool, rather than a floating transparent plane or
// extra point lights (the illustrated road shaders do not receive those).
[DisallowMultipleComponent, DefaultExecutionOrder(1000)]
public sealed class CarUnderglow : MonoBehaviour
{
    private const int Columns = 7, Rows = 11;
    private static readonly int GlowColor = Shader.PropertyToID("_GlowColor");
    private static readonly int Footprint = Shader.PropertyToID("_Footprint");
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private readonly Vector3[] vertices = new Vector3[Columns * Rows];
    private readonly Color[] coverage = new Color[Columns * Rows];
    private Mesh mesh;
    private MeshRenderer pool;
    private MaterialPropertyBlock properties;
    private Vector3 center;
    private Vector2 halfSize;
    public int Option { get; private set; }
    public bool IsIlluminating => pool && pool.enabled;

    public bool SetOption(int option)
    {
        option = GarageUnderglow.Clamp(option);
        if (option != GarageUnderglow.Off && !EnsurePool()) return false;
        Option = option;
        enabled = option != GarageUnderglow.Off;
        if (!enabled)
        {
            if (pool) pool.enabled = false;
            return true;
        }
        MeasureFootprint();
        properties.SetColor(GlowColor, GarageUnderglow.ColorFor(option));
        properties.SetVector(Footprint, new Vector4(halfSize.x, halfSize.y, 0, 0));
        pool.SetPropertyBlock(properties);
        RefreshSurface();
        return true;
    }

    private bool EnsurePool()
    {
        if (pool) return true;
        // A Resources material explicitly retains the shader in player builds.
        var material = Resources.Load<Material>("Garage/Underglow");
        if (!material)
        {
            Debug.LogError("Missing Resources/Garage/Underglow material.", this);
            return false;
        }
        var child = new GameObject("Underglow light pool");
        child.layer = gameObject.layer;
        child.transform.SetParent(transform, false);
        mesh = new Mesh { name = "Underglow conforming surface", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        var uv = new Vector2[vertices.Length];
        var triangles = new int[(Columns - 1) * (Rows - 1) * 6];
        for (int z = 0; z < Rows; z++)
        for (int x = 0; x < Columns; x++)
        {
            int index = z * Columns + x;
            uv[index] = new Vector2(x / (Columns - 1f), z / (Rows - 1f));
            if (x == Columns - 1 || z == Rows - 1) continue;
            int t = (z * (Columns - 1) + x) * 6;
            triangles[t] = index; triangles[t + 1] = index + Columns; triangles[t + 2] = index + 1;
            triangles[t + 3] = index + 1; triangles[t + 4] = index + Columns; triangles[t + 5] = index + Columns + 1;
        }
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        child.AddComponent<MeshFilter>().sharedMesh = mesh;
        pool = child.AddComponent<MeshRenderer>();
        pool.sharedMaterial = material;
        pool.shadowCastingMode = ShadowCastingMode.Off;
        // The additive pool must retain ground shadows, not fill them back in.
        pool.receiveShadows = true;
        pool.lightProbeUsage = LightProbeUsage.Off;
        pool.reflectionProbeUsage = ReflectionProbeUsage.Off;
        pool.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        properties = new MaterialPropertyBlock();
        return true;
    }

    private void MeasureFootprint()
    {
        // Use actual coachwork, not a world-axis bounds box that changes as the
        // car turns, nor wheels which may have a modified kit stance.
        var body = transform.Find("Car body");
        var filter = body ? (body.Find("Body") ?? body).GetComponent<MeshFilter>() : null;
        var bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(1.8f, 1, 4));
        if (filter && filter.sharedMesh)
        {
            var source = filter.sharedMesh.bounds;
            var toCar = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            bounds = new Bounds(toCar.MultiplyPoint3x4(source.min), Vector3.zero);
            for (int i = 0; i < 8; i++)
                bounds.Encapsulate(toCar.MultiplyPoint3x4(new Vector3(
                    (i & 1) == 0 ? source.min.x : source.max.x,
                    (i & 2) == 0 ? source.min.y : source.max.y,
                    (i & 4) == 0 ? source.min.z : source.max.z)));
        }
        center = new Vector3(bounds.center.x, bounds.min.y + .12f, bounds.center.z);
        halfSize = new Vector2(Mathf.Max(.3f, bounds.extents.x), Mathf.Max(.6f, bounds.extents.z));
    }

    private void LateUpdate() => RefreshSurface();

    private void RefreshSurface()
    {
        if (!pool || Option == GarageUnderglow.Off) return;
        // Never project onto a ceiling or illuminate the ground while overturned.
        if (Vector3.Dot(transform.up, Vector3.up) < .35f)
        {
            pool.enabled = false;
            return;
        }
        bool visible = false;
        for (int z = 0; z < Rows; z++)
        for (int x = 0; x < Columns; x++)
        {
            int index = z * Columns + x;
            // Leave room beyond the visible halo for its full feather to zero.
            // These projection extents match Underglow.shader.
            var local = center + new Vector3((x / (Columns - 1f) * 2 - 1) * halfSize.x * 2.15f,
                0, (z / (Rows - 1f) * 2 - 1) * halfSize.y * 1.65f);
            Vector3 source = transform.TransformPoint(local);
            Vector3 origin = source + Vector3.up * .65f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 2.3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            int best = -1;
            for (int h = 0; h < count; h++)
            {
                var hit = hits[h];
                if (hit.distance >= nearest || hit.collider.transform.IsChildOf(transform) ||
                    Vector3.Dot(hit.normal, Vector3.up) < .4f) continue;
                nearest = hit.distance;
                best = h;
            }
            float alpha = 0;
            Vector3 position = source - Vector3.up * .4f;
            if (best >= 0)
            {
                var hit = hits[best];
                // A decal-sized lift avoids z-fighting without slicing into
                // tire contact patches and drawing luminous lines on the tires.
                position = hit.point + hit.normal * .002f;
                // Softly extinguish when airborne; no halo hovering over gaps.
                float clearance = Mathf.Max(0, source.y - hit.point.y);
                alpha = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.65f, 1.5f, clearance));
                visible |= alpha > .001f;
            }
            vertices[index] = transform.InverseTransformPoint(position);
            coverage[index] = new Color(1, 1, 1, alpha);
        }
        mesh.vertices = vertices;
        mesh.colors = coverage;
        mesh.RecalculateBounds();
        pool.enabled = visible;
    }

    private void OnDisable()
    {
        if (pool) pool.enabled = false;
    }

    private void OnDestroy()
    {
        if (pool) Release(pool.gameObject);
        if (mesh) Release(mesh);
    }

    private static void Release(Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
